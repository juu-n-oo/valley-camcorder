"""Build Regatta/Works. Preserve the separate stereo DV shutter recorded on tape."""
import shutil, sys, wave
from pathlib import Path
import numpy as np
from scipy import signal

SR = 32000
OUT = Path(sys.argv[1])
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(502024)
tau = np.pi * 2

def time(duration):
    return np.arange(round(SR*duration), dtype=float) / SR

def noise(t, lo, hi):
    sos = signal.butter(3, [lo, hi], btype='bandpass', fs=SR, output='sos')
    v = signal.sosfilt(sos, rng.normal(size=t.size))
    return v/(1.e-8+np.std(v))

def norm(x, rms=0.18):
    return x*rms/(1e-7+np.std(x))

def emit(key, x, loop=False, target=.185):
    x = signal.sosfilt(signal.butter(2, 32, 'highpass', fs=SR, output='sos'), x)
    if loop:
        n = 4321
        a = np.linspace(0, 1, n)
        x[:n] = np.sin(np.pi*a*.5)*x[:n]+np.cos(np.pi*a*.5)*x[-n:]
        x = x[:-n]
    else:
        for lag,gain in ((.0117,.131),(.021,.098),(.0314,.074),(.076,.044)):
            n=int(lag*SR)
            x[n:] += x[:-n]*gain
        x[-740:] *= np.linspace(1, 0, 740)
        x[:12] *= np.linspace(0, 1, 12)
    x = np.tanh(norm(x, target))
    if not loop:
        x *= .93/max(.15, np.max(np.abs(x)))
    with wave.open(str(OUT/(key+'.wav')), 'wb') as f:
        f.setparams((1, 2, SR, 0, 'NONE', ''))
        f.writeframes(np.rint(np.clip(x, -1, 1)*32760).astype('<i2').tobytes())
    print('%-10s length %.2f peak %4.3f rms %.3f join %.4f' %
          (key,len(x)/SR,np.max(abs(x)),np.std(x),abs(x[0]-x[-1])))

def blade(f,key):
    t = time(8.35)
    a = np.cumsum(tau*f/SR*(1+.007*np.sin(4.1*t)+.0028*np.sin(17.4*t)))
    load = .72+.12*np.sin(7*a+.27)+.09*np.sin(a)
    tone = .29*np.cos(a*4)+.32*np.sin(7*a+.21*np.sin(a*2))+.125*np.cos(a*14)+.043*np.sin(a*35)
    # Gear case, turbulent blades, uneven cage lugs and bearing chatter.
    tics = np.exp(-14*(1-np.cos(a)))
    body = tone+.19*noise(t,45,109)+.13*noise(t,101,390)+.083*noise(t,700,1770)
    emit(key,load*body+.038*noise(t,1940,4330)*(.18+tics)+.07*np.sin(a*13-1.25*np.sin(a)),True,.236)

blade(13.75,'port')
blade(14.19,'starboard')
t=time(11.45)
gust = np.clip(.74+.091*np.sin(tau*.36*t)+.086*np.cos(4.2*t)+.165*noise(t, .5,1.67),0,1)
emit('gust',gust*(.53*noise(t,72,250)+.24*noise(t,352,970))+gust**2*(.073*noise(t,922,2210)+.051*noise(t,2943,7560)),True)
t=time(5.3)
jet=.7+.14*noise(t,1,19)
emit('flame',jet*(.37*noise(t,88,306)+.21*noise(t,481,1555)+.16*noise(t,3111,7474))+.047*noise(t,1180,5310),True,.225)
emit('bilge',noise(t,41,82)+.31*noise(t,127,148)+.63*np.cos(tau*59*t+.14*np.sin(3*t)),True,.205)
emit('bleed',noise(t,1030,3121)*(.87+.09*np.cos(12*t))+.3*noise(t,6432,8956),True)

def hit(t, at, mass, f, width=.092, metal=0):
    v=np.maximum(0,t-at)
    strike = (1-np.exp(-v*3700))*mass
    bite = .69*noise(t,350,3710)+.29*noise(t,4360,10560)
    x = np.exp(-v/(.003+width*.023))*bite
    x += np.sin(tau*f*v*(1+.185*np.exp(-v*47)))*np.exp(-v/width)
    x += .27*noise(t,94,511)*np.exp(-v/(.29*width))
    for mult,amp,span in ((2.365,.5,1.5),(4.193,.37,.72),(7.11,.23,.82),(14.239,.175,.61)):
        x+=metal*amp*np.sin(tau*f*mult*v)*np.exp(-v/(width*span))
    return x*strike

def bank(name, strikes, seconds=1.17, fuzz=0):
    t=time(seconds);x=np.zeros_like(t)
    for args in strikes:x+=hit(t,*args)
    if fuzz:x+=fuzz*noise(t,362,5703)*(np.sin(np.pi*t/seconds)**4)
    emit(name,x,target=.078)

bank('seat',[(0,.94,153,.048,.24),(.12,.37,241,.042,.31),(.35,.65,94,.092,.43)],.84,.03)
bank('lock',[(0,1,251,.046,.61),(.06,.61,355,.028,.46),(.176,1,108,.13,.57)])
bank('dispatch',[(0,.5,307,.054,.45),(.14,.82,109,.11,.38),(.267,.81,67,.105,.22)],1.37,.051)
bank('feed',[(0,.67,106,.152,.31),(.28,.56,175,.087,.58),(.55,.83,88,.114,.7),(.64,.59,142,.12,.4)],1.42,.049)
bank('recoil',[(0,.93,54,.31,.39),(.056,1,105,.157,.81),(.142,.76,192,.162,.41),(.23,.77,78,.136,.81)],2.47,.011)
# The original shutter consumed 4 hits x 3 noise bands and 1 transient.
# Keep the exact seeded effects after it (signal, break, alarm etc.).
rng.normal(size=13 * round(.41 * SR))
source = Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Regatta/Works/shutter.wav'
if source != (OUT/'shutter.wav').resolve():
    shutil.copyfile(source, OUT/'shutter.wav')
bank('ratchet',[(.008*i*i+.031*i,.84-.038*i,303+i*6,.019,.69) for i in range(9)],1,.015)
bank('signal',[(0,.86,332,.031,.24),(.057,.55,191,.031,.71),(.36,.73,163,.024,.34)],.62,.075)
bank('break',[(0,1,211,.063,.58)]+[(.019+i*.005,rng.uniform(.042,.145),rng.uniform(507,978),rng.uniform(.017,.079),.74) for i in range(49)],.99,.018)
bank('leak',[(0,.56,187,.074,.48),(.08,.67,338,.029,.28)],.68,.147)
for i in range(3):
    bank('boot'+str(i),[(0,.96,83+i*8,.081,.085),(.052,.64,173+i*11,.043,.11),
                        (.084,.184,454,.028,.46),(.142,.127,573,.024,.35)],.59,.027)
    t=time(1.32)
    rate=134+i*51+31*np.sin(8*t)+17*noise(t,1,17)
    voice=np.sin(tau*np.cumsum(rate)/SR)
    rub=(.16+.29*noise(t,1,9))*(.34*voice+.14*voice**3+.098*noise(t,334,1727))
    emit('hawsers'+str(i),rub*np.sin(np.pi*t/1.32)**2+hit(t,.123,.32,93,.09,.095),target=.13)

t=time(3.87)
x=noise(t,53,142)+.27*noise(t,280,502)+.16*noise(t,451,1611)
for i in range(7):
    x+=hit(t,.05+i*.572,1.83,107,.069,.61)
emit('roll', x*(.68+.26*np.sin(tau*(5*t+.59*t*t)))*np.sin(np.pi*t/3.87)**.46)
t=time(1.93)
s=np.mod(t,.49)
emit('alarm', np.minimum(1,s*80)*np.maximum(0,np.minimum(1,(.29-s)*35))*
     (np.sin(tau*t*415)+.34*np.sin(tau*t*823)),target=.16)
