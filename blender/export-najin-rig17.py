"""Export only R17 Blender vertex groups; original game geometry stays unchanged.
Blender --background blender/najin-rig-repair17.blend --python blender/export-najin-rig17.py -- path/to/rig-weights17.js
"""
import bpy,json,base64,struct,sys
from pathlib import Path
rig=next(o for o in bpy.data.objects if o.type=="ARMATURE"and"JointOrder17"in o)
names=json.loads(rig["JointOrder17"]);order={n:i for i,n in enumerate(names)}
models=["najin_body","najin_arm_left","najin_arm_right","najin_shirt","najin_sleeve_left","najin_sleeve_right","najin_shorts","najin_shoe_left","najin_shoe_right"]
result={}
for name in models:
 objects=sorted([o for o in bpy.data.objects if o.type=="MESH"and o.name.startswith(name+"_")and o.name[len(name)+1:].isdigit()],key=lambda o:int(o.name[len(name)+1:]))
 if not objects:raise RuntimeError("Missing source model "+name)
 parts=[];method=None
 for ob in objects:
  if len(ob.data.vertices)!=ob.get("SourceVertexCount17"):raise RuntimeError("Original topology changed: "+ob.name)
  arm=next(m for m in ob.modifiers if m.type=="ARMATURE"and m.object==rig);current="dualQuaternion"if arm.use_deform_preserve_volume else"linear"
  if method and method!=current:raise RuntimeError("Mixed deformation methods in "+name)
  method=current;joints=bytearray();weights=bytearray()
  group={g.index:order[g.name]for g in ob.vertex_groups if g.name in order}
  for v in ob.data.vertices:
   rows=sorted([(group[g.group],g.weight)for g in v.groups if g.group in group and g.weight>1e-8],key=lambda x:-x[1])[:4];total=sum(w for j,w in rows)
   if total<=0:raise RuntimeError("Unbound vertex in "+ob.name)
   rows +=[(0,0)]*(4-len(rows))
   joints.extend(struct.pack("<4H",*(j for j,w in rows)));weights.extend(struct.pack("<4f",*(w/total for j,w in rows)))
  parts.append({"joints":base64.b64encode(joints).decode(),"weights":base64.b64encode(weights).decode()})
 result[name]={"parts":parts,"skinning15":method}
payload=json.dumps(result,separators=(",",":"))
code='"use strict";(()=>{const d='+payload+';for(const[n,m]of Object.entries(d)){const t=globalThis.ValleyBlenderModels[n];if(!t||t.parts.length!==m.parts.length)throw Error("Rig17 model mismatch "+n);m.parts.forEach((p,i)=>Object.assign(t.parts[i],p));t.skinning15=m.skinning15;}globalThis.NajinRigWeights17={source:"Blender continuous anatomical envelopes",models:Object.keys(d)};})();'
args=sys.argv[sys.argv.index("--")+1:]if"--"in sys.argv else[]
target=Path(args[0])if args else Path(bpy.data.filepath).resolve().parents[1]/"rig-weights17.js"
target.write_text(code,encoding="utf8")
print("EXPORTED_RIG17",str(target),flush=True)
