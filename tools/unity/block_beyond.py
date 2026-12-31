"""Songgang surroundings, additional scenery only. Run in Blender in background.

The stop survey follows block_rim's X south / Z east convention. Exterior
mass beyond the red line is estimated. It is never used by the route graph,
score zones, shot occlusion or physics. See docs/INTERIM_200.md.
"""
import gzip
import struct
import sys
from pathlib import Path
from math import sin, cos, floor, ceil
from random import Random
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_geometry import Part, U, fade, shade
from block_rim import Sectors, height, axis, VERTICAL, HORIZONTAL

rand=Random(200042)
pieces={}
def section(x,z,near=False):
    # Keep separately cullable sectors. Detail in the foreground stops at
    # the window unit scale, distant window frequency is resolved in District.
    m=244 if near else 1250
    key=(int(near),floor(x/m),floor(z/m))
    if key not in pieces:pieces[key]=Part('Songgang '+str(key))
    p=pieces[key];p.frame()
    return p

def grain(x,z):
    return sin(.016*x-.009*z)+.43*cos(.029*x+.019*z)+.21*cos(.032*x-.043*z)

xs=axis(-250,250,VERTICAL)
zs=axis(-52,348,HORIZONTAL)
def farther(x,z):
    edge=max(xs[0]-x,x-xs[-1],zs[0]-z,z-zs[-1])
    if edge<=0:return height(x,z)
    # Keep the visible ridgeline beyond the last row of blocks. The terrain
    # ring extends past the survey and replay far planes in every direction.
    shoulder=76+48*grain(x,z)+21*sin(.004*x+.006*z)
    rim=fade(180,1460,edge)*(160+103*sin(.0038*x-.0011*z)+50*cos(.0033*z+.002*x))
    a=fade(0,144,edge)
    return height(x,z)*(1-a)+a*(shoulder+rim)

def ridges():
    # Keep Quarter's exact order and sampling along each seam. Widen the
    # strips with distance, sharing the corner vertices between neighbours.
    def stitch(left,right):
        path=left
        cx,cz=0,148
        for delta in (24,60,108,166,244,349,482,662,899,1196,1592,2068,2684,3440):
            q=[(x+delta*(x-cx)/1080,z+delta*(z-cz)/1080) for x,z in right]
            for (x,z),(a,b),(c,d),(u,v) in zip(path,path[1:],q,q[1:]):
                x0=(x+a+c+u)*.25;z0=(z+b+d+v)*.25
                p=section(x0,z0)
                l=.983+.059*grain(x0,z0)
                color=shade(('52634d' if z0>0 else '455b41') if delta<670 else '586956',l)
                p.face([(x,farther(x,z),z),(a,farther(a,b),b),
                        (u,farther(u,v),v),(c,farther(c,d),d)],color)
            path=q
    edges=[[(x,zs[0]) for x in xs],[(xs[-1],z) for z in zs],
           [(x,zs[-1]) for x in xs[::-1]],[(xs[0],z) for z in zs[::-1]]]
    for row in edges:stitch(row,row)

def gables(p, centre, angle, w, d, floors, level, close, serial=0):
    # End walls are the most visible surface when looking along the avenues.
    # Keep a broad plaster return and a single narrow glazed stair strip.
    # The blue, yellow and pink risers follow the street and walking views.
    from block_geometry import tr
    from block_mural import number
    x, y, z = centre
    pattern = (int(abs(x)*.21)+int(abs(z)*.49)) % 5
    accent = ('a5b5c8','d9bc89','8ba6b3','c99883','a3a9ad')[pattern]
    h = level*floors
    for side in [-1,1]:
        p.frame(tr((side*w*.5,0,0),centre,angle),angle+side*90)
        # Preserve clearance to the original end-wall service risers.
        face = .136 if close else .084
        stripe = (-.32 if pattern%2 else .32)*d
        if not close:
            face = .192
        p.box(accent,stripe,h*.487,face,d*.205,h*.974,.135,59)
        p.box('687676',0,.21,face+.04,d+.13,2.97,.18,59)
        p.box('929c9b',0,h-.46,face,d+.035,.42,.22,59)
        p.box('6c7779',0,h-.75,face,d,.16,.126,8)
        # Stair landing windows use the existing district filtering at
        # distance, with a shaded transom at each of the closer landings.
        low, high = level*1.02, h-level
        margin = max(1.05, d*.089)
        pane = face+.106
        p.face([(stripe+margin,low,pane),(stripe+margin,high,pane),
                (stripe-margin,high,pane),(stripe-margin,low,pane)],
               shade(accent,.87),[(3,0),(3,floors-2),(4,floors-2),(4,0)])
        if close:
            for sign in (-1,1):
                p.box('e3e1d4',stripe+sign*margin,h*.5,pane,.146,h-2*level,.268,59)
            for storey in range(2,floors):
                p.box('809097',stripe,level*storey+.09,pane+.098,margin*2+.12,.19,.184,9)
            p.box('e0d7c1',0,h*.46,face+.02,2.55,h*.68,.12,59)
            p.box(shade(accent,.85),0,h*.28,face+.11,2.59,h*.325,.079,8)
            if serial:
                number(p,0,h-3.97,face+.199,str(serial),1.46,'484e52')
    p.frame(centre,angle)

class NeighbourSurvey(Sectors):
    def building(self,x,z,w,d,n,angle=0,school=False,frontage=False):
        if not super().building(x,z,w,d,n,angle,school,frontage):return False
        if n>=7 and not frontage:
            near=max(-250-x,x-250,-52-z,z-348)<165
            gables(section(x,z,near),(x,height(x,z),z),angle,w,d,n,2.8,near,
                   510+self.n_apartments if near else 0)
        if not (-480<x<438 and -230<z<498):return True
        y=height(x,z);h=n*(2.8 if n>=7 else 3.33)
        p=section(x,z,True);p.frame((x,y,z),angle)
        # Each shoulder gets a drain on the corner, different roof services,
        # a guard around the service door and the weather hood over the entry.
        for s in (-1,1):
            p.box('818488',w*.5*s,s*.02+h*.5,-d*.37,.154,h,.163,61)
        if n<7:
            count=rand.randrange(1,4)
            for i in range(count):
                u=w*(.08+.103*i)
                p.box('81867d',u,h+.294,-d*.22,.96,.31,.88,61)
                p.box('d3d1bc',u,h+.698,-d*.22,1.018,.702,.61,61)
                p.box('545f5b',u,h+.731,-d*.22+.313,.836,.466,.026,8)
            if school:
                for t in [-1,1]:
                    p.box('80372b',0,h-.66,t*d*.5,w+.152,.51,.27,61)
                    p.box('be886f',0,2.8,t*(d*.5+1),6.98,.22,2.66,63)
                    for k in (-1,1):
                        p.box('eee7d8',k*2.87,1.37,t*(d*.5+1.71),.31,2.74,.35,61)
            elif x<-245 or x>250:
                # Separate folds and valance. Neither signs nor photos are
                # transferred from the video. Each business has a colour run.
                for s in (-1,1):
                    t=s*(d*.5+.17)
                    for k in (-1,1):
                        u=k*w*.242;b=w*.222
                        color=rand.choice(('366d92','976653','425c6c','4e8777','b98957','98504b'))
                        p.face([(u-b,2.58,t),(u+b,2.58,t),(u+b,2.26,t+s*1.19),(u-b,2.26,t+s*1.19)][:: -s],color)
                        p.box(shade(color,.88),u,2.16,t+s*1.19,2*b,.218,.075,61)
                        p.box('cdd2be',u,3.62,t,2*b,.099,.34,61)
        else:
            # Short shadows under parapets and paired stair service rooms.
            for t in [-1,1]:
                for k in range(-1,2):
                    xx=(.255*t+.076*k)*w
                    p.box('686f72',xx,h+.45,-d*.384,1.02,.58,.79,61)
                    p.box('b4bbb6',xx,h+.79,-d*.384,1.2,.14,.88,61)
                p.box('8c968e',0,h+.58,t*d*.5,w+.258,.12,.368,61)
                if not frontage:continue
                # Unbroken thin edge on the balcony. The end gables and
                # building numbers are already in the original model.
                for i in range(1,n):
                    p.box('667e88',0,i*2.8+.238,t*(d*.5+.062),w-.28,.148,.168,8 if t>0 else 4)
        return True

def warehouses(s):
    # The far side of the main boulevard is a mix of low sheds and offices.
    # Avoid the existing apartment slabs, avenue and parked forecourts.
    count=0
    for x in (-225,-137,-77,-23,48,124,198,283,357):
        for z in (361,433,551,595):
            w=rand.uniform(26,43);d=rand.uniform(18,32)
            if not s.allowed(x,z,w+3,d+3):continue
            count+=1
            h=rand.uniform(6.8,11.6);y=height(x,z)
            p=section(x,z,True);p.frame((x,y,z))
            p.box('9daba7',0,h/2-1.7,0,w,h+3.4,d,62)
            roof=rand.choice(['497493','58796e','b2bfbe','848788','528289'])
            for t in (-1,1):
                e=t*(d*.5+.46)
                p.face([(-w*.5-.4,h,e),(-w*.5-.4,h+1.32,0),(w*.5+.4,h+1.32,0),(w*.5+.4,h,e)][::-t],shade(roof,.96+t*.09))
                p.face([(w*.5*t,h,-d*.5),(w*.5*t,h+1.32,0),(w*.5*t,h,d*.5)][::t],'a2aca5')
                p.box('777970',0,h-.13,e,w+.8,.28,.24,61)
            for j in range(3):
                p.box('d3d6ce',w*(j-1)*.249,h+1.4,0,w*.16,.52,1.872,61)
            for j in range(5):
                p.box('627684',w*(j-2)*.18,h*.63,-.5*d-.16,w*.168,h*.188,.5,61)
                p.box('dddcc8',w*(j-2)*.18,h*.76,-.5*d-.51,w*.17,.18,1.071,61)
            p.box('3e5558',0,2,-d*.5-.15,6.7,4,.419,61)
            p.box('688496',0,4.33,-d*.5-1.32,7.68,.22,3.12,63)
    return count

def courtyards(s):
    # The strip just behind the final north, east and south blocks.
    # Rotate the long faces by district, keep access across the gaps.
    n=0
    for x in range(-640,706,66):
        for z in range(-323,880,47):
            if -505<x<534 and z<625 or z< -298 or -350<z<-180 and x< -518:continue
            if max(x-250,-250-x,z-348)>542 or rand.random()<.21:continue
            a=x+rand.uniform(-5,5);b=z+rand.uniform(-3,3)
            w=rand.uniform(29,52);d=rand.uniform(11.3,15.5)
            if not s.allowed(a,b,w+6,d+5):continue
            h=height(a,b)
            if max(abs(height(a+u*w*.5,b+v*d*.5)-h) for u in (-1,1) for v in (-1,1))>7:continue
            n+=1
            floors=rand.choice([9,11,12,15,15,16,17]) if b>550 or a>473 else rand.choice([3,4,5,9])
            top=floors*2.85
            colour=rand.choice(('c7cdc6','b3bdbd','d8d1c2','c9bdb0','c9c5b4'))
            p=section(a,b);p.frame((a,h,b))
            p.box(colour,0,top*.5-4,0,w,top+8,d,48)
            if floors>=7:
                gables(p,(a,h,b),0,w,d,floors,2.85,False)
            p.box('697f78',0,top+.22,0,w+.22,.44,d+.19,61)
            for side in (-1,1):
                q=side*d*.5;r=w*.5
                uv=[(3,-2),(3,floors),(3+round(w/3),floors),(3+round(w/3),-2)]
                p.face([(-r,-8,q),(-r,top,q),(r,top,q),(r,-8,q)][::-side],colour,uv[::-side])
                p.box('a6ada9',side*r*.56,top+1.62,0,6.29,2.55,6.8,61)
                p.box('a8b2b1',side*r*.56,top*.5,q,2.61,top+.58,1.11,61)
    return n

def build():
    s=NeighbourSurvey()
    s.blocks()
    sheds=warehouses(s); towers=courtyards(s)
    ridges()
    faces=0
    with open(U/'Beyond.valleymesh','wb') as out,gzip.GzipFile(fileobj=out,mode='wb',mtime=0,filename='',compresslevel=5) as g:
        g.write(struct.pack('<4si',b'VCM1',len(pieces)))
        for i,(_,p) in enumerate(sorted(pieces.items())):
            assert p.f and len(p.p)==len(p.c)==len(p.uv)
            faces+=p.write(g,i)
    print('BEYOND',len(pieces),'sectors',faces,'triangles',sheds,'sheds',towers,'slabs')
    assert faces<214000 and len(pieces)<148 and sheds>=3 and towers>20

if __name__=='__main__':
    build()
