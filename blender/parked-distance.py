"""Build distant variants from the supplied Starex and Sonata art already
fitted in World.json. Geometry, coating and pivot remain in VCM space.
Run blender -b --factory-startup -t 2 -P blender/parked-distance.py [-- destination]
"""
from pathlib import Path
import gzip
import json
import struct
import sys

import bpy
import numpy as np

root = Path(__file__).resolve().parents[1] / "unity/Assets/Valley"
target = (Path(sys.argv[sys.argv.index("--")+1]) if "--" in sys.argv
          else root / "Resources/ParkedDistance.valleymesh")
source = root / "Source"
world = json.loads((source / "World.json").read_text(encoding="utf-8-sig"))
vehicles = {m: o["kind"] for o in world["objects"] if o.get("car", -1) >= 0 for m in o["meshes"]}
vtx = np.dtype([("p", "<3f"), ("n", "<3h"), ("uv", "<2f"), ("color", "3u1")])
assert vtx.itemsize == 29


def sources():
    for path in sorted((source / "Meshes").glob("*.valleymesh")):
        with gzip.open(path, "rb") as f:
            magic, count = struct.unpack("<4si", f.read(8))
            assert magic == b"VCM1"
            for _ in range(count):
                i, mat, n, indices, w = struct.unpack("<5i", f.read(20))
                raw = f.read(29*n+indices*w)
                if i not in vehicles or indices < 3*2200:
                    continue
                # Keep fragile panes, lamps, and optically thin details on
                # their original topology. A changing dent stays on LOD0.
                if vehicles[i] not in ("carBody", "carLid", "carDoor", "carCabin", "carTrim", "carTire", "carStorage"):
                    continue
                points = np.frombuffer(raw, vtx, n)
                faces = np.frombuffer(raw, "<u"+str(w), indices, n*29).reshape((-1, 3))
                yield i, mat, points, faces


def collapse(idx, pts, faces):
    # Vertex islands are already split at UV seams, creases and coatings.
    # Do not weld across them. Carry the authored normal, UV and extended
    # pigments on the point domain as Blender contracts edges.
    mesh = bpy.data.meshes.new("LOD "+str(idx))
    mesh.from_pydata(pts["p"].tolist(), [], faces.tolist(), shade_flat=False)
    for key in ("n", "uv", "color"):
        a = mesh.attributes.new(name="source_"+key, type="FLOAT_VECTOR", domain="POINT")
        xyz = np.zeros((len(pts), 3), dtype=np.float32)
        xyz[:, :pts[key].shape[1]] = pts[key]
        a.data.foreach_set("vector", xyz.ravel())
    mesh.update()
    obj = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    mod = obj.modifiers.new("Preserve islands", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.use_collapse_triangulate = True
    mod.ratio = .17 if vehicles[idx] in ("carBody", "carDoor", "carLid") else .095
    evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    low = evaluated.to_mesh()
    try:
        low.calc_loop_triangles()
        out = np.zeros(len(low.vertices), dtype=vtx)
        xyz = np.empty((len(out), 3), dtype=np.float32)
        low.vertices.foreach_get("co", xyz.ravel())
        assert np.isfinite(xyz).all()
        out["p"] = xyz
        for key in ("n", "uv", "color"):
            low.attributes["source_"+key].data.foreach_get("vector", xyz.ravel())
            assert np.isfinite(xyz).all()
            if key == "n":
                length = np.linalg.norm(xyz, axis=1)
                near_zero = length < 1
                length[near_zero] = 1
                xyz *= (32767 / length)[:, None]
                xyz[near_zero] = np.array([v.normal[:] for v in low.vertices if near_zero[v.index]],
                                          dtype=np.float32).reshape(-1, 3) * 32767
                out[key] = np.rint(xyz).clip(-32767,32767)
            elif key == "color":
                out[key] = np.rint(xyz).clip(0,255)
            else:
                out[key] = xyz[:, :2]
        tris = np.empty(len(low.loop_triangles)*3, dtype=np.int32)
        low.loop_triangles.foreach_get("vertices", tris)
        if len(tris) < 3 or len(tris) > faces.size*.82:
            return None
        assert tris.min() >= 0 and tris.max() < len(out)
        # Reject outliers; an isolated sharp edge must not extend beyond the
        # nearby original or shrink its extremities when seen in silhouette.
        edge = max(float(abs(fn(out["p"], axis=0)-fn(pts["p"], axis=0)).max()) for fn in (np.min, np.max))
        if edge > .026:
            print("KEEP", idx, "bounds", edge)
            return None
        return out, tris.astype("<u2" if len(out) < 65536 else "<u4"), edge
    finally:
        evaluated.to_mesh_clear()
        bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.meshes.remove(mesh)


bpy.ops.wm.read_factory_settings(use_empty=True)
chunks = []
before = after = 0
for idx, mat, pts, faces in sources():
    reduced = collapse(idx, pts, faces)
    if reduced:
        out, tris, error = reduced
        before += len(faces)
        after += len(tris)//3
        print("PARK", idx, mat, len(faces), len(tris)//3, "edge", round(error, 5), flush=True)
        chunks.append(struct.pack("<5i",idx,mat,len(out),len(tris),tris.itemsize)+out.tobytes()+tris.tobytes())
assert before > after > 0
with target.open("wb") as f, gzip.GzipFile(filename="", fileobj=f, mode="wb",mtime=0) as stream:
    stream.write(struct.pack("<4si",b"VCM1",len(chunks)))
    for payload in chunks:
        stream.write(payload)
print("DISTANT", len(chunks), before, after, target.stat().st_size)
