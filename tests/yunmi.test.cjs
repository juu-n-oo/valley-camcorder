"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob,console});
for(const name of ["render","blender-models","yunmi-models","reference-forest-models","blender-assets","animation","weapon-hands","forest-instances","yunmi-player"])
 vm.runInContext(fs.readFileSync(path.join(root,name+".js"),"utf8"),ctx,{filename:name});
const V=vm.runInContext("Valley",ctx),renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin,count:shape.indices.length})};
test("Primary camisole/trouser outfit and all twenty-two drawing expressions reach both runtimes",()=>{
 const recipe=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi/Character.json")));
 const exported=new Set(recipe.parts.map(p=>p.name));
 for(const name of ["shirt","shorts","body","legs","arms","neck","head","hair","shoe","hand","ponytail",
  ...["neutral","focused","tired","hurt","surprised","smile","angry","blink","smirk","laugh","worried","side_eye","disgust","embarrassed","exasperated","wink","proud","delighted","horrified","sad","rage","grin"].map(n=>"face_"+n)]){
  const asset=V.blenderAssets.get("yunmi_"+name);assert(asset.parts.length>0,name);assert(exported.has(name)||name.startsWith("face_")&&recipe.facial.poses.some(p=>p.name===name.slice(5)),name);
  for(const p of asset.parts){assert(p.shape.vertices.every(Number.isFinite));assert(p.shape.indices.every(i=>i<p.shape.vertices.length/11));}
 }
 assert(fs.readFileSync(path.join(root,"blender/yunmi-hand-right.fbx")).equals(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyHands/yunmi-hand-right.fbx"))));
});
test("Compact Yunmi fingers contact the miniature with limited hinges and bounded MCP spread",()=>{
 const hand=V.weaponHands.make(renderer),car=V.transform([.17,.09,-.25]),targets=V.weaponHands.carTargets(car),out=[];
 assert(hand.yunmi);assert.equal(V.blenderAssets.get("yunmi_hand").jointCount,16);
 const pose=V.weaponHands.pinchPose(V.transform([0,0,0]),car,hand);
 const solved=V.weaponHands.reach(out,hand,pose,.44,{side:-1,pinch:.72,targets});
 for(const i of [0,1,4])assert(Math.hypot(...V.minus(solved.pads[i],targets[i]))<.005,"finger "+i);
 solved.joints.forEach((joint,i)=>{assert(Math.abs(joint.spread)<=(i===4?1.05:.64)+1e-6);
  joint.angles.forEach((angle,j)=>assert(angle<=.061&&angle>=-(i===4?[52,74,74]:[88,102,78])[j]*Math.PI/180-1e-6));});
 for(const part of out)assert(part.palette.every(Number.isFinite));
});
function player(){return {x:0,z:0,feet:0,viewBase:0,eyeHeight:1.51,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,prone:false,swim:{active:false,diving:false}};}
test("First person has torso, legs and shoes; third person adds the complete character",()=>{
 const y=new V.Yunmi(renderer),p=player();y.update(1/60,p,null,false);
 const first=y.render(p,null,false);assert(first.length>=5);assert(!first.some(r=>y.models.body.includes(r.mesh)));
 assert(first.some(r=>y.models.shoe.includes(r.mesh)));assert(first.some(r=>y.models.legs.includes(r.mesh)&&r.palette));
 y.thirdPerson=true;const full=y.render(p,null,false);assert(full.some(r=>y.models.body.includes(r.mesh)));assert(full.length>first.length);
 for(const part of full)assert(part.matrix.every(Number.isFinite));
 p.vx=4;for(let i=0;i<120;i++)y.update(1/60,p,null,false);
 assert(y.phase>20);assert.equal(y.expression,"focused");assert(Math.abs(y.hair)>.001);
 p.health=70;y.update(1/60,p,null,false);assert.equal(y.expression,"hurt");
 for(let i=0;i<100;i++)y.update(1/60,p,null,true);assert.equal(y.expression,"surprised");
});
test("Ponytail spring stays bounded during walking, running, jumping and falling at 30/60/120 Hz",()=>{
 for(const hz of [30,60,120]){
  const y=new V.Yunmi(renderer),p=player();
  for(let i=0;i<hz*8;i++){p.vx=i<hz*5?5:0;p.grounded=!(i>hz*2&&i<hz*3);p.vy=p.grounded?0:i<hz*2.5?4:-4;
   y.update(1/hz,p,null,i>hz*6);assert(Number.isFinite(y.hair)&&Math.abs(y.hair)<.8);}
 }
});
test("Forest shares six variants and culls distant trees into at most twelve GPU submissions",()=>{
 let calls=0,uploaded=0;const gl={ARRAY_BUFFER:1,FLOAT:2,DYNAMIC_DRAW:3,TRIANGLES:4,UNSIGNED_INT:5,
  createBuffer:()=>({}),bindVertexArray(){},bindBuffer(){},enableVertexAttribArray(){},vertexAttribPointer(){},vertexAttribDivisor(){},
  bufferData(_kind,data){uploaded+=data.length;},uniform1i(){},uniform4fv(){},drawElementsInstanced(){calls++;}};
 const r={...renderer,gl,meshView:{at:[0,0,0]},use:()=>({}),bindMeshView(){},programs:{mesh:{uniforms:{}}}};
 const trees=[0,20,90,500].map((x,i)=>({x,y:0,z:0,height:8,width:1,angle:0,variant:i%3}));
 const forest=new V.Forest(r,trees);forest.draw(new Float32Array(24));
 assert.equal(r.forestStats.near,2);assert.equal(r.forestStats.far,1);assert(calls<=12);assert.equal(uploaded,3*16);
 assert.equal(forest.matrices.length,trees.length);
});
test("Yunmi effort and impact clips are present and identical in browser and native resources",()=>{
 for(const name of ["exert","jump","hurt","fall","recover"]){
  const a=fs.readFileSync(path.join(root,"assets/audio/yunmi/"+name+".wav"));
  assert.equal(a.subarray(0,4).toString(),"RIFF");assert(a.length>1000);
  assert(a.equals(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/YunmiVoice/"+name+".wav"))));
 }
});


test("Third-person forearms end at the articulated weapon wrists",()=>{
 const y=new V.Yunmi(renderer),p=player();y.thirdPerson=true;y.weaponArms=true;
 y.weaponWrists={"-1":[-.21,1.14,-.40],"1":[.21,1.14,-.40]};
 y.render(p,null,false);
 const forearm=V.blenderAssets.get("yunmi_shirt").anchors.skeleton.forearm;assert.equal(forearm,.195);
 for(const side of [-1,1]){const end=V.point(y.jointMatrices[side<0?4:6],[0,-forearm,0]);assert(Math.hypot(...V.minus(end,y.weaponWrists[side]))<.0001);}
});
