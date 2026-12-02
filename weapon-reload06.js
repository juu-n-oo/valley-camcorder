"use strict";
(()=>{
const V=Valley,identity=()=>V.transform([0,0,0]),scale=m=>Math.hypot(m[0],m[1],m[2]),palm=(h,m)=>V.point(m,h.anchors.palm),unit=V.unit;
const pose=V.weaponHands.pinchPose,carTargets=V.weaponHands.carTargets;
V.weaponHands.pinchPose=function(parent,car,h){
 if(!h.canonical)return pose(parent,car,h);
 const f=unit(V.direction(car,[-1,0,0])),y=unit(V.direction(car,[0,1,0])),z=V.times(unit(V.cross(f,y)),-1),center=V.point(car,[0,.016,0]),at=V.plus(center,V.direction(V.handContact06.frame(car,h,1),[.0385,-.038,-.022]));
 const m=new Float32Array([...f,0,...y,0,...z,0,0,0,0,1]);m.set(V.minus(at,V.direction(m,h.anchors.palm)),12);m.nativeHand06=true;return m;
};
V.weaponHands.carTargets=function(car){
 if(!V.activeNajin?.canonical)return carTargets(car);
 const s=scale(car),pad=.0042/s;
 const targets=[[-.0172-pad,.012,-.015],[-.0172-pad,.003,.010],null,null,[.0172+pad,.016,-.005]].map(p=>p&&V.point(car,p));targets.reloadProfile06={name:"rifle:pinch",amount:1};return targets;
};
function offset(m,h,delta){const p=V.plus(palm(h,m),delta),n=m.slice();n.set(V.minus(p,V.direction(n,h.anchors.palm)),12);n.nativeHand06=true;return n;}
function blend(a,b,t,h,side=-1){const m=Float32Array.from(a,(x,i)=>x+(b[i]-x)*t);return V.handContact06.frame(m,h,side);}
function reach(out,h,m,grip,targets,pinch=0){return V.launcher.reach(out,h,m,grip,0,0,false,{side:-1,pinch,targets});}
function openingTargets(h,m,targets,amount){return targets.map((q,i)=>q?V.plus(V.times(V.point(m,h.digits[i].tip),1-amount),V.times(q,amount)):null);}
const sideSurfaceCache06=new WeakMap();
function serviceSurface06(mesh,p,n){const raw=V.meshSources.get(mesh);if(!raw)return p;let cache=sideSurfaceCache06.get(mesh);if(!cache)sideSurfaceCache06.set(mesh,cache=new Map());const key=[...p,...n].map(x=>Math.round(x*5000)).join(",");if(cache.has(key))return cache.get(key);const from=V.plus(p,V.times(n,.20)),ray=V.times(n,-1),v=raw.vertices,ids=raw.indices;let best=.40,found=false;for(let i=0;i<ids.length;i+=3){const ia=ids[i]*11,ib=ids[i+1]*11,ic=ids[i+2]*11,a=[v[ia],v[ia+1],v[ia+2]],u=[v[ib]-a[0],v[ib+1]-a[1],v[ib+2]-a[2]],w=[v[ic]-a[0],v[ic+1]-a[1],v[ic+2]-a[2]],h=V.cross(ray,w),det=V.dot(u,h);if(Math.abs(det)<1e-10)continue;const delta=V.minus(from,a),b=V.dot(delta,h)/det;if(b<0||b>1)continue;const q=V.cross(delta,u),c=V.dot(ray,q)/det;if(c<0||b+c>1)continue;const t=V.dot(w,q)/det;if(t>=0&&t<best){best=t;found=true;}}const result=found?V.plus(from,V.times(ray,best)):p;cache.set(key,result);if(cache.size>512)cache.delete(cache.keys().next().value);return result;}
function shellSurface06(parts,parent,at,normal){const inverse=V.animation.inverse(parent);let best=at,value=-Infinity;for(const p of parts){if(p.palette||p.handSide!==undefined||p.effect?.sleeve||!p.matrix)continue;const local=V.multiply(inverse,p.matrix),inv=V.animation.inverse(local),a=V.point(inv,at),n=unit(V.direction(inv,normal)),hit=serviceSurface06(p.mesh,a,n);const q=V.point(local,hit),projection=V.dot(V.minus(q,at),normal);if(projection>value){value=projection;best=q;}}return best;}
V.handContact06.rifleService=function(out,toy,matrix,view){
 const h=toy.weaponSupport,release=view.seatedCar?.release??0,carInfo=view.car??view.seatedCar,pressing=!!carInfo;let at=pressing?[carInfo.at[0]+.0172,carInfo.at[1]+.016,carInfo.at[2]]:view.hand.pad.slice();
 const approach=view.approach??V.smooth(-.04,.04,at[0]),angle=pressing?0:Math.PI*(1-approach),normalSource=[Math.cos(angle),0,Math.sin(angle)],normal=unit(V.direction(matrix,normalSource));if(!pressing)at=shellSurface06(out,matrix,at,normalSource);
 const target=V.plus(V.point(matrix,at),V.times(normal,.00010)),f=V.times(normal,-1),y=unit(V.direction(matrix,[0,1,0])),z=V.times(unit(V.cross(f,y)),-1),index=V.handContact06.pointing(h);let m=new Float32Array([...f,0,...y,0,...z,0,0,0,0,1]);m.set(V.minus(target,V.direction(m,index.skinContactPoint06)),12);m.nativeHand06=true;let targets=[target,null,null,null,null];targets.reloadProfile06={name:"rifle:point"};
 if(view.car&&view.car.push<1){const c=view.car,car=V.multiply(matrix,V.transform(c.at,0,c.yaw??0)),p=V.weaponHands.pinchPose(matrix,car,h),t=c.push,old=V.weaponHands.carTargets(car);m=blend(p,m,t,h);const tucked=V.handActing06.palette(h,.9);targets=old.map((q,i)=>i===0?V.plus(V.times(q,1-t),V.times(target,t)):q?V.plus(V.times(q,1-t),V.times(V.point(m,tucked.pads[i]),t)):null);targets.reloadProfile06={name:"rifle:pinchToPoint",amount:t};}
 if(release){m=offset(m,h,V.plus(V.times(normal,.10*release),V.direction(V.handContact06.frame(matrix,h,1),[0,-.05*release,.02*release])));targets=[V.point(m,index.skinContactPoint06),null,null,null,null];targets.reloadProfile06={name:"rifle:point"};}reach(out,h,m,.35,targets,1);
};
const surfaceCache=new WeakMap();
function surfaceTargets(h,m,spec,kind){let cache=surfaceCache.get(h);if(!cache)surfaceCache.set(h,cache=new Map());const key=kind+':'+spec.center.map(x=>Math.round(x*100000)).join(',')+':'+Math.round(spec.safe*100000);if(cache.has(key))return cache.get(key).map(p=>p&&V.point(m,p));const local=[];
 for(let i=0;i<4;i++){const d=h.digits[i],c=spec.center;let best=null;const candidates=[];
  if(kind==='cylinder'){for(let a=-1.55;a<=.55;a+=.045)candidates.push({p:[c[0]+spec.safe*Math.cos(a),c[1]+spec.safe*Math.sin(a),d.tip[2]],preference:Math.abs(a-.25)});}
  else {for(let y=c[1]+.025;y>=c[1]-.002;y-=.0015)candidates.push({p:[c[0]+spec.safe+.0042,y,d.tip[2]],preference:Math.abs(y-(c[1]+.018))*30});for(let x=c[0]+.002;x>=c[0]-.045;x-=.0015)candidates.push({p:[x,c[1]-spec.safe,d.tip[2]],preference:.5+Math.abs(x-(d.tip[0]-.012))*15});}
  for(const q of candidates){const fit=V.cycleFingerIK.solve(d,q.p,{...spec,positive:true});if(!fit||fit.clear<spec.safe-.00015||fit.error>.001)continue;const cost=q.preference+fit.angles.reduce((a,b)=>a+b*b,0)*.025;if(!best||cost<best.cost)best={p:q.p,cost};}
  local.push(best?.p??d.tip.slice());
 }
 if(kind==='cylinder'){const c=spec.center,d=h.digits[4];let best=null;for(let a=-2.7;a<-.8;a+=.08){const target=[c[0]+spec.safe*Math.cos(a),c[1]+spec.safe*Math.sin(a),d.tip[2]],q=V.handContact06.digit(d,target,[.08,.12,.12,.4],4),cost=q.error*1000+Math.abs(a+2)*.001;if(!best||cost<best.cost)best={target,cost};}local.push(best.target);}else local.push(null);
 cache.set(key,local);if(cache.size>128)cache.delete(cache.keys().next().value);return local.map(p=>p&&V.point(m,p));
}
function pistolContact(parent,h,magMatrix,grip,approach=1,release=0,cap=null){
 const s=scale(magMatrix),front=-.208,bottom=-.042,at=[-.0715-(.024+.018*(1-grip))/s,.045,front+.035/s];
 let m=V.weaponHands.pose(magMatrix,h,-1,at,[0,-1,0],[-1,0,0]);
 m=offset(m,h,V.direction(V.handContact06.frame(parent,h,1),[-.07*(1-approach+release),-.14*(1-approach+release),.025*(1-approach)]));
 const targets=h.digits.slice(0,4).map((d,i)=>V.point(magMatrix,i===3?[-.0715-.004/s,bottom+.009/s,at[2]-d.root[2]/s]:[-.0715+.010/s,bottom-.004/s,at[2]-d.root[2]/s]));
 targets.push(V.point(magMatrix,[-.0715-.006/s,.035,front+.006/s]));
 if(cap){const target=V.point(cap.matrix??cap,[-.074-.006/s,.028,0]),a=cap.amount??1;targets[4]=V.plus(V.times(targets[4],1-a),V.times(target,a));}
 const final=openingTargets(h,m,targets,grip);final.reloadProfile06={name:"pistol:grip",amount:grip,cap:cap?.amount??0,pop:cap?.pop??0};m=offset(m,h,V.direction(m,[0,-(V.weaponReloadPalettes06?.["pistol:grip"]?.palmOffset??.007),0]));return {m,targets:final,grip};
}
const pistol=V.launcher.assemble;
V.launcher.assemble=function(toy,parent,mounted,cycle,change,swim,motor,press=0,inspection=null,...rest){
 const out=pistol.call(this,toy,parent,mounted,cycle,change,swim,motor,press,inspection,...rest),h=toy.weaponSupport;
 if(!h?.canonical||!change)return out;
 out.opaque=out.opaque.filter(p=>p.handSide!==-1);
 const t=change.time,timing=change.timing,stashing=change.stashing,releaseAt=stashing?timing.stow:timing.toss;let mag,grip=0,approach=1,release=0,cap=null;
 if(t<releaseAt){mag=V.launcher.removalPose(parent,t,stashing);approach=V.smooth(.015,timing.grab,t);grip=V.smooth(.23,timing.grab,t);}
 else if(t>=timing.bring){mag=V.launcher.insertionPose(parent,t,timing);release=V.smooth(timing.seat,timing.end,t);grip=1-V.smooth(timing.seat+.03,timing.end-.015,t);if(change.uncap&&t>=timing.show-.07&&t<timing.capDrop+.15)cap={matrix:V.launcher.capPose(parent,Math.min(t,timing.capDrop)),pop:V.smooth(timing.pry,timing.capDrop,t),amount:V.smooth(timing.show-.07,timing.pry,t)*(1-V.smooth(timing.capDrop,timing.capDrop+.15,t))};}
 if(mag){const p=pistolContact(parent,h,mag,grip,approach,release,cap);reach(out.opaque,h,p.m,p.grip,p.targets,.65);}
 return out;
};
function smgContact(parent,h,mag,pickY,grip,release=0){
 const s=scale(mag),radius=.1125,at=[-radius-(.024+.018*(1-grip))/s,pickY,.005];let m=V.weaponHands.pose(mag,h,-1,at,[0,0,-1],[-1,0,0]);
 const rout=radius*s+.0055,cross=V.cycleGrip.local(m,V.point(mag,[0,pickY,0]));const targets=h.digits.slice(0,4).map((d,i)=>{const angle=[.32,.38,.02,-.48][i];return V.point(m,[cross[0]+rout*Math.cos(angle),cross[1]+rout*Math.sin(angle),d.tip[2]]);});
 targets.push(V.point(mag,[-radius*.55-.0042/s,pickY+.036/s,radius*.84+.0042/s]));
 if(release){const back=V.weaponHands.pose(parent,h,-1,[-.046,-.177,-.590]),t=release;m=offset(blend(m,back,t,h),h,V.direction(V.handContact06.frame(parent,h,1),[-.075*Math.sin(Math.PI*t),-.018*Math.sin(Math.PI*t),.038*Math.sin(Math.PI*t)]));if(t>.12&&t<.84)return {m,targets:null,grip:.15};const final=V.weaponHands.gripTargets(parent,[-.046,-.177,-.590],-1),a=V.smooth(.84,1,t),b=1-V.smooth(0,.12,t);for(let i=0;i<5;i++)targets[i]=t<.5?V.plus(V.times(V.point(m,h.digits[i].tip),1-b),V.times(targets[i],b)):V.plus(V.times(V.point(m,h.digits[i].tip),1-a),V.times(final[i],a));}
 const center=V.cycleGrip.local(m,V.point(mag,[0,pickY,0])),spec={kind:"cylinder",center,safe:radius*s+.0055},safeTargets=release<.001&&grip>.7?surfaceTargets(h,m,spec,"cylinder"):targets,final=openingTargets(h,m,safeTargets,grip);if(release<.001&&grip>.7)final.contact06=spec;if(release<.001){final.reloadProfile06={name:"smg:grip",amount:grip};m=offset(m,h,V.direction(m,[0,-(V.weaponReloadPalettes06?.["smg:grip"]?.palmOffset??.004),0]));}if(release>=.84){final.weaponContact05=true;final.steadyAmount06=V.smooth(.84,1,release);}return {m,targets:final,grip};
}
const smg=V.spiral.assemble;
V.spiral.assemble=function(toy,parent,mounted,cycle,change,swim,motor,press=0,inspection=null,aim=0,...rest){
 const out=smg.call(this,toy,parent,mounted,cycle,change,swim,motor,press,inspection,aim,...rest),h=toy.weaponSupport;
 if(!h?.canonical||!change)return out;
 out.opaque=out.opaque.filter(p=>p.handSide!==-1);
 const t=change.time,r=V.spiral.reload,end=change.stashing?r.stow:r.toss;let mag,grip=1,release=0,pick=-.29;
 if(t<end&&!change.outgoing.missing){mag=V.spiral.removalPose(parent,t,change.stashing);grip=V.smooth(.1,r.grab,t);}
 else if(t>=r.pocket){mag=V.spiral.insertionPose(parent,Math.min(t,r.seat),change.uncap);release=V.smooth(r.tap+.03,r.end,t);pick=-.30;grip=1;}
 if(mag){const p=smgContact(parent,h,mag,pick,grip,release);reach(out.opaque,h,p.m,p.grip,p.targets,.55);}
 return out;
};
V.weaponReload06={pistolContact,smgContact,blend};
})();
