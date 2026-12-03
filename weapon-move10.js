"use strict";
(()=>{
const V=Valley,B=V.weaponStance07,{point,direction,transform,multiply,plus,minus,dot,smooth,clamp}=V;
const mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
const base={update:B.update,adjust:B.adjustWeapon,pitch:B.torsoPitch,head:B.headProne,yaw:B.torsoYaw,elbow:B.elbowPole};
function allowed(a){return V.weaponRun09.visible(a)&&!a.weaponBusy07&&!a.weaponDoorUse07&&!a.weaponMoveBlocked10;}
function motion(a){return allowed(a)?(a.weaponMove10?.motion??0)*(1-V.weaponRun09.weight(a)):0;}
function carry(a){const q=a.weaponMove10;return q&&allowed(a)&&!a.weaponShooting10?q.carry*(1-V.weaponRun09.weight(a))*(1-smooth(.02,.80,a.weaponAim05??0)):0;}
B.update=function(a,p,b,fall,dt){
 const previous=base.update(a,p,b,fall,dt),q=a.weaponMove10??={motion:0,carry:0,engaged:0};
 const speed=Math.hypot(p.vx??0,p.vz??0),on=Number(allowed(a))*smooth(.10,.65,speed),aim=Number((a.weaponAim05??0)>.04||!!a.weaponShooting10),rate=1-Math.exp(-Math.max(0,dt)*11);
 const selected=p.longGunTwoHand10?1:1-smooth(3.2,4.15,speed);
 q.motion+=(on-q.motion)*rate;q.carry+=(on*selected*(1-aim)-q.carry)*rate;q.engaged+=(on*aim-q.engaged)*rate;
 q.run=smooth(2.8,4.8,speed);q.active=!!on;
 q.mode=!q.active?"normal":q.engaged>.5?"moving-aim-fire":V.weaponRun09.weight(a)>.5?"one-hand-run":speed>3.2&&p.longGunTwoHand10?"two-hand-run":"two-hand-walk";
 return previous;
};
function lean(a){const q=a.weaponMove10;return q?(.055+.025*q.run+.080*q.engaged)*motion(a):0;}
B.torsoPitch=function(a){return base.pitch(a)-lean(a);};
B.headProne=function(a,swim){return base.head(a,swim)+lean(a)*Math.cos(a.weaponTorsoYaw06??0)*180/Math.PI;};
B.torsoYaw=function(a){const old=base.yaw(a),q=a.weaponMove10,w=motion(a);return old===null||!q?old:old+(.28-.03*q.run-old)*w*(1-q.engaged);};
B.elbowPole=function(a,side,s,w,pole){const old=base.elbow(a,side,s,w,pole),q=a.weaponMove10;if(!q)return old;const ready=[side*.44,-.80,.14],engaged=[side*(side>0?.58:.45),side>0?-.58:-.82,.08];return mix(old,mix(ready,engaged,q.engaged),motion(a));};
function local(root,world){const d=minus(world,[root[12],root[13],root[14]]);return[0,4,8].map(i=>dot(d,[root[i],root[i+1],root[i+2]]));}
B.adjustWeapon=function(a,m,kind,cam){
 base.adjust(a,m,kind,cam);const w=carry(a),q=a.weaponMove10;
 if(w<1e-5||!cam){a.weaponMoveMatrix10=null;return;}
 const root=a.root(a.player,a.bike),body=multiply(V.animation.inverse(root),multiply(cam.toWorld,m)),from=V.animation.decompose(body),scale=Math.hypot(m[0],m[1],m[2]);
 const palm=V.weaponAnchor05(m,kind==="rifle"?[.044,-.157,.058+.028/scale]:[.044,-.172,.063],1),pivot=point(body,palm),shoulder=local(root,a.shoulderWorld(1)),phase=a.phase??0;
 const target=plus(shoulder,[-.030,-.220-.025*q.run,-.170+.008*Math.sin(phase)]),rotation=V.animation.decompose(transform([0,0,0],.48-.60*q.run,.68-.26*q.run,-.10-.12*q.run)).slice(3,7);
 const next=V.animation.matrix([0,0,0,...V.animation.slerp(from.slice(3,7),rotation,clamp(w,0,1)),...from.slice(7,10)]);
 next.set(minus(mix(pivot,target,w),direction(next,palm)),12);m.set(multiply(V.animation.inverse(cam.toWorld),multiply(root,next)));
 a.weaponMoveMatrix10=multiply(root,next);
};
V.weaponMove10={allowed,motion,carry};
})();
