"""Bake the natural resting pose without erasing finger spacing or web topology."""
from mathutils import Quaternion
def relax_hand(target):
 for i,label in enumerate(labels):
  # Progressively more curled ring/little fingers make a relaxed anatomical cascade.
  angles=((10,16,9),(14,22,12),(19,28,16),(25,34,19),(12,19,13))[i]
  for j,angle in enumerate(angles):
   name=label+"."+((["CMC","MCP","IP"] if i==4 else ["MCP","PIP","DIP"])[j])
   bone=target.data.bones[name];pose=target.pose.bones[name];pose.rotation_mode="QUATERNION"
   axis=bone.matrix_local.to_3x3().inverted()@Vector(blender_point((0,0,1)))
   pose.rotation_quaternion=Quaternion(axis,-math.radians(angle))
relax_hand(rig);bpy.context.view_layer.update()
evaluated=palm.evaluated_get(bpy.context.evaluated_depsgraph_get())
n=new("hand_relaxed");data=bpy.data.meshes.new_from_object(evaluated)
# This is the actual skinned surface at its true scale. A second voxel union or
# a post-pose shrink would merge the finger gaps and make idle/acting hands pop.
rest=bpy.data.objects.new("Relaxed palm and separated softly curled fingers",data)
ASSETS[n]["collection"].objects.link(rest)
for face in rest.data.polygons:face.use_smooth=True
ASSETS[n]["records"].append((rest,"toon",SKIN,None))
ASSETS[n]["anchors"]={"wrist":(-.122,-.011,.032),"palm":(-.060,-.010,.032)}
ASSETS[n]["source"]={"revision":6,"file":"blender/yunmi-player.blend",
 "pose":"anatomical MCP/PIP/DIP cascade, opposed thumb, original web topology and scale"}
for bone in rig.pose.bones:bone.rotation_quaternion=Quaternion()
bpy.context.view_layer.update()


# The studio, browser and native runtime use the same nine drawing silhouettes.
HAND_ACTING_POSES={
 "wave":((.04,.02,.06,.10,.08),(0.12,0.03,-0.06,-0.14),.04),
 "think":((.07,.68,.83,.91,.42),(0.035,0,-0.025,-0.045),.45),
 "splayed":((.06,.02,.05,.09,.14),(0.19,0.06,-0.09,-0.24),-.12),
 "cover_mouth":((.20,.25,.30,.35,.38),(0.025,0,-0.015,-0.025),.48),
 "open_palm":((.06,.08,.11,.15,.12),(0.1,0.025,-0.045,-0.11),.10),
 "finger_gun":((.015,.93,.95,.96,.05),(0.035,0,-0.01,-0.025),-.45),
 "fist":((.98,1,1,1,.81),(0,0,0,0),.90),
 "clasp":((.72,.80,.84,.88,.52),(0.02,0,-0.01,-0.025),.52),
 "relaxed":((.19,.25,.33,.40,.24),(0.045,0.01,-0.02,-0.05),.26)}
def acting_hand(target,name,amount=1):
 """Apply a named drawing hand after relax_hand; keep wrist/world placement untouched."""
 amount=max(0,min(1,amount))
 curls,spreads,opposition=HAND_ACTING_POSES.get(name,HAND_ACTING_POSES["relaxed"])
 closed=((43,68,35),(51,79,44),(57,83,47),(63,85,52),(25,37,41))
 # A clenched fist folds the proximal phalanges into the palm; a weapon grip
 # keeps those joints shallower around the held object.
 if name=="fist":closed=((84,102,66),(86,104,68),(88,102,66),(88,98,62),(43,52,55))
 for i,label in enumerate(labels):
  for j in range(3):
   key=label+"."+((["CMC","MCP","IP"] if i==4 else ["MCP","PIP","DIP"])[j])
   bone=target.data.bones[key];pose=target.pose.bones[key];pose.rotation_mode="QUATERNION"
   matrix=bone.matrix_local.to_3x3().inverted()
   flex=matrix@Vector(blender_point((0,0,1)))
   turn=Quaternion(flex,-math.radians(closed[i][j]*curls[i]))
   if j==0:
    across=matrix@Vector(blender_point((0,1,0)))
    turn=Quaternion(across,-.90*opposition if i==4 else spreads[i])@turn
   pose.rotation_quaternion=pose.rotation_quaternion.slerp(turn,amount)
