"""Bake an 8-bit knuckle/crease mask from the Blender hand and its Look21 fit.
Run with Python + NumPy, or Blender's bundled Python, from the repository root.
"""
from pathlib import Path
import gzip, json, struct, hashlib
import numpy as np

def read_hand():
    base = Path("unity/Assets/Valley/Resources/NajinPlayer")
    with gzip.open(base/"Meshes.valleymesh", "rb") as f:
        assert f.read(4) == b"VCM1"
        count, = struct.unpack("<I", f.read(4))
        for _ in range(count):
            idx, mat, n, k, width = struct.unpack("<5I", f.read(20))
            data = f.read(29*n)
            indices = f.read(k*width)
            if idx == 6:
                break
        assert idx == 6 and n == 18702
        raw = np.frombuffer(data, dtype="3f,3h,2f,3B")
        p = raw["f0"].copy()
        tri = np.frombuffer(indices, dtype="<u"+str(width)).reshape(-1, 3)
        normal = raw["f1"]/32767.
    with open(base/"Look21.bytes", "rb") as f:
        assert f.read(4) == b"NJ21"
        while header := f.read(12):
            idx, vertices, size = struct.unpack("<3I", header)
            record = f.read((44 if idx == 14 else 20)*size)
            if idx == 6:
                assert vertices == n
                fit = np.frombuffer(record, dtype="i4,3f,f4")
                p[fit["f0"]] = fit["f1"]*(1, 1, -1)
                break
        assert idx == 6
    assert hashlib.sha256(p.tobytes()).hexdigest() == "e3d54ea439391e3866f82cd894e51a52fce2cd7d808a0d311367d6eaf34b8106", "Wrong hand topology or bind fit"
    bones = json.loads((base/"Character.json").read_bytes())["handRig"]
    assert len(bones) == 16 and bones[0]["name"] == "Wrist"
    return base, n, p, tri, normal, bones


if __name__ == "__main__":
    base, n, p, tri, normal, bones = read_hand()
    # World-independent concavity: average each vertex's tangent-plane
    # occlusion over only its incident edges. No paint at the wrist seam.
    visits = np.zeros(n)
    occlusion = np.zeros(n)
    for j in (-1, 1):
        a = tri.ravel()
        b = np.roll(tri, j, axis=1).ravel()
        edge = p[b]-p[a]
        tilt = np.sum(edge*normal[a], axis=1)/np.maximum(.00001, np.linalg.norm(edge, axis=1))
        visits += np.bincount(a, minlength=n)
        occlusion += np.bincount(a, weights=tilt, minlength=n)
    fold = np.clip(occlusion/np.maximum(1, visits)*10, 0, 1)
    # Soft blush over the knuckles, fine lines at the inside of the flexors.
    joint = np.zeros(n)
    for b in bones[1:]:
        if b["name"].endswith("CMC"):
            continue
        radius = .014 if b["name"].endswith("MCP") else .0095
        d = (p-b["at"])/radius
        joint = np.maximum(joint, np.exp(-np.sum(d*d, axis=1)))
    fade = np.clip((p[:, 0]-.024)/.048, 0, 1)
    tone = np.rint(np.clip((.65*joint+.72*fold)*fade, 0, 1)*255).astype("u1")
    # FNV over ordered Unity positions after the same reflection and Look21 fit.
    signature = 2166136261
    p[:, 2] *= -1
    for q in np.rint(p*100000).astype("i4").ravel():
        signature = ((signature ^ int(q))*16777619) & 0xffffffff
    import sys
    target = Path(sys.argv[1]) if len(sys.argv)>1 else base/"HandTone.bytes"
    target.write_bytes(struct.pack("<4sII", b"HND1", n, signature)+tone.tobytes())
    print("hand", n, hex(signature), "tone percentiles", np.percentile(tone,[0,25,50,75,95,99,100]))
