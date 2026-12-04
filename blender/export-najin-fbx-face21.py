
"""Blender: --background najin-fbx-face21.blend --python export-najin-fbx-face21.py -- --out head-source21.js"""
import bpy,json,base64,numpy as np,sys
from pathlib import Path
args=sys.argv[sys.argv.index("--")+1:]if"--"in sys.argv else[]
destination=Path(args[args.index("--out")+1])if"--out"in args else Path(bpy.data.filepath).resolve().parents[1]/"head-source21.js"
rig=next(o for o in bpy.data.objects if o.type=="ARMATURE");names=json.loads(rig["JointOrder17"])
def encode(a):return base64.b64encode(a.tobytes()).decode()
def model(name,slot,description):
 ob=bpy.data.objects[name];me=ob.data;n=len(me.vertices);v=np.ones((n,11),dtype="<f4")
 for attr,width,offset,field in [("",3,0,"co"),("GameNormal21",3,3,"vector"),("GameUV21",2,6,"vector"),("GameRGB21",3,8,"vector")]:
  values=np.empty(n*width,np.float32)
  (me.vertices if not attr else me.attributes[attr].data).foreach_get(field,values);v[:,offset:offset+width]=values.reshape(n,width)
 assert all(len(f.vertices)==3 for f in me.polygons),"Source triangles must be retained"
 ix=np.array([tuple(f.vertices)for f in me.polygons],dtype="<u4").reshape(-1);j=np.zeros((n,4),dtype="<u2");w=np.zeros((n,4),dtype="<f4");prior=np.zeros((n,4),np.float32)
 for k in range(4):
  ids=np.empty(n,np.int32);me.attributes["GameJoint21_"+str(k)].data.foreach_get("value",ids);j[:,k]=ids
  me.attributes["GameWeight21_"+str(k)].data.foreach_get("value",prior[:,k])
 for vert in me.vertices:
  active={}
  for group in vert.groups:
   key=ob.vertex_groups[group.group].name
   if key in names:active[names.index(key)]=group.weight
  used=set()
  for k in range(4):
   bone=int(j[vert.index,k])
   if prior[vert.index,k]>0 and bone not in used:w[vert.index,k]=active.get(bone,0);used.add(bone)
  extra=[(key,value)for key,value in active.items()if key not in used and value>0]
  for key,value in extra:
   empty=np.flatnonzero(w[vert.index]==0)
   if not len(empty):raise RuntimeError("More than four bone influences; normalize in Blender")
   k=int(empty[0]);j[vert.index,k]=key;w[vert.index,k]=value
 return {"jointCount":32,"parts":[{"slot":slot,"vertices":encode(v),"indices":encode(ix),"joints":encode(j),"weights":encode(w)}],"source":description,"skinning15":"dualQuaternion"}
head=model("najin_head_0","face","Original attached FBX facial positions and UV; local neck cut only. Skin and hair eligibility stored in GameRGB21.")
neck=model("najin_neck_join21_0","neck21","Canonical Blender lower neck and collar, restored below the unmodified face.")
metadata=json.loads(bpy.context.scene["Face21RuntimeMeta"])
destination.parent.mkdir(parents=True,exist_ok=True);destination.write_text('"use strict";\n// Attached FBX facial geometry with a canonical neck join and surface-qualified cleanup.\n(()=>{globalThis.ValleyBlenderModels.najin_head='+json.dumps(head,separators=(",",":"))+';globalThis.ValleyBlenderModels.najin_neck_join21='+json.dumps(neck,separators=(",",":"))+';globalThis.NajinFace21='+json.dumps(metadata,separators=(",",":"),ensure_ascii=False)+';})();\n',encoding="utf-8")
print("FACE21_EXPORTED",str(destination),flush=True)
