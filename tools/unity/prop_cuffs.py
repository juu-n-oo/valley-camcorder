"""Keep the stationary lip on the body of toy props 20 and 25.

Run Blender in background mode with -- <ScanArms dir> <staging dir>.
The source scans and UV islands remain untouched. The local sloping
partition follows the two visible shoulders of the original painted art.
The matte insert is only visible when the removable piece is carried.
"""
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector

sources, output = map(Path, sys.argv[sys.argv.index("--")+1:])
bpy.ops.wm.read_factory_settings(use_empty=True)

# In the imported game scans, Blender -X,-Y,Z are Unity X,Z,Y.
# Cross section (mm) and painted edge in those original model coordinates.
profiles = {
    "m16":   (-2.8, 95, 24.5, 64.8, 24, 57, -24.2, .165),
    "auga3": (13.1, -120, 28.6, 26.8, 38, -142, -106.6, .166),
}


def link(name, mesh):
    mesh.name = name
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def take(stem, group):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.wm.fbx_import(filepath=str(sources / (stem + ".fbx")))
    imported = list(bpy.context.selected_objects)
    obj = next(o for o in imported if o.name == group)
    mesh = obj.data.copy()
    mesh.transform(obj.matrix_world)
    mesh.update()
    for obj in imported:
        bpy.data.objects.remove(obj, do_unlink=True)
    return mesh


def split(source, label, profile, upper):
    *_, z0, y0, slope = profile
    bm = bmesh.new()
    bm.from_mesh(source)
    bmesh.ops.bisect_plane(
        bm, geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
        plane_co=(0,-.001*z0,.001*y0), plane_no=(0,slope,1),
        dist=1.e-8, clear_inner=upper, clear_outer=not upper,
    )
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    if not bm.faces:
        bm.free()
        return None
    mesh=bpy.data.meshes.new(label)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    assert len(mesh.vertices)
    if source.uv_layers.active:
        assert mesh.uv_layers.active
    link(label, mesh)
    return mesh


def neck(stem, profile, top):
    x,z,w,d,height,z0,y0,slope = profile
    vertices, faces = [], []
    def ring(h, trim, slanted=False):
        r=w*.5-trim
        s=d*.5-trim
        edge=1.8
        points=[(-r+edge,-s),(r-edge,-s),(r,-s+edge),(r,s-edge),
                (r-edge,s),(-r+edge,s),(-r,s-edge),(-r,-s+edge)]
        start=len(vertices)
        for u,v in points:
            y = y0+slope*(z+v-z0) if slanted else top
            vertices.append((-(x+u)*.001,-(z+v)*.001,(y+h)*.001))
        if start:
            for i in range(8):
                a=start+i
                b=start+(i+1)%8
                faces.append((a-8,b-8,b,a))
    # A lip tucks under the painted surface, meeting its slant on both
    # sides. The four top rings form a rolled edge and recessed interior.
    ring(-2.1,.4,True)
    ring(-.5,0,True)
    ring(1.3,0,True)
    ring(2.2,.65,True)
    ring(height-3.4,.65)
    ring(height-2.8,.36)
    ring(height-.9,.36)
    ring(height,1.1)
    ring(height,2.0)
    ring(height-.65,2.6)
    ring(height-6.8,2.6)
    faces.append(tuple(range(len(vertices)-8,len(vertices))))
    faces.append(tuple(range(7,-1,-1)))
    mesh=bpy.data.meshes.new(stem+"_Neck")
    mesh.from_pydata(vertices,[],faces)
    mesh.update()
    link(stem+"_Neck",mesh)


def socket(name, profile):
    # The scan had no lip inside the original seam. Make a shallow, hollow
    # shadow return following the new painted edge. Its opening exceeds
    # the travelling cross-section by 0.7 mm per side.
    x,z,w,d,_,z0,y0,slope = profile
    verts, faces=[], []
    for grow,level in ((2.55,2.04),(2.32,.88),(.98,.88),(.7,1.35),(.7,6.25)):
        r,s=w*.5+grow,d*.5+grow
        edge=1.8
        points=[(-r+edge,-s),(r-edge,-s),(r,-s+edge),(r,s-edge),
                (r-edge,s),(-r+edge,s),(-r,s-edge),(-r,-s+edge)]
        base=len(verts)
        for u,v in points:
            y=y0+slope*(z+v-z0)+level
            verts.append((-(x+u)*.001,-(z+v)*.001,y*.001))
        if base:
            for i in range(8):
                a=base+i
                b=base+(i+1)%8
                faces.append((a-8,b-8,b,a))
    mesh=bpy.data.meshes.new(name+"_Lip")
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    link(name+"_Lip",mesh)


def bounds(mesh):
    return [(round(min(v.co[k]*scale for v in mesh.vertices),3),
             round(max(v.co[k]*scale for v in mesh.vertices),3))
            for k,scale in ((0,-1000),(2,1000),(1,-1000))]


def area(mesh):
    return sum(f.area for f in mesh.polygons)


for name, profile in profiles.items():
    old=take(name,"Clip")
    collar=split(old,name+"_Fixed",profile,True)
    box=split(old,name+"_Box",profile,False)
    diff=abs(area(old)-area(collar)-area(box))
    assert diff<1.e-6,(name,diff)
    top=1000*max(v.co.z for v in box.vertices)
    neck(name,profile,top)
    socket(name,profile)
    print("Split",name,len(collar.polygons),len(box.polygons),"areaDelta",diff,"bounds",bounds(box))
    interior=take("Linings",name+"_Clip")
    upper=split(interior,name+"_Inside",profile,True)
    lower=split(interior,name+"_Floor",profile,False)
    total=sum(area(m) for m in (upper,lower) if m)
    assert abs(area(interior)-total)<1.e-6
    print("Lining",name,round(total,8),bool(upper),bool(lower))
    bpy.data.meshes.remove(old)
    bpy.data.meshes.remove(interior)

path=output/"WellSeams.fbx"
bpy.ops.export_scene.fbx(filepath=str(path),object_types={'MESH'},axis_forward='-Z',
                         axis_up='Y',bake_space_transform=True,use_metadata=False,
                         add_leaf_bones=False, bake_anim=False)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.fbx_import(filepath=str(path))
for obj in bpy.context.scene.objects:
    obj.data.transform(obj.matrix_world)
    print(obj.name,bounds(obj.data),len(obj.data.uv_layers))
    if obj.name.endswith(("_Box","_Fixed")):
        assert len(obj.data.uv_layers)>0
for name, profile in profiles.items():
    box=bpy.data.objects[name+"_Box"].data
    shaft=bpy.data.objects[name+"_Neck"].data
    rise=max(v.co.z for v in shaft.vertices)-max(v.co.z for v in box.vertices)
    assert abs(1000*rise-profile[4])<.002
    assert bpy.data.objects[name+"_Fixed"].data.polygons
    print("Rise",name,round(1000*rise,4),"mm")
print("Parts",len(bpy.context.scene.objects),"bytes",path.stat().st_size)

