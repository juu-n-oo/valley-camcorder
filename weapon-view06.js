"use strict";
(()=>{
const V=Valley;
const sights={rifle:{rear:[0,.167,.098],front:[0,.132,-1.249]},smg:{rear:[0,.147,-.06],front:[0,.147,-1.34]},pistol:{rear:[0,.123,-.06],front:[0,.123,-.503]}};
function between(a,b){a=V.unit(a);b=V.unit(b);const c=V.clamp(V.dot(a,b),-1,1),v=V.cross(a,b),n=Math.hypot(...v);if(n<1e-7)return V.transform([0,0,0]);const [x,y,z]=V.times(v,1/n),s=n,t=1-c;return new Float32Array([t*x*x+c,t*x*y+s*z,t*x*z-s*y,0,t*x*y-s*z,t*y*y+c,t*y*z+s*x,0,t*x*z+s*y,t*y*z-s*x,t*z*z+c,0,0,0,0,1]);}
function prepare(m,kind,aim){
 const w=V.smooth(.05,.995,aim),s=sights[kind];if(!s||w<=0)return null;
 const localAxis=V.minus(s.front,s.rear),from=V.direction(m,localAxis),to=V.unit(V.plus(V.times(V.unit(from),1-w),[0,0,-w])),rotation=between(from,to),old=[m[12],m[13],m[14]],q=V.multiply(rotation,m);q.set(old,12);m.set(q);
 const rear=V.point(m,s.rear);m[12]-=rear[0]*w;m[13]-=rear[1]*w;
 return {weight:w,xy:[m[12],m[13]],sight:s};
}
function depth(fitted,constraints,radius,state){
 if(!state||state.weight<.999)return fitted;
 const [x,y]=state.xy;let low=-Infinity,high=Infinity;
 for(const c of constraints){const dx=x-c.center[0],dy=y-c.center[1],v=radius*radius-dx*dx-dy*dy;if(v<0)return fitted;const dz=Math.sqrt(v);low=Math.max(low,c.center[2]-dz);high=Math.min(high,c.center[2]+dz);}
 if(low>high)return fitted;
 return [x,y,Math.min(high,low+.001)];
}
function fixedDepth(desired,constraints,radius){let low=-Infinity,high=Infinity;const [x,y,z]=desired;for(const c of constraints){const dx=x-c.center[0],dy=y-c.center[1],r=radius*radius-dx*dx-dy*dy;if(r<0)return null;const dz=Math.sqrt(r);low=Math.max(low,c.center[2]-dz);high=Math.min(high,c.center[2]+dz);}if(low>high)return null;return[x,y,V.clamp(z,low+.00001,high-.00001)];}
V.weaponView06={prepare,depth,fixedDepth,sights};
})();
