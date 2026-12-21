"""Compare previously ambiguous fingers with the current animated prop in Blender."""
import csv
import struct
import sys
from pathlib import Path
from mathutils.bvhtree import BVHTree

if '--all' in sys.argv:
    folder=Path(sys.argv[-1])
    cases={tuple(map(int,p.stem.split('-'))):range(5) for p in folder.glob('*.fingers')}
else:
    folder, baseline = map(Path, sys.argv[-2:])
    cases={}
    with baseline.open(encoding='utf-8-sig') as f:
        for row in csv.DictReader(f):
            if row['classification']=='uncertain':
                key=tuple(int(row[k]) for k in ('slot','tick','hand'))
                cases.setdefault(key,[]).append(int(row['finger']))
assert cases

def surface(stream, hand=False):
    n,k = struct.unpack('<ii',stream.read(8))
    vertices = list(struct.iter_unpack('<3fi' if hand else '<3f',stream.read(n*(16 if hand else 12))))
    faces = list(struct.iter_unpack('<3i',stream.read(k*4)))
    return vertices,faces

report = []
for (slot,tick,side),digits in sorted(cases.items()):
    with (folder/f'{slot}-{tick}-{side}.fingers').open('rb') as stream:
        stream.read(4)
        hand,faces=surface(stream,True)
        fingers=BVHTree.FromPolygons([v[:3] for v in hand],faces,all_triangles=True)
        parts=struct.unpack('<i',stream.read(4))[0]
        hits={}
        for j in range(parts):
            vertices,tri=surface(stream)
            if not tri:
                continue
            prop=BVHTree.FromPolygons(vertices,tri,all_triangles=True)
            for index,_ in fingers.overlap(prop):
                hits[index]=hits.get(index,0)+1
        assert parts and not stream.read(1)
        counts=[0]*5
        touched=[0]*5
        pairs=[0]*5
        for i,(a,b,c) in enumerate(faces):
            for digit in {hand[a][3],hand[b][3],hand[c][3]}:
                if digit<0:
                    continue
                counts[digit]+=1
                if i in hits:
                    touched[digit]+=1
                    pairs[digit]+=hits[i]
        for digit in digits:
            assert counts[digit]
            report.append((slot,tick,side,digit,counts[digit],touched[digit],pairs[digit]))
with (folder/'finger-surfaces.csv').open('w',newline='') as target:
    writer = csv.writer(target)
    writer.writerow(('slot','tick','hand','finger','faces','intersectingFaces','trianglePairs'))
    writer.writerows(report)
print('Posed surfaces',len(report),'with intersections',sum(bool(r[-1]) for r in report))
