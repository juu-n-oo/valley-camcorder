"""Original single-speaker toy calls. Each row uses semitone, ticks, voice."""
from pathlib import Path
import numpy as np
import wave
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/HouseArmor'
scores=[
 (523, .113, [(0,2,0),(7,1,1),(4,1,1),(9,2,0),(7,2,1),(2,1,0),(4,1,0),(7,2,1),(12,3,2)]),
 (587, .138, [(4,1,1),(4,1,1),(7,2,0),(9,2,1),(2,1,0),(0,1,0),(2,2,1),(7,1,2),(0,3,0)]),
 (494, .106, [(0,2,1),(5,1,1),(9,1,0),(12,3,0),(9,1,1),(5,2,1),(7,2,0),(11,2,0),(12,4,1)]),
 (523, .149, [(7,1,2),(4,1,0),(7,1,1),(0,2,0),(2,1,2),(9,1,1),(5,1,0),(4,1,1),(0,3,2)]),
 (554, .095, [(0,1,0),(3,1,1),(7,1,0),(10,1,1),(12,2,2),(7,2,0),(3,1,1),(5,1,0),(10,2,1),(7,2,0),(12,4,2)])]
rate=12000
for i,(base,beat,notes) in enumerate(scores):
 rng=np.random.default_rng(i)
 signal=[]
 for j,(pitch,length,voice) in enumerate(notes):
  t=np.arange(int(rate*beat*length))/rate;x=t/(beat*length)
  f=base*2**(pitch/12)
  bend=1+.004*np.sin(36*t)+.052*np.exp(-t*99)
  if voice==2:bend+=.6*np.sin(8*x)*np.exp(-x*2.75)
  phase=np.cumsum(2*np.pi*f*bend/rate)
  a=np.sin(phase)+(.09 if voice==0 else .41)*np.sin(2*phase)+.24*np.sin(3*phase)
  if voice==1:a+=.2*np.sin(phase*.5)
  env=np.minimum(1,t*520)*np.clip((.92-x)*14,0,1)*(.57+.43*np.exp(-x*4))
  signal.extend(a*env*(.94 if j%2 else 1.08))
 a=np.array(signal);a=np.round(np.tanh(a*1.34)*32)/32
 # Resonant plastic speaker, limited bandwidth and light DAC noise
 freq=np.fft.rfftfreq(len(a),1/rate)
 a=np.fft.irfft(np.fft.rfft(a)*(1-np.exp(-(freq/530)**2))*(.7+.4*np.exp(-((freq-1400)/460)**2))/(1+(freq/3280)**6),n=len(a))
 a+=.006*rng.normal(size=len(a))
 a[:70]+=rng.normal(size=70)*.081
 a[-100:]*=np.linspace(1,0,100)
 with wave.open(str(dest/('Horn'+(str(i+1) if i else '')+'.wav')),'wb') as out:
  out.setparams((1,2,rate,0,'NONE','NONE'));out.writeframes((a/np.max(abs(a))*23500).astype('<i2').tobytes())
 print(i+1,len(a)/rate,round(np.std(a),2))
