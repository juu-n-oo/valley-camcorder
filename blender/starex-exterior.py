"""Exterior station surfaces traced from 43906 photos 1-6 and details 35-41."""
WHITE=(1,1,1)
BLACK=rgb(0x161b1c)
RUBBER=rgb(0x252c2d)
CLADDING=rgb(0x454c4b)
CHROME=rgb(0xbec9c9)
LEATHER=rgb(0x303536)
GLASS=rgb(0x748e91)
# Symmetric sections calibrated to the supplied FBX, faired against photos 1-6.
VAN_BODY=((-2.31,.68,1.06),(-2.22,.80,1.10),(-2.06,.87,1.13),(-1.70,.895,1.14),
(-1.0,.905,1.15),(-.2,.908,1.16),(.55,.900,1.19),(1.10,.885,1.28),
(1.48,.86,1.30),(1.82,.835,1.17),(2.11,.790,1.025),(2.23,.71,.985))
VAN_ROOF=((-2.25,1.75,.64),(-2.16,1.89,.71),(-1.92,1.955,.735),(-1.40,1.979,.74),
(-.65,1.985,.742),(0,1.970,.74),(.40,1.938,.73),(.66,1.885,.715),
(.90,1.765,.72),(1.15,1.575,.76),(1.48,1.30,.81))
VAN_WINDOWS={
"front":[(.292,1.230),(.297,1.775),(.370,1.820),(.640,1.807),(1.365,1.288),(1.335,1.224)],
"middle":[(-.970,1.215),(-.960,1.820),(.168,1.796),(.173,1.215)],
"rear":[(-2.090,1.218),(-2.027,1.790),(-1.075,1.825),(-1.056,1.215)]}

def rounded_loop(points,radius=.055,steps=6):
    """Corner fillets without Catmull overshoot along a straight gasket."""
    result=[]
    for i,p in enumerate(points):
        a=Vector(points[i-1]);b=Vector(p);c=Vector(points[(i+1)%len(points)])
        d=min(radius,(a-b).length*.26,(c-b).length*.26)
        start=b+(a-b).normalized()*d;end=b+(c-b).normalized()*d
        for j in range(steps+1):
            t=j/steps;result.append(tuple((1-t)**2*start+2*t*(1-t)*b+t*t*end))
    return result

def vp(key,at=(0,0,0),parent=None,anchors=None):
    name=asset("starex_"+key,"Starex")
    ASSETS[name]["vehicle"]={"at":at,"parent":"starex_"+parent if parent else None}
    ASSETS[name]["source"]={"kind":"photograph-built Blender mesh","references":"43906_1_img.jpg through 43906_41_img.jpg","model":"first-generation facelift Starex SVX"}
    if anchors:ASSETS[name]["anchors"]=anchors
    return name
def vw(z):return _profile(VAN_BODY,z,1)
def vb(z):return _profile(VAN_BODY,z,2)
def vr(z):return (_profile(VAN_ROOF,z,1),_profile(VAN_ROOF,z,2))
def arch(z):
    d=min(abs(z-a) for a in (-1.465,1.345))
    return .338+sqrt(max(0,.385**2-d*d)) if d<.385 else .252+.065*smooth(1.75,2.25,z)
def van_side(side,z,y,inset=0):
    width=vw(z);height,roof_width=vr(z)
    t=max(0,min(1,(y-1.08)/max(.1,height-1.08)))
    width-=.030*(1-max(0,min(1,(y-.25)/.83)))**2
    width-=.220*t+.080*t**4
    width+=.007*exp(-((y-1.05)/.038)**2)
    width-=.065*smooth(2.05,2.31,-z)
    return (side*(width-inset),y,z)
def van_top(z):
    return vr(z)[0]-.122 if z<1.48 else vb(z)
def window_loop(key):
    return rounded_loop(VAN_WINDOWS[key],.075 if key!="front" else .042,6)

def side_patch(name,side,lo,hi,holes=(),card=False):
    bottom=lambda z:max(.30,arch(z)) if card else arch(z)
    top=lambda z:van_top(z)-(.04 if card else 0)
    zs=[blend(lo,hi,i/56) for i in range(57)]
    outer=[(z,bottom(z)) for z in zs]+[(z,top(z)) for z in reversed(zs)]
    samples=[(z,blend(bottom(z),top(z),j/15)) for z in zs[1:-1] for j in range(1,15)]
    _perforated_surface(name,"carLeather" if card else "carPaint","Inner pressed door liner" if card else "Contoured van side with wheel-arch opening",
        outer,holes,samples,lambda z,y:van_side(side,z,y,.061 if card else 0),LEATHER if card else WHITE,flip=side<0 if card else side>0)
    if not card:
        # Dark lower moulding follows the wheel openings; no solid panel crosses a tire.
        rows=[]
        for z in zs:
            lower=arch(z)+.003
            rows.append([van_side(side,z,blend(lower,.66,t),-.012) for t in (0,.18,.4,.65,.85,1)] if lower<.66 else
                        [van_side(side,z,lower+.001*t,-.012) for t in (0,.18,.4,.65,.85,1)])
        rows_mesh(name,"plain","Charcoal lower cladding",rows,CLADDING,caps=False,ring=False)
        for y in (.365,.425,.485,.545):
            runs=[];run=[]
            for z in zs:
                if arch(z)+.018<y:run.append(van_side(side,z,y,-.019))
                elif run:
                    if len(run)>1:runs.append(run)
                    run=[]
            if len(run)>1:runs.append(run)
            for run in runs:_cord(name,"plain","Moulded horizontal cladding rib",run,.008,CLADDING,sides=5)
        for axle in (-1.465,1.345):
            if lo<axle+.385 and hi>axle-.385:
                a=max(lo,axle-.385);b=min(hi,axle+.385)
                points=[van_side(side,z,arch(z)+.006,-.007) for z in [blend(a,b,k/40) for k in range(41)]]
                _cord(name,"plain","Wheel arch lip",points,.009,CLADDING,sides=6)
def side_window(key,side,parent=None):
    loop=window_loop(key)
    suffix=("front_left" if side>0 else "front_right") if key=="front" else key+("_left" if side>0 else "_right")
    if key=="middle" and side<0:suffix="sliding_right"
    name=vp("glass_"+suffix,parent=parent)
    center=(sum(z for z,y in loop)/len(loop),sum(y for z,y in loop)/len(loop))
    glass=[(center[0]+(z-center[0])*.972,center[1]+(y-center[1])*.967) for z,y in loop]
    _perforated_surface(name,"carGlass","Separate tinted passenger pane",glass,[],[(z,y) for z in [blend(min(p[0] for p in glass),max(p[0] for p in glass),k/12) for k in range(1,12)] for y in [1.27,1.38,1.49,1.60,1.71]],lambda z,y:van_side(side,z,y,.009),GLASS,flip=side>0)
    return name
def gasket(name,key,side):
    loop=window_loop(key)
    _cord(name,"plain","Black window weatherstrip",[van_side(side,z,y,-.006) for z,y in loop],.014,BLACK,closed=True,sides=6)
    _cord(name,"carLeather","Inner glass channel",[van_side(side,z,y,.043) for z,y in loop],.012,BLACK,closed=True,sides=6)
def side_hardware(name,side,z,sliding=False):
    # Exterior oval cup and horizontal pull.
    x=vw(z)+.008
    _pill(name,"plain","Exterior handle recess",(side*x,1.033,z),.115,.070,.014,CLADDING,"x",.65)
    _pill(name,"carPaint","Body coloured door pull",(side*(x+.014),1.046,z),.094,.023,.025,WHITE,"x",.55)
    lathe(name,"carMetal","Key cylinder",[(-.002,.009,.009),(.003,.009,.009)],CHROME,16,(side*(x+.023),1.016,z+.033),"x")
    # Upper release, wood armrest and door pocket on the inner side.
    release_z=z+(.18 if sliding else .62)
    _pill(name,"carLeather","Inner release recess",(side*.823,1.087,release_z),.143,.074,.022,BLACK,"x",.6)
    _cord(name,"carMetal","Inner door release lever",[(side*.807,1.081,release_z-.045),(side*.801,1.072,release_z-.035),(side*.801,1.072,release_z+.041)],.006,CHROME,sides=6)
    wood_z=z+.28
    _pill(name,"carWood","Elliptical wood armrest",(side*.805,.895,wood_z),.64,.095,.055,rgb(0x8d4930),"x",.55)
    _pill(name,"carLeather","Armrest pull cup",(side*.771,.903,wood_z+.07),.145,.039,.020,BLACK,"x",.45)
    for k in range(2 if sliding else 4):
        box(name,"carLeather","Window and lock switch",(side*.765,.917,wood_z-.035-k*.035),(.016,.014,.025),BLACK,.003)
    _pill(name,"carLeather","Lower door storage pocket",(side*.806,.52,z+.33),.60,.145,.058,BLACK,"x",.55)
    _pill(name,"carLeather","Door speaker",(side*.801,.55,z+.68),.23,.18,.016,BLACK,"x",.8)
    for dz in range(8):
        zz=z+.60+dz*.024
        _cord(name,"plain","Speaker grille rib",[(side*.790,.50,zz),(side*.789,.59,zz)],.0016,RUBBER,sides=4)
def front_door(side):
    suffix="front_left" if side>0 else "front_right"
    hinge=(side*.881,1.10,1.424)
    lock_world=(side*.837,1.19,.305)
    local=lambda p:tuple(a-b for a,b in zip(p,hinge))
    name=vp("door_"+suffix,hinge,anchors={"hinge":hinge,"pull":local((side*.93,1.043,.404)),"release":local((side*.801,1.078,1.024)),
        "lock":local(lock_world),"center":local((side*.88,.93,.84))})
    loop=window_loop("front")
    side_patch(name,side,.226,1.427,[loop]);side_patch(name,side,.242,1.418,[loop],card=True)
    gasket(name,"front",side);side_hardware(name,side,.404)
    # The black triangular forward light is separated by its upright glazing rail.
    _cord(name,"plain","Front quarter-light mullion",[van_side(side,1.17,1.198,-.01),van_side(side,1.17,1.36,-.01)],.011,BLACK)
    side_window("front",side,"door_"+suffix)
    mirror=vp("mirror_"+suffix,hinge,parent="door_"+suffix)
    for y in (1.205,1.425):
        _cord(mirror,"plain","Large mirror support",[(side*.874,y,1.29),(side*.99,y,1.25),(side*1.075,y,1.22)],.017,BLACK)
    _pill(mirror,"plain","Black van mirror housing",(side*1.071,1.317,1.202),.24,.31,.135,BLACK,"z",.45)
    glass=vp("mirror_glass_"+suffix,hinge,parent="door_"+suffix)
    _pill(glass,"carMetal","Mirror reflector",(side*1.071,1.317,1.129),.208,.273,.004,rgb(0x91afb0),"z",.40)
def windshield_surface(u,v,depth=0):
    a=2*u-1
    z=blend(1.475,.662,v)+.035*(1-a*a)
    y=blend(1.295,1.838,v)+.030*(1-a*a)
    w=blend(.810,.704,v)
    return (a*w,y+depth*.55,z+depth*.84)

def front_and_roof():
    name=vp("roof")
    rows=[]
    for i in range(100):
        z=blend(-2.17,.663,i/99);height,width=vr(z)
        side_width=abs(van_side(1,z,van_top(z))[0])
        rows.append([(side_width*a,height+.004-.126*abs(a)**3.6,z)
                     for a in [2*j/36-1 for j in range(37)]])
    rows_mesh(name,"carPaint","Long gently crowned van roof",rows,WHITE,caps=False,ring=False)
    rows_mesh(name,"carLeather","Grey headliner",
        [[(x,y-.043,z) for x,y,z in row] for row in rows],rgb(0xa8aca4),
        caps=False,ring=False,consistent=False)
    for side in (-1,1):
        _cord(name,"plain","Roof drip channel",
            [(side*abs(van_side(1,z,van_top(z))[0]),van_top(z)+.012,z)
             for z in [blend(-2.10,.58,k/65) for k in range(66)]],.007,RUBBER)
        for x in (.25,.46):
            _cord(name,"carPaint","Shallow roof pressing",
                [(side*x,vr(z)[0]+.005-.126*(x/max(.1,abs(van_side(1,z,van_top(z))[0])))**3.6,z)
                 for z in [blend(-1.95,.28,k/50) for k in range(51)]],.0035,WHITE,sides=5)

    wind=vp("windshield")
    _panel(wind,"carGlass","Broad curved windshield",36,18,lambda u,v:windshield_surface(.014+.972*u,.017+.965*v),GLASS)
    frame=vp("windscreen_frame")
    loop=_panel_border(36,18)
    _cord(frame,"plain","Windscreen seal",[windshield_surface(u,v) for u,v in loop],.013,BLACK,closed=True,sides=6)
    _cord(frame,"carPaint","Broad A-pillar stamping",[windshield_surface(0,v,-.01) for v in _range(30)],.035,WHITE)
    _cord(frame,"carPaint","Broad A-pillar stamping",[windshield_surface(1,v,-.01) for v in _range(30)],.035,WHITE)
    _cord(frame,"carPaint","Header stamping",[windshield_surface(u,1,-.01) for u in _range(40)],.034,WHITE)
    _cord(frame,"carLeather","Windscreen inner header",[windshield_surface(u,1,-.04) for u in _range(40)],.025,rgb(0xa8aca4))
    for side in (-1,1):
        _cord(frame,"carLeather","Grey inner A-pillar",[(side*.788,1.28,1.43),(side*.739,1.56,1.03),(side*.682,1.80,.66)],.027,rgb(0xa8aca4))
        _cord(frame,"carLeather","A-pillar grab handle",[(side*.75,1.36,1.31),(side*.72,1.42,1.20),(side*.72,1.55,1.07),(side*.75,1.61,.99)],.013,rgb(0xb8bbb2),sides=8)
    wipers=vp("wipers")
    for x in (-.42,.38):
        def glass_point(xx,v=.025):
            return windshield_surface(.5+xx/(2*.81),v,.013)
        _cord(wipers,"plain","Wiper arm",
            [glass_point(x,0),glass_point(x-.08,.018),glass_point(x-.21,.030)],.006,BLACK)
        _cord(wipers,"plain","Wiper blade",
            [glass_point(max(-.76,x-.43),.040),glass_point(min(.75,x+.03),.040)],.009,BLACK)

def hood_surface(u,v):
    a=2*u-1;x=a*blend(.807,.780,v)
    z=blend(1.485,2.235-.10*a*a,v)
    y=blend(1.295,1.075,v)+.028*(1-a*a)+.024*sin(pi*v)
    y+=.010*exp(-((abs(a)-.71)/.12)**2)*sin(pi*v)
    return (x,y,z)
def van_front(x,y,d=0):
    z=2.352-.038*((y-.57)/.31)**2-.040*smooth(.81,1.08,y)
    z-=(.160-.075*smooth(.82,1.06,y))*(abs(x)/.915)**2
    return x,y,z+d
def van_rear(x,y,d=0):
    return (x,y,-2.324+.14*max(0,(y-1.16)/.77)+.230*(abs(x)/.91)**4-d)

def lids():
    at=(0,1.305,1.477)
    local=lambda p:tuple(a-b for a,b in zip(p,at))
    name=vp("hood",at,anchors={"hinge":at,"pull":local((0,.989,2.227))})
    _panel(name,"carPaint","Sloping short bonnet",40,24,hood_surface,WHITE,flip=True)
    _panel(name,"plain","Bonnet underside",24,16,lambda u,v:_add(hood_surface(.04+.92*u,.04+.92*v),(0,-.027,0)),CLADDING)
    # Offset scoop with continuous curved cheeks and an actual recessed mouth.
    scoop_x=.235;rows=[]
    for z,width,rise in [(1.61,.135,.003),(1.69,.202,.032),(1.82,.223,.070),(1.965,.204,.073)]:
        v=(z-1.485)/.750
        rows.append([(scoop_x+x,hood_surface(((scoop_x+x)/.807+1)/2,v)[1]+rise*(1-.21*(abs(x)/width)**3),z)
                     for x in [blend(-width,width,j/18) for j in range(19)]])
    rows_mesh(name,"carPaint","Intercooler scoop crown",rows,WHITE,caps=False,ring=False)
    for side in (-1,1):
        rows_mesh(name,"carPaint","Scoop cheek",
            [[row[0 if side<0 else -1],_add(row[0 if side<0 else -1],(0,-(.003+i*.023),0))]
             for i,row in enumerate(rows)],WHITE,caps=False,ring=False)
    mouth_y=hood_surface((scoop_x/.807+1)/2,(1.965-1.485)/.750)[1]+.036
    _pill(name,"plain","Open scoop intake",(scoop_x,mouth_y,1.965),.382,.056,.018,BLACK,"z",.4)
    _cord(name,"carPaint","Scoop mouth lip",
        [(scoop_x-.20,mouth_y-.025,1.97),(scoop_x-.208,mouth_y+.028,1.965),
         (scoop_x,mouth_y+.039,1.965),(scoop_x+.208,mouth_y+.028,1.965),
         (scoop_x+.20,mouth_y-.025,1.97)],.007,WHITE)

    # Rear liftgate glazing follows the tail's slight tumblehome.
    at=(0,1.916,-2.169)
    local=lambda p:tuple(a-b for a,b in zip(p,at))
    tail=vp("tailgate",at,anchors={"hinge":at,"pull":local((0,.822,-2.341))})
    rear=van_rear
    outer=rounded_loop([(-.77,.43),(.77,.43),(.804,.56),(.748,1.68),(.680,1.847),(.57,1.891),(-.57,1.891),(-.680,1.847),(-.748,1.68),(-.804,.56)],.050,6)
    hole=rounded_loop([(-.714,1.238),(.714,1.238),(.746,1.319),(.660,1.742),(.573,1.802),(-.573,1.802),(-.660,1.742),(-.746,1.319)],.055,6)
    samples=[(x,y) for x in [blend(-.79,.79,i/30) for i in range(31)] for y in [blend(.45,1.91,j/32) for j in range(33)]]
    _perforated_surface(tail,"carPaint","Liftgate stamping with open rear glass",outer,[hole],samples,lambda x,y:rear(x,y),WHITE,flip=True)
    _perforated_surface(tail,"carLeather","Liftgate interior card",outer,[hole],samples,lambda x,y:rear(x,y,-.042),LEATHER)
    _cord(tail,"plain","Liftgate glass gasket",[rear(x,y,.006) for x,y in hole],.014,BLACK,closed=True)
    glass=vp("glass_tailgate",at,parent="tailgate")
    _perforated_surface(glass,"carGlass","Separate rear liftgate window",hole,[],[(x,y) for x in [blend(-.71,.71,k/28) for k in range(1,28)] for y in [blend(1.25,1.79,k/18) for k in range(1,18)]],lambda x,y:rear(x*.983,1.54+(y-1.54)*.976,-.002),GLASS,flip=True)
    _pill(tail,"carPaint","Rear roof spoiler",(0,1.927,-2.185),1.45,.085,.25,WHITE,"z",.45)
    _pill(tail,"carLens","High mounted brake light",(0,1.952,-2.315),.64,.028,.013,rgb(0xa82722),"z",.48)
    _cord(tail,"plain","Rear wiper",[(.30,1.214,-2.340),(.06,1.35,-2.307),(-.33,1.52,-2.277)],.009,BLACK)
    _cord(tail,"plain","Rear wiper blade",[(-.55,1.55,-2.275),(.15,1.38,-2.305)],.012,BLACK)
    _pill(tail,"plain","Rear registration inset",(0,.694,-2.331),.47,.25,.015,CLADDING,"z",.30)
    _pill(tail,"carMetal","Chrome STAREX liftgate garnish",(0,.857,-2.346),.83,.065,.019,CHROME,"z",.35)
    _letter(tail,"plain","S T A R E X",(0,.839,-2.359),.029,BLACK,right=(-1,0,0),rise=.0002)
    _badge(tail,(0,1.082,-2.334),.105,"z",CHROME,reverse=True)
    _letter(tail,"carMetal","SVX",(.635,.78,-2.327),.044,CHROME,right=(-1,0,0))
    ASSETS[tail]["anchors"]["plate"]=local((0,.694,-2.346))
def fascia():
    body=vp("body",anchors={"plate_front":(0,.477,2.382),"wheel_front_left":(.81,.338,1.345),"wheel_rear_left":(.81,.338,-1.465)})
    ASSETS[body]["dimensions"]={"length":4.71,"bodyWidth":1.82,"height":1.985,"wheelbase":2.81}
    for side in (-1,1):
        for lo,hi,keys in [(-2.125,-1.018,["rear"]),(-1.014,.220,["middle"])]:
            if side<0 and keys==["middle"]:continue
            side_patch(body,side,lo,hi,[window_loop(key) for key in keys])
            for key in keys:gasket(body,key,side);side_window(key,side)
        side_patch(body,side,1.432,2.18)
        _cord(body,"carPaint","Door sill",[(side*.90,.272,-1.07),(side*.90,.272,.86)],.024,WHITE)
        # Fixed sliding rail, rear quarter marker and left fuel flap.
        _cord(body,"plain","Sliding door guide rail",[(side*.921,1.10,-.90),(side*.921,1.10,-2.11)],.008,BLACK)
        if side>0:
            _pill(body,"carPaint","Fuel flap",(side*.922,.914,-1.25),.145,.162,.009,WHITE,"x",.30)
        _pill(body,"carLens","Amber side repeater",(side*.899,1.015,1.57),.050,.024,.010,rgb(0xc86d21),"x")
        # The gold and charcoal SVX motif from the photographed front doors is on the door, below.
    front=van_front
    # Four broad tapered openings and recessed honeycomb (detail photograph 38).
    holes=[]
    for x in (-.462,-.154,.154,.462):
        holes.append(rounded_loop([(x-.139,.575),(x-.111,.753),(x+.139,.753),(x+.114,.575)],.028,5))
    outer=rounded_loop([(-.78,.295),(.78,.295),(.888,.41),(.895,.79),(.825,.886),
                        (-.825,.886),(-.895,.79),(-.888,.41)],.065,7)
    samples=[(x,y) for x in [blend(-.89,.89,i/66) for i in range(67)]
             for y in [blend(.3,.886,j/26) for j in range(27)]]
    _perforated_surface(body,"plain","Rounded charcoal bumper with four vent openings",outer,holes,samples,front,CLADDING)
    for hole in holes:
        _cord(body,"plain","Intake rolled lip",[front(x,y,.002) for x,y in hole],.008,CLADDING,closed=True)
        _perforated_surface(body,"plain","Recessed bumper vent",hole,[],[],
                             lambda x,y:front(x,y,-.041),BLACK)
    for j in range(8):
        y=.586+j*.020
        for k in range(56):
            x=-.592+k*.021+(j%2)*.0105
            if any(min(p[0] for p in h)+.014<x<max(p[0] for p in h)-.014 for h in holes):
                loop=[front(x+.011*cos(tau*i/6),y+.010*sin(tau*i/6),-.031) for i in range(6)]
                _cord(body,"plain","Lower intake honeycomb",loop,.0008,RUBBER,sides=3,closed=True)

    for side in (-1,1):
        _panel(body,"carPaint","Bonnet edge fender shoulder",8,32,
            lambda u,v,side=side:_lerp(hood_surface(0 if side<0 else 1,v),van_side(side,blend(1.485,2.235,v),vb(blend(1.485,2.235,v))),u),WHITE,flip=side>0)
    # Wrap the sculpted bumper into the front quarter instead of leaving a sheet edge.
    for side in (-1,1):
        def corner(u,v,side=side):
            y=.32+.58*v
            w=.90-.06*abs((y-.61)/.30)**4
            a=front(side*w,y)
            b=van_side(side,1.80,.32+.34*v,-.012)
            p=_lerp(a,b,u)
            return (p[0]+side*.016*sin(pi*u),p[1],p[2])
        _panel(body,"plain","Rounded front bumper corner return",18,16,corner,CLADDING,flip=side<0)
    # Upper front wall has true apertures for the slatted grille and lamp units.
    grille=rounded_loop([(-.445,.875),(.445,.875),(.505,1.015),(-.505,1.015)],.025,6)
    lamp_right=rounded_loop([(.510,.885),(.839,.909),(.868,1.060),(.575,1.036)],.017,5)
    lamp_left=[(-x,y) for x,y in reversed(lamp_right)]
    _perforated_surface(body,"carPaint","Front grille and lamp stamping",[(-.88,.867),(.88,.867),(.88,1.062)]+[hood_surface(u,1)[:2] for u in reversed(list(_range(33)))]+[(-.88,1.062)],
        [grille,lamp_right,lamp_left],[],lambda x,y:front(x,y,.001),WHITE)
    _cord(body,"carMetal","Chrome grille surround",[front(x,y,.010) for x,y in grille],.014,CHROME,closed=True)
    _perforated_surface(body,"plain","Dark grille cavity",grille,[],[],lambda x,y:front(x,y,-.016),BLACK)
    for i in range(13):
        x=blend(-.447,.447,i/12)
        _cord(body,"carMetal","Vertical chrome grille blade",[front(x*.94,.890,.018),front(x,1.005,.020)],.009,CHROME,sides=6)
    _badge(body,van_front(0,.945,.029),.120,"z",CHROME)
    # Rear bumper and tailgate aperture frame.
    _pill(body,"plain","Rear charcoal bumper",(0,.345,-2.285),1.75,.20,.24,CLADDING,"z",.33)
    for side in (-1,1):
        _pill(body,"carLens","Rear bumper reflector",(side*.65,.343,-2.418),.15,.037,.006,rgb(0x8d2926),"z",.48)
    # Broad curved corner returns close the shell around the moving liftgate.
    for side in (-1,1):
        def quarter(u,v,side=side):
            y=blend(.44,1.855,v)
            a=van_side(side,-2.125,y)
            edge=_profile(((.44,.77),(.56,.804),(1.24,.80),(1.68,.748),(1.847,.680)),y,1)
            b=van_rear(side*edge,y,-.008)
            t=u*u*(3-2*u)
            return (blend(a[0],b[0],t)+side*.018*sin(pi*u),y,blend(a[2],b[2],u))
        _panel(body,"carPaint","Rounded rear quarter return",18,44,quarter,WHITE,flip=side<0)
    outline=rounded_loop([(-.77,.43),(.77,.43),(.804,.56),(.748,1.68),
        (.680,1.847),(.57,1.891),(-.57,1.891),(-.680,1.847),(-.748,1.68),(-.804,.56)],.050,6)
    _cord(body,"plain","Liftgate aperture weatherstrip",
        [van_rear(x*1.009,y,-.006) for x,y in outline],.008,BLACK,closed=True)
    box(body,"plain","Engine bay firewall",(0,.855,1.426),(1.61,.745,.036),BLACK,.012)
    box(body,"plain","Cabin floor pan",(0,.309,-.30),(1.65,.082,3.39),CLADDING,.035)
    for side in (-1,1):
        _cord(body,"plain","Chassis rail",[(side*.53,.25,-2.0),(side*.53,.25,1.70)],.045,BLACK,sides=6)
    _cord(body,"carMetal","Exhaust outlet",[(.58,.23,-1.94),(.58,.22,-2.38)],.027,rgb(0x727d78),sides=12)
    for z in (-1.465,1.345):
        _cord(body,"plain","Suspension axle",[(-.81,.31,z),(.81,.31,z)],.042,BLACK)
def sliding_door():
    pivot=(-.907,1.10,.211)
    local=lambda p:tuple(a-b for a,b in zip(p,pivot))
    name=vp("door_sliding_right",pivot,anchors={"hinge":pivot,"pull":local((-.941,1.04,-.056)),
        "release":local((-.801,1.076,.125)),"lock":local((-.837,1.19,-.10)),"center":local((-.90,.97,-.39))})
    hole=window_loop("middle")
    side_patch(name,-1,-1.014,.219,[hole]);side_patch(name,-1,-1.004,.210,[hole],card=True)
    gasket(name,"middle",-1);side_hardware(name,-1,-.056,sliding=True)
    side_window("middle",-1,"door_sliding_right")
def clip_loop(points,axis,limit,greater):
    result=[]
    for a,b in zip(points,points[1:]+points[:1]):
        ka=(a[axis]>=limit) if greater else (a[axis]<=limit)
        kb=(b[axis]>=limit) if greater else (b[axis]<=limit)
        if ka:result.append(a)
        if ka!=kb:
            t=(limit-a[axis])/(b[axis]-a[axis])
            result.append(tuple(blend(x,y,t) for x,y in zip(a,b)))
    return result

def lamps():
    for side in (-1,1):
        suffix="left" if side>0 else "right"
        outline=rounded_loop([(-.178,-.083),(.151,-.059),(.180,.092),(-.113,.068)],.017,6)
        def project(x,y,d=0):
            return van_front(side*(.688+x),.968+y,d)
        socket=vp("lamp_socket_front_"+suffix)
        _bezel(socket,"plain","Headlamp perimeter rubber",outline,project,[(1.025,-.005),(1.02,.004)],BLACK,True)
        _bezel(socket,"carMetal","Headlamp chrome reflector",outline,project,[(.99,-.011),(.94,.002)],CHROME,True)
        for dx,radius in ((-.087,.061),(.026,.050)):
            p=project(dx,0,.004)
            lathe(socket,"carMetal","Parabolic headlamp bowl",
                [(-.022,radius*.54,radius*.70),(-.012,radius*.87,radius*.93),(.003,radius,radius)],
                CHROME,28,p,"z",caps=False)
            _pill(socket,"carLens","Headlamp bulb",project(dx,0,.014),.022,.022,.009,rgb(0xf1ede0),"z",1)
            for i in range(12):
                a=tau*i/12
                _cord(socket,"carMetal","Reflector radial facet",
                    [project(dx+.028*cos(a),.028*sin(a),.002),
                     project(dx+radius*.94*cos(a),radius*.91*sin(a),.008)],
                    .0018,rgb(0xe1e5df),sides=4)
        _pill(socket,"carLens","Amber corner indicator",project(.136,.016,.012),.047,.123,.014,rgb(0xd57b28),"z",.6)
        cover=vp("lamp_front_"+suffix)
        # Optic slot is opaque in the game; reproduce the individual reflector highlights.
        def optic(point):
            x=(abs(point[0])-.688);y=point[1]-.968
            if x>.105:return rgb(0xc68542)
            v=.72+.18*cos((x+.07)*95)*cos(y*48)+.07*sin((x-y)*145)
            return (min(.98,v*.99),min(.98,v*1.02),min(.98,v*1.035))
        grid=[(x,y) for x in [blend(-.17,.17,k/24) for k in range(25)]
              for y in [blend(-.077,.08,k/12) for k in range(13)]]
        _perforated_surface(cover,"carLens","Clear headlamp outer cover",outline,[],grid,
            lambda x,y:project(x,y,.018+.009*(1-(x/.19)**2)),optic,flip=side<0)
        for j in range(22):
            dx=blend(-.159,.151,j/21)
            _cord(cover,"carLens","Headlamp optical flute",
                [project(dx,-.046,.029),project(dx,.056,.029)],.00085,rgb(0xe4e7dd),sides=3)
        fog=vp("fog_socket_"+suffix);p=van_front(side*.738,.538,.006)
        _pill(fog,"plain","Round fog lamp recess",p,.238,.238,.036,BLACK,"z",1)
        lathe(fog,"carMetal","Fog reflector",
              [(-.012,.083,.083),(.010,.092,.092),(.024,.080,.080)],CHROME,40,p,"z",caps=False)
        fogglass=vp("fog_glass_"+suffix)
        _pill(fogglass,"carLens","Round clear fog lens",_add(p,(0,0,.028)),.163,.163,.008,rgb(0xbfc9c4),"z",1)
        for dx in (-.049,-.024,0,.024,.049):
            h=sqrt(.075**2-dx*dx)
            _cord(fogglass,"carLens","Fog lens flute",
                  [_add(p,(dx,-h,.035)),_add(p,(dx,h,.035))],.001,rgb(0xe1e5da),sides=3)
        # Continuous oval split at the liftgate seam instead of disconnected capsules.
        cluster=[(.664+.194*cos(tau*i/64),1.080+.112*sin(tau*i/64)) for i in range(64)]
        for moving in (False,True):
            at=(0,1.916,-2.169) if moving else (0,0,0)
            parent="tailgate" if moving else None
            key=("tail_inner_" if moving else "tail_outer_")+suffix
            half=clip_loop(cluster,0,.758 if moving else .764,not moving)
            half=[(side*x,y) for x,y in half]
            socket=vp("socket_"+key,at,parent)
            _perforated_surface(socket,"plain","Rear oval lamp seat",half,[],[],
                lambda x,y:van_rear(x,y,.010),BLACK,flip=True)
            glass=vp("glass_"+key,at,parent)
            for red in (True,False):
                outline=clip_loop(half,1,1.098,not red)
                _perforated_surface(glass,"carLens","Red rear brake lens" if red else "Clear rear indicator lens",
                    outline,[],[],lambda x,y:van_rear(x,y,.038),
                    rgb(0xa72e29) if red else rgb(0xc3cac4),flip=True)
            for y in (1.005,1.023,1.041,1.059,1.077,1.118,1.136,1.154):
                xs=[x for x,yy in half if abs(yy-y)<.023]
                if len(xs)>1:
                    a,b=min(xs),max(xs)
                    _cord(glass,"carLens","Rear lens prism flute",
                        [van_rear(blend(a,b,k/12),y,.040) for k in range(13)],.0017,
                        rgb(0xd85b46) if y<1.098 else rgb(0xe7e6d8),sides=4)

def wheels():
    tire=vp("tire")
    profile=[(-.108,.238,.238),(-.115,.280,.280),(-.101,.321,.321),(-.071,.337,.337),(.071,.337,.337),(.101,.321,.321),(.115,.280,.280),(.108,.238,.238)]
    lathe(tire,"carTire","Rounded tire casing",profile,BLACK,72,axis="x",caps=False)
    for x in (-.065,-.021,.021,.065):
        lathe(tire,"carTire","Circumferential tire groove",[(x-.002,.337,.337),(x,.334,.334),(x+.002,.337,.337)],RUBBER,72,axis="x",caps=False)
    for i in range(64):
        a=tau*i/64
        for side in (-1,1):
            _cord(tire,"carTire","Tread shoulder sipe",[(side*.043,.338*cos(a),.338*sin(a)),(side*.08,.338*cos(a+.022),.338*sin(a+.022))],.0017,RUBBER,sides=4)
    hub=vp("hub")
    lathe(hub,"carMetal","Silver rim lip",[(.104,.238,.238),(.123,.235,.235),(.129,.224,.224),(.112,.216,.216),(.085,.212,.212)],CHROME,64,axis="x",caps=False)
    lathe(hub,"plain","Dark brake and steel wheel",[(.076,.215,.215),(.096,.215,.215)],CLADDING,48,axis="x")
    lathe(hub,"carMetal","Rounded hubcap center",[(.095,.082,.082),(.136,.086,.086),(.144,.063,.063)],CHROME,40,axis="x")
    for i in range(5):
        a=tau*i/5
        # Five broad swept spokes leave five real rounded triangular vent openings.
        outline=[(.058,-.042),(.128,-.040),(.226,-.029),(.227,.033),(.143,.039),(.077,.051)]
        rows=[]
        for depth,scale in ((.106,.94),(.129,1),(.138,.90)):
            rows.append([(depth,(r*cos(a)-t*sin(a))*scale,(r*sin(a)+t*cos(a))*scale) for r,t in outline])
        rows_mesh(hub,"carMetal","Five-spoke silver hubcap",rows,CHROME)
        b=a+pi/5
        center=(.147,.055*cos(b),.055*sin(b))
        lathe(hub,"plain","Lug recess",[(-.001,.015,.015),(.003,.014,.014)],BLACK,16,center,"x")
        lathe(hub,"carMetal","Five wheel nuts",[(.004,.008,.008),(.009,.008,.008)],CHROME,6,center,"x")
    _badge(hub,(.149,0,0),.052,"x",CHROME)
def build_starex_exterior():
    fascia();front_and_roof();lids()
    front_door(1);front_door(-1);sliding_door();lamps();wheels()
    lock=vp("lock",anchors={"touch":(0,.024,0),"normal":(0,1,0)})
    _pill(lock,"carLeather","Black protruding window-sill lock tab",(0,.018,0),.024,.044,.015,BLACK,"z",.43)
    for side in (-1,1):
        name="starex_door_front_"+("left" if side>0 else "right")
        # Starex's original diagonal SVX decal, not an unrelated generic van badge.
        mesh(name,"plain","Charcoal diagonal door motif",[van_side(side,z,y,-.012) for z,y in ((.97,.91),(.56,1.145),(.40,1.145),(.82,.86))],[(0,1,2,3)],BLACK,soft=False)
        mesh(name,"carLens","Gold SVX diamond",[van_side(side,z,y,-.014) for z,y in ((.99,1.02),(.89,1.18),(.70,1.09),(.81,.925))],[(0,1,2,3)],rgb(0xc5a15e),soft=False)
        _letter(name,"plain","TURBO INTERCOOLER",(side*.928,.747,.78),.024,BLACK,right=(0,0,side),rise=.0002,width=.85)
