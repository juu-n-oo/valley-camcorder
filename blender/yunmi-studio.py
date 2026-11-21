"""Build the editable weighted rig, authored samples and drawing-comparison renders."""
# This module executes in yunmi-player.py's model context.
B=Matrix(((1,0,0,0),(0,0,-1,0),(0,1,0,0),(0,0,0,1)))
for group in ASSETS.values():
 for o,_,_,_ in group["records"]:o.hide_render=True;o.hide_set(True)
rig.hide_render=True;rig.hide_set(True)
scene=bpy.context.scene
preview=bpy.data.collections.new("Yunmi summer - reference portrait and relaxed body");scene.collection.children.link(preview)
arm=bpy.data.armatures.new("Yunmi continuous deformation skeleton")
bodyrig=bpy.data.objects.new("Yunmi full body rig",arm);preview.objects.link(bodyrig)
bpy.context.view_layer.objects.active=bodyrig;bodyrig.select_set(True);bpy.ops.object.mode_set(mode="EDIT")
for i,(name,at) in enumerate(RIG):
 bone=arm.edit_bones.new(name);bone.head=blender_point(at)
 bone.tail=blender_point((at[0],at[1]+(.15 if i in [0,1,2] else -.12),at[2]))
 if i:
  parent=0 if i in [1,7,9] else 1 if i in [2,3,5] else 2 if i==11 else i-1
  bone.parent=arm.edit_bones[RIG[parent][0]]
bpy.ops.object.mode_set(mode="OBJECT");bodyrig.select_set(False)
controls={}
def duplicate(key):
 result=[]
 for source,slot,paint,uv in ASSETS["yunmi_"+key]["records"]:
  o=bpy.data.objects.new("Yunmi "+key+" - "+source.name,source.data.copy());preview.objects.link(o)
  result.append(o)
 return result
for key in ["shirt","shorts","body","ponytail"]:
 controls[key]=duplicate(key);weightfn=ASSETS["yunmi_"+key]["skin"]["weights"]
 for o in controls[key]:
  for name,at in RIG:o.vertex_groups.new(name=name)
  for v in o.data.vertices:
   for joint,weight in weightfn(game_point(v.co)):
    if weight>.00001:o.vertex_groups[joint].add([v.index],weight,"REPLACE")
  m=o.modifiers.new("Continuous weighted surface","ARMATURE");m.object=bodyrig;o.parent=bodyrig
for key in ["hair","face_neutral"]:
 controls[key]=duplicate(key)
 for o in controls[key]:
  for v in o.data.vertices:v.co+=Vector(blender_point(RIG[2][1]))
  g=o.vertex_groups.new(name="Head");g.add(list(range(len(o.data.vertices))),1,"REPLACE")
  m=o.modifiers.new("Head drawing deformation","ARMATURE");m.object=bodyrig;o.parent=bodyrig
for side in [-1,1]:
 controls["shoe"+str(side)]=duplicate("shoe")
 # Editable hand remains a true 16-joint rig even in the studio.
 hrig=rig.copy();hrig.data=rig.data.copy();hrig.animation_data_clear();hrig.name="Yunmi studio hand "+str(side);preview.objects.link(hrig)
 relax_hand(hrig)
 hrig.hide_render=False;hrig.hide_viewport=False;hrig.hide_set(False)
 for o in duplicate("hand"):
  for m in list(o.modifiers):o.modifiers.remove(m)
  m=o.modifiers.new("Sixteen finger joints","ARMATURE");m.object=hrig;o.parent=hrig
 controls["hand"+str(side)]=hrig
def tr(at):return Matrix.Translation(Vector(blender_point(at)))
def basis(at,down):
 y=Vector(down).normalized()*-1
 back=Vector((0,0,1));x=y.cross(back).normalized();z=x.cross(y).normalized()
 g=Matrix(((x.x,y.x,z.x,at[0]),(x.y,y.y,z.y,at[1]),(x.z,y.z,z.z,at[2]),(0,0,0,1)))
 return B@g@B.inverted()
def knee(a,c,l1,l2,pole):
 a=Vector(a);c=Vector(c);axis=c-a;dist=max(.001,min(l1+l2-.001,axis.length));d=axis.normalized()
 x=(l1*l1-l2*l2+dist*dist)/(2*dist);h=math.sqrt(max(0,l1*l1-x*x))
 p=Vector(pole);p=(p-d*p.dot(d)).normalized()
 return a+d*x+p*h
def set_pose(kind="Idle",phase=0,frame=None):
 idle=kind=="Idle"
 hip=Vector((-.014 if idle else 0,.828 if idle else .84,.006 if idle else 0));lean=0
 if kind=="Cycle":hip=Vector((0,.84,.245));lean=-.105
 if kind=="Jump":hip.y+=.12
 torso=tr(hip)@Matrix.Rotation(lean,4,"X")@Matrix.Rotation(.012 if idle else 0,4,"Y")
 head=torso@tr((0,.58,-.008))
 mats=[None]*len(RIG);mats[0]=tr(hip);mats[1]=torso;mats[2]=head
 for side,u,l,t,s in [(-1,3,4,7,8),(1,5,6,9,10)]:
  wave=math.sin(phase+(math.pi if side>0 else 0));walking=kind in ["Walk","Run"]
  foot=Vector((side*(.09+(.008 if idle else 0)),.003+max(0,wave)*(.07 if walking else 0),-.035+(side*.016 if idle else 0)+(.23*math.cos(phase+(math.pi if side>0 else 0)) if walking else 0)))
  if kind=="Cycle":foot=Vector((side*.114,.301-side*.125*math.cos(phase),.105+side*.125*math.sin(phase)))
  ankle=foot+Vector((0,.104,0));start=hip+Vector((side*.09,0,0));middle=knee(start,ankle,.39,.34,(side*.12,0,-1))
  mats[t]=basis(start,middle-start);mats[s]=basis(middle,ankle-middle)
  for o in controls["shoe"+str(side)]:o.matrix_world=tr(foot)
  shoulder=hip+Vector((side*.16,.325,0))
  wrist=hip+Vector((side*.188,-.207+(side*.006 if idle else 0),-.006+(.17*wave if walking else 0)))
  if kind=="Cycle":wrist=Vector((side*.239,1.015,-.278))
  elbow=knee(shoulder,wrist,.285,.27,(side*.10,-.08,.90))
  mats[u]=basis(shoulder,elbow-shoulder);mats[l]=basis(elbow,wrist-elbow)
  hand=controls["hand"+str(side)]
  # The reference hand X axis follows the forearm; its wrist remains the anchor.
  f=(wrist-elbow).normalized();up=Vector((-side,0,-.18));up=(up-f*up.dot(f)).normalized();right=up.cross(f)
  gm=Matrix(((f.x,-up.x,-side*right.x,0),(f.y,-up.y,-side*right.y,0),(f.z,-up.z,-side*right.z,0),(0,0,0,1)))
  hm=B@gm@Matrix.Diagonal((.92,.92,.92,1))@B.inverted()
  hm.translation=Vector(blender_point(wrist))-hm.to_3x3()@Vector(blender_point((-.122,-.011,.032)))
  hand.matrix_world=hm
 for i in range(4):
  rest=Vector(RIG[11+i][1])-Vector(RIG[2][1])
  mats[11+i]=head@tr(rest)@Matrix.Rotation(math.sin(phase-.25*i)*.05,4,"X")
 desired=[mats[i]@tr(tuple(-v for v in at))@arm.bones[name].matrix_local for i,(name,at) in enumerate(RIG)]
 for i,(name,at) in enumerate(RIG):
  bone=arm.bones[name];pose=bodyrig.pose.bones[name]
  pose.matrix_basis=bone.matrix_local.inverted()@(bone.parent.matrix_local@desired[[n for n,p in RIG].index(bone.parent.name)].inverted() if bone.parent else Matrix.Identity(4))@desired[i]
  if frame is not None:
   pose.keyframe_insert("location",frame=frame,group=name);pose.keyframe_insert("rotation_quaternion",frame=frame,group=name);pose.keyframe_insert("scale",frame=frame,group=name)
 bpy.context.view_layer.update()
for bone in bodyrig.pose.bones:bone.rotation_mode="QUATERNION"
bodyrig.animation_data_create()
for action in ["Idle","Walk","Run","Jump","Fall"]:
 bodyrig.animation_data.action=bpy.data.actions.new(action)
 for frame in range(1,34,4):set_pose(action,(frame-1)/32*math.tau,frame)
bodyrig.animation_data.action=None;set_pose()
# All supplied art is packed as reference, not used as runtime screenshots.
ref=bpy.data.collections.new("Supplied Yunmi drawings - reference only");scene.collection.children.link(ref);ref.hide_render=True;ref.hide_viewport=True
refroot=Path("F:/김원준 문서/드로/me/서윤미/윤미")
for p in [refroot/"2.png",refroot/"Gemini_Generated_Image_5973b45973b45973.png",refroot/"Gemini_Generated_Image_o64qsko64qsko64q (1).png",refroot/"yunmisoft.png",refroot/"yunmisoft2-1.png",*sorted((refroot/"윤미표정연습").glob("*.png"))]:
 if not p.exists():continue
 image=bpy.data.images.load(str(p),check_existing=True);image.pack()
 o=bpy.data.objects.new(p.name,None);o.empty_display_type="IMAGE";o.data=image;ref.objects.link(o)
# Workbench colour values are linear; runtime export above deliberately stays sRGB.
for mat in bpy.data.materials:
 c=mat.diffuse_color;mat.diffuse_color=tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c[:3])+(1,)
scene.render.engine="BLENDER_WORKBENCH";shade=scene.display.shading
shade.light="STUDIO";shade.studio_light="paint.sl";shade.color_type="MATERIAL";shade.show_shadows=False;shade.show_cavity=False
shade.show_specular_highlight=False;shade.show_object_outline=True;shade.object_outline_color=(.018,.016,.014)
shade.background_type="WORLD";scene.world=bpy.data.worlds.new("Drawing comparison studio");scene.world.color=(.91,.92,.91)
scene.view_settings.view_transform="Standard";scene.render.resolution_x=1100;scene.render.resolution_y=1400;scene.render.resolution_percentage=100
camera=bpy.data.objects.new("Yunmi comparison camera",bpy.data.cameras.new("Drawing comparison"));scene.collection.objects.link(camera);scene.camera=camera;camera.data.type="ORTHO"
def render(label,at,target,scale):
 camera.location=blender_point(at);camera.rotation_euler=(Vector(blender_point(target))-camera.location).to_track_quat("-Z","Y").to_euler();camera.data.ortho_scale=scale
 scene.render.filepath=str(OUT/(label+".png"));bpy.ops.render.render(write_still=True)
for label,at in [("front",(0,.98,-4)),("three-quarter",(1.4,1.1,-4)),("side",(4,1.0,-.15)),("back",(1.4,1.05,4))]:render(label,at,(0,.83,0),1.89)
scene.render.resolution_x=1100;scene.render.resolution_y=1100
render("face",(0,1.45,-3),(0,1.43,0),.56)
set_pose("Cycle",1.9);scene.render.resolution_x=1100;scene.render.resolution_y=1400
render("cycle",(2,1.1,-4),(0,.83,.1),1.89)
set_pose("Run",1.5);render("bent-joints",(1.1,1,-4),(0,.83,0),1.89);set_pose()
# Keep shoes and articulated hands in the complete editable FBX, following the limb bones.
for side in [-1,1]:
 for obj in controls["shoe"+str(side)]+[controls["hand"+str(side)]]:
  world=obj.matrix_world.copy();obj.parent=bodyrig;obj.parent_type="BONE"
  obj.parent_bone=("Left" if side<0 else "Right")+("Forearm" if obj.type=="ARMATURE" else "Shin")
  obj.matrix_world=world
bpy.context.view_layer.update()
# Rig export includes real deforming weights instead of rigid one-bone pieces.
bpy.ops.object.select_all(action="DESELECT");bodyrig.select_set(True)
for key in ["shirt","shorts","body","ponytail","hair","face_neutral"]:
 for o in controls[key]:o.select_set(True)
for side in [-1,1]:
 for obj in controls["shoe"+str(side)]:obj.select_set(True)
 hand=controls["hand"+str(side)];hand.select_set(True)
 for child in hand.children:child.select_set(True)
bpy.context.view_layer.objects.active=bodyrig
bpy.ops.export_scene.fbx(filepath=str(ROOT/"blender/yunmi-player.fbx"),use_selection=True,object_types={"ARMATURE","MESH"},
 add_leaf_bones=False,use_mesh_modifiers=False,bake_anim=True,bake_anim_use_all_actions=True,path_mode="STRIP")
scene.unit_settings.system="METRIC";bpy.context.preferences.filepaths.save_version=0
camera.data.ortho_scale=1.89;camera.location=blender_point((1.4,1.1,-4));camera.rotation_euler=(Vector(blender_point((0,.83,0)))-camera.location).to_track_quat("-Z","Y").to_euler()
save_target=ROOT/"blender/yunmi-player.blend"
try:
 bpy.ops.wm.save_as_mainfile(filepath=str(save_target),compress=True)
except RuntimeError:
 # Windows can leave a complete @ file when replacing the previous .blend.
 import shutil
 staged=save_target.with_name(save_target.name+"@")
 if not staged.exists() or staged.stat().st_mtime<save_target.stat().st_mtime or staged.stat().st_size<1000000:raise
 shutil.copyfile(staged,save_target);staged.unlink()
 print("Recovered complete Blender save from the Windows staging file",flush=True)
print("YUNMI_CONTINUOUS_MODEL_EXPORTED",len(models),flush=True)
