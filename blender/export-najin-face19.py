"""Regenerate R19 face assets from the editable Blender source.
blender --background blender/najin-face19.blend --python blender/export-najin-face19.py -- output-folder
The body, hair, original head topology and original skin weights are not exported or replaced.
"""
import bpy,json,base64,struct,sys
from pathlib import Path
def encode(rows,fmt):
 return base64.b64encode(b"".join(struct.pack("<"+fmt,*row) for row in rows)).decode()
def vertices(ob,ids=None):
 me=ob.data;normal=me.attributes["GameNormal19"];uv=me.attributes["GameUV19"];color=me.color_attributes["OriginalPigment"]
 return [[*me.vertices[i].co,*normal.data[i].vector,*uv.data[i].vector,*color.data[i].color[:3]] for i in(range(len(me.vertices))if ids is None else ids)]
head=bpy.data.objects["najin_head_0"];mask=head.data.attributes["FacePatch19"];ids=[i for i,x in enumerate(mask.data)if x.value]
data={"ids":encode([[i]for i in ids],"I"),"vertices":encode(vertices(head,ids),"11f"),"vertexCount":len(head.data.vertices),"count":len(ids),"source":"R19 Blender continuous clean skin; original eyes/brows/mouth pigment removed before curved feature rendering"}
code='"use strict";\n// R19 continuous Blender skin field. Applied once before mesh upload.\n(()=>{const d='+json.dumps(data,separators=(",",":"))+';const decode=(s,T)=>{const b=atob(s),u=new Uint8Array(b.length);for(let i=0;i<b.length;i++)u[i]=b.charCodeAt(i);return new T(u.buffer)};const ids=decode(d.ids,Uint32Array),patch=decode(d.vertices,Float32Array),head=ValleyBlenderModels.najin_head.parts[0],v=decode(head.vertices,Float32Array);if(v.length!==d.vertexCount*11)throw Error("Face19 source topology mismatch");for(let i=0;i<ids.length;i++)v.set(patch.subarray(i*11,i*11+11),ids[i]*11);const bytes=new Uint8Array(v.buffer);let s="";for(let i=0;i<bytes.length;i+=16384)s+=String.fromCharCode(...bytes.subarray(i,i+16384));head.vertices=btoa(s);globalThis.NajinFaceClean19={ids,count:d.count,vertexCount:d.vertexCount,source:d.source};globalThis.NajinFaceClean15=NajinFaceClean19;})();\n'
models={}
for name in["najin_eye15_left","najin_eye15_right","najin_face_skin19","najin_face_lines19"]:
 ob=bpy.data.objects[name+"_0"];me=ob.data;me.calc_loop_triangles();rows=vertices(ob)
 models[name]={"jointCount":32,"parts":[{"slot":"face","vertices":encode(rows,"11f"),"indices":encode([list(t.vertices)for t in me.loop_triangles],"3I"),"joints":encode([[2,0,0,0]]*len(rows),"4H"),"weights":encode([[1,0,0,0]]*len(rows),"4f")}],"source":ob["Source19"]}
 anchor=json.loads(ob["FixedMetric19"])
 if anchor:models[name]["anchors"]=anchor
args=sys.argv[sys.argv.index("--")+1:]if"--"in sys.argv else[]
target=Path(args[0])if args else Path(bpy.data.filepath).resolve().parents[1]
target.mkdir(parents=True,exist_ok=True)
(target/"face-clean15.js").write_text(code,encoding="utf8")
(target/"eye-surface15-models.js").write_text('"use strict";Object.assign(globalThis.ValleyBlenderModels,'+json.dumps(models,separators=(",",":"))+');',encoding="utf8")
print(json.dumps({"headVertices":len(head.data.vertices),"cleaned":len(ids),"models":list(models),"output":str(target)}),flush=True)
