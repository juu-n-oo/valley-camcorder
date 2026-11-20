"""Yunmi drawing model: sewn summer outfit, continuous weighted limbs and ponytail.
Blender --background --python blender/yunmi-player.py
All measurements are metres, +Y up, facing -Z in the game.
"""
import bpy,bmesh,json,math
from mathutils import Vector,Matrix
from mathutils.geometry import tessellate_polygon
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
lib={"__name__":"asset_library","__file__":str(ROOT/"blender/build-assets.py")}
exec(compile((ROOT/"blender/build-assets.py").read_text(encoding="utf8"),lib["__file__"],"exec"),lib)
for k in ["ASSETS","asset","mesh","tube","rows_mesh","lathe","box","rgb","game_point","blender_point","catmull"]:
 globals()[k]=lib[k]
bpy.ops.wm.read_factory_settings(use_empty=True)
OUT=ROOT/"tmp/yunmi-polish/model";OUT.mkdir(parents=True,exist_ok=True)
INK=rgb(0x302b27);SKIN=rgb(0xf4cc9f);HAIR=rgb(0x40392f);HILITE=rgb(0x83745e)
CLOTH=rgb(0xf8f8f3);PANTS=rgb(0x4d7ca5);GREEN=rgb(0x6d806e);SOLE=rgb(0xf2efe4);WHITE=rgb(0xfffdf5)
def new(k):return asset("yunmi_"+k,"Seo Yunmi - summer drawing model, revision 3")
def mix(a,b,t):return a+(b-a)*t
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def pipe(n,label,points,r,color,slot="toon",density=3):
 return tube(n,slot,label,[(p,r,r) for p in points],color,sides=10,density=density)
def profile(n,label,rows,color,sides=48):
 return lathe(n,"toon",label,catmull(rows,4),color,sides=sides)
def ellipsoid(n,label,center,scale,color,rings=24,sides=48):
 rows=[]
 for j in range(rings+1):
  a=-math.pi/2+math.pi*j/rings
  rows.append([(center[0]+scale[0]*math.cos(a)*math.cos(math.tau*i/sides),center[1]+scale[1]*math.sin(a),center[2]+scale[2]*math.cos(a)*math.sin(math.tau*i/sides)) for i in range(sides)])
 return rows_mesh(n,"toon",label,rows,color)
# The same world-space rest joints drive Blender, WebGL and Unity. No rigid elbow/knee caps.
RIG=[
 ("Hips",(0,.84,0)),("Chest",(0,.84,0)),("Head",(0,1.42,-.008)),
 ("LeftUpper",(-.16,1.165,0)),("LeftForearm",(-.16,.880,0)),
 ("RightUpper",(.16,1.165,0)),("RightForearm",(.16,.880,0)),
 ("LeftThigh",(-.09,.84,0)),("LeftShin",(-.09,.45,0)),
 ("RightThigh",(.09,.84,0)),("RightShin",(.09,.45,0)),
 ("Ponytail0",(0,1.315,.155)),("Ponytail1",(0,1.175,.155)),
 ("Ponytail2",(0,1.035,.155)),("Ponytail3",(0,.925,.155))]
def skin(n,fn):
 ASSETS[n]["skin"]={"count":len(RIG),"weights":fn}
 ASSETS[n]["source"]={"file":"blender/yunmi-player.blend","revision":3,"continuous":True}
def limb_weight(p,upper,lower,joint,span):
 t=smooth(joint-span,joint+span,p[1])
 return [(upper,t),(lower,1-t)]
# Skin arms are one continuous sweep through the elbow. Shoulders lie beneath sewn short sleeves.
n=new("arms")
for side,upper,lower in [(-1,3,4),(1,5,6)]:
 rows=[]
 for y,r,d in catmull([(1.093,.033,.033),(1.075,.040,.038),(1.05,.038,.036),
  (.978,.033,.034),(.938,.032,.033),(.923,.033,.034),(.905,.034,.034),(.85,.034,.032),
  (.77,.031,.028),(.691,.025,.024),(.643,.022,.022)],4):
  y-=.043
  x=side*.16
  rows.append([(x+r*math.cos(math.tau*i/40),y,d*math.sin(math.tau*i/40)) for i in range(40)])
 rows_mesh(n,"toon",("Left" if side<0 else "Right")+" seamless arm",rows,SKIN)
skin(n,lambda p:limb_weight(p,3 if p[0]<0 else 5,4 if p[0]<0 else 6,.880,.065))
# Bare legs, with a shaped calf and continuous kneecap. Shorts cover the hip attachment.
n=new("legs")
for side in [-1,1]:
 rows=[]
 for y,r,d in catmull([(.661,.055,.060),(.64,.056,.060),(.58,.052,.056),
  (.50,.046,.049),(.464,.045,.048),(.45,.045,.048),(.432,.044,.048),(.402,.046,.048),
  (.35,.050,.052),(.29,.048,.049),(.21,.036,.040),(.12,.026,.029),(.06,.024,.027)],4):
  rows.append([(side*.09+r*math.cos(math.tau*i/48),y,d*math.sin(math.tau*i/48)) for i in range(48)])
 rows_mesh(n,"toon",("Left" if side<0 else "Right")+" seamless leg",rows,SKIN)
skin(n,lambda p:limb_weight(p,7 if p[0]<0 else 9,8 if p[0]<0 else 10,.45,.065))
# Tee body and sleeves are welded into a single sewn volume. A real neck opening replaces the hoodie.
n=new("shirt")
body=profile(n,"White cotton tee body",[(.837,.153,.092),(.857,.153,.095),(.925,.148,.096),
 (1.01,.145,.094),(1.10,.157,.092),(1.17,.166,.088),(1.205,.151,.071),(1.227,.076,.052)],CLOTH)
for side in [-1,1]:
 rows=[]
 for y,r,d in catmull([(1.227,.014,.022),(1.208,.045,.048),(1.176,.055,.055),(1.12,.056,.055),(1.074,.055,.054)],4):
  rows.append([(side*.16+r*math.cos(math.tau*i/40),y,d*math.sin(math.tau*i/40)) for i in range(40)])
 rows_mesh(n,"toon","Relaxed short sleeve",rows,CLOTH)
objs=[r[0] for r in ASSETS[n]["records"]]
bpy.ops.object.select_all(action="DESELECT")
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
rem=body.modifiers.new("Sewn shoulder topology","REMESH");rem.mode="VOXEL";rem.voxel_size=.004
bpy.ops.object.modifier_apply(modifier=rem.name)
sm=body.modifiers.new("Soft cotton silhouette","SMOOTH");sm.factor=.75;sm.iterations=5;bpy.ops.object.modifier_apply(modifier=sm.name)
# Cut the neck opening rather than leaving an artificial skin ring on a capped cylinder.
cutter=None
bpy.ops.mesh.primitive_cylinder_add(vertices=64,radius=.052,depth=.17,location=blender_point((0,1.25,0)))
cutter=bpy.context.object;cut=body.modifiers.new("Open crew neck","BOOLEAN");cut.operation="DIFFERENCE";cut.object=cutter
bpy.context.view_layer.objects.active=body;bpy.ops.object.modifier_apply(modifier=cut.name);bpy.data.objects.remove(cutter,do_unlink=True)
for f in body.data.polygons:f.use_smooth=True
dec=body.modifiers.new("Game topology","DECIMATE");dec.ratio=.20;bpy.ops.object.modifier_apply(modifier=dec.name)
ASSETS[n]["records"]=[(body,"toon",CLOTH,None)]
def shirt_weights(p):
 x,y,z=p;side=-1 if x<0 else 1
 t=max(smooth(.12,.19,abs(x)),(1-smooth(1.045,1.125,y))*smooth(.11,.155,abs(x)))*smooth(.980,1.040,y)
 return [(1,1-t),(3 if side<0 else 5,t)]
# Narrow seams and a rounded crew collar follow the shirt deformation.
for side in [-1,1]:
 pts=[(side*(.16+.055*math.cos(math.tau*i/64)),1.080,.054*math.sin(math.tau*i/64)) for i in range(65)]
 pipe(n,"Turned short sleeve hem",pts,.0021,rgb(0xd9dcd7))
pipe(n,"Crew neck rib",[(.055*math.cos(math.tau*i/72),1.222-.016*max(0,-math.sin(math.tau*i/72)),.054*math.sin(math.tau*i/72)) for i in range(73)],.0041,rgb(0xe4e7e2))
pipe(n,"Tee turned bottom hem",[(.144*math.cos(math.tau*i/80),.85+.003*math.sin(math.tau*i/80),.094*math.sin(math.tau*i/80)) for i in range(81)],.0017,rgb(0xd5dad6))
for side in [-1,1]:
 pipe(n,"Small fabric fold",[(side*.115,.86,-.056),(side*.12,.88,-.060),(side*.126,.905,-.057)],.0010,rgb(0xd6dbd8))
skin(n,shirt_weights)
# Lower the shoulder line and open sixty millimetres of visible neck.
for obj,slot,paint,uv in ASSETS[n]["records"]:
 for v in obj.data.vertices:
  p=game_point(v.co);p=(p[0],p[1]-.043*smooth(.87,1.18,p[1]),p[2]);v.co=blender_point(p)
ASSETS[n]["anchors"]={"rig":[{"name":name,"at":at} for name,at in RIG],"outfit":"white short sleeve T-shirt / blue shorts / sneakers"}
# Tailored shorts: a welded crotch, two open turned hems, pockets, centre fly and subtle topstitching.
n=new("shorts")
pelvis=profile(n,"Blue denim waist",[(.704,.136,.086),(.75,.144,.093),(.817,.139,.091),(.858,.132,.084)],PANTS)
for side in [-1,1]:
 rows=[]
 for y,r,d in catmull([(.795,.076,.094),(.75,.078,.094),(.69,.076,.089),(.62,.073,.082),(.592,.073,.081)],4):
  rows.append([(side*.078+r*math.cos(math.tau*i/48),y,d*math.sin(math.tau*i/48)) for i in range(48)])
 rows_mesh(n,"toon","Shorts open leg",rows,PANTS,caps=True)
objs=[r[0] for r in ASSETS[n]["records"]]
bpy.ops.object.select_all(action="DESELECT")
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=pelvis;bpy.ops.object.join()
rem=pelvis.modifiers.new("Continuous shorts crotch","REMESH");rem.mode="VOXEL";rem.voxel_size=.0037
bpy.ops.object.modifier_apply(modifier=rem.name)
sm=pelvis.modifiers.new("Relaxed denim outline","SMOOTH");sm.factor=.65;sm.iterations=3;bpy.ops.object.modifier_apply(modifier=sm.name)
for f in pelvis.data.polygons:f.use_smooth=True
dec=pelvis.modifiers.new("Game topology","DECIMATE");dec.ratio=.22;bpy.ops.object.modifier_apply(modifier=dec.name)
ASSETS[n]["records"]=[(pelvis,"toon",PANTS,None)]
for side in [-1,1]:
 pipe(n,"Shorts turned hem",[(side*.078+.073*math.cos(math.tau*i/64),.601,.082*math.sin(math.tau*i/64)) for i in range(65)],.0030,rgb(0x52799e))
 pipe(n,"Hem topstitch",[(side*.078+.0735*math.cos(math.tau*i/64),.610,.0827*math.sin(math.tau*i/64)) for i in range(65)],.0007,rgb(0x91a9b5))
 pipe(n,"Front curved pocket",[(side*.109,.821,-.060),(side*.101,.795,-.078),(side*.073,.778,-.091)],.0013,rgb(0x2c4c6b))
 pipe(n,"Back pocket",[(side*.043,.808,.089),(side*.112,.801,.061),(side*.113,.749,.059),(side*.078,.730,.085),(side*.041,.756,.091)],.0011,rgb(0x314f70))
pipe(n,"Shorts fly",[(0,.828,-.093),(.008,.773,-.096),(0,.744,-.092)],.0012,rgb(0x2e4d6b))
def shorts_weights(p):
 y=p[1];t=1-smooth(.71,.82,y)
 return [(0,1-t),(7 if p[0]<0 else 9,t)]
skin(n,shorts_weights)
exec(compile((ROOT/"blender/yunmi-sneakers.py").read_text(encoding="utf8"),str(ROOT/"blender/yunmi-sneakers.py"),"exec"),globals())
# A short continuous neck has blended weights into the chest and the head.
n=new("neck");profile(n,"Soft neck",[(1.135,.060,.048),(1.166,.049,.042),(1.225,.041,.040),(1.275,.044,.043),(1.305,.052,.048)],SKIN)
skin(n,lambda p:[(1,1-smooth(1.23,1.29,p[1])),(2,smooth(1.23,1.29,p[1]))])
# Cheek/jaw profile is broader and flatter at the face, matching the drawing rather than a sphere.
FACE_ROWS=[(-.178,.012,.040,.053),(-.168,.073,.078,.077),(-.146,.132,.108,.100),(-.115,.165,.126,.116),
 (-.070,.181,.137,.131),(-.015,.183,.142,.141),(.048,.178,.138,.147),(.109,.167,.129,.136),
 (.164,.128,.101,.105),(.199,.070,.059,.064),(.211,.008,.008,.008)]
FACE_CURVE=catmull(FACE_ROWS,8)
def section(y):
 for a,b in zip(FACE_CURVE,FACE_CURVE[1:]):
  if a[0]<=y<=b[0]:
   t=(y-a[0])/(b[0]-a[0]);return [mix(a[i],b[i],t) for i in [1,2,3]]
 return FACE_ROWS[0][1:] if y<FACE_ROWS[0][0] else FACE_ROWS[-1][1:]
def front(x,y,offset=0):
 w,d,back=section(y)
 return -d*max(.0001,1-min(.99999,abs(x)/w)**2.6)**(1/2.6)-.0055*math.exp(-(x/.016)**2-((y+.075)/.019)**2)-offset
n=new("head");rows=[]
for y in [FACE_ROWS[0][0]+(FACE_ROWS[-1][0]-FACE_ROWS[0][0])*j/80 for j in range(81)]:
 w,d,b=section(y);row=[]
 for i in range(96):
  a=math.tau*i/96;x=w*math.copysign(abs(math.cos(a))**(2/2.6),math.cos(a));z=front(x,y) if math.sin(a)<0 else b*abs(math.sin(a))**(2/2.6)
  row.append((x,y,z))
 rows.append(row)
rows_mesh(n,"toon","Broad cheeks and gentle compact jaw",rows,SKIN)
for side in [-1,1]:
 ellipsoid(n,"Small partially hidden ear",(side*.183,-.025,.025),(.017,.032,.015),SKIN,rings=12,sides=24)
# Surface-conforming filled patches use explicit triangulation; fine ink ribbons have no tube endcaps.
def bezier(spec):
 pts=[]
 for a,b,c,d in spec:
  for j in range(12):
   t=j/12;pts.append(tuple((1-t)**3*a[k]+3*(1-t)**2*t*b[k]+3*(1-t)*t*t*c[k]+t**3*d[k] for k in range(2)))
 pts.append(spec[-1][-1]);return pts
def surface_mesh(n,slot,label,points,faces,color,surface):
 obj=mesh(n,slot,label,points,faces,color,soft=True,consistent=False)
 normals=[]
 for x,y,z in points:
  e=.00002;dx=(surface(x+e,y,0)-surface(x-e,y,0))/(2*e);dy=(surface(x,y+e,0)-surface(x,y-e,0))/(2*e)
  normals.append(blender_point(Vector((dx,dy,-1)).normalized()))
 obj.data.normals_split_custom_set_from_vertices(normals)
 return obj
def patch(n,label,pts,color,offset=.0007,surface=front,slot="face"):
 clean=[]
 for p in pts:
  if not clean or (Vector(p)-Vector(clean[-1])).length>1e-7:clean.append(p)
 if len(clean)>2 and (Vector(clean[0])-Vector(clean[-1])).length<1e-7:clean.pop()
 poly=[Vector((p[0],p[1],0)) for p in clean]
 points=[];faces=[]
 def clip(subject,axis,bound,greater):
  if not subject:return []
  result=[]
  for p,q in zip(subject,subject[1:]+subject[:1]):
   inside=lambda v:v[axis]>=bound if greater else v[axis]<=bound
   ip,iq=inside(p),inside(q)
   if ip:result.append(p)
   if ip!=iq:
    t=(bound-p[axis])/(q[axis]-p[axis]);result.append(p+(q-p)*t)
  return result
 step=.0045;xmin=min(p.x for p in poly);xmax=max(p.x for p in poly);ymin=min(p.y for p in poly);ymax=max(p.y for p in poly)
 for ix in range(math.floor(xmin/step),math.ceil(xmax/step)):
  for iy in range(math.floor(ymin/step),math.ceil(ymax/step)):
   cell=poly
   for axis,bound,greater in [(0,ix*step,True),(0,(ix+1)*step,False),(1,iy*step,True),(1,(iy+1)*step,False)]:cell=clip(cell,axis,bound,greater)
   if len(cell)<3:continue
   for raw in tessellate_polygon([cell]):
    tri=[cell[v] if isinstance(v,int) else v for v in raw]
    area=(tri[1]-tri[0]).cross(tri[2]-tri[0]).z
    if abs(area)<1e-11:continue
    base=len(points);points.extend([(v.x,v.y,surface(v.x,v.y,offset)) for v in tri]);faces.append((base,base+2,base+1) if area>0 else (base,base+1,base+2))
 return surface_mesh(n,slot,label,points,faces,color,surface)
def stroke(n,label,pts,width=.00115,color=INK,offset=.0017,surface=front):
 points=[];faces=[]
 for i,(x,y) in enumerate(pts):
  before=Vector(pts[max(0,i-1)]);after=Vector(pts[min(len(pts)-1,i+1)]);t=(after-before).normalized()
  normal=Vector((-t.y,t.x));taper=.70+.30*math.sin(math.pi*i/max(1,len(pts)-1))
  for side in [-1,1]:
   a=x+normal.x*width*side*taper;b=y+normal.y*width*side*taper
   points.append((a,b,surface(a,b,offset)))
  if i:faces.append((2*i-2,2*i-1,2*i+1,2*i))
 return surface_mesh(n,"face",label,points,faces,color,surface)
def curve(a,b,c,d,steps=30):
 return [tuple((1-t)**3*a[k]+3*(1-t)**2*t*b[k]+3*(1-t)*t*t*c[k]+t**3*d[k] for k in range(2)) for t in [i/steps for i in range(steps+1)]]
exec(compile((ROOT/"blender/yunmi-portrait.py").read_text(encoding="utf8"),str(ROOT/"blender/yunmi-portrait.py"),"exec"),globals())
# Existing sixteen-joint fingers retain all weapon and bicycle contact targets.
exec(compile((ROOT/"blender/yunmi-hand.py").read_text(encoding="utf8"),str(ROOT/"blender/yunmi-hand.py"),"exec"),globals())
exec(compile((ROOT/"blender/yunmi-relaxed-hand.py").read_text(encoding="utf8"),str(ROOT/"blender/yunmi-relaxed-hand.py"),"exec"),globals())
# First-person unit-Z arms: only the upper third has cotton; forearms are bare skin.
for key,radii in [("sleeve",[.043,.042,.037,.029,.022]),("sleeve_upper",[.045,.045,.041,.035,.033]),("sleeve_forearm",[.033,.037,.033,.026,.022])]:
 sn=new(key);rows=[]
 for j in range(33):
  t=j/32;q=t*4;k=min(3,int(q));r=mix(radii[k],radii[k+1],q-k)
  rows.append([(r*math.cos(math.tau*i/40),r*.95*math.sin(math.tau*i/40),t) for i in range(40)])
 rows_mesh(sn,"sleeve","Bare Yunmi arm",rows,SKIN,caps=False)
 if key in ["sleeve","sleeve_upper"]:
  rows=[]
  end=.22 if key=="sleeve" else .43
  for j in range(13):
   t=j/12;rows.append([((.063-.004*t)*math.cos(math.tau*i/48),(.059-.003*t)*math.sin(math.tau*i/48),t*end) for i in range(48)])
  rows_mesh(sn,"sleeve","White short sleeve opening",rows,CLOTH,caps=False)
# Export evaluated meshes before attaching the Blender deformation rig.
lib["ROOT"]=OUT;lib["export_models"]()
raw=(OUT/"blender-models.js").read_text(encoding="utf8");models=json.loads(raw[raw.index("{"):raw.rindex("}")+1])
(ROOT/"yunmi-models.js").write_text('// Blender source: blender/yunmi-player.py; reference portrait and relaxed summer silhouette.\n"use strict";\nObject.assign(globalThis.ValleyBlenderModels,'+json.dumps(models,separators=(",",":"))+');\n',encoding="utf8")
report={"revision":3,"height":1.680,"reference":"2.png, yunmisoft.png, yunmisoft2-1.png and supplied expression sheets","outfit":{"top":"white short sleeve T-shirt","bottom":"blue shorts","shoes":"green and cream low-top sneakers, original three strips"},
 "bodyRig":{"bones":len(RIG),"continuous":["arms","legs","shirt","shorts","neck","ponytail"],"actions":["Idle","Walk","Run","Jump","Fall"]},"rig":[{"name":name,"at":at} for name,at in RIG],"parts":list(models),"expressions":expressions,"hand":ASSETS["yunmi_hand"]["dimensions"]}
(ROOT/"blender/yunmi-player.json").write_text(json.dumps(report,indent=2),encoding="utf8")
exec(compile((ROOT/"blender/yunmi-studio.py").read_text(encoding="utf8"),str(ROOT/"blender/yunmi-studio.py"),"exec"),globals())
