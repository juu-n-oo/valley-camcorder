"use strict";
(()=>{
 const data=globalThis.ValleyCycleReferenceData,{clamp}=Valley;
 const smooth=t=>{t=clamp(t,0,1);return t*t*(3-2*t);};
 const mix=(a,b,t)=>a+(b-a)*t;
 const pose=()=>({hip:[0,.84,-.245],left:[.22,0,-.18],right:[-.114,.426,-.105],lean:.105,grip:1,mode:"rest"});
 const copy=p=>({...p,hip:p.hip.slice(),left:p.left.slice(),right:p.right.slice()});
 function curve(a,b,c,d,t){
  // Keep planted soles and grip weights within the neighbouring key values.
  const v=b+.5*t*((c-a)+t*(2*a-5*b+4*c-d+t*(3*b-a-3*c+d)));
  return clamp(v,Math.min(b,c),Math.max(b,c));
 }
 function sample(name,time,side=1,out=pose()){
  const clip=data[name],keys=clip.keys,t=clamp(time,0,clip.duration);
  let i=0;while(i<keys.length-2&&t>keys[i+1].t)i++;
  const a=keys[Math.max(0,i-1)],b=keys[i],c=keys[i+1],d=keys[Math.min(keys.length-1,i+2)];
  const u=clamp((t-b.t)/(c.t-b.t),0,1);
  for(const field of ["hip","left","right"])for(let j=0;j<3;j++)out[field][j]=curve(a[field][j],b[field][j],c[field][j],d[field][j],u);
  out.lean=curve(a.lean,b.lean,c.lean,d.lean,u);out.grip=curve(a.grip,b.grip,c.grip,d.grip,u);
  if(side<0){out.hip[0]*=-1;const left=out.left;out.left=out.right;out.right=left;out.left[0]*=-1;out.right[0]*=-1;}
  out.mode=name;return out;
 }
 function blendStart(out,start,amount){
  for(const name of ["hip","left","right"])for(let j=0;j<3;j++)out[name][j]=mix(start[name][j],out[name][j],amount);
  out.lean=mix(start.lean,out.lean,amount);out.grip=mix(start.grip,out.grip,amount);return out;
 }
 function evaluate(b){
  const out=pose(),side=b.mountSide??1;
  const pedal=s=>[s*.114,.288-s*.125*Math.cos(b.crank)+data.riding.pedalSoleOffset,-.105-s*.125*Math.sin(b.crank)];
  if(b.dismountAge>=0){
   sample("dismount",b.dismountAge,side,out);
   if(b.exitPose)blendStart(out,b.exitPose,smooth(b.dismountAge/.25));
   return out;
  }
  if(b.mountAge<data.mount.duration){
   sample("mount",b.mountAge,side,out);
   const foot=side>0?"right":"left",target=pedal(-side),join=smooth((b.mountAge-.83)/(data.mount.duration-.83));
   out[foot]=out[foot].map((v,i)=>mix(v,target[i],join));
   const origin=b.mountFrom;
   if(origin){const fade=1-smooth(b.mountAge/(data.mount.duration*.48));
    for(const key of ["hip","left","right"]){out[key][0]+=(origin[0]-side*.54)*fade;out[key][1]+=origin[1]*fade;out[key][2]+=origin[2]*fade;}
   }
   return out;
  }
  out.hip=data.riding.hip.slice();
  const h=b.motion.hip;for(let j=0;j<3;j++)out.hip[j]+=h[j];
  const effort=b.motion.active?clamp(b.motion.rpm/35,0,1):0;
  out.hip[0]+=Math.sin(b.crank)*data.riding.hipSway*effort;
  out.hip[1]+=(1-Math.cos(b.crank*2))*data.riding.hipBob*effort;
  out.lean=data.riding.lean+b.motion.standing*.16;
  out.left=pedal(1);out.right=pedal(-1);
  if(b.speed<-.025){
   const phase=b.time*5;
   out.left=[.22,Math.max(0,Math.sin(phase))*.055,-.11+Math.cos(phase)*.19];
   out.right=[-.22,Math.max(0,-Math.sin(phase))*.055,-.11-Math.cos(phase)*.19];out.mode="reverse";
  }else if(b.pushAge>=0&&b.pushAge<data.push.duration){
   const rideHip=out.hip.slice();sample("push",b.pushAge,side,out);out.right=side>0?pedal(-1):out.right;out.left=side<0?pedal(1):out.left;
   for(let j=0;j<3;j++)out.hip[j]+=rideHip[j]-data.riding.hip[j];
   const foot=side>0?"left":"right",target=pedal(side),join=smooth((b.pushAge-.46)/(data.push.duration-.46));
   out[foot]=out[foot].map((v,i)=>mix(v,target[i],join));
  }else if(Math.abs(b.speed)<.08){
   if(side>0)out.left=[.22,0,-.18];else out.right=[-.22,0,-.18];out.mode="rest";
  }else out.mode=b.motion.climbing?"climb":b.motion.backDriven?"downhill":b.motion.active?"pedal":"coast";
  return out;
 }
 Valley.cycleReference={data,pose,copy,sample,evaluate,smooth};
})();
