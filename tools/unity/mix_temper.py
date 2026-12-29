"""Vocal gestures for the three performers. See CAST.md for credits.

Use --takes for the folder containing each read<ID>.wav, mono PCM16 at
32000 Hz, decoded from the credited high quality audio. Outputs are written
to that folder by default. --write installs the selections as game clips.
"""
import argparse
from pathlib import Path
import numpy as np
from scipy import signal
import mix_cast as v

rate=v.rate

def read(src,a,b,p=1,level=1):
    x=v.excerpt(src,a,b,p)
    # Keep air movement and actor timing. Control sibilant peaks and the
    # breathy mic noise separately, without chopping gaps between syllables.
    top={213294:5400,213292:7850,418368:8800}.get(src,9240)
    x=signal.sosfiltfilt(signal.butter(2,top,fs=rate,output="sos"),x)
    return level*x

def sequence(x,rest,y):
    return np.concatenate([x,np.zeros(round(rate*rest)),y])

def cast():
    # Two different takes for each gesture. 0 imminent danger, 1 surviving
    # a blast, 2 pushing back, 3 a close call after a series of hard hits.
    def n(a,b,l=1):return read(213292,a,b,.932,l)
    def air(a,b,l=.72):return read(213293,a,b,.956,l)
    def wind(a,b,l=.74):return read(213289,a,b,.927,l)
    def bear(a,b,l=1):return read(476898,a,b,1.075,l)
    def hare(a,b,l=1):return read(418368,a,b,1.198,l)
    yield "Najin",[
        sequence(n(.032,.459),.08,wind(18.34,19.72,.53)),
        n(5.05,6.09),
        sequence(n(.91,1.59),.062,air(3.17,4.71,.7)),
        sequence(n(6.69,7.38),.119,wind(13.62,15.8,.73)),
        wind(11.89,13.41,.84),
        sequence(air(1.19,2.048,.59),.086,wind(20.55,22.05,.61)),
        sequence(air(.002,1.24,.85),.024,wind(16.04,17.91,.82)),
        sequence(n(2.05,3.12,.89),.133,air(8.89,10.76,.65)),
    ]
    yield "Bear",[
        bear(7.85,8.54),
        bear(9.85,10.56),
        sequence(bear(27.19,27.61),.072,bear(14.15,15.31,.73)),
        sequence(bear(28.03,28.71),.041,bear(11.61,13.01,.78)),
        bear(19.12,20.95,.93),
        bear(21.86,23.34,.89),
        bear(34.88,36.86,.88),
        bear(76.03,77.94,.7),
    ]
    yield "Rabbit",[
        hare(2.056,2.87,.96),
        hare(7.2,8.07,.95),
        sequence(read(476898,29.13,29.70,1.17,.89),.033,read(476898,16.47,17.75,1.154,.69)),
        sequence(hare(8.45,9.62,.77),.067,read(476898,30.73,31.46,1.173,.72)),
        hare(4.55,5.56),
        hare(3.06,3.83),
        sequence(read(476898,31.95,32.69,1.143,.84),.018,read(476898,74.99,75.82,1.14,.59)),
        read(476898,38.87,40.93,1.165,.76),
    ]
    # Shorter releases trailing the cries give a perceptible catch of
    # breath. The two old clips were held notes at the same intensity.
    yield "NajinHeat",[
        sequence(read(213294,.129,1.019,.902,.84),.082,air(2.23,2.898,.45)),
        sequence(read(213294,1.53,2.64,.926,.92),.09,wind(16.08,17.12,.49)),
    ]

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--takes',type=Path,required=True)
    parser.add_argument('--write',action='store_true')
    args=parser.parse_args()
    v.folder=args.takes
    dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Reflex' if args.write else args.takes
    for part,takes in cast():
        review=[]
        for i,cue in enumerate(takes):
            assert len(cue)>.20*rate and len(cue)<4.3*rate
            peak=np.max(np.abs(cue))
            assert np.isfinite(peak) and peak>.15
            cue*=min(.882/peak,1)
            name=part+('' if part.endswith("Heat") else "Cue")+str(i)
            v.write(dest/(name+".wav"),cue)
            review.extend([cue,np.zeros(rate//4)])
        if not args.write:v.write(args.takes/(part+'Session.wav'),np.concatenate(review))
        print(part,len(takes),'length',round(sum(map(len,takes))/rate,2))
