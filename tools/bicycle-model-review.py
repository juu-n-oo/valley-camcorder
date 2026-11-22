"""Render the actual editable bicycle, with no source-file mutation.
blender -b --python tools/bicycle-model-review.py -- [output-dir] [blend-file]
"""
import bpy,json,sys,math
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
args=sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
OUT=Path(args[0]) if args else ROOT/"tmp/najin-bicycle-refinement/model"
FILE=Path(args[1]) if len(args)>1 else ROOT/"blender/bicycle.blend"
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(FILE))
raw=(ROOT/"blender-models.js").read_text(encoding="utf8")
models=json.loads(raw[raw.index("{"):raw.rindex("}")+1])
def bp(v):return Vector((v[0],-v[2],v[1]))
scene=bpy.context.scene
for obj in list(scene.objects):
    tag=obj.get("game_asset","")
    if tag.startswith("bicycle_") and "rider_" not in tag and "bead_" not in tag:
        obj.parent=None
        obj.location=bp(models[tag]["source"]["at"])
        obj.hide_render=False;obj.hide_set(False)
    else:obj.hide_render=True
scene.render.engine="BLENDER_WORKBENCH"
sh=scene.display.shading
sh.light="STUDIO";sh.studiolight_rotate_z=.35;sh.color_type="MATERIAL"
sh.show_shadows=True;sh.show_cavity=True;sh.cavity_type="BOTH"
sh.curvature_ridge_factor=1.2;sh.curvature_valley_factor=1.0
sh.show_object_outline=False;sh.background_type="WORLD"
scene.world=bpy.data.worlds.new("Neutral bicycle review");scene.world.color=(.68,.69,.70)
scene.view_settings.view_transform="Standard"
scene.render.resolution_x=1200;scene.render.resolution_y=900;scene.render.resolution_percentage=100
cam=bpy.data.objects.new("Bicycle inspection camera",bpy.data.cameras.new("Bicycle inspection camera"))
scene.collection.objects.link(cam);scene.camera=cam;cam.data.type="ORTHO"
def render(name,at,target,scale):
    cam.location=bp(at);cam.rotation_euler=(bp(target)-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.ortho_scale=scale;scene.render.filepath=str(OUT/(name+".png"))
    bpy.ops.render.render(write_still=True)
render("side",(3,.62,.02),(0,.55,.02),1.75)
render("front",(0,.68,3),(0,.54,0),1.50)
render("quarter",(2.3,1.7,2.5),(0,.52,.02),1.85)
render("handlebar",(1.7,2.2,-1.3),(0,.99,.30),.78)
render("rear-detail",(1.7,1.1,-2.2),(0,.42,-.34),.94)
print("BICYCLE_MODEL_REVIEW",str(OUT),flush=True)
