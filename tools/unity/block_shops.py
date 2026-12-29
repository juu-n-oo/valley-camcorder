"""Fictional tenants in two walk-through 2004 shop houses.
Each room is defined in a counter frame: +Z faces the shared passage.
The same extents author its stove, showcase and partition colliders.
"""
from block_storeys import *
from block_gallery import approach

TENANTS=(
    ('마트','문구사','비디오','분식','세탁','제과','소리음악','피아노'),
    ('게임터','만화방','슈퍼','완구','주산','태권도','수학','문구'))
BODIES=('b53b2e','2b6869','255787','c5752c','265e8b','ad393e','387968','a65b37')
STOCK=('a04d36','dfb456','396392','48826c','decba2','945654','4e8b82','66675b','c3a97d')
BOARD=(6,'a48c70')
LINEN=(6,'e4ddc8')
OFF=(6,'505553')
DARK=(6,'333934')
SCREEN=(1,'364b48')

def paint(i):return (6,STOCK[i%len(STOCK)])

def goods(p,q,width,idx,seed):
    tapes=idx in (2,9,12,14)
    # Old laminated steel book stack or painted drinks shelving.
    p.box(OFF,0,.995,-.165,width,1.99,.088)
    for s in (-1,1):p.box(BOARD,s*(width*.5-.035),1.011,0,.068,2.022,.427)
    rng=random.Random(114+seed)
    n=max(4,int(width/(.094 if tapes else .176)))
    span=(width-.19)/n
    for j in range(5):
        y=.146+j*.371
        p.box(LINEN,0,y,.005,width,.043,.448)
        p.box(paint(idx),0,y,.24,width-.02,.036,.022)
        e=1
        for k in range(n):
            x=(k+.5-n*.5)*span
            if not tapes and k in (3,4) and j%2==1:continue
            if k%4==0:e=rng.randrange(9)
            h=.24+rng.uniform(0,.044)
            color=paint(e+k%2 if tapes else e)
            v=rng.uniform(-.045,.036)
            if idx in (0,3,5,10) and j==2:
                q.rod(paint(e),(x,y+.027,v),(x,y+.22,v),span*.366,n=6)
                q.rod(IRON,(x,y+.211,v),(x,y+.235,v),span*.213,n=6)
                q.rod(LINEN,(x,y+.082,v),(x,y+.156,v),span*.371,n=6)
            else:
                q.box(color,x,y+.023+h*.5,v,span*.869,h,.267,61)
                q.plate(LINEN,x,y+.074,v+.136,span*.623,.036)
                if tapes:q.plate(DARK,x,y+.183,v+.137,.014,.088)
    p.box(BOARD,0,1.997,0,width,.044,.436)

def monitor(p,q,x,y,z,color):
    # Deep 4:3 tube, vent slots, channel knobs and a weighted swivel base.
    p.box(OFF,x,y+.038,z,.428,.074,.284)
    p.box(color,x,y+.286,z,.619,.482,.382)
    p.box(OFF,x,y+.292,z-.231,.432,.331,.197)
    p.box(DARK,x-.017,y+.298,z+.199,.538,.394,.035)
    p.box(SCREEN,x-.019,y+.299,z+.218,.481,.337,.019)
    q.plate((6,'66827b'),x-.019,y+.29,z+.23,.437,.029)
    for i in range(7):q.box(DARK,x+.148,y+.191+i*.033,z-.283,.177,.016,.031)
    for i in range(2):
        q.rod(IRON,(x+.272,y+.154+i*.081,z+.19),(x+.272,y+.154+i*.081,z+.219),.027,n=8)
    q.box((6,'d9d7bb'),x,y+.056,z+.371,.574,.071,.176)
    for j in range(4):q.box(IRON,x-.04,y+.093,z+.321+j*.034,.439,.008,.022,1)

def cabinet(p,q,width,idx):
    if idx in (6,7):
        p.box(GUM,0,.589,-.101,width,1.178,.437)
        p.box(OFF,0,.712,.178,width,.159,.317)
        p.box(BOARD,0,1.194,-.089,width+.047,.064,.53)
        count=30
        for i in range(count):
            u=(i-(count-1)*.5)*(width-.11)/count
            q.box(LINEN,u,.814,.193,(width-.142)/count,.041,.253)
            if i%7 not in (2,6):q.box(DARK,u+.022,.849,.149,.034,.036,.137)
        return 1.23
    if idx==4: # washer with two moulded dials, glass hatch
        for side in (-1,1):
            x=side*width*.252
            p.box(LINEN,x,.525,0,width*.49,1.05,.648)
            p.rod(IRON,(x,.441,.31),(x,.442,.37),.297,n=12)
            q.rod(SCREEN,(x,.441,.373),(x,.442,.398),.246,n=12)
            for i in (-1,1):q.rod(OFF,(x+i*.133,.882,.32),(x+i*.133,.882,.349),.047)
        return 1.05
    if idx in (0,3,5,10):
        p.box(LINEN,0,1.022,0,width,2.044,.719)
        p.box(EM,0,1.896,.368,width-.089,.184,.031)
        for k in (-1,1):
            x=k*width*.242
            p.box((1,'587b77'),x,1.052,.368,width*.444,1.401,.034)
            p.box(OFF,x*.24,1.065,.421,.037,.522,.086)
            for r in range(4):
                y=.433+r*.313
                q.box(STEEL,x,y,.395,width*.448,.017,.018)
                for j in range(3):
                    u=x+.17*(j-1)
                    q.box(paint(j+r),u,y+.107,.398,.126,.207,.02)
                    q.box(LINEN,u,y+.15,.416,.117,.042,.018)
        for j in range(5):q.plate(DRAIN,0,.071+j*.043,.375,width-.177,.021)
        return 2.04
    p.box((6,'a98965'),0,.365,0,width,.73,.691)
    p.box(BOARD,0,.755,.012,width+.089,.063,.726)
    monitor(p,q,0,.79,-.078,DARK if idx in (2,8) else LINEN)
    return 1.36

def fan(p,q,u,v):
    # Wall-mounted three-blade fan, not a radiant ceiling disc.
    p.box(LINEN,u,1.968,v,.126,.382,.133)
    p.rod(OFF,(u,1.889,v),(u,2.089,v+.217),.048,n=8)
    p.rod((6,'7f9586'),(u,2.143,v+.206),(u,2.143,v+.37),.091,n=9)
    pos=lambda i,r,z:(u+math.cos(i)*r,2.143+math.sin(i)*r,v+z)
    for j in range(18):
        a=j*math.tau/18;b=a+math.tau/18
        q.rod(STEEL,pos(a,.297,.298),pos(b,.297,.298),.008,n=4)
        if j%2==0:q.rod(IRON,pos(a,.286,.308),pos(a,.038,.386),.005,n=4)
        if j%6==0:
            c=(6,'7fb9af')
            pts=[pos(a,.058,.278),pos(a,.258,.278),pos(a+.756,.259,.278),pos(a+.418,.058,.278)]
            q.face(pts,c);q.face(pts[::-1],c)

def seat(q,x,z,i):
    c=paint(i)
    q.box(c,x,.425,z,.434,.052,.438)
    q.box(c,x,.665,z-.191,.423,.409,.049)
    q.box((6,'5d696a'),x,.701,z-.166,.139,.056,.007)
    for a in (-1,1):
        for b in (-1,1):q.rod(c,(x+a*.195,0,z+b*.202),(x+a*.159,.422,z+b*.158),.029,n=6)

def store(guide,model,idx,span,depth,seed):
    a=Painted(model)
    trim=Painted(model+'Fine')
    number=idx%8
    long=span>4
    label=TENANTS[idx//8][number]
    wall=(25,'eee5d2' if idx%2 else 'ddd9c8')
    tone=(6,BODIES[number])
    # Fixed open accordion door, two display lights, real clear aperture.
    for side in (-1,1):
        e=(span*.5-.798)
        x=(span*.5+.798)*.5*side
        a.box(IRON,x,.328,0,e,.647,.136)
        a.box((6,'ded7c1'),x,.341,.072,e-.061,.429,.019)
        a.box(FRAME,x,2.024,.008,e,.082,.133)
        a.box(IRON,.786*side,1.145,.011,.071,2.317,.155)
        guide(x,.33,0,e,.66,.14)
        guide(.786*side,1.142,.009,.071,2.285,.164)
        if side==-1:
            # The resting folded panel is set into the left jamb.
            trim.box(STEEL,-.842,1.151,-.389,.063,2.292,.801)
            trim.box((1,'789190'),-.881,1.233,-.393,.021,1.87,.663)
            trim.rod(OFF,(-.786,.821,-.651),(-.786,1.277,-.651),.021,n=7)
        trim.box(LINEN,x,1.358,-.007,.669,.785,.024)
        trim.plate(tone,x,1.636,.014,.612,.145)
        for r in range(5):
            trim.box(paint(idx+r),x,1.407-r*.077,.024,.464 if r%3 else .287,.022,.021)
    a.box(wall,0,2.677,0,span,.799,.185)
    a.box(tone,0,2.566,.134,span-.106,.523,.141)
    guide(0,2.681,0,span,.793,.219)
    sign_ko(a,label,PALE,0,2.562,.214,.307,1.229)
    a.box(EM,0,2.857,.137,span*.598,.04,.153)
    # Room-specific fittings. The shared passage and direct route to the
    # stair remain free, including when a queue forms in front of the shop.
    u=span*.5
    back=-depth+.51
    def at(x,z,angle=0):
        for m in (a,trim):m.frame((x,0,z),angle)
    at((.834 if long else 0),back)
    length=1.7 if long else 2.51
    if idx==13:
        # Training room. One horizontal handrail, foam pads, floor mat.
        trim.rod(BOARD,(-.94,1.03,-.315),(.94,1.03,-.315),.034)
        trim.box(CLOTH,0,.01,2.41,2.665,.02,3.29)
        for s in (-1,1):
            a.box(paint(idx),s*.793,.399,-.132,.437,.799,.513)
            guide(s*.793,.399,back-.132,.437,.799,.513)
    else:
        tall=cabinet(a,trim,length,idx)
        guide(.834 if long else 0,tall*.5,back,length,tall,.747)
    if long:
        at(-1.336,back)
        goods(a,trim,1.81,idx,seed)
        guide(-1.336,1,back,1.81,2,.444)
        at(-u+.339,-3.396,90)
        goods(a,trim,3.2,idx,seed+3)
        guide(-u+.339,1,-3.396,.443,2,3.2)
        at(-u+.339,-6.59,90)
        goods(a,trim,2.709,idx,seed+5)
        guide(-u+.339,1,-6.59,.443,2,2.709)
        at(u-1.094,-2.624)
        a.box(BOARD,0,.432,0,1.61,.864,.806)
        a.box(LINEN,0,.901,0,1.724,.086,.877)
        a.box(tone,0,.556,.407,1.531,.381,.018)
        guide(u-1.094,.466,-2.624,1.729,.932,.883)
        if idx in (2,8,10,14,15):monitor(a,trim,-.287,.95,-.024,LINEN)
        else:
            a.box(OFF,-.184,1.027,0,.528,.181,.544)
            a.box(STEEL,-.178,1.174,-.119,.557,.133,.189)
            trim.plate(SCREEN,-.128,1.173,-.019,.274,.069)
            for j in range(5):
                for i in range(3):trim.box(paint(j*3+i),j*.072-.338,1.126,.037+i*.065,.06,.011,.052)
        at(0,0)
        seat(trim,u-.968,-3.641,idx)
        if idx in (3,8,10,11):
            a.box(BOARD,.401,.824,-5.625,1.278,.096,.799)
            guide(.401,.439,-5.625,1.292,.872,.821)
            for x in (-.085,.88):
                for z in (-5.332,-5.921):
                    trim.rod(IRON,(x,0,z),(x,.81,z),.031)
            seat(trim,.389,-6.401,idx+1)
            if idx==8:monitor(a,trim,.388,.879,-5.661,OFF)
    else:
        at(u-.348,-2.378,-90)
        if idx!=13:
            goods(a,trim,1.932,idx,seed)
            guide(u-.348,1,-2.378,.463,2,1.932)
        at(0,0)
        seat(trim,-u+.532,-3.438,idx)
    fan(trim,trim,0,-depth+.114)
    for j in range(2 if long else 1):
        # 3.07 m clear height to the concrete soffit.
        platework(a,0,3.006,-2.24-j*3.946,1.38)

def mall(body,at0,yaw,name,height):
    offset=(at0[0],height,at0[2])
    def cast(x,y,z,w,h,d,tilt=0,kind='Shop'):
        solid(tr((x,y,z),offset,yaw),(w,h,d),'indoorStone',yaw,kind=kind,tilt=tilt)
    def wall(c,x,y,z,w,h,d):
        body.box(c,x,y,z,w,h,d)
        cast(x,y,z,w,h,d)
    # The landing and the upper slab use a common datum.
    body.frame()
    body.box(TILE,0,-.174,0,21.97,.348,11.994)
    # The ramp meets the floor at |v| = 6. The visual tile has a 3 mm
    # joint. Bridge it in the walkable surface on both sides: exact rays
    # on either sloped edge otherwise slip through to the terrain below.
    cast(0,-.174,0,21.97,.348,12.012,0,'GalleryFloor')
    for side in (-1,1):
        low=grade_at(at0[0],at0[2]-side*7.688)-height-.021
        approach(body,body,body,cast,0,0,low,6,1.688,side,side,3.068,low<-.32)
        body.box((7,'716f69'),0,.014,side*5.845,3.144,.027,.205)
        for j in (-1,1):
            body.box(TEAL,j*1.527,1.248,side*5.92,.169,2.496,.221)
            body.box(LINEN,j*1.556,1.195,side*5.471,.069,2.39,.913)
            body.box(GLASS,j*1.551,1.257,side*5.463,.08,1.971,.804)
            cast(j*1.539,1.216,side*5.465,.128,2.437,1.067,0,'Door')
            body.rod(RAIL,(j*1.46,.9,side*5.138),(j*1.46,1.31,side*5.138),.024)
        cast(0,2.744,side*5.988,3.46,.51,.222,0,'Transom')
        body.box(FRAME,0,2.731,side*5.99,3.43,.517,.173)
    for i in range(2):
        y=i*3.33
        # Split shops around the stair. At the left the wall returns before
        # the landing, allowing the flight to be entered from either door.
        for s in (-1,1):
            long=s>0
            span=5.705 if long else 3.512
            depth=9.049 if long else 5.261
            c=INNER if long else (25,'dedccc')
            x=s*(1.575+depth*.5)
            wall(c,x,y+1.534,0,depth,3.068,.126)
            if not long:
                wall(c,-6.879,y+1.535,0,.131,3.064,7.326)
                for k in (-1,1):
                    wall(c,x,y+1.535,k*3.621,depth+.058,3.064,.127)
            for arm in (-1,1):
                sign=-90*s
                index=(8 if name=='west' else 0)+i*4+(1 if s>0 else 0)+(2 if arm<0 else 0)
                p=(s*1.575,y,arm*(span*.5+.058))
                point=tr(p,offset,yaw)
                model='Market%02d'%index
                def profile(a,b,c,w,h,d):
                    solid(tr((a,b,c),point,yaw+sign),(w,h,d),'indoorStone',yaw+sign,kind='Stock')
                store(profile,model,index,span,depth,index*23+401)
                place(model,point,yaw+sign,style=95,kind='ShopRoom',limit=108)
                place(model+'Fine',point,yaw+sign,style=95,kind='Inside',limit=24)
        for x in (-6.14,-2.724):
            # Bulletin frame on the return wall. No tenant phone numbers.
            body.box(BOARD,x,y+1.421,3.697,.899,.944,.058)
            body.plate(LINEN,x,y+1.43,3.731,.781,.805)
            body.plate(FIRE,x,y+1.726,3.751,.508,.065)
            for n in range(5):body.plate(TEAL,x,y+1.524-.085*n,3.747,.477,.028)
        body.box(TEAL,-5.212,y+1.567,-3.713,1.053,.462,.061)
        body.frame((-5.212,y+1.581,-3.75),180)
        sign_ko(body,'화장실',PALE,0,0,0,.233)
        body.box((6,'a79d87'),1.154,-.478,.031,.933,2.184,.079)
        body.plate(OFF,1.154,.058,.077,.418,.317)
        body.frame()
    for side in (-1,1):
        for j in (-1,1):
            # Glazed facade with a sill and lintel. No second opaque wall
            # left behind the breakable panes.
            u=j*6.202
            for y in (0,3.33):
                wall((9,'965946'),u,y+.245,side*6,9.112,.49,.211)
                wall((9,'985747'),u,y+2.704,side*6,9.112,.753,.217)
            for k in (-1,0,1):
                wall((9,'9d5947'),u+k*4.551,3.288,side*5.98,.153,6.576,.259)
