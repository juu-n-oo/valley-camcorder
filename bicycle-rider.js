"use strict";
(()=>{
 const V=Valley,{plus,minus,times,dot,cross,unit,clamp,point,direction,multiply,transform}=V;
 const lerp=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
 const flipped=p=>[-p[0],p[1],-p[2]];
 const C=transform([0,0,0],0,Math.PI);
 const toCharacter=m=>multiply(C,multiply(m,C));
 function solve(a,wanted,upper,lower,pole){
  const delta=minus(wanted,a),distance=Math.hypot(...delta),limit=upper+lower-.004;
  const end=plus(a,times(unit(delta),clamp(distance,Math.abs(upper-lower)+.004,limit)));
  const axis=unit(minus(end,a)),length=Math.hypot(...minus(end,a));
  let bend=minus(pole,times(axis,dot(pole,axis)));
  if(Math.hypot(...bend)<1e-6)bend=cross(axis,[1,0,0]);
  bend=unit(bend);
  const along=(upper*upper-lower*lower+length*length)/(2*length);
  return {middle:plus(a,plus(times(axis,along),times(bend,Math.sqrt(Math.max(0,upper*upper-along*along))))),
   end,error:Math.hypot(...minus(wanted,end)),distance};
 }
 function handMatrix(side,wrist,forward,up,anchor){
  const f=unit(forward),u=unit(minus(up,times(f,dot(up,f)))),r=unit(cross(u,f));
  const m=new Float32Array([...f,0,...u,0,...times(r,side),0,0,0,0,1]);
  m.set(minus(wrist,direction(m,anchor)),12);return m;
 }
 function frame(pose,steered=p=>p,controls={}){
  const a=V.blenderAssets.get("yunmi_shirt").anchors,rig=a.rig,s=a.skeleton;
  const hand=V.blenderAssets.get(globalThis.ValleyBlenderModels.najin_cycle_hand?"najin_cycle_hand":"yunmi_hand").anchors;
  const hardware=V.blenderAssets.get("bicycle_frame").anchors;
  const hip=pose.hip.slice(),chest=pose.chest??[0,0,0],lean=pose.lean??0,turn=pose.turn??0,roll=pose.roll??0;
  const torsoMatrix=transform(plus(hip,chest),lean,turn,roll);
  const offset=i=>flipped(minus(rig[i].at,rig[0].at));
  const headAngles=pose.head??[-lean*.72,0,0];
  const headMatrix=multiply(torsoMatrix,transform(offset(2),...headAngles));
  const result={hip,torsoMatrix,headMatrix,head:point(headMatrix,[0,0,0]),
   eye:point(headMatrix,[0,-.024,.132]),forward:unit(direction(headMatrix,[0,0,1])),
   up:unit(direction(headMatrix,[0,1,0])),pose,arms:[],legs:[]};
  for(const side of [1,-1]){
   const tag=side>0?"left":"right",u=side>0?3:5,t=side>0?7:9;
   const shoulder=point(torsoMatrix,offset(u));
   const grip=clamp(pose[tag+"Grip"]??pose.grip??1,0,1);
   const bar=hardware[tag+"_grip"],barCenter=steered(bar);
   const f=unit(minus(steered(plus(bar,hardware.grip_forward)),barCenter));
   const up=unit(minus(steered(plus(bar,hardware.grip_up)),barCenter));
   const across=times(unit(cross(up,f)),side),gi=hardware.grip_in_hand,wr=hand.wrist;
   const contact=plus(barCenter,times(up,hardware.palm_contact[1]-gi[1]));
   let desiredWrist=minus(barCenter,plus(times(f,gi[0]-wr[0]),plus(times(up,gi[1]-wr[1]),times(across,gi[2]-wr[2]))));
   const horn=side>0?clamp(controls.horn??0,0,1):0;
   desiredWrist=plus(desiredWrist,minus(steered(plus(bar,[-.015,.028,.015].map(v=>v*horn))),barCenter));
   const guide=pose[tag+"Wrist"]??plus(hip,[side*.17,s.wristHeight-s.hipHeight,.012]);
   const wanted=lerp(guide,desiredWrist,grip);
   const arm=solve(shoulder,wanted,s.upperArm,s.forearm,[side*.48,-.55,-.36]);
   const forward=unit(lerp(unit(minus(arm.end,arm.middle)),f,grip));
   const palmUp=unit(lerp([-side,.08,.18],up,grip));
   const matrix=handMatrix(side,arm.end,forward,palmUp,hand.wrist);
   // The surface anchor is the same point used by both first-person hand rigs.
   const palm=point(matrix,hand.palm),palmContact=point(matrix,hardware.palm_contact);
   const pitch=pose[tag+"Pitch"]??0,shoeTurn=transform([0,0,0],-pitch);
   const shoeTarget=pose[tag].slice(),ankleTarget=plus(shoeTarget,direction(shoeTurn,[0,s.ankleOffset,0]));
   const legHip=plus(hip,offset(t)),leg=solve(legHip,ankleTarget,s.thigh,s.shin,[side*.27,-.02,1]);
   const shoe=minus(leg.end,direction(shoeTurn,[0,s.ankleOffset,0]));
   const item={side,shoulder,elbow:arm.middle,wrist:arm.end,desiredWrist,guide,grip,palm,palmContact,contact,barCenter,horn,
    forward,up:palmUp,handMatrix:matrix,reachError:arm.error,contactError:Math.hypot(...minus(palmContact,contact)),
    hip:legHip,knee:leg.middle,ankle:leg.end,shoe,pitch,ground:pose[tag+"Ground"]??0,
    soleError:Math.hypot(...minus(shoe,shoeTarget)),shoeMatrix:transform(shoe,-pitch)};
   result[tag]=item;result.arms.push(item);result.legs.push(item);
  }
  return result;
 }
 V.cycleAnatomy={frame,solve,toCharacter,flipped,handMatrix,shoeContact:[0,.013,.075]};
})();
