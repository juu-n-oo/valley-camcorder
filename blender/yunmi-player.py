"""Editable 2D-styled Yunmi character, expressions, ponytail and articulated hands.
Blender --background --python blender/yunmi-player.py
The supplied drawings guide proportions, colours and expressions, not a photographic human.
"""
import bpy,bmesh,json,math,sys
from mathutils import Vector,Matrix
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
lib={"__name__":"asset_library","__file__":str(ROOT/"blender/build-assets.py")}
exec(compile((ROOT/"blender/build-assets.py").read_text(encoding="utf8"),lib["__file__"],"exec"),lib)
for k in ["ASSETS","asset","mesh","tube","rows_mesh","lathe","box","rgb","game_point","blender_point","catmull"]:
 globals()[k]=lib[k]
bpy.ops.wm.read_factory_settings(use_empty=True)
OUT=ROOT/"tmp/yunmi-review/model";OUT.mkdir(parents=True,exist_ok=True)
INK=rgb(0x191916);SKIN=rgb(0xebbd90);HAIR=rgb(0x423b2e);HILITE=rgb(0x7c6b4f)
CLOTH=rgb(0xb9bbb6);PANTS=rgb(0x35374b);GREEN=rgb(0x657b68);SOLE=rgb(0xe4e3d5);WHITE=rgb(0xfaf9ec)
def new(k):return asset("yunmi_"+k,"Seo Yunmi - drawing proportions and ink contours")
def pipe(n,label,points,r,color):
 return tube(n,"toon",label,[(p,r,r) for p in points],color,sides=10,density=3)
def profile(n,label,rows,color,sides=28):
 return lathe(n,"toon",label,catmull(rows,3),color,sides=sides)
def ellipsoid(n,label,center,scale,color,rings=16,sides=32):
 rows=[]
 for j in range(rings+1):
  a=-math.pi/2+math.pi*j/rings
  rows.append([(center[0]+scale[0]*math.cos(a)*math.cos(math.tau*i/sides),
                center[1]+scale[1]*math.sin(a),center[2]+scale[2]*math.cos(a)*math.sin(math.tau*i/sides)) for i in range(sides)])
 return rows_mesh(n,"toon",label,rows,color)
# Each limb is modelled at its real joint, rather than stretched cubes.
n=new("torso")
profile(n,"Loose rounded hoodie with waist rib",[(0,.134,.085),(.025,.141,.090),(.09,.148,.10),(.22,.164,.105),(.33,.174,.101),(.39,.139,.083),(.422,.080,.069)],CLOTH)
# Pocket seam, hem, hood opening, drawstrings and cuffs stay readable in 3D.
pipe(n,"Kangaroo pocket top",[(-.085,.128,-.098),(0,.116,-.108),(.085,.128,-.098)],.0018,rgb(0x74776f))
for side in [-1,1]:
 pipe(n,"Pocket side",[(side*.09,.12,-.096),(side*.075,.061,-.094)],.0017,rgb(0x74776f))
 pipe(n,"Hood drawstring",[(side*.033,.39,-.072),(side*.038,.315,-.110),(side*.034,.245,-.112)],.0023,rgb(0x686b64))
 box(n,"toon","Drawstring aglet",(side*.034,.244,-.112),(.005,.017,.004),INK,.001)
pipe(n,"Hood neckline",[(-.074,.402,-.039),(-.061,.386,-.08),(0,.371,-.091),(.061,.386,-.08),(.074,.402,-.039)],.0065,rgb(0x8b8e87))
ellipsoid(n,"Folded hood",(0,.356,.075),(.121,.098,.056),rgb(0x9ca097))
n=new("pelvis")
profile(n,"Waist and relaxed jeans",[(-.09,.136,.081),(-.04,.143,.092),(.025,.137,.092),(.067,.124,.083)],PANTS)
pipe(n,"Waist seam",[(-.115,.047,-.064),(0,.04,-.087),(.115,.047,-.064)],.002,rgb(0x262938))
for part,length,rows in [
 ("thigh",.39,[(0,.081,.083),(.07,.088,.089),(.22,.080,.080),(.35,.069,.071),(.39,.068,.067)]),
 ("shin",.38,[(0,.069,.070),(.12,.074,.071),(.26,.077,.071),(.36,.078,.071),(.38,.079,.071)])]:
 n=new(part);profile(n,"Relaxed straight jeans",[(-y,w,d) for y,w,d in rows],PANTS)
 pipe(n,"Jeans outer seam",[(.078,-length+.04,0),(.078,-length*.5,0),(.070,-.025,0)],.0015,rgb(0x494b60))
n=new("shoe")
# A wide toe and white sole reproduce the drawn low-top, with three cream stripes.
profile(n,"Broad white sole",[(0,.081,.145),(.018,.087,.151),(.039,.084,.148)],SOLE)
ellipsoid(n,"Rounded green sneaker",(0,.065,-.026),(.081,.061,.135),GREEN,rings=10,sides=28)
profile(n,"Soft shoe collar",[(.047,.056,.071),(.102,.053,.065),(.121,.049,.061)],GREEN,sides=24)
for i in range(3):
 box(n,"toon","Cream sneaker stripe",(-.012+i*.023,.111,-.070),(.012,.005,.061),SOLE,.002)
pipe(n,"Sole ink seam",[(-.079,.029,.079),(-.081,.029,-.067),(-.048,.029,-.137),(0,.029,-.145),(.048,.029,-.137),(.081,.029,-.067),(.079,.029,.079)],.0018,rgb(0x4d514b))
for part,length,top,bottom in [("upper_arm",.285,.067,.052),("forearm",.27,.052,.036)]:
 n=new(part)
 profile(n,"Soft hoodie sleeve",[(.025,top*.32,top*.30),(0,top*.89,top*.82),(-.025,top,top*.90),(-length*.5,(top+bottom)/2,(top+bottom)*.45),
  (-length+.026,bottom*1.08,bottom),(-length,bottom,bottom*.88)],CLOTH,sides=24)
 if part=="forearm":
  profile(n,"Knitted wrist cuff",[(-length-.008,bottom*.90,bottom*.82),(-length+.032,bottom*.94,bottom*.85)],rgb(0xa4a79f),sides=24)
n=new("neck");profile(n,"Short drawn neck",[(-.03,.046,.044),(.07,.044,.043)],SKIN,sides=24)
n=new("head")
profile(n,"Soft cheek and compact jaw",[(-.183,.045,.073),(-.169,.102,.103),(-.137,.148,.127),(-.079,.177,.140),
 (.005,.180,.144),(.082,.171,.138),(.150,.137,.112),(.188,.078,.066),(.201,.008,.008)],SKIN,sides=40)
# Side ears are small, partly covered by the hair.
for side in [-1,1]:
 ellipsoid(n,"Small ear",(side*.173,-.018,.008),(.020,.041,.018),SKIN,rings=8,sides=16)
n=new("hair")
rows=[]
for j in range(19):
 t=j/18;row=[]
 for i in range(48):
  a=math.tau*i/48;front=max(0,-math.sin(a))
  end=-.205+.295*(lambda t:t*t*(3-2*t))(max(0,min(1,(front-.35)/.5)));angle=math.acos(max(-1,min(1,end/.235)))
  q=angle*t
  row.append((.211*math.sin(q)*math.cos(a),.235*math.cos(q),.026+.191*math.sin(q)*math.sin(a)))
 rows.append(row)
rows_mesh(n,"toon","Parted scalp, full back volume",rows,HAIR,caps=False)
# Flat broad locks, with pointed ends. The low side locks frame the cheeks.
for side in [-1,1]:
 pts=[((-.013,.19,-.098),.073,.031),
  ((side*.071,.137,-.135),.076,.036),((side*.143,.064,-.139),.049,.031),
  ((side*.179,-.059,-.113),.028,.021),((side*.174,-.213,-.074),.001,.001)]
 tube(n,"toon","Swept face-framing fringe",pts,HAIR,sides=20,density=5)
# A painted highlight follows the crown instead of looking like a metallic reflection.
tube(n,"toon","Broad crown highlight",[
 ((-.153,.123,-.096),.009,.002),((-.104,.171,-.110),.013,.002),
 ((-.015,.188,-.109),.011,.002),((.091,.165,-.102),.011,.002),((.148,.116,-.095),.001,.001)],HILITE,sides=10,density=4)
for i,(length,width,depth) in enumerate([(.14,.075,.065),(.15,.084,.066),(.14,.075,.055)]):
 n=new("ponytail_"+str(i))
 tube(n,"toon","Low ponytail articulated lock",[
 ((0,0,0),width*.85,depth*.80),((.009,-length*.28,.015),width,depth),
 ((.022,-length*.65,.026),width*.86,depth*.79),((.043,-length,.007),width*(1.0 if i<2 else .025),depth*(.90 if i<2 else .025))],HAIR,sides=24,density=3)
 if i==0:
  profile(n,"Dark hair tie",[(-.02,.052,.052),(.014,.054,.054)],INK,sides=24)
n=new("bag")
box(n,"toon","Green canvas satchel",(0,0,0),(.195,.226,.075),GREEN,.020)
box(n,"toon","Canvas satchel flap",(0,.043,-.044),(.185,.090,.012),rgb(0x71856e),.009)
box(n,"toon","Satchel clasp",(0,-.009,-.052),(.025,.024,.009),INK,.004)
# Expressions are separate geometric ink/sclera patches conforming to the face.
def front(x,y,offset=.002):return -.144+.85*x*x+.30*y*y-offset
def patch(n,label,pts,color,offset=.002):
 points=[(x,y,front(x,y,offset)) for x,y in pts]
 return mesh(n,"toon",label,points,[tuple(range(len(points)))],color,soft=False,consistent=False)
def stroke(n,label,pts,r=.0019):
 return tube(n,"toon",label,[( (x,y,front(x,y,.004)),r,r) for x,y in pts],INK,sides=6,density=1)
def oval(n,label,x,y,rx,ry,color,outline=True):
 pts=[(x+rx*math.cos(math.tau*j/32),y+ry*math.sin(math.tau*j/32)) for j in range(32)]
 patch(n,label,pts,color,.0045)
 if outline:stroke(n,label+" ink",pts+[pts[0]],.0017)
expressions=["neutral","focused","tired","hurt","surprised","smile","angry","blink"]
for expression in expressions:
 n=new("face_"+expression)
 for side in [-1,1]:
  x=side*.084
  if expression in ["hurt","smile","blink"]:
   pts=[(x-.051+.102*j/12,.001+(.013 if expression=="smile" else -.012)*math.sin(math.pi*j/12)) for j in range(13)]
   stroke(n,"Closed expressive eyelid",pts,.0024)
  else:
   wide=expression=="surprised";high=.055 if wide else .026
   top=.033 if wide else .012
   pts=[(x-.054,top+(side*.009 if expression in ["angry","focused"] else 0)),(x+.054,top-(side*.009 if expression in ["angry","focused"] else 0)),
     (x+.050,-high),(x+.019,-high-.007),(x-.043,-high-.006)]
   patch(n,"White eye",pts,WHITE,.0035);stroke(n,"Ink eye contour",pts+[pts[0]],.0022)
   oval(n,"Hollow drawn pupil",x+(.011*side if expression=="focused" else -.006),top-.019,.012 if not wide else .007,.016 if not wide else .010,WHITE)
  browY=.059 if expression!="angry" else .047
  stroke(n,"Eyebrow",[(x-.044,browY+(.018*side if expression=="angry" else .004)),(x,browY+.010),(x+.044,browY-(.018*side if expression=="angry" else .003))],.0016)
  stroke(n,"Small under-eye mark",[(x+side*.040,-.041),(x+side*.042,-.066)],.0012)
 if expression in ["surprised","tired","hurt"]:
  oval(n,"Open mouth",0,-.108,.018 if expression!="hurt" else .036,.025 if expression=="surprised" else .013,rgb(0x63372d))
 else:
  ys=-.105
  curve=.012 if expression=="smile" else -.007 if expression=="angry" else 0
  stroke(n,"Quiet mouth",[(-.025,ys),(-.010,ys-curve),(0,ys-curve),(.014,ys-curve),(.027,ys)],.0017)
 stroke(n,"Tiny nose",[(-.005,-.062),(.007,-.064)],.0011)
# Rounded continuous hand, 16 deforming joints. Wider finger pads and a compact palm.
n=new("hand");digits=[];labels=["Index","Middle","Ring","Little","Thumb"]
palm=tube(n,"toon","Compact cartoon palm and wrist",[
 ((-.126,-.011,.032),.022,.018),((-.105,-.012,.032),.028,.023),
 ((-.075,-.010,.032),.040,.024),((-.045,-.010,.033),.041,.021),((-.024,-.010,.032),.035,.017)],
 SKIN,sides=24,density=3)
chains=[]
for i,(root,length) in enumerate([((-.032,-.010,.004),.067),((-.028,-.010,.023),.076),((-.033,-.010,.043),.068),((-.045,-.010,.062),.054)]):
 root=Vector(root);direction=Vector((1,0,(i-1.3)*.045)).normalized()
 js=[tuple(root+direction*length*t) for t in [0,.46,.76,1]]
 chains.append(js)
 tube(n,"toon","Rounded "+labels[i]+" finger",[(js[0],.0093,.0093),(js[1],.0087,.0086),(js[2],.0076,.0075),(js[3],.0031,.0032)],SKIN,sides=14,density=3)
chains.append([(-.094,-.006,.008),(-.072,-.008,-.010),(-.057,-.009,-.030),(-.043,-.010,-.044)])
tube(n,"toon","Thenar and short opposed thumb",[(chains[4][0],.017,.013),(chains[4][1],.012,.011),(chains[4][2],.010,.009),(chains[4][3],.004,.004)],SKIN,sides=16,density=3)
# Weld the overlaps before deriving weights, avoiding floating sausage fingers.
objs=[r[0] for r in ASSETS[n]["records"]]
bpy.ops.object.select_all(action="DESELECT")
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=palm;bpy.ops.object.join()
remesh=palm.modifiers.new("Weld palm and fingers","REMESH");remesh.mode="VOXEL";remesh.voxel_size=.0028
bpy.ops.object.modifier_apply(modifier=remesh.name)
smooth=palm.modifiers.new("Soft drawing hand contours","SMOOTH");smooth.factor=.50;smooth.iterations=4;bpy.ops.object.modifier_apply(modifier=smooth.name)
for poly in palm.data.polygons:poly.use_smooth=True
ASSETS[n]["records"]=[(palm,"toon",SKIN,None)]
for i,js in enumerate(chains):digits.append({"name":labels[i],"root":js[0],"joints":js,"tip":js[-1],"length":sum((Vector(a)-Vector(b)).length for a,b in zip(js,js[1:]))})
def weights(p):
 p=Vector(p);best=(1e6,0,0)
 for i,js in enumerate(chains):
  for j in range(3):
   a=Vector(js[j]);b=Vector(js[j+1]);axis=b-a;t=max(0,min(1,(p-a).dot(axis)/axis.length_squared));dist=(p-(a+axis*t)).length
   if dist<best[0]:best=(dist,i,j+t)
 dist,i,u=best;root=Vector(chains[i][0]);along=(p-root).dot((Vector(chains[i][1])-root).normalized())
 if along<-.006 or dist>.020:return [(0,1)]
 base=1+i*3;j=min(2,int(u));blend=max(0,min(1,(u-j-.72)/.28))
 result=[(base+j,1-blend),(base+min(2,j+1),blend)]
 if along<.008:
  t=max(0,min(1,(along+.006)/.014));result=[(0,1-t),(base,t)]
 return [(idx,w) for idx,w in result if w>.0001]
ASSETS[n]["skin"]={"count":16,"weights":weights}
ASSETS[n]["anchors"]={"palm":[-.060,-.012,.032],"wrist":[-.122,-.011,.032],"digits":digits}
ASSETS[n]["dimensions"]={"wristToMiddleTip":.17,"palmWidth":.082,"fingerPadDiameter":.0186}
ASSETS[n]["source"]={"file":"blender/yunmi-player.blend","style":"compact rounded hands from Yunmi's hoodie drawings","runtimeJoints":["Wrist"]+[d+"."+j for d in labels for j in (["CMC","MCP","IP"] if d=="Thumb" else ["MCP","PIP","DIP"])]}
# Sleeves use the same unit-Z sweep as the first-person arm solver.
for key,radii in [("sleeve",[.065,.061,.052,.044,.036]),("sleeve_upper",[.065,.064,.061,.056,.052]),("sleeve_forearm",[.052,.049,.043,.037,.036])]:
 sn=new(key);rows=[]
 for j,r in enumerate(radii):
  rows.append([(r*math.cos(math.tau*i/28),r*.91*math.sin(math.tau*i/28),j/4) for i in range(28)])
 rows_mesh(sn,"sleeve","Yunmi soft grey hoodie sleeve",rows,CLOTH,caps=False)
# Real hand armature and FBX for the Unity hand chain.
arm=bpy.data.armatures.new("Yunmi 16-joint hand");rig=bpy.data.objects.new("Yunmi hand rig",arm);bpy.context.scene.collection.objects.link(rig)
bpy.ops.object.select_all(action="DESELECT");rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode="EDIT")
bone=arm.edit_bones.new("Wrist");bone.head=blender_point((-.122,-.011,.032));bone.tail=blender_point((-.042,-.011,.032))
boneNames=["Wrist"]
for i,js in enumerate(chains):
 parent=bone
 for j in range(3):
  label=labels[i]+"."+((["CMC","MCP","IP"] if i==4 else ["MCP","PIP","DIP"])[j]);b=arm.edit_bones.new(label)
  b.head=blender_point(js[j]);b.tail=blender_point(js[j+1]);b.parent=parent;parent=b;boneNames.append(label)
bpy.ops.object.mode_set(mode="OBJECT")
for label in boneNames:palm.vertex_groups.new(name=label)
for v in palm.data.vertices:
 for joint,weight in weights(game_point(v.co)):palm.vertex_groups[boneNames[joint]].add([v.index],weight,"REPLACE")
mod=palm.modifiers.new("Articulated cartoon fingers","ARMATURE");mod.object=rig
palm.parent=rig
bpy.ops.object.select_all(action="DESELECT");rig.select_set(True);palm.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(ROOT/"blender/yunmi-hand-right.fbx"),use_selection=True,object_types={"ARMATURE","MESH"},add_leaf_bones=False,use_mesh_modifiers=False,bake_anim=False,path_mode="STRIP")
# Export the model library without touching any old approved hand source.
lib["ROOT"]=OUT;lib["export_models"]()
raw=(OUT/"blender-models.js").read_text(encoding="utf8");models=json.loads(raw[raw.index("{"):raw.rindex("}")+1])
(ROOT/"yunmi-models.js").write_text('// Blender source: blender/yunmi-player.py and yunmi-player.blend.\n"use strict";\nObject.assign(globalThis.ValleyBlenderModels,'+json.dumps(models,separators=(",",":"))+');\n',encoding="utf8")
report={"reference":"2.png, yunmisoft.png, yunmisoft2.png and expression sheets","height":1.64,"bodyRig":{"bones":18,"actions":["Idle","Walk","Run","Jump","Fall"]},"parts":list(models),"expressions":expressions,"hand":ASSETS["yunmi_hand"]["dimensions"],"style":"soft rounded drawing contours, restrained two-band colour, articulated low ponytail"}
(ROOT/"blender/yunmi-player.json").write_text(json.dumps(report,indent=2),encoding="utf8")
# A complete bone rig and linked meshes for editing and authored motion previews.
for group in ASSETS.values():
 for obj,_,_,_ in group["records"]:obj.hide_render=True;obj.hide_set(True)
rig.hide_render=True;rig.hide_set(True)
preview=bpy.data.collections.new("Yunmi assembled character");bpy.context.scene.collection.children.link(preview)
def assembled(part,at,rotation=(0,0,0),scale=(1,1,1)):
 out=[]
 for source,_,_,_ in ASSETS["yunmi_"+part]["records"]:
  obj=bpy.data.objects.new("Yunmi "+part,source.data.copy());preview.objects.link(obj);obj.location=blender_point(at)
  obj.rotation_euler=rotation;obj.scale=scale;out.append(obj)
 return out
assembled("pelvis",(0,.82,0));assembled("torso",(0,.85,0));assembled("neck",(0,1.25,0))
assembled("head",(0,1.42,0));assembled("hair",(0,1.42,0));assembled("face_neutral",(0,1.42,0))
for i in range(3):assembled("ponytail_"+str(i),(i*.043,1.32-i*.14,.145+i*.007))
for side in [-1,1]:
 assembled("thigh",(side*.090,.79,0));assembled("shin",(side*.090,.40,0));assembled("shoe",(side*.090,.012,-.037))
 assembled("upper_arm",(side*.160,1.207,0));assembled("forearm",(side*.178,.945,-.01))
 hand=assembled("hand",(side*.178,.705,-.04))
 for obj in hand:
  # Local fingers run along X. Turn the wrist down, keep the palm turned inward.
  basis=Matrix(((1,0,0),(0,0,-1),(0,1,0)))
  rot=(basis@Matrix(((0,side,0),(-1,0,0),(0,0,side)))@basis.inverted()).to_4x4()
  obj.rotation_euler=rot.to_euler();obj.location-=rot.to_3x3()@Vector(blender_point((-.122,-.011,.032)))
# Preserve every supplied reference in the editable file.
ref=bpy.data.collections.new("Supplied Yunmi drawings - reference only");bpy.context.scene.collection.children.link(ref);ref.hide_render=True;ref.hide_viewport=True
refroot=Path("F:/김원준 문서/드로/me/서윤미/윤미")
for p in [refroot/"2.png",refroot/"yunmisoft.png",refroot/"yunmisoft2.png",*sorted((refroot/"윤미표정연습").glob("*.png"))]:
 if not p.exists():continue
 image=bpy.data.images.load(str(p),check_existing=True);image.pack()
 obj=bpy.data.objects.new(p.name,None);obj.empty_display_type="IMAGE";obj.data=image;ref.objects.link(obj)
for mat in bpy.data.materials:
 c=mat.diffuse_color
 mat.diffuse_color=tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c[:3])+(1,)
scene=bpy.context.scene;scene.render.engine="BLENDER_WORKBENCH";scene.display.shading.light="FLAT";scene.display.shading.studio_light="paint.sl"
scene.display.shading.color_type="MATERIAL";scene.display.shading.show_shadows=False;scene.display.shading.show_cavity=False
scene.display.shading.show_object_outline=True;scene.display.shading.object_outline_color=(.02,.02,.018)
scene.display.shading.background_type="WORLD";scene.world=bpy.data.worlds.new("Yunmi review studio");scene.world.color=(.88,.88,.86)
scene.view_settings.view_transform="Standard";scene.render.resolution_x=1000;scene.render.resolution_y=1200;scene.render.resolution_percentage=100
camera=bpy.data.objects.new("Yunmi review camera",bpy.data.cameras.new("Drawing comparison camera"));scene.collection.objects.link(camera);scene.camera=camera;camera.data.type="ORTHO";camera.data.ortho_scale=1.88
for label,at in [("front",(0,.83,-3)),("three-quarter",(1.8,1.04,-3)),("back",(1.7,1.04,3))]:
 camera.location=blender_point(at);target=Vector(blender_point((0,.83,0)));camera.rotation_euler=(target-camera.location).to_track_quat("-Z","Y").to_euler()
 scene.render.filepath=str(OUT/(label+".png"));bpy.ops.render.render(write_still=True)
# Full body skeleton, editable deformation groups and reusable authored motion clips.
bodyarm=bpy.data.armatures.new("Yunmi full body skeleton")
fullbody_armature=bpy.data.objects.new("Yunmi full body rig",bodyarm)
scene.collection.objects.link(fullbody_armature)
bpy.ops.object.select_all(action="DESELECT")
fullbody_armature.select_set(True);bpy.context.view_layer.objects.active=fullbody_armature
bpy.ops.object.mode_set(mode="EDIT")
bonespec=[("Hips",(0,.84,0),(0,.98,0),None),("Torso",(0,.86,0),(0,1.24,0),"Hips"),
 ("Head",(0,1.24,0),(0,1.62,0),"Torso")]
for side,label in [(-1,"Left"),(1,"Right")]:
 bonespec.extend([(label+"Thigh",(side*.09,.79,0),(side*.09,.40,0),"Hips"),
  (label+"Shin",(side*.09,.40,0),(side*.09,.115,0),label+"Thigh"),
  (label+"Foot",(side*.09,.115,0),(side*.09,.06,-.13),label+"Shin"),
  (label+"UpperArm",(side*.16,1.207,0),(side*.178,.945,-.01),"Torso"),
  (label+"Forearm",(side*.178,.945,-.01),(side*.178,.705,-.04),label+"UpperArm"),
  (label+"Hand",(side*.178,.705,-.04),(side*.178,.57,-.04),label+"Forearm")])
for i in range(3):
 bonespec.append(("Ponytail"+str(i),(i*.043,1.32-i*.14,.145+i*.007),
  (i*.043+.043,1.18-i*.14,.152+i*.007),"Head" if i==0 else "Ponytail"+str(i-1)))
for name,start,end,parent in bonespec:
 b=bodyarm.edit_bones.new(name);b.head=blender_point(start);b.tail=blender_point(end)
 if parent:b.parent=bodyarm.edit_bones[parent]
bpy.ops.object.mode_set(mode="OBJECT")
for obj in list(preview.objects):
 part=obj.name.removeprefix("Yunmi ").split(".")[0]
 side="Left" if obj.location.x<0 else "Right"
 bone={"pelvis":"Hips","torso":"Torso","neck":"Head","head":"Head","hair":"Head","face_neutral":"Head",
  "thigh":side+"Thigh","shin":side+"Shin","shoe":side+"Foot",
  "upper_arm":side+"UpperArm","forearm":side+"Forearm","hand":side+"Hand"}.get(part,
  "Ponytail"+part[-1] if part.startswith("ponytail_") else "Torso")
 group=obj.vertex_groups.new(name=bone);group.add(list(range(len(obj.data.vertices))),1,"REPLACE")
 modifier=obj.modifiers.new("Yunmi full body deformation","ARMATURE");modifier.object=fullbody_armature
 obj.parent=fullbody_armature
fullbody_armature.animation_data_create()
for action_name,amplitude in [("Idle",.018),("Walk",.34),("Run",.65),("Jump",.23),("Fall",.72)]:
 fullbody_armature.animation_data.action=bpy.data.actions.new(action_name)
 for frame in range(1,34,4):
  phase=(frame-1)/32*math.tau
  for bone in fullbody_armature.pose.bones:
   bone.rotation_mode="XYZ";value=0
   if "Thigh" in bone.name:value=math.sin(phase+(math.pi if bone.name.startswith("Right") else 0))*amplitude
   if "Shin" in bone.name:value=-max(0,math.sin(phase))*amplitude*.8
   if "UpperArm" in bone.name:value=-math.sin(phase+(math.pi if bone.name.startswith("Right") else 0))*amplitude*.7
   if bone.name.startswith("Ponytail"):value=math.sin(phase-.4)*amplitude*.3
   if action_name=="Fall" and bone.name=="Torso":value=.72
   bone.rotation_euler=(value,0,0);bone.keyframe_insert("rotation_euler",frame=frame,group=bone.name)
fullbody_armature.animation_data.action=None
for bone in fullbody_armature.pose.bones:bone.rotation_euler=(0,0,0)
bpy.ops.object.select_all(action="DESELECT");fullbody_armature.select_set(True)
for obj in preview.objects:obj.select_set(True)
bpy.context.view_layer.objects.active=fullbody_armature
bpy.ops.export_scene.fbx(filepath=str(ROOT/"blender/yunmi-player.fbx"),use_selection=True,
 object_types={"ARMATURE","MESH"},add_leaf_bones=False,use_mesh_modifiers=False,
 bake_anim=True,bake_anim_use_all_actions=True,path_mode="STRIP")


scene.unit_settings.system="METRIC";bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"blender/yunmi-player.blend"),compress=True)
print("YUNMI_PLAYER_EXPORTED",len(models),flush=True)
