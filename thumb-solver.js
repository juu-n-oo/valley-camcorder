"use strict";
(()=>{
const V=Valley,{point,direction,multiply,minus,dot,cross,unit,clamp}=V;
const caches=new WeakMap();
function solve(d,target){let cache=caches.get(d);if(!cache)caches.set(d,cache=new Map());const key=target.map(x=>Math.round(x*10000)).join(",");if(cache.has(key))return cache.get(key);
 const turn=(p,axis,a)=>V.bicycleRev04.turn(axis,a,p);
 function evaluate(angles,spread){let m=turn(d.root,[0,1,0],spread),mats=[],parents=[];for(let j=0;j<3;j++){parents.push(m);m=multiply(m,turn(d.joints[j],[0,0,1],angles[j]));mats.push(m);}return {mats,parents,tip:point(mats[2],d.tip)};}
 let best=null;
 for(const seed of [0,.6,-.6,1.2]){
  const angles=[-.12,-.28,-.28];let spread=seed,q;
  for(let pass=0;pass<52;pass++){
   q=evaluate(angles,spread);
   if(Math.hypot(...minus(q.tip,target))<.00003)break;
   for(let j=2;j>=0;j--){
    q=evaluate(angles,spread);const pivot=point(q.mats[j],d.joints[j]),axis=unit(direction(q.parents[j],[0,0,1])),a=minus(q.tip,pivot),b=minus(target,pivot),u=minus(a,V.times(axis,dot(a,axis))),v=minus(b,V.times(axis,dot(b,axis))),delta=clamp(Math.atan2(dot(axis,cross(u,v)),dot(u,v)),-.20,.20);
    angles[j]=clamp(angles[j]+delta,[-.95,-1.3,-1.35][j],[.28,.16,.12][j]);
   }
   q=evaluate(angles,spread);const axis=[0,1,0],a=minus(q.tip,d.root),b=minus(target,d.root),u=[a[0],0,a[2]],v=[b[0],0,b[2]],delta=clamp(Math.atan2(dot(axis,cross(u,v)),dot(u,v)),-.20,.20);spread=clamp(spread+delta,-1.45,1.45);
  }
  q=evaluate(angles,spread);const error=Math.hypot(...minus(q.tip,target));
  if(!best||error<best.error)best={...q,error,angles:angles.slice(),spread};
  if(error<.00003)break;
 }
 if(cache.size>=512)cache.delete(cache.keys().next().value);cache.set(key,best);return best;
}
V.canonicalThumbIK=solve;
})();
