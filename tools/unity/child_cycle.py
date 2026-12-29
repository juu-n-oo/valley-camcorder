"""18-inch play cycle. Run in Blender, see HWAYANG_REFERENCE_ASSETS.md.
Measured in the existing WheelCollider/contact rig millimetres, forward -Z.
Solid paint and hardware are independent, including within a single draw.
Each original mesh slot keeps its physical owner, pivot and damage routing.
"""
from block_geometry import Part, Vector, pi, sin, cos, np, bpy, struct, gzip, U, pigment, shade, math
import json
OUTPUT=U.parent/'Street'
source=U.parents[1]/'Source'/'World.json'
parts=json.loads(source.read_text(encoding='utf-8'))['bicycle']['parts']
origins={i:np.asarray(p['at'])*[1000,1000,-1000] for p in parts for i in p['meshes']}
names={i:p['key'] for p in parts for i in p['meshes']}
kit={}
TAU=2*pi
# The coordinate in uv.x is the paint channel. Negative gloss indicates metal.
STEEL=('adb8c2',0,-.76)
EDGE=('d5dadd',0,-.84)
NUT=('666c75',0,-.58)
IRON=('33363f',0,-.43)
SILVER=('969ea4',0,-.67)
BLACK=('21222a',0,.27)
TIRE=('24242a',0,.13)
DEEP=('13141b',0,.18)
IVORY=('fee9b1',0,.43)
LENS=('fed862',0,.91)
RED=('ee2841',0,.66)
REDLED=('af1825',0,.88)
AMBER=('ff981c',0,.78)
FRAME=('c42636',1,.77)
FORK=('c42636',2,.77)
BAR=('92bbd5',3,.75)
FENDER=('2da96c',4,.52)
BRACE=('cb2836',5,.76)
SHOULDER=('eaca4e',6,.19)
SEAT=('f3ce4a',7,.36)
SEATWALL=('24222b',8,.31)
BAND=('161821',9,.41)
RIM=('ffdc54',10,.64)
GUARD=('f9d349',11,.56)
BASKET=('ffcf32',12,.48)
POD=('4aa6df',13,.59)
BELL=('31c58e',14,.58)
GRIP=('292833',15,.18)
LEVER=('374789',16,.49)
HUB=('d73c34',17,.55)
HUBCAP=('fed350',18,.60)
TRIM=('ebe4cb',19,.64)
LAMP=('e92e28',20,.91)
PEDAL=('2b2a34',21,.24)
def tint(c,ratio):
    return shade(c[0],ratio),c[1],c[2]
class CyclePart(Part):
    def __init__(self,i,pivot=None):
        super().__init__(str(i)+' '+names.get(i,'kit'))
        self.o=Vector(origins[i] if pivot is None else pivot)
        assert i not in kit,i
        kit[i]=self
        self.ns=[]
    def face(self,pts,material,uv=None,normals=None):
        pts=[(Vector(p)-self.o)*.001 for p in pts]
        super().face(pts,material[0],[(float(material[1]),float(material[2]))]*len(pts))
        self.ns.extend([(0,0,0)]*len(pts) if normals is None else [(x,-z,y) for x,y,z in normals])
    def mesh(self):
        m=super().mesh()
        # Blend the crown and bend normals. Welds, pressed lips, fasteners
        # and mould-parting lines intentionally retain their creases.
        for p in m.polygons:p.use_smooth=True
        m.normals_split_custom_set_from_vertices(self.ns)
        return m
    def lathe(self,c,a,axis,sections,n=20,seal=True,span=TAU,offset=0):
        axis=Vector(axis).normalized()
        u=axis.orthogonal().normalized()
        v=axis.cross(u)
        a=Vector(a)
        points=[u*cos(offset+i*span/n)+v*sin(offset+i*span/n) for i in range(n+1)]
        for j,((d,r,*_), (e,t,*pick)) in enumerate(zip(sections,sections[1:])):
            assert r>=0 and t>=0 and (r!=t or d!=e)
            q=pick[0] if pick else c
            for i in range(n):
                x,y=points[i:i+2]
                p0=a+axis*d;p1=a+axis*e
                f=[p0+x*r,p0+y*r,p1+y*t,p1+x*t]
                if r==0:self.face([f[0],*f[2:]],q)
                elif t==0:self.face(f[:3],q)
                else:
                    nx=(x*(e-d)-axis*(t-r)).normalized()
                    ny=(y*(e-d)-axis*(t-r)).normalized()
                    self.face(f,q,normals=[nx,ny,ny,nx])
        if seal:
            for j in [0,-1]:
                d,r=sections[j][:2]
                if r>0:
                    for i in range(1,n-1):
                        f=[a+axis*d+points[k]*r for k in [0,i,i+1]]
                        self.face(f if j else f[::-1],sections[j][2] if len(sections[j])>2 else c)
    def tube(self,c,path,r,n=12,ends=True):
        pts=[Vector(p) for p in path]
        if isinstance(r,(int,float)):r=[r]*len(pts)
        assert len(r)==len(pts)
        rows=[];ns=[]
        for i,p in enumerate(pts):
            d=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
            u=d.orthogonal().normalized() if i==0 else (u-d*u.dot(d)).normalized()
            v=d.cross(u)
            spoke=[u*cos(TAU*j/n)+v*sin(TAU*j/n) for j in range(n)]
            rows.append([p+x*r[i] for x in spoke]);ns.append(spoke)
        for p,q,a,b in zip(rows,rows[1:],ns,ns[1:]):
            for i in range(n):
                self.face([p[i-1],p[i],q[i],q[i-1]],c,normals=[a[i-1],a[i],b[i],b[i-1]])
        if ends:
            for i in range(1,n-1):
                self.face([rows[0][0],rows[0][i+1],rows[0][i]],c)
                self.face([rows[-1][0],rows[-1][i],rows[-1][i+1]],c)
    def pin(self,p,w=6,ax=(1,0,0)):
        self.lathe(IRON,p,ax,[(0,w*1.3),(.9,w*1.4,STEEL),(2,w*1.4,NUT),(2,w*.9,SILVER)],12)
        self.lathe(NUT,p,ax,[(2,w),(w*.78,w,STEEL),(w,w*.83,EDGE)],6)
    def ball(self,c,p,r,n=10,k=6):
        self.lathe(c,p,(0,1,0),[(r*sin((i/k-.5)*pi),r*cos((i/k-.5)*pi) if 0<i<k else 0) for i in range(k+1)],n,False)
def arc(a,b,c,d,n=8):
    return [Vector(a)*(1-t)**3+Vector(b)*(3*t*(1-t)**2)+Vector(c)*(3*t*t*(1-t))+Vector(d)*t**3 for t in [i/n for i in range(n+1)]]
def oval(x,y,z,w,h,m=8):
    return [(x+w*cos(TAU*i/m),y+h*sin(TAU*i/m),z) for i in range(m)]

X=(1,0,0);Y=(0,1,0);Z=(0,0,1)
def wheel_lugs(f):
    for i in range(58):
        a=TAU*i/58
        for side in [-1,0,1]:
            angle=a+(.045 if side else 0)
            where=Vector((0,cos(angle),sin(angle)))
            across=Vector((0,-sin(angle),cos(angle)))
            width,r,h=(18,245,7) if not side else (11,239,8)
            c=TIRE if not side else SHOULDER
            cant=(i%2*2-1)*(.32 if not side else .18)
            mid=side*15.8
            # Offset inboard/outboard chevrons as on the two-tone knobby tyre.
            def tooth(x,z,k):
                return f.o+Vector((mid+x,0,0))+where*(r+k-x*side*.58)+across*(z+x*cant)
            loops=[]
            for k,j in [(-2,0),(h-1,1),(h,2)]:
                u=width*.5-j;v=7.4-j
                loops.append([tooth(-u,-v,k),tooth(-u,v,k),tooth(u,v,k),tooth(u,-v,k)])
            f.face(loops[-1],tint(c,1.16 if i%3 else 1.1))
            for bot,top in zip(loops,loops[1:]):
                for j in range(4):f.face([bot[j-1],bot[j],top[j],top[j-1]],c)
def wheels():
    for offset in [0,8]:
        tyre=CyclePart(5525+offset)
        profile=[(-14,204),(-20,211,DEEP),(-22,217),(-24,222),(-25,230,SHOULDER),(-22,239,SHOULDER),
                 (-15,244,SHOULDER),(-10,246,SHOULDER),(0,247),(10,246),(15,244,SHOULDER),(22,239,SHOULDER),
                 (25,230,SHOULDER),(24,222,SHOULDER),(22,217),(20,211),(14,204,DEEP),(-14,204,DEEP)]
        tyre.lathe(TIRE,tyre.o,X,profile,72,False)
        wheel_lugs(tyre)
        rim=CyclePart(5526+offset)
        rim.lathe(RIM,rim.o,X,[(-8,196),(-14,198),(-16,201),(-16,209,STEEL),(-15,211,EDGE),(15,211,DEEP),
               (16,209,EDGE),(16,201,STEEL),(14,198),(8,196),(-8,196)],64,False)
        hub=CyclePart(5527+offset)
        hub.lathe(STEEL,rim.o,X,[(-68,4),(-67,5),(-38,5),(-37,10,IRON),(-32,12),(-30,28),(-26,29),
            (-24,13),(24,13,SILVER),(26,29),(30,28),(32,12),(37,10),(38,5,IRON),(68,5)],16)
        for side in [-1,1]:
            hub.pin(rim.o+Vector((side*52,0,0)),7,(side,0,0))
        # Must match the bead centres in ValleyBicycle.UpdateBeads.
        for i in range(28):
            a=TAU*i/28
            s=-1 if i%2==0 else 1
            b=a+s*.15
            v=Vector((s*9,199*cos(a),-199*sin(a)))
            u=Vector((s*27,29*cos(b),-29*sin(b)))
            rim.rod(SILVER,rim.o+u,rim.o+v,1.13,n=5,cap=False)
            rim.rod(STEEL,rim.o+u.lerp(v,.955),rim.o+v,2.18,2.63,n=6,cap=False)
        a=TAU*.5/28
        rim.lathe(IRON,rim.o,(0,cos(a),-sin(a)),[(172,3.8),(178,4),(178,2.6,EDGE),
            (189,2.6,NUT),(191,4.3,STEEL),(196,4.1,NUT)],8)
        light=CyclePart(5528+offset)
        # A two-spoke cat-eye, independent of the coloured spoke beads.
        v=Vector((0,-1,0));o=light.o+Vector((0,-126,-13.8))
        light.lathe(IVORY,o,X,[(-5,20),(-4,21),(4,21,STEEL),(5,20)],14)
        for s in [-1,1]:
            for j in range(-3,4):
                u=(j+4)*1.55
                light.box(('fff7d7',0,.91),s*5.2,o.y+j*4,o.z,1.2,1.45,18+14*(1-abs(j)/3))
    for i,paint in enumerate(['f79699','ffe791','69cfca','b999dc','9bec83']):
        bead=CyclePart(5565+2*i)
        mat=(paint,0,.7)
        bead.lathe(tint(mat,.80),bead.o,X,[(-1.1,7.55),(0,8.36),(1.1,7.55)],8,False)
        bead.lathe(mat,bead.o,X,[(-6.1,2),(-6,5),(-4,7.1),(-.45,7.9),(.45,7.9),(4,7.1),(6,5),(6.1,2),(-6.1,2,IRON)],10,False)
def stabilizers():
    for s,idx in [(-1,5560),(1,5562)]:
        bracket=CyclePart(idx)
        points=[(56,250,435),(80,241,436),(113,199,442),(216,181,446),(249,157,451),(252,83,460)]
        # Pressed sheet steel with rolled edges, a centre channel and amber tag.
        for a,b in zip(points,points[1:]):
            w=Vector((0,0,1));d=(Vector(b)-Vector(a)).normalized()
            v=w.cross(d).normalized()
            def at(p,x,z):
                q=Vector(p)+v*x+w*z
                return (q.x*s,q.y,q.z)
            for i in [-1,1]:
                bracket.tube(IRON,[at(a,0,i*15),at(b,0,i*15)],3.8,6)
            for j,k in enumerate([[-15,-5,1],[-5,5,2],[5,15,1]]):
                lo,hi,h=k
                f=[at(p,h,z) for p,z in [(a,lo),(a,hi),(b,hi),(b,lo)]]
                bracket.face(f,IRON);bracket.face(f[::-1],IRON)
        bracket.pin((s*62,250,435),8,(s,0,0))
        bracket.rod(NUT,(s*240,83,460),(s*292,83,460),6)
        t=CyclePart(idx+1)
        t.lathe(TIRE,t.o,(s,0,0),[(-15,56),(-15,71),(-13,78),(-9,81),(10,81),(14,77),(16,70),(16,56),(14,54),(-15,56)],30,False)
        t.lathe(HUB,t.o,(s,0,0),[(-9,52),(13,62),(17,59),(19,52),(19,27),(18,23,IRON),(21,23,HUBCAP),
             (24,21,HUBCAP),(27,14,HUBCAP),(28,2,HUBCAP)],24)
        t.pin((s*301,83,460),6,(s,0,0))

def front():
    # Low step-through with a second welded strut at the bottom bracket.
    f=CyclePart(5514);trim=CyclePart(5515)
    f.tube(FRAME,[(0,565,-413),(0,746,-352)],28,22)
    f.tube(FRAME,arc((0,638,-385),(0,560,-240),(0,392,-68),(0,412,139),18),
        [29+3*sin(i*pi/18) for i in range(19)],18)
    f.tube(FRAME,[(0,288,105),(0,628,178)],19,16)
    f.tube(FRAME,[(0,288,105),(0,453,-119)],14)
    f.tube(FRAME,[(0,288,105),(0,412,134)],16)
    f.lathe(FRAME,(0,288,105),X,[(-48,29),(-43,30),(43,30),(48,29)],18)
    trim.lathe(NUT,(0,288,105),X,[(-53,17),(-52,25),(52,25),(53,17)],16)
    trim.tube(STEEL,[(0,614,175),(0,718,198)],14.6,14)
    trim.lathe(NUT,(0,613,174),(0,340,73),[(-3,20),(0,22),(10,22),(12,20),(13,14.7)],16)
    trim.box(FRAME,0,611,200,29,12,13)
    trim.pin((14,611,201),5);trim.pin((-14,611,201),5,(-1,0,0))
    for s in [-1,1]:
        f.tube(FRAME,arc((s*27,287,105),(s*55,283,157),(s*48,251,374),(s*49,250,435),6),[11,11,10,10,10,11,12],10)
        f.tube(FRAME,arc((s*12,520,153),(s*68,486,177),(s*53,308,377),(s*49,250,435),7),9,10)
        f.rod(FRAME,(s*45,250,435),(s*51,250,435),16,n=10)
        # Anodised collars on the steering tube, bands on the seatstays.
        trim.tube(TRIM,[(s*49,259,351),(s*49,258,365)],10.9,12)
    for p in [(0,741,-354),(0,564,-413)]:
        trim.lathe(IRON,p,(0,181,61),[(-5,28),(-1,30),(1,30,EDGE),(3,30),(6,28),(7,23)],16)
    steering=CyclePart(5520)
    steering.lathe(IRON,(0,741,-354),(0,181,61),[(0,23),(11,24,EDGE),(18,18,NUT),(25,18),
        (26,14,EDGE),(125,14),(149,17),(154,15,STEEL)],16)
    steering.tube(IRON,[(0,881,-306),(0,911,-339),(0,932,-329)],17,12)
    steering.rod(FORK,(-36,550,-418),(36,550,-418),21,n=12)
    steering.tube(FORK,[(0,536,-421),(0,577,-409)],19)
    for s in [-1,1]:
        steering.tube(FORK,arc((s*18,550,-418),(s*59,550,-422),(s*45,403,-419),(s*45,249,-465),12),
            [18-i*.55 for i in range(13)],12)
        steering.lathe(FORK,(s*44,250,-465),(s,0,0),[(-4,15),(5,15),(6,13)],12)
        steering.tube(BAR,arc((0,933,-329),(s*118,930,-333),(s*109,1017,-295),(s*197,1015,-278),12),12,16)
        steering.rod(BAR,(s*189,1015,-280),(s*288,1015,-278),11,n=14)
        # A clamp for the moving brake lever with a cotter nut, the red
        # trigger on the right and the bell on the left.
        steering.lathe(IRON,(s*186,1015,-280),(s,0,0),
            [(-9,13),(-7,15.7,NUT),(-1,15.7,IRON),(3,15.7,NUT),(6,15.7),(8,14)],16)
        steering.rod(LEVER,(s*184,1007,-285),(s*206,1002,-296),9,10)
        steering.pin((s*204,1009,-294),5,Y)
        grip=CyclePart(5521+(s==1))
        rings=[(-55,13),(-54,18),(-52,19),(-50,19),(-48,15.8),(-44,15.8),(-44,14)]
        for x in [-43,-39,-35,31,35,39,43]:rings += [(x,14),(x+1.3,15.5),(x+2.8,15.5),(x+3,14)]
        rings += [(47,16),(51,17),(55,15),(55,7),(54,5,DEEP),(52,2,DEEP)]
        grip.lathe(GRIP,grip.o,(s,0,0),rings,18)
        for j in range(13):
            a=j*TAU/13;u=Vector((0,cos(a),sin(a)))
            pt=grip.o+14*u
            grip.tube(tint(GRIP,1.2),[pt+Vector((s*d,0,0)) for d in (-29,-24,22,27)],[.55,1.55,1.55,.55],5)
        lever=CyclePart(5541+2*(s==1))
        path=arc((s*206,1002,-293),(s*218,975,-322),(s*245,978,-334),(s*291,957,-319),11)
        lever.tube(LEVER,path,[13,11,9,7,6,5,5,5,5,5,6,7],12)
        lever.ball(LEVER,path[-1],7)
        lever.rod(NUT,(s*205,1009,-295),(s*205,988,-295),5)
        cable=CyclePart(5542+2*(s==1))
        path=arc((s*194,998,-296),(s*145,1001,-461),(-s*36,983,-432),(-s*36,843,-412),19)
        # Seat the cables behind the basket back plate. At full steering
        # only the rear housing will continue into the stationary frame.
        if s<0:
            path+=arc(path[-1],(35,613,-402),(68,590,-444),(35,489,-455),20)[1:]
        else:
            path+=arc(path[-1],(-28,699,-382),(30,656,-378),(20,596,-372),12)[1:]
        cable.tube(BLACK,path,2.55,8)
        cable.rod(STEEL,path[0],path[1],4.3,3,n=8)
        cable.rod(SILVER,path[-1],path[-2],3.7,n=8)
    steering.lathe(NUT,(0,933,-329),X,[(-32,19),(-27,19),(-26,16,STEEL),(26,16),(27,19),(32,19)],14)
    for x in [-22,22]:steering.pin((x,925,-318),5,Z)

def sounders():
    cap=CyclePart(5551)
    bell=CyclePart(6604,cap.o)
    p=bell.o
    bell.lathe(BLACK,p,Y,[(-21,7),(-15,12),(-10,24),(-7,30),(-4,32),(-2,32),(-1,30)],24)
    bell.lathe(BELL,p,Y,[(-5,32),(-4,32.5),(-1,32.5),(-1,32),(.6,32.4),(1,30.8),(7,27),
             (8,25.5),(11,24.5),(14,21),(14.5,19.5)],32)
    for i in range(56):
        a=i*TAU/56;pt=p+Vector((32.18*cos(a),0,32.18*sin(a)))
        bell.rod(tint(BELL,1.2),pt-Vector((0,4,0)),pt,.45,n=4,cap=False)
    cap.lathe(BLACK,p,Y,[(10,19),(12,21),(14,22),(18,20.8),(19,20,DEEP),
        (19.6,19.5),(20,19.9),(23,17.1),(23.5,16.6,DEEP),(24,16.9),
        (26,13.4),(26.5,13,DEEP),(27,13.2),(28,8.9),(28.25,8.25,DEEP),(28.7,8.4),
        (29.1,4.7),(29.45,4.5,DEEP),(29.7,4.5),(29.8,1.25),(29,1.1,DEEP)],28)
    bell.lathe(BLACK,(177,1015,-282),X,[(-6,14),(6,14),(6,11),(-6,11),(-6,14)],18,False)
    bell.box(IRON,177,998,-282,11,12,15);bell.pin((182,997,-282),4)
    bell.rod(('c7a35c',0,-.56),(169,997,-282),(189,997,-282),2.6)
    # Blister lens, swept flanks and a pressed grille ahead of the stem.
    casing=CyclePart(5545)
    casing.lathe(IRON,(0,954,-337),Y,[(-22,16),(-15,30),(-5,31),(6,37),(10,45)],14)
    casing.lathe(POD,casing.o,Y,[(-28,38),(-22,52),(-16,60),(-9,64),(-6,64,tint(POD,.65)),
        (1,68),(9,66),(15,62),(18,58),(19,53),(16,51,tint(POD,.6))],32)
    for s in [-1,1]:
        end=arc((s*23,979,-383),(s*70,968,-392),(s*72,998,-346),(s*83,1002,-304),14)
        casing.tube(POD,end,[15,16,17,17,16,15,14,14,14,14,13,13,12,10,7],16)
        casing.ball(POD,end[-1],7)
        casing.rod(NUT,(s*31,975,-341),(s*31,944,-324),5)
        casing.rod(IRON,(s*31,944,-324),(s*31,933,-328),5)
        for j in range(4):
            x=s*(21+j*8)
            y=977+j*1.2
            z=-400+j*j*.46
            casing.tube(tint(POD,.39),[(x,y-2,z+1),(x,y,z-.4),(x,y+4,z+.8)],1.9,6)
    dome=CyclePart(5546);rim=CyclePart(5547)
    dome.lathe(LENS,dome.o,Y,[(-2,53),(0,55),(4,54),(8,50),(12,41),(15.1,30),(16.8,16),(17.35,0)],42,False)
    for h,radius in [(4,54),(7,51),(13,37),(15.5,28),(16.6,19),(17.2,10)]:
        rim.lathe(tint(LENS,1.15),rim.o,Y,[(h-.3,radius+1.4),(h+.85,radius),(h+.35,radius-1.2,tint(LENS,.86))],38,False)
    for j in range(18):
        a=j*TAU/18
        p=rim.o+Vector((44*cos(a),11.1,44*sin(a)))
        rim.lathe(IVORY,p,Y,[(-2,3.4),(0,4),(1.5,2.3)],9)
    button=CyclePart(5548)
    button.lathe(BLACK,button.o,Y,[(-38,7),(-26,10),(-14,11),(-8,14),(-4,14),(-2,12.5),(0,12.5),(.4,10,NUT)],18)
    trigger=CyclePart(5549)
    trigger.lathe(RED,trigger.o,Y,[(-2,9.7),(1.5,10.4),(4,10.2),(6,8),(7.4,4)],18)
    wire=CyclePart(5550)
    wire.tube(DEEP,arc((-218,1035,-301),(-197,1039,-379),(-141,940,-396),(-27,943,-339),18),1.64,7)
    wire.lathe(IRON,(-218,1016,-279),X,[(-4,17),(4,17),(4,15),(-4,15),(-4,17)],16,False)
    wire.tube(IRON,[(-218,1035,-303),(-218,1028,-289)],5.6)
def guards():
    for idx in [5529,5537]:
        p=CyclePart(idx)
        front=idx==5529
        t0,t1=(-.42,1.36) if front else (-1.32,.87)
        # Raised rib, rolled edges and a constant clearance over the knobs.
        rows=[]
        for i in range(28):
            a=t0+(t1-t0)*i/27
            out=Vector((0,cos(a),sin(a)))
            profile=[(-39,252),(-39,260),(-34,267),(-24,272),(-9,275),(-6,277),(6,277),
                     (9,275),(24,272),(34,267),(39,260),(39,252),(35,252),(34,259),
                     (29,265),(19,269),(0,271),(-19,269),(-29,265),(-34,259),(-35,252)]
            row=[p.o+Vector((x,0,0))+out*(r+(max(0,i-24)**2*.6 if not front else 0)) for x,r in profile]
            rows.append(row)
        for a,b in zip(rows,rows[1:]):
            for j in range(len(a)):
                p.face([a[j-1],b[j-1],b[j],a[j]],FENDER if 0<j<12 else tint(FENDER,.76))
        for a in [rows[0],rows[-1]]:
            for j in range(9):
                panel=[a[j],a[j+1],a[-2-j],a[-1-j]]
                p.face(panel if a is rows[-1] else panel[::-1],FENDER)
        p.pin(p.o+Vector((0,277,0)),4,Y)
        # Clamp arms and blocks pivot below the crown, not through the knobbies.
        brake=CyclePart(idx+1)
        center=brake.o
        brake.tube(NUT,[center+Vector((dx,dy,0)) for dx,dy in [(-34,0),(-38,23),(-24,53),(0,62),(24,53),(38,23),(34,0)]],5.4)
        brake.tube(STEEL,[center+Vector((0,63,0)),center+Vector((0,74,8))],4.5)
        brake.pin(center+Vector((0,62,-4)),6,(0,0,-1))
        for s in [-1,1]:
            cal=CyclePart(idx+2+(s==1))
            cal.tube(SILVER,[cal.o+Vector((s*d,y,z)) for d,y,z in [(-4,19,0),(-3,12,0),(4,3,0),(0,-12,0),(-6,-21,0)]],[4,5,6,4.5,4],8)
            cal.pin(cal.o+Vector((0,0,-7)),5,(0,0,-1))
            cal.box(BLACK,cal.o.x-s*10,cal.o.y-17,cal.o.z,9,10,33)
            cal.rod(IRON,cal.o+Vector((0,-17,0)),cal.o+Vector((-s*11,-17,0)),2.5)
def seating():
    # Long vinyl bench. One crown, raised piping, turned-down sidewall, dark
    # pan. A strap follows the actual contour, not a strip through the padding.
    seat=CyclePart(5516)
    spline=[(49,4,714,756),(53,27,707,763),(63,45,704,764),(84,52,703,765),(129,57,700,764),
            (190,63,698,762),(239,68,696,762),(290,73,695,764),(306,75,695,765),
            (344,78,695,768),(367,79,694,770),(407,80,694,774),(435,79,695,777),
            (447,76,697,777),(455,68,700,776),(460,54,702,775),(463,30,706,772),(464,4,707,765)]
    def ring(at,add=0):
        z,w,b,t=at
        q=[(0,t+add),(.58*w,t-1+add),(w-9+add,t-4+add),(w-4+add,t-7+add),(w-1+add,t-10+add),
            (w+add,t-16+add),(w+add,b+9-add),(w-3+add,b+4-add),(w-9+add,b-add),(0,b-add)]
        if w<=10:q=[(0,t),(.5*w,t),(.7*w,t-4),(w,t-8),(w,t-12),(w,t-14),(w,b+9),(.7*w,b+4),(.5*w,b),(0,b)]
        return [(x,y,z) for x,y in q]
    for s in [-1,1]:
        def rows(i,add=0):return [Vector((s*x,y,z)) for x,y,z in ring(spline[i],add)]
        def sheet(p,c,s=s):seat.face(p if s>0 else p[::-1],c)
        for i in range(len(spline)-1):
            a=rows(i);b=rows(i+1)
            for j in range(len(a)-1):
                sheet([a[j],b[j],b[j+1],a[j+1]],SEAT if j<=3 else SEATWALL if j<7 else DEEP)
        for end in [0,-1]:
            a=rows(end)
            for i in range(1,len(a)-1):sheet([a[0],a[i],a[i+1]],SEATWALL,-s if end else s)
        seat.tube(TRIM,[rows(i)[4] for i in range(len(spline))],1.55,6)
        seat.tube(tint(SEATWALL,.62),[rows(i)[7] for i in range(len(spline))],2.35,6)
        # Blue-black woven squares separated by an unprinted edge.
        for i in [8,9]:
            a=rows(i,2);b=rows(i+1,2)
            for j in range(8):
                sheet([a[j],b[j],b[j+1],a[j+1]],BAND)
                cells=max(1,round((a[j]-a[j+1]).length/10))
                for v in range(cells):
                    for u in range(2):
                        if (v+u+j)%2:continue
                        def tick(l,t):return rows(i,2.55)[j].lerp(rows(i,2.55)[j+1],t).lerp(
                           rows(i+1,2.55)[j].lerp(rows(i+1,2.55)[j+1],t),l)
                        p=u/2;q=v/cells
                        sheet([tick(p,q),tick(p+.5,q),tick(p+.5,q+1/cells),tick(p,q+1/cells)],TRIM)
        for zindex in [8,10]:
            seat.tube(IVORY,rows(zindex,2.2)[:8],1.05,5)
        for i in range(15):
            z=128+i*11
            w=57+(z-128)*.099
            seat.rod(TRIM,(s*(w+.5),716,z),(s*(w+.62),716,z+4),.65,n=4,cap=False)
        seat.tube(NUT,[(s*32,696,137),(s*17,678,199),(s*32,699,282)],4,8)
    seat.rod(IRON,(-39,686,193),(39,686,193),13)
    seat.pin((37,686,193),8)
    seat.rod(IRON,(-61,694,418),(61,694,418),8)
    brace=CyclePart(5518)
    strap=CyclePart(5517)
    for s in [-1,1]:
        # Through perforations and both faces of the height adjustment plate.
        for i in range(11):
            mid=270+i*39
            a=(mid-250)*.042+435
            panels=[]
            for xf in [s*74,s*81]:
                edge=[(xf,mid+r,a+q+r*.042) for r,q in [(19.5,0),(19.5,11),(0,11),(-19.5,11),(-19.5,0),(-19.5,-11),(0,-11),(19.5,-11)]]
                holes=[(xf,mid+4*cos(j*TAU/8),a+4*sin(j*TAU/8)) for j in range(8)]
                for j in range(8):
                    f=[edge[j-1],edge[j],holes[j],holes[j-1]]
                    brace.face(f if (xf*s==81)==(s>0) else f[::-1],BRACE)
                panels.append((edge,holes))
            for outside in [False,True]:
                alpha,beta=panels[0][not outside],panels[1][not outside]
                for j in range(8):
                    f=[alpha[j-1],beta[j-1],beta[j],alpha[j]]
                    brace.face(f if (s>0)!=outside else f[::-1],BRACE if outside else tint(BRACE,.54))
        brace.rod(BRACE,(s*71,251,435),(s*82,251,435),13)
        brace.pin((s*81,260,435),8,(s,0,0))
        # Bend the upper hoop back a little to clear the rider's shoulders.
        brace.tube(BRACE,arc((s*83,677,453),(s*83,823,454),(s*83,826,504),(s*83,888,506),12)+
            arc((s*83,888,506),(s*83,930,513),(s*47,958,515),(0,958,515),10)[1:],10.2,14)
        strap.tube(NUT,[(s*53,694,418),(s*69,699,442),(s*71,719,454)],6,8)
        strap.pin((s*92,716,455),7,(s,0,0))
    strap.box(IRON,0,728,465,151,26,8)
    strap.box(NUT,0,728,472,92,43,11)
    strap.box(DEEP,0,728,479,86,39,8)
    lens=CyclePart(5519)
    lens.box(LAMP,0,728,483,82,34,7)
    for j in range(19):
        lens.box(tint(LAMP,1.17),j*4-36,728,487,1.7,29,1.8)
    for s in [-1,1]:lens.pin((s*54,728,470),4,Z)

def drive():
    axle=CyclePart(5552)
    arms=CyclePart(5553)
    axle.lathe(STEEL,axle.o,X,[(-87,10),(-77,10),(-76,14),(-60,14),(-60,12),(60,12),(60,14),(77,14),(77,10),(87,10)],16)
    for s in [-1,1]:
        pt=axle.o+Vector((s*79,0,0));end=pt+Vector((s*3,-125*s,0))
        arms.tube(IRON,[pt,pt.lerp(end,.12),pt.lerp(end,.91),end],[14,13,8,10],10)
        arms.lathe(NUT,pt,(s,0,0),[(-7,14),(6,14),(7,13,STEEL),(8,10,IRON)],14)
        arms.pin(pt+Vector((8*s,0,0)),7,(s,0,0))
        arms.rod(STEEL,end-Vector((s*4,0,0)),end+Vector((s*16,0,0)),7.3)
        ped=CyclePart(5554+(s==1)*2)
        strip=CyclePart(5555+(s==1)*2)
        x,y,z=ped.o
        ped.lathe(IRON,ped.o,(s,0,0),[(-32,9),(-20,9),(-19,8),(25,8),(32,9)],10)
        for j in [-1,1]:
            ped.box(PEDAL,x+j*33,y,z,8,19,69)
            ped.box(PEDAL,x,y,z+j*35,61,19,11)
            strip.box(AMBER,x,y,z+j*41,47,9,2)
            for i in range(7):
                ped.box(tint(PEDAL,1.22),x-27+i*9,y+10.5,z+j*35,4,3,10)
            for i in range(4):
                ped.box(tint(PEDAL,1.12),x+j*33,y+10.5,z-22+i*14,7,4,6)
            ped.tube(PEDAL,[ped.o+Vector((0,0,9*j)),ped.o+Vector((0,0,31*j))],3.4,6)
        ped.pin((x+36*s,y,z),5,(s,0,0))
    cover=CyclePart(5558)
    # Stamped perimeter, separately formed crank and axle apertures.
    def point(cy,cz,r,a):return (cy+r*cos(a),cz+r*sin(a))
    outer=[point(288,105,90,pi+pi*j/22) for j in range(23)]
    outer+=[point(250,435,45,pi*j/16) for j in range(17)]
    inner=[point(288,105,26,-TAU*j/24) for j in range(24)]
    rear=[point(250,435,11,-TAU*j/14) for j in range(14)]
    from mathutils.geometry import tessellate_polygon
    curves=[[Vector((y,z,0)) for y,z in line] for line in (outer,inner,rear)]
    flat=[p for row in curves for p in row]
    for tri in tessellate_polygon(curves):
        f=[flat[v] if isinstance(v,int) else v for v in tri]
        if (f[1]-f[0]).cross(f[2]-f[0]).z>0:f=f[::-1]
        cover.face([(-66,y,z) for y,z,k in f],GUARD)
        cover.face([(-63,y,z) for y,z,k in f[::-1]],tint(GUARD,.72))
    for line in [outer,inner,rear]:
        for i in range(len(line)):
            y,z=line[i];a,b=line[i-1]
            cover.face([(-66,a,b),(-66,y,z),(-48,y,z),(-48,a,b)],GUARD)
        cover.tube(tint(GUARD,1.08),[(-65,y,z) for y,z in line+[line[0]]],2.5,6)
    cover.lathe(TRIM,(-66,288,105),(-1,0,0),[(0,35),(1.2,35),(1.25,30),(0,30),(0,35)],26,False)
    cover.tube(tint(GUARD,.8),[(-66,248,344),(-66,248,401),(-66,250,435)],[1.2,4,6],8)
    # Two-colour registration and paired zero badge, original graphics.
    for y,z,h,c in [(258,191,12,FRAME),(280,189,4,TRIM),(249,232,6,BAR)]:
        cover.face([(-66.5,y-h,z),(-66.5,y,z+129),(-66.5,y+h,z+24)],c)
    for z in [174,210]:
        pts=[(-66.72,280+27*cos(i*TAU/21),z+15*sin(i*TAU/21)+6*cos(i*TAU/21)) for i in range(22)]
        cover.tube(IRON,pts,4.3,6)
        cover.tube(TRIM,[(x-1,y+2,z+1) for x,y,z in pts],3.1,6)
    # Tensioned chain beneath the cover. Keep the straight sections lean.
    chain=CyclePart(5559)
    path=[(-48,288+59*cos(pi+i*pi/19),105+59*sin(pi+i*pi/19)) for i in range(20)]
    path+=[(-48,250+28*cos(i*pi/13),435+28*sin(i*pi/13)) for i in range(14)]
    chain.tube(IRON,path+path[:1],4.2,6)
    for p,q in zip(path,path[1:]+path[:1]):
        v=Vector(p);w=Vector(q)
        for k in range(max(1,round((w-v).length/14))):
            r=v.lerp(w,k/max(1,round((w-v).length/14)))
            chain.rod(NUT,r-Vector((3.7,0,0)),r+Vector((4.5,0,0)),2.5,n=5)
    chain.lathe(NUT,(-48,250,435),X,[(-2,23),(-1,29),(1,29),(2,23)],16)
    arms.lathe(IRON,(-48,288,105),X,[(-3,55),(-2,59),(2,59),(3,55),(3,46),(0,46),(-3,46),(-3,55)],24,False)
    for j in range(5):
        a=TAU*j/5
        arms.rod(IRON,(-48,288,105),(-48,288+49*cos(a),105+49*sin(a)),6,n=6)

def transfer_prints():
    # Adhesive film follows both faces of the low curved tube. Keep the brand
    # local to the game. Tiny pinwheels and a pair of race stripes on each fork.
    p=kit[5514]
    curve=arc((0,638,-385),(0,560,-240),(0,392,-68),(0,412,139),180)
    for s in [-1,1]:
        def wrap(u,h):
            t=.12+(u if s<0 else 1-u)*.434
            k=min(179,max(1,int(t*180)))
            m=curve[k].lerp(curve[k+1],t*180-k)
            tip=(curve[k+1]-curve[k-1]).normalized()
            side=Vector((0,tip.z,-tip.y))
            radius=29+3*sin(t*pi)+.65
            return m+side*h+Vector((s*math.sqrt(radius**2-h**2),0,0))
        def mark(x0,y0,x1,y1,c):
            q=[wrap(x,y) for x,y in [(x0,y0),(x0,y1),(x1,y1),(x1,y0)]]
            if (q[1]-q[0]).cross(q[2]-q[0]).x*s<0:q.reverse()
            p.face(q,c)
        for k in range(48):
            mark(k/48,-16,(k+1)/48,-14,IVORY)
            mark(k/48,13,(k+1)/48,15,TRIM)
        glyphs={'Z':('111','001','010','100','111'),'U':('101','101','101','101','111'),
                'L':('100','100','100','100','111'),'Y':('101','101','010','010','010'),
                '0':('111','101','101','101','111'),'*':('010','101','010','101','010')}
        for index,letter in enumerate('*ZULY00*'):
            for row,bits in enumerate(glyphs[letter]):
                for col,bit in enumerate(bits):
                    if bit=='0':continue
                    off=.058+index*.115+.024*col
                    mark(off,.6+4.22*(1.5-row),off+.024,4.82+4.22*(1.5-row),
                         IVORY if letter!='*' else LENS)
        fork=kit[5520]
        blade=arc((s*18,550,-418),(s*59,550,-422),(s*45,403,-419),(s*45,249,-465),12)
        for k,col in [(5,TRIM),(6,FRAME)]:
            x,y,z=blade[k]
            fork.tube(col,[blade[k].lerp(blade[k+1],.28),blade[k].lerp(blade[k+1],.66)],
                      [18-k*.55+.26,18-(k+1)*.55+.62],12)
    # Continue rear brake housing from the turning front end to the frame clips.
    rear=CyclePart(5581)
    path=arc((20,596,-372),(37,555,-213),(42,369,-78),(38,406,135),22)
    path+=arc(path[-1],(40,402,326),(66,512,459),(34,489,452),21)[1:]
    rear.tube(BLACK,path,2.55,7)
    for n in [5,16,23]:
        rear.tube(NUT,[path[n],path[n].lerp(path[n+1],.37)],3.3,7)

def baskets():
    from mathutils.geometry import tessellate_polygon
    # One-piece flared PP shell with a return on the lip and drain openings.
    for model in range(3):
        p=CyclePart(6600+model,(0,0,0))
        h=98 if model!=2 else 89
        def ring(v,inset=0):
            w=130+v*28-inset
            d=84+v*(h-84)-inset
            result=[]
            for sx,sz,a in [(-1,-1,pi),(1,-1,3*pi/2),(1,1,0),(-1,1,pi/2)]:
                for j in range(6):
                    u=a+pi*j/10
                    radius=20-inset
                    z=-163+sz*(d-radius)+radius*sin(u)
                    y=-99+186*v-11*v*(sz==-1)
                    result.append(Vector((sx*(w-radius)+radius*cos(u),y,z)))
            return result
        def slot(u,v,w,d,angle,n=18):
            a=angle*pi/180
            return [(u+w*cos(i*TAU/n)*cos(a)-d*sin(i*TAU/n)*sin(a),
                     v+w*cos(i*TAU/n)*sin(a)+d*sin(i*TAU/n)*cos(a)) for i in range(n)]
        outer=ring(0),ring(1);inner=ring(0,4),ring(1,4)
        for i in range(24):
            j=(i+1)%24
            def point(u,v,inside=0):
                a,b=[outer,inner][inside]
                return a[i].lerp(a[j],u).lerp(b[i].lerp(b[j],u),v)
            holes=[]
            side=i in [11,23];front=i==5
            if side or front:
                if model==0:
                    for sign in [-1,1]:
                        holes.append(slot(.5+sign*.27,.64,.133,.043,sign*24))
                        for hh in [.19,.27]:holes.append(slot(.5+sign*.245,hh,.122,.013,sign*2,12))
                elif model==1:
                    if side:
                        holes=[slot(t,.64,.059,.047,0,14) for t in [.18,.33,.67,.82]]
                        holes+= [slot(.5+.13*k,.25,.022,.115,5*k,12) for k in [-1,0,1]]
                    else:
                        for sign in [-1,1]:
                            holes.append(slot(.5+.235*sign,.655,.185,.046,sign*16))
                            holes.append(slot(.5+.235*sign,.35,.165,.034,sign*8))
                else:
                    for column in ([.5] if side else [.21,.79]):
                        for k in range(10):
                            low=.19+k*.059
                            holes.append(slot(column,low,.36 if side else .14,.017,0,12))
            if model==2 and i==17:
                for column in [.245,.755]:
                    for k in range(5):holes.append(slot(column,.55+k*.06,.091,.013,0,10))
            edges=[[(0,0),(1,0),(1,1),(0,1)]]+[line[::-1] for line in holes]
            polygons=[[Vector((x,y,0)) for x,y in line] for line in edges]
            flat=[q for line in polygons for q in line]
            for face in tessellate_polygon(polygons):
                tri=[flat[k] if isinstance(k,int) else k for k in face]
                signed=(tri[1]-tri[0]).cross(tri[2]-tri[0]).z
                if abs(signed)<1e-8:continue
                if signed>0:tri=tri[::-1]
                p.face([point(x,y) for x,y,z in tri],BASKET)
                p.face([point(x,y,1) for x,y,z in tri[::-1]],tint(BASKET,.80))
            for hole in holes:
                for k in range(len(hole)):
                    r,t=hole[k-1],hole[k]
                    p.face([point(*r),point(*t),point(*t,1),point(*r,1)],tint(BASKET,.78))
            p.face([outer[1][i],inner[1][i],inner[1][j],outer[1][j]],BASKET)
        for k in range(1,23):
            p.face([outer[0][0],outer[0][k],outer[0][k+1]],tint(BASKET,.65))
            p.face([inner[0][0],inner[0][k+1],inner[0][k]],tint(BASKET,.82))
        for v,r in [(1,4.6),(.966,1.6),(.024,2.8)]:
            q=ring(v)
            p.tube(tint(BASKET,1.06),q+q[:1],r,9,False)
        for x in range(-100,112,25):
            p.tube(tint(BASKET,.92),[(x,-98,-227),(x,-98,-101)],1.9,6)
        # Narrow ribs fold up from the bottom and terminate under the skirt.
        for s in [-1,1]:
            for k in [0,1,2]:
                p.tube(tint(BASKET,1.08),[(s*(107+k*6),-96,-247),(s*(124+k*6),13,-255)],2.3,6)
    # Zinc washer plate on inside and two stays to the fork crown.
    bracket=CyclePart(6603,(0,0,0))
    bracket.box(SILVER,0,32,-82,86,22,6)
    bracket.box(NUT,0,32,-62,86,23,5)
    bracket.box(NUT,0,-104,-186,143,6,47)
    for s in [-1,1]:
        bracket.pin((s*28,32,-85),6,(0,0,-1))
        bracket.rod(IRON,(s*28,32,-83),(s*28,32,-52),3)
        bracket.rod(NUT,(s*28,32,-55),(s*10,22,25),4.5)
        bracket.tube(IRON,[(s*59,-104,-196),(s*55,-111,-144),(s*44,-195,-99),(s*24,-222,-65)],3.25,8)
        bracket.pin((s*59,-98,-196),5,Y)
def save():
    import io
    count=0
    with open(OUTPUT/'Cycle.valleymesh','wb') as f, gzip.GzipFile(mode='wb',fileobj=f,mtime=0,compresslevel=7) as g:
        g.write(struct.pack('<4si',b'VCM1',len(kit)))
        for idx,obj in sorted(kit.items()):
            buf=io.BytesIO()
            count+=obj.write(buf,idx)
            packed=buf.getbuffer()
            # Blender's Vertex.normal does not include per-loop split normals.
            # All corners are separate here, so keep our explicit profile normals.
            arr=np.ndarray((len(obj.p),3),dtype='<i2',buffer=packed,offset=32,strides=(29,2))
            ns=np.asarray(obj.ns,dtype=np.float32)[:,[0,2,1]]
            fix=(ns**2).sum(axis=1)>.98
            arr[fix]=np.rint(ns[fix]*32760)
            bad=np.flatnonzero((arr==0).all(axis=1))
            if len(bad)>0:print('NORMAL',obj.name,len(bad))
            assert len(obj.p)<2000000 and np.isfinite(obj.p).all()
            g.write(packed)
        print('PLAY CYCLE',len(kit),'meshes',count,'triangles')
if __name__=='__main__':
    front();transfer_prints();seating();drive();wheels();guards();stabilizers();baskets();sounders();save()
