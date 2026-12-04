"""Export the packed R22 Blender source to the game's head asset.
blender --background --python blender/export-najin-face22.py -- --out head-source21.js
"""
import bpy,json,base64,sys,argparse
from pathlib import Path
import numpy as np
parser=argparse.ArgumentParser()
root=Path(__file__).resolve().parent.parent
parser.add_argument("--source",type=Path,default=root/"blender/najin-face22.blend")
parser.add_argument("--out",type=Path,default=root/"head-source21.js")
args=parser.parse_args(sys.argv[sys.argv.index("--")+1:]if"--"in sys.argv else[])
bpy.ops.wm.open_mainfile(filepath=str(args.source))
meta=json.loads(bpy.context.scene["Face22RuntimeMeta"])
rig=next(o for o in bpy.data.objects if o.type=="ARMATURE")
assert len(json.loads(rig["JointOrder17"]))==32
def b64(a):return base64.b64encode(np.ascontiguousarray(a).tobytes()).decode()
def export(name,slot):
 mesh=bpy.data.objects[name].data;n=len(mesh.vertices);v=np.empty((n,11),np.float32)
 q=np.empty(n*3,np.float32);mesh.vertices.foreach_get("co",q);v[:,:3]=q.reshape(n,3)
 for attr,component,columns in [("GameNormal21","vector",slice(3,6)),("GameUV21","vector",slice(6,8)),("GameRGB21","vector",slice(8,11))]:
  q=np.empty(n*(columns.stop-columns.start),np.float32);mesh.attributes[attr].data.foreach_get(component,q);v[:,columns]=q.reshape(n,-1)
 assert all(len(p.vertices)==3 for p in mesh.polygons),"Triangulate edited geometry before exporting"
 indices=np.empty(len(mesh.loops),np.int32);mesh.loops.foreach_get("vertex_index",indices)
 joints=np.empty((n,4),np.uint16);weights=np.empty((n,4),np.float32)
 for k in range(4):
  q=np.empty(n,np.int32);mesh.attributes["GameJoint21_"+str(k)].data.foreach_get("value",q);joints[:,k]=q
  q=np.empty(n,np.float32);mesh.attributes["GameWeight21_"+str(k)].data.foreach_get("value",q);weights[:,k]=q
 assert np.all(joints<32)and np.max(np.abs(weights.sum(1)-1))<1e-5
 return {"jointCount":32,"parts":[{"slot":slot,"vertices":b64(v.astype("<f4")),"indices":b64(indices.astype("<u4")),"joints":b64(joints.astype("<u2")),"weights":b64(weights.astype("<f4"))}],"skinning15":"dualQuaternion","source":"blender/najin-face22.blend"}
head=export("najin_head_0","face");neck=export("najin_neck_join21_0","neck21")
text='"use strict";\n// Clean original FBX UV; R22 Blender source. No skin-coloured animation panels.\n(()=>{globalThis.ValleyBlenderModels.najin_head='+json.dumps(head,separators=(",",":"))+';\nglobalThis.ValleyBlenderModels.najin_neck_join21='+json.dumps(neck,separators=(",",":"))+';\nglobalThis.NajinFace21='+json.dumps(meta,separators=(",",":"))+';})();\n'
args.out.write_text(text,encoding="utf8")
print("EXPORTED_NAJIN22",len(head["parts"][0]["indices"]),str(args.out),flush=True)
