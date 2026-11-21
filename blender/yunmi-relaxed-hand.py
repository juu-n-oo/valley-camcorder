"""Bake a relaxed five-finger resting hand from the actual sixteen-joint rig."""
from mathutils import Quaternion
def relax_hand(target):
 for i,label in enumerate(labels):
  angles=[[18,22,12],[21,28,14],[25,32,17],[30,36,18],[17,24,18]][i]
  for j,angle in enumerate(angles):
   name=label+"."+((["CMC","MCP","IP"] if i==4 else ["MCP","PIP","DIP"])[j])
   bone=target.data.bones[name];pose=target.pose.bones[name];pose.rotation_mode="QUATERNION"
   axis=bone.matrix_local.to_3x3().inverted()@Vector(blender_point((0,0,1)))
   pose.rotation_quaternion=Quaternion(axis,-math.radians(angle))
relax_hand(rig);bpy.context.view_layer.update()
evaluated=palm.evaluated_get(bpy.context.evaluated_depsgraph_get())
n=new("hand_relaxed");data=bpy.data.meshes.new_from_object(evaluated)
for v in data.vertices:
 wrist=Vector(blender_point((-.122,-.011,.032)));scale=mix(1,.92,smooth(-.112,-.050,game_point(v.co)[0]));v.co=wrist+(v.co-wrist)*scale
rest=bpy.data.objects.new("Relaxed connected palm and softly curled fingers",data)
ASSETS[n]["collection"].objects.link(rest)
bpy.context.view_layer.objects.active=rest
rem=rest.modifiers.new("Soft resting finger volume","REMESH");rem.mode="VOXEL";rem.voxel_size=.0012
bpy.ops.object.modifier_apply(modifier=rem.name)
sm=rest.modifiers.new("Rounded relaxed knuckle transitions","SMOOTH");sm.factor=.50;sm.iterations=5
bpy.ops.object.modifier_apply(modifier=sm.name)
dec=rest.modifiers.new("Even relaxed hand surface","DECIMATE");dec.ratio=.42
bpy.ops.object.modifier_apply(modifier=dec.name)
for face in rest.data.polygons:face.use_smooth=True
ASSETS[n]["records"].append((rest,"toon",SKIN,None))
ASSETS[n]["anchors"]={"wrist":(-.122,-.011,.032)}
ASSETS[n]["source"]={"revision":4,"file":"blender/yunmi-player.blend","pose":"relaxed MCP/PIP/DIP arcs with opposed thumb"}
for bone in rig.pose.bones:bone.rotation_quaternion=Quaternion()
bpy.context.view_layer.update()
