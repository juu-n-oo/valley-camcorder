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
  const delta=minus(b,a),d=clamp(Math.hypot(...delta),Math.abs(u-l)+.001,u+l-.001),axis=unit(delta);
  const x=(u*u-l*l+d*d)/(2*d),v=unit(minus(pole,times(axis,dot(pole,axis))));
  return plus(a,plus(times(axis,x),times(v,Math.sqrt(Math.max(0,u*u-x*x)))));
 }
 function palette(mats){const a=new Float32Array(rest.length*16);mats.forEach((m,i)=>a.set(multiply(m,transform(times(rest[i],-1))),i*16));return a;}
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
  root(p,bike){return bike?.riding?multiply(bike.matrix(),transform([0,0,0],0,Math.PI)):transform([p.x,p.feet,p.z],0,-p.yaw);}
  camera(p,bike,aspect,map){return Legacy.prototype.camera.call(this,p,bike,aspect,map);}
  update(dt,p,bike,fall){
   this.player=p;this.bike=bike;
   this.dt=clamp(dt,0,.1);this.age+=this.dt;this.voiceCooldown=Math.max(0,this.voiceCooldown-this.dt);
   const speed=Math.min(6,Math.hypot(p.vx,p.vz)),stride=clamp(speed*.043,.07,.215);
   this.phaseRate=speed>.07?speed*Math.PI/(2*stride):0;
   if(speed>.07){
    this.phase+=this.phaseRate*this.dt;
    const m=this.root(p,bike),velocity=[p.vx,0,p.vz];
    this.move=unit([0,4,8].map(i=>dot(velocity,[m[i],m[i+1],m[i+2]])));
   }
   const a=1-Math.exp(-this.dt*14);
   this.prone+=(Number(p.prone||p.swim.active)-this.prone)*a;
   this.duck+=(Number(!p.prone&&!p.seat&&p.eyeHeight<1.3)-this.duck)*a;
   this.seat+=(Number(!!p.seat)-this.seat)*a;this.speed=speed;
   this.pose=p.swim.active?"swim":p.prone?(speed>.1?"crawl":"prone"):p.seat?"seated":this.duck>.5?(speed>.1?"crouch_walk":"crouched"):speed>3.2?"run":speed>.1?"walk":"standing";
   if(p.health<this.health)this.say("hurt");this.health=p.health;
   this.hair=Math.sin(this.age*2.8)*speed*.014;
  }
  shoulderWorld(side){
   const i=side<0?3:5,q=this.bodyMats?.[i];
   return point(this.root(this.player,this.bike),q?[q[12],q[13],q[14]]:rest[i]);
  }
  weaponPose(matrix,model,kind,aim,cam){
   if(!this.player)return matrix;
   const m=matrix.slice(),displayScale=.60;
   for(const i of [0,1,2,4,5,6,8,9,10,12,13,14])m[i]*=displayScale;
   const grip=kind==="rifle"?[.044,-.157,.058]:kind==="smg"?[.044,-.172,.063]:[.044,-.138,.058];
   const goal=[.13*(1-aim),-.12,-.29],hand=Valley.weaponHands.pose(m,this.hand,1,grip);
   let delta=minus(goal,point(hand,[0,0,0]));m.set(plus([m[12],m[13],m[14]],delta),12);
   const local=q=>{const d=minus(q,cam.at);return [0,4,8].map(i=>dot(d,[cam.toWorld[i],cam.toWorld[i+1],cam.toWorld[i+2]]));};
   const support=kind==="rifle"?[-.044,-.166,-.547]:kind==="smg"?[-.044,-.17,-.34]:null;
   for(let pass=0;pass<8;pass++){
    let shift=[0,0,0];
    for(const [side,at]of support?[[1,grip],[-1,support]]:[[1,grip]]){
     const wrist=point(Valley.weaponHands.pose(m,this.hand,side,at),[0,0,0]),shoulder=local(this.shoulderWorld(side));
     const correction=minus(reach(shoulder,wrist,S.upperArm+S.forearm),wrist);
     if(Math.hypot(...correction)>Math.hypot(...shift))shift=correction;
    }
    m.set(plus([m[12],m[13],m[14]],shift),12);
    if(Math.hypot(...shift)<.0001)break;
   }
   // This returned matrix is used by the muzzle physics and weapon rendering.
   if(model.railStart&&model.muzzle){
    const focus=[0,0,-(model.reach??30)],pivot=point(m,grip);
    for(let i=0;i<3;i++){
     const muzzle=point(m,model.muzzle),from=unit(minus(muzzle,point(m,model.railStart))),to=unit(minus(focus,muzzle));
     const q=between(from,to),rotated=multiply(q,m);
     rotated.set(plus(pivot,direction(q,minus([m[12],m[13],m[14]],pivot))),12);m.set(rotated);
    }
   }
   return m;
  }
  fitHeld(held,cam){
   if(!this.player)return;
   const parts=held.opaque,glass=Array.isArray(held.glass)?held.glass:held.glass?.mesh?[held.glass]:[];
   const hands=parts.filter(p=>p.palette&&p.handSide!==undefined);
   if(!hands.length)return;
   const local=q=>{const d=minus(q,cam.at);return [0,4,8].map(i=>dot(d,[cam.toWorld[i],cam.toWorld[i+1],cam.toWorld[i+2]]));};
   for(const h of hands){
    const shoulder=local(this.shoulderWorld(h.handSide)),wrist=point(h.matrix??ident(),[0,0,0]);
    const target=reach(shoulder,wrist,S.upperArm+S.forearm);
    h.matrix=h.matrix.slice();h.matrix.set(plus([h.matrix[12],h.matrix[13],h.matrix[14]],minus(target,wrist)),12);
   }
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
    const a=local(shoulder),b=local(wrist),elbow=knee(a,b,[h.handSide*.7,-.3,.45],S.upperArm,S.forearm);
    for(const part of parts)if(part.handSide===h.handSide&&part.effect?.sleeve){
     const old=part.effect.sleeve;part.effect={...part.effect,ik:true,sleeve:[...a,...elbow,...lerp(elbow,b,.72),...b,...old.slice(12,15)]};
    }
   }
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
   if(Math.hypot(...minus(held,foot))>.23){this.releasedFoot[side]=true;return foot;}
   return held;
  }
  render(p,bike,fall){
   const full=this.thirdPerson,root=this.root(p,bike),out=[],mats=rest.map(q=>transform(q));
   const cycling=bike?.riding&&Valley.cycleAnatomy,cycle=cycling?Valley.cycleAnatomy.frame(bike.sim.riderPose(),q=>bike.steered(q)):null;
   const speed=this.speed??0,run=smooth(2.8,5.05,speed),stride=clamp(speed*.043,0,.215),travel=clamp(speed/.25,0,1),wave=Math.sin(this.phase);
   const seatY=p.seat?.kind==="cushion"?.16:.52;
   let hip=[wave*.008*travel,S.hipHeight-.025*travel-.055*run+Math.abs(wave)*.008*travel,0];
   hip=lerp(hip,[0,.43,.13],this.duck);hip=lerp(hip,[0,seatY,0],this.seat);hip=lerp(hip,[0,.235,0],this.prone);
   if(bike?.riding){const h=bike.sim.riderPose()?.hip;if(h)hip=[-h[0],h[1],-h[2]];}
   const rad=Math.PI/180,turn=transform([0,0,0],cycling?-Math.max(22*rad,cycle.pose.lean):-( ((2+run*6)*travel*(1-this.duck)+20*this.duck)*(1-this.seat)*(1-this.prone)+90*this.prone)*rad,
    wave*2.5*travel*(1-this.prone-this.seat)*rad,wave*.9*travel*(1-this.prone-this.seat)*rad);
   const torso=multiply(transform(hip),turn);mats[0]=transform(hip,-90*this.prone*rad);
   for(const i of [1,15,16,17,18])mats[i]=multiply(torso,transform(minus(rest[i],rest[0])));
   mats[31]=transform(plus(hip,[0,.10*clamp(this.duck+this.seat*.8,0,1)*(1-this.prone),0]),-90*this.prone*rad);
   const head=point(torso,minus(rest[2],rest[0])),headTurn=multiply(turn,transform([0,0,0],(72*this.prone+8*this.duck)*rad));
   mats[2]=multiply(transform(head),headTurn);this.maxSegmentError=0;
   for(const side of [-1,1]){
    const left=side<0,u=left?3:5,t=left?7:9,fi=left?19:20,a=this.phase+(left?0:Math.PI),step=Math.sin(a);
    let ankle=plus(plus(rest[fi],times(this.move,Math.cos(a)*stride)),[0,Math.max(0,-step)*(.055+run*.045)*travel,0]);
    ankle=lerp(ankle,[rest[fi][0],rest[fi][1],-.10-Math.cos(a)*stride*.48],this.duck);
    ankle=lerp(ankle,[rest[fi][0],rest[fi][1],-.28],this.seat);
    ankle=lerp(ankle,[side*.105,rest[fi][1],.58-Math.cos(a)*.065*travel],this.prone);
    const front=lerp(plus(rest[fi],times(this.move,stride)),[rest[fi][0],rest[fi][1],-.10-stride*.48],this.duck);
    const cycleArm=cycling?cycle.arms.find(a=>(a.side>0)===left):null;
    ankle=cycling?plus(Valley.cycleAnatomy.flipped(cycleArm.shoe),[0,S.ankleOffset,0]):this.planted(side,ankle,step>=0,p,root,a,front);
    const h=plus(hip,minus(rest[t],rest[0]));ankle=reach(h,ankle,S.thigh+S.shin);
    const k=knee(h,ankle,unit(lerp([side*.06,0,-1],[0,-1,0],this.prone)),S.thigh,S.shin);
    mats[t]=span(h,k,rest[t],rest[t+1]);mats[t+1]=span(k,ankle,rest[t+1],rest[fi]);mats[fi]=transform(ankle,-90*this.prone*rad);
    if(cycling){const q=Valley.cycleAnatomy.toCharacter(cycleArm.shoeMatrix).slice();q.set(ankle,12);mats[fi]=q;}
    mats[fi+2]=multiply(mats[fi],transform(minus(rest[fi+2],rest[fi])));
    mats[left?29:30]=span(k,plus(k,unit(plus(unit(minus(k,h)),unit(minus(ankle,k))))),rest[t+1],
     plus(rest[t+1],unit(plus(unit(minus(rest[t+1],rest[t])),unit(minus(rest[fi],rest[t+1]))))));
    mats[left?25:26]=span(lerp(k,ankle,.5),ankle,rest[left?25:26],rest[fi]);
    const shoulder=point(torso,minus(rest[u],rest[0])),rw=minus(times(rest[left?23:24],2),rest[u+1]);
    let wrist=plus(point(torso,minus(rw,rest[0])),[0,.007*Math.sin(this.age*1.7),step*stride*.34]);
    wrist=lerp(wrist,[side*.13,seatY+.05,-.23],this.seat);
    wrist=lerp(wrist,[side*.16,.065,-.72-Math.cos(a)*.025*travel],this.prone);
    const external=this.weaponWrists?.[side];
    const waving=!external&&side>0&&(this.reviewGesture??(this.actionUntil>this.age?this.actionGesture:"idle"))==="wave";
    if(waving)wrist=plus(shoulder,[.08,.28,-.12]);
    if(external){const d=minus(external,point(root,[0,0,0]));wrist=[0,4,8].map(i=>dot(d,[root[i],root[i+1],root[i+2]]));}
    if(cycling)wrist=Valley.cycleAnatomy.flipped(cycleArm.wrist);
    wrist=reach(shoulder,wrist,S.upperArm+S.forearm);
    const elbow=knee(shoulder,wrist,[side*.7,-.30,.45],S.upperArm,S.forearm);
    mats[u]=span(shoulder,elbow,rest[u],rest[u+1]);mats[u+1]=span(elbow,wrist,rest[u+1],rw);
    mats[left?27:28]=span(elbow,plus(elbow,unit(plus(unit(minus(elbow,shoulder)),unit(minus(wrist,elbow))))),rest[u+1],
     plus(rest[u+1],unit(plus(unit(minus(rest[u+1],rest[u])),unit(minus(rw,rest[u+1]))))));
    mats[left?23:24]=span(lerp(elbow,wrist,.5),wrist,rest[left?23:24],rw);
    if(!external&&!cycling){
     const matrix=Valley.weaponHands.pose(root,{canonical:true,anchors:{palm:[0,0,0]}},side,wrist,unit(lerp(unit(minus(wrist,elbow)),[0,0,-1],this.prone)),unit(lerp(waving?[0,0,-1]:[-side,.05,-.10],[0,-1,0],this.prone)));
     Valley.weaponHands.reach(out,this.hand,matrix,waving?0:.16,{side,acting:waving?{name:"wave",amount:1}:undefined});
    }
    const err=Math.max(Math.abs(Math.hypot(...minus(h,k))-S.thigh),Math.abs(Math.hypot(...minus(k,ankle))-S.shin),
     Math.abs(Math.hypot(...minus(shoulder,elbow))-S.upperArm),Math.abs(Math.hypot(...minus(elbow,wrist))-S.forearm));
    this.maxSegmentError=Math.max(this.maxSegmentError,err);
   }
   let tail=multiply(transform(head),transform([0,0,0],-((20*this.duck)*(1-this.prone)+90*this.prone)*rad));
   tail.set(point(mats[2],minus(rest[11],rest[2])),12);
   for(let i=11;i<15;i++){
    tail=multiply(tail,transform(i===11?[0,0,0]:minus(rest[i],rest[i-1]),Math.sin(this.age*2.8-(i-11)*.45)*speed*.8*rad,0,Math.sin(this.age*1.7)*speed*.25*rad));
    mats[i]=tail;
   }
   const skin=palette(mats);this.bodyPalette=skin;this.bodyMats=mats;
   for(const [name,meshes]of Object.entries(this.models)){
    if((name==="head"||name==="ponytail")&&!full)continue;
    const side=name.endsWith("left")?-1:name.endsWith("right")?1:0;
    if(!full&&!cycling&&side&&(name.startsWith("arm")||name.startsWith("sleeve"))&&this.weaponWrists?.[side])continue;
    for(const mesh of meshes)out.push({mesh,matrix:root,palette:skin});
   }
   return out;
  }
 }
 Valley.NajinMath={between,span,knee,reach,palette};
 Valley.Najin=Najin;Valley.Yunmi=Najin;
})();
