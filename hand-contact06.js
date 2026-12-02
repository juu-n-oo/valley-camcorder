"use strict";
(()=>{
const V=Valley,caches=new WeakMap(),r=Math.PI/180;
function turn(p,axis,angle){const [x,y,z]=V.unit(axis),c=Math.cos(angle),s=Math.sin(angle),t=1-c,m=new Float32Array([t*x*x+c,t*x*y+s*z,t*x*z-s*y,0,t*x*y-s*z,t*y*y+c,t*y*z+s*x,0,t*x*z+s*y,t*y*z-s*x,t*z*z+c,0,0,0,0,1]);m.set(V.minus(p,V.direction(m,p)),12);return m;}
function flexAxis(d,j){return d.name==="Thumb"?V.unit(V.cross(V.minus(j<2?d.joints[j+1]:d.tip,d.joints[j]),[0,1,0])):[0,0,1];}
function chain(d,a){let m=turn(d.root,[0,1,0],a[3]),mats=[];if(d.name==="Thumb")m=V.multiply(m,turn(d.root,[1,0,0],a[4]??0));for(let j=0;j<3;j++){m=V.multiply(m,turn(d.joints[j],flexAxis(d,j),a[j]));mats.push(m);}return {mats,tip:V.point(m,d.tip)};}
function jointLimits(d,index){if(index===4)return{lo:[-.40,-.40,-.40,-1.2,-.75],hi:[1.05,1.3,1.3,1.2,.75]};const nodes=[...d.joints,d.tip],rest=nodes.slice(0,3).map((p,i)=>Math.atan2(nodes[i+1][1]-p[1],nodes[i+1][0]-p[0])),bend=[rest[0],rest[1]-rest[0],rest[2]-rest[1]];return{lo:[...bend.map(x=>-x),-.55],hi:[1.54,1.78,1.36].map((x,i)=>x-bend[i]).concat(.55)};}
function singleDigit(d,target,initial,index){
 const bounds=jointLimits(d,index),lo=bounds.lo,hi=bounds.hi;let a=initial.slice();if(index===4&&a.length<5)a.push(0);let q=chain(d,a);
 for(let pass=0;pass<80;pass++){
  for(let j=2;j>=(index===4?-2:-1);j--){const k=j===-2?4:j<0?3:j,pivot=j<0?d.root:V.point(q.mats[j],d.joints[j]),axis=j===-2?V.direction(turn(d.root,[0,1,0],a[3]),[1,0,0]):j<0?[0,1,0]:V.direction(q.mats[j],flexAxis(d,j)),from=V.minus(q.tip,pivot),to=V.minus(target,pivot),u=V.minus(from,V.times(axis,V.dot(from,axis))),v=V.minus(to,V.times(axis,V.dot(to,axis)));
   const delta=V.clamp(Math.atan2(V.dot(axis,V.cross(u,v)),V.dot(u,v)),-.25,.25);a[k]=V.clamp(a[k]+delta,lo[k],hi[k]);q=chain(d,a);
  }
  if(Math.hypot(...V.minus(q.tip,target))<.00002)break;
 }
 return {...q,angles:a.slice(0,3),spread:a[3],abduction:a[4]??0,error:Math.hypot(...V.minus(q.tip,target))};
}
function digit(d,target,initial,index){let best=singleDigit(d,target,initial,index);if(index===4&&best.error>.00003)for(const seed of [-.8,0,.8,1.2]){const a=initial.slice();a[3]=seed;const q=singleDigit(d,target,a,index);if(q.error<best.error)best=q;if(best.error<.00002)break;}return best;}
function solve(hand,targets,options={}){
 const native06=options.targets?.nativePalette06;if(native06)return{...native06,contactErrors:native06.pads.map((p,i)=>targets[i]?Math.hypot(...V.minus(p,targets[i])):0)};
 const profile06=options.targets?.reloadProfile06;if(profile06){const authored=reloadPalette(hand,profile06);if(authored)return {...authored,contactErrors:authored.pads.map((p,i)=>targets[i]?Math.hypot(...V.minus(p,targets[i])):0)};}
 const grip=V.clamp(options.grip??.8,0,1),key=targets.map(t=>t?t.map(x=>Math.round(x*4000)).join(','):'-').join(';')+'|'+Math.round(grip*100)+'|'+Math.round((options.trigger??-1)*1000)+'|'+Math.round((options.pinch??0)*100)+'|'+(options.contact06?JSON.stringify([options.contact06.kind,options.contact06.center.map(x=>Math.round(x*100000)),Math.round(options.contact06.safe*100000)]):'');
 let cache=caches.get(hand);if(!cache)caches.set(hand,cache=new Map());if(cache.has(key))return cache.get(key);
 const free=V.handActing06.palette(hand,grip*.75),tucked=options.pinch>.5?V.handActing06.palette(hand,.90):free,matrices=free.matrices.slice(),pads=[],joints=[],errors=[];
 for(let i=0;i<5;i++){const d=hand.digits[i],initial=[...free.joints[i].angles,free.joints[i].spread],fit=targets[i]&&i<4&&options.contact06?V.cycleFingerIK.solve(d,targets[i],{...options.contact06,positive:true}):null,q=fit?{...chain(d,[...fit.angles,fit.spread]),angles:fit.angles,spread:fit.spread,error:fit.error}:targets[i]?digit(d,targets[i],initial,i):{mats:[0,1,2].map(j=>tucked.matrices.subarray((1+i*3+j)*16,(2+i*3+j)*16)),tip:tucked.pads[i],angles:tucked.joints[i].angles,spread:tucked.joints[i].spread,error:0};
  q.mats.forEach((m,j)=>matrices.set(m,(1+i*3+j)*16));pads.push(q.tip);joints.push({angles:q.angles,spread:q.spread,abduction:q.abduction??0});errors.push(q.error);
 }
 const result={matrices,pads,joints,contactErrors:errors};cache.set(key,result);if(cache.size>512)cache.delete(cache.keys().next().value);return result;
}
function frame(matrix,hand,side){const palm=V.point(matrix,hand.anchors.palm),x=V.unit([matrix[0],matrix[1],matrix[2]]),y0=[matrix[4],matrix[5],matrix[6]],y=V.unit(V.minus(y0,V.times(x,V.dot(x,y0)))),z=V.times(V.unit(V.cross(x,y)),side),m=new Float32Array([...x,0,...y,0,...z,0,0,0,0,1]);m.set(V.minus(palm,V.direction(m,hand.anchors.palm)),12);m.nativeHand06=true;return m;}
const pose=V.weaponHands.pose,pinch=V.weaponHands.pinchPose;
V.weaponHands.pose=function(parent,hand,side,palm,forward=[0,-.13,-1],up){
 if(!hand.canonical)return pose(parent,hand,side,palm,forward,up);
 const steady06=hand.weaponGrip05&&up===undefined;palm=hand.weaponGrip05?V.weaponAnchor05(parent,palm,side):palm;if(steady06){palm=palm.slice();palm[0]+=side*(side>0?(V.activeNajin?.weaponKind05==="rifle"?.0083:V.activeNajin?.weaponKind05==="pistol"?.0049:.0035):.0035)/Math.hypot(parent[0],parent[1],parent[2]);}up??=[side,.055,0];
 const f=V.unit(V.direction(parent,forward)),u=V.unit(V.minus(V.direction(parent,up),V.times(f,V.dot(V.direction(parent,up),f)))),z=V.times(V.unit(V.cross(u,f)),side),m=new Float32Array([...f,0,...V.times(u,-1),0,...z,0,0,0,0,1]);if(steady06){const kind=V.activeNajin?.weaponKind05??"pistol",roll=kind==="pistol"?.12:kind==="rifle"?.10:0;if(roll)m.set(V.multiply(m,V.transform([0,0,0],roll)));}m.set(V.minus(V.point(parent,palm),V.direction(m,hand.anchors.palm)),12);m.nativeHand06=true;return m;
};
V.weaponHands.pinchPose=function(parent,car,hand){const m=pinch(parent,car,hand);if(!hand.canonical)return m;const palm=V.point(m,hand.anchors.palm);for(const i of [4,5,6])m[i]*=-1;m.set(V.minus(palm,V.direction(m,hand.anchors.palm)),12);m.nativeHand06=true;return m;};
const oldGripTargets06=V.weaponHands.gripTargets;
V.weaponHands.gripTargets=function(parent,palm,side,trigger,thumb){const out=oldGripTargets06(parent,palm,side,trigger,thumb);if(!V.activeNajin?.canonical||!trigger)return out;const s=Math.hypot(parent[0],parent[1],parent[2]),kind=V.activeNajin.weaponKind05,press=V.clamp((trigger[2]-(kind==="rifle"?.004:kind==="smg"?-.004:-.032))/.0045,0,1);let at;
if(kind==="rifle"){const handle=V.transform([0,-.151,.057],-.17),center=V.point(handle,[0,.052,-.0455]);at=V.plus(center,V.direction(handle,[.0165+.0035/s,0,-.00875-.0035/s+.0052*press]));}
else if(kind==="smg")at=[.0135+.0035/s,-.096,-.0185-.0035/s+.006*press];else at=[.013+.0035/s,-.074,-.0323-.003/s+.0045*press];out[0]=V.point(parent,at);return out;};
const steadyCache06=new WeakMap();
function steady(hand,side,pressure=0,targets=null){const library=V.weaponContactPalettes06,key=(V.activeNajin?.weaponKind05??"pistol")+":"+side,rows=library?.[key];if(!rows?.length)return null;pressure=V.clamp(pressure,0,1);let cache=steadyCache06.get(hand);if(!cache||cache.library!==library)steadyCache06.set(hand,cache={library,rows:new Map()});const id=key+":"+Math.round(pressure*1000);if(cache.rows.has(id))return cache.rows.get(id);const lo=pressure<.5?0:1,hi=lo+1,t=(pressure-rows[lo].pressure)/(rows[hi].pressure-rows[lo].pressure),params=rows[lo].parameters.map((a,i)=>a.map((x,j)=>x+(rows[hi].parameters[i][j]-x)*t)),matrices=new Float32Array(256),pads=[],joints=[];matrices.set(V.transform([0,0,0]));params.forEach((a,i)=>{const q=chain(hand.digits[i],a);q.mats.forEach((m,j)=>matrices.set(m,(1+i*3+j)*16));pads.push(q.tip);joints.push({angles:a.slice(0,3),spread:a[3],abduction:a[4]??0});});const q={matrices,pads,joints,contactErrors:pads.map((p,i)=>targets?.[i]?Math.hypot(...V.minus(p,targets[i])):0)};cache.rows.set(id,q);if(cache.rows.size>512)cache.rows.delete(cache.rows.keys().next().value);return q;}
function blendPalette(hand,a,b,t){t=V.clamp(t,0,1);const matrices=new Float32Array(256),pads=[],joints=[];matrices.set(V.transform([0,0,0]));for(let i=0;i<5;i++){const A=[...a.joints[i].angles,a.joints[i].spread,a.joints[i].abduction??0],B=[...b.joints[i].angles,b.joints[i].spread,b.joints[i].abduction??0],p=A.map((x,k)=>x+(B[k]-x)*t),q=chain(hand.digits[i],p);q.mats.forEach((m,k)=>matrices.set(m,(1+i*3+k)*16));pads.push(q.tip);joints.push({angles:p.slice(0,3),spread:p[3],abduction:p[4]});}return {matrices,pads,joints,contactErrors:[0,0,0,0,0]};}

const pointingCache06=new WeakMap(),reloadCache06=new WeakMap();
function pointing(hand){
 if(pointingCache06.has(hand))return pointingCache06.get(hand);
 const free=V.handActing06.palette(hand,.90),q={...free,matrices:free.matrices.slice(),pads:free.pads.map(p=>p.slice()),joints:free.joints.map(j=>({...j,angles:j.angles.slice()})),contactErrors:[0,0,0,0,0]},straight=[...jointLimits(hand.digits[0],0).lo.slice(0,3),0],fit=chain(hand.digits[0],straight);
 fit.mats.forEach((m,j)=>q.matrices.set(m,(1+j)*16));q.pads[0]=fit.tip;q.joints[0]={angles:straight.slice(0,3),spread:0,abduction:0};
 const part=V.blenderAssets.get("najin_hand").parts[0];let best=null;for(let i=0;i<part.joints.length/4;i++){if(![0,1,2,3].some(k=>part.joints[i*4+k]===3&&part.weights[i*4+k]>.5))continue;const at=V.bikeHand06.skinPoint(i,q.matrices);if(!best||at[0]>best.at[0])best={at,index:i};}
 q.skinContactPoint06=best.at;q.skinContactVertex06=best.index;pointingCache06.set(hand,q);return q;
}
function reloadPalette(hand,spec){
 if(spec.name==="rifle:point")return pointing(hand);if(spec.name==="rifle:pinchToPoint"){const from=reloadPalette(hand,{name:"rifle:pinch",amount:1});return from?blendPalette(hand,from,pointing(hand),spec.amount??0):null;}
 const lib=V.weaponReloadPalettes06,base=lib?.[spec.name];if(!base)return null;
 const amount=V.clamp(spec.amount??1,0,1),cap=V.clamp(spec.cap??0,0,1),pop=V.clamp(spec.pop??0,0,1),c0=lib["pistol:cap-0"],c1=lib["pistol:cap-0.5"],c2=lib["pistol:cap-1"],capLo=pop<.5?c0:c1,capHi=pop<.5?c1:c2,capMix=pop<.5?pop*2:(pop-.5)*2,other=spec.name==="pistol:grip"&&capLo&&capHi?{parameters:capLo.parameters.map((a,i)=>a.map((x,j)=>x+(capHi.parameters[i][j]-x)*capMix))}:null,key=spec.name+":"+Math.round(amount*1000)+":"+Math.round(cap*1000)+":"+Math.round(pop*1000);let cache=reloadCache06.get(hand);if(!cache||cache.lib!==lib)reloadCache06.set(hand,cache={lib,rows:new Map()});if(cache.rows.has(key))return cache.rows.get(key);
 const free=V.handActing06.palette(hand,0),matrices=free.matrices.slice(),pads=[],joints=[];for(let i=0;i<5;i++){let target=base.parameters[i];if(other&&cap)target=target.map((x,j)=>x+(other.parameters[i][j]-x)*cap);const a=target.map((x,j)=>{const from=j<3?free.joints[i].angles[j]:j===3?free.joints[i].spread:0,t=i===4?amount:j===0?amount*amount*amount:1-Math.pow(1-amount,3);return from+(x-from)*t;}),fit=chain(hand.digits[i],a);fit.mats.forEach((m,j)=>matrices.set(m,(1+i*3+j)*16));pads.push(fit.tip);joints.push({angles:a.slice(0,3),spread:a[3],abduction:a[4]??0});}
 const out={matrices,pads,joints,contactErrors:[0,0,0,0,0],source:"Native skin contact calibration "+spec.name};cache.rows.set(key,out);if(cache.rows.size>512)cache.rows.delete(cache.rows.keys().next().value);return out;
}

V.handContact06={solve,steady,blendPalette,digit,chain,flexAxis,turn,frame,pointing,reloadPalette,jointLimits};
})();
