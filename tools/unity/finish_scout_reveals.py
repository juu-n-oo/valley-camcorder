"""Finish the moving S3/S4/S5/S7 doors under the live glass and door cards.

Run after build_tripo_fleet.py and bake_fleet_seats.py. Both arguments below
are directories. Supply original donors, not previously fitted vehicle files.
blender -b --factory-startup -t 2 -P tools/unity/finish_scout_reveals.py -- <Fleet> <independent destination>

The bake references ValleyCoachwork.DoorTrim for rubber seal and card heights.
Reuse SeatCuts masks for obsolete opaque fragments in the window opening.
Preserve triangle order, UVs, glass, roof and live seat removals.
"""
from pathlib import Path
import struct
import sys

import bmesh
import numpy as np

fleet, target = map(Path, sys.argv[-2:])
assert target.resolve() != fleet.resolve()
target.mkdir(parents=True, exist_ok=True)

record = struct.Struct('<4sBiiI')
cuts = bytearray((fleet/'SeatCuts.bytes').read_bytes())
index = {}
off = 0
while off < len(cuts):
    key, part, n, c, stamp = record.unpack_from(cuts, off)
    index[key.rstrip(b'\0').decode(), part] = off
    off += record.size + (c//3+7)//8
assert off == len(cuts)
assert ('S5', 1) not in index, 'Start from the original SeatCuts bake'


def mask(key, part, verts, tri, discard):
    stamp = 2166136261
    for v in tri[:, [0, 2, 1]].ravel().tolist():
        stamp = ((stamp ^ v)*16777619) & 0xffffffff
    header = record.pack(key.encode(), part, len(verts), tri.size, stamp)
    bits = np.packbits(discard, bitorder='little').tobytes()
    if (key, part) not in index:
        assert key == 'S5'
        cuts.extend(header + bits)
        return
    start = index[key, part]
    assert header == cuts[start:start+record.size]
    start += record.size
    for i, value in enumerate(bits):
        cuts[start+i] |= value


def fit(key):
    data = bytearray((fleet/(key+'.bytes')).read_bytes())
    offset = struct.unpack_from('<i', data)[0]+4
    info = struct.unpack_from('<10f', data, offset)
    offset += 40
    width = info[3]
    top = max(1.115, info[5]-.009)
    changed = {}
    parts = []
    for part in range(5):
        n, count = struct.unpack_from('<ii', data, offset)
        offset += 8
        verts = np.frombuffer(data, '<f4', n*5, offset).reshape(-1, 5)
        offset += n*20
        tri = np.frombuffer(data, '<i4', count, offset).reshape(-1, 3)
        offset += count*4
        parts.append((verts,tri))
    body = {tuple(p) for p in parts[0][0][:,:3] if abs(p[0])>.57}
    for part, (verts,tri) in enumerate(parts[1:],1):
        y = verts[:,1]
        old_glass = y[tri].min(axis=1)>top-.016
        assert old_glass.any() and not old_glass.all()
        mask(key, part, verts, tri, old_glass)
        bm = bmesh.new()
        points = [bm.verts.new(p) for p in verts[:,:3]]
        for i in np.unique(tri[~old_glass]):
            v = points[i]
            p = tuple(verts[i,:3])
            x,y,z = v.co
            if y>top-.026:
                # Ease any diagonal cut back under the moving rubber rail.
                v.co.y = top-.026+.033*np.tanh((y-top+.026)/.033)
            if .36<y<.53 and p in body and abs(x)>width-.12:
                # Register the two sides of the scalloped stamping to the
                # same threshold. Follow the wheel arch near the jambs.
                hi,lo = info[6:8] if part<=2 else info[7:9]
                f = np.clip(min(hi-z,z-lo)/.092, 0., 1.)
                v.co.y += (.445-y)*f*.97
            hi,lo = info[6:8] if part<=2 else info[7:9]
            shared_card = .55<y<1.115 and lo+.11<z<hi-.11
            # The S4 rear stamp folds back behind the latch and leaves
            # long diagonal fins through the fitted inner panel. Roll the
            # whole shared edge with the door and corresponding body seam.
            if key == 'S4' and part >= 3 and .48 < y < 1.115:
                shared_card = True
            if (p not in body or shared_card) and abs(x)<width+.014 and y>.48:
                # Compress hidden door-card spikes. Keep the order of the
                # surface layers rather than moving all points onto a plane.
                a = width+.014
                v.co.x = np.copysign(a-.021*np.tanh((a-abs(x))/.021), x)
            if p in body and v.co.y<top-.026 and tuple(v.co)!=p:
                changed[p] = tuple(v.co)
            verts[i,:3] = v.co
        bm.free()
        assert np.isfinite(verts).all()
        assert verts[tri[~old_glass],1].max() <= top+.008
        print(key, part, 'old glass faces', int(old_glass.sum()), 'upper edge', round(top,3))
    for p in parts[0][0][:,:3]:
        if tuple(p) in changed:
            p[:] = changed[tuple(p)]
    (target/(key+'.bytes')).write_bytes(data)


for name in ('S3','S4','S5','S7'):
    fit(name)
(target/'SeatCuts.bytes').write_bytes(cuts)
