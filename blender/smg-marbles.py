"""Blender-authored glass cat's-eye ammunition for the spiral SMG.
Run: blender -b --python-exit-code 1 --python blender/smg-marbles.py
The supplied photo guides the pale aqua shell and coloured, twisted glass vanes.
"""
import bpy,json,math,sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/"tmp/marble-smg-review/model";OUT.mkdir(parents=True,exist_ok=True)
lib={"__name__":"asset_library","__file__":str(ROOT/"blender/build-assets.py")}
exec(compile((ROOT/"blender/build-assets.py").read_text(encoding="utf8"),lib["__file__"],"exec"),lib)
for name in ["ASSETS","asset","mesh","rgb","blender_point"]:globals()[name]=lib[name]
bpy.ops.wm.read_factory_settings(use_empty=True)
R=.018
palettes=[(0xc83019,0xf4ca35,0x218b68),(0x2679ac,0xe9cd47,0x9bd1bf),
          (0xde7725,0xf0d240,0x389c87),(0x258d60,0xf3e3a4,0x2f6f9b),
          (0xbc3425,0x3394c1,0xe3c44d),(0x327cba,0xd7e6cc,0x3a9c76)]
names=["scarlet-gold","cobalt-gold","amber-jade","jade-cream","tricolour","blue-mist"]
for variant,colors in enumerate(palettes):
    key=asset("smg_marble_"+str(variant),"Reference glass cat's-eye marbles")
    group=ASSETS[key]
    bpy.ops.mesh.primitive_uv_sphere_add(segments=28,ring_count=15,radius=R,location=(0,0,0))
    sphere=bpy.context.object;sphere.name="Continuous pale aqua glass sphere"
    for c in list(sphere.users_collection):c.objects.unlink(sphere)
    group["collection"].objects.link(sphere)
    for p in sphere.data.polygons:p.use_smooth=True
    sphere.data.materials.append(lib["material"]("glass",rgb(0xb0ddce)))
    sphere["game_asset"]=key;sphere["material_slot"]="glass"
    group["records"].append((sphere,"glass",rgb(0xb0ddce),None))
    # Three twisted, solid vanes with a narrow contrasting stripe at each edge.
    for petal in range(3):
        for band in range(2):
            vertices=[];faces=[];steps=20
            phase=petal*math.tau/3+variant*.31
            twist=1.65 if variant%2==0 else -1.45
            low,high=(0,.73) if band==0 else (.73,1)
            for layer in [-1,1]:
                for j in range(steps+1):
                    t=j/steps;bulge=max(.008,math.sin(math.pi*t))**.78
                    angle=phase+twist*(t-.5)
                    for k in range(3):
                        u=low+(high-low)*k/2
                        radial=R*(.025+.59*bulge*u)
                        thickness=layer*.00028*bulge
                        vertices.append((radial*math.cos(angle)-thickness*math.sin(angle),
                                         R*(t*1.50-.75),radial*math.sin(angle)+thickness*math.cos(angle)))
            stride=(steps+1)*3
            for layer in range(2):
                for j in range(steps):
                    for k in range(2):
                        a=layer*stride+j*3+k;b=a+1;c=b+3;d=a+3
                        faces.append((a,b,c,d) if layer==0 else (d,c,b,a))
            for j in range(steps):
                a=j*3;faces.append((a,a+3,a+3+stride,a+stride))
                a=j*3+2;faces.append((a+stride,a+3+stride,a+3,a))
            for j in [0,steps]:
                a=j*3
                for k in range(2):faces.append((a+k,a+k+stride,a+k+1+stride,a+k+1))
            paint=rgb(colors[(petal+band)%3])
            mesh(key,"ribbon","Twisted coloured glass vane",vertices,faces,paint)
    group["dimensions"]={"radius":R,"diameter":R*2}
    group["source"]={"file":"blender/smg-marbles.blend","reference":"supplied aqua glass marbles photo",
                     "variant":names[variant],"features":["transparent spherical shell","three twisted internal colour vanes","contrasting narrow glass stripe"]}
# Export at local origins; the review display placement is separate from game geometry.
lib["ROOT"]=OUT;lib["export_models"]()
raw=(OUT/"blender-models.js").read_text(encoding="utf8")
models=json.loads(raw[raw.index("{"):raw.rindex("}")+1])
(ROOT/"marble-models.js").write_text('// Blender source: blender/smg-marbles.py and smg-marbles.blend.\n"use strict";\nObject.assign(globalThis.ValleyBlenderModels,'+json.dumps(models,separators=(",",":"))+');\n',encoding="utf8")
report={"source":"supplied aqua glass cat's-eye marble photograph","radius":R,"variants":names,"material":{"shell":"pale aqua glass","ior":1.50,"ribbons":"three twisted coloured vanes"},"runtime":{"shellMaterial":53,"coreMaterial":15},"sourceFile":"blender/smg-marbles.blend"}
(ROOT/"blender/smg-marbles.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf8")
# PBR studio for design review; runtime uses the same geometry with a light glass shader.
def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
for mat in bpy.data.materials:
    mat.use_nodes=True;n=mat.node_tree.nodes.get("Principled BSDF")
    color=tuple(mat.diffuse_color)
    n.inputs["Base Color"].default_value=tuple(linear(v) for v in color[:3])+(1,)
    n.inputs["Roughness"].default_value=.13
    if mat.name.startswith("glass"):
        n.inputs["Base Color"].default_value=(.84,.96,.91,1)
        n.inputs["Transmission Weight"].default_value=1;n.inputs["IOR"].default_value=1.50
        n.inputs["Roughness"].default_value=.035
for index,group in enumerate(ASSETS.values()):
    origin=bpy.data.objects.new(names[index]+" review placement",None);group["collection"].objects.link(origin)
    for obj,_,_,_ in group["records"]:obj.parent=origin
    origin.location=((index%3-1)*.052,(index//3-.5)*.052,R)
    origin.rotation_euler=(.22+index*.41,index*.61,index*.39)
scene=bpy.context.scene;scene.name="SMG reference glass marbles"
scene.render.engine="CYCLES";scene.cycles.device="CPU";scene.cycles.samples=40;scene.cycles.use_denoising=True
scene.cycles.max_bounces=10;scene.cycles.transmission_bounces=8
scene.world=bpy.data.worlds.new("Soft white studio");scene.world.use_nodes=True
scene.world.node_tree.nodes["Background"].inputs[0].default_value=(.80,.84,.83,1)
scene.world.node_tree.nodes["Background"].inputs[1].default_value=.55
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.0002));floor=bpy.context.object;floor.name="White studio ground"
mat=bpy.data.materials.new("Warm white");mat.diffuse_color=(.88,.88,.86,1);mat.use_nodes=True;mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value=(.88,.88,.86,1);floor.data.materials.append(mat)
for name,at,power,size in [("Softbox",(-.11,-.07,.19),5,.13),("Long reflection strip",(.12,.04,.16),3,.065)]:
    light=bpy.data.objects.new(name,bpy.data.lights.new(name,"AREA"));scene.collection.objects.link(light)
    light.location=at;light.data.energy=power;light.data.shape="DISK";light.data.size=size
    light.rotation_euler=(Vector((0,0,.01))-light.location).to_track_quat("-Z","Y").to_euler()
camera=bpy.data.objects.new("Marble design camera",bpy.data.cameras.new("Marble design camera"));scene.collection.objects.link(camera)
camera.location=(.025,-.14,.18);camera.rotation_euler=(Vector((0,0,.018))-camera.location).to_track_quat("-Z","Y").to_euler()
camera.data.type="ORTHO";camera.data.ortho_scale=.19;scene.camera=camera
scene.view_settings.view_transform="AgX";scene.render.resolution_x=1400;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
# Keep the supplied picture available as a hidden reference in the editable file.
if "--" in sys.argv:
    args=sys.argv[sys.argv.index("--")+1:]
    if args and Path(args[0]).exists():
        image=bpy.data.images.load(args[0]);image.pack()
        ref=bpy.data.objects.new("Supplied marble photograph - reference only",None);ref.empty_display_type="IMAGE";ref.data=image
        scene.collection.objects.link(ref);ref.hide_render=True;ref.hide_viewport=True
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"blender/smg-marbles.blend"),compress=True)
scene.render.filepath=str(OUT/"marble-design.png");bpy.ops.render.render(write_still=True)
print("SMG_MARBLES_EXPORTED",json.dumps(report),flush=True)
