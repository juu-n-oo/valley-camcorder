"""Generate a periodic air leak from a clean, shaped turbulence bed.
Run with Python 3 and numpy. No third party recordings or music."""
from pathlib import Path
import wave
import numpy as np
fs=48000
count=fs*5
rng=np.random.default_rng(120723)
hz=np.fft.rfftfreq(count,1/fs)
clock=np.arange(count)/fs
def noise(profile):
    values=np.fft.irfft(np.fft.rfft(rng.standard_normal(count))*profile)
    return values/np.std(values)
def band(q,r):
    return np.exp(-.5*((hz-q)/r)**2)
gust=noise(band(0,1.1))
pulses=noise(band(0,21))
pressure=np.clip(.76+.073*gust+.025*pulses,.46,.98)
jet=noise(band(4310,1330)+.75*band(2670,970)+.21*band(10200,1300))
edge=noise(band(2940,119)+.46*band(5120,160))
sleeve=noise(band(1020,480)+.86*band(710,187))
x=.153*pressure*(jet+.3*sleeve+(.34+.041*gust)*edge)
out=Path(__file__).resolve().parents[2]/'unity'/'Assets'/'Valley'/'Resources'/'ValleyEffects'/'coupling.wav'
with wave.open(str(out),'wb') as w:
    w.setparams((1,2,fs,count,'NONE','not compressed'))
    w.writeframes(np.rint(np.tanh(x)*32766).astype('<i2').tobytes())
print(out.name,round(20*np.log10(np.std(x)),2),'dBFS',float(np.abs(x).max()))
