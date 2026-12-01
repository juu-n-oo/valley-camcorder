"use strict";
const test=require("node:test"),assert=require("node:assert/strict");
const {V,fixture,dist}=require("./helpers/rev05-fixture.cjs");
const angle=(a,b)=>Math.acos(V.clamp(V.dot(a.forward,b.forward),-1,1));
test("F joins the canonical standing eyes and free gaze from both sides",()=>{
 for(const side of [-1,1])for(const yaw of [1.7,2.78,4.0]){
  const x=fixture(side,{yaw,pitch:.17}),c=x.b.camera(x.p,1.5);
  assert(dist(c.at,x.before.at)<.0003,"eye jumps at mount");
  assert(angle(c,x.before)<.0003,"gaze jumps at mount");
  assert(Math.abs(c.frustum[1]-x.before.frustum[1])<1e-7);
  assert(dist(c.at,x.b.riderEye())<1e-7);
 }
});
test("mount and exit keep the eye path continuous through the native head",()=>{
 for(const side of [-1,1]){
  const x=fixture(side,{yaw:2.78,pitch:.17});let prev=x.b.camera(x.p,1.5),largest=0;
  for(let i=0;i<480;i++){x.step(1/120);const c=x.b.camera(x.p,1.5);largest=Math.max(largest,dist(c.at,prev.at));prev=c;}
  assert(x.b.dismount(x.p));
  for(let i=0;i<480&&x.b.riding;i++){x.step(1/120);if(x.b.riding){const c=x.b.camera(x.p,1.5);largest=Math.max(largest,dist(c.at,prev.at));prev=c;}}
  assert(!x.b.riding);const end=V.bicycleRev04.walkingCamera(x.a,x.p,x.b,1.5);
  assert(dist(end.at,prev.at)<.001,"physical eye jumps when walking resumes");
  assert(largest<.03,"eye teleports within an authored transition");
  assert.equal(x.p.eyeHeight,1.480553907);
 }
});
test("neck look changes the physical eye and gaze while gripping hands remain on the bar",()=>{
 const x=fixture();x.s.mountAge=4;x.s.steer=.4;x.render();
 const before=x.b.camera(x.p,1.5),hands=x.b.riderFrame().arms.map(a=>Array.from(a.handMatrix));
 x.s.headYaw=1.1;x.p.pitch=-.55;x.render();const after=x.b.camera(x.p,1.5),f=x.b.riderFrame();
 assert(angle(before,after)>.8);assert(dist(before.at,after.at)>.02&&dist(before.at,after.at)<.4);
 f.arms.forEach((a,i)=>{assert.deepEqual(Array.from(a.handMatrix),hands[i]);assert(a.contactError<.0002);});
 assert(Math.abs(f.pose.head[1])<=1.25);assert(dist(after.at,x.b.riderEye())<1e-7);
});
test("cycling renders exactly one original skinned hand per side without legacy overlay hands",()=>{
 const x=fixture();x.s.mountAge=4;const parts=x.render(),hands=parts.filter(p=>p.handSide!==undefined);
 assert.equal(hands.length,x.a.hand.skin.length*2);assert.deepEqual([...new Set(hands.map(h=>h.handSide))].sort(),[-1,1]);
 assert.equal(x.b.hands().length,0);
 for(const h of hands){assert(x.a.hand.skin.includes(h.mesh));assert.equal(h.palette.length,16*16);assert(Array.from(h.palette).every(Number.isFinite));}
 for(const a of x.b.riderFrame().arms)assert(a.contactError<.0002);
});
test("physical eyes and pedal targets are display-rate independent and pause does not advance them",()=>{
 const rows=[30,60,120].map(hz=>{const x=fixture();x.advance(4,new Set(),hz);x.advance(.8,new Set(["KeyW"]),hz);const before=x.b.camera(x.p,1.5),crank=x.s.crank,time=x.s.time;x.step(0);assert.equal(x.s.time,time);assert.equal(x.s.crank,crank);assert(dist(before.at,x.b.camera(x.p,1.5).at)<1e-8);return [...before.at,...x.b.riderFrame().left.shoe,...x.b.riderFrame().right.shoe];});
 for(const row of rows.slice(1))row.forEach((v,i)=>assert(Math.abs(v-rows[0][i])<1e-6));
});
