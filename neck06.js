"use strict";
(()=>{
const V=Valley,at=m=>[m[12],m[13],m[14]];
const limits={pitch:[-.95,1.10],yaw:[-1.20,1.20],roll:[-.28,.28]};
function angles(m){return [Math.asin(V.clamp(-m[9],-1,1)),Math.atan2(m[8],m[10]),Math.atan2(m[1],m[5])];}
function bounded(a,flipped=false){return [V.clamp(a[0],flipped?-limits.pitch[1]:limits.pitch[0],flipped?-limits.pitch[0]:limits.pitch[1]),V.clamp(a[1],...limits.yaw),V.clamp(a[2],...limits.roll)];}
function frame(parent,neckAt,headOffset,requested,flipped=false){
 const a=bounded(requested,flipped),neck=V.multiply(parent,V.transform([0,0,0],a[0]*.54,a[1]*.54,a[2]*.5));neck.set(neckAt,12);
 const head=V.multiply(parent,V.transform([0,0,0],...a));head.set(V.point(neck,headOffset),12);
 return {head,neck,angles:a,requested:requested.slice()};
}
function limit(m){
 if(!m?.[1]||!m[2]||!m[16])return;
 const relative=V.multiply(V.animation.inverse(m[1]),m[2]),a=bounded(angles(relative)),head=V.multiply(m[1],V.transform([0,0,0],...a)),neck=V.multiply(m[1],V.transform([0,0,0],a[0]*.54,a[1]*.54,a[2]*.5));
 head.set(at(m[2]),12);neck.set(at(m[16]),12);m[2]=head;m[16]=neck;
}
V.neck06={limits,angles,bounded,frame,limit,description:"Authored game joint limits; neck shares 54% of look rotation, head supplies the remainder. Rear view does not alter these bones."};
})();
