"use strict";
(()=>{
const V=Valley,B=V.weaponStance07,{point,direction,transform,multiply,plus,minus,dot,cross,smooth,clamp}=V;
const mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
const base={update:B.update,adjust:B.adjustWeapon,pitch:B.torsoPitch,head:B.headProne,yaw:B.torsoYaw,elbow:B.elbowPole};
function allowed(a){const p=a.player,b=a.bike;return a.weaponKind05==="pistol"&&!!p?.ownsLauncher&&!p.holstered&&!p.carried&&!p.swim.active&&!p.seat&&!p.tow06&&!p.waterRecover06&&!b?.riding&&!a.weaponRun09?.fall&&!p.prone&&a.prone<.1&&a.duck<.1&&!a.weaponBusy07&&!a.weaponDoorUse07&&!a.weaponMoveBlocked10;}
function motion(a){return allowed(a)?a.pistolMove11?.motion??0:0;}
function carry(a){return allowed(a)&&!a.weaponShooting10?(a.pistolMove11?.carry??0)*(1-smooth(.45,.995,a.weaponAim05??0))*(1-(V.locomotion14?.compact(a)??0))*(1-(V.locomotion14?.waterCarry(a)??0)):0;}
function oneHand(a){return carry(a)>.001;}
function freeAmount(a){return a.player?.pistolOneHand08?motion(a):carry(a);}
B.update=function(a,p,b,fall,dt){
 const previous=base.update(a,p,b,fall,dt),q=a.pistolMove11??={motion:0,carry:0,engaged:0,run:0};
 const speed=Math.hypot(p.vx??0,p.vz??0),on=Number(allowed(a))*smooth(.10,.65,speed),aim=Number((a.weaponAim05??0)>.04||!!a.weaponShooting10),rate=1-Math.exp(-Math.max(0,dt)*11);
 q.motion+=(on-q.motion)*rate;q.carry+=(on*(1-aim)-q.carry)*rate;q.engaged+=(on*aim-q.engaged)*rate;q.run=smooth(2.8,4.8,speed);
 q.active=!!on;q.mode=!q.active?"normal":aim?(p.pistolOneHand08?"one-hand-moving-aim":"two-hand-moving-aim"):speed>3.2?"compact-run":"low-walk";
 return previous;
};
function lean(a){const q=a.pistolMove11;return q?(.020+.035*q.run+.030*q.engaged)*motion(a):0;}
B.torsoPitch=function(a){return base.pitch(a)-lean(a);};
B.headProne=function(a,swim){return base.head(a,swim)+lean(a)*Math.cos(a.weaponTorsoYaw06??0)*180/Math.PI;};
B.torsoYaw=function(a){const old=base.yaw(a),q=a.pistolMove11;return old===null||!q?old:old+(.10-old)*motion(a)*(1-q.engaged);};
B.elbowPole=function(a,side,s,w,pole){const old=base.elbow(a,side,s,w,pole),q=a.pistolMove11;if(!q||side<0)return old;return mix(old,[.32,-.91,.10],carry(a));};
function local(root,world){const d=minus(world,[root[12],root[13],root[14]]);return[0,4,8].map(i=>dot(d,[root[i],root[i+1],root[i+2]]));}
B.adjustWeapon=function(a,m,kind,cam){
 base.adjust(a,m,kind,cam);const w=carry(a),q=a.pistolMove11;
 if(w<1e-5||!cam){a.pistolMoveMatrix11=null;return;}
 const root=a.root(a.player,a.bike),body=multiply(V.animation.inverse(root),multiply(cam.toWorld,m)),from=V.animation.decompose(body);
 const palm=V.weaponAnchor05(m,[.044,-.138,.058],1),pivot=point(body,palm),shoulder=local(root,a.shoulderWorld(1)),phase=a.phase??0,run=q.run;
 const target=plus(shoulder,[.080+.008*Math.sin(phase)*run,-.355+.215*run+.008*Math.sin(2*phase)*run,.015-.190*run+.020*Math.sin(phase)*run]);
 const rotation=V.animation.decompose(transform([0,0,0],-.92+1.18*run,-.08,.10+.07*run)).slice(3,7),next=V.animation.matrix([0,0,0,...V.animation.slerp(from.slice(3,7),rotation,clamp(w,0,1)),...from.slice(7,10)]);
 next.set(minus(mix(pivot,target,w),direction(next,palm)),12);m.set(multiply(V.animation.inverse(cam.toWorld),multiply(root,next)));a.pistolMoveMatrix11=multiply(root,next);
};
function freeWrist(a,side,gait,stationary){return side===-1?mix(stationary,gait,clamp(freeAmount(a),0,1)):stationary;}
function proper(m){const out=m.slice(),mirror=dot(cross(Array.from(m.slice(0,3)),Array.from(m.slice(4,7))),Array.from(m.slice(8,11)))<0;if(mirror)for(const i of[8,9,10])out[i]*=-1;return{q:V.animation.decompose(out).slice(3,7),mirror};}
function freeFrame(a,side,wrist,normal,stationary){
 const w=freeAmount(a);if(side!==-1||w<1e-5)return stationary;
 // Preserve handedness once while the original support hand blends into the native gait.
 const source=a.player?.pistolOneHand08?stationary:a.pistolGripFrame08??stationary,from=proper(source),to=proper(normal),m=V.animation.matrix([0,0,0,...V.animation.slerp(from.q,to.q,clamp(w,0,1)),1,1,1]);
 if(to.mirror)for(const i of[8,9,10])m[i]*=-1;m.set(point(a.root(a.player,a.bike),wrist),12);return m;
}
V.pistolMove11={allowed,motion,carry,oneHand,freeAmount,freeWrist,freeFrame};
})();
