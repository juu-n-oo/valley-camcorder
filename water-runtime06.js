"use strict";
(()=>{
const V=Valley,W=V.bicycleWater06,P=V.bicycle.World.prototype,B=V.bicycle.Bicycle.prototype,owners=new WeakMap(),{plus,minus,times,dot,cross,unit,clamp,point,direction,multiply,transform}=V;
const S=ValleyNajinRecipe.skeleton,A=ValleyBlenderModels.bicycle_frame.anchors,len=v=>Math.hypot(...v),lerp=(a,b,t)=>a.map((x,i)=>x+(b[i]-x)*t),ease=t=>{t=clamp(t,0,1);return t*t*(3-2*t)},smooth=(a,b,t)=>ease((t-a)/(b-a)),surface=(x,z)=>V.world.waterLevel?.(x,z)??-1e6;
const oldMatrix=P.matrix,oldUpdate=P.update,oldMount=P.mount,oldDismount=P.dismount,oldRiderRoot=P.riderRootMatrix,oldPose=B.riderPose;
P.matrix=function(){return this.water06?.active?this.water06.body.matrix():oldMatrix.call(this);};
B.riderPose=function(){const b=owners.get(this),w=b?.water06;return w?.active&&this.mounted?W.localPose(b,w):oldPose.call(this);};
function flatRoot(b,w,pose){
 const physical=w.body.matrix(),t=smooth(.28,.88,w.dismountAge),flat=transform([0,0,0],0,b.sim.yaw),q0=V.animation.decompose(physical).slice(3,7),q1=V.animation.decompose(flat).slice(3,7),root=V.animation.matrix([0,0,0,...V.animation.slerp(q0,q1,t),1,1,1]),hip=w.exitHipWorld??point(physical,pose.hip);root.set(minus(hip,direction(root,pose.hip)),12);return root;
}
P.riderRootMatrix=function(){const w=this.water06;if(w?.active&&w.dismountAge>=0&&this.sim.mounted)return flatRoot(this,w,W.localPose(this,w));return oldRiderRoot.call(this);};
function landBlend08(w,target){const blend=w.landHandoff08;if(!blend)return target;const t=smooth(0,blend.duration,blend.age);if(t>=1)return target;const from=V.animation.decompose(blend.from),to=V.animation.decompose(target),q=V.animation.slerp(from.slice(3,7),to.slice(3,7),t);return V.animation.matrix([...lerp(from.slice(0,3),to.slice(0,3),t),...q,1,1,1]);}
function guardGround(b,w){
 const c=V.bicycleContact.install(b);if(w.landSolve)return;
 w.landSolve=c.solve;w.landSnapshot=c.snapshot;
 c.solve=function(){return w.active?w.body.matrix():landBlend08(w,w.landSolve());};
 c.snapshot=function(full=false){if(!w.active)return w.landSnapshot(full);const matrix=w.body.matrix(),wheels=[];for(const[k,g]of Object.entries(c.wheels)){if(k.startsWith("training")&&!globalThis.BikeExteriorOptions?.trainingWheels)continue;const m=multiply(matrix,V.bicycleRev04.partLocal(b,k));let clearance=Infinity,worst=null;for(const q of full?g.points:g.hull){const p=point(m,q),floor=c.ground(p[0],p[2],p[1]+.04),gap=p[1]-floor;if(gap<clearance){clearance=gap;worst={at:p,ground:floor};}}wheels.push({key:k,center:point(m,[0,0,0]),clearance,contact:worst,...(full?{fullMesh:{vertices:g.points.length,minimumClearance:clearance,penetratingVertices:null,source:"actual original wheel vertices in six-DOF water pose"}}:{})});}return{source:"water six-DOF; land pose solver suspended",root:w.body.position.slice(),rootScale:[1,1,1],terrainPitch:null,crossSlopeRoll:b.sim.contactRoll,brakePitch:b.sim.pitch,wheels,water:W.snapshot(b)};};
}
function activate(b,w,matrix=null){const m=matrix?.slice()??oldMatrix.call(b).slice();W.enter(b,w,m);guardGround(b,w);owners.set(b.sim,b);w.wasHolstered=b.wasHolstered;}
function gripFrame(b,side){
 const bikeSide=-side,tag=bikeSide>0?"left":"right",m=b.matrix(),g=b.steered(A[tag+"_grip"]),bar=point(m,g),f=unit(direction(m,minus(b.steered(plus(A[tag+"_grip"],A.grip_forward)),g))),up=unit(direction(m,minus(b.steered(plus(A[tag+"_grip"],A.grip_up)),g))),hand=V.activeNajin?.hand?.anchors??V.blenderAssets.get("najin_hand").anchors,rot=V.cycleAnatomy.handMatrix(bikeSide,[0,0,0],f,up,[0,0,0]),anchor=[A.grip_in_hand[0],.0308,A.grip_in_hand[2]],wrist=minus(bar,direction(rot,anchor));rot.set(minus(wrist,direction(rot,hand.wrist??[0,0,0])),12);return {matrix:rot,bar,wrist,side,bikeSide};
}
function blendHandFrames(from,to,t,side,wrist=null){
 const a=from.slice(),b=to.slice();if(side<0)for(const i of [8,9,10]){a[i]*=-1;b[i]*=-1;}const qa=V.animation.decompose(a).slice(3,7),qb=V.animation.decompose(b).slice(3,7),q=V.animation.slerp(qa,qb,clamp(t,0,1)),m=V.animation.matrix([...(wrist??lerp(Array.from(from.slice(12,15)),Array.from(to.slice(12,15)),t)),...q,1,1,1]);if(side<0)for(const i of [8,9,10])m[i]*=-1;return m;
}
function releaseHands(p,frames,grip=1){p.waterRelease06={age:0,frames,grip};}
function stopTow(b,p,keepRecovery=false){
 const w=W.attach(b),tow=w.tow;if(!keepRecovery){w.pendingMount=false;w.recoveryRequested=false;p.waterRecover06=false;}if(!tow)return false;const frame=gripFrame(b,tow.side);releaseHands(p,{[tow.side]:frame.matrix},smooth(0,.35,tow.age));w.tow=null;p.tow06=null;W.transition(w,p.swim.active?"FreeSwimming":"ShallowWaterRecovery");return true;
}
function grabCandidate(b,p){
 const a=V.activeNajin;if(!a||a.player!==p)return null;let best=null;
 for(const side of [-1,1]){const f=gripFrame(b,side),shoulder=a.shoulderWorld(side),distance=len(minus(f.wrist,shoulder));if(distance>W.parameters.maximumReach+.005)continue;const score=distance+(side>0?.025:0);if(!best||score<best.score)best={...f,score,distance};}
 return best;
}
function aEye06(){return V.activeNajin?.__physicalEyeWorld06;}
function beginTow(b,p){
 const w=W.attach(b),f=grabCandidate(b,p);if(!f||p.carried)return false;const root=transform([p.x,p.feet,p.z],0,-p.yaw),inv=V.animation.inverse(root);w.tow={side:f.side,age:0,local:point(inv,f.bar),armLocal:direction(inv,minus(f.wrist,V.activeNajin.shoulderWorld(f.side))),tension:0,force:[0,0,0],unreachableAge:0};p.tow06={side:f.side,amount:0,tension:0,force:[0,0,0]};p.holstered=true;const physicalEye=aEye06();if(physicalEye){const depth=Math.max(p.swim.depth??0,surface(p.x,p.z)+.24-physicalEye[1]);p.swim.depth=p.swim.targetDepth=depth;}W.transition(w,"GrabbingBicycle");return true;
}
function towCallback(b,w,p){
 return(body,dt)=>{const tow=w.tow;if(!tow)return null;const f=gripFrame(b,tow.side),root=transform([p.x,p.feet,p.z],0,-p.yaw),shoulder=V.activeNajin.shoulderWorld(tow.side),arm=tow.armLocal??(tow.armLocal=direction(V.animation.inverse(root),minus(f.wrist,shoulder))),armLength=len(arm),restLength=Math.min(armLength,Math.max(.12,W.parameters.maximumReach-.16)),armAmount=1-smooth(.35,1.05,tow.age)*(1-restLength/Math.max(.001,armLength)),target=plus(plus(shoulder,direction(root,times(arm,armAmount))),minus(f.bar,f.wrist)),v=[p.vx,0,p.vz],relative=minus(v,body.pointVelocity(f.bar)),delta=minus(target,f.bar),amount=smooth(.27,.38,tow.age),raw=plus(times(delta,450),times(relative,55)),L=len(raw),force=times(raw,amount*Math.min(1,W.parameters.towForceLimit/Math.max(1e-8,L)));tow.tension=len(force);tow.force=force;w.maxTension=Math.max(w.maxTension,tow.tension);return{at:f.bar,force};};
}
function constrainTow(b,w,p,dt){
 const tow=w.tow,a=V.activeNajin;if(!tow||!a)return;tow.age+=dt;p.tow06.amount=smooth(0,.35,tow.age);p.tow06.tension=tow.tension;p.tow06.force=tow.force.slice();
 if(tow.age>=.35)W.transition(w,p.swim.active?"TowingBicycle":"ShallowWaterRecovery");
 p.vx-=tow.force[0]*dt/W.parameters.riderMass;p.vz-=tow.force[2]*dt/W.parameters.riderMass;
 const f=gripFrame(b,tow.side),shoulder=a.shoulderWorld(tow.side),d=minus(shoulder,f.wrist),distance=len(d),limit=W.parameters.maximumReach;
 if(distance>limit&&p.tow06.amount>.98){
  const horizontal=Math.hypot(d[0],d[2]),allowed=Math.sqrt(Math.max(0,limit*limit-d[1]*d[1]));
  if(Math.abs(d[1])<limit&&horizontal>.001){const amount=Math.min(.07,Math.max(0,horizontal-allowed)),dx=-d[0]/horizontal*amount,dz=-d[2]/horizontal*amount,x=p.x+dx,z=p.z+dz,floor=V.world.walkFloor?.(b.world,x,z,p.feet,.15,p.swim.active?.7:1.25);
   if(floor!==null){p.x=x;p.z=z;const away=(p.vx*d[0]+p.vz*d[2])/horizontal;if(away>0){p.vx-=away*d[0]/horizontal;p.vz-=away*d[2]/horizontal;}w.stats.maxPlayerConstraintCorrection=Math.max(w.stats.maxPlayerConstraintCorrection??0,amount);}
   else tow.unreachableAge+=dt;
  }else tow.unreachableAge+=dt;
 }else tow.unreachableAge=Math.max(0,tow.unreachableAge-dt*2);
 if(tow.unreachableAge>.65||distance>.62||p.health<=0){stopTow(b,p);w.lastReleaseReason="reach or contact limit";}
}
function beginExit(b,p){
 const w=W.attach(b);if(w.dismountAge>=0)return true;if(!b.sim.mounted)return false;
 w.dismountAge=0;w.exitSide=b.sim.mountSide??1;w.exitHipWorld=null;w.exitVelocity=null;w.exitEye=Array.from(b.riderEye());b.pendingDismount=false;b.sim.siren.release();b.rmbHeld=false;b.stopAudio();W.transition(w,"DismountingInWater");return true;
}
function finishExit(b,p){
 const w=W.attach(b),frame=b.riderFrame(),root=b.riderRootMatrix(),hip=point(root,frame.hip),frames={};for(const a of frame.arms)frames[-a.side]=multiply(root,a.handMatrix);
 const eye=b.riderEye();b.sim.dismount();b.exit=null;b.viewFrom=null;b.pendingDismount=false;w.dismountAge=-1;w.exitHipWorld=null;w.exitVelocity=null;
 [p.x,p.z]=[hip[0],hip[2]];p.feet=surface(p.x,p.z)-.64;p.viewBase=p.feet;p.ground=V.bicycleContact.install(b).ground(p.x,p.z,p.feet);p.grounded=false;p.vy=0;p.vx=w.body.velocity[0]*.30;p.vz=w.body.velocity[2]*.30;p.yaw=Math.PI-b.sim.yaw+(b.sim.headYaw??0);p.prone=false;p.seat=null;p.holstered=true;
 Object.assign(p.swim,{active:true,amount:1,depth:0,targetDepth:0,vertical:0,diving:false,phase:b.sim.time*2,power:.12});p.waterEntryEye06=eye.slice();releaseHands(p,frames,0);
 const a=V.activeNajin;if(a){a.prone=.70;a.duck=0;a.seat=0;a.weaponWrists=null;a.weaponFrames06={};a.footLocks={};const state=V.view06?.data(a,b);if(state){state.fall=null;state.from=state.last;state.age=0;state.returning=true;state.state="WalkingFirstPerson";a.thirdPerson=true;}else a.thirdPerson=false;}
 W.transition(w,"FreeSwimming");
}
function advanceExitBody(b,w,dt){
 if(w.dismountAge<0)return;w.dismountAge+=dt;if(w.dismountAge<.58)return;
 const pose=W.localPose(b,w),root=flatRoot(b,w,pose);
 if(!w.exitHipWorld){w.exitHipWorld=point(root,pose.hip);w.exitVelocity=w.body.pointVelocity(w.exitHipWorld);}
 const frame=V.cycleAnatomy.frame(pose,p=>b.riderSteered(p)),flat=transform([0,0,0],0,b.sim.yaw),headOffset=direction(flat,minus(frame.eye,frame.hip)),target=surface(w.exitHipWorld[0],w.exitHipWorld[2])+.24-headOffset[1];
 w.exitVelocity[1]+=((target-w.exitHipWorld[1])*20-w.exitVelocity[1]*8)*dt;for(const i of [0,2])w.exitVelocity[i]*=Math.exp(-dt*3);w.exitHipWorld=plus(w.exitHipWorld,times(w.exitVelocity,dt));
}
function previewLand(b,w){
 const s=b.sim,c=V.bicycleContact.install(b),saved={y:s.y,contactPitch:s.contactPitch,contactRoll:s.contactRoll,fallAngle:s.fallAngle,fallTarget:s.fallTarget,lean:s.lean,pitch:s.pitch,grade:s.motion.grade},yaw=s.yaw,across=[Math.cos(yaw)*.20,-Math.sin(yaw)*.20],roll=Math.atan((c.ground(s.x+across[0],s.z+across[1],s.y)-c.ground(s.x-across[0],s.z-across[1],s.y))/.40),half=V.bicycle.wheelbase*.5,dx=Math.sin(yaw)*half,dz=Math.cos(yaw)*half,grade=(c.ground(s.x+dx,s.z+dz,s.y)-c.ground(s.x-dx,s.z-dz,s.y))/V.bicycle.wheelbase;
 s.fallAngle=s.contactRoll-roll;s.lean=0;s.pitch=0;s.motion.grade=grade;const m=w.landSolve().slice(),fall=s.fallAngle;Object.assign(s,{y:saved.y,contactPitch:saved.contactPitch,contactRoll:saved.contactRoll,fallAngle:saved.fallAngle,fallTarget:saved.fallTarget,lean:saved.lean,pitch:saved.pitch});s.motion.grade=saved.grade;return{matrix:m,fall,grade};
}

function recoveryAssist06(b,w,p,body){
 if(!w.pendingMount||!w.tow||w.tow.age<.35||b.riding||p.swim.active)return null;
 const floor=V.bicycleContact.install(b).ground(b.sim.x,b.sim.z,b.sim.y);if(surface(b.sim.x,b.sim.z)-floor>.53)return null;
 const target=w.recoveryTargetVersion===w.version?w.recoveryTarget:(w.recoveryTargetVersion=w.version,w.recoveryTarget=previewLand(b,w).matrix),current=body.matrix();let error=[0,0,0];for(const i of [0,4,8])error=plus(error,times(cross(Array.from(current.slice(i,i+3)),Array.from(target.slice(i,i+3))),.5));
 w.recoveryIntegralRotation=plus(w.recoveryIntegralRotation??[0,0,0],times(error,12*W.STEP));const biasLength=len(w.recoveryIntegralRotation);if(biasLength>12)w.recoveryIntegralRotation=times(w.recoveryIntegralRotation,12/biasLength);let torque=plus(minus(times(error,32),times(body.angular,9)),w.recoveryIntegralRotation),L=len(torque);if(L>18)torque=times(torque,18/L);body.torque=plus(body.torque,torque);
 w.recoveryIntegralY=clamp((w.recoveryIntegralY??0)+(target[13]-body.position[1])*450*W.STEP,-110,110);const force=clamp((target[13]-body.position[1])*1200-body.velocity[1]*135+w.recoveryIntegralY,-130,160);w.recoveryAssist06={heightError:target[13]-body.position[1],rotationError:len(error),force,torque};return{at:body.worldCenter(),force:[0,force,0]};
}

function handoff(b,w,p,dt=0,requested=false){
 if(!w.active)return true;const s=b.sim,floor=V.bicycleContact.install(b).ground(s.x,s.z,s.y),depth=surface(s.x,s.z)-floor;
 if(s.mounted||p.swim.active||w.tow&&!w.pendingMount||depth>.53||!w.contacts.length){w.shallowStable=0;return false;}
 w.deep=false;W.transition(w,"ShallowWaterRecovery");w.shallowStable=(w.shallowStable??0)+dt;
 if(w.shallowStable<.12||len(w.body.angular)>.35||Math.abs(w.body.velocity[1])>.10)return false;
 const preview=previewLand(b,w),before=w.body.matrix(),points=[A.front,A.rear,A.left_grip,A.right_grip,A.seat],delta=Math.max(...points.map(q=>len(minus(point(before,q),point(preview.matrix,q)))));
 w.handoffDifference=delta;const qa=V.animation.decompose(before).slice(3,7),qb=V.animation.decompose(preview.matrix).slice(3,7),angle=2*Math.acos(clamp(Math.abs(qa.reduce((sum,v,i)=>sum+v*qb[i],0)),-1,1));if(delta>W.parameters.handoffTolerance&&(delta>.030||angle>.025))return false;
 // Transfer one settled pose to one land controller; the small solver residual eases over 0.45 s.
 w.landHandoff08={from:before.slice(),age:0,duration:.45};w.stats.handoffTargetResidual08=delta;
 const position=[s.x,s.y,s.z];if(w.tow)stopTow(b,p,true);p.waterRecover06=false;w.recoveryRequested=false;w.active=false;w.shallowRecovered=true;s.y=preview.matrix[13];s.pitch=0;s.lean=0;s.fallAngle=preview.fall;s.fallTarget=Math.abs(preview.fall)>.35?preview.fall:0;s.motion.grade=preview.grade;s.speed=0;s.remainder=0;b.__frameKey=null;w.stats.handoffMaximumPointShift=Math.max(...points.map(q=>len(minus(point(before,q),point(b.matrix(),q)))));w.stats.handoffXZShift=Math.hypot(s.x-position[0],s.z-position[2]);
 if(w.wasHolstered!==undefined)p.holstered=w.wasHolstered;return true;
}
P.mount=function(p){const w=W.attach(this);owners.set(this.sim,this);if(w.active&&!handoff(this,w,p,0,true))return false;const ok=oldMount.call(this,p);if(ok)W.transition(w,this.sim.mountAge<0?"UprightingBicycle":"MountingBicycle");return ok;};
P.dismount=function(p){const w=W.attach(this);return w.active?beginExit(this,p):oldDismount.call(this,p);};
function drain(b,p,onFall){
 for(const e of b.sim.drain()){if(e.type==="siren-start")b.playSiren(e);else if(e.type==="siren-stop")b.stopAudio();else if(e.type==="bead"&&b.sim.time-b.lastBead>.012){b.lastBead=b.sim.time;b.noise(.035,e.strength*.1,1700);}else if(e.type==="fracture")b.breakPart(e.part);else if(e.type==="detach-wheel")b.breakPart(e.axle===0?"front_tire":"rear_tire");else if(e.type==="crash")b.noise(.65,Math.min(.9,e.strength*.15),700);else if(e.type==="eject"){b.stop();b.makeRagdoll(p,e.force,e.cause);p.holstered=b.wasHolstered;onFall?.(e.force);}}
}
P.update=function(dt,keys,p,audio,onFall){
 const w=W.attach(this);owners.set(this.sim,this);
 if(p.waterRelease06){p.waterRelease06.age+=dt;if(p.waterRelease06.age>.38)p.waterRelease06=null;}
 if(!w.active&&W.shouldEnter(this,w))activate(this,w);
 if(!w.active){if(w.landHandoff08){w.landHandoff08.age+=Math.max(0,dt);if(w.landHandoff08.age>=w.landHandoff08.duration)w.landHandoff08=null;this.__frameKey=null;}oldUpdate.call(this,dt,keys,p,audio,onFall);W.transition(w,this.sim.mounted?(this.sim.mountAge<0?"UprightingBicycle":this.sim.mountAge<V.cycleReference.data.mount.duration?"MountingBicycle":"RidingOnLand"):p.swim.active?"FreeSwimming":w.state==="FreeSwimming"||w.state==="TowingBicycle"?"ShallowWaterRecovery":w.state);return;}
 this.audio=audio;this.riderPlayer=p;this.prepareSirenAudio?.();V.bicycleRev04.updateButton(this,dt,keys);if(this.pendingDismount)beginExit(this,p);
 advanceExitBody(this,w,dt);
 if(this.sim.mounted&&V.activeNajin?.bodyMats){const a=V.activeNajin,r=a.root(p,this);this.__fallSource={mats:a.bodyMats.map(m=>multiply(r,m)),speed:this.sim.speed,yaw:this.sim.yaw,at:[this.sim.x,this.sim.y,this.sim.z]};}
 if(w.recoveryRequested&&!w.tow&&!p.swim.active){w.recoveryAge=(w.recoveryAge??0)+dt;if(beginTow(this,p)){w.pendingMount=true;w.recoveryRequested=false;}else if(w.recoveryAge>1.4){w.recoveryRequested=false;p.waterRecover06=false;w.lastRecoveryReason="move closer to a reachable handle";}}
 const external=w.tow?[towCallback(this,w,p)]:[];if(w.pendingMount)external.push(body=>recoveryAssist06(this,w,p,body));W.advance(this,w,dt,keys,external);
 if(this.sim.mounted){const f=this.riderFrame(),root=this.riderRootMatrix(),hip=point(root,f.hip);p.x=hip[0];p.z=hip[2];p.feet=p.viewBase=root[13];p.ground=V.bicycleContact.install(this).ground(p.x,p.z,p.feet);p.grounded=false;p.yaw=Math.PI-this.sim.yaw+(this.sim.headYaw??0);p.vx=p.vy=p.vz=0;p.wet=true;p.swim.active=false;if(w.dismountAge>=.90)finishExit(this,p);}
 else if(w.tow)V.waterRuntime06.constrainTow(this,w,p,dt);
 else if(p.swim.active)W.transition(w,"FreeSwimming");
 drain(this,p,onFall);this.updateDebris(dt);
 if(this.ragdoll?.canonical&&!this.ragdoll.done){this.stepRagdoll(dt);const r=this.ragdoll;if(!r.done){p.x=r.p[2][0];p.z=r.p[2][2];p.feet=p.viewBase=r.p[0][1]-1.49;p.vx=p.vy=p.vz=0;}}
 if(!this.sim.mounted&&!p.swim.active&&(!w.tow||w.pendingMount))handoff(this,w,p,dt);
 if(w.pendingMount&&!w.active){w.pendingMount=false;this.mount(p);}
 this.sim.interactionState=w.state;this.waterState06=w.state;
};
function handleKey(b,p,code,repeat=false){
 if(!b)return null;const w=W.attach(b);if(repeat&&(code==="KeyE"||code==="KeyF"))return w.tow||w.active&&b.riding?{handled:true}:null;
 if(code==="KeyE"){
  if(w.tow){stopTow(b,p);return{handled:true,action:"release"};}
  if((!p.swim.active&&!p.wet)||b.riding)return null;const near=[-1,1].some(side=>Math.hypot(...minus(gripFrame(b,side).bar,[p.x,p.feet+.5,p.z]))<1.35);if(!near)return null;
  if(!w.active&&W.shouldEnter(b,w))activate(b,w);
  if(!w.active)return{handled:true,message:"MOVE THE BICYCLE INTO SHALLOW REACH"};
  if(p.carried)return{handled:true,message:"SET DOWN THE OBJECT BEFORE HOLDING THE BICYCLE"};
  return beginTow(b,p)?{handled:true,action:"grab"}:{handled:true,message:"SWIM CLOSER TO A HANDLE"};
 }
 if(code==="KeyF"&&b.near(p)){
  if(b.riding&&w.active){beginExit(b,p);return{handled:true,action:"dismount"};}
  if(!b.riding&&w.active){if(p.carried)return{handled:true,message:"SET DOWN THE OBJECT BEFORE RECOVERING THE BICYCLE"};const floor=V.bicycleContact.install(b).ground(b.sim.x,b.sim.z,b.sim.y),depth=surface(b.sim.x,b.sim.z)-floor;if(p.swim.active||depth>.53||w.deep&&w.measure?.gripDepth>.10)return{handled:true,message:"TOO DEEP TO MOUNT — TOW TO SHALLOW WATER"};
   w.lastRecoveryReason=null;p.waterRecover06=true;if(w.tow)w.pendingMount=true;else{w.recoveryRequested=true;w.recoveryAge=0;}W.transition(w,"ShallowWaterRecovery");return{handled:true,action:"recover"};}
 }
 return null;
}
function hint(b,p){
 const w=b?.water06;if(!w)return null;if(w.active&&b.riding)return w.dismountAge>=0?"LEAVING BICYCLE":w.deep?"F DISMOUNT INTO WATER":w.floatAmount>.25?"F DISMOUNT • FEET FLOATING":"F DISMOUNT";
 if(w.recoveryRequested||w.pendingMount)return "RECOVERING BICYCLE";
 if(w.lastRecoveryReason&&!w.tow)return "MOVE CLOSER TO A HANDLE • F TO RETRY";
 if(w.tow){const floor=V.bicycleContact.install(b).ground(b.sim.x,b.sim.z,b.sim.y),shallow=surface(b.sim.x,b.sim.z)-floor<=.53;return !p.swim.active&&shallow?"E RELEASE • F UPRIGHT AND MOUNT":"E RELEASE BICYCLE • TOW TOWARD SHALLOW WATER";}
 if(w.recoveryRequested||w.pendingMount)return "RECOVERING BICYCLE";
 if(w.active&&p.swim.active&&[-1,1].some(side=>len(minus(gripFrame(b,side).bar,[p.x,p.feet+.5,p.z]))<1.35))return"E HOLD A BICYCLE HANDLE";
 if(w.active&&!p.swim.active&&b.near(p)){const floor=V.bicycleContact.install(b).ground(b.sim.x,b.sim.z,b.sim.y);return surface(b.sim.x,b.sim.z)-floor>.53?"E HOLD HANDLE • TOW TO SHALLOW WATER":"F UPRIGHT AND MOUNT BICYCLE";}return null;
}

function wadeAmount06(b,p){
 if(!b||p.swim.active||!p.tow06&&!p.waterRecover06)return 0;
 let side=p.tow06?.side;if(side===undefined){let distance=Infinity;for(const q of [-1,1]){const g=gripFrame(b,q),d=len(minus(g.wrist,[p.x,p.feet+.8,p.z]));if(d<distance){distance=d;side=q;}}}
 const height=gripFrame(b,side).wrist[1]-(p.ground??p.feet);return 1-smooth(.30,1.10,height);
}

function armControl(b,p,side){if(!b)return null;if(p.tow06?.side===side)return{kind:"tow",frame:gripFrame(b,side).matrix,amount:p.tow06.amount??0,grip:p.tow06.amount??0};const release=p.waterRelease06,frame=release?.frames?.[side];if(frame){const amount=1-smooth(0,.35,release.age);return{kind:"release",frame,amount,grip:(release.grip??0)*amount};}return null;}
V.waterRuntime06={landBlend08,activate,armControl,gripFrame,blendHandFrames,releaseHands,beginTow,stopTow,beginExit,finishExit,handoff,handleKey,hint,owners,constrainTow,previewLand,recoveryAssist06,wadeAmount06};
})();