"use strict";
(()=>{
const V=Valley,{point,direction,plus,minus,times,cross,dot,unit,clamp,transform,multiply}=V,cache=new WeakMap(),lerp=(a,b,t)=>a.map((x,i)=>x+(b[i]-x)*t);
function clone(q){return{...q,matrices:q.matrices.slice(),pads:q.pads.map(p=>p.slice()),joints:q.joints.map(j=>({...j,angles:j.angles.slice()}))};}
function setDigit(q,h,i,a){const f=V.handContact06.chain(h.digits[i],a);f.mats.forEach((m,k)=>q.matrices.set(m,(1+i*3+k)*16));q.pads[i]=f.tip;q.joints[i]={angles:a.slice(0,3),spread:a[3],abduction:a[4]??0};}
function pose(h,gesture){
 let rows=cache.get(h);if(!rows)cache.set(h,rows=new Map());if(rows.has(gesture))return rows.get(gesture);
 if(gesture==="index"){const q=V.handContact06.pointing(h);rows.set(gesture,q);return q;}
 const q=clone(V.handActing06.palette(h,gesture==="fist"?1:.90));if(gesture==="thumb")setDigit(q,h,4,[.02,.05,.07,.10,0]);
 const raw=V.blenderAssets.get("najin_hand").parts[0];let best=null;for(let i=0;i<raw.joints.length/4;i++){let active=false;for(let k=0;k<4;k++){const bone=raw.joints[i*4+k];if(raw.weights[i*4+k]>.5&&(gesture==="thumb"?bone>=13&&bone<=15:bone>=1&&bone<=6))active=true;}if(!active)continue;const p=V.bikeHand06.skinPoint(i,q.matrices),value=p[gesture==="thumb"?2:0];if(!best||value>best.value)best={value,p,i};}
 q.skinContactPoint06=best.p;q.skinContactVertex06=best.i;q.nativeGesture06=gesture;rows.set(gesture,q);return q;
}
function blendFrames(a,b,t,side=-1){const A=a.slice(),B=b.slice();if(side<0)for(const i of[8,9,10]){A[i]*=-1;B[i]*=-1;}const qa=V.animation.decompose(A).slice(3,7),qb=V.animation.decompose(B).slice(3,7),m=V.animation.matrix([...lerp(Array.from(a.slice(12,15)),Array.from(b.slice(12,15)),t),...V.animation.slerp(qa,qb,t),1,1,1]);if(side<0)for(const i of[8,9,10])m[i]*=-1;m.nativeHand06=true;return m;}
function pressFrame(parent,h,gesture,target,normalSource=[-1,0,0],side=-1,clearance=.00010){
 const q=pose(h,gesture),normal=unit(direction(parent,normalSource)),up0=unit(direction(parent,[0,1,0])),up=Math.abs(dot(normal,up0))>.95?unit(direction(parent,[0,0,-1])):up0;
 let x,y,z;if(gesture==="thumb"){z=times(normal,-1);y=unit(minus(up,times(z,dot(up,z))));x=times(unit(cross(y,z)),side);}else{x=times(normal,-1);y=unit(minus(up,times(x,dot(up,x))));z=times(unit(cross(x,y)),side);}
 const contact=plus(point(parent,target),times(normal,clearance)),m=new Float32Array([...x,0,...y,0,...z,0,0,0,0,1]);m.set(minus(contact,direction(m,q.skinContactPoint06)),12);m.nativeHand06=true;return{matrix:m,palette:q,contact,normal,vertex:q.skinContactVertex06};
}
function draw(out,h,m,q,contact=null){const targets=q.pads.map(p=>point(m,p));targets.nativePalette06=q;const start=out.opaque.length;V.launcher.reach(out.opaque,h,m,1,0,0,false,{side:-1,targets});if(contact)for(const p of out.opaque.slice(start))if(p.palette)p.surfaceContact06=contact;}
const original=V.spiral.assemble;
V.spiral.assemble=function(toy,parent,mounted,cycle,change,swim,motor,press,inspection,aim=0,...rest){
 const out=original.call(this,toy,parent,mounted,cycle,change,swim,motor,press,inspection,aim,...rest),h=toy.weaponSupport,r=V.spiral.reload,t=change?.time??0;if(!h?.canonical||!change||!change.gesture||t>=r.grab)return out;
 out.opaque=out.opaque.filter(p=>p.handSide!==-1);const gesture=["thumb","fist"].includes(change.gesture)?change.gesture:"index",pressure=V.spiral.releasePressure(change),pad=V.spiral.releasePad.slice();pad[0]+=-.014+pressure*.008;
 const button=pressFrame(parent,h,gesture,pad),start=V.weaponHands.pose(parent,h,-1,[-.046,-.177,-.590]),base=V.handContact06.steady(h,-1,0)??V.handActing06.palette(h,.8),touch=V.smooth(gesture==="fist"?.20:.015,r.button-.065,t),grab=V.smooth(r.button+.033,r.grab,t),mag=V.spiral.removalPose(parent,t,change.stashing),grip=V.smooth(.1,r.grab,t),grasp=V.weaponReload06.smgContact(parent,h,mag,-.29,grip,0),target=V.handContact06.reloadPalette(h,{name:"smg:grip",amount:grip})??base;
 let m=blendFrames(start,button.matrix,touch),q=V.handContact06.blendPalette(h,base,button.palette,touch);
 if(gesture==="fist"&&touch<1){const wind=Math.sin(Math.PI*touch);m.set(plus(Array.from(m.slice(12,15)),direction(V.handContact06.frame(parent,h,1),[-.045*wind,.025*wind,.015*wind])),12);}
 if(grab>0){m=blendFrames(button.matrix,grasp.m,grab);m.set(plus(Array.from(m.slice(12,15)),direction(V.handContact06.frame(parent,h,1),[-.065*Math.sin(Math.PI*grab),-.015*Math.sin(Math.PI*grab),.025*Math.sin(Math.PI*grab)])),12);q=V.handContact06.blendPalette(h,button.palette,target,grab);}
 draw(out,h,m,q,touch>.999&&grab<.001?{kind:"smg-release-"+gesture,vertex:button.vertex,point:button.contact,normal:button.normal,gap:.00010}:null);return out;
};
V.weaponActions06={pose,pressFrame,blendFrames,draw};
})();