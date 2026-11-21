"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob,console});
for(const name of ["render","blender-models","yunmi-models","blender-assets","animation","weapon-hands","yunmi-player"])
 vm.runInContext(fs.readFileSync(path.join(root,name+".js"),"utf8"),ctx,{filename:name});
const V=vm.runInContext("Valley",ctx),renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin,count:shape.indices.length})};
function components(shape){
 const parent=[],byPosition=new Map(),lookup=[];
 function find(a){while(parent[a]!==a){parent[a]=parent[parent[a]];a=parent[a];}return a;}
 for(let i=0;i<shape.vertices.length;i+=11){
  const key=Array.from(shape.vertices.subarray(i,i+3),v=>Math.round(v*100000)).join(",");
  if(!byPosition.has(key)){byPosition.set(key,parent.length);parent.push(parent.length);}
  lookup.push(byPosition.get(key));
 }
 for(let i=0;i<shape.indices.length;i+=3){const a=find(lookup[shape.indices[i]]);for(let j=1;j<3;j++)parent[find(lookup[shape.indices[i+j]])]=a;}
 return new Set(parent.map((_,i)=>find(i))).size;
}
test("Visible elbows and knees are continuous surfaces rather than capped segments",()=>{
 for(const [key,count,pairs]of [["arms",2,[[3,4],[5,6]]],["legs",2,[[7,8],[9,10]]]]){
  const asset=V.blenderAssets.get("yunmi_"+key);assert.equal(asset.jointCount,27);
  assert.equal(asset.parts.length,1);const part=asset.parts[0];assert.equal(components(part.shape),count,key);
  for(const [upper,lower]of pairs){
   let blended=0;
   for(let i=0;i<part.joints.length;i+=4){const js=Array.from(part.joints.subarray(i,i+4)),ws=Array.from(part.weights.subarray(i,i+4));if(js.includes(upper)&&js.includes(lower)&&ws[js.indexOf(upper)]>.1&&ws[js.indexOf(lower)]>.1)blended++;}
   assert(blended>30,key+" has a blended bend region");
  }
 }
});
test("Browser and native body skin weights use identical vertex order, joints and normalized weights",()=>{
 const recipe=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi/Character.json")));
 assert.equal(recipe.revision,5);assert.equal(recipe.rig.length,27);
 for(const key of ["shirt","shorts","body","legs","arms","neck","ponytail"]){
  const source=V.blenderAssets.get("yunmi_"+key),ids=recipe.parts.find(p=>p.name===key).meshes;
  source.parts.forEach((part,index)=>{
   const native=recipe.skins.find(s=>s.mesh===ids[index]);
   assert(native,key);assert.equal(native.count,27);
   assert(Buffer.from(part.joints.buffer).equals(Buffer.from(native.joints,"base64")));
   assert(Buffer.from(part.weights.buffer).equals(Buffer.from(native.weights,"base64")));
   for(let i=0;i<part.weights.length;i+=4){const total=part.weights[i]+part.weights[i+1]+part.weights[i+2]+part.weights[i+3];assert(Math.abs(total-1)<1e-5);}
  });
 }
});
test("All skin palettes remain finite through running, crouching and both held wrist positions",()=>{
 const y=new V.Yunmi(renderer);y.thirdPerson=true;
 const p={x:0,z:0,feet:0,eyeHeight:1.51,yaw:0,pitch:0,health:100,grounded:true,vx:5,vy:0,vz:0,prone:false,swim:{active:false,diving:false}};
 for(let i=0;i<180;i++){
  p.eyeHeight=i>120?.9:1.51;y.update(1/60,p,null,false);
  y.weaponWrists=i>60?{"-1":[-.21,1.14,-.40],"1":[.21,1.14,-.40]}:null;
  const drawn=y.render(p,null,false);
  assert(drawn.every(r=>r.matrix.every(Number.isFinite)&&(!r.palette||r.palette.every(Number.isFinite))));
  assert.equal(y.skinPalette.length,432);
 }
});
test("Fine eye ink faces the camera and uses the drawing material without silhouette darkening",()=>{
 const face=V.blenderAssets.get("yunmi_face_neutral");
 assert(face.parts.every(p=>p.slot==="face"));
 let dark=0,white=0;
 for(const p of face.parts)for(let i=0;i<p.shape.vertices.length;i+=11){
  const a=p.shape.vertices;
  if(a[i+8]>.96&&a[i+9]>.96){white++;assert(a[i+5]<-.4,"sclera normal faces forward");}
  else dark++;
 }
 assert(white>300&&dark>30);
 const hand=V.weaponHands.make(renderer);assert.equal(hand.sleeve.material,55,"toon cotton and bare skin keep continuous sleeve deformation");
});
