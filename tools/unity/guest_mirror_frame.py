"""Bake the fixed, 11 degree accessible basin surround.

Blender -b --factory-startup -t 2 -P guest_mirror_frame.py -- GuestMirrorFrame.fbx
Use the existing Reflectors.fbx for the silver. This mesh closes the rear and
both cheeks. The world panel and this opening share a physical plane.

Local Hwayang-Photos-40.zip / 26-Muljonsuite (wood and round vanity),
27-Muljonbath, 28-Geumseongbath, 29-Geumsadambath, 30-Muljonbath2
(restrained tile and trim palette, not a view of the basin mirror).
The original E/F slide volumes were unavailable. Dimensions, brass-brown trim
and location follow roadview-suites.js and guest_glass.py. The adjustment is
inferred for a 0.906 m player eye. It is not a measured historic fixture.
https://www.bobrick.com/wp-content/uploads/B-294_td.pdf (bottom hinge)
https://www.bobrick.com/wp-content/uploads/B-293_td.pdf (closed tapered sides)
Only the mounting principles are referenced. No manufacturer artwork imported.
"""
import sys
from pathlib import Path
from math import radians, cos, sin
import bpy
import bmesh

bpy.ops.wm.read_factory_settings(use_empty=True)
slope = radians(11)
vertices, faces, pigments = [], [], []
# Coordinates relative to silver centre. World-facing normal is Blender -Y.
def ring(a, b, radius, offset, flush=False):
    ids = []
    for sx, sz, base in [(1,1,0), (-1,1,90), (-1,-1,180), (1,-1,270)]:
        for quarter in range(6):
            t = radians(base + 18*quarter)
            x = sx*(a-radius) + radius*cos(t)
            z = sz*(b-radius) + radius*sin(t)
            ids.append(len(vertices))
            if flush:
                vertices.append((x, -offset, z))
            else:
                vertices.append((x, -z*sin(slope)-offset*cos(slope),
                                 z*cos(slope)-offset*sin(slope)))
    return ids

def face(indices, tint):
    faces.append(indices)
    pigments.append(tint)

def bridge(back, front, tint):
    for i in range(len(back)):
        face([back[i-1], back[i], front[i], front[i-1]], tint)

# The existing wall mirror behind the insert is 672 x 683 mm.
# Back edge, chamfered cheeks, wood bead, satin lip, seal and
# a cool passive silver backing behind the live reflection surface.
profile = [
    (.3360,.3420,.009,-.0960,0x634835,True),
    (.3390,.3450,.011,-.0910,0x836348,True),
    (.3390,.3450,.011,-.0190,0x967449,False),
    (.3385,.3445,.011,-.0175,0x533c2c,False),
    (.3385,.3445,.011,-.0150,0x735239,False),
    (.3400,.3460,.012,-.0130,0xb38e60,False),
    (.3400,.3460,.012, .0000,0xa88455,False),
    (.3394,.3454,.012, .0022,0xc29964,False),
    (.3375,.3435,.011, .0035,0xd8b47f,False),
    (.3340,.3400,.010, .0040,0xb48d5b,False),
    (.3120,.3170,.010, .0040,0xa98a56,False),
    (.3090,.3140,.009, .0030,0x957046,False),
    (.3075,.3125,.009, .0020,0x684930,False),
    (.3060,.3110,.009, .0025,0xb9ae91,False),
    (.3040,.3090,.008, .0020,0xc8bfab,False),
    (.3028,.3078,.008, .0012,0x554c43,False),
    (.3028,.3078,.008,-.0020,0x37342f,False),
]
for i,(a,b,r,d,color,flush) in enumerate(profile):
    current = ring(a,b,r,d,flush)
    if i: bridge(last,current,color)
    else: face(current[::-1],color)
    last = current
face(last,0xaab9ba)
mesh = bpy.data.meshes.new("Basin angled surround")
mesh.from_pydata(vertices, [], faces)
mesh.update()
assert not mesh.validate()
bm = bmesh.new()
bm.from_mesh(mesh)
assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
assert bm.calc_volume(signed=True)>0
bm.free()
attr = mesh.color_attributes.new(name="Color", type="BYTE_COLOR", domain="CORNER")
for poly, tint in zip(mesh.polygons,pigments):
    rgb = tuple(((tint>>shift)&255)/255 for shift in (16,8,0))
    for li in poly.loop_indices:
        attr.data[li].color_srgb=(*rgb,1)
obj=bpy.data.objects.new("Basin angled surround",mesh)
bpy.context.collection.objects.link(obj)
bpy.context.view_layer.update()
print("Basin frame",len(vertices),len(faces),"dimensions",tuple(obj.dimensions))
output=Path(sys.argv[-1])
assert output.suffix.lower()==".fbx"
bpy.ops.export_scene.fbx(filepath=str(output),object_types={"MESH"},
    axis_forward="-Z",axis_up="Y",bake_space_transform=True,
    colors_type="SRGB",use_metadata=False,add_leaf_bones=False)
