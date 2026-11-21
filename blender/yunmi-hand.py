"""Reference-faired continuous hand with an opposed thumb and sixteen deform joints.

Local contact coordinates and joint names remain compatible with weapon grips.
X runs from wrist toward fingertips; Y is palm thickness; Z spans the knuckles.
"""
n=new("hand");digits=[];labels=["Index","Middle","Ring","Little","Thumb"]
# The wrist is narrow and the palm is a shallow metacarpal fan, not a sphere.
palm_sections=[
 (-.145,-.011,.030,.0185,.0130),(-.126,-.011,.030,.0190,.0133),
 (-.111,-.011,.030,.0225,.0140),(-.092,-.011,.030,.0315,.0152),
 (-.070,-.010,.031,.0375,.0153),(-.049,-.009,.032,.0378,.0142),
 (-.033,-.008,.033,.0350,.0122),(-.024,-.008,.033,.0310,.0100)]
palm_rows=[]
for x,y,z,w,d in catmull(palm_sections,4):
 row=[]
 for j in range(36):
  a=math.tau*j/36
  # A broad, softly flattened dorsal plane and a fuller palmar side.
  sine=math.sin(a)
  yy=y+d*math.copysign(abs(sine)**.83,sine)*(1.04 if sine<0 else .93)
  zz=z+w*math.cos(a)
  edge=[(-.003,-.031),(.003,-.029),(.023,-.022),(.043,-.027),(.061,-.039),(.070,-.048)]
  front=edge[0][1] if zz<edge[0][0] else edge[-1][1]
  for aa,bb in zip(edge,edge[1:]):
   if aa[0]<=zz<=bb[0]:front=mix(aa[1],bb[1],smooth(aa[0],bb[0],zz));break
  row.append((x+smooth(-.060,-.024,x)*(front+.024),yy,zz))
 palm_rows.append(row)
palm=rows_mesh(n,"toon","Sculpted shallow palm and tapered wrist",palm_rows,SKIN)
chains=[]
# Staggered MCPs, distinct lengths and a restrained radial fan keep finger gaps legible.
finger_specs=[
 ((-.032,-.008,.003),.066,-.065,.0086),
 ((-.027,-.008,.023),.077,-.008,.0089),
 ((-.032,-.008,.043),.070,.037,.0081),
 ((-.044,-.008,.061),.055,.108,.0071)]
for i,(root,length,fan,radius) in enumerate(finger_specs):
 root=Vector(root);direction=Vector((1,0,fan)).normalized()
 js=[tuple(root+direction*length*t) for t in (0,.46,.76,1)]
 chains.append(js)
 controls=[]
 for t,scale in ((0,1.00),(.13,.98),(.39,.86),(.45,.90),(.58,.80),(.75,.75),(.87,.66),(.95,.49),(1,.12)):
  p=root+direction*length*t
  # Two millimetres of natural palmar sweep, without pre-bending the rig axes.
  p.y-=.0018*math.sin(math.pi*t)*t
  controls.append((tuple(p),radius*scale,radius*scale*.91))
 tube(n,"toon","Tapered articulated "+labels[i]+" finger",controls,SKIN,sides=18,density=3)
# The CMC sits inside the thenar pad and the thumb leaves the palm obliquely.
chains.append([(-.095,-.008,.010),(-.074,-.010,-.010),(-.058,-.011,-.029),(-.044,-.011,-.043)])
thumb_points=chains[4]
tube(n,"toon","Soft thenar pad and opposed thumb",[
 ((-.110,-.011,.030),.0110,.0090),
 ((-.099,-.011,.018),.0145,.0110),
 (thumb_points[0],.0155,.0112),
 ((-.084,-.010,.001),.0145,.0116),
 (thumb_points[1],.0110,.0100),
 ((-.065,-.011,-.020),.0095,.0086),
 (thumb_points[2],.0087,.0080),
 ((-.050,-.011,-.037),.0070,.0064),
 (thumb_points[3],.0015,.0014)],SKIN,sides=20,density=3)
# One connected, smoothly shaded surface. The fine voxel pass joins the roots;
# keeping the web spacing open is more important than aggressive decimation.
objs=[r[0] for r in ASSETS[n]["records"]]
bpy.ops.object.select_all(action="DESELECT")
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=palm;bpy.ops.object.join()
remesh=palm.modifiers.new("Continuous palm, webbing and digits","REMESH")
remesh.mode="VOXEL";remesh.voxel_size=.0010
bpy.ops.object.modifier_apply(modifier=remesh.name)
hand_smooth=palm.modifiers.new("Fair palmar and knuckle transitions","SMOOTH")
hand_smooth.factor=.55;hand_smooth.iterations=7
bpy.ops.object.modifier_apply(modifier=hand_smooth.name)
dec=palm.modifiers.new("Rounded hand surface density","DECIMATE");dec.ratio=.55
bpy.ops.object.modifier_apply(modifier=dec.name)
fair=palm.modifiers.new("Fair simplified web contours","SMOOTH");fair.factor=.25;fair.iterations=2
bpy.ops.object.modifier_apply(modifier=fair.name)
for poly in palm.data.polygons:poly.use_smooth=True
ASSETS[n]["records"]=[(palm,"toon",SKIN,None)]
for i,js in enumerate(chains):
 digits.append({"name":labels[i],"root":js[0],"joints":js,"tip":js[-1],
  "length":sum((Vector(a)-Vector(b)).length for a,b in zip(js,js[1:]))})
def weights(p):
 p=Vector(p);best=(1e6,0,0)
 for i,js in enumerate(chains):
  for j in range(3):
   a=Vector(js[j]);b=Vector(js[j+1]);axis=b-a
   t=max(0,min(1,(p-a).dot(axis)/axis.length_squared))
   distance=(p-(a+axis*t)).length
   if distance<best[0]:best=(distance,i,j+t)
 distance,i,u=best;root=Vector(chains[i][0])
 along=(p-root).dot((Vector(chains[i][1])-root).normalized())
 confidence=(1-smooth(.014,.025,distance))*smooth(-.010,.013,along)
 if confidence<.0001:return [(0,1)]
 base=1+i*3
 # Bending transitions straddle the anatomical hinge instead of sliding halfway
 # along the preceding phalanx. Two influences suffice away from the palm web.
 if u<1.45:
  blend=smooth(.73,1.20,u);parts=[(base,1-blend),(base+1,blend)]
 else:
  blend=smooth(1.73,2.20,u);parts=[(base+1,1-blend),(base+2,blend)]
 result=[(0,1-confidence)]+[(idx,w*confidence) for idx,w in parts]
 return [(idx,w) for idx,w in result if w>.0001]
ASSETS[n]["skin"]={"count":16,"weights":weights}
ASSETS[n]["anchors"]={"palm":[-.060,-.010,.032],"wrist":[-.122,-.011,.032],"digits":digits}
ASSETS[n]["dimensions"]={"wristToMiddleTip":.172,"palmWidth":.076,
 "palmThickness":.031,"fingerPadDiameter":.0178,"fingerTipGap":.004}
ASSETS[n]["source"]={"file":"blender/yunmi-player.blend","revision":6,
 "style":"reference-faired shallow metacarpal palm, tapered radial fingers and opposed thumb",
 "runtimeJoints":["Wrist"]+[d+"."+j for d in labels for j in (["CMC","MCP","IP"] if d=="Thumb" else ["MCP","PIP","DIP"])]}
arm=bpy.data.armatures.new("Yunmi 16-joint hand")
rig=bpy.data.objects.new("Yunmi hand rig",arm);bpy.context.scene.collection.objects.link(rig)
bpy.ops.object.select_all(action="DESELECT");rig.select_set(True)
bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode="EDIT")
bone=arm.edit_bones.new("Wrist")
bone.head=blender_point((-.122,-.011,.032));bone.tail=blender_point((-.042,-.011,.032))
boneNames=["Wrist"]
for i,js in enumerate(chains):
 parent=bone
 for j in range(3):
  label=labels[i]+"."+((["CMC","MCP","IP"] if i==4 else ["MCP","PIP","DIP"])[j])
  b=arm.edit_bones.new(label);b.head=blender_point(js[j]);b.tail=blender_point(js[j+1])
  b.parent=parent;parent=b;boneNames.append(label)
bpy.ops.object.mode_set(mode="OBJECT")
for label in boneNames:palm.vertex_groups.new(name=label)
for v in palm.data.vertices:
 for joint,weight in weights(game_point(v.co)):
  palm.vertex_groups[boneNames[joint]].add([v.index],weight,"REPLACE")
mod=palm.modifiers.new("Articulated palm and fingers","ARMATURE");mod.object=rig
palm.parent=rig
bpy.ops.object.select_all(action="DESELECT");rig.select_set(True);palm.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(ROOT/"blender/yunmi-hand-right.fbx"),use_selection=True,
 object_types={"ARMATURE","MESH"},add_leaf_bones=False,use_mesh_modifiers=False,bake_anim=False,path_mode="STRIP")
