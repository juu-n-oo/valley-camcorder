"use strict";
(()=>{
const V=Valley,{plus,minus,times,dot,cross,unit,clamp,point,direction,multiply,transform}=V;
const R=globalThis.ValleyNajinRecipe,S=R.skeleton,rest=R.rig.map(j=>j.at),mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
const flipped=p=>[-p[0],p[1],-p[2]],C=transform([0,0,0],0,Math.PI),toCharacter=m=>multiply(C,multiply(m,C));
function solve(a,wanted,upper,lower,pole){const delta=minus(wanted,a),distance=Math.hypot(...delta),d=clamp(distance,Math.abs(upper-lower)+.0001,upper+lower-.0001),axis=unit(delta),end=plus(a,times(axis,d));let bend=minus(pole,times(axis,dot(pole,axis)));if(Math.hypot(...bend)<1e-6)bend=cross(axis,[1,0,0]);bend=unit(bend);const x=(upper*upper-lower*lower+d*d)/(2*d);return {middle:plus(a,plus(times(axis,x),times(bend,Math.sqrt(Math.max(0,upper*upper-x*x))))),end,error:Math.hypot(...minus(wanted,end)),distance};}
function handMatrix(side,wrist,forward,up,anchor){const f=unit(forward),u=unit(minus(up,times(f,dot(up,f)))),r=unit(cross(u,f));const m=new Float32Array([...f,0,...u,0,...times(r,-side),0,0,0,0,1]);m.set(minus(wrist,direction(m,anchor)),12);return m;}
function frame(pose,steered=p=>p,controls={}){
 const a=ValleyBlenderModels.bicycle_frame.anchors,hand=ValleyBlenderModels.najin_hand.anchors,hip=pose.hip.slice(),lean=pose.lean??0,turn=pose.turn??0,roll=pose.roll??0;
 const torsoMatrix=multiply(transform(plus(hip,pose.chest??[0,0,0]),lean,0,roll),transform([0,0,0],0,turn)),offset=i=>flipped(minus(rest[i],rest[0]));
 const headMatrix=multiply(torsoMatrix,multiply(transform(offset(2)),transform([0,0,0],...(pose.head??[-lean,0,0]))));
 const result={hip,torsoMatrix,headMatrix,head:point(headMatrix,[0,0,0]),eye:point(headMatrix,[-0.0006557918618947963,0.12825414096536125,0.16138185604342534]),forward:unit(direction(headMatrix,[0,0,1])),up:unit(direction(headMatrix,[0,1,0])),pose,arms:[],legs:[]};
 for(const side of [1,-1]){
  const tag=side>0?"left":"right",u=side>0?3:5,t=side>0?7:9;
  const shoulder=point(torsoMatrix,offset(u)),grip=clamp(pose[tag+"Grip"]??1,0,1),bar=a[tag+"_grip"],barCenter=steered(bar),f=unit(minus(steered(plus(bar,a.grip_forward)),barCenter)),up=unit(minus(steered(plus(bar,a.grip_up)),barCenter)),across=times(unit(cross(up,f)),side);
  const gi=a.grip_in_hand,desiredWrist=minus(barCenter,plus(times(f,gi[0]),plus(times(up,gi[1]),times(across,gi[2]))));
  const guide=pose[tag+"Wrist"]??plus(hip,[side*.165,S.wristHeight-S.hipHeight,.012]),reach=clamp(pose[tag+"Reach"]??grip,0,1),wanted=plus(mix(guide,desiredWrist,reach),times(up,.14*Math.sin(Math.PI*reach))),arm=solve(shoulder,wanted,S.upperArm,S.forearm,mix([side*.7,-.30,-.45],[side*.6,-.25,-.18],reach));
  const forward=unit(mix(unit(minus(arm.end,arm.middle)),f,clamp(reach*1.8,0,1))),palmUp=unit(mix([side,-.05,-.10],up,clamp(reach*1.8,0,1))),matrix=handMatrix(side,arm.end,forward,palmUp,hand.wrist);
  const pitch=pose[tag+"Pitch"]??0,shoeYaw=pose[tag+"Yaw"]??0,shoeTurn=transform([0,0,0],-pitch,shoeYaw),shoeTarget=pose[tag].slice(),ankleTarget=plus(shoeTarget,direction(shoeTurn,[0,S.ankleOffset,0])),legHip=plus(hip,offset(t)),leg=solve(legHip,ankleTarget,S.thigh,S.shin,[side*(pose[tag+"KneeSpread"]??pose.kneeSpread??.06),pose.kneeDrop??-.04,pose[tag+"KneeForward"]??1]),shoe=minus(leg.end,direction(shoeTurn,[0,S.ankleOffset,0]));
  const item={side,shoulder,elbow:arm.middle,wrist:arm.end,desiredWrist,guide,grip,barCenter,forward,up:palmUp,handMatrix:matrix,reachError:arm.error,contactError:Math.hypot(...minus(point(matrix,gi),barCenter)),hip:legHip,knee:leg.middle,ankle:leg.end,shoe,pitch,soleError:Math.hypot(...minus(shoe,shoeTarget)),shoeMatrix:transform(shoe,-pitch,shoeYaw)};
  result[tag]=item;result.arms.push(item);result.legs.push(item);
 }
 return result;
}
V.cycleAnatomy={frame,solve,toCharacter,flipped,handMatrix,shoeContact:[0,.013,.075],skeleton:S,source:"ValleyNajinRecipe canonical original; no segment scaling"};
})();
