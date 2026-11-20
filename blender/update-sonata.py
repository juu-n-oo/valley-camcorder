"""Rebuild only the editable Sonata family, preserving every other game asset.
Blender -b --python blender/update-sonata.py
"""
import bpy,json,math
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/"tmp/sonata-lock-review";OUT.mkdir(parents=True,exist_ok=True)
lib={"__name__":"asset_library","__file__":str(ROOT/"blender/build-assets.py")}
exec(compile((ROOT/"blender/build-assets.py").read_text(encoding="utf8"),lib["__file__"],"exec"),lib)
bpy.ops.wm.read_factory_settings(use_empty=True)
recipe=ROOT/"blender/vehicle-assets.py"
exec(compile(recipe.read_text(encoding="utf8"),str(recipe),"exec"),lib)
lib["build_vehicles"]()
assets=lib["ASSETS"];bp=lib["blender_point"]
lib["ROOT"]=OUT;lib["export_models"]()
def decoded(path):
 raw=path.read_text(encoding="utf8");return json.loads(raw[raw.index("{"):raw.rindex("}")+1])
old=decoded(ROOT/"blender-models.js");generated=decoded(OUT/"blender-models.js")
changed=[name for name,data in generated.items() if old.get(name)!=data]
(OUT/"changed-models.json").write_text(json.dumps(changed,indent=2),encoding="utf8")
# Only the four liners, their shared rocker and its datums should change.
unexpected=[name for name in changed if not name.startswith("sedan_door_")]
if unexpected:raise RuntimeError("Unexpected regenerated vehicle changes: "+str(unexpected))
# Preserve unrelated generated rows and the library file format.
rows=(ROOT/"blender-models.js").read_text(encoding="utf8").splitlines(keepends=True)
for i,row in enumerate(rows):
 key=row.strip().split(":",1)[0].strip(chr(34))
 if key in changed:
  indent=row[:len(row)-len(row.lstrip())]
  comma="," if row.rstrip().endswith(",") else ""
  rows[i]=indent+json.dumps(key)+": "+json.dumps(generated[key],separators=(",",":"))+comma+"\n"
(ROOT/"blender-models.js").write_text("".join(rows),encoding="utf8",newline="\n")
family=bpy.data.collections.new("Parked sedan");bpy.context.scene.collection.children.link(family)
for group in assets.values():
 coll=group["collection"]
 if coll.name in bpy.context.scene.collection.children:bpy.context.scene.collection.children.unlink(coll)
 family.children.link(coll);coll.hide_render=True;coll.hide_viewport=True
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"generated-vehicles.blend"),compress=True)
# Isolated real model comparisons, viewed from inside the driver door.
scene=bpy.data.scenes.new("Sonata inner lock - photograph 11");bpy.context.window.scene=scene
def copy_part(name,parent=None,at=(0,0,0),yaw=0):
 node=bpy.data.objects.new(name+" review",None);scene.collection.objects.link(node)
 node.location=bp(at);node.rotation_euler.z=yaw
 if parent:node.parent=parent
 for source,slot,paint,uv in assets[name]["records"]:
  obj=bpy.data.objects.new(source.name,source.data.copy());scene.collection.objects.link(obj);obj.parent=node
 return node
door=assets["sedan_door_front_left"]
control=copy_part("sedan_door_front_left",at=door["sedan"]["at"])
rocker=copy_part("sedan_door_lock",control,door["anchors"]["lock"],math.pi)
lock_at=Vector(bp(tuple(a+b for a,b in zip(door["sedan"]["at"],door["anchors"]["lock"]))))
camera=bpy.data.objects.new("Door lock review camera",bpy.data.cameras.new("Door lock review"))
scene.collection.objects.link(camera);scene.camera=camera
scene.render.engine="BLENDER_WORKBENCH";scene.display.shading.light="STUDIO"
scene.display.shading.studio_light="paint.sl";scene.display.shading.color_type="VERTEX"
scene.display.shading.show_shadows=False;scene.display.shading.show_cavity=True;scene.display.shading.cavity_type="BOTH"
scene.display.shading.show_object_outline=False;scene.display.shading.show_specular_highlight=False
scene.world=bpy.data.worlds.new("Door lock review background");scene.world.color=(.8,.81,.79)
scene.display.shading.background_type="WORLD";scene.view_settings.view_transform="Standard"
scene.render.resolution_x=1100;scene.render.resolution_y=800;scene.render.resolution_percentage=100
camera.data.type="ORTHO"
def render(label,eye,target,scale):
 camera.location=eye;camera.rotation_euler=(target-camera.location).to_track_quat("-Z","Y").to_euler()
 camera.data.ortho_scale=scale;scene.render.filepath=str(OUT/(label+".png"));bpy.ops.render.render(write_still=True)
center=Vector(bp((.77,.61,.33)))
render("door-card",center+Vector(bp((-.9,.18,-.20))),center,1.44)
render("lock-locked",lock_at+Vector(bp((-.25,.045,-.035))),lock_at,.17)
rocker.rotation_euler.z=math.pi-.26;bpy.context.view_layer.update()
render("lock-unlocked",lock_at+Vector(bp((-.25,.045,-.035))),lock_at,.17)
# Replace just the old vehicle family in the complete library.
roots=["Parked sedan","Sonata assembly","Supplied FBX reference"]
bpy.ops.wm.open_mainfile(filepath=str(ROOT/"blender/valley-assets.blend"))
def descendants(coll):
 return [coll]+[nested for child in coll.children for nested in descendants(child)]
remove=[];objects=set()
for name in roots:
 coll=bpy.data.collections.get(name)
 if coll:
  remove.extend(descendants(coll));objects.update(coll.all_objects)
for obj in objects:bpy.data.objects.remove(obj,do_unlink=True)
for coll in reversed(remove):
 if coll.name in bpy.data.collections:bpy.data.collections.remove(coll)
with bpy.data.libraries.load(str(OUT/"generated-vehicles.blend"),link=False) as (source,target):
 target.collections=[name for name in roots if name in source.collections]
for coll in target.collections:
 if coll:bpy.context.scene.collection.children.link(coll)
bpy.context.scene.frame_set(1);bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"blender/valley-assets.blend"),compress=True)
print("SONATA_LOCKS_REBUILT",json.dumps(changed),flush=True)
