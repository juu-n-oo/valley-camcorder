"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),c=vm.createContext({atob});
for(const file of ["render","blender-models","yunmi-models","blender-assets","weapon-hands"])
 vm.runInContext(fs.readFileSync(path.join(root,file+".js"),"utf8"),c,{filename:file});
const V=vm.runInContext("Valley",c),hand=V.weaponHands.make({mesh:(shape,material)=>({shape,material})});
const pose=(name,amount=1,more={})=>V.weaponHands.palette(hand,0,{acting:{name,amount},...more});
const distance=(a,b)=>Math.hypot(...a.map((x,i)=>x-b[i]));
test("a drawing fist folds all four finger tips while a finger gun leaves only its index extended",()=>{
 const opened=pose("open_palm"),fist=pose("fist"),gun=pose("finger_gun");
 for(let i=0;i<4;i++){
  const root=hand.digits[i].root;
  assert.ok(distance(fist.pads[i],root)<distance(opened.pads[i],root)*.80,"fist phalanges fold around their own knuckles");
  if(i===0)assert.ok(distance(gun.pads[i],root)>distance(opened.pads[i],root)*.92,"pointing index stays extended");
  else assert.ok(distance(gun.pads[i],root)<distance(gun.pads[0],hand.digits[0].root)*.80,"only the index is pointing");
 }
 assert.ok(distance(gun.pads[4],fist.pads[4])>.015,"thumb opposition is independent of the four curls");
});
test("the surprised palm fans outward and a covered laugh keeps the four fingers close together",()=>{
 const open=pose("open_palm"),splay=pose("splayed"),cover=pose("cover_mouth");
 const span=a=>a.pads[3][2]-a.pads[0][2];
 assert.ok(span(splay)>span(open)+.010,"the fan opens outward, not toward the middle finger");
 assert.ok(span(cover)<span(splay)-.014,"mouth-covering fingers read as one soft grouped silhouette");
 for(const result of [open,splay,cover])for(const p of result.pads)assert.ok(p.every(Number.isFinite));
});
test("acting blends are continuous and physical grips and trigger contacts retain priority",()=>{
 const base=V.weaponHands.palette(hand,.3),zero=V.weaponHands.palette(hand,.3,{acting:{name:"fist",amount:0}});
 const near=(a,b)=>assert.ok(Math.max(...a.map((v,i)=>Math.abs(v-b[i])))<1e-7);
 near(base.matrices,zero.matrices);
 const a=pose("fist",0),b=pose("fist",.5),d=pose("fist",1);
 assert.ok(distance(a.pads[0],b.pads[0])>.005&&distance(b.pads[0],d.pads[0])>.005);
 for(const option of [{trigger:.7},{targets:base.pads}]){
  const physical=V.weaponHands.palette(hand,.3,option);
  const acting=V.weaponHands.palette(hand,.3,{...option,acting:{name:"fist",amount:1}});
  near(physical.matrices,acting.matrices);
 }
});
