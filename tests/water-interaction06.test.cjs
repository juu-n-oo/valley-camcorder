"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),{V,ctx,root,renderer,fixture,dist}=require('./helpers/rev05-fixture.cjs');
for(const n of ['camera06','bicycle-water06','water-runtime06','water-body06'])vm.runInContext(fs.readFileSync(root+'/'+n+'.js','utf8'),ctx,{filename:n+'.js'});
function setup(depth=2,mounted=true){
 const y=-depth,vertices=Float32Array.from([-20,y,-20,0,1,0,0,0,1,1,1,20,y,-20,0,1,0,0,0,1,1,1,20,y,20,0,1,0,0,0,1,1,1,-20,y,20,0,1,0,0,0,1,1,1]),floor=renderer.mesh({vertices,indices:Uint32Array.from([0,2,1,0,3,2])});
 V.world.height=()=>y;V.world.waterLevel=()=>0;V.world.wetAt=()=>true;V.world.walkFloor=()=>y;
 const x=fixture(1,{mounted});x.b.world={...x.b.world,solid:[floor]};x.b.contact=null;x.s.mountAge=4;
 Object.assign(x.s,{x:0,y:mounted?-1.35:-.8,z:0,yaw:0,speed:0});Object.assign(x.p,{x:0,feet:-.64,ground:y,z:0,grounded:false,wet:true});
 Object.assign(x.p.swim,{active:!mounted,amount:Number(!mounted),phase:0,power:0,depth:0,targetDepth:0,vertical:0,diving:false});
 const w=V.bicycleWater06.attach(x.b);V.waterRuntime06.activate(x.b,w,V.transform([x.s.x,x.s.y,x.s.z]));return{...x,w};
}
test('deep-water riding disables propulsion while both native hands and original bone lengths remain valid',()=>{
 const x=setup(),keys=new Set(['KeyW']);x.advance(5,keys);assert(x.w.deep);assert(x.w.lift>.12);assert.equal(x.s.driveForce,0);assert.equal(x.w.stats.maxDriveWhileDisabled,0);assert(x.w.lift<.241);
 const f=x.b.riderFrame();assert(f.arms.every(a=>a.contactError<1e-5&&a.reachError<1e-5));assert(x.a.maxSegmentError<1e-6);
});
test('F detaches the rider through a continuous hip path, retains bicycle motion and returns to native swimming',()=>{
 const x=setup();x.advance(4);assert.equal(V.waterRuntime06.handleKey(x.b,x.p,'KeyF').action,'dismount');let previous=V.point(x.b.riderRootMatrix(),x.b.riderFrame().hip),maximum=0;
 for(let i=0;i<150;i++){x.step(1/120);const hip=x.b.riding?V.point(x.b.riderRootMatrix(),x.b.riderFrame().hip):V.point(x.a.root(x.p,x.b),Array.from(x.a.bodyMats[0].slice(12,15)));maximum=Math.max(maximum,dist(hip,previous));previous=hip;}
 assert(!x.b.riding&&x.p.swim.active);assert.equal(x.w.body.mass,V.bicycleWater06.parameters.bikeMass);assert(maximum<.025,'dismount changed the pelvis discontinuously');assert(x.a.waterEyeError06<1e-5);
});
test('a deep-water F press cannot create a pending ground mount or re-enable pedaling',()=>{
 const x=setup(.9,false);x.p.swim.active=false;Object.assign(x.p,{x:.3,z:0,feet:-.9});const action=V.waterRuntime06.handleKey(x.b,x.p,'KeyF');assert(action.handled&&action.message.includes('TOO DEEP'));assert(!x.w.pendingMount);assert(!x.b.riding);assert(x.w.active);
});
test('tow reach correction changes position without injecting a correction velocity into the spring',()=>{
 const x=setup(),r=V.waterRuntime06,g=r.gripFrame(x.b,-1),prior=x.a.shoulderWorld;x.w.tow={side:-1,age:1,local:[0,0,0],tension:0,force:[0,0,0],unreachableAge:0};x.p.tow06={side:-1,amount:1,tension:0};x.p.vx=x.p.vz=0;
 x.a.shoulderWorld=()=>V.plus(g.wrist,[.45,0,0]);try{r.constrainTow(x.b,x.w,x.p,.02);assert.equal(x.p.vx,0);assert.equal(x.p.vz,0);assert(x.w.stats.maxPlayerConstraintCorrection>0&&x.w.stats.maxPlayerConstraintCorrection<=.07);}finally{x.a.shoulderWorld=prior;}
});
test('E release preserves independent bicycle linear and angular velocity',()=>{
 const x=setup();x.w.tow={side:-1,age:1,local:[0,0,0],tension:0,force:[0,0,0],unreachableAge:0};x.p.tow06={side:-1,amount:1,tension:0};x.w.body.velocity=[.2,.1,-.3];x.w.body.angular=[.2,-.1,.3];const v=x.w.body.velocity.slice(),w=x.w.body.angular.slice();assert.equal(V.waterRuntime06.handleKey(x.b,x.p,'KeyE').action,'release');assert.deepEqual(x.w.body.velocity,v);assert.deepEqual(x.w.body.angular,w);assert(!x.p.tow06&&!x.w.tow);
});

test("shallow recovery retains a real handhold, aligns through forces and mounts within a 6 mm handoff bound",()=>{
 const x=setup(.35,false),b=x.b,p=x.p,a=x.a,w=x.w;V.waterRuntime06.activate(b,w,V.transform([0,-.35,0],.10,0,.55));for(let i=0;i<180;i++)V.bicycleWater06.advance(b,w,1/120,new Set());const g=V.waterRuntime06.gripFrame(b,-1);Object.assign(p,{x:g.wrist[0]+.14,z:g.wrist[2],feet:-.35,viewBase:-.35,ground:-.35,yaw:-Math.PI/2,grounded:true,wet:true});p.swim.active=false;p.swim.amount=0;a.update(0,p,b,false);x.render();assert.equal(V.waterRuntime06.handleKey(b,p,"KeyF").action,"recover");let maximumReach=0;for(let i=0;i<1800;i++){x.step(1/120);if(p.tow06?.amount>.99){const h=V.waterRuntime06.gripFrame(b,p.tow06.side);maximumReach=Math.max(maximumReach,dist(h.wrist,a.shoulderWorld(p.tow06.side)));}if(!w.active&&b.riding)break;}assert(!w.active&&b.riding);assert(w.stats.handoffMaximumPointShift<=V.bicycleWater06.parameters.handoffTolerance);assert.equal(w.stats.handoffXZShift,0);assert(maximumReach<V.bicycleWater06.parameters.maximumReach+.0125,"recovery hand exceeded the native arm reach");
});
