"""Blender: add deformation loops to the six original van door backs.
blender -b --factory-startup -P tools/unity/svx_inside.py -- .../Assets/Valley

The original VCM panels are still used for an undamaged door. Keep the
renderer's material, authored vertex streams, paint seam and hinge space.
Only the template for the first local bend has these extra edges.
"""
from pathlib import Path
import gzip, struct, sys, json
import bpy
import numpy as np

root = Path(sys.argv[-1])
source = root/'Source'
target = root/'Resources'/'SVXBacking.valleymesh'
world = json.loads((source/'World.json').read_text('utf8'))
doors = {key for obj in world['objects'] if obj['label'].startswith('Starex door ')
         for key in obj['meshes']}
record = np.dtype([('p','<f4',3), ('n','<i2',3), ('uv','<f4',2), ('c','u1',3)])
limit = .059

def records():
    for path in sorted((source/'Meshes').glob('Meshes-[0-9]*.valleymesh')):
        with gzip.open(path, 'rb') as f:
            assert f.read(4) == b'VCM1'
            count, = struct.unpack('<i',f.read(4))
            for _ in range(count):
                key,mat,n,nu,stride = struct.unpack('<5i', f.read(20))
                if key > max(doors): break
                if key not in doors or mat != 43:
                    f.seek(n*record.itemsize + nu*stride, 1)
                    continue
                data=np.frombuffer(f.read(n*record.itemsize),record)
                faces=np.frombuffer(f.read(nu*stride),'<u%d'%stride).reshape(-1,3).astype('i4')
                yield key,mat,data,faces
                if key==2106:return

def area(points,faces):
    a,b,c=points[faces.T]
    return np.linalg.norm(np.cross(b-a,c-a),axis=1).sum(dtype='f8')*.5

def split(points,faces):
    # Longest edge bisection on BOTH adjacent triangles, preserving seams.
    # Bisecting every side of a thin style line multiplies triangles with
    # no benefit. Only the spans that can bridge a dent need support.
    for step in range(256):
        a,b=faces,np.roll(faces,-1,axis=1)
        lengths=np.sum((points[a,:3]-points[b,:3])**2,axis=2)
        if lengths.max() <= limit*limit:return points,faces
        links=np.stack([np.minimum(a,b),np.maximum(a,b)],2)
        edges,ids=np.unique(links.reshape(-1,2),return_inverse=True,axis=0)
        ids=ids.reshape(faces.shape)
        # Ties go to the same global edge in all incident faces.
        longest=np.max(np.where(lengths==lengths.max(1,keepdims=True),ids,-1),axis=1)
        eligible=lengths.max(1) > limit*limit
        wanted=np.zeros(len(edges),bool)
        wanted[longest[eligible]]=True
        wanted[ids[ids!=longest[:,None]]]=False
        row,col=np.where(wanted[ids])
        assert len(row)>0
        new=np.full(len(edges),-1,np.int32)
        new[wanted]=np.arange(wanted.sum())+len(points)
        ia,ib=edges[wanted].T
        mid=.5*(points[ia]+points[ib])
        norm=np.linalg.norm(mid[:,3:6],axis=1)
        ok=norm>1.e-8
        mid[ok,3:6]/=norm[ok,None]
        mid[~ok,3:6]=points[ia[~ok],3:6]
        points=np.concatenate([points,mid])
        u,v,t=[a[row,(col+j)%3] for j in range(3)]
        w=new[ids[row,col]]
        faces[row]=np.stack([u,w,t],1)
        faces=np.concatenate([faces,np.stack([w,v,t],1)])
    raise ValueError("Unresolved edges")

def build(key, mat, src, faces):
    n=src['n'].astype('f8')
    n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1.)
    data=np.column_stack((src['p'],n,src['uv'],src['c']))
    old=area(data[:,:3],faces)
    data,faces=split(data,faces)
    assert len(data)<65535
    # Check the edited mesh in Blender before writing its split-normal VCM.
    panel=bpy.data.meshes.new('Backing%d'%key)
    panel.from_pydata(data[:,:3].tolist(),[],faces.tolist())
    if panel.validate(verbose=True):raise ValueError("Invalid panel")
    panel.update()
    assert len(panel.polygons)==len(faces)
    panel.normals_split_custom_set_from_vertices(data[:,3:6].tolist())
    dst=np.empty(len(data),dtype=record)
    panel.vertices.foreach_get('co',data3:=np.empty(len(data)*3,'f4'))
    dst['p']=data3.reshape(-1,3)
    dst['n']=np.rint(data[:,3:6]*32767.)
    dst['uv']=data[:,6:8]
    dst['c']=np.rint(data[:,8:11])
    dst[:len(src)]=src
    new=area(dst['p'].astype('f8'),faces)
    assert abs(new-old)<1e-5,(old,new)
    assert np.isfinite(data).all()
    print('Backing',key,'vertices',len(src),'->',len(data),'triangles',len(faces),'area_error',abs(old-new))
    return struct.pack('<5i',key,mat,len(data),faces.size,2)+dst.tobytes()+faces.astype('<u2').tobytes()

bpy.ops.wm.read_factory_settings(use_empty=True)
rows=[build(*r) for r in records()]
if len(rows)!=6:raise ValueError('Expected the two sets of SVX door skins')
target.write_bytes(gzip.compress(b'VCM1'+struct.pack('<i',len(rows))+b''.join(rows),mtime=0))
print('Packed',target.stat().st_size)
