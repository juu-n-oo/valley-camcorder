"use strict";
(()=>{
 const {transform,multiply,point,direction,plus,minus,times,unit,cross,dot,clamp,smooth}=Valley;
 const anchors=Valley.blenderAssets.get("yunmi_shirt").anchors,expressions=anchors.expressions,skeleton=anchors.skeleton,acting=anchors.acting;
 const names=["shirt","shorts","body","legs","shoe","hair","ponytail"];
 const local=(matrix,p)=>{const d=minus(p,[matrix[12],matrix[13],matrix[14]]);return [0,4,8].map(i=>dot(d,[matrix[i],matrix[i+1],matrix[i+2]]));};
 const segment=(a,b,rest,sharedX)=>{
  const up=unit(minus(a,b));
  let right=sharedX?minus(sharedX,times(up,dot(sharedX,up))):cross(up,[0,0,1]);
  if(Math.hypot(...right)<1e-7)right=cross(up,[1,0,0]);
  right=unit(right);const back=cross(right,up);
  return new Float32Array([...right,0,...times(up,rest?Math.hypot(...minus(a,b))/rest:1),0,...back,0,...a,1]);
 };
 const bendAxis=(a,b,c)=>{
  const up=unit(minus(a,b));let fallback=cross(up,[0,0,1]);
  if(Math.hypot(...fallback)<1e-7)fallback=cross(up,[1,0,0]);
  let axis=cross(minus(b,a),minus(c,b));
  if(Math.hypot(...axis)<1e-7)axis=fallback;
  return unit(times(axis,dot(axis,fallback)<0?-1:1));
 };
 class FacialRig {
  constructor(renderer){
   const source=Valley.blenderAssets.get("yunmi_face_neutral").parts[0];
   this.mesh=Valley.blenderAssets.meshes(renderer,"yunmi_face_neutral",{face:54})[0];
   this.base=Float32Array.from({length:source.shape.vertices.length/11*3},(_,i)=>source.shape.vertices[Math.floor(i/3)*11+i%3]);
   this.poses=expressions.map(e=>[0,3].map(i=>{
    const a=Valley.blenderAssets.get("yunmi_face_"+e+(i?"_blink3":"")).parts[0].shape.vertices;
    if(a.length!==source.shape.vertices.length)throw new Error("Incompatible Yunmi facial topology");
    return Float32Array.from({length:this.base.length},(_,j)=>a[Math.floor(j/3)*11+j%3]);
   }));
   this.weights=new Float32Array(expressions.length);this.weights[0]=1;
   this.deformation={offsets:new Float32Array(this.base.length),dirty:true};
   this.ranges=anchors.face.ranges;this.mesh.bounds={min:[-.17,-.16,-.16],max:[.17,.18,.08]};this.mesh.sphere={center:[0,0,0],radius:.29};
  }
  update(dt,expression,blink,gaze=[0,0],immediate=false){
   const target=Math.max(0,expressions.indexOf(expression)),alpha=immediate?1:1-Math.exp(-dt*16);
   for(let i=0;i<this.weights.length;i++)this.weights[i]+=(Number(i===target)-this.weights[i])*alpha;
   const out=this.deformation.offsets;out.fill(0);
   for(let e=0;e<this.weights.length;e++){
    const weight=this.weights[e];if(weight<.00001)continue;
    const [open,closed]=this.poses[e];
    for(let i=0;i<out.length;i++)out[i]+=(open[i]+(closed[i]-open[i])*blink-this.base[i])*weight;
   }
   // Gaze follows the final expressive lids, including during a blink blend.
   const position=(i,k)=>this.base[i*3+k]+out[i*3+k];
   if(blink<.99999)for(const tag of ["left","right"]){
    const line=label=>{const [a,b]=this.ranges[label],points=[];
     for(let i=a;i<b;i+=2)points.push([0,1].map(k=>(position(i,k)+position(i+1,k))*.5));return points;};
    const upper=line("eye_"+tag+"_upper"),lower=line("eye_"+tag+"_lower");
    const at=(points,x)=>{
     if(x<=points[0][0])return points[0][1];
     for(let i=1;i<points.length;i++)if(x<=points[i][0]){
      const a=points[i-1],b=points[i],t=clamp((x-a[0])/Math.max(1e-9,b[0]-a[0]),0,1);return a[1]+(b[1]-a[1])*t;
     }return points.at(-1)[1];
    };
    const [a,b]=this.ranges["pupil_"+tag],margin=.0007;
    for(let i=a;i<b;i++){
     const x=clamp(position(i,0)+clamp(gaze[0],-1,1)*anchors.face.landmarks.gazeMaxX*(1-blink),upper[0][0]+margin,upper.at(-1)[0]-margin);
     const bottom=at(lower,x),top=at(upper,x),inset=Math.min(margin,Math.max(0,(top-bottom)*.25));
     const y=position(i,1)+clamp(gaze[1],-1,1)*anchors.face.landmarks.gazeMaxY*(1-blink);
     out[i*3]=x-this.base[i*3];out[i*3+1]=clamp(y,bottom+inset,Math.max(bottom+inset,top-inset))-this.base[i*3+1];
    }
   }
   this.deformation.dirty=true;this.expression=expression;this.blink=blink;
  }
  draw(out,matrix){out.push({mesh:this.mesh,matrix,effect:{deformation:this.deformation}});}
 }
 class Yunmi {
  constructor(renderer){
   this.models=Object.fromEntries(names.map(n=>[n,Valley.blenderAssets.meshes(renderer,"yunmi_"+n,{toon:52,face:54})]));
   this.cycleMeshes(renderer);this.rig=anchors.rig;this.inverseBinds=this.rig.map(j=>transform(j.at.map(n=>-n)));this.face=new FacialRig(renderer);
   this.hand=Valley.weaponHands.make(renderer);this.thirdPerson=false;this.phase=0;this.fatigue=0;this.hair=0;this.hairVelocity=0;this.blink=0;this.hurt=0;this.relief=0;this.annoyed=0;this.health=100;this.voiceCooldown=0;this.age=0;
   this.voiceBanks=Object.fromEntries(anchors.voice.banks.map(b=>[b.key,{...b,index:0,last:-Infinity}]));
   this.voices=Object.fromEntries(anchors.voice.banks.map(b=>[b.key,typeof Audio==="undefined"?[]:b.clips.map(n=>new Audio("assets/audio/yunmi/"+n+".wav"))]));
   this.blinkAt=3.1;this.blinkSeed=731;this.blinkStart=-Infinity;
   this.expression="neutral";this.lastGround=true;this.lastFall=false;this.footLocks={};this.gestureAmount=0;this.gestureSpeed=0;this.gesture="idle";this.motionHip=[0,0,0];this.motionTorso=[0,0,0];this.motionHead=[0,0,0];
  }
  say(name){
   const bank=this.voiceBanks[name];if(!bank||this.age-bank.last<bank.cooldown)return;
   if(this.voiceCooldown>0&&bank.priority<3)return;
   const a=this.voices[name]?.[bank.index%bank.clips.length];if(!a)return;
   if(this.activeVoice&&!this.activeVoice.paused&&!this.activeVoice.ended){
    if(bank.priority<=this.activePriority)return;
    this.activeVoice.pause();
   }
   bank.last=this.age;this.lastVoiceTake=bank.clips[bank.index++%bank.clips.length];
   this.voiceCooldown=.20;this.activeVoice=a;this.activePriority=bank.priority;
   a.volume=bank.volume;a.currentTime=0;a.play().catch(()=>{});
  }
  blinkStep(){
   if(this.age>=this.blinkAt){
    this.blinkStart=this.age;this.blinkSeed=(Math.imul(this.blinkSeed,1664525)+1013904223)>>>0;
    const range=anchors.blink.interval;
    this.blinkAt=this.age+(range[0]+(range[1]-range[0])*this.blinkSeed/4294967296)*(this.fatigue>.65?.85:1);
   }
   const t=this.age-this.blinkStart,{close,hold,open}=anchors.blink;
   this.blink=t<close?smooth(0,close,t):t<close+hold?1:t<close+hold+open?1-smooth(0,open,t-close-hold):0;
  }
  faceName(){
   const e=this.reviewExpression??this.expression,amount=this.reviewBlink??this.blink;
   const frame=Math.min(3,Math.floor(clamp(amount,0,1)*3+.5));return "face_"+e+(frame?"_blink"+frame:"");
  }
  perform(gesture,duration=1.8){this.actionGesture=gesture;this.actionUntil=this.age+duration;}
   actingArm(side){return this.activeActing?.[side<0?"left":"right"];}
   restingHand(out,root,side,wrist,forward,open=0){
    const arm=this.actingArm(side),amount=this.actingWeight??0,restUp=[-side,.08,-.18];
    const blend=(a,b)=>a.map((v,i)=>v+((b??a)[i]-v)*amount);
    forward=unit(blend(forward,arm?.forward));const up=unit(blend(restUp,arm?.up));
    const m=Valley.weaponHands.pose(root,{anchors:{palm:this.hand.anchors.wrist}},side,wrist,forward,up);
    const thinking=this.gesture==="think"&&side<0,base=(.27+.017*Math.sin(this.age*1.7+side))*(1-open);
    const curl=arm?base+(arm.curl-base)*amount:thinking?.72:base;
    Valley.weaponHands.reach(out,this.hand,m,curl,{side,extension:arm?arm.extension*amount:thinking?1:open*.65,
     acting:arm?{name:arm.hand,amount}:undefined});
   }
  update(dt,p,bike,fall){
   dt=clamp(dt,0,.1);this.dt=dt;this.age+=dt;this.voiceCooldown=Math.max(0,this.voiceCooldown-dt);this.hurt=Math.max(0,this.hurt-dt);this.relief=Math.max(0,this.relief-dt);this.annoyed=Math.max(0,this.annoyed-dt);
   const speed=Math.hypot(p.vx,p.vz),riding=bike?.riding,effort=riding?bike.sim.motion.effort:smooth(2.8,5.1,speed);
   this.fatigue+=(effort-this.fatigue)*(1-Math.exp(-dt*(effort>this.fatigue?.45:.20)));this.phase+=speed*dt*3.7;
   const target=clamp((p.vy??0)*-.055+Math.sin(this.phase)*Math.min(.18,speed*.032)+(riding?Math.sin(bike.sim.crank)*.13:0),-.40,.45);
   this.hairVelocity+=(target-this.hair)*29*dt;this.hairVelocity*=Math.exp(-dt*5.8);this.hair+=this.hairVelocity*dt;
   if(p.health<this.health){this.hurt=1.2;this.annoyed=2.5;this.say("hurt");}
   if(fall&&!this.lastFall)this.say("fall");if(!fall&&this.lastFall){this.relief=2;this.say("recover");}
   if(this.lastGround&&!p.grounded&&!p.swim.active&&!riding&&p.vy>1)this.say("jump");
   if(this.fatigue>.75&&this.voiceCooldown<=0)this.say("exert");
   const idle=!riding&&!fall&&speed<.18;
   const automatic=idle&&this.age%19>11&&this.age%19<13?"think":"idle";
   const wanted=this.reviewGesture??(this.actionUntil>this.age?this.actionGesture:automatic);
   if(wanted!=="idle"||this.gestureAmount<.001)this.gesture=wanted;
    // On release retain the acting definition while its body and fingers settle back.
    const frequency=acting?.transition?.frequency??12,blendTarget=wanted==="idle"?0:1;
    const change=this.gestureAmount-blendTarget,decay=Math.exp(-frequency*dt),step=(this.gestureSpeed+frequency*change)*dt;
    this.gestureAmount=clamp(blendTarget+(change+step)*decay,0,1);this.gestureSpeed=(this.gestureSpeed-frequency*step)*decay;
    this.activeActing=acting?.poses.find(pose=>pose.name===this.gesture);
    const actingAmount=this.reviewGesture?1:this.gestureAmount,alpha=this.reviewGesture?1:1-Math.exp(-dt*11);
    const baseActing=acting?.poses.find(pose=>pose.name==="idle");
    for(const [key,field]of [["hip","motionHip"],["torso","motionTorso"],["head","motionHead"]])
     this[field]=this[field].map((v,i)=>{
      const rest=baseActing?.[key]?.[i]??0,target=rest+((this.activeActing?.[key]?.[i]??rest)-rest)*actingAmount;
      return v+(target-v)*alpha;
     });
   this.expression=this.hurt>0?"hurt":fall?"surprised":this.relief>0?"smile":this.annoyed>0?"angry":p.swim.diving?"focused":this.fatigue>.62?"tired":effort>.35?"focused":"neutral";
   if(idle&&this.gestureAmount>.35&&this.hurt<=0&&this.annoyed<=0)this.expression=this.activeActing?.expression??(wanted==="wave"?"smile":wanted==="think"?"side_eye":wanted==="surprise"?"surprised":wanted==="laugh"?"laugh":this.expression);
   this.blinkStep();this.health=p.health;this.lastGround=p.grounded;this.lastFall=!!fall;
   const dyaw=this.previousYaw===undefined?0:Math.atan2(Math.sin(p.yaw-this.previousYaw),Math.cos(p.yaw-this.previousYaw))/Math.max(.001,dt);this.previousYaw=p.yaw;
   const gx=clamp(-dyaw*.055,-.7,.7),gy=clamp((p.pitch??0)*.45,-.65,.65);
   this.face.update(dt,this.reviewExpression??this.expression,this.reviewBlink??this.blink,[gx,gy],this.reviewExpression!==undefined&&this.reviewExpression!==null);
  }
  root(p,bike){if(bike?.riding)return multiply(bike.matrix(),transform([0,0,0],0,Math.PI));const m=transform([p.x,p.feet,p.z],0,-p.yaw);return this.thirdPerson?m:multiply(m,transform([0,0,.14]));}
  camera(p,bike,aspect,map){
   const h=bike?.riding?bike.sim.riderPose()?.hip:null;
   const focus=h?point(this.root(p,bike),[-h[0],h[1]+.24,-h[2]-.04]):[p.x,p.feet+1.06,p.z];
   const pitch=clamp(p.pitch,-.62,.35),f=[Math.sin(p.yaw)*Math.cos(pitch),Math.sin(pitch),-Math.cos(p.yaw)*Math.cos(pitch)];
   let eye=minus(focus,times(f,2.75));eye[1]+=.28;
   const hit=Valley.world.traceShot(map,focus,eye,false);if(hit)eye=plus(focus,times(minus(eye,focus),Math.max(.12,hit.fraction-.08)));
   const aim=unit(minus(focus,eye));return Valley.camera(eye,Math.atan2(aim[0],-aim[2]),Math.asin(aim[1]),57,aspect);
  }
  tail(mats,head){
   let current=head;
   for(let i=0;i<4;i++){
    const delta=minus(this.rig[11+i].at,this.rig[i?10+i:2].at);
    current=multiply(current,transform(delta,this.hair*(i?.22:1),i?0:Math.sin(this.phase*.43)*Math.min(.10,this.speed*.020),Math.sin(this.age*1.5-i*.3)*.012));
    mats[11+i]=current;
   }
  }
  palette(mats){
   const out=new Float32Array(this.rig.length*16);
   for(let i=0;i<this.rig.length;i++)multiply(mats[i],this.inverseBinds[i],out.subarray(i*16,(i+1)*16));
   this.jointMatrices=mats;this.skinPalette=out;return out;
  }
  surfaces(out,root,mats,full){
   const palette=this.palette(mats);
   for(const name of full?["shirt","shorts","body","ponytail"]:["shirt","shorts","legs"])
    for(const mesh of this.models[name])out.push({mesh,matrix:root,palette});
   if(full){for(const mesh of this.models.hair)out.push({mesh,matrix:multiply(root,mats[2])});this.face.draw(out,multiply(root,mats[2]));}
  }
  extras(mats,torso){
   const base=this.rig[0].at;
   for(const i of [15,16,17,18])mats[i]=multiply(torso,transform(minus(this.rig[i].at,base)));
   for(const [fore,twist,len]of [[4,23,skeleton.forearm],[6,24,skeleton.forearm],[8,25,skeleton.shin],[10,26,skeleton.shin]])
    mats[twist]=multiply(mats[fore],transform([0,-len*.5,0]));
  }
  ragdoll(r){
   this.actingWeight=0;const out=[],p=r.p,up=unit(minus(p[1],p[2])),right=unit(minus(p[6],p[3])),back=unit(cross(right,up));
   const frame=at=>new Float32Array([...right,0,...up,0,...back,0,...at,1]),mats=new Array(this.rig.length),root=transform([0,0,0]);
   const torso=frame(p[2]);mats[0]=torso;mats[1]=frame(plus(p[2],times(up,.279)));mats[2]=frame(p[0]);this.speed=0;
   for(const [side,shoulder,elbow,wrist,hip,knee,ankle,u,l,t,s,foot]of [[-1,3,4,5,9,10,11,3,4,7,8,19],[1,6,7,8,12,13,14,5,6,9,10,20]]){
    mats[u]=segment(p[shoulder],p[elbow],skeleton.upperArm);mats[l]=segment(p[elbow],p[wrist],skeleton.forearm);
    mats[t]=segment(p[hip],p[knee],skeleton.thigh);mats[s]=segment(p[knee],p[ankle],skeleton.shin);
    mats[foot]=frame(p[ankle]);mats[foot+2]=frame(plus(p[ankle],[0,-.074,-.12]));
    for(const mesh of this.models.shoe)out.push({mesh,matrix:frame(minus(p[ankle],times(up,skeleton.ankleOffset)))});
    if(this.thirdPerson)this.restingHand(out,root,side,p[wrist],unit(minus(p[wrist],p[elbow])));
   }
   this.extras(mats,torso);this.tail(mats,mats[2]);this.surfaces(out,root,mats,this.thirdPerson);return out;
  }
  contactFoot(side,root,foot,stance,enabled){
   if(!enabled){delete this.footLocks[side];return foot;}
   let lock=this.footLocks[side];const world=point(root,foot);
   if(stance){
    if(!lock?.stance||Math.hypot(...minus(world,lock.at))>.68)lock={stance:true,at:world.slice()};
    lock.stance=true;this.footLocks[side]=lock;const held=local(root,lock.at);held[1]=foot[1];return held;
   }
   this.footLocks[side]={stance:false,at:world};return foot;
  }
  cycleMeshes(renderer){
   this.cycleModels={};
   for(const [name,cutoff]of [["body",1.29],["shirt",1.30]]){
    const asset=Valley.blenderAssets.get("yunmi_"+name);
    this.cycleModels[name]=asset.parts.map(p=>{
     const indices=[];
     for(let i=0;i<p.shape.indices.length;i+=3){
      const tri=Array.from(p.shape.indices.subarray(i,i+3));
      if(tri.every(v=>p.shape.vertices[v*11+1]<cutoff))indices.push(...tri);
     }
     const skin=p.weights?{count:asset.jointCount,joints:p.joints,weights:p.weights}:null;
     return renderer.mesh({vertices:p.shape.vertices,indices:new Uint32Array(indices)},52,undefined,null,skin);
    });
   }
  }
  cycling(p,bike){
   this.speed=Math.abs(bike.sim.speed);
   const f=this.cycleFrame=Valley.cycleAnatomy.frame(bike.sim.riderPose(),q=>bike.steered(q));
   const A=Valley.cycleAnatomy,C=A.flipped,cm=A.toCharacter;
   const root=this.root(p,bike),mats=new Array(this.rig.length),out=[],full=this.thirdPerson;
   const off=i=>C(minus(this.rig[i].at,this.rig[0].at));
   const thorax=f.torsoMatrix,pose=f.pose;
   mats[0]=transform(C(f.hip));
   const spine=transform(plus(f.hip,times(pose.chest??[0,0,0],.45)),pose.lean*.55,(pose.turn??0)*.45,(pose.roll??0)*.45);
   mats[15]=cm(multiply(spine,transform(off(15))));
   mats[1]=cm(multiply(thorax,transform(off(1))));
   mats[2]=cm(f.headMatrix);
   for(const i of [16,17,18])mats[i]=cm(multiply(thorax,transform(off(i))));
   for(const item of f.arms){
    const left=item.side>0,u=left?3:5,l=u+1,t=left?7:9,s=t+1,footidx=left?19:20;
    const h=C(item.hip),k=C(item.knee),ankle=C(item.ankle),shoulder=C(item.shoulder),elbow=C(item.elbow),wrist=C(item.wrist);
    const armAxis=bendAxis(shoulder,elbow,wrist),legAxis=bendAxis(h,k,ankle);
    mats[u]=segment(shoulder,elbow,skeleton.upperArm,armAxis);mats[l]=segment(elbow,wrist,skeleton.forearm,armAxis);
    mats[t]=segment(h,k,skeleton.thigh,legAxis);mats[s]=segment(k,ankle,skeleton.shin,legAxis);
    const shoe=cm(item.shoeMatrix),rot=shoe.slice();rot[12]=rot[13]=rot[14]=0;
    mats[footidx]=multiply(transform(ankle),rot);
    mats[footidx+2]=multiply(shoe,transform([0,.040,-.12]));
    mats[left?23:24]=multiply(mats[l],transform([0,-skeleton.forearm*.5,0]));
    mats[left?25:26]=multiply(mats[s],transform([0,-skeleton.shin*.5,0]));
    for(const mesh of this.models.shoe)out.push({mesh,matrix:multiply(root,shoe)});
    // The game supplies these same physical hands through bicycle.hands in both views.
    if(full&&!this.weaponArms){
     const hand=multiply(bike.matrix(),item.handMatrix);
     Valley.weaponHands.reach(out,this.hand,hand,.24+.71*item.grip,{side:-item.side});
    }
   }
   this.tail(mats,mats[2]);const palette=this.palette(mats);
   if(full)this.surfaces(out,root,mats,true);
   else{
    for(const mesh of this.cycleModels.shirt)out.push({mesh,matrix:root,palette});
    for(const mesh of this.models.shorts)out.push({mesh,matrix:root,palette});
    for(const mesh of this.cycleModels.body)out.push({mesh,matrix:root,palette});
   }
   return out;
  }


  render(p,bike,fall){
   if(bike?.riding&&Valley.cycleAnatomy)return this.cycling(p,bike);
   if(bike?.ragdoll&&!bike.ragdoll.recovered)return this.ragdoll(bike.ragdoll);
   const out=[],root=this.root(p,bike),riding=bike?.riding,full=this.thirdPerson,cycle=riding?bike.sim.riderPose():null,mats=new Array(this.rig.length);
   const speed=Math.hypot(p.vx,p.vz),run=smooth(2.8,5,speed),stride=Math.min(.58,speed*.12),wave=Math.sin(this.phase);this.speed=speed;
   const idle=!riding&&!fall?1-smooth(.1,1.1,speed):0,prone=!!p.prone,duck=prone?0:clamp(1.51-p.eyeHeight,0,.65);
   let hip=[(-.008+Math.sin(this.age*.43)*.004)*idle,(prone?.27:skeleton.hipHeight-.005*idle-duck)+Math.abs(wave)*stride*.020+Math.sin(this.age*1.9)*.0024,.004*idle],feet=[];
   this.actingWeight=!riding&&!fall&&!prone?idle*(this.gesture==="idle"||this.reviewGesture?1:this.gestureAmount):0;
    if(this.actingWeight>0)hip=plus(hip,times(this.motionHip,idle));
    if(riding){const h=cycle?.hip??[bike.sim.motion.hip[0],.89+bike.sim.motion.hip[1],-.255+bike.sim.motion.hip[2]];hip=[-h[0],h[1],-h[2]];const f=bike.sim.feet();feet=[[-f.left[0],f.left[1],-f.left[2]],[-f.right[0],f.right[1],-f.right[2]]];}
   const r=Math.PI/180,gestureTurn=this.motionTorso.map(v=>v*r*idle),gestureHead=this.motionHead.map(v=>v*r*idle);
    const turn=transform([0,0,0],prone?-1.45:riding?-(cycle?.lean??0):-(.065+.055*run)*run+gestureTurn[0],
     riding?0:wave*stride*.08+gestureTurn[1],fall?.25:wave*stride*.035+Math.sin(this.age*.57)*.010*idle+gestureTurn[2]);
   const torso=multiply(transform(hip),turn),atRig=i=>point(torso,minus(this.rig[i].at,this.rig[0].at));
   mats[0]=transform(hip,0,-wave*stride*.04);mats[1]=multiply(torso,transform(minus(this.rig[1].at,this.rig[0].at)));
   mats[2]=multiply(torso,transform(minus(this.rig[2].at,this.rig[0].at),clamp(p.pitch,-.5,.5)*.12+gestureHead[0]+run*.035,
     Math.sin(this.age*.37)*.018*idle-wave*stride*.044+gestureHead[1],
     this.hurt>.2?-.055:Math.sin(this.age*.73)*.012+gestureHead[2]));
   for(const [side,u,l,t,s,footidx]of [[-1,3,4,7,8,19],[1,5,6,9,10,20]]){
    const phase=this.phase+(side>0?Math.PI:0),step=Math.sin(phase);
    let foot=riding?feet[side<0?0:1]:[side*.077,.003+(p.grounded?Math.max(0,step)*stride*.27:.08),prone?.68:-Math.cos(phase)*stride*.52-.026+side*.009*idle];
    if(this.activeActing&&this.actingWeight>0)foot[2]+=side*this.activeActing.stance*this.actingWeight;
     foot=this.contactFoot(side,root,foot,step<=0,!riding&&!fall&&!prone&&p.grounded&&speed>.25);
    if(fall){foot[1]+=.12;foot[2]-=.13;}
    const h=plus(hip,[side*.07,0,0]),ankle=plus(foot,[0,skeleton.ankleOffset,0]);
    const knee=Valley.animation.twoBone(h,ankle,skeleton.thigh,skeleton.shin,[side*.12,0,-1],{min:.03,max:3.06}).middle;
    mats[t]=segment(h,knee,skeleton.thigh);mats[s]=segment(knee,ankle,skeleton.shin);
    mats[footidx]=transform(ankle);mats[footidx+2]=transform(plus(foot,[0,.040,-.12]));
    for(const mesh of this.models.shoe)out.push({mesh,matrix:multiply(root,transform(foot,riding?0:Math.max(0,-step)*stride*.10,-side*.045*idle))});
    let shoulder=atRig(u),wrist=plus(hip,[side*(.163+Math.sin(this.age*.9)*.0012),skeleton.wristHeight-skeleton.hipHeight+(.018+side*.008)*idle,-.008+Math.sin(phase)*stride*.40]);
    const amount=this.gesture==="idle"||this.reviewGesture?1:this.gestureAmount;
     const arm=this.actingArm(side);
     if(arm&&this.actingWeight>0){
      const target=plus(arm.wrist,minus(hip,[0,acting.referenceHipHeight,0]));
      const wiggle=this.gesture==="wave"&&side>0?.012*Math.sin(this.age*5.2):0;
      target[0]+=wiggle;wrist=wrist.map((v,i)=>v+(target[i]-v)*amount*idle);
     }else if(!arm){
      if(this.gesture==="wave"&&side>0)wrist=wrist.map((v,i)=>v+([.32+.025*Math.sin(this.age*7),1.48-duck,-.15][i]-v)*amount);
      if(this.gesture==="think"&&side<0)wrist=wrist.map((v,i)=>v+([-.035,1.305-duck,-.130][i]-v)*amount);
      if(this.gesture==="surprise")wrist=wrist.map((v,i)=>v+([side*.21,1.35-duck,-.20][i]-v)*amount);
     }
    if(prone)wrist=[side*.21,.13,-.63];
    if(!this.weaponWrists?.[side]&&!riding&&!this.reviewGesture){
     this.actingWrists??={};const previous=this.actingWrists[side]??wrist,alpha=1-Math.exp(-(this.dt??.02)*14);
     wrist=wrist.map((v,i)=>previous[i]+(v-previous[i])*alpha);this.actingWrists[side]=wrist.slice();
    }
    if(this.weaponWrists?.[side])wrist=local(root,this.weaponWrists[side]);
    else if(riding){const p=bike.steered([-side*.239,1.015,.278]),grip=cycle?.grip??1;wrist=wrist.map((v,i)=>v+([-p[0],p[1],-p[2]][i]-v)*grip);}
    const reach=minus(wrist,shoulder),extra=clamp(Math.hypot(...reach)-(skeleton.upperArm+skeleton.forearm-.008),0,.17);
    if(extra>0){
      if(this.weaponWrists?.[side]||riding)shoulder=plus(shoulder,times(unit(reach),extra));
      else wrist=plus(shoulder,times(unit(reach),skeleton.upperArm+skeleton.forearm-.006));
     }
    const posing=!arm&&!riding&&!this.weaponWrists?.[side]&&((this.gesture==="wave"&&side>0)||(this.gesture==="think"&&side<0)||this.gesture==="surprise")?amount:0;
    const pole=arm&&this.actingWeight>0?arm.pole:[side*(.20+.15*posing),-.08-.92*posing,.90-1.20*posing];
    const elbow=Valley.animation.twoBone(shoulder,wrist,skeleton.upperArm,skeleton.forearm,pole,{min:.02,max:3.02}).middle;
    const sharedX=bendAxis(shoulder,elbow,wrist);
    mats[u]=segment(shoulder,elbow,skeleton.upperArm,sharedX);mats[l]=segment(elbow,wrist,skeleton.forearm,sharedX);
    if(full&&!(this.weaponArms&&this.weaponWrists?.[side])){
     if(riding){const m=Valley.weaponHands.pose(root,this.hand,side,wrist,[0,-.35,-1],[-side,0,-.25]);Valley.weaponHands.reach(out,this.hand,m,.90,{side});}
     else this.restingHand(out,root,side,wrist,unit(minus(wrist,elbow)),(this.gesture==="wave"&&side>0||this.gesture==="surprise")?amount:0);
    }
   }
   this.extras(mats,torso);this.tail(mats,mats[2]);this.surfaces(out,root,mats,full);return out;
  }
 }
 Valley.YunmiFace=FacialRig;Valley.Yunmi=Yunmi;
})();
