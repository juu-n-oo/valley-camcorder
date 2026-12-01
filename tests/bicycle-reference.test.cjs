"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path");
const {V,recipe,root,fixture,dist}=require("./helpers/rev05-fixture.cjs"),D=V.cycleReference.data;
test("legacy observed-motion assets remain paired and canonical retargeting declares its own timing",()=>{
 const source=JSON.parse(fs.readFileSync(path.join(root,"blender/bicycle-reference-motion.json"))),unity=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyBicycle/RiderReference.json")));
 assert.deepEqual(source,unity);assert.equal(D.mount.duration,3.9);assert.equal(D.dismount.duration,3.8);assert.equal(D.push.duration,.73);assert.match(D.provenance.fineContacts,/not motion capture/);
 const x=fixture();for(let t=0;t<=3.9;t+=.025){x.s.mountAge=t;const p=x.s.riderPose();for(const k of ["hip","left","right"])assert(p[k].every(Number.isFinite));for(const k of ["leftGrip","rightGrip","leftReach","rightReach"])assert(p[k]>=0&&p[k]<=1);}
});
test("mount ordering lifts a complete shoe before crossing and seats after both hands grasp",()=>{
 const x=fixture(),at=t=>{x.s.mountAge=t;return x.s.riderPose();};
 const hold=at(1.2);assert.equal(hold.leftGrip,1);assert.equal(hold.rightGrip,0);
 const lift=at(1.72);assert(lift.right[1]>=.53&&lift.right[0]>0);
 const crossed=at(2.30);assert(crossed.right[1]>=.53&&crossed.right[0]<0);
 const both=at(2.80);assert.equal(both.leftGrip,1);assert.equal(both.rightGrip,1);assert.equal(both.seat,0);
 const seated=at(3.9);assert.equal(seated.seat,1);assert.equal(seated.stage,"Riding");
});
test("side entry mirrors the hip and crossing foot without swapping model ownership",()=>{
 const a=fixture(1),b=fixture(-1);b.s.crank=a.s.crank+Math.PI;
 for(const age of [0,.8,1.3,1.72,2.1,2.7,3.8]){a.s.mountAge=b.s.mountAge=age;const p=a.s.riderPose(),q=b.s.riderPose();assert(Math.abs(p.hip[0]+q.hip[0])<1e-7);for(const [u,v]of [["left","right"],["right","left"]]){assert(Math.abs(p[u][0]+q[v][0])<1e-7);assert(Math.abs(p[u][1]-q[v][1])<1e-7);assert(Math.abs(p[u][2]-q[v][2])<1e-7);}}
});
test("F uses the actual approach location and joins the final seat pose continuously",()=>{
 const x=fixture(-1);assert(dist(x.s.mountFrom,[-.76,0,.12])<1e-6);
 x.s.mountAge=3.9-1e-5;const before=x.s.riderPose();x.s.mountAge=3.9;const after=x.s.riderPose();
 for(const key of ["hip","left","right"])assert(dist(before[key],after[key])<1e-5);
});
test("seated feet track the exported crank with the native 105 mm crank arm",()=>{
 const x=fixture();x.s.mountAge=4;const c=V.blenderAssets.get("bicycle_frame").anchors.crank;
 for(const phase of [0,.4,1.7,3.14,5.8]){x.s.crank=phase;x.s.motion.active=true;const p=x.s.riderPose();
  for(const side of [1,-1])assert(dist(p[side>0?"left":"right"],[side*.148,c[1]-side*.105*Math.cos(phase)+.014,c[2]-side*.105*Math.sin(phase)])<1e-8);
  assert(p.lean>=.4&&p.lean<.6);assert.equal(p.seat,1);}
});
test("mount completion meets the moving pedal at every sampled crank phase",()=>{
 const x=fixture();for(const c of [0,.7,2.4,4.9]){x.s.crank=c;x.s.mountAge=3.9-1e-5;const a=x.s.riderPose();x.s.mountAge=3.9;const b=x.s.riderPose();for(const k of ["left","right","hip"])assert(dist(a[k],b[k])<1e-5);}
});
test("dismount starts at the current pedal phase and finishes at native standing proportions",()=>{
 for(const side of [-1,1]){const x=fixture(side);x.s.mountAge=4;x.s.crank=1.3;const from=x.s.riderPose();x.s.beginDismount(side);x.s.exitLocal=[side*.48,0,-.20];const first=x.s.riderPose();for(const k of ["hip","left","right"])assert(dist(first[k],from[k])<1e-8);
 x.s.dismountAge=3.8;const last=x.s.riderPose();assert(Math.abs(last.hip[0]-side*.48)<1e-7&&Math.abs(last.hip[2]+.20)<1e-7);assert(last.hip[1]<=recipe.skeleton.hipHeight&&recipe.skeleton.hipHeight-last.hip[1]<.001);assert.equal(last.leftGrip,0);assert.equal(last.rightGrip,0);assert.equal(last.stage,"Walking");}
});
test("fixed-step transitions agree at 30 60 and 120 Hz and ejection cancels exit ownership",()=>{
 const rows=[30,60,120].map(hz=>{const x=fixture();x.advance(4,new Set(),hz);x.b.dismount(x.p);x.advance(1.7,new Set(),hz);const p=x.s.riderPose(),row=[x.s.mountAge,x.s.dismountAge,...p.hip,...p.left,...p.right];x.s.eject(4,"test");assert(!x.s.mounted);assert.equal(x.s.dismountAge,-1);return row;});
 for(const row of rows.slice(1))row.forEach((v,i)=>assert(Math.abs(v-rows[0][i])<1e-8));
});
test("rendered shoe transforms and arms use the same canonical frame as contact solving",()=>{
 const x=fixture();for(const age of [.4,1.55,2.05,2.9,4]){x.s.mountAge=age;x.s.time+=.1;x.render();const frame=x.b.riderFrame();for(const a of frame.arms){const bone=a.side>0?19:20,m=x.a.bodyMats[bone],native=V.point(x.a.root(x.p,x.b),m.slice(12,15)),expected=V.point(x.b.riderRootMatrix(),V.plus(a.shoe,[0,recipe.skeleton.ankleOffset,0]));assert(dist(native,expected)<2e-7);}assert(x.a.maxSegmentError<1e-6);}
});
test("F exit retains simulation ownership until both feet settle and respects blocked ground",()=>{
 const x=fixture();x.s.mountAge=4;x.setWalkable(false);x.b.dismount(x.p);x.step(.02);assert(x.b.riding);assert.equal(x.s.dismountAge,-1);
 x.setWalkable(true);x.step(.02);assert(x.s.dismountAge>=0);assert(x.b.riding);x.advance(3.9);assert(!x.b.riding);assert(dist([x.p.x,x.p.feet,x.p.z],[.48,0,-.20])<1e-6);assert.equal(x.p.eyeHeight,1.480553907);
});
