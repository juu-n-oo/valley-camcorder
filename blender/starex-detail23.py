
"""Photographic Starex cabin and photo-visible engine bay. Native Blender geometry."""
def drop_records(key,prefixes):
    group=ASSETS[key]
    for rec in group["records"][:]:
        if rec[0].name.startswith(prefixes):
            bpy.data.objects.remove(rec[0],do_unlink=True);group["records"].remove(rec)
def patch23(name,label,tile,points):
    obj=mesh(name,"carPhoto23",label,points,[(0,1,2,3)],(1,1,1),soft=False,consistent=False)
    uv=obj.data.uv_layers.new(name="UVMap");u0,v0,u1,v1=ATLAS_TILES[tile]
    uv.data.foreach_set("uv",[u0,v0,u1,v0,u1,v1,u0,v1])
    obj["photograph"]=tile;return obj
def decal23(name,label,tile,center,w,h,axis="z",reverse=False):
    x,y,z=center
    if axis=="y":pts=[(x-w/2,y,z-h/2),(x+w/2,y,z-h/2),(x+w/2,y,z+h/2),(x-w/2,y,z+h/2)]
    elif axis=="x":pts=[(x,y-h/2,z-w/2),(x,y-h/2,z+w/2),(x,y+h/2,z+w/2),(x,y+h/2,z-w/2)]
    else:pts=[(x-w/2,y-h/2,z),(x+w/2,y-h/2,z),(x+w/2,y+h/2,z),(x-w/2,y+h/2,z)]
    if reverse:pts=[pts[1],pts[0],pts[3],pts[2]]
    return patch23(name,label,tile,pts)
def bolt23(name,p,axis="y",r=.008):
    lathe(name,"carMetal","Hex fastener and washer",[(0,r*1.5,r*1.5),(.002,r*1.5,r*1.5),(.002,r,r),(.007,r,r)],CHROME,6,p,axis)
def hose23(name,label,pts,r=.015,color=None,corrugate=False):
    ob=_cord(name,"carBay",label,pts,r,color or BLACK,sides=9)
    if corrugate:
        path=catmull(pts,3)
        for i in range(len(path)-1):
            a,b=Vector(path[i]),Vector(path[i+1]);steps=max(1,int((b-a).length/.011))
            for j in range(steps):
                pp=a.lerp(b,j/steps);t=(b-a).normalized();a1=t.cross(Vector((0,1,0)))
                if a1.length<.1:a1=t.cross(Vector((1,0,0)))
                a1.normalize();a2=t.cross(a1)
                _cord(name,"carBay","Conduit moulded corrugation",[tuple(pp+(a1*cos(tau*k/9)+a2*sin(tau*k/9))*(r+.0018))for k in range(9)],.0017,RUBBER,sides=4,closed=True)
    return ob
def detail_cabin23():
    name="starex_dashboard"
    drop_records(name,("Ivory instrument","Red instrument","Needle pivot","Small instrument","Fuel and temperature","x1000rpm","km/h","Original cassette","Radio LCD","Radio volume","FM/AM","Upper console switch","HVAC fan marker","Vent and fan","Digital clock pocket","12:00","P R N D"))
    decal23(name,"Actual 180 km/h cluster and PRND2L strip","cluster",(.428,1.061,1.008),.423,.207,reverse=True)
    decal23(name,"Climate controls with original pictograms","climate",(-.030,.952,.977),.252,.126,reverse=True)
    for k in range(5):_pill(name,"carLeather","Raised top switch substrate",(-.133+k*.050,1.005,.982),.046,.030,.012,BLACK,"z",.34)
    decal23(name,"Hazard fog and defog switch symbols","switches",(-.032,1.005,.972),.248,.026,reverse=True)
    _pill(name,"carLeather","Original radio physical chassis",(-.046,.806,.992),.281,.082,.020,BLACK,"z",.22)
    decal23(name,"FM AM cassette original button legends","radio",(-.046,.806,.979),.277,.080,reverse=True)
    for x in (-.158,.068):lathe(name,"carLeather","Radio volume and tone knob",[(0,.011,.011),(-.010,.011,.011)],BLACK,20,(x,.788,.973),"z")
    _pill(name,"carLeather","Clock and headphone jack moulding",(-.257,.800,.994),.065,.133,.022,BLACK,"z",.5)
    decal23(name,"Digital clock microphone and headphone ports","clock",(-.257,.804,.980),.058,.122,reverse=True)
    _pill(name,"carLeather","Under dash ECT switch carrier",(.681,.820,.994),.158,.063,.017,BLACK,"z",.28)
    decal23(name,"PWR ECT HOLD dimmer and auxiliary controls","underdash",(.681,.820,.982),.153,.060,reverse=True)
    lathe(name,"carMetal","Ignition lock bezel",[(0,.019,.019),(.006,.017,.017)],CHROME,28,(.366,.948,.843),"x")
    box(name,"carMetal","Ignition key blade",(.353,.946,.843),(.032,.004,.011),CHROME,.001)
    _pill(name,"carLeather","Ignition key grip",(.337,.946,.843),.032,.022,.008,BLACK,"z",.5)
    _cord(name,"carMetal","Key split ring",[(.330+.013*cos(tau*k/22),.925+.018*sin(tau*k/22),.843)for k in range(22)],.0015,CHROME,closed=True,sides=5)
    _pill(name,"carLeather","Hanging key fob",(.327,.885,.842),.025,.059,.007,rgb(0x662e20),"z",.45)
    decal23(name,"Automatic shift selector PRND2L","selector",(.170,.512,.995),.116,.206,"y")
    _pill(name,"carLeather","Automatic selector thumb release",(.207,.752,.952),.024,.030,.025,RUBBER,"x",.45)
    _cord(name,"carLeather","Selector leather seam",[(.145,.745,.926),(.151,.781,.937),(.185,.786,.949)],.0014,rgb(0x5d6260),sides=4)
    drawer=vp("dash_cup_drawer",(0,.662,.995),anchors={"pull":(0,-.003,-.058)})
    for xx in (-.072,.072):
        lathe(drawer,"plain","Cup drawer deep well",[(.656,.048,.048),(.686,.050,.050)],BLACK,32,(xx,0,.918),"y")
        _cord(drawer,"plain","Cup drawer top rim",[(xx+.054*cos(tau*k/32),.687,.918+.054*sin(tau*k/32))for k in range(32)],.004,RUBBER,closed=True,sides=5)
    box(drawer,"carWood23","Cup drawer curved wood front",(0,.670,.858),(.286,.041,.020),WOOD,.015)
    _pill(drawer,"carLeather","Cup drawer finger notch",(0,.668,.844),.065,.013,.008,BLACK,"z",.5)
    drop_records(name,("Brake and accelerator pedal","Pedal grip ridge"))
    for x,w,h,yy,zz in ((.48,.115,.048,.445,1.19),(.335,.040,.105,.430,1.22)):
        box(name,"carLeather","Wide brake" if w>.1 else "Narrow throttle",(x,yy,zz),(w,h,.026),BLACK,.006)
        for k in range(7):
            xx=x-w*.39+w*.13*k
            _cord(name,"plain","Moulded vertical pedal tread",[(xx,yy-h*.39,zz-.016),(xx,yy+h*.39,zz-.016)],.0017,RUBBER,sides=4)
        _cord(name,"carMetal","Pedal steel arm",[(x,yy+.02,zz+.02),(x,.63,1.26)],.011,CLADDING,sides=6)
    box(name,"plain","16 pin OBD diagnostic socket",(.676,.653,1.118),(.062,.029,.027),rgb(0xa8aaa0),.003)
    for row in range(2):
        for col in range(8):box(name,"carMetal","OBD recessed contact",(.650+col*.0075,.648+row*.010,1.100),(.003,.003,.005),CHROME)
    for yy in (.709,.642):_pill(name,"carLeather","Hood and fuel door release",(.713,yy,1.084),.075,.027,.023,BLACK,"z",.4)
    seats="starex_seats"
    for x,z,w in [(x,z,.43) for z in (.63,-.18,-.93,-1.68) for x in ((-.49,.49) if z==.63 else ((.07,.52) if z> -1.6 else (-.49,0,.49)))]:
        for dx in (-w*.45,w*.45):
            _cord(seats,"carLeather","Seat double stitched side bolster",[(x+dx,.674,z+.17),(x+dx,.715,z+.08),(x+dx,.722,z-.06),(x+dx,.678,z-.20)],.0017,rgb(0x58605c),sides=4)
        _pill(seats,"plain","Seatback moulded rear panel",(x,1.004,z-.295),w*.87,.420,.023,BLACK,"z",.3)
        for dx in (-w*.40,w*.40):
            _cord(seats,"carMetal","Seat tubular underside frame",[(x+dx,.594,z+.15),(x+dx,.424,z+.13),(x+dx,.410,z-.19),(x+dx,.570,z-.21)],.013,CLADDING,sides=7)
        if z in (-.18,-.93):decal23(seats,"Seat folding instructions photographed","seatlabel",(x+.16,1.046,z-.310),.080,.155)
    for row,z in enumerate((-.18,-.93)):
        back="starex_jump_seat_"+str(row+1)+"_back"
        decal23(back,"Aisle chair safety instructions","seatlabel",(-.475,1.03,z-.258),.266,.222)
        for xx in (-.632,-.310):bolt23(back,(xx,.804,z-.254),"z",.011)
    floor="starex_floor";drop_records(floor,("Diagonal anti-slip floor ribs",))
    floorpoints=[];floorfaces=[]
    for j in range(44):
        for i in range(20):
            xx=-.74+i*.077;zz=-1.99+j*.074;sign=1 if(i+j)%2 else-1
            for k in range(4):
                a=xx+(k-1.5)*.008;idx=len(floorpoints)
                for yy,offset in((.364,0),(.366,.0016),(.364,.0032)):
                    floorpoints.extend([(a-.014+offset,yy,zz-sign*.021),(a+.014+offset,yy,zz+sign*.021)])
                floorfaces.extend([(idx,idx+1,idx+3,idx+2),(idx+2,idx+3,idx+5,idx+4),(idx+4,idx+5,idx+1,idx)])
    mesh(floor,"plain","Embossed four-bar checker rubber floor",floorpoints,floorfaces,rgb(0x888f86),soft=False)
    for xx in (-.49,.49):
        _pill(floor,"carTire","Removable front ribbed rubber mat",(xx,.372,1.030),.41,.55,.008,rgb(0x272e2c),"y",.3)
        for j in range(10):_cord(floor,"carTire","Foot mat moulded tread",[(xx-.17,.380,.80+j*.042),(xx+.17,.380,.80+j*.042)],.002,RUBBER,sides=4)
    ceiling="starex_ceiling_fittings"
    _panel(ceiling,"fabric","Moulded fabric headliner",22,34,lambda u,v:((u-.5)*1.45,1.89-.055*(abs(u-.5)*2)**2-.025*abs(2*v-1),.50-2.55*v),rgb(0x9a9d92),flip=True)
    for side in (-1,1):
        _cord(ceiling,"plain","A pillar assist handle",[(side*.695,1.47,1.15),(side*.660,1.53,1.10),(side*.646,1.66,.96),(side*.684,1.70,.92)],.014,GREY,sides=8)
        for z in (.17,-.63,-1.48):_cord(ceiling,"plain","Roof side grab handle",[(side*.69,1.79,z-.1),(side*.65,1.75,z-.07),(side*.65,1.75,z+.07),(side*.69,1.79,z+.1)],.012,GREY,sides=8)
        for z in (.46,.66):box(ceiling,"plain","Visor retaining clip",(side*.22,1.77,z),(.032,.021,.027),GREY,.007)
    _pill(ceiling,"plain","Front overhead map light console",(0,1.803,.51),.268,.170,.035,GREY,"y",.45)
    _pill(ceiling,"carLens","Front console long frosted lens",(0,1.779,.534),.220,.045,.007,rgb(0xd8d9c9),"y",.35)
    for xx in (-.090,.090):lathe(ceiling,"carLens","Circular map lamp",[(1.777,.027,.027),(1.779,.028,.028)],rgb(0xbcc7bc),24,(xx,0,.475),"y")
    for xx in (-.029,.029):box(ceiling,"plain","Map light rocker",(xx,1.776,.475),(.036,.009,.026),RUBBER,.005)
    for z in (-.74,-1.62):
        _pill(ceiling,"plain","Rear interior lamp rim",(0,1.856,z),.205,.081,.021,GREY,"y",.55)
        _pill(ceiling,"carLens","Rear interior prismatic lamp lens",(0,1.841,z),.166,.060,.007,rgb(0xd4d8cd),"y",.5)
        for k in range(12):_cord(ceiling,"carLens","Cabin lens refractor rib",[(-.072+k*.013,1.837,z-.019),(-.072+k*.013,1.837,z+.019)],.0011,rgb(0x9faea6),sides=3)
def door_cards23():
    for side,ss in ((1,"left"),(-1,"right")):
        name="starex_door_front_"+ss
        loop=rounded_loop([(.32,.66),(.38,1.18),(1.21,1.19),(1.32,1.10),(1.10,.67)],.06,7)
        project=lambda z,y,d,side=side:(side*(.835+d),y,z)
        _bezel(name,"carLeather","Sculpted perforated front door liner",loop,project,[(1,0),(.99,-.026),(.95,-.045)],LEATHER,True)
        proj=lambda z,y,d,side=side:(side*(.766+d),1.010+y,.74+z)
        _bezel(name,"carWood23","Flowing door wood armrest",_elliptic(.58,.095,.58,48),proj,[(.97,.033),(1,.009),(.94,-.009)],WOOD,True)
        _pill(name,"carLeather","Door pull depression",(side*.748,1.018,.665),.184,.047,.020,BLACK,"x",.55)
        _cord(name,"carMetal","Door pull rolled edge",[(side*.738,1.043,.58),(side*.736,1.049,.66),(side*.738,1.043,.75)],.0025,CHROME,sides=5)
        decal23(name,"Window lock and mirror adjustment controls","doorswitch",(side*.744,1.020,.894),.179,.054,"x",reverse=side<0)
        _pill(name,"carLeather","Inner door release surround",(side*.792,1.120,1.095),.119,.061,.022,BLACK,"x",.48)
        _cord(name,"carMetal","Inner door release lever",[(side*.776,1.110,1.06),(side*.768,1.110,1.12),(side*.776,1.126,1.13)],.005,CLADDING,sides=7)
        _pill(name,"carLeather","Long recessed lower door pocket",(side*.789,.792,.689),.47,.158,.035,BLACK,"x",.50)
        for k in range(20):
            z=1.07+(k-10)*.006
            _cord(name,"carLeather","Diagonal speaker grille slot",[(side*.784,.748,z-.038),(side*.784,.864,z+.038)],.002,BLACK,sides=4)
        for yy,zz in ((.73,.37),(.70,1.08),(1.15,.43)):bolt23(name,(side*.79,yy,zz),"x",.005)
    name="starex_door_sliding_right"
    _pill(name,"carLeather","Sliding door recessed interior card",(-.831,.907,-.38),1.04,.57,.038,LEATHER,"x",.26)
    _pill(name,"carLeather","Sliding door inner pull",(-.795,1.071,.10),.100,.054,.035,BLACK,"x",.4)
    _pill(name,"carLeather","Sliding door long storage recess",(-.799,.785,-.43),.66,.119,.021,BLACK,"x",.5)
def engine23():
    name=vp("engine");metal=rgb(0x797e77);alum=rgb(0xa9ada4);cast=rgb(0x4c514a)
    box(name,"plain","Dark engine bay belly",(0,.585,1.82),(1.45,.035,.72),BLACK,.035)
    box(name,"carBay","Firewall stamped bulkhead",(0,1.010,1.455),(1.45,.42,.035),BLACK,.028)
    for side in (-1,1):rows_mesh(name,"carBay","Inner front wing pressed flange",[[(side*.69,.64,z),(side*.78,.73,z),(side*.80,.99,z),(side*.73,1.03,z)]for z in (1.49,1.70,1.91,2.11)],rgb(0xa3a8a1))
    box(name,"carBay","Cast diesel crankcase",(0,.735,1.79),(.64,.28,.51),cast,.04)
    for k in range(7):box(name,"carBay","Engine casting longitudinal rib",(-.24+k*.08,.785,1.82),(.018,.12,.44),metal,.005)
    outer=[(-.46,1.56),(.19,1.56),(.23,1.98),(-.50,1.98)]
    hole=[(-.385,1.605),(.115,1.605),(.15,1.917),(-.42,1.917)]
    _perforated_surface(name,"carBay","Intercooler moulded shroud with core aperture",outer,[hole],[],lambda x,z:(x,1.008,z),rgb(0x303631))
    for a,b in zip(outer,outer[1:]+outer[:1]):_cord(name,"carBay","Intercooler stepped shroud rim",[(a[0],1.007,a[1]),(b[0],1.007,b[1])],.016,CLADDING,sides=7)
    box(name,"carBay","Intercooler fin bed",(-.137,.978,1.762),(.53,.031,.333),rgb(0x4c524c),.004)
    for k in range(53):box(name,"carMetal","Individual intercooler cooling fin",(-.14,.994,1.610+k*.0058),(.50,.006,.0017),rgb(0x8c8b72))
    for k in range(17):_cord(name,"carBay","Intercooler vertical core support",[(-.38+k*.03,.998,1.611),(-.38+k*.03,.998,1.913)],.0015,rgb(0x625e45),sides=3)
    for xx,zz in ((-.48,1.58),(.20,1.58),(-.49,1.96),(.21,1.96)):bolt23(name,(xx,1.023,zz),"y",.010)
    lathe(name,"carBay","Circular air filter lower housing",[(.76,.177,.177),(.89,.188,.188),(.93,.173,.173)],BLACK,48,(.489,0,1.78),"y")
    _pill(name,"carBay","Air cleaner contoured upper lid",(.493,.931,1.79),.34,.35,.115,rgb(0x282d29),"y",.55)
    for k in range(26):
        a=tau*k/26;_cord(name,"carBay","Air filter radial lower stiffener",[(.49+.17*cos(a),.792,1.78+.17*sin(a)),(.49+.184*cos(a),.86,1.78+.184*sin(a))],.0027,RUBBER,sides=4)
    for zz in (1.65,1.88):box(name,"carMetal","Air cleaner spring clip",(.657,.91,zz),(.016,.039,.022),CHROME,.003)
    _pill(name,"carBay","Air intake resonator chamber",(.238,.916,1.987),.36,.22,.116,BLACK,"y",.25)
    for k in range(5):_cord(name,"carBay","Resonator top moulded rib",[(.09,.980,1.937+k*.019),(.34,.980,1.937+k*.019)],.0035,CLADDING,sides=5)
    hose23(name,"Corrugated air inlet bellows",[(.48,.965,1.62),(.43,.980,1.53),(.31,.989,1.54)],.055,corrugate=True)
    hose23(name,"Cast aluminium intercooler elbow",[(.16,.995,1.57),(.25,1.015,1.55),(.31,1.006,1.64),(.30,.989,1.74)],.034,alum)
    hose23(name,"Intercooler flexible coupler",[(.10,.997,1.57),(.18,.997,1.57)],.040,corrugate=True)
    for zz in (1.643,1.716):
        _cord(name,"carMetal","Hose stainless band clamp",[(.30+.036*cos(tau*k/24),.989+.036*sin(tau*k/24),zz)for k in range(24)],.0032,CHROME,closed=True,sides=4);bolt23(name,(.34,1.005,zz),"x",.004)
    box(name,"carBay","Battery ribbed casing",(-.536,.867,1.835),(.285,.206,.32),rgb(0x1c231e),.009)
    box(name,"carBay","Battery lid and cell caps",(-.536,.978,1.835),(.300,.021,.332),BLACK,.005)
    for k in range(6):box(name,"carBay","Battery cell cap",(-.62+k*.034,.993,1.82),(.022,.009,.033),RUBBER,.003)
    decal23(name,"Battery manufacturer safety label","battery",(-.542,.994,1.928),.21,.068,"y")
    for xx,zz,col in ((-.648,1.745,rgb(0x9e3024)),(-.421,1.745,CLADDING)):
        lathe(name,"carMetal","Battery lead terminal",[(0,.013,.013),(.016,.012,.012)],CHROME,12,(xx,.986,zz),"y")
        box(name,"carBay","Terminal clamp",(xx,1.002,zz),(.044,.022,.027),col,.005);bolt23(name,(xx,1.015,zz),"y",.0045)
    hose23(name,"Battery positive cable",[(-.648,1.008,1.745),(-.700,.990,1.70),(-.68,.86,1.55)],.009,rgb(0x602b24))
    hose23(name,"Battery ground cable",[(-.421,1.008,1.745),(-.392,.925,1.67),(-.47,.825,1.56)],.008)
    box(name,"carMetal","Battery retaining bridge",(-.537,1.012,1.833),(.026,.012,.31),metal,.004)
    for zz in (1.665,2.005):bolt23(name,(-.537,1.015,zz),"y",.005)
    lathe(name,"carLens","Coolant reservoir lower body",[(.80,.085,.085),(.84,.10,.09),(1.06,.10,.09),(1.09,.08,.075)],rgb(0xb9bb9d),36,(-.729,0,1.621),"y")
    _cord(name,"carLens","Reservoir moulded equator seam",[(-.729+.103*cos(tau*k/36),.955,1.621+.093*sin(tau*k/36))for k in range(36)],.003,alum,closed=True,sides=5)
    lathe(name,"carMetal","Coolant pressure cap",[(1.084,.030,.030),(1.095,.032,.032),(1.103,.028,.028)],rgb(0xc5bc66),14,(-.729,0,1.62),"y")
    decal23(name,"Coolant warning label","coolant",(-.729,1.092,1.665),.077,.034,"y")
    box(name,"carMetal","Reservoir bolted support bracket",(-.79,.916,1.67),(.026,.160,.106),metal,.008)
    hose23(name,"Reservoir lower coolant return",[(-.73,.81,1.60),(-.72,.75,1.76),(-.56,.74,1.86)],.014)
    hose23(name,"Coolant overflow hose",[(-.73,1.088,1.63),(-.66,1.10,1.51),(-.47,1.068,1.50)],.006)
    lathe(name,"carBay","Brake vacuum booster drum",[(0,.121,.121),(.055,.125,.125),(.074,.102,.102)],BLACK,40,(-.40,1.088,1.485),"z")
    lathe(name,"carMetal","Brake master cylinder",[(0,.025,.025),(.133,.030,.030)],alum,18,(-.40,1.089,1.557),"z")
    _pill(name,"carLens","Tandem brake fluid reservoir",(-.40,1.173,1.574),.123,.102,.081,rgb(0xc8cec0),"y",.27)
    box(name,"carLens","Reservoir chamber seam",(-.40,1.173,1.574),(.13,.006,.089),rgb(0x9ca995),.004)
    lathe(name,"carBay","Brake reservoir screw cap",[(0,.037,.037),(.015,.037,.037)],BLACK,24,(-.40,1.228,1.574),"y")
    for k in range(3):hose23(name,"Bent steel brake pipe",[(-.42+k*.025,1.093,1.64),(-.50+k*.025,1.086,1.69),(-.54+k*.025,.94,1.70)],.0027,alum)
    lathe(name,"carLens","Washer fluid filler neck",[(.843,.025,.025),(1.018,.026,.026)],rgb(0xc9d6c3),28,(.743,0,1.914),"y")
    lathe(name,"plain","Washer filler black cap",[(1.02,.035,.035),(1.032,.035,.035)],BLACK,20,(.743,0,1.914),"y")
    for xx,zz,ww,dd in ((-.73,1.994,.17,.16),(.66,1.505,.19,.18)):
        box(name,"carBay","Electrical fuse relay box",(xx,.969,zz),(ww,.109,dd),BLACK,.012)
        box(name,"carBay","Fuse cover stepped lip",(xx,1.031,zz),(ww+.010,.013,dd+.008),RUBBER,.006)
        decal23(name,"Fuse relay cover legend","battery",(xx,1.039,zz),ww*.75,dd*.55,"y")
    box(name,"carBay","Radiator aluminium cooling core",(0,.718,2.105),(1.21,.377,.052),metal,.005)
    for k in range(55):box(name,"carBay","Radiator horizontal cooling fin",(0,.543+k*.0063,2.136),(1.17,.0017,.012),rgb(0x454d45))
    for xx in (-.615,.615):box(name,"carBay","Radiator black side tank",(xx,.72,2.103),(.047,.38,.071),BLACK,.012)
    for xx in (-.305,.305):
        rings=[(.158,2.17),(.177,2.168),(.177,2.18),(.160,2.183)]
        rows_mesh(name,"carBay","Cooling fan open circular shroud",[[(xx+r*cos(tau*k/40),.708+r*sin(tau*k/40),zz)for k in range(40)]for r,zz in rings],BLACK,caps=False)
        for rr in (.075,.109,.140,.166):_cord(name,"carBay","Concentric fan safety grille",[(xx+rr*cos(tau*k/40),.708+rr*sin(tau*k/40),2.194)for k in range(40)],.0022,RUBBER,sides=4,closed=True)
        for k in range(13):
            a=tau*k/13;_cord(name,"carBay","Radial fan grille support",[(xx+.041*cos(a),.708+.041*sin(a),2.195),(xx+.169*cos(a),.708+.169*sin(a),2.195)],.0023,RUBBER,sides=4)
        for k in range(7):
            a=tau*k/7;pts=[(xx+r*cos(a+turn),.708+r*sin(a+turn),zz)for r,turn,zz in ((.038,0,2.164),(.147,.10,2.161),(.153,.37,2.150),(.050,.43,2.153))]
            mesh(name,"carBay","Pitched cooling fan blade",pts,[(0,1,2,3)],rgb(0x303a31),consistent=False)
        lathe(name,"carBay","Fan motor central hub",[(0,.038,.038),(.027,.035,.035)],BLACK,24,(xx,.708,2.163),"z")
        for dx,dy in ((-.16,.10),(.16,.10),(-.13,-.14),(.13,-.14)):bolt23(name,(xx+dx,.708+dy,2.181),"z",.006)
    support=[(-.76,.858),(-.69,.99),(.69,.99),(.76,.858),(.60,.834),(-.60,.834)]
    holes=[[(-.55,.879),(-.55,.945),(-.22,.945),(-.22,.879)],[(.22,.879),(.22,.945),(.55,.945),(.55,.879)]]
    _perforated_surface(name,"carBay","Pressed slam panel with two inspection apertures",support,holes,[],lambda x,y:(x,y,2.143),rgb(0xbac0b7))
    _cord(name,"carBay","Slam panel rolled upper edge",[(-.74,.983,2.137),(0,.993,2.149),(.74,.983,2.137)],.015,rgb(0xc9cdc4),sides=6)
    for xx in (-.72,-.60,-.38,.38,.60,.72):bolt23(name,(xx,1.003,2.130),"y",.008)
    box(name,"carBay","Hood catch stamped bracket",(0,.928,2.167),(.137,.113,.020),BLACK,.013)
    _cord(name,"carMetal","Hood catch sprung pawl",[(-.030,.918,2.185),(-.021,.963,2.185),(.024,.967,2.185),(.036,.939,2.185)],.006,CHROME,sides=7)
    for xx in (-.050,.050):bolt23(name,(xx,.930,2.184),"z",.007)
    hose23(name,"Main firewall harness",[(-.68,1.126,1.461),(-.28,1.132,1.466),(.19,1.131,1.477),(.67,1.106,1.49)],.013,corrugate=True)
    for xx in (-.58,-.29,.03,.30,.59):
        box(name,"carBay","Firewall harness retaining clip",(xx,1.128,1.472),(.017,.033,.027),CLADDING,.003)
        hose23(name,"Sensor branch loom",[(xx,1.119,1.48),(xx+.04,1.01,1.55),(xx+.07,.88,1.68)],.005,corrugate=True)
        box(name,"carBay","Sealed engine harness connector",(xx+.07,.88,1.68),(.030,.027,.039),BLACK,.005)
    hose23(name,"Upper radiator rubber hose",[(.48,.872,2.07),(.38,.883,2.02),(.29,.854,1.94)],.027)
    hose23(name,"Lower radiator hose",[(-.55,.582,2.08),(-.47,.594,1.96),(-.28,.695,1.94)],.026)
    hose23(name,"Vacuum booster hose",[(-.43,1.10,1.49),(-.25,1.08,1.52),(-.15,.90,1.66)],.009)
    for xx in (-.26,.26):
        box(name,"carBay","Hood hinge firewall reinforcement",(xx,1.208,1.477),(.14,.082,.029),CLADDING,.008)
        for dx in (-.045,.045):bolt23(name,(xx+dx,1.229,1.491),"z",.006)
    name="starex_hood"
    for xx in (-.50,.50):_cord(name,"carBay","Bonnet underside pressed reinforcing rib",[(xx,1.276,1.49),(xx*.91,1.167,1.80),(xx*.82,1.020,2.07)],.022,rgb(0xa2a8a1),sides=7)
    _cord(name,"carBay","Bonnet underside front reinforcement",[(-.66,1.034,2.03),(0,.999,2.11),(.66,1.034,2.03)],.019,rgb(0x9ba29a),sides=7)
    hose23(name,"Bonnet washer nozzle supply",[(-.57,1.275,1.48),(-.54,1.185,1.79),(0,1.166,1.82),(.54,1.18,1.79)],.0035)
    _cord(name,"carMetal","Bonnet latch striker loop",[(-.027,1.018,2.12),(-.027,.975,2.12),(.027,.975,2.12),(.027,1.018,2.12)],.006,CHROME,sides=8)


def fascia23():
    name="starex_dashboard"
    drop_records(name,("Wood instrument binnacle","Rounded center stack wood face"))
    _pill(name,"carLeather","Contoured instrument hood substrate",(.423,1.041,1.076),.663,.321,.095,BLACK,"z",.43)
    _pill(name,"carLeather","Curved center console substrate",(-.045,.873,1.049),.40,.53,.065,BLACK,"z",.40)
    outline=rounded_loop([(-.302,.66),(-.308,1.106),(-.250,1.15),(.120,1.151),(.250,1.192),(.420,1.224),(.640,1.205),(.754,1.156),(.770,.958),(.683,.905),(.227,.905),(.180,.873),(.180,.676),(.130,.635),(-.240,.630)],.028,6)
    holes=[]
    for cx,cy,w,h in((.428,1.061,.431,.213),(.710,1.048,.091,.169),(.157,.990,.078,.151),(-.247,.985,.083,.156),(-.032,1.045,.254,.032),(-.030,.946,.268,.143),(-.046,.806,.286,.087),(-.045,.726,.279,.064),(-.257,.800,.068,.139)):
        holes.append([(cx+x,cy+y)for x,y in _elliptic(w,h,.32,32)])
    def surface(x,y):
        z=1.008+.025*smooth(.12,.30,x)+.045*(y-1.0)
        return(x,y,z)
    samples=[(x,y)for x in[blend(-.29,.75,k/32)for k in range(33)]for y in[blend(.65,1.21,k/22)for k in range(23)]]
    _perforated_surface(name,"carWood23","Rounded center stack wood face continuous into instrument fascia",outline,holes,samples,surface,(1,1,1),flip=True)
    for loop in[outline,*holes]:
        # Thin rolled veneer edges around real openings, with a silver substrate behind.
        _cord(name,"carWood23","Continuous walnut veneer rolled edge",[surface(x,y)for x,y in loop],.0019,(1,1,1),closed=True,sides=5)
    for ob,slot,color,uv in ASSETS[name]["records"]:
        if ob.name.startswith(("Raised top switch substrate","Hazard fog and defog switch symbols")):
            ob.data.transform(Matrix.Translation(blender_point((0,.040,0))))
        if ob.name.startswith(("Rotary temperature knob","Temperature pointer")):
            ob.data.transform(Matrix.Translation(blender_point((.157,.023,-.015))))
        if ob.name.startswith("HVAC temperature scale"):
            ob.data.transform(Matrix.Translation(blender_point((.157,.023,0))))
