"use strict";
(()=>{
const V=Valley,cache=new WeakMap();
function pack(palette){
 const out=new Float32Array(palette.length);
 for(let n=0;n<palette.length;n+=16){
  const m=palette.subarray(n,n+16),q=V.animation.decompose(m).slice(3,7),[x,y,z,w]=q,t=[m[12],m[13],m[14]];
  out.set(q,n);out.set([.5*(t[0]*w+t[1]*z-t[2]*y),.5*(t[1]*w+t[2]*x-t[0]*z),.5*(t[2]*w+t[0]*y-t[1]*x),-.5*(t[0]*x+t[1]*y+t[2]*z)],n+4);
 }out.dualSkin15=true;return out;
}
function cached(palette){if(palette.dualSkin15)return palette;let q=cache.get(palette);if(!q)cache.set(palette,q=pack(palette));return q;}
function blend(joints,weights,palette){
 const p=cached(palette),q=[0,0,0,0],d=[0,0,0,0],ref=Array.from(p.subarray(joints[0]*16,joints[0]*16+4));
 for(let k=0;k<4;k++){if(weights[k]<=0)continue;const at=joints[k]*16,sign=ref.reduce((s,x,i)=>s+x*p[at+i],0)<0?-1:1,w=weights[k]*sign;for(let i=0;i<4;i++){q[i]+=p[at+i]*w;d[i]+=p[at+4+i]*w;}}
 const len=Math.max(1e-9,Math.hypot(...q));for(let i=0;i<4;i++){q[i]/=len;d[i]/=len;}const dot=q.reduce((s,x,i)=>s+x*d[i],0);for(let i=0;i<4;i++)d[i]-=q[i]*dot;return{q,d};
}
function rotate(q,p){const a=q.slice(0,3),t=V.times(V.cross(a,p),2);return V.plus(p,V.plus(V.times(t,q[3]),V.cross(a,t)));}
function point(p,joints,weights,palette){const{q,d}=blend(joints,weights,palette),a=q.slice(0,3),b=d.slice(0,3),t=V.times(V.plus(V.minus(V.times(b,q[3]),V.times(a,d[3])),V.cross(a,b)),2);return V.plus(rotate(q,p),t);}
function normal(n,joints,weights,palette){return rotate(blend(joints,weights,palette).q,n);}
V.skinning15={pack,cached,blend,rotate,point,normal,description:"Rigid dual-quaternion blending preserves the original rig and joint volume."};
})();
