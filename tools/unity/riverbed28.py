"""Blender 5.3 · submerged rock groups and gravel (slides 67-71)."""
import sys, random
from pathlib import Path
from math import sin,cos,tau
sys.path.insert(0,str(Path(__file__).parent))
from heritage_mesh import begin,face,beam,finish,bundle,repo,gzip,V,bpy
rng=random.Random(2867)
R=rng.uniform
def shade(c,k):
    return tuple(min(235,round(a*k)) for a in c)
def slab(x,y,z,w,d,h,c,angular=False):
    large=w>.5
    n=23 if large else 9
    a=R(0,tau)
    outline=[]
    for i in range(n):
        t=a+i*tau/n
        k=1+.095*sin(t*3+a)+.077*cos(5*t-a)+R(-.028,.028)
        outline.append((cos(t)*w*k,sin(t)*d*k,R(-.041,.041)))
    last=[]
    profile=[(.67,-.64),(.92,-.31),(1,-.066),(.981,.096),(.914,.22),
             (.776,.343),(.594,.41),(.403,.464),(.213,.485),(.082,.49)]
    for scale,v in (profile if large else [(.73,-.61),(1,-.044),(.84,.26),(.49,.413),(.18,.467)]):
        ring=[(x+u*scale+v*w*.24,y+b*scale,z+(v+e*scale)*h+.127*u*scale+.036*b) for u,b,e in outline]
        if last:
            for j in range(n):
                face((last[j-1],last[j],ring[j],ring[j-1]),shade(c,R(.965,1.034)))
        else:face(ring[::-1],c)
        last=ring
    face(last,c)
begin(8)
for k in range(8):
    # Embed the skirt below the local tangent plane. Keep the large and
    # pebble clusters separate to avoid collision on loose gravel.
    large=k<4
    if large:
        slab(0,0,.015,.86,.65,.96,(114,109,96),k%2==0)
    for j in range(18 if large else 26):
        a=j*2.399
        r=R(.64,1.17) if large else R(.06,1.05)
        w=R(.14,.31) if large else R(.036,.167)
        c=rng.choice([(139,125,99),(98,99,92),(89,102,61),(123,119,92),(137,135,122),(97,82,70)])
        slab(r*cos(a),.79*r*sin(a),-.008,w,w*R(.52,.94),w*R(.89,1.57),c,j%5==0)
    finish(k,'Submerged granite %02d'%k)
out=repo/'unity/Assets/Valley/Resources/ValleyMap/Riverbed28.valleymesh'
out.write_bytes(gzip.compress(bundle,mtime=0))
if '--' in sys.argv:bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[sys.argv.index('--')+1]).resolve()))
