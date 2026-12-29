"""One tiled flood sheet plus separate broken glaze and aggregate particle meshes."""
import bpy,sys,random,math,bmesh
from pathlib import Path
dest=Path(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(129)
bpy.ops.mesh.primitive_grid_add(x_subdivisions=20,y_subdivisions=20,size=1)
bpy.context.object.name="Ripples"

def chip(name,count,width,depth,bend):
    # Radial perimeter ordered around the break. Two offset lips give the fracture
    # a chipped bevel around both faces. Porcelain follows the curve of the bowl.
    vertices=[]
    faces=[]
    outline=[]
    for i in range(count):
        theta=(i+rng.uniform(-.24,.24))*math.tau/count
        radius=rng.uniform(.56,1.1) if i else 1.14
        outline.append((.5*radius*math.cos(theta),width*.5*radius*math.sin(theta)))
    for ring,(size,z) in enumerate(((.83,-1),(1,-.48),(.97,.39),(.86,1))):
        for x,y in outline:
            f=size*rng.uniform(.95,1.05)
            vertices.append((x*f,y*f,bend*(x*f)**2+depth*(z+rng.uniform(-.28,.28))))
        if ring:
            for i in range(count):
                a=(ring-1)*count+i
                b=(ring-1)*count+(i+1)%count
                faces.append((a,b,b+count,a+count))
    for start,z in ((0,-1),(3*count,1)):
        center=len(vertices)
        vertices.append((0,0,z*depth))
        for i in range(count):
            face=(center,start+i,start+(i+1)%count)
            faces.append(face if z>0 else face[::-1])
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces)
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    assert bm.calc_volume(signed=True)>0
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    ob=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(ob)

for i in range(4):
    chip("Shard"+str(i),7+i,(.65,.86,.48,.94)[i],(.24,.17,.13,.29)[i],.05)
    chip("Glaze"+str(i),6+i,(.35,.72,.87,.51)[i],(.07,.044,.066,.052)[i],(.48,.30,.56,.18)[i])
path=str(dest/'FloodDetail.fbx')
bpy.ops.export_scene.fbx(filepath=path,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
assert len(bpy.context.scene.objects)==9
for ob in bpy.context.scene.objects:
    if ob.name=="Ripples":continue
    bm=bmesh.new()
    bm.from_mesh(ob.data)
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    print(ob.name,len(bm.faces),bm.calc_volume(signed=True))
    assert bm.calc_volume(signed=True)>0
    bm.free()
