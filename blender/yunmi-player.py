"""Yunmi revision 6: supplied FBX silhouette, no-nose facial morphs and fitted animation rig."""
import bpy,bmesh,json,math,os,time
from mathutils import Vector,Matrix
from mathutils.geometry import tessellate_polygon
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def save_text(path,text):
 staged=path.with_name(path.name+".building");staged.write_text(text,encoding="utf8")
 for attempt in range(4):
  try:os.replace(staged,path);return
  except OSError:
   if attempt==3:raise
   time.sleep(.5)
META=json.loads((ROOT/"blender/yunmi-landmarks.json").read_text(encoding="utf8"))
lib={"__name__":"asset_library","__file__":str(ROOT/"blender/build-assets.py")}
exec(compile((ROOT/"blender/build-assets.py").read_text(encoding="utf8"),lib["__file__"],"exec"),lib)
for k in ("ASSETS","asset","mesh","tube","rows_mesh","lathe","box","rgb","game_point","blender_point","catmull"):globals()[k]=lib[k]
bpy.ops.wm.read_factory_settings(use_empty=True)
OUT=ROOT/"tmp/yunmi-art-review/revision6-model";OUT.mkdir(parents=True,exist_ok=True)
INK=rgb(0x493a2d);SKIN=rgb(0xf4cc9f);HAIR=rgb(0x42352a);HILITE=rgb(0x847059)
CLOTH=rgb(0x293d30);PANTS=rgb(0x25272b);GREEN=rgb(0x30332f);SOLE=rgb(0x222625);WHITE=rgb(0xfffdf5)
def new(k):return asset("yunmi_"+k,"Seo Yunmi - supplied FBX reconstruction, revision 6")
def mix(a,b,t):return a+(b-a)*t
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def pipe(n,label,points,r,color,slot="toon",density=3):return tube(n,slot,label,[(p,r,r) for p in points],color,sides=10,density=density)
def profile(n,label,rows,color,sides=48):return lathe(n,"toon",label,catmull(rows,4),color,sides=sides)
def ellipsoid(n,label,center,scale,color,rings=24,sides=48):
 rows=[]
 for j in range(rings+1):
  a=-math.pi/2+math.pi*j/rings
  rows.append([(center[0]+scale[0]*math.cos(a)*math.cos(math.tau*i/sides),center[1]+scale[1]*math.sin(a),center[2]+scale[2]*math.cos(a)*math.sin(math.tau*i/sides)) for i in range(sides)])
 return rows_mesh(n,"toon",label,rows,color)
RIG=[("Hips",(0,.906,0)),("Chest",(0,1.185,0)),("Head",(0,1.50,-.007)),
 ("LeftUpper",(-.146,1.265,0)),("LeftForearm",(-.146,1.015,0)),("RightUpper",(.146,1.265,0)),("RightForearm",(.146,1.015,0)),
 ("LeftThigh",(-.070,.906,0)),("LeftShin",(-.070,.514,0)),("RightThigh",(.070,.906,0)),("RightShin",(.070,.514,0)),
 ("Ponytail0",(0,1.38,.12)),("Ponytail1",(0,1.20,.15)),("Ponytail2",(0,1.02,.17)),("Ponytail3",(0,.85,.15)),
 ("Spine",(0,1.055,0)),("Neck",(0,1.305,0)),("LeftClavicle",(-.07,1.248,0)),("RightClavicle",(.07,1.248,0)),
 ("LeftFoot",(-.07,.114,0)),("RightFoot",(.07,.114,0)),("LeftToe",(-.07,.040,-.12)),("RightToe",(.07,.040,-.12)),
 ("LeftForearmTwist",(-.146,.9175,0)),("RightForearmTwist",(.146,.9175,0)),
 ("LeftShinTwist",(-.07,.314,0)),("RightShinTwist",(.07,.314,0))]
RIG_PARENTS=[None,15,16,17,3,18,5,0,7,0,9,2,11,12,13,0,1,1,1,8,10,19,20,4,6,8,10]
def skin(n,fn):
 ASSETS[n]["skin"]={"count":len(RIG),"weights":fn}
 ASSETS[n].setdefault("source",{}).update({"file":"blender/yunmi-player.blend","revision":6,"continuous":True,"referenceSha256":META["sha256"]})
def limb_weight(p,upper,lower,joint,span):
 t=smooth(joint-span,joint+span,p[1]);return [(upper,t),(lower,1-t)]
def module(name):exec(compile((ROOT/("blender/"+name+".py")).read_text(encoding="utf8"),name+".py","exec"),globals())
module("yunmi-source-surface")
module("yunmi-fbx-body")
module("yunmi-fbx-fringe")
module("yunmi-shirt")
old_shirt_weights=ASSETS["yunmi_shirt"]["skin"]["weights"]
old_levels=[.831,.838,1.036,1.134,1.151,1.169,1.19];new_levels=[.891,.900,1.137,1.250,1.266,1.281,1.302]
def remap_y(y,old,new):
 for a,b,c,d in zip(old,old[1:],new,new[1:]):
  if a<=y<=b:return mix(c,d,(y-a)/(b-a))
 return new[0]+y-old[0] if y<old[0] else new[-1]+y-old[-1]
for o,slot,col,uv in ASSETS["yunmi_shirt"]["records"]:
 for v in o.data.vertices:
  x,y,z=game_point(v.co);v.co=blender_point((x*.83,remap_y(y,old_levels,new_levels),z*.8125))
ASSETS["yunmi_shirt"]["skin"]["weights"]=lambda p:old_shirt_weights((p[0]/.83,remap_y(p[1],new_levels,old_levels),p[2]/.8125))
module("yunmi-summer")
old_shorts_weights=ASSETS["yunmi_shorts"]["skin"]["weights"]
def short_y(y):return .625+(y-.592)*(.287/.266)
for o,slot,col,uv in ASSETS["yunmi_shorts"]["records"]:
 for v in o.data.vertices:
  x,y,z=game_point(v.co);v.co=blender_point((x*.90,short_y(y),z*.86))
ASSETS["yunmi_shorts"]["skin"]["weights"]=lambda p:old_shorts_weights((p[0]/.90,.592+(p[1]-.625)*(.266/.287),p[2]/.86))
module("yunmi-reference-outfit")
module("yunmi-sneakers")
front=FACE_FRONT
module("yunmi-facial-rig")
module("yunmi-hand");module("yunmi-relaxed-hand")
# Continuous first-person arms keep the same finger and weapon contact coordinate system.
for key,radii in [("sleeve",[.041,.040,.034,.026,.021]),("sleeve_upper",[.044,.043,.039,.033,.031]),("sleeve_forearm",[.031,.033,.030,.024,.021])]:
 n=new(key);rows=[]
 for j in range(33):
  t=j/32;q=t*4;k=min(3,int(q));r=mix(radii[k],radii[k+1],q-k)
  rows.append([(r*math.cos(math.tau*i/40),r*.95*math.sin(math.tau*i/40),t) for i in range(40)])
 rows_mesh(n,"sleeve","Continuous bare arm",rows,SKIN,caps=False)
 if False: # Primary camisole has bare shoulders, including first-person arms.
  end=.22 if key=="sleeve" else .43;rows=[]
  for j in range(13):
   t=j/12;rows.append([((.056-.003*t)*math.cos(math.tau*i/48),(.053-.003*t)*math.sin(math.tau*i/48),t*end) for i in range(48)])
  rows_mesh(n,"sleeve","White cotton short sleeve",rows,CLOTH,caps=False)
anchors=ASSETS["yunmi_shirt"]["anchors"]
anchors["rig"]=[{"name":name,"at":at,"parent":RIG_PARENTS[i]} for i,(name,at) in enumerate(RIG)]
anchors["skeleton"]={"upperArm":.250,"forearm":.195,"thigh":.392,"shin":.400,"wristHeight":.820,
 "hipHeight":.906,"headHeight":1.50,"ankleOffset":.114}
anchors["reference"]={"sha256":META["sha256"],"file":"blender/yunmi-reference.blend","retainedHair":True}
module("yunmi-acting")
lib["ROOT"]=OUT;lib["export_models"]()
raw=(OUT/"blender-models.js").read_text(encoding="utf8");models=json.loads(raw[raw.index("{"):raw.rindex("}")+1]);models.update(FACE_MODELS)
save_text(ROOT/"yunmi-models.js",'// Blender source: supplied Yunmi FBX; fixed-topology facial morphs and fitted rig.\n"use strict";\nObject.assign(globalThis.ValleyBlenderModels,'+json.dumps(models,separators=(",",":"))+');\n')
report={"revision":6,"height":1.68,"source":META,"outfit":{"top":"reference green camisole","bottom":"reference black wide trousers","shoes":"black lace-up sneakers"},
 "bodyRig":{"bones":len(RIG),"continuous":["body","shirt","shorts","ponytail"],"actions":list(ACTING_ACTIONS)+["Walk","Run","Jump","Fall"]},
 "rig":anchors["rig"],"parts":list(models),"expressions":EXPRESSIONS,"hand":ASSETS["yunmi_hand"]["dimensions"],"face":anchors["face"]}
save_text(ROOT/"blender/yunmi-player.json",json.dumps(report,ensure_ascii=False,indent=2))
module("yunmi-fbx-studio")
