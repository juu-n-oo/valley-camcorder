from pathlib import Path
import zipfile,sys,shutil,os,ctypes as ct
# Usage: python bake_scan_arms.py D:/ZULY00-Workspace/_work/tripo/arms128
# Install bpy, numpy, Pillow and bpy/meshoptimizer.dll in the sibling lib directory.
base=Path(sys.argv[1]).resolve()
base.mkdir(parents=True,exist_ok=True)
sys.path.insert(0,str(base.parent/'lib'))
os.chdir(base)
import bpy,numpy as np
from PIL import Image
opt=ct.CDLL(str(base.parent/'lib/bpy/meshoptimizer.dll')).meshopt_simplify
opt.restype=ct.c_size_t
opt.argtypes=[ct.c_void_p,ct.c_void_p,ct.c_size_t,ct.c_void_p,ct.c_size_t,ct.c_size_t,ct.c_size_t,ct.c_float,ct.c_uint,ct.c_void_p]
def bake(k):
 if Path(k+'.npz').exists():return
 with zipfile.ZipFile(Path.home()/'Downloads'/(k+'.zip')) as z:
  for n in z.namelist():
   if n.lower().endswith('.fbx'):
    with z.open(n) as a,open('active.fbx','wb') as b:shutil.copyfileobj(a,b)
   if 'basecolor' in n.lower():
    with z.open(n) as a,open(k+'.jpg','wb') as b:shutil.copyfileobj(a,b)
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
 idx=idx[t];uv=uv[t]
 # Weld spatially within a tenth of a percent of the model; split charts at UV boundaries.
 cell=np.rint((v+.5)*1000).astype('i')
 _,rep,inv=np.unique(cell[:,0]+1024*cell[:,1]+1048576*cell[:,2],return_index=True,return_inverse=True)
 vi=inv.ravel()[idx].astype('i')
 orig=uv[np.zeros(len(rep),'i')];orig[vi]=uv
 seam=np.max(abs(uv-orig[vi]),axis=1)>.008
 key=vi.astype('int64')*1000000
 key[seam]+=1+(uv[seam,0]*64).astype('i')*1000+(uv[seam,1]*64).astype('i')
 _,j,inv=np.unique(key,return_index=True,return_inverse=True)
 p=v[rep[vi[j]]].copy();u=uv[j].copy();i=inv.flatten().astype('u4').reshape(-1,3)
 a,b,c=i.T;i=i[(a!=b)&(b!=c)&(a!=c)].ravel()
 dest=np.empty_like(i)
 n=opt(dest.ctypes.data,i.ctypes.data,i.size,p.ctypes.data,len(p),12,72000,.014,0,None)
 assert n>0
 ids,tri=np.unique(dest[:n],return_inverse=True)
 np.savez(k+'.npz',v=p[ids],uv=u[ids],f=tri.reshape(-1,3).astype('i'))
 print('BAKED',k,len(v),n//3,np.ptp(v,axis=0),flush=True)
for k in 'deagle m9 glock18 uzi mac10 revolver m1897 m1887 m30drill spas12 benellim4 mp5 akm ak74u m16 auga3 acr kar98k awm cheytac barrett'.split():
 try:bake(k)
 except Exception as e:print('FAILED',k,repr(e),flush=True)
