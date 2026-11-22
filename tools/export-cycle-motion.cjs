"use strict";
// Export the actual runtime deformation palettes instead of a second IK implementation.
const fs=require("fs"),path=require("path"),vm=require("vm"),root=path.resolve(__dirname,".."),c=vm.createContext({atob});
for(const f of ["render","blender-models","yunmi-models","bicycle-hand-model","blender-assets","animation","weapon-hands","bicycle-reference-data","bicycle-reference","bicycle-grip","bicycle-rider","bicycle","yunmi-player"])
 vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),c,{filename:f});
const V=c.Valley,R=V.cycleReference,renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})};
const avatar=new V.Yunmi(renderer);avatar.thirdPerson=true;avatar.weaponArms=true;
const hand=V.blenderAssets.get("najin_cycle_hand").anchors,frames=[];
const sim=new V.bicycle.Bicycle(V.bicycle.definitions());sim.mount();sim.motion={hip:[0,0,0],active:false,standing:0,rpm:0,grade:0};
const bike={riding:true,sim,matrix:()=>V.transform([0,0,0]),steered:p=>p};
const player={x:0,feet:0,z:0,yaw:Math.PI,pitch:0};
const m=R.data.mount.duration,p=R.data.push.duration,ride=2,end=m+p+ride+R.data.dismount.duration;
let exit;
for(let i=0;i<=Math.round(end*30);i++){
 const t=i/30;sim.motion.hip=[0,0,0];sim.mountAge=t;sim.pushAge=-1;sim.dismountAge=-1;sim.speed=1;
 sim.motion.active=false;sim.motion.standing=0;sim.motion.rpm=0;sim.crank=0;
 let mode="mount";
 if(t>=m&&t<m+p){sim.pushAge=t-m;sim.speed=Math.max(.1,(t-m)/p);sim.pushPlant=[.26,0,-.16];mode="push";}
 else if(t>=m+p&&t<m+p+ride){sim.crank=(t-m-p)*Math.PI*2*1.1;sim.speed=2;sim.motion.active=true;sim.motion.rpm=66;mode="ride";}
 else if(t>=m+p+ride){
  sim.crank=ride*Math.PI*2*1.1;sim.speed=.2;
  if(!exit){sim.dismountAge=-1;exit=R.copy(sim.riderPose());}
  sim.exitPose=exit;sim.dismountAge=t-m-p-ride;mode="dismount";
 }
 const parts=avatar.render(player,bike,false),anatomy=V.cycleAnatomy.frame(sim.riderPose());
 if(!Array.from(avatar.skinPalette).every(Number.isFinite))throw new Error("Non-finite body palette at frame "+(i+1));
 frames.push({frame:i+1,time:t,mode,crank:sim.crank,root:Array.from(avatar.root(player,bike)),body:Array.from(avatar.skinPalette),
  shoes:parts.filter(x=>avatar.models.shoe.includes(x.mesh)).map(x=>Array.from(x.matrix)),
  hands:anatomy.arms.map(a=>({matrix:Array.from(a.handMatrix),palette:Array.from(V.cycleGrip.palette(hand,a.grip,{side:a.side}).matrices)}))});
}
const folder=path.join(root,"tmp/najin-bicycle-refinement");fs.mkdirSync(folder,{recursive:true});
const shoe=V.blenderAssets.get("yunmi_shoe").parts.map(p=>({vertices:Array.from(p.shape.vertices),indices:Array.from(p.shape.indices)}));
fs.writeFileSync(path.join(folder,"motion-palettes.json"),JSON.stringify({fps:30,rig:avatar.rig,hand,shoe,frames}));
console.log("ACTUAL_CYCLE_PALETTES",frames.length,"frames",avatar.rig.length,"body joints");
