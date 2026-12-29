"""Render the nonverbal cast in mono at 32 kHz. See CAST.md for credits.
Supply the high-quality Freesound previews, e.g. read213295.mp3, decoded
by ffmpeg -i read213295.mp3 -ac 1 -ar 32000 read213295.wav in --takes.
Run with --write only to publish the checked selection into Resources.
Edits are fixed, performed offline, and preserve the original intensity contour.
"""
from pathlib import Path
import argparse
import numpy as np
from scipy.io import wavfile
from scipy import signal
from math import gcd
rate=32000
def excerpt(source,begin,end,speed):
    s,x=wavfile.read(folder/("read%d.wav"%source))
    assert s==rate and x.ndim==1 and x.dtype==np.int16
    v=x[round(s*begin):round(s*end)].astype(float)/32768
    # Reject handling vibration and low rumble without hard gating breaths.
    h=signal.butter(2,[108,11450],"bandpass",fs=s,output="sos")
    v=signal.sosfiltfilt(h,v)
    up=1000;down=round(speed*up);g=gcd(up,down)
    v=signal.resample_poly(v,up//g,down//g)
    edge=round(.003*rate)
    v[:edge]*=np.sin(np.linspace(0,np.pi/2,edge))**2
    v[-edge*7:]*=np.cos(np.linspace(0,np.pi/2,edge*7))**2
    # A common short-time RMS for the closest portion, leave space for hits.
    n=rate//10
    m=np.cumsum(np.insert(v*v,0,0))
    rms=np.sqrt(np.max(m[n:]-m[:-n])/n)
    v*=min(.81/np.max(abs(v)),.223/rms)
    return np.pad(v,(round(.006*s),round(.012*s)))
def samples(src,speed,seq):
    return [(src,start,end,speed) for start,end in seq]
def actors():
    yield "Najin",samples(213295,.911,[(1.83,2.45),(4.31,5.05),(5.62,6.38),(9.52,10.32),
                                       (10.67,11.54),(11.78,12.76),(13.19,14.7),(15.36,16.94)])
    yield "",samples(818952,1.174,[(9.99,10.57),(15.73,16.58),(27,27.59),(17.47,18.04),
                                   (19.14,19.93),(23.63,24.46),(34.67,35.72),(36.48,37.98)])
    yield "Rabbit",[(take,0,1.72,1.147) for take in
                    (547196,547199,547195,547203,547207,547194,547187,547184)]
def write(p,a):
    wavfile.write(p,rate,(a*32766).round().astype(np.int16))
if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument('--takes',type=Path,required=True)
    parser.add_argument('--write',action='store_true')
    args=parser.parse_args()
    folder=args.takes
    out=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Reflex' if args.write else folder
    for prefix,takes in actors():
        sequence=[]
        for i,cut in enumerate(takes):
            key=prefix+("Check" if i<6 else "Heat")+str(i if i<6 else i-6)
            take=excerpt(*cut)
            assert len(take)>.15*rate and len(take)<2.3*rate
            write(out/(key+".wav"),take)
            sequence.extend([take,np.zeros(7800)])
        if not args.write:write(folder/(prefix+"Preview.wav"),np.concatenate(sequence))
        print(prefix or 'Bear',len(takes))
