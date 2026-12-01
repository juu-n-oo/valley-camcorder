"use strict";
(()=>{
const V=Valley,P=V.bicycle.World.prototype,N=V.Najin.prototype,states=new WeakMap();
const mix=(a,b,t)=>a.map((x,i)=>x+(b[i]-x)*t),ease=t=>{t=V.clamp(t,0,1);return t*t*(3-2*t)};
const active=b=>b?.ragdoll?.canonical&&!b.ragdoll.done;
function data(a,b){let s=states.get(b??a);if(!s)states.set(b??a,s={state:"WalkingFirstPerson",fall:null,age:0,last:null,returning:false});return s;}
function sync(a,b,p){
 const s=data(a,b),r=b?.ragdoll;
 if(active(b)){
  if(s.fall!==r){s.fall=r;s.from=s.last;s.age=0;s.returning=false;}
  a.thirdPerson=true;s.state=r.getup?"GroundRecoveryThirdPerson":"FallingThirdPerson";
 }else if(s.fall){
  s.fall=null;s.returning=true;s.from=s.last;s.age=0;a.thirdPerson=true;s.state="WalkingFirstPerson";
 }else if(!s.returning)s.state=b?.riding?(b.sim.mountAge<3.9?"MountingFirstPerson":a.thirdPerson?"RidingThirdPerson":"RidingFirstPerson"):a.thirdPerson?"WalkingThirdPerson":"WalkingFirstPerson";
 a.cameraState06=s.state;if(b)b.cameraState06=s.state;return s;
}
function blend(from,to,t,aspect){
 if(!from||t>=1)return to;t=ease(t);
 const ay=Math.atan2(from.forward[0],-from.forward[2]),by=Math.atan2(to.forward[0],-to.forward[2]),ap=Math.asin(V.clamp(from.forward[1],-1,1)),bp=Math.asin(V.clamp(to.forward[1],-1,1));
 const fov=(Math.atan(from.frustum[1])*(1-t)+Math.atan(to.frustum[1])*t)*360/Math.PI;
 return V.camera(mix(from.at,to.at,t),ay+Math.atan2(Math.sin(by-ay),Math.cos(by-ay))*t,ap+(bp-ap)*t,fov,aspect);
}
function protectedChase(b,cam,aspect){
 const m=b.ragdoll.worldMats,focus=m?[m[1][12],m[1][13],m[1][14]]:V.plus(cam.at,V.times(cam.forward,1));
 let at=cam.at.slice(),fraction=1;
 for(const offset of [[0,0,0],[.12,0,0],[-.12,0,0],[0,.12,0]]){
  const hit=V.world.traceShot(b.world,V.plus(focus,offset),V.plus(at,offset),false);if(hit)fraction=Math.min(fraction,Math.max(.10,hit.fraction-.055));
 }
 if(fraction<1)at=mix(focus,at,fraction);
 const floor=V.bicycleContact.install(b).ground(at[0],at[2],at[1]+.08);if(Number.isFinite(floor))at[1]=Math.max(at[1],floor+.16);
 return V.camera(at,Math.atan2(cam.forward[0],-cam.forward[2]),Math.asin(V.clamp(cam.forward[1],-1,1)),Math.atan(cam.frustum[1])*360/Math.PI,aspect);
}
const api=V.view06={
 data,sync,
 tick(a,b,p,dt){const s=sync(a,b,p);s.age+=Math.max(0,dt);if(s.returning&&s.age>=.28){s.returning=false;s.from=null;a.thirdPerson=false;s.state="WalkingFirstPerson";a.cameraState06=s.state;if(b)b.cameraState06=s.state;}},
 resolve(a,b,p,aspect,map,base){
  const s=sync(a,b,p);let target;
  if(active(b))target=protectedChase(b,V.canonicalFall.camera(b,p,aspect,true),aspect);
  else if(s.returning)target=V.bicycleRev04.walkingCamera(a,p,b,aspect,p.holstered?null:56);
  else target=base();
  let cam=active(b)||s.returning?blend(s.from,target,s.age/(s.returning?.28:.30),aspect):target;
  if(active(b))cam=protectedChase(b,cam,aspect);
  s.last=cam;s.hideHead=false;
  if(active(b)&&b.ragdoll.worldMats){const h=b.ragdoll.worldMats[2];s.hideHead=Math.hypot(cam.at[0]-h[12],cam.at[1]-h[13],cam.at[2]-h[14])<.36;}
  if(s.returning){const h=a.bodyMats?.[2],root=a.root(p,b);if(h){const pos=V.point(root,[h[12],h[13],h[14]]);s.hideHead=Math.hypot(...V.minus(cam.at,pos))<.36;}}
  return cam;
 },
 mounted(a,b){const s=data(a,b);s.fall=null;s.returning=false;s.from=null;a.thirdPerson=false;s.state="MountingFirstPerson";a.cameraState06=b.cameraState06=s.state;}
};
const mount=P.mount;P.mount=function(p){const ok=mount.call(this,p);if(ok&&V.activeNajin)api.mounted(V.activeNajin,this);return ok;};
const update=N.update;N.update=function(dt,p,b,fall){update.call(this,dt,p,b,fall);api.tick(this,b,p,dt);};
const render=N.render;N.render=function(p,b,fall){const s=data(this,b),third=this.thirdPerson;try{if(s.hideHead&&(active(b)||s.returning))this.thirdPerson=false;return render.call(this,p,b,fall);}finally{this.thirdPerson=third;}};
})();
