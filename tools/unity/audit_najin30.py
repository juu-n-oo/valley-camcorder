"""Run with Blender on the .blend saved by najin_look21.py."""
import bpy
import json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

folder = Path(__file__).resolve().parents[2]/"unity/Assets/Valley/Resources/NajinPlayer"
rig = json.loads((folder/"Character.json").read_text())["rig"]


def joint(k):
    x, y, z = rig[k]["at"]
    return Vector((x, z, y))


def surface(mesh, vertices):
    return BVHTree.FromPolygons(vertices, [poly.vertices[:] for poly in mesh.polygons])


for side in range(2):
    upper = 3+side*2
    elbow = joint(upper+1)
    wrist = joint(23+side)*2-elbow
    axis = (wrist-elbow).normalized()
    cloth = bpy.data.meshes["Tailored sleeve %d" % (8+side)]
    sleeve = surface(cloth, [v.co for v in cloth.vertices])
    for part in (2+side, 4+side):
        mesh = bpy.data.meshes["Bind %02d" % part]
        vertices = [v.co for v in mesh.shape_keys.key_blocks["LookLock fit"].data]
        contacts = sleeve.overlap(surface(mesh, vertices))
        print("Sleeve", side, "skin", part, "intersecting triangle pairs", len(contacts))
        assert not contacts
        if part >= 4:
            end = max((v-wrist).dot(axis) for v in vertices)
            print("Distal axial offset (mm)", end*1000)
            assert -.006 < end < .004
print("PASS both sleeves and forearm ends in Blender bind pose")

# Optional data from --valley-marble-review. Each file contains arm, sleeve,
# hand in world metres relative to the evaluated forearm endpoint.
from mathutils.geometry import intersect_ray_tri
import struct
import sys


def read_surface(stream):
    n, m = struct.unpack("<ii", stream.read(8))
    assert 0 < n < 1000000 and 0 < m < 6000000 and m % 3 == 0
    points = [Vector(v) for v in struct.iter_unpack("<3f", stream.read(12*n))]
    triangles = list(struct.iter_unpack("<3i", stream.read(4*m)))
    return BVHTree.FromPolygons(points, triangles, all_triangles=True), points, triangles


def crosses(tri, other):
    a,b,c = (v*1000 for v in other)
    for i,v in enumerate(tri):
        edge = (tri[i-1]-v)*1000
        if edge.length < .0001:
            continue
        hit = intersect_ray_tri(a,b,c,edge.normalized(),v*1000,True)
        if hit is not None and (hit-v*1000).length <= edge.length+.0001:
            yield hit.length/1000


if "--" in sys.argv:
    files = sorted(Path(sys.argv[sys.argv.index("--")+1]).glob("*.pose"))
    problems = []
    for path in files:
        with path.open("rb") as stream:
            arm, points, faces = read_surface(stream)
            cloth, _, _ = read_surface(stream)
            hand, hp, hf = read_surface(stream)
            assert not stream.read(1)
        fabric = len(arm.overlap(cloth))
        hits = arm.overlap(hand)
        reach = 0
        for a, b in hits:
            one = [points[k] for k in faces[a]]
            two = [hp[k] for k in hf[b]]
            reach = max([reach, *crosses(one,two), *crosses(two,one)])
        print(path.stem, "sleeve", fabric, "wrist pairs", len(hits), "reach mm", round(reach*1000, 2))
        if fabric or not hits or reach > .023:
            problems.append(path.stem)
    assert len(files) == 22, len(files)
    assert not problems, problems
    print("PASS", len(files), "posed arms")
