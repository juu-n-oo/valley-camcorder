"""Public floors. Drawn in Blender local metres, front = +Z.
Keys identify fictional public halls, never private apartment plans."""
from block_shell import Painted, tr, H, RAIL, FRAME, BLACK, PALE, VENT, GLASS
from block_geometry import *
from block_lettering import sign_ko
from block_gallery import approach

def flight_level(i,h):
    x,z,w,d,flights,yaw,category,_=h
    c=cos(math.radians(yaw));s=sin(math.radians(yaw))
    def surface(u,v):return grade_at(x+c*u+s*v,z+c*v-s*u)
    edge=d*.5
    if i==GALLERY_WING:return gallery_level()
    w= w*.5 if category=='gallery' else 3.81
    return max(surface(a*w,edge+b) for a in [-1,-.5,0,.5,1] for b in [0,-.6,-2.3,-3.6])+.134

# One structural datum for stair solids, visible nosings, rest landings,
# NPC turns, waiting lines, and the independent lifting machine.
DEEP=3.65
SPINE=3.48
MID=-1.73
X=(-2.563,-.893)
RUN=2.4
RETURN=1.61
TEAL=(6,'4f6864')
EM=(13,'f2f1cf')
JADE=(6,'61756d')
FIRE=(6,'a43834')
IRON=(6,'706f69')
STEEL=(6,'adafa6')
GUM=(6,'5d463c')
WOOD=(6,'764836')
TREAD=(24,'a29d94')
LANDING=(24,'b5afa1')
INNER=(25,'dfded0')
DADO=(26,'b8c0b5')
CLOTH=(27,'b19c89')
DRAIN=(6,'4d5049')
TILE=(28,'c3bdb2')

def sflight(c):
    # Half-turn with room on the intermediate slab for opposing traffic.
    x1,x2=X
    return [[0,0,c+1.67],[x1,0,c+.83],[x1,0,c],
            [x1,H*.5,c-RUN],[x1,H*.5,c-RUN-RETURN*.5],
            [x2,H*.5,c-RUN-RETURN*.5],[x2,H*.5,c-RUN],
            [x2,H,c],[x2,H,c+.83],[0,H,c+1.67]]

def address(number,layout,at,yaw,count,w,d,rise,gate,hall,post,inside,leg,lift=(),threshold=()):
    first=1 if number!=900 else -1
    assert count<=18 and len(leg)>4 and leg[0]==hall
    assert first==-1 or abs(leg[-1][1]-rise)<.00001
    storeys.append(dict(number=number,layout=layout,first=first,top=count,yaw=yaw,width=w,depth=d,
          rise=rise,at=xyz(*at),gate=xyz(*gate),hall=xyz(*hall),post=xyz(*post),inside=xyz(*inside),
          lift=list(lift),threshold=list(threshold),flight=[round(v,5) for p in leg for v in p]))

def street_addresses():
    # The protected lane at x14 turns twice before passing under the
    # first flight and continuing out of the stairwell into the aisle.
    root=(0,park_at(0,135),135)
    def q(x,z,f):return [x,f-root[1],z-root[2]]
    gate=q(14,168.3,grade_at(14,168.3))
    hall=q(14,151.8,park_at(14,151.8))
    inside=q(14,155.13,park_at(14,155.13))
    post=q(13.35,146,park_at(13.35,146))
    from block_stairwell import Well
    points=[hall,inside]+[q(x,z,h) for x,h,z in Well(2).route()]+[gate]
    address(900,'deck',(-2,root[1],135),0,-1,72,90,3.84,
            [gate[0]+2,*gate[1:]],[hall[0]+2,*hall[1:]],[post[0]+2,*post[1:]],[inside[0]+2,*inside[1:]],
            [[p[0]+2,*p[1:]] for p in points])
    # Opposite pedestrian gate. Same public floor and destination. The
    # closed lower wall forces the route to turn back under the upper stair.
    second=[q(-12,120.22,park_at(-12,120.22)),q(-12,116.87,park_at(-12,116.87))]
    second+=[q(x,z,h) for x,h,z in Well(3).route()]
    second.append(q(-12,103.7,grade_at(-12,103.7)))
    storeys[-1]['otherFlight']=[round(v,5) for p in second for v in [p[0]+2,*p[1:]]]

def shop_address(no,x,z,yaw,height):
    start=[0,0,0]
    leg=[start,[0,0,4.34],[-6.01,0,4.34],[-9,0,4.34],[-9,0,3.96],
         [-9,3.33,-3.1],[-9,3.33,-4.58],[-5.32,3.33,-4.58],
         [0,3.33,-4.58],[0,3.33,0]]
    gate=[0,grade_at(x,z-8.36)-height,8.36]
    address(no,'shop',(x,height,z),yaw,2,22,12,3.33,gate,start,[.24,0,-2.2],[0,0,4.71],leg)

def incline(limit,x,base,z,w,sign):
    # Pitch in Unity rotates forward downward. Correct for thickness
    # so both endpoints land on the actual floor rather than its inside.
    height=H*.5
    slope=math.degrees(math.atan2(height,RUN))*sign
    thick=.155
    length=math.hypot(height,RUN)
    limit(x,base+height*.5-thick*.5*RUN/length,z-RUN*.5-sign*thick*.5*height/length,
          w,thick,length,slope,'StairRun')

def flights(core,detail):
    # Z origin is the top-floor threshold alignment plane, not the door leaf.
    core.box(LANDING,MID,H*.5-.096,-RUN-RETURN*.5,3.42,.192,RETURN)
    for k in range(2):
        x=X[k];sgn=1-2*k
        w=1.678
        low=k*H*.5
        top=low+H*.5
        iz=-RUN*k
        for n in range(8):
            z=iz-sgn*(n+.5)*RUN/8
            h=low+H*(n+.5)/16
            core.box(TREAD,x,h-.143,z,w,.286,RUN/8)
            # Flush dark inlaid nosing, two rubbed parallel grooves.
            core.box((6,'696963'),x,h+.002,z+sgn*.106,w-.057,.004,.054,1)
            for r in (-.013,.009):detail.box(STEEL,x,h+.0046,z+sgn*(.106+r),w-.083,.0015,.004,1)
        u=iz;end=iz-sgn*RUN
        # Sloping reinforced-concrete soffit below the individual treads.
        a=x-w*.5;b=x+w*.5
        hi=top-.356;lo=low-.356
        pts=[(a,lo,u),(b,lo,u),(b,hi,end),(a,hi,end)]
        core.face(pts if sgn<0 else pts[::-1],(25,'cacac1'))
        for side in (-1,1):
            e=x+side*w*.5
            pts=[(e,lo,u),(e,hi,end),(e,hi+.172,end),(e,lo+.172,u)]
            core.face(pts if side*sgn>0 else pts[::-1],(25,'b2b3ad'))
        # Painted inner guard with dark polished grip. Return bends run
        # onto the landing so there are no unattached ends at the turn.
        rail=x+sgn*.776
        core.rod(WOOD,(rail,low+.876,u),(rail,top+.876,end),.035,n=8)
        core.rod(IRON,(rail,low+.155,u),(rail,top+.155,end),.019,n=5)
        for n in range(16):
            t=(n+.5)/16
            z=u-sgn*RUN*t
            y=low+(top-low)*t
            if n%4==0:core.rod(IRON,(rail,y-.08,z),(rail,y+.856,z),.025,n=6)
            else:detail.rod(STEEL,(rail,y+.094,z),(rail,y+.866,z),.013,n=5)
    for z,h in ((0,H),(-RUN,H*.5)):
        core.rod(WOOD,(X[0]+.776,h+.876,z),(X[1]-.776,h+.876,z),.035)
    detail.box(FRAME,MID,H*.5+2.524,-RUN-.85,.371,.102,1.13)
    detail.box(EM,MID,H*.5+2.458,-RUN-.85,.254,.045,1.061)

def platework(t,x,y,z,wide):
    t.box(IRON,x,y,z,wide+.12,.094,.508)
    t.box(FRAME,x,y-.057,z,wide,.093,.422)
    for side in (-1,1):t.box(EM,x,y-.109,z+side*.092,wide-.128,.046,.087)
    for s in (-1,1):t.box(DRAIN,x+s*wide*.426,y-.107,z,.03,.039,.332)


def apartment(door,bits,color):
    # Fictional raised security door. No unit or resident identification.
    door.box((6,'666c66'),0,1.061,.021,1.056,2.122,.081)
    door.box((6,color),0,1.044,.066,.966,2.072,.051)
    door.box((6,shade(color,.885)),0,.966,.097,.736,1.739,.026)
    door.plate((6,color),0,.97,.113,.678,1.655)
    door.box((6,'74746d'),0,.051,.138,1.121,.102,.326)
    bits.box(STEEL,-.365,.936,.132,.097,.231,.06)
    bits.rod(IRON,(-.365,.981,.112),(-.365,.981,.179),.025)
    bits.rod(STEEL,(-.365,.981,.179),(-.219,.981,.179),.019)
    bits.rod(IRON,(0,1.495,.113),(0,1.495,.136),.023)
    bits.box((6,'d5d4bd'),.662,1.264,.047,.083,.14,.091)
    bits.rod(DRAIN,(.662,1.257,.091),(.662,1.257,.11),.022,n=6)
    for v in (.30,1.11,1.83):
        bits.rod(IRON,(.491,v-.042,.098),(.491,v+.042,.098),.017,n=6)
    # A pair of rubber slip-ons beside a washable ribbed mat.
    bits.box((27,'63645d'),.014,.005,.528,.964,.01,.466)
    for j in (-1,1):
        x=.68+j*.064
        bits.box((27,'747877'),x,.026,.273,.102,.046,.241)
        bits.box((6,'5d6664'),x,.057,.314,.113,.053,.087)
        for k in (-1,0,1):bits.box((6,'dedabb'),x,.086,.313+k*.021,.101,.005,.011,1)

def cab(body,bits):
    body.box((6,'aba99c'),0,.894,.072,.737,1.478,.144)
    body.box((6,'e3dfd2'),0,.895,.146,.68,1.412,.026)
    body.box(FIRE,0,.87,.175,.585,.07,.019)
    body.rod(FIRE,(.201,1.405,.165),(.201,1.405,.196),.084,n=10)
    bits.rod(EM,(.201,1.405,.197),(.201,1.405,.203),.048,n=9)
    bits.box(STEEL,-.256,.709,.193,.024,.151,.061)
    bits.box(DRAIN,-.119,1.383,.17,.241,.141,.022)
    for j in range(4):
        bits.box(IRON,-.119,1.341+j*.029,.19,.227,.018,.019,5)
        bits.box(STEEL,0,.291+j*.05,.176,.393,.019,.028)
    sign_ko(bits,'소화전',FIRE,0,1.087,.177,.115,1.44)

def gallery_bay(frame,bits):
    # Translucent bedroom window well with mesh, not a wall-wide flat decal.
    frame.box(FRAME,0,1.479,.046,1.888,1.052,.092)
    for k in (-1,1):
        frame.box((3,'738382'),.442*k,1.48,.097,.844,.931,.058,8)
        frame.box(IRON,.427*k,1.744,.141,.87,.037,.046)
        bits.box((6,'5c645f'),.451*k,1.47,.132,.023,.899,.025)
    frame.box((7,'bbbcb2'),0,.95,.081,1.983,.096,.284)
    for k in range(7):
        bits.rod(STEEL,(-.781+k*.261,.983,.185),(-.781+k*.261,1.641,.185),.015,n=5)
    bits.rod(STEEL,(-.94,1.635,.185),(.94,1.635,.185),.024,n=6)
    bits.box((6,'b2b4ac'),1.302,1.547,.044,.417,.533,.09)
    bits.plate((6,'68706a'),1.302,1.621,.092,.282,.155)
    for k in (-1,1):bits.box((10,'acb6ab'),1.302+k*.074,1.622,.105,.093,.060,.021)

def boxes(p,m):
    p.box((6,'838681'),0,1.18,.105,2.248,1.039,.204)
    for j in range(5):
        for k in range(5):
            u=(j-2)*.432
            y=.798+.187*k
            p.box((6,'a6aba3' if (j+k)%3 else 'c1c0b6'),u,y,.221,.416,.179,.046,59)
            p.plate(DRAIN,u,y+.023,.246,.269,.031)
            m.box((10,'dfdbc4'),u+.012,y-.047,.246,.167,.044,.016)
            m.rod(IRON,(u-.159,y-.036,.236),(u-.159,y-.036,.263),.016,n=6)
    p.box((6,'666f68'),0,1.735,.105,2.299,.075,.281)
    m.plate(JADE,0,1.944,.01,1.372,.254)
    sign_ko(m,'우편함',PALE,0,1.946,.022,.157,1.38)

def panel(core,bits):
    core.box((7,'c6c6b9'),0,1.121,.066,1.532,1.013,.132)
    core.plate(TEAL,0,1.126,.137,1.408,.885)
    for j in range(3):
        x=(j-1)*.437
        bits.plate((19,['dcd9c4','c3cfc2','e3d4ac'][j]),x,1.158,.144,.373,.561)
        bits.plate(FIRE,x,1.372,.149,.262,.038)
        for n in range(7):bits.plate(JADE,x,1.295-.051*n,.149,.304 if n!=3 else .174,.01)
    bits.plate(IRON,0,1.796,.068,1.323,.241)
    sign_ko(bits,'주민 게시판',PALE,0,1.792,.079,.143)

def returns(core,bits):
    # Light penetrates the staircase from the rear through an actual
    # opening. The relief and open pane aren't a screen-space billboard.
    c=MID
    core.box(INNER,c,.583,0,3.451,1.166,.184)
    core.box(DADO,c,.306,.106,3.45,.612,.055)
    core.box((6,'b5b6ae'),c,1.176,.045,3.467,.113,.316)
    core.box(IRON,c,2.702,0,3.475,.182,.192)
    for side in (-1,1):
        core.box(INNER,c+side*1.511,1.891,0,.433,1.46,.182)
        core.box(IRON,c+side*1.294,1.906,.073,.069,1.491,.127)
        core.box(IRON,c+.587*side,1.906,.018,.043,1.491,.07)
    core.box(IRON,c,2.286,.041,2.723,.061,.097)
    bits.box((6,'c6c7bf'),c,1.914,.094,.078,1.41,.062)
    bits.box(IRON,c,1.413,.091,2.621,.049,.067)
    for k in range(7):
        bits.rod(IRON,(c-.964+.322*k,1.226,.163),(c-.964+.322*k,1.633,.163),.016,n=6)
    core.box(IRON,c,1.63,.156,2.715,.058,.071)
    bits.rod((6,'8e988d'),(-.417,-.062,.173),(-.417,H+.011,.173),.056,n=8)
    for h in (.205,1.707):
        bits.rod(IRON,(-.417,h,.173),(-.417,h+.062,.173),.066,n=8)
    bits.box((6,'dbdace'),-2.892,1.965,.158,.196,.128,.142)
    bits.plate(EM,-2.892,1.964,.232,.158,.077)


def suite(gallery,base,roof):
    key='F'+('Walk' if gallery else 'Hall')+('Base' if base else 'End' if roof else '')
    if key in shapes:return key
    p=Painted(key)
    d=Painted(key+'Trim')
    # Positions relative to the common plane at the lift threshold.
    if not roof:
        flights(p,d)
        for m in (p,d):m.frame((0,H*.5,-RUN-RETURN-.04))
        returns(p,d)
    # Handrails, flanking pilaster and continuous skirting.
    for m in (p,d):m.frame()
    p.box((7,'716f68'),-3.383,.078,1.02,.096,.156,2.23)
    p.box((7,'7e7668'),3.239,.084,.99,.113,.168,2.1)
    p.box((7,'938979'),-.036,1.306,.056,.401,2.614,.135)
    p.box((6,'66766f'),-.032,1.634,.137,.337,.452,.046)
    p.box((6,'7b7770'),3.173,1.311,.057,.432,2.622,.145)
    platework(p,.25,2.533,1.665,1.39)
    for s in (-1,1):
        d.box((6,'999b91'),s*2.93,2.588,1.58,.083,.048,3.215)
    if gallery:
        for m in (p,d):m.frame((3.898,0,0))
        cab(p,d)
        for m in (p,d):m.frame((-4.917,0,0))
        if base:boxes(p,d)
        else:apartment(p,d,'73878a')
        for m in (p,d):m.frame((-3.666,0,0))
        p.box((6,'949890'),.023,1.375,.104,.213,H-.076,.183)
        p.box((6,'c2c4b9'),.023,1.589,.226,.201,.524,.065)
        d.plate(DRAIN,.023,1.618,.266,.135,.092)
    else:
        # Two flats face each other across the (enclosed) central hall.
        for side in (-1,1):
            for m in (p,d):m.frame((side*3.461,0,1.734),-90*side)
            p.box(CLOTH,0,.526,.011,3.567,1.052,.046)
            p.box(STEEL,0,1.061,.04,3.567,.049,.061)
            if not base:apartment(p,d,'797970' if side==1 else '776e63')
            elif side<0:boxes(p,d)
            else:panel(p,d)
        for m in (p,d):m.frame((2.54,0,3.509),180)
        cab(p,d)
    for m in (p,d):m.frame()
    if base:
        # Seal the space under the descending run on the first floor.
        p.box(INNER,X[1],1.241,-.145,1.623,2.482,.091)
        p.box(DADO,X[1],.382,-.083,1.622,.764,.059)
        p.box((7,'7c7d72'),X[1],.054,-.037,1.599,.117,.042)
        d.box((6,'e3ddc8'),X[1],1.351,-.058,.479,.688,.071)
        d.plate(IRON,X[1],1.435,-.021,.293,.227)
        sign_ko(d,'소방',FIRE,X[1],1.176,-.014,.078)
    if roof:
        p.box(INNER,X[0],1.307,-.08,1.685,2.615,.168)
        d.plate(IRON,X[0],1.588,.004,.704,.274)
        sign_ko(d,'기계실',PALE,X[0],1.59,.009,.151)
    return key

def porch(b,j,m,x,y,front,no,g):
    # Fixed-open paired steel doors with a clear centre and solid reveals.
    for p in (b,j,m):p.frame((x,y,front))
    for s in (-1,1):
        b.box((7,'979689'),s*2.148,1.261,.09,.418,2.74,.727)
        b.box((10,'988e81'),s*2.148,.47,.103,.485,.971,.812)
        j.box((7,'716e6a'),s*2.148,1.032,.092,.497,.134,.826)
        b.box(FRAME,s*1.52,1.185,.028,.853,2.37,.107)
        b.box(GLASS,s*1.525,1.246,.031,.705,1.97,.122)
        j.box(IRON,s*1.112,1.166,.546,.083,2.263,1.036)
        j.box((1,'6c7c77'),s*1.113,1.218,.525,.089,1.967,.909)
        j.box(IRON,s*1.106,.926,.527,.119,.097,1.023)
        m.rod(FRAME,(s*1.025,.752,.942),(s*1.025,1.312,.942),.031)
        for h in (.752,1.312):
            m.rod(STEEL,(s*1.107,h,.942),(s*1.023,h,.942),.021)
        j.box(IRON,s*1.539,1.811,.105,.899,.046,.047)
    b.box((7,'8d8e86'),0,2.44,1.025,4.96,.236,2.437)
    b.box((6,'535c56'),0,2.581,1.081,5.073,.127,2.49)
    j.box(TEAL,0,2.449,2.304,4.884,.277,.076)
    j.sign(0,2.446,2.361,no,.203,(6,'f9e3a4'))
    # The gable projects only over the existing canopy and its fascia.
    from block_green import gable
    gable(j,0,2.649,-.061,5.34,.45 if g else .556,2.472,
          (6,'47554d' if g else '586471'),(7,'b9beb9'))
    for s in (-1,1):
        for h in (.339,.714,1.267,1.671,2.12):
            m.box((7,'655f57'),s*2.148,h,.522,.466,.012,.012,59)
        m.box((7,'b8b1a0'),s*1.682,2.449,2.356,1.12,.231,.052,59)
        j.box((6,'76807a'),s*2.446,2.227,1.306,.068,.053,2.059)
        m.box((6,'d0cdb7'),s*1.845,1.293,.142,.159,.421,.086)
        m.plate((6,'41453f'),s*1.845,1.406,.197,.116,.12)
        for jx in range(3):
            for jy in range(4):
                m.box((6,'666b69'),s*1.845+(jx-1)*.039,1.305-.045*jy,.192,.027,.028,.017,59)
    m.box(EM,0,2.296,1.206,.956,.039,.318)
    m.box((6,'70736c'),0,2.296,.06,2.16,.09,.136)
    for p in (b,j,m):p.frame()

def floor_front(body,join,detail,first,level,front,u,w,limit,tint):
    # Enclosed stair access. Low spandrel, split rail, operable opening.
    y=first+level*H
    for p in (body,join,detail):p.frame((u,y,front))
    body.box(tint,0,.381,0,w,.762,.201)
    body.box(INNER,0,.355,-.12,w-.05,.708,.05)
    body.box(FRAME,0,.769,-.021,w+.009,.062,.333)
    body.box(tint,0,2.392,0,w,.449,.201)
    for s in (-1,1):
        body.box(tint,s*(w*.5-.707),1.473,0,1.416,1.47,.21)
        join.box(FRAME,s*2.029,1.475,0,.126,1.412,.245)
        join.box(FRAME,s*.718,1.475,0,.069,1.412,.108)
        # One fixed glazed side light, two real apertures at eye level.
        if s>0:body.box((1,'657f78'),s*1.381,1.499,0,1.241,1.37,.033)
        join.box(FRAME,s*1.21,1.855,.034,2.396,.046,.061)
    for k in range(-7,8):
        detail.rod(IRON,(k*.24,.793,.149),(k*.24,1.048,.149),.016,n=5)
    join.rod(IRON,(-2.08,1.048,.149),(2.08,1.048,.149),.032)
    for p in (body,join,detail):p.frame()
    limit(u,y+.41,front,w,.827,.256,0,'Sill')
    limit(u,y+2.362,front,w,.416,.238,0,'Transom')
    limit(u+2.087,y+1.48,front,2.767,1.432,.207,0,'Sill')
    limit(u-2.759,y+1.48,front,1.421,1.432,.207,0,'Sill')


def assembly(index,house,body,join,bits,offset,first,bw,n,ground,plaster,skirt,tint):
    x,z,w,d,count,yaw,category,_=house
    no=301+index
    gap=index==GALLERY_WING
    g=category=='gallery'
    edge=d*.5
    cut=edge-DEEP
    rear=-edge
    back=cut-RUN-RETURN
    top=first+H*count
    last=top-H
    half=w*.5
    base=first+offset[1]
    run=2.37 if base-grade_at(x,z)>.48 else 1.629
    # Keep the clear approach above asphalt and below the porch.
    low=ground(0,edge+run)-.026
    if first-low>.7:run=2.488;low=ground(0,edge+run)-.026
    # At this entrance the public porch opens onto an accessible return
    # alongside the original steps. Move the approach and arrival together.
    landing=2.93 if no==317 else 0
    safe=edge+landing+run+.846
    portal=[0,ground(0,safe)-first,safe]
    post=[(-6.42 if gap else -6.88) if g else -1.87,0,cut+1.948]
    leg=sflight(cut)
    address(no,category,(x,base,z),yaw,count,w,d,H,portal,leg[0],post,
            [0,0,edge-.636],leg,[1.58,0,cut+.912],[1.58,0,cut])
    def lim(u,y,v,dx,dy,dz,pitch=0,name='Wing'):
        assert min(dx,dy,dz)>0,(no,name,u,y,v,dx,dy,dz)
        solid(tr((u,y,v),offset,yaw),(dx,dy,dz),
              'outdoorStone' if name in ('Wing','Canopy') else 'indoorStone',
              yaw,kind=name,tilt=pitch)
    def mass(x0,x1,y0,y1,z0,z1,c,role='Wing',sign=63):
        assert y1>y0 and x1>x0 and z1>z0,(index,x0,x1,y0,y1,z0,z1)
        a=((x0+x1)*.5,(y0+y1)*.5,(z0+z1)*.5,x1-x0,y1-y0,z1-z0)
        body.box(c,*a,sign);lim(*a,0,role)
    def wing(x0,x1,opening=False):
        # Apartment fronts stop at the corridor. A complete split in all
        # courses including the painted plinth avoids hidden blocking walls.
        f=cut if g else edge-.999
        b=rear+1.03
        y0=first+H-.186 if opening else first-.196
        low=min(ground(u,v) for u in (x0,x1,(x0+x1)*.5) for v in (rear,0,edge))-.39
        a=(x0+x1)*.5
        span=x1-x0
        if not opening:
            body.box((7,'888479'),a,(low+y0)*.5,(b+f)*.5,span,y0-low,f-b)
        band=first+2.91*H
        body.box((11,skirt),a,(band+y0)*.5,(b+f)*.5,span,band-y0,f-b)
        body.box(tint,a,band+.29,(b+f)*.5,span,.58,f-b)
        body.box(plaster,a,(top+band+.58)*.5,(b+f)*.5,span,top-band-.58,f-b)
        start=y0 if opening else low
        end=cut if g else edge-.197
        lim(a,(top+start)*.5,(rear+.251+end)*.5,span,top-start,end-rear-.251)
    for side in (-1,1):
        if gap:
            ax=7 if side>0 else -8
            for a,b,op in ((SPINE,abs(ax)-1.422,False),(abs(ax)-1.422,abs(ax)+1.422,True),
                            (abs(ax)+1.422,half,False)):
                wing(*sorted((side*a,side*b)),op)
        else:wing(*sorted((side*SPINE,side*half)))
    # The passage between apartments is not a mesh painted over an outer
    # cuboid. This spans only the strip behind the passenger lift.
    mass(-.063,SPINE,first-.49,top,rear+1.03,cut-2.722,plaster)
    mass(-.067,.20,first-.119,top,back,cut,INNER,'Core')
    mass(2.96,SPINE,first-.119,top,cut-2.722,cut,INNER,'Core')
    # One real light court serves the open return windows.
    mass(-3.468,-.067,first-.351,first-.046,rear,back,(7,'88877a'),'Core')
    mass(-3.478,-.067,first-.11,first+H*.5,back-.167,back,INNER,'Core')
    mass(-3.478,-.067,top-H*.5,top,back-.167,back,INNER,'Core')
    for s in (-1,1):
        x0,x1=sorted((-3.491 if s<0 else -.07,-3.415 if s<0 else -.034))
        mass(x0,x1,first-.122,top,rear,back,plaster,'Core')
    # Two lobby flanks are set back toward the sloping entrance grade.
    # Reject anything that would put a housing foundation in the car deck.
    mass(-3.46,-.076,first-.182,first-.008,back,cut,TREAD,'Core')
    mass(-1.713,-.08,first-.02,first+2.584,cut-.207,cut-.083,INNER,'Core')
    mass(-3.44,-1.713,last-.042,top,cut-.212,cut-.055,INNER,'Core')
    # A real ceiling and roof cover the whole core. The existing roof skin
    # remains above it, with its parapet and a machine-room silhouette.
    lim(0,top-.101,0,w+.216,.422,d+.056,0,'Roof')
    for side in (-1,1):
        lim(side*half,top+.414,0,.232,.90,d+.297,0,'Roof')
        lim(0,top+.414,side*(edge-.17),w,.884,.229,0,'Roof')
    body.box(plaster,1.627,top+1.279,cut-1.301,4.014,2.538,3.72)
    body.box((7,'847c6c'),1.627,top+2.603,cut-1.301,4.237,.167,3.94)
    body.plate(VENT,1.658,top+1.397,cut+.571,2.01,.67)
    join.rod(RAIL,(1.3,top+2.686,cut-.58),(1.3,top+4.221,cut-.58),.037,n=7)
    join.rod(RAIL,(.36,top+4.04,cut-.58),(2.24,top+4.04,cut-.58),.017,n=5)
    lim(1.627,top+1.279,cut-1.301,4.014,2.538,3.72,0,'Roof')
    # A galvanized tank platform and risers on alternate buildings.
    if index%2:
        for xx in (-5.88,-4.15):
            for zz in (-1,1):join.box(TEAL,xx,top+.398,zz,.149,.781,.152)
        join.box(IRON,-5,top+.824,0,2.15,.143,2.354)
        join.rod(STEEL,(-5,top+.88,0),(-5,top+2.512,0),.94,n=14)
        for y in (.955,1.79,2.479):join.rod(IRON,(-5,top+y,0),(-5,top+y+.046,0),.972,n=14)
        lim(-5,top+1.675,0,1.87,1.696,1.87,0,'Roof')
    for i in range(count):
        y=first+i*H
        key=suite(g,i==0,i==count-1)
        here=tr((0,y,cut),offset,yaw)
        place(key,here,yaw,style=95,kind='Hall',limit=128)
        place(key+'Trim',here,yaw,style=95,kind='Inside',limit=35)
        # Structural base, lintel and stair collision surfaces persist
        # even when the distant door furniture is not submitted.
        span=w if g else 2*SPINE
        if gap and i==0:span=bw*5
        mass(-span*.5,span*.5,y-.193,y,cut,edge,LANDING,'GalleryFloor',63)
        body.box((7,'766f66'),0,y-.087,edge+.022,span,.174,.061,59)
        if i<count-1:
            for leg in range(2):incline(lim,X[leg],y+leg*H*.5,cut,1.689,1-leg*2)
            lim(MID,y+H*.5-.096,cut-RUN-RETURN*.5,3.422,.192,RETURN,0,'StairRest')
            # Solid between the runs, never an invisible wall across the turn.
            lim(MID,y+1.795,cut-RUN*.5,.117,3.65,RUN,0,'StairRail')
            # Split light-court wall: allow bullets/light through a window,
            # not feet through a solid apron or a head through its lintel.
            lim(MID,y+H*.5+.633,back-.025,3.472,1.268,.23,0,'Sill')
            lim(MID,y+H*.5+2.682,back-.025,3.472,.256,.212,0,'Transom')
            for s in (-1,1):
                lim(MID+s*1.53,y+H*.5+1.915,back-.025,.459,1.41,.223,0,'Reveal')
        # Floor number is not a resident's unit number.
        join.sign(-.032,y+1.635,cut+.176,i+1,.192,PALE)
        if not g:
            if i:floor_front(body,join,bits,first,i,edge-.111,0,span,lim,tint)
            else:
                for side in (-1,1):
                    a,b=sorted((side*1.091,side*SPINE))
                    mass(a,b,y-.046,y+H-.168,edge-.167,edge-.051,skirt,'DoorJamb')
        else:
            hallway(body,join,bits,lim,i,span,edge,cut,y,gap and not i,offset,yaw,n,tint)


    # Openings at grade are also openings in the private fascia and all
    # foundations. Keep the through-gallery across both old crossing lines.
    if gap:
        for x0,x1 in ((-half,-bw*2.5),(bw*2.5,half)):
            mass(x0,x1,first-1.57,first+H-.194,cut,edge-.07,skirt)
        for u in (-8,7):
            mass(u-1.422,u+1.422,first-.194,first,rear,cut,LANDING,'GalleryFloor')
            mass(u-1.422,u+1.422,first+H-.222,first+H-.196,rear,cut,INNER,'Core')
            for side in (-1,1):
                run=1.808
                low=ground(u,side*(edge+run))-.016
                approach(body,join,bits,lim,u,first,low,edge,run,-1,side,2.792,u<0)
                join.box((7,'6e736d'),u,first+.018,side*(edge-.127),2.787,.037,.083)
            for v in (-4.69,.329):
                platework(bits,u,first+H-.274,v,1.025)
            for side in (-1,1):
                join.box(DADO,u+side*1.366,first+.409,-1.834,.096,.818,8.946)
            # Rear bays wider than the transit slots get real infill.
        for a,b in ((-bw*2.5,-9.422),(-6.578,5.578),(8.422,bw*2.5)):
            if a<-.1<b:
                # Open the upper light well, but close the lower strip.
                mass(a,b,first-.618,first+H-.148,rear,rear+.243,skirt,'Wing')
            else:mass(a,b,first-.618,first+H-.148,rear,rear+1.042,skirt,'Wing')
    # Common entrance projects from the same v plane as the slab.
    porch(body,join,bits,0,first,edge,no,g)
    for s in (-1,1):
        lim(s*1.113,first+1.161,edge+.546,.126,2.319,1.061,0,'Door')
        lim(s*1.706,first+1.117,edge+.028,1.27,2.321,.19,0,'DoorJamb')
        lim(s*2.148,first+1.018,edge+.09,.459,2.688,.757,0,'DoorJamb')
    lim(0,first+2.47,edge+1.02,5.018,.321,2.453,0,'Canopy')
    # Single-level pitch through the opening. Upper floors are never
    # exempted from collision. A low rise is a continuous terrazzo apron.
    run=safe-edge-landing-.846
    low=ground(0,edge+landing+run)-.026
    if landing:
        from block_access import side_entry
        side_entry(x,z,base)
    approach(body,join,bits,lim,0,first,low,edge+landing,run,0 if landing else 1,1,2.084,first-low>.28)
    if not g:
        for side in (-1,1):
            lim(side*(half+SPINE)*.5,(first+top)*.5,edge-.174,half-SPINE,top-first,.287,0,'Balcony')
    # Flank returns and weather-stained footings for the private rooms.
    for s in (-1,1):
        if g:
            a=s*(half-.11)
            mass(a-.105,a+.105,first-.204,top,cut,edge,plaster,'Core')
        a=s*(half-.034)
        body.box((7,'8b8982'),a,first-.741,0,.165,1.418,d-2.122)
    # Matched machine-room fascia around the return window light slot.
    # The rear elevation keeps its original glazed wings on both sides.
    notch=bw*(1.5 if n%2 else 1)
    for a,b in ((-notch,-3.462),(-.07,notch)):
        if b-a<.003:continue
        body.box(plaster,(a+b)*.5,(first+top)*.5,rear+.546,b-a,top-first,1.008)
        if b>0:
            for l in range(count):
                y=first+l*H
                join.box((6,'9a9c91'),1.227,y+1.671,rear+.022,1.321,.664,.116)
                join.box(VENT,1.227,y+1.671,rear-.049,1.215,.582,.034)
                for k in (-1,0,1):bits.box(STEEL,1.227,y+1.671+k*.135,rear-.086,1.179,.019,.065)

def sight_grille():
    # A single closed-section rail reused at the two outlooks per storey.
    # Its mesh is the collision surface, including the spaces between bars.
    key='WalkRail'
    if key in shapes:return key
    p=Painted(key)
    white=(6,'e0dfd3')
    for s in (-1,1):
        u=1.191*s
        p.box(TEAL,u,.630,0,.058,.798,.071)
        p.box(IRON,u,.262,0,.104,.038,.109)
        p.box(white,u,.992,0,.069,.033,.083)
    for k in range(-9,9):
        u=(k+.5)*.129
        p.box(white,u,.646,0,.018,.727,.021)
    p.box(TEAL,0,.271,0,2.324,.037,.04)
    p.box(white,0,1.018,0,2.408,.038,.059)
    p.rod((6,'a9afa8'),(-1.218,1.062,0),(1.218,1.062,0),.036,n=10)
    return key

def hallway(b,j,m,collide,i,w,edge,cut,y,gap,offset,yaw,n,tint):
    half=w*.5
    # Straight waist wall with actual open sky above. The top cap, drips
    # and structural end pilasters are visible from across the estate.
    cuts=[(-half,half)]
    if i==0:
        cuts=[(-half,-1.01),(1.01,half)]
        if gap:cuts=[(-half,-9.424),(-6.576,-1.01),(1.01,5.576),(8.424,half)]
    else:
        cuts=[(-half,-8.10),(-5.66,5.66),(8.10,half)]
        for u in (-6.88,6.88):
            b.box((7,'b9c5c2'),u,y+.107,edge-.068,2.44,.214,.144)
            j.box((7,'d9dbcd'),u,y+.228,edge-.079,2.44,.032,.192)
            collide(u,y+.122,edge-.069,2.44,.244,.176,0,'Guard')
            place(sight_grille(),tr((u,y,edge-.074),offset,yaw),yaw,
                  style=95,kind='Balustrade',bank='metal',limit=149)
    for a,z in cuts:
        if z-a<.04:continue
        u=(a+z)*.5
        b.box((7,'b9c5c2'),u,y+.398,edge-.068,z-a,.801,.144)
        j.box((7,'e1e0d4'),u,y+.823,edge-.079,z-a,.058,.223)
        collide(u,y+.429,edge-.069,z-a,.846,.176,0,'Guard')
    for s in (-1,1):
        # Final section of the first-floor undercroft gets a return.
        if gap:
            b.box(DADO,s*(half-.06),y+1.31,cut+1.83,.115,2.62,3.662)
        else:
            j.box((6,'958e83'),s*(half-.129),y+.272,cut+1.779,.037,.545,3.414)
    # Keep the main travel line and the door setbacks clear. Real service
    # boxes, mats and lamps are shared per floor, not separate draw calls.
    for s in (-1,1):
        rem=half-6.342
        rooms=max(1,int(rem/5.19))
        for k in range(rooms):
            u=s*(6.39+(k+.5)*rem/rooms)
            if gap and (abs(u+8)<3.63 or abs(u-7)<3.63):continue
            for a in (j,m):a.frame((u-s*1.22,y,cut))
            apartment(j,m,('747f76','93887a','7e7975','7f8982')[(k+i+(s==1))%4])
            for a in (j,m):a.frame((u+s*.984,y,cut))
            gallery_bay(j,m)
            for a in (j,m):a.frame()
            x=u-s*.315
            platework(j,x,y+H-.239,edge-1.604,1.05)
            # Pipe boot, outlet, floor grille, galvanized fixing bands.
            t=u+s*(rem/rooms*.5-.307)
            b.box(tint,t,y+H*.47,edge-.081,.207,H*.943,.191)
            j.rod((6,'d1d3c9'),(t,y+.018,edge-.253),(t,y+H-.146,edge-.253),.053,n=6)
            j.box((7,'a6a098'),t,y+.023,edge-.297,.301,.049,.294)
            m.box(DRAIN,t,y+.006,edge-.584,.264,.011,.207)
            for k2 in range(-2,3):m.box(STEEL,t+k2*.045,y+.014,edge-.584,.016,.007,.201,1)
            for h in (.23,2.213):m.rod(IRON,(t,y+h,edge-.253),(t,y+h+.043,edge-.253),.072,n=7)
        # House services at the centre are a different silhouette on each side.
        t=s*5.11
        j.rod((6,'babcb2'),(t,y+.035,edge-.22),(t,y+H-.093,edge-.22),.065,n=8)
        if i==0 and s==1:
            j.box((6,'808877'),t,y+.618,edge-.384,.753,1.209,.352)
            m.plate((10,'d2cfbb'),t,y+.847,edge-.597,.559,.083)
            for k in range(3):m.box(IRON,t,y+.359+k*.157,edge-.577,.56,.033,.049)
