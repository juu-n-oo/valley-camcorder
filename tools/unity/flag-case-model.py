"""Blender source for the animated slot-five prop. Run with -- output.fbx source.blend."""
import sys, bpy, math
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0

def finish(name, bevel=0):
    o=bpy.context.object
    o.name=name
    if bevel:
        mod=o.modifiers.new("Moulded edge","BEVEL")
        mod.width=bevel
        mod.segments=4
        o.modifiers.new("Face normals","WEIGHTED_NORMAL")
    return o

def box(name,x,y,z,b=.002):
    bpy.ops.mesh.primitive_cube_add(size=1)
    bpy.context.object.dimensions=(x,z,y)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    return finish(name,b)

def cyl(name,r,h):
    bpy.ops.mesh.primitive_cylinder_add(vertices=48,radius=r,depth=h)
    return finish(name,min(.0015,h*.14))

def hollow(o,c,at):
    c.location=at
    bpy.context.view_layer.objects.active=o
    mod=o.modifiers.new("Opening","BOOLEAN")
    mod.operation='DIFFERENCE'
    mod.object=c
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(c,do_unlink=True)

case=box("Case",.166,.155,1.02,.009)
hollow(case,box("Interior",.155,.144,1.09,.006),(0,-.044,0))
# Right shoulder carry. Blender +X becomes Unity -X (cheek and clips).
# A rounded slot opens at the back edge of this wall only.
arc=[(.057*math.cos(i*math.pi/48),-.057*math.sin(i*math.pi/48)) for i in range(49)]
# Sweep from the rear edge toward the muzzle, leaving the opposite wall solid.
profile_yz=[(.082,.057)]+[(z,y) for y,z in arc]+[(.082,-.057)]
n=len(profile_yz)
mesh=bpy.data.meshes.new('Port cutter')
mesh.from_pydata([(x,y,z) for x in [-.021,.021] for y,z in profile_yz],[],
                 [tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)])
mesh.update()
cut=bpy.data.objects.new('Port',mesh)
bpy.context.collection.objects.link(cut)
hollow(case,cut,(.082,.446,0))
lid=box("Lid",.18,.169,.241,.009)
hollow(lid,box("Cap lining",.17,.159,.26,.007),(0,.018,0))
lip=box("Lip",.185,.174,.014)
hollow(lip,box("Clearance",.169,.158,.03),(0,0,0))
box("GripPlate",.077,.012,.086,.005)
cyl("Grip",.033,.156)
cyl("GripRim",.036,.009)
box("Console",.072,.036,.217,.005)
box("Button",.033,.012,.035)
box("Bezel",.041,.006,.045)
cyl("Socket",.012,.009)
cyl("Plug",.009,.035)
cyl("Pin",.003,.014)
bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=16,radius=.011)
finish("Lamp")
box("Tape",.0014,.035,.099,.0005)
cyl("Capsule",.031,.695)
cyl("Stripe",.032,.008)
cyl("Tail",.027,.014)
# Revolved silhouette, layered paper collar and rounded tip.
verts=[]; faces=[]
for j,(z,r) in enumerate([(-.1,.031),(-.095,.032),(-.077,.032),(-.075,.031),(-.073,.032),(-.02,.029),(.045,.02),(.085,.009),(.099,.003),(.100,.001)]):
    for i in range(40):
        a=i*math.pi/20
        verts.append((r*math.cos(a),r*math.sin(a),z))
        k=j*40+i
        h=j*40+(i+1)%40
        if j: faces.append((k-40,h-40,h,k))
def mesh(name,v,f,b):
    m=bpy.data.meshes.new(name)
    m.from_pydata(v,[],f)
    m.update()
    o=bpy.data.objects.new(name,m)
    bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active=o
    finish(name,b)
mesh("Nose",verts,faces+[tuple(range(360,400))],0)
for f in bpy.context.object.data.polygons:f.use_smooth=True
def profile(name,points,w):
    n=len(points)
    mesh(name,[(x,y,z) for x in (-w,w) for y,z in points],
         [tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],.00045)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.object.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
profile("Blade",[(-.09,.013),(.063,.013),(.09,-.013),(-.063,-.013)],.001)
profile("Jaw",[(-.026,.006),(-.004,.001),(.023,-.003),(.023,-.006),(-.002,-.004),(-.026,.002)],.004)
box("Score",.0026,.027,.0008,.00015)
box("Rocker",.019,.019,.052)
box("Switch",.015,.008,.036)
cyl("Sleeve",.005,.027)
cyl("Hinge",.003,.011)
def cord(name,points,r):
    data=bpy.data.curves.new(name,'CURVE')
    data.dimensions='3D'
    data.bevel_depth=r
    data.bevel_resolution=2
    data.resolution_u=6
    sp=data.splines.new('BEZIER')
    sp.bezier_points.add(len(points)-1)
    for p,(x,y,z) in zip(sp.bezier_points,points):
        p.co=(-x,-z,y)
        p.handle_left_type=p.handle_right_type='AUTO'
    o=bpy.data.objects.new(name,data)
    bpy.context.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active=o
    bpy.ops.object.convert(target='MESH')
for i in range(2):
    z=-.21-i*.013
    cord("Loop"+str(i),[(0,.098,.008),(-.058,.084,.07),(-.087,.064,.055),(-.088,-.063,.029),(-.067,-.082,.012),(.07,-.082,z),(.086,-.065,z),(.086,.065,z),(.061,.097,z),(.031,.118,z),(-.031,.118,z),(-.086,.067,z),(-.09,.036,z-.033),(-.119,-.035-i*.035,-.32),(-.116,.025-i*.054,-.43)],.0034)
cord("Remnant",[(0,0,0),(.046,.002,.006),(.089,0,.017),(.143,-.008,.02)],.0016)
cord("Trim",[(0,.035,.01),(-.026,.021,.075),(-.03,.009,.136),(-.02,.024,.178),(0,.031,.19)],.0016)
bpy.ops.wm.save_as_mainfile(filepath=sys.argv[-1])
bpy.ops.export_scene.fbx(filepath=sys.argv[-2],object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
