"""Bake vertex pigment and roughness masks on the existing hand.
Run Blender -b -t 2 --factory-startup --python-exit-code 1 --python tools/unity/najin_nailbeds.py [-- folder]
from the repository root after najin_hand_tone.py. The fitted surface and rig stay intact.
"""
import sys, json
from pathlib import Path
import bpy
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parent))
from najin_hand_tone import read_hand


def unit(v):
    return v / np.linalg.norm(v)


def ramp(x):
    t = np.clip(x, 0, 1)
    return t*t*(3-2*t)


base, n, p, tri, normals, bones = read_hand()
body = json.loads((base/'Character.json').read_bytes())
mesh = bpy.data.meshes.new("Najin original hand")
mesh.from_pydata(p.tolist(), [], tri.tolist())
mesh.update()
assert len(mesh.vertices) == n
tint = mesh.color_attributes.new(name="Nail and flexion", type="FLOAT_COLOR",domain="POINT")
pigment = np.zeros((n,4),dtype=np.float32)
for digit in body['digits']:
    name = digit['name']
    thumb = name == 'Thumb'
    little = name in ('Little', 'Pinky')
    basejoint, mid, dip = np.asarray(digit['joints'])*1000
    tip = np.asarray(digit['tip'])*1000
    forward = unit(tip-dip)
    back = np.array((0, -.50, 1) if thumb else (0,-1,0))
    back = unit(back - forward*np.dot(forward, back))
    transverse = np.cross(forward,back)
    local = p*1000-dip
    lateral = local@transverse
    height = local@back
    distance = local@forward
    radius = np.hypot(lateral,height)
    horizon = np.max(distance[(radius<9)&(distance<np.linalg.norm(tip-dip)+6)])
    length = 12.6 if thumb else (8.4 if little else 10.1)
    width = 5.5 if thumb else (3.05 if little else 3.95)
    along = (distance-(horizon-length*.5-1.45))/(length*.5)
    side = lateral/width
    boundary = (np.abs(along)**2.6 + np.abs(side)**2.35)**.406
    surface = ramp((height-1.6)/1.95)
    bed = ramp((1.18-boundary)/.36)*surface
    edge = ramp((along-.53)/.42)*bed
    cuticle = ramp((1.36-boundary)/.24)*ramp((boundary-.84)/.21)*surface
    cuticle *= ramp((.6-along)*1.5)
    assert np.count_nonzero(bed>.45)>=5, (name, np.max(bed))
    for j, value in enumerate((bed, edge, cuticle)):
        np.maximum(pigment[:,j], value, out=pigment[:,j])
    # Warm recessed folds over the two movable joints, avoiding side and tip pads.
    for a, b, c in ((basejoint,mid,dip),(mid,dip,tip)):
        t = unit(unit(b-a)+unit(c-b))
        r = p*1000-b
        axial = r@t
        radial = np.linalg.norm(r-axial[:,None]*t,axis=1)
        wrinkle = np.exp(-((axial+.045*(r@transverse)**2)/1.6)**2)
        wrinkle *= ramp((10-radial)/3)*ramp((np.abs(r@back)-2)/3)
        np.maximum(pigment[:,3],wrinkle,out=pigment[:,3])
    print("NAIL", name, round(float(horizon),2), int((bed>.45).sum()),int((edge>.1).sum()))
tint.data.foreach_set("color",pigment.ravel())
out = np.empty_like(pigment)
tint.data.foreach_get("color",out.ravel())
assert np.allclose(out,pigment)
header = (base/"HandTone.bytes").read_bytes()[:12]
assert header[:4] == b"HND1" and int.from_bytes(header[4:8],"little")==n
destination = Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else base
(destination/"HandDetail.bytes").write_bytes(b'NJD1'+header[4:]+np.rint(out*255).astype('u1').tobytes())

