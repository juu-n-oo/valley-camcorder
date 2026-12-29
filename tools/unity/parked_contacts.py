"""Bake collision-only car shells in Blender. Run after svx_clip.py.
The visible meshes, pivots, glass hit ownership and material ids do not change.
Accept a cut only after checking surface deviations in both directions.
Last argument after -- is the Valley Resources directory.
For svx_inset-only changes pass --verify-gates or --refresh-gates before it.
These modes rebuild the painted tailgate panels, keeping the untouched glazing,
door and physical shell records (including pre-approved body simplifications).
"""
import bpy,bmesh,gzip,json,struct,sys,math
from pathlib import Path
from mathutils.bvhtree import BVHTree
import numpy as np

bpy.ops.wm.read_factory_settings(use_empty=True)
source=Path(sys.argv[-1]).resolve().parent/'Source'
objects=json.loads((source/'World.json').read_text('utf8'))['objects']
owners={}
for o in objects:
    if o['kind'] in ('carBody','carDoor','carLid','glass','carTire','carHandle'):
        for idx in o['meshes']:owners.setdefault(idx,[]).append(o)

def record(idx,slot,v,faces):
    count=len(v)
    stride=2 if count<65535 else 4
    out=bytearray(struct.pack('<5I',idx,slot,count,faces.size,stride))
    data=bytearray(count*29)
    np.ndarray((count,3),dtype='<f4',buffer=data,strides=(29,4))[:]=v
    np.ndarray((count,),dtype='<i2',buffer=data,offset=14,strides=(29,))[:]=32767
    out.extend(data)
    out.extend(faces.astype('<u2' if stride==2 else '<u4').tobytes())
    return out

def getarrays(me):
    me.calc_loop_triangles()
    points=np.empty(3*len(me.vertices),dtype='f')
    indices=np.empty(3*len(me.loop_triangles),dtype='i')
    me.vertices.foreach_get('co',points);me.loop_triangles.foreach_get('vertices',indices)
    return points.reshape(-1,3),indices.reshape(-1,3)

def probes(v,f):
    # Test both vertices and faces. Include edge midpoints on long edges at
    # window perimeters. Deterministic sampling on very large source meshes.
    sample=f[::max(1,len(f)//20000)]
    p=v[sample]
    out=[v[::max(1,len(v)//24000)],p.mean(axis=1)]
    for i,j in ((0,1),(1,2),(2,0)):
        long=np.sum((p[:,i]-p[:,j])**2,axis=1)>.016
        out.append((p[long,i]+p[long,j])*.5)
    return np.concatenate(out)
def distance(points,bvh):
    return np.fromiter((bvh.find_nearest(v)[3] for v in points),dtype='d')
def measure(a,b):
    return np.max(np.abs(np.array([a.min(axis=0),a.max(axis=0)])-
                         np.array([b.min(axis=0),b.max(axis=0)])))
def tree(v,f):
    return BVHTree.FromPolygons(v.tolist(),f.tolist(),all_triangles=True,epsilon=0)
def simplify(v,f,idx,slot,label):
    if len(f)<256:return
    # Duplicated UV corners have the same position on the contact surface.
    # Do not weld across real gaps (door, windscreen, hood).
    orig,fids=np.unique(v,axis=0,return_inverse=True)
    f0=fids.reshape(-1)[f]
    ok=np.all(f0!=np.roll(f0,1,axis=1),axis=1)
    f0=f0[ok]
    if not len(f0):return
    me=bpy.data.meshes.new(label)
    me.from_pydata(orig.tolist(),[],f0.tolist())
    me.validate();me.update()
    bm=bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.000012)
    bmesh.ops.dissolve_degenerate(bm,edges=bm.edges[:],dist=.000002)
    bmesh.ops.dissolve_limit(bm,angle_limit=.0035,use_dissolve_boundaries=False,
        verts=bm.verts[:],edges=bm.edges[:],delimit={'NORMAL'})
    bmesh.ops.triangulate(bm,faces=bm.faces[:],quad_method='BEAUTY',ngon_method='BEAUTY')
    bm.to_mesh(me);bm.free();me.update()
    obj=bpy.data.objects.new(label,me)
    bpy.context.collection.objects.link(obj)
    deps=bpy.context.evaluated_depsgraph_get()
    dec=obj.modifiers.new("Cabin clearance",'DECIMATE')
    dec.decimate_type='COLLAPSE';dec.use_collapse_triangulate=True
    p=probes(orig,f0)
    ref=tree(orig,f0)
    best=None
    for ratio in (.09,.22,.48,.76,1.):
        if ratio*len(me.polygons)>len(f)*.94:break
        dec.ratio=ratio
        deps.update()
        v1,f1=getarrays(obj.evaluated_get(deps).data)
        if len(f1)<8 or len(f1)>=len(f)*.94:continue
        extent=measure(orig,v1)
        if extent>.0021:continue
        err=distance(p,tree(v1,f1))
        if err.max()>.00325:continue
        err2=distance(probes(v1,f1),ref)
        peak=max(err.max(),err2.max())*1000
        q=max(np.percentile(err,99),np.percentile(err2,99))*1000
        if peak<=3.25 and q<=1.6:
            best=record(idx,slot,v1,f1)
            print('CAR',idx,slot,label,len(f),len(f1),round(peak,4),round(q,4),flush=True)
            sizes.append((len(f),len(f1),peak,q))
            break
    if best is None:print('KEEP',idx,slot,label,len(f),len(me.polygons),flush=True)
    bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.meshes.remove(me)
    return best

pieces=[];sizes=[]
verify='--verify-gates' in sys.argv
gates=verify or '--refresh-gates' in sys.argv
out=source/'ParkedContacts.valleymesh'
preserved={}
if gates:
    original=gzip.decompress(out.read_bytes())
    assert original[:4]==b'VCM1'
    pos=8
    for _ in range(struct.unpack_from('<I',original,4)[0]):
        i,s,n,m,w=struct.unpack_from('<5I',original,pos)
        assert (i,s) not in preserved and w in (2,4)
        end=pos+20+29*n+m*w
        preserved[i,s]=original[pos:end]
        pos=end
    assert pos==len(original)
    targets={k for k in preserved if k[1] in (0,39)
             and any(o['label']=='Starex tailgate' for o in owners.get(k[0],()))}
    if not targets:raise ValueError('No existing painted tailgate contacts')
    pending=targets.copy()
for path in sorted((source/'Meshes').glob('*.valleymesh')):
    data=gzip.decompress(path.read_bytes())
    assert data[:4]==b'VCM1'
    offset=8
    for k in range(struct.unpack_from('<I',data,4)[0]):
        idx,slot,verts,inds,width=struct.unpack_from('<5I',data,offset)
        size=20+29*verts+width*inds
        if gates and (idx,slot) not in targets:
            offset+=size
            continue
        if idx in owners and inds>=768 and any(o['kind']=='glass' or slot in (39,58,59) or
                o['label'].startswith('Starex ') and slot==0 for o in owners[idx]):
            v=np.ndarray((verts,3),dtype='<f4',buffer=data,offset=offset+20,strides=(29,4)).copy()
            f=np.frombuffer(data,dtype='<u2' if width==2 else '<u4',count=inds,offset=offset+20+29*verts).reshape(-1,3)
            piece=simplify(v,f,idx,slot,owners[idx][0]['label'])
            if piece:
                pieces.append(piece)
                if gates:
                    preserved[idx,slot]=piece
                    pending.remove((idx,slot))
        offset+=size
    assert len(data)==offset
assert sizes
print('REDUCTION',len(pieces),sum(s[0] for s in sizes),sum(s[1] for s in sizes),max(s[2] for s in sizes))
if gates:
    if pending:raise ValueError(f'Review contact panels {sorted(pending)}')
    pieces=list(preserved.values())
data=b'VCM1'+struct.pack('<I',len(pieces))+b''.join(pieces)
if verify:
    if data!=original:raise ValueError('Updated geometry. Bake with --refresh-gates')
    print('CONTACT MATCH',len(targets),len(preserved))
else:
    out.write_bytes(gzip.compress(data,compresslevel=6,mtime=0))
