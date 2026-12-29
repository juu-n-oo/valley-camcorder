"""Detach the original Blender meter and preserve the condenser's feet on a breached wall.
Run Blender in background with the Valley Resources directory as the final argument.
"""
import bpy,sys
from pathlib import Path
import json, numpy as np,struct,gzip
doc=json.loads(Path(sys.argv[-1]+'/../Source/World.json').read_text('utf8'))
objs=doc['objects']
walls=[o for o in objs if o['kind']=='wallPanel']
svc=[o for o in objs if o['kind']=='serviceFittings']
def shapes():
 seq={n for o in svc for n in o['meshes']}
 for file in sorted(Path(sys.argv[-1]+'/../Source/Meshes').glob('Meshes-00?.valleymesh')):
    old=gzip.decompress(file.read_bytes());offset=8
    for k in range(struct.unpack_from('<I',old,4)[0]):
        idx,slot,verts,inds,width=struct.unpack_from('<5I',old,offset)
        size=20+29*verts+width*inds
        if idx in seq:
            buf=old[offset:offset+size]
            v=np.ndarray((verts,3),dtype='<f4',buffer=buf,offset=20,strides=(29,4))
            uv=np.ndarray((verts,2),dtype='<f4',buffer=buf,offset=38,strides=(29,4))
            col=np.ndarray((verts,3),dtype='u1',buffer=buf,offset=46,strides=(29,1))
            f=np.frombuffer(buf,dtype='<u'+str(width),offset=20+29*verts).reshape(-1,3)
            yield idx,slot,v,f,uv,col
            seq.remove(idx)
        offset+=size
        if not seq:return

bpy.ops.wm.read_factory_settings(use_empty=True)
# All six sites share the same condenser and meter. The long flexible lines
# differ by the local tank height. Keep the two broken short ends only.
sourceId=set(svc[0]['meshes'])
pivot=np.array([-.152,1.49,1.08])
payload=[]
for idx,slot,v,faces,uv,col in shapes():
    if idx not in sourceId:continue
    a,b,c=v[faces].mean(axis=1).T
    for mode,keep in enumerate((c<-.975,(c>.952)&(b>1.26)&(b<1.686))):
        src,f=np.unique(faces[keep],return_inverse=True)
        xyz=v[src].astype('f')
        if mode:xyz-=pivot
        mesh=bpy.data.meshes.new('GasMeter' if mode else 'Condenser')
        mesh.from_pydata(xyz.tolist(),[],f.reshape(-1,3).tolist())
        mesh.update()
        n=np.empty_like(xyz)
        mesh.vertices.foreach_get("normal",n.ravel())
        mesh.vertices.foreach_get("co",xyz.ravel())
        assert len(mesh.polygons)*3==len(f.ravel()) and np.max(np.abs(xyz))<3
        t=np.empty(len(mesh.polygons)*3,'i')
        mesh.loops.foreach_get("vertex_index",t)
        row=bytearray(struct.pack('<5I',mode*100+slot,slot,len(xyz),len(t),2))
        for p,nn,st,c0 in zip(xyz,np.rint(np.clip(n,-1,1)*32767).astype('i2'),uv[src],col[src]):
            row+=struct.pack('<3f3h2f3B',*p,*nn,*st,*c0)
        row+=t.astype('<u2').tobytes()
        print(mesh.name,slot,len(xyz),len(t)//3)
        payload.append(row)
assert len(payload)==6
file=Path(sys.argv[-1])/'ServiceBreak.valleymesh'
file.write_bytes(gzip.compress(b'VCM1'+struct.pack('<I',len(payload))+b''.join(payload),mtime=0))
