"use strict";
// Rebuild bicycle meshes without regenerating unchanged terrain or existing props.
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),zlib=require("node:zlib"),bundle=require("./mesh-bundle.cjs");
const root=path.resolve(__dirname,"../.."),folder=path.join(root,"unity/Assets/Valley/Source");
const ctx=vm.createContext({atob});
for(const file of ["render.js","blender-models.js","blender-assets.js","roadview-layout.js","bicycle.js"])vm.runInContext(fs.readFileSync(path.join(root,file),"utf8"),ctx,{filename:file});
const V=ctx.Valley,map=JSON.parse(fs.readFileSync(path.join(folder,"World.json"),"utf8"));
const meshFolder=path.join(folder,"Meshes"),file="Meshes-Bicycle.valleymesh";
let maximum=-1;
for(const entry of fs.readdirSync(meshFolder).filter(f=>f.endsWith(".valleymesh")&&f!==file)){
 const data=zlib.gunzipSync(fs.readFileSync(path.join(meshFolder,entry)));let p=8;
 for(let i=0;i<data.readUInt32LE(4);i++){
  const id=data.readInt32LE(p),count=data.readInt32LE(p+8),indices=data.readInt32LE(p+12),width=data.readInt32LE(p+16);
  maximum=Math.max(maximum,id);p+=20+count*29+indices*width;
 }
}
const meshes=[],ids=[],parts=[];let next=maximum+1;
for(const[key,d]of Object.entries(V.bicycle.definitions())){
 const model=V.blenderAssets.get(d.meshes),list=[];
 for(const p of model.parts){const id=next++;ids.push(id);list.push(id);meshes[id]={shape:p.shape,material:key==="dome"?48:p.slot==="gloss"?15:0};}
 parts.push({key,kind:d.kind,parent:d.parent,at:d.at,hp:d.hp,meshes:list});
}
const lodge=V.roadLayout.layout().buildings.find(b=>b.id==="muljon");
const at=V.point(V.transform([lodge.x,lodge.y,lodge.z],0,lodge.yaw),[-3.7,0,lodge.d/2+5.0]);
// The forecourt grade is .22 m below the guesthouse threshold, as traced in roadview-layout.
at[1]=V.roadLayout.layout().grade(at[0],at[2],lodge.y-.22);
map.bicycle={at,yaw:lodge.yaw+Math.PI*.5,parts};
const encoded=bundle(meshes,ids),dest=path.join(meshFolder,file);
fs.writeFileSync(dest,encoded);fs.writeFileSync(path.join(folder,"World.json"),JSON.stringify(map));
console.log("BICYCLE_EXPORTED",parts.length,"parts",ids.length,"meshes",at,"bytes",encoded.length);
