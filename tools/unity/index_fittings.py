"""Blender export of the INDEX fittings in local Unity metres."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).parent))
from heritage_mesh import face, beam, box, begin, finish, repo, bundle, gzip, sin, cos, tau

white = (180,180,180)
black = (24,24,28)
steel = (142,145,151)
begin(15)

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
# Structured six-panel cap, folded brim edge and running stitch.
from mathutils import Vector
from math import pi
rows=[(-.012,.19,.20)]+[(.157*sin(k*pi/48),.19*cos(k*pi/48),.2*cos(k*pi/48)) for k in range(24)]
lathe(rows,n=72)
lathe([(-.012,.19,.20),(-.012,.183,.193),(.006,.184,.194)],black,72)
for j in range(6):
    a=tau*j/6
    def seam(k):
        z,x,y=rows[k]
        return (cos(a)*(x+.0008),sin(a)*(y+.0008),z+.0007)
    for k in range(1,24):
        beam(seam(k),seam(k+1),.00135,steel)
beam((0,0,.153),(0,0,.163),.012,white,32)
def brim(i,d,z=0):
    a=(i/48-.5)*1.91
    return ((.19+d)*sin(a),(.20+d)*cos(a),-.01-.23*d-.024*sin(a)**2+z)
for i in range(48):
    for z,color in [(0,white),(-.006,steel)]:
        face([brim(i,0,z),brim(i,.104,z),brim(i+1,.104,z),brim(i+1,0,z)],color)
    beam(brim(i,.104,-.003),brim(i+1,.104,-.003),.0035,steel)
    if i%2==0:
        for d in (.088,.095):
            beam(brim(i,d,.001),brim(i+1,d,.001),.00082,steel)
finish(4,'Panel cap',.8,True)


def ring(pos,axis,radial,a,b,radius,color,steps=16,sides=6):
    u=Vector(axis).normalized()
    v=Vector(radial).normalized()
    normal=u.cross(v).normalized()
    def at(i,j):
        t=i*tau/steps
        ray=(u*(cos(t)*b)+v*(sin(t)*a)).normalized()
        return Vector(pos)+u*(cos(t)*a)+v*(sin(t)*b)+radius*(ray*cos(j*tau/sides)+normal*sin(j*tau/sides))
    for i in range(steps):
        for j in range(sides):
            face([at(i,j),at(i+1,j),at(i+1,j+1),at(i,j+1)],color)


for idx,r,d,h in [(5,.032,.033,.018),(6,.009,.009,.021),(7,.083,.102,.009),(8,.19,.201,.026),(9,.041,.047,.103)]:
    if idx in (5,7):
        count=27 if idx==5 else 51
        for i in range(count):
            a=tau*i/count
            depth=.01 if idx==5 else .046
            c=(r*sin(a),d*cos(a),.008-depth*max(0,cos(a))**3)
            tangent=Vector((r*cos(a),-d*sin(a),3*depth*max(0,cos(a))**2*sin(a))).normalized()
            radial=Vector((sin(a),cos(a),0))
            up=radial.cross(tangent).normalized()
            ring(c,tangent,up if i%2 else radial,.0057 if idx==5 else .0081,.0035,.00155 if idx==5 else .00132,white if i%2 else steel)
        box(0,-d,.008,.012,.008,.009,steel)
        beam((-.004,-d-.004,.008),(.004,-d-.004,.008),.0019,white)
        if idx==7:
            ring((0,d,-.043),(1,0,0),(0,0,1),.004,.005,.0014,steel)
            beam((0,d,-.063),(0,d+.004,-.063),.016,steel,40)
            beam((0,d+.004,-.063),(0,d+.006,-.063),.013,white,40)
            ring((0,d+.006,-.063),(1,0,0),(0,0,1),.01,.01,.0014,steel,28)
            for k in range(5):
                a=tau*k/5
                beam((0,d+.007,-.063),(.007*sin(a),d+.007,-.063+.007*cos(a)),.00135,steel)
    else:
        lathe([(0,r-.004,d-.004),(0,r,d),(h,r,d),(h,r-.004,d-.004)], n=64)
    finish(idx,'Band',.77,True)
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
# Closed inner volumes in bone-local space. Top, upper arm and thigh.
for idx,sections in [
    (12,[(-.123,.063,.041),(-.03,.091,.057),(.129,.091,.053),(.191,.081,.041),(.218,.04,.032)]),
    (13,[(-.161,.021,.021),(-.081,.029,.028),(-.018,.032,.03),(.01,.021,.02)]),
    # End inside the shorts, before the independent knee bend. Leave the
    # end cap behind the actual skin rather than drawing across its front.
    (14,[(-.182,.019,.018),(-.109,.023,.024),(-.036,.029,.028),(.017,.026,.025)])]:
    colour=(171,140,119) if idx==14 else (167,120,92)
    lathe([(sections[0][0],.001,.001)]+sections+[(sections[-1][0],.001,.001)],colour,36)
    finish(idx,'Inner contour',.94,True)
(repo/'unity/Assets/Valley/Resources/ValleyMap/Fitting.valleymesh').write_bytes(gzip.compress(bundle,mtime=0))
