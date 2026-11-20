"""Die-cast silhouettes authored from the twelve supplied miniature photographs.

Coordinates are metres, nose toward -Z, wheels below the body. Livery is
deliberately independent of body shape; every variant uses the same loading datum.
"""


def build_minicars():
    from mathutils import Matrix
    from math import atan2, radians
    import json
    black, rubber, chrome = rgb(0x171d1f), rgb(0x1e2225), rgb(0xc8ced0)
    gold, lens = rgb(0xcfa94f), rgb(0xe6e4d6)
    variants = [
        ("low_coupe", 0x218558, .0755, .0315, .0243, -.0070, .012, 0xf0cd48, 5, "07"),
        ("japanese_fastback", 0x224774, .0760, .0320, .0270, -.0060, .013, 0x384e5b, 8, ""),
        ("wide_roadster", 0x275381, .0737, .0330, .0252, -.0030, .014, 0x6c8293, 6, "54"),
        ("classic_roadster", 0x272b30, .0735, .0325, .0254, -.0025, .014, 0x3e4447, 5, "2"),
        ("box_coupe", 0xe9e6d9, .0740, .0322, .0287, -.0068, .014, 0x333c42, 5, "24"),
        ("long_nose_gt", 0xbec7c8, .0778, .0325, .0253, -.0003, .017, 0x3c5059, 5, "26"),
    ]

    def cross_section(z, half, bottom, belt, top):
        return [(-half*.82,top,z),(half*.82,top,z),(half,belt,z),
                (half,bottom,z),(half*.77,bottom-.0004,z),(-half*.77,bottom-.0004,z),
                (-half,bottom,z),(-half,belt,z)]

    def text_badge(name, text, at, side, color, size):
        curve=bpy.data.curves.new("Cast racing number","FONT")
        curve.body=text;curve.align_x="CENTER";curve.align_y="CENTER";curve.size=size
        curve.extrude=.000025;curve.resolution_u=3
        obj=bpy.data.objects.new("Racing number "+text,curve)
        ASSETS[name]["collection"].objects.link(obj)
        x=Vector(blender_point((0,0,-side)));y=Vector(blender_point((0,1,0)));z=Vector(blender_point((side,0,0)))
        obj.matrix_world=Matrix(((*x,0),(*y,0),(*z,0),(0,0,0,1))).transposed()
        obj.location=blender_point(at)
        bpy.ops.object.select_all(action="DESELECT");obj.select_set(True);bpy.context.view_layer.objects.active=obj
        bpy.ops.object.convert(target="MESH")
        obj.data.transform(obj.matrix_world);obj.matrix_world=Matrix.Identity(4)
        obj.data.materials.append(material("body",color))
        ASSETS[name]["records"].append((obj,"body",color,None))
        obj.select_set(False)

    for i,(shape,paint,length,width,height,cabin_front,cabin_back,glazing,spokes,number) in enumerate(variants):
        name=asset(f"minicar_{i}","Photo reference die-cast miniatures")
        group=ASSETS[name];body=rgb(paint);glass=rgb(glazing)
        half=width/2;front=-length/2;rear=length/2
        axles=(-length*.307,length*.303);wheel_r=.0077 if i==0 else .0081;wheel_y=wheel_r+.0006
        arch_r=wheel_r+.00105;wheel_x=half*.94
        group["dimensions"]={"length":length,"width":width+.0026,"height":height,"wheelRadius":wheel_r}
        group["anchors"]={"upright":[0,1,0],"front":[0,0,-1],"pinch":[[-half,.016,.002],[half,.016,.002]],"sole":[0,0,0]}
        group["source"]={"reference":"User miniature photographs 21–32","silhouette":shape,"wheelsDown":True,
                         "features":["open wheel arches","separate tyre and rim","fender flares","glazing and pillars","door seams","lamps","model-specific roof and tail"]}
        box(name,"body","Dark underbody", [0,.0055,0],[width*.77,.0035,length*.93],black,.0007)
        zs=sorted(set([front,front+.0015,front+.004,rear-.004,rear-.0015,rear]+
                     [front+length*j/56 for j in range(57)]+
                     [z+arch_r*cos(pi*j/16) for z in axles for j in range(17)]))
        rows=[]
        for z in zs:
            nose=smooth(front,front+.006,z);tail=1-smooth(rear-.006,rear,z)
            taper=(.72+.28*nose) if i==5 else (.81+.19*nose) if i==0 else .90+.10*min(nose,tail)
            flare=max(exp(-((z-a)/.011)**4) for a in axles)*(.00115 if i in (2,3,4) else .00065)
            bottom=.0047
            for a in axles:
                dz=abs(z-a)
                if dz<arch_r:bottom=max(bottom,wheel_y+sqrt(max(0,arch_r*arch_r-dz*dz)))
            belt=.0161 if i in (1,4) else .0147
            hood=.0190 if i==4 else .0174 if i==1 else .0169
            top=hood+.0007*exp(-((z-front*.55)/.015)**2)
            if i==0:top-=.0011*(1-nose)
            outer=max(belt,bottom+.0010)
            rows.append(cross_section(z,half*taper+flare,bottom,outer,top))
        rows_mesh(name,"body","Cast shell with four open wheel arches",rows,body,soft=True)
        # Rolled arch lips follow the same physical opening, rather than painted circles.
        for side in (-1,1):
            for a in axles:
                tube(name,"body","Raised fender arch",[
                    ((side*(half+.0011),wheel_y+arch_r*sin(pi*j/24),a+arch_r*cos(pi*j/24)),.00048,.00042)
                    for j in range(25)],tone(body,1.10),sides=6,density=1)
            box(name,"body","Rocker sill",[side*(half-.0006),.0059,0],[.0016,.0022,length*.39],tone(body,.82),.00045)
        # Roof and separate windscreen, rear glass and side windows.
        roof_front=cabin_front+.0057;roof_back=cabin_back-.0034
        if i==0:roof_front=cabin_front+.004;roof_back=cabin_back-.001
        if i in (2,3):roof_front=cabin_front+.0035;roof_back=cabin_back-.002
        base_y=.0180 if i==4 else .0173
        cabin_rows=[
            cross_section(cabin_front,half*.90,base_y-.0005,base_y,base_y+.0002),
            cross_section(roof_front,half*.73,height-.0011,height-.0006,height),
            cross_section(roof_back,half*.72,height-.0011,height-.0006,height),
            cross_section(cabin_back+.006 if i in (1,5) else cabin_back,half*.87,base_y-.0004,base_y,base_y+.0001)]
        rows_mesh(name,"body","Window glazing and sloped cabin",cabin_rows,glass,soft=False)
        rows_mesh(name,"body","Painted curved roof",[
            cross_section(roof_front-.0006,half*.75,height-.0010,height-.0003,height+.0002),
            cross_section(roof_front+.002,half*.73,height-.0004,height+.00015,height+.0006),
            cross_section(roof_back-.001,half*.72,height-.0004,height+.00015,height+.0006),
            cross_section(roof_back+.0005,half*.74,height-.0010,height-.0003,height+.0002)],tone(body,1.04),soft=True)
        for side in (-1,1):
            for label,a,b in [
                ("Windscreen A pillar",(side*half*.90,base_y,cabin_front),(side*half*.74,height,roof_front)),
                ("Rear roof C pillar",(side*half*.74,height,roof_back),(side*half*.88,base_y,cabin_back+.006 if i in (1,5) else cabin_back))]:
                tube(name,"body",label,[(a,.00065,.00055),(b,.00070,.00055)],body,sides=6,density=1)
            if i in (1,4):
                z=(roof_front+roof_back)*.52
                tube(name,"body","Thin side window divider",[
                    ((side*half*.86,base_y,z),.00032,.00029),((side*half*.74,height-.0005,z),.00032,.00029)],chrome,sides=6,density=1)
            # Door outline, handles, quarter emblems and fender mirrors.
            door_front=cabin_front-.001;door_back=cabin_back-.003
            for z in (door_front,door_back):
                tube(name,"body","Recessed door shut line",[
                    ((side*(half+.00012),.0075,z),.00013,.00013),((side*(half+.0001),base_y-.0004,z),.00013,.00013)],tone(body,.42),sides=4,density=1)
            box(name,"body","Chrome door handle",[side*(half+.00033),.0161,door_back-.0025],[.0007,.0008,.0037],chrome,.00025)
            mirror_z=front+.012
            if i in (1,5):
                tube(name,"body","Fender mirror stalk",[
                    ((side*half*.86,.0185,mirror_z),.00035,.00030),((side*(half+.001),.021,mirror_z),.00035,.00030)],chrome,sides=6,density=1)
                lathe(name,"body","Round fender mirror",[(0,.0012,.0012),(side*.0008,.0014,.0014)],chrome,sides=12,center=(side*(half+.001),.0214,mirror_z),axis="x")
            if i in (1,5):
                # The broad painted C-pillar, separate from the rear glazing.
                mesh(name,"body","Painted fastback quarter pillar",[
                    (side*half*.75,height-.0005,roof_back-.001),
                    (side*half*.88,base_y,cabin_back+.006),
                    (side*half*.87,base_y,cabin_back-.003)],[(0,1,2)],body,soft=False)
            if i==1:
                lathe(name,"body","Circular quarter emblem",[(0,.00115,.00115),(side*.00017,.00085,.00085)],chrome,sides=16,center=(side*(half+.0003),.0202,cabin_back+.003),axis="x")
        # Wheels use open spokes with a dark brake cavity and a separate axle.
        for a in axles:
            lathe(name,"body","Steel axle",[(-wheel_x,.00055,.00055),(wheel_x,.00055,.00055)],black,sides=8,center=(0,wheel_y,a),axis="x")
            for side in (-1,1):
                x=side*wheel_x
                lathe(name,"body","Rounded rubber tyre",[(side*-.0018,wheel_r*.86,wheel_r*.86),(side*-.0013,wheel_r,wheel_r),
                     (side*.0020,wheel_r,wheel_r),(side*.0026,wheel_r*.88,wheel_r*.88)],rubber,sides=36,center=(x,wheel_y,a),axis="x")
                rim=gold if i in (1,5) else rgb(0x78cdd1) if i==2 else chrome if i in (0,3) else gold
                lathe(name,"body","Polished rim lip",[(side*.00265,wheel_r*.75,wheel_r*.75),(side*.00295,wheel_r*.75,wheel_r*.75),
                     (side*.0030,wheel_r*.64,wheel_r*.64)],rim,sides=36,center=(x,wheel_y,a),axis="x",caps=False)
                lathe(name,"body","Recessed brake and wheel barrel",[(side*.0023,wheel_r*.64,wheel_r*.64),
                     (side*.0024,wheel_r*.64,wheel_r*.64)],black,sides=24,center=(x,wheel_y,a),axis="x")
                for k in range(spokes):
                    angle=tau*k/spokes
                    inner=.0015;outer=wheel_r*.67;spread=.00064 if spokes>5 else .00095
                    points=[]
                    for xx in (x+side*.00255,x+side*.00290):
                        for r,off in ((inner,-spread),(outer,-spread*.72),(outer,spread*.72),(inner,spread)):
                            points.append((xx,wheel_y+r*cos(angle)+off*sin(angle),a+r*sin(angle)-off*cos(angle)))
                    mesh(name,"body","Cast open wheel spoke",points,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],rim)
                lathe(name,"body","Wheel hub",[(0,.0017,.0017),(side*.0033,.0013,.0013)],chrome,sides=12,center=(x,wheel_y,a),axis="x")
        # Shape-specific lamps, grilles, bumpers and tail.
        box(name,"body","Inset front grille",[0,.0098 if i==5 else .0117,front-.00015],[width*(.60 if i==5 else .75),.0038 if i==5 else .0049,.0009],black,.00045)
        for j in range(0 if i==5 else 4):
            box(name,"body","Fine grille slat",[0,.0099+j*.00105,front-.00068],[width*.72,.00022,.00035],chrome)
        for side in (-1,1):
            if i in (1,2,3,4):
                count=2 if i==4 else 1
                for k in range(count):
                    xx=side*(width*.32+(k-.5)*.0036 if count==2 else width*.33)
                    lathe(name,"body","Round headlamp bezel",[(0,.0024,.0024),(-.00055,.0021,.0021)],chrome,sides=20,center=(xx,.0141,front-.00020),axis="z")
                    lathe(name,"body","Headlamp lens",[(0,.0018,.0018),(-.00065,.0017,.0017)],lens,sides=20,center=(xx,.0141,front-.00025),axis="z")
            elif i==5:
                lathe(name,"body","Recessed oval GT lamp",[(0,.0028,.0022),(-.0006,.0023,.0018)],lens,sides=24,center=(side*width*.30,.0148,front-.0008),axis="z")
            else:
                box(name,"body","Slender swept headlight",[side*width*.33,.0167,front+.0002],[.0072,.00165,.0009],lens,.0006)
            for j in range(3 if i in (2,3) else 2):
                if i==4:
                    box(name,"body","Rectangular triple tail lamp",[side*(width*.28+(j-.5)*.0035),.0129,rear+.0004],[.0026,.0025,.0005],rgb(0xb53635),.0002)
                else:
                    lathe(name,"body","Round red tail lamp",[(0,.0011,.0011),(.00045,.0010,.0010)],rgb(0xaa2d29),sides=12,
                        center=(side*(width*.27+j*.0026),.0135,rear),axis="z")
        for z in (front,rear):
            box(name,"body","Chrome bumper lip",[0,.0079,z],[width*.93,.0015,.0016],chrome,.0005)
        box(name,"body","Recessed rear number plate",[0,.0113,rear+.0007],[.0068,.0028,.0004],rgb(0xe5dfc9),.0002)
        if i in (1,4):
            box(name,"body","Rear ducktail spoiler",[0,.021,rear-.002],[width*.98,.0019,.0036],body,.0005)
        if i in (0,2,3,4,5):
            stripe=rgb(0xe39bb6) if i==2 else rgb(0x2e8659) if i==5 else rgb(0xe2e5d7) if i==3 else rgb(0x26313b)
            for side in (-1,1):
                box(name,"body","Door racing stripe",[side*(half+.00025),.0106,0],[.00025,.0018,length*.51],stripe)
                if number:
                    box(name,"body","Number panel",[side*(half+.00043),.014,-.0003],[.00035,.0095,.0130],rgb(0xeeeadd),.0004)
                    text_badge(name,number,(side*(half+.00067),.014,-.0003),side,black,.009)
            if i in (3,5):
                for x in (-.00165,.00165):
                    box(name,"body","Twin hood stripe",[x,.0181,(front+cabin_front)*.5],[.0018,.00014,cabin_front-front-.004],stripe)
                    box(name,"body","Twin roof stripe",[x,height+.00072,(roof_front+roof_back)*.5],[.0018,.00012,roof_back-roof_front],stripe)
        # A visible dark cockpit beneath glazing keeps open windows from reading as solid blocks.
        for side in (-1,1):
            box(name,"body","Seat back",[side*.0065,.0165,.005],[.005,.009,.003],black,.001)
        box(name,"body","Dashboard",[0,.018,cabin_front+.002],[width*.71,.0025,.004],black,.0005)
