"""Re-edit the valley's field recordings into a loaded reduction drive.
Only the recordings under DriveAudio and the supplied rotor take are used.
Run with numpy/scipy from tools/unity. No pitch analysis on the render thread.
"""
from pathlib import Path
import numpy as np
from scipy import signal
import math, wave, sys

src=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources'
if not (src/'DriveAudio').exists():src=Path.cwd().parent/'Resources'
dest=src/'Reflex' if '--write' in sys.argv else Path(__file__).parent
rate=32000
rng=np.random.default_rng(502)
def norm(a):
    return a/np.sqrt(np.mean(a*a)+1e-12)
def band(a,l,h,order=2):
    s=signal.butter(order,[l,h],btype='bandpass',fs=rate,output='sos')
    # Fit the wrap as well as the interior. Do not fade a loop to silence.
    w=min(rate//6,len(a)-1)
    return signal.sosfiltfilt(s,np.pad(a,w,mode='wrap'))[w:-w]
def read(key):
    if '/' not in key:key='DriveAudio/'+key
    with wave.open(str(src/(key+'.wav')),'rb') as f:
        assert f.getsampwidth()==2
        y=np.frombuffer(f.readframes(f.getnframes()),dtype='<i2').astype(float).reshape(-1,f.getnchannels()).mean(1)
        g=math.gcd(rate,f.getframerate())
        return signal.resample_poly(y,rate//g,f.getframerate()//g)
def grains(record,span,start,end,lo,hi,stretch=1,hop=.34,randomise=.06):
    # Two overlapping grains with phase-appropriate edge envelopes.
    x=read(record)
    k=int(start*rate);j=int(end*rate) if end else len(x)-400
    acc=np.zeros(span);w=int(hop*rate)
    for tick in range(0,span,w):
        pitch=stretch*rng.uniform(1-randomise,1+randomise)
        n=min(int((j-k-.003*rate)/pitch),w*2+1)
        assert n>1.5*w,(record,n)
        at=rng.integers(k,j-int(pitch*n))
        a=np.interp(at+pitch*np.arange(n),np.arange(len(x)),x)
        acc[(tick+np.arange(n))%span]+=norm(a)*np.hanning(n)**.68
    return norm(band(acc,lo,hi))
def fmt(y):
    print('%.2f dB rms  %.2f dB peak  wrap %.4f, diff %.4f'%(10*np.log10(np.mean(y*y)),20*np.log10(abs(y).max()),abs(y[0]-y[-1]),abs(y[0]-y[-1])/np.std(np.diff(y))))
def write(name,x,rms):
    x=norm(band(x,38,10400))
    x=.90*np.tanh(.486*x)
    x=norm(x)*10**(rms/20)
    # Circularly align the loop on a low-energy, smooth slope. Endpoints
    # are adjacent samples, not a repeated frame.
    cost=np.abs(x)+np.abs(x-np.roll(x,1))+np.abs(x-np.roll(x,-1))
    x=np.roll(x,-np.argmin(cost[:rate//2]))
    assert np.abs(x).max()<.77
    print(name,round(len(x)/rate,3),end='  ');fmt(x)
    with wave.open(str(dest/(name+'.wav')),'wb') as stream:
        stream.setparams((1,2,rate,len(x),'NONE','not compressed'))
        stream.writeframes(np.rint(x*32767).astype('<i2').tobytes())
def mode(x,hz,q):
    b,a=signal.iirpeak(hz,q,rate)
    return norm(signal.lfilter(b,a,np.r_[x[-22000:],x])[22000:])
def stretch(x,tau):
    return np.interp(tau%1,np.arange(len(x))/len(x),x,period=1)
def notch(x,profile):
    y=np.zeros_like(x)
    for freq,q,gain in profile:
        y+=gain*mode(x,freq,q)
    return y
# Idle. The lower bogie/cab panel carries the asynchronous shake underneath
# a small, constantly turning fan. Remove the original start-up clunk.
n=rate*7
mount=grains('Idle-1',n,.61,3.89,62,540,1.13,.52,.015)
vent=grains('Cruise-0',n,.26,5.85,108,1220,.89,.43,.024)
fan=grains('ValleyEffects/DroneRotor',n,.14,2.67,263,2550,.626,.383,.018)
air=grains('Idle-0',n,.69,3.44,660,3150,1.03,.34,.022)
chamber=notch(mount,[(68,8,.54),(123,7,.29),(247,9,.21),(342,12,.17)])
write("Casing",(.56*mount+.61*chamber+.32*vent+.32*fan+.15*air),-15.9)

# Loaded shaft and coil. Use the attack of real mechanical clicks as the
# moving contact; drive their spacing with the recorded casing vibration.
def roll(n,freq,key,first,last,pitch,shape,skew,variation):
    s=read(key)
    clicks=band(s,200,6200)
    amount=round(freq*n/rate)
    period=n/amount
    buf=np.zeros(n)
    for k in range(amount):
        start=int(rng.uniform(first,last)*rate)
        g=np.arange(int(period*shape))
        a=np.interp(start+g*pitch*rng.uniform(.96,1.04),np.arange(len(s)),clicks)
        env=np.exp(-g/(period*shape*.26))*np.minimum(1,g/3.7)*np.minimum(1,(len(g)-g)/7.7)
        offset=int(period*(k+rng.normal(0,skew)))
        buf[(offset+g)%n]+=norm(a)*env*rng.uniform(1-variation,1+variation)
    return norm(buf)
n=rate*6
rot=grains("Idle-0",n,.58,3.67,58,985,1.46,.47,.013)
stator=grains('ValleyEffects/DroneRotor',n,.147,2.73,172,2170,.803,.374,.009)
whirl=grains("Idle-1",n,.56,3.91,258,3970,1.60,.36,.016)
bearing=roll(n,38.5,"Shift-2",.11,.34,.87,.71,.042,.44)
chassis=notch(bearing,[(79,7,.56),(146,4,.42),(292,8,.34),(578,13,.245),(1302,14,.132)])
# Harmonics are derived from the rotor segment; repeat the same brush
# impulse with short deviations under the intermittent load.
def order_track(src,n,orders,tone):
    q=np.arange(n)/n
    m=round(rate/tone)
    profile=src[:m].copy()
    profile-=np.linspace(0,profile[-1]-profile[0],m)
    profile-=profile.mean()
    drive=np.cumsum(band(src,2,7))
    drive/=np.std(drive)
    tension=band(src,9,16)
    return stretch(norm(profile),orders*q+.026*drive+.004*norm(tension))
mesh=order_track(np.roll(stator,-510),n,round(530*n/rate),530)
phase=order_track(np.roll(whirl,-744),n,round(112*n/rate),112)
waveform=.48*rot+.47*chassis+.34*stator+.27*bearing+.25*whirl+.235*band(mesh,245,2900)+.42*band(phase,80,1270)
write('Armature',waveform,-15.35)

# Teeth and short cabinet impacts are most audible during acceleration,
# backing up, climbing and turning on a single track.
n=rate*5
grit=grains("Idle-1",n,.51,3.88,220,6460,1.84,.236,.016)
mesh1=roll(n,84.6,"Pedal-0",.08,.17,1.53,.78,.036,.53)
teeth=roll(n,45.4,"Shift-0",.046,.186,1.34,.48,.053,.46)
slap=notch(teeth,[(146,5,.33),(257,7,.45),(415,11,.26),(702,8,.19),(1240,7,.16),(2150,11,.13)])
drag=notch(mesh1,[(332,9,.294),(655,11,.42),(1013,8,.29),(2664,7,.087)])
brushing=grains("ValleyEffects/DroneRotor",n,.162,2.65,346,2540,1.49,.371,.012)
drive=.26*mesh1+.24*teeth+.66*slap+.41*grit+.39*brushing+.48*drag
write('Reduction',drive,-16.2)

# A low-passed and IR-coloured copy for the view inside the body shell.
# Matched length and pitch keep the window / external blends coherent.
cab=band(waveform,56,1360)
inner=notch(cab,[(82,5,.41),(172,5,.31),(541,7,.14)])
write('Mounts',.82*cab+.38*inner,-15.9)
