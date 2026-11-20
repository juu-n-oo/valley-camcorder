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
OUT=ROOT/"tmp/yunmi-rebuild/model";OUT.mkdir(parents=True,exist_ok=True)
INK=rgb(0x302b27);SKIN=rgb(0xf1c99c);HAIR=rgb(0x40392f);HILITE=rgb(0x83745e)
CLOTH=rgb(0xf8f8f3);PANTS=rgb(0x45688e);GREEN=rgb(0x6d806e);SOLE=rgb(0xf2efe4);WHITE=rgb(0xfffdf5)
def new(k):return asset("yunmi_"+k,"Seo Yunmi - summer drawing model, revision 2")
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
 ("LeftUpper",(-.16,1.208,0)),("LeftForearm",(-.16,.923,0)),
 ("RightUpper",(.16,1.208,0)),("RightForearm",(.16,.923,0)),
 ("LeftThigh",(-.09,.84,0)),("LeftShin",(-.09,.45,0)),
 ("RightThigh",(.09,.84,0)),("RightShin",(.09,.45,0)),
 ("Ponytail0",(0,1.315,.155)),("Ponytail1",(0,1.175,.155)),
 ("Ponytail2",(0,1.035,.155)),("Ponytail3",(0,.925,.155))]
def skin(n,fn):
 ASSETS[n]["skin"]={"count":len(RIG),"weights":fn}
 ASSETS[n]["source"]={"file":"blender/yunmi-player.blend","revision":2,"continuous":True}
def limb_weight(p,upper,lower,joint,span):
 t=smooth(joint-span,joint+span,p[1])
 return [(upper,t),(lower,1-t)]
# Skin arms are one continuous sweep through the elbow. Shoulders lie beneath sewn short sleeves.
n=new("arms")
for side,upper,lower in [(-1,3,4),(1,5,6)]:
 rows=[]
 for y,r,d in catmull([(1.093,.033,.033),(1.075,.040,.038),(1.05,.040,.038),
  (.978,.033,.034),(.938,.032,.033),(.923,.033,.034),(.905,.034,.034),(.85,.038,.034),
  (.77,.031,.028),(.691,.025,.024),(.643,.022,.022)],4):
  x=side*.16
  rows.append([(x+r*math.cos(math.tau*i/40),y,d*math.sin(math.tau*i/40)) for i in range(40)])
 rows_mesh(n,"toon",("Left" if side<0 else "Right")+" seamless arm",rows,SKIN)
skin(n,lambda p:limb_weight(p,3 if p[0]<0 else 5,4 if p[0]<0 else 6,.923,.061))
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
body=profile(n,"White cotton tee body",[(.837,.143,.092),(.857,.145,.095),(.925,.140,.096),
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
bpy.ops.mesh.primitive_cylinder_add(vertices=64,radius=.047,depth=.17,location=blender_point((0,1.25,0)))
cutter=bpy.context.object;cut=body.modifiers.new("Open crew neck","BOOLEAN");cut.operation="DIFFERENCE";cut.object=cutter
bpy.context.view_layer.objects.active=body;bpy.ops.object.modifier_apply(modifier=cut.name);bpy.data.objects.remove(cutter,do_unlink=True)
for f in body.data.polygons:f.use_smooth=True
dec=body.modifiers.new("Game topology","DECIMATE");dec.ratio=.20;bpy.ops.object.modifier_apply(modifier=dec.name)
ASSETS[n]["records"]=[(body,"toon",CLOTH,None)]
def shirt_weights(p):
 x,y,z=p;side=-1 if x<0 else 1
 t=max(smooth(.12,.19,abs(x)),(1-smooth(1.10,1.18,y))*smooth(.11,.155,abs(x)))*smooth(1.035,1.095,y)
 return [(1,1-t),(3 if side<0 else 5,t)]
# Narrow seams and a rounded crew collar follow the shirt deformation.
for side in [-1,1]:
 pts=[(side*(.16+.055*math.cos(math.tau*i/64)),1.080,.054*math.sin(math.tau*i/64)) for i in range(65)]
 pipe(n,"Turned short sleeve hem",pts,.0021,rgb(0xd9dcd7))
pipe(n,"Crew neck rib",[(.050*math.cos(math.tau*i/72),1.222-.016*max(0,-math.sin(math.tau*i/72)),.049*math.sin(math.tau*i/72)) for i in range(73)],.0041,rgb(0xe4e7e2))
pipe(n,"Tee turned bottom hem",[(.144*math.cos(math.tau*i/80),.85+.003*math.sin(math.tau*i/80),.094*math.sin(math.tau*i/80)) for i in range(81)],.0017,rgb(0xd5dad6))
for side in [-1,1]:
 pipe(n,"Small fabric fold",[(side*.115,.86,-.056),(side*.12,.88,-.060),(side*.126,.905,-.057)],.0010,rgb(0xd6dbd8))
skin(n,shirt_weights)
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
# The ankle sits inside a padded collar. The low-top keeps the original three cream strips.
n=new("shoe")
sole_sections=[(-.171,.022),(-.161,.061),(-.130,.077),(-.04,.082),(.05,.071),(.086,.058),(.096,.022)]
rows=[]
for z,w in catmull(sole_sections,5):
 rows.append([(w*math.cos(math.tau*i/40),.021+.017*math.copysign(abs(math.sin(math.tau*i/40))**.40,math.sin(math.tau*i/40)),z) for i in range(40)])
rows_mesh(n,"toon","Rounded rectangular cream sole",rows,SOLE)
rows=[]
SHOE_UPPER=catmull([(-.167,.013,.044),(-.158,.054,.067),(-.129,.073,.084),(-.066,.076,.107),(-.01,.070,.13),(.052,.061,.13),(.085,.049,.108),(.09,.015,.079)],5)
for z,w,h in SHOE_UPPER:
 rows.append([(w*math.cos(math.tau*i/48),.041+(h-.041)*max(0,math.sin(math.tau*i/48)),z) for i in range(48)])
rows_mesh(n,"toon","Soft green canvas upper",rows,GREEN)
# Padded collar with an actual opening.
rows=[]
for t in [0,.25,.5,.75,1]:
 r=.045+.006*math.sin(t*math.pi);y=.108+.020*math.sin(t*math.pi)
 rows.append([(r*math.cos(math.tau*i/56),y,.021+.048*math.sin(math.tau*i/56)) for i in range(56)])
rows_mesh(n,"toon","Padded sneaker collar",rows,rgb(0x5d705f),caps=False)
def vamp(x,z):
 for a,b in zip(SHOE_UPPER,SHOE_UPPER[1:]):
  if a[0]<=z<=b[0]:
   t=(z-a[0])/(b[0]-a[0]);w=mix(a[1],b[1],t);h=mix(a[2],b[2],t)
   return .041+(h-.041)*math.sqrt(max(0,1-(x/w)**2))+.0014
 return .08
for i in range(3):
 z=-.041-i*.025;points=[];faces=[]
 for j in range(33):
  x=-.069+.138*j/32
  for edge in [-1,1]:
   q=z+edge*.0055;points.append((x,vamp(x,q),q))
  if j:faces.append((j*2-2,j*2-1,j*2+1,j*2))
 mesh(n,"toon","Flat cream sneaker strip",points,faces,SOLE)
pipe(n,"Canvas toe seam",[(-.068,.062,-.118),(-.042,.077,-.142),(0,.080,-.151),(.042,.077,-.142),(.068,.062,-.118)],.0011,rgb(0x526551))
pipe(n,"Sole edge",[(w*math.cos(math.tau*i/64),.027,.0+(.133 if math.sin(math.tau*i/64)<0 else .091)*math.sin(math.tau*i/64)-.026) for i in range(65) for w in [.079]],.0011,rgb(0x667164))
# A short continuous neck has blended weights into the chest and the head.
n=new("neck");profile(n,"Soft neck",[(1.197,.043,.041),(1.235,.044,.042),(1.285,.048,.046),(1.305,.052,.048)],SKIN)
skin(n,lambda p:[(1,1-smooth(1.23,1.29,p[1])),(2,smooth(1.23,1.29,p[1]))])
# Cheek/jaw profile is broader and flatter at the face, matching the drawing rather than a sphere.
FACE_ROWS=[(-.184,.018,.050,.065),(-.177,.071,.080,.081),(-.158,.123,.104,.102),(-.124,.158,.122,.116),
 (-.075,.181,.135,.131),(-.018,.187,.139,.141),(.048,.184,.137,.147),(.109,.167,.129,.136),
 (.164,.128,.101,.105),(.199,.070,.059,.064),(.211,.008,.008,.008)]
FACE_CURVE=catmull(FACE_ROWS,8)
def section(y):
 for a,b in zip(FACE_CURVE,FACE_CURVE[1:]):
  if a[0]<=y<=b[0]:
   t=(y-a[0])/(b[0]-a[0]);return [mix(a[i],b[i],t) for i in [1,2,3]]
 return FACE_ROWS[0][1:] if y<FACE_ROWS[0][0] else FACE_ROWS[-1][1:]
def front(x,y,offset=0):
 w,d,back=section(y)
 return -d*max(.0001,1-min(.99999,abs(x)/w)**3.3)**(1/3.3)-offset
n=new("head");rows=[]
for y in [FACE_ROWS[0][0]+(FACE_ROWS[-1][0]-FACE_ROWS[0][0])*j/80 for j in range(81)]:
 w,d,b=section(y);row=[]
 for i in range(96):
  a=math.tau*i/96;x=w*math.copysign(abs(math.cos(a))**(2/3.3),math.cos(a));z=(-d if math.sin(a)<0 else b)*abs(math.sin(a))**(2/3.3)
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
# Hair cap is continuous around the skull. The shaped fringe has broad, smooth locks, not round tubes.
n=new("hair");rows=[]
for j in range(45):
 row=[];t=j/44
 for i in range(96):
  a=math.tau*i/96;f=max(0,-math.sin(a))
  end=-.172+.299*smooth(.24,.98,f);end+=.023*math.cos(a)*f
  q=math.acos(max(-1,min(1,end/.244)))*t
  row.append((.222*math.sin(q)*math.cos(a),.244*math.cos(q),.024+.191*math.sin(q)*math.sin(a)))
 rows.append(row)
rows_mesh(n,"toon","Smooth parted crown and full back",rows,HAIR,caps=False)
def hairfront(x,y,o=0):
 return -.163+.48*x*x+.09*(y-.06)**2-o
left=bezier([
 ((-.005,.229),(-.098,.247),(-.192,.192),(-.212,.106)),
 ((-.212,.106),(-.232,.004),(-.199,-.139),(-.171,-.233)),
 ((-.171,-.233),(-.184,-.111),(-.178,-.018),(-.146,.037)),
 ((-.146,.037),(-.100,.077),(-.035,.083),(-.003,.142)),
 ((-.003,.142),(.008,.170),(.014,.210),(-.005,.229))])
right=bezier([
 ((-.005,.229),(.085,.254),(.195,.194),(.215,.097)),
 ((.215,.097),(.235,-.003),(.188,-.147),(.155,-.229)),
 ((.155,-.229),(.170,-.122),(.167,-.033),(.139,.028)),
 ((.139,.028),(.101,.062),(.025,.075),(-.003,.142)),
 ((-.003,.142),(.008,.173),(.012,.212),(-.005,.229))])
for label,pts in [("Left swept fringe",left),("Right swept fringe",right)]:
 patch(n,label,pts,HAIR,.003,hairfront,"toon")
 # Back shell gives real thickness in three-quarter and side views.
 zfront=[(x,y,hairfront(x,y,.003)) for x,y in pts];zback=[(x,y,hairfront(x,y,-.021)) for x,y in pts]
 count=len(pts);mesh(n,"toon",label+" edge",zfront+zback,[(i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count)],HAIR)
 stroke(n,label+" lower contour",pts,.0011,rgb(0x28251f),.004,hairfront)
partline=curve((-.005,.228),(-.035,.211),(.015,.165),(-.003,.142))

for pts in [
 bezier([((-.193,.130),(-.161,.185),(-.086,.209),(-.021,.201)),((-.021,.201),(-.077,.185),(-.142,.173),(-.193,.130))]),
 bezier([((.012,.199),(.08,.203),(.155,.173),(.192,.124)),((.192,.124),(.134,.157),(.075,.164),(.012,.199))])]:
 patch(n,"Warm satin crown highlight",pts,HILITE,.0045,hairfront,"face")
# One weighted S-shaped ponytail, four spring controls; there are no separable lock segments.
n=new("ponytail")
rows=[]
for y,x,z,r,d in catmull([(1.325,0,.155,.040,.039),(1.292,.009,.172,.061,.052),(1.22,.020,.185,.076,.058),
 (1.12,.027,.198,.074,.054),(1.02,.025,.205,.060,.046),(.945,.005,.201,.046,.036),(.902,-.033,.183,.024,.024),(.911,-.070,.172,.0015,.0015)],5):
 rows.append([(x+r*math.cos(math.tau*i/48),y,z+d*math.sin(math.tau*i/48)) for i in range(48)])
rows_mesh(n,"toon","Continuous low ponytail with curled tip",rows,HAIR)
def tailweights(p):
 y=p[1]
 if y>=1.25:return [(11,1)]
 if y>=1.105:
  t=smooth(1.105,1.25,y);return [(11,t),(12,1-t)]
 if y>=.98:
  t=smooth(.98,1.105,y);return [(12,t),(13,1-t)]
 t=smooth(.90,.98,y);return [(13,t),(14,1-t)]
skin(n,tailweights)
# A restrained fabric hair tie is the only visible fastening.
pipe(n,"Dark low hair tie",[(.045*math.cos(math.tau*i/56),1.313,.155+.040*math.sin(math.tau*i/56)) for i in range(57)],.005,rgb(0x2a2824))
# Match the original flat, half-lidded white eyes and outlined, unfilled pupils.
expressions=["neutral","focused","tired","hurt","surprised","smile","angry","blink","smirk","laugh","worried"]
for expression in expressions:
 n=new("face_"+expression)
 closed=expression in ["smile","laugh","hurt","blink"]
 for side in [-1,1]:
  x=side*.089;rx=.066
  if closed:
   rise=.018 if expression in ["smile","laugh"] else -.007
   pts=curve((x-rx,-.004),(x-.028,rise),(x+.028,rise),(x+rx,-.004))
   stroke(n,"Soft closed eyelid",pts,.0014)
  else:
   wide=expression=="surprised";top=.042 if wide else .014
   low=-.046 if wide else -.041 if expression=="worried" else -.034
   slope=side*(.15 if expression in ["angry","focused"] else -.055 if expression=="worried" else .018)
   upper=curve((x-rx,top-rx*slope),(x-.022,top+.002),(x+.024,top+.001),(x+rx,top+rx*slope))
   bottom=curve(upper[-1],(x+rx,top-.014),(x+rx,low),(x+rx-.012,low))+curve((x+rx-.012,low),(x+.025,low-.003),(x-.025,low-.003),(x-rx+.012,low))[1:]+curve((x-rx+.012,low),(x-rx,low),(x-rx,top-.014),upper[0])[1:]
   pts=upper+bottom[1:]
   patch(n,"Flat white sclera",pts,WHITE,.00125)
   stroke(n,"Fine upper eyelid",upper,.0016)
   stroke(n,"Fine lower eye contour",bottom,.00105)
   px=x+(-.009 if expression not in ["focused","angry"] else side*.013)
   cy=top-.001;ir=.0125 if not wide else .006
   # U-shaped iris terminates under the lid; it never crosses the skin above it.
   pupil=[(px+ir*math.cos(t),cy-.017*math.sin(t)) for t in [math.pi*j/32 for j in range(33)]]
   stroke(n,"Open outlined pupil",pupil,.0009,rgb(0x625d53),.0019)
  brow=.062 if expression!="angry" else .047
  browpts=curve((x-.050,brow+side*(.015 if expression in ["angry","focused"] else 0)),
   (x-.02,brow+.010),(x+.018,brow+.011),(x+.05,brow-side*(.015 if expression in ["angry","focused"] else 0)))
  stroke(n,"Delicate expressive brow",browpts,.0010,rgb(0x5e4f3b))
  if expression not in ["blink","smile","laugh","hurt","surprised"]:
   stroke(n,"Subtle original under-eye line",[(x+side*.046,-.042),(x+side*.048,-.060)],.00055,rgb(0x9d805e))
 # Tiny nose and a soft mouth, never a black facial block.
 stroke(n,"Small drawn nose",curve((-.004,-.075),(.001,-.077),(.006,-.076),(.008,-.077)),.00065,rgb(0xac8661))
 if expression in ["laugh","surprised","tired","worried"]:
  w=.037 if expression=="laugh" else .017 if expression=="surprised" else .026
  h=.035 if expression=="laugh" else .024 if expression=="surprised" else .012
  pts=[(w*math.cos(math.tau*j/48),-.110+h*math.sin(math.tau*j/48)) for j in range(48)]
  patch(n,"Open expressive mouth",pts,rgb(0x733d34),.0010);stroke(n,"Mouth contour",pts+[pts[0]],.00095)
 elif expression=="hurt":
  pts=curve((-.036,-.111),(-.012,-.123),(.015,-.121),(.036,-.106))
  stroke(n,"Tense small mouth",pts,.0012)
 else:
  smile=.009 if expression in ["neutral","smile","smirk"] else -.005 if expression=="angry" else 0
  stroke(n,"Restrained mouth",curve((-.023,-.112),(-.008,-.112-smile),(.013,-.112-smile),(.027,-.108 if expression=="smirk" else -.112)),.0009,rgb(0x795841))
# Existing sixteen-joint fingers retain all weapon and bicycle contact targets.
exec(compile((ROOT/"blender/yunmi-hand.py").read_text(encoding="utf8"),str(ROOT/"blender/yunmi-hand.py"),"exec"),globals())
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
(ROOT/"yunmi-models.js").write_text('// Blender source: blender/yunmi-player.py; continuous summer drawing model.\n"use strict";\nObject.assign(globalThis.ValleyBlenderModels,'+json.dumps(models,separators=(",",":"))+');\n',encoding="utf8")
report={"revision":2,"height":1.664,"reference":"2.png, yunmisoft.png, yunmisoft2-1.png and supplied expression sheets","outfit":{"top":"white short sleeve T-shirt","bottom":"blue shorts","shoes":"green and cream low-top sneakers, original three strips"},
 "bodyRig":{"bones":len(RIG),"continuous":["arms","legs","shirt","shorts","neck","ponytail"],"actions":["Idle","Walk","Run","Jump","Fall"]},"rig":[{"name":name,"at":at} for name,at in RIG],"parts":list(models),"expressions":expressions,"hand":ASSETS["yunmi_hand"]["dimensions"]}
(ROOT/"blender/yunmi-player.json").write_text(json.dumps(report,indent=2),encoding="utf8")
exec(compile((ROOT/"blender/yunmi-studio.py").read_text(encoding="utf8"),str(ROOT/"blender/yunmi-studio.py"),"exec"),globals())
