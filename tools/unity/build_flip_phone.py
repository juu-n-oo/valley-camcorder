"""Run with bpy 5.3, NumPy and Pillow. Args: original cellphone.zip, scratch folder."""
import bpy, numpy as np, zipfile, struct, sys, io
from pathlib import Path
from PIL import Image
out=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/FlipPhone'
out.mkdir(exist_ok=True)
source,root=map(Path,sys.argv[-2:])
root.mkdir(parents=True,exist_ok=True)
with zipfile.ZipFile(source) as archive:
    model=root/'phone.fbx'
    model.write_bytes(archive.read(next(n for n in archive.namelist() if n.endswith('.fbx'))))
    image=archive.read(next(n for n in archive.namelist() if n.endswith('basecolor.jpg')))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.fbx_import(filepath=str(model))
ob=next(o for o in bpy.context.scene.objects if o.type=='MESH')
m=ob.data
def read(a,key,width,dtype=np.float32):
    buf=np.empty(len(a)*width,dtype);a.foreach_get(key,buf);return buf.reshape(-1,width)
xyz=read(m.vertices,'co',3)
idx=read(m.loops,'vertex_index',1,np.int32).reshape(-1,3)
uv=read(m.uv_layers.active.data,'uv',2).reshape(-1,3,2)
assert len(idx)==len(m.polygons)==4896764
def norm(a):return a/np.linalg.norm(a)
normal=norm(np.array([.493,.850,.186]))
right=norm(np.cross(normal,[.105,.167,-.98]))
right=-right if right[0]<0 else right
up=np.cross(right,normal)
def local(xyz):
 return (xyz-[.193,-.041,.50])@np.stack([right,up,normal]).T

# Convert both shells to a common hinge frame, +Y toward earpiece, +Z away from viewer.
v=local(xyz).astype('f')
v+=np.array([.014,-.009,.012])
u,h,w=v.T
t=h*.865+(w-.015)*.502
d=(w-.015)*.865-h*.502
tags=np.zeros(len(v),np.int8)
tags[(h>.012)&(w<.070)|((abs(u)<.078)&(h>-.029)&(w<.052))]=1
# Rear aerials belong to the fixed lower shell. Remove duplicate above the rear shoulder.
tags[(t>.021)&(d>.046)&(u<0)]=-1
tags[(abs(u-.004)<.031)&(abs(t+.102)<.022)&(d<.003)]=2
x,y,z=xyz.T
fold=x<0
tags[fold]=-1
# Sink the rim into the existing curved lid, retaining only the rounded bezel.
rim=np.hypot(np.maximum(np.abs(x+.21)-.054,0),np.maximum(np.abs(z-.481)-.035,0))
pad=fold&(rim<.044)&(y<.103)
tags[pad]=1
v[pad]=np.stack([x[pad]+.210,.677-z[pad],.156-y[pad]],1)
fade=np.clip((rim[pad]-.024)/.017,0,1)
v[pad,2]-=.035*fade*fade
# Keep the central hinge barrel together with the lid; avoid opening a slit across its top.
barrel=(~fold)&(np.abs(u)<.077)&(np.hypot(h,w-.014)<.035)
tags[barrel]=1
groups=tags[idx[:,0]]
groups[(pad[idx].any(1))&(~pad[idx].all(1))]=-1
# Separate the rigid pieces before decimation and retain UV loops.
def export(group):
    selection=groups==group
    unique,faces=np.unique(idx[selection].ravel(),return_inverse=True)
    faces=faces.reshape(-1,3)
    coords=v[unique]
    tex=uv[selection]
    mesh=bpy.data.meshes.new(str(group))
    mesh.vertices.add(len(coords));mesh.vertices.foreach_set('co',coords.ravel())
    mesh.loops.add(faces.size);mesh.loops.foreach_set('vertex_index',faces.astype('i').ravel())
    mesh.polygons.add(len(faces));mesh.polygons.foreach_set('loop_start',np.arange(0,faces.size,3,dtype='i'))
    mesh.update()
    layer=mesh.uv_layers.new();layer.data.foreach_set('uv',tex.ravel())
    obj=bpy.data.objects.new(str(group),mesh);bpy.context.collection.objects.link(obj)
    mod=obj.modifiers.new('Close view','DECIMATE');mod.ratio=min(1.,[65000,65000,5000][group]/len(faces));mod.use_collapse_triangulate=True
    evaluated=obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    pos=read(evaluated.vertices,'co',3)
    tri=read(evaluated.loops,'vertex_index',1,np.int32).reshape(-1,3)
    st=read(evaluated.uv_layers.active.data,'uv',2)
    # Convert the reflected Unity frame, preserving split UV coordinates.
    keys=np.column_stack((tri.ravel(),st));keys,ii=np.unique(keys,axis=0,return_inverse=True)
    verts=np.column_stack((pos[keys[:,0].astype(int)],keys[:,1:])).astype('<f4')
    print(group,len(verts),len(tri),flush=True)
    return struct.pack('<ii',len(verts),ii.size)+verts.tobytes()+ii.reshape(-1,3)[:,::-1].astype('<i4').tobytes()
sys.path.insert(0,str(Path(__file__).resolve().parent))
from phone_hinge import join_shells
data=join_shells(b''.join(export(i) for i in range(3)),verify=True)
(out/'Shell.bytes').write_bytes(struct.pack('<i',len(image))+image+data)
