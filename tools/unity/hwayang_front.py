"""Supplementary Blender meshes for Hwayang. Run with Blender -b -P."""
from pathlib import Path
import sys, math, random
sys.path.insert(0,str(Path(__file__).resolve().parent))
from heritage_mesh import begin,box,beam,face,finish,repo,bundle,gzip
r=random.Random(531)
begin(6)
def stone(x,y,z,w,d,h,n,base):
    ring=None
    shape=[r.uniform(.85,1.12) for i in range(n)]
    for k,(level,span) in enumerate([(-.55,.68),(-.28,1),(.18,.96),(.39,.86),(.49,.61),(.53,.27)]):
        loop=[]
        for i in range(n):
            a=i*math.tau/n
            m=span*shape[i]*r.uniform(.94,1.05)
            loop.append((x+w*(math.cos(a)*m*.5+.11*level),y+d*math.sin(a)*m*.5,z+h*(level+r.uniform(-.052,.052))))
        if ring:
            for i in range(n):
                tint=base+int(8*level)+r.randrange(-4,5)
                face([ring[i-1],ring[i],loop[i],loop[i-1]],(tint,tint-2,tint-8))
        else:face(loop[::-1],(72,69,63))
        ring=loop
    face(ring,(base+5,base+3,base-3))
for i in range(3):
    stone(0,0,0,2.95,1.95,1.75,19+i,140+i*7)
    stone(1,.42,-.43,1.45,1.16,.87,13,121)
    finish(i,'Granite cluster '+str(i),.82, indexed=True)
stone(0,0,0,13,7.6,2.27,35,175)
stone(3.61,1.25,-.22,7.9,5,1.84,22,152)
stone(-4.88,.78,-.38,5.1,4.4,1.22,19,146)
finish(3,'Amseojae jointed shelf',.68,indexed=True)
# Green and red painted rafters with chrysanthemum ends, fired tiles and brass bosses.
for j in range(25):
    x=(j-12)*.318
    beam((x,-1.64,2.784),(x,-2.296,2.675),.077,(44,88,73),12)
    for y in [-1.85,-2.06,-2.19]:
        z=2.675+(.166*(y+2.296))
        beam((x,y,z),(x,y-.042,z-.007),.081,(173,76,46),12)
    for k in range(6):
        a=k*math.tau/6
        u=x+.041*math.cos(a);v=2.675+.041*math.sin(a)
        beam((u,-2.316,v),(u,-2.328,v),.015,(222,204,155),7)
    beam((x,-2.31,2.675),(x,-2.334,2.675),.02,(135,63,36),10)
    z=2.845+.19*(abs(x)/3.82)**3
    beam((x,-2.43,z),(x,-1.12,z+.49),.092,(60,65,73),12)
    beam((x,-2.44,z),(x,-2.46,z),.075,(147,141,125),12)
for side in [-1,1]:
    for i in range(12):
        x=side*(1.61+i*.173)
        box(x,-1.614,1.15,.165,.026,2.11,(r.randrange(93,120),39,30))
    for y in [-1.81,-1.89]:
        beam((side*1.91,y,1.16),(side*1.91,y-.06,1.16),.067,(133,99,54))
finish(4,'Yangchumun painted eaves',0,indexed=True)
for k in range(5):
    for i in range(9):
        stone((i-4)*.52+r.uniform(-.04,.04),k*.44,0,.53,.45,.095,9,r.randrange(87,136))
finish(5,'Worn flagstones',.52,indexed=True)
(repo/'unity/Assets/Valley/Resources/HwayangFront.valleymesh').write_bytes(gzip.compress(bundle,mtime=0))