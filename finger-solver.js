"use strict";
(()=>{
const V=Valley,cache=new Map(),defaultBounds=[[-1.535,.10],[-1.78,.10],[-1.36,.10]],defaultCenter=[.092,-.0272],defaultSafe=.0208;
function rot(q,a,c){const x=q[0]-c[0],y=q[1]-c[1],C=Math.cos(a),S=Math.sin(a);return [c[0]+C*x-S*y,c[1]+S*x+C*y,q[2]];}
function chain(d,angles,spread){const q=[...d.joints,d.tip].map(x=>x.slice());for(let j=0;j<3;j++)for(let k=j+1;k<4;k++)q[k]=rot(q[k],angles[j],q[j]);const C=Math.cos(spread),S=Math.sin(spread),root=d.root;return q.map(p=>{const x=p[0]-root[0],z=p[2]-root[2];return [root[0]+C*x+S*z,p[1],root[2]-S*x+C*z]});}
function radialDistance(a,b,center=defaultCenter,kind="cylinder"){if(kind==="corner"){let clear=Infinity;for(let k=0;k<=12;k++){const x=a[0]+(b[0]-a[0])*k/12-center[0],y=a[1]+(b[1]-a[1])*k/12-center[1];const dist=x>=0&&y<=0?Math.hypot(x,y):x>=0?x:y<=0?-y:-Math.min(-x,y);clear=Math.min(clear,dist);}return clear;}const x=b[0]-a[0],y=b[1]-a[1],t=V.clamp(((center[0]-a[0])*x+(center[1]-a[1])*y)/(x*x+y*y),0,1);return Math.hypot(a[0]+t*x-center[0],a[1]+t*y-center[1]);}
function solve(d,target,options=null){const bounds=options?.positive?[[-.05,1.535],[0,1.78],[0,1.36]]:defaultBounds,center=options?.center??defaultCenter,safe=options?.safe??defaultSafe;
const key=d.name+":"+target.map(x=>x.toFixed(5)).join(",")+":"+(options?JSON.stringify([options.kind,center.map(x=>Math.round(x*100000)),Math.round(safe*100000)]):"legacy");if(cache.has(key))return cache.get(key);
const root=d.root,A=target[0]-root[0],B=target[2]-root[2],C=d.tip[2]-root[2],radius=Math.hypot(A,B);
if(radius<Math.abs(C)-.000001)return null;
const spread=V.clamp(Math.asin(V.clamp(C/Math.max(.000001,radius),-1,1))-Math.atan2(B,A),-.64,.64),cs=Math.cos(spread),sn=Math.sin(spread),un=[root[0]+cs*A-sn*B,target[1],d.tip[2]],q=d.joints;
const l1=Math.hypot(q[2][0]-q[1][0],q[2][1]-q[1][1]),l2=Math.hypot(d.tip[0]-q[2][0],d.tip[1]-q[2][1]),r1=Math.atan2(q[2][1]-q[1][1],q[2][0]-q[1][0]),r2=Math.atan2(d.tip[1]-q[2][1],d.tip[0]-q[2][0]);let best=null;
for(let a0=bounds[0][0];a0<=bounds[0][1];a0+=.008){const end=rot(q[1],a0,q[0]),dx=un[0]-end[0],dy=un[1]-end[1],c=(dx*dx+dy*dy-l1*l1-l2*l2)/(2*l1*l2);if(Math.abs(c)>1)continue;
for(const sign of [-1,1]){const elbow=sign*Math.acos(c),theta=Math.atan2(dy,dx)-Math.atan2(l2*Math.sin(elbow),l1+l2*Math.cos(elbow)),angles=[a0,theta-r1-a0,elbow-r2+r1];if(angles.some((x,i)=>x<bounds[i][0]||x>bounds[i][1]))continue;
const points=chain(d,angles,spread),clear=Math.min(...points.slice(0,3).map((a,i)=>radialDistance(a,points[i+1],center,options?.kind))),error=Math.hypot(...V.minus(points[3],target)),cost=Math.pow(Math.max(0,safe-clear),2)*100+error*error*100+angles.reduce((a,b)=>a+b*b,0)*.000000005;
if(!best||cost<best.cost)best={angles,spread,clear,error,cost,points};}}
if(cache.size>2048)cache.clear();cache.set(key,best);return best;
}
function pose(d,angles,spread=0){const turn=V.bicycleRev04.turn;let m=turn([0,1,0],spread,d.root),mats=[];for(let j=0;j<3;j++){m=V.multiply(m,turn([0,0,1],angles[j],d.joints[j]));mats.push(m);}return {mats,tip:V.point(mats[2],d.tip)};}
V.cycleFingerIK={solve,pose,chain,safeRadius:defaultSafe};
})();
