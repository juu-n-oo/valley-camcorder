"""R18 photograph/FBX surface refinement and the photographed 3+3+3+3 cabin."""
from mathutils import Vector
from mathutils.bvhtree import BVHTree

# The previous .30 m taper narrowed the roof and passenger panes excessively.
def van_side(side,z,y,inset=0):
    width=vw(z);height,roof_width=vr(z)
    t=max(0,min(1,(y-1.08)/max(.1,height-1.08)))
    width-=.030*(1-max(0,min(1,(y-.25)/.83)))**2
    width-=.135*t+.025*t**4
    width+=.007*exp(-((y-1.05)/.038)**2)
    width-=.065*smooth(2.05,2.31,-z)
    return (side*(width-inset),y,z)

_old_front_roof18=front_and_roof
def front_and_roof():
    _old_front_roof18()
    # Replace the square windscreen and its rectangular seal with actual rounded corners.
    for key,labels in {
      "starex_windshield":("Broad curved windshield",),
      "starex_windscreen_frame":("Windscreen seal",)
    }.items():
        group=ASSETS[key]
        kept=[]
        for rec in group["records"]:
            if rec[0].name.startswith(labels):bpy.data.objects.remove(rec[0],do_unlink=True)
            else:kept.append(rec)
        group["records"]=kept
    loop=rounded_loop([(.015,.018),(.985,.018),(.985,.982),(.015,.982)],.088,10)
    samples=[(u,v)for u in [k/36 for k in range(1,36)]for v in [k/20 for k in range(1,20)]]
    _perforated_surface("starex_windshield","carGlass","Rounded panoramic windscreen",loop,[],samples,lambda u,v:windshield_surface(u,v),GLASS)
    _perforated_surface("starex_windscreen_frame","carPaint","Rounded windscreen aperture surround",[(-.02,-.02),(1.02,-.02),(1.02,1.02),(-.02,1.02)],[loop],[],lambda u,v:windshield_surface(u,v,-.004),WHITE)
    _cord("starex_windscreen_frame","plain","Rounded windscreen weatherstrip",[windshield_surface(u,v,.003)for u,v in loop],.012,BLACK,closed=True,sides=8)

_old_seats18=seats_and_trim
def seats_and_trim():
    _old_seats18()
    # Keep the photographed door-side trim, belts and mats; rebuild the actual seating layout.
    group=ASSETS["starex_seats"]
    for rec in group["records"][:]:
        if rec[0].name.startswith(("Rear cabin side","Rear side cup","Over-window","Front shoulder belt")):continue
        bpy.data.objects.remove(rec[0],do_unlink=True);group["records"].remove(rec)
    name="starex_seats"
    for x in (-.49,.49):chair(name,x,.63,.45)
    chair(name,0,.63,.39,small=True)
    for row,z in enumerate((-.18,-.93)):
        for x in (.07,.52):chair(name,x,z,.43)
        for side in (-1,1):
            _cord(name,"fabric","Rear shoulder belt",[(side*.70,1.66,z-.19),(side*.66,1.05,z-.21),(side*.28,.72,z+.03)],.012,BLACK,sides=5)
        # Aisle chair: backrest folds onto cushion, then the pair tips beside the bench.
        hinge=(-.235,.675,z)
        key="jump_seat_"+str(row+1)
        pad=vp(key,hinge,anchors={"pull":(-.35,-.035,.17)})
        _pill(pad,"carLeather","Aisle jump seat cushion",(-.475,.685,z),.425,.43,.105,LEATHER,"y",.46)
        _pill(pad,"carLeather","Aisle cushion stitched inset",(-.475,.744,z),.330,.34,.008,rgb(0x363c3b),"y",.43)
        _pill(pad,"plain","Aisle folding seat undertray",(-.475,.623,z),.395,.39,.026,BLACK,"y",.35)
        for zz in (z-.16,z+.16):
            _cord(pad,"carMetal","Jump seat pivot shaft",[(-.23,.665,zz),(-.65,.665,zz)],.012,CLADDING,sides=10)
        leg=vp(key+"_leg",(-.65,.625,z),parent=key)
        _cord(leg,"plain","Retracting jump seat support",[(-.65,.625,z-.06),(-.65,.38,z-.06),(-.65,.38,z+.06),(-.65,.625,z+.06)],.016,BLACK,sides=8)
        _pill(pad,"plain","Jump seat release lever",(-.59,.631,z+.18),.112,.031,.027,BLACK,"z",.4)
        for zz in (z-.10,z+.10):
            box(pad,"plain","Folded chair hinge bracket",(-.225,.64,zz),(.042,.10,.038),CLADDING,.008)
        back=vp(key+"_back",(-.475,.800,z-.20),parent=key)
        outline=_elliptic(.41,.53,.45,36)
        project=lambda u,v,d:(-.475+u,1.00+v,z-.20+d-.06*v)
        _bezel(back,"carLeather","Aisle folding backrest",outline,project,[(.88,-.046),(1,-.024),(1,.024),(.85,.046)],LEATHER,True)
        _bezel(back,"carLeather","Aisle backrest center stitching",_elliptic(.31,.33,.43,30),lambda u,v,d:project(u,v-.04,d),[(1,.047),(.93,.052)],rgb(0x333939),True)
        box(back,"plain","Jump seat operating instruction plaque",(-.475,1.03,z-.25),(.28,.23,.005),BLACK,.009)
        for yy in (.95,.98,1.01,1.04,1.07,1.10):
            _cord(back,"carLens","Seat instruction line",[(-.58,yy,z-.254),(-.38,yy,z-.254)],.0012,rgb(0xbac1b7),sides=4)
    # Full-width final three-place bench, rather than a missing third passenger row.
    for x in (-.49,0,.49):chair(name,x,-1.68,.46)
    _cord(name,"plain","Rear bench common frame",[(-.70,.43,-1.76),(.70,.43,-1.76)],.024,CLADDING,sides=9)
    # The front center back is upholstered underneath the existing table/cupholders.
    tray="starex_center_tray"
    _pill(tray,"carLeather","Front center seat back upholstery",(0,.683,.55),.367,.45,.040,LEATHER,"y",.42)
    for xx in (-.12,.12):
        _cord(tray,"carLeather","Center back seam",[(xx,.660,.38),(xx,.657,.55),(xx,.660,.73)],.002,rgb(0x5c625e),sides=5)
    ASSETS[name]["layout18"]={"capacity":12,"rows":[3,3,3,3],"aisleJumpSeats":2}

_old_engine18=engine
def engine():
    _old_engine18();name="starex_engine"
    box(name,"carBay","Pressed radiator upper tie bar",(0,1.005,2.125),(1.43,.035,.075),rgb(0xa4a9a3),.012)
    for x in (-.61,-.36,.36,.61):
        lathe(name,"carMetal","Radiator support bolt",[(0,.011,.011),(.006,.011,.011)],CHROME,10,(x,1.026,2.125),"y")
    _pill(name,"carBay","Bonnet latch bracket",(0,.99,2.15),.13,.10,.030,CLADDING,"z",.35)
    _cord(name,"carMetal","Bonnet latch loop",[(-.025,1.01,2.17),(-.025,1.05,2.17),(.025,1.05,2.17),(.025,1.01,2.17)],.006,CHROME,sides=8)
    _pill(name,"carBay","Brake booster",(-.35,1.055,1.48),.22,.22,.09,BLACK,"z",1)
    _pill(name,"carLens","Brake fluid reservoir",(-.37,1.15,1.53),.11,.10,.09,rgb(0xc1c5b1),"y",.4)
    _pill(name,"carBay","Brake reservoir cap",(-.37,1.21,1.53),.07,.05,.018,BLACK,"y",.55)
    _pill(name,"carLens","Washer filler neck",(.68,1.005,1.91),.06,.07,.18,rgb(0xb2b8a5),"y",.7)
    _pill(name,"plain","Washer filler cap",(.68,1.095,1.91),.075,.065,.015,BLACK,"y",.5)
    for x in (-.47,-.22,.06,.40):
        _cord(name,"carBay","Engine loom clipped to bulkhead",[(x,.94,1.48),(x+.06,.92,1.63),(x+.025,.89,1.76)],.008,BLACK,sides=7)
    for k in range(12):
        z=1.64+k*.020
        _cord(name,"carBay","Airbox moulded stiffener",[(.38,.984,z),(.59,.984,z)],.003,RUBBER,sides=5)
    _cord(name,"carBay","Battery positive cable",[(-.65,.972,1.91),(-.70,.96,1.80),(-.65,.90,1.62)],.010,rgb(0x6b2c25),sides=7)

_old_fit18=fit_starex_scan
def fit_starex_scan():
    _old_fit18()
    # Keep a single coherent fitting field on adjoining panels, seals and liners.
    report={"method":"coherent symmetric FBX field on every panel and pivot","roundedWindscreen":True,"roofSideTaperMetres":.16,"capacity":12,"aisleJumpSeats":2}
    ASSETS["starex_body"]["refinement18"]=report
    ASSETS["starex_body"]["source"]["refinement18"]=report
    (OUT/"refinement18.json").write_text(json.dumps(report,indent=2),encoding="utf8")
