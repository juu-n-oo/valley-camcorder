"use strict";
(()=>{
const V=Valley,{plus,minus,times,dot,cross,unit,clamp,point,direction,multiply,transform}=V;
const R=globalThis.ValleyNajinRecipe,S=R.skeleton,rest=R.rig.map(j=>j.at),mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
const flipped=p=>[-p[0],p[1],-p[2]],C=transform([0,0,0],0,Math.PI),toCharacter=m=>multiply(C,multiply(m,C));
function solve(a,wanted,upper,lower,pole){const delta=minus(wanted,a),distance=Math.hypot(...delta),d=clamp(distance,Math.abs(upper-lower)+.0001,upper+lower-.0001),axis=unit(delta),end=plus(a,times(axis,d));let bend=minus(pole,times(axis,dot(pole,axis)));if(Math.hypot(...bend)<1e-6)bend=cross(axis,[1,0,0]);bend=unit(bend);const x=(upper*upper-lower*lower+d*d)/(2*d);return {middle:plus(a,plus(times(axis,x),times(bend,Math.sqrt(Math.max(0,upper*upper-x*x))))),end,error:Math.hypot(...minus(wanted,end)),distance};}
function handMatrix(side,wrist,forward,up,anchor){const f=unit(forward),u=unit(minus(up,times(f,dot(up,f)))),r=unit(cross(u,f));const m=new Float32Array([...f,0,...times(u,-1),0,...times(r,-side),0,0,0,0,1]);m.set(minus(wrist,direction(m,anchor)),12);return m;}
function frame(pose,steered=p=>p,controls={}){
 const a=ValleyBlenderModels.bicycle_frame.anchors,hand=ValleyBlenderModels.najin_hand.anchors,hip=pose.hip.slice(),lean=pose.lean??0,turn=pose.turn??0,roll=pose.roll??0;
 const offset=i=>flipped(minus(rest[i],rest[0])),chain=(at,pitch,yaw,bank)=>multiply(transform(at,pitch,0,bank),transform([0,0,0],0,yaw));
 // Existing pelvis -> lumbar -> chest -> upper thorax/clavicles -> neck, with rest-length offsets.
 const pelvisMatrix=chain(hip,pose.pelvisPitch??lean*.86,pose.pelvisTurn06??turn*.25,roll*.75);
 const spineAt=point(pelvisMatrix,offset(15)),spineMatrix=chain(spineAt,lean*.96,pose.spineTurn06??turn*.50,roll*.88);
 const chestAt=point(spineMatrix,flipped(minus(rest[1],rest[15]))),chestMatrix=chain(chestAt,lean*.99,pose.chestTurn06??turn*.8,roll*.96);
 const upperMatrix=chain(plus(chestAt,pose.chest??[0,0,0]),lean,turn,roll),torsoMatrix=upperMatrix.slice();
 torsoMatrix.set(minus(point(upperMatrix,[0,0,0]),direction(upperMatrix,offset(1))),12);
 let neckMatrix=multiply(upperMatrix,transform(flipped(minus(rest[16],rest[1]))));
 let headMatrix=multiply(torsoMatrix,multiply(transform(offset(2)),transform([0,0,0],...(pose.head??[-lean,0,0]))));
 if(V.neck06){const fit=V.neck06.frame(torsoMatrix,point(neckMatrix,[0,0,0]),flipped(minus(rest[2],rest[16])),pose.head??[-lean,0,0],true);headMatrix=fit.head;neckMatrix=fit.neck;pose.neckAngles06=fit.angles;}
 const result={hip,pelvisMatrix,spineMatrix,chestMatrix,upperMatrix,neckMatrix,torsoMatrix,headMatrix,head:point(headMatrix,[0,0,0]),eye:point(headMatrix,[-0.0006557918618947963,0.12825414096536125,0.16138185604342534]),forward:unit(direction(headMatrix,[0,0,1])),up:unit(direction(headMatrix,[0,1,0])),pose,arms:[],legs:[]};
 for(const side of [1,-1]){
  const tag=side>0?"left":"right",u=side>0?3:5,t=side>0?7:9;
  let shoulder=point(torsoMatrix,offset(u));const grip=clamp(pose[tag+"Grip"]??1,0,1),bar=a[tag+"_grip"],barCenter=steered(bar),f=unit(minus(steered(plus(bar,a.grip_forward)),barCenter)),up=unit(minus(steered(plus(bar,a.grip_up)),barCenter)),across=times(unit(cross(up,f)),side);
  const gi=[a.grip_in_hand[0],.0308,a.grip_in_hand[2]],desiredWrist=minus(barCenter,plus(times(f,gi[0]),plus(times(up,-gi[1]),times(across,gi[2]))));
  const clavicleIndex=side>0?17:18,clavicle=point(torsoMatrix,offset(clavicleIndex)),originalShoulder=shoulder.slice(),nativeAxis=unit(minus(shoulder,clavicle)),towardGrip=unit(minus(desiredWrist,clavicle)),angle=Math.acos(clamp(dot(nativeAxis,towardGrip),-1,1));
  // A small native clavicle rotation supplies steering reach; upper/forearm lengths never change.
  if(grip>.8&&Math.hypot(...minus(shoulder,desiredWrist))>S.upperArm+S.forearm-.009&&angle>1e-6){
   const tangent=unit(minus(towardGrip,times(nativeAxis,dot(towardGrip,nativeAxis)))),length=Math.hypot(...minus(shoulder,clavicle));
   for(let k=1;k<=24;k++){const turn=Math.min(angle,.34)*k/24,candidate=plus(clavicle,times(plus(times(nativeAxis,Math.cos(turn)),times(tangent,Math.sin(turn))),length));shoulder=candidate;if(Math.hypot(...minus(shoulder,desiredWrist))<S.upperArm+S.forearm-.009)break;}
  }
  const guide=pose[tag+"Wrist"]??plus(hip,[side*.165,S.wristHeight-S.hipHeight,.012]),reach=clamp(pose[tag+"Reach"]??grip,0,1),wanted=plus(mix(guide,desiredWrist,reach),times(up,.14*Math.sin(Math.PI*reach))),arm=solve(shoulder,wanted,S.upperArm,S.forearm,mix([side*.14,-.70,-.10],[side*.10,-.75,-.12],reach));
  const forward=unit(mix(unit(minus(arm.end,arm.middle)),f,clamp(reach*1.8,0,1))),palmUp=unit(mix([side,-.05,-.10],up,clamp(reach*1.8,0,1))),matrix=handMatrix(side,arm.end,forward,palmUp,hand.wrist);
  const pitch=pose[tag+"Pitch"]??0,shoeYaw=pose[tag+"Yaw"]??0,shoeTurn=transform([0,0,0],-pitch,shoeYaw),shoeTarget=pose[tag].slice(),ankleTarget=plus(shoeTarget,direction(shoeTurn,[0,S.ankleOffset,0])),legHip=plus(hip,offset(t)),leg=solve(legHip,ankleTarget,S.thigh,S.shin,[side*(pose[tag+"KneeSpread"]??pose.kneeSpread??.06),pose.kneeDrop??-.04,pose[tag+"KneeForward"]??1]),shoe=minus(leg.end,direction(shoeTurn,[0,S.ankleOffset,0]));
  const item={side,clavicle,clavicleIndex,originalShoulder,shoulder,elbow:arm.middle,wrist:arm.end,desiredWrist,guide,grip,barCenter,forward,up:palmUp,handMatrix:matrix,reachError:arm.error,contactError:Math.hypot(...minus(point(matrix,gi),barCenter)),hip:legHip,knee:leg.middle,ankle:leg.end,shoe,pitch,soleError:Math.hypot(...minus(shoe,shoeTarget)),shoeMatrix:transform(shoe,-pitch,shoeYaw)};
  result[tag]=item;result.arms.push(item);result.legs.push(item);
 }
 return result;
}
V.cycleAnatomy={frame,solve,toCharacter,flipped,handMatrix,shoeContact:[0,.013,.075],skeleton:S,source:"ValleyNajinRecipe canonical original; no segment scaling"};
})();
