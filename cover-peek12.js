"use strict";
(()=>{
const V=Valley,B=V.weaponStance07,{point,direction,transform,multiply,plus,minus,times,unit,dot,clamp,smooth}=V;
const eyeAnchor=[.0006557918618947963,.12825414096536125,-.16138185604342534],rest=ValleyNajinRecipe.rig.map(j=>j.at);
const base={update:B.update,upper:B.upperBody},inverse=m=>V.animation.inverse(m),length=v=>Math.hypot(...v);
function physical(a){const p=a.player;return !!p&&["pistol","rifle","smg"].includes(a.weaponKind05)&&p.ownsLauncher&&!p.holstered&&!p.carried&&!p.swim.active&&!p.seat&&!p.prone&&!p.tow06&&!p.waterRecover06&&p.grounded&&!a.bike?.riding&&!a.coverPeek12?.fall&&a.prone<.1&&a.seat<.1&&(p.health??100)>0;}
function busy(a){return !!(a.weaponBusy07||a.weaponMoveBlocked10||a.weaponDoorUse07);}
function angle(a){return physical(a)?a.coverPeek12?.angle??0:0;}
function trace(a,from,to){const q=a.coverPeek12;q.queries++;return a.coverTrace12?a.coverTrace12(from,to):V.world?.traceShot(a.bike?.world,from,to,false);}
function clear(a,from,to){return !trace(a,from,to);}
function neutral(a){const q=a.coverPeek12,root=a.root(a.player,a.bike),m=a.bodyMats?.[2];return{eye:point(root,q.neutralEye??(m?point(m,eyeAnchor):[0,a.player.eyeHeight,-.16])),head:point(root,q.neutralHead??(m?point(m,[0,.03,0]):[0,a.player.eyeHeight-.12,0]))};}
function detect(a){
 const q=a.coverPeek12,p=a.player,{eye,head}=neutral(a),yaw=p.yaw,pitch=clamp(p.pitch??0,-.65,.65),flat=[Math.sin(yaw),0,-Math.cos(yaw)],right=[Math.cos(yaw),0,Math.sin(yaw)],forward=plus(times(flat,Math.cos(pitch)),[0,Math.sin(pitch),0]);
 const chest=[p.x,p.feet+Math.max(.50,eye[1]-p.feet-.40),p.z],body=trace(a,chest,plus(chest,times(flat,.82))),blocked=trace(a,eye,plus(eye,times(forward,.95)));
 if(!body||!blocked||["water","glass"].includes(body.type)||!body.normal||Math.abs(body.normal[1])>.35||dot(body.normal,flat)>-.45)return null;
 const candidates=[],lever=Math.max(.42,q.lever??(eye[1]-p.feet-(a.duck>.5?.43:.76))),maxAngle=.58+.08*a.duck;
 for(const side of[-1,1]){
  for(const shift of[.14,.18,.22,.26,.30,.32,.34,.38]){
   if(shift+.035>lever*Math.sin(maxAngle))break;
   const lateral=times(right,side*shift),back=times(body.normal,.055),at=plus(plus(eye,lateral),plus(back,[0,-.045,0]));
   if(!clear(a,at,plus(at,times(forward,1.12))))continue;
   // A clear centre ray alone is insufficient: reserve room for cheek, sights and gun.
   const offsets=[times(right,-side*.105),times(right,side*.07),[0,-.15,0],[0,.09,0]];
   if(offsets.some(off=>!clear(a,plus(at,off),plus(plus(at,off),times(forward,1.12)))))continue;
   const headEnd=plus(plus(head,lateral),plus(back,[0,-.04,0])),sweep=[[0,0,0],times(right,.09),times(right,-.09),[0,.09,0],[0,-.07,0]];
   if(sweep.some(off=>!clear(a,plus(head,off),plus(headEnd,off))))continue;
   candidates.push({side,shift,angle:Math.asin((shift+.035)/lever),distance:length(minus(body.at??chest,chest)),normal:Array.from(body.normal),eye:at});break;
  }
 }
 candidates.sort((a,b)=>a.shift-b.shift);
 return candidates.find(c=>c.side===(q.candidate?.side??Math.sign(q.angle)))??candidates[0]??null;
}
B.update=function(a,p,b,fall,dt){
 const previous=base.update(a,p,b,fall,dt),q=a.coverPeek12??={angle:0,elapsed:1,queries:0};q.fall=!!fall;
 if(q.world!==b?.world){q.world=b?.world;q.angle=0;q.candidate=null;q.elapsed=1;}
 const available=physical(a),aim=smooth(.75,.995,a.weaponAim05??0),speed=Math.hypot(p.vx??0,p.vz??0),intent=available&&!busy(a)&&aim>0&&speed<2.8&&Math.abs(p.pitch??0)<.75;
 q.elapsed+=Math.max(0,dt);
 const moved=!q.probeAt||length(minus([p.x,p.feet,p.z],q.probeAt))>.05||Math.abs(Math.atan2(Math.sin(p.yaw-(q.probeYaw??0)),Math.cos(p.yaw-(q.probeYaw??0))))>.07||Math.abs((p.pitch??0)-(q.probePitch??0))>.06;
 if(!intent)q.candidate=null;
 else if(q.elapsed>=.12||moved){q.queries=0;q.candidate=detect(a);q.elapsed=0;q.probeAt=[p.x,p.feet,p.z];q.probeYaw=p.yaw;q.probePitch=p.pitch??0;}
 let target=q.candidate?q.candidate.side*q.candidate.angle*aim*(1-smooth(1.0,2.8,speed)):0;
 if(target*q.angle<0&&Math.abs(q.angle)>.04)target=0;
 q.target=target;q.angle+=(target-q.angle)*(1-Math.exp(-Math.max(0,dt)*(target?11:14)));if(!available)q.angle=0;
 if(Math.abs(q.angle)<.00001)q.angle=0;
 q.mode=Math.abs(q.angle)<.01?"normal":!q.candidate?"returning":q.angle<0?"peek-left":"peek-right";q.active=!!q.candidate&&Math.abs(q.angle)>.01;
 return previous;
};
B.upperBody=function(a,hip,initial,mats){
 const previous=base.upper(a,hip,initial,mats),q=a.coverPeek12,t=angle(a);if(q)q.delta=transform([0,0,0]);
 if(Math.abs(t)<1e-6)return previous;
 // Hinge the original upper body at the pelvis; feet and player collision position stay put.
 const rotation=multiply(transform([0,0,0],0,0,-t),transform([0,0,0],.055*Math.abs(t)/.56)),turn=multiply(rotation,initial),torso=multiply(transform(hip),turn);
 for(const i of[15,1,16,17,18])mats[i]=multiply(torso,transform(minus(rest[i],rest[0])));
 q.delta=multiply(multiply(transform(hip),rotation),transform(times(hip,-1)));q.hip=hip.slice();
 return{torso,turn};
};
function head(a,root,turn,mats){
 const q=a.coverPeek12;if(!q)return;
 const raw=mats[2],neutralHead=multiply(inverse(q.delta??transform([0,0,0])),raw);
 q.neutralEye=point(neutralHead,eyeAnchor);q.neutralHead=point(neutralHead,[0,.03,0]);q.lever=Math.max(.42,q.neutralEye[1]-(q.hip?.[1]??mats[0][13]));
 const t=angle(a);if(Math.abs(t)<1e-6)return;
 const residual=-Math.sign(t)*Math.max(0,Math.abs(t)-.24),desired=multiply(neutralHead,transform([0,0,0],0,0,residual)),requested=V.neck06.angles(multiply(inverse(turn),desired)),neckAt=Array.from(mats[16].slice(12,15)),offset=minus(rest[2],rest[16]),fit=V.neck06.frame(turn,neckAt,offset,requested);
 let neck=fit.neck;if(a.weaponKind05==="rifle"){neck=multiply(neck,transform([0,0,0],.34*(a.weaponAim05??0)));neck.set(neckAt,12);}
 mats[16]=neck;mats[2]=fit.head;mats[2].set(point(neck,offset),12);a.neckAngles06=fit.angles;
 q.eye=point(multiply(root,mats[2]),eyeAnchor);q.eyeShift=minus(q.eye,point(root,q.neutralEye));
}
V.coverPeek12={physical,angle,detect,head,eyeAnchor};
})();
