"""Read-only renders of the three retained, reduced supplied FBX comparisons."""
import bpy,sys,json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/"tmp/najin-bicycle-refinement/scans";OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(ROOT/"blender/bicycle.blend"))
scene=bpy.context.scene
scans=[o for o in bpy.data.objects if o.type=="MESH" and o.get("original_fbx")]
for collection in bpy.data.collections:collection.hide_render=False
for obj in scene.objects:obj.hide_render=True
for obj in scans:
    if obj.name not in scene.objects:scene.collection.objects.link(obj)
cam=bpy.data.objects.new("Scan reference inspection",bpy.data.cameras.new("Scan reference inspection"));scene.collection.objects.link(cam);scene.camera=cam;cam.data.type="ORTHO"
scene.render.engine="BLENDER_WORKBENCH";sh=scene.display.shading;sh.light="STUDIO";sh.color_type="MATERIAL";sh.show_cavity=True;sh.show_shadows=True;sh.background_type="WORLD"
scene.world=bpy.data.worlds.new("Scan reference neutral");scene.world.color=(.7,.71,.72);scene.view_settings.view_transform="Standard"
scene.render.resolution_x=1000;scene.render.resolution_y=850;scene.render.resolution_percentage=100
report=[]
for index,obj in enumerate(scans):
    obj.hide_render=False;obj.hide_set(False)
    points=[obj.matrix_world@Vector(p) for p in obj.bound_box]
    lo=Vector([min(p[i] for p in points) for i in range(3)]);hi=Vector([max(p[i] for p in points) for i in range(3)]);center=(lo+hi)/2
    cam.location=center+Vector((2.5,-2.3,1.5));cam.rotation_euler=(center-cam.location).to_track_quat("-Z","Y").to_euler();cam.data.ortho_scale=(hi-lo).length*1.6
    scene.render.filepath=str(OUT/("scan-"+str(index+1)+".png"));bpy.ops.render.render(write_still=True)
    report.append({"file":obj["original_fbx"],"reducedVertices":len(obj.data.vertices),"normalizedBounds":[list(lo),list(hi)]})
    obj.hide_render=True
(OUT/"review.json").write_text(json.dumps(report,indent=2),encoding="utf8")
print("THREE_FBX_COMPARISONS_RENDERED",len(scans),flush=True)
