"""Black leather, wood dashboard, seating, ceiling fittings and engine from photos 7-34."""
WOOD=rgb(0x87432c)
GREY=rgb(0xa4aaa3)
def grain(p):
    x,y,z=p
    t=.95+.08*sin(85*x+8*sin(29*y)+16*sin(23*z))+.025*sin(420*x+35*z)
    return tuple(min(1,c*t) for c in WOOD)
def chair(name,x,z,width=.445,small=False):
    _pill(name,"carLeather","Padded leather seat cushion",(x,.644,z),width,.47,.135,LEATHER,"y",.46)
    # Crown and seams are separate from the broad bolster.
    _pill(name,"carLeather","Leather cushion inset",(x,.717,z-.018),width*.74,.33,.012,rgb(0x353b3b),"y",.45)
    for dx in (-width*.38,width*.38):
        _cord(name,"carLeather","Cushion perimeter piping",[(x+dx,.708,z+.17),(x+dx,.721,z),(x+dx,.708,z-.19)],.0026,rgb(0x4c5351),sides=4)
    if not small:
        outline=_elliptic(width,.56,.44,28)
        project=lambda u,v,d:(x+u,.98+v,z-.22+d-.075*v)
        _bezel(name,"carLeather","Sculpted leather seat back",outline,project,[(.90,-.067),(1,-.041),(1,.042),(.85,.061)],LEATHER,True)
        _bezel(name,"carLeather","Backrest stitched center",_elliptic(width*.76,.34,.40,24),lambda u,v,d:project(u,v-.05,d),[(1,.064),(.93,.069)],rgb(0x333939),True)
        for h in (-.08,.08):
            _cord(name,"carLeather","Seat back horizontal stitching",[project(u,h,.073) for u in [blend(-width*.30,width*.30,k/12) for k in range(13)]],.0015,rgb(0x5b6260),sides=4)
        for dx in (-.075,.075):
            _cord(name,"carMetal","Headrest post",[(x+dx,1.23,z-.24),(x+dx,1.36,z-.25)],.008,CHROME,sides=8)
        _pill(name,"carLeather","Rounded adjustable leather headrest",(x,1.365,z-.25),width*.73,.23,.115,LEATHER,"z",.45)
    for dx in (-width*.34,width*.34):
        box(name,"plain","Seat mounting leg",(x+dx,.46,z-.02),(.044,.26,.26),BLACK,.016)
        box(name,"carMetal","Seat runner",(x+dx,.354,z),(.030,.028,.53),CLADDING,.008)
    _pill(name,"carLens","Red belt buckle release",(x+width*.48,.68,z-.13),.031,.035,.025,rgb(0x9e2e2c),"z",.4)
    _cord(name,"fabric","Seat belt stalk",[(x+width*.48,.52,z-.18),(x+width*.48,.67,z-.13)],.014,BLACK)
def seats_and_trim():
    name=vp("seats")
    for x in (-.49,.49):chair(name,x,.63,.45)
    chair(name,0,.63,.39,small=True)
    # Two rear rows, each with a narrower folding/jump section next to the aisle.
    for z in (-.52,-1.54):
        for x,width in ((-.51,.43),(-.06,.42),(.48,.39)):chair(name,x,z,width)
        for side in (-1,1):
            _cord(name,"fabric","Rear shoulder belt",[(side*.695,1.67,z-.19),(side*.66,1.05,z-.21),(side*.32,.72,z+.03)],.014,BLACK,sides=4)
            _pill(name,"plain","Seat-belt guide",(side*.695,1.67,z-.19),.053,.065,.019,BLACK,"x",.4)
    for side in (-1,1):
        _cord(name,"fabric","Front shoulder belt",[(side*.69,1.74,.20),(side*.65,1.06,.41),(side*.25,.73,.55)],.014,BLACK,sides=4)
        for z in (-1.54,-.55):
            _pill(name,"carLeather","Rear cabin side card",(side*.827,.86,z),.75,.28,.034,LEATHER,"x",.50)
            _pill(name,"carLeather","Rear side cup recess",(side*.796,.94,z+.16),.09,.05,.015,BLACK,"x",.6)
            _cord(name,"carLeather","Over-window grab handle",[(side*.67,1.79,z-.12),(side*.64,1.75,z-.08),(side*.64,1.75,z+.09),(side*.67,1.79,z+.13)],.012,GREY,sides=7)
    floor=vp("floor")
    box(floor,"carCarpet","Cabin rubber floor mat",(0,.356,-.28),(1.59,.012,3.36),rgb(0x676f69),.025)
    for z in [blend(-1.97,1.20,k/46) for k in range(47)]:
        for x in [blend(-.73,.73,k/12) for k in range(13)]:
            # Pressed checker rubber, visible in the photographed entry steps.
            _cord(floor,"carCarpet","Diagonal anti-slip floor ribs",[(x-.016,.364,z-.014),(x+.016,.364,z+.014)],.0015,rgb(0x7d847b),sides=4)
    for side in (-1,1):
        box(floor,"plain","Front entry step",(side*.78,.267,.73),(.28,.057,.55),CLADDING,.018)
    box(floor,"plain","Sliding door recessed step",(-.79,.269,-.40),(.27,.059,1.04),CLADDING,.018)
    for z in (-.74,-.65,-.56,-.47,-.38,-.29,-.20,-.11):
        _cord(floor,"plain","Step anti-slip rib",[(-.91,.304,z),(-.70,.304,z)],.003,RUBBER,sides=4)
    tray=vp("center_tray",(0,.722,.28),anchors={"pull":(0,.045,.37)})
    # Folded center seat back with a sliding tray and two genuine cup wells.
    box(tray,"carLeather","Folded front middle seat",(0,.736,.55),(.393,.078,.53),LEATHER,.036)
    outer=[(-.185,.32),(.185,.32),(.185,.78),(-.185,.78)]
    holes=[]
    for x in (-.087,.087):
        holes.append([(x+.052*cos(a),.691+.052*sin(a)) for a in [tau*k/28 for k in range(28)]])
    _perforated_surface(tray,"plain","Moulded tray with open cup wells",outer,holes,[(x,z) for x in (-.15,0,.15) for z in (.4,.5,.6,.7)],lambda x,z:(x,.789,z),CLADDING)
    for x in (-.087,.087):
        lathe(tray,"plain","Cup holder well",[(.746,.040,.040),(.787,.052,.052)],BLACK,28,(x,0,.691),"y")
    _pill(tray,"plain","Tray ribbed rear pad",(0,.791,.45),.318,.208,.006,RUBBER,"y",.23)
    for z in (.38,.42,.46,.50):
        _cord(tray,"plain","Tray moulded ridge",[(-.135,.798,z),(.135,.798,z)],.0035,CLADDING,sides=5)
def vent(name,label,at,width,height,axis="z"):
    x,y,z=at
    _pill(name,"carMetal",label+" fine bezel",at,width,height,.008,rgb(0x7f8e88),axis,.6)
    _pill(name,"carLeather",label+" recess",(x,y,z-.007),width*.92,height*.92,.009,BLACK,axis,.6)
    for j in range(6):
        yy=y+height*(j/7-.355)
        _cord(name,"carLeather",label+" horizontal air vane",[(x-width*.38,yy,z-.015),(x+width*.38,yy,z-.015)],.0035,RUBBER,sides=5)
    box(name,"carMetal",label+" air tab",(x,y,z-.022),(.018,.011,.010),CHROME,.003)
def dial(name,cx,cy,radius,label,maxn):
    z=1.018
    lathe(name,"carLeather",label+" black dial",[(-.002,radius,radius),(.003,radius,radius)],BLACK,48,(cx,cy,z),"z")
    for k in range(25):
        a=pi*.77+pi*1.46*k/24
        r=radius*(.79 if k%3==0 else .87)
        _cord(name,"carLens","Ivory instrument tick",[(cx+r*cos(a),cy+r*sin(a),z-.006),(cx+radius*.95*cos(a),cy+radius*.95*sin(a),z-.006)],.0012,rgb(0xe2e4d5),sides=4)
        if k%6==0:
            _letter(name,"carLens",str(round(maxn*k/24)),(cx+radius*.66*cos(a),cy+radius*.66*sin(a)-.006,z-.007),.015,rgb(0xd9dfd1),right=(-1,0,0),rise=0)
    _cord(name,"carLens","Red instrument pointer",[(cx,cy,z-.011),(cx-radius*.68,cy-radius*.41,z-.011)],.0022,rgb(0xc22c29),sides=5)
    _pill(name,"carLeather","Needle pivot",(cx,cy,z-.014),.014,.014,.003,BLACK)
    _letter(name,"carLens",label,(cx,cy-radius*.48,z-.010),.009,rgb(0xe2e4d5),right=(-1,0,0),rise=0)
def dashboard():
    name=vp("dashboard")
    # Curved top reaches the windscreen; front fascia is separate from the glove door.
    rows=[]
    for i in range(42):
        x=blend(-.785,.785,i/41)
        crown=.045*exp(-((x-.42)/.32)**2)
        rows.append([(x,.95+dy+crown,zz) for dy,zz in ((-.11,1.25),(.03,1.37),(.105,1.31),(.10,1.11),(.04,.985),(-.10,1.001))])
    rows_mesh(name,"carLeather","Swept black dashboard",rows,LEATHER)
    _panel(name,"carLeather","Closed windscreen cowl",32,9,lambda u,v:_lerp(((2*u-1)*.79,1.09,1.30),_add(windshield_surface(u,0),(0,-.012,-.008)),v),LEATHER,flip=True)
    _pill(name,"carWood","Wood instrument binnacle",(.423,1.041,1.061),.626,.294,.064,grain,"z",.45)
    _pill(name,"carLeather","Recessed gauge panel",(.428,1.061,1.021),.423,.207,.015,BLACK,"z",.47)
    dial(name,.515,1.066,.078,"x1000rpm",6);dial(name,.337,1.066,.078,"km/h",180)
    for x in (.635,.216):
        _pill(name,"carLeather","Fuel and temperature dial",(x,1.08,1.017),.061,.087,.009,BLACK)
        _cord(name,"carLens","Small instrument pointer",[(x,1.075,1.006),(x-.022,1.080,1.006)],.0017,rgb(0xc32d2b))
    _pill(name,"carWood","Rounded center stack wood face",(-.045,.847,1.034),.358,.446,.058,grain,"z",.43)
    vent(name,"Left vertical dash vent",(.710,1.048,1.012),.089,.166)
    vent(name,"Center left vertical vent",(.157,.99,.985),.074,.145)
    vent(name,"Center right vertical vent",(-.247,.985,.985),.079,.150)
    vent(name,"Passenger end vent",(-.702,1.025,1.038),.107,.143)
    for k in range(4):
        _pill(name,"carLeather","Upper console switch",(-.135+k*.055,1.005,.994),.047,.030,.015,BLACK,"z",.34)
    _letter(name,"carLens","△",(-.134,.997,.984),.020,rgb(0xc13831),right=(-1,0,0),rise=0)
    # Circular temperature knob with a blue and red half-ring.
    for side,color in ((-1,rgb(0x3c719c)),(1,rgb(0x9b3931))):
        _cord(name,"carLens","HVAC temperature scale",[(-.126+.049*cos(a),.924+.049*sin(a),.988) for a in [pi*(.15+.69*j/15)+(pi if side<0 else 0) for j in range(16)]],.0027,color,sides=5)
    lathe(name,"carLeather","Rotary temperature knob",[(-.012,.037,.037),(.006,.040,.040)],BLACK,32,(-.126,.924,.990),"z")
    _cord(name,"carMetal","Temperature pointer",[(-.132,.909,.974),(-.150,.901,.974)],.0024,CHROME)
    for row in range(2):
        _pill(name,"carLeather","Vent and fan button bank",(.026,.929-row*.046,.991),.176,.031,.012,BLACK,"z",.4)
        for k in range(5):
            _pill(name,"carLens","HVAC fan marker",(-.041+k*.030,.929-row*.046,.981),.009,.004,.002,rgb(0xcbd2c4))
    _pill(name,"carLeather","Original cassette radio",(-.046,.806,.992),.281,.082,.015,BLACK,"z",.24)
    _pill(name,"carLens","Radio LCD",(-.080,.827,.982),.132,.016,.002,rgb(0x63756e),"z",.23)
    _letter(name,"carLens","FM/AM  TAPE",(-.042,.790,.981),.010,rgb(0xb7c0b4),right=(-1,0,0),rise=0)
    for x in (-.155,.075):
        lathe(name,"carLeather","Radio volume knob",[(-.01,.012,.012),(.002,.012,.012)],RUBBER,16,(x,.810,.979),"z")
    _pill(name,"carLeather","Open stack storage cubby",(-.045,.726,.993),.273,.058,.033,BLACK,"z",.26)
    _pill(name,"carLeather","Digital clock pocket",(-.250,.814,1.010),.055,.069,.013,BLACK)
    _letter(name,"carLens","12:00",(-.252,.818,.998),.012,rgb(0x96c2c6),right=(-1,0,0),rise=0)
    # Steering rim, hub and four spokes, tilted toward the driver.
    center=(.439,1.015,.770)
    def rim(a,r=.182):
        return (center[0]+r*cos(a),center[1]+r*sin(a)*.94,center[2]+r*sin(a)*.34)
    _cord(name,"carLeather","Four-spoke steering wheel rim",[rim(tau*j/64) for j in range(64)],.016,BLACK,closed=True,sides=9)
    _pill(name,"carLeather","Padded steering wheel hub",center,.203,.125,.045,LEATHER,"z",.5)
    for a in (0,pi,4.04,5.38):
        _cord(name,"carLeather","Four steering spokes",[center,rim(a,.105),rim(a,.173)],.021,LEATHER,sides=8)
    _badge(name,(.439,1.030,.743),.059,"z",CHROME,reverse=True)
    _cord(name,"carLeather","Steering column",[(.439,.88,1.119),(.439,.96,.79)],.044,BLACK,sides=12)
    for side in (-1,1):
        _cord(name,"carLeather","Steering control stalk",[(.439+side*.055,1.00,.87),(.439+side*.185,1.02,.87)],.012,BLACK)
    # Auto shifter, gate and pedal assembly.
    _pill(name,"carLeather","Shifter floor plinth",(.17,.44,.995),.22,.25,.13,BLACK,"y",.45)
    _cord(name,"carMetal","Automatic gear lever",[(.17,.51,.984),(.17,.72,.954)],.009,CHROME)
    _pill(name,"carLeather","Rounded auto shift knob",(.17,.746,.952),.070,.090,.052,BLACK,"z",.53)
    _letter(name,"carLens","P R N D 2 L",(.14,.514,.993),.012,rgb(0xcbd4ca),right=(-1,0,0),up=(0,0,1),rise=0,width=.6)
    for x,w in ((.48,.113),(.34,.054)):
        box(name,"carLeather","Brake and accelerator pedal",(x,.421,1.21),(w,.045,.11),BLACK,.007)
        for j in range(5):box(name,"plain","Pedal grip ridge",(x-w*.4+w*.2*j,.447,1.21),(.003,.004,.081),RUBBER)
    # Glove compartment is hollow and independently hinged.
    _pill(name,"carLeather","Open glove compartment cavity",(-.492,.835,1.050),.466,.197,.10,BLACK,"z",.25)
    glove=vp("glove_box",(-.486,.743,1.018),anchors={"pull":(0,.126,-.046)})
    _pill(glove,"carLeather","Glove compartment lid",(-.486,.839,1.000),.480,.190,.025,LEATHER,"z",.24)
    _pill(glove,"carLeather","Glove release recess",(-.486,.884,.982),.081,.031,.012,BLACK,"z",.35)
    _cord(glove,"carMetal","Glove latch pull",[(-.516,.884,.973),(-.456,.884,.973)],.0035,CHROME)
def roof_fittings():
    name=vp("ceiling_fittings")
    for x in (-.42,.42):
        _pill(name,"carLeather","Front sun visor",(x,1.755,.535),.43,.17,.030,GREY,"y",.35)
    for z in (.53,-.93):
        _pill(name,"carLeather","Dome lamp housing",(0,1.858,z),.20,.085,.031,GREY,"y",.55)
        _pill(name,"carLens","Frosted cabin lamp",(0,1.838,z),.142,.057,.009,rgb(0xd8dfca),"y",.5)
    _pill(name,"carLeather","Overhead rear air conditioner",(0,1.798,.07),1.28,.236,.117,GREY,"y",.42)
    for x in (-.51,-.34,-.17,.17,.34,.51):
        # Downward-facing ceiling vents, rather than dashboard stickers.
        _pill(name,"carLeather","Ceiling air outlet",(x,1.735,.07),.15,.072,.009,BLACK,"y",.5)
        for z in (.050,.07,.09):
            _cord(name,"plain","Ceiling vent vanes",[(x-.063,1.726,z),(x+.063,1.726,z)],.0034,RUBBER,sides=5)
    lathe(name,"carLeather","Rear fan-speed knob",[(-.009,.036,.036),(.002,.038,.038)],CLADDING,28,(0,1.724,.07),"y")
    _cord(name,"plain","Rearview mirror stem",[(0,1.78,.65),(0,1.661,.705)],.011,BLACK)
    _pill(name,"plain","Rearview mirror housing",(0,1.639,.70),.248,.081,.044,BLACK,"z",.42)
    mirror=vp("rearview_glass")
    _pill(mirror,"carMetal","Cabin rearview reflector",(0,1.638,.673),.222,.059,.004,rgb(0xa9c0b9),"z",.4)
def engine():
    name=vp("engine")
    box(name,"plain","Engine bay shadow",(0,.69,1.805),(1.42,.064,.75),BLACK,.04)
    box(name,"carBay","Diesel block",(.08,.773,1.83),(.67,.26,.53),rgb(0x49514b),.042)
    box(name,"carBay","Intercooler case",(-.23,.949,1.80),(.57,.085,.41),CLADDING,.025)
    for k in range(24):
        box(name,"carBay","Intercooler cooling fin",(-.23,.999,1.63+k*.014),(.49,.008,.005),rgb(0x7b8174),.002)
    box(name,"carBay","Air filter housing",(.49,.876,1.78),(.28,.22,.37),BLACK,.045)
    _cord(name,"carBay","Air intake pipe",[(.49,.91,1.69),(.39,.96,1.54),(.13,.99,1.57),(-.02,.97,1.67)],.044,BLACK,sides=12)
    _cord(name,"carBay","Intercooler metal hose",[(-.15,.96,1.97),(.05,.98,2.04),(.24,.91,1.95)],.026,CHROME,sides=12)
    box(name,"carBay","Battery",(-.59,.873,1.91),(.25,.18,.28),BLACK,.015)
    for x in (-.65,-.53):
        _pill(name,"carBay","Battery terminal",(x,.97,1.91),.027,.027,.017,CHROME,"y")
    _pill(name,"carLens","Coolant expansion reservoir",(-.62,.965,1.55),.21,.20,.16,rgb(0xa6ac8b),"y",.45)
    _pill(name,"carLens","Coolant cap",(-.62,1.059,1.55),.062,.062,.020,rgb(0xc3aa58),"y",.5)
    box(name,"carBay","Radiator",(0,.66,2.12),(1.12,.39,.061),BLACK,.016)
    for x in (-.27,.27):
        lathe(name,"carBay","Radiator fan shroud",[(0,.168,.168),(.025,.168,.168)],CLADDING,32,(x,.68,2.16),"z")
        for j in range(6):
            a=tau*j/6
            _cord(name,"carBay","Radiator fan blade",[(x+.05*cos(a),.68+.05*sin(a),2.195),(x+.15*cos(a+.3),.68+.15*sin(a+.3),2.195)],.018,BLACK,sides=6)
def registration_preview():
    font_path=Path("C:/Windows/Fonts/malgun.ttf")
    font=bpy.data.fonts.load(str(font_path),check_existing=True) if font_path.exists() else None
    for front in (True,False):
        name=vp("registration_front" if front else "registration_rear",(0,0,0) if front else (0,1.916,-2.169),None if front else "tailgate")
        ASSETS[name]["source_only"]=True
        y,z=(.455,van_front(0,.455,.018)[2]) if front else (.694,van_rear(0,.694,.025)[2])
        f=1 if front else -1
        _pill(name,"plain","Existing green registration",(0,y,z),.342,.171,.005,rgb(0x467651),"z",.29)
        if font:
            _letter(name,"carLens","대전00",(0,y+.027,z+f*.004),.032,rgb(0xf0edd6),right=(f,0,0),font=font,rise=0)
            _letter(name,"carLens","가 0000",(0,y-.046,z+f*.004),.055,rgb(0xf0edd6),right=(f,0,0),font=font,rise=0)
def build_starex_cabin():
    seats_and_trim();dashboard();roof_fittings();engine();registration_preview()
