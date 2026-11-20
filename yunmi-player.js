"use strict";
(()=>{
 const {transform,multiply,point,direction,plus,minus,times,unit,cross,dot,clamp,smooth}=Valley;
 const expressions=["neutral","focused","tired","hurt","surprised","smile","angry","blink","smirk","laugh","worried"];
 const names=["shirt","shorts","legs","arms","neck","shoe","head","hair","ponytail",...expressions.map(s=>"face_"+s)];
 const segment=(a,b,rest)=>{
  const up=unit(minus(a,b)),right=unit(cross(up,[0,0,1])),back=cross(right,up);
  return new Float32Array([...right,0,...times(up,rest?Math.hypot(...minus(a,b))/rest:1),0,...back,0,...a,1]);
 };
 class Yunmi {
  constructor(renderer){
   this.models=Object.fromEntries(names.map(n=>[n,Valley.blenderAssets.meshes(renderer,"yunmi_"+n,{toon:52,face:54})]));
   this.rig=Valley.blenderAssets.get("yunmi_shirt").anchors.rig;
   this.inverseBinds=this.rig.map(j=>transform(j.at.map(n=>-n)));
   this.hand=Valley.weaponHands.make(renderer);this.thirdPerson=false;this.phase=0;this.fatigue=0;this.hair=0;this.hairVelocity=0;this.blink=0;this.hurt=0;this.relief=0;this.annoyed=0;this.health=100;this.voiceCooldown=0;this.age=0;
   this.voices=typeof Audio==="undefined"?{}:Object.fromEntries(["exert","jump","hurt","fall","recover"].map(n=>[n,new Audio("assets/audio/yunmi/"+n+".wav")]));
   this.expression="neutral";this.lastGround=true;this.lastFall=false;
  }
  say(name){
   if(this.voiceCooldown>0)return;
   const a=this.voices[name];if(!a)return;this.voiceCooldown=name==="exert"?8:1.1;a.volume=.65;a.currentTime=0;a.play().catch(()=>{});
  }
  update(dt,p,bike,fall){
   dt=clamp(dt,0,.1);this.age+=dt;this.voiceCooldown=Math.max(0,this.voiceCooldown-dt);this.hurt=Math.max(0,this.hurt-dt);this.relief=Math.max(0,this.relief-dt);this.annoyed=Math.max(0,this.annoyed-dt);
   const speed=Math.hypot(p.vx,p.vz),riding=bike?.riding,effort=riding?bike.sim.motion.effort:smooth(2.8,5.1,speed);
   this.fatigue+=(effort-this.fatigue)*(1-Math.exp(-dt*(effort>this.fatigue?.45:.20)));
   this.phase+=speed*dt*3.7;
   const target=clamp((p.vy??0)*-.055+Math.sin(this.phase)*Math.min(.20,speed*.038)+(riding?Math.sin(bike.sim.crank)*.13:0),-.45,.5);
   this.hairVelocity+=(target-this.hair)*34*dt;this.hairVelocity*=Math.exp(-dt*5.7);this.hair+=this.hairVelocity*dt;
   if(p.health<this.health){this.hurt=1.2;this.annoyed=2.5;this.say("hurt");}
   if(fall&&!this.lastFall)this.say("fall");
   if(!fall&&this.lastFall){this.relief=2;this.say("recover");}
   if(this.lastGround&&!p.grounded&&!p.swim.active&&!riding&&p.vy>1)this.say("jump");
   if(this.fatigue>.75&&this.voiceCooldown<=0)this.say("exert");
   this.expression=this.hurt>0?"hurt":fall?"surprised":this.relief>0?"smile":this.annoyed>0?"angry":p.swim.diving?"focused":this.fatigue>.62?"tired":effort>.35?"focused":"neutral";
   this.blink=this.age%4.9>4.76?1:0;this.health=p.health;this.lastGround=p.grounded;this.lastFall=!!fall;
  }
  root(p,bike){if(bike?.riding)return multiply(bike.matrix(),transform([0,0,0],0,Math.PI));const m=transform([p.x,p.feet,p.z],0,-p.yaw);return this.thirdPerson?m:multiply(m,transform([0,0,.14]));}
  camera(p,bike,aspect,map){
   const h=bike?.riding?bike.sim.riderPose()?.hip:null;
   const focus=h?point(this.root(p,bike),[-h[0],h[1]+.20,-h[2]-.04]):[p.x,p.feet+1.02,p.z];
   const pitch=clamp(p.pitch,-.62,.35),f=[Math.sin(p.yaw)*Math.cos(pitch),Math.sin(pitch),-Math.cos(p.yaw)*Math.cos(pitch)];
   let eye=minus(focus,times(f,2.75));eye[1]+=.28;
   const hit=Valley.world.traceShot(map,focus,eye,false);if(hit)eye=plus(focus,times(minus(eye,focus),Math.max(.12,hit.fraction-.08)));
   const aim=unit(minus(focus,eye));return Valley.camera(eye,Math.atan2(aim[0],-aim[2]),Math.asin(aim[1]),57,aspect);
  }
  tail(mats,head){
   let tail=multiply(head,transform([0,-.105,.163],this.hair,Math.sin(this.phase*.53)*Math.min(.15,this.speed*.025),Math.sin(this.age*2.1)*.025));
   for(let i=0;i<4;i++){
    mats[11+i]=tail;
    if(i<3)tail=multiply(tail,transform([0,i===2?-.11:-.14,0],this.hair*.20,0,0));
   }
  }
  palette(mats){
   const out=new Float32Array(this.rig.length*16);
   for(let i=0;i<this.rig.length;i++)multiply(mats[i],this.inverseBinds[i],out.subarray(i*16,(i+1)*16));
   this.jointMatrices=mats;this.skinPalette=out;return out;
  }
  surfaces(out,root,mats,full){
   const palette=this.palette(mats);
   for(const name of ["shirt","shorts","legs",...(full?["arms","neck","ponytail"]:[])])
    for(const mesh of this.models[name])out.push({mesh,matrix:root,palette});
   if(full)for(const name of ["head","hair","face_"+(this.reviewExpression??(this.blink?"blink":this.expression))])
    for(const mesh of this.models[name])out.push({mesh,matrix:multiply(root,mats[2])});
  }
  ragdoll(r){
   const out=[],p=r.p,up=unit(minus(p[1],p[2])),right=unit(minus(p[6],p[3])),back=unit(cross(right,up));
   const frame=at=>new Float32Array([...right,0,...up,0,...back,0,...at,1]),mats=new Array(this.rig.length),root=transform([0,0,0]);
   mats[0]=frame(p[2]);mats[1]=frame(p[2]);mats[2]=frame(p[0]);this.speed=0;
   for(const [side,shoulder,elbow,wrist,hip,knee,ankle,u,l,t,s]of [[-1,3,4,5,9,10,11,3,4,7,8],[1,6,7,8,12,13,14,5,6,9,10]]){
    mats[u]=segment(p[shoulder],p[elbow],.285);mats[l]=segment(p[elbow],p[wrist],.27);
    mats[t]=segment(p[hip],p[knee],.39);mats[s]=segment(p[knee],p[ankle],.34);
    for(const mesh of this.models.shoe)out.push({mesh,matrix:frame(minus(p[ankle],times(up,.104)))});
    if(this.thirdPerson){const m=Valley.weaponHands.pose(root,this.hand,side,p[wrist],times(up,-1),times(right,-side));Valley.weaponHands.reach(out,this.hand,m,.35,{side});}
   }
   this.tail(mats,mats[2]);this.surfaces(out,root,mats,this.thirdPerson);return out;
  }
  render(p,bike,fall){
   if(bike?.ragdoll&&!bike.ragdoll.recovered)return this.ragdoll(bike.ragdoll);
   const out=[],root=this.root(p,bike),riding=bike?.riding,full=this.thirdPerson,cycle=riding?bike.sim.riderPose():null,mats=new Array(this.rig.length);
   const speed=Math.hypot(p.vx,p.vz),run=smooth(2.8,5,speed),stride=Math.min(.58,speed*.12),wave=Math.sin(this.phase);this.speed=speed;
   const posture=p.prone?1:p.eyeHeight<1?.5:0,duck=posture*.47;
   const idle=!riding&&!fall?1-smooth(.1,1.1,speed):0;
   let hip=[-.009*idle,.84-duck+Math.abs(wave)*stride*.028+Math.sin(this.age*1.9)*.0015,.004*idle],feet=[];
   if(riding){const h=cycle?.hip??[bike.sim.motion.hip[0],.88+bike.sim.motion.hip[1],-.255+bike.sim.motion.hip[2]];hip=[-h[0],h[1],-h[2]];const f=bike.sim.feet();feet=[[-f.left[0],f.left[1],-f.left[2]],[-f.right[0],f.right[1],-f.right[2]]];}
   mats[0]=transform(hip);
   const turn=transform([0,0,0],riding?-(cycle?.lean??0):-.07*run,0,fall?.30:wave*stride*.025+.012*idle);
   const upperAt=at=>plus(hip,direction(turn,at));mats[1]=multiply(transform(hip),turn);
   mats[2]=multiply(mats[1],transform([0,.58,-.008],-.035*run+clamp(p.pitch,-.5,.5)*.08,0,this.hurt>.2?-.04:Math.sin(this.age*.73)*.008));
   for(const [side,u,l,t,s]of [[-1,3,4,7,8],[1,5,6,9,10]]){
    const phase=this.phase+(side>0?Math.PI:0),step=Math.sin(phase);
    const foot=riding?feet[side<0?0:1]:[side*.09,.012+(p.grounded?Math.max(0,step)*stride*.24:.09),-Math.cos(phase)*stride*.5-.035+side*.016*idle];
    if(fall){foot[1]+=.12;foot[2]-=.13;}
    const h=plus(hip,[side*.09,0,0]),ankle=plus(foot,[0,.104,0]);
    const knee=Valley.animation.twoBone(h,ankle,.39,.34,[side*.12,0,-1],{min:.03,max:3.06}).middle;
    mats[t]=segment(h,knee,.39);mats[s]=segment(knee,ankle,.34);
    for(const mesh of this.models.shoe)out.push({mesh,matrix:multiply(root,transform(foot,riding?0:Math.max(0,-step)*stride*.12,-side*.065*idle))});
    const shoulder=upperAt([side*.16,.325,0]),swing=Math.sin(phase)*stride;
    let wrist=plus(hip,[side*(.195+Math.sin(this.age*.9)*.0015),-.205+side*.008*idle,-.019+swing*.53+side*.005*idle]);
    if(this.weaponWrists?.[side]){
     const delta=minus(this.weaponWrists[side],[root[12],root[13],root[14]]);
     wrist=[0,4,8].map(i=>dot(delta,[root[i],root[i+1],root[i+2]]));
    }else if(riding){
     const at=bike.steered([-side*.239,1.015,.278]),grip=cycle?.grip??1;wrist=wrist.map((v,i)=>v+([-at[0],at[1],-at[2]][i]-v)*grip);
    }
    const elbow=Valley.animation.twoBone(shoulder,wrist,.285,.27,[side*.10,-.08,.90],{min:.02,max:3.0}).middle;
    mats[u]=segment(shoulder,elbow,.285);mats[l]=segment(elbow,wrist,.27);
    if(full&&!(this.weaponArms&&this.weaponWrists?.[side])){
     const m=Valley.weaponHands.pose(root,this.hand,side,wrist,riding?[0,-.35,-1]:[0,-1,-.06],[-side,0,-.25]);
     Valley.weaponHands.reach(out,this.hand,m,riding?.90:.34,{side});
    }
   }
   this.tail(mats,mats[2]);this.surfaces(out,root,mats,full);return out;
  }
 }
 Valley.Yunmi=Yunmi;
})();
