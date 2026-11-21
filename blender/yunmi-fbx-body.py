"""Clean skin with FBX-fitted proportions; elbow, wrist, ankle and knee transition surfaces."""
n=new("arms")
clean_arm_profile=[(1.282,.002,.002),(1.278,.014,.014),(1.265,.025,.025),(1.245,.031,.030),(1.210,.031,.030)]+[r for r in arm_profile if r[0]<1.210]
for side in (-1,1):
 rows=[]
 for yy,rx,rz in catmull(clean_arm_profile,4):
  rx=min(rx,.020+.005*smooth(.84,1.16,yy));rz=min(rz,.020+.009*smooth(.84,1.16,yy))
  rows.append([(side*(.146+.007*smooth(1.015,1.21,yy))+rx*math.cos(math.tau*i/48),yy,-.006*(1-smooth(.82,1.245,yy))+rz*math.sin(math.tau*i/48)) for i in range(48)])
 rows_mesh(n,"toon","FBX-fitted continuous arm",rows,SKIN)
skin(n,lambda p:limb_weight(p,3 if p[0]<0 else 5,4 if p[0]<0 else 6,1.015,.030))
n=new("legs")
for side in (-1,1):
 rows=[]
 for yy,rx,rz in catmull([(.736,.055,.061),(.700,.055,.060),(.641,.050,.056),(.565,.043,.047),
  (.520,.039,.043),(.500,.040,.044),(.460,.043,.046),(.410,.045,.048),(.340,.041,.045),(.250,.033,.037),
  (.160,.024,.028),(.105,.022,.026),(.071,.0215,.025)],5):
  rows.append([(side*.070+rx*math.cos(math.tau*i/56),yy,rz*math.sin(math.tau*i/56)) for i in range(56)])
 rows_mesh(n,"toon","Clean continuous leg and shaped ankle",rows,SKIN)
skin(n,lambda p:limb_weight(p,7 if p[0]<0 else 9,8 if p[0]<0 else 10,.514,.070))
n=new("neck");neck=profile(n,"Smooth neck without rings or collar accessories",[(1.225,.049,.039),(1.265,.040,.034),(1.31,.036,.034),(1.36,.039,.036),(1.39,.044,.040)],SKIN)
# The upper neck sits behind the tiny no-nose chin, without moving the choker.
for v in neck.data.vertices:
 xx,yy,zz=game_point(v.co);v.co=blender_point((xx,yy,zz+.018*smooth(1.336,1.385,yy)))
skin(n,lambda p:[(16,1-smooth(1.32,1.37,p[1])),(2,smooth(1.32,1.37,p[1]))])
FACE_ROWS=[(-.145,.007,.025,.030),(-.138,.030,.043,.043),(-.121,.062,.069,.057),
 (-.096,.087,.092,.071),(-.058,.108,.116,.087),(-.012,.119,.132,.100),
 (.038,.118,.132,.107),(.084,.108,.120,.100),(.125,.085,.088,.080),
 (.153,.043,.046,.043),(.169,.003,.004,.004)]
FACE_CURVE=catmull(FACE_ROWS,8)
def section(y):
 for a,b in zip(FACE_CURVE,FACE_CURVE[1:]):
  if a[0]<=y<=b[0]:
   t=(y-a[0])/(b[0]-a[0]);return [mix(a[i],b[i],t) for i in (1,2,3)]
 return FACE_ROWS[0][1:] if y<FACE_ROWS[0][0] else FACE_ROWS[-1][1:]
def front(x,y,offset=0):
 width,depth,_=section(y)
 return -depth*max(.0001,1-min(.99999,abs(x)/width)**2.15)**(1/2.15)-offset
FACE_FRONT=front
n=new("head");rows=[]
for j in range(91):
 yy=mix(FACE_ROWS[0][0],FACE_ROWS[-1][0],j/90);width,depth,back=section(yy);row=[]
 for i in range(112):
  a=math.tau*i/112;x=width*math.copysign(abs(math.cos(a))**(2/2.15),math.cos(a))
  row.append((x,yy,front(x,yy) if math.sin(a)<0 else back*abs(math.sin(a))**(2/2.15)))
 rows.append(row)
rows_mesh(n,"toon","Rounded no-nose face and compact soft jaw",rows,SKIN)
for side in (-1,1):ellipsoid(n,"Subtle ear behind the FBX fringe",(side*.119,-.036,.025),(.013,.025,.012),SKIN,rings=12,sides=24)
# The neck, jaw, trunk and legs are welded; rounded deltoids bridge the bare shoulders.
n=new("body");body_arm_sources=[]
for key in ("legs","neck","head","arms"):
 for source,slot,color,uv in ASSETS["yunmi_"+key]["records"]:
  o=source.copy();o.data=source.data.copy();ASSETS[n]["collection"].objects.link(o)
  if key=="head":o.data.transform(Matrix.Translation(Vector(blender_point(RIG[2][1]))))
  ASSETS[n]["records"].append((o,"toon",SKIN,None))
  if key=="arms":body_arm_sources.append(o)
trunk=[]
for yy,rx,fd,bd in catmull([(.82,.101,.077,.077),(.90,.109,.104,.070),(1.015,.098,.115,.064),
 (1.13,.108,.130,.058),(1.21,.119,.120,.050),(1.255,.100,.082,.043),(1.285,.041,.040,.035)],5):
 trunk.append([(rx*math.cos(math.tau*i/64),yy,(fd if math.sin(math.tau*i/64)<0 else bd)*math.sin(math.tau*i/64)) for i in range(64)])
rows_mesh(n,"toon","Source-shaped modest chest and waist",trunk,SKIN)
for side in (-1,1):
 ellipsoid(n,"Interior clavicle-to-shoulder skin bridge",(side*.089,1.252,0),(.055,.025,.037),SKIN,rings=24,sides=48)
for side in (-1,1):
 tube(n,"toon","Continuous concealed upper thigh",[((side*.060,.914,0),.038,.047),
  ((side*.066,.83,0),.050,.055),((side*.070,.72,0),.055,.061)],SKIN,sides=40,density=5)
# Preserve anatomical surface membership through the remesh. Distances are to
# source triangles, so the inner forearm follows the same bones as its outer side.
from mathutils.bvhtree import BVHTree
def skin_region_surface(objects):
 points=[];polygons=[]
 for source in objects:
  start=len(points);points.extend(game_point(v.co) for v in source.data.vertices)
  polygons.extend(tuple(start+i for i in face.vertices) for face in source.data.polygons)
 return BVHTree.FromPolygons(points,polygons,all_triangles=False)
arm_region_surface=skin_region_surface(body_arm_sources)
torso_region_surface=skin_region_surface([o for o,*_ in ASSETS[n]["records"] if o not in body_arm_sources])
def arm_surface_member(p):
 return arm_region_surface.find_nearest(Vector(p))[3]<torso_region_surface.find_nearest(Vector(p))[3]

objs=[v[0] for v in ASSETS[n]["records"]];bpy.ops.object.select_all(action="DESELECT")
for o in objs:o.select_set(True)
body=objs[0];bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
m=body.modifiers.new("Continuous jaw neck and knee skin","REMESH");m.mode="VOXEL";m.voxel_size=.0019;bpy.ops.object.modifier_apply(modifier=m.name)
m=body.modifiers.new("Soft repaired skin","SMOOTH");m.factor=.43;m.iterations=4;bpy.ops.object.modifier_apply(modifier=m.name)
m=body.modifiers.new("Even deformation surface","DECIMATE");m.ratio=.08;bpy.ops.object.modifier_apply(modifier=m.name)
for f in body.data.polygons:f.use_smooth=True
# Recreate exact wrist socket circles after the anatomical union. The upper-arm
# surface stays welded while both hand attachments retain their original datum.
bm=bmesh.new();bm.from_mesh(body.data)
for side in (-1,1):
 selected={v for v in bm.verts if side*game_point(v.co)[0]>.112 and .800<game_point(v.co)[1]<.865 and arm_surface_member(game_point(v.co))}
 geom=list(selected)+[e for e in bm.edges if all(v in selected for v in e.verts)]+[f for f in bm.faces if all(v in selected for v in f.verts)]
 bmesh.ops.bisect_plane(bm,geom=geom,plane_co=Vector(blender_point((0,.823,0))),
  plane_no=Vector(blender_point((0,1,0))),clear_inner=True,clear_outer=False)
 ends=[e for e in bm.edges if e.is_boundary and all(side*game_point(v.co)[0]>.112 and abs(game_point(v.co)[1]-.823)<.00001 and arm_surface_member(game_point(v.co)) for v in e.verts)]
 projected={}
 for e in ends:
  for v in e.verts:
   if v in projected:continue
   xx,yy,zz=game_point(v.co);a=math.atan2(zz+.006,xx-side*.146)
   projected[v]=bm.verts.new(blender_point((side*.146+.020*math.cos(a),.820,-.006+.020*math.sin(a))))
 for e in ends:
  a,b=e.verts
  bm.faces.new((a,b,projected[b],projected[a]))
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(body.data);bm.free()
arm_keys=set()
def poskey(p):return tuple(round(float(v),5) for v in p)

ASSETS[n]["records"]=[(body,"toon",SKIN,None)]
def body_weights(p):
 x,y,z=p
 if .800<y<1.285:
  arm_distance=arm_region_surface.find_nearest(Vector(p))[3]
  torso_distance=torso_region_surface.find_nearest(Vector(p))[3]
  if y<1.160:
   if arm_distance<torso_distance:return limb_weight(p,3 if x<0 else 5,4 if x<0 else 6,1.015,.030)
  else:
   # A 24 mm shoulder transition spreads the bend across the connected deltoid.
   arm_blend=smooth(-.012,.012,torso_distance-arm_distance)
   if arm_blend>.00001:
    return [(1,1-arm_blend)]+[(j,w*arm_blend) for j,w in limb_weight(p,3 if x<0 else 5,4 if x<0 else 6,1.015,.030)]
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
ASSETS[n]["dimensions"]={"height":1.68,"headWidth":.238,"headHeight":.314,"visibleNeck":.080,"nose":False}
ASSETS[n]["source"].update({"sha256":META["sha256"],"method":"FBX-fitted anatomical retopology; continuous rounded shoulders and exact wrist circles; rounded no-nose face"})
for key in ("head","neck","arms","legs"):ASSETS["yunmi_"+key].setdefault("source",{})["legacyProxy"]=True
