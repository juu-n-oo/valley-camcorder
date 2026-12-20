"""Blender surface intersections from --glove-review in the normal valley scene."""
import csv
import struct
import sys
from pathlib import Path
from mathutils.bvhtree import BVHTree

folder = Path(sys.argv[-1])

def tree(stream):
    n, k = struct.unpack('<ii', stream.read(8))
    points = list(struct.iter_unpack('<3f', stream.read(n*12)))
    faces = list(struct.iter_unpack('<3i', stream.read(k*4)))
    return BVHTree.FromPolygons(points, faces, all_triangles=True)

rows = []
for path in sorted(folder.glob('glove-*.bin')):
    _, actor, tick, state = path.stem.split('-')
    with path.open('rb') as stream:
        count, = struct.unpack('<i', stream.read(4))
        digits = [tree(stream) for _ in range(8)]
        shells = [tree(stream) for _ in range(count)]
        assert not stream.read(1)
    for index, digit in enumerate(digits):
        pairs = sum(len(digit.overlap(shell)) for shell in shells)
        rows.append((actor, tick, state, index, pairs))
assert rows
with (folder/'gloves.csv').open('w',newline='') as out:
    writer = csv.writer(out)
    writer.writerow(('actor','tick','state','digit','trianglePairs'))
    writer.writerows(rows)
for actor in ('0','1'):
    print('Actor',actor,'intersecting samples by digit',
          [sum(a==actor and digit==i and n>0 for a,_,_,digit,n in rows) for i in range(8)])
