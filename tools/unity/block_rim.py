"""Summer 2004, scenery beyond the two playable estates.

The playable region stays in block_plan. The satellite reference supplies
relationships, not survey data. This section is a C reconstruction without
addresses, private interiors, paths, or gameplay spawn/collision volumes.
Blender authoring / VCM1 export is run via upper_lower.py.
"""
from block_geometry import Part, shapes, place, fade, grade_at, grade, shade, decor, xyz, DOMAIN, volumes
from math import cos, sin, pi, floor
from random import Random
from functools import lru_cache

# Continue the painted streets to the edge of the existing physical apron.
LINKS = [
    (-250,-228,-22,-6),(222,250,-22,-6),(-224,-212,280,348),
    (-68,-60,280,348), (210,222,278,348), (-70,-58,-52,-22),
    (210,222,-52,-22), (-224,-212,-52,-22),(-250,250,304,332),
]
VERTICAL = [(-218,6,-234,538),(-64,6,-272,-52),(-64,4,-52,640),(216,6,-272,624),
            (176,7,-283,550),(255,4,-262,544),(345,5,-218,480),
            (438,7,-300,674),(-267,3,-26,379),(-321,4,-151,345),
            (-374,4,-147,339),(-430,4,-138,340),(-514,4,-265,406)]
HORIZONTAL = [(-14,8,-514,519),(405,6,-310,557),(484,4,-223,561),
              (-130,3,-156,585),(-200,4,-245,499),(69,4,245,500),
              (154,4,245,559),(239,4,245,520),(318,14,-517,554),
              (43,3,-516,-251),(117,4,-518,-250),(166,3,-514,-250),(235,3,-517,-251)]

def approach(x,z):
    return any(a<=x<=b and c<=z<=d for a,b,c,d in LINKS)

def street(x,z,margin=0):
    return any(abs(x-m)<=w+margin and a-margin<=z<=b+margin for m,w,a,b in VERTICAL) or \
           any(abs(z-m)<=w+margin and a-margin<=x<=b+margin for m,w,a,b in HORIZONTAL)

@lru_cache(None)
def height(x,z):
    # Use the same subgrade and all 800 apron samples, rather than laying a
    # second plane underneath it. Beyond that seam blend into wooded ridges
    # and a lower, more open urban terrace in the east.
    d=max(-250-x,x-250,-52-z,z-348)
    if d<=0:return grade_at(x,z)
    # North leads into the low-rise market district. The wooded rise is
    # WEST, across the other estate (-Z), and curls round its south tip.
    # Keep all three arterial streets on the plain through the last turn.
    west=fade(-319,-570,z+17*sin(.023*x)-.49*max(0,x-140))
    north=fade(-504,-767,x+.087*z)
    ridge=fade(347,735,d)
    rise=west*(70+14*cos(z*.041+x*.015)+6*sin(x*.035)+19*sin(x*.013+z*.019))
    rise+=north*(24+9*cos(z*.033+x*.009))
    rise+=ridge*(69+24*sin(.018*x-.011*z)+27*cos(.011*z+.026*x)+11*sin(.029*z))
    base=grade(x,z)+.6*sin(x*.026+z*.016)+.29*cos(z*.07)
    return grade_at(x,z)*(1-fade(0,26,d))+(base+rise)*fade(0,26,d)

def axis(a,b,lanes):
    values=set(range(a,b+1,2))
    for t,r,lo,hi in lanes:
        values.update(w for w in (t-r,t+r) if w<a or w>b)
    for u,s in ((a,-1),(b,1)):
        for start,stop,step in [(4,76,4),(80,300,10),(300,496,20),(504,856,36)]:
            values.update(u+s*k for k in range(start,stop,step))
    return sorted(values)

class Sectors:
    def __init__(self):
        self.random=Random(82318)
        self.cells={}
        self.plots=[]
        self.n_trees=0
        self.avenue_trees=[(q['at'][0],q['at'][2]) for q in decor]
        self.signal=[(v['at'][0],v['at'][2]) for v in volumes if v['kind']=='Signal']
        self.n_apartments=0
    def piece(self,x,z,close=False):
        step=100 if close else 200
        key=(floor(x/step),floor(z/step),int(close))
        if key not in self.cells:
            name='District %d %d %d'%key
            s=self.cells[key]=shapes[name]=Part(name)
            place(name,kind='District',style=104,limit=290 if close else 0)
        p=self.cells[key];p.frame()
        return p
    def terrain(self):
        xs=axis(-250,250,VERTICAL)
        zs=axis(-52,348,HORIZONTAL)
        for a,b in zip(xs,xs[1:]):
            for c,d in zip(zs,zs[1:]):
                x=(a+b)*.5;z=(c+d)*.5
                if -250<x<250 and -52<z<348:continue
                p=self.piece(x,z)
                streetbed=street(x,z)
                near=streetbed or street(x,z,4)
                if streetbed:tone='666865'
                elif near:tone='979283'
                elif x<-518 or min(z+317,565-z,480-x)<0:tone='425536'
                elif x<-250 and -120<z<327:tone='aaa28e'
                elif (x>251 and -104<z<348) or z<-60 and x>-170:tone='a49e8e'
                else:tone='788458'
                land=1+.043*cos(.06*x+.112*z)+.027*sin(.055*z-.033*x)
                p.surface(shade(tone,land),a,c,b,d,height)
        # Return roads, crossings and the rail beside the bus lane continue
        # without a duplicate ground plane or a collider outside the map.
        for v,roads in enumerate((HORIZONTAL,VERTICAL)):
            for m,w,a,b in roads:
                for u in range(a,b-4,9):
                    x,z=(m,u) if v else (u,m)
                    if -256<x<256 and -58<z<354:continue
                    if v and m in (-64,-218) and z<0:continue
                    if x<-511 or z>500 or z<-242 or x>465:continue
                    p=self.piece(x,z)
                    dx,dz=(.09,4.8) if v else (4.8,.09)
                    p.surface('d5c078',x,z,x+dx,z+dz,height,.049)
        # Continue the centreline and broken white lane separators from
        # the west approach into the same grade that carries the hill.
        for centre in (-218,-64):
          for z in range(-235,-52):
            if any(abs(z+.5-m)<w+.3 for m,w,_,_ in HORIZONTAL):continue
            for s in (-1,1):
                p=self.piece(centre,z)
                a=centre+.158*s
                p.surface('d5b959',a-.059,z,a+.059,z+1,height,.047)
                if z%7<3:
                    a=centre+2.98*s
                    p.surface('dad8c8',a-.058,z,a+.058,z+1,height,.043)
    def allowed(self,x,z,w,d,frontage=False):
        a=x-w/2;b=x+w/2;c=z-d/2;e=z+d/2
        if b>-250 and a<250 and e>(-35 if frontage else -52) and c<348:return False
        if any(a<m+r+1.5 and b>m-r-1.5 and c<j and e>i for m,r,i,j in VERTICAL):return False
        if any(c<m+r+1.5 and e>m-r-1.5 and a<j and b>i for m,r,i,j in HORIZONTAL):return False
        if any(a<s+2 and b>q-2 and c<t+2 and e>l-2 for q,s,l,t in self.plots):return False
        self.plots.append((a,b,c,e))
        return True
    def building(self,x,z,w,d,n,angle=0,school=False,frontage=False):
        rng=self.random
        if not self.allowed(x,z,(d if angle else w)+1.8,(w if angle else d)+1.8,frontage):return False
        y=height(x,z);high=n>=7
        p=self.piece(x,z);p.frame((x,y,z),angle)
        self.n_apartments+=int(high)
        level=2.8 if high else 3.33
        h=level*n
        c=rng.choice(['e3e2d7','d3d2cc','d5ccbf','ded5bc','d3d7dc'] if high else
                     ['b68c74','9a7166','d4c4a6','bbafa3','bcb7ad','cdd0cf'])
        band=rng.choice(['92a7b2','b1b29d','a4b2a8','bfa595','9b9690'])
        if school:c='c89d83';band='9b4638'
        # Watertight ends, service risers, water tank rooms, parapets.
        # The long sides stay open until the inset galleries close them.
        p.box(c,0,h*.5-1.4,0,w,h+2.8,d,51)
        p.box(rng.choice(['738475','728884','85867d']),0,h+.07,0,w+.12,.14,d+.12,61)
        for s in (-1,1):
            p.box(shade(c,.85),s*(w*.5-.11),h+.32,0,.22,.49,d+.17,61)
            p.box(shade(c,.88),0,h+.29,s*(d*.5-.07),w,.42,.2,61)
            p.box(band,0,level*.28-1.4,s*d*.5,w,level*.56+2.8,.1,61)
        if high:
            for u in (-.305,.272):
                p.box(shade(c,.88),u*w,h+1.32,.12,6.3,3.03,7.9,61)
                p.box('7a7d78',u*w,h+2.94,.12,6.64,.24,8.31,61)
                p.box(band,u*w,h*.5,d*.5,3,h+.51,1.45,61)
                p.box('60645f',u*w,h+.422,d*.5,3.3,.36,1.71,61)
            for v in (-1,1):
                p.box(band,v*w*.5,h*.51,-d*.27,.18,h*.99,1.61,61)
                p.box(shade(c,.75),v*w*.5,h*.57,d*.24,.21,h*.82,2.23,61)
        else:
            p.box(shade(c,.81),-w*.21,h+.93,d*.14,w*.22,2.025,d*.32,61)
            p.rod('969696',(w*.24,h,d*.24),(w*.24,h+1.69,d*.24),.31,n=7)
        # One unshared UV island per side. X encodes bay number, Y the
        # actual slab count. This lets window mullions filter to the horizon.
        count=max(3,round(w/(3.38 if high else 2.6)))
        for s in (-1,1):
            a=-w*.5;b=w*.5;t=d*.5*s
            uvs=[(3,0),(3,n),(3+count,n),(3+count,0)]
            pts=[(a,0,t),(a,h,t),(b,h,t),(b,0,t)]
            if s>0:pts.reverse();uvs.reverse()
            p.face(pts,c,uvs)
            if high:
                for u in range(1,5):
                    p.box(shade(c,1.02),w*(u/5-.5),h*.5,t,.55,h,.97,61)
            else:
                p.box(rng.choice(['38747b','8e4b3f','486877','845c53','d7b876']),
                      0,2.72,t,w*.963,.63,.69,61)
            if max(-250-x,x-250,-52-z,z-348)>168:continue
            close=self.piece(x,z,True);close.frame((x,y,z),angle)
            for floor_no in range(1,n+1):
                close.box(shade(c,.94),0,level*floor_no-.09,t,w+.125,.17,.42,61)
            if not high:
                for u in range(max(2,round(w/6))):
                    xx=-w*.5+(u+.52)*w/max(2,round(w/6))
                    close.box('536767',xx,1.31,t+s*.3,w/max(2,round(w/6))*.87,2.13,.18)
                    close.box('60645b',xx,2.34,t+s*.62,w/max(2,round(w/6))*.88,.145,1.14)
        p.frame()
        return True

    def blocks(self):
        rng=self.random
        from block_perimeter import neighbours
        neighbours(self,height)
        # Eastern two/three storey shopping strips, taller slabs across the
        # south street, then two more residential districts beyond the park.
        for x in [271,297,328,365,392,422]:
            for z in range(-94,397,22):
                if x in (271,297) and 164<z<275:continue
                if x>340 and z>164:continue
                self.building(x+rng.uniform(-1,1),z+rng.uniform(-2,2),
                              rng.uniform(11,18.5),rng.uniform(9,12),rng.choice([2,3,3,4,5]),90)
        # Park and school court. Colour and layout are inferred, not a replica.
        self.building(87,382,51,14,4,school=True)
        self.building(109,365,19,11,3,90,True)
        self.building(285,205,53,14,4,90,True)
        self.building(-223,-76,33,12,2)
        from block_avenue import fringe
        fringe(self.plots)
        for x in (-183,-111,-13,68):
            for z in (452,519):
                self.building(x+rng.uniform(-3,3),z+rng.uniform(-3,3),
                              rng.uniform(43,60),14,rng.choice([12,14,15,16]))
        for z in (367,390,433,465,520):
            for x in (-167,-115,22,225,312,390):
                self.building(x,z,rng.uniform(36,49),14,rng.choice([10,12,14,15]))
        for x in [365,406,474]:
            for z in range(202,380,76):
                self.building(x,z,52,14,rng.choice([10,12,15]),90)
    def foliage(self,p,x,y,z,r,h,detailed):
        # Joined lobes with individually staggered, non-coplanar leaf masses.
        # Distant groups retain volume when looking straight down.
        rng=self.random
        n=8 if detailed else 5
        c=rng.choice(['59713a','3a5a29','60783a','536328','536934','5f764a'])
        u=rng.random()*2*pi
        foot=[];shoulder=[]
        for k in range(n):
            a=u+k*2*pi/n
            s=r*rng.uniform(.79,1.23)
            foot.append((x+cos(a)*s,y+h*rng.uniform(-.43,-.06),z+sin(a)*s))
            shoulder.append((x+cos(a+.19)*s*.72,y+h*rng.uniform(.17,.48),z+sin(a+.19)*s*.74))
        bottom=(x,y-h*.63,z);tip=(x+.18*r,y+h*.63,z-.17*r)
        for i in range(n):
            j=(i+1)%n
            p.face((bottom,foot[i],foot[j]),shade(c,rng.uniform(.55,.82)))
            p.face((foot[i],shoulder[i],shoulder[j],foot[j]),shade(c,rng.uniform(.8,1.18)))
            p.face((tip,shoulder[j],shoulder[i]),shade(c,rng.uniform(1.04,1.24)))
    def tree(self,x,z,h,detail=True):
        rng=self.random
        if street(x,z,.74):return
        if any(a-2<x<b+2 and c-2<z<e+2 for a,b,c,e in self.plots):return
        y=height(x,z)
        # Real branch fans continue on the other side of the street.
        # Keep the trunk and all three axes of the crown, also from the roof.
        dist=max(DOMAIN[0]-x,x-DOMAIN[1],DOMAIN[2]-z,z-DOMAIN[3])
        if dist<100:
            leaf=Random(round(x*1753)+round(z*973))
            if any((x-u)**2+(z-v)**2 < 3.9**2 for u,v in self.avenue_trees):return
            if any(a-3.7<x<b+3.7 and c-3.7<z<e+3.7 for a,b,c,e in self.plots):return
            if any((x-a)**2+(z-b)**2<3.47**2 for a,b in self.signal):return
            self.avenue_trees.append((x,z))
            idx=leaf.choice([0,1,2,3,3]) if x<-250 else leaf.choice([0,0,1,4,4])
            s=min(1.49,max(.68,h/(9.13,9.31,10.3,10.4,9.51)[idx]))
            decor.append(dict(model=idx,at=xyz(x,y-.052,z),turn=round(leaf.uniform(0,360),2),
                              size=round(s,4),background=dist>9))
            self.n_trees+=1
            return
        p=self.piece(x,z)
        r=h*rng.uniform(.28,.38)
        if detail:
            p.rod('594d3c',(x,y-.35,z),(x+.08,y+h*.71,z),h*.023,h*.009,n=6,cap=False)
            for k in range(3):
                a=k*2*pi/3+x+z
                end=(x+r*.64*cos(a),y+h*rng.uniform(.55,.74),z+r*.66*sin(a))
                p.rod('51493c',(x,y+h*.29,z),end,h*.012,h*.0055,n=4,cap=False)
                self.foliage(p,*end,.63*r,.375*h,True)
        if detail:
            self.foliage(p,x,y+h*.786,z,r*.85,h*.49,True)
        else:
            # An irregular treeline behind the last streets. Reduce the steep
            # pointed outlines visible on the ridge from the tennis courts.
            phase=rng.random()*pi*2
            for i in range(3):
                ang=phase+2*pi*i/3
                self.foliage(p,x+.68*r*cos(ang),y+h*(.45+.09*i),z+.73*r*sin(ang),
                             r*rng.uniform(1.01,1.36),h*rng.uniform(.68,.88),False)
        self.n_trees+=1
    def avenues(self):
        rng=self.random
        # Leave room for the new paved edge and the south shop entrance.
        for x in range(-223,221,8):
            if any(abs(x-k)<6 for k in (-174,-126,-82,-64,-6,66,108,165,214)):continue
            self.tree(x+rng.uniform(-.8,.8),-25.65+rng.uniform(-.31,.37),rng.uniform(9.38,12.53))
        # In the reverse view at the Songgang junction the west road
        # has its own trees and utility run. Keep the two kerbs clear.
        flank=Random(1241)
        for s in (-1,1):
            for j in range(30):
                self.tree(-218+s*flank.uniform(7.8,9.34),-29.08-j*7.23+flank.uniform(-.5,.5),
                          flank.uniform(9.28,13.15))
        # Staggered roadside row in the 20:40 view towards the wood.
        # Buildings shield the tree bases on the two corner lots.
        flank=Random(1240)
        for s in (-1,1):
            for j in range(27):
                self.tree(-64+s*flank.uniform(7.34,9.25),-32.4-j*7.21+flank.uniform(-.62,.61),
                          flank.uniform(8.54,12.59))
        # Rows along the play boundary, interrupted at junctions.
        for x in (-250,-226,-126,-70,-58,136,145,167,185,249,264,338):
            for z in range(-153,433,8):
                if -228<x<222 and -33<z<301:continue
                self.tree(x+rng.uniform(-.7,.7),z+rng.uniform(-1.1,1.1),rng.uniform(5.5,9.5))
        for z in (-118,-42,-29,307,334,359,397):
            for x in range(-246,327,9):
                if -228<x<222 and -33<z<301:continue
                self.tree(x+rng.uniform(-1.4,1.4),z+rng.uniform(-.8,.8),rng.uniform(5.5,10.4))
        # A graduated edge to the hill and plaza. Trees never march
        # across a street just because the surface mesh has ended.
        for x in (-246.8,-272,-316,-366,-390,-442):
            for z in range(-69,310,10):
                self.tree(x+rng.uniform(-1,1),z+rng.uniform(-2,2),rng.uniform(6.92,11),x>-348)
        for z in (-25.52,-3,132,241,302,336):
            for x in range(-497,-251,9):
                self.tree(x+rng.uniform(-1,1),z+rng.uniform(-1,1),rng.uniform(7.2,10.66),x>-332)
        for j in range(4):
            for x in range(-395,386,8):
                z=-308-j*7+rng.uniform(-3,3)
                self.tree(x+rng.uniform(-2,2),z,rng.uniform(7,14),j==0)
        for z in range(-665,-337,13):
            for x in range(-523,519,13):
                if rng.random()<.154:continue
                self.tree(x+rng.uniform(-5,5),z+rng.uniform(-5,5),rng.uniform(9,18),False)
        for x in range(-643,-526,14):
            for z in range(-303,501,12):
                if rng.random()<.23:continue
                self.tree(x+rng.uniform(-4,4),z+rng.uniform(-5,5),rng.uniform(9,17),False)
        # The wooded edge comes close to the short south rows. Keep
        # the north-west parking courts outside this contour clear.
        south=Random(199155)
        for x in range(42,199,9):
            for z in range(-291,-109,10):
                if x>-2*z-175 or x<-.64*z-63:continue
                if south.random()<.16:continue
                self.tree(x+south.uniform(-3,3),z+south.uniform(-3,3),south.uniform(9,16),z>-190)
        # Utility poles and sagging lines lead out of the playable street.
        for x,z,dx,dz,count in [(-237,-27,27,0,22),(-225.93,-36,0,-25,8),(-210.53,-34,0,-25,8),(232,3,0,29,14),(-218,336,29,0,13)]:
            last=None
            for i in range(count):
                a=x+dx*i;b=z+dz*i
                if street(a,b,.62) or any(l-1<a<r+1 and s-1<b<t+1 for l,r,s,t in self.plots):continue
                h=height(a,b);p=self.piece(a,b)
                p.rod('85867d',(a,h-.29,b),(a,h+9.4,b),.162,.115,n=7)
                p.box('606566',a,h+8.8,b,1.9 if dz else .104,.108,.104 if dz else 1.9)
                close=self.piece(a,b,True)
                for lateral in (-.74,0,.74):
                    q=a+(lateral if dz else 0);t=b+(lateral if dx else 0)
                    close.rod('545452',(q,h+8.8,t),(q,h+9.08,t),.071,n=6)
                    if last is None:continue
                    u,v,w=last;start=None
                    for k in range(6):
                        f=k/5
                        end=(q+(u-a)*(1-f),9.061+h*f+v*(1-f)-1.94*f*(1-f),t+(w-b)*(1-f))
                        if start:close.rod('303536',start,end,.019,n=3,cap=False)
                        start=end
                last=(a,h,b)

def district():
    s=Sectors()
    s.terrain();s.blocks();s.avenues()
    assert s.n_apartments>=25 and s.n_trees>2000
    print('DISTRICT sectors',len(s.cells),'plots',len(s.plots),'towers',s.n_apartments,'green',s.n_trees)
    # All joins match the border of the existing collidable 2 m grid.
    assert all(height(x,z)==grade_at(x,z) for x in (-250,250) for z in range(-52,349,2))
    assert all(height(x,z)==grade_at(x,z) for z in (-52,348) for x in range(-250,251,2))
    height.cache_clear()
