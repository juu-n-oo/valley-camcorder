"""Original ZULY 00 match props. No downloaded models or textures.
From repository root: blender -b --factory-startup -t 2 --python tools/unity/match_tokens.py
Shared metre scale, object naming and right-to-left conversion with gbb_art.
"""
from pathlib import Path
import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
from gbb_art import bpy, box, cord, pin, groups, finish, math

dest = Path(__file__).resolve().parents[2] / "unity/Assets/Valley/Resources/MatchTokens.fbx"


def tube(name, y, radius, height, x=0, z=0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=radius, depth=height,
                                      location=(-x, -z, y))
    finish(name, min(.002, height*.18))


def cloth(name, begin, end, bottom, top, rows, cols):
    # Sewn edge stripes share the cloth profile. Give both faces real thickness
    # so the low sun still catches a moving edge from behind.
    verts, faces = [], []
    for j in range(rows+1):
        v = bottom+(top-bottom)*j/rows
        for i in range(cols+1):
            u = begin+(end-begin)*i/cols
            x = .024+u*.648
            y = 1.497-v*.364-.055*u+.018*u*math.sin(6.9*u+v)
            z = u*(.068*math.sin(8.4*u+.76*v)+.016*math.cos(17*u+1.18*v))
            verts.append((-x, -z, y))
            if i*j:
                k = len(verts)-1
                faces.append((k-cols-2, k-1, k, k-cols-1))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    for poly in mesh.polygons:
        poly.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.modifiers.new('Folded hem', 'SOLIDIFY').thickness = .003
    finish(name)


# Hoist, ferrule, leather sleeves, rounded gilded cap, removable field socket.
tube('Flag_Chrome', .776, .014, 1.552)
for y in (.27, .49, 1.15, 1.48, 1.526):
    tube('Flag_Brass', y, .019, .018)
tube('Flag_Leather', .38, .017, .204)
tube('Flag_Socket', .022, .149, .044)
tube('Flag_Socket', .085, .047, .14)
for n in range(4):
    a = math.pi*n*.5
    tube('Flag_Socket', .049, .011, .017, .116*math.cos(a), .116*math.sin(a))
bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=10, radius=.036, location=(0,0,1.555))
bpy.ops.object.shade_smooth()
finish('Flag_Brass')
for y in (1.15,1.48):
    cord('Flag_Brass', [(0,y,0),(.039,y,0)], .005)
cloth('Flag_Linen', 0,.058,0,1,6,2)
cloth('Flag_Colour', .058,1,0,.8,6,36)
cloth('Flag_Linen', .058,1,.8,.86,1,36)
cloth('Flag_Colour', .058,1,.86,1,2,36)


def crate(prefix, y, w, d, h):
    box(prefix+'Wood', 0,y+h*.47,0,w,h*.94,d,.018)
    box(prefix+'Lid',0,y+h,0,w+.012,h*.17,d+.012,.009)
    for side in (-1,1):
        x = side*w*.32
        for sign in (-1,1):
            box(prefix+'Leather', x,y+h*.52,sign*(d/2+.004),.032,h*1.06,.01,.003)
            box(prefix+'Brass', x,y+h*.85,sign*(d/2+.012),.044,.045,.012,.005)
            pin(prefix+'Chrome',x,y+h*.85,sign*(d/2+.02),.006,.006)
        box(prefix+'Leather',x,y+h*1.09,0,.032,.008,d+.016,.002)
        for z in (-d*.3,d*.3):
            box(prefix+'Iron',side*(w/2+.005),y+h*.52,z,.011,.06,.04,.003)
        cord(prefix+'Chrome',[(side*(w/2+.008),y+h*.52,-d*.3),
            (side*(w/2+.032),y+h*.59,-d*.23),(side*(w/2+.032),y+h*.59,d*.23),
            (side*(w/2+.008),y+h*.52,d*.3)],.007)
    box(prefix+'Brass',0,y+h*.5,-d*.5-.003,w*.27,h*.21,.01,.004)


# Removable carrier harness. The separate leather back plate and its loops
# share the origin of each cargo mesh; stowed and dropped props omit them.
box('Flag_Sling',0,.142,.056,.139,.265,.034,.013)
tube('Flag_Sling',.082,.025,.164)
for y in (.046,.214):
    box('Flag_Sling',0,y,.021,.062,.031,.069,.008)
    tube('Flag_Sling',y,.029,.031)
    for x in (-.049,.049):
        pin('Flag_Sling',x,y,.036,.0075,.013)
for y in (.025,.245):
    cord('Flag_Sling',[(-.058,y,.036),(.058,y,.036)],.0025)
crate('Box_',.005,.46,.31,.28)
box('Box_Sling',0,.148,.203,.326,.25,.035,.012)
for x in (-.126,.126):
    box('Box_Sling',x,.148,.177,.041,.278,.056,.006)
    cord('Box_Sling',[(x,.292,.178),(x,.319,.13),(x,.319,-.067)],.008)
crate('Cart_',.355,.79,1.09,.55)
box('Cart_Iron',0,.289,0,.98,.11,1.33,.025)
for i in range(5):
    box('Cart_Lid',.186*(i-2),.343,0,.182,.025,1.3,.006)
for j in (-1,1):
    z=.436*j
    pin('Cart_Chrome',0,.196,z,.038,1.036,True)
    for i in (-1,1):
        x=.505*i
        # Wheel groups rotate about the rubber local bounds centre in Unity.
        wheel='Cart_W'+str((j+1)+(i+1)//2)
        pin(wheel+'Rubber',x,.196,z,.193,.107,True)
        for n in range(28):
            a=n*math.pi/14
            box(wheel+'Rubber',x,.196+.193*math.cos(a),z+.193*math.sin(a),.099,.006,.026,0,a)
        pin(wheel+'Chrome',x,.196,z,.126,.126,True)
        pin(wheel+'Rubber',x,.196,z,.056,.138,True)
        for n in range(6):
            a=n*math.pi/3
            bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=.011,depth=.019,
                location=(-.57*i,-z-.087*math.sin(a),.196+.087*math.cos(a)),rotation=(0,math.pi/2,0))
            finish(wheel+'Brass')
for x in (-.37,.37):
    cord('Cart_Iron',[(x,.272,-.57),(x,.272,-.77),(x,.81,-.878)],.021)
pin('Cart_Leather',0,.81,-.878,.028,.792,True)

for name, objects in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.object.convert(target='MESH')
    if len(objects)>1:
        bpy.ops.object.join()
    active=bpy.context.object
    active.name=active.data.name=name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    active.data.calc_loop_triangles()
    print('TOKEN',name,len(active.data.loop_triangles))
bpy.ops.export_scene.fbx(filepath=str(dest),object_types={'MESH'},axis_forward='-Z',
                         axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
