"use strict";
(()=>{
 const data=globalThis.ValleyCycleReferenceData,{clamp}=Valley;
 const vectors=["hip","left","right","chest","head","leftWrist","rightWrist"];
 const scalars=["lean","turn","roll","leftGrip","rightGrip","leftPitch","rightPitch","leftGround","rightGround","seat"];
 const smooth=t=>{t=clamp(t,0,1);return t*t*(3-2*t);};
 const mix=(a,b,t)=>a+(b-a)*t;
 const pose=()=>({hip:[0,.915,-.195],left:[.26,0,-.16],right:[-.114,.413,-.18],chest:[0,0,.065],head:[-.2,0,0],
  leftWrist:[.239,1.015,.216],rightWrist:[-.239,1.015,.216],lean:.26,turn:0,roll:0,
  leftGrip:1,rightGrip:1,grip:1,leftPitch:0,rightPitch:0,leftGround:1,rightGround:0,seat:1,mode:"rest"});
 const copy=p=>{const out={...p};for(const k of vectors)out[k]=p[k].slice();return out;};
 function slope(a,b){return a*b<=0?0:2*a*b/(a+b);}
 function curve(a,b,c,d,t,ab,bc,cd){
  const mb=ab>0?slope((b-a)/ab,(c-b)/bc):0;
  const mc=cd>0?slope((c-b)/bc,(d-c)/cd):0,t2=t*t,t3=t2*t;
  return clamp((2*t3-3*t2+1)*b+(t3-2*t2+t)*bc*mb+(-2*t3+3*t2)*c+(t3-t2)*bc*mc,Math.min(b,c),Math.max(b,c));
 }
 function mirror(p){
  for(const field of ["hip","chest"])p[field][0]*=-1;
  for(const [a,b]of [["left","right"],["leftWrist","rightWrist"]]){
   [p[a],p[b]]=[p[b],p[a]];p[a][0]*=-1;p[b][0]*=-1;
  }
  for(const [a,b]of [["leftGrip","rightGrip"],["leftPitch","rightPitch"],["leftGround","rightGround"]])[p[a],p[b]]=[p[b],p[a]];
  p.turn*=-1;p.roll*=-1;p.head[1]*=-1;p.head[2]*=-1;return p;
 }
 function sample(name,time,side=1,out=pose()){
  const clip=data[name],keys=clip.keys,t=clamp(time,0,clip.duration);
  let i=0;while(i<keys.length-2&&t>keys[i+1].t)i++;
  const a=keys[Math.max(0,i-1)],b=keys[i],c=keys[i+1],d=keys[Math.min(keys.length-1,i+2)];
  const u=clamp((t-b.t)/(c.t-b.t),0,1),ab=b.t-a.t,bc=c.t-b.t,cd=d.t-c.t;
  for(const field of vectors)for(let j=0;j<3;j++)out[field][j]=curve(a[field][j],b[field][j],c[field][j],d[field][j],u,ab,bc,cd);
  for(const field of scalars)out[field]=curve(a[field],b[field],c[field],d[field],u,ab,bc,cd);
  if(side<0)mirror(out);out.grip=(out.leftGrip+out.rightGrip)*.5;out.mode=name;return out;
 }
 function blendStart(out,start,amount){
  for(const field of vectors)for(let j=0;j<3;j++)out[field][j]=mix(start[field][j],out[field][j],amount);
  for(const field of scalars)out[field]=mix(start[field],out[field],amount);
  out.grip=(out.leftGrip+out.rightGrip)*.5;return out;
 }
 const anklePitch=(side,phase)=>Math.sin(phase+(side<0?Math.PI:0))*data.riding.ankleAmplitude;
 const pedalPoint=(side,phase)=>[side*.114,.288-side*.125*Math.cos(phase)+data.riding.pedalSoleOffset,-.105-side*.125*Math.sin(phase)];
 function pedalSole(side,phase,pitch=anklePitch(side,phase)){
  const p=pedalPoint(side,phase),a=data.riding.pedalContact,c=Math.cos(pitch),s=Math.sin(pitch);
  return [p[0]-a[0],p[1]-(a[1]*c+a[2]*s),p[2]-(a[2]*c-a[1]*s)];
 }
 function plantLocal(b){
  const a=b.pushPlant;if(!a)return null;
  if(Valley.transform){
   const {transform,multiply}=Valley;
   const m=multiply(transform([b.x,b.y,b.z],-Math.atan(b.motion.grade),b.yaw),
    multiply(transform([0,.25,.465],b.pitch),transform([0,-.25,-.465])));
   const q=a.map((v,i)=>v-m[12+i]);
   return [0,4,8].map(i=>q[0]*m[i]+q[1]*m[i+1]+q[2]*m[i+2]);
  }
  const x=a[0]-b.x,z=a[2]-b.z,c=Math.cos(b.yaw),s=Math.sin(b.yaw);
  return [c*x-s*z,a[1]-b.y,s*x+c*z];
 }
 function evaluate(b){
  const out=pose(),side=b.mountSide??1,phase=b.crank,r=data.riding;
  if(b.dismountAge>=0){
   sample("dismount",b.dismountAge,side,out);
   if(b.exitPose)blendStart(out,b.exitPose,smooth(b.dismountAge/.25));
   return out;
  }
  if(b.mountAge<data.mount.duration){
   sample("mount",b.mountAge,side,out);
   const foot=side>0?"right":"left",pitch=foot+"Pitch",target=pedalSole(-side,phase);
   const join=smooth((b.mountAge-r.mountPedalJoin)/(data.mount.duration-r.mountPedalJoin));
   out[foot]=out[foot].map((v,i)=>mix(v,target[i],join));out[pitch]=mix(out[pitch],anklePitch(-side,phase),join);
   const origin=b.mountFrom;
   if(origin){const fade=1-smooth(b.mountAge/(data.mount.duration*.28));
    for(const key of ["hip","left","right","leftWrist","rightWrist"]){
     out[key][0]+=(origin[0]-side*.54)*fade;out[key][1]+=origin[1]*fade;out[key][2]+=origin[2]*fade;
    }
   }
   return out;
  }
  out.hip=r.hip.slice();out.chest=r.chest.slice();out.head=r.head.slice();out.lean=r.lean;
  out.turn=r.turn+(b.steer??0)*r.steerTurn;out.roll=r.roll;out.leftGround=out.rightGround=0;
  out.lean+=Math.abs(b.steer??0)*r.steerLean;out.chest[2]+=Math.abs(b.steer??0)*r.steerChest;out.head[1]-=out.turn;
  const h=b.motion.hip;for(let j=0;j<3;j++)out.hip[j]+=h[j];
  const effort=b.motion.active?clamp(b.motion.rpm/35,0,1):0;
  out.hip[0]+=Math.sin(phase)*r.hipSway*effort;out.hip[1]+=(1-Math.cos(phase*2))*r.hipBob*effort;
  out.roll+=Math.sin(phase)*r.torsoSway*effort;out.head[2]-=out.roll*.75;
  out.lean+=b.motion.standing*.10;out.head[0]-=b.motion.standing*.06;
  out.leftPitch=anklePitch(1,phase);out.rightPitch=anklePitch(-1,phase);
  out.left=pedalSole(1,phase,out.leftPitch);out.right=pedalSole(-1,phase,out.rightPitch);
  if(b.speed<-.025){
   const a=b.time*4.5;out.hip[1]=.884;
   out.left=[.23,Math.max(0,Math.sin(a))*.055,-.10+Math.cos(a)*.16];
   out.right=[-.23,Math.max(0,-Math.sin(a))*.055,-.10-Math.cos(a)*.16];
   out.leftPitch=out.rightPitch=0;out.leftGround=out.left[1]<.002?1:0;out.rightGround=out.right[1]<.002?1:0;out.mode="reverse";
  }else if(b.pushAge>=0&&b.pushAge<data.push.duration){
   const rideHip=out.hip.slice();sample("push",b.pushAge,side,out);
   const other=side>0?"right":"left";out[other]=pedalSole(-side,phase);out[other+"Pitch"]=anklePitch(-side,phase);
   for(let j=0;j<3;j++)out.hip[j]+=rideHip[j]-r.hip[j];
   const foot=side>0?"left":"right",pitch=foot+"Pitch",plant=plantLocal(b);
   if(plant){const release=smooth((b.pushAge-r.pushRelease)/(r.pushPedalJoin-r.pushRelease));out[foot]=out[foot].map((v,i)=>mix(plant[i],v,release));}
   const join=smooth((b.pushAge-r.pushPedalJoin)/(data.push.duration-r.pushPedalJoin));
   out[foot]=out[foot].map((v,i)=>mix(v,pedalSole(side,phase)[i],join));out[pitch]=mix(out[pitch],anklePitch(side,phase),join);
  }else {
   const settle=1-smooth((Math.abs(b.speed)-.08)/.32);
   if(settle>0){
    const hip=r.restHip.slice();if(side<0)hip[0]*=-1;
    out.hip=out.hip.map((v,i)=>mix(v,hip[i],settle));
    const foot=side>0?"left":"right";out[foot]=out[foot].map((v,i)=>mix(v,[side*.26,0,-.16][i],settle));
    out[foot+"Pitch"]*=1-settle;out[foot+"Ground"]=settle;
   }
   out.mode=settle>=1?"rest":b.motion.climbing?"climb":b.motion.backDriven?"downhill":b.motion.active?"pedal":"coast";
  }
  return out;
 }
 Valley.cycleReference={data,pose,copy,sample,evaluate,smooth,blendStart,mirror,pedalPoint,pedalSole,anklePitch};
})();
