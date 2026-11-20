"""Inspect the supplied FBX scans without changing them; retain reduced comparison meshes.
Run: blender -b --python blender/bicycle-reference.py -- [reference folder]
The playable articulated asset remains independent from these hidden scan references.
"""
import bpy,json,sys,math
from pathlib import Path
from mathutils import Matrix,Vector
repo=Path(__file__).resolve().parents[1]
args=sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
refs=Path(args[0]) if args else Path("F:/김원준 문서/드로/me/전령/ZULY00/실제 참고/자전거")
out=repo/"tmp/bicycle-implementation";out.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(repo/"blender/bicycle.blend"))
# Give Blender the same display colors as the game vertex colors.
def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
for mat in bpy.data.materials:
 color=tuple(mat.diffuse_color);mat.use_nodes=True
 node=mat.node_tree.nodes.get("Principled BSDF")
 if node:
  node.inputs["Base Color"].default_value=(*[linear(v) for v in color[:3]],color[3])
  if "0.84 0.78 0.36" in mat.name:
   node.inputs["Transmission Weight"].default_value=.65;node.inputs["Roughness"].default_value=.14;node.inputs["IOR"].default_value=1.46
reference_collection=bpy.data.collections.new("Hidden supplied FBX comparisons");bpy.context.scene.collection.children.link(reference_collection)
report={"coordinate_system":"metres; game forward +Z, Blender forward -Y; rider right -X","scan_models":[],"playable":{"wheel_radius":.25,"wheelbase":.9,"basket":"yellow molded plastic","frame":"red, no decals","training_wheels":"random reference palette per game instance"}}
for index,file in enumerate(sorted(refs.glob("*/*.fbx"))):
 previous=set(bpy.data.objects)
 bpy.ops.import_scene.fbx(filepath=str(file),use_image_search=True)
 imported=[o for o in bpy.data.objects if o not in previous and o.type=="MESH"]
 points=[o.matrix_world@Vector(v) for o in imported for v in o.bound_box]
 lo=Vector([min(v[i] for v in points) for i in range(3)]);hi=Vector([max(v[i] for v in points) for i in range(3)])
 scale=1.38/(hi.x-lo.x);center=Vector(((hi.x+lo.x)/2,(hi.y+lo.y)/2,lo.z))
 norm=Matrix.Rotation(-math.pi/2,4,"Z")@Matrix.Scale(scale,4)@Matrix.Translation(-center)
 row={"file":file.name,"vertices":sum(len(o.data.vertices) for o in imported),"triangles":sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in imported),"source_bounds":[list(lo),list(hi)],"reference_length_m":1.38,"height_m":(hi.z-lo.z)*scale}
 report["scan_models"].append(row)
 for o in imported:
  o.matrix_world=norm@o.matrix_world
  bpy.context.view_layer.objects.active=o;o.select_set(True)
  modifier=o.modifiers.new("Reduced reference only","DECIMATE");modifier.ratio=.035
  bpy.ops.object.modifier_apply(modifier=modifier.name);o.select_set(False)
  for collection in list(o.users_collection):collection.objects.unlink(o)
  reference_collection.objects.link(o)
  o["original_fbx"]=file.name;o["reference_only"]=True;o.name="Supplied scan "+str(index+1)
 print("SCAN_REFERENCE",json.dumps(row),flush=True)
reference_collection.hide_render=True;reference_collection.hide_viewport=True
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(repo/"blender/bicycle.blend"),compress=True)
(out/"reference-inspection.json").write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding="utf8")
print("BICYCLE_REFERENCES_RETAINED",flush=True)
