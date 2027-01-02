"""Prepare imported game props from the supplied FBX archives.
Run with -- scratch-directory [archive-directory] [meshoptimizer-library] [keys...].
Omitting keys retains the original belt-fed pair.
The shared meshoptimizer library is the same one used in bake_close_arms.py."""
from pathlib import Path
import os,sys,ctypes as ct, shutil, zipfile
import bpy,numpy as np
args=sys.argv[sys.argv.index('--')+1:]
work=Path(args[0]).resolve()
downloads=Path(args[1]).resolve() if len(args)>1 else Path.home()/'Downloads'
work.mkdir(exist_ok=True,parents=True)
library=Path(args[2]).resolve() if len(args)>2 else work.parent/'lib/bpy/meshoptimizer.dll'
os.chdir(work)
lib=ct.CDLL(str(library))
P,S=ct.c_void_p,ct.c_size_t
opt=lib.meshopt_simplifyWithAttributes
opt.restype=S
opt.argtypes=[P,P,S,P,S,S,P,S,P,S,P,S,ct.c_float,ct.c_uint,P]
class Stream(ct.Structure):
    _fields_=[('data',P),('size',S),('stride',S)]
remap=lib.meshopt_generateVertexRemapMulti
remap.restype=S
remap.argtypes=[P,P,S,S,P,S]

def prepare(k):
    with zipfile.ZipFile(downloads/(k+'.zip')) as z:
        for suffix,local in (('.fbx','.fbx'),('basecolor.jpg','.jpg'),('normal.jpg','_normal.jpg'),('metallic.jpg','_metal.jpg'),('roughness.jpg','_rough.jpg')):
            src,=[item for item in z.namelist() if item.lower().endswith(suffix)]
            with z.open(src) as f,open(k+local,'wb') as out:shutil.copyfileobj(f,out)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(work/(k+'.fbx')))
    o,=[obj for obj in bpy.context.scene.objects if obj.type=='MESH']
    m=o.data
    v=np.empty((len(m.vertices),3),'f');m.vertices.foreach_get('co',v.ravel())
    # Preserve source geometry space here. The individual packer handles
    # the source axes and origin independently of the global transform.
    print('INPUT',k,len(v),v.min(0),v.max(0),np.array(o.matrix_world).round(4),flush=True)
    m.calc_loop_triangles()
    t=np.empty(len(m.loop_triangles)*3,'i');m.loop_triangles.foreach_get("loops",t)
    idx=np.empty(len(m.loops),'i');m.loops.foreach_get('vertex_index',idx)
    uv=np.empty((len(idx),2),'f');m.uv_layers.active.data.foreach_get("uv",uv.ravel())
    count=len(v)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    q=np.rint(uv*32768).astype('i')
    j=np.rint(v*32768).astype('i')[idx]
    streams=(Stream*2)(Stream(j.ctypes.data,12,12),Stream(q.ctypes.data,8,8))
    mapping=np.empty(len(idx),'u4')
    vertices=remap(mapping.ctypes.data,t.ctypes.data,len(t),len(idx),ct.addressof(streams),2)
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
    print('SOURCE',k,count,vertices,len(i)//3,p.min(0),p.max(0),flush=True)
    dest=np.empty_like(i)
    np.savez(k+'-master.npz',v=p,uv=u,f=i.reshape(-1,3).astype('i'))
    for label,limit,w,e in [('Close',103000,.074,.008),('Field',32100,.046,.015)]:
        weights=np.array([w,w],'f');error=ct.c_float()
        n=opt(dest.ctypes.data,i.ctypes.data,i.size,p.ctypes.data,len(p),12,u.ctypes.data,8,weights.ctypes.data,2,None,limit*3,e,0,ct.addressof(error))
        assert n>0
        ids,tri=np.unique(dest[:n],return_inverse=True)
        np.savez(k+'-'+label+'.npz',v=p[ids],uv=u[ids],f=tri.reshape(-1,3).astype('i'))
        print('BAKED',k,label,n//3,error.value,flush=True)
for key in args[3:] or ('m60','pecheneg'):
    if key not in ('m60','pecheneg','fn2000','scar','mp7','tec9','g11','ffar','remington'):
        raise ValueError('Unrecognised source archive')
    prepare(key)
