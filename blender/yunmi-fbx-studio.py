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
bodyrig["Eye center spacing metres"]=META["face"]["interocularDistance"];bodyrig["Eye inner gap metres"]=META["face"]["innerGap"];bodyrig["No nose"]=True
bpy.context.view_layer.objects.active=bodyrig;bodyrig.select_set(True);bpy.ops.object.mode_set(mode="EDIT")
tails={0:15,15:1,1:16,16:2,3:4,5:6,7:8,9:10,8:19,10:20,17:3,18:5,19:21,20:22,11:12,12:13,13:14}
for i,(name,at) in enumerate(RIG):
 bone=arm.edit_bones.new(name);bone.head=blender_point(at)
 tail=RIG[tails[i]][1] if i in tails else (at[0],at[1]-ASSETS["yunmi_shirt"]["anchors"]["skeleton"]["forearm"],at[2]) if i in (4,6) else (at[0],at[1]+.13,at[2]) if i==2 else (at[0],at[1]-.08,at[2])
 bone.tail=blender_point(tail)
for i,(name,at) in enumerate(RIG):
 if RIG_PARENTS[i] is not None:arm.edit_bones[name].parent=arm.edit_bones[RIG[RIG_PARENTS[i]][0]]
control_points={}
for side,label in [(-1,"L"),(1,"R")]:
 for key,at in [("Foot IK",(side*.07,.114,0)),("Knee pole",(side*.10,.55,-.42)),("Hand IK",(side*.163,ASSETS["yunmi_shirt"]["anchors"]["skeleton"]["wristHeight"],-.008)),("Elbow pole",(side*.33,1.04,.30))]:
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
def basis(at,down,shared_x=None):
 y=Vector(down).normalized()*-1
 x=Vector(shared_x)-y*Vector(shared_x).dot(y) if shared_x is not None else y.cross(Vector((0,0,1)))
 if x.length<1e-7:x=y.cross(Vector((1,0,0)))
 x.normalize();z=x.cross(y).normalized()
 g=Matrix(((x.x,y.x,z.x,at[0]),(x.y,y.y,z.y,at[1]),(x.z,y.z,z.z,at[2]),(0,0,0,1)));return B@g@B.inverted()
def bend_axis(a,b,c):
 up=(Vector(a)-Vector(b)).normalized();fallback=up.cross(Vector((0,0,1)))
 if fallback.length<1e-7:fallback=up.cross(Vector((1,0,0)))
 axis=(Vector(b)-Vector(a)).cross(Vector(c)-Vector(b))
 if axis.length<1e-7:axis=fallback
 if axis.dot(fallback)<0:axis=-axis
 return axis.normalized()
def knee(a,c,l1,l2,pole):
 a=Vector(a);c=Vector(c);axis=c-a;dist=max(.001,min(l1+l2-.001,axis.length));d=axis.normalized()
 xx=(l1*l1-l2*l2+dist*dist)/(2*dist);h=math.sqrt(max(0,l1*l1-xx*xx));p=Vector(pole);p=(p-d*p.dot(d)).normalized();return a+d*xx+p*h
# Bone-parent the secondary rigs before baking their local transforms.
for side in (-1,1):
 for obj in controls["shoe"+str(side)]+[controls["hand"+str(side)]]:
  world=obj.matrix_world.copy();obj.parent=bodyrig;obj.parent_type="BONE"
  obj.parent_bone=("Left" if side<0 else "Right")+("Forearm" if obj.type=="ARMATURE" else "Foot")
  obj.matrix_world=world
exec(compile((ROOT/"blender/yunmi-studio-acting.py").read_text(encoding="utf8"),"yunmi-studio-acting.py","exec"),globals())
from mathutils import Quaternion
for bone in bodyrig.pose.bones:bone.rotation_mode="QUATERNION"
ACTING_LIBRARY={}
owners=[bodyrig]+[controls["hand"+str(side)] for side in (-1,1)]
for side in (-1,1):owners.extend(controls["shoe"+str(side)])
owners.extend(o.data.shape_keys for o in controls["face_neutral"] if o.data.shape_keys)
actions=["Idle","Walk","Run","Jump","Fall"]+[key for key in ACTING_ACTIONS if key!="Idle"]
for action_name in actions:
 action=bpy.data.actions.new(action_name);action.use_fake_user=True;bindings=[]
 for owner in owners:
  owner.animation_data_create();owner.animation_data.action=action
  slot=action.slots.new(owner.id_type,owner.name);owner.animation_data.action_slot=slot;bindings.append((owner,slot))
 ACTING_LIBRARY[action_name]=(action,bindings)
 for frame in range(1,50,4):set_pose(action_name,(frame-1)/48*math.tau,frame)
 for owner in owners:owner.animation_data.action=None
bodyrig["Acting library"]="Idle, Walk, Run, Jump, Fall, Wave, Think, Surprise, Laugh, Shrug, FingerGun, Cheer, Shy, Angry"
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
for expression in EXPRESSIONS:
 obj=controls["face_neutral"][0];key=obj.data.shape_keys.key_blocks[expression+"_Open"];key.value=1
 render("face-"+expression,(0,1.51,-3),(0,1.50,0),.37);key.value=0
scene.render.resolution_y=1400
for kind,phase in [("Wave",1),("Think",1),("Surprise",1),("Laugh",1),("Shrug",1),("FingerGun",1),("Cheer",1),("Shy",1),("Angry",1),("Cycle",1.9),("Run",1.5)]:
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
install_acting_playlist()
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
