"""Rebuild short mono SFX loops for the fictional upper/lower estate.

Python 3 and numpy. --levels optionally accepts an offline sound-level
report in dB (one row per second, no audio or timing in the output).
Only six averages of the noise floor inform the street noise texture.
Without a source use the recorded, rounded relative band weights.
"""
import argparse
from pathlib import Path
import math
import wave
import numpy as np

RATE=24000
FREQ=(35,100,235,640,1500,3500,9500)
FALLBACK=(1,0.2348,0.0857,0.0295,0.0112,0.0043)
rng=np.random.default_rng(433068)

def bed_shape(source):
    # Input columns: second, total dB, integrated dB in seven bands,
    # and a final peak field which is intentionally ignored.
    data=np.loadtxt(source,ndmin=2)
    edges=np.array([25,80,160,320,660,1400,3100,7700])
    beds=[]
    for sec in (471,547,682,742):
        x=data[(data[:,0]>=sec)&(data[:,0]<sec+9),2:9]
        if x.shape!=(9,7) or not np.isfinite(x).all():
            raise ValueError('Incomplete or invalid measurement')
        density=10**(np.percentile(x,19,axis=0)/10)/np.diff(edges)
        centers=np.sqrt(edges[1:]*edges[:-1])
        targets=np.sqrt(np.asarray(FREQ[1:])*FREQ[:-1])
        beds.append(np.interp(targets,centers,np.sqrt(density)))
    s=np.median(beds,axis=0)
    weights=np.clip(np.round(s/np.max(s),4),.004,1)
    print('SIX-BAND BED',weights)
    return weights

def texture(t,frequencies,weights):
    hz=np.fft.rfftfreq(len(t),1/RATE)
    f=np.interp(hz,frequencies,weights)
    z=rng.standard_normal(len(hz))+1j*rng.standard_normal(len(hz))
    z[0]=0
    s=np.fft.irfft(z*f)
    return s/(np.std(s)+1e-10)

def hiss(t,lo,hi):
    return texture(t,[0,lo*.61,lo,hi,hi*1.37,RATE*.5],[0,0,1,.91,0,0])

def loop(folder,name,signal,rms):
    s=signal-np.mean(signal)
    s=np.tanh(s*rms/(np.std(s)+1e-10))
    print(name,len(s)//RATE,round(np.max(abs(s)),3))
    with wave.open(str(folder/(name+'.wav')),'wb') as dst:
        dst.setparams((1,2,RATE,len(s),'NONE','not compressed'))
        dst.writeframes((s*32766).astype('<i2').tobytes())

def build(folder,weights):
    folder.mkdir(exist_ok=True,parents=True)
    def span(duration):return np.arange(RATE*duration)/RATE
    tau=math.tau
    t=span(17)
    # Irregular swells, two tyre surfaces and occasional expansion joints.
    shape=[0,28]+[(a*b)**.5 for a,b in zip(FREQ,FREQ[1:])]+[11000,RATE*.5]
    base=texture(t,shape,[0,0,*weights,0,0])
    y=.7*base+.296*hiss(t,225,913)+.072*hiss(t,1914,5770)
    roll=hiss(t,83,387)
    tyre=hiss(t,740,3230)
    for at,lane,level in [(1.42,1.07,.41),(3.72,.84,.82),(4.2,.62,.39),(9.51,1.049,.66),(13.78,.77,.53),(15.13,.89,.48)]:
        d=((t-at+8.5)%17-8.5)/lane
        near=1/(1+d*d*2.76)
        y+=near*level*(roll+.32*tyre+np.sin(544*d-19*d*d)*.298)
        for delta in (.014,.102):
            y+=np.exp(-abs(d-delta)*35)*roll*.47*level
    loop(folder,'ServiceRoad',y,.109)

    t=span(8)
    angle=tau*t
    cycle=angle*39.375+.65*np.sin(angle*.5)+.12*np.cos(angle*1.75)
    motor=.28*np.sin(cycle*2)+.14*np.sin(cycle*4)+.091*np.sin(120*angle)
    air=hiss(t,114,736)*(.714+.098*np.sin(cycle*3))+.12*hiss(t,830,3060)
    loop(folder,'Condenser',motor+air,.105)
    t=span(4)
    current=tau*t*120+.019*np.sin(t*tau*3.25)
    buzz=.15*np.sin(current)+.073*np.sin(current*2)+.046*np.sin(current*3)
    buzz+=(hiss(t,1180,4490)*.042+.082*np.sin(current*6))*(.86+.137*np.sin(t*tau*1.25))
    loop(folder,'Strip',buzz,.068)
    t=span(11)
    # Behind the windows: running water, cups and a sliding latch. No voices.
    y=hiss(t,500,2390)*.06+hiss(t,58,149)*.21
    y+=.288*hiss(t,770,3432)*np.exp(-abs(t-6.61)**2/1.19)
    for at,freq in ((1.319,1182),(1.487,1694),(1.94,563),(8.631,260),(9.113,743)):
        d=t-at
        y+=(d>0)*np.exp(-np.maximum(d,0)*22)*(.474*np.sin(tau*d*freq)+.26*np.sin(tau*d*freq*1.781)+.043*rng.standard_normal(len(d)))
    y+=.163*hiss(t,473,2123)*np.exp(-((t-8.89)*6)**2)
    loop(folder,'Kitchen',y,.086)
    t=span(9)
    drift=.36+.18*np.sin(t*tau*2/9)+.13*np.cos(t*tau/9)
    leaf=hiss(t,1200,4470)
    y=drift*(.53*hiss(t,166,980)+.74*leaf)
    for at in rng.uniform(.123,8.87,461):
        i=round(at*RATE);d=np.arange(2321)/RATE
        y[i:i+len(d)]+=leaf[i:i+len(d)]*np.exp(-d*64)*rng.uniform(.1,.9)
    loop(folder,'Zelkova',y,.082)

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--levels',type=Path)
    p.add_argument('--out',type=Path,default=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Block/Sound')
    args=p.parse_args()
    build(args.out,bed_shape(args.levels) if args.levels else FALLBACK)
