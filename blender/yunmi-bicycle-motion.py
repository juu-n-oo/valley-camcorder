"""Editable Najin bicycle motion using the exact web/native contact rig.
Run tools/export-cycle-motion.cjs first. Legacy filename retained for project links.
The current body is retained; this file does not redesign the character's face/outfit.
"""
import bpy,json,sys,math
from pathlib import Path
from mathutils import Matrix,Vector
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/"tmp/najin-bicycle-refinement/motion"
OUT.mkdir(parents=True,exist_ok=True)
DATA=json.loads((ROOT/"tmp/najin-bicycle-refinement/motion-palettes.json").read_text(encoding="utf8"))
bpy.ops.wm.open_mainfile(filepath=str(ROOT/"blender/yunmi-player.blend"))
source=bpy.data.objects["Yunmi full body rig"]
scene=bpy.data.scenes.new("Kang Najin bicycle - shared contact motion");bpy.context.window.scene=scene
B=Matrix(((1,0,0,0),(0,0,-1,0),(0,1,0,0),(0,0,0,1)));BI=B.inverted()
def mat(v):return Matrix([[v[r+c*4] for c in range(4)] for r in range(4)])
def bp(p):return Vector((p[0],-p[2],p[1]))
body=source.copy();body.data=source.data.copy();body.animation_data_clear();body.parent=None
body.matrix_world=Matrix.Identity(4);scene.collection.objects.link(body);body.name="Najin retained body - bicycle animation"
body.hide_render=False;body.hide_viewport=False;body.hide_set(False)
for bone in body.pose.bones:
    for constraint in list(bone.constraints):bone.constraints.remove(constraint)
    bone.rotation_mode="QUATERNION"
for src in list(bpy.data.objects):
    if src.parent!=source or src.type!="MESH" or src.parent_type=="BONE" or src.get("game_asset")=="yunmi_shoe":continue
    obj=src.copy();obj.data=src.data.copy();obj.animation_data_clear();obj.parent=body;obj.parent_type="OBJECT"
    obj.matrix_parent_inverse=Matrix.Identity(4);obj.matrix_basis=Matrix.Identity(4);scene.collection.objects.link(obj)
    obj.hide_render=False;obj.hide_viewport=False;obj.hide_set(False)
    if obj.data.shape_keys:
        obj.data.shape_keys.animation_data_clear()
        for key in obj.data.shape_keys.key_blocks:key.value=0
    for modifier in obj.modifiers:
        if modifier.type=="ARMATURE":modifier.object=body
hands=[]
for side in [1,-1]:
    with bpy.data.libraries.load(str(ROOT/"blender/najin-cycle-hand.blend"),link=False) as (src,dst):dst.objects=src.objects
    rig=next(o for o in dst.objects if o.type=="ARMATURE");rig.animation_data_clear()
    for o in dst.objects:scene.collection.objects.link(o);o.hide_render=False;o.hide_set(False)
    for b in rig.pose.bones:b.rotation_mode="QUATERNION"
    hands.append(rig)
shoes=[]
for side in [1,-1]:
    root=bpy.data.objects.new("Left shoe" if side>0 else "Right shoe",None);scene.collection.objects.link(root);shoes.append(root)
    for part in DATA["shoe"]:
        vv=part["vertices"];positions=[bp(vv[i:i+3]) for i in range(0,len(vv),11)];ii=part["indices"]
        mesh=bpy.data.meshes.new("Actual runtime sneaker");mesh.from_pydata(positions,[],[ii[i:i+3] for i in range(0,len(ii),3)]);mesh.update()
        obj=bpy.data.objects.new("Retained sneaker",mesh);scene.collection.objects.link(obj);obj.parent=root
        material=bpy.data.materials.new("Retained dark sneaker");material.diffuse_color=(.08,.085,.09,1);mesh.materials.append(material)
        for f in mesh.polygons:f.use_smooth=True
with bpy.data.libraries.load(str(ROOT/"blender/bicycle.blend"),link=False) as (src,dst):dst.objects=src.objects
bike=[]
for obj in dst.objects:
    key=obj.get("game_asset","")
    if (key.startswith("bicycle_") and "rider_" not in key and "bead_" not in key) or obj.get("bicycle_part"):
        if obj.get("bicycle_part","").startswith(("bicycle_rider_","bicycle_bead_")):continue
        scene.collection.objects.link(obj);obj.hide_set(False);obj.hide_render=False;bike.append(obj)
keep=set(scene.objects)
for obj in list(bpy.data.objects):
    if obj not in keep:bpy.data.objects.remove(obj,do_unlink=True)
for other in list(bpy.data.scenes):
    if other!=scene:bpy.data.scenes.remove(other)
def key_rig(rig,palette,names,frame):
    desired={}
    for i,name in enumerate(names):
        bone=rig.data.bones[name];desired[name]=B@mat(palette[i*16:(i+1)*16])@BI@bone.matrix_local
    for name in names:
        bone=rig.data.bones[name];pose=rig.pose.bones[name]
        parent=bone.parent
        pose.matrix_basis=bone.matrix_local.inverted()@(parent.matrix_local@desired[parent.name].inverted() if parent and parent.name in desired else Matrix.Identity(4))@desired[name]
        for prop in ["location","rotation_quaternion","scale"]:pose.keyframe_insert(prop,frame=frame,group=name)
def key_transform(obj,m,frame):
    obj.matrix_world=m;obj.rotation_mode="QUATERNION"
    for p in ["location","rotation_quaternion","scale"]:obj.keyframe_insert(p,frame=frame)
names=[x["name"] for x in DATA["rig"]]
hand_names=["Wrist"]+[d["name"]+"."+suffix for d in DATA["hand"]["digits"] for suffix in (["CMC","MCP","IP"] if d["name"]=="Thumb" else ["MCP","PIP","DIP"])]
for sample in DATA["frames"]:
    frame=sample["frame"];key_transform(body,B@mat(sample["root"])@BI,frame);key_rig(body,sample["body"],names,frame)
    for rig,p in zip(hands,sample["hands"]):
        key_transform(rig,B@mat(p["matrix"])@BI,frame);key_rig(rig,p["palette"],hand_names,frame)
    for obj,m in zip(shoes,sample["shoes"]):key_transform(obj,B@mat(m)@BI,frame)
    for obj in bike:
        key=obj.get("bicycle_part","")
        if key=="bicycle_crank":obj.rotation_euler.x=sample["crank"];obj.keyframe_insert("rotation_euler",frame=frame)
        if key.startswith("bicycle_pedal_"):
            side=1 if key.endswith("left") else -1;a=sample["crank"]
            obj.location=bp((side*.114,.288-side*.125*math.cos(a),-.105-side*.125*math.sin(a)));obj.keyframe_insert("location",frame=frame)
scene.render.fps=DATA["fps"];scene.frame_start=1;scene.frame_end=len(DATA["frames"])
for sample in DATA["frames"]:
    if sample["frame"]==1 or sample["mode"]!=DATA["frames"][sample["frame"]-2]["mode"]:scene.timeline_markers.new(sample["mode"],frame=sample["frame"])
scene["method"]="Exact runtime palettes. Two-bone limbs retain lengths; palms and shoe ball contacts use shared landmarks."
scene["character_status"]="Retained current body. Najin LookLock face/outfit redesign is separate."
scene.render.engine="BLENDER_WORKBENCH";sh=scene.display.shading;sh.light="STUDIO";sh.color_type="MATERIAL";sh.show_shadows=True;sh.show_cavity=True;sh.show_object_outline=False
scene.world=bpy.data.worlds.new("Contact review neutral");scene.world.color=(.65,.67,.69);sh.background_type="WORLD"
scene.view_settings.view_transform="Standard";scene.render.resolution_x=1000;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
cam=bpy.data.objects.new("Motion review camera",bpy.data.cameras.new("Motion review camera"));scene.collection.objects.link(cam);scene.camera=cam
cam.data.type="ORTHO";cam.data.ortho_scale=2.05;cam.location=bp((2.5,1.7,2.8));cam.rotation_euler=(bp((.1,.82,0))-cam.location).to_track_quat("-Z","Y").to_euler()
if "--no-render" not in sys.argv:
    for label,t in [("mount-25",.66),("mount-50",1.325),("mount-75",1.99),("seated",2.65),("push",3.15),("ride",4.6),("exit",6.9)]:
        scene.frame_set(round(t*30)+1);scene.render.filepath=str(OUT/(label+".png"));bpy.ops.render.render(write_still=True)
scene.frame_set(round(4.6*30)+1);bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"blender/yunmi-bicycle-motion.blend"),compress=True)
report={"name":"Kang Najin bicycle contact motion","fps":DATA["fps"],"frames":len(DATA["frames"]),"bodyJoints":len(names),"handJoints":16,"method":scene["method"]}
(ROOT/"blender/yunmi-bicycle-motion.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf8")
print("NAJIN_BICYCLE_MOTION_EXPORTED",report,flush=True)
