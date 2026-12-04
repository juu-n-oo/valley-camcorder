"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),vm=require("node:vm"),crypto=require("node:crypto");
const {V,ctx,root,fixture,renderer}=require("./helpers/rev05-fixture.cjs");
for(const name of["eye-surface15-models","face06","eye-surface15"])
 vm.runInContext(fs.readFileSync(root+"/"+name+".js","utf8"),ctx,{filename:name+".js"});
const digest=a=>crypto.createHash("sha256").update(Buffer.from(a.buffer,a.byteOffset,a.byteLength)).digest("hex");
test("R19 eye, face skin and expression lines bind rigidly to the original head joint",()=>{
 for(const name of["najin_eye15_left","najin_eye15_right","najin_face_skin19","najin_face_lines19"]){
  const m=V.blenderAssets.get(name);assert.equal(m.jointCount,32);
  for(const p of m.parts){assert.equal(p.shape.vertices.length/11*4,p.joints.length);
   for(let i=0;i<p.joints.length;i+=4){assert.equal(p.joints[i],2);assert.equal(p.weights[i],1);assert.equal(p.weights[i+1]+p.weights[i+2]+p.weights[i+3],0);}
   for(const n of p.shape.vertices)assert.ok(Number.isFinite(n));
  }
 }
 assert.equal(V.blenderAssets.get("najin_head").parts[0].shape.vertices.length/11,182512);
});
test("official-style eye proportions and compact smile keep fixed head-space anchors",()=>{
 const a=V.face19.landmarks;
 assert.ok(a.innerX*2>.045&&a.innerX*2<.055);
 assert.ok((a.outerX-a.innerX)/(.160*2)>.32&&(a.outerX-a.innerX)/(.160*2)<.35);
 assert.ok(a.topOuterY>a.topInnerY+.02);
 assert.ok(a.mouthUpperY<a.lowerInnerY-.025);
 assert.ok(a.mouthWidth>.040&&a.mouthWidth<.048);
 assert.ok(a.pupilRadius*2<(a.outerX-a.innerX)*.3);
 const left=V.blenderAssets.get("najin_eye15_left"),right=V.blenderAssets.get("najin_eye15_right");
 const l=left.parts[0].shape.vertices,r=right.parts[0].shape.vertices;assert.equal(l.length,r.length);
 for(let i=0;i<l.length;i+=11){assert.ok(Math.abs(l[i]+r[i])<1e-7);assert.ok(Math.abs(l[i+1]-r[i+1])<1e-7);assert.ok(Math.abs(l[i+2]-r[i+2])<1e-7);}
});
test("blink/gaze leave neutral face geometry and mouth unchanged through the full animation range",()=>{
 const f=fixture(1,{mounted:false});f.a.thirdPerson=true;f.b.renderer=renderer;/* The CPU fixture omits the GPU attribute upload that marks these meshes. */for(const mesh of f.a.models.head)mesh.face06=true;const names=["najin_head","najin_face_skin19","najin_face_lines19","najin_eye15_left","najin_eye15_right"];
 const before=names.map(n=>digest(V.blenderAssets.get(n).parts[0].shape.vertices));
 for(const blink of[0,.1,.25,.5,.75,.9,1])for(const gaze of[[-1,-1],[0,0],[1,1]]){
  V.face06.override={blink,gaze};const parts=f.render(),head=parts.find(x=>x.mesh.face06),eyes=parts.filter(x=>x.effect?.eyeSurface15);
  assert.equal(eyes.length,2);assert.equal(f.a.faceSkin19.length,1);assert.equal(f.a.faceLines19.length,1);
  assert.equal(head.effect.faceMorph.blink,0);assert.deepEqual(Array.from(head.effect.faceMorph.gaze),[0,0]);
  for(const eye of eyes){assert.strictEqual(eye.matrix,head.matrix);assert.strictEqual(eye.palette,head.palette);}
 }
 delete V.face06.override;assert.deepEqual(names.map(n=>digest(V.blenderAssets.get(n).parts[0].shape.vertices)),before);
});
test("closed lids have zero aperture and gaze offsets stay within the original FBX control travel",()=>{
 for(let u=0;u<=1;u+=.025){let previous=1;for(let b=0;b<=1.0001;b+=.025){const a=V.face19.aperture(b,u);const gap=a.top-a.bottom;assert.ok(gap<=previous+1e-8&&gap>=-1e-8);previous=gap;}const closed=V.face19.aperture(1,u);assert.ok(Math.abs(closed.top-closed.bottom)<1e-8);}
 for(const g of[[Infinity,NaN],[-10,10],[1,-1]]){const a=V.face19.gazeOffset(g);assert.ok(Math.abs(a[0])<=.0019&&Math.abs(a[1])<=.0008);}
});
