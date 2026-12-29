"""Blender finish pass for the existing six-wheel H5 and H4 cabin fairings.

Run after h5_door.py and bake_fleet_headers.py on a fresh donor bake.
blender -b --factory-startup -t 2 -P tools/unity/finish_fleet_rims.py -- <Fleet> <baked headers folder> <independent destination>
Use H5.bytes, Headers.bytes and Fairings.bytes from that destination. The UV samples and profiles come from these meshes and their
original texture atlases. The hidden tyre liner follows the hub's spin radius.
"""
from pathlib import Path
import io
import struct
import sys

import bmesh
import bpy
import numpy as np

fleet, baked, target = map(Path, sys.argv[-3:])
assert target.resolve() not in (baked.resolve(), fleet.resolve())
target.mkdir(parents=True, exist_ok=True)


def read_mesh(src, kind='<i4'):
    n, count = struct.unpack('<ii', src.read(8))
    verts = np.frombuffer(src.read(20*n), '<f4').reshape(-1, 5)
    indices = np.frombuffer(src.read(count*np.dtype(kind).itemsize), kind).reshape(-1, 3)
    return verts, indices


def write_mesh(out, faces, kind='<i4'):
    v, ids = np.unique(faces.reshape(-1, 5), axis=0, return_inverse=True)
    assert np.isfinite(v).all() and len(v) <= np.iinfo(kind).max
    out.write(struct.pack('<ii', len(v), ids.size))
    out.write(v.astype('<f4').tobytes())
    out.write(ids.astype(kind).tobytes())


def atlas(src, key):
    path = target / ('texture-'+key+'.jpg')
    path.write_bytes(src.read(struct.unpack('<i', src.read(4))[0]))
    image = bpy.data.images.load(str(path.resolve()), check_existing=False)
    pixels = np.empty(image.size[0]*image.size[1]*4, np.float32)
    image.pixels.foreach_get(pixels)
    linear = pixels.reshape(image.size[1], image.size[0], 4)[:, :, :3]
    bpy.data.images.remove(image)
    return 255*np.where(linear < .0031308, linear*12.92, 1.055*linear**(1/2.4)-.055)


def sample(image, uv):
    h, w = image.shape[:2]
    return image[(h*uv[..., 1]).astype(int)%h, (w*uv[..., 0]).astype(int)%w]


def pigment(image, vertices, color):
    uv = vertices[:, 3:]
    diff = np.linalg.norm(sample(image, uv)-color, axis=1)
    options = uv[diff.argsort()[:384]]
    # Avoid UV chart borders where mipmapping would expose the neighbouring ink.
    steps = np.mgrid[-3:4, -3:4].reshape(2, -1).T/image.shape[:2][::-1]
    chips = sample(image, options[:, None, :] + steps)
    score = np.linalg.norm(chips-color, axis=2).mean(axis=1)
    return options[score.argmin()]


def loft(rings, uv, closed=False):
    # Each ring is a rounded cross section. Generate shared edges so the
    # spinning shoulders, aperture beads and rolled lips shade continuously.
    bm = bmesh.new()
    rows = [[bm.verts.new(p) for p in ring] for ring in rings]
    if closed:
        rows.append(rows[0])
    else:
        for end in (rows[0], rows[-1]):
            bm.faces.new(end)
    for a, b in zip(rows, rows[1:]):
        for i in range(len(a)):
            bm.faces.new((a[i-1], a[i], b[i], b[i-1]))
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges)
    faces = np.array([[(*v.co, *uv) for v in f.verts] for f in bm.faces], dtype='<f4')
    bm.free()
    # Unity reverses donor winding when reading its indexed mesh.
    return faces[:, ::-1]


def arch(sign, z, y, lip, ink):
    # Local half-width varies along the donor's curved front valance.
    sections = []
    for a in np.linspace(-1.455, 1.455, 49):
        u, v = np.cos(a), np.sin(a)
        x = lip-.023*v
        section = [(.718, .418), (.755, .407), (x-.026, .407),
                   (x-.009, .411), (x, .423), (x-.004, .437),
                   (x-.027, .449), (.752, .443)]
        sections.append([(sign*w, y+r*u, z+r*v) for w, r in section])
    return loft(sections, ink)


def tread(sign, z, y, ink):
    # A continuous inner carcass underneath the individual donor tread blocks.
    profile = [(-.194, .291), (-.174, .336), (-.130, .363), (-.073, .375),
               (.073, .375), (.13, .363), (.174, .336), (.194, .291),
               (.166, .274), (-.166, .274)]
    return loft([[(sign*(.99+w), y+r*np.cos(a), z+r*np.sin(a)) for w, r in profile]
                 for a in np.linspace(0, 2*np.pi, 80, endpoint=False)], ink, True)


def fix_wheels(raw, info, image, base, triangles):
    start = raw.tell()
    for _ in range(15):
        read_mesh(raw)
    end = raw.tell()
    assert end > start
    shell = bytearray(raw.getvalue()[:end])
    # Round off the fixed ragged arch boundaries without altering the
    # cabin, seat cuts, lights, UV or indices. The six axles share this pitch.
    fitted = np.frombuffer(shell, '<f4', 5*len(base), start-12*len(triangles)-20*len(base)).reshape(-1, 5)
    for z in np.linspace(info[1], info[0], 3):
        dyz = fitted[:, 1:3] - [info[2], z]
        distance = np.linalg.norm(dyz, axis=1)
        inside = (np.abs(fitted[:, 0]) > .743) & (distance < .429) & (distance > .25)
        r = distance[inside]
        outer = .429-.020*np.tanh((.429-r)/.020)
        fitted[inside, 1:3] += dyz[inside]*(outer/r-1)[:, None]
    out = io.BytesIO(shell)
    out.seek(end)
    fixed = []
    orange = pigment(image, base, [244, 149, 57])
    for number in range(6):
        verts, tri = read_mesh(raw)
        sign = -1 if number < 3 else 1
        axle = np.linspace(info[1], info[0], 3)[number%3]
        y = info[2]
        positions = verts[:, :3].copy()
        d = positions[:, 1:] - [y, axle]
        radius = np.linalg.norm(d, axis=1)
        rubber = pigment(image, verts[radius>.305], [78, 77, 76])
        # The old centroid-based split sent bright orange bodywork around
        # with each wheel. Preserve the wheel centre, hub cap and tread UV.
        rgb = sample(image, verts[:, 3:])
        paint = (rgb[:, 0] > 141) & (rgb[:, 0] > 1.34*rgb[:, 1]) & (radius > .28)
        cut = paint[tri].any(axis=1) | (radius[tri].mean(axis=1) > .398)
        # Preserve radial webs tied to the hub even if a coarse triangle
        # reaches past the sidewall into a bright texel.
        cut &= radius[tri].min(axis=1)>.15
        assert cut.any(), 'Expected the original H5 axle from h5_door.py'
        outer = radius>y
        positions[outer, 1:] = [y, axle] + d[outer]*(y/radius[outer])[:, None]
        faces = np.column_stack((positions, verts[:, 3:]))[tri[~cut]]
        write_mesh(out, np.concatenate((faces, tread(sign, axle, y, rubber))))
        fixed.append(arch(sign, axle, y, (1.244, 1.236, 1.182)[number%3], orange))
        print('H5 axle', number, 'removed shell faces', int(cut.sum()), 'radius', round(float(y), 3))
    out.write(raw.read())
    (target/'H5.bytes').write_bytes(out.getvalue())
    return fixed


def frame(key, base, image):
    # Scalloped amber surround was truncated vertically by the old door
    # partition. Follow its profile down to the existing curved sill.
    amber = pigment(image, base, [238, 190, 61])
    cream = pigment(image, base, [242, 225, 197])
    patches = []
    theta = np.linspace(0, 2*np.pi, 16, endpoint=False)
    if key == 'H4T':
        rings = []
        backing = []
        for t in np.linspace(0, 1, 26):
            x = -.997+.142*t
            y = .955+.59*t
            z = -.391+.035*t**4+.012*(1-t)**4
            rings.append([(x+.043*np.cos(a), y, z+.035*np.sin(a)) for a in theta])
            backing.append([((x-.782)*.5+(.788+x)*.53*np.cos(a), y, -.391+.023*np.sin(a)) for a in theta])
        patches.append(loft(rings, amber))
        patches.append(loft(backing, cream))
    return patches


with (baked/'Headers.bytes').open('rb') as src, (target/'Headers.bytes').open('wb') as dst:
    for key in (f'H{i}{s}' for i in range(1, 6) for s in ('', 'T')):
        size = struct.unpack('<i', src.read(4))[0]
        record = src.read(size)
        if key not in ('H4T', 'H5'):
            dst.write(struct.pack('<i', size)+record)
            continue
        raw = io.BytesIO((fleet/(key+'.bytes')).read_bytes())
        image = atlas(raw, key)
        info = np.frombuffer(raw.read(40), '<f4')
        base, triangles = read_mesh(raw)
        extras = fix_wheels(raw, info, image, base, triangles) if key == 'H5' else frame(key, base, image)
        # Headers are stored with Unity's winding already applied. Append
        # only to the fixed portion. Leave all moving-door records untouched.
        old = io.BytesIO(record)
        new = io.BytesIO()
        new.write(old.read(8))
        v, t = read_mesh(old, '<u2')
        write_mesh(new, np.concatenate([v[t]]+[p[:, ::-1] for p in extras]), '<u2')
        new.write(old.read())
        dst.write(struct.pack('<i', new.tell())+new.getvalue())
    assert not src.read()

# The earlier clip removal pass recoloured the green bonnet as ivory.
# Keep the original donor UV and vent grooves rather than averaging across
# the two panels. This is a finish boundary, not a new pillar or glass cut.
with (baked/'Fairings.bytes').open('rb') as src, (target/'Fairings.bytes').open('wb') as dst:
    for key in (f'H{i}{s}' for i in range(1, 6) for s in ('', 'T')):
        n, count, moves, patches = struct.unpack('<4i', src.read(16))
        delta = src.read(moves*16)
        chips = src.read(patches*8)
        if key[1] in '245':
            with (fleet/(key+'.bytes')).open('rb') as raw:
                raw.seek(44+struct.unpack('<i', raw.read(4))[0])
                verts, tri = read_mesh(raw)
            assert n==len(verts) and count==tri.size
            xyz = verts[:, :3]
            def hood(p):
                if key[1] == '4':
                    return p[2]>(.347 if key == "H4T" else .278) and p[1]<1.10
                return p[2]>(.32 if key[1]=='2' else .24) and p[1]<1.095
            # The clip sampler also picked up the dark edge of the mudguard,
            # remapping it to a solid red triangle from the adjacent door.
            # Keep the UV ramp and tread grooves without restoring protrusions.
            def original_uv(p):
                return hood(p) or (p[2]<-.57 and p[1]<.883)
            delta = b''.join(struct.pack('<i3f', *m) for m in struct.iter_unpack('<i3f', delta)
                             if not hood(xyz[m[0]]))
            chips = b''.join(struct.pack('<ii', j, color) for j,color in struct.iter_unpack('<ii', chips)
                             if not original_uv(xyz[tri[j//3]].mean(axis=0)))
            print(key, 'preserved bonnet and mudguard faces', patches-len(chips)//8)
        dst.write(struct.pack('<4i', n, count, len(delta)//16, len(chips)//8))
        dst.write(delta+chips)
    assert not src.read()
