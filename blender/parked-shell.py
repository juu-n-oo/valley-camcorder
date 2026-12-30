"""Combine the existing distant coatings of parked cars, in Blender.

Run from Blender with -b --factory-startup -P blender/parked-shell.py
or append -- path/to/Assets/Valley path/to/output for a staged build.
No UV remapping, decimation, new faces or material/normal substitutions.
The grade survey moves tyres & hubs independently. Leave them, the glass,
moving van panels and their optical replacements on their original pivots.
"""
import gzip
import json
import struct
import sys
from collections import defaultdict
from pathlib import Path
import bpy
import numpy as np

args = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
base = Path(args[0]) if args else Path(__file__).resolve().parents[1]/"unity/Assets/Valley"
dest = Path(args[1]) if args else base/"Resources"
parts = json.loads((base/"Source/World.json").read_text(encoding="utf-8-sig"))["objects"]
wheels = json.loads((base/"Resources/ValleyMap/Fixtures.json").read_text(encoding="utf-8-sig"))["wheels"]
moving = {i[key] for i in wheels for key in ("id", "hub")}
models = {}
cars = defaultdict(list)
point = np.dtype([("p", "<3f"), ("n", "<3h"), ("uv", "<2f"), ("color", "3u1")])
for j, k in enumerate(parts):
    if k.get("car", -1) >= 0:
        cars[k["car"]].append(j)
        models.update((i, None) for i in k["meshes"])


def read(source):
    with gzip.open(source, "rb") as f:
        magic, count = struct.unpack("<4si", f.read(8))
        assert magic == b"VCM1"
        for _ in range(count):
            idx, mat, n, size, width = struct.unpack("<5i", f.read(20))
            raw = f.read(point.itemsize*n+size*width)
            if idx not in models:
                continue
            pts = np.frombuffer(raw, point, n)
            tri = np.frombuffer(raw, "<u"+str(width), size, point.itemsize*n).reshape(-1, 3)
            assert len(tri) and tri.max() < n
            models[idx] = (mat, pts, tri)


def matrix(k):
    return np.array(k["matrix"], dtype=np.float64).reshape(4, 4).T


def shape(row):
    k = parts[row]
    # Painted and repaired van skins have their own per-panel shader
    # pivots and rest meshes. Do not bake any of those renderers twice.
    if (row in moving or k["kind"] in ("glass", "carTire")
            or k["label"].startswith(("Starex door", "Starex tailgate", "Starex body", "Starex hood"))):
        return []
    assert not k.get("portable") and not k.get("open")
    return [j for j in k["meshes"] if models[j][0] not in (41, 44, 48, 58, 59)]


def join(coat, components):
    positions, faces, count = [], [], 0
    for pose, idx in components:
        material, attrs, ids = models[idx]
        assert material == coat
        linear = pose[:3, :3]
        det = np.linalg.det(linear)
        assert abs(det) > 1e-7
        pts = attrs.copy()
        pts["p"] = attrs["p"]@linear.T + pose[:3, 3]
        normals = attrs["n"]@np.linalg.inv(linear)
        norms = np.linalg.norm(normals, axis=1)
        normals *= (32767/np.maximum(norms, 1e-9))[:, None]
        pts["n"] = np.rint(normals).clip(-32767, 32767)
        positions.append(pts)
        faces.append((ids[:, ::-1] if det < 0 else ids).astype(np.int32)+count)
        count += len(attrs)
    gathered = np.concatenate(positions)
    indices = np.vstack(faces)
    # Keep every vertex island. A bmesh weld would damage material seams.
    mesh = bpy.data.meshes.new("Fleet coat "+str(coat))
    mesh.from_pydata(gathered["p"].tolist(), [], indices.tolist(), shade_flat=False)
    mesh.update()
    assert len(mesh.vertices) == count and len(mesh.polygons) == len(indices)
    xyz = np.empty((count, 3), dtype=np.float32)
    mesh.vertices.foreach_get("co", xyz.ravel())
    assert np.isfinite(xyz).all() and np.max(abs(xyz-gathered["p"])) < 1e-5
    mesh.calc_loop_triangles()
    ordered = np.empty((len(mesh.loop_triangles), 3), dtype=np.int32)
    mesh.loop_triangles.foreach_get("vertices", ordered.ravel())
    assert np.array_equal(indices, ordered)
    gathered["p"] = xyz
    bpy.data.meshes.remove(mesh)
    return gathered, ordered.astype("<u2" if count < 65536 else "<u4")


def bake():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for path in sorted((base/"Source/Meshes").glob("*.valleymesh")):
        read(path)
    assert all(x is not None for x in models.values())
    read(base/"Resources/ParkedDistance.valleymesh")
    stream, slots, payload, variants = [], [], {}, {}
    full = saved = 0
    for car, indices in sorted(cars.items()):
        anchor = indices[0]
        assert parts[anchor]["kind"] == "carBody"
        rest = np.linalg.inv(matrix(parts[anchor]))
        groups = defaultdict(list)
        for row in indices:
            for idx in shape(row):
                groups[models[idx][0]].append((row, idx))
        coats = []
        for mat, pieces in sorted(groups.items()):
            if len(pieces) < 2:
                continue
            key = mat, tuple(idx for _, idx in pieces)
            transforms = np.stack([rest@matrix(parts[j]) for j, _ in pieces])
            if key not in variants:
                entries = list(zip(transforms, key[1]))
                pts, tri = join(mat, entries)
                serial = len(stream)
                stream.append(struct.pack("<5i", serial, mat, len(pts), tri.size, tri.itemsize)
                              + pts.tobytes()+tri.tobytes())
                variants[key] = (serial, transforms)
            serial, previous = variants[key]
            assert abs(previous-transforms).max() < .00025, (car, mat)
            coats.append(dict(id=serial, style=mat, owners=[p for p, _ in pieces],
                              meshes=list(key[1]), faces=sum(len(models[id][2]) for id in key[1])))
            full += len(pieces)
            saved += len(pieces)-1
        slots.append(dict(car=car, root=anchor, coats=coats))
    payload["cars"] = slots
    assert len(slots) == 19 and saved > 1200
    with (dest/"ParkedShell.valleymesh").open("wb") as f, gzip.GzipFile(
            filename="", fileobj=f, mode="wb", mtime=0) as output:
        output.write(struct.pack("<4si", b"VCM1", len(stream)))
        for chunk in stream:
            output.write(chunk)
    (dest/"ShellCoats.json").write_text(json.dumps(payload, separators=(",", ":"))+"\n", encoding="utf-8")
    print("PARKED SHELL", len(cars), "vehicles", len(stream), "finishes",
          full, "into", full-saved, "draws", saved, "saved", flush=True)


if __name__ == "__main__":
    bake()
