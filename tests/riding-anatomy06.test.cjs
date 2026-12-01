"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),{V,fixture,recipe}=require('./helpers/rev05-fixture.cjs');
test('steered rider preserves the native spine and clavicle chain with both hands on the grips',()=>{
 const q=fixture(1);q.advance(4.1);const length=(a,b)=>Math.hypot(...V.minus(a,b)),r=recipe.rig;
 for(const steer of [-.61,-.4,0,.4,.61])for(const crank of [0,Math.PI/2,Math.PI,1.5*Math.PI]){q.s.steer=steer;q.s.crank=crank;q.render();const f=q.b.riderFrame();for(const [a,b,ra,rb]of [[f.hip,Array.from(f.spineMatrix.slice(12,15)),0,15],[Array.from(f.spineMatrix.slice(12,15)),Array.from(f.chestMatrix.slice(12,15)),15,1]])assert.ok(Math.abs(length(a,b)-length(r[ra].at,r[rb].at))<1e-6);
  for(const a of f.arms){assert.ok(a.contactError<.0002);assert.ok(Math.abs(length(a.clavicle,a.shoulder)-length(a.clavicle,a.originalShoulder))<1e-6);assert.ok(a.elbow[1]<a.shoulder[1]-.04,'elbow lifted above natural support');assert.ok(q.a.maxSegmentError<1e-5);}
 }
});
