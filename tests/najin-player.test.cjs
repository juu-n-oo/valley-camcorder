"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob,console});
vm.runInContext("globalThis.ValleyBlenderModels={};",ctx);
for(const n of ["render","najin-models","blender-assets","animation","weapon-hands"])vm.runInContext(fs.readFileSync(path.join(root,n+".js"),"utf8"),ctx,{filename:n});
vm.runInContext('Valley.Yunmi=function(){};Valley.Yunmi.prototype.say=function(){};const getSource=Valley.blenderAssets.get;Valley.blenderAssets.get=n=>n==="yunmi_shirt"?{anchors:{voice:{banks:[]}}}:getSource(n);',ctx);
vm.runInContext(fs.readFileSync(path.join(root,"najin-player.js"),"utf8"),ctx);
const V=vm.runInContext("Valley",ctx),recipe=ctx.ValleyNajinRecipe;
const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})};
function player(){return {x:0,z:0,feet:0,yaw:0,pitch:0,vx:0,vz:0,vy:0,grounded:true,health:100,eyeHeight:1.51,prone:false,seat:null,swim:{active:false}};}
test("the playable body and hands come from the canonical Step B derivation",()=>{
 assert.match(recipe.source,/STEP_BR_2DMatch/);assert.match(recipe.sourceSha256,/^[a-f0-9]{64}$/);
 assert.equal(recipe.rig.length,32);assert.equal(recipe.handRig.length,16);
 for(const name of ["body","shirt","shorts","arm_left","arm_right","head","ponytail","shoe_left","shoe_right","hand"]){
  const model=V.blenderAssets.get("najin_"+name);assert.ok(model.parts[0].shape.indices.length>100);
  for(const part of model.parts){
   assert.equal(part.weights.length,part.shape.vertices.length/11*4);
   for(let i=0;i<part.weights.length;i+=4){
    assert.ok(Math.abs(part.weights[i]+part.weights[i+1]+part.weights[i+2]+part.weights[i+3]-1)<1e-5);
    for(let j=0;j<4;j++)assert.ok(part.joints[i+j]<model.jointCount);
   }
  }
 }
});
test("pants and the lower shirt keep independent ownership when a hand moves",()=>{
 const arms=new Set([3,4,5,6,23,24,27,28]),legs=new Set([7,8,9,10,19,20,21,22,25,26,29,30]);
 for(const name of ["body","shirt","shorts"]){
  const part=V.blenderAssets.get("najin_"+name).parts[0];
  for(let i=0;i<part.weights.length;i++)if(part.weights[i]>1e-7){
   const y=part.shape.vertices[Math.floor(i/4)*11+1];
   if(name!=="shirt"||y<recipe.rig[4].at[1])assert.ok(!arms.has(part.joints[i]),name+" lower body inherited an arm");
   if(name==="shirt")assert.ok(!legs.has(part.joints[i]),"the shirt hem inherited a leg");
  }
 }
});
test("walk, run, crouch, prone, crawl and seating keep limb lengths at 30/60/120 FPS",()=>{
 const results={};
 for(const fps of [30,60,120]){
  results[fps]={};
  for(const [name,speed,prone,height,seat]of [["walk",2.75,false,1.51,null],["run",5.05,false,1.51,null],
   ["crouch_walk",1.44,false,1.10,null],["prone",0,true,.53,null],["crawl",.82,true,.53,null],["seated",0,false,1.2,{kind:"chair"}]]){
   const a=new V.Najin(renderer),p=player();Object.assign(p,{vz:-speed,prone,eyeHeight:height,seat});
   for(let frame=0;frame<fps;frame++){
    p.z=-speed*(frame+1)/fps;a.update(1/fps,p,null,false);a.render(p,null,false);
    assert.ok(a.maxSegmentError<1e-5,name+" stretched a limb at "+fps+" FPS");
    for(const m of a.bodyMats)assert.ok(Array.from(m).every(Number.isFinite));
   }
   assert.equal(a.pose,name);
   const mats=a.bodyMats;
   for(const [u,l,len]of [[3,4,recipe.skeleton.upperArm],[5,6,recipe.skeleton.upperArm],[7,8,recipe.skeleton.thigh],[9,10,recipe.skeleton.thigh]]){
    assert.ok(Math.abs(Math.hypot(...V.minus(mats[l].slice(12,15),mats[u].slice(12,15)))-len)<1e-5);
   }
   results[fps][name]=[...mats[19].slice(12,15),...mats[20].slice(12,15)];
   // Skin actual source surface samples, including the shoes, ponytail and torso.
   for(const [key,model]of Object.entries(a.models)){
    for(const mesh of model){
     const {vertices}=mesh.shape,{joints,weights}=mesh.skin;
     for(let v=0;v<vertices.length/11;v+=97){
      const q=vertices.slice(v*11,v*11+3),point=[0,0,0];
      for(let k=0;k<4;k++){
       const i=v*4+k,w=weights[i];if(!w)continue;
       const m=a.bodyPalette.slice(joints[i]*16,joints[i]*16+16),p=V.point(m,q);
       for(let axis=0;axis<3;axis++)point[axis]+=w*p[axis];
      }
      assert.ok(point.every(x=>Number.isFinite(x)&&Math.abs(x)<3),key+" invalid deformed source surface");
     }
    }
   }
  }
 }
 for(const fps of [30,120])for(const name of Object.keys(results[60])){
  assert.ok(Math.max(...results[fps][name].map((x,i)=>Math.abs(x-results[60][name][i])))<.035,name+" depends on frame rate");
 }
});

test("fitted weapon poses keep the rear wrist reachable and the visible rail aimed at the shot focus",()=>{
 const a=new V.Najin(renderer),p=player();a.update(1/60,p,null,false);a.render(p,null,false);
 const cam=V.camera([0,1.51,0],0,0,57,1.5),model={railStart:[0,0,-.2],muzzle:[0,0,-1],reach:30};
 for(const kind of ["pistol","rifle","smg"]){
  const input=V.transform([.316,-.194,-.852],.28,.196,-.096),saved=Array.from(input);
  const pose=a.weaponPose(input,model,kind,0,cam);
  assert.deepEqual(Array.from(input),saved,"fitting mutated the shared source pose");
  const muzzle=V.point(pose,model.muzzle),heading=V.unit(V.minus(muzzle,V.point(pose,model.railStart)));
  assert.ok(V.dot(heading,V.unit(V.minus([0,0,-30],muzzle)))>.99999,"rail and shot heading disagree");
  const grip=kind==="rifle"?[.044,-.157,.058]:kind==="smg"?[.044,-.172,.063]:[.044,-.138,.058];
  const hand=V.weaponHands.pose(pose,a.hand,1,grip),wrist=V.point(cam.toWorld,V.point(hand,[0,0,0]));
  assert.ok(Math.hypot(...V.minus(wrist,a.shoulderWorld(1)))<=recipe.skeleton.upperArm+recipe.skeleton.forearm+.005,kind+" rear wrist out of reach");
 }
});
