"""Build the Chaeun courtyard in background Blender."""
from pathlib import Path
from math import tau, sin, cos
import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
from heritage_mesh import repo, box, beam, begin, finish, bundle, gzip

begin(1)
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

out = repo/'unity/Assets/Valley/Resources/Chaeun.valleymesh'
out.write_bytes(gzip.compress(bundle,mtime=0))
