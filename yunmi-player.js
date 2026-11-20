"use strict";
(()=>{
 const {transform,multiply,point,direction,plus,minus,times,unit,cross,dot,clamp,smooth}=Valley;
 const names=["pelvis","torso","thigh","shin","shoe","upper_arm","forearm","neck","head","hair","ponytail_0","ponytail_1","ponytail_2","bag",...["neutral","focused","tired","hurt","surprised","smile","angry","blink"].map(s=>"face_"+s)];
 class Yunmi {
  constructor(renderer){
   this.models=Object.fromEntries(names.map(n=>[n,Valley.blenderAssets.meshes(renderer,"yunmi_"+n,{toon:52})]));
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
   this.blink=this.age%4.9>4.76?1:0;
   this.health=p.health;this.lastGround=p.grounded;this.lastFall=!!fall;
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
  ragdoll(r){
   const out=[],p=r.p,up=unit(minus(p[1],p[2])),right=unit(minus(p[6],p[3])),back=unit(cross(right,up));
   const frame=(at,yScale=1)=>new Float32Array([...right,0,...times(up,yScale),0,...back,0,...at,1]);
   const add=(name,m)=>{for(const mesh of this.models[name])out.push({mesh,matrix:m});};
   const limb=(name,a,b,length)=>{
    const y=unit(minus(a,b)),x=unit(cross(y,back)),z=unit(cross(x,y));
    add(name,new Float32Array([...x,0,...times(y,Math.hypot(...minus(a,b))/length),0,...z,0,...a,1]));
   };
   add("pelvis",frame(p[2]));add("torso",frame(p[2],Math.hypot(...minus(p[0],p[2]))/.58));
   for(const [shoulder,elbow,wrist,hip,knee,ankle]of [[3,4,5,9,10,11],[6,7,8,12,13,14]]){
    limb("upper_arm",p[shoulder],p[elbow],.285);limb("forearm",p[elbow],p[wrist],.27);
    limb("thigh",p[hip],p[knee],.39);limb("shin",p[knee],p[ankle],.38);
    add("shoe",frame(minus(p[ankle],times(up,.10))));
    const side=shoulder===3?-1:1,m=Valley.weaponHands.pose(transform([0,0,0]),this.hand,side,p[wrist],times(up,-1),times(right,-side));
    Valley.weaponHands.reach(out,this.hand,m,.35,{side});
   }
   if(this.thirdPerson){
    for(const name of ["head","hair","face_"+this.expression])add(name,frame(p[0]));
    for(let i=0;i<3;i++)add("ponytail_"+i,frame(plus(p[0],plus(times(up,-.10-i*.128),times(back,.145+i*.02)))));
   }
   return out;
  }


  render(p,bike,fall){
   if(bike?.ragdoll&&!bike.ragdoll.recovered)return this.ragdoll(bike.ragdoll);
   const out=[],root=this.root(p,bike),riding=bike?.riding,full=this.thirdPerson,cycle=riding?bike.sim.riderPose():null;
   const add=(name,m)=>{for(const mesh of this.models[name])out.push({mesh,matrix:multiply(root,m)});};
   const local=(at,pitch=0,yaw=0,roll=0)=>transform(at,pitch,yaw,roll);
   const segment=(name,a,b,rest)=>{
    const up=unit(minus(a,b)),right=unit(cross(up,[0,0,1])),forward=cross(right,up),m=transform(a);
    m.set([...right,0],0);m.set([...times(up,Math.hypot(...minus(a,b))/rest),0],4);m.set([...forward,0],8);add(name,m);
   };
   const speed=Math.hypot(p.vx,p.vz),run=smooth(2.8,5,speed),stride=Math.min(.58,speed*.12),wave=Math.sin(this.phase);
   const posture=p.prone?1:p.eyeHeight<1?0.5:0,duck=posture*.47;
   let hip=[0,.84-duck+Math.abs(wave)*stride*.028,0],feet=[];
   if(riding){const h=cycle?.hip??[bike.sim.motion.hip[0],.88+bike.sim.motion.hip[1],-.255+bike.sim.motion.hip[2]];hip=[-h[0],h[1],-h[2]];const f=bike.sim.feet();feet=[[-f.left[0],f.left[1],-f.left[2]],[-f.right[0],f.right[1],-f.right[2]]];}
   for(const side of [-1,1]){
    const phase=this.phase+(side>0?Math.PI:0),s=Math.sin(phase);
    const foot=riding?feet[side<0?0:1]:[side*.09,.012+(p.grounded?Math.max(0,s)*stride*.24:.09),-Math.cos(phase)*stride*.5-.035];
    if(fall){foot[1]+=.12;foot[2]-=.13;}
    const h=plus(hip,[side*.09,0,0]),ankle=plus(foot,[0,.104,0]);
    const knee=Valley.animation.twoBone(h,ankle,.39,.38,[side*.12,0,-1],{min:.03,max:3.06}).middle;
    segment("thigh",h,knee,.39);segment("shin",knee,ankle,.38);add("shoe",local(foot,riding?0:Math.max(0,-s)*stride*.12));
   }
   const upperTurn=local([0,0,0],riding?-(cycle?.lean??0):0);
   const upperAt=at=>plus(hip,direction(upperTurn,at));
   const torso=local(plus(hip,[0,.018,0]),riding?-(cycle?.lean??0):-.07*run,0,fall?.30:wave*stride*.025);
   add("pelvis",local(hip));add("torso",torso);
   if(full){
    add("neck",multiply(local(upperAt([0,.42,0])),upperTurn));
    const head=multiply(local(upperAt([0,.58,-.008]),-.05*run,0,this.hurt>.2?-.06:0),upperTurn);
    for(const n of ["head","hair",this.blink?"face_blink":"face_"+this.expression])for(const mesh of this.models[n])out.push({mesh,matrix:multiply(root,head)});
    let tail=multiply(local(upperAt([0,.48,.145])),multiply(upperTurn,local([0,0,0],this.hair,Math.sin(this.phase*.53)*Math.min(.15,speed*.025),Math.sin(this.age*2.1)*.025)));
    for(let i=0;i<3;i++){add("ponytail_"+i,tail);tail=multiply(tail,local([.043,-.14,.007],this.hair*.20,0,0));}
    for(const side of [-1,1]){
     const shoulder=upperAt([side*.16,.368,0]),swing=Math.sin(this.phase+(side>0?Math.PI:0))*stride;
     let wrist=plus(hip,[side*.205,.0,-.05+swing*.63]);
     if(this.weaponWrists?.[side]){const delta=minus(this.weaponWrists[side],[root[12],root[13],root[14]]);wrist=[0,4,8].map(i=>dot(delta,[root[i],root[i+1],root[i+2]]));}
     else if(riding){const at=bike.steered([-side*.239,1.015,.278]),grip=cycle?.grip??1;wrist=wrist.map((v,i)=>v+([-at[0],at[1],-at[2]][i]-v)*grip);}
     const elbow=Valley.animation.twoBone(shoulder,wrist,.285,.27,[side*.4,-.4,.2],{min:.02,max:3.0}).middle;
     segment("upper_arm",shoulder,elbow,.285);segment("forearm",elbow,wrist,.27);
     if(this.weaponArms&&this.weaponWrists?.[side])continue;
     const palm=multiply(root,local(plus(wrist,[0,-.05,-.01])));
     const m=Valley.weaponHands.pose(palm,this.hand,side,[0,0,0],riding?[0,-.35,-1]:[0,-1,-.06],[-side,0,0]);
     Valley.weaponHands.reach(out,this.hand,m,riding?.90:.12,{side});
    }

   }
   return out;
  }
 }
 Valley.Yunmi=Yunmi;
})();
