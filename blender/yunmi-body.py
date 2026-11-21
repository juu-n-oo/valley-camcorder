"""Continuous torso, jaw, neck and legs; seamless arms join beneath the cotton."""
n=new("body")
for key in ("legs","neck","head"):
 for source,slot,color,uv in ASSETS["yunmi_"+key]["records"]:
  obj=source.copy();obj.data=source.data.copy()
  ASSETS[n]["collection"].objects.link(obj)
  if key=="head":obj.data.transform(Matrix.Translation(Vector(blender_point(RIG[2][1]))))
  ASSETS[n]["records"].append((obj,"toon",SKIN,None))
profile(n,"Hidden chest and clavicle",[(.75,.117,.075),(.82,.129,.082),(.96,.126,.083),
 (1.08,.130,.076),(1.135,.112,.064),(1.17,.071,.047),(1.205,.045,.041)],SKIN,sides=48)
for side in (-1,1):
 tube(n,"toon","Continuous hidden upper thigh",[
  ((side*.070,.853,0),.040,.047),((side*.082,.77,0),.051,.056),
  ((side*.09,.67,0),.056,.060),((side*.09,.625,0),.054,.059)],SKIN,sides=32,density=4)
objs=[r[0] for r in ASSETS[n]["records"]]
bpy.ops.object.select_all(action="DESELECT")
for obj in objs:obj.select_set(True)
body=objs[0];bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
mod=body.modifiers.new("Continuous neck and anatomical skin","REMESH");mod.mode="VOXEL";mod.voxel_size=.0022
bpy.ops.object.modifier_apply(modifier=mod.name)
mod=body.modifiers.new("Soft connected neck and joints","SMOOTH");mod.factor=.47;mod.iterations=4
bpy.ops.object.modifier_apply(modifier=mod.name)
mod=body.modifiers.new("Even game surface","DECIMATE");mod.ratio=.34
bpy.ops.object.modifier_apply(modifier=mod.name)
for face in body.data.polygons:face.use_smooth=True
# Never voxel-weld a resting wrist into the adjacent thigh. Its hidden shoulder end
# is under the sleeve; the visible elbow and forearm remain one unbroken surface.
arm_keys=set();arm_objects=[]
def key_point(p):return tuple(round(float(v),5) for v in p)
for source,slot,color,uv in ASSETS["yunmi_arms"]["records"]:
 obj=source.copy();obj.data=source.data.copy();ASSETS[n]["collection"].objects.link(obj)
 arm_keys.update(key_point(game_point(v.co)) for v in obj.data.vertices);arm_objects.append(obj)
bpy.ops.object.select_all(action="DESELECT");body.select_set(True)
for obj in arm_objects:obj.select_set(True)
bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
ASSETS[n]["records"]=[(body,"toon",SKIN,None)]
def body_weights(p):
 x,y,z=p
 if key_point(p) in arm_keys:return limb_weight(p,3 if x<0 else 5,4 if x<0 else 6,.880,.080)
 if y>1.205:
  t=max(smooth(1.205,1.283,y),smooth(.050,.080,abs(x)),smooth(.045,.085,-z))
  return [(1,1-t),(2,t)]
 if y<.70:return limb_weight(p,7 if x<0 else 9,8 if x<0 else 10,.45,.082)
 if y<.86:
  t=1-smooth(.71,.82,y)
  return [(0,1-t),(7 if x<0 else 9,t)]
 t=smooth(.78,.94,y)
 return [(0,1-t),(1,t)]
skin(n,body_weights)
ASSETS[n]["source"].update({"revision":4,"style":"continuous jaw/neck, unbroken elbows/knees; hidden shoulder ends beneath cotton"})
ASSETS[n]["dimensions"]={"restHeight":1.68,"jawWidth":.40,"visibleNeck":.070}
for key in ("head","neck","arms","legs"):ASSETS["yunmi_"+key].setdefault("source",{})["legacyProxy"]=True
