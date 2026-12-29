"""Restore the two narrow folded sections on Najin's leg mesh in Blender.

blender --background --factory-startup --threads 1 --python-exit-code 7 \
    --python tools/unity/najin_thigh.py -- <repository> <ThighFit.bytes>

The original knee seam, rig, UVs, pigment, vertex count and face count stay
fixed. Dimensions are in the upright Look21 bind space, before ChildScale.
The recessed medial surface is inferred from the existing exposed contours.
"""
import gzip
import math
from pathlib import Path
import struct
import sys

import bmesh
import bpy
import numpy as np


def read_leg(folder):
    raw = gzip.decompress((folder / "Meshes.valleymesh").read_bytes())
    magic, count = struct.unpack_from("<4sI", raw)
    assert magic == b"VCM1"
    cursor = 8
    for _ in range(count):
        part, material, n, size, width = struct.unpack_from("<5i", raw, cursor)
        cursor += 20
        if part == 0:
            break
        cursor += n * 29 + size * width
    assert (part, material, n, size) == (0, 52, 19510, 117000)
    x = np.ndarray((n, 3), "<f4", raw, cursor, strides=(29, 4)) * [1, 1, -1]
    channels = np.ndarray((n, 11), "u1", raw, cursor + 18, strides=(29, 1))
    index = np.frombuffer(raw, "<u" + str(width), size, cursor + 29 * n)
    tri = index.reshape((-1, 3)).astype(int)
    fit = (folder / "Look21.bytes").read_bytes()
    assert fit[:4] == b"NJ21"
    cursor = 4
    while cursor < len(fit):
        part, length, count = struct.unpack_from("<3i", fit, cursor)
        cursor += 12
        if part == 0:
            assert length == n
            ids = np.ndarray((count,), "<i4", fit, cursor, strides=(20,))
            x[ids] = np.ndarray((count, 3), "<f4", fit, cursor + 4, strides=(20, 4))
            return x, tri, channels
        cursor += count * (44 if part == 14 else 20)
    raise ValueError("Missing Look21 leg fit")


def smooth(a, b, t):
    q = np.clip((t - a) / (b - a), 0, 1)
    return q * q * (3 - 2 * q)


def polar(angle):
    return np.stack([np.cos(angle), np.sin(angle)], axis=-1)


def hull(x, tri, side):
    """Sample lateral, anterior and posterior support curves on the fitted scan."""
    select = ((x[tri[:, 0], 0] * side > .02) &
              (x[tri, 1].min(1) < .705) & (x[tri, 1].max(1) > .45))
    region = x[tri[select]]
    count = 144
    directions = polar(np.arange(count) * math.tau / count)

    def section(y):
        band = region[(region[:, :, 1].min(1) < y) & (region[:, :, 1].max(1) > y)]
        a = band.reshape((-1, 3))
        b = np.roll(band, -1, axis=1).reshape((-1, 3))
        cut = (a[:, 1] - y) * (b[:, 1] - y) < 0
        a, b = a[cut], b[cut]
        points = a + ((y - a[:, 1]) / (b[:, 1] - a[:, 1]))[:, None] * (b - a)
        u = points[:, [0, 2]]
        centre = np.array([side * .078, (u[:, 1].max() + u[:, 1].min()) * .5])
        offsets = u - centre
        support = np.max(offsets @ directions.T, axis=0)
        # The inner face dives back towards the axis. Continue the opposing
        # contour across the recess. Allow extra clearance under the hem.
        reflected = np.max((offsets * [-1, 1]) @ directions.T, axis=0)
        blend = smooth(.45, .90, -directions[:, 0] * side) * smooth(.492, .543, y)
        projected = reflected * (.948 - .085 * smooth(.633, .688, y))
        support += blend * (projected - support)
        support = (np.roll(support, -1) + np.roll(support, 1) + support * 6) / 8
        return np.r_[centre, support]

    levels = np.linspace(.463113, .686113, 80)
    table = np.array([section(y) for y in levels])

    def interpolate(planes, angles, scale=1):
        f = (planes - levels[0]) / (levels[-1] - levels[0]) * (len(levels) - 1)
        i = np.clip(f.astype(int), 0, len(levels) - 2)
        sampled = table[i] + (table[i+1] - table[i]) * np.clip(f - i, 0, 1)[:, None]
        aim = polar(angles)
        radius = np.min(sampled[:, 2:] / np.maximum(.01, aim @ directions.T), 1)
        return sampled[:, :2] + aim * (scale * radius[:, None])

    return interpolate


SEAM = .470


def knee_angles(x, side):
    point = x[:, [0, 2]] - [side * .0774, .040]
    return np.arctan2(point[:, 1], point[:, 0])


def ring_boundary(x, tri, side):
    """Find a continuous pre-existing edge loop beneath the recess.

    Unwrap the angular coordinate and solve a least-cost single turn.
    A height cut by face centroid can double back or leave islands.
    """
    theta = knee_angles(x, side)
    y = x[:, 1] - SEAM
    fit = (abs(y) < .017) & (side * x[:, 0] > .02)
    strip = tri[fit[tri].any(1)]
    around = {}
    for i in range(3):
        for a, b in strip[:, [i, i-2]]:
            if not (fit[a] and fit[b]):
                continue
            if (theta[b] - theta[a]) % math.tau > np.pi:
                a, b = b, a
            d = (theta[b] - theta[a]) % math.tau
            if d < .003 or d > .28:
                continue
            score = ((.67 + (abs(y[a]) + abs(y[b])) / .006) ** 2 * d +
                     .04 + abs(y[a] - y[b]) * 7 + abs(d - .10) * .25)
            around.setdefault(a, {})[b] = score
    best, chain = float("inf"), None
    keys = np.flatnonzero(fit)
    for first in np.flatnonzero(fit & (abs(theta) < .26)):
        offset = (theta - theta[first]) % math.tau
        dist, prev = {first: 0}, {}
        for a in keys[np.argsort(offset[keys])]:
            if a not in dist:
                continue
            for b, w in around.get(a, {}).items():
                cost = dist[a] + w
                if b == first and cost < best:
                    best, path = cost, [a]
                    while path[-1] != first:
                        path.append(prev[path[-1]])
                    chain = path[::-1]
                if offset[b] > offset[a] and cost < dist.get(b, float("inf")):
                    dist[b], prev[b] = cost, a
    assert chain is not None
    return np.array(chain)


def interior(x, tri, side, rim):
    """Flood the upper part of this connected component up to the rim."""
    zone = (x[:, 1] > .562) & (x[:, 1] < .579) & (x[:, 0] * side > 0)
    for _ in range(len(x)):
        n = zone.sum()
        zone[tri[zone[tri].any(1)]] = True
        zone[rim] = False
        if n == zone.sum():
            break
    nodes = np.flatnonzero(zone)
    faces = np.flatnonzero(zone[tri].any(1))
    # A disk using all nodes and the existing rim. This selection is also
    # how the runtime finds the old faces, independent of triangle order.
    assert len(faces) == 2 * len(nodes) + len(rim) - 2
    return nodes, faces


def join(row_a, row_b, angles):
    """Zip neighbouring contours in their original VCM winding."""
    a, b = np.asarray(row_a), np.asarray(row_b)
    if len(b) == 1:
        return [(lo, nxt, b[0]) for lo, nxt in zip(a, np.roll(a, -1))]
    start = np.argmin(abs(np.angle(np.exp(1j * (angles[b] - angles[a[0]])))))
    b = np.roll(b, -start)
    ta, tb = np.unwrap(angles[a]), np.unwrap(angles[b])
    tb += round((ta[0] - tb[0]) / math.tau) * math.tau
    ta = np.r_[ta, ta[0] + math.tau]
    tb = np.r_[tb, tb[0] + math.tau]
    a, b = np.r_[a, a[0]], np.r_[b, b[0]]
    i = j = 0
    faces = []
    while i + 1 < len(a) or j + 1 < len(b):
        # Prefer the shorter angular diagonal, including across the wrap.
        if j+1 == len(b) or (i+1 < len(a) and ta[i+1]-tb[j] <= tb[j+1]-ta[i]):
            faces.append((a[i], a[i+1], b[j]))
            i += 1
        else:
            faces.append((a[i], b[j+1], b[j]))
            j += 1
    return faces


def restore(x, tri, side):
    rim = ring_boundary(x, tri, side)
    free, faces = interior(x, tri, side, rim)
    body = hull(x, tri, side)
    free = free[np.argsort(x[free, 1], kind="stable")]
    theta = knee_angles(x, side)
    cap = (48, 38, 28, 17, 9, 1)
    patch = len(free) - sum(cap)
    sections = round(patch / 55)
    count, extra = divmod(patch, sections)
    loops = [count + (j < extra) for j in range(sections)] + list(cap)
    triangles, offset, last = [], 0, rim
    # Angular phase measured separately so no narrow seam triangle folds in.
    phase = .53 if side < 0 else .93
    for j, size in enumerate(loops):
        row = free[offset:offset+size]
        a = (np.arange(size) + phase) * math.tau / size
        theta[row] = a
        if j < sections:
            below = np.interp(a, theta[rim], x[rim, 1], period=math.tau)
            u = (j + 1) / sections
            y = .472 + (.684 - .472) * u + (below - SEAM) * max(0, 1 - (j+1)/6) ** 2
            q = body(y, a)
        else:
            k = j - sections
            y = np.full(size, (.689, .693, .696, .698, .699, .6996)[k])
            q = body(y, a, (.945, .80, .6, .37, .173, 0)[k])
        x[row] = np.stack([q[:, 0], y, q[:, 1]], axis=1)
        triangles.extend(join(last, row, theta))
        last = row
        offset += size
    assert len(triangles) == len(faces)
    tri[faces] = np.asarray(triangles)
    return free, faces, rim


def validate_strip(x, tri, faces, side):
    # Test every triangle in the exposed run up to the hidden cap.
    section = tri[faces]
    points = x[section]
    mid = points.mean(axis=1)
    axis = np.array([side * .077, .041])
    radial = mid[:, [0, 2]] - axis
    normal = np.cross(points[:, 2] - points[:, 0], points[:, 1] - points[:, 0])
    area = np.linalg.norm(normal, axis=1)
    radial = radial / np.linalg.norm(radial, axis=1)[:, None]
    outward = (normal[:, [0, 2]] * radial).sum(axis=1) / area
    assert area.min() > 2e-6
    assert outward[mid[:, 1] < .675].min() > .78
    assert normal[mid[:, 1] > .689, 1].min() > 0
    print("Thigh", side, "triangles", len(faces), "min area mm2", round(area.min()*5e5, 3),
          "min outward", round(outward[mid[:, 1] < .675].min(), 4))


def build(folder, output):
    x, tri, channels = read_leg(folder)
    verts, faces, seams = [], [], []
    for side in (-1, 1):
        free, changed, rim = restore(x, tri, side)
        assert (channels[free] == channels[free[0]]).all()  # identical UV and pigment
        assert np.all((x[free, 0] * side > 0) & (x[free, 1] < .70))
        validate_strip(x, tri, changed, side)
        verts.append(free)
        seams.append(rim)
        faces.append(changed)
    verts = np.sort(np.concatenate(verts))
    moved = len(verts)
    verts = np.r_[verts, np.sort(np.concatenate(seams))]
    faces = np.sort(np.concatenate(faces))
    assert len(verts) == len(np.unique(verts)) and len(faces) == len(np.unique(faces))

    # VCM files are right-handed. Match the importer's winding flip in
    # Unity, then use Blender's positive-Z-up space to build the actual mesh.
    mesh = bpy.data.meshes.new("Najin restored leg sections")
    mesh.from_pydata((x[:, [0, 2, 1]] * [1, -1, 1]).tolist(), [],
                     tri[:, [0, 2, 1]].tolist())
    mesh.update()
    assert not mesh.validate(verbose=True)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    bm.free()
    mesh.polygons.foreach_set("use_smooth", np.ones(len(tri), dtype=bool))
    mesh.update()
    assert len(mesh.vertices) == len(x) and len(mesh.polygons) == len(tri)
    bpy.context.collection.objects.link(bpy.data.objects.new(mesh.name, mesh))

    # The untouched indices still come from Meshes.valleymesh. Emit only
    # moved points, their shared boundary normals and replacement triangles.
    patch = bytearray(struct.pack("<4s5i", b"NGT2", len(x), len(tri), len(verts), moved, len(faces)))
    for v in verts:
        point = mesh.vertices[int(v)]
        a, b, c = point.co
        u, w, t = point.normal
        assert .999 < point.normal.length < 1.001
        patch.extend(struct.pack("<H3f3h", int(v), a, c, -b,
                                 round(u * 32767), round(t * 32767), round(-w * 32767)))
    for f in faces:
        patch.extend(struct.pack("<3H", *mesh.polygons[int(f)].vertices))
    output.write_bytes(patch)
    print("ThighFit", len(verts), "vertices including seam,", len(faces), "faces,", len(patch), "bytes")


if __name__ == "__main__":
    root, output = sys.argv[sys.argv.index("--") + 1:]
    build(Path(root) / "unity/Assets/Valley/Resources/NajinPlayer", Path(output))
