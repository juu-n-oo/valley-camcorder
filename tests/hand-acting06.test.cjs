"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),{V,fixture}=require('./helpers/rev05-fixture.cjs');
test('fast-running fingers curl toward the canonical palm while the thumb remains outside the four digits',()=>{
 const q=fixture(1,{mounted:false}),open=V.handActing06.palette(q.a.hand,0),fist=V.handActing06.palette(q.a.hand,1);
 for(let i=0;i<4;i++){assert.ok(fist.pads[i][0]<open.pads[i][0]-.04,'finger did not close');assert.ok(fist.pads[i][1]>.015,'finger pad entered the palm plane');for(const a of fist.joints[i].angles)assert.ok(a>0&&a<1.6);}assert.ok(fist.pads[4][1]>Math.max(...fist.pads.slice(0,4).map(x=>x[1]))+.02,'thumb folded inside the fist');
});
test('speed-dependent hand poses change continuously and reuse steady-state joint palettes',()=>{
 const q=fixture(1,{mounted:false});let prev=V.handActing06.palette(q.a.hand,0);for(let i=1;i<=100;i++){const pose=V.handActing06.palette(q.a.hand,i/100);for(let d=0;d<5;d++)for(let j=0;j<3;j++)assert.ok(Math.abs(pose.joints[d].angles[j]-prev.joints[d].angles[j])<.025);prev=pose;}assert.equal(V.handActing06.palette(q.a.hand,1),prev);
});
