"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob,console});
for(const file of ["render","blender-models","yunmi-models","bicycle-hand-model","blender-assets","animation","weapon-hands","first-person","bicycle-reference-data","bicycle-reference","bicycle-grip","bicycle","bicycle-rider","bicycle-world"])
 vm.runInContext(fs.readFileSync(path.join(root,file+".js"),"utf8"),ctx,{filename:file});
const V=vm.runInContext("Valley",ctx),data=V.cycleReference.data;
const distance=(a,b)=>Math.hypot(...a.map((v,i)=>v-b[i]));
const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})};
const player=side=>({x:side*.76,z:.12,feet:.02,viewBase:.02,ground:.02,eyeHeight:1.51,
 yaw:2.78,pitch:.17,holstered:false,vx:0,vy:0,vz:0,prone:false});
function fixture(side=1){
 const bike=Object.create(V.bicycle.World.prototype);bike.sim=new V.bicycle.Bicycle({});
 bike.sirens=[];bike.world={road:{}};bike.exit=null;bike.hornHeld=false;
 const p=player(side);assert(bike.mount(p));return {bike,p,b:bike.sim};
}
function advance(b,time,hz=120){for(let i=0;i<Math.round(time*hz);i++)b.advance(1/hz,{},{});}
V.world={height:()=>0};V.roadview={floor:()=>({top:0}),walkable:()=>true};

test("F preserves the standing eye and free gaze at the first mount frame",()=>{
 for(const side of [-1,1]){
  const p0=player(side),{bike,p,b}=fixture(side),eye=[p0.x,p0.viewBase+p0.eyeHeight,p0.z];
  assert.equal(p.pitch,p0.pitch);assert.equal(p.yaw,p0.yaw);
  assert(distance(bike.riderEye(p),eye)<1e-8);
  const before=V.camera(eye,p0.yaw,p0.pitch,57,1),after=bike.camera(p,1);
  assert(distance(before.at,after.at)<1e-8);assert(distance(before.forward,after.forward)<1e-6);
  assert(Math.abs(Math.atan2(Math.sin(Math.PI-b.yaw+b.headYaw-p.yaw),Math.cos(Math.PI-b.yaw+b.headYaw-p.yaw)))<1e-8);
 }
});
test("Both mount and exit keep the physical eye continuous through the final standing frame",()=>{
 for(const side of [-1,1]){
  const {bike,p,b}=fixture(side);let previous=bike.riderEye(p),largest=0;
  for(let i=0;i<=Math.ceil(data.mount.duration*120);i++){
   b.mountAge=Math.min(data.mount.duration,i/120);
   const eye=bike.riderEye(p);largest=Math.max(largest,distance(previous,eye));previous=eye;
   assert(eye.every(Number.isFinite));
  }
  assert(largest<.025,"mount moves the eye smoothly, peak frame displacement "+largest);
  b.mountAge=data.mount.duration+.1;b.speed=0;b.pushAge=-1;
  assert(bike.dismount(p));previous=bike.riderEye(p);largest=0;
  for(let i=0;i<=Math.ceil(data.dismount.duration*120);i++){
   b.dismountAge=Math.min(data.dismount.duration,i/120);
   const eye=bike.riderEye(p);largest=Math.max(largest,distance(previous,eye));previous=eye;
  }
  assert(largest<.025,"exit moves the eye smoothly, peak frame displacement "+largest);
  const standing=V.plus(bike.exit.at,[0,1.51,0]);assert(distance(previous,standing)<1e-7);
  bike.finishDismount(p);assert(!bike.riding);
  assert(distance([p.x,p.viewBase+p.eyeHeight,p.z],standing)<1e-7);
 }
});
test("Looking around changes the view while both handlebar hands remain fixed in the world",()=>{
 const {bike,p,b}=fixture();b.mountAge=data.mount.duration+.1;b.speed=1;b.pushAge=data.push.duration+.1;b.crank=1.1;b.steer=.24;
 const toy={weaponSupport:V.weaponHands.make(renderer,null)},baseline=bike.hands(toy,1),eye=bike.riderEye(p);
 for(const [yaw,pitch]of [[-Math.PI/2,-.9],[0,.4],[Math.PI/2,-.25]]){
  p.yaw=yaw;p.pitch=pitch;const cam=bike.camera(p,1),parts=bike.hands(toy,1);
  assert(distance(cam.at,eye)<1e-8);assert.equal(parts.length,baseline.length);
  for(let i=0;i<parts.length;i++)for(let j=0;j<16;j++)assert(Math.abs(parts[i].matrix[j]-baseline[i].matrix[j])<1e-7);
 }
});
test("The first-person bicycle draws only shared anatomical hands, with exact wrist and palm contact frames",()=>{
 const {bike,b}=fixture();b.mountAge=data.mount.duration+.1;b.speed=1;b.pushAge=data.push.duration+.1;
 const hand=V.weaponHands.make(renderer,null),toy={weaponSupport:hand};
 for(const crank of [0,.8,1.6,2.4,4.8])for(const steer of [-.35,0,.35]){
  b.crank=crank;b.steer=steer;const frame=bike.riderFrame(),parts=bike.hands(toy,1),m=bike.matrix();
  assert(parts.every(p=>hand.skin.includes(p.mesh)&&p.palette?.length===16*16&&!p.effect?.sleeve));
  for(const arm of [frame.left,frame.right]){
   const part=parts.find(p=>p.handSide===-arm.side);assert(part);
   const wrist=V.point(part.matrix,hand.anchors.wrist),surface=V.point(part.matrix,V.blenderAssets.get("bicycle_frame").anchors.palm_contact);
   assert(distance(wrist,V.point(m,arm.wrist))<1e-6);
   assert(distance(surface,V.point(m,arm.palmContact))<1e-6);
   assert(distance(surface,V.point(m,arm.contact))<.000001);
  }
 }
});
test("The rider eye is frame-rate independent and does not continue moving while paused",()=>{
 const eyes=[30,60,120].map(hz=>{
  const {bike,p,b}=fixture();advance(b,1.8,hz);const eye=bike.riderEye(p),age=b.mountAge;
  for(let i=0;i<20;i++)b.advance(0,{forward:true},{});
  assert.equal(b.mountAge,age);assert(distance(eye,bike.riderEye(p))<1e-10);return eye;
 });
 for(const eye of eyes.slice(1))assert(distance(eyes[0],eye)<1e-7);
});
