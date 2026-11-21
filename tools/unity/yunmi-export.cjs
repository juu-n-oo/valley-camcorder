"use strict";
const fs=require("fs"),path=require("path"),vm=require("vm"),bundle=require("./mesh-bundle.cjs");
const root=path.resolve(__dirname,"../.."),out=path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi");
const c=vm.createContext({atob});for(const f of ["render.js","blender-models.js","yunmi-models.js","blender-assets.js"])vm.runInContext(fs.readFileSync(path.join(root,f),"utf8"),c,{filename:f});
const V=vm.runInContext("Valley",c),meshes=[],parts=[],skins=[];
const r={mesh:(shape,material,_tint,_uv,skin)=>({shape,material,skin})};
for(const name of Object.keys(c.ValleyBlenderModels).filter(n=>n.startsWith("yunmi_"))){
 if(name.startsWith("yunmi_face_")&&name!=="yunmi_face_neutral")continue;
 const ids=V.blenderAssets.meshes(r,name,{toon:52,face:54,sleeve:52}).map(m=>{
  const id=meshes.length;meshes.push(m);
  if(m.skin)skins.push({mesh:id,count:m.skin.count,joints:Buffer.from(m.skin.joints.buffer,m.skin.joints.byteOffset,m.skin.joints.byteLength).toString("base64"),
   weights:Buffer.from(m.skin.weights.buffer,m.skin.weights.byteOffset,m.skin.weights.byteLength).toString("base64")});
  return id;
 });
 parts.push({name:name.slice(6),meshes:ids});
}
const {rig,blink,expressions,voice,skeleton,reference,face,acting}=V.blenderAssets.get("yunmi_shirt").anchors;
const facial={...face,poses:expressions.map(name=>({name,...Object.fromEntries([["open",""],["closed","_blink3"]].map(([state,suffix])=>{
 const v=V.blenderAssets.get("yunmi_face_"+name+suffix).parts[0].shape.vertices;
 const xyz=Float32Array.from({length:v.length/11*3},(_,i)=>v[Math.floor(i/3)*11+i%3]);
 return [state,Buffer.from(xyz.buffer).toString("base64")];
}))}))};
fs.mkdirSync(out,{recursive:true});
fs.writeFileSync(path.join(out,"Meshes.valleymesh"),bundle(meshes,meshes.map((_,i)=>i)));
fs.writeFileSync(path.join(out,"Character.json"),JSON.stringify({revision:6,acting,rig,parts,skins,blink,expressions,voice,skeleton,reference,facial}));
fs.copyFileSync(path.join(root,"blender/yunmi-hand-right.fbx"),path.join(root,"unity/Assets/Valley/Resources/ValleyHands/yunmi-hand-right.fbx"));
console.log("YUNMI_NATIVE_EXPORTED",parts.length,meshes.length,"skinned",skins.length,"facial morphs",facial.poses.length*2);
