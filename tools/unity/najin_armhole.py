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
        if part == 7:
            # Carry the cut all the way up to the neck. The old taper left
            # a strip of the sleeve cap crossing the raised deltoid.
            w = smooth(1.064,1.172,y)
        limit = .047 if part == 1 else .048 + .025*(1-smooth(1.12,1.233,y))
        edge = limit + max(0,abs(x)-limit)*.12
        p = fit.data[i].co
        # Allow the underlayer to widen only above the sleeveless strap.
        # Keep its fore/aft profile and the garment shape key unchanged.
        lateral = w if part == 7 else smooth(.965,1.079,y)*(1-smooth(1.283,1.305,y))
        p.x = x - (1 if x>0 else -1)*lateral*max(0,abs(x)-edge)
        if part == 1:
            p.y += (.031-z)*.32*w
        delta = p - mesh.vertices[i].co
        out += struct.pack("<3f",delta.x,delta.z,delta.y)
    bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.meshes.remove(mesh)
(res/"Armhole.bytes").write_bytes(out)
print(len(out))

# Smooth shoulder volume between the clavicle and upper arm. Kept in a
# separate mesh so sleeve-on and first-person rigs can retain their fit.
import sys
sys.path.insert(0, str(Path(__file__).parent))
from heritage_mesh import face, begin, finish, bundle
from math import tau, sin, cos, pi
begin(1)
# One continuous shoulder-to-biceps sleeve of skin. Longitudinal
# coordinates are also the bind distances of the runtime guide bones.
last = []
profile = [(-.060,.002),(-.049,.020),(-.035,.028),(-.018,.033),
           (0,.034),(.024,.033),(.062,.031),(.092,.030),
           (.106,.029),(.119,.025),(.129,.012),(.133,.002)]
for j,(h,r) in enumerate(profile):
    ring = [(r*cos(i*tau/48),r*.97*sin(i*tau/48),h) for i in range(48)]
    if last:
        for i in range(48):
            face([last[i-1],last[i],ring[i],ring[i-1]],(171,140,119))
    if j in (0,len(profile)-1):
        for i in range(48):
            cap=[ring[i-1],ring[i],(0,0,h)]
            face(cap if j else cap[::-1],(171,140,119))
    last=ring
finish(0,'Deltoid',1,True)
(res/'Deltoid.valleymesh').write_bytes(gzip.compress(bundle,mtime=0))
