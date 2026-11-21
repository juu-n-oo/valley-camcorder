"use strict";
const {test}=require("node:test"),assert=require("node:assert/strict");
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob});
for(const f of ["render","blender-models","yunmi-models","blender-assets","animation","weapon-hands"])
 vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),ctx,{filename:f});
// ACTING_FIXTURE_INSERT
vm.runInContext(fs.readFileSync(path.join(root,"yunmi-player.js"),"utf8"),ctx,{filename:"yunmi-player.js"});
const V=vm.runInContext("Valley",ctx),anchors=V.blenderAssets.get("yunmi_shirt").anchors,catalog=anchors.acting;
const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})};
const player=()=>({x:0,z:0,feet:0,eyeHeight:1.51,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,
 prone:false,swim:{active:false,diving:false}});
const close=(a,b,t=1e-5)=>assert.ok(Math.hypot(...a.map((v,i)=>v-b[i]))<t);
function posed(name){
 const y=new V.Yunmi(renderer),p=player();y.thirdPerson=true;y.reviewGesture=name;y.update(.02,p,null,false);
 const out=y.render(p,null,false);return {y,p,out,m:y.jointMatrices};
}
const wrist=(m,l)=>V.point(m[l],[0,-anchors.skeleton.forearm,0]);
test("exported pose catalog is shared with Unity and has reference expressions and independent palm directions",()=>{
 assert.equal(catalog.revision,1);assert.equal(catalog.poses.length,10);
 const recipe=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi/Character.json")));
 assert.deepEqual(JSON.parse(JSON.stringify(catalog)),recipe.acting);
 for(const pose of catalog.poses){
  assert.ok(anchors.expressions.includes(pose.expression),pose.expression);
  for(const side of ["left","right"]){const arm=pose[side];assert.equal(arm.wrist.length,3);assert.equal(arm.pole.length,3);}
 }
});
test("acting silhouettes use both arms and head/torso counterposes, including a real laugh-cover-mouth pose",()=>{
 const seen=new Set();
 for(const name of ["wave","think","surprise","laugh","shrug","finger_gun","cheer","shy","angry"]){
  const {m}=posed(name),a=wrist(m,4),b=wrist(m,6);
  const signature=[...a,...b,...m[2].slice(0,3)].map(v=>Math.round(v*1000)).join(",");
  assert.ok(!seen.has(signature),name+" duplicates another gesture");seen.add(signature);
 }
 const laugh=posed("laugh"),think=posed("think"),shrug=posed("shrug");
 assert.ok(wrist(laugh.m,6)[1]>1.30&&wrist(laugh.m,4)[1]<1.12);
 assert.ok(wrist(think.m,4)[1]>1.27&&wrist(think.m,6)[1]<1.10);
 assert.ok(Math.abs(wrist(shrug.m,4)[1]-wrist(shrug.m,6)[1])>.015);
 const wave=posed("wave"),base=posed("idle");
 assert.ok(Math.abs(wave.m[1][1]-base.m[1][1])>.025,"torso participates in the greeting");
 assert.ok(Math.abs(wave.m[2][1]-wave.m[1][1])>.035,"head counters the torso rather than tilting as one rigid block");
});
test("acting IK keeps shoulders attached, both limb lengths anatomical and shoe contacts on the ground",()=>{
 const {upperArm,forearm}=anchors.skeleton;
 for(const pose of catalog.poses){
  const {y,out,m}=posed(pose.name);
  const torso=V.multiply(m[1],V.transform(V.minus(y.rig[0].at,y.rig[1].at)));
  for(const [u,l] of [[3,4],[5,6]]){
   const shoulder=V.point(torso,V.minus(y.rig[u].at,y.rig[0].at));
   close(Array.from(m[u].slice(12,15)),shoulder);
   close(V.point(m[u],[0,-upperArm,0]),Array.from(m[l].slice(12,15)));
   assert.ok(Math.hypot(...V.minus(wrist(m,l),shoulder))<=upperArm+forearm+.0001);
  }
  const shoes=out.filter(draw=>y.models.shoe.includes(draw.mesh));
  assert.ok(shoes.length>=2);for(const draw of shoes)assert.ok(Math.abs(draw.matrix[13]-.003)<1e-6);
 }
});
test("acting blend starts softly, releases without a pop and remains stable at coarse time steps",()=>{
 for(const dt of [1/120,1/60,.1]){
  const y=new V.Yunmi(renderer),p=player();y.perform("wave",.65);y.update(dt,p,null,false);
  if(dt<.02)assert.ok(y.gestureAmount<.04,"no immediate shoulder snap");
  for(let t=dt;t<2.4;t+=dt){y.update(dt,p,null,false);assert.ok(y.gestureAmount>=0&&y.gestureAmount<=1);y.render(p,null,false);}
  assert.ok(y.gestureAmount<.001&&Math.abs(y.gestureSpeed)<.01);
 }
});
