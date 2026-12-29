"""Re-cut house doors below their eaves in Blender, retaining the donor UV.
blender -b --factory-startup -t 2 -P tools/unity/bake_fleet_headers.py -- <Fleet> <independent output directory>
Rebuild after the H5 door postpass. The body and seat topology remain intact.
"""
from pathlib import Path
import struct
import sys
import bmesh
import numpy as np

fleet, target = map(Path, sys.argv[-2:])
assert fleet.resolve() != target.resolve()
target.mkdir(parents=True, exist_ok=True)


def area(p):
    return np.linalg.norm(np.cross(p[:, 1, :3]-p[:, 0, :3], p[:, 2, :3]-p[:, 0, :3]), axis=1).sum()*.5


def write_patch(out, tris):
    v, idx = np.unique(tris.reshape(-1, 5), axis=0, return_inverse=True)
    assert np.isfinite(v).all() and len(v) < 65536
    out.write(struct.pack("<ii", len(v), idx.size))
    out.write(v.astype("<f4").tobytes())
    out.write(idx.reshape(-1, 3)[:, [0, 2, 1]].astype("<u2").tobytes())


def pin_seam(body, door, count, fair, finish):
    # The original accessory smoothing moved shared seam vertices only on
    # the body, leaving a daylight crack even with the door closed. Keep the
    # donor seam locked. Feather the interior smoothing into it but preserve
    # the UV repaints on the clips. Always start with a fresh fairing bake.
    from mathutils.kdtree import KDTree
    door_points = {tuple(v) for v in door[:, :3]}
    shared = [p for p in body[:, :3] if tuple(p) in door_points]
    tree = KDTree(len(shared))
    for i, p in enumerate(shared):
        tree.insert(p, i)
    tree.balance()
    n, c, moves, patches = struct.unpack("<4i", fair.read(16))
    assert n == len(body) and c == count
    keep = []
    for index, x, y, z in struct.iter_unpack("<i3f", fair.read(16*moves)):
        distance = tree.find(body[index, :3])[2]
        length = (x*x+y*y+z*z)**.5
        if distance <= 1e-6:
            continue
        # A distance-relative limit is idempotent if this pass is repeated.
        weight = 1. if length <= distance*.65 + 1e-7 else distance*.65/length
        keep.append((index, x*weight, y*weight, z*weight))
    finish.write(struct.pack("<4i", n, c, len(keep), patches))
    for move in keep:
        finish.write(struct.pack("<i3f", *move))
    finish.write(fair.read(patches*8))


def bake(key, out, fair, finish):
    with (fleet/(key+".bytes")).open("rb") as f:
        f.seek(44+struct.unpack("<i", f.read(4))[0])
        n, c = struct.unpack("<ii", f.read(8))
        body = np.fromfile(f, "<f4", n*5).reshape(-1, 5)
        body_count = c
        f.seek(c*4, 1)
        n, c = struct.unpack("<ii", f.read(8))
        points = np.fromfile(f, "<f4", n*5).reshape(-1, 5)
        tri = np.fromfile(f, "<i4", c).reshape(-1, 3)

    pin_seam(body, points, body_count, fair, finish)
    # In the old split a single centroid box assigned the scalloped eaves,
    # roof tiles and turrets to the moving hinge. Cut the painted surface
    # continuously through triangles, not along their irregular boundaries.
    crown = key.startswith("H4")
    amphibian = key.startswith("H5")
    top = 1.564 if crown else 1.821 if amphibian else 1.792
    # Restore full knee clearance across the lower sill. These two bases
    # have a deeper step-in than the corresponding tracked versions.
    low_entry = key in ('H1', 'H2')
    bottom = .70 if low_entry else .846
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new()
    vertices = [bm.verts.new(p[:3]) for p in points]
    for row in tri:
        try:
            face = bm.faces.new([vertices[j] for j in row])
        except ValueError:
            face = bm.faces.new([bm.verts.new(points[j, :3]) for j in row])
        for loop, j in zip(face.loops, row):
            loop[uv].uv = points[j, 3:]
    # Cut the two vertical door edges just within the old rough partition.
    # The short H5 door has its own watertight perimeter and octagonal vent.
    aft, fore = (-1.269, -.449) if amphibian else (-1.275, -.419)
    planes = [(1,bottom), (1,top)]
    if key != 'H5':
        planes.extend([(2,aft), (2,fore)])
        if low_entry: planes.append((1,1.23))
    for axis, value in planes:
        normal = np.eye(3)[axis]
        bmesh.ops.bisect_plane(bm, geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
                               dist=1e-7, plane_co=normal*value, plane_no=normal)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts)>3])
    faces = np.asarray([[(*l.vert.co, *l[uv].uv) for l in f.loops] for f in bm.faces], dtype="<f4")
    bm.free()
    assert np.isclose(area(points[tri]), area(faces), rtol=1e-5)
    mean_y = faces[:, :, 1].mean(1)
    leaf = (mean_y > bottom) & (mean_y < top)
    assert faces[leaf, :, 1].max() < top+1e-5

    if key != 'H5':
        mean_z = faces[:, :, 2].mean(1)
        leaf &= ((mean_z > aft) & (mean_z < fore)) | (low_entry & (mean_y < 1.23))
        # Some scanned interior triangles stick 25 cm through the fitted
        # armrest. Compress just that excess into the door backing. Preserve
        # exterior trim, thin painted surfaces and welded borders.
        x, y, z = faces[:, :, :3].transpose(2, 0, 1)
        back = -.991 if amphibian else -.884
        d = np.maximum(x-back, 0.)
        shift = d - d/(1+d/.021)
        wy = np.clip(np.minimum(y-.795,1.915-y)/.05, 0., 1.)
        # H4: the fixed return at the front of the doorway shares a
        # removed seat cap. Its remaining tips reach the driver's hood
        # at z=-.341. Taper these into the jamb, keeping the outer weld.
        front = -.218 if crown else -.353
        wz = np.minimum(np.clip((z+1.323)/.045,0.,1.),
                        np.clip((front-z)/(.089 if crown else .045),0.,1.))
        # The old interior was already cut out in the live seat pass.
        # Its stale, now unpaired vertices must not punch through the liner.
        weld = {tuple(p) for p in body[:,:3] if p[0] <= -.70}
        for j,k in zip(*np.nonzero((shift>0)&(wy*wz>0))):
            if tuple(faces[j,k,:3]) in weld:
                shift[j,k] = 0.
        x -= shift*wy*wz
        inside = leaf & (mean_z > aft) & (mean_z < fore) & (mean_y>.89)
        # Test the central backing. The rolled edge wraps into the seal.
        assert x[inside].max() < (-.938 if amphibian else -.837)
    if crown:
        # The mushroom's skirt starts below the rider's hat. Sweep upward
        # over the moving doorway, fading back to the exact original border.
        # Use the same map on both sides of the seam and keep vertical order.
        x, y, z = faces[:, :, :3].transpose(2, 0, 1)
        def ramp(t):
            t = np.clip(t, 0., 1.)
            return t*t*(3-2*t)
        weight = ramp((-x-.65)/.155)*ramp((.383-np.abs(z+.84))/.17)
        y += .226*weight*np.maximum(0., np.minimum((y-1.0)/(top-1.0), (1.86-y)/(1.86-top)))
        assert y[leaf].max() <= 1.791
    print(key, "old", len(tri), "door", int(leaf.sum()), "stationary", int((~leaf).sum()),
          "leaf height", round(float(faces[leaf, :, 1].max()), 3))
    header = out.tell()
    out.write(struct.pack("<iii", 0, n, c))
    write_patch(out, faces[~leaf])
    write_patch(out, faces[leaf])
    end = out.tell()
    out.seek(header)
    out.write(struct.pack("<i", end-header-4))
    out.seek(end)


with ((target/"Headers.bytes").open("wb") as stream,
      (fleet/"Fairings.bytes").open("rb") as fair,
      (target/"Fairings.bytes").open("wb") as finish):
    for number in range(1, 6):
        for suffix in ("", "T"):
            bake(f"H{number}{suffix}", stream, fair, finish)
    assert not fair.read(1)
