"""Exterior station surfaces traced from 43906 photos 1-6 and details 35-41."""
WHITE=(1,1,1)
BLACK=rgb(0x161b1c)
RUBBER=rgb(0x252c2d)
CLADDING=rgb(0x454c4b)
CHROME=rgb(0xbec9c9)
LEATHER=rgb(0x303536)
GLASS=rgb(0x748e91)
VAN_BODY=((-2.31,.78,1.06),(-2.18,.88,1.10),(-1.9,.91,1.11),(-1.3,.91,1.11),(-.5,.91,1.12),(.35,.91,1.14),(1.1,.90,1.18),(1.48,.885,1.21),(1.88,.89,1.13),(2.20,.88,1.067),(2.30,.80,1.057))
VAN_ROOF=((-2.25,1.82,.79),(-2.14,1.94,.80),(-1.88,1.975,.80),(-1.1,1.985,.80),(-.2,1.98,.80),(.45,1.95,.80),(.70,1.88,.80),(1.03,1.59,.82),(1.43,1.22,.86))
VAN_WINDOWS={
"front":[(.275,1.195),(.282,1.794),(.36,1.855),(.685,1.84),(1.327,1.228),(1.30,1.178),(.36,1.178)],
"middle":[(-.962,1.182),(-.972,1.793),(-.908,1.874),(.10,1.855),(.177,1.793),(.174,1.188),(.11,1.164),(-.89,1.164)],
"rear":[(-2.119,1.193),(-2.058,1.77),(-1.99,1.858),(-1.13,1.879),(-1.052,1.798),(-1.052,1.187),(-1.12,1.165),(-2.04,1.169)]}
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
    d=min(abs(z-a) for a in (-1.55,1.26))
    return .338+sqrt(max(0,.385**2-d*d)) if d<.385 else .252+.065*smooth(1.75,2.25,z)
def van_side(side,z,y,inset=0):
    width=vw(z)
    if y>1.12:
        roof,top=vr(z);t=max(0,min(1,(y-1.12)/max(.02,roof-1.12)))
        width=blend(width,top,t)-.008*sin(pi*t)
    else:
        t=max(0,min(1,(y-.25)/.88))
        width-=.032*(1-t)**2
        width+=.006*exp(-((y-.98)/.035)**2)
    return (side*(width-inset),y,z)
def van_top(z):return vr(z)[0]-.035 if z<1.43 else vb(z)
def window_loop(key):
    # Catmull fillets retain the broad, almost rectangular quarter lights.
    return _outline(VAN_WINDOWS[key],3)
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
        for axle in (-1.55,1.26):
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
    _perforated_surface(name,"carGlass","Separate tinted passenger pane",glass,[],[],lambda z,y:van_side(side,z,y,.007),GLASS,flip=side>0)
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
    z=blend(1.426,.705,v)+.027*(1-a*a)
    y=blend(1.242,1.855,v)+.016*(1-a*a)
    w=blend(.838,.767,v)
    return (a*w,y+depth*.55,z+depth*.84)
def front_and_roof():
    name=vp("roof")
    rows=[]
    for i in range(90):
        z=blend(-2.20,.702,i/89);height,width=vr(z)
        rows.append([(width*a,height-.034*abs(a)**8+.018*(1-a*a),z) for a in [2*j/24-1 for j in range(25)]])
    rows_mesh(name,"carPaint","Long gently crowned van roof",rows,WHITE,caps=False,ring=False)
    rows_mesh(name,"carLeather","Grey headliner", [[(x,y-.043,z) for x,y,z in row] for row in rows],rgb(0xa8aca4),caps=False,ring=False,consistent=False)
    for side in (-1,1):
        _cord(name,"carPaint","Roof drip rail",[(side*(vr(z)[1]+.006),vr(z)[0]-.018,z) for z in [blend(-2.12,.64,k/55) for k in range(56)]],.014,WHITE)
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
        _cord(frame,"carLeather","Grey inner A-pillar",[(side*.808,1.27,1.40),(side*.772,1.57,1.02),(side*.738,1.84,.72)],.027,rgb(0xa8aca4))
        _cord(frame,"carLeather","A-pillar grab handle",[(side*.75,1.36,1.31),(side*.72,1.42,1.20),(side*.72,1.55,1.07),(side*.75,1.61,.99)],.013,rgb(0xb8bbb2),sides=8)
    wipers=vp("wipers")
    for x in (-.45,.35):
        _cord(wipers,"plain","Wiper arm",[(x,1.251,1.454),(x-.10,1.27,1.43),(x-.24,1.28,1.405)],.007,BLACK)
        _cord(wipers,"plain","Wiper blade",[(x-.49,1.286,1.40),(x+.03,1.286,1.40)],.010,BLACK)
def hood_surface(u,v):
    x=(2*u-1)*blend(.83,.78,v)
    z=blend(1.444,2.246,v)
    y=blend(1.223,1.057,v)+.016*(1-(x/.85)**2)+.012*sin(pi*v)
    return (x,y,z)
def lids():
    at=(0,1.235,1.436)
    local=lambda p:tuple(a-b for a,b in zip(p,at))
    name=vp("hood",at,anchors={"hinge":at,"pull":local((0,.989,2.227))})
    _panel(name,"carPaint","Sloping short bonnet",40,24,hood_surface,WHITE,flip=True)
    _panel(name,"plain","Bonnet underside",24,16,lambda u,v:_add(hood_surface(.04+.92*u,.04+.92*v),(0,-.027,0)),CLADDING)
    # Raised scoop with a real open mouth facing forward.
    rows=[]
    for z,width,rise in [(1.64,.14,.008),(1.71,.225,.05),(1.85,.246,.094),(1.993,.225,.091)]:
        v=(z-1.444)/.802
        rows.append([(x,hood_surface((x/.81+1)/2,v)[1]+rise*(1-.18*(abs(x)/width)**3),z) for x in [blend(-width,width,j/14) for j in range(15)]])
    rows_mesh(name,"carPaint","Intercooler scoop crown",rows,WHITE,caps=False,ring=False)
    for side in (-1,1):
        rows_mesh(name,"carPaint","Scoop cheek", [[row[0 if side<0 else -1],_add(row[0 if side<0 else -1],(0,-(.008+i*.025),0))] for i,row in enumerate(rows)],WHITE,caps=False,ring=False)
    mouth_y=hood_surface(.5,(1.995-1.444)/.802)[1]+.040
    _pill(name,"plain","Open scoop intake",(0,mouth_y,1.992),.421,.065,.014,BLACK,"z",.4)
    _cord(name,"carPaint","Scoop mouth lip",[(-.223,mouth_y-.026,2.0),(-.23,mouth_y+.035,1.993),(0,mouth_y+.049,1.993),(.23,mouth_y+.035,1.993),(.223,mouth_y-.026,2.0)],.009,WHITE)
    # Rear liftgate glazing follows the tail's slight tumblehome.
    at=(0,1.916,-2.169)
    local=lambda p:tuple(a-b for a,b in zip(p,at))
    tail=vp("tailgate",at,anchors={"hinge":at,"pull":local((0,.822,-2.341))})
    def rear(x,y,d=0):
        return (x,y,-2.324+.14*max(0,(y-1.16)/.77)-d+.022*(abs(x)/.82)**4)
    outer=_outline([(-.77,.43),(.77,.43),(.804,.56),(.810,1.68),(.764,1.877),(.64,1.921),(-.64,1.921),(-.764,1.877),(-.810,1.68),(-.804,.56)],3)
    hole=_outline([(-.714,1.238),(.714,1.238),(.746,1.319),(.709,1.772),(.638,1.832),(-.638,1.832),(-.709,1.772),(-.746,1.319)],3)
    samples=[(x,y) for x in [blend(-.79,.79,i/30) for i in range(31)] for y in [blend(.45,1.91,j/32) for j in range(33)]]
    _perforated_surface(tail,"carPaint","Liftgate stamping with open rear glass",outer,[hole],samples,lambda x,y:rear(x,y),WHITE,flip=True)
    _perforated_surface(tail,"carLeather","Liftgate interior card",outer,[hole],samples,lambda x,y:rear(x,y,-.042),LEATHER)
    _cord(tail,"plain","Liftgate glass gasket",[rear(x,y,.006) for x,y in hole],.014,BLACK,closed=True)
    glass=vp("glass_tailgate",at,parent="tailgate")
    _perforated_surface(glass,"carGlass","Separate rear liftgate window",hole,[],[],lambda x,y:rear(x*.983,1.54+(y-1.54)*.976,-.002),GLASS,flip=True)
    _pill(tail,"carPaint","Rear roof spoiler",(0,1.935,-2.195),1.56,.061,.22,WHITE,"z",.45)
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
    body=vp("body",anchors={"plate_front":(0,.477,2.382),"wheel_front_left":(.81,.338,1.26),"wheel_rear_left":(.81,.338,-1.55)})
    ASSETS[body]["dimensions"]={"length":4.71,"bodyWidth":1.84,"height":2.003,"wheelbase":2.81}
    for side in (-1,1):
        for lo,hi,keys in [(-2.255,-1.018,["rear"]),(-1.014,.220,["middle"])]:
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
    def front(x,y,d=0):return (x,y,2.326-.135*(abs(x)/.92)**3+d)
    # Four open lower bumper vents.
    holes=[]
    for x in (-.465,-.155,.155,.465):
        holes.append([(x+u,.665+v) for u,v in _elliptic(.264,.194,.42,24)])
    outer=[(x,y) for x,y in _outline([(-.83,.30),(.83,.30),(.917,.41),(.90,.80),(.81,.91),(-.81,.91),(-.90,.80),(-.917,.41)],3)]
    samples=[(x,y) for x in [blend(-.91,.91,i/55) for i in range(56)] for y in [blend(.3,.91,j/19) for j in range(20)]]
    _perforated_surface(body,"plain","Rounded charcoal bumper with four vent openings",outer,holes,samples,front,CLADDING)
    for hole in holes:
        _cord(body,"plain","Intake rolled lip",[front(x,y,.004) for x,y in hole],.010,CLADDING,closed=True)
        _perforated_surface(body,"plain","Recessed bumper vent",hole,[],[],lambda x,y:front(x,y,-.042),BLACK)
    for x in [blend(-.59,.59,i/25) for i in range(26)]:
        for y in (.60,.63,.66,.69,.72):
            _cord(body,"plain","Lower intake mesh",[(x-.015,y-.008,2.303),(x,y+.006,2.303),(x+.015,y-.008,2.303)],.0015,RUBBER,sides=4)
    for side in (-1,1):
        _panel(body,"carPaint","Bonnet edge fender shoulder",8,32,
            lambda u,v,side=side:_lerp(hood_surface(0 if side<0 else 1,v),van_side(side,blend(1.444,2.246,v),vb(blend(1.444,2.246,v))),u),WHITE,flip=side>0)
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
    grille=[(x,y) for x,y in _outline([(-.48,.877),(.48,.877),(.53,1.035),(-.53,1.035)],3)]
    lamp_right=[(.535,.888),(.831,.898),(.871,1.045),(.61,1.040)]
    lamp_left=[(-x,y) for x,y in reversed(lamp_right)]
    _perforated_surface(body,"carPaint","Front grille and lamp stamping",[(-.88,.867),(.88,.867),(.86,1.057),(-.86,1.057)],
        [grille,lamp_right,lamp_left],[],lambda x,y:front(x,y,.006),WHITE)
    _cord(body,"carMetal","Chrome grille surround",[front(x,y,.016) for x,y in grille],.014,CHROME,closed=True)
    _perforated_surface(body,"plain","Dark grille cavity",grille,[],[],lambda x,y:front(x,y,-.016),BLACK)
    for i in range(13):
        x=blend(-.447,.447,i/12)
        _cord(body,"carMetal","Vertical chrome grille blade",[front(x*.94,.894,.020),front(x,1.020,.025)],.009,CHROME,sides=6)
    _badge(body,(0,.95,2.367),.133,"z",CHROME)
    # Rear bumper and tailgate aperture frame.
    _pill(body,"plain","Rear charcoal bumper",(0,.345,-2.285),1.75,.20,.24,CLADDING,"z",.33)
    for side in (-1,1):
        _pill(body,"carLens","Rear bumper reflector",(side*.65,.343,-2.418),.15,.037,.006,rgb(0x8d2926),"z",.48)
        _cord(body,"carPaint","Fixed rear quarter pillar",[(side*.84,.46,-2.29),(side*.856,1.11,-2.27),(side*.82,1.71,-2.20),(side*.76,1.92,-2.16)],.052,WHITE,sides=10)
    _cord(body,"plain","Liftgate aperture weatherstrip",[(-.77,.45,-2.28),(-.80,1.77,-2.15),(0,1.90,-2.14),(.80,1.77,-2.15),(.77,.45,-2.28)],.012,BLACK)
    box(body,"plain","Engine bay firewall",(0,.855,1.426),(1.61,.745,.036),BLACK,.012)
    box(body,"plain","Cabin floor pan",(0,.309,-.30),(1.65,.082,3.39),CLADDING,.035)
    for side in (-1,1):
        _cord(body,"plain","Chassis rail",[(side*.53,.25,-2.0),(side*.53,.25,1.70)],.045,BLACK,sides=6)
    _cord(body,"carMetal","Exhaust outlet",[(.58,.23,-1.94),(.58,.22,-2.38)],.027,rgb(0x727d78),sides=12)
    for z in (-1.55,1.26):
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
def lamps():
    for side in (-1,1):
        suffix="left" if side>0 else "right"
        # Front headlamp is wide, thin and wraps around an amber outer indicator.
        def project(x,y,d=0):return (side*(.70+x),.967+y,2.32-.14*(abs(.70+x)/.92)**3+d)
        outline=_outline([(-.17,-.075),(.14,-.069),(.165,.079),(-.12,.080)],4)
        socket=vp("lamp_socket_front_"+suffix)
        _bezel(socket,"carMetal","Headlamp chrome reflector",outline,project,[(1,-.022),(.90,-.038)],CHROME,True)
        for dx in (-.085,.01):
            _pill(socket,"carMetal","Parabolic headlamp bowl",project(dx,0,-.014),.10,.104,.027,CHROME,"z")
            _pill(socket,"carLens","Headlamp bulb",project(dx,0,-.002),.018,.018,.008,rgb(0xd6ddc2),"z")
        _pill(socket,"carLens","Amber corner indicator",project(.119,0,.001),.055,.125,.010,rgb(0xd87526),"z",.4)
        cover=vp("lamp_front_"+suffix)
        _bezel(cover,"carLens","Clear headlamp outer cover",outline,project,[(.99,.003),(.98,.014)],rgb(0xb6cecd),True)
        for j in range(15):
            dx=blend(-.143,.14,j/14)
            _cord(cover,"carLens","Headlamp optical flute",[project(dx,-.057,.017),project(dx,.061,.017)],.0014,rgb(0xd6deda),sides=4)
        fog=vp("fog_socket_"+suffix)
        _pill(fog,"plain","Round fog lamp recess",(side*.732,.563,2.303),.225,.225,.036,BLACK)
        lathe(fog,"carMetal","Fog reflector",[(-.009,.079,.079),(.010,.087,.087),(.025,.074,.074)],CHROME,40,(side*.732,.563,2.31),"z")
        fogglass=vp("fog_glass_"+suffix)
        _pill(fogglass,"carLens","Round clear fog lens",(side*.732,.563,2.345),.156,.156,.007,rgb(0xcbdad1),"z",1)
        # Fixed outer and moving inner half of each horizontal rear cluster.
        for moving in (False,True):
            at=(0,1.916,-2.169) if moving else (0,0,0)
            parent="tailgate" if moving else None
            key=("tail_inner_" if moving else "tail_outer_")+suffix
            socket=vp("socket_"+key,at,parent)
            x=side*(.652 if moving else .824);w=.248 if moving else .163
            _pill(socket,"plain","Rear oval lamp seat",(x,1.075,-2.313),w,.213,.035,BLACK,"z",.68)
            glass=vp("glass_"+key,at,parent)
            _pill(glass,"carLens","Red rear brake lens",(x,1.026,-2.337),w*.94,.106,.014,rgb(0x9b221e),"z",.60)
            _pill(glass,"carLens","Clear rear indicator lens",(x,1.128,-2.331),w*.94,.080,.014,rgb(0xc5cebc),"z",.60)
            for y in (1.008,1.030,1.052,1.107,1.126,1.145):
                _cord(glass,"carLens","Rear lens prism flute",[(x-w*.39,y,-2.348),(x+w*.39,y,-2.348)],.0019,rgb(0xc95b46) if y<1.08 else rgb(0xe2e3ce),sides=4)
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
