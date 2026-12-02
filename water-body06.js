"use strict";
(()=>{
const V=Valley,N=V.Najin.prototype,root=N.root,render=N.render,camera=N.camera,EYE=[.0006557918618947963,.12825414096536125,-.16138185604342534],ease=t=>{t=V.clamp(t,0,1);return t*t*(3-2*t)},mix=(a,b,t)=>a+(b-a)*t,water=(p)=>V.world.waterLevel?.(p.x,p.z)??-1e6;
const fall=b=>b?.ragdoll?.canonical&&!b.ragdoll.done;
N.root=function(p,b){const m=root.call(this,p,b);if(!b?.riding&&!fall(b)&&this.__waterRootActive06&&Number.isFinite(this.__waterRootY06))m[13]=this.__waterRootY06;return m;};
function groundLift(a,p,b,y){
 const source=typeof NajinNativeHulls05!=="undefined"?NajinNativeHulls05:globalThis.NajinNativeHulls05;if(!source||!b)return 0; const r=V.transform([p.x,y,p.z],0,-p.yaw),contact=V.bicycleContact.install(b),stamp=[a.age,b.sim.time,p.x,p.z,p.yaw,y].join("|");let cache=a.__waterLiftCache08;if(!cache||cache.stamp!==stamp||cache.world!==b.world)cache=a.__waterLiftCache08={stamp,world:b.world,groups:new Map()};let lift=0;
 for(const group of source.groups){const bone=a.bodyMats[group.bone];if(!bone)continue;const key=Array.from(bone).join("|"),saved=cache.groups.get(group);if(saved?.key===key){lift=Math.max(lift,saved.lift);continue;}let partLift=0;for(const q of group.points){const world=V.point(r,V.point(bone,q)),floor=contact.ground(world[0],world[2],world[1]+.03),depth=floor+.003-world[1];a.waterGroundQueries08=(a.waterGroundQueries08??0)+1;if(depth>partLift)partLift=depth;}cache.groups.set(group,{key,lift:partLift});lift=Math.max(lift,partLift);}
 return lift;
}
function capture(a,p,b){const h=a.bodyMats?.[2];if(h)a.__physicalEyeWorld06=V.point(V.multiply(a.root(p,b),h),EYE);}
N.render=function(p,b,fallState){
 const active=!b?.riding&&!fall(b)&&(p.swim.active||this.__waterRootActive06&&(p.swim.amount??0)>.002);
 if(!active){this.__waterRootActive06=false;this.__waterRootY06=null;const out=render.call(this,p,b,fallState);capture(this,p,b);return out;}
 if(!this.__waterRootActive06){this.__waterRootActive06=true;this.__waterRootY06=p.feet;this.__waterEntryAge06=this.age;this.__waterEntryEye06=p.waterEntryEye06?.slice()??this.__physicalEyeWorld06?.slice();p.waterEntryEye06=null;}
 let out=render.call(this,p,b,fallState),head=this.bodyMats[2],eyeRelative=V.point(head,EYE),desired=water(p)+.24-(p.swim.depth??0)+.010*Math.sin(p.swim.phase??0)*(p.swim.power??0),entry=ease((this.age-this.__waterEntryAge06)/.35);
 if(p.swim.active&&this.__waterEntryEye06&&entry<1)desired=mix(this.__waterEntryEye06[1],desired,entry);
 if(!p.swim.active)desired=mix(p.feet+eyeRelative[1],desired,V.clamp(p.swim.amount??0,0,1));
 let target=desired-eyeRelative[1],lift=groundLift(this,p,b,target);target+=lift;
 if(lift>.00001&&p.swim.active&&(p.swim.depth??0)>0){p.swim.depth=Math.max(0,p.swim.depth-lift);p.swim.targetDepth=Math.min(p.swim.targetDepth??p.swim.depth,p.swim.depth);}
 this.__waterRootY06=target;this.waterGroundCorrection06=lift;out=render.call(this,p,b,fallState);capture(this,p,b);this.waterEyeError06=Math.abs(this.__physicalEyeWorld06[1]-(desired+lift));return out;
};
N.camera=function(p,b,aspect,map){
 if(!b?.riding&&!fall(b)&&(p.swim.active||p.tow06)){
  this.render(p,b,null);const root=this.root(p,b),chest=this.bodyMats?.[1],focus=chest?V.point(root,Array.from(chest.slice(12,15))):[p.x,p.feet+.8,p.z],back=[-Math.sin(p.yaw)*2.15,.62,Math.cos(p.yaw)*2.15];let at=V.plus(focus,back);
  const hit=V.world.traceShot?.(map??b.world,focus,at,false);if(hit)at=V.plus(focus,V.times(V.minus(at,focus),Math.max(.12,hit.fraction-.05)));
  const floor=V.bicycleContact.install(b).ground(at[0],at[2],at[1]+.04);if(Number.isFinite(floor))at[1]=Math.max(at[1],floor+.17);const d=V.unit(V.minus(focus,at));return V.camera(at,Math.atan2(d[0],-d[2]),Math.asin(V.clamp(d[1],-1,1)),64,aspect);
 }
 return camera.call(this,p,b,aspect,map);
};
V.waterBody06={eye:EYE,groundLift,capture};
})();