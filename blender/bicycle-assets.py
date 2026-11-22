"""Articulated child bicycle. Metres, game forward +Z; rider right is -X.
Photo composite is intentional: red frame, yellow basket/rim stripe; no decals.
The original Tripo scans are retained as reference, not used as one rigid shell.
"""
def build_bicycle():
    red=rgb(0xb91c25);yellow=rgb(0xf2cc27);black=rgb(0x202326)
    steel=rgb(0xbcc4c9);blue=rgb(0x429fd0);green=rgb(0x43a969)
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
    n=part("frame",hp=240,seat=(0,.772,-.245),hip=(0,.915,-.195),shoulder=(0,1.245,-.17),
           eye=(0,1.49,-.22),crank=(0,.288,-.105),front=(0,.25,.465),rear=(0,.25,-.435),
           steering=(0,.716,.36),left_grip=(.239,1.015,.278),right_grip=(-.239,1.015,.278),
           right_button=(-.218,1.051,.298),left_horn=(.181,1.071,.294),
           grip_radius=.016,grip_forward=(0,-.25,.968246),grip_up=(0,.968246,.25),
           grip_in_hand=(-.035,-.040,.032),palm_contact=(-.035,-.022,.032))
    ASSETS[n]["dimensions"]={"wheelRadius":.25,"wheelbase":.9,"width":.642,"height":1.075}
    pipe(n,"Curved step-through main tube",[(0,.671,.372),(0,.548,.281),(0,.408,.065),(0,.368,-.104),(0,.421,-.164)],.023,red)
    pipe(n,"Diagonal bottom tube",[(0,.614,.388),(0,.426,.142),(0,.288,-.105)],.021,red)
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
    # Crowned upholstery follows the rounded banana silhouette, including the nose.
    sections=[(-.245,.063,.020),(-.225,.081,.032),(-.16,.084,.036),(-.06,.079,.037),(.045,.069,.033),(.125,.058,.026),(.17,.037,.014)]
    rows=[]
    for z,w,h in catmull(sections,4):
        rows.append([(-w,-.024,z),(-w,.004,z),(-w*.92,h-.008,z),(-w*.63,h-.001,z),(0,h+.002,z),(w*.63,h-.001,z),(w*.92,h-.008,z),(w,.004,z),(w,-.024,z)])
    rows_mesh(n,"body","Banana saddle black vinyl sidewall",rows,black)
    rows=[]
    for z,w,h in catmull(sections,4):
        rows.append([(x*w,h+.003-.008*abs(x)**2,z) for x in [-.88,-.6,0,.6,.88]])
    rows_mesh(n,"body","Crowned yellow vinyl saddle top",rows,yellow,ring=False,caps=False)
    for side in [-1,1]:
        pipe(n,"Sewn black saddle piping",[(side*w*.91,h-.003,z) for z,w,h in sections],.0025,black)
        pipe(n,"Saddle underside rail",[(side*.035,-.029,-.19),(side*.034,-.035,.04),(side*.025,-.023,.12)],.0035,steel)
    rows=[]
    for z in [-.124,-.082]:
        rows.append([(-.083,-.020,z),(-.084,.016,z),(-.070,.036,z),(0,.044,z),(.070,.036,z),(.084,.016,z),(.083,-.020,z)])
    rows_mesh(n,"body","Black saddle retaining band",rows,black,ring=False,caps=False)
    n=part("backrest",hp=120)
    # Perforated flat lower legs and round upper tubing are different sections.
    for side in [-1,1]:
        for i in range(11):
            cy=.285+i*.043;verts=[];faces=[];N=16
            for layer in [-1,1]:
                for inner in [False,True]:
                    for j in range(N):
                        a=tau*j/N;dy=sin(a);dz=cos(a)
                        r=.003 if inner else min(.0215/max(abs(dy),.00001),.010/max(abs(dz),.00001))
                        verts.append((side*.079+layer*.0025,cy+r*dy,-.435+r*dz))
            for j in range(N):
                k=(j+1)%N
                faces.extend([(j,k,N+k,N+j),(2*N+j,3*N+j,3*N+k,2*N+k),(N+j,N+k,3*N+k,3*N+j),(j,2*N+j,2*N+k,k)])
            mesh(n,"steel","Pierced backrest adjustment strip",verts,faces,red,soft=False)
        ring(n,"Rear axle backrest washer",(side*.084,.25,-.435),.015,.0035,steel,segments=24)
        pipe(n,"Backrest connection sleeve",[(side*.079,.70,-.435),(side*.079,.782,-.439)],.010,red)
    pts=[(.079,.75,-.439),(.079,.934,-.46),(.076,.979,-.465)]
    for i in range(13):
        a=pi*i/12;pts.append((.076*cos(a),.979+.076*sin(a),-.465))
    pts.extend([(-.079,.934,-.46),(-.079,.75,-.439)])
    pipe(n,"Continuous U shaped backrest loop",pts,.009,red,density=3)
    box(n,"body","Rear reflector metal mount",(0,.725,-.463),(.105,.055,.011),steel,.006)
    box(n,"gloss","Rear red reflector",(0,.727,-.476),(.087,.037,.013),rgb(0xbc1f28),.007)
    n=part("steering",(0,.716,.36),hp=145)
    pipe(n,"Stem",[(0,-.06,.019),(0,.174,-.046),(0,.196,-.048)],.014,black)
    pipe(n,"Swept raised handlebar",[(-.286,.299,-.082),(-.226,.293,-.07),(-.181,.232,-.058),
         (-.12,.197,-.048),(0,.194,-.048),(.12,.197,-.048),(.181,.232,-.058),(.226,.293,-.07),(.286,.299,-.082)],.011,steel)
    pipe(n,"Forged fork crown",[(-.032,-.021,.024),(0,-.035,.024),(.032,-.021,.024)],.017,red)
    for side in [-1,1]:
        pipe(n,"Fork leg",[(side*.032,-.018,.021),(side*.039,-.18,.058),(side*.044,-.385,.106),
              (side*.044,-.466,.105)],.014,red)
        ring(n,"Front dropout",(side*.05,-.466,.105),.019,.0038,steel,segments=20)
    for side in [-1,1]:
        g=part(("left" if side>0 else "right")+"_grip",(side*.239,1.015,.278),hp=85,kind="rubber",parent="steering")
        lathe(g,"body","Closed rubber handle grip",[(-.055,.015,.015),(-.052,.016,.016),(.050,.016,.016),(.055,.0145,.0145)],black,sides=24,axis="x")
        for i in range(14):
            ring(g,"Grip rib",(side*0+(-.044+i*.0065),0,0),.016,.00065,black,segments=20)
    n=part("basket",(0,.72,.648),hp=46,kind="plastic",parent="steering")
    # Rounded continuous bucket, tapered bottom, thick walls and molded openings.
    N=128;R=24;verts=[];active=set();faces=[]
    def bpnt(j,i,inside=False):
        t=j/R;a=tau*i/N;w=.123+.044*t;d=.083+.037*t;r=.024+.010*t
        q=int((i%N)//32);u=(i%N)%32
        if u<8:
            a=q*pi/2+u*pi/16
            cx=[w-r,-w+r,-w+r,w-r][q];cz=[d-r,d-r,-d+r,-d+r][q]
            x=cx+r*cos(a);z=cz+r*sin(a)
        else:
            v=(u-8)/24
            x=[(w-r)*(1-2*v),-w,(-w+r)+2*(w-r)*v,w][q]
            z=[d,(d-r)*(1-2*v),-d,(-d+r)+2*(d-r)*v][q]
        y=.022+.223*t
        if z>0:y-=.014*(1-(abs(x)/w)**2)*t**6
        if inside:x*=1-.0035/w;z*=1-.0035/d
        return (x,y,z)
    for layer in range(2):
        for j in range(R+1):
            for i in range(N):verts.append(bpnt(j,i,bool(layer)))
    for j in range(R):
        for i in range(N):
            x,y,z=bpnt(j+.5,i+.5);front=z>.095 and abs(x)<.12;sidewall=abs(x)>.137 and abs(z)<.078
            hole=(front and .159<y<.185 and .029<abs(x)<.098) or (front and .099<y<.12 and (.025<abs(x)<.045 or .079<abs(x)<.098)) or (sidewall and .062<y<.186 and any(abs(z-v)<.0035 for v in [-.06,-.036,-.012,.012,.036,.06]))
            if not hole:active.add((j,i))
    layer=(R+1)*N
    for j,i in active:
        k=(i+1)%N;a=j*N+i;b=j*N+k;c=b+N;d=a+N
        faces.extend([(a,b,c,d),(a+layer,d+layer,c+layer,b+layer)])
        for (u,v),(jj,ii) in [((a,b),(j-1,i)),((b,c),(j,k)),((c,d),(j+1,i)),((d,a),(j,(i-1)%N))]:
            if (jj,ii) not in active:faces.append((u,u+layer,v+layer,v))
    bucket=mesh(n,"body","Molded rounded basket walls and openings",verts,faces,yellow)
    bevel(bucket,.0008,2)
    floor=[bpnt(0,i) for i in range(N)]
    mesh(n,"body","Basket floor",floor,[tuple(reversed(range(N)))],yellow,soft=False)
    lip=[];path=[Vector(bpnt(R,i)) for i in range(N)]
    for i,p in enumerate(path):
        tangent=(path[(i+1)%N]-path[(i-1)%N]).normalized()
        outward=Vector((tangent.z,0,-tangent.x)).normalized()
        lip.append([tuple(p+outward*(.006*cos(tau*j/12))+Vector((0,.006*sin(tau*j/12),0))) for j in range(12)])
    rows_mesh(n,"body","Continuous rolled basket rim",lip+[lip[0]],yellow,caps=False)
    for side in [-1,1]:
        pipe(n,"Basket mounting stay",[(side*.065,.045,-.086),(side*.050,-.075,-.235)],.0032,steel)
        box(n,"steel","Basket backing plate",(side*.047,.126,-.108),(.024,.07,.004),black,.003)
        for y in [.104,.149]:ball(n,"Basket screw",(side*.047,y,-.113),.0035,steel)
    for axle,z in [("front",.465),("rear",-.435)]:
        at=(0,.25,z)
        for key,kind,hp in [("tire","rubber",58),("rim","wheel",115)]:
            q=part(axle+"_"+key,at,hp=hp,kind=kind,parent="steering" if axle=="front" else "")
            if key=="tire":
                profile=[(-.026,.219),(-.0265,.232),(-.018,.245),(0,.248),(.018,.245),(.0265,.232),(.026,.219)]
                rows=[[(x,r*cos(tau*i/96),r*sin(tau*i/96)) for i in range(96)] for x,r in profile]
                def sidewall(p):
                    r=(p[1]*p[1]+p[2]*p[2])**.5
                    return yellow if abs(p[0])>.022 and r<.239 else black
                rows_mesh(q,"body","Black pneumatic tire",rows,black,caps=False)
                for side in [-1,1]:
                    band=[(side*.0261,.219),(side*.0268,.231),(side*.0225,.239)]
                    colored=[[(x,r*cos(tau*i/96),r*sin(tau*i/96)) for i in range(96)] for x,r in band]
                    rows_mesh(q,"body","Broad yellow tire sidewall",colored,yellow,caps=False)
                for side in [-1,1]:ring(q,"Tire bead",(side*.025,0,0),.216,.002,black,segments=64)
                for i in range(58):
                    a=tau*i/58
                    for j,x in enumerate([-.017,0,.017]):
                        ang=a+(j%2)*tau/116;cs=cos(ang);ss=sin(ang);pts=[]
                        for xx in [-.0065,.0065]:
                            for yy,zz in [(-.0025,-.0065),(-.0025,.0065),(.0025,.0065),(.0025,-.0065)]:
                                pts.append((x+xx,(.249+yy)*cs-zz*ss,(.249+yy)*ss+zz*cs))
                        mesh(q,"body","Radially aligned tire tread",pts,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],black,soft=False)
            else:
                profile=[(-.018,.200),(-.018,.212),(-.014,.214),(-.012,.206),(.012,.206),(.014,.214),(.018,.212),(.018,.200)]
                rows=[[(x,r*cos(tau*i/72),r*sin(tau*i/72)) for i in range(72)] for x,r in profile]
                rows_mesh(q,"body","Channel section painted steel rim",rows,yellow,caps=False)
                for side in [-1,1]:ring(q,"Flat silver rim brake track",(side*.018,0,0),.207,.0028,steel,segments=72)
                lathe(q,"steel","Wheel axle and hub",[(-.069,.009,.009),(-.041,.009,.009),(-.034,.027,.027),(.034,.027,.027),(.041,.009,.009),(.069,.009,.009)],steel,sides=24,axis="x")
                for i in range(28):
                    a=tau*i/28;side=1 if i%2 else -1;b=a+side*.15
                    pipe(q,"Laced steel spoke",[(side*.027,.029*cos(b),.029*sin(b)),(side*.009,.199*cos(a),.199*sin(a))],.00105,steel,density=1,sides=6)
                pipe(q,"Tire valve",[(.006,-.18,.012),(.006,-.202,.012)],.0023,black,density=1,sides=8)
                box(q,"gloss","Spoke safety reflector",(0,.114,.008),(.022,.06,.011),rgb(0xe0d9a6),.004)
        q=part(axle+"_fender",(0,.25,z),hp=39,kind="plastic",parent="steering" if axle=="front" else "")
        verts=[];N=57;W=9;start=-1.52;end=1.08 if axle=="front" else 1.26
        for layer in range(2):
            for i in range(N):
                a=start+(end-start)*i/(N-1)
                for j in range(W):
                    x=-.039+.078*j/(W-1);r=.276+.005*(1-(x/.039)**2)-layer*.0022
                    verts.append((x,r*cos(a),r*sin(a)))
        faces=[];layer=N*W
        for i in range(N-1):
            for j in range(W-1):
                a=i*W+j;b=a+1;c=b+W;d=a+W
                faces.extend([(a,b,c,d),(a+layer,d+layer,c+layer,b+layer)])
        for i in range(N-1):
            for j in [0,W-1]:
                a=i*W+j;b=a+W;faces.append((a,b,b+layer,a+layer))
        for i in [0,N-1]:
            for j in range(W-1):
                a=i*W+j;b=a+1;faces.append((a,a+layer,b+layer,b))
        mesh(q,"body","Thick crowned molded mudguard",verts,faces,green)
        for side in [-1,1]:
            lip=[]
            for i in range(N):
                a=start+(end-start)*i/(N-1);lip.append((side*.038,.276*cos(a),.276*sin(a)))
            pipe(q,"Rolled mudguard edge",lip,.0017,green,density=1,sides=8)
            pipe(q,"Mudguard steel stay",[(side*.038,.168,-.215),(side*.046,0,0)],.0022,steel)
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
        box(n,"body","Brake lever clamp",(0,0,0),(.025,.028,.031),rgb(0x345fb3),.006)
        ring(n,"Steel brake clamp band",(0,.013,-.015),.014,.002,steel,segments=24)
        pipe(n,"Curved brake lever",[(side*.009,-.012,.01),(side*.031,-.03,.046),(side*.069,-.040,.054),(side*.094,-.042,.038)],.005,rgb(0x345fb3),density=6,sides=12)
        n=part(sidekey+"_cable",(0,.716,.36),hp=60,kind="cable",parent="steering")
        pipe(n,"Bowden cable loop",[(side*.201,.286,-.043),(side*.162,.257,.102),(side*.105,.12,.186),(side*.052,-.12,.141),(side*.024,-.218,.104)] if side<0 else [(side*.201,.286,-.043),(side*.16,.20,.12),(side*.085,.065,.15),(.012,-.118,.011)],.0024,black,density=8,sides=8)
    n=part("rear_cable",hp=60,kind="cable")
    pipe(n,"Rear Bowden cable along frame",[(.012,.598,.371),(.027,.547,.281),(.027,.432,.065),(.027,.392,-.104),
         (.027,.445,-.165),(.027,.584,-.210),(.019,.496,-.452)],.0024,black,density=7,sides=8)
    pipe(n,"Rear brake cable adjuster",[(.019,.496,-.452),(.019,.477,-.452)],.0035,steel,density=1)
    n=part("siren",(0,.985,.337),hp=34,kind="siren",parent="steering")
    pipe(n,"Siren handlebar mounting clamp",[(0,-.074,-.025),(0,-.034,-.018)],.012,black)
    box(n,"body","Siren mounting bridge",(0,-.055,-.021),(.063,.008,.031),black,.003)
    case(n,"body","Molded central siren housing",[(-.024,.16,.115,.025,0),(0,.183,.132,.03,0),(.018,.164,.118,.024,0)],blue)
    for side in [-1,1]:
        for i in range(6):box(n,"body","Speaker ventilation slot",(side*.067,.02,-.033+i*.011),(.018,.002,.003),black,.001)
    lathe(n,"body","Speaker under control unit",[(-.047,.04,.04),(-.027,.046,.046)],black,sides=32)
    for x in [-.056,.056]:ball(n,"Housing screw",(x,.02,-.041),.003,steel)
    n=part("dome",(0,1.003,.337),hp=18,kind="siren",parent="steering")
    lathe(n,"gloss","Translucent hemispherical siren lens",[(0,.055,.055),(.004,.054,.054),(.008,.048,.048),(.011,.038,.038),(.013,.001,.001)],rgb(0xd6c65d),sides=48)
    for h,r in [(.004,.052),(.008,.044),(.011,.032)]:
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
    ring(n,"Chainring teeth",(-.047,0,0),.076,.006,black,segments=44)
    for side in [-1,1]:pipe(n,"Crank arm",[(side*.068,0,0),(side*.078,-side*.125,0)],.009,black)
    for side in [-1,1]:
        n=part("pedal_"+("left" if side>0 else "right"),(side*.114,.288-side*.125,-.105),hp=65,kind="plastic")
        for x in [-.032,.032]:
            box(n,"body","Pedal side rail",(x,0,0),(.012,.024,.081),black,.004)
        for z in [-.034,.034]:box(n,"body","Pedal transverse rail",(0,0,z),(.076,.024,.012),black,.004)
        for z in [-.042,.042]:box(n,"gloss","Amber pedal reflector",(0,0,z),(.052,.013,.002),rgb(0xd88c12),.001)
        for x in [-.028,0,.028]:
            for z in [-.03,.03]:ball(n,"Pedal grip stud",(x,.013,z),.003,black)
    n=part("chain_cover",(-.061,.283,-.234),hp=42,kind="plastic")
    outline=[(-.201,-.034),(-.205,.017),(-.183,.045),(-.13,.049),(.129,.094)]
    for i in range(1,26):
        a=pi/2-pi*i/25;outline.append((.129+.09*cos(a),.004+.09*sin(a)))
    outline.extend([(-.16,-.058),(-.195,-.045)])
    rows=[[(x,y,z) for z,y in outline] for x in [-.008,.008]]
    guard=rows_mesh(n,"body","Molded yellow chain guard",rows,yellow,soft=False)
    bevel(guard,.003,3)
    bpy.ops.mesh.primitive_cylinder_add(vertices=40,radius=.026,depth=.08,location=blender_point((0,.005,.129)),rotation=(0,pi/2,0))
    cutter=bpy.context.object
    mod=guard.modifiers.new("Crank axle opening","BOOLEAN");mod.operation="DIFFERENCE";mod.object=cutter
    apply(guard,mod);bpy.data.objects.remove(cutter,do_unlink=True)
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
        path=[(0,0,0),(side*.026,-.035,-.008),(side*.078,-.157,-.020),(side*.197,-.168,-.025)]
        rows=[]
        for i,p in enumerate(path):
            a=Vector(path[max(0,i-1)]);b=Vector(path[min(len(path)-1,i+1)])
            tangent=(b-a).normalized();normal=Vector((-tangent.y,tangent.x,0)).normalized()*.003
            rows.append([tuple(Vector(p)+normal*aa+Vector((0,0,bb*.014))) for aa,bb in [(-1,-1),(-1,1),(1,1),(1,-1)]])
        rows_mesh(n,"body","Bent flat steel training wheel bracket",rows,black)
        ring(n,"Training bracket axle washer",(0,0,0),.015,.003,steel,segments=24)
        pipe(n,"Training wheel axle",[(side*.185,-.168,-.025),(side*.231,-.168,-.025)],.006,steel,density=1)
        n=part("training_"+suffix,(side*.275,.083,-.46),hp=54,kind="wheel")
        ring(n,"Training wheel black tire",(0,0,0),.064,.018,black,segments=48)
        lathe(n,"body","Training wheel recessed red dish",[(-.015,.047,.047),(-.009,.057,.057),(.009,.057,.057),(.015,.047,.047)],red,sides=40,axis="x")
        lathe(n,"body","Yellow training wheel hub cap",[(-.020,.022,.022),(.020,.022,.022)],yellow,sides=32,axis="x")
        for sf in [-1,1]:ring(n,"Pressed dish rim",(sf*.012,0,0),.049,.0018,red,segments=40)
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
