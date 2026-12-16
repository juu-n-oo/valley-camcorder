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
    assert len(files) == 52, len(files)
    assert not problems, problems
    print("PASS", len(files), "posed arms")


    # Each route is an independent clip, with explicit gaps when the arm is hidden.
    import csv
    import math
    from collections import defaultdict
    directory = files[0].parent
    tracks = defaultdict(list)
    with (directory/"motion.csv").open() as stream:
        for row in csv.reader(stream):
            a, b, frame, side, active = map(int, row[:5])
            track = tracks[a, b, side]
            assert len(track) == frame, row
            data = tuple(map(float, row[5:]))
            assert len(data) == 5*active and all(map(math.isfinite, data)), row
            track.append(data)
    slots = [1, 2, 3, 5]
    assert set(tracks) == {(a,b,k) for a in slots for b in slots for k in range(2)}
    scene = bpy.context.scene
    scene.render.fps = 50
    offset = 1
    errors, angles, steps = [], [], []
    for a in slots:
        for b in slots:
            length = len(tracks[a,b,0])
            assert length == len(tracks[a,b,1])
            assert length == 120 if a == b else length >= 10
            scene.timeline_markers.new(f"{a} to {b}", frame=offset)
            for side in range(2):
                track = tracks[a,b,side]
                obj = bpy.data.objects.new(f"Wrist {a}-{b} {'LR'[side]}", None)
                scene.collection.objects.link(obj)
                obj.empty_display_size = .013
                obj.hide_viewport = True
                obj.keyframe_insert("hide_viewport", frame=offset-1)
                prior = None
                for i, sample in enumerate(track):
                    frame = offset+i
                    obj.hide_viewport = not sample
                    obj.keyframe_insert("hide_viewport", frame=frame)
                    if not sample:
                        prior = None
                        continue
                    error, bend, x, y, z = sample
                    errors.append(error)
                    angles.append(bend)
                    obj.location = (x,z,y)
                    obj.keyframe_insert("location", frame=frame)
                    if prior is not None:
                        steps.append(((obj.location-prior).length,a,b,side,i))
                    prior = obj.location.copy()
                obj.hide_viewport = True
                obj.keyframe_insert("hide_viewport", frame=offset+length)
            offset += length
    scene.frame_end = offset-1
    scene.frame_set(1)
    print("steps", offset-1, "active arms",len(errors),"hidden",2*(offset-1)-len(errors),
          "max error mm",max(errors)*1000,"bend",max(angles),"peak step",max(steps))
    assert max(errors) < .001
    # Reconstruct the evaluated skin at every active tick. Reject triangles
    # outside the other surface's bounds before constructing the Blender BVH.
    import numpy as np
    cache = {}

    def integer(src):
        return struct.unpack("<i",src.read(4))[0]

    def posed(src):
        idx = integer(src)
        if idx not in cache:
            n, m = integer(src), integer(src)
            assert 0 < n < 1000000 and 0 < m < 6000000 and m % 3 == 0
            xyz = np.frombuffer(src.read(n*12),"<f4").reshape(n,3)
            data = np.frombuffer(src.read(n*32),[("bone","<i4",4),("w","<f4",4)])
            faces = np.frombuffer(src.read(m*4),"<i4").reshape(-1,3)
            joint, channel = np.nonzero(data["w"])
            homogeneous = np.column_stack((xyz,np.ones(n,dtype="f4")))
            weighted = homogeneous[joint]*data["w"][joint,channel,None]
            cache[idx] = faces, weighted, data["bone"][joint,channel], np.flatnonzero(np.r_[True,np.diff(joint)!=0])
        faces, weighted, bones, starts = cache[idx]
        matrices = np.frombuffer(src.read(integer(src)*48),"<f4").reshape(-1,3,4)
        world = np.add.reduceat(np.einsum("ijk,ik->ij",matrices[bones],weighted),starts,axis=0)
        assert np.isfinite(world).all()
        return world, faces

    def contacts(first, second):
        def subset(mesh, other):
            verts, polys = mesh
            lo = other[0].min(axis=0)-1e-6
            hi = other[0].max(axis=0)+1e-6
            outside = np.zeros(len(verts),dtype=np.uint8)
            for j in range(3):
                outside |= ((verts[:,j]<lo[j]) << (2*j)).astype(np.uint8)
                outside |= ((verts[:,j]>hi[j]) << (2*j+1)).astype(np.uint8)
            relevant = polys[(outside[polys[:,0]] & outside[polys[:,1]] & outside[polys[:,2]])==0]
            used, ids = np.unique(relevant.ravel(),return_inverse=True)
            tree = BVHTree.FromPolygons(verts[used].tolist(),ids.reshape(-1,3).tolist(),all_triangles=True)
            return tree, relevant
        one, faces = subset(first,second)
        two, _ = subset(second,first)
        pairs = one.overlap(two)
        if not pairs:
            return 0,0
        # Conservative upper bound on distance to seam, from whole arm triangles.
        vertices = first[0][faces[[a for a,b in pairs]]]
        return len(pairs), float(np.linalg.norm(vertices,axis=2).max())

    expected = {(a,b,i,k) for (a,b,k),track in tracks.items() for i,sample in enumerate(track) if sample}
    failures = []
    bound = 0
    with (directory/"surfaces.bin").open("rb") as src:
        while expected:
            key = struct.unpack("<4i",src.read(16))
            expected.remove(key)
            fore, sleeve, palm = posed(src),posed(src),posed(src)
            cloth_hits, _ = contacts(fore,sleeve)
            seam, upper = contacts(fore,palm)
            bound = max(bound,upper)
            if cloth_hits or not seam or upper > .023:
                failures.append((key,cloth_hits,seam,round(upper*1000,3)))
        assert not src.read(1)
    print("animated surfaces",len(errors),"max seam triangle radius mm",bound*1000,"exceptions",len(failures),failures[:6])
    assert not failures
    assert max(steps)[0] < .12 and max(angles) < 45
    bpy.ops.wm.save_as_mainfile(filepath=str(directory/"Transition30.blend"), copy=True)
