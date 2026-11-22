"""Rebuild only the articulated bicycle, preserving all other model library entries."""
import bpy,json,runpy,sys,shutil
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/"tmp/najin-bicycle-refinement/build"
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
ctx=runpy.run_path(str(ROOT/"blender/build-assets.py"),run_name="bicycle_library")["asset"].__globals__
recipe=ROOT/"blender/bicycle-assets.py"
exec(compile(recipe.read_text(encoding="utf8"),str(recipe),"exec"),ctx)
ctx["build_bicycle"]()
ctx["ROOT"]=OUT;ctx["export_models"]()
generated=(OUT/"blender-models.js").read_text(encoding="utf8")
updates={json.loads(line.split(":",1)[0].strip()):line.rstrip(",") for line in generated.splitlines() if line.startswith('  "bicycle_')}
file=ROOT/"blender-models.js";lines=file.read_text(encoding="utf8").splitlines();seen=set()
for i,line in enumerate(lines):
    if line.startswith('  "bicycle_'):
        key=json.loads(line.split(":",1)[0].strip());seen.add(key)
        lines[i]=updates[key]+("," if line.endswith(",") else "")
if seen-set(updates):raise ValueError("Removed bicycle part; preserve runtime references")
insert=max(i for i,line in enumerate(lines) if line.startswith('  "bicycle_'))+1
for key in sorted(set(updates)-seen):
    lines[insert-1]=lines[insert-1].rstrip(",")+",";lines.insert(insert,updates[key]+("," if not lines[insert].startswith("}") else ""));insert+=1
file.write_text("\n".join(lines)+"\n",encoding="utf8")
# A .blend opens assembled, while the exported web meshes remain in part-local space.
for name,group in ctx["ASSETS"].items():
    control=bpy.data.objects.new(name.removeprefix("bicycle_")+" pivot",None)
    group["collection"].objects.link(control);control.location=ctx["blender_point"](group["source"]["at"])
    control.empty_display_size=.018;control["bicycle_part"]=name
    for obj,slot,color,uv in group["records"]:
        obj.parent=control;obj.location=(0,0,0)
    if "rider_" in name or "bead_" in name:
        group["collection"].hide_viewport=True;group["collection"].hide_render=True
# Keep the exact reduced FBX comparisons from the previous source file.
old=ROOT/"blender/bicycle.blend"
if old.exists():
    with bpy.data.libraries.load(str(old),link=False) as (src,dst):
        dst.collections=[n for n in src.collections if n.startswith("Hidden supplied FBX comparisons")]
    for collection in dst.collections:
        bpy.context.scene.collection.children.link(collection)
        collection.hide_render=True;collection.hide_viewport=True
scene=bpy.context.scene;scene.name="Najin reference-fitted child bicycle"
scene.unit_settings.system="METRIC"
scene["design"]="Red frame, yellow basket, no lettering or stickers; approved by user."
scene["geometry_source"]="Original child bicycle photographs and supplied FBX comparisons."
bpy.context.view_layer.update()
bpy.ops.object.select_all(action="DESELECT")
for name,group in ctx["ASSETS"].items():
    if "rider_" in name or "bead_" in name:continue
    for obj in group["collection"].objects:obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(ROOT/"blender/bicycle.fbx"),use_selection=True,object_types={"EMPTY","MESH"},add_leaf_bones=False,bake_anim=False,path_mode="STRIP")
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"bicycle.blend"),compress=True)
shutil.copyfile(OUT/"bicycle.blend",old)
print("BICYCLE_ONLY_REBUILT",len(updates),flush=True)
