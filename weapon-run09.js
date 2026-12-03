"use strict";
(()=>{
const V=Valley,B=V.weaponStance07,N=V.Najin.prototype,{point,direction,transform,multiply,plus,minus,times,unit,smooth,clamp,dot,cross}=V;
const mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t),base={update:B.update,adjust:B.adjustWeapon,yaw:B.torsoYaw,elbow:B.elbowPole};
function visible(a){const p=a.player,b=a.bike;return B.longGun(a.weaponKind05)&&!!p?.ownsLauncher&&!p.holstered&&!p.carried&&!p.swim.active&&!p.seat&&!p.tow06&&!p.waterRecover06&&!b?.riding&&!a.weaponRun09?.fall&&a.prone<.1&&a.duck<.1;}
function blocked(a){return a.weaponBusy07||a.weaponDoorUse07||a.weaponRunBlocked09;}
function weight(a){return visible(a)&&!blocked(a)?(a.weaponRun09?.amount??0)*(1-smooth(0,.40,a.weaponAim05??0)):0;}
function oneHand(a){return weight(a)>.001;}
B.update=function(a,p,b,fall,dt){const result=base.update(a,p,b,fall,dt),q=a.weaponRun09??={amount:0};q.fall=!!fall;q.active=visible(a)&&!blocked(a);q.target=q.active&&!p.longGunTwoHand10?smooth(3.2,4.15,Math.hypot(p.vx??0,p.vz??0))*(1-smooth(0,.40,a.weaponAim05??0)):0;q.amount+=(q.target-q.amount)*(1-Math.exp(-Math.max(0,dt)*10));if(!visible(a))q.amount=0;q.mode=oneHand(a)?"one-hand-high-carry":"normal";return result;};
B.torsoYaw=function(a){const previous=base.yaw(a),w=weight(a);return previous===null?previous:previous+(.08-previous)*w;};
B.elbowPole=function(a,side,s,w,pole){const old=base.elbow(a,side,s,w,pole);return side>0?mix(old,[.40,-.95,.12],weight(a)):old;};
function local(a,q){const root=a.root(a.player,a.bike),d=minus(q,[root[12],root[13],root[14]]);return[0,4,8].map(i=>dot(d,[root[i],root[i+1],root[i+2]]));}
B.adjustWeapon=function(a,m,kind,cam){base.adjust(a,m,kind);const w=weight(a);if(!w||!cam)return;const root=a.root(a.player,a.bike),body=multiply(V.animation.inverse(root),multiply(cam.toWorld,m)),from=V.animation.decompose(body),scale=Math.hypot(m[0],m[1],m[2]),palm=V.weaponAnchor05(m,kind==="rifle"?[.044,-.157,.058+.028/scale]:[.044,-.172,.063],1),pivot=point(body,palm),s=local(a,a.shoulderWorld(1)),phase=a.phase??0,target=plus(s,[.070+.008*Math.sin(phase),.075+.010*Math.sin(phase*2),-.135]),rotation=V.animation.decompose(transform([0,0,0],1.36,-.12,-.10)).slice(3,7),q=V.animation.slerp(from.slice(3,7),rotation,w),next=V.animation.matrix([0,0,0,...q,...from.slice(7,10)]);next.set(minus(mix(pivot,target,w),direction(next,palm)),12);m.set(multiply(V.animation.inverse(cam.toWorld),multiply(root,next)));a.weaponRunMatrix09=multiply(root,next);};
function prepareHeld(a,held,view){if(!oneHand(a))return;const left=held.opaque.find(x=>x.palette&&x.handSide===-1);if(left)a.weaponRunGrip09=multiply(view.toWorld,left.matrix??transform([0,0,0]));held.opaque=held.opaque.filter(x=>x.handSide!==-1);}
function freeWrist(a,side,wrist){if(side!==-1||!oneHand(a)||!a.weaponRunGrip09)return wrist;return mix(local(a,point(a.weaponRunGrip09,[0,0,0])),wrist,weight(a));}
function proper(m){const out=m.slice(),mirror=dot(cross(Array.from(m.slice(0,3)),Array.from(m.slice(4,7))),Array.from(m.slice(8,11)))<0;if(mirror)for(const i of[8,9,10])out[i]*=-1;return{q:V.animation.decompose(out).slice(3,7),mirror};}
function freeFrame(a,side,wrist,normal){if(side!==-1||!oneHand(a)||!a.weaponRunGrip09)return normal;const from=proper(a.weaponRunGrip09),to=proper(normal),q=V.animation.slerp(from.q,to.q,clamp(weight(a),0,1)),m=V.animation.matrix([0,0,0,...q,1,1,1]);if(to.mirror)for(const i of[8,9,10])m[i]*=-1;m.set(point(a.root(a.player,a.bike),wrist),12);return m;}
V.weaponRun09={weight,oneHand,visible,prepareHeld,freeWrist,freeFrame};
})();