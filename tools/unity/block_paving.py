"""Mapped lanes, kerbs, drains, crossings and planting beds.
Each generated edge follows the actual collision tessellation, including
changes of grade. Vehicle openings and ramps take priority over paint.
"""
from block_shell import *
from block_rim import approach
from functools import lru_cache

OFF_WHITE='dfddd0'
AMBER='e9b950'
PARK_ROW=[(101,27,229),(84,56,207),(15,107,237),(-73,34,260),
          (-120,27,197),(-152,114,193),(-164,18,85),(-193,22,196)]
# Grass/leaf beds. The lower court is a blend of sand and faded tiles.
YARDS=[(18,36,59,77),(78,90,244,257),(-179,-164,78,89)]
BEDS=[(-221,-213,-1,263),(-185,115,281,301),(115,121,13,57),(115,121,203,266),
      (-88,-70,121,160),(-132,-114,32,86),(-151,-126,195,203),
      (-121,-86,229,238),(-57,-55,48,234),(-49,-25,182,213),
      (-50,-38,133,176),(-41,-20,53,74),(-18,1,211,246),(37,82,227,241),
      (10,28,187,203),(17,37,63,88),(38,72,60,72),(65,82,148,161),
      (-204,-177,140,175),(-203,-188,26,65),(75,94,249,259)]
@lru_cache(None)
def tile(x,z):
    if opening(x,z):return 0
    if road(x,z) or approach(x,z):return 91
    if any(inside(x,z,a) for a in YARDS):return 98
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
def hardscape():
    chooser=random.Random(915)
    for xa in range(-250,150,50):
        for za in range(-52,348,50):
            assets={}
            for x in range(xa,xa+50,2):
                for z in range(za,za+50,2):
                    mode=tile(x+1,z+1)
                    if not mode:continue
                    if mode not in assets:
                        name=f'bed{mode}_{xa}_{za}'
                        assets[mode]=part(name)
                        place(name,style=mode if mode!=98 else 93,
                              bank={91:'asphalt',96:'terrain',98:'outdoorPath'}.get(mode,'outdoorPath'),kind='Grade')
                    base=courtyard(x+1,z+1,mode)
                    assets[mode].surface(shade(base,chooser.uniform(.987,1.013)),x,z,x+2,z+2)

def kerbstone(p,x,z,s,t,shade0):
    # Standard 150 mm kerb with a splayed shoulder. The jump taper gives
    # a level access at curb cuts. No near-vertical collider under the wheel.
    cross=[(-.39,.012),(-.21,.028),(-.19,.103),(-.15,.132),(.012,.132),(.087,.069),(.10,-.023)]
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
    for x in range(-221,131,2):
        for z in range(-31,301,2):
            if tile(x,z)!=91:continue
            for s,t in [(-1,0),(1,0),(0,1),(0,-1)]:
                m=tile(x+s*2,z+t*2)
                if m in (0,91) or not clear(x,z,1.9):continue
                xx=x+s;zz=z+t
                if any(inside(xx,zz,rect(h,.47)) for h in HOUSES):continue
                if any(abs(xx-a)<4 and l-1<zz<u+1 for a,l,u in PARK_ROW):continue
                # Every junction and gateway has a break in the kerbstone.
                if tile(x+t*2,z-s*2)!=91 or tile(x-t*2,z+s*2)!=91:continue
                if tile(x+t*2+s*2,z-s*2+t*2)==91 or tile(x-t*2+s*2,z+s*2+t*2)==91:continue
                if (x*41+z*17)%23<5:continue
                kerbstone(section(x,z),xx,zz,s,t,shade('b5b2aa',r.uniform(.85,1.02)))
                if r.random()<.21:
                    stripe(xx-s*.56,zz-t*.56,1.976 if t else .109,1.976 if s else .109,'d8c79e')
                if r.random()<.092:
                    u=xx-s*.686;v=zz-t*.686
                    p=section(x,z,'Drain',87)
                    p.frame((u,game_y(u,v),v),90 if t else 0)
                    p.box((6,'524e48'),0,.017,0,.438,.034,.768)
                    for k in range(12):p.box((6,'252422'),0,.036,k*.057-.314,.369,.009,.034,1)
                    for k in [-1,1]:p.box(RAIL,k*.071,.04,0,.016,.008,.699,1)
                    p.frame()
    # Zebra crossings aligned with both gates and school routes. No current EV symbols.
    for x,z,w,turn in [(-113,20,8,False),(-51,235,7,True),(-63,35,7,True),(-97,113,7,True),
                   (-102,184,7,False),(95,38,7,True),(28,54,7,False),(48,94,6,False),
                   (26,170,7,False),(95,155,6,True),(33,-14,12,False),(-160,-14,12,False)]:
        for j in range(w):
            f=j-(w-1)*.5
            stripe(x+(f if turn else 0),z+(0 if turn else f),.5 if turn else 3.1,3.1 if turn else .5)
        for sign in (-1,1):
            stripe(x+(0 if turn else sign*3),z+(sign*3 if turn else 0),w if turn else .214,.214 if turn else w)
    # Raised gentle bumps with chipped alternating pigment.
    for x,z,turn in [(95,194,True),(95,72,True),(62,124,False),(46,214,False),(-64,136,True),
                     (-51,63,True),(-110,161,True),(-173,108,False),(-111,51,True),(-135,21,False)]:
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
            if protected(x,z,1.4) or road(x,z,.4) or not clear(x,z,4.5):continue
            if any(inside(x,z,rect(h,2.7)) for h in HOUSES):continue
            if any(inside(x,z,a) for a in YARDS):continue
            if not j or road(x,z-2.48,.4) or protected(x,z-2.48,1.4):stripe(x,z-1.24,5.043,.079)
            stripe(x,z+1.24,5.043,.079)
            end=x+(-2.47 if x in (84,-120,-164,-73) else 2.47)
            stripe(end,z,.086,2.421)
            if j%5:
                xx=x+(end-x)*.726
                yy=game_y(xx,z)
                p=section(x,z,'Stop',99)
                for s in (-1,1):
                    p.box(BLACK,xx,yy+.044,z+s*.61,.148,.129,.544)
                    for t in (-1,1):
                        p.box((0,'ebc146'),xx,yy+.05,z+s*.61+t*.153,.157,.123,.089)
    for x in range(-213,127,6):
        for z in [-10,-18]:stripe(x,z,6,.104)
        stripe(x,-14,3,.137,AMBER)
    for z in range(-1,275,5):
        stripe(125,z,1/8,3,AMBER)
        if z in range(19,199):stripe(-206,z,.122,3,AMBER)
    for x,z in [(-62,38),(-177,73),(-143,38),(-99,93),(-106,110),(-152,158),(-85,243),
                (-53,51),(-13,124),(11,66),(16,166),(45,211),(94,113),(64,169),(95,211)]:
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
