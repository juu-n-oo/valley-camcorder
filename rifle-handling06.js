"use strict";
(()=>{
const V=Valley,{point,direction,plus,minus,times,unit,mix,smooth,transform,multiply}=V;
const R=V.rifle,oldService=R.legacyService??R.service,oldPose=R.pose;
const port={x:.068,y:.030,z:-.273,travel:-.137},trackX=.027,trackY=.012,carY=.0104;
const timing={slideStart:.58,slideEnd:.84,openEnd:1.46,pickup:.62,gatherEnd:1.20,present:.16,push:.42,seat:.80,insertEnd:1.08,stashEnd:.48,closeStart:.36,latch:.62,closeEnd:1.56,cancelEnd:.72};
Object.assign(R.reload,timing);
const lerp=(a,b,t)=>a.map((v,i)=>mix(v,b[i],t));
function native(){return !!V.activeNajin?.canonical;}
function view(change,inspection){
 if(!native()||inspection)return oldService(change,inspection);
 if(!change)return {tilt:0,door:0,hand:{pad:[-.044,-.166,-.547]},left:"front",right:"rear",shiftLeft:0};
 const t=change.time,phase=change.phase,common={tilt:0,hand:{pad:[0,0,0],pitch:0,yaw:0,roll:0},frontPress:0,rearPress:0,phase,time:t};
 if(phase==="open"){
  const door=smooth(timing.slideStart,timing.slideEnd,t),returning=smooth(.91,timing.openEnd,t);
  return {...common,door,left:"open-door",right:"rear",reach:smooth(.015,timing.slideStart,t),returning,shiftLeft:smooth(.91,timing.openEnd,t),approach:smooth(.015,timing.slideStart,t)};
 }
 if(phase==="gather"){
  const holding=t>=timing.pickup,travel=smooth(timing.pickup,timing.gatherEnd,t),at=lerp([.43,-.54,.08],[.196,.030,port.z+.129],travel);
  return {...common,door:1,left:"front",right:"pickup",shiftLeft:1,pickup:smooth(.04,timing.pickup-.04,t),grasp:smooth(timing.pickup-.17,timing.pickup,t),batch:holding?change.batch:null,next:0,car:holding?{at,yaw:.64,take:1,grip:1,push:0}:null,pocketCar:{at,yaw:.64,take:1,grip:1,push:0}};
 }
 if(phase==="insert"){
  const align=smooth(0,.12,t),approach=smooth(.12,.20,t),enter=smooth(timing.push,timing.seat,t),outside=[mix(.196,.075,approach),mix(.030,carY,align),mix(port.z+.129,port.z,align)],at=lerp(outside,[trackX,carY,port.z],enter),yaw=.64*(1-align),push=smooth(.20,.36,t),release=smooth(timing.seat,timing.insertEnd,t);
  return {...common,door:1,left:"front",right:"insert",shiftLeft:1,batch:change.batch,next:change.next,car:t<timing.seat?{at,yaw,take:1,grip:1,push}:null,seatedCar:t>=timing.seat?{at:[trackX,carY,port.z],yaw:0,release}:null,frontPress:change.beltLoading?smooth(timing.push-.04,timing.push,t)*(1-smooth(timing.seat,timing.seat+.055,t)):0};
 }
 const from=change.from??{door:0,shiftLeft:0},stash=change.stash??0,closing=t-stash,door=(from.door??0)*(1-smooth(timing.closeStart,timing.latch,closing)),returning=smooth(timing.latch+.10,timing.closeEnd-.10,closing),shiftLeft=(from.shiftLeft??1)*(1-smooth(timing.latch+.13,timing.closeEnd,closing));
 if(closing<0){const progress=smooth(0,stash,t),source=from.car??from.seatedCar,at=lerp(source?.at??[.196,.030,port.z+.129],[.43,-.54,.08],progress);return {...common,door,left:"front",right:"stash",shiftLeft,batch:from.batch,next:from.next,car:source?{...source,at,take:1,grip:1,push:0}:null,stashProgress:progress,from};}
 return {...common,door,left:"front",right:"close-door",shiftLeft,reach:smooth(0,timing.closeStart,closing),returning,from,closing};
}
R.service=view;
function frontFrame(parent,h){const frame=V.weaponContactPalettes06?.["rifle:-1"]?.[0]?.frame06;if(frame)return V.weaponHands.pose(parent,h,-1,frame.palm,frame.forward,frame.up);const m=V.weaponHands.pose(parent,h,-1,[-.044,-.166,-.547]),pivot=point(parent,[0,-.150,-.556]),axis=unit(direction(parent,[0,1,0])),n=multiply(V.handContact06.turn(pivot,axis,-1.0),m),basis=V.handContact06.frame(parent,h,1),radial=minus(point(n,h.anchors.palm),pivot),outward=unit(minus(radial,times(axis,V.dot(radial,axis))));n.set(plus(plus(Array.from(n.slice(12,15)),direction(basis,[0,-.006,0])),times(outward,.0045)),12);n.nativeHand06=true;return n;}
function rearFrame(parent,h){const s=Math.hypot(parent[0],parent[1],parent[2]);return V.weaponHands.pose(parent,h,1,[.044,-.157,.058+.028/s]);}
function nativePalette(h,side,pressure=0){return V.handContact06.steady(h,side,pressure)??V.handActing06.palette(h,.8);}
function shifted(parent,m,delta){const q=m.slice();q.set(plus(Array.from(q.slice(12,15)),direction(V.handContact06.frame(parent,V.activeNajin.hand,1),delta)),12);q.nativeHand06=true;return q;}
function travel(parent,a,b,t,side,arc=[0,.13,0]){let m=V.weaponActions06.blendFrames(a,b,t,side);return shifted(parent,m,times(arc,Math.sin(Math.PI*t)));}
function pinch(parent,car,h){
 const left=V.weaponHands.pinchPose(parent,car,h),inv=V.animation.inverse(car),local=multiply(inv,left);
 // The right hand grips from above; reflect once through the miniature centre.
 for(const k of [1,5,9,13])local[k]*=-1;local[13]+=.032;
 const m=multiply(car,local),axis=unit(direction(car,[0,1,0]));m.set(plus(Array.from(m.slice(12,15)),times(axis,-.011)),12);m.nativeHand06=true;const q=V.handContact06.reloadPalette(h,{name:"rifle:pinch-right",amount:1});return {matrix:V.handContact06.frame(m,h,1),palette:q};
}
function doorPress(parent,h,side,door,closing=false){if(side<0&&h.canonical&&V.anatomy17?.leftDoorHand)return V.anatomy17.leftDoorHand(parent,h,[port.x+.0075,port.y+.002,port.z+.039+port.travel*door]);return V.weaponActions06.pressFrame(parent,h,"index",[port.x+.0075,port.y+.002,port.z+.039+port.travel*door],[1,0,0],side);}
function regrip(h,open,closed,g){const q={matrices:new Float32Array(256),pads:[],joints:[]};q.matrices.set(transform([0,0,0]));for(let i=0;i<5;i++){const A=[...open.joints[i].angles,open.joints[i].spread,open.joints[i].abduction??0],B=[...closed.joints[i].angles,closed.joints[i].spread,closed.joints[i].abduction??0],a=A.map((x,k)=>{const t=i===4?g:k===0?g*g*g:1-Math.pow(1-g,3);return mix(x,B[k],t)+(i<4&&k===2?.20*Math.sin(Math.PI*g):0);}),f=V.handContact06.chain(h.digits[i],a);f.mats.forEach((m,k)=>q.matrices.set(m,(1+i*3+k)*16));q.pads.push(f.tip);q.joints.push({angles:a.slice(0,3),spread:a[3],abduction:a[4]});}return q;}
function returnToRear(parent,h,from,rear,pointing,closed,r){const open=V.handActing06.palette(h,.12),outside=shifted(parent,from,[.045,0,0]),clearRear=shifted(parent,rear,[.055,0,0]);if(r<.18)return{matrix:V.weaponActions06.blendFrames(from,outside,smooth(0,.18,r),1),palette:pointing};if(r<.62){const t=smooth(.18,.62,r);return{matrix:travel(parent,outside,clearRear,t,1,[.035,.06,0]),palette:V.handContact06.blendPalette(h,pointing,open,t)};}const g=smooth(.62,1,r);return{matrix:shifted(parent,rear,[.055*(1-g),0,0]),palette:regrip(h,open,closed,g)};}
function drawHand(out,h,m,q,side,role,details={}){
 const start=out.length,targets=q.pads.map(p=>point(m,p));targets.nativePalette06=q;
 V.launcher.reach(out,h,m,1,0,0,false,{side,targets});
 for(const p of out.slice(start))p.rifleHandling06={role,side,...details};
}
function draw(out,toy,parent,change,inspection,motorPress,viewState){
 const h=toy.weaponSupport,v=viewState??view(change,inspection),front=frontFrame(parent,h),rear=rearFrame(parent,h),leftGrip=nativePalette(h,-1,change?(v.frontPress??0):motorPress),rightGrip=nativePalette(h,1,change?0:motorPress),free=V.handActing06.palette(h,.12),pointing=V.handContact06.pointing(h);
 if(inspection)return false;
 let L={matrix:front,palette:leftGrip,role:"front-grip-thumb"},B={matrix:rear,palette:rightGrip,role:"rear-grip-index"};
 if(change?.phase==="open"){
  const open=doorPress(parent,h,-1,v.door),u=v.reach??0,r=v.returning??0;
  L={matrix:travel(parent,front,open.matrix,u,-1,[-.025,.14,.025]),palette:V.handContact06.blendPalette(h,leftGrip,open.palette,u),role:"left-open-door"};
  if(r>0)L={matrix:travel(parent,open.matrix,front,r,-1,[-.025,.14,.025]),palette:V.handContact06.blendPalette(h,open.palette,leftGrip,r),role:"left-return-front"};
 }else if(change?.phase==="gather"){
  const c=v.car??v.pocketCar,car=multiply(parent,transform(c.at,0,c.yaw)),grasp=pinch(parent,car,h),u=v.pickup??1;
  B={matrix:travel(parent,rear,grasp.matrix,u,1,[.04,-.035,.035]),palette:V.handContact06.blendPalette(h,rightGrip,grasp.palette,u*(v.grasp??1)),role:v.car?"right-hold-miniature":"right-pick-miniature"};
 }else if(change?.phase==="insert"){
  const c=v.car??v.seatedCar;
  if(c){const car=multiply(parent,transform(c.at,0,c.yaw??0)),grasp=pinch(parent,car,h),press=V.weaponActions06.pressFrame(parent,h,"index",plus(c.at,[.027,.025,0]),[1,0,0],1,.00025),u=v.car?c.push:1;
   B={matrix:travel(parent,grasp.matrix,press.matrix,u,1,[.012,.025,.008]),palette:V.handContact06.blendPalette(h,grasp.palette,press.palette,u),role:u<.999?"right-align-miniature":"right-seat-miniature"};
   if(v.seatedCar){const r=v.seatedCar.release,pull=smooth(0,.20,r),turn=smooth(.20,1,r),clear=shifted(parent,press.matrix,[.035,0,0]);B.matrix=r<.20?V.weaponActions06.blendFrames(press.matrix,clear,pull,1):travel(parent,clear,rear,turn,1,[.045,.045,.015]);B.palette=V.handContact06.blendPalette(h,press.palette,rightGrip,turn);B.role="right-return-between-miniatures";}
  }
 }else if(change){
  if(v.right==="stash"&&v.car){const car=multiply(parent,transform(v.car.at,0,v.car.yaw??0)),grasp=pinch(parent,car,h);B={...grasp,role:"right-stash-miniature"};}
  else if(v.right==="close-door"){
   const press=doorPress(parent,h,1,v.door,true),u=v.reach??1,r=v.returning??0;
   B={matrix:travel(parent,rear,press.matrix,u,1,[.055,.09,.015]),palette:V.handContact06.blendPalette(h,rightGrip,press.palette,u),role:"right-close-door"};
   if(r>0)B={...returnToRear(parent,h,press.matrix,rear,press.palette,rightGrip,r),role:"right-return-rear"};
  }
 }
 drawHand(out,h,L.matrix,L.palette,-1,L.role,{button:"front",digit:"Thumb",pressure:change?(v.frontPress??0):motorPress});
 drawHand(out,h,B.matrix,B.palette,1,B.role,{button:"rear",digit:"Index",pressure:change?0:motorPress});
 return true;
}
R.pose=function(aim,stride,swayX,swayY,recoil,change,time,swim,aspect,switching,inspection){
 if(!native()||!change||inspection){R.activeShift06=0;R.lookDown06=0;return oldPose(aim,stride,swayX,swayY,recoil,change,time,swim,aspect,switching,inspection);}
 const v=view(change),m=oldPose(0,stride,swayX,swayY,recoil,null,time,swim,aspect,switching,null),a=v.shiftLeft,q=multiply(transform([0,0,0],-.09*a,-.67*a,-.10*a),m);R.activeShift06=a;R.lookDown06=.40*(change.phase==="open"?smooth(.03,.50,change.time):change.phase==="close"?1-smooth(.80,timing.closeEnd,change.time):1);
 q.set([mix(m[12],-.16,a),m[13]-.45*a,m[14]+.28*a],12);return q;
};
function referenceCamera(avatar){if(!avatar.weaponReferenceHead06||!avatar.weaponPhysicalHead06)return null;const actual=multiply(avatar.root(avatar.player,avatar.bike),avatar.bodyMats[2]),correction=multiply(actual,V.animation.inverse(avatar.weaponPhysicalHead06)),head=multiply(correction,avatar.weaponReferenceHead06),reference=V.bicycleRev04.headCamera(point(head,[.0006557918618947963,.12825414096536125,-.16138185604342534]),direction(head,[0,0,-1]),direction(head,[0,1,0]),avatar.player,56,1);return reference;}
function viewMatrix(matrix,avatar,cam,reference=referenceCamera(avatar)){return reference?multiply(multiply(V.animation.inverse(cam.toWorld),reference.toWorld),matrix):matrix;}
V.rifleHandling06={view,draw,pinch,doorPress,frontFrame,rearFrame,viewMatrix,referenceCamera,timing};
})();
