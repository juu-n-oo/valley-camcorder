"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),{V,ctx,fixture,root}=require('./helpers/rev05-fixture.cjs');
vm.runInContext(fs.readFileSync(root+'/camera06.js','utf8'),ctx);
test('fall owns third person through ground recovery and returns to first only after stable standing',()=>{
 const q=fixture(1,{mounted:false}),view=V.view06;q.a.thirdPerson=false;
 q.b.ragdoll={canonical:true,done:false,getup:null};view.tick(q.a,q.b,q.p,.1);assert.equal(q.a.cameraState06,'FallingThirdPerson');assert.equal(q.a.thirdPerson,true);
 q.a.thirdPerson=false;q.b.ragdoll.getup={age:1};view.tick(q.a,q.b,q.p,.4);assert.equal(q.a.cameraState06,'GroundRecoveryThirdPerson');assert.equal(q.a.thirdPerson,true);
 q.b.ragdoll.done=true;view.tick(q.a,q.b,q.p,.1);assert.equal(q.a.thirdPerson,true);view.tick(q.a,q.b,q.p,.2);assert.equal(q.a.thirdPerson,false);assert.equal(q.a.cameraState06,'WalkingFirstPerson');
});
test('a fresh F mount always starts first person and later user third-person choice persists',()=>{
 const q=fixture(1,{mounted:false});q.a.thirdPerson=true;assert.ok(q.b.mount(q.p));assert.equal(q.a.thirdPerson,false);assert.equal(q.a.cameraState06,'MountingFirstPerson');
 q.b.sim.mountAge=4;q.a.thirdPerson=true;V.view06.tick(q.a,q.b,q.p,.1);assert.equal(q.a.cameraState06,'RidingThirdPerson');assert.equal(q.a.thirdPerson,true);
});
