"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs'),{V,ctx,root,fixture,dist}=require('./helpers/rev05-fixture.cjs');
for(const n of ['launcher','rifle','hand-contact06'])vm.runInContext(fs.readFileSync(root+'/'+n+'.js','utf8'),ctx);
test('native reload hands retain their size, chirality and anchored palm under weapon display scale',()=>{
 const q=fixture(1,{mounted:false}),h=q.a.hand;
 for(const side of [-1,1])for(const scale of [.35,.6,1]){const m=V.transform([.2,.3,-.6],.3,-.2,.1,scale),p=V.point(m,h.anchors.palm),fit=V.handContact06.frame(m,h,side);assert.ok(dist(p,V.point(fit,h.anchors.palm))<1e-6);for(const i of [0,4,8])assert.ok(Math.abs(Math.hypot(...fit.slice(i,i+3))-1)<1e-6);assert.ok(Math.abs(V.dot(V.cross(fit.slice(0,3),fit.slice(4,7)),fit.slice(8,11))-side)<1e-6);}
});
test('rifle miniature remains held through alignment and seating instead of releasing before the port',()=>{
 for(const t of [.36,.42,.6,.79]){const c={phase:'insert',time:t,slot:0,beltLoading:true,batch:[0],next:0},s=V.rifle.service(c);assert.equal(s.car.grip,1);}
});
