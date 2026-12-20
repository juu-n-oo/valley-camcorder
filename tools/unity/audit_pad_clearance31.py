"""Blender second pass for ambiguous pad centres. Does not overwrite the ray parity report."""
import csv
import math
import struct
import sys
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

folder = Path(sys.argv[-1])
with (folder/'crossings.csv').open(encoding='utf-8-sig') as stream:
    pending = {(int(r['slot']),int(r['tick']),int(r['hand']),int(r['finger'])):
               r['classification'] for r in csv.DictReader(stream) if r['classification'] != 'outside'}
rays = []
for i in range(256):
    z = (i+.5)/128-1
    radius = math.sqrt(1-z*z)
    phi = i*math.pi*(3-math.sqrt(5))
    rays.append(Vector((radius*math.cos(phi),radius*math.sin(phi),z)))
rows = []
with (folder/'pads.bin').open('rb') as stream:
    def read(fmt):
        return struct.unpack('<'+fmt,stream.read(struct.calcsize('<'+fmt)))
    size = (folder/'pads.bin').stat().st_size
    while stream.tell()<size:
        slot,tick = read('2i')
        hands = [(read('?')[0],[Vector(read('3f')) for _ in range(5)]) for _ in range(2)]
        unit = abs(read('f')[0])*1000
        if tick == 0:
            parts = []
            for part in range(read('i')[0]):
                n,k = read('2i')
                vertices = list(struct.iter_unpack('<3f',stream.read(12*n)))
                faces = list(struct.iter_unpack('<3i',stream.read(k*4)))
                if faces:
                    parts.append(BVHTree.FromPolygons(vertices,faces,all_triangles=True))
        for side,(active,pads) in enumerate(hands):
            if not active:
                continue
            for digit,v in enumerate(pads):
                key = (slot,tick,side,digit)
                if key not in pending:
                    continue
                gap,j = min((t.find_nearest(v)[3]*unit,j) for j,t in enumerate(parts))
                closest = parts[j].find_nearest(v)[0]
                # An unobstructed ray to infinity precludes enclosure by a closed shell.
                # Count directions against the union. Never infer enclosure solely from occlusion.
                clear = sum(all(t.ray_cast(v,d)[0] is None for t in parts) for d in rays)
                result = 'open-path' if clear and gap>.01 else 'review'
                rows.append((*key,pending.pop(key),round(gap,3),clear,result,
                             *[round(x,5) for x in (v-closest).normalized()]))
assert not pending, pending
with (folder/'clearance.csv').open('w',newline='') as target:
    writer = csv.writer(target)
    writer.writerow(('slot','tick','hand','finger','parity','gapMm','clearOf256','centre','dx','dy','dz'))
    writer.writerows(rows)
print('Tested',len(rows),'open paths',sum(r[7]=='open-path' for r in rows))
