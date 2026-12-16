"""Run in Blender after mascots.py and freeze32.py. Test in hand-local Unity axes."""
from pathlib import Path
from math import radians
import gzip
import struct
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

assets = Path(__file__).resolve().parents[2] / "unity/Assets/Valley/Resources/ValleyDemo"
data = gzip.decompress((assets / "Mascots.valleymesh").read_bytes())
tracks = list(struct.iter_unpack("<21f", (assets / "Freeze32.bytes").read_bytes()))
meshes = {}
colors = {}
offset = 8
for _ in range(struct.unpack_from("<i", data, 4)[0]):
    index, _, count, size, _ = struct.unpack_from("<5i", data, offset)
    offset += 20
    verts = [Vector((x, y, -z)) for x, y, z in struct.iter_unpack(
        "<3f17x", data[offset:offset+29*count])]
    colors[index] = list(struct.iter_unpack("<26x3B", data[offset:offset+29*count]))
    offset += count*29
    faces = list(struct.iter_unpack("<3i", data[offset:offset+size*4]))
    offset += size*4
    meshes[index] = (verts, faces)
assert offset == len(data) and len(tracks) == 41


def tree(index, at, angle=0):
    vertices, faces = meshes[index]
    rotation = Matrix.Rotation(radians(angle), 3, "X")
    return BVHTree.FromPolygons([rotation @ v + at for v in vertices], faces, all_triangles=True)


origin = Vector((0, -.033, .0251))
case = tree(28, origin)
palm = tree(8, Vector())
centres = [origin + Vector(((i//2-4.5)*.017, (i%2-.5)*.017, .0102)) for i in range(20)]
gap = min(case.find_nearest(v)[3] for v in meshes[8][0])
print("Palm clearance (mm)", gap*1000)
assert gap < .001
minimum = 1
for tick in range(401):
    i = min(39, tick//10)
    curl = 8 + tracks[i][17] + (tracks[i+1][17]-tracks[i][17])*(tick/10-i)
    for index in (8, 20, 21, 22, 23):
        hand = palm if index == 8 else tree(index, Vector((0, -.078, 0)), -curl)
        assert not hand.overlap(case), (tick, index)
        minimum = min(minimum, min(hand.find_nearest(v)[3] for v in centres)-.008)
assert minimum > 0, minimum
print("PASS 401 samples, five hand meshes, 20 glass envelopes. Glass clearance (mm)", minimum*1000)

# Check the rigid costume in hand coordinates. The rounded wrist socket joins
# the hand inside a 36 mm radius, so exclude only that buried joint region.
import json
from mathutils import Quaternion

recipe = json.loads((assets / "Rig.json").read_text(encoding="utf-8-sig"))
motion = gzip.decompress((assets / "Motion.bytes").read_bytes())
stride = (len(recipe["bones"]) + 2)*40
samples = recipe["frames"]
start = len(motion) - samples*stride
for base in (6, 12):
    arm = tree(base+1, Vector())
    upper, _ = meshes[base]
    # The two upper skin rings buried under the cloth must stay inside its hem.
    side = 1 if base == 12 else -1
    for level, cx, rx, rz in ((-.145,.031,.098,.097),(-.129,.028,.095,.094)):
        ring = [v for v in upper if abs(v.y-level) < 1e-6]
        assert len(ring) >= 28
        ratio = max(((v.x-side*cx)/rx)**2 + (v.z/rz)**2 for v in ring)
        assert ratio < .98, (level, ratio)
        print("Upper arm", base, "height", level, "max normalized radius", ratio**.5)
    verts, faces = meshes[base+2]
    exposed = [f for f in faces if min(verts[k].length for k in f) > .036]
    assert exposed
    hits = []
    for frame in range(samples):
        values = struct.unpack_from("<10f", motion, start+frame*stride+(base+4)*40)
        pos = Vector(values[:3])
        rot = Quaternion((values[6], *values[3:6]))
        hand = BVHTree.FromPolygons([pos+rot@v for v in verts], exposed, all_triangles=True)
        if hand.overlap(arm):
            hits.append(frame)
    print("Wrist", base+2, "poses", samples, "outside-socket hits", len(hits), hits[:6])
    assert not hits


# The patrol pair uses the first two Blender cars on the right hand.
data = gzip.decompress((assets.parent / "ValleyGear/Toys34.valleymesh").read_bytes())
offset = 8
for car in range(2):
    index, _, count, size, _ = struct.unpack_from("<5i", data, offset)
    offset += 20
    verts = [Vector((x, y, -z)) for x, y, z in struct.iter_unpack("<3f17x", data[offset:offset+29*count])]
    colors[30+car] = list(struct.iter_unpack("<26x3B", data[offset:offset+29*count]))
    offset += count*29
    faces = list(struct.iter_unpack("<3i", data[offset:offset+size*4]))
    offset += size*4
    meshes[30+car] = (verts,faces)
    assert index == car
    toy = tree(30+car, Vector((0,-.064,.0355)), 98)
    right_palm = tree(14, Vector())
    assert not toy.overlap(right_palm)
    rotation = Matrix.Rotation(radians(98), 3, "X")
    clearance = min(right_palm.find_nearest(rotation@v+Vector((0,-.064,.0355)))[3] for v in verts)
    print("Car", car, "nearest vertex to palm mm", clearance*1000)
    assert clearance < .001
    old_hits = 0
    for tick in range(33,368):
        i = tick//10
        def channel(n):
            return tracks[i][n]+(tracks[i+1][n]-tracks[i][n])*(tick/10-i)
        for digit in range(4):
            original = (27+3*digit)*(1-.76*channel(11)/72)
            curl = channel(18+digit) if digit in (1,2) else original
            if digit in (1,2):
                old_hits += bool(toy.overlap(tree(24+digit,Vector((0,-.078,0)),-original)))
            finger = tree(24+digit, Vector((0,-.078,0)), -curl)
            assert not toy.overlap(finger), (car,tick,digit,curl)
    print("PASS car",car,"335 visible phases, old overlapping digit samples",old_hits,"new 0")


# Optional editable close-up of both animated hands in Blender's Z-up space.
import sys
if "--" in sys.argv:
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_end = 41
    for car in range(2):
        for key in (14,24,25,26,27,30+car):
            points, tris = meshes[key]
            mesh = bpy.data.meshes.new(f"Patrol {car} part {key}")
            mesh.from_pydata([(v.x,v.z,v.y) for v in points],[],tris)
            mesh.update()
            attr = mesh.color_attributes.new(name="Paint",type="BYTE_COLOR",domain="POINT")
            for entry, rgb in zip(attr.data,colors[key]):
                entry.color_srgb = (*[x/255 for x in rgb],1)
            obj = bpy.data.objects.new(mesh.name,mesh)
            scene.collection.objects.link(obj)
            obj.location.x = .18*car-.09
            if key == 14:
                continue
            if key >= 30:
                obj.location.yz = (.0355,-.064)
                obj.rotation_euler.x = radians(-98)
                for frame, hidden in [(1,True),(5,False),(38,True)]:
                    obj.hide_viewport = obj.hide_render = hidden
                    obj.keyframe_insert("hide_viewport", frame=frame)
                    obj.keyframe_insert("hide_render", frame=frame)
            else:
                obj.location.z = -.078
                d = key-24
                for frame, track in enumerate(tracks,1):
                    angle = track[18+d] if d in (1,2) else (27+3*d)*(1-.76*track[11]/72)
                    obj.rotation_euler.x = radians(angle)
                    obj.keyframe_insert("rotation_euler",frame=frame)
    for area in bpy.context.screen.areas:
        if area.type == "VIEW_3D":
            space = area.spaces.active
            space.shading.color_type = "VERTEX"
            space.region_3d.view_location = (0,.02,-.065)
            space.region_3d.view_distance = .44
    scene.frame_set(17)
    bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[-1]).resolve()))
