"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),{V,fixture,recipe}=require('./helpers/rev05-fixture.cjs');
test('relaxed hands face the thighs and keep both thumbs forward through mirrored native frames',()=>{
 const q=fixture(1,{mounted:false,yaw:0});for(const speed of [0,1.5]){q.p.vz=-speed;q.a.update(.1,q.p,q.b,false);const parts=q.render(),root=q.a.root(q.p,null);for(const side of [-1,1]){const h=parts.find(p=>p.handSide===side),palm=V.unit(V.direction(h.matrix,[0,1,0])),inward=V.direction(root,[-side,0,0]),thumb=V.unit(V.direction(h.matrix,[0,0,1])),forward=V.direction(root,[0,0,-1]);assert.ok(V.dot(palm,inward)>.9,'palm faces away from thigh');const longAxis=V.unit(V.direction(h.matrix,[1,0,0])),forwardInPalmPlane=V.unit(V.minus(forward,V.times(longAxis,V.dot(forward,longAxis))));assert.ok(V.dot(thumb,forwardInPalmPlane)>.9,'thumb rolls backward around the forearm');}assert.ok(q.a.maxSegmentError<1e-6);}
});
test('unarmed forearm rolls remain finite and preserve canonical arm segments during acceleration',()=>{
 const q=fixture(1,{mounted:false,yaw:.8});for(let i=0;i<90;i++){q.p.vz=-5.05*i/89;q.a.update(1/60,q.p,q.b,false);q.render();assert.ok(q.a.maxSegmentError<1e-5);for(const k of [3,4,5,6,23,24])assert.ok(Array.from(q.a.bodyMats[k]).every(Number.isFinite));}assert.equal(recipe.skeleton.upperArm,.19252193315838823);
});
