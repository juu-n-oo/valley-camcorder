"""Compare previously ambiguous fingers with the current animated prop in Blender."""
import csv
import struct
import sys
from pathlib import Path
from mathutils.bvhtree import BVHTree

folder, baseline = map(Path, sys.argv[-2:])
with baseline.open(encoding='utf-8-sig') as f:
    cases = [tuple(int(row[k]) for k in ('slot','tick','hand','finger'))
             for row in csv.DictReader(f) if row['classification']=='uncertain']

def surface(stream, hand=False):
    n,k = struct.unpack('<ii',stream.read(8))
    vertices = list(struct.iter_unpack('<3fi' if hand else '<3f',stream.read(n*(16 if hand else 12))))
    faces = list(struct.iter_unpack('<3i',stream.read(k*4)))
    return vertices,faces

report = []
for slot,tick,side,digit in cases:
    with (folder/f'{slot}-{tick}-{side}.fingers').open('rb') as stream:
        stream.read(4)  # Uniform scale, unnecessary for intersection tests.
        hand,faces = surface(stream,True)
        # Include the boundary triangles where each finger joins the palm.
        region = [face for face in faces if any(hand[i][3]==digit for i in face)]
        assert region
        finger = BVHTree.FromPolygons([v[:3] for v in hand],region,all_triangles=True)
        parts = struct.unpack('<i',stream.read(4))[0]
        hits = set()
        pairs = 0
        for j in range(parts):
            vertices,tri = surface(stream)
            if not tri:
                continue
            prop = BVHTree.FromPolygons(vertices,tri,all_triangles=True)
            overlap = finger.overlap(prop)
            pairs += len(overlap)
            hits.update(a for a,b in overlap)
        assert parts and not stream.read(1)
        report.append((slot,tick,side,digit,len(region),len(hits),pairs))
with (folder/'finger-surfaces.csv').open('w',newline='') as target:
    writer = csv.writer(target)
    writer.writerow(('slot','tick','hand','finger','faces','intersectingFaces','trianglePairs'))
    writer.writerows(report)
print('Posed surfaces',len(cases),'with intersections',sum(bool(r[-1]) for r in report))
