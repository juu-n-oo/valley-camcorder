"""Mapped lanes, kerbs, drains, crossings and planting beds.
Each generated edge follows the actual collision tessellation, including
changes of grade. Vehicle openings and ramps take priority over paint.
"""
from block_shell import *
from block_rim import approach
from functools import lru_cache

OFF_WHITE='dfddd0'
AMBER='e9b950'
# Stalls are paired wherever walk space permits. A single definition
# determines aisle side, wheel stops, planting exclusion and parked cars.
PARK_SIDES=[
    (-174,1,42,186),(-174,-1,12,180),
    (-126,-1,4,197),(-126,1,6,195),(-82,-1,16,196),
    (-64,1,47,257),(-26,-1,40,92),
    (-6,-1,2,96),(-6,-1,132,267),(4,1,4,92),(4,1,180,268),(-82,-1,210,263),
    (47,-1,86,260),(66,-1,90,259),
    (108,-1,1,267),(108,1,2,226),(165,-1,2,258),(165,1,2,263)]
PARK_ROW=[(x+s*7,a,b) for x,s,a,b in PARK_SIDES]
# Short parallel parking lay-bys along the shops across the boulevard.
# The full 16 m carriageway remains clear between -22 and -6.
BAYS=[(-206,-182),(-148,-136),(-118,-94),(-54,-24),(8,38),
      (76,100),(118,154),(190,202)]
# South short edge (Waryong). Kerbside bays are cut into the
# apartment-side walk, not superposed on either traffic lane.
CURBS=[(18,42),(46,70),(118,142),(146,158),(210,228),(236,254)]
PARK_BACK={x+s*7:s for x,s,_,_ in PARK_SIDES}
YARDS=[(51,62,56,82),(114,129,233,260),(-170,-161,79,91),(-118,-94,233,260)]
# Beds flank paired parking bays, building setbacks and the acoustic path.
BEDS=[(-228,-225,-4,268),(-213,213,281,300),(-211,-203,-2,269),
      (-189,-184,-2,71),(-189,-184,119,196),(-206,-184,210,268),
      (-170,-123,265,270),(-122,-113,212,260),(-160,-152,0,51),
      (-162,-158,133,193),(-138,-135,5,111),(-116,-110,3,192),
      (-94,-90,5,191),(-77,-68,0,268),(-175,-127,206,209),
      (-56,-49,37,185),(-56,-49,205,267),(-33,-30,116,267),
      (-30,-16,197,266),(-36,-20,-1,21),(-20,-15,36,89),
      (13,19,35,103),(14,19,201,269),(35,40,46,255),(51,61,83,269),
      (87,98,-1,270),(118,128,0,228),(144,155,-2,270),(175,185,0,270),
      (201,209,-2,266),(113,130,231,263),(-166,-131,225,246)]
# Split the median at crossings, garages and the garden link. Keep a
# straight paved strip beside the library as seen from the bus stop.
MEDIANS=[(4,22),(38,64),(70,99),(120,139),(172,186),(200,220),(228,251),(256,268)]
SHOULDERS=[(-209,-183),(-166,-134),(-118,-90),(-74,-70),(-42,-15),(2,38),
           (56,58),(73,100),(115,156),(174,205)]
POCKETS=[(-2,0,s,n) for s,n in MEDIANS]+[(a,b,-4,0) for a,b in SHOULDERS]
# Door apron, wheel stops and parked bodies must all agree on where
# a full 5.04 x 2.48 m stall fits. Test both edges at side streets.
def stall_fits(x,z):
    if protected(x,z,2.33):return False
    if any(a-2.53<x<b+2.53 and c-1.24<z<d+1.24 for a,b,c,d in ROADS+DOOR_WALKS+YARDS):return False
    if any(a-4.5<x<b+4.5 and c-4.5<z<d+4.5 for a,b,c,d in OPENINGS):return False
    if any(inside(x,z,rect(h,2.7)) for h in HOUSES):return False
    return not any(a-3<x<b+3 and abs(z-t)<5 for a,t,b,_ in GAME_LINKS)

# Street-level views show groups of cars separated by small shade trees.
# Register each pit on a 2 m terrain cell in the middle of one 2.48 m
# parking space. This leaves the full marked width beside it at both ends.
def make_pits():
    pockets=set()
    for row,(x,s,n) in enumerate(PARK_ROW):
        if not x%2:continue
        limit=int((n-s)/2.48)
        for j in range(3+(row*7)%9,limit-2,12):
            for offset in (0,1,-1,2,-2):
                z=s+(j+offset)*2.48
                odd=math.floor(z*.5)*2+1
                if abs(odd-z)>.242 or not stall_fits(x,z):continue
                if any(abs(x-l)<2.72 and abs(z-r)<3.7 for t,l,r,*_ in STOPS):continue
                if any(inside(x,z,rect(h,4.16)) for h in HOUSES):continue
                if any(abs(x-q)<5 and abs(z-v)<9 for q,v in pockets):continue
                pockets.add((x,odd));break
    return frozenset(pockets)
PARK_PITS=make_pits()
def stall_open(x,z):
    return (x,math.floor(z*.5)*2+1) not in PARK_PITS and stall_fits(x,z)
@lru_cache(None)
def tile(x,z):
    if opening(x,z):return 0
    if road(x,z) or approach(x,z):return 91
    if -74<x<-68 and 162<z<178:return 97
    if 10<x<18 and 114<z<118:return 91
    if 8<x<12 and 98<z<104:return 96
    if 208<x<210 and any(a<z<b for a,b in CURBS):return 91
    if -24<z<-22 and any(a<x<b for a,b in BAYS):return 91
    # The Songgang market shelter has two separate benches. Leave a
    # paved landing connecting them to the sidewalk behind the kerb.
    if -212<x<-208 and 244<z<256:return 97
    if 298<=z<304 or -212<=x<-208 and 106<=z<184 or -170<x<-130 and 264<z<268:return 92
    if (x,z) in PARK_PITS:return 96
    if not protected(x,z,.7) and any(abs(x-a)<2.72 and l-1<z<u+1 for a,l,u in PARK_ROW):return 91
    if -170<x<-130 and 209<z<265:return 92
    if 114<=x<130 and 234<=z<260:return 97
    if any(inside(x,z,a) for a in YARDS):return 98
    if -44<x<-36 and 0<z<16:return 96
    if -60<x<-44 and z<18:return 97
    if any(inside(x,z,a) for a in POCKETS):return 96
    if any(inside(x,z,a) for a in BEDS):return 96
    return 97 if x<-53 or z<1 else 92
def game_y(x,z):
    a=math.floor(x/2)*2;b=math.floor(z/2)*2
    u=(x-a)/2;v=(z-b)/2
    return (grade_at(a,b)*(1-u)+grade_at(a+2,b)*u)*(1-v)+(grade_at(a,b+2)*(1-u)+grade_at(a+2,b+2)*u)*v
def courtyard(x,z,k):
    if k==98:
        if x<-30:return 'c7ab80'
        if x<36 and x>30 and z<70:return 'c5a680'
        return ['995954','667364','6c8176','b17868'][int(((x-2)//6+(z+2)//6)%4)]
    if k==96:return 'c9d59f'
    return 'eee9e3' if k==97 else 'e1dfdd' if k==92 else 'd8d8d7'
@lru_cache(None)
def corner(x,z):
    # Exposed convex pavement at a T or cross junction. Carve a real
    # quarter-circle out of the 2m cell, using the same edge for both
    # surface materials, 8 fitted granite units and the road paint.
    if tile(x,z) not in (92,96,97):return
    if not (-226<=x<=220 and -29<=z<=279):return
    if any(inside(x,z,rect(h,1.48)) for h in HOUSES):return
    if any(inside(x,z,(a-4,b+4,c-4,d+4)) for a,b,c,d in OPENINGS):return
    if any(abs(x-a)<3.4 and l-1<z<u+1 for a,l,u in PARK_ROW):return
    for s in (-1,1):
        for t in (-1,1):
            if (tile(x-s*2,z)==tile(x,z-t*2)==tile(x-s*2,z-t*2)==91
                and road(x-s*2,z) and road(x,z-t*2)
                and tile(x+s*2,z)!=91 and tile(x,z+t*2)!=91):
                return x+s,z+t,s,t
def arc(plan,i,offset=0,lift=0):
    u,v,s,t=plan
    a=i*pi/16
    x=u-s*(2-offset)*cos(a)
    z=v-t*(2-offset)*sin(a)
    return (x,game_y(x,z)+lift,z)
def island(x,z,plan,pavement,pitch,tone):
    def wedge(p,c,start,b,a):
        seq=[start,b,a]
        if (Vector(b)-Vector(start)).cross(Vector(a)-Vector(start)).y<0:seq.reverse()
        p.face(seq,c)
    u,v,s,t=plan
    for i in range(8):
        a=arc(plan,i);b=arc(plan,i+1)
        wedge(pavement,tone,(u,game_y(u,v),v),a,b)
        wedge(pitch,shade('d8d8d7',.998),(x-s,game_y(x-s,z-t),z-t),a,b)
KERB=[(-.39,.012),(-.21,.028),(-.19,.103),(-.15,.132),(.012,.132),(.087,.069),(.10,-.023)]
def curved_kerb(p,plan):
    u,v,s,t=plan
    def band(a,b,outer,inner,c):
        seq=[arc(plan,a,*outer),arc(plan,b,*outer),arc(plan,b,*inner),arc(plan,a,*inner)]
        if s*t>0:seq.reverse()
        p.face(seq,(0,c))
    for j in range(8):
        for k in range(6):
            tone=shade('b5b2aa',[.66,.72,1.025,1,.847,.682][k]*(.91+.09*cos(j*5.7+u)))
            band(j+.008,j+.992,KERB[k],KERB[k+1],tone)
        if v>-5:band(j,j+1,(-.548,.023),(-.454,.023),'deddd3')

def hardscape():
    chooser=random.Random(915)
    for xa in range(-250,250,50):
        for za in range(-52,348,50):
            assets={}
            for x in range(xa,xa+50,2):
                for z in range(za,za+50,2):
                    mode=tile(x+1,z+1)
                    if not mode:continue
                    def finish(mode):
                        if mode not in assets:
                            name=f'bed{mode}_{xa}_{za}'
                            assets[mode]=part(name)
                            place(name,style=mode if mode!=98 else 93,
                                  bank={91:'asphalt',96:'terrain',98:'outdoorPath'}.get(mode,'outdoorPath'),kind='Grade')
                        return assets[mode]
                    base=courtyard(x+1,z+1,mode)
                    tone=shade(base,chooser.uniform(.987,1.013))
                    turn=corner(x+1,z+1)
                    if turn:island(x+1,z+1,turn,finish(mode),finish(91),tone)
                    else:finish(mode).surface(tone,x,z,x+2,z+2)
def kerbstone(p,x,z,s,t,shade0):
    # Standard 150 mm kerb with a splayed shoulder. The jump taper gives
    # a level access at curb cuts. No near-vertical collider under the wheel.
    cross=KERB
    y=game_y(x,z)
    for i in (-.5,.5):
        points=[]
        for u in (i-.494,i+.494):
            row=[]
            for off,h in cross:
                X=x+t*u+s*off;Z=z-s*u+t*off
                row.append((X,game_y(X,Z)+h,Z))
            points.append(row)
        a,b=points
        for j in range(len(a)-1):
            c=(0,shade(shade0,[.66,.72,1.025,1,.847,.682][j]))
            p.face([a[j],a[j+1],b[j+1],b[j]],c)
        for v in [a,b]:
            seq=[v[1],v[2],v[3],v[4],v[5],v[6]]
            if v is b:seq=seq[::-1]
            for j in range(1,len(seq)-1):p.face([seq[0],seq[j],seq[j+1]],(0,'776f64'))
def rose_border(p):
    # Small almond-shaped soil island next to the garage airwell. Subdivide
    # both the granite rim and the dirt to follow the road profile.
    center=(10.074,100.87)
    def spot(t,rise,lift):
        c=cos(t*pi/16);s=sin(t*pi/16)
        x=center[0]+rise*(1.60*c*(1+.12*s)+.09*s)
        z=center[1]+rise*3.01*s
        return x,game_y(x,z)+lift,z
    rim=((1.042,-.029),(1.012,.083),(.978,.124),(.914,.127),(.887,.106),(.861,.041))
    for i in range(32):
        # Small joints and a darker, wet gutter at the foot of each stone.
        a=i+.014;b=i+.986
        for j,(first,last) in enumerate(zip(rim,rim[1:])):
            c=shade('b8aea1',(.723,1.034,1,.841,.627)[j]*(.942+.072*sin(21*i)))
            p.face([spot(a,*first),spot(a,*last),spot(b,*last),spot(b,*first)],(0,c))
        for t,f in ((a,False),(b,True)):
            seq=[spot(t,*q) for q in rim]
            for n in range(1,len(seq)-1):
                tri=[seq[0],seq[n],seq[n+1]]
                p.face(tri[::-1] if f else tri,(0,'69645b'))
        p.face([spot(i,0,.05),spot(i+1,.45,.042),spot(i,.45,.042)],(0,'625644'))
        p.face([spot(i,.45,.042),spot(i+1,.45,.042),spot(i+1,.896,.059),spot(i,.896,.059)],
               (0,shade('6e5c43',.962+.065*cos(i*1.84))))

def fire_lanes(section):
    """Vertical ochre stencil between a hump and the recycling bays.
    The survey at 08:01 crosses it upside down. At 13:09 the text is
    upright on the descent. Use the same road surface as the wheels.
    """
    from block_lettering import sign_ko
    for x,z,wear in ((108,131.33,.29),(-64,164.64,.134)):
        rng=random.Random(int(x*19))
        p=section(x,z,'Paint',195)
        def point(u,v,h=.024):
            px,pz=x+u,z+v
            assert road(px,pz) and not opening(px,pz)
            return px,game_y(px,pz)+h,pz
        def dash(u,v,du,dv):
            distance=math.hypot(du,dv)
            a,b=du/distance,dv/distance
            def vertex(run,sign):
                half=.071-rng.random()*.023
                return point(u+run*a+sign*half*b,v+run*b-sign*half*a)
            k=0
            while k<distance-.0001:
                end=min(k+rng.uniform(.24,.61),distance)
                paint=shade('ebb348',rng.uniform(1-wear,1.03))
                p.face([vertex(k,-1),vertex(end,-1),vertex(end,1),vertex(k,1)],(0,paint))
                k=end+(rng.uniform(.007,.048) if rng.random()<wear else 0)
        for side in (-1,1):
            dash(1.7*side,-5.869,0,11.738)
            dash(-1.76,5.94*side,3.52,0)
        class Stencil:
            def face(self,quad,c):
                # Looking towards -Z puts screen right towards -X.
                # Reverse both axes of the vertical shop-lettering stamp.
                ink=shade('e9ae42',rng.uniform(1-wear*.84,1.035))
                h=rng.uniform(.022,.026)
                p.face([point(u,v0-1.64*v,h) for u,v,_ in quad],(0,ink))
        for j,c in enumerate('소방차전용'):
            v0=(j-2)*2.295
            sign_ko(Stencil(),c,None,0,0,0,1.124)

def street():
    hardscape()
    cache={}
    r=random.Random(7843)
    def section(x,z,name='Street',limit=128):
        key=f'{name}_{math.floor(x/60)}_{math.floor(z/60)}'
        if key not in cache:
            cache[key]=Painted(key)
            place(key,style=95,limit=limit,kind=name)
        return cache[key]
    def clear(x,z,pad=.23):
        return not any(inside(x,z,(a-pad,b+pad,c-pad,d+pad)) for a,b,c,d in OPENINGS)
    def stripe(x,z,w,d,c=OFF_WHITE,h=.021):
        a=x-w*.5;b=z-d*.5
        nx=math.ceil(w/1.4);nz=math.ceil(d/1.4)
        for i in range(nx):
            for j in range(nz):
                sx=a+w*i/nx;sz=b+d*j/nz
                if not clear(sx+w/nx*.5,sz+d/nz*.5):continue
                section(x,z,'Paint',195).surface((0,c),sx,sz,sx+w/nx,sz+d/nz,game_y,h)
    for x in range(DOMAIN[0]+1,DOMAIN[1],2):
        for z in range(-31,301,2):
            if tile(x,z)!=91:
                turn=corner(x,z)
                if turn:curved_kerb(section(x,z),turn)
                continue
            for s,t in [(-1,0),(1,0),(0,1),(0,-1)]:
                m=tile(x+s*2,z+t*2)
                if m in (0,91) or not clear(x,z,1.9):continue
                if corner(x+s*2,z+t*2):continue
                xx=x+s;zz=z+t
                if any(inside(xx,zz,rect(h,.47)) for h in HOUSES):continue
                if any(abs(xx-a)<4 and l-1<zz<u+1 for a,l,u in PARK_ROW):continue
                # Every junction and gateway has a break in the kerbstone.
                if tile(x+t*2,z-s*2)!=91 or tile(x-t*2,z+s*2)!=91:continue
                if tile(x+t*2+s*2,z-s*2+t*2)==91 or tile(x-t*2+s*2,z+s*2+t*2)==91:continue
                # Leave dropped kerbs on actual public approaches. Close the
                # artificial holes previously cut every few metres.
                if any(abs(xx-h[0])<12 and abs(zz-h[1])<1.71 for h in HOUSES):continue
                kerbstone(section(x,z),xx,zz,s,t,shade('b5b2aa',r.uniform(.85,1.02)))
                if zz>-5 and abs(xx)<210:
                    stripe(xx-s*.501,zz-t*.501,1.997 if t else .094,1.997 if s else .094,OFF_WHITE,.023)
                if r.random()<.092:
                    u=xx-s*.686;v=zz-t*.686
                    p=section(x,z,'Drain',87)
                    p.frame((u,game_y(u,v),v),90 if t else 0)
                    p.box((6,'524e48'),0,.017,0,.438,.034,.768)
                    for k in range(12):p.box((6,'252422'),0,.036,k*.057-.314,.369,.009,.034,1)
                    for k in [-1,1]:p.box(RAIL,k*.071,.04,0,.016,.008,.699,1)
                    p.frame()
    rose_border(section(10,101))
    print('ROUND KERBS',sum(bool(corner(x,z)) for x in range(-227,222,2) for z in range(-31,301,2)))
    # Zebra crossings aligned with both gates and school routes. No current EV symbols.
    for x,z,w,turn in [(-126,28,8,True),(-64,234,8,True),(-64,8,8,True),(-82,36,8,True),(-174,115,8,True),
                      (-142,120,8,False),(108,38,8,True),(34,31,7,False),(47,92,7,True),
                      (66,198,7,True),(165,84,8,True),(51,-14,12,False),(-160,-14,12,False),(201,-14,14,False),
                      (-74.52,-14,14,False),(-53.66,-14,14,False),(-64,-27,12,True),
                      (115.67,-14,14,False),(-218,-27,12,True),(-207.24,-14,14,False),
                      (216,1,12,True),(216,88,12,True),(216,176,12,True),
                      (-218,2,12,True),(-218,70,12,True),(-218,194,12,True),(-218,265,12,True)]:
        for j in range(w):
            f=j-(w-1)*.5
            stripe(x+(f if turn else 0),z+(0 if turn else f),.5 if turn else 3.1,3.1 if turn else .5)
        for sign in (-1,1):
            stripe(x+(0 if turn else sign*3),z+(sign*3 if turn else 0),w if turn else .214,.214 if turn else w)
    fire_lanes(section)
    # Raised gentle bumps with chipped alternating pigment.
    for x,z,turn in [(108,122.94,True),(-64,173.03,True),(108,196,True),(165,72,True),(112,186,False),(66,212,True),(-64,136,True),
                     (-82,64,True),(-126,156,True),(-158,120,False),(-174,51,True),(-26,31,False)]:
        p=section(x,z)
        for i in range(6):
            for j in range(12):
                pts=[]
                for a,c in ((i,j),(i,j+1),(i+1,j+1),(i+1,j)):
                    wide=a-3;along=c*.242-1.452
                    X=x+(wide if turn else -along);Z=z+(along if turn else wide)
                    y=game_y(X,Z)+.027+.085*math.sin(c*pi/12)**2
                    pts.append((X,y,Z))
                p.face(pts,(0,'e6b235' if i%2==1 else 'e2ddc7'))
        # Same curve car, bicycle and foot traffic see.
        for j in range(6):
            along=(j-2.5)*.484
            X=x+(0 if turn else -along);Z=z+(along if turn else 0)
            solid((X,game_y(X,Z)+.085*cos(along*pi/2.904)**2-.017,Z),
                  (6,.082,.5),'asphalt',0 if turn else 90,kind='Bump')
    for x,z1,z2 in PARK_ROW:
        for j in range(int((z2-z1)/2.48)):
            z=z1+j*2.48
            if not stall_open(x,z):continue
            if not j or not stall_open(x,z-2.48):stripe(x,z-1.24,5.043,.079)
            stripe(x,z+1.24,5.043,.079)
            end=x+2.47*PARK_BACK[x]
            stripe(end,z,.086,2.421)
            if j%5:
                xx=x+(end-x)*.726
                yy=game_y(xx,z)
                p=section(x,z,'Stop',99)
                for s in (-1,1):
                    p.box(BLACK,xx,yy+.044,z+s*.61,.148,.129,.544)
                    for t in (-1,1):
                        p.box((0,'ebc146'),xx,yy+.05,z+s*.61+t*.153,.157,.123,.089)
    for x,z in sorted(PARK_PITS):
        p=section(x,z,'Pit',113)
        for s,t in [(-1,0),(1,0),(0,1),(0,-1)]:
            kerbstone(p,x-s,z-t,s,t,'978e81')
    from block_avenue import boulevard
    boulevard(stripe,section)
    from block_perimeter import lanes
    lanes(stripe,section)
    for x,z in [(-64,38),(-177,73),(-126,38),(-82,93),(-108,120),(-126,158),(-82,243),
                (-64,51),(-6,124),(4,66),(4,166),(47,211),(108,113),(66,169),(165,211)]:
        p=section(x,z,'Drain',87)
        y=game_y(x,z)
        p.rod((6,'4b453d'),(x,y-.019,z),(x,y+.033,z),.364,n=24)
        p.rod((6,'605a50'),(x,y+.032,z),(x,y+.038,z),.322,n=24)
        for k in range(18):
            a=k*2*pi/18
            p.frame((x+.246*cos(a),y+.039,z+.246*sin(a)),90-math.degrees(a))
            p.box((6,'403e39'),0,0,0,.049,.009,.08,1)
            p.frame()
        for j in range(-4,5):
            p.box((6,'45433f'),x,y+.04,z+j*.037,.34-.023*abs(j),.007,.011,1)
