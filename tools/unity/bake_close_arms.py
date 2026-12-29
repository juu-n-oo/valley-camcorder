"""High-detail Blender close meshes built from the provided source archives.
The distant silhouettes and mechanism axes use the companion low-detail
bake. With a separate cache no game file is touched until the visual audit.
Invoke once per selected model in the scene's existing Python+bpy runtime.
"""
from pathlib import Path
import zipfile,sys,shutil,os,ctypes as ct
# Usage: python bake_close_arms.py D:/ZULY00-Workspace/_work/tripo/focus168 deagle
# Install bpy, numpy, Pillow and bpy/meshoptimizer.dll in the sibling lib directory.
base=Path(sys.argv[1]).resolve()
base.mkdir(parents=True,exist_ok=True)
sys.path.insert(0,str(base.parent/'lib'))
os.chdir(base)
import bpy,numpy as np
from PIL import Image
lib=ct.CDLL(str(base.parent/'lib/bpy/meshoptimizer.dll'))
P,S=ct.c_void_p,ct.c_size_t
opt=lib.meshopt_simplifyWithAttributes
opt.restype=S
opt.argtypes=[P,P,S,P,S,S,P,S,P,S,P,S,ct.c_float,ct.c_uint,P]
class Stream(ct.Structure):
 _fields_=[('data',P),('size',S),('stride',S)]
remap=lib.meshopt_generateVertexRemapMulti
remap.restype=S
remap.argtypes=[P,P,S,S,P,S]
def bake(k):
 if Path(k+'.npz').exists():return
 with zipfile.ZipFile(Path.home()/'Downloads'/(k+'.zip')) as z:
  for n in z.namelist():
   if n.lower().endswith('.fbx'):
    with z.open(n) as a,open('active.fbx','wb') as b:shutil.copyfileobj(a,b)
   for suffix,name in (('basecolor',''),('normal','_normal'),('metallic','_metal'),('roughness','_rough')):
    if (suffix+'.jpg') in n.lower():
     with z.open(n) as a,open(k+name+'.jpg','wb') as b:shutil.copyfileobj(a,b)
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.wm.fbx_import(filepath=str(base/'active.fbx'))
 o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
 m=o.data
 v=np.empty((len(m.vertices),3),'f');m.vertices.foreach_get("co",v.ravel())
 mat=np.array(o.matrix_world,dtype='f')
 v=v@mat[:3,:3].T+mat[:3,3]
 v-=(v.max(0)+v.min(0))/2;v/=np.ptp(v,axis=0).max()
 m.calc_loop_triangles()
 t=np.empty(len(m.loop_triangles)*3,'i');m.loop_triangles.foreach_get("loops",t)
 idx=np.empty(len(m.loops),'i');m.loops.foreach_get('vertex_index',idx)
 uv=np.empty((len(idx),2),'f');m.uv_layers.active.data.foreach_get("uv",uv.ravel())
 # Never weld across charts. Attribute-aware simplification keeps lettering,
 # machining, furniture grain and the rim of the receiver in registration.
 # UV master is retained in full precision. Quantisation only affects welding.
 count=len(v)
 bpy.ops.wm.read_factory_settings(use_empty=True)
 q=np.rint(uv*32768).astype('i')
 j=np.rint(v*16384).astype('i')[idx]
 streams=(Stream*2)(Stream(j.ctypes.data,12,12),Stream(q.ctypes.data,8,8))
 mapping=np.empty(len(idx),'u4')
 vertices=remap(mapping.ctypes.data,t.ctypes.data,len(t),len(idx),ct.addressof(streams),2)
 # Any orphan loops are not referenced by a triangle.
 live=mapping<vertices
 owners=np.zeros(vertices,'i')
 owners[mapping[live]]=np.flatnonzero(live)
 i=mapping[t].reshape(-1,3)
 p=np.ascontiguousarray(v[idx[owners]],'f')
 u=np.ascontiguousarray(uv[owners],'f')
 del j,q,idx,t,v,uv,mapping,live,owners
 a,b,c=i.T
 i=np.ascontiguousarray(i[(a!=b)&(b!=c)&(a!=c)].ravel(),'u4')
 del a,b,c
 print('SOURCE',k,count,vertices,len(i)//3,flush=True)
 dest=np.empty_like(i)
 weights=np.array([.074,.074],'f')
 error=ct.c_float()
 limit=88000 if k in ('deagle','m9','revolver','glock18','mac10','uzi') else 99000
 n=opt(dest.ctypes.data,i.ctypes.data,i.size,p.ctypes.data,len(p),12,u.ctypes.data,8,weights.ctypes.data,2,None,limit*3,.008,0,ct.addressof(error))
 print('QUALITY',k,n//3,error.value,flush=True)
 assert n>0
 ids,tri=np.unique(dest[:n],return_inverse=True)
 np.savez(k+'.npz',v=p[ids],uv=u[ids],f=tri.reshape(-1,3).astype('i'))
 print('BAKED',k,count,n//3,np.ptp(p[ids],axis=0),flush=True)
for k in sys.argv[2:]:bake(k)
