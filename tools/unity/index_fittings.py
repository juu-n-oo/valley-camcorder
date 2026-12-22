"""Blender export of the INDEX fittings in local Unity metres."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).parent))
from heritage_mesh import face, beam, box, begin, finish, repo, bundle, gzip, sin, cos, tau

white = (180,180,180)
black = (24,24,28)
steel = (142,145,151)
begin(12)

def lathe(rows, color=white, n=48):
    previous = []
    for z,rx,ry in rows:
        ring = [(rx*cos(tau*i/n),ry*sin(tau*i/n),z) for i in range(n)]
        if previous:
            for i in range(n):
                face([previous[i-1],previous[i],ring[i],ring[i-1]],color)
        previous = ring

for design in range(3):
    # Origin at the clamp on the steering column. Rear face stays fixed.
    def outline(i,t):
        a=i*tau/64
        def curve(x): return abs(x)**(.35 if design!=1 else .55)*(1 if x>=0 else -1)
        depth=.178+.051*t
        return ((.122+.043*t)*curve(cos(a)), -.052-depth*(1+curve(sin(a)))/2, -.10+.196*t)
    for i in range(64):
        a,b=outline(i,0),outline(i+1,0)
        face([(0,-.14,-.10),b,a],white)
        face([a,b,(0,-.14,-.10)],white)
        for j in range(12):
            if design==1 and j in (5,7,9) and i%16 in range(4,12): continue
            if design==2 and 2<=j<=8 and i%4==1: continue
            pts=[outline(i,j/12),outline(i+1,j/12),outline(i+1,(j+1)/12),outline(i,(j+1)/12)]
            face(pts,white)
            face(pts[::-1],white)
        for t in (0,1):
            beam(outline(i,t),outline(i+1,t),.004,white)
    finish(design,'Moulded basket',.35)
beam((0,.003,-.038),(0,.030,.046),.023,black,24)
for z in (-.032,.037):
    beam((0,.015+.31*z,z),(0,.015+.31*z,z+.006),.025,steel,24)
box(0,-.052,.043,.105,.012,.036,black)
for side in (-1,1):
    x=side*.034
    beam((side*.014,.018,.021),(x,-.052,.043),.005,black)
    beam((0,0,-.036),(x,-.056,-.074),.004,steel)
    beam((x,-.065,.043),(x,-.042,.043),.006,steel,12)
finish(3,'Stem clamp and backing plate')
lathe([(-.01,.19,.20),(.045,.185,.19),(.096,.151,.164),(.14,.093,.092),(.157,.002,.002)])
for i in range(28):
    def brim(i,d):
        a=(i/28-.5)*1.8
        return (.19*sin(a),.20*cos(a)+d*cos(a),-.01-.024*d/.104)
    pts=[brim(i,0),brim(i,.104),brim(i+1,.104),brim(i+1,0)]
    face(pts,white)
    face(pts[::-1],white)
finish(4,'Cap',.8)
for idx,r,d,h in [(5,.031,.032,.018),(6,.009,.009,.021),(7,.077,.091,.009),(8,.19,.201,.026),(9,.041,.047,.103)]:
    lathe([(0,r-.004,d-.004),(0,r,d),(h,r,d),(h,r-.004,d-.004)], n=36)
    if idx==7: beam((0,.09,0),(0,.09,-.018),.008,white)
    finish(idx,'Band',.7)
# Route both housings behind the basket, clear of the stem.
from mathutils import Vector
for i, (side, end) in enumerate([(-1,(-.024,-.102,-.217)),(1,(.012,-.01,-.118))]):
    points = [Vector(p) for p in [(side*.201,.043,.286),(side*.185,-.036,.20),
              (side*.094,-.008,-.024),(side*.045,.003,-.067),end]]
    def cubic(t):
        q=1-t
        a,b,c,d,e=points
        return a*q**4+b*4*t*q**3+c*6*q*q*t*t+d*4*q*t**3+e*t**4
    for j in range(30):
        beam(cubic(j/30),cubic((j+1)/30),.0025,black,8)
    finish(i+10,'Control housing',.7)
(repo/'unity/Assets/Valley/Resources/ValleyMap/Fitting.valleymesh').write_bytes(gzip.compress(bundle,mtime=0))
