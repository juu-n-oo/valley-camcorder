"""Editable fitted body/finger rig, facial shape keys, IK controls and authored acting samples."""
B=Matrix(((1,0,0,0),(0,0,-1,0),(0,1,0,0),(0,0,0,1)))
for group in ASSETS.values():
 for o,_,_,_ in group["records"]:o.hide_render=True;o.hide_set(True)
rig.hide_render=True;rig.hide_set(True)
scene=bpy.context.scene
preview=bpy.data.collections.new("Yunmi - FBX fitted animation rig");scene.collection.children.link(preview)
arm=bpy.data.armatures.new("Yunmi fitted body skeleton")
bodyrig=bpy.data.objects.new("Yunmi full body rig",arm);preview.objects.link(bodyrig);bodyrig.show_in_front=True
bodyrig["Source FBX SHA256"]=META["sha256"];bodyrig["Use IK"]=0.0
bodyrig["Eye center spacing metres"]=.132;bodyrig["Eye inner gap metres"]=.042;bodyrig["No nose"]=True
bpy.context.view_layer.objects.active=bodyrig;bodyrig.select_set(True);bpy.ops.object.mode_set(mode="EDIT")
tails={0:15,15:1,1:16,16:2,3:4,5:6,7:8,9:10,8:19,10:20,17:3,18:5,19:21,20:22,11:12,12:13,13:14}
for i,(name,at) in enumerate(RIG):
 bone=arm.edit_bones.new(name);bone.head=blender_point(at)
 tail=RIG[tails[i]][1] if i in tails else (at[0],at[1]-.235,at[2]) if i in (4,6) else (at[0],at[1]+.13,at[2]) if i==2 else (at[0],at[1]-.08,at[2])
 bone.tail=blender_point(tail)
for i,(name,at) in enumerate(RIG):
 if RIG_PARENTS[i] is not None:arm.edit_bones[name].parent=arm.edit_bones[RIG[RIG_PARENTS[i]][0]]
control_points={}
for side,label in [(-1,"L"),(1,"R")]:
 for key,at in [("Foot IK",(side*.07,.114,0)),("Knee pole",(side*.10,.55,-.42)),("Hand IK",(side*.146,.780,0)),("Elbow pole",(side*.33,1.04,.30))]:
  name=key+"."+label;bone=arm.edit_bones.new(name);bone.head=blender_point(at);bone.tail=blender_point((at[0],at[1]+.06,at[2]));bone.use_deform=False;control_points[name]=at
bone=arm.edit_bones.new("Head look");bone.head=blender_point((0,1.51,-.7));bone.tail=blender_point((0,1.57,-.7));bone.use_deform=False
bpy.ops.object.mode_set(mode="OBJECT");bodyrig.select_set(False)
for side,label,u,l,t,s in [(-1,"L",3,4,7,8),(1,"R",5,6,9,10)]:
 for joint,target,pole in [(l,"Hand IK."+label,"Elbow pole."+label),(s,"Foot IK."+label,"Knee pole."+label)]:
  pose=bodyrig.pose.bones[RIG[joint][0]];con=pose.constraints.new("IK");con.name="Animator IK / Use IK switch";con.target=bodyrig;con.subtarget=target;con.pole_target=bodyrig;con.pole_subtarget=pole;con.chain_count=2;con.use_stretch=False;con.influence=0
  driver=con.driver_add("influence").driver;var=driver.variables.new();var.name="ik";var.targets[0].id=bodyrig;var.targets[0].data_path='["Use IK"]';driver.expression="ik"
bodyrig["Use head look"]=0.0
look=bodyrig.pose.bones["Head"].constraints.new("DAMPED_TRACK");look.name="Optional head gaze";look.target=bodyrig;look.subtarget="Head look";look.track_axis="TRACK_NEGATIVE_Z";look.influence=0
ld=look.driver_add("influence").driver;lv=ld.variables.new();lv.name="look";lv.targets[0].id=bodyrig;lv.targets[0].data_path='["Use head look"]';ld.expression="look"
controls={}
def duplicate(key):
 result=[]
 for source,slot,paint,uv in ASSETS["yunmi_"+key]["records"]:
  o=bpy.data.objects.new("Yunmi "+key+" - "+source.name,source.data.copy());preview.objects.link(o);result.append(o)
  if o.data.shape_keys:
   for block in o.data.shape_keys.key_blocks:
    if block.name!="Basis":block.value=0
 return result
for key in ("shirt","shorts","body","ponytail"):
 controls[key]=duplicate(key);weightfn=ASSETS["yunmi_"+key]["skin"]["weights"]
 for o in controls[key]:
  for name,at in RIG:o.vertex_groups.new(name=name)
  for v in o.data.vertices:
   for joint,weight in weightfn(game_point(v.co)):
    if weight>.00001:o.vertex_groups[joint].add([v.index],weight,"REPLACE")
  m=o.modifiers.new("Continuous weighted surface","ARMATURE");m.object=bodyrig;o.parent=bodyrig
for key in ("hair","face_neutral"):
 controls[key]=duplicate(key)
 for o in controls[key]:
  shift=Vector(blender_point(RIG[2][1]))
  if o.data.shape_keys:
   for block in o.data.shape_keys.key_blocks:
    for v in block.data:v.co+=shift
  else:
   for v in o.data.vertices:v.co+=shift
  g=o.vertex_groups.new(name="Head");g.add(list(range(len(o.data.vertices))),1,"REPLACE")
  m=o.modifiers.new("Head / facial shape key deformation","ARMATURE");m.object=bodyrig;o.parent=bodyrig
for side in (-1,1):
 controls["shoe"+str(side)]=duplicate("shoe")
 hrig=rig.copy();hrig.data=rig.data.copy();hrig.animation_data_clear();hrig.name="Yunmi studio hand "+str(side);preview.objects.link(hrig);relax_hand(hrig)
 hrig.hide_render=False;hrig.hide_viewport=False;hrig.hide_set(False)
 for o in duplicate("hand"):
  for m in list(o.modifiers):o.modifiers.remove(m)
  m=o.modifiers.new("Sixteen articulated finger joints","ARMATURE");m.object=hrig;o.parent=hrig
 controls["hand"+str(side)]=hrig
def tr(at):return Matrix.Translation(Vector(blender_point(at)))
def basis(at,down):
 y=Vector(down).normalized()*-1;back=Vector((0,0,1));x=y.cross(back).normalized();z=x.cross(y).normalized()
 g=Matrix(((x.x,y.x,z.x,at[0]),(x.y,y.y,z.y,at[1]),(x.z,y.z,z.z,at[2]),(0,0,0,1)));return B@g@B.inverted()
def knee(a,c,l1,l2,pole):
 a=Vector(a);c=Vector(c);axis=c-a;dist=max(.001,min(l1+l2-.001,axis.length));d=axis.normalized()
 xx=(l1*l1-l2*l2+dist*dist)/(2*dist);h=math.sqrt(max(0,l1*l1-xx*xx));p=Vector(pole);p=(p-d*p.dot(d)).normalized();return a+d*xx+p*h
def set_pose(kind="Idle",phase=0,frame=None):
 idle=kind in ("Idle","Wave","Think","Surprise","Laugh");hip=Vector((-.008 if idle else 0,.901 if idle else .906,.004 if idle else 0))
 if kind=="Cycle":hip=Vector((0,.89,.245))
 if kind=="Jump":hip.y+=.11
 torso=tr(hip)@Matrix.Rotation(-.08 if kind=="Cycle" else .012*math.sin(phase),4,"X")@Matrix.Rotation(.014 if idle else 0,4,"Y")
 head=torso@tr(Vector(RIG[2][1])-Vector(RIG[0][1]));mats=[None]*len(RIG)
 mats[0]=tr(hip);mats[1]=torso@tr(Vector(RIG[1][1])-Vector(RIG[0][1]));mats[2]=head
 mats[15]=torso@tr(Vector(RIG[15][1])-Vector(RIG[0][1]));mats[16]=torso@tr(Vector(RIG[16][1])-Vector(RIG[0][1]))
 for side,u,l,t,s,footidx,clav,twist,shin_twist in [(-1,3,4,7,8,19,17,23,25),(1,5,6,9,10,20,18,24,26)]:
  walking=kind in ("Walk","Run");wave=math.sin(phase+(math.pi if side>0 else 0))
  foot=Vector((side*.077,.003+max(0,wave)*(.09 if walking else 0),-.026+(side*.009 if idle else 0)+(.23*math.cos(phase+(math.pi if side>0 else 0)) if walking else 0)))
  if kind=="Cycle":foot=Vector((side*.114,.301-side*.125*math.cos(phase),.105+side*.125*math.sin(phase)))
  ankle=foot+Vector((0,.114,0));h=hip+Vector((side*.07,0,0));middle=knee(h,ankle,.392,.400,(side*.12,0,-1))
  mats[t]=basis(h,middle-h);mats[s]=basis(middle,ankle-middle);mats[footidx]=tr(ankle)
  mats[21 if side<0 else 22]=tr(foot+Vector((0,.040,-.12)));mats[shin_twist]=mats[s]@tr((0,-.20,0))
  for o in controls["shoe"+str(side)]:o.matrix_world=tr(foot)
  shoulder=Vector(game_point((torso@Vector(blender_point((side*.146,.359,0)))).to_3d()))
  wrist=hip+Vector((side*.163,-.106+side*.006,-.011+(.15*wave if walking else 0)))
  if kind=="Cycle":wrist=Vector((side*.239,1.015,-.278))
  if kind=="Wave" and side>0:wrist=Vector((.33+.025*math.sin(phase*2),1.49,-.14))
  if kind=="Think" and side<0:wrist=Vector((-.035,1.305,-.130))
  if kind=="Surprise":wrist=Vector((side*.21,1.35,-.20))
  acting=kind=="Surprise" or kind=="Wave" and side>0 or kind=="Think" and side<0
  elbow=knee(shoulder,wrist,.250,.235,(side*.35,-1,-.30) if acting else (side*.20,-.08,.90))
  mats[u]=basis(shoulder,elbow-shoulder);mats[l]=basis(elbow,wrist-elbow)
  mats[clav]=torso@tr(Vector(RIG[clav][1])-Vector(RIG[0][1]));mats[twist]=mats[l]@tr((0,-.1175,0))
  hand=controls["hand"+str(side)];relax_hand(hand);f=(wrist-elbow).normalized();up=Vector((-side,0,-.18));up=(up-f*up.dot(f)).normalized();right=up.cross(f)
  gm=Matrix(((f.x,-up.x,-side*right.x,0),(f.y,-up.y,-side*right.y,0),(f.z,-up.z,-side*right.z,0),(0,0,0,1)))
  hm=B@gm@B.inverted();hm.translation=Vector(blender_point(wrist))-hm.to_3x3()@Vector(blender_point((-.122,-.011,.032)));hand.matrix_world=hm
  if kind=="Think" and side<0:
   for di,label in enumerate(labels):
    for ji,angle in enumerate(([4,7,4] if di==0 else [40,60,35] if di<4 else [17,24,18])):
     name=label+"."+((["CMC","MCP","IP"] if di==4 else ["MCP","PIP","DIP"])[ji]);bone=hand.data.bones[name]
     axis=bone.matrix_local.to_3x3().inverted()@Vector(blender_point((0,0,1)))
     hand.pose.bones[name].rotation_quaternion=Quaternion(axis,-math.radians(angle))
  if kind=="Surprise" or kind=="Wave" and side>0:
   for bone in hand.pose.bones:bone.rotation_quaternion=bone.rotation_quaternion.slerp(Quaternion(),.70)
 for i in range(4):
  delta=Vector(RIG[11+i][1])-Vector(RIG[2][1]);mats[11+i]=head@tr(delta)@Matrix.Rotation(math.sin(phase-i*.2)*.035,4,"X")
 desired=[mats[i]@tr(tuple(-v for v in at))@arm.bones[name].matrix_local for i,(name,at) in enumerate(RIG)]
 for i,(name,at) in enumerate(RIG):
  bone=arm.bones[name];pose=bodyrig.pose.bones[name];parent=RIG_PARENTS[i]
  pose.matrix_basis=bone.matrix_local.inverted()@(bone.parent.matrix_local@desired[parent].inverted() if parent is not None else Matrix.Identity(4))@desired[i]
  if frame is not None:
   pose.keyframe_insert("location",frame=frame,group=name);pose.keyframe_insert("rotation_quaternion",frame=frame,group=name);pose.keyframe_insert("scale",frame=frame,group=name)
 bpy.context.view_layer.update()
from mathutils import Quaternion
for bone in bodyrig.pose.bones:bone.rotation_mode="QUATERNION"
bodyrig.animation_data_create()
for action in ("Idle","Walk","Run","Jump","Fall","Wave","Think","Surprise","Laugh"):
 bodyrig.animation_data.action=bpy.data.actions.new(action);bodyrig.animation_data.action.use_fake_user=True
 for frame in range(1,50,4):set_pose(action,(frame-1)/48*math.tau,frame)
bodyrig.animation_data.action=None
for side in (-1,1):
 hand=controls["hand"+str(side)];hand.animation_data_create()
 for acting in ("Idle","Wave","Surprise"):
  hand.animation_data.action=bpy.data.actions.new(acting+" fingers "+("L" if side<0 else "R"));hand.animation_data.action.use_fake_user=True
  for frame in range(1,50,4):
   set_pose(acting,(frame-1)/48*math.tau)
   for finger in hand.pose.bones:finger.keyframe_insert("rotation_quaternion",frame=frame,group=finger.name)
 hand.animation_data.action=None
set_pose()
ref=bpy.data.collections.new("Original expression drawing sheets");scene.collection.children.link(ref);ref.hide_render=True;ref.hide_viewport=True
refroot=Path("F:/김원준 문서/드로/me/서윤미/윤미/윤미표정연습")
for p in sorted(refroot.glob("*.png")):
 image=bpy.data.images.load(str(p),check_existing=True);image.pack();o=bpy.data.objects.new(p.name,None);o.empty_display_type="IMAGE";o.data=image;ref.objects.link(o)
for mat in bpy.data.materials:
 c=mat.diffuse_color;mat.diffuse_color=tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c[:3])+(1,)
scene.render.engine="BLENDER_WORKBENCH";shade=scene.display.shading;shade.light="STUDIO";shade.studio_light="paint.sl";shade.color_type="MATERIAL";shade.show_shadows=False;shade.show_cavity=False
shade.show_specular_highlight=False;shade.show_object_outline=True;shade.object_outline_color=(.024,.020,.016);shade.background_type="WORLD"
scene.world=bpy.data.worlds.new("Yunmi drawing studio");scene.world.color=(.92,.93,.92);scene.view_settings.view_transform="Standard"
scene.render.resolution_x=1100;scene.render.resolution_y=1400;scene.render.resolution_percentage=100
camera=bpy.data.objects.new("Yunmi comparison camera",bpy.data.cameras.new("Fitted drawing comparison"));scene.collection.objects.link(camera);scene.camera=camera;camera.data.type="ORTHO"
def render(label,at,target,scale):
 camera.location=blender_point(at);camera.rotation_euler=(Vector(blender_point(target))-camera.location).to_track_quat("-Z","Y").to_euler();camera.data.ortho_scale=scale
 scene.render.filepath=str(OUT/(label+".png"));bpy.ops.render.render(write_still=True)
for label,at in [("front",(0,1.0,-4)),("quarter",(1.5,1.05,-4)),("side",(4,1.05,-.1)),("back",(1.3,1.05,4))]:render(label,at,(0,.84,0),1.88)
scene.render.resolution_y=1100;render("face",(0,1.51,-3),(0,1.50,0),.37)
for expression in ("smile","laugh","worried","surprised"):
 obj=controls["face_neutral"][0];key=obj.data.shape_keys.key_blocks[expression+"_Open"];key.value=1
 render("face-"+expression,(0,1.51,-3),(0,1.50,0),.37);key.value=0
scene.render.resolution_y=1400
for kind,phase in [("Wave",1),("Think",1),("Surprise",1),("Cycle",1.9),("Run",1.5)]:
 set_pose(kind,phase);render(kind.lower(),(1.4,1.1,-4),(0,.85,.04),1.88)
set_pose()
for side in (-1,1):
 for obj in controls["shoe"+str(side)]+[controls["hand"+str(side)]]:
  world=obj.matrix_world.copy();obj.parent=bodyrig;obj.parent_type="BONE";obj.parent_bone=("Left" if side<0 else "Right")+("Forearm" if obj.type=="ARMATURE" else "Foot");obj.matrix_world=world
bpy.context.view_layer.update();bpy.ops.object.select_all(action="DESELECT");bodyrig.select_set(True)
for key in ("shirt","shorts","body","ponytail","hair","face_neutral"):
 for o in controls[key]:o.select_set(True)
for side in (-1,1):
 for obj in controls["shoe"+str(side)]:obj.select_set(True)
 hand=controls["hand"+str(side)];hand.select_set(True)
 for child in hand.children:child.select_set(True)
bpy.context.view_layer.objects.active=bodyrig
bpy.ops.export_scene.fbx(filepath=str(ROOT/"blender/yunmi-player.fbx"),use_selection=True,object_types={"ARMATURE","MESH"},add_leaf_bones=False,use_mesh_modifiers=False,bake_anim=True,bake_anim_use_all_actions=True,path_mode="STRIP")
for o in controls["face_neutral"]:
 for block in o.data.shape_keys.key_blocks:
  if block.name!="Basis":block.value=0
scene.unit_settings.system="METRIC";bpy.context.preferences.filepaths.save_version=0
camera.data.ortho_scale=1.88;camera.location=blender_point((1.5,1.05,-4));camera.rotation_euler=(Vector(blender_point((0,.84,0)))-camera.location).to_track_quat("-Z","Y").to_euler()
target=ROOT/"blender/yunmi-player.blend"
try:bpy.ops.wm.save_as_mainfile(filepath=str(target),compress=True)
except RuntimeError:
 import shutil
 staged=target.with_name(target.name+"@")
 if not staged.exists():raise
 shutil.copyfile(staged,target);staged.unlink()
print("YUNMI_FBX_CHARACTER_EXPORTED",len(models),"body joints",len(RIG),"facial vertices",len(neutral[0]),flush=True)
