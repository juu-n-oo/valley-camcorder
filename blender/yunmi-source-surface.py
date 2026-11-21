"""Reference-derived scalp/ponytail surfaces and arm cross-sections from the supplied FBX."""
import numpy as np
with bpy.data.libraries.load(str(ROOT/"blender/yunmi-reference.blend"),link=False) as (src,dst):
 dst.objects=[name for name in src.objects if name=="Supplied Yunmi FBX - reduced reference"]
reference=dst.objects[0]
reference_collection=bpy.data.collections.new("Supplied FBX - unmodified normalized reference");bpy.context.scene.collection.children.link(reference_collection)
reference_collection.objects.link(reference);reference_collection.hide_render=True;reference_collection.hide_viewport=True
data=reference.data
raw=np.empty(len(data.vertices)*3,dtype=np.float32);data.vertices.foreach_get("co",raw);raw=raw.reshape(-1,3)
ref_points=np.stack((raw[:,0],raw[:,2],-raw[:,1]),axis=1)
loop_ids=np.empty(len(data.loops),dtype=np.int32);data.loops.foreach_get("vertex_index",loop_ids)
tri_ids=loop_ids.reshape(-1,3);centers=ref_points[tri_ids].mean(axis=1)
uv=np.empty(len(data.loops)*2,dtype=np.float32);data.uv_layers.active.data.foreach_get("uv",uv);uv=uv.reshape(-1,3,2).mean(axis=1)
image=next(i for i in bpy.data.images if i.name.startswith("female_character_3d_model_basecolor"))
pixels=np.empty(image.size[0]*image.size[1]*4,dtype=np.float32);image.pixels.foreach_get(pixels);pixels=pixels.reshape(image.size[1],image.size[0],4)
ix=np.clip((uv[:,0]*image.size[0]).astype(int),0,image.size[0]-1);iy=np.clip((uv[:,1]*image.size[1]).astype(int),0,image.size[1]-1)
colors=pixels[iy,ix,:3];lum=colors@np.array([.2126,.7152,.0722])
x,y,z=centers.T
head_region=(y>1.54)|((np.abs(x)>.108)&(y>1.17))|((z>.065)&(y> .79))
front_features=(z<.018)&(np.abs(x)<.128)&(y<1.54)&(y>1.34)
brown=(colors[:,0]>colors[:,1]*1.035)&(colors[:,1]>colors[:,2]*1.10)
hair_mask=head_region&(lum<.24)&brown&(~front_features)
tail_mask=head_region&(lum<.38)&((y<1.32)|((y<1.45)&(z>.145)))&(z>.045)
skin_mask=(colors[:,0]>colors[:,1]*1.07)&(colors[:,1]>colors[:,2]*1.08)&(colors[:,0]>.25)
arm_mask=skin_mask&(np.abs(x)>.100)&(y>.84)&(y<1.275)
arm_points=ref_points[np.unique(tri_ids[arm_mask])]
# Sample actual FBX arm radii, then build clean rings around the fitted bone line.
arm_profile=[]
for yy in [1.245,1.210,1.155,1.080,1.030,1.015,.990,.945,.895,.855]:
 band=arm_points[np.abs(arm_points[:,1]-yy)<.012]
 if len(band)<8:
  arm_profile.append((yy,.027,.026));continue
 band=band[band[:,0]>0]
 if len(band)<5:band=arm_points[np.abs(arm_points[:,1]-yy)<.02]
 xx=np.abs(band[:,0]);zz=band[:,2]
 arm_profile.append((yy,float(np.clip((np.quantile(xx,.97)-np.quantile(xx,.03))*.5,.020,.039)),
  float(np.clip((np.quantile(zz,.97)-np.quantile(zz,.03))*.5,.020,.035))))
arm_profile=[r for r in arm_profile if r[0]>.850]+[(.850,.022,.022),(.832,.0205,.0205),(.820,.020,.020)]
def reference_part(key,mask,local=False):
 n=new(key);selected=tri_ids[mask];unique,inverse=np.unique(selected,return_inverse=True)
 points=ref_points[unique].copy()
 if local:points-=np.array(RIG[2][1])
 o=mesh(n,"toon","Supplied FBX "+key+" - repaired surface",points.tolist(),inverse.reshape(-1,3).tolist(),HAIR)
 if key=="ponytail":
  bm=bmesh.new();bm.from_mesh(o.data)
  filled=bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
  bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
  bpy.context.view_layer.objects.active=o
  mod=o.modifiers.new("Closed repaired reference surface","REMESH");mod.mode="VOXEL";mod.voxel_size=.0022;bpy.ops.object.modifier_apply(modifier=mod.name)
  mod=o.modifiers.new("Soft repaired ponytail contour","SMOOTH");mod.factor=.55;mod.iterations=6;bpy.ops.object.modifier_apply(modifier=mod.name)
  mod=o.modifiers.new("Reference surface budget","DECIMATE");mod.ratio=.10;bpy.ops.object.modifier_apply(modifier=mod.name)
 # Smooth the fine conversion ridges, retaining the original silhouette and curled tips.
 mod=o.modifiers.new("Gentle reference surface cleanup","SMOOTH");mod.factor=.30;mod.iterations=3
 bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
 for f in o.data.polygons:f.use_smooth=True
 ASSETS[n]["source"]={"revision":5,"input":META["input"],"sha256":META["sha256"],
  "retainedFbxSurface":True,"referenceTriangles":int(mask.sum()),"style":"original scalp and long low ponytail silhouette"}
 return n
reference_part("hair",hair_mask&~tail_mask&(z>.035)&(y>1.34),True)
reference_part("ponytail",tail_mask)
def tail_weights(p):
 levels=[RIG[i][1][1] for i in range(11,15)]
 for i in range(3):
  if p[1]>=levels[i+1]:
   t=smooth(levels[i+1],levels[i],p[1]);return [(11+i,t),(12+i,1-t)]
 return [(14,1)]
pipe("yunmi_ponytail","Soft brown low ponytail tie",[(.033*math.cos(math.tau*i/64),1.378,.135+.032*math.sin(math.tau*i/64)) for i in range(65)],.003,rgb(0x302a24))
skin("yunmi_ponytail",tail_weights)
ASSETS["yunmi_ponytail"]["source"].update({"retainedFbxSurface":True,"sha256":META["sha256"]})
META["surfaceAudit"]={"retainedHairTriangles":int((hair_mask&~tail_mask&(z>.035)&(y>1.34)).sum()),"retainedTailTriangles":int(tail_mask.sum()),
 "referenceArmSamples":int(len(arm_points)),"sampledArmProfile":[list(r) for r in arm_profile]}
