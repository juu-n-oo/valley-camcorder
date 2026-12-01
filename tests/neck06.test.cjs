"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),{V,fixture}=require('./helpers/rev05-fixture.cjs'),length=a=>Math.hypot(...a);
test('native head and neck split bounded gaze while keeping the neck-to-head segment length',()=>{
 const q=fixture(1,{mounted:false});for(const pitch of [-1.5,-.6,0,.6,1.4]){q.p.pitch=pitch;q.a.update(.02,q.p,q.b,false);q.render();const a=q.a.neckAngles06;assert.ok(a[0]>=-.95001&&a[0]<=1.10001);const delta=V.minus(Array.from(q.a.bodyMats[2].slice(12,15)),Array.from(q.a.bodyMats[16].slice(12,15)));assert.ok(Math.abs(length(delta)-.082846679)<.0001);assert.ok(q.a.bodyMats.every(m=>Array.from(m).every(Number.isFinite)));}
});
test('extreme bicycle look stays bounded without changing either grip and rear view does not turn the head',()=>{
 const q=fixture(1);q.advance(4.1);for(const yaw of [-Math.PI,0,Math.PI])for(const pitch of [-1.5,1.4])for(const steer of [-.61,.61]){q.s.headYaw=yaw;q.s.steer=steer;q.p.pitch=pitch;delete q.b.__frameKey;q.render();const f=q.b.riderFrame(),a=f.pose.neckAngles06;assert.ok(Math.abs(a[1])<=1.20001);assert.ok(a[0]>=-1.10001&&a[0]<=.95001);for(const arm of f.arms)assert.ok(arm.contactError<.0002);const before=Array.from(f.headMatrix);q.b.rearHeld=true;q.b.camera(q.p,1.5);assert.deepEqual(Array.from(q.b.riderFrame().headMatrix),before);q.b.rearHeld=false;}
});
test('ragdoll head orientation is bounded relative to the existing chest while joint positions are retained',()=>{
 const m=Array.from({length:32},()=>V.transform([0,0,0]));m[1]=V.transform([0,.6,0],.4,.3);m[2]=V.multiply(m[1],V.transform([0,.22,0],1.4,2.7,.8));m[16]=V.multiply(m[1],V.transform([0,.14,0]));const pos=Array.from(m[2].slice(12,15));V.neck06.limit(m);const a=V.neck06.angles(V.multiply(V.animation.inverse(m[1]),m[2]));assert.ok(Math.abs(a[1])<=1.20001);assert.ok(a[0]<=1.10001&&a[0]>=-.95001);assert.deepEqual(Array.from(m[2].slice(12,15)),pos);
});
