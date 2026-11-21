"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob});
for(const f of ["render","blender-models","yunmi-models","blender-assets","animation","weapon-hands","yunmi-player"])
 vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),ctx,{filename:f});
const V=vm.runInContext("Valley",ctx);
function vertices(key){return V.blenderAssets.get("yunmi_"+key).parts.flatMap(p=>
 Array.from({length:p.shape.vertices.length/11},(_,i)=>Array.from(p.shape.vertices.subarray(i*11,i*11+11))));}
test("The actual shirt opening leaves a visible neck beneath the reference jaw",()=>{
 const rig=V.blenderAssets.get("yunmi_shirt").anchors.rig;
 const chin=Math.min(...vertices("head").map(v=>v[1]))+rig[2].at[1];
 const collar=vertices("shirt").filter(v=>Math.abs(v[0])<.055&&Math.abs(v[2])>.080&&v[1]>1.12);
 const opening=Math.max(...collar.map(v=>v[1]));
 assert(chin-opening>.045&&chin-opening<.085,"45–85 mm of the neck remains visible");
 const recipe=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi/Character.json")));
 assert(recipe.parts.some(p=>p.name==="hand_relaxed"),"native idle hands use the softly curled asset");
 const posed=vertices("hand_relaxed"),flat=vertices("hand");
 assert(Math.max(...posed.map(v=>v[1]))-Math.min(...posed.map(v=>v[1]))>
        Math.max(...flat.map(v=>v[1]))-Math.min(...flat.map(v=>v[1]))+.01,"resting fingers form a real curved volume");
});
test("A standing character keeps soft knees and elbows near the body without forced symmetric bows",()=>{
 const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})},y=new V.Yunmi(renderer);
 const p={x:0,z:0,feet:0,eyeHeight:1.43,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,prone:false,swim:{active:false,diving:false}};
 y.thirdPerson=true;y.update(.02,p,null,false);y.render(p,null,false);
 for(const [upper,lower]of [[7,8],[9,10]]){
  const hip=V.point(y.jointMatrices[upper],[0,0,0]),knee=V.point(y.jointMatrices[lower],[0,0,0]);
  const ankle=V.point(y.jointMatrices[lower],[0,-.34,0]);
  const bend=Math.PI-Math.acos(Math.max(-1,Math.min(1,V.dot(V.unit(V.minus(hip,knee)),V.unit(V.minus(ankle,knee))))));
  assert(bend<.40,"resting knee is softly bent by less than 23 degrees");
 }
 assert(Math.abs(y.jointMatrices[4][12])<.24&&Math.abs(y.jointMatrices[6][12])<.24,"elbows do not stick sideways");
 assert(Math.abs(y.jointMatrices[4][13]-y.jointMatrices[6][13])>.001,"idle arms have a slight natural asymmetry");
});
test("Neutral face ink stays in thin strokes rather than large black eye-corner patches",()=>{
 const asset=V.blenderAssets.get("yunmi_face_neutral");
 for(const {shape:{vertices:a,indices}}of asset.parts)for(let i=0;i<indices.length;i+=3){
  const ids=Array.from(indices.subarray(i,i+3),n=>n*11);
  if(!ids.every(n=>a[n+8]<.5&&a[n+9]<.5))continue;
  const points=ids.map(n=>Array.from(a.subarray(n,n+3)));
  const area=Math.hypot(...V.cross(V.minus(points[1],points[0]),V.minus(points[2],points[0])))*.5;
  assert(area<.00002,"dark facial triangles remain fine line art");
 }
 assert(asset.parts.every(p=>p.slot==="face"),"eye whites and ink keep the flat drawing material");
});
