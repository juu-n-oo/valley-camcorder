"""Blender shape keys for the sleeveless armhole on the indexed Look21 bind."""
from pathlib import Path
import bpy, gzip, struct

res = Path(__file__).resolve().parents[2] / "unity/Assets/Valley/Resources/NajinPlayer"
source = gzip.decompress((res/"Meshes.valleymesh").read_bytes())
look = (res/"Look21.bytes").read_bytes()
out = bytearray()
def smooth(a, b, value):
    t = max(0, min(1, (value-a)/(b-a)))
    return t*t*(3-2*t)

for part in (1, 7):
    offset = 8
    while offset < len(source):
        k, material, n, indices, width = struct.unpack_from("<5I", source, offset)
        start = offset+20
        offset = start+29*n+indices*width
        if k == part:
            break
    assert k == part
    points = [(x,-z,y) for x,y,z in (struct.unpack_from("<3f", source, start+29*i) for i in range(n))]
    pos = 4
    while pos < len(look):
        k, count, edits = struct.unpack_from("<3I", look, pos)
        pos += 12
        if k == part:
            assert n == count
            for i in range(edits):
                j,x,y,z = struct.unpack_from("<I3f", look, pos+20*i)
                points[j] = (x,z,y)
            break
        pos += edits*(44 if k == 14 else 20)
    mesh = bpy.data.meshes.new("Armhole")
    mesh.from_pydata(points, [], [])
    obj = bpy.data.objects.new("Underlayer" if part == 1 else "Shirt", mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.shape_key_add(name="Basis")
    fit = obj.shape_key_add(name="Armhole")
    out += struct.pack("<II", part,n)
    for i,(x,z,y) in enumerate(points):
        # Taper the shirt edge towards the collar, retaining the underarm seam.
        # Allow extra room for the skin beneath the seam during clavicle travel.
        w = smooth(.965,1.079,y)*(1-smooth(1.244,1.284,y))
        limit = .047 if part == 1 else .067
        edge = limit + max(0,abs(x)-limit)*.08
        p = fit.data[i].co
        p.x = x - (1 if x>0 else -1)*w*max(0,abs(x)-edge)
        if part == 1:
            p.y += (.031-z)*.32*w
        delta = p - mesh.vertices[i].co
        out += struct.pack("<3f",delta.x,delta.z,delta.y)
    bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.meshes.remove(mesh)
(res/"Armhole.bytes").write_bytes(out)
print(len(out))
