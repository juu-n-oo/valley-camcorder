"use strict";
const fs=require("fs"),path=require("path"),vm=require("vm"),bundle=require("./mesh-bundle.cjs");
const root=path.resolve(__dirname,"../.."),out=path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi");
const c=vm.createContext({atob});for(const f of ["render.js","blender-models.js","yunmi-models.js","blender-assets.js"])vm.runInContext(fs.readFileSync(path.join(root,f),"utf8"),c,{filename:f});
const V=vm.runInContext("Valley",c),meshes=[],parts=[];
const r={mesh:(shape,material)=>({shape,material})};
for(const name of Object.keys(c.ValleyBlenderModels).filter(n=>n.startsWith("yunmi_"))){
 const ids=V.blenderAssets.meshes(r,name,{toon:50,sleeve:16}).map(m=>{meshes.push(m);return meshes.length-1;});
 parts.push({name:name.slice(6),meshes:ids});
}
fs.mkdirSync(out,{recursive:true});fs.writeFileSync(path.join(out,"Meshes.valleymesh"),bundle(meshes,meshes.map((_,i)=>i)));fs.writeFileSync(path.join(out,"Character.json"),JSON.stringify({parts}));
const hand=path.join(root,"unity/Assets/Valley/Resources/ValleyHands/yunmi-hand-right.fbx");
fs.copyFileSync(path.join(root,"blender/yunmi-hand-right.fbx"),hand);
console.log("YUNMI_NATIVE_EXPORTED",parts.length,meshes.length);
