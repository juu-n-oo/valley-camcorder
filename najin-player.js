"use strict";
(()=>{
 const R=globalThis.ValleyNajinRecipe;if(!R)return;
 const {transform,multiply,point,direction,plus,minus,times,unit,cross,dot,clamp,smooth}=Valley;
 const Legacy=Valley.Yunmi,rest=R.rig.map(j=>j.at),S=R.skeleton;
 const lerp=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
 const ident=()=>transform([0,0,0]);
 const invRot=m=>new Float32Array([m[0],m[4],m[8],0,m[1],m[5],m[9],0,m[2],m[6],m[10],0,0,0,0,1]);
 const between=(a,b)=>{
  a=unit(a);b=unit(b);const c=clamp(dot(a,b),-1,1),v=cross(a,b),n=Math.hypot(...v);
  if(n<1e-7)return c>0?ident():transform([0,0,0],Math.PI);
  const [x,y,z]=times(v,1/n),s=n,t=1-c;
  return new Float32Array([t*x*x+c,t*x*y+s*z,t*x*z-s*y,0,t*x*y-s*z,t*y*y+c,t*y*z+s*x,0,t*x*z+s*y,t*y*z-s*x,t*z*z+c,0,0,0,0,1]);
 };
 const span=(a,b,ra,rb)=>{const m=between(minus(rb,ra),minus(b,a));m.set(a,12);return m;};
 const reach=(a,b,len)=>plus(a,times(unit(minus(b,a)),Math.min(Math.hypot(...minus(b,a)),len-.002)));
 function knee(a,b,pole,u,l){
  const delta=minus(b,a),d=clamp(Math.hypot(...delta),Math.abs(u-l)+.0001,u+l-.0001),axis=unit(delta);
  const x=(u*u-l*l+d*d)/(2*d),v=unit(minus(pole,times(axis,dot(pole,axis))));
  return plus(a,plus(times(axis,x),times(v,Math.sqrt(Math.max(0,u*u-x*x)))));
 }
 // Rest-to-pose swing plus a distributed forearm roll; the wrist, forearm and hand share one frame.
 function spanRoll06(a,b,ra,rb,normal,wanted,weight=1){
  const base=span(a,b,ra,rb),axis=unit(minus(b,a));
  const project=v=>unit(minus(v,times(axis,dot(v,axis))));
  const from=project(direction(base,normal)),to=project(wanted);
  const angle=Math.atan2(dot(axis,cross(from,to)),clamp(dot(from,to),-1,1))*weight;
  const [x,y,z]=axis,c=Math.cos(angle),sn=Math.sin(angle),t=1-c;
  const roll=new Float32Array([t*x*x+c,t*x*y+sn*z,t*x*z-sn*y,0,t*x*y-sn*z,t*y*y+c,t*y*z+sn*x,0,t*x*z+sn*y,t*y*z-sn*x,t*z*z+c,0,0,0,0,1]);
  const m=multiply(roll,base);m.set(a,12);return m;
 }
 function aimNeck06(fit,offset,amount){if(amount<1e-6)return fit;const at=[fit.neck[12],fit.neck[13],fit.neck[14]],neck=multiply(fit.neck,transform([0,0,0],.34*amount));neck.set(at,12);const head=fit.head.slice();head.set(point(neck,offset),12);return {...fit,neck,head};}
 function palette(mats){const a=new Float32Array(rest.length*16);mats.forEach((m,i)=>a.set(multiply(m,transform(times(rest[i],-1))),i*16));return a;}
 function locomotion05(speed,active=true,avatar=null){const run=active?smooth(1.7,5.05,speed):smooth(2.8,5.05,speed),stride=active?Math.min(.30,speed*.20)+.06*run:clamp(speed*.076,0,.34);const original={run,stride,duty:active?.5-.26*run:.5};return avatar?Valley.locomotion14?.gait(avatar,original)??original:original;}
 function gaitFoot05(phase,duty,run,avatar=null,gait=null){const u=((phase%(2*Math.PI))+2*Math.PI)%(2*Math.PI),span=2*Math.PI*duty,stance=u<=span,t=stance?u/span:(u-span)/(2*Math.PI-span);const original={u,stance,t,x:stance?1-2*t:-Math.cos(Math.PI*t),lift:stance?0:Math.sin(Math.PI*t)*(.07+run*.09),pitch:stance?.18*(1-smooth(0,.30,t))-.40*smooth(.65,1,t):-.40*(1-smooth(0,.5,t))+.18*smooth(.6,1,t)};return avatar&&gait?Valley.locomotion14?.foot(avatar,phase,gait,original)??original:original;}
 function soleHeight05(bone,pitch){if(typeof NajinNativeHulls05==="undefined")return S.ankleOffset;const shape=NajinNativeHulls05.groups.find(x=>x.bone===bone),m=transform([0,0,0],pitch);let low=0;for(const q of shape.points)low=Math.min(low,m[1]*q[0]+m[5]*q[1]+m[9]*q[2]);return -low+.00015;}
 class Najin {
  constructor(renderer){
   this.canonical=true;this.rig=R.rig;this.models={};Valley.activeNajin=this;
   for(const n of ["body","arm_left","arm_right","shirt","sleeve_left","sleeve_right","shorts","shoe_left","shoe_right","ponytail","head"])
    this.models[n]=Valley.blenderAssets.meshes(renderer,"najin_"+n,{toon:52,face:54});
   this.hand=Valley.weaponHands.make(renderer,null,"najin_hand");this.phase=0;this.age=0;this.thirdPerson=false;
   this.prone=0;this.duck=0;this.seat=0;this.footLocks={};this.lastStance={};this.releasedFoot={};this.move=[0,0,-1];this.phaseRate=0;this.expression="neutral";this.blink=0;
   const v=Valley.blenderAssets.get("yunmi_shirt").anchors.voice;
   this.voiceBanks=Object.fromEntries(v.banks.map(b=>[b.key,{...b,index:0,last:-Infinity}]));
   this.voices=Object.fromEntries(v.banks.map(b=>[b.key,typeof Audio==="undefined"?[]:b.clips.map(n=>new Audio("assets/audio/yunmi/"+n+".wav"))]));
   this.voiceCooldown=0;this.health=100;this.hair=0;this.gesture="idle";this.maxSegmentError=0;
  }
  say(name){return Legacy.prototype.say.call(this,name);}
  perform(name,duration=1.8){this.actionGesture=name;this.actionUntil=this.age+duration;}
  root(p,bike){return bike?.riding?multiply(bike.riderRootMatrix(),transform([0,0,0],0,Math.PI)):transform([p.x,p.feet,p.z],0,-p.yaw);}
  camera(p,bike,aspect,map){return Legacy.prototype.camera.call(this,p,bike,aspect,map);}
  update(dt,p,bike,fall){
   this.player=p;this.bike=bike;
   this.dt=clamp(dt,0,.1);this.age+=this.dt;this.voiceCooldown=Math.max(0,this.voiceCooldown-this.dt);
   Valley.locomotion14?.update(this,p,bike,fall,this.dt);
   const speed=Math.min(6,Math.hypot(p.vx,p.vz)),gait=locomotion05(speed,!p.prone&&!p.swim.active&&!p.seat&&p.eyeHeight>=1.3,this),stride=Math.max(.075,gait.stride);
   this.phaseRate=speed>.07?speed*Math.PI*gait.duty/stride:0;this.gait05={...gait,stride,stepsPerSecond:this.phaseRate/Math.PI};
   if(speed>.07){
    this.phase+=this.phaseRate*this.dt;
    const m=this.root(p,bike),velocity=[p.vx,0,p.vz];
    this.move=unit([0,4,8].map(i=>dot(velocity,[m[i],m[i+1],m[i+2]])));
   }
   const a=1-Math.exp(-this.dt*14);
   this.prone+=((p.swim.active?.70:Number(p.prone))-this.prone)*a;
   this.wadeTow06=(this.wadeTow06??0)+((Valley.waterRuntime06?.wadeAmount06(bike,p)??0)-(this.wadeTow06??0))*a;
   const managedWade06=!!(p.tow06||p.waterRecover06)&&!p.swim.active,duckTarget06=managedWade06?this.wadeTow06:Number(!p.prone&&!p.seat&&p.eyeHeight<1.3);this.duck+=(duckTarget06-this.duck)*a;
   this.seat+=(Number(!!p.seat)-this.seat)*a;this.speed=speed;
   Valley.weaponStance07?.update(this,p,bike,fall,this.dt);
   const weaponStanceTarget06=Number(!!p.ownsLauncher&&!p.holstered&&!p.carried&&!p.swim.active&&!bike?.riding&&(!p.prone||(this.weaponPose07?.prone??0)>.001||(Valley.pistolStance08?.floorWeight(this)??0)>.001||(Valley.ground16?.proneWeight(this)??0)>.001));this.weaponStance06=(this.weaponStance06??0)+(weaponStanceTarget06-(this.weaponStance06??0))*(1-Math.exp(-this.dt*12));this.weaponTorsoYaw06=(this.weaponTorsoYaw06??.65)+((Valley.weaponStance07?.torsoYaw(this)??(.65+(this.weaponKind05==="rifle"?.38*Valley.smooth(.2,.995,this.weaponAim05??0):0)))-(this.weaponTorsoYaw06??.65))*(1-Math.exp(-this.dt*12));this.reloadLook06=(this.reloadLook06??0)+(((this.weaponKind05==="rifle"?Valley.rifle?.lookDown06:0)??0)-(this.reloadLook06??0))*(1-Math.exp(-this.dt*12));
   this.pose=p.swim.active?"swim":p.prone?(speed>.1?"crawl":"prone"):p.seat?"seated":this.duck>.5?(speed>.1?"crouch_walk":"crouched"):speed>3.2?"run":speed>.1?"walk":"standing";
   if(p.health<this.health)this.say("hurt");this.health=p.health;
   this.hair=Math.sin(this.age*2.8)*speed*.014;
  }
  shoulderWorld(side){
   const i=side<0?3:5,q=this.bodyMats?.[i];
   return point(this.root(this.player,this.bike),q?[q[12],q[13],q[14]]:rest[i]);
  }
  weaponPose(matrix,model,kind,aim,cam,probe){
   if(!this.player)return matrix;this.weaponAim05=aim;this.weaponKind05=kind;
   const actualCamera06=cam,referenceCamera06=kind==="rifle"&&aim<.05&&(this.reloadLook06??0)>1e-6?Valley.rifleHandling06?.referenceCamera(this):null;if(referenceCamera06)cam=referenceCamera06;
   const m=matrix.slice(),displayScale=kind==="pistol"?.60:.35,finish06=()=>{if(referenceCamera06)m.set(Valley.rifleHandling06.viewMatrix(m,this,actualCamera06,referenceCamera06));return m;};
   for(const i of [0,1,2,4,5,6,8,9,10,12,13,14])m[i]*=displayScale;
   // Raise the physical grip into the view before enforcing native shoulder reach.
   m[13]+=.11+.015*aim;if(kind==="pistol")m[12]-=.035*(1-aim);
   if(model.railStart&&model.muzzle){
    const focus=[0,0,-(model.reach??30)],pivot=point(m,[0,0,0]);
    for(let i=0;i<3;i++){
     const muzzle=point(m,model.muzzle),from=unit(minus(muzzle,point(m,model.railStart))),to=unit(minus(focus,muzzle));
     const q=between(from,to),rotated=multiply(q,m);
     rotated.set(plus(pivot,direction(q,minus([m[12],m[13],m[14]],pivot))),12);m.set(rotated);
    }
   }
   Valley.weaponStance07?.adjustWeapon(this,m,kind,cam);
   const sight06=Valley.weaponView06?.prepare(m,kind,Valley.weaponStance07?.aim(this,aim)??aim);
   if(!probe)return finish06();
   let held;Valley.weaponPoseProbe05=true;
   try{held=probe(m);}finally{Valley.weaponPoseProbe05=false;}
   if(kind==="pistol")Valley.pistolStance08?.addSupport(this,held);
   const unique=new Map();
   for(const h of held.opaque)if(h.palette&&h.handSide!==undefined)unique.set(h.handSide,h);
   const local=q=>{const d=minus(q,cam.at);return [0,4,8].map(i=>dot(d,[cam.toWorld[i],cam.toWorld[i+1],cam.toWorld[i+2]]));};
   const desired=[m[12],m[13],m[14]],radius=S.upperArm+S.forearm-.004;
   const constraints=[...unique].filter(([side])=>side!==-1||(!this.weaponDoorUse07&&!Valley.pistolStance08?.oneHand(this)&&!Valley.weaponRun09?.oneHand(this)&&!Valley.ground16?.oneHand(this)&&!(kind==="pistol"&&(this.player.swim.amount??0)>.018))).map(([side,h])=>({side,forward17:direction(h.matrix,[1,0,0]),palmOffset17:minus(point(h.matrix,this.hand.anchors.palm),desired),center:minus(local(this.shoulderWorld(side)),minus(point(h.matrix,[0,0,0]),desired))}));
   let fitted=desired.slice();
   for(let pass=0;pass<32;pass++){let error=0;
    for(const c of constraints){const delta=minus(fitted,c.center),d=Math.hypot(...delta);error=Math.max(error,d-radius);
     if(d>radius)fitted=plus(c.center,times(delta,radius/d));}
    if(error<1e-7)break;
   }
   if(sight06)fitted=Valley.weaponView06.depth(fitted,constraints,radius,sight06);
   if(kind==="rifle"&&(Valley.rifle?.activeShift06??0)>.001){const fix=Valley.weaponView06.fixedDepth(desired,constraints,radius);if(fix)fitted=lerp(fitted,fix,Valley.rifle.activeShift06);}
   fitted=Valley.ground16?.projectWeapon(this,fitted,constraints,radius,cam,m,kind)??fitted;
   fitted=Valley.anatomy17?.projectWeapon(this,fitted,constraints,radius,cam,m,kind)??fitted;
   m.set(fitted,12);
   this.weaponReach05={kind,aim,correction:Math.hypot(...minus(fitted,desired)),constraints:constraints.map(c=>({side:c.side,error:Math.max(0,Math.hypot(...minus(fitted,c.center))-radius)}))};
   return finish06();
  }
  fitHeld(held,cam){
   this.weaponFrames06={};
   if(!this.player)return;
   const parts=held.opaque,glass=Array.isArray(held.glass)?held.glass:held.glass?.mesh?[held.glass]:[];
   const hands=parts.filter(p=>p.palette&&p.handSide!==undefined);
   if(!hands.length)return;
   const local=q=>{const d=minus(q,cam.at);return [0,4,8].map(i=>dot(d,[cam.toWorld[i],cam.toWorld[i+1],cam.toWorld[i+2]]));};
   for(const h of hands)this.weaponFrames06[h.handSide]=multiply(cam.toWorld,h.matrix??ident());
   this.presentationHands=hands.map(h=>({matrix:h.matrix.slice(),palette:h.palette,side:h.handSide}));
   for(const h of hands){
    const shoulder=local(this.shoulderWorld(h.handSide)),wrist=point(h.matrix??ident(),[0,0,0]);
    const elbow=knee(shoulder,wrist,[h.handSide*.7,-.30,.45],S.upperArm,S.forearm);
    for(const a of parts)if(a.handSide===h.handSide&&a.effect?.sleeve){
     const old=a.effect.sleeve;a.effect={...a.effect,ik:true,sleeve:[...shoulder,...elbow,...lerp(elbow,wrist,.72),...wrist,...old.slice(12,15)]};
    }
   }
  }
  fitInteractions(parts,cam){
   if(!this.player)return;
   const local=q=>{const d=minus(q,cam.at);return [0,4,8].map(i=>dot(d,[cam.toWorld[i],cam.toWorld[i+1],cam.toWorld[i+2]]));};
   for(const h of parts.filter(p=>p.palette&&p.handSide!==undefined)){
    const shoulder=this.shoulderWorld(h.handSide),old=point(h.matrix,[0,0,0]),wrist=reach(shoulder,old,S.upperArm+S.forearm);
    h.matrix=h.matrix.slice();h.matrix.set(plus([h.matrix[12],h.matrix[13],h.matrix[14]],minus(wrist,old)),12);
    (this.weaponFrames06??={})[h.handSide]=h.matrix;
    const a=local(shoulder),b=local(wrist),elbow=knee(a,b,[h.handSide*.7,-.3,.45],S.upperArm,S.forearm);
    for(const part of parts)if(part.handSide===h.handSide&&part.effect?.sleeve){
     const old=part.effect.sleeve;part.effect={...part.effect,ik:true,sleeve:[...a,...elbow,...lerp(elbow,b,.72),...b,...old.slice(12,15)]};
    }
   }
  }
  soleFit05(ankle,bone,pitch,plant,p,b,root){
   const fallback={x:ankle[0],z:ankle[2],height:soleHeight05(bone,pitch),pitch,roll:0};if(!p.grounded||!b||typeof NajinNativeHulls05==="undefined")return fallback;
   const key=[ankle[0],ankle[2],bone,pitch,plant,p.x,p.z,p.feet,p.yaw,this.speed>.12].join("|");this.__soleCache05??={};if(this.__soleCache05[bone]?.key===key)return this.__soleCache05[bone].value;
   const contact=Valley.bicycleContact.install(b),ground=(x,z)=>contact.ground(x,z,p.feet+.5),base=point(root,[ankle[0],0,ankle[2]]);
   const front=ground(base[0]-root[8]*.12,base[2]-root[10]*.12),back=ground(base[0]+root[8]*.12,base[2]+root[10]*.12),left=ground(base[0]-root[0]*.10,base[2]-root[2]*.10),right=ground(base[0]+root[0]*.10,base[2]+root[2]*.10);
   const footPitch=pitch+Math.atan2(front-back,.24),roll=Math.atan2(right-left,.20),rotation=transform([0,0,0],footPitch,0,roll),pivot=plant?[0,-S.ankleOffset,Math.abs(pitch)<1e-5?0:pitch>0?.075:-.20]:[0,0,0],delta=minus(pivot,direction(rotation,pivot)),x=ankle[0]+delta[0],z=ankle[2]+delta[2],at=point(root,[x,0,z]),shape=NajinNativeHulls05.groups.find(q=>q.bone===bone);let height=-Infinity;
   for(const q of shape.points){const X=rotation[0]*q[0]+rotation[4]*q[1]+rotation[8]*q[2],Y=rotation[1]*q[0]+rotation[5]*q[1]+rotation[9]*q[2],Z=rotation[2]*q[0]+rotation[6]*q[1]+rotation[10]*q[2],wx=at[0]+root[0]*X+root[8]*Z,wz=at[2]+root[2]*X+root[10]*Z;height=Math.max(height,ground(wx,wz)-p.feet-Y);}
   const value={x,z,height:height+(this.speed>.12?.00015:0),pitch:footPitch,roll};this.__soleCache05[bone]={key,value};return value;
  }
  planted(side,foot,on,p,root,phase,front){
   if(this.speed<.12||this.prone>.1||this.seat>.1||!p.grounded){delete this.footLocks[side];this.lastStance[side]=false;return foot;}
   if(!on){this.lastStance[side]=false;this.releasedFoot[side]=false;return foot;}
   if(this.releasedFoot[side])return foot;
   if(!this.lastStance[side]){
    const elapsed=((phase%(2*Math.PI))+2*Math.PI)%(2*Math.PI)/Math.max(.001,this.phaseRate);
    this.footLocks[side]=minus(point(root,front),times([p.vx,0,p.vz],elapsed));
   }
   this.lastStance[side]=true;
   const v=minus(this.footLocks[side],point(root,[0,0,0])),held=[0,4,8].map(i=>dot(v,[root[i],root[i+1],root[i+2]]));held[1]=foot[1];
   if(Math.hypot(...minus(held,foot))>.42){this.releasedFoot[side]=true;return foot;}
   return held;
  }
  render(p,bike,fall){
   const full=this.thirdPerson,root=this.root(p,bike),out=[],mats=rest.map(q=>transform(q));
   const cycling=bike?.riding&&Valley.cycleAnatomy,cycle=cycling?bike.riderFrame():null;
   const speed=this.speed??0,gait=locomotion05(speed,this.prone<.1&&this.duck<.1&&this.seat<.1&&!p.swim.active,this),{run,stride,duty}=gait,travel=clamp(speed/.25,0,1),wave=Math.sin(this.phase);
   const seatY=p.seat?.kind==="cushion"?.16:.52;
   let hip=[wave*.008*travel,S.hipHeight-.025*travel-.055*run+Math.abs(wave)*.008*travel,0];
   hip=lerp(hip,[0,.43,.13],this.duck);hip=lerp(hip,[0,seatY,0],this.seat);hip=lerp(hip,[0,.235,0],this.prone);
   if(!cycling&&speed<.12&&this.prone<.1&&this.duck<.1&&this.seat<.1){const dx=rest[19][0]-rest[7][0],dz=rest[19][2],L=S.thigh+S.shin-.00015;hip[1]=Math.min(hip[1],S.ankleOffset+Math.sqrt(L*L-dx*dx-dz*dz));}
   this.__freeFeet05=null;
   if(!cycling&&this.prone<.1&&this.duck<.1&&this.seat<.1){
    this.__freeFeet05={};const L=S.thigh+S.shin-(speed>.12?.003:.00015);
    for(const side of [-1,1]){const fi=side<0?19:20,t=side<0?7:9,a=this.phase+(side<0?0:Math.PI),foot=gaitFoot05(a,duty,run,this,gait),raw=plus(rest[fi],times(this.move,stride*foot.x)),front=plus(rest[fi],times(this.move,stride+(gait.bias??0)));raw[1]+=foot.lift*travel;
     const raw07=Valley.weaponStance07?.walkingFoot(this,side,raw)??raw,held=this.planted(side,raw07,foot.stance,p,root,a,front),fit=this.soleFit05(held,fi,foot.pitch*travel,foot.stance&&p.grounded,p,bike,root),ankle=[fit.x,fit.height+foot.lift*travel,fit.z],dx=ankle[0]-(hip[0]+rest[t][0]-rest[0][0]),dz=ankle[2]-(hip[2]+rest[t][2]-rest[0][2]);
     if(!Valley.locomotion14?.active(this))hip[1]=Math.min(hip[1],ankle[1]+Math.sqrt(Math.max(.01,L*L-dx*dx-dz*dz)));this.__freeFeet05[side]={ankle,pitch:fit.pitch,roll:fit.roll,stance:foot.stance,t:foot.t};
    }
    const half=((this.phase%Math.PI)+Math.PI)%Math.PI,span=2*Math.PI*duty;if(!Valley.locomotion14?.active(this)&&span<Math.PI&&half>span)hip[1]=Math.min(hip[1]+.03*run*Math.sin(Math.PI*(half-span)/(Math.PI-span)),.765);
   }
   if(Valley.locomotion14?.active(this)&&this.__freeFeet05)hip=Valley.locomotion14.hip(this,p,bike,hip,this.__freeFeet05,gait);
   if(bike?.riding){const h=bike.sim.riderPose()?.hip;if(h)hip=[-h[0],h[1],-h[2]];}
   if(!cycling)hip=Valley.weaponStance07?.hip(this,hip)??hip;
   const rad=Math.PI/180;let turn=transform([0,0,0],cycling?-cycle.pose.lean:-( ((2+run*6)*travel*(1-this.duck)+20*this.duck+26*(this.wadeTow06??0))*(1-this.seat)*(1-this.prone)+90*this.prone)*rad+(Valley.weaponStance07?.torsoPitch(this)??0),
    wave*2.5*travel*(1-this.prone-this.seat)*rad-(this.weaponTorsoYaw06??.65)*(this.weaponStance06??0),wave*.9*travel*(1-this.prone-this.seat)*rad);
   let torso=cycling?Valley.cycleAnatomy.toCharacter(cycle.torsoMatrix):multiply(transform(hip),turn);mats[0]=transform(hip,cycling?-(cycle.pose.pelvisPitch??0):-90*this.prone*rad);
   for(const i of [1,15,16,17,18])mats[i]=multiply(torso,transform(minus(rest[i],rest[0])));
   if(cycling){mats[0]=Valley.cycleAnatomy.toCharacter(cycle.pelvisMatrix);mats[15]=Valley.cycleAnatomy.toCharacter(cycle.spineMatrix);mats[1]=Valley.cycleAnatomy.toCharacter(cycle.chestMatrix);mats[16]=Valley.cycleAnatomy.toCharacter(cycle.neckMatrix);}
   if(!cycling){const upper07=Valley.weaponStance07?.upperBody(this,hip,turn,mats);if(upper07){torso=upper07.torso;turn=upper07.turn;}}
   mats[31]=cycling?multiply(mats[0],transform(minus(rest[31],rest[0]))):transform(plus(hip,[0,.10*clamp(this.duck+this.seat*.8,0,1)*(1-this.prone),0]),-90*this.prone*rad);
   if(!cycling)Valley.pistolStance08?.pelvisDetail(this,mats);
   const head=point(torso,minus(rest[2],rest[0])),rawHeadTurn=multiply(turn,transform([0,0,0],((Valley.weaponStance07?.headProne(this,p.swim.active)??((p.swim.active?90:72)*this.prone))+8*this.duck+26*(this.wadeTow06??0)*(1-this.prone))*rad+(cycling?0:clamp(p.pitch??0,-.65,.65)-(this.reloadLook06??0)+((2+run*6)*travel*(1-this.duck)*(1-this.seat)*(1-this.prone))*rad),(cycling?0:(this.weaponTorsoYaw06??.65)*(this.weaponStance06??0))));
   const headTurn=cycling?rawHeadTurn:Valley.anatomy17?.headTarget(this,rawHeadTurn)??rawHeadTurn;
   mats[2]=cycling?Valley.cycleAnatomy.toCharacter(cycle.headMatrix):multiply(transform(head),headTurn);
   if(!cycling&&Valley.neck06){const neckAt=Valley.ground16?.neckAt(this,torso,mats)??point(torso,minus(rest[16],rest[0])),look=Valley.neck06.angles(multiply(invRot(turn),headTurn)),fit=aimNeck06((Valley.anatomy17?.neckFrame(this,turn,neckAt,minus(rest[2],rest[16]),headTurn)??Valley.neck06.frame(turn,neckAt,minus(rest[2],rest[16]),look)),minus(rest[2],rest[16]),this.weaponKind05==="rifle"?(this.weaponAim05??0):0);mats[16]=fit.neck;mats[2]=fit.head;this.neckAngles06=fit.angles;}
   if(!cycling)Valley.coverPeek12?.head(this,root,turn,mats);
   if(!cycling)Valley.locomotion14?.head(this,root,turn,mats);
   this.weaponPhysicalHead06=multiply(root,mats[2]);this.weaponReferenceHead06=this.weaponPhysicalHead06;
   if(!cycling&&(this.reloadLook06??0)>1e-6&&Valley.neck06){const rawNeutralTurn06=multiply(turn,transform([0,0,0],((Valley.weaponStance07?.headProne(this,p.swim.active)??((p.swim.active?90:72)*this.prone))+8*this.duck+26*(this.wadeTow06??0)*(1-this.prone))*rad+(cycling?0:clamp(p.pitch??0,-.65,.65)+((2+run*6)*travel*(1-this.duck)*(1-this.seat)*(1-this.prone))*rad),(cycling?0:(this.weaponTorsoYaw06??.65)*(this.weaponStance06??0)))),neutralTurn06=Valley.anatomy17?.headTarget(this,rawNeutralTurn06,true)??rawNeutralTurn06,neckAt06=Valley.ground16?.neckAt(this,torso,mats)??point(torso,minus(rest[16],rest[0])),look06=Valley.neck06.angles(multiply(invRot(turn),neutralTurn06)),neutral06=aimNeck06((Valley.anatomy17?.neckFrame(this,turn,neckAt06,minus(rest[2],rest[16]),neutralTurn06)??Valley.neck06.frame(turn,neckAt06,minus(rest[2],rest[16]),look06)),minus(rest[2],rest[16]),this.weaponKind05==="rifle"?(this.weaponAim05??0):0);this.weaponReferenceHead06=multiply(root,neutral06.head);}
   this.maxSegmentError=0;
   for(const side of [-1,1]){
    const left=side<0,u=left?3:5,t=left?7:9,fi=left?19:20,a=this.phase+(left?0:Math.PI),step=Math.cos(a);
    const foot=gaitFoot05(a,duty,run,this,gait),gaitPhase=foot.u,stance=foot.stance,stanceT=foot.t,gaitX=stride*foot.x;
    let ankle=plus(plus(rest[fi],times(this.move,gaitX)),[0,foot.lift*travel,0]);
    ankle=lerp(ankle,[rest[fi][0],rest[fi][1],-.10-Math.cos(a)*stride*.48],this.duck);
    ankle=lerp(ankle,[rest[fi][0],rest[fi][1],-.28],this.seat);
    ankle=lerp(ankle,[side*.105,rest[fi][1],.58-Math.cos(a)*.065*travel],this.prone);
    if(p.swim.active&&!cycling){const swimPhase=(p.swim.phase??this.age*2)+(side<0?0:Math.PI);ankle=[side*(.10+.018*Math.sin(swimPhase)),hip[1]-.20+.04*Math.sin(swimPhase),hip[2]+.48+.04*Math.cos(swimPhase)];}
    const front=lerp(plus(rest[fi],times(this.move,stride+(gait.bias??0))),[rest[fi][0],rest[fi][1],-.10-stride*.48],this.duck);
    const cycleArm=cycling?cycle.arms.find(a=>(a.side>0)===left):null;
    ankle=cycling?plus(Valley.cycleAnatomy.flipped(cycleArm.shoe),[0,S.ankleOffset,0]):this.__freeFeet05?this.__freeFeet05[side].ankle.slice():this.planted(side,ankle,stance,p,root,a,front);
    let footPitch=foot.pitch*travel,footRoll=0;if(this.__freeFeet05){ankle=this.__freeFeet05[side].ankle.slice();footPitch=this.__freeFeet05[side].pitch;footRoll=this.__freeFeet05[side].roll;}
    if(!cycling&&((this.weaponPose07?.kneel??0)+(this.weaponPose07?.prone??0)+(this.pistolPose08?.kneel??0)+(Valley.pistolStance08?.floorWeight(this)??0)+(Valley.ground16?.weight(this)??0))>1e-5){const fp07=Valley.weaponStance07.leg(this,side,ankle,footPitch);ankle=fp07.at;footPitch=fp07.pitch;footRoll=fp07.roll??footRoll;}
    const h=Valley.pistolStance08?.legHip(this,side,hip,mats[0])??plus(hip,minus(rest[t],rest[0]));if(!cycling)ankle=reach(h,ankle,S.thigh+S.shin+(speed<.12&&this.prone<.1&&this.duck<.1&&this.seat<.1?.0019:0));
    const leg17=!cycling&&Valley.anatomy17?Valley.anatomy17.leg(this,side,h,ankle,mats,footPitch,footRoll):null;if(leg17)ankle=leg17.ankle;
    const k=leg17?leg17.knee:cycling?Valley.cycleAnatomy.flipped(cycleArm.knee):knee(h,ankle,Valley.weaponStance07?.kneePole(this,side,h,ankle,unit(lerp([side*.06,0,-1],[0,-1,0],this.prone)))??unit(lerp([side*.06,0,-1],[0,-1,0],this.prone)),S.thigh,S.shin);
    mats[t]=leg17?.upper??span(h,k,rest[t],rest[t+1]);mats[t+1]=leg17?.lower??span(k,ankle,rest[t+1],rest[fi]);mats[fi]=transform(ankle,-90*this.prone*rad);
    if(!cycling&&this.prone<.1&&this.duck<.1&&this.seat<.1){mats[fi]=transform(ankle,footPitch,0,footRoll);}

    if(!cycling&&((this.weaponPose07?.kneel??0)+(this.weaponPose07?.prone??0)+(this.pistolPose08?.kneel??0)+(Valley.pistolStance08?.floorWeight(this)??0)+(Valley.ground16?.weight(this)??0))>1e-5)mats[fi]=transform(ankle,footPitch,0,footRoll);
    if(leg17)mats[fi]=leg17.foot;
    if(cycling){const q=Valley.cycleAnatomy.toCharacter(cycleArm.shoeMatrix).slice();q.set(ankle,12);mats[fi]=q;}
    mats[fi+2]=multiply(mats[fi],transform(minus(rest[fi+2],rest[fi])));
    mats[left?29:30]=span(k,plus(k,unit(plus(unit(minus(k,h)),unit(minus(ankle,k))))),rest[t+1],
     plus(rest[t+1],unit(plus(unit(minus(rest[t+1],rest[t])),unit(minus(rest[fi],rest[t+1]))))));
    mats[left?25:26]=span(lerp(k,ankle,.5),ankle,rest[left?25:26],rest[fi]);
    let shoulder=cycling?Valley.cycleAnatomy.flipped(cycleArm.shoulder):point(torso,minus(rest[u],rest[0]));const rw=minus(times(rest[left?23:24],2),rest[u+1]);
    if(!cycling&&Valley.anatomy17)shoulder=Valley.anatomy17.shoulder(this,side,torso,mats);
    if(!cycling&&!Valley.anatomy17&&(this.weaponStance06??0)>.001){const ci=left?17:18,clav=point(torso,minus(rest[ci],rest[0])),rel=direction(transform([0,0,0],0,side*.85*this.weaponStance06*(1-.5*(this.weaponPose07?.prone??0)),side*.60*(this.weaponPose07?.prone??0)),minus(rest[u],rest[ci]));shoulder=plus(clav,direction(turn,rel));mats[ci]=span(clav,shoulder,rest[ci],rest[u]);}

    let wrist=plus(point(torso,minus(rw,rest[0])),[0,.007*Math.sin(this.age*1.7),step*stride*.34]);
    wrist=lerp(wrist,[side*(.14+.018*Math.cos(a)),shoulder[1]-.11+step*.10,-.20-step*.08],run*(1-this.duck)*(1-this.prone)*(1-this.seat));
    wrist=lerp(wrist,[side*.13,seatY+.05,-.23],this.seat);
    wrist=lerp(wrist,[side*.16,.065,-.72-Math.cos(a)*.025*travel],this.prone);
    if(p.swim.active&&!cycling){const swimPhase=(p.swim.phase??this.age*2)+(side<0?0:Math.PI),extension=.5-.5*Math.cos(swimPhase),recovery=Math.max(0,Math.sin(swimPhase));wrist=plus(shoulder,[side*(.10+.025*Math.sin(swimPhase)),-.14+.12*recovery,-.16-.15*extension]);}
    if(!cycling)wrist=Valley.locomotion14?.freeWrist(this,side,wrist,shoulder,travel)??wrist;
    if(!cycling)wrist=Valley.pistolStance08?.freeWrist(this,side,wrist,torso,mats)??wrist;
    if(!cycling)wrist=Valley.weaponRun09?.freeWrist(this,side,wrist)??wrist;
    const waterArm06=!cycling?Valley.waterRuntime06?.armControl(bike,p,side):null;let waterHandFrame06=null,external=this.weaponWrists?.[side];if(waterArm06){const worldWrist=point(waterArm06.frame,[0,0,0]),d=minus(worldWrist,point(root,[0,0,0])),local=[0,4,8].map(i=>dot(d,[root[i],root[i+1],root[i+2]]));wrist=lerp(wrist,local,waterArm06.amount);external=point(root,wrist);}
    const waving=!external&&side>0&&(this.reviewGesture??(this.actionUntil>this.age?this.actionGesture:"idle"))==="wave";
    if(waving)wrist=plus(shoulder,[.08,.28,-.12]);
    if(external){const d=minus(external,point(root,[0,0,0]));wrist=[0,4,8].map(i=>dot(d,[root[i],root[i+1],root[i+2]]));}
    if(cycling)wrist=Valley.cycleAnatomy.flipped(cycleArm.wrist);
    if(!cycling)wrist=reach(shoulder,wrist,S.upperArm+S.forearm);
    const intent17=Valley.anatomy17?.handIntent(this,side,root,external?this.weaponFrames06?.[side]:null),arm17=!cycling&&Valley.anatomy17?Valley.anatomy17.arm(this,side,shoulder,wrist,mats,intent17):null;
    const elbow=arm17?.elbow??(cycling?Valley.cycleAnatomy.flipped(cycleArm.elbow):knee(shoulder,wrist,Valley.weaponStance07?.elbowPole(this,side,shoulder,wrist,lerp([side*.7,-.30,.45],[side*.18,-.70,-.10],run*(1-this.duck)*(1-this.prone)*(1-this.seat)))??lerp([side*.7,-.30,.45],[side*.18,-.70,-.10],run*(1-this.duck)*(1-this.prone)*(1-this.seat)),S.upperArm,S.forearm));
    if(cycling)mats[cycleArm.clavicleIndex]=span(Valley.cycleAnatomy.flipped(cycleArm.clavicle),shoulder,rest[cycleArm.clavicleIndex],rest[u]);
    mats[u]=span(shoulder,elbow,rest[u],rest[u+1]);mats[u+1]=span(elbow,wrist,rest[u+1],rw);
    mats[left?27:28]=span(elbow,plus(elbow,unit(plus(unit(minus(elbow,shoulder)),unit(minus(wrist,elbow))))),rest[u+1],
     plus(rest[u+1],unit(plus(unit(minus(rest[u+1],rest[u])),unit(minus(rw,rest[u+1]))))));
    mats[left?23:24]=span(lerp(elbow,wrist,.5),wrist,rest[left?23:24],rw);
    if(!external&&!cycling){
     let matrix=Valley.weaponHands.pose(root,{canonical:true,anchors:{palm:[0,0,0]}},side,wrist,unit(lerp(unit(minus(wrist,elbow)),[0,-.12,-1],Math.max(this.prone,run*.90))),unit(lerp(waving?[0,0,-1]:[side,.05,-.10],[0,-1,0],this.prone)));
     matrix=Valley.pistolStance08?.freeFrame(this,root,side,wrist,matrix)??matrix;
     matrix=Valley.weaponRun09?.freeFrame(this,side,wrist,matrix)??matrix;
     // Canonical palm is +local Y, thumb is +local Z. Mirror the left/right basis once.
     const palmNormal=direction(invRot(root),direction(matrix,[0,1,0]));
     mats[u]=spanRoll06(shoulder,elbow,rest[u],rest[u+1],[-side,0,0],palmNormal,.28);
     mats[u+1]=spanRoll06(elbow,wrist,rest[u+1],rw,[-side,0,0],palmNormal,1);
     mats[left?23:24]=spanRoll06(lerp(elbow,wrist,.5),wrist,rest[left?23:24],rw,[-side,0,0],palmNormal,.72);
     Valley.weaponHands.reach(out,this.hand,matrix,waving?0:.16+.65*run,{side,anatomy06:waving?false:{run},acting:waving?{name:"wave",amount:1}:run>.01?{name:"fist",amount:run}:undefined});
    }
    if(waterArm06){const freeMatrix=Valley.weaponHands.pose(root,{canonical:true,anchors:{palm:[0,0,0]}},side,wrist,unit(lerp(unit(minus(wrist,elbow)),[0,-.12,-1],this.prone)),unit(lerp([side,.05,-.10],[0,-1,0],this.prone)));waterHandFrame06=Valley.waterRuntime06.blendHandFrames(freeMatrix,waterArm06.frame,waterArm06.amount,side,point(root,wrist));const solution=Valley.cycleGrip.palette(this.hand,waterArm06.grip,{arm:{side:-side,handMatrix:waterHandFrame06}});for(const mesh of this.hand.skin)out.push({mesh,matrix:waterHandFrame06,palette:solution.matrices,handSide:side});if(waterArm06.kind==="tow"&&p.tow06){p.tow06.matrix=waterHandFrame06;p.tow06.solution=solution;p.tow06.handError=Math.hypot(...minus(point(waterHandFrame06,[0,0,0]),point(waterArm06.frame,[0,0,0])));}}
    if(external&&!cycling&&(waterHandFrame06||this.weaponFrames06?.[side])){const palmNormal=direction(invRot(root),direction(waterHandFrame06||this.weaponFrames06[side],[0,1,0]));mats[u]=spanRoll06(shoulder,elbow,rest[u],rest[u+1],[-side,0,0],palmNormal,.28);mats[u+1]=spanRoll06(elbow,wrist,rest[u+1],rw,[-side,0,0],palmNormal,1);mats[left?23:24]=spanRoll06(lerp(elbow,wrist,.5),wrist,rest[left?23:24],rw,[-side,0,0],palmNormal,.72);}
    if(arm17){mats[u]=arm17.upper;mats[u+1]=arm17.lower;mats[left?23:24]=arm17.lower.slice();mats[left?23:24].set(lerp(elbow,wrist,.5),12);}
    const err=Math.max(Math.abs(Math.hypot(...minus(h,k))-S.thigh),Math.abs(Math.hypot(...minus(k,ankle))-S.shin),
     Math.abs(Math.hypot(...minus(shoulder,elbow))-S.upperArm),Math.abs(Math.hypot(...minus(elbow,wrist))-S.forearm));
    this.maxSegmentError=Math.max(this.maxSegmentError,err);
   }
   let tail=multiply(transform(head),transform([0,0,0],-((20*this.duck)*(1-this.prone)+90*this.prone)*rad));
   tail.set(point(mats[2],minus(rest[11],rest[2])),12);
   for(let i=11;i<15;i++){
    tail=multiply(tail,transform(i===11?[0,0,0]:minus(rest[i],rest[i-1]),Math.sin(this.age*2.8-(i-11)*.45)*speed*.8*rad-(cycling?(cycle.pose.tailAvoid??0)*(i===11?.7:.1):0),0,Math.sin(this.age*1.7)*speed*.25*rad));
    mats[i]=tail;
   }
   if(cycling)for(const arm of cycle.arms){const matrix=multiply(bike.riderRootMatrix(),arm.handMatrix),solved=Valley.cycleGrip.palette(this.hand,arm.grip,{...arm.controls,arm});arm.handSolution=solved;for(const mesh of this.hand.skin)out.push({mesh,matrix,palette:solved.matrices,handSide:-arm.side});}
    const skin=palette(mats);this.bodyPalette=skin;this.bodyMats=mats;
   for(const [name,meshes]of Object.entries(this.models)){
    if((name==="head"||name==="ponytail")&&!full)continue;
    const side=name.endsWith("left")?-1:name.endsWith("right")?1:0;
    // Original skinned arms reach the same wrist as the held hand in both views.
    for(const mesh of meshes)out.push({mesh,matrix:root,palette:skin});
   }
   return out;
  }
 }
 Valley.NajinMath={between,span,knee,reach,palette};
 Valley.Najin=Najin;Valley.Yunmi=Najin;
})();
