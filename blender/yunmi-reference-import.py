"""Prepare the supplied Tripo FBX for editable Yunmi retopology, without editing the input."""
import bpy,json,hashlib,math
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
INPUT=Path("F:/김원준 문서/드로/me/서윤미/윤미/윤미현재/tripo_convert_b67f048e-08bd-4891-a4cd-4f16c1c93789/tripo_convert_b67f048e-08bd-4891-a4cd-4f16c1c93789.fbx")
CACHE=ROOT/"tmp/yunmi-fbx-review/source-reduced.blend"
if CACHE.exists():
 bpy.ops.wm.open_mainfile(filepath=str(CACHE))
else:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.fbx(filepath=str(INPUT),use_anim=False)
 source=next(o for o in bpy.context.scene.objects if o.type=="MESH")
 bpy.context.view_layer.objects.active=source
 reduction=source.modifiers.new("Editable reference budget","DECIMATE");reduction.ratio=.055
 bpy.ops.object.modifier_apply(modifier=reduction.name)
 textures=INPUT.parent/(INPUT.stem+".fbm")
 for im in bpy.data.images:
  candidate=textures/Path(im.filepath).name
  if candidate.exists():im.filepath=str(candidate);im.reload()
source=next(o for o in bpy.context.scene.objects if o.type=="MESH")
source.name="Supplied Yunmi FBX - reduced reference"
scale=1.68/.9791259765625
# A half turn around Blender Z preserves orientation and faces game -Z.
for v in source.data.vertices:
 x,y,z=v.co;v.co=Vector((-x*scale,-y*scale,z*scale))
bpy.context.view_layer.update()
source["original_fbx_sha256"]=hashlib.sha256(INPUT.read_bytes()).hexdigest()
source["original_fbx_file"]=str(INPUT)
source["original_vertices"]=936495;source["original_triangles"]=1873021
source["normalization_scale"]=scale;source["game_height"]=1.68
source["role"]="Original proportions, scalp/ponytail and bare-arm surfaces; editable repair source"
for o in list(bpy.context.scene.objects):
 if o!=source:bpy.data.objects.remove(o,do_unlink=True)
for im in bpy.data.images:
 if im.has_data:im.pack()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"blender/yunmi-reference.blend"),compress=True)
meta={"revision":5,"input":str(INPUT),"sha256":source["original_fbx_sha256"],"inputVertices":936495,"inputTriangles":1873021,
 "workingVertices":len(source.data.vertices),"workingTriangles":len(source.data.polygons),"normalizationScale":scale,
 "height":1.68,"sourceCoordinateSystem":"FBX +Z up / -Y forward; rotated 180 degrees around Blender Z",
 "outfit":"white short-sleeved T-shirt, blue shorts, green/cream sneakers",
 "face":{"nose":False,"width":.290,"eyeCenters":[[-.066,.010],[.066,.010]],"eyeWidth":.090,"eyeHeight":.035,
  "interocularDistance":.132,"innerGap":.042,"gapToEyeWidthRatio":.4666667,"pupilWidth":.022,
  "eyeLineHeight":1.510,"mouthCenter":[0,-.076],"gazeMaxX":.008,"gazeMaxY":.0035},
 "skeleton":{"hips":[0,.906,0],"chest":[0,1.185,0],"head":[0,1.50,-.007],
 "shoulder":[.146,1.265,0],"elbow":[.146,1.015,0],"wrist":[.146,.780,0],
 "hip":[.070,.906,0],"knee":[.070,.514,0],"ankle":[.070,.114,0]},
 "designNotes":["No sculpted or drawn nose","Symmetric eye anchors, shared gaze target and bounded pupils",
 "Keep FBX scalp and ponytail silhouette","Repair fused details; retain source as a separate packed reference"]}
(ROOT/"blender/yunmi-landmarks.json").write_text(json.dumps(meta,ensure_ascii=False,indent=2),encoding="utf8")
print("YUNMI_REFERENCE_PREPARED",len(source.data.polygons),flush=True)
