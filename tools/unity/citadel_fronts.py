"""Distant combat in the Gyejoksanseong panorama. Run from Blender.
The effects are fictional. No roads, spawn markers or gameplay targets.
Arguments after -- are survey work, Citadel resources and output directory.
"""
from pathlib import Path
import gzip, json, math, struct, sys
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_geometry import Part
import numpy as np
from math import sin,cos,pi

work,assets,out=map(Path,sys.argv[sys.argv.index('--')+1:])
out.mkdir(exist_ok=True,parents=True)
with np.load(work/'ridge.npz') as field:
    cover=field['cover']

# Survey the exported triangles, not the higher resolution pre-bake DEM.
info=json.loads((assets/'Layout.json').read_text(encoding='utf-8-sig'))
ground={c['id'] for c in info['chunks'] if c['kind']=='relief'}
dt=np.dtype([('p','<f4',3),('n','<i2',3),('t','<f4',2),('rgb','3u1')])
tri=[]
with gzip.open(assets/'Panorama.valleymesh') as g:
    sig,count=struct.unpack('<4si',g.read(8))
    assert sig==b'VCM1'
    for _ in range(count):
        idx,sub,a,b,w=struct.unpack('<iiiii',g.read(20))
        raw=g.read(a*dt.itemsize);topology=g.read(b*w)
        if idx not in ground:continue
        vert=np.frombuffer(raw,dt)['p']*np.array([1.,1.,-1.])
        face=np.frombuffer(topology,'<u2' if w==2 else '<i4').reshape(-1,3)
        xyz=vert[face]
        d=np.max(abs(xyz[:,:,[0,2]]),axis=(1,2))
        if len(d):tri.append(xyz[(d>930)&(d<6800)])
abc=np.concatenate(tri)
a,b,c=abc.transpose(1,0,2)
u=b-a;v=c-a
det=u[:,0]*v[:,2]-u[:,2]*v[:,0]
assert np.all(abs(det)>1e-6)
def anchor(x,z):
    rx=x-a[:,0];rz=z-a[:,2]
    t=(rx*v[:,2]-rz*v[:,0])/det
    s=(rz*u[:,0]-rx*u[:,2])/det
    match=np.where((t>=-1e-6)&(s>=-1e-6)&(t+s<=1.000001))[0]
    assert len(match)>0,(x,z)
    i=match[0]
    return round(a[i,1]+t[i]*u[i,1]+s[i]*v[i,1],3)

# Spread the plume groups between compass sectors. Smaller sources follow
# individual elevations along the forest line instead of a common plane.
sources=[]
def add(x,z,mode,size):
    land=int(cover[1024+round(x/8),1024+round(z/8)])
    assert land!=80 and math.hypot(x,z)>1070
    if mode==0:assert land==50
    if mode in (1,2):assert land==10
    y=anchor(x,z)
    sources.append(dict(x=x,y=y,z=z,kind=mode,extent=size))
    print('FRONT',mode,x,y,z,size,land)

for x,z,h in [(-2738,-4741,712),(-3869,1037,534),(2408,2408,429),(4084,-4084,612)]:
    add(x,z,0,h)
for x,z,h,scale,angle in [(1811,-485,271,1.04,1.22),(-713,-1234,313,.87,-.53),(-470,1753,217,.72,.21)]:
    add(x,z,1,h)
    for i,n in enumerate([-3,-2,-1,0,1,2,3]):
        dx=cos(angle)*n*36*scale
        dz=sin(angle)*n*36*scale
        size=scale*[22,34,44,31,53,29,17][i]
        add(round(x+dx),round(z+dz),2,round(size,1))
for x,z,h in [(-3161,3161,1040),(-2738,-4741,1250),(4084,-4084,1150),
              (2057,551,702),(-4230,0,933),(-470,1753,631)]:
    add(x,z,3,h)
for x,z,h in [(-4230,0,111),(-1530,0,48),(1950,0,65),(-3161,3161,95),
              (2408,2408,88),(-3869,1037,97),(4084,-4084,136),(-2738,-4741,145),
              (2057,551,51),(-470,1753,44),(-713,-1234,54)]:
    add(x,z,4,h)
(out/'Fronts.json').write_text(json.dumps(dict(anchors=sources),indent=2)+'\n',encoding='utf-8')

# Blender supplies the ray integration domain, a smooth segmented tail
# with thickness on both axes and a bank of curved aerial ember paths.
domain=Part('Advection volume')
domain.box('ffffff',0,0,0,2,2,2)
trail=Part('Rocket wake')
def tube(part,centre,width,rings,sides,phase):
    for j in range(rings):
        t=j/rings;r=(j+1)/rings
        def corner(f,q):
            x,y,z=centre(f);theta=q*2*pi/sides;w=width(f)
            return x+w*cos(theta),y,z+w*sin(theta)
        for k in range(sides):
            pts=[corner(t,k),corner(r,k),corner(r,k+1),corner(t,k+1)]
            part.face(pts,'ffffff',[(t,phase),(r,phase),(r,phase),(t,phase)])
tube(trail,lambda t:(0,t,0),lambda t:1.,90,9,.5)
sparks=Part('Aerial burst streaks')
rng=np.random.default_rng(42132)
for i in range(25):
    vec=rng.normal(size=3)
    vec=vec/np.linalg.norm(vec)*rng.uniform(.45,1.18)
    phase=float(rng.random())
    def centre(t):
        return (vec[0]*t,vec[1]*t-.3*t*t,vec[2]*t)
    tube(sparks,centre,lambda t:.013*(1-.78*t),7,4,phase)
with (out/'Advection.valleymesh').open('wb') as f,gzip.GzipFile(fileobj=f,mode='wb',filename='',mtime=0) as g:
    g.write(struct.pack('<4si',b'VCM1',3))
    for i,p in enumerate((domain,trail,sparks)):
        print('DCC',p.name,p.write(g,i))

# Two different periodic 3D fields. Linear RG bytes are compressed by the
# game archive. Smooth interpolation at coarse scales avoids voxel bands.
def layer(n):
    vol=rng.normal(0,1,(n,n,n)).astype('f')
    t=np.arange(64,dtype='f')*(n/64)
    iv=t.astype(int)
    f=t-iv
    f=f*f*(3-2*f)
    for axis in range(3):
        m=f.reshape(tuple(64 if i==axis else 1 for i in range(3)))
        vol=np.take(vol,iv,axis)*(1-m)+np.take(vol,(iv+1)%n,axis)*m
    return vol
a=layer(5)+.56*layer(11)+.31*layer(23)+.17*layer(48)
b=layer(7)+.54*layer(14)+.35*layer(29)+.19*layer(58)
field=np.stack([a,b],axis=-1)
field=field/field.std(axis=(0,1,2))*.191+.5
noise=np.rint(255*np.clip(field,0,1)).astype('u1')
noise.tofile(out/'Eddies.bytes')
print('FAR FIELD',len(sources),'anchors',len(abc),'terrain triangles',noise.shape)
