"""Refine the original FBX support rails, plate backing and bonnet in Blender.
Apply after starex-export.cjs. Pass the Valley Resources folder as last argument.
Only the named meshes are changed; their mesh IDs, anchors and UVs survive.
"""
import bpy, base64, gzip, json, struct, sys
import numpy as np
from pathlib import Path
resources=Path(sys.argv[-1])
source=resources.parent/'Source'
src=(Path(__file__).resolve().parents[2]/'starex-models.js').read_text('utf8')
assets=json.JSONDecoder().raw_decode(src[src.index('{"starex_body"'):])[0]
objects=json.loads((source/'World.json').read_text('utf8'))['objects']
owners={n:o['label'] for o in objects for n in o['meshes']}
names={'Starex engine':{49:1,40:2,60:3,0:0},'Starex hood':{58:2,59:2},'Starex body':{0:3,58:0,59:0}}
bpy.ops.wm.read_factory_settings(use_empty=True)
def ease(x):
    u=np.clip(x,0,1)
    return u*u*(3-2*u)
def refine(owner,slot,record):
    key=owner.lower().replace(' ','_')
    item=assets[key]
    segment=item['parts'][names[owner][slot]]
    table=np.frombuffer(base64.b64decode(segment['vertices']),dtype='<f4').reshape(-1,11)
    faces=np.frombuffer(base64.b64decode(segment['indices']),dtype='<u4').reshape(-1,3)
    idx,mat,count,indices,width=struct.unpack_from('<5I',record,0)
    assert len(table)==count and mat==slot
    rows=bytearray(record)
    v=np.ndarray((count,3),dtype='<f4',buffer=rows,offset=20,strides=(29,4))
    n=np.ndarray((count,3),dtype='<i2',buffer=rows,offset=32,strides=(29,2))
    uv=np.ndarray((count,2),dtype='<f4',buffer=rows,offset=38,strides=(29,4))
    assert np.allclose(uv,table[:,6:8])
    mesh=bpy.data.meshes.new(key+'-'+str(idx))
    mesh.from_pydata(table[:,:3].tolist(),[],faces.tolist())
    ob=bpy.data.objects.new(mesh.name,mesh)
    bpy.context.collection.objects.link(ob)
    coords=np.empty_like(table[:,:3])
    mesh.vertices.foreach_get("co",coords.ravel())
    pivot=np.array(item['origin'])
    x,h,z=(coords+pivot).T
    if owner=='Starex engine':
        # Recess both tank ends, the tie-bar and its six bolts with the
        # same falloff. Leave the cooling fans and hood latch at centre.
        coords[:,2]-=.179*ease((abs(x)-.375)/.31)*ease((z-1.72)/.35)*ease((h-.55)/.245)
    elif owner=='Starex hood':
        # Reconstruct the pressed sheet under the new duct. Least-squares
        # surface from the mirror side of the supplied hood (1 mm RMS).
        d=z-1.91
        crown=1.12580-.1171*x*x+.0517*x**4-.52555*d-.20781*d*d-.4836*d**3
        fac=ease((.242-abs(x-.203))/.047)*ease((z-1.739)/.066)*ease((2.147-z)/.045)
        coords[:,1]+=(crown-h-.0015)*.984*fac
        guide=np.column_stack((.2342*x-.2068*x**3,np.ones(count),.52555+.41562*d+1.4508*d*d))
        guide/=np.linalg.norm(guide,axis=1)[:,None]
        nn=table[:,3:6]+fac[:,None]*(guide-table[:,3:6])
        n[:]=np.rint(32767*np.clip(nn,-1.,1.))
    elif slot in (58,59):
        # Retire the triangulated interior left over behind the seat row.
        # In this exact FBX the same 3D atlas island had both a diagonal
        # running through the rear bench AND the old tail lamp reflections.
        # The floor, seats, tread, glass, housings and doors are separate.
        # Rebuild only render indices from the source triangle order, never
        # move vertices: the baked poses, UV atlas and hitboxes stay valid.
        assert count==110417 and len(faces)==195472
        points=coords[faces]
        lateral,up,depth=np.moveaxis(points,-1,0)
        inside=((depth.min(1)<-.264)&(np.abs(lateral).min(1)<.808)
                &(up.min(1)>.309)&(up.max(1)>.366)&(up.min(1)<1.193))
        assert 950<inside.sum()<1450
        keep=faces[~inside]
        rows=rows[:20+count*29]+keep.astype('<u'+str(width)).tobytes()
        struct.pack_into('<I',rows,12,keep.size)
        print('SVX cargo floor and quarter trim faces replaced',inside.sum())
    else:
        # Remove just the oversized, separate masking sheet. Leave the
        # pressed number plate holder and all four registration vertices.
        # Index the carrier by its island (96 contiguous vertices).
        carrier=faces[np.all(faces<96,axis=1)]
        assert len(carrier)>70 and not np.any(np.abs(x[carrier])>.18)
        rows=rows[:20+count*29]+carrier.astype('<u'+str(width)).tobytes()
        struct.pack_into('<I',rows,12,carrier.size)
    mesh.vertices.foreach_set("co",coords.ravel())
    mesh.update()
    if owner!='Starex body':
        mesh.vertices.foreach_get("co",coords.ravel())
        v[:]=coords
    assert np.isfinite(coords).all()
    print('REPAIR',idx,owner,slot,int(np.sum(np.any(abs(table[:,:3]-coords)>1e-5,axis=1))),len(rows))
    return bytes(rows)
patches=[]
seen=set()
for filename in ['Meshes-004.valleymesh','starex-detail.valleymesh']:
    path=source/'Meshes'/filename
    old=gzip.decompress(path.read_bytes())
    chunks=[old[:8]]
    assert old[:4]==b'VCM1'
    offset=8
    for k in range(struct.unpack_from('<I',old,4)[0]):
        idx,slot,verts,inds,width=struct.unpack_from('<5I',old,offset)
        size=20+29*verts+width*inds
        record=old[offset:offset+size]
        label=owners.get(idx)
        if label in names and slot in names[label]:
            assert not any(idx in o['meshes'] and o['label']!=label for o in objects)
            record=refine(label,slot,record)
            seen.add((label,slot))
        chunks.append(record)
        offset+=size
    assert offset==len(old)
    new=b''.join(chunks)
    if new!=old:patches.append((path,gzip.compress(new,compresslevel=6,mtime=0)))
assert seen=={(name,s) for name,a in names.items() for s in a}
for path,payload in patches:
    path.write_bytes(payload)
    print("UPDATED",path.name,len(payload))
