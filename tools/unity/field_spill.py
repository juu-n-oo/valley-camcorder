"""Blender source for a torn flex lead and the two layers of an
overflow. Measured from the lodging front plane and the existing service
assemblies. The tear, interiors and spray paths are art direction.
"""
from block_geometry import *
from random import Random
out=U.parent/'FieldCourse'/'Flow.valleymesh'
tube=Part('Sheared ferrule')
# Service transform relative to the tank socket. The crimp and torn edge
# are separate outer/inner rings, leaving a dark recess.
points=[(0,0,0),(.026,.004,-.004),(.088,.022,-.019),(.169,.024,-.036),
        (.223,.018,-.049),(.267,.015,-.077),(.311,.003,-.111),(.339,-.017,-.145),(.355,-.038,-.175)]
def ring(w,r,n=24):
    along=w.normalized()
    side=along.cross(Vector((0,1,0))).normalized()
    up=along.cross(side)
    return [(side*cos(pi*2*j/n)+up*sin(pi*2*j/n))*r for j in range(n)]
def stitch(p,b,c):
    for j in range(len(p)):
        tube.face((p[j-1],p[j],b[j],b[j-1]),c)
last=None
for i,q in enumerate(points):
    center=Vector(q)
    direct=(Vector(points[min(i+1,len(points)-1)])-Vector(points[max(0,i-1)])).normalized()
    track=[p+center for p in ring(direct,.0195)]
    if last:stitch(last,track,'8a876c')
    last=track
for h,r,c in [(-.002,.022,'5a5136'),(.005,.026,'ba9d5e'),(.036,.026,'ac8c53'),
              (.038,.019,'836b42'),(.046,.019,'9a967d'),(.056,.018,'a9a397'),(.056,.013,'5d5346'),
              (.046,.013,'221e13'),(.023,.013,'181617')]:
    track=[p+center+direct*(h+(.0027*sin(15*j+.42) if h==.056 else 0.))
           for j,p in enumerate(ring(direct,r))]
    stitch(last,track,c)
    last=track
for j in range(1,23):tube.face([last[0],last[j],last[j+1]],'131416')
tube.rod('544936',points[0],points[1],.029,n=6)
tube.rod('bd9b61',points[1],(.052,.011,-.01),.026,n=16)
for d in (.008,.018,.029):
    tube.rod('7d6747',center+direct*d,center+direct*(d+.0032),.0269,n=24)

def cascade():
    p=Part('Overflow curtain')
    rng=Random(1803)
    # t is proportional to time along the path. Only the vertical
    # dimension scales with the actual drop to the next support.
    def run(a,b,v,phase,weight,cols):
        def location(i,j):
            u=i/cols
            t=(j-3)/21
            x=a+(b-a)*u
            drop=max(0,t)**2
            drift=x*(1-.23*max(t,0))+.037*max(t,0)*sin(phase+3*t)
            arc=-(.09+t*v)+.014*sin(phase+8*x)+.027*max(t,0)*sin(5*x-2*t)
            attenuation=weight*(.88+.09*sin(7*x+phase))
            return ((drift,-drop,arc),(x+.5,t),shade('e2f0f8',attenuation))
        for i in range(cols):
            for j in range(24):
                pts=[location(u,k)for u,k in [(i,j),(i+1,j),(i+1,j+1),(i,j+1)]]
                p.face([part[0]for part in pts],pts[0][2],[part[1]for part in pts])
    run(-.475,.475,.735,1,.92,14)
    for j in range(18):
        x=(j+.3)/18-.5
        run(x,x+rng.uniform(.011,.063),rng.uniform(.38,.855),rng.random()*pi*2,rng.uniform(.62,1.2),1)
    return p

with out.open('wb') as disk,gzip.GzipFile(fileobj=disk,mode='wb',mtime=0,filename='') as target:
    target.write(struct.pack('<4si',b'VCM1',2))
    for i,p in enumerate([tube,cascade()]):print(p.name,p.write(target,i))
