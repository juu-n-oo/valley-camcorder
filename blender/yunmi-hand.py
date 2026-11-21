"""Yunmi continuous sixteen-joint hand; executed by yunmi-player.py."""
n=new("hand");digits=[];labels=["Index","Middle","Ring","Little","Thumb"]
palm=tube(n,"toon","Compact cartoon palm and wrist",[
 ((-.145,-.011,.032),.021,.020),((-.122,-.011,.032),.022,.021),((-.102,-.012,.032),.027,.023),
 ((-.075,-.010,.032),.040,.024),((-.045,-.010,.033),.041,.021),((-.024,-.010,.032),.035,.017)],
 SKIN,sides=24,density=3)
chains=[]
for i,(root,length) in enumerate([((-.032,-.010,.004),.067),((-.028,-.010,.023),.076),((-.033,-.010,.043),.068),((-.045,-.010,.062),.054)]):
 root=Vector(root);direction=Vector((1,0,(i-1.3)*.045)).normalized()
 js=[tuple(root+direction*length*t) for t in [0,.46,.76,1]]
 chains.append(js)
 tube(n,"toon","Rounded "+labels[i]+" finger",[(js[0],.0093,.0093),(js[1],.0087,.0086),(js[2],.0076,.0075),(js[3],.0048,.0048)],SKIN,sides=14,density=3)
chains.append([(-.094,-.006,.008),(-.072,-.008,-.010),(-.057,-.009,-.030),(-.043,-.010,-.044)])
tube(n,"toon","Thenar and short opposed thumb",[(chains[4][0],.017,.013),(chains[4][1],.012,.011),(chains[4][2],.010,.009),(chains[4][3],.004,.004)],SKIN,sides=16,density=3)
# Weld the overlaps before deriving weights, avoiding floating sausage fingers.
objs=[r[0] for r in ASSETS[n]["records"]]
bpy.ops.object.select_all(action="DESELECT")
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=palm;bpy.ops.object.join()
remesh=palm.modifiers.new("Weld palm and fingers","REMESH");remesh.mode="VOXEL";remesh.voxel_size=.0015
bpy.ops.object.modifier_apply(modifier=remesh.name)
hand_smooth=palm.modifiers.new("Soft drawing hand contours","SMOOTH");hand_smooth.factor=.50;hand_smooth.iterations=5;bpy.ops.object.modifier_apply(modifier=hand_smooth.name)
dec=palm.modifiers.new("Even rounded hand topology","DECIMATE");dec.ratio=.36
bpy.ops.object.modifier_apply(modifier=dec.name)
for poly in palm.data.polygons:poly.use_smooth=True
ASSETS[n]["records"]=[(palm,"toon",SKIN,None)]
for i,js in enumerate(chains):digits.append({"name":labels[i],"root":js[0],"joints":js,"tip":js[-1],"length":sum((Vector(a)-Vector(b)).length for a,b in zip(js,js[1:]))})
def weights(p):
 p=Vector(p);best=(1e6,0,0)
 for i,js in enumerate(chains):
  for j in range(3):
   a=Vector(js[j]);b=Vector(js[j+1]);axis=b-a;t=max(0,min(1,(p-a).dot(axis)/axis.length_squared));dist=(p-(a+axis*t)).length
   if dist<best[0]:best=(dist,i,j+t)
 dist,i,u=best;root=Vector(chains[i][0]);along=(p-root).dot((Vector(chains[i][1])-root).normalized())
 if along<-.006 or dist>.020:return [(0,1)]
 base=1+i*3;j=min(2,int(u));blend=max(0,min(1,(u-j-.50)/.50))
 result=[(base+j,1-blend),(base+min(2,j+1),blend)]
 if along<.008:
  t=max(0,min(1,(along+.006)/.014));result=[(0,1-t),(base,t)]
 return [(idx,w) for idx,w in result if w>.0001]
ASSETS[n]["skin"]={"count":16,"weights":weights}
ASSETS[n]["anchors"]={"palm":[-.060,-.012,.032],"wrist":[-.122,-.011,.032],"digits":digits}
ASSETS[n]["dimensions"]={"wristToMiddleTip":.17,"palmWidth":.082,"fingerPadDiameter":.0186}
ASSETS[n]["source"]={"file":"blender/yunmi-player.blend","style":"compact rounded hands from Yunmi's hoodie drawings","runtimeJoints":["Wrist"]+[d+"."+j for d in labels for j in (["CMC","MCP","IP"] if d=="Thumb" else ["MCP","PIP","DIP"])]}
arm=bpy.data.armatures.new("Yunmi 16-joint hand");rig=bpy.data.objects.new("Yunmi hand rig",arm);bpy.context.scene.collection.objects.link(rig)
bpy.ops.object.select_all(action="DESELECT");rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode="EDIT")
bone=arm.edit_bones.new("Wrist");bone.head=blender_point((-.122,-.011,.032));bone.tail=blender_point((-.042,-.011,.032))
boneNames=["Wrist"]
for i,js in enumerate(chains):
 parent=bone
 for j in range(3):
  label=labels[i]+"."+((["CMC","MCP","IP"] if i==4 else ["MCP","PIP","DIP"])[j]);b=arm.edit_bones.new(label)
  b.head=blender_point(js[j]);b.tail=blender_point(js[j+1]);b.parent=parent;parent=b;boneNames.append(label)
bpy.ops.object.mode_set(mode="OBJECT")
for label in boneNames:palm.vertex_groups.new(name=label)
for v in palm.data.vertices:
 for joint,weight in weights(game_point(v.co)):palm.vertex_groups[boneNames[joint]].add([v.index],weight,"REPLACE")
mod=palm.modifiers.new("Articulated cartoon fingers","ARMATURE");mod.object=rig
palm.parent=rig
bpy.ops.object.select_all(action="DESELECT");rig.select_set(True);palm.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(ROOT/"blender/yunmi-hand-right.fbx"),use_selection=True,object_types={"ARMATURE","MESH"},add_leaf_bones=False,use_mesh_modifiers=False,bake_anim=False,path_mode="STRIP")
