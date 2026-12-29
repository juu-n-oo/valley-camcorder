"""Seat both stock vehicle registrations in the new metal stamping.

Apply in Blender after svx_clip.py and all VCM exports. The artwork, UVs,
glass, latching transform, hinge and the live collision mesh IDs are retained.
Arguments after -- are the Valley Source folder and an output directory.
The script checks all eight originals before publishing any file.
"""
import bpy, gzip, json, struct, sys
import numpy as np
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from svx_press import pressing
src,dst=map(Path,sys.argv[-2:])
bpy.ops.wm.read_factory_settings(use_empty=True)
dest={}
objects=json.loads((src/'World.json').read_text('utf8'))['objects']
lids=[o for o in objects if o['label']=='Starex tailgate']
slots={1992:0,2086:0,1995:23,2089:23,5670:39,5693:39,5671:40,5694:40}
assert len(lids)==8 and all(len(slots.keys()&set(o['meshes']))==4 for o in lids)
assert not any(slots.keys()&set(o['meshes']) for o in objects if o not in lids)
pivot=np.array((0.,1.894076943397522,-2.142589569091797))
seen=set()
for fn in ['Meshes-003.valleymesh','Meshes-004.valleymesh','starex-detail.valleymesh']:
    old=gzip.decompress((src/'Meshes'/fn).read_bytes())
    content=bytearray(old)
    count=struct.unpack_from('<I',old,4)[0]
    offset=8
    for _ in range(count):
        idx,slot,n,m,width=struct.unpack_from('<5I',old,offset)
        at=offset+20
        offset=at+29*n+m*width
        if idx not in slots:continue
        assert idx not in seen and slots[idx]==slot
        seen.add(idx)
        xyz=np.ndarray((n,3),dtype='<f4',buffer=content,offset=at,strides=(29,4))
        tri=np.ndarray((m//3,3),dtype='<u'+str(width),buffer=old,offset=at+29*n)
        mesh=bpy.data.meshes.new('Gate-'+str(idx))
        mesh.from_pydata(xyz.tolist(),[],tri.tolist())
        ob=bpy.data.objects.new(mesh.name,mesh)
        bpy.context.collection.objects.link(ob)
        local=np.empty_like(xyz)
        mesh.vertices.foreach_get('co',local.ravel())
        pos=(local+pivot)*[1.,1.,-1.]
        x,h,z=pos.T
        if slot==39:
            # Original 26 x 18 cover still provides collision. Fit every
            # vertex under the new stamping, rather than piercing the recess.
            pick=(abs(x)<.291)&(h>=.479)&(h<=.921)&(z>2.22)
            assert pick.sum()==27*19
            z[pick]=np.array([pressing(X,Y)-.0080 for X,Y in zip(x[pick],h[pick])])
        else:
            pick=(abs(x)<.18)&(h>.595)&(h<.814)&(z>2.262)
            assert int(pick.sum())=={23:4,0:96,40:48}[slot]
            # Preserve the relative 6 mm separation of frame, plate and caps.
            if z[pick].mean()>2.31:
                z[pick]-=.052
                h[pick]+=.021
            assert z[pick].min()>2.274 and z[pick].max()<2.299 and h[pick].min()>.612
            if slot==23:assert np.allclose(z[pick],2.293)
        # Never rewrite the remaining thousands of UV or material records.
        local[pick]=pos[pick]*[1.,1.,-1.]-pivot
        mesh.vertices.foreach_set('co',local.ravel())
        mesh.update()
        mesh.vertices.foreach_get('co',local.ravel())
        assert np.isfinite(local).all()
        xyz[pick]=local[pick]
        print('HINGE',idx,slot,'count',pick.sum(),'depth',z[pick].min(),z[pick].max())
    assert offset==len(old)
    dest[fn]=gzip.compress(bytes(content),compresslevel=6,mtime=0)
assert set(slots)==seen
dst.mkdir(exist_ok=True,parents=True)
for fn,b in dest.items():(dst/fn).write_bytes(b)
print('HINGE completed',len(seen))
