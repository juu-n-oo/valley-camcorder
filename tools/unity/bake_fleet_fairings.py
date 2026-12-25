"""Bake local fairing corrections against the original Fleet UV shells.
Run with the fleet build's numpy, scipy and Pillow environment.
No re-encoding of enamel artwork. Keep movable parts in their own pivot space.
"""
from pathlib import Path
import io
import struct

import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

fleet = Path(__file__).resolve().parents[2] / 'unity/Assets/Valley/Resources/Fleet'


def fair(path, output):
    with path.open('rb') as src:
        im = np.asarray(Image.open(io.BytesIO(src.read(struct.unpack('<i', src.read(4))[0]))).convert('RGB'))
        h = np.frombuffer(src.read(40), "<f4")
        n, count = struct.unpack('<ii', src.read(8))
        vertices = np.frombuffer(src.read(n * 20), '<f4').reshape(n, 5)
        faces = np.frombuffer(src.read(count * 4), '<i4').reshape(-1, 3)
    xyz = vertices[:, :3]
    uv = vertices[:, 3:]
    colors = im[((1 - uv[:, 1]) * len(im)).astype(int) % len(im),
                (uv[:, 0] * im.shape[1]).astype(int) % im.shape[1]].astype(int)
    r, g, b = colors.T
    x, y, z = xyz.T
    # Blue graphite clips on the cabin corners. Avoid glass, wheel arches and lighting.
    corner = (abs(x) > .57) & (z > -1.56) & (z < .77) & (y > .49)
    graphite = (r < 83) & (g < 90) & (b < 112) & (b > r - 4) & (b > g - 6) & (b < r + 49)
    if path.stem.startswith('H5'):
        corner &= y < h[5] + .16
    if path.stem.startswith('H3'):
        corner &= (y > .70) & ((z > -.17) | (z < -1.1))
    mask = corner & graphite
    enamel = np.where((colors.max(1) > 151) & (colors.max(1) - colors.min(1) > 23))[0]
    dist, near = cKDTree(xyz[enamel]).query(xyz, k=12)
    mask &= dist[:, 0] < .208
    # Cover the bevel of each tab as well, stopping at the colored body.
    if mask.any():
        rim = cKDTree(xyz[mask]).query(xyz)[0]
        mask |= (rim < .032) & corner & (colors.max(1) < 135)
    # Weld only for the smoothing solve. Original indices, winding and UV seams survive.
    pos, inv = np.unique(xyz, axis=0, return_inverse=True)
    inv = inv.ravel()
    edit = np.unique(inv[mask])
    a = inv[faces].ravel()
    d = inv[np.roll(faces, 1, axis=1)].ravel()
    a, d = np.r_[a, d], np.r_[d, a]
    ref = pos.copy()
    degree = np.maximum(1, np.bincount(a, minlength=len(pos)))
    for _ in range(42):
        for j in range(3):
            mean = np.bincount(a, weights=pos[d, j], minlength=len(pos)) / degree
            pos[edit, j] += .54 * (mean[edit] - pos[edit, j])
    delta = pos[inv] - ref[inv]
    # Pull proud tabs in toward the adjacent sheet without opening holes.
    side = np.median(abs(x[enamel[near]]), axis=1)
    proud = np.clip(abs(x[mask]) - side[mask], 0, .06)
    delta[mask, 0] = .87 * delta[mask, 0] - .13 * np.sign(x[mask]) * proud
    delta = delta[np.unique(inv, return_index=True)[1]][inv]
    ids = np.where(np.linalg.norm(delta, axis=1) > .00001)[0]
    # Duplicate triangle corners where required so no UV interpolation crosses islands.
    tri = np.where(mask[faces].sum(1) >= 1)[0]
    center = xyz[faces[tri]].mean(1)
    # Use a representative adjacent paint sample, not the dark JPEG edge.
    lookup = cKDTree(xyz[enamel])
    hood = (center[:, 1] < h[5] + .01) & (center[:, 2] > -.4)
    center[hood, 2] += .095
    center[~hood, 1] += .049
    group = enamel[lookup.query(center, k=34)[1]]
    rgb = colors[group]
    median = np.median(rgb, axis=1)
    sample = group[np.arange(len(group)), np.argmin(np.sum(abs(rgb - median[:, None]), axis=2), axis=1)]
    output.write(struct.pack('<iiii', n, count, len(ids), len(tri)))
    for i in ids:
        output.write(struct.pack('<i3f', i, *delta[i]))
    for i, v in zip(tri, sample):
        output.write(struct.pack('<ii', i * 3, v))
    print(path.stem, len(ids), len(tri))


with (fleet / 'Fairings.bytes').open('wb') as f:
    for hull in range(1, 6):
        for suffix in ('', 'T'):
            fair(fleet / f'H{hull}{suffix}.bytes', f)
