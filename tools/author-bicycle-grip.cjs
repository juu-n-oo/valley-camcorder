"use strict";
// Offline contact fitting. Runtime evaluates these identical joint curves in web and Unity.
const fs=require("fs"),vm=require("vm"),path=require("path"),root=path.resolve(__dirname,"..");
const ctx=vm.createContext({atob});
for(const f of ["render","blender-models","yunmi-models","bicycle-hand-model","blender-assets","bicycle-reference-data","bicycle-reference","bicycle-grip","bicycle-rider"])
 vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),ctx,{filename:f});
const V=ctx.Valley,hand=V.blenderAssets.get("najin_cycle_hand").anchors,hardware=V.blenderAssets.get("bicycle_frame").anchors;
const rad=Math.PI/180,center=hardware.grip_in_hand;
const dist=(a,b)=>Math.hypot(...a.map((v,i)=>v-b[i]));
function fit(i,target,seed,collision=true){
 const d=hand.digits[i],limits=i===4?[[-40,75],[-25,85],[-15,80],[-100,85]]:[[8,88],[2,102],[2,78],[-30,30]];
 function evaluate(q){
  const result=V.cycleGrip.digit(d,q.slice(0,3).map(v=>-v*rad),q[3]*rad);
  let loss=dist(result.tip,target)**2;
  if(collision)for(let j=0;j<3;j++)for(let k=0;k<=8;k++){
   const a=result.points[j],b=result.points[j+1],t=k/8;
   const x=a[0]+(b[0]-a[0])*t-center[0],y=a[1]+(b[1]-a[1])*t-center[1];
   const r=Math.hypot(x,y),minimum=.016+[.007,.006,.003][j];
   loss+=35*Math.max(0,minimum-r)**2;
  }
  for(let j=0;j<3;j++)loss+=(q[j]-seed[j])**2*.0000000005;
  return {loss,result};
 }
 let best=null;
 for(let start=0;start<24;start++){
  let q=seed.map((v,j)=>Math.max(limits[j][0],Math.min(limits[j][1],v+(start?Math.sin(start*7+j*13)*30:0))));
  let value=evaluate(q);
  for(const step of [14,7,3,1,.4,.12])for(let iteration=0;iteration<30;iteration++){
   let changed=false;
   for(let j=0;j<4;j++)for(const sign of [-1,1]){
    const next=q.slice();next[j]=Math.max(limits[j][0],Math.min(limits[j][1],q[j]+step*sign));const candidate=evaluate(next);
    if(candidate.loss<value.loss){q=next;value=candidate;changed=true;}
   }
   if(!changed)break;
  }
  if(!best||value.loss<best.loss)best={...value,q};
 }
 return {angles:best.q.slice(0,3).map(v=>-v*rad),spread:best.q[3]*rad,
  target:Array.from(target),error:dist(best.result.tip,target)};
}
const wrap=[];
for(let i=0;i<4;i++){
 const a=[-.90,-1.70,-.95,-.15][i],r=.024;
 wrap.push(fit(i,[center[0]+r*Math.cos(a),center[1]+r*Math.sin(a),hand.digits[i].root[2]],[58,44,50,0]));
}
wrap.push(fit(4,[-.065,-.052,.009],[26,35,38,-40]));
function localTarget(side,target,horn=0){
 const bar=hardware[side>0?"left_grip":"right_grip"],f=hardware.grip_forward,u=hardware.grip_up;
 const wrist=bar.map((v,i)=>v-f[i]*(center[0]-hand.wrist[0])-u[i]*(center[1]-hand.wrist[1])+
   (side>0?[-.015,.028,.015][i]*horn:0));
 const matrix=V.cycleAnatomy.handMatrix(side,wrist,f,u,hand.wrist);
 return V.weaponHands?V.weaponHands.local(matrix,target):[0,4,8].map(k=>{
  const p=target.map((v,i)=>v-matrix[12+i]);return p[0]*matrix[k]+p[1]*matrix[k+1]+p[2]*matrix[k+2];
 });
}
const brake=[];
for(let i=0;i<2;i++){
 const p=localTarget(1,i===0?[.226,.987,.305]:[.248,.977,.321]);
 brake.push(fit(i,p,[34,40,24,0],false));
}
const button=fit(4,localTarget(-1,[-.218,1.060,.298]),[10,25,23,-35],false);
const horn=fit(4,localTarget(1,[.181,1.063,.294],1),[10,20,25,-45],false);
const relaxed=hand.digits.map((d,i)=>({angles:(i===4?[6,10,10]:[10+i*2,13+i*3,8+i*2]).map(v=>-v*rad),spread:i===4?-.18:0}));
const file=path.join(root,"blender/bicycle-reference-motion.json"),data=JSON.parse(fs.readFileSync(file,"utf8"));
data.hand={revision:1,source:"blender/najin-cycle-hand.blend",gripRadius:.016,gripCenterInHand:center,
 palmSurface:hardware.palm_contact,hornWristShift:[-.015,.028,.015],wrap,brake,button,horn,relaxed,
 method:"Constrained offline fit to individual phalanges; no camera-relative fake arms.",
 fittedErrorMeters:{wrap:wrap.map(p=>p.error),brake:brake.map(p=>p.error),button:button.error,horn:horn.error}};
fs.writeFileSync(file,JSON.stringify(data,null,2)+"\n");
fs.writeFileSync(path.join(root,"bicycle-reference-data.js"),'// Exported from Blender bicycle reference channels.\n"use strict";\nglobalThis.ValleyCycleReferenceData='+JSON.stringify(data)+';\n');
fs.writeFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyBicycle/RiderReference.json"),JSON.stringify(data,null,2)+"\n");
console.log("BICYCLE_GRIP_FIT",data.hand.fittedErrorMeters);
