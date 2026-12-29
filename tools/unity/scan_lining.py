"""Seal animated seams on scan assemblies without changing original UVs.
Run in Blender with -- /path/to/Resources/ScanArms /path/to/output.fbx.
The components are clustered by rigid parent, not by albedo. Edges are
welded only on the working mesh. Infills sit inside the moving component.
"""
from pathlib import Path
from collections import defaultdict,Counter
import bpy, bmesh, sys
from mathutils.geometry import tessellate_polygon
from mathutils import Vector
folder,output=map(Path,sys.argv[sys.argv.index('--')+1:])
bpy.ops.wm.read_factory_settings(use_empty=True)
# Non-animated painted sections remain part of their adjacent body.
def anchor(model,label):
    if label=='Safety':
        return {'m30drill':'Moving','barrett':'Tube'}.get(model,'Shell')
    return label if label in ('Moving','BoltFace','Clip','Shoe','Tube','Linkage','PumpGrip','GripHandle','Glass','Rotor','Top') else 'Shell'

def seal(model,section,objects):
    verts,faces=[],[]
    for ob in objects:
        mesh=ob.data
        v0=len(verts)
        m=ob.matrix_world
        verts.extend([m@v.co for v in mesh.vertices])
        faces.extend([tuple(i+v0 for i in f.vertices) for f in mesh.polygons])
    tmp=bpy.data.meshes.new('Weld')
    tmp.from_pydata(verts,[],faces)
    bm=bmesh.new()
    bm.from_mesh(tmp)
    bpy.data.meshes.remove(tmp)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001)
    # At a UV seam four or more triangles can share a welded edge. A
    # simple hole-fill misses these. Cancel oriented interior half-edges;
    # the balanced graph that remains decomposes into boundary rings.
    available=defaultdict(Counter)
    for poly in bm.faces:
        for e in poly.loops:
            a,b=e.vert,e.link_loop_next.vert
            if available[b][a]:
                available[b][a]-=1
                if not available[b][a]:del available[b][a]
            else:available[a][b]+=1
    rings=[]
    before=sum(sum(q.values()) for q in available.values())
    for start in available:
        while available[start]:
            chain=[start];seen={start:0}
            while chain:
                v=chain[-1]
                if not available[v]:break
                if len(chain)>1 and len(available[v])>1:
                    tangent=(v.co-chain[-2].co).normalized()
                    p=max(available[v],key=lambda w:tangent.dot((w.co-v.co).normalized()))
                else:p=next(iter(available[v]))
                available[v][p]-=1
                if not available[v][p]:del available[v][p]
                if p in seen:
                    j=seen[p]
                    ring=chain[j:]
                    if len(ring)>2:rings.append(ring)
                    for x in chain[j+1:]:del seen[x]
                    del chain[j+1:]
                    if j==0:break
                else:
                    seen[p]=len(chain)
                    chain.append(p)
    tris=[];vs=[];largest=0;missed=0;area=0
    for ring in rings:
        pts=[v.co.copy() for v in reversed(ring)]
        n=len(pts)
        ids=tessellate_polygon([pts]) if n>3 else [(0,1,2)]
        if ids and not isinstance(ids[0][0],int):
            lookup={tuple(x):i for i,x in enumerate(pts)}
            ids=[[lookup[tuple(v)] for v in tri] for tri in ids]
        size=sum((pts[b]-pts[a]).cross(pts[c]-pts[a]).length for a,b,c in ids)*.5
        if not ids or size<1e-9:missed+=1;continue
        # Cap small exposed openings. Larger, non-planar cuts receive
        # a shallow recessed lip. Their perimeter stays on the original cut.
        area+=size
        largest=max(largest,n)
        normals=[v.normal.copy() for v in reversed(ring)]
        # The FBX scan uses independent charts on the return of the Eagle
        # slide. A vertex normal near the sawn longitudinal boundary can
        # point across the rail. A recessed lip made from that normal then
        # protrudes through the *other* half when the slide is home.
        # On this boundary both authoring planes are known. Keep perimeter
        # vertices unchanged and inset towards the owning part of the cut.
        if model=='deagle' and section in ('Moving','Shell'):
            sign=1.0 if section=='Moving' else -1.0
            for i,p in enumerate(pts):
                if abs(p.x)<.01695 or normals[i].x*p.x>0:continue
                if abs(p.z-.04408)<.0000035 and p.y>-.174402:
                    nz=-sign
                elif abs(p.z-.0601)<.0000035 and -.174402<p.y<-.074998:
                    nz=sign
                else:
                    continue
                normal=Vector((.86 if p.x>0 else -.86,0,nz))
                normals[i]=normal.normalized()
        d=min(.0011,size**.5*.055)
        offset=len(vs)
        vs.extend(pts)
        if d>.00009:
            vs.extend(p-normal*d for p,normal in zip(pts,normals))
            for i in range(n):
                j=(i+1)%n
                tris.extend([(offset+i,offset+j,offset+i+n),(offset+j,offset+j+n,offset+i+n)])
            offset+=n
        tris.extend(tuple(x+offset for x in tri) for tri in ids)
    drop=sum(sum(q.values()) for q in available.values())
    print('PATCH',model,section,before,drop,len(tris),'max',largest,'area',round(area*1e4,2),'rings',len(rings),'omit',missed,flush=True)
    bm.free()
    if not tris:return
    objname=model+'_'+section
    data=bpy.data.meshes.new(objname)
    data.from_pydata(vs,[],tris)
    data.update()
    obj=bpy.data.objects.new(objname,data)
    bpy.context.collection.objects.link(obj)

for path in sorted(folder.glob('*.fbx')):
    name=path.stem
    if not name[0].islower():continue
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.wm.fbx_import(filepath=str(path))
    inputs=list(bpy.context.selected_objects)
    parts=defaultdict(list)
    for obj in inputs:
        if obj.type=='MESH':
            parts[anchor(name,obj.name.split('.')[0])].append(obj)
    for group,objects in parts.items():seal(name,group,objects)
    for item in inputs:bpy.data.objects.remove(item,do_unlink=True)
bpy.ops.export_scene.fbx(filepath=str(output),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)


