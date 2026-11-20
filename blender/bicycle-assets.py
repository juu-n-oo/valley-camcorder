"""Articulated child bicycle. Metres, game forward +Z; rider right is -X.
Photo composite is intentional: red frame, yellow basket/rim stripe; no decals.
The original Tripo scans are retained as reference, not used as one rigid shell.
"""
def build_bicycle():
    red=rgb(0xb91c25);yellow=rgb(0xf2cc27);black=rgb(0x202326)
    steel=rgb(0xa6aab0);blue=rgb(0x269ec4);green=rgb(0x2b9a65)
    def part(key,at=(0,0,0),hp=75,kind="metal",parent="",**anchors):
        n=asset("bicycle_"+key,"Child bicycle")
        ASSETS[n]["source"]={"at":at,"hp":hp,"kind":kind,"parent":parent}
        ASSETS[n]["anchors"]=anchors
        return n
    def pipe(n,label,points,r,color,slot="body",density=5,sides=16):
        return tube(n,slot,label,[(p,r,r) for p in points],color,sides=sides,density=density)
    def ring(n,label,center,major,minor,color,axis="x",start=0,end=tau,segments=64):
        x,y,z=center;rows=[]
        for i in range(segments+1):
            a=start+(end-start)*i/segments
            rows.append([(x+minor*cos(b),y+(major+minor*sin(b))*cos(a),z+(major+minor*sin(b))*sin(a))
                         if axis=="x" else (x+(major+minor*sin(b))*cos(a),y+minor*cos(b),z+(major+minor*sin(b))*sin(a))
                         for b in [tau*j/10 for j in range(10)]])
        return rows_mesh(n,"body",label,rows,color,caps=end-start<tau-.01)
    def ball(n,label,at,r,color):
        return lathe(n,"body",label,[(-r,.001,.001),(-r*.8,r*.6,r*.6),(0,r,r),(r*.8,r*.6,r*.6),(r,.001,.001)],color,sides=12,center=at)
    n=part("frame",hp=240,seat=(0,.756,-.245),hip=(0,.88,-.255),shoulder=(0,1.245,-.17),
           eye=(0,1.49,-.22),crank=(0,.288,-.105),front=(0,.25,.465),rear=(0,.25,-.435),
           steering=(0,.716,.36),left_grip=(.239,1.015,.278),right_grip=(-.239,1.015,.278),
           right_button=(-.218,1.051,.298),left_horn=(.181,1.059,.294))
    ASSETS[n]["dimensions"]={"wheelRadius":.25,"wheelbase":.9,"width":.642,"height":1.075}
    pipe(n,"Curved step-through main tube",[(0,.675,.33),(0,.5,.2),(0,.375,.015),(0,.36,-.2),(0,.415,-.24)],.023,red)
    pipe(n,"Diagonal bottom tube",[(0,.615,.35),(0,.415,.12),(0,.288,-.105)],.021,red)
    pipe(n,"Seat tube",[(0,.288,-.105),(0,.51,-.185),(0,.677,-.238)],.022,red)
    pipe(n,"Black adjustable seat post",[(0,.64,-.226),(0,.734,-.253)],.014,black)
    for side in [-1,1]:
        pipe(n,"Paired chain stay",[(side*.039,.288,-.105),(side*.065,.25,-.435)],.0115,red)
        pipe(n,"Paired seat stay",[(side*.021,.576,-.209),(side*.065,.25,-.435)],.0105,red)
        ring(n,"Rear dropout washer",(side*.072,.25,-.435),.023,.004,steel,segments=20)
    pipe(n,"Head tube",[(0,.603,.391),(0,.726,.357)],.029,red)
    for y,z in [(.605,.39),(.722,.357)]:
        lathe(n,"steel","Headset bearing collar",[(-.008,.034,.034),(.008,.034,.034)],steel,sides=32,center=(0,y,z))
    lathe(n,"steel","Bottom bracket",[(-.062,.028,.028),(.062,.028,.028)],black,sides=32,center=(0,.288,-.105),axis="x")
    n=part("saddle",(0,.733,-.26),hp=100,kind="rubber")
    case(n,"body","Banana saddle black vinyl",[(-.036,.154,.423,.035,-.035),(.008,.172,.441,.038,-.035),(.03,.155,.423,.032,-.035)],black)
    box(n,"body","Plain yellow saddle top",(0,.028,-.047),(.139,.013,.389),yellow,.018)
    for side in [-1,1]:
        pipe(n,"Saddle piping",[(side*.067,.038,.135),(side*.079,.038,-.07),(side*.063,.038,-.228)],.0028,black)
    box(n,"body","Unlettered saddle retaining strap",(0,.041,-.103),(.168,.006,.042),black,.003)
    n=part("backrest",(0,0,0),hp=120)
    for side in [-1,1]:
        pipe(n,"Tall U-loop rear support",[(side*.079,.254,-.435),(side*.079,.765,-.455),(side*.079,.979,-.42),
             (side*.05,1.026,-.414),(0,1.039,-.414)],.009,red,density=5)
        for y in [.36,.41,.46,.51,.56,.61,.66,.71]:
            ball(n,"Seat height adjustment bolt",(side*.09,y,-.438),.0032,steel)
    box(n,"gloss","Rear red reflector",(0,.727,-.489),(.085,.038,.012),rgb(0xbc1f28),.008)
    n=part("steering",(0,.716,.36),hp=145)
    pipe(n,"Stem",[(0,-.06,.019),(0,.174,-.046),(0,.196,-.048)],.014,black)
    pipe(n,"Swept raised handlebar",[(-.286,.299,-.082),(-.226,.293,-.07),(-.181,.232,-.058),
         (-.12,.197,-.048),(0,.194,-.048),(.12,.197,-.048),(.181,.232,-.058),(.226,.293,-.07),(.286,.299,-.082)],.012,steel)
    for side in [-1,1]:
        pipe(n,"Fork leg",[(side*.032,-.018,.021),(side*.039,-.18,.058),(side*.044,-.385,.106),
              (side*.044,-.466,.105)],.014,red)
        ring(n,"Front dropout",(side*.05,-.466,.105),.019,.0038,steel,segments=20)
    for side in [-1,1]:
        g=part(("left" if side>0 else "right")+"_grip",(side*.239,.999,.28),hp=85,kind="rubber",parent="steering")
        lathe(g,"body","Closed rubber handle grip",[(-.052,.017,.017),(-.048,.019,.019),(.048,.019,.019),(.054,.016,.016)],black,sides=24,axis="x")
        for i in range(14):
            ring(g,"Grip rib",(side*0+(-.044+i*.0065),0,0),.0189,.0009,black,segments=20)
    n=part("basket",(0,.72,.648),hp=46,kind="plastic",parent="steering")
    # Thick molded plastic walls with open hand/drain slots, not a wire basket.
    def basket_wall(label,front):
        # A grid models both surfaces and the thickness around every slot.
        rows=14;cols=24;verts=[];faces=[]
        for layer in range(2):
            for j in range(rows+1):
                y=.025+j*.225/rows
                for i in range(cols+1):
                    u=-1+2*i/cols
                    if front:
                        x=u*(.136+y*.13);z=(.09+y*.13)+(layer-.5)*.004
                        yy=y-.018*(1-u*u)*(j==rows)
                        verts.append((x,yy,z))
                    else:
                        x=(.133+y*.15)+(layer-.5)*.004;z=u*(.085+y*.15)
                        verts.append((x,y,z))
        active=set()
        for j in range(rows):
            for i in range(cols):
                # Long front slots; tighter side drainage slots.
                hole=(front and j in (3,4,8) and (3<=i<=9 or 14<=i<=20)) or (
                    not front and 3<=j<=10 and i in (4,7,10,13,16,19))
                if not hole:active.add((i,j))
        layer_size=(rows+1)*(cols+1)
        for i,j in active:
            a=j*(cols+1)+i;b=a+1;c=b+cols+1;d=a+cols+1
            faces.extend([(a,b,c,d),(a+layer_size,d+layer_size,c+layer_size,b+layer_size)])
            for edge,neighbor in [((a,b),(i,j-1)),((b,c),(i+1,j)),((c,d),(i,j+1)),((d,a),(i-1,j))]:
                if neighbor not in active:
                    u,v=edge;faces.append((u,u+layer_size,v+layer_size,v))
        if label.endswith("back") or label.endswith("left"):
            axis=2 if front else 0
            verts=[tuple(-v if k==axis else v for k,v in enumerate(p)) for p in verts]
        mesh(n,"body",label,verts,faces,yellow,soft=False)
    for wall in ["front","back"]:basket_wall("Molded basket "+wall,True)
    for wall in ["left","right"]:basket_wall("Molded basket "+wall,False)
    box(n,"body","Basket drainage floor",(0,.02,0),(.272,.012,.183),yellow,.004)
    for z in [-.123,.123]:
        pipe(n,"Thick basket rolled lip",[(-.168,.248,z),(0,.231,z+.003),(.168,.248,z)],.008,yellow)
    for side in [-1,1]:
        pipe(n,"Side lip",[(side*.17,.248,-.123),(side*.17,.248,.123)],.008,yellow)
        pipe(n,"Basket mounting steel stay",[(side*.055,.06,-.118),(side*.038,-.084,-.238)],.0036,steel)
        box(n,"steel","Basket backing plate",(side*.046,.12,-.12),(.022,.065,.006),black,.002)
        for y in [.1,.143]:ball(n,"Basket screw",(side*.046,y,-.125),.004,steel)
    for axle,z in [("front",.465),("rear",-.435)]:
        at=(0,.25,z)
        for key,kind,hp in [("tire","rubber",58),("rim","wheel",115)]:
            q=part(axle+"_"+key,at,hp=hp,kind=kind,parent="steering" if axle=="front" else "")
            if key=="tire":
                ring(q,"Rounded black pneumatic tire",(0,0,0),.225,.025,black,segments=72)
                for side in [-1,1]:ring(q,"Yellow sidewall stripe",(side*.022,0,0),.224,.0048,yellow,segments=72)
                for i in range(52):
                    a=tau*i/52
                    for x in [-.012,.012]:
                        box(q,"body","Knobby tread",(x,.249*cos(a),.249*sin(a)),(.017,.008,.012),black,.002)
            else:
                ring(q,"Yellow painted steel rim",(0,0,0),.203,.011,yellow,segments=64)
                for side in [-1,1]:ring(q,"Rim braking track",(side*.012,0,0),.208,.0028,steel,segments=64)
                lathe(q,"steel","Wheel axle and hub",[(-.069,.009,.009),(-.041,.009,.009),(-.034,.027,.027),(.034,.027,.027),(.041,.009,.009),(.069,.009,.009)],steel,sides=24,axis="x")
                for i in range(28):
                    a=tau*i/28;side=1 if i%2 else -1;b=a+side*.15
                    pipe(q,"Laced steel spoke",[(side*.027,.029*cos(b),.029*sin(b)),(side*.009,.199*cos(a),.199*sin(a))],.00105,steel,density=1,sides=6)
                pipe(q,"Tire valve",[(.006,-.18,.012),(.006,-.202,.012)],.0023,black,density=1,sides=8)
                box(q,"gloss","Spoke safety reflector",(0,.114,.008),(.022,.06,.011),rgb(0xe0d9a6),.004)
        q=part(axle+"_fender",(0,.25,z),hp=39,kind="plastic",parent="steering" if axle=="front" else "")
        rows=[]
        for i in range(39):
            a=-1.10+2.34*i/38
            rows.append([(x,.279*cos(a)-.003*abs(x)/.035,.279*sin(a)) for x in [-.039,-.033,0,.033,.039]])
        rows_mesh(q,"body","Curved molded mudguard",rows,green,ring=False,caps=False)
        for side in [-1,1]:
            pipe(q,"Fender steel stay",[(side*.039,.167,-.215),(side*.048,0,0)],.0024,steel)
        q=part(axle+"_brake",(0,.469,z-.017),hp=52,kind="brake",parent="steering" if axle=="front" else "")
        pipe(q,"Brake mounting bridge",[(-.04,0,0),(0,.027,0),(.04,0,0)],.005,steel)
        for side in [-1,1]:
            arm=part(axle+"_caliper_"+("left" if side>0 else "right"),(side*.034,.469,z-.017),hp=52,kind="brake",parent=axle+"_brake")
            pipe(arm,"Pivoted caliper arm",[(0,.022,0),(side*.012,-.018,0),(side*.001,-.038,0)],.0048,steel,density=4,sides=10)
            box(arm,"body","Rim brake rubber pad",(-side*.012,-.035,.011),(.009,.015,.029),black,.003)
            ball(arm,"Brake pivot bolt",(0,0,-.007),.006,steel)
    for side in [-1,1]:
        sidekey="left" if side>0 else "right"
        n=part(sidekey+"_lever",(side*.207,1.002,.293),hp=64,kind="brake",parent="steering")
        box(n,"body","Brake lever clamp",(0,0,0),(.024,.026,.029),black,.006)
        pipe(n,"Curved brake lever",[(side*.009,-.012,.01),(side*.039,-.03,.047),(side*.076,-.038,.046),(side*.091,-.028,.028)],.0052,black,density=6,sides=12)
        n=part(sidekey+"_cable",(0,.716,.36),hp=60,kind="cable",parent="steering")
        pipe(n,"Bowden cable loop",[(side*.201,.286,-.043),(side*.162,.257,.102),(side*.105,.12,.186),(side*.052,-.12,.141),
             (side*.024,-.218,.104 if side<0 else -.34)],.0024,black,density=8,sides=8)
    n=part("siren",(0,.985,.337),hp=34,kind="siren",parent="steering")
    pipe(n,"Siren handlebar mounting clamp",[(0,-.074,-.025),(0,-.034,-.018)],.012,black)
    box(n,"body","Siren mounting bridge",(0,-.055,-.021),(.063,.008,.031),black,.003)
    case(n,"body","Molded central siren housing",[(-.024,.16,.115,.025,0),(0,.183,.132,.03,0),(.018,.164,.118,.024,0)],blue)
    for side in [-1,1]:
        for i in range(6):box(n,"body","Speaker ventilation slot",(side*.067,.02,-.033+i*.011),(.018,.002,.003),black,.001)
    lathe(n,"body","Speaker under control unit",[(-.047,.04,.04),(-.027,.046,.046)],black,sides=32)
    for x in [-.056,.056]:ball(n,"Housing screw",(x,.02,-.041),.003,steel)
    n=part("dome",(0,1.003,.337),hp=18,kind="siren",parent="steering")
    lathe(n,"gloss","Translucent hemispherical siren lens",[(0,.052,.052),(.012,.05,.05),(.027,.039,.039),(.039,.015,.015),(.041,.001,.001)],rgb(0xd6c65d),sides=48)
    for h,r in [(.008,.05),(.019,.044),(.029,.033)]:
        ring(n,"Concentric molded lens ring",(0,h,0),r,.0015,rgb(0xe9d992),axis="y",segments=48)
    n=part("button",(-.218,1.051,.298),hp=28,kind="siren",parent="steering")
    pipe(n,"Button clamp foot",[(0,-.037,0),(0,-.01,0)],.008,black)
    ring(n,"Button split handle clamp",(0,-.033,0),.014,.0025,black,segments=24)
    lathe(n,"body","Right button collar",[(-.017,.013,.013),(0,.013,.013)],black,sides=24)
    lathe(n,"gloss","Red thumb push button",[(0,.011,.011),(.007,.011,.011),(.009,.008,.008)],red,sides=24)
    n=part("siren_wire",(0,.716,.36),hp=32,kind="siren",parent="steering")
    pts=[(-.218,.332,-.062),(-.206,.315,-.067)]
    for i in range(101):
        t=i/100;a=t*tau*5
        pts.append((-.207+t*.16,.255-.06*t+.016*cos(a),-.054+.016*sin(a)))
    pts.extend([(-.038,.249,-.032),(-.038,.266,-.013)])
    pipe(n,"Coiled red-button electrical wire",pts,.0018,black,density=1,sides=7)
    n=part("horn",(.181,1.035,.294),hp=30,kind="plastic",parent="steering")
    pipe(n,"Horn clamp stem",[(0,-.082,0),(0,-.012,0)],.007,black)
    ring(n,"Horn split handle clamp",(0,-.082,0),.014,.003,black,segments=24)
    ball(n,"Horn clamp bolt",(.018,-.082,0),.004,steel)
    lathe(n,"body","Green ET pneumatic horn base",[(-.018,.018,.018),(-.008,.033,.033),(.007,.032,.032),(.016,.026,.026)],green,sides=40)
    lathe(n,"body","Flexible black squeeze dome",[(.013,.026,.026),(.024,.022,.022),(.033,.014,.014),(.036,.001,.001)],black,sides=40)
    for h,r in [(.017,.025),(.023,.022),(.029,.017)]:ring(n,"Horn concentric rubber bellows",(0,h,0),r,.001,black,axis="y",segments=32)
    n=part("crank",(0,.288,-.105),hp=105)
    lathe(n,"steel","Crank axle",[(-.09,.012,.012),(.09,.012,.012)],steel,sides=24,axis="x")
    ring(n,"Chainring teeth",(.047,0,0),.076,.006,black,segments=44)
    for side in [-1,1]:pipe(n,"Crank arm",[(side*.068,0,0),(side*.078,-side*.125,0)],.009,black)
    for side in [-1,1]:
        n=part("pedal_"+("left" if side>0 else "right"),(side*.114,.288-side*.125,-.105),hp=65,kind="plastic")
        for x in [-.032,.032]:
            box(n,"body","Pedal side rail",(x,0,0),(.012,.024,.081),black,.004)
        for z in [-.034,.034]:box(n,"body","Pedal transverse rail",(0,0,z),(.076,.024,.012),black,.004)
        for z in [-.042,.042]:box(n,"gloss","Amber pedal reflector",(0,0,z),(.052,.013,.002),rgb(0xd88c12),.001)
        for x in [-.028,0,.028]:
            for z in [-.03,.03]:ball(n,"Pedal grip stud",(x,.013,z),.003,black)
    n=part("chain_cover",(.061,.283,-.234),hp=42,kind="plastic")
    outline=[(-.185,.002),(-.175,.051),(-.116,.071),(.113,.096),(.18,.075),(.204,.014),(.19,-.054),(.125,-.079),(-.139,-.048)]
    rows=[]
    for x in [-.009,.009]:rows.append([(x,y,z) for z,y in outline])
    rows_mesh(n,"body","Unlettered yellow molded chain guard",rows,yellow)
    for z in [-.153,.12]:ball(n,"Chain cover screw",(.012,.002,z),.0032,steel)
    # Visible chain on the uncovered side, tensioner, axle nuts.
    n=part("chain",(-.049,.25,-.27),hp=75)
    for j in range(39):
        t=j/38
        for y in [-.026,.05]:
            box(n,"steel","Drive chain link",(0,y,-.165+t*.33),(.006,.006,.011),black,.001)
    for side in [-1,1]:
        suffix="left" if side>0 else "right"
        n=part("training_arm_"+suffix,(side*.064,.25,-.435),hp=85)
        pipe(n,"Steel training wheel bracket",[(0,0,0),(side*.096,-.075,-.01),(side*.191,-.168,-.025)],.010,black)
        for i in range(4):ball(n,"Training height bolt",(side*.11,-.073-i*.018,-.01),.004,steel)
        n=part("training_"+suffix,(side*.275,.083,-.46),hp=54,kind="wheel")
        ring(n,"Training wheel black tire",(0,0,0),.064,.018,black,segments=32)
        lathe(n,"body","Training wheel colored dish",[(-.016,.054,.054),(.016,.054,.054)],red if side>0 else yellow,sides=32,axis="x")
        ball(n,"Colored hub cap",(side*.018,0,0),.025,yellow if side>0 else red)
    colors=[0xee7893,0x79cda4,0xe7d76c,0x9b88c8,0x70b9d5]
    for i,color in enumerate(colors):
        n=part("bead_"+str(i),hp=8,kind="plastic")
        # Clipped two-piece flower-like bead; spoke passes through the X hole.
        lathe(n,"gloss","Spoke bead central barrel",[(-.004,.0065,.0065),(.004,.0065,.0065)],rgb(color),sides=12,axis="x")
        for j in range(5):
            a=tau*j/5;ball(n,"Bead petal",(0,.005*cos(a),.005*sin(a)),.005,rgb(color))
    # Reusable anatomical clothing segments for visible legs and physical ragdoll.
    for key,length,width,color in [("thigh",.42,.067,0x343948),("shin",.43,.051,0x343948),("torso",.43,.155,0x255e60),("upper_arm",.325,.044,0x255e60),("forearm",.296,.035,0x255e60)]:
        n=part("rider_"+key,hp=100,kind="rider")
        lathe(n,"body","Rider "+key,[(-length*.5,width*.8,width*.8),(-length*.42,width,width),(length*.35,width*.9,width*.9),(length*.5,width*.72,width*.72)],rgb(color),sides=20)
    n=part("rider_boot",hp=100,kind="rider")
    box(n,"body","Brown rider boot",(0,0,.045),(.096,.105,.227),rgb(0x7d6d53),.025)
    box(n,"body","Dark boot sole",(0,-.046,.045),(.101,.014,.232),black,.009)


    n=part("rider_head",hp=100,kind="rider")
    lathe(n,"body","Rider physical head",[(-.10,.047,.063),(-.06,.074,.076),(.028,.077,.081),(.087,.052,.058),(.102,.001,.001)],rgb(0xb28670),sides=24)
