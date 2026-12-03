"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),vm=require("node:vm"),{V,ctx,root,fixture,renderer,dist}=require("./helpers/rev05-fixture.cjs");
for(const n of ["marble-models","launcher","rifle","marbles","spiral","weapon-contact-palettes05","weapon-fit05","weapon-view06","weapon-reload06","weapon-actions06","rifle-handling06","hand-grip15"])vm.runInContext(fs.readFileSync(root+"/"+n+".js","utf8"),ctx,{filename:n+".js"});
const f=fixture(1,{mounted:false}),toy=V.launcher.build(renderer);toy.weaponSupport.weaponGrip05=true;toy.rifle=V.rifle.build(renderer);
const m=V.transform([0,0,-.4],0,0,0,.35),loaded={cars:[0,1,2],belt:0},still={active:false,amount:0,phase:0},motor={angle:0,position:1,on:true};
function assemble(c,pressure=0){V.activeNajin.weaponKind05="rifle";return V.rifle.assemble(toy,m,loaded,null,c,still,motor,pressure).opaque.filter(p=>p.palette);}
function change(phase,time){return{phase,time,slot:3,beltLoading:false,batch:[3],next:phase==="insert"&&time>=V.rifle.reload.seat?1:0,from:{door:1,shiftLeft:1,hand:{pad:[0,0,0]}},stash:0};}
function bySide(parts,side){return parts.find(p=>p.handSide===side);}
test("rifle native hands keep one original right and left hand throughout the complete reload",()=>{
 for(const [phase,end]of [["open",V.rifle.reload.openEnd],["gather",V.rifle.reload.gatherEnd],["insert",V.rifle.reload.insertEnd],["close",V.rifle.reload.closeEnd]]){
  for(let t=0;t<=end+.00001;t+=end/12){const parts=assemble(change(phase,t));assert.equal(parts.length,2,phase+" "+t);
   for(const p of parts){assert.ok(Array.from(p.matrix).every(Number.isFinite));assert.ok(Array.from(p.palette).every(Number.isFinite));for(const i of[0,4,8])assert.ok(Math.abs(Math.hypot(...p.matrix.slice(i,i+3))-1)<1e-5);assert.ok(Math.abs(V.dot(V.cross(p.matrix.slice(0,3),p.matrix.slice(4,7)),p.matrix.slice(8,11))-p.handSide)<1e-5);}
  }
 }
});
test("left hand opens the door then returns to the front before right-hand loading",()=>{
 const o=assemble(change("open",.70));assert.equal(bySide(o,-1).rifleHandling06.role,"left-open-door");assert.equal(bySide(o,1).rifleHandling06.role,"rear-grip-index");
 const end=bySide(assemble(change("open",V.rifle.reload.openEnd)),-1),next=bySide(assemble(change("gather",0)),-1);assert.ok(dist(end.matrix.slice(12,15),next.matrix.slice(12,15))<1e-6);
 for(const phase of["gather","insert","close"]){const parts=assemble(change(phase,phase==="gather"?.90:.50));assert.equal(bySide(parts,-1).rifleHandling06.role,"front-grip-thumb");assert.ok(bySide(parts,1).rifleHandling06.role.startsWith("right-"));}
 assert.equal(bySide(assemble(change("close",.50)),1).rifleHandling06.role,"right-close-door");
});
test("front trigger uses only the left thumb while its four gripping fingers stay fixed",()=>{
 const a=bySide(assemble(null,0),-1),b=bySide(assemble(null,1),-1);
 assert.deepEqual(Array.from(a.palette.slice(16,13*16)),Array.from(b.palette.slice(16,13*16)));
 assert.notDeepEqual(Array.from(a.palette.slice(13*16)),Array.from(b.palette.slice(13*16)));
 const x=bySide(assemble(null,0),1),y=bySide(assemble(null,1),1);
 assert.notDeepEqual(Array.from(x.palette.slice(16,64)),Array.from(y.palette.slice(16,64)));
 assert.deepEqual(Array.from(x.palette.slice(64)),Array.from(y.palette.slice(64)));
});
test("rifle shifts left while the right hand loads and returns right after the door closes",()=>{
 const args=[0,0,0,0,{slide:0,lift:0,twist:0}],tail=[0,still,1.5,null,null];
 const normal=V.rifle.pose(...args,null,...tail),loading=V.rifle.pose(...args,change("insert",.55),...tail),closed=V.rifle.pose(...args,change("close",V.rifle.reload.closeEnd),...tail);
 assert.ok(loading[12]<normal[12]-.15);assert.ok(dist(closed.slice(12,15),normal.slice(12,15))<1e-6);
});
test("both red sights share the first-person centre ray at full aim",()=>{
 const sight=V.weaponView06.sights.rifle,h=V.blenderAssets.get("najin_hand"),native=h.anchors;assert.ok(native);
 for(const yaw of[-.3,0,.4])for(const pitch of[-.2,0,.25]){
  const q=V.transform([.18,-.15,-.43],pitch,yaw,.09,.35);V.weaponView06.prepare(q,"rifle",1);
  const a=V.point(q,sight.rear),b=V.point(q,sight.front);assert.ok(Math.hypot(a[0],a[1])<1e-6);assert.ok(Math.hypot(b[0],b[1])<1e-6);assert.ok(b[2]<a[2]);
 }
});

test("looking down at a reload preserves the physical weapon and uses the original eye camera",()=>{
 const q=fixture(1,{mounted:false});Object.assign(q.p,{ownsLauncher:true,holstered:false});q.a.weaponKind05="rifle";q.a.weaponStance06=1;q.a.weaponTorsoYaw06=.65;q.a.reloadLook06=0;
 const c=change("insert",.55),base=V.rifle.pose(0,0,0,0,{slide:0,lift:0,twist:0},c,0,still,1.5,null,null);
 const probe=M=>V.rifle.assemble(toy,M,loaded,null,c,still,motor,0);
 const cam0=V.bicycleRev04.walkingCamera(q.a,q.p,q.b,1.5,56),p0=q.a.weaponPose(base,V.rifle,"rifle",0,cam0,probe),w0=V.multiply(cam0.toWorld,p0);
 q.a.reloadLook06=.4;
 const cam1=V.bicycleRev04.walkingCamera(q.a,q.p,q.b,1.5,56),p1=q.a.weaponPose(base,V.rifle,"rifle",0,cam1,probe),w1=V.multiply(cam1.toWorld,p1);
 assert.ok(Math.max(...Array.from(w1,(v,i)=>Math.abs(v-w0[i])))<2e-5);
 const actualEye=V.point(V.multiply(q.a.root(q.p,q.b),q.a.bodyMats[2]),[.0006557918618947963,.12825414096536125,-.16138185604342534]);assert.ok(dist(actualEye,cam1.at)<1e-6);
 assert.ok(cam1.forward[1]<cam0.forward[1]-.15);assert.ok(q.a.weaponReach05.constraints.every(x=>x.error<1e-6));
});
test("native first-person aim retains a visible rear aperture and an aligned front red post",()=>{
 const q=fixture(1,{mounted:false});Object.assign(q.p,{ownsLauncher:true,holstered:false});Object.assign(q.a,{weaponKind05:"rifle",weaponStance06:1,weaponTorsoYaw06:1.03,weaponAim05:1,reloadLook06:0});
 const cam=V.bicycleRev04.walkingCamera(q.a,q.p,q.b,1.5,45),base=V.rifle.pose(1,0,0,0,{slide:0,lift:0,twist:0},null,0,still,1.5,null,null),fit=q.a.weaponPose(base,V.rifle,"rifle",1,cam,M=>V.rifle.assemble(toy,M,loaded,null,null,still,motor,0));
 const rear=V.point(fit,V.weaponView06.sights.rifle.rear),front=V.point(fit,V.weaponView06.sights.rifle.front);
 assert.ok(Math.hypot(rear[0],rear[1],front[0],front[1])<1e-6);assert.ok(rear[2]<-.04,"rear aperture depth "+rear[2]);assert.ok(front[2]<rear[2]);assert.ok(q.a.weaponReach05.constraints.every(x=>x.error<1e-6));assert.ok(q.a.maxSegmentError<1e-5);
});
