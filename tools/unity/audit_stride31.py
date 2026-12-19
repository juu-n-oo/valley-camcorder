import struct,sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from pathlib import Path
folder=Path(sys.argv[-1])
f=(folder/'pads.bin').open('rb')
def read(fmt):
 return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
def classify(tree,point,bounds):
 # Rays can strike unrelated open panels. Outside a part's AABB is unambiguous.
 if any(v<lo or v>hi for v,(lo,hi) in zip(point,bounds)):return 'outside'
 # Compare three non-axial crossing counts. Open shells can disagree.
 votes=0
 for direction in directions:
  start=point
  for count in range(128):
   hit,_,_,_=tree.ray_cast(start,direction)
   if hit is None:break
   start=hit+direction*.00001
  else:return 'uncertain'
  votes+=count%2
 return ('outside','uncertain','uncertain','inside')[votes]
directions=[Vector(v).normalized() for v in [(1,.217,.098),(-.128,1,.226),(.317,-.173,1)]]
rows=['slot,tick,hand,finger,mm,part,classification']
while f.tell()<(folder/'pads.bin').stat().st_size:
 slot,tick=read('2i')
 hands=[(read('?')[0],[Vector(read('3f')) for _ in range(5)]) for _ in range(2)]
 scale,=read('f')
 if not tick:
  count,=read('i')
  trees=[]
  boxes=[]
  for _ in range(count):
   n,k=read('2i')
   verts=list(struct.iter_unpack('<3f',f.read(n*12)))
   faces=list(struct.iter_unpack('<3i',f.read(k*4)))
   if faces: boxes.append([(min(axis),max(axis)) for axis in zip(*verts)])
   if faces: trees.append(BVHTree.FromPolygons(verts,faces,all_triangles=True))
  print('Slot',slot,'parts',len(trees))
  assert trees
  stats=[[],[]]
 for side,(active,pads) in enumerate(hands):
  if not active:continue
  for digit,v in enumerate(pads):
   dist,idx=min((t.find_nearest(v)[3]*abs(scale)*1000,i) for i,t in enumerate(trees))
   labels=[classify(tree,v,box) for tree,box in zip(trees,boxes)]
   state='inside' if 'inside' in labels else 'uncertain' if 'uncertain' in labels else 'outside'
   rows.append(f'{slot},{tick},{side},{digit},{dist:.3f},{idx},{state}')
   stats[side].append(dist)
 if tick==64:print('Pad proximity by hand (count, under 5.5mm, min mm)',[(len(a),sum(x<5.5 for x in a),round(min(a),2)) if a else () for a in stats])
(folder/'crossings.csv').write_text('\n'.join(rows)+'\n')
