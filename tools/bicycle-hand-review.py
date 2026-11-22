"""Inspect the exact game hand palettes on the editable Blender hand and bicycle."""
import bpy,json,sys
from pathlib import Path
from mathutils import Matrix,Vector
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/"tmp/najin-bicycle-refinement/hands"
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(ROOT/"blender/bicycle.blend"))
scene=bpy.context.scene
for obj in scene.objects:
    if "rider_" in obj.get("game_asset","") or "bead_" in obj.get("game_asset",""):obj.hide_render=True
def bp(p):return Vector((p[0],-p[2],p[1]))
B=Matrix(((1,0,0,0),(0,0,-1,0),(0,1,0,0),(0,0,0,1)));BI=B.inverted()
def matrix(values):return Matrix([[values[r+c*4] for c in range(4)] for r in range(4)])
data=json.loads((ROOT/"tmp/najin-bicycle-refinement/hand-poses.json").read_text(encoding="utf8"))
hands=[]
for side in [1,-1]:
    with bpy.data.libraries.load(str(ROOT/"blender/najin-cycle-hand.blend"),link=False) as (src,dst):dst.objects=src.objects
    rig=next(o for o in dst.objects if o.type=="ARMATURE")
    for obj in dst.objects:
        scene.collection.objects.link(obj);obj.hide_set(False);obj.hide_render=False
    hands.append(rig)
scene.render.engine="BLENDER_WORKBENCH";sh=scene.display.shading;sh.light="STUDIO";sh.color_type="MATERIAL"
sh.show_cavity=True;sh.cavity_type="BOTH";sh.show_shadows=True;sh.show_object_outline=False
sh.background_type="WORLD";scene.world=bpy.data.worlds.new("Hand contact neutral");scene.world.color=(.65,.67,.68)
scene.view_settings.view_transform="Standard";scene.render.resolution_x=1400;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
cam=bpy.data.objects.new("Hand inspection",bpy.data.cameras.new("Hand inspection"));scene.collection.objects.link(cam);scene.camera=cam;cam.data.type="ORTHO"
for state in data["states"]:
    for rig,item in zip(hands,state["hands"]):
        rig.matrix_world=B@matrix(item["matrix"])@BI
        for i,bone in enumerate(rig.pose.bones):
            # The source builder creates Wrist followed by MCP/PIP/DIP for each digit.
            deform=matrix(item["palette"][i*16:(i+1)*16])
            bone.matrix=B@deform@BI@bone.bone.matrix_local
            bpy.context.view_layer.update()
    for name,at,target,scale in [("top",(1.1,1.9,-.9),(0,1.035,.29),.73),("under",(1.0,.76,.95),(0,1.025,.29),.72)]:
        cam.location=bp(at);cam.rotation_euler=(bp(target)-cam.location).to_track_quat("-Z","Y").to_euler();cam.data.ortho_scale=scale
        scene.render.filepath=str(OUT/(state["name"]+"-"+name+".png"));bpy.ops.render.render(write_still=True)
print("BICYCLE_HAND_REVIEW",str(OUT),flush=True)
