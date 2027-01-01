"""Export the working craft to Valley VCM1. No renderer-only proxies."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from airship_hull import *
def canopy(s):
 def at(u,v):
  w=u*TAU
  h=1.41*v
  r=1.53*cos(h)*(.972+.029*cos(w*14))
  return (r*sin(w),2.84+1.15*sin(h)+.043*cos(w*14)*(1-v)**2,r*cos(w))
 def c(u,v):return (QUILT,shade('ece1c5',.86+.095*cos(7*TAU*u)))
 s.grid(c,84,12,at,wrap=True)
 s.grid((CLOTH,'baab8a'),42,8,lambda u,v:(at(u,v)[0],at(u,v)[1]-.021,at(u,v)[2]),True,True)
 for i in range(14):
  a=unit(i+.5,14)
  s.rod((LINE,'624832'),(.278*sin(a),.176,.18*cos(a)),at((i+.5)/14,0),.009,n=4)
  s.cable((LINE,'947549'),[at((i+.5)/14,j/8) for j in range(9)],.011,4)
 s.ring(iron,(0,3.98,0),(0,1,0),.239,.013,28,5)
 for k in signs():
  for j in signs():
   s.rod((LINE,'5e4227'),(.32*k,.015,.17*j),(.32*k,.275,.17*j),.024,n=6)
def ball(s):
 s.ball((OPTIC,'282239'),(0,0,0),.141,26,14)
 for x,y in [(-.029,.025),(.024,.036),(.006,-.026)]:
  s.ball('09090b',(x,y,.135),(.012,.012,.005),9,6)
def shred(s):
 s.grid((QUILT,'fffaf3'),9,4,lambda u,v:(u-.5,.152*sin(u*8+v*5)+.036*cos(v*8),(.49+.078*cos(u*17))*(v-.5)))
def splinter(s):
 for a,b,c in [(0,1,3),(1,2,3),(2,0,3),(1,0,2)]:
  p=[(-.47,-.035,-.046),(-.19,.051,.09),(-.42,.065,.072),(.59,-.03,-.02)]
  s.face([p[i] for i in (a,b,c)],wood)
def puncture(s):
 for j in range(11):
  def q(i):return (.041*sin(unit(i,11))*(1+.28*sin(i*4)),.037*cos(unit(i,11)),.003)
  s.face([(0,0,0),q(j+1),q(j)],"291f16")
  s.face([q(j),q(j+1),(.064*sin(unit(j+.5,11)),.061*cos(unit(j+.5,11)),.01*(j%3))],(QUILT,'bd955b'))
def crack(s):
 for j in range(6):
  a=unit(j,6)
  s.cable('403935',[(0,0,0),(.08*sin(a),.08*cos(a),0),(.14*sin(a+.25),.14*cos(a+.25),0),(.271*sin(a),.271*cos(a),0)],lambda v:.012-.009*v,4)
def glint(s):
 s.ball((LIT,'ffe1aa'),(0,0,0),.033,8,5)
def props(put):
 for i,(name,func) in enumerate([('Globe',ball),('Silk',canopy),('Cloth',shred),('Timber',splinter),('Hole',puncture),('Crack',crack),('Ember',glint)]):put(50+i,name,func)

def build(out,preview=False):
 # Keep near runners independent, and use equivalent parts with
 # coarser counts for distant cameras. Hit geometry has its own ids.
 sets=[]
 def put(i,key,fn,lod=0,at=None):
  s=Surface(key,lod)
  if at:s.frame(at)
  fn(s)
  sets.append((i,s))
 for lod in range(2):
  if preview and lod==1:continue
  offset=lod*20
  def ship(id,name,fn,at=None):put(offset+id,name+('_d' if lod else ''),fn,lod,at if preview else None)
  ship(0,'Hull',lambda s:(shell_plates(s),outriggers(s)))
  ship(1,'Deck',lambda s:(rail(s),joinery(s)))
  if lod==0:ship(2,'Helm',helm)
  ship(3,'Bear',lambda s:cloth_head(s,True))
  ship(4,'Rabbit',lambda s:cloth_head(s,False))
  ship(5,'Stays',tether)
  ship(6,'Burner',burner)
  ship(7,'Fan',cage,(4.207,1.873,0))
  ship(8,'Rotor',blade,(4.207,1.873,0))
  ship(9,'Camera',lens,(0,-.81,8.842))
  ship(10,'Turret',turret,(0,-3.566,0))
  ship(11,'Barrel',bore,(0,-4.051,0))
  if lod==0:ship(12,'Plume',flame,(0,5.671,0))
 if preview:
  put(16,'Left',cage,0,(-4.207,1.873,0))
  put(17,'LeftRotor',blade,0,(-4.207,1.873,0))
 else:
  put(40,'Sheer',lambda s:shell_plates(s,True),2)
  put(41,'Bridle',lambda s:tether(s,True),2)
  put(42,'Balusters',lambda s:rail(s,True),2)
  put(43,'Boards',lambda s:joinery(s,True),2)
  props(put)
 path=out/('Study.valleymesh' if preview else 'Viking.valleymesh')
 with path.open('wb') as raw,gzip.GzipFile(filename='',fileobj=raw,mtime=0,mode='wb',compresslevel=6) as g:
  g.write(struct.pack('<4si',b'VCM1',len(sets)))
  for idx,part in sets: part.write(g,idx)
 print('AIR WORKSHOP',len(sets),path.stat().st_size)

if __name__=='__main__':
 build(Path(sys.argv[sys.argv.index('--')+1]))
