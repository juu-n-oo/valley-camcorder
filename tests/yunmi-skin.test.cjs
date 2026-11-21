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
test("Exposed shoulders, trunk, neck and limbs form one welded anatomical surface",()=>{
 const body=V.blenderAssets.get("yunmi_body");assert.equal(body.parts.length,1);
 assert.equal(components(body.parts[0].shape),1,"bare shoulder bridges are welded into the continuous body");
});
test("Browser and native body skin weights use identical vertex order, joints and normalized weights",()=>{
 const recipe=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi/Character.json")));
 assert.equal(recipe.revision,6);assert.equal(recipe.rig.length,27);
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

test("A raised pose keeps the exposed forearm surface around its moving bones",()=>{
 const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})},y=new V.Yunmi(renderer);
 const p={x:0,z:0,feet:0,eyeHeight:1.51,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,prone:false,swim:{active:false,diving:false}};
 y.thirdPerson=true;y.reviewGesture="wave";y.update(.02,p,null,false);
 const drawn=y.render(p,null,false).find(o=>y.models.body.includes(o.mesh));assert(drawn&&drawn.palette);
 const {shape:{vertices:a},skin}=drawn.mesh,forearm=V.blenderAssets.get("yunmi_shirt").anchors.skeleton.forearm;
 let checked=0;
 for(let i=0;i<a.length/11;i++){
  const rest=Array.from(a.slice(i*11,i*11+3));if(Math.abs(rest[0])<.110||rest[1]<.925||rest[1]>.97)continue;
  const lower=rest[0]<0?4:6,elbow=V.point(y.jointMatrices[lower],[0,0,0]),wrist=V.point(y.jointMatrices[lower],[0,-forearm,0]),point=[0,0,0];
  for(let k=0;k<4;k++){
   const w=skin.weights[i*4+k];if(!w)continue;
   const matrix=drawn.palette.subarray(skin.joints[i*4+k]*16,skin.joints[i*4+k]*16+16),p=V.point(matrix,rest);
   for(let j=0;j<3;j++)point[j]+=p[j]*w;
  }
  const axis=V.minus(wrist,elbow),along=Math.max(0,Math.min(1,V.dot(V.minus(point,elbow),axis)/V.dot(axis,axis)));
  const centre=elbow.map((v,k)=>v+axis[k]*along);
  assert(Math.hypot(...V.minus(point,centre))<.060,"forearm skin follows the raised limb instead of staying tethered to the torso");
  checked++;
 }
 assert(checked>100,"the actual inner and outer forearm surfaces are exercised");
});

test("Raising an arm cannot pull skin ribbons out of the waist or underarm",()=>{
 const y=new V.Yunmi(renderer),p={x:0,z:0,feet:0,eyeHeight:1.51,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,prone:false,swim:{active:false,diving:false}};
 y.thirdPerson=true;y.reviewGesture="wave";y.update(.02,p,null,false);
 const drawn=y.render(p,null,false).find(o=>y.models.body.includes(o.mesh)),{shape:{vertices:a,indices},skin}=drawn.mesh;
 const rest=[],posed=[];
 for(let i=0;i<a.length/11;i++){
  const r=Array.from(a.slice(i*11,i*11+3)),q=[0,0,0];rest.push(r);
  for(let k=0;k<4;k++){
   const w=skin.weights[i*4+k];if(!w)continue;
   const matrix=drawn.palette.subarray(skin.joints[i*4+k]*16,skin.joints[i*4+k]*16+16),p=V.point(matrix,r);
   for(let j=0;j<3;j++)q[j]+=p[j]*w;
  }
  posed.push(q);
 }
 let checked=0;
 for(let i=0;i<indices.length;i+=3)for(let j=0;j<3;j++){
  const u=indices[i+j],v=indices[i+(j+1)%3],length=Math.hypot(...V.minus(rest[u],rest[v]));
  if(length<1e-5)continue;
  const moved=Math.hypot(...V.minus(posed[u],posed[v]));
  assert(moved<Math.max(.008,length*12),"wave skin edge stretches "+(moved/length).toFixed(1)+" times near "+rest[u].map(v=>v.toFixed(3)).join(","));
  checked++;
 }
 assert(checked>10000,"the full weighted anatomical mesh is checked");
});

test("A bent waving elbow retains its cross-section instead of twisting shut",()=>{
 const y=new V.Yunmi(renderer),p={x:0,z:0,feet:0,eyeHeight:1.51,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,prone:false,swim:{active:false,diving:false}};
 y.thirdPerson=true;y.reviewGesture="wave";y.update(.02,p,null,false);
 const drawn=y.render(p,null,false).find(o=>y.models.body.includes(o.mesh)),{shape:{vertices:a},skin}=drawn.mesh;
 const shoulder=V.point(y.jointMatrices[5],[0,0,0]),elbow=V.point(y.jointMatrices[6],[0,0,0]);
 const forearm=V.blenderAssets.get("yunmi_shirt").anchors.skeleton.forearm,wrist=V.point(y.jointMatrices[6],[0,-forearm,0]);
 const tangent=V.unit(V.plus(V.unit(V.minus(shoulder,elbow)),V.unit(V.minus(elbow,wrist))));
 let restRadius=0,posedRadius=0,checked=0;const section=[];
 for(let i=0;i<a.length/11;i++){
  const r=Array.from(a.slice(i*11,i*11+3));if(r[0]<.115||Math.abs(r[1]-1.015)>.004)continue;
  const q=[0,0,0];
  for(let k=0;k<4;k++){
   const w=skin.weights[i*4+k];if(!w)continue;
   const matrix=drawn.palette.subarray(skin.joints[i*4+k]*16,skin.joints[i*4+k]*16+16),p=V.point(matrix,r);
   for(let j=0;j<3;j++)q[j]+=p[j]*w;
  }
  const d=V.minus(q,elbow),along=V.dot(d,tangent),radial=d.map((v,k)=>v-along*tangent[k]);
  section.push({rest:r,delta:d});restRadius+=Math.hypot(r[0]-.146,r[2]+.003);posedRadius+=Math.hypot(...radial);checked++;
 }
 assert(checked>12,"the exported elbow surface supplies a real cross-section");
 assert(posedRadius/restRadius>.55,"a 90–110 degree wave retains at least 55% of the elbow radius under skin blending");
 const normal=V.unit(V.cross(V.minus(elbow,shoulder),V.minus(wrist,elbow)));
 const restX=section.map(p=>p.rest[0]),posedX=section.map(p=>V.dot(p.delta,normal));
 const width=(Math.max(...posedX)-Math.min(...posedX))/(Math.max(...restX)-Math.min(...restX));
 assert(width>.85&&width<1.15,"bending preserves elbow thickness perpendicular to its bend plane instead of twisting or widening it");
});
