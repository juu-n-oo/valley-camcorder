"""Build the reduced, untextured reference cage from the user's original FBX.

blender -b -t 6 --python-exit-code 1 --python blender/prepare-starex-reference.py -- SOURCE.fbx
Only this preparation step needs the original 58 MB attachment.
"""
from pathlib import Path
import bpy,sys,json,hashlib
import numpy as np

root=Path(__file__).resolve().parents[1]
args=sys.argv[sys.argv.index("--")+1:]
if len(args)!=1:raise ValueError("Pass the supplied Starex FBX after --")
source=Path(args[0]).resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(source),use_anim=False)
meshes=[o for o in bpy.context.scene.objects if o.type=="MESH"]
if len(meshes)!=1:raise ValueError("Expected the original Tripo Starex mesh")
scan=meshes[0]
bpy.context.view_layer.objects.active=scan
bpy.ops.object.select_all(action="DESELECT");scan.select_set(True)
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
scan.data.calc_loop_triangles();original=len(scan.data.loop_triangles)
if original<10000:raise ValueError("The supplied reference has insufficient surface geometry")
reduce=scan.modifiers.new("Reduced supplied reference","DECIMATE");reduce.ratio=.035
bpy.ops.object.modifier_apply(modifier=reduce.name)
data=scan.data;v=np.array([tuple(p.co) for p in data.vertices])
center=(v[:,1].min()+v[:,1].max())/2
v[:,1]=(v[:,1]-center)*4.710/(v[:,1].max()-v[:,1].min())
v[:,2]*=1.985/v[:,2].max()
mask=(abs(v[:,1])<.8)&(v[:,2]>.70)&(v[:,2]<1.20)
v[:,0]*=.910/float(np.quantile(abs(v[mask,0]),.96))
data.vertices.foreach_set("co",v.ravel());data.update()
scan.name="Starex supplied FBX reference";data.materials.clear()
# Buildings, tree reflections and the dealer advertisement never enter the playable finish.
for mat in list(bpy.data.materials):bpy.data.materials.remove(mat)
for image in list(bpy.data.images):bpy.data.images.remove(image)
for obj in list(bpy.data.objects):
    if obj!=scan:bpy.data.objects.remove(obj,do_unlink=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/"blender/starex-scan.blend"),compress=True)
metadata={"fbx":source.stem.removeprefix("tripo_convert_"),"originalTriangles":original,
 "referenceTriangles":len(data.polygons),"referenceVertices":len(data.vertices),
 "calibration":{"length":4.710,"bodyWidth":1.820,"height":1.985,"axis":"Blender -Y forward, +Z up"},
 "sourceSHA256":hashlib.sha256(source.read_bytes()).hexdigest()}
(root/"blender/starex-inspection.json").write_text(json.dumps(metadata,indent=2)+"\n",encoding="utf8")
print("STAREX_REFERENCE_PREPARED",json.dumps(metadata),flush=True)
