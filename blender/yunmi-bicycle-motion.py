"""Author Yunmi's bicycle motion from the orange-shirt rider in 20040508_자전거.mp4.
Run Blender -b --python blender/yunmi-bicycle-motion.py.
Targets are metres in bicycle coordinates: +Y up, +Z forward, +X rider-left.
This is a hand retarget from the video, not captured skeletal data.
The fall at 3:28 is excluded; foliage obscures part of the later normal exit.
"""
import bpy,json,math,sys
from pathlib import Path
from mathutils import Vector,Matrix,Quaternion
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/"tmp/bicycle-video-review/blender"
OUT.mkdir(parents=True,exist_ok=True)
DATA=json.loads((ROOT/"blender/bicycle-reference-motion.json").read_text(encoding="utf8"))
bpy.ops.wm.open_mainfile(filepath=str(ROOT/"blender/yunmi-player.blend"))
sources={}
for obj in bpy.data.objects:
    tag=obj.get("game_asset","")
    if tag.startswith("yunmi_"):sources.setdefault(tag[6:],[]).append(obj)
old_scene=bpy.context.scene
scene=bpy.data.scenes.new("Yunmi bicycle - video reference")
bpy.context.window.scene=scene
def bp(p):return Vector((p[0],-p[2],p[1]))
def empty(name,parent=None):
    o=bpy.data.objects.new(name,None);scene.collection.objects.link(o)
    if parent:o.parent=parent
    o.empty_display_type="SPHERE";o.empty_display_size=.025
    return o
root=empty("Yunmi bicycle animation controls")
root.rotation_euler.z=math.pi
parts={}
def part(name,key=None):
    key=key or name
    control=empty(name,root);parts[name]=control
    for source in (sources.get(key,[]) if key=="shoe" else []):
        obj=source.copy();obj.data=source.data.copy();obj.animation_data_clear()
        for mod in list(obj.modifiers):obj.modifiers.remove(mod)
        obj.parent=control;obj.matrix_parent_inverse=Matrix.Identity(4);obj.matrix_basis=Matrix.Identity(4)
        scene.collection.objects.link(obj);obj.hide_render=False;obj.hide_viewport=False;obj.hide_set(False)
        obj.name=name+" surface"
    return control
for key in ["pelvis","torso","neck","head","hair","face_neutral","ponytail_0","ponytail_1","ponytail_2","ponytail_3"]:part(key)
for side in ["left","right"]:
    for key in ["thigh","shin","shoe","upper_arm","forearm"]:part(side+"_"+key,key)

# Copy the true weighted summer body; the empty controls below retarget its joints.
body_source=bpy.data.objects["Yunmi full body rig"]
bodyrig=body_source.copy();bodyrig.data=body_source.data.copy();bodyrig.animation_data_clear()
scene.collection.objects.link(bodyrig);bodyrig.parent=root;bodyrig.matrix_basis=Matrix.Identity(4);bodyrig.hide_set(False);bodyrig.hide_render=False
for src in list(old_scene.objects):
    if src.parent!=body_source or src.type!="MESH":continue
    obj=src.copy();obj.data=src.data.copy();obj.animation_data_clear();scene.collection.objects.link(obj);obj.parent=bodyrig
    obj.hide_render=False;obj.hide_viewport=False;obj.hide_set(False)
    for mod in obj.modifiers:
        if mod.type=="ARMATURE":mod.object=bodyrig
BODY_RIG=json.loads((ROOT/"blender/yunmi-player.json").read_text(encoding="utf8"))["rig"]
# Both hands retain the source's real sixteen deforming finger joints.
hands={}
for side in [-1,1]:
    wrapper=empty(("left" if side<0 else "right")+"_hand",root)
    original=bpy.data.objects.get("Yunmi hand rig")
    rig=original.copy();rig.data=original.data.copy();rig.animation_data_clear()
    scene.collection.objects.link(rig);rig.parent=wrapper;rig.matrix_basis=Matrix.Identity(4)
    rig.hide_render=False;rig.hide_viewport=False;rig.hide_set(False)
    source=sources["hand"][0]
    mesh=source.copy();mesh.data=source.data.copy();mesh.animation_data_clear()
    scene.collection.objects.link(mesh);mesh.parent=rig;mesh.matrix_basis=Matrix.Identity(4)
    for mod in list(mesh.modifiers):mesh.modifiers.remove(mod)
    mod=mesh.modifiers.new("Sixteen finger joints","ARMATURE");mod.object=rig
    mesh.hide_render=False;mesh.hide_viewport=False;mesh.hide_set(False)
    hands[side]=(wrapper,rig)
# Use the approved Blender bicycle, without its scan comparisons or old rider.
with bpy.data.libraries.load(str(ROOT/"blender/bicycle.blend"),link=False) as (src,dst):dst.objects=src.objects
bike=[]
for obj in dst.objects:
    tag=obj.get("game_asset","")
    if tag.startswith("bicycle_") and not any(x in tag for x in ["rider_","bead_"]):
        scene.collection.objects.link(obj);obj.hide_render=False;obj.hide_viewport=False;obj.hide_set(False);bike.append(obj)
# The asset library stores parts at local origins; use the authoritative runtime placement.
# Placements come directly from the committed Blender model metadata.
raw=(ROOT/"blender-models.js").read_text(encoding="utf8")
models=json.loads(raw[raw.index("{"):raw.rindex("}")+1])
for obj in bike:obj.location=bp(models[obj["game_asset"]]["source"]["at"])

keep=set(scene.objects)
for obj in list(bpy.data.objects):
    if obj not in keep:bpy.data.objects.remove(obj,do_unlink=True)
for s in list(bpy.data.scenes):
    if s!=scene:bpy.data.scenes.remove(s)
for image in list(bpy.data.images):bpy.data.images.remove(image)
# Drop old comparison data, packed drawings and unrelated actions from this derivative.
bpy.ops.outliner.orphans_purge(do_recursive=True)
def smooth(t):
    t=max(0,min(1,t));return t*t*(3-2*t)
def curve(a,b,c,d,t):
    v=b+.5*t*((c-a)+t*(2*a-5*b+4*c-d+t*(3*b-a-3*c+d)))
    return max(min(b,c),min(max(b,c),v))
def sample(name,time):
    keys=DATA[name]["keys"];time=max(0,min(DATA[name]["duration"],time));i=0
    while i<len(keys)-2 and time>keys[i+1]["t"]:i+=1
    a,b,c,d=keys[max(0,i-1)],keys[i],keys[i+1],keys[min(len(keys)-1,i+2)]
    t=(time-b["t"])/(c["t"]-b["t"])
    p={key:[curve(a[key][j],b[key][j],c[key][j],d[key][j],t) for j in range(3)] for key in ["hip","left","right"]}
    for key in ["lean","grip"]:p[key]=curve(a[key],b[key],c[key],d[key],t)
    return p
def pedal(side,angle):return [side*.114,.288-side*.125*math.cos(angle)+.013,-.105-side*.125*math.sin(angle)]
def pose_at(t):
    if t<=1.45:return sample("mount",t),0
    if t<=2.18:return sample("push",t-1.45),0
    angle=max(0,t-2.18)*math.tau*1.1
    p=dict(hip=DATA["riding"]["hip"][:],left=pedal(1,angle),right=pedal(-1,angle),lean=.105,grip=1)
    p["hip"][0]+=math.sin(angle)*.004;p["hip"][1]+=(1-math.cos(angle*2))*.003
    if t<4.9:return p,angle
    start_angle=(4.9-2.18)*math.tau*1.1
    p=sample("dismount",t-4.9);weight=smooth((t-4.9)/.25)
    start=dict(hip=DATA["riding"]["hip"][:],left=pedal(1,start_angle),right=pedal(-1,start_angle),lean=.105,grip=1)
    start["hip"][0]+=math.sin(start_angle)*.004;start["hip"][1]+=(1-math.cos(start_angle*2))*.003
    for key in ["hip","left","right"]:p[key]=[a+(b-a)*weight for a,b in zip(start[key],p[key])]
    return p,start_angle
def setpart(key,p,turn=None,scale=None):
    obj=parts[key];obj.location=bp(p);obj.rotation_mode="QUATERNION"
    obj.rotation_quaternion=(Matrix.Identity(3) if turn is None else turn).to_quaternion()
    obj.scale=(1,1,1) if scale is None else scale
def knee(h,f,pole,upper=.39,lower=.38):
    delta=f-h;length=max(.03,min(upper+lower-.002,delta.length));axis=delta.normalized()
    x=(upper*upper-lower*lower+length*length)/(2*length)
    bend=(pole-axis*pole.dot(axis)).normalized()
    return h+axis*x+bend*math.sqrt(max(.00001,upper*upper-x*x))
def segment(key,a,b,length):
    # Meshes descend along game -Y (Blender -Z).
    turn=Vector((0,0,-1)).rotation_difference(bp(b-a).normalized()).to_matrix()
    setpart(key,a,turn,(1,1,(b-a).length/length))
def animate(t,frame):
    p,angle=pose_at(t);h=Vector((-p["hip"][0],p["hip"][1],-p["hip"][2]))
    # Rigid upper-body turn in character space, transformed to Blender axes.
    game_turn=Matrix.Rotation(-p["lean"],3,"X")
    # Game X rotation maps to Blender X after the Y/Z basis change.
    basis=Matrix(((1,0,0),(0,0,-1),(0,1,0)))
    turn=basis@game_turn@basis.inverted()
    upper=lambda v:h+game_turn@Vector(v)
    setpart("pelvis",h);setpart("torso",h,turn)
    setpart("neck",upper((0,.42,0)),turn)
    for key in ["head","hair","face_neutral"]:setpart(key,upper((0,.58,-.008)),turn)
    tail=upper((0,.475,.155))
    for i in range(4):
        setpart("ponytail_"+str(i),tail,turn)
        tail+=game_turn@Vector((0,-(.11 if i==2 else .14),0))
    for side,key in [(-1,"left"),(1,"right")]:
        foot=Vector((-p[key][0],p[key][1],-p[key][2]))
        hip=h+Vector((side*.09,0,0));ankle=foot+Vector((0,.104,0))
        mid=knee(hip,ankle,Vector((side*.12,0,-1)))
        segment(key+"_thigh",hip,mid,.39);segment(key+"_shin",mid,ankle,.38);setpart(key+"_shoe",foot)
        shoulder=upper((side*.16,.368,0))
        rest=h+Vector((side*.205,0,-.05))
        target=Vector((side*.239,1.015,-.278))
        wrist=rest.lerp(target,p["grip"])
        elbow=knee(shoulder,wrist,Vector((side*.4,-.4,.2)),.285,.27)
        segment(key+"_upper_arm",shoulder,elbow,.285);segment(key+"_forearm",elbow,wrist,.27)
        wrapper,rig=hands[side]
        axis=Vector((0,-1,0)).lerp(Vector((0,-.6,-.8)),p["grip"]).normalized()
        across=Vector((side,0,0));dorsal=across.cross(axis).normalized()
        hand_game=Matrix((axis,dorsal,across)).transposed()
        hand_blender=basis@hand_game@basis.inverted()
        wrapper.rotation_mode="QUATERNION";wrapper.rotation_quaternion=hand_blender.to_quaternion()
        wrapper.location=bp(wrist)-hand_blender@bp((-.122,-.011,.032))
        for bone in rig.pose.bones:
            if bone.name=="Wrist":continue
            bone.rotation_mode="QUATERNION"
            axis=bone.bone.matrix_local.to_3x3().inverted()@bp((0,0,1))
            amount=.20+(.45 if bone.name.startswith("Thumb") else .95)*p["grip"]
            if bone.name.endswith("DIP"):amount*=.72
            bone.rotation_quaternion=Quaternion(axis.normalized(),-amount)
            bone.keyframe_insert(data_path="rotation_quaternion",frame=frame,group=bone.name)
        wrapper.keyframe_insert(data_path="location",frame=frame)
        wrapper.keyframe_insert(data_path="rotation_quaternion",frame=frame)
    keys=["pelvis","torso","head","left_upper_arm","left_forearm","right_upper_arm","right_forearm","left_thigh","left_shin","right_thigh","right_shin",*["ponytail_"+str(i) for i in range(4)]]
    desired=[]
    for key,joint in zip(keys,BODY_RIG):
        desired.append(parts[key].matrix_basis@Matrix.Translation(-bp(joint["at"]))@bodyrig.data.bones[joint["name"]].matrix_local)
    for i,joint in enumerate(BODY_RIG):
        name=joint["name"];bone=bodyrig.data.bones[name];pose=bodyrig.pose.bones[name];pose.rotation_mode="QUATERNION"
        parent=([j["name"] for j in BODY_RIG].index(bone.parent.name) if bone.parent else -1)
        pose.matrix_basis=bone.matrix_local.inverted()@(bone.parent.matrix_local@desired[parent].inverted() if bone.parent else Matrix.Identity(4))@desired[i]
        for prop in ["location","rotation_quaternion","scale"]:pose.keyframe_insert(data_path=prop,frame=frame,group=name)
    for obj in parts.values():
        for prop in ["location","rotation_quaternion","scale"]:obj.keyframe_insert(data_path=prop,frame=frame)
    for obj in bike:
        key=obj["game_asset"].removeprefix("bicycle_")
        if key=="crank":obj.rotation_euler.x=-angle;obj.keyframe_insert(data_path="rotation_euler",frame=frame)
        if key.startswith("pedal_"):
            obj.location=bp(Vector(pedal(1 if key.endswith("left") else -1,angle))-Vector((0,.013,0)))
            obj.keyframe_insert(data_path="location",frame=frame)
scene.render.fps=60;scene.frame_start=1;scene.frame_end=373
for frame in range(1,374):animate((frame-1)/60,frame)
for label,seconds in [("Grip handlebars",.18),("Step across low frame",.60),("Settle on saddle",1.10),("Push off",1.65),("Pedal",2.18),("Plant foot and rise",5.18),("Return across frame",5.54),("Stand beside bicycle",6.2)]:
    scene.timeline_markers.new(label,frame=round(seconds*60)+1)
root["reference"]="20040508_자전거.mp4; orange-shirt rider; mount 00:07–00:11, ride 01:27–01:39, stopping 03:25–03:28, normal exit 06:58–07:03."
root["method"]="Hand-authored retarget to Yunmi. Fall excluded; later exit partly occluded."
text=bpy.data.texts.new("Bicycle reference targets.json");text.write(json.dumps(DATA,ensure_ascii=False,indent=2))
# Export the same editable target channels into both game runtimes.
encoded=json.dumps(DATA,ensure_ascii=False,indent=2)+"\n"
(ROOT/"unity/Assets/Valley/Resources/ValleyBicycle/RiderReference.json").write_text(encoded,encoding="utf8")
(ROOT/"bicycle-reference-data.js").write_text('// Exported by blender/yunmi-bicycle-motion.py.\n"use strict";\nglobalThis.ValleyCycleReferenceData='+json.dumps(DATA,ensure_ascii=False,separators=(",",":"))+';\n',encoding="utf8")
scene.render.engine="BLENDER_WORKBENCH";scene.display.shading.light="STUDIO";scene.display.shading.studiolight_rotate_z=.4
scene.display.shading.color_type="MATERIAL";scene.display.shading.show_shadows=True;scene.display.shading.show_cavity=True
scene.display.shading.show_object_outline=True;scene.display.shading.object_outline_color=(.03,.03,.025)
scene.display.shading.background_type="WORLD";scene.world=bpy.data.worlds.new("Reference motion review");scene.world.color=(.69,.72,.73)
scene.view_settings.view_transform="Standard";scene.render.resolution_x=900;scene.render.resolution_y=900;scene.render.resolution_percentage=100
camera=bpy.data.objects.new("Motion review camera",bpy.data.cameras.new("Motion review camera"));scene.collection.objects.link(camera);scene.camera=camera
camera.data.type="ORTHO";camera.data.ortho_scale=2.04
camera.location=bp((2.5,1.8,3.1));camera.rotation_euler=(bp((.18,.79,0))-camera.location).to_track_quat("-Z","Y").to_euler()
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.008));ground=bpy.context.object;ground.name="Contact plane"
mat=bpy.data.materials.new("Neutral floor");mat.diffuse_color=(.62,.65,.66,1);ground.data.materials.append(mat)
if "--no-render" not in sys.argv:
    for label,t in [("01-approach",0),("02-grip",.34),("03-step",.65),("04-seat",1.45),("05-push",1.85),("06-pedal",2.9),("07-foot-down",5.18),("08-return",5.54),("09-beside",6.2)]:
        scene.frame_set(round(t*60)+1);scene.render.filepath=str(OUT/(label+".png"));bpy.ops.render.render(write_still=True)
scene.frame_set(175)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"blender/yunmi-bicycle-motion.blend"),compress=True)
report={"source":"20040508_자전거.mp4","rider":"orange shirt","method":"hand-authored retarget, no automated motion capture","fps":60,"frames":373,"targets":len(DATA["mount"]["keys"])+len(DATA["push"]["keys"])+len(DATA["dismount"]["keys"]),"phases":["mount","push","pedal","dismount"],"finger_joints_per_hand":16}
(ROOT/"blender/yunmi-bicycle-motion.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf8")
print("BICYCLE_REFERENCE_MOTION_EXPORTED",json.dumps(report),flush=True)
