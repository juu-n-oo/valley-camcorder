"""Derive the in-game response bank from the project's recorded ADR,
effort, fabric, foot contact and fire beds. No field dialogue or other games.
Run offline against the project with numpy & scipy. Deterministic mono PCM.
"""
from pathlib import Path
import numpy as np
from scipy import signal
from scipy.io import wavfile
from math import gcd

assets=Path(__file__).resolve().parents[2]/"unity/Assets/Valley"
out=assets/"Resources"/"Reflex"
out.mkdir(exist_ok=True,parents=True)
sr=32000
rng=np.random.default_rng(20611)
def peak(x,ceil=1):
    return x*ceil/max(abs(x).max(),.00001)
def raw(key):
    rate,x=wavfile.read(assets/"Resources"/(key+".wav"))
    x=x.astype(float)
    if x.ndim==2:x=x.mean(1)
    g=gcd(sr,rate)
    return peak(signal.resample_poly(x,sr//g,rate//g))
def part(k,a=0,b=5):
    return raw(k)[int(a*sr):int(b*sr)]
def crop(x,threshold=.034):
    i=np.flatnonzero(abs(x)>threshold)
    return peak(x[max(0,i[0]-240):i[-1]+200])
def breeze(x,lo,hi,n=2):
    return signal.sosfilt(signal.butter(n,[lo,hi],btype="bandpass",fs=sr,output="sos"),x)
def fit(x,scale,end=None):
    t=np.linspace(0,1,int(len(x)/max(.45,.5*(scale+(end or scale)))))
    speed=scale+((end or scale)-scale)*t
    return np.interp(np.cumsum(speed),np.arange(len(x)),x,right=0)
def ramp(x,on=.004,off=.025):
    t=np.arange(len(x))/sr
    return x*np.sin(1.5707963*np.clip(np.minimum(t/on,(t[-1]-t)/off),0,1))**2
def mix(*takes):
    y=np.zeros(max(int(sr*dt)+len(x) for dt,x in takes))
    for dt,x in takes:
        i=int(dt*sr)
        y[i:i+len(x)]+=x
    return y
def write(key,x,norm=.82,loop=False):
    if not loop:x=ramp(x,.002,.021)
    x=peak(np.tanh(peak(x,1.45)),norm)
    print(key,round(len(x)/sr,2),round(20*np.log10(np.sqrt(np.mean(x*x))),1))
    wavfile.write(out/(key+".wav"),sr,(x*32765).astype(np.int16))
# Complete vocal performances are mastered separately by mix_cast.py.
for i in range(2):
    step=crop(raw("FootStrike/Impact"+str(i+1)))
    zipper=crop(raw("Glock/Fabric"))[:10000]
    blunt=fit(peak(breeze(step,69,573)),.92+.095*i,.76)
    write("Blunt"+str(i),mix((0,blunt),(.003,.25*peak(breeze(step,560,3440))),(.011,.16*ramp(fit(zipper,.78)))))
    pant=crop(raw("../Source/Recorded/runBreathHard-"+str(i+2)))
    gasp=crop(raw("../Source/Recorded/breathHard-"+str(i+1)))
    write("Rush"+str(i),breeze(mix((0,ramp(fit(pant,1.09+.035*i,1.18))),(.806,.69*ramp(fit(gasp,1.28)))),166,3630),.67)
# Join the ends with a phase-independent equal-energy blend for one dry loop.
x=peak(raw("ValleyEffects/venue-fire"))
y=.57*x+.38*np.roll(x[::-1],16804)+.28*peak(breeze(x,150,640))
k=int(sr*.25)
win=np.linspace(0,np.pi*.5,k)
y[:k]=y[-k:]*np.cos(win)+y[:k]*np.sin(win)
write("Cinder",y[:-k],.8,True)
# Resonate the initial pressure impulse. Gentle high-frequency decay;
# keep gain low in the file as well as the listener bus.
x=raw("ValleyEffects/blast-body")
t=np.arange(sr*3)/sr
y=np.zeros_like(t)
impulse=np.zeros_like(t)
impulse[:800]=x[:800]
for f,q,w in [(2580,5100,1),(2597,2400,.18),(1830,1700,.18)]:
    z=peak(signal.lfilter(*signal.iirpeak(f,Q=q,fs=sr),impulse))
    y+=z*w
y+=.17*peak(breeze(np.pad(x,(0,len(y)-len(x))),1030,3850))
write("After",ramp(y,.069,.46),.115)
# Tread roller transfer, rubber flex and loose surface granules, mixed
# from the project's own foley takes at deterministic travel intervals.
def roll(name,layers,duration=2.8):
    y=np.zeros(int(duration*sr))
    for key,lo,hi,count,delay,vol, pitch,length in layers:
        x=peak(breeze(crop(raw(key)),lo,hi))
        for i in range(count):
            # Locate an onset, don't loop a whole footstep or its tail.
            a=int((i+delay+.065*rng.normal())*len(y)/count)
            p=int(np.argmax(abs(x))*rng.uniform(.32,.94))
            fragment=ramp(fit(x[p:p+int(length*sr)],pitch*rng.uniform(.8,1.16)),.0017,.033)
            y[(np.arange(len(fragment))+a)%len(y)]+=fragment*vol*rng.uniform(.58,1)
    x=raw("DriveAudio/Cruise-1")
    low=peak(breeze(x,127,733))
    rng2=np.roll(low[::-1],8703)
    z=np.resize(low+.62*rng2,len(y)+10009)
    z[:10009]=z[:10009]*np.linspace(0,1,10009)+z[-10009:]*np.linspace(1,0,10009)
    noise=peak(breeze(z[:-10009],120,773))
    y=breeze(y,74,3350)
    y=peak(y,1.0)+(0.27 if name in ("Treads","Rubber") else .44)*noise
    write(name,y,.69,True)
def tk(k):
    return "../Source/Recorded/"+k+"-0"
roll("Treads",[
    ("DriveAudio/Cruise-1",60,320,14,.11,.49,.76,.36),
    ("DriveAudio/Shift-2",88,750,40,.26,.45,1.2,.082),
    ("GritSoil",650,3350,40,0,.18,1.56,.069),
    ("DriveAudio/Close-1",115,2500,40,.32,.46,1.58,.098),
    ("DriveAudio/Pedal-0",150,2500,20,.07,.16,1.42,.15)])
roll("Rubber",[
    ("DriveAudio/Cruise-1",57,423,9,.7,.42,.71,.54),
    (tk("asphaltWalk"),130,1100,25,.62,.27,.62,.14),
    ("ValleyEffects/roadCrawl-1",220,1753,13,.1,.52,.83,.36)])
roll("Paving",[
    ("ValleyEffects/roadCrawl-2",96,2100,22,.45,.5,.93,.22),
    (tk("outdoorStoneRun"),342,2700,22,.27,.19,.81,.095),
    (tk("asphaltRun"),160,920,12,0,.37,.72,.23)])
roll("Loam",[
    (tk("dirtLeafRun"),137,1659,21,.5,.47,.86,.221),
    (tk("grassRun"),530,2600,23,.2,.32,.84,.21),
    ("GritMud",830,3400,24,.25,.23,1.26,.168)])
roll("Granite",[
    ("ValleyEffects/rock-contact",180,1820,39,.25,.28,.67,.124),
    ("ValleyEffects/roadCrawl-2",216,2600,16,0,.36,.75,.27),
    (tk("rockStair"),430,3850,31,.37,.32,1.11,.12)])
roll("Drift",[
    ("GritSand",330,5200,29,.1,.31,.85,.19),
    ("ValleyEffects/sand-contact",370,3760,18,.26,.24,.82,.3),
    (tk("dirtWalk"),140,1100,15,.3,.4,1.27,.25)])
roll("Swash",[
    ("ValleyEffects/water-wade",84,1250,31,.3,.19,.65,.374),
    ("ValleyEffects/water-stroke",700,4234,38,.4,.12,.57,.247),
    ("ValleyEffects/pipe-water",340,3270,14,.2,.63,1.11,.29)])
roll("Planks",[
    (tk("woodRun"),82,1100,19,.25,.51,.98,.21),
    ("ValleyEffects/woodCrawl-0",300,1906,15,.67,.34,.73,.31),
    (tk("outdoorWoodRun"),218,4200,22,.51,.27,1.12,.19)])
