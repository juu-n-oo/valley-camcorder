"""Clean skin with FBX-fitted proportions; elbow, wrist, ankle and knee transition surfaces."""
n=new("arms")
for side in (-1,1):
 rows=[]
 for yy,rx,rz in catmull(arm_profile,4):
  rows.append([(side*.146+rx*math.cos(math.tau*i/48),yy,rz*math.sin(math.tau*i/48)) for i in range(48)])
 rows_mesh(n,"toon","FBX-fitted continuous arm",rows,SKIN)
skin(n,lambda p:limb_weight(p,3 if p[0]<0 else 5,4 if p[0]<0 else 6,1.015,.065))
n=new("legs")
for side in (-1,1):
 rows=[]
 for yy,rx,rz in catmull([(.736,.055,.061),(.700,.055,.060),(.641,.050,.056),(.565,.043,.047),
  (.520,.039,.043),(.500,.040,.044),(.460,.043,.046),(.410,.045,.048),(.340,.041,.045),(.250,.033,.037),
  (.160,.024,.028),(.105,.022,.026),(.071,.0215,.025)],5):
  rows.append([(side*.070+rx*math.cos(math.tau*i/56),yy,rz*math.sin(math.tau*i/56)) for i in range(56)])
 rows_mesh(n,"toon","Clean continuous leg and shaped ankle",rows,SKIN)
skin(n,lambda p:limb_weight(p,7 if p[0]<0 else 9,8 if p[0]<0 else 10,.514,.070))
n=new("neck");profile(n,"Smooth neck without rings or collar accessories",[(1.225,.049,.039),(1.265,.040,.034),(1.31,.036,.034),(1.36,.039,.036),(1.39,.044,.040)],SKIN)
skin(n,lambda p:[(16,1-smooth(1.32,1.37,p[1])),(2,smooth(1.32,1.37,p[1]))])
FACE_ROWS=[(-.145,.010,.023,.033),(-.139,.057,.051,.052),(-.122,.102,.068,.069),
 (-.096,.129,.082,.084),(-.057,.144,.090,.102),(-.006,.147,.093,.111),
 (.047,.143,.090,.114),(.097,.128,.080,.104),(.137,.091,.059,.074),(.159,.045,.032,.039),(.169,.005,.005,.005)]
FACE_CURVE=catmull(FACE_ROWS,8)
def section(y):
 for a,b in zip(FACE_CURVE,FACE_CURVE[1:]):
  if a[0]<=y<=b[0]:
   t=(y-a[0])/(b[0]-a[0]);return [mix(a[i],b[i],t) for i in (1,2,3)]
 return FACE_ROWS[0][1:] if y<FACE_ROWS[0][0] else FACE_ROWS[-1][1:]
def front(x,y,offset=0):
 width,depth,_=section(y)
 return -depth*max(.0001,1-min(.99999,abs(x)/width)**2.8)**(1/2.8)-offset
FACE_FRONT=front
n=new("head");rows=[]
for j in range(91):
 yy=mix(FACE_ROWS[0][0],FACE_ROWS[-1][0],j/90);width,depth,back=section(yy);row=[]
 for i in range(112):
  a=math.tau*i/112;x=width*math.copysign(abs(math.cos(a))**(2/2.8),math.cos(a))
  row.append((x,yy,front(x,yy) if math.sin(a)<0 else back*abs(math.sin(a))**(2/2.8)))
 rows.append(row)
rows_mesh(n,"toon","Rounded no-nose face and compact soft jaw",rows,SKIN)
for side in (-1,1):ellipsoid(n,"Subtle ear behind the FBX fringe",(side*.139,-.036,.025),(.013,.025,.012),SKIN,rings=12,sides=24)
# The neck, jaw, trunk and legs are welded. Sleeves conceal the separate shoulder ends.
n=new("body")
for key in ("legs","neck","head"):
 for source,slot,color,uv in ASSETS["yunmi_"+key]["records"]:
  o=source.copy();o.data=source.data.copy();ASSETS[n]["collection"].objects.link(o)
  if key=="head":o.data.transform(Matrix.Translation(Vector(blender_point(RIG[2][1]))))
  ASSETS[n]["records"].append((o,"toon",SKIN,None))
profile(n,"Hidden torso from FBX proportions",[(.82,.101,.064),(.90,.111,.070),(1.015,.105,.064),
 (1.13,.113,.068),(1.21,.119,.065),(1.255,.078,.046),(1.285,.041,.035)],SKIN)
for side in (-1,1):
 tube(n,"toon","Continuous concealed upper thigh",[((side*.060,.914,0),.038,.047),
  ((side*.066,.83,0),.050,.055),((side*.070,.72,0),.055,.061)],SKIN,sides=40,density=5)
objs=[v[0] for v in ASSETS[n]["records"]];bpy.ops.object.select_all(action="DESELECT")
for o in objs:o.select_set(True)
body=objs[0];bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
m=body.modifiers.new("Continuous jaw neck and knee skin","REMESH");m.mode="VOXEL";m.voxel_size=.0019;bpy.ops.object.modifier_apply(modifier=m.name)
m=body.modifiers.new("Soft repaired skin","SMOOTH");m.factor=.43;m.iterations=4;bpy.ops.object.modifier_apply(modifier=m.name)
m=body.modifiers.new("Even deformation surface","DECIMATE");m.ratio=.105;bpy.ops.object.modifier_apply(modifier=m.name)
for f in body.data.polygons:f.use_smooth=True
arm_keys=set()
def poskey(p):return tuple(round(float(v),5) for v in p)
bpy.ops.object.select_all(action="DESELECT");body.select_set(True)
for source,slot,col,uv in ASSETS["yunmi_arms"]["records"]:
 o=source.copy();o.data=source.data.copy();ASSETS[n]["collection"].objects.link(o);o.select_set(True)
 arm_keys.update(poskey(game_point(v.co)) for v in o.data.vertices)
bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
ASSETS[n]["records"]=[(body,"toon",SKIN,None)]
def body_weights(p):
 x,y,z=p
 if poskey(p) in arm_keys:return limb_weight(p,3 if x<0 else 5,4 if x<0 else 6,1.015,.065)
 if y>=1.36:return [(2,1)]
 if y>=1.285:
  t=smooth(1.315,1.365,y);return [(16,1-t),(2,t)]
 if y<.750:return limb_weight(p,7 if x<0 else 9,8 if x<0 else 10,.514,.070)
 if y<.925:
  t=1-smooth(.752,.871,y);return [(0,1-t),(7 if x<0 else 9,t)]
 if y<1.14:
  t=smooth(.96,1.14,y);return [(15,1-t),(1,t)]
 return [(1,1)]
skin(n,body_weights)
ASSETS[n]["dimensions"]={"height":1.68,"headWidth":.294,"headHeight":.314,"visibleNeck":.080,"nose":False}
ASSETS[n]["source"].update({"sha256":META["sha256"],"method":"FBX-fitted anatomical retopology; original arm cross-sections; rounded no-nose face"})
for key in ("head","neck","arms","legs"):ASSETS["yunmi_"+key].setdefault("source",{})["legacyProxy"]=True
