"""Read final importer bytes after the axis/winding conversion, including LOD."""
import sys,gzip,struct
from pathlib import Path
import numpy as np
path=Path(sys.argv[1])
bundle={}
with gzip.open(path/'Viking.valleymesh','rb') as g:
 tag,n=struct.unpack("<4si",g.read(8))
 assert tag==b'VCM1'
 for _ in range(n):
  i,material,length,count,w=struct.unpack("<iiiii",g.read(20))
  assert i not in bundle and count>0
  blob=np.frombuffer(g.read(29*length),np.dtype([('p','<f4',3),('n','<i2',3),('t','<f4',2),('rgb','3u1')]))
  f=np.frombuffer(g.read(w*count),'<u2' if w==2 else '<i4').reshape(-1,3)[:,[0,2,1]]
  v=blob['p']*np.array([1,1,-1])
  assert np.isfinite(v).all() and f.min()>=0 and f.max()<len(v)
  bundle[i]=(v,f,blob)
  a=v[f]
  crosses=np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0])
  vn=blob['n'].astype(float)*[1,1,-1]
  pos=np.einsum('ij,ij->i',crosses,vn[f].mean(1))
  if min(pos)<-.001 or i in [0,1,3,4,7,8,10,11,12,23,24,42,43]:print(i,len(f),'min',v.min(0).round(2),'max',v.max(0).round(2),'reverse',sum(pos<-.001))
 assert not g.read(1)
def uphit(ids,x,z,lo,hi):
 for i in ids:
  v,f,_=bundle[i]
  a=v[f]
  a=a[(a[:,:,0].min(1)<=x)&(a[:,:,0].max(1)>=x)&(a[:,:,2].min(1)<=z)&(a[:,:,2].max(1)>=z)]
  if not len(a):continue
  d=a[:,1]-a[:,0];e=a[:,2]-a[:,0];delta=[x,0,z]-a[:,0]
  cross=lambda u,w:u[:,0]*w[:,2]-u[:,2]*w[:,0]
  den=cross(d,e)
  with np.errstate(divide='ignore',invalid='ignore'):
   u=cross(delta,e)/den;t=cross(d,delta)/den
   y=a[:,0,1]+d[:,1]*u+e[:,1]*t
   found=y[(u>=-.00001)&(t>=-.00001)&(u+t<=1.00001)&(y>lo)&(y<hi)]
  if len(found):return i,found.round(3)
for base in [0,20]:
 for kind in [3,4]:
  for x,z in [(0,0),(.35,0),(-.97,0),(0,.97),(.757,-.57)]:
   assert not uphit([base+kind,base+6,base+5],x,z,5.687,10.18),(kind,x,z)
  assert uphit([base+kind],0,.49,10.2,19)
  # One muzzle runs along the exact centreline and ends in an open bore.
  tip=bundle[base+11][0]
  assert tip[:,2].max()>2.87 and np.max(abs(tip[:,:2].max(0)+tip[:,:2].min(0)))<.012
  nose=bundle[base+9][0]
  assert np.max(abs(nose[:,:2].max(0)+nose[:,:2].min(0)))<.012 and np.max(np.linalg.norm(nose[:,:2],axis=1))<.41
  print('Throat clear',base+kind,'flue=5.69..10.18')
for k in [1,43]:
 for d in [1,-1]:
  for x in [0,.415,-.415]:
   assert not uphit([k],x,d*4.2,-1,1.0),(k,d,x)
   for j in range(14):
    h=-2.38+(j+1)*.17
    t=uphit([k],x,d*(3.12+.24*(j+.5)),h-.008,h+.014)
    assert t,(k,d,x,j)
 for j in [-5.2,5.2,3.732,-3.732,-2,2]:
  for x in [-2.2,2.2]:assert uphit([k],x,j,-.06,.013),(k,x,j)

# A triangle that touches any point of the central burner passage
# must first have overlapping AABBs. This also rejects a triangle
# covering only the gap between adjacent vertical test rays.
for i in (3,4,5,6,23,24,25,26,41):
 v,f,b=bundle[i]
 a=v[f]
 overlap=(a.max(1)>[-.70,5.687,-.70]).all(1)&(a.min(1)<[.70,10.18,.70]).all(1)
 assert not overlap.any(),('blocked throat',i,int(overlap.sum()))
print("Full throat clear near/far and stays, width=1.40 y=5.687..10.18")

# In the packed UVs, tag 1 is metal. Only the two eyes, nose and
# (on the rabbit) smile above the collar use this dark fitting.
# Check exported vertices in both LODs, after Unity's axis conversion.
for i in (3,4,23,24):
 v,f,b=bundle[i]
 tags=(b['t'][:,0]/4).astype(int)
 features=(tags==1)&(b['rgb'].max(1)<60)&(v[:,1]>9)
 face=v[features]
 assert len(face) and face[:,2].min()>4,('rear face',i)
 x=face[:,0]
 assert (x< -1.32).any() and (x>1.32).any() and (np.abs(x)<1).any(),('face gaps',i)
 # The plume is a separate moving mesh. A welded flame must not
 # reappear when changing from a near to a distant envelope.
 assert not (tags==8).any(),('baked flame',i)
print("Forward-only features checked on both near and distant heads")

print("PASS 2 envelopes x 2 LODs, 1 lens and bore, 168 stair samples, 24 walk pads")
