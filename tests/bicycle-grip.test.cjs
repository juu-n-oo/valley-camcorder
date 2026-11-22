"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("fs"),path=require("path"),vm=require("vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob});
for(const f of ["render","blender-models","yunmi-models","bicycle-hand-model","blender-assets","animation","weapon-hands","bicycle-reference-data","bicycle-reference","bicycle-grip","bicycle-rider","bicycle","yunmi-player"])
 vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),ctx,{filename:f});
const V=ctx.Valley,ref=V.cycleReference,source=ref.data.hand,hand=V.blenderAssets.get("najin_cycle_hand").anchors;
const distance=(a,b)=>Math.hypot(...a.map((v,i)=>v-b[i]));
test("The five individual finger curves meet the authored grip, lever and thumb controls",()=>{
 for(let i=0;i<5;i++){
  const state=source.wrap[i],result=V.cycleGrip.digit(hand.digits[i],state.angles,state.spread);
  assert(distance(result.tip,state.target)<.001);
  for(let j=0;j<3;j++)assert(Math.abs(distance(result.points[j],result.points[j+1])-distance(hand.digits[i].joints[j],hand.digits[i].joints[j+1]))<1e-6);
 }
 for(const [i,state]of [[0,source.brake[0]],[1,source.brake[1]],[4,source.button],[4,source.horn]]){
  const pose=V.cycleGrip.digit(hand.digits[i],state.angles,state.spread);
  assert(distance(pose.tip,state.target)<.0015);
 }
});
test("Thumb button pressure changes only the opposed thumb while four fingers keep holding",()=>{
 const a=V.cycleGrip.palette(hand,1,{side:-1}),b=V.cycleGrip.palette(hand,1,{side:-1,siren:1});
 for(let i=0;i<13*16;i++)assert.equal(a.matrices[i],b.matrices[i]);
 assert(distance(a.pads[4],b.pads[4])>.015);
 const hardware=V.blenderAssets.get("bicycle_frame").anchors;
 const bike={mountAge:10,pushAge:-1,dismountAge:-1,mountSide:1,speed:2,crank:1,motion:{hip:[0,0,0],active:false,standing:0}};
 const f=V.cycleAnatomy.frame(ref.evaluate(bike));
 const thumb=V.point(f.right.handMatrix,b.pads[4]);
 assert(distance(thumb,[-.218,1.060,.298])<.001);
 assert(V.dot(V.minus(f.right.palmContact,f.right.barCenter),f.right.up)>.017);
});
test("Both sides keep the original bone lengths and reachable palm/sole contacts through the whole action",()=>{
 let maxArm=0,maxSole=0;
 const b=new V.bicycle.Bicycle(V.bicycle.definitions());
 for(const side of [-1,1]){
  b.mount(side);
  for(const clip of ["mount","push","dismount"])for(let t=0;t<=ref.data[clip].duration;t+=.02){
   const p=ref.sample(clip,t,side),f=V.cycleAnatomy.frame(p);
   for(const arm of f.arms){
    assert(Math.abs(distance(arm.shoulder,arm.elbow)-.250)<1e-6);
    assert(Math.abs(distance(arm.elbow,arm.wrist)-.195)<1e-6);
    assert(Math.abs(distance(arm.hip,arm.knee)-.392)<1e-6);
    assert(Math.abs(distance(arm.knee,arm.ankle)-.400)<1e-6);
    if(arm.grip>.999)maxArm=Math.max(maxArm,arm.contactError);
    maxSole=Math.max(maxSole,arm.soleError);
   }
  }
  b.dismount();
 }
 assert(maxArm<.004,"palm reach error "+maxArm);assert(maxSole<.008,"sole reach error "+maxSole);
});
test("The native bicycle hand contains the identical mesh weights and authored finger states",()=>{
 const data=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyBicycle/Hand.json"),"utf8"));
 assert.deepEqual(data.wrap,JSON.parse(JSON.stringify(source.wrap)));
 assert.deepEqual(data.brake,JSON.parse(JSON.stringify(source.brake)));
 assert.equal(data.skins[0].count,16);
 assert.equal(Buffer.from(data.skins[0].joints,"base64").length/8,Buffer.from(data.skins[0].weights,"base64").length/16);
 assert(fs.statSync(path.join(root,"blender/najin-cycle-hand.blend")).size>100000);
});


test("The bicycle shaders receive finite body palettes even on a direct mounted first frame",()=>{
 const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})};
 const avatar=new V.Yunmi(renderer);const b=new V.bicycle.Bicycle(V.bicycle.definitions());b.mount();
 const bike={riding:true,sim:b,matrix:()=>V.transform([0,0,0]),steered:p=>p};
 avatar.render({x:0,feet:0,z:0,yaw:0,pitch:0},bike,false);
 assert(Array.from(avatar.skinPalette).every(Number.isFinite));
});
