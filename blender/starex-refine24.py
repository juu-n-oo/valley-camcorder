"""Photo-led cleanup of the supplied Starex shell. All geometry is authored in Blender."""
import bmesh
import numpy as np
from mathutils import Vector,Matrix
from pathlib import Path
import json,math

def hull24(points):
    q=sorted(set(tuple(map(float,p)) for p in points))
    def cross(a,b,c):return(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
    lo=[];hi=[]
    for p in q:
        while len(lo)>1 and cross(lo[-2],lo[-1],p)<=0:lo.pop()
        lo.append(p)
    for p in reversed(q):
        while len(hi)>1 and cross(hi[-2],hi[-1],p)<=0:hi.pop()
        hi.append(p)
    return lo[:-1]+hi[:-1]

def delete24(name,predicate):
    group=ASSETS[name]
    for rec in group["records"][:]:
        ob=rec[0]
        if predicate(ob):
            group["records"].remove(rec);bpy.data.objects.remove(ob,do_unlink=True)

def clip24(ob,predicate):
    bm=bmesh.new();bm.from_mesh(ob.data)
    gone=[f for f in bm.faces if predicate(tuple(game_point(f.calc_center_median())))]
    bmesh.ops.delete(bm,geom=gone,context="FACES")
    bm.to_mesh(ob.data);bm.free();ob.data.update()
    for f in ob.data.polygons:f.use_smooth=True
    ob.data.normals_split_custom_set([(0,0,0)]*len(ob.data.loops))

def side24(side,z,y,inset=0):
    t=y-1.12
    width=.902-.105*t-.18*t*t
    width-=.018*smooth(1.65,2.24,-z)+.014*smooth(.8,1.50,z)
    return(side*(width-inset),y,z)

def edge24(z):
    return 1.866-.020*((z+.65)/1.85)**2

def photo_mask24(p,key):
    x,y,z=p
    if key.startswith("mirror"):return 0.,0.
    if key in("door_front_left","door_front_right","door_sliding_right"):return (1.,0.) if y>.735 else (0.,1.)
    if key=="hood":return 1.,0.
    if key=="tailgate":return 1.,0.
    if key=="body":
        if y>.735 and (abs(x)>.50 or z<1.96):return 1.,0.
        if y<.735:return 0.,1.
    return 0.,0.

def smooth_scan24(ob):
    data=ob.data
    if not len(data.vertices):return
    counts=np.zeros(len(data.vertices),int)
    for e in data.edges:
        for i in e.vertices:counts[i]+=1
    bm=bmesh.new();bm.from_mesh(data)
    pin={v.index for e in bm.edges if e.is_boundary for v in e.verts};bm.free()
    v=np.array([q.co[:]for q in data.vertices])
    edges=np.array([e.vertices[:]for e in data.edges])
    free=np.array([i not in pin for i in range(len(v))])
    # Remove small scan dents without moving the silhouette or a panel's mating edge.
    for factor in (.40,-.42)*7:
        sums=np.zeros_like(v);count=np.zeros(len(v))
        np.add.at(sums,edges[:,0],v[edges[:,1]]);np.add.at(sums,edges[:,1],v[edges[:,0]])
        np.add.at(count,edges[:,0],1);np.add.at(count,edges[:,1],1)
        delta=sums/np.maximum(count[:,None],1)-v
        length=np.linalg.norm(delta,axis=1);delta*=np.minimum(1,.006/np.maximum(length,1e-9))[:,None]
        v[free]+=factor*delta[free]
    data.vertices.foreach_set("co",v.astype(np.float32).ravel());data.update()
    data.normals_split_custom_set([(0,0,0)]*len(data.loops))

def refine_shell24():
    guides=GUIDES24
    # Remove the noisy scanned upper pillars, roof and glazing. Lower FBX panels and UVs remain.
    for name,g in ASSETS.items():
        for ob,slot,*_ in g["records"][:]:
            if slot!="carScan23":continue
            key=ob.get("scan23_part","")
            if not key and ob.name.startswith("Retained original FBX arch"):key="body"
            if key in("body","door_front_left","door_front_right","door_sliding_right"):
                clip24(ob,lambda p:p[1]>1.193 and p[2]<1.54)
            if key=="tailgate":
                clip24(ob,lambda p:p[1]>1.193 or (abs(p[0])<.285 and .49<p[1]<.91 and p[2]<-2.18))
            if key=="body":
                clip24(ob,lambda p:abs(p[0])<.29 and .325<p[1]<.685 and p[2]>2.19)
            if key=="hood":
                clip24(ob,lambda p:abs(p[0])<.565 and p[2]>2.155 and p[1]<1.13)
            if key in("body","hood","tailgate","door_front_left","door_front_right","door_sliding_right"):
                smooth_scan24(ob);ob["clean_surface24"]=key
    delete24("starex_roof",lambda o:True)
    for key in("body","door_front_left","door_front_right","door_sliding_right","tailgate","hood"):
        delete24("starex_"+key,lambda o:o.name.startswith("Pressed silver inner panel"))
    for key in("starex_windscreen_frame","starex_door_front_left","starex_door_front_right","starex_door_sliding_right","starex_tailgate"):
        delete24(key,lambda o:o.name.startswith("Continuous rounded aperture weatherstrip"))
    side_loops={k:hull24([(p[2],p[1])for p in a])for k,a in guides.items()if k not in("starex_windshield","starex_glass_tailgate")and "tail_outer"not in k and"tail_inner"not in k}
    for side,ss in((1,"left"),(-1,"right")):
        sections=[("starex_body",-2.205,.257,["rear","middle"])]if side>0 else[("starex_body",-2.205,-.993,["rear"]),("starex_body",.228,.257,[]),("starex_door_sliding_right",-.987,.222,["sliding"])]
        sections +=[("starex_door_front_"+ss,.263,1.415,["front"])]
        for name,lo,hi,windows in sections:
            top=lambda z:min(edge24(z),1.852-.77*max(0,z-.66))
            zs=[blend(lo,hi,k/64)for k in range(65)]
            outer=[(z,1.188)for z in zs]+[(z,top(z))for z in reversed(zs)]
            holes=[]
            for w in windows:
                key="starex_glass_"+("sliding_right"if w=="sliding"else w+"_"+ss)
                holes.append(side_loops[key])
            samples=[(z,blend(1.19,top(z),j/14))for z in zs[1:-1]for j in range(1,14)]
            ob=_perforated_surface(name,"carPaint","Faired continuous "+ss+" pillar skin",outer,holes,samples,lambda z,y:side24(side,z,y),WHITE,flip=side>0)
            ob["reference24"]="Photos 1-6, 39: smooth painted A/B/C/D pillars"
            # Actual inset inner sheet, no bright doubled borders at a window edge.
            inner=ob.copy();inner.data=ob.data.copy();ASSETS[name]["collection"].objects.link(inner);inner.name="Smooth recessed inner pillar liner"
            for v in inner.data.vertices:v.co.x-=side*.022
            inner.data.flip_normals();ASSETS[name]["records"].append((inner,"carLeather",rgb(0x7b8078),None))
        for w in("front","middle","rear"):
            key="starex_glass_"+("sliding_right"if w=="middle"and side<0 else w+"_"+ss)
            loop=side_loops[key];delete24(key,lambda o:True)
            lo,hi=min(p[0]for p in loop),max(p[0]for p in loop)
            samples=[(blend(lo,hi,i/24),blend(1.22,1.794,j/16))for i in range(1,24)for j in range(1,16)]
            glass=_perforated_surface(key,"carGlass","Optically smooth tinted "+ss+" "+w+" pane",loop,[],samples,lambda z,y:side24(side,z,y,.003),rgb(0x263438),flip=side>0)
            glass["uv24_glass"]=24
            parent="starex_door_front_"+ss if w=="front"else"starex_door_sliding_right"if w=="middle"and side<0 else"starex_windscreen_frame"
            line=[side24(side,z,y,-.001)for z,y in loop]
            _cord(parent,"plain","Continuous rounded aperture weatherstrip "+key,line,.006,rgb(0x101719),sides=10,closed=True)
            _cord(parent,"carLeather","Recessed interior glass channel "+key,[side24(side,z,y,.024)for z,y in loop],.007,BLACK,sides=8,closed=True)
            if w=="middle":
                # Sliding side glass has a slender internal division, not a body pillar.
                _cord(parent,"plain","Sliding side window meeting rail",[side24(side,-.414,blend(1.224,1.788,i/20),-.003)for i in range(21)],.004,BLACK,sides=7)
        _cord("starex_roof","plain","Recessed roof rain gutter "+ss,[side24(side,z,edge24(z),-.001)for z in[blend(-2.13,.66,k/70)for k in range(71)]],.0035,rgb(0x454d4d),sides=8)
    def roof(u,v):
        z=blend(-2.18,.685,v);edge=edge24(z);width=abs(side24(1,z,edge)[0]);x=(2*u-1)*width
        crown=1.985-.035*((z+.65)/1.95)**2
        return(x,edge+(crown-edge)*max(0,1-(x/width)**2)**.63,z)
    _panel("starex_roof","carPaint","Fair continuous crowned steel roof",64,80,roof,WHITE,flip=False)
    # Front and rear glazing follow smooth polynomial surfaces fitted to the actual supplied silhouette.
    for key,parent,front in(("starex_windshield","starex_windscreen_frame",True),("starex_glass_tailgate","starex_tailgate",False)):
        a=np.array(guides[key]);coef=np.linalg.lstsq(np.column_stack((np.ones(len(a)),a[:,1],a[:,1]**2,a[:,0]**2)),a[:,2],rcond=None)[0]
        def project(x,y,coef=coef):return(x,y,float(np.dot(coef,(1,y,y*y,x*x))))
        loop=hull24(a[:,:2]);delete24(key,lambda o:True)
        lo,hi=np.min(a[:,:2],axis=0),np.max(a[:,:2],axis=0)
        samples=[(blend(lo[0],hi[0],i/36),blend(lo[1],hi[1],j/22))for i in range(1,36)for j in range(1,22)]
        ob=_perforated_surface(key,"carGlass","Smooth laminated front windshield"if front else"Smooth tinted rear windscreen",loop,[],samples,project,rgb(0x596d70)if front else rgb(0x263438),flip=not front);ob["uv24_glass"]=26 if front else 24
        center=np.mean(loop,axis=0);outer=[tuple(center+(np.array(p)-center)*np.array([1.05,1.105]))for p in loop]
        _perforated_surface(parent,"carPaint","Fair painted windshield aperture surround",outer,[loop],[],project,WHITE,flip=not front)
        _cord(parent,"plain","Continuous rounded aperture weatherstrip "+key,[project(*p)for p in loop],.007,rgb(0x12191a),sides=10,closed=True)
        if not front:
            outer=[(-.739,1.188),(.739,1.188),(.716,1.845),(-.716,1.845)]
            _perforated_surface(parent,"carPaint","Fair upper liftgate sheet",outer,[loop],[(x,y)for x in np.linspace(-.72,.72,32)for y in np.linspace(1.20,1.84,18)],project,WHITE,flip=True)
            for y in np.linspace(1.29,1.71,8):
                _cord(key,"plain","Fine rear window heater conductor",[tuple(Vector(project(x,y))+Vector((0,0,-.001)))for x in np.linspace(-.66,.66,40)],.00036,rgb(0x60574a),sides=3)
            _cord(parent,"plain","Clean rear wiper arm",[(-.30,1.45,project(-.30,1.45)[2]-.015),(-.02,1.34,project(-.02,1.34)[2]-.022),(.12,1.29,project(.12,1.29)[2]-.025)],.008,BLACK,sides=9)
    # Remove black dealer placards rather than placing a smaller plate in front of them.
    body="starex_body";tail="starex_tailgate"
    _pill(body,"plain","Clean front plate carrier",(0,.455,2.300),.354,.183,.012,BLACK,"z",.25)
    _panel(body,"plain","Repaired bumper behind registration",28,12,lambda u,v:((u-.5)*.60,.31+v*.40,2.277+.018*(1-(u*2-1)**2)),CLADDING)
    _panel(tail,"carPaint","Clean liftgate registration recess",26,18,lambda u,v:((u-.5)*.58,.48+v*.44,-2.307-.011*(1-(u*2-1)**2)),WHITE,flip=True)
    _pill(tail,"plain","Clean rear plate carrier",(0,.690,-2.333),.354,.183,.012,BLACK,"z",.25)
    ASSETS[body]["anchors"]["plate_front"]=[0,.455,2.312]
    at=Vector(ASSETS[tail]["vehicle"]["at"]);ASSETS[tail]["anchors"]["plate"]=list(Vector((0,.690,-2.345))-at)
    for name,front,center in((body,True,(0,.455,2.312)),(tail,False,(0,.690,-2.345))):
        # A high-resolution image painted by the very same function as Sonata.
        decal23(name,"Exact Sonata green registration artwork","registration24",center,.342,.171,reverse=not front)
        f=1 if front else-1
        for x in(-.1265,.1265):
            lathe(name,"carMetal","Registration fixing bolt",[(0,.0038,.0038),(f*.002,.0038,.0038)],rgb(0xb6b1a0),12,(x,center[1]+.0453,center[2]+f*.0007),"z")
    for name in(body,tail):
        ASSETS[name]["registration24"]={"text":["대전00","가 0000"],"size":[.342,.171],"artwork":"roadview-signs.js paint(type=plate)","tile":ATLAS_TILES["registration24"]}

def hardware24():
    # Symmetric, manufactured mirror casings with a separate reflecting face.
    for side,ss in((1,"left"),(-1,"right")):
        name="starex_mirror_front_"+ss;glass="starex_mirror_glass_front_"+ss
        delete24(name,lambda o:True);delete24(glass,lambda o:True)
        _pill(name,"plain","Smooth moulded mirror shell",(side*.976,1.352,.987),.205,.246,.147,BLACK,"z",.43)
        _cord(name,"plain","Mirror hinge and stalk",[(side*.838,1.296,1.103),(side*.907,1.300,1.057),(side*.975,1.311,1.052)],.021,BLACK,sides=12)
        _pill(glass,"carMetal","Separate smooth mirror glass",(side*.976,1.352,.909),.178,.217,.005,rgb(0x9caaaa),"z",.46)
        # Crisp same-model badging and vinyl motif, instead of blurred scan lettering.
        door="starex_door_front_"+ss
        y,z=1.080,.894
        p=lambda zz,yy,off=.002:side24(side,zz,yy,-off)
        mesh(door,"plain","SVX gold and graphite door graphic",[p(z-.13,y-.13),p(z+.10,y-.02),p(z+.01,y+.20),p(z-.21,y+.07)],[(0,1,2,3)],rgb(0xd7a840),soft=False)
        mesh(door,"plain","SVX graphite diagonal",[p(z-.21,y-.13),p(z+.13,y+.12),p(z+.14,y+.22),p(z-.21,y+.07)],[(0,1,2,3)],rgb(0x2e373a),soft=False)
        _letter(door,"carLens","SVX",p(z-.08,1.208,.004),.021,rgb(0xe8e9e1),right=(0,0,-side),up=(0,1,0),rise=0)
        _letter(door,"plain","TURBO INTERCOOLER",p(.74,.762,.004),.019,BLACK,right=(0,0,-side),up=(0,1,0),rise=0)
    # Grille: thirteen real chrome blades, open dark slots and the correct oval emblem.
    hood="starex_hood"
    outline=rounded_loop([(-.515,.903),(-.472,1.075),(.472,1.075),(.515,.903)],.045,10)
    project=lambda x,y,d:(x,y,2.255-.135*x*x+d)
    center=(0,.989)
    local=[(x,y-center[1])for x,y in outline]
    _bezel(hood,"carMetal","Clean chrome grille surround",local,lambda x,y,d:project(x,y+center[1],d),[(1,0),(.97,.007),(.89,.003)],CHROME,False)
    _perforated_surface(hood,"plain","Dark grille depth",outline,[],[],lambda x,y:project(x,y,-.025),BLACK)
    for k in range(13):
        x=-.444+k*.074
        _cord(hood,"carMetal","Thirteen polished grille blades",[project(x-.012,.920,.007),project(x,.992,.013),project(x+.011,1.058,.005)],.0065,CHROME,sides=10)
    _pill(hood,"plain","Hyundai grille emblem seat",project(0,.972,.025),.140,.079,.010,BLACK,"z",1)
    _badge(hood,project(0,.972,.033),.126,"z",CHROME)
    # Wiper arms and rubber blades replace the melted source islands.
    delete24("starex_wipers",lambda o:True)
    for x in(-.32,.35):
        line=[(x-.19,1.316,1.485),(x-.04,1.351,1.431),(x+.21,1.378,1.388)]
        _cord("starex_wipers","plain","Clean windshield wiper arm",line,.0065,BLACK,sides=10)
        _cord("starex_wipers","plain","Continuous rubber wiper blade",[(x-.23,1.378,1.389),(x+.22,1.378,1.389)],.007,BLACK,sides=10)
    # Hide the original blurred rear chrome strip beneath a manufactured bar and lettering.
    tail="starex_tailgate"
    _pill(tail,"carMetal","Clean STAREX chrome liftgate handle",(0,.929,-2.330),.760,.075,.026,CHROME,"z",.35)
    _letter(tail,"plain","S T A R E X",(0,.909,-2.347),.025,rgb(0x536161),right=(-1,0,0),rise=0)
    _badge(tail,(0,1.082,-2.303),.080,"z",CHROME,reverse=True)
    # Low-poly source wheel islands are replaced by true five-spoke cast wheels.
    for key in("starex_tire","starex_hub"):delete24(key,lambda o:True)
    tire="starex_tire";hub="starex_hub"
    sections=[(-.112,.237,.237),(-.116,.275,.275),(-.108,.308,.308),(-.082,.330,.330),(-.064,.337,.337),(-.030,.339,.339),(.030,.339,.339),(.064,.337,.337),(.082,.330,.330),(.108,.308,.308),(.116,.275,.275),(.112,.237,.237)]
    ob=lathe(tire,"carTire","Photo40 rounded tyre carcass",sections,rgb(0x252929),96,axis="x");ob["local23"]=True
    for xx in(-.045,0,.045):
        ob=_cord(tire,"plain","Tyre circumferential water channel",[(xx,.3377*cos(tau*k/144),.3377*sin(tau*k/144))for k in range(144)],.0025,rgb(0x111515),sides=4,closed=True);ob["local23"]=True
    points=[];faces=[]
    for k in range(88):
        a=tau*k/88
        for side in(-1,1):
            idx=len(points)
            for x,d in((side*.025,-.015),(side*.100,.008)):
                aa=a+d
                points.extend([(x,.336*cos(aa),.336*sin(aa)),(x,.340*cos(aa+.009),.340*sin(aa+.009))])
            faces.append((idx,idx+1,idx+3,idx+2))
    ob=mesh(tire,"plain","Precisely repeated tyre tread blocks",points,faces,rgb(0x141919),soft=False);ob["local23"]=True
    ob=lathe(hub,"carMetal","Cast wheel rolled outer rim",[(.054,.210,.210),(.091,.238,.238),(.113,.239,.239),(.119,.229,.229),(.111,.220,.220)],rgb(0xb8c0c1),96,axis="x",caps=False);ob["local23"]=True
    outer=[(.226*cos(tau*k/96),.226*sin(tau*k/96))for k in range(96)]
    holes=[]
    for k in range(5):
        a=tau*k/5+pi/2+pi/5
        holes.append(rounded_loop([(.124*cos(a),.124*sin(a)),(.210*cos(a-.205),.210*sin(a-.205)),(.210*cos(a+.205),.210*sin(a+.205))],.014,8))
    ob=_perforated_surface(hub,"carMetal","Photo40 five-spoke alloy with five real openings",outer,holes,[(r*cos(tau*k/60),r*sin(tau*k/60))for r in(.055,.09,.12,.15,.18,.21)for k in range(60)],lambda u,v:(.122-.022*(math.hypot(u,v)/.23)**2,u,v),rgb(0xc0c7c7));ob["local23"]=True
    for hole in holes:
        ob=_cord(hub,"carMetal","Rolled edge of alloy ventilation opening",[(.105,u,v)for u,v in hole],.0022,CHROME,sides=5,closed=True);ob["local23"]=True
    for k in range(5):
        a=tau*k/5+pi/2;y,z=.083*cos(a),.083*sin(a)
        for label,x,r,color,sides in(("Wheel lug dark counterbore",.123,.021,BLACK,24),("Wheel lug zinc washer",.125,.012,CHROME,24),("Five hex wheel fasteners",.131,.008,rgb(0x9daaaa),6)):
            ob=lathe(hub,"carMetal"if color!=BLACK else"plain",label,[(x,r,r),(x+.002,r,r)],color,sides,(0,y,z),"x");ob["local23"]=True
    ob=lathe(hub,"carMetal","Hyundai wheel centre cap",[(.122,.043,.043),(.127,.041,.041)],CHROME,40,axis="x");ob["local23"]=True
    ob=_badge(hub,(.132,0,0),.057,"x",rgb(0x687779),project=lambda u,v,d:(.132+d,u,v))
    for rec in ASSETS[hub]["records"]:rec[0]["local23"]=True

def refine_cabin24():
    # Replace discontinuous sine-warped UVs with a continuous photo veneer mapping.
    for key,group in ASSETS.items():
        for ob,slot,*_ in group["records"]:
            if ob.name.startswith("Rounded center stack wood face"):
                ob.data.normals_split_custom_set_from_vertices([blender_point((-.025*smooth(.12,.30,game_point(v.co)[0]),-.045,1))for v in ob.data.vertices])
    ASSETS["starex_body"]["refinement24"]={"pillars":"fair continuous skin with recessed seals","glass":"smooth separate laminated panes","dealerPlacardsRemoved":True,"wheelSpokes":5,"registration":"exact shared Sonata artwork"}

def refine24():
    refine_shell24();hardware24();refine_cabin24()
