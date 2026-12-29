"""Bake Blender face removals for donor seats overlapping the live upholstery.
blender -b --factory-startup -P tools/unity/bake_fleet_seats.py -- [output.bytes]
The original face order must survive until fairing UV correction has run.
"""
from pathlib import Path
import struct
import sys

import bpy
import bmesh
import numpy as np

fleet = Path(__file__).resolve().parents[2] / "unity/Assets/Valley/Resources/Fleet"
args = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
dest = Path(args[0]) if args else fleet / "SeatCuts.bytes"
if len(args) > 1:
    fleet = Path(args[1])


def island(vertices, triangles, expected):
    # Weld for selection only. The exported source keeps the original UV seams.
    _, ids = np.unique(vertices.round(4), axis=0, return_inverse=True)
    linked = ids.ravel()[triangles]
    components = np.arange(linked.max()+1)
    while True:
        previous = components.copy()
        np.minimum.at(components, linked, components[linked].min(axis=1)[:, None])
        components = components[components]
        if np.array_equal(components, previous):
            break
    links = components[linked[:, 0]]
    keys, counts = np.unique(links, return_counts=True)
    target, = keys[counts == expected]
    selected = links == target
    chair = vertices[triangles[selected]]
    assert abs(chair[..., 0]).max() < .742
    assert chair[..., 1].min() > .48 and chair[..., 1].max() < 1.34
    assert chair[..., 2].min() > -1.01 and chair[..., 2].max() < .77
    return selected


def cut(key, part, h, vertices, triangles):
    x, y, z = vertices[triangles].mean(axis=1).T
    if part:
        # Linked bucket flanges were partitioned with the door skins by the
        # donor importer. Keep the window seals, roof, door panels and pillars.
        return (abs(x) < .696) & (y < .855) & (z > -1.04) & (z < .55)
    if key in ("S4", "S7"):
        return island(vertices, triangles, 2055 if key == "S4" else 3785)
    if key == "S3":
        # The slab is joined to the footwell below the replacement cushion.
        return (abs(x) < .656) & (y > .365) & (y < .792) & (z > -1.048) & (z < .588)
    if key.startswith("H4"):
        return (abs(x) < .701) & (y > .838) & (y < 1.59) & (z > -.56) & (z < .14)
    # Lower lip of the legacy chair beneath the existing cavity.
    return (abs(x) < .706) & (y > .565) & (y <= .795) & (z > -.68) & (z < h[4]-.075)


def bake(out, key):
    with (fleet / (key+".bytes")).open("rb") as src:
        src.seek(struct.unpack("<i", src.read(4))[0], 1)
        h = np.fromfile(src, "<f4", 10)
        for part in range(5 if key.startswith("S") else 1):
            n, c = struct.unpack("<ii", src.read(8))
            points = np.fromfile(src, "<f4", n*5).reshape(-1, 5)[:, :3]
            tris = np.fromfile(src, "<i4", c).reshape(-1, 3)
            mesh = bpy.data.meshes.new(key + "_seats")
            mesh.from_pydata(points.tolist(), [], tris.tolist())
            mesh.update()
            bm = bmesh.new()
            bm.from_mesh(mesh)
            assert len(bm.faces) == len(tris)
            index = bm.faces.layers.int.new("source")
            remove = cut(key, part, h, points, tris)
            doomed = []
            for face in bm.faces:
                face[index] = face.index
                if remove[face.index]:
                    doomed.append(face)
            bmesh.ops.delete(bm, geom=doomed, context="FACES")
            deleted = np.ones(len(tris), dtype=bool)
            for face in bm.faces:
                deleted[face[index]] = False
            assert np.array_equal(deleted, remove)
            bm.to_mesh(mesh)
            bm.free()
            assert len(mesh.polygons) + deleted.sum() == len(tris)
            bpy.data.meshes.remove(mesh)
            # Match Unity's winding swap, checking topology before touching it.
            stamp = 2166136261
            for i in tris[:, [0, 2, 1]].ravel().tolist():
                stamp = ((stamp ^ i) * 16777619) & 0xffffffff
            out.write(struct.pack("<4sBiiI", key.encode(), part, n, c, stamp))
            out.write(np.packbits(deleted, bitorder="little").tobytes())
            print(key, part, int(deleted.sum()), "/", len(tris))


with dest.open("wb") as target:
    for vehicle in ("S4", "S7", "S3", "H1", "H1T", "H2", "H2T", "H4", "H4T"):
        bake(target, vehicle)
