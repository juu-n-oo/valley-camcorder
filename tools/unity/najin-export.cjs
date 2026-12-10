"use strict";
const fs=require("node:fs"),path=require("node:path"),bundle=require("./mesh-bundle.cjs");
const root=path.resolve(__dirname,"../..");
const input=process.argv[2];
if(!input)throw Error("Usage: node tools/unity/najin-export.cjs <derived NAJIN_PLAYER.json>");
function currentPlayer(){
 globalThis.ValleyBlenderModels={};
 for(const file of ["najin-models","native-anatomy15-models","rig-weights17","head-source21"])require(path.join(root,file+".js"));
 const models={...globalThis.ValleyBlenderModels};
 delete models.najin_sleeve; // Separate first-person helper without skin weights.
 return {...globalThis.ValleyNajinRecipe,models,faceMap:globalThis.NajinFace21.map};
}
const current=input==="--current";
const data=current?currentPlayer():JSON.parse(fs.readFileSync(input,"utf8"));
if(!data.canonical||data.rig.length!==32||data.handRig.length!==16)throw Error("Invalid canonical rig");
const meshes=[],parts=[],skins=[];
function decode(s,T){const b=Buffer.from(s,"base64");return new T(b.buffer.slice(b.byteOffset,b.byteOffset+b.byteLength));}
for(const [key,model]of Object.entries(data.models)){
 const ids=[];
 for(const part of model.parts){
  const vertices=decode(part.vertices,Float32Array),indices=decode(part.indices,Uint32Array);
  const joints=decode(part.joints,Uint16Array),weights=decode(part.weights,Float32Array);
  if(vertices.length/11*4!==weights.length||joints.length!==weights.length)throw Error("Skin topology mismatch "+key);
  for(let i=0;i<weights.length;i+=4){
   const sum=weights[i]+weights[i+1]+weights[i+2]+weights[i+3];
   if(Math.abs(sum-1)>.00001)throw Error("Unnormalized skin "+key);
   for(let j=0;j<4;j++)if(joints[i+j]>=model.jointCount)throw Error("Invalid joint "+key);
  }
  const id=meshes.length;ids.push(id);
  meshes.push({material:part.slot==="face"?(current?62:54):52,shape:{vertices,indices}});
  skins.push({mesh:id,count:model.jointCount,joints:part.joints,weights:part.weights});
 }
 parts.push({name:key.slice(6),meshes:ids});
}
const out=path.join(root,"unity/Assets/Valley/Resources/NajinPlayer");fs.mkdirSync(out,{recursive:true});
const {models,...recipe}=data;
fs.writeFileSync(path.join(out,"Meshes.valleymesh"),bundle(meshes,meshes.map((_,i)=>i)));
fs.writeFileSync(path.join(out,"Character.json"),JSON.stringify({...recipe,parts,skins}));
if(current){console.log("Updated Unity Najin",parts.length,"parts and",meshes.length,"skinned meshes");return;}
// The continuous first-person sleeve retains the new arm cross sections.
const add=(a,b)=>a.map((v,i)=>v+b[i]),sub=(a,b)=>a.map((v,i)=>v-b[i]),mul=(a,s)=>a.map(v=>v*s);
const dot=(a,b)=>a.reduce((s,v,i)=>s+v*b[i],0),unit=a=>mul(a,1/(Math.hypot(...a)||1));
const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const vout=[],iout=[],shoulder=data.rig[5].at,elbow=data.rig[6].at,wrist=sub(mul(data.rig[24].at,2),elbow);
for(const key of ["najin_arm_right","najin_sleeve_right"])for(const part of models[key].parts){
 const v=decode(part.vertices,Float32Array),idx=decode(part.indices,Uint32Array),offset=vout.length/11;
 for(let i=0;i<v.length;i+=11){
  const q=Array.from(v.slice(i,i+3)),normal=Array.from(v.slice(i+3,i+6));let best;
  for(const [a,b,start]of [[shoulder,elbow,0],[elbow,wrist,.5]]){
   const d=sub(b,a),t=Math.max(0,Math.min(1,dot(sub(q,a),d)/dot(d,d))),center=add(a,mul(d,t)),distance=Math.hypot(...sub(q,center));
   if(!best||distance<best.distance)best={distance,center,t:start+t*.5,axis:unit(d)};
  }
  const width=unit(sub([1,0,0],mul(best.axis,best.axis[0]))),depth=cross(best.axis,width),delta=sub(q,best.center);
  vout.push(dot(delta,width),dot(delta,depth),best.t,dot(normal,width),dot(normal,depth),0,...v.slice(i+6,i+11));
 }
 iout.push(...Array.from(idx,i=>i+offset));
}
models.najin_sleeve={jointCount:0,parts:[{slot:"sleeve",vertices:Buffer.from(Float32Array.from(vout).buffer).toString("base64"),indices:Buffer.from(Uint32Array.from(iout).buffer).toString("base64")}]};
fs.writeFileSync(path.join(root,"najin-models.js"),'"use strict";\n// Canonical Step B derivation; source and bind audit are in ValleyNajinRecipe.\nObject.assign(globalThis.ValleyBlenderModels,'+JSON.stringify(models)+');\nglobalThis.ValleyNajinRecipe='+JSON.stringify({...recipe,parts:undefined,skins:undefined})+';\n');
console.log(JSON.stringify({meshes:meshes.length,joints:data.rig.length,handJoints:data.handRig.length,vertices:meshes.reduce((s,m)=>s+m.shape.vertices.length/11,0),unityBytes:fs.statSync(path.join(out,"Meshes.valleymesh")).size,browserBytes:fs.statSync(path.join(root,"najin-models.js")).size}));
