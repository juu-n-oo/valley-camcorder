"use strict";
const fs=require("fs"),path=require("path"),vm=require("vm"),bundle=require("./mesh-bundle.cjs");
const root=path.resolve(__dirname,"../.."),ctx=vm.createContext({atob});
for(const f of ["render","blender-models","bicycle-hand-model","blender-assets"])
 vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),ctx,{filename:f});
const V=ctx.Valley,models=[],skin=[];
const renderer={mesh:(shape,material,tint,uv,skinning)=>({shape,material,skin:skinning})};
const surfaces=V.blenderAssets.meshes(renderer,"najin_cycle_hand",{toon:52});
for(const [id,surface]of surfaces.entries()){
 models.push(surface);const s=surface.skin;
 skin.push({id,count:s.count,joints:Buffer.from(s.joints.buffer,s.joints.byteOffset,s.joints.byteLength).toString("base64"),
  weights:Buffer.from(s.weights.buffer,s.weights.byteOffset,s.weights.byteLength).toString("base64")});
}
const anchors=V.blenderAssets.get("najin_cycle_hand").anchors;
const reference=JSON.parse(fs.readFileSync(path.join(root,"blender/bicycle-reference-motion.json"),"utf8"));
const out=path.join(root,"unity/Assets/Valley/Resources/ValleyBicycle");
fs.writeFileSync(path.join(out,"HandMeshes.valleymesh"),bundle(models,models.map((_,i)=>i)));
const hardware=V.blenderAssets.get("bicycle_frame").anchors;
fs.writeFileSync(path.join(out,"Hand.json"),JSON.stringify({...reference.hand,hardware,
 wrist:anchors.wrist,palm:anchors.palm,
 digits:anchors.digits.map(d=>({name:d.name,root:d.root,a:d.joints[0],b:d.joints[1],c:d.joints[2],tip:d.tip})),skins:skin}));
console.log("BICYCLE_HAND_NATIVE_EXPORTED",surfaces.length,surfaces[0].shape.vertices.length/11);
