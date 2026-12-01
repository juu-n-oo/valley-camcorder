"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path");
const {V,ctx,recipe,root,fixture,dist}=require("./helpers/rev05-fixture.cjs");
function pose(controls={}){const x=fixture();Object.assign(x.s,{mountAge:4,...controls});x.render();return x;}
test("the original canonical fingers solve bar, brake and button contacts with bounded joints",()=>{
 assert.equal(V.blenderAssets.get("najin_hand").jointCount,16);
 for(const controls of [{},{frontBrakeInput:1,rearBrakeInput:1},{thumbProgress:1,buttonDepth:1}]){
  const x=pose(controls);
  for(const a of x.b.riderFrame().arms){const s=a.handSolution;assert(a.reachError<.0003);assert(a.contactError<.0002);
   assert(s.contactErrors.every(e=>e<.0015),"finger pad misses authored contact");
   for(const j of s.joints)assert(j.angles.every(Number.isFinite));
   assert(Array.from(s.matrices).every(Number.isFinite));}
 }
});
test("RMB moves the thumb and 5 mm red cap while four fingers and the clamp stay fixed",()=>{
 const x=pose(),a=x.b.riderFrame().right,free=Array.from(a.handSolution.matrices),tip=V.point(a.handMatrix,a.handSolution.pads[4]),mount=Array.from(x.b.partMatrix("button_mount")),cap=x.b.partMatrix("button");
 Object.assign(x.s,{thumbProgress:1,buttonDepth:1});x.render();const b=x.b.riderFrame().right,down=x.b.partMatrix("button");
 assert.deepEqual(Array.from(b.handSolution.matrices.slice(0,13*16)),free.slice(0,13*16));
 const travel=dist(tip,V.point(b.handMatrix,b.handSolution.pads[4]));assert(travel>.003&&travel<.012);
 assert(Math.abs(dist(cap.slice(12,15),down.slice(12,15))-.005)<1e-6);
 assert.deepEqual(Array.from(x.b.partMatrix("button_mount")),mount);
 assert(b.handSolution.contactErrors[4]<.0001);
});
test("both side mount and exit paths preserve canonical arm and leg lengths",()=>{
 const S=recipe.skeleton;
 for(const side of [-1,1]){const x=fixture(side);
  for(const exiting of [false,true]){if(exiting){x.s.mountAge=4;x.s.beginDismount(side);x.s.exitLocal=[side*.48,0,-.20];}
   const duration=exiting?3.8:3.9;
   for(let age=0;age<=duration+.0001;age+=.05){if(exiting)x.s.dismountAge=age;else x.s.mountAge=age;x.s.time+=.05;x.render();
    for(const a of x.b.riderFrame().arms){
     for(const [p,q,L]of [[a.shoulder,a.elbow,S.upperArm],[a.elbow,a.wrist,S.forearm],[a.hip,a.knee,S.thigh],[a.knee,a.ankle,S.shin]])assert(Math.abs(dist(p,q)-L)<1e-6);
     assert(a.reachError<.004);assert(a.soleError<.008);}
    assert(x.a.maxSegmentError<1e-6);
   }
  }
 }
});
test("current bicycle and shared hands retain editable native source provenance",()=>{
 const hand=V.blenderAssets.get("najin_hand"),bike=ctx.ValleyBlenderModels.bicycle_frame;
 assert(hand.parts[0].shape.indices.length>100);assert.match(recipe.sourceSha256,/^[a-f0-9]{64}$/);
 assert(fs.statSync(path.join(root,"blender/najin-playable.blend")).size>1e6);
 assert(fs.statSync(path.join(root,"blender/bicycle-rev05-approval-pending.blend")).size>1e6);
 assert(bike.anchors.left_grip[0]>0&&bike.anchors.right_grip[0]<0);
 assert.equal(bike.anchors.left_grip[1],bike.anchors.right_grip[1]);
});
test("first mounted frame uses canonical finite body and hand palettes",()=>{
 const x=fixture(-1);const parts=x.render();assert.equal(x.a.canonical,true);assert(Array.from(x.a.bodyPalette).every(Number.isFinite));
 assert.equal(x.a.bodyMats.length,32);assert.equal(parts.filter(p=>p.handSide!==undefined).length,x.a.hand.skin.length*2);
 for(const a of x.b.riderFrame().arms)assert(Array.from(a.handSolution.matrices).every(Number.isFinite));
});
