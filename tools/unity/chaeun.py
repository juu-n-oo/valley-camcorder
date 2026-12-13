"""Build the Chaeun courtyard in background Blender."""
from pathlib import Path
from math import tau, sin, cos
import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
from heritage_mesh import repo, box, beam, begin, finish, bundle, gzip

begin(2)
# Photo references 25-28. Low enclosure, four stairs and a hollow first storey.
granite = (145, 144, 139)
edge = (164, 162, 154)
shadow = (113, 112, 109)
box(0, 0, -.19, 4.3, 4.3, .54, shadow)
box(0, 0, .1, 4.36, 4.36, .14, granite)
for sign in (-1, 1):
    for i in range(-4, 5):
        box(i*.51, sign*2.04, .45, .126, .126, .62, granite)
        if abs(i)<4:
            box(sign*2.04, i*.51, .45, .126, .126, .62, granite)
        for z in (.3, .6):
            if i==0:
                box(0, sign*2.04, z, 4.08, .083, .085, edge)
                box(sign*2.04, 0, z, .083, 4.08, .085, edge)
    for i in range(7):
        r = 1.56-i*.134
        h = .142*(i+1)
        box(0, sign*r, .16+h/2, .7, .14, h, granite)
        box(sign*r, 0, .16+h/2, .14, .7, h, granite)
    for j in (-1, 1):
        beam((j*.39, sign*1.68, .28),(j*.39, sign*.72, 1.21), .075, edge, 4)
        beam((sign*1.68, j*.39, .28),(sign*.72, j*.39, 1.21), .075, edge, 4)
        box(sign*.47, j*.47, 1.75, .26, .26, 1.13, granite)
box(0,0,.66,1.36,1.36,1,shadow)
box(0,0,1.17,1.55,1.55,.13,edge)
box(0,0,1.76,.32,.32,1.12,shadow)
box(0,0,2.31,1.44,1.44,.14,granite)
box(0,0,2.42,1.91,1.91,.09,edge)
box(0,0,2.51,2.12,2.12,.09,granite)
for i in range(3):
    z = 2.55+i*.455
    r = .68-i*.117
    beam((0,0,z),(0,0,z+.45),r*.62,shadow,8)
    for j in range(8):
        a = j*tau/8
        x,y = cos(a)*r,sin(a)*r
        beam((x,y,z),(x,y,z+.39),.047,edge)
        for h in (.08,.26):
            beam((x,y,z+h),(cos(a+tau/8)*r,sin(a+tau/8)*r,z+h),.024,granite)
    beam((0,0,z+.36),(0,0,z+.46),r+.10,edge,8)
for i in range(7):
    z=3.9+i*.133
    beam((0,0,z),(0,0,z+.14),.12-i*.009,granite)
    beam((0,0,z),(0,0,z+.062),.23-i*.022,edge,12)
finish(0, 'Chaeun courtyard stone pagoda')

# Daeungjeon facade, local origin at the existing hall floor (photos 29-34).
jade = (36, 106, 82)
turquoise = (45, 128, 116)
vermilion = (139, 52, 34)
navy = (33, 52, 69)
ochre = (163, 126, 57)
ivory = (171, 160, 132)


def disc(x, y, z, r, color):
    beam((x, y, z), (x, y-.012, z), r, color, 12)


for x in (-4.45, -1.45, 1.45, 4.45):
    beam((x,-3.18,0), (x,-3.18,2.34), .157, vermilion, 16)
    for i, color in enumerate((jade, turquoise, vermilion, jade)):
        box(x,-3.27,2.21+i*.114,.398+i*.165,.54+i*.212,.105,color)
        disc(x,-3.55-i*.106,2.21+i*.114,.046,ochre)
for z, d, color in ((2.25,.071,jade),(2.31,.039,ivory),(2.36,.062,navy),(2.425,.067,vermilion)):
    box(0,-3.35,z,9.19,.16,d,color)
for i in range(-21,22):
    x=i*.211
    disc(x,-3.44,2.36,.038,turquoise)
    disc(x,-3.455,2.36,.016,ivory)
for i in range(-24,25):
    x=i*.218
    z=2.727+.255*(abs(x)/5.24)**4
    beam((x,-3.36,z+.12),(x,-4.088,z),.082,jade if i%2 else turquoise)
    disc(x,-4.09,z,.073,navy)
    disc(x,-4.106,z,.057,ochre)
    disc(x,-4.122,z,.034,vermilion)
    disc(x,-4.138,z,.017,ivory)
for side in (-1,1):
    for n in range(4):
        x=side*(1.04+n*.944)
        for i in range(3):
            box(x,-3.58-i*.088,2.408+.095*i,.31+i*.144,.54,.081,(navy,jade,vermilion)[i])
        for i in range(6):
            a=i*tau/6
            disc(x+cos(a)*.062,-4.038,2.516+sin(a)*.062,.033,turquoise)
        disc(x,-4.055,2.516,.04,ivory)
# A hanging wooden percussion block, curved handle and suspended striker.
x,y,z=1.45,-3.42,1.47
beam((x,y,1.66),(x,-3.3,1.91),.009,navy)
for i in range(15):
    def loop(j):
        return (x+.086*cos(j*tau/15),y,z+.129+.085*sin(j*tau/15))
    beam(loop(i),loop(i+1),.022,(108,61,34))
for i in range(10):
    beam((x,y,z-.111+i*.022),(x,y,z-.089+i*.022),
         .114*max(.175,1-((i-4.5)/5)**2)**.5,(121,68,35),16)
beam((x+.075,y,1.62),(x-.092,y,1.94),.012,ochre)
beam((x-.092,y,1.94),(x-.108,y,1.97),.028,(118,64,33))
finish(1, 'Painted rafters and moktak')

out = repo/'unity/Assets/Valley/Resources/Chaeun.valleymesh'
out.write_bytes(gzip.compress(bundle,mtime=0))
