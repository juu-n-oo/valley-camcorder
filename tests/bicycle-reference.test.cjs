"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob,console});
for(const file of ["render","blender-models","yunmi-models","bicycle-hand-model","blender-assets","animation","weapon-hands","bicycle-reference-data","bicycle-reference","bicycle-grip","bicycle-rider","bicycle","yunmi-player","bicycle-world"])
 vm.runInContext(fs.readFileSync(path.join(root,file+".js"),"utf8"),ctx,{filename:file});
const V=vm.runInContext("Valley",ctx),ref=V.cycleReference,{Bicycle,definitions}=V.bicycle;
const make=()=>new Bicycle(definitions());
const advance=(b,t,input={},hz=120)=>{for(let i=0;i<Math.round(t*hz);i++)b.advance(1/hz,input);};
const distance=(a,b)=>Math.hypot(...a.map((v,i)=>v-b[i]));
const ready=(side=1)=>{const b=make();b.mount(side);advance(b,ref.data.mount.duration+.05);return b;};
test("Blender target channels are identical in browser and native resources",()=>{
 const source=JSON.parse(fs.readFileSync(path.join(root,"blender/bicycle-reference-motion.json")));
 const native=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyBicycle/RiderReference.json")));
 assert.deepEqual(native,source);assert.deepEqual(JSON.parse(JSON.stringify(ref.data)),source);
 assert.equal(source.mount.duration,2.65);assert.equal(source.dismount.duration,2.4);
 for(const name of ["mount","push","dismount"]){
  const clip=source[name];assert.equal(clip.keys[0].t,0);assert.equal(clip.keys.at(-1).t,clip.duration);
  for(let t=0;t<=clip.duration;t+=.001){const p=ref.sample(name,t);
   for(const v of [...p.hip,...p.left,...p.right,p.lean,p.grip])assert(Number.isFinite(v));
   assert(p.left[1]>=0&&p.right[1]>=0);assert(p.grip>=0&&p.grip<=1);
  }
 }
});
test("Hands settle before crossing the low frame; ground foot supports the saddle transfer",()=>{
 const grip=ref.sample("mount",1.48),seat=ref.sample("mount",2.65);
 assert.equal(grip.grip,1);assert(grip.right[1]>.4);assert.equal(grip.left[1],0);
 assert.equal(seat.seat,1);assert(Math.abs(seat.hip[0])<.05);
 assert.equal(ref.sample("mount",.72).leftGrip,1);assert.equal(ref.sample("mount",.72).rightGrip,0);
 const rise=ref.sample("dismount",.85),step=ref.sample("dismount",1.2),end=ref.sample("dismount",2.4);
 assert(rise.hip[1]>.88);assert.equal(rise.left[1],0);assert(step.right[1]>.45);assert.equal(step.leftGrip,1);assert(step.rightGrip<1);
 assert.equal(end.left[1],0);assert.equal(end.right[1],0);assert.equal(end.grip,0);
 assert(end.hip[0]>.5);
});
test("Both approach sides mirror hips and exchange support feet",()=>{
 for(const name of ["mount","push","dismount"])for(let t=0;t<=ref.data[name].duration;t+=.015){
  const a=ref.sample(name,t,1),b=ref.sample(name,t,-1);
  assert(distance(b.hip,[-a.hip[0],a.hip[1],a.hip[2]])<1e-10);
  assert(distance(b.left,[-a.right[0],a.right[1],a.right[2]])<1e-10);
  assert(distance(b.right,[-a.left[0],a.left[1],a.left[2]])<1e-10);
 }
});
test("Mount begins at the actual approach position and joins the seated pose continuously",()=>{
 for(const side of [-1,1])for(const phase of [0,.9,3.4]){
  const b=make();b.crank=phase;b.mount(side,[side*.81,.02,.16]);assert.equal(b.motion.phase,phase);
  assert(distance(b.riderPose().hip,[side*.81,.918,.16])<1e-10);
  b.mountAge=ref.data.mount.duration-.00001;const last=b.riderPose();b.mountAge=ref.data.mount.duration;
  assert(distance(last.hip,b.riderPose().hip)<.0001);assert(distance(last.left,b.riderPose().left)<.0001);
  assert(distance(last.right,b.riderPose().right)<.0001);
 }
});
test("Shoe soles stay on moving pedals, with small hip sway and an upright torso",()=>{
 const b=ready();b.speed=2;b.pushAge=2;
 for(let a=0;a<Math.PI*4;a+=.03){
  b.crank=a;const p=b.riderPose();
  for(const [s,f] of [[1,p.left],[-1,p.right]]){
   const target=[s*.114,.288-s*.125*Math.cos(a)+.013,-.105-s*.125*Math.sin(a)];
   const pitch=s>0?p.leftPitch:p.rightPitch;
   const actual=V.plus(f,V.direction(V.transform([0,0,0],-pitch),ref.data.riding.pedalContact));
   assert(distance(actual,target)<1e-8);
  }
  assert(Math.abs(p.hip[0])<=.0041);assert(p.lean<.35);
 }
});
test("Push-off joins the actual crank phase from either support foot",()=>{
 for(const side of [-1,1])for(const phase of [0,1.9,4.2]){
  const b=ready(side);b.speed=2;b.crank=phase;b.pushAge=ref.data.push.duration-.000001;const before=b.riderPose();
  b.pushAge=ref.data.push.duration;const after=b.riderPose();
  for(const key of ["hip","left","right"])assert(distance(before[key],after[key])<.0001);
 }
});
test("Dismount starts continuously from any crank angle and either selected exit side",()=>{
 for(const side of [-1,1])for(const exit of [-1,1])for(const a of [.1,1.4,3.5,5.8]){
  const b=ready(side);b.crank=a;b.speed=.2;b.pushAge=2;const start=b.riderPose();
  b.beginDismount(exit);const next=b.riderPose();
  for(const key of ["hip","left","right"])assert(distance(start[key],next[key])<1e-10);
  advance(b,ref.data.dismount.duration+.05,{forward:true,sprint:true,turn:1});
  const end=b.riderPose();assert.equal(end.mode,"dismount");assert.equal(end.grip,0);
  assert(Math.abs(b.speed)<.02);assert(distance(end.hip,[exit*.54,.898,0])<1e-9);
 }
});
test("Transition timing is display-rate independent and frozen by zero elapsed time",()=>{
 const states=[30,60,120].map(hz=>{
  const b=ready();b.beginDismount(1);advance(b,.6,{},hz);const p=b.riderPose();
  const age=b.dismountAge;for(let i=0;i<20;i++)b.advance(0,{forward:true});assert.equal(b.dismountAge,age);
  return JSON.parse(JSON.stringify(p));
 });
 for(const p of states.slice(1))for(const key of ["hip","left","right"])assert(distance(p[key],states[0][key])<1e-9);
 const b=ready();b.beginDismount(1);b.eject(4,"test");assert(!b.mounted);assert.equal(b.dismountAge,-1);
});
const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin,count:shape.indices.length})};
const player=()=>({x:.72,z:0,feet:0,viewBase:0,eyeHeight:1.43,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,prone:false,swim:{active:false,diving:false}});
test("Yunmi's left and right soles follow the corresponding pedal without crossed legs",()=>{
 const b=ready(),bike={riding:true,sim:b,matrix:()=>V.transform([0,0,0]),steered:p=>p};
 const y=new V.Yunmi(renderer);y.thirdPerson=true;
 for(const a of [0,1.5,3,4.5]){
  b.crank=a;b.speed=2;b.pushAge=2;const parts=y.render(player(),bike,false);
  const shoes=parts.filter(p=>y.models.shoe.includes(p.mesh));
  const contacts=shoes.map(s=>V.point(s.matrix,[0,0,0]));
  assert(distance(contacts[0],b.riderPose().left)<1e-6);assert(distance(contacts[1],b.riderPose().right)<1e-6);
  for(const p of parts)assert(p.matrix.every(Number.isFinite));
 }
});
test("World F starts the exit, preserves rider ownership, then releases to a valid standing capsule",()=>{
 let clear=true;V.world={height:()=>0};V.roadview={floor:()=>({top:0}),walkable:()=>clear};
 const bike=Object.create(V.bicycle.World.prototype);
 bike.sim=make();bike.sirens=[];bike.world={road:{}};bike.exit=null;
 const p=player();assert(bike.mount(p));advance(bike.sim,ref.data.mount.duration+.05);
 const before=[p.x,p.feet,p.z];assert(bike.dismount(p));assert(bike.riding);assert(bike.sim.dismountAge===0);
 assert.deepEqual([p.x,p.feet,p.z],before);advance(bike.sim,ref.data.dismount.duration+.01);bike.finishDismount(p);
 assert(!bike.riding);assert.equal(p.eyeHeight,1.51);assert(Math.abs(p.x-.54)<1e-6);assert(!p.holstered);
 assert(bike.mount(p));advance(bike.sim,ref.data.mount.duration+.05);clear=false;assert(!bike.dismount(p));assert.equal(bike.sim.dismountAge,-1);
 clear=true;assert(bike.dismount(p));clear=false;bike.finishDismount(p);assert(bike.riding);assert.equal(bike.sim.dismountAge,-1);
});
