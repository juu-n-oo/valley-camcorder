"""Rebuild the game shells on Windows with bpy 5.3.1, numpy and Pillow.
Run with the original zip path and an empty scratch directory argument.
A third optional argument selects one shell such as H3T. Raw assets stay outside Git.
"""
import ctypes as ct
import io
import os
import struct
import sys
import zipfile
from pathlib import Path

import bpy
import numpy as np
from PIL import Image

out = Path(__file__).resolve().parents[2] / "unity/Assets/Valley/Resources/Fleet"
sources = ['castle car 3d model (1).zip', 'castle car 3d model.zip', 'mushroom car 3d model (1).zip', 'mushroom car 3d model.zip', 'pink car house 3d model.zip', 'pink house car 3d model.zip', 'purple cartoon car 3d model.zip', 'sci-fi car 3d model.zip', 'sci-fi rover 3d model (1).zip', 'sci-fi rover 3d model.zip', 'space rover 3d model.zip', 'toy jeep 3d model.zip', 'toy tank vehicle 3d model.zip', 'toy van 3d model.zip', 'yellow cartoon car 3d model.zip']

def model(i):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.wm.fbx_import(filepath=str(Path(f'{i}.fbx').resolve()))
 parts=[m for m in bpy.context.scene.objects if m.type=='MESH']
 print(i,len(parts),[(m.name,len(m.data.polygons)) for m in parts[:3]],flush=True)
 vs=[];uvs=[];faces=[];n=0
 for obj in parts:
  m=obj.data
  if not m.uv_layers:continue
  co=np.empty((len(m.vertices),3),'f');m.vertices.foreach_get('co',co.ravel())
  mat=np.array(obj.matrix_world,dtype='f')
  co=co@mat[:3,:3].T+mat[:3,3]
  m.calc_loop_triangles();idx=np.empty((len(m.loop_triangles),3),'i')
  m.loop_triangles.foreach_get('loops',idx.ravel())
  vert=np.empty(len(m.loops),'i');m.loops.foreach_get('vertex_index',vert)
  uv=np.empty((len(vert),2),'f');m.uv_layers.active.data.foreach_get('uv',uv.ravel())
  vs.append(co);faces.append(vert[idx]+n);uvs.append(uv[idx]);n+=len(co)
 v=np.concatenate(vs);f=np.concatenate(faces);uv=np.concatenate(uvs)
 print('size',v.min(0),v.max(0),len(f),flush=True)
 v-=(v.max(0)+v.min(0))/2;v*=4/np.ptp(v,axis=0).max();v[:,2]-=v[:,2].min()
 return v,f,uv

opt=ct.CDLL(str(next(parent / "meshoptimizer.dll" for parent in Path(bpy.__file__).parents if (parent / "meshoptimizer.dll").is_file()))).meshopt_simplify
opt.restype=ct.c_size_t
opt.argtypes=[ct.c_void_p,ct.c_void_p,ct.c_size_t,ct.c_void_p,ct.c_size_t,ct.c_size_t,ct.c_size_t,ct.c_float,ct.c_uint,ct.c_void_p]
def reduce(i):
 d=np.load(f'{i}.npz')
 v=d['v'];f=d['f'];uv=d['uv']
 # Spatial clustering followed by quadric edge collapse. Preserve texture seams.
 q=np.rint((v+2)*116).astype(np.int32)
 h=q[:,0]+q[:,1]*512+q[:,2]*262144
 _,inv=np.unique(h,return_inverse=True);inv=inv.ravel().astype('i')
 v2=np.empty((inv.max()+1,3),'f')
 v2[inv]=v
 face=inv[f];a,b,c=face.T
 ok=(a!=b)&(b!=c)&(a!=c)
 face=face[ok];uv=uv[ok]
 # Retain independent UV charts at cell boundaries by grouping offset.
 points=v2[face.ravel()]
 uv=uv.reshape(-1,2)
 uv0=np.empty((len(v2),2),'f')
 uv0[face.ravel()]=uv
 seam=(abs(uv0[face.ravel()]-uv).max(1)>.013)
 key=face.ravel().astype('int64')*1000000
 key[seam]+=1+(uv[seam,0]*40).astype('i')*1000+(uv[seam,1]*40).astype('i')
 _,j,idx=np.unique(key,return_index=True,return_inverse=True)
 points=points[j].copy();uv=uv[j].copy();idx=idx.flatten().astype('u4')
 dest=np.empty_like(idx)
 n=opt(dest.ctypes.data,idx.ctypes.data,idx.size,points.ctypes.data,len(points),12,405000,.008,0,None)
 fs=dest[:n].reshape(-1,3)
 print(i,len(f),len(idx)//3,len(fs),flush=True)
 np.savez(f'detail{i}.npz',v=points,f=fs,uv=uv)
models={'H3T':(1,),'H3':(2,),'H4T':(3,),'H4':(4,),'H1':(5,),'H1T':(6,),
        'H5T':(9,),'H5':(11,),'H2T':(13,),'H2':(14,),'S5':(7,),'S4':(12,),'S3':(8,),'S7':(15,)}
# Rig stations in the normalized four-unit FBX coordinates.
# Each pair is front and rear axle, tire radius, half track width, windshield base and sill.
stations={
 1:(.86,-1.33,.353,.99,.48,.95),2:(.84,-1.27,.363,1.01,.48,.93),
 3:(1.23,-1.24,.339,.96,.24,.99),4:(1.21,-1.24,.374,.98,.24,.99),
 5:(.87,-1.34,.354,.86,.45,.91),6:(.91,-1.33,.346,.85,.47,.92),
 7:(.97,-1.22,.363,.82,.91,1.11),8:(.91,-1.28,.365,.835,.77,1.085),
 9:(.82,-1.24,.376,.95,.36,1),11:(.77,-1.11,.385,.99,.31,1.03),
 12:(1.02,-1.25,.386,.81,.63,1.295),
 13:(1.18,-1.32,.352,.89,.53,.99),14:(1.11,-1.25,.38,.91,.56,1.03),
 15:(1.10,-1.16,.373,.78,.74,1.21)
}
# Front post, centre pillar, rear post and roof edge in side elevation.
frames={7:(.688,-.28,-1.04,1.69),8:(.53,-.28,-1.02,1.55),
        12:(.56,-.3,-1.08,1.81),15:(.57,-.38,-1.01,1.69)}
def build(name,spec):
 i=spec[0]
 scout=name.startswith("S")
 track=name.endswith("T")
 d=np.load(f'detail{i}.npz')
 v=d["v"]
 f=d["f"].astype('i')
 uv=d["uv"]
 img=Image.open(f"{i}.jpg").convert("RGB")
 # Rigid basis change only, including for the rear atom emblem. Never remap the FBX height.
 pts=np.stack([-v[:,0],v[:,2],-v[:,1]],1).astype('f')
 x,y,z=pts[f].mean(1).T
 r=abs(x)
 front,rear,radius,width,wall,sill=stations[i]
 keep=np.ones(len(f),bool)
 tag=np.zeros(len(f),int)
 if track:
  keep &= ~((r>width-.27)&(z>rear-.4)&(z<front+.4)&(y<np.where((z<rear+.23)|(z>front-.23),radius*1.93,.49)))
 else:
  for j,axle in enumerate([rear,(rear+front)/2,front] if i==11 else [rear,front]):
   wheel=(r>width-.26)&((z-axle)**2+(y-radius)**2<(radius+.026)**2)
   tag[wheel]=16+j+(x[wheel]>0).astype(int)*3
 if scout:
  A,B,C,eaves=frames[i]
  # Empty interior, clear exit and sights. Keep the original curved hatch lip and door frames.
  keep &= ~((r<.618)&(z> -1.09)&(z<wall-.08)&(y>.68)&(y<eaves-.04))
  keep &= ~((r/.396)**6+((z+.62)/.405)**6<1) | (y<1.48)
  # Remove baked missiles and slack cables using the actual paint as a secondary mask.
  t=uv[f].mean(1)
  tex=np.asarray(img)
  red,green,blue=tex[((1-t[:,1])*len(tex)).astype(int)%len(tex),(t[:,0]*tex.shape[1]).astype(int)%tex.shape[1]].astype(float).T
  # The original pair sit at model-specific angles along the front fenders.
  railX,railY={7:(.963,.899),8:(.876,.91),12:(.994,1.045),15:(.876,1.04)}[i]
  barrelY=railY+(.075 if i!=8 else .052)*(1.94-z)
  missile=(z>.67)&(abs(r-railX)<.079)&(abs(y-barrelY)<.079)
  missile|=(z>1.72)&(abs(r-railX)<.094)&(abs(y-barrelY)<.105)
  missile|=(z>.72)&(z<1.16)&(abs(r-railX)<.13)&(abs(y-barrelY)<.16)&(red>green*2.1)
  tag[missile]=22+(x[missile]>0).astype(int)
  # Windshield and side glazing are independently animated. Retain the rolled metal surrounds.
  dark=(red+green+blue)<275
  glass=(y>sill+.018)&(y<eaves-.009)&dark
  tag[glass&(z>.13)&(r<.714)]=10
  for seat in range(4):
   sign=1 if seat%2 else -1
   a,b=(A,B) if seat<2 else (B,C)
   side=(x*sign>.61)&(z<a)&(z>=b)&(y>.445)&(y<eaves+.005)&(tag==0)
   tag[side]=seat+1
   tag[side&glass&(z<a-.04)&(z>b+.04)]=6+seat
   tag[side&(y>.59)&(y<1.08)&(abs(z-(a+b)/2)<.31)&(r>width+.04)]=12+seat
  tag[(y>.91)&(z>wall+.015)&((z-1.32)**2+r**2<.469**2)]=11
 else:
  keep &= ~((r<.664)&(y>1.02)&(y<1.705)&(z>-.34)&(z<wall+.065))
  keep &= ~((z>wall)&(y>sill)&(y<1.565)&((r<.755)|(z>wall+.235)))
  # The castle's raised lamps are split from the bonnet, then driven by the pop-up hinge.
  if name.startswith('H3'):
   lamp=(r>.51)&(r<.983)&(z>1.48)&(y>.635)
   tag[lamp]=24+(x[lamp]>0).astype(int)
  tag[(x<-.55)&(z> -1.33)&(z<-.35)&(y>.79)&(y<1.93)&(tag==0)]=1
 if name[:2] in ['S7','S3','H1','H2']:
  tag[(z<-1.58)&(y>.57)&(y<1.11)&(r<.64)]=5
 # Use the original lens surfaces directly as individually switchable material zones.
 beamX,beamY={1:(.76,.788),2:(.76,.788),3:(.62,.865),4:(.62,.865),5:(.68,.652),6:(.68,.652),7:(.615,.773),8:(.63,.72),9:(.734,.688),11:(.734,.688),12:(.69,.805),13:(.704,.805),14:(.704,.805),15:(.62,.819)}[i]
 frontLens=(z>(1.365 if scout else 1.52))&(((r-beamX)/.144)**2+((y-beamY)/.085)**2<1)
 rearLens=(z<-1.68)&(((r-.749)/.131)**2+((y-(.76 if scout else .677))/.091)**2<1)
 indicator=(abs(z)>1.50)&(((r-(.74 if scout else .825))/.086)**2+((y-.518)/.047)**2<1)
 backup=(z<-1.59)&(((r-.61)/.091)**2+((y-.53)/.048)**2<1)
 tag[frontLens&((tag==0)|(tag==24)|(tag==25))]=26+(x[frontLens&((tag==0)|(tag==24)|(tag==25))]>0).astype(int)
 tag[rearLens&(tag==0)]=28
 tag[backup&(tag==0)]=29
 tag[indicator&(tag==0)]=30+(x[indicator&(tag==0)]>0).astype(int)
 buf=io.BytesIO()
 img.thumbnail((2048,2048))
 img.save(buf,format='JPEG',quality=94)
 with (out/(name+'.bytes')).open('wb') as file:
  file.write(struct.pack('<i',buf.tell()));file.write(buf.getvalue())
  file.write(struct.pack('<10f',*stations[i],*frames.get(i,(0,0,0,0))))
  for group in range(32):
   tri=f[(group==tag)&keep]
   ids,idx=np.unique(tri.ravel(),return_inverse=True)
   file.write(struct.pack('<ii',len(ids),len(idx)))
   if len(ids):
    data=np.column_stack([pts[ids],uv[ids]]).astype('<f4')
    assert np.isfinite(data).all()
    file.write(data.tobytes());file.write(idx.astype('<u4').tobytes())
 print(name,len(f),sum(keep),flush=True)

def main():
 archive = Path(sys.argv[1]).resolve()
 scratch = Path(sys.argv[2]).resolve()
 scratch.mkdir(parents=True, exist_ok=False)
 out.mkdir(parents=True, exist_ok=True)
 os.chdir(scratch)
 with zipfile.ZipFile(archive) as bundle:
  for name in ([sys.argv[3]] if len(sys.argv)>3 else models):
   i = models[name][0]
   source = next(n for n in bundle.namelist() if Path(n).name==sources[i-1])
   with zipfile.ZipFile(io.BytesIO(bundle.read(source))) as raw:
    for suffix, ext in [(".fbx","fbx"), ("_basecolor.jpg","jpg")]:
     Path(f"{i}.{ext}").write_bytes(raw.read(next(n for n in raw.namelist() if n.lower().endswith(suffix))))
   v,f,uv = model(i)
   np.savez(f"{i}.npz",v=v,f=f,uv=uv)
   del v,f,uv
   reduce(i)
   build(name,models[name])

if __name__=="__main__":
 main()
