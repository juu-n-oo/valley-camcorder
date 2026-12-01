"use strict";
// REV04: observed ordering from the supplied 2004 clip. Occluded contacts are authored.
(()=>{
const V=Valley,{clamp,plus,multiply,transform,point}=V,R=globalThis.ValleyNajinRecipe,S=R.skeleton;
const mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t),smooth=t=>{t=clamp(t,0,1);return t*t*(3-2*t)},part=(x,a,b)=>smooth((x-a)/(b-a));
const data={mount:{duration:3.9},dismount:{duration:3.8},push:{duration:.73},provenance:{mount:"00:07.50–00:10.75; 03:34.00–03:37.75",recover:"03:28.25–03:32.25",dismount:"01:14.50–01:17.00 partly occluded; 07:02–07:05 heavily occluded",fineContacts:"authored to the preserved canonical rig; not motion capture"}};
function pedal(side,c){const cr=ValleyBlenderModels.bicycle_frame.anchors.crank;return [side*.148,cr[1]-side*.105*Math.cos(c)+.014,cr[2]-side*.105*Math.sin(c)];}
function seated(b){
 const h=ValleyBlenderModels.bicycle_frame.anchors.hip,hip=plus(h,[0,Math.min(.035,b.motion.standing*.035),Math.min(.025,b.motion.standing*.025)]),lean=.46+Math.abs(b.steer)*.04;
 return {hip,lean,pelvisPitch:lean*.86,turn:b.steer*.90,roll:0,head:[-lean,-b.steer*.6,0],left:pedal(1,b.crank),right:pedal(-1,b.crank),leftPitch:0,rightPitch:0,leftYaw:.14,rightYaw:-.14,leftGrip:1,rightGrip:1,leftReach:1,rightReach:1,kneeSpread:.30,mode:Math.abs(b.speed)<.05?"Stopped":b.brake?"Braking":b.motion.active?"Riding":"Coasting",stage:"Riding",seat:1};
}
function guideWrists(p){const L=S.thigh+S.shin-.00015;for(const sign of [1,-1]){const foot=p[sign>0?"left":"right"];if(foot){const dx=foot[0]-(p.hip[0]+sign*.075565262),dz=foot[2]-p.hip[2];p.hip[1]=Math.min(p.hip[1],foot[1]+S.ankleOffset+Math.sqrt(Math.max(.01,L*L-dx*dx-dz*dz)));}}const m=multiply(transform(p.hip,p.lean??0,0,p.roll??0),transform([0,0,0],0,p.turn??0));for(const sign of [1,-1]){const q=point(m,[sign*.18935765673175747,S.wristHeight-S.hipHeight,-.01134197578672851]);q[1]+=p.idleWristBob??0;const native=R.rig[sign>0?3:5].at,base=R.rig[0].at,shoulder=point(m,native.map((v,i)=>(v-base[i])*(i===1?1:-1))),delta=V.minus(q,shoulder),length=Math.hypot(...delta),limit=S.upperArm+S.forearm-.002;p[(sign>0?"left":"right")+"Wrist"]=length>limit?plus(shoulder,V.times(delta,limit/length)):q;}return p;}
function mount(b){
 const t=b.mountAge,side=b.mountSide,tag=side>0?"left":"right",far=side>0?"right":"left",base=seated(b),h=base.hip,origin=b.mountFrom??[side*.58,0,-.16];
 const startHip=plus(origin,[0,S.hipHeight,0]),stand=[side*.27,.765,.06],p={...base,hip:mix(startHip,stand,part(t,0,.8)),lean:.4*part(t,.45,1.15),head:[-.4*part(t,.45,1.15),0,0],leftGrip:0,rightGrip:0,leftReach:0,rightReach:0,seat:0};
 const legLift=part(t,1.55,1.72)*(1-part(t,2.30,2.95)),kneeLift=part(t,1.25,1.55)*(1-part(t,2.95,3.30));p.kneeSpread=.06+.24*part(t,.8,1.3);p[far+"KneeSpread"]=p.kneeSpread+1.5*kneeLift;p[far+"KneeForward"]=1-1.3*kneeLift;p.kneeDrop=-.04*part(t,.8,1.3);p.idleWristBob=b.mountAfterRecovery?0:(b.mountWristBob??0)*(1-part(t,0,.65));p.left=[origin[0]+.089789,0,origin[2]+.03347394204];p.right=[origin[0]-.089789,0,origin[2]+.03347394204];
 for(const [key,dest,delay]of [[tag,[side*.248,0,.02],0],[far,[side*.17,0,-.01],.16]]){const u=part(t,delay,.65+delay);p[key]=mix(p[key],dest,u);p[key][1]+=.045*Math.sin(Math.PI*u);}
 p[tag+"Reach"]=b.mountAfterRecovery?1:part(t,.40,.78);p[tag+"Grip"]=b.mountAfterRecovery?1:part(t,.82,1.20);
 // Lift vertically before crossing. The complete shoe clears the main tube before moving across X.
 const raised=[side*.17,.54,.10],crossed=[-side*.155,.54,.10];
 p[far]=mix(p[far],[side*.17,.54,-.01],part(t,1.25,1.55));p[far]=mix(p[far],raised,part(t,1.55,1.72));p[far]=mix(p[far],crossed,part(t,1.72,2.30));
 p.hip=mix(p.hip,[0,.748,.10],part(t,1.72,2.30));
 p[far]=mix(p[far],base[far],part(t,2.30,2.95));
 p[far+"Reach"]=part(t,2.03,2.40);p[far+"Grip"]=part(t,2.43,2.80);
 p[tag+"Yaw"]=base[tag+"Yaw"]*part(t,2.95,3.8);p[far+"Yaw"]=base[far+"Yaw"]*part(t,2.3,2.95)-side*1.25*legLift;const ready=part(t,2.95,3.80);p[tag]=mix(p[tag],base[tag],ready);p[tag][1]+=.045*Math.sin(Math.PI*ready);
 const sit=part(t,3.00,3.80);p.hip=mix(p.hip,h,sit);p.hip[1]+=.035*Math.sin(Math.PI*sit);p.seat=sit;
 p.mode=t<.8?"ApproachBicycle":t<1.25?"GripHandlebar":t<2.95?"Mounting":t<3.8?"Seated":"ReadyToRide";p.stage=p.mode;p.progress=t/data.mount.duration;
 const liftLean=part(t,1.25,1.65)*(1-part(t,3.0,3.8));p.lean=(b.mountAfterRecovery?.4:.4*part(t,.45,1.15))*(1-liftLean)+.05*liftLean;p.head=[-p.lean,0,0];
 p.lean+=(base.lean-p.lean)*part(t,3.0,3.8);p.pelvisPitch=p.lean*.86*part(t,2.8,3.8);p.head=[-p.lean,0,0];return guideWrists(p);
}
function dismount(b){
 const t=b.dismountAge,side=b.mountSide,tag=side>0?"left":"right",far=side>0?"right":"left",base=b.exitPose??seated(b),p={...base};for(const k of ["hip","left","right","head"])p[k]=p[k].slice();
 p.mode="Dismounting";p.stage=t<.45?"Stopped":t<1.2?"FirstFootGround":t<2.6?"StepThrough":t<3.0?"BothFeetGround":t<3.5?"ReleaseGrip":"Walking";
 // Clear the saddle nose first, then transfer weight to the first ground foot.
 const clear=part(t,.35,.65);p.hip=mix(p.hip,[side*.03,.86,.12],clear);
 p.hip=mix(p.hip,[side*.19,.748,.04],part(t,.65,1.20));
 const down=part(t,.65,1.20);p[tag]=mix(p[tag],[side*.248,0,.02],down);p[tag][1]+=.045*Math.sin(Math.PI*down);p.seat=1-clear;p[tag+"Yaw"]=(base[tag+"Yaw"]??0)*(1-down);p[far+"Yaw"]=(base[far+"Yaw"]??0)*(1-part(t,2.25,2.7));
 p[far]=mix(p[far],[-side*.155,.54,base[far][2]],part(t,1.25,1.55));p[far]=mix(p[far],[-side*.155,.54,.10],part(t,1.55,1.72));
 p[far]=mix(p[far],[side*.17,.54,.10],part(t,1.72,2.25));
 p[far]=mix(p[far],[side*.17,0,.02],part(t,2.25,2.70));
 p.hip=mix(p.hip,[side*.27,.765,.06],part(t,1.65,2.70));
 p[far+"Grip"]=1-part(t,.48,.73);p[far+"Reach"]=1-part(t,.80,1.15);
 p[tag+"Grip"]=1-part(t,2.78,3.08);p[tag+"Reach"]=1-part(t,3.12,3.45);
 const exit=b.exitLocal??[side*.48,0,-.20],out=part(t,3.05,3.80);
 p.hip=mix(p.hip,plus(exit,[0,S.hipHeight,0]),out);
 const u1=part(t,3.05,3.55),u2=part(t,3.25,3.8);
 p[tag]=mix(p[tag],[exit[0]+side*.089789,0,exit[2]+.03347394204],u1);p[tag][1]+=.04*Math.sin(Math.PI*u1);
 p[far]=mix(p[far],[exit[0]-side*.089789,0,exit[2]+.03347394204],u2);p[far][1]+=.04*Math.sin(Math.PI*u2);
 const legLift=part(t,1.55,1.72)*(1-part(t,2.25,2.7)),kneeLift=part(t,1.25,1.55)*(1-part(t,2.70,2.95));p[far+"Yaw"]+=side*1.25*legLift;p.kneeSpread=.3-.24*out;p[far+"KneeSpread"]=p.kneeSpread+1.5*kneeLift;p[far+"KneeForward"]=1-1.3*kneeLift;p.kneeDrop=-.04*(1-out);p.lean=(base.lean-.35*part(t,.35,.75))*(1-part(t,2.9,3.7));p.pelvisPitch=p.lean*.86;p.head=[-p.lean,0,0];p.progress=t/data.dismount.duration;return guideWrists(p);
}
function recovery(b){
 const beg=b.recoveryDuration??2.8,age=beg+b.mountAge,side=b.mountSide,gr=b.recoveryGripLocal??[side*.84,.73,.24],deep=clamp((.73-gr[1])/.21,0,1),lowX=gr[0]+side*.19,lowZ=gr[2]-.38,lowY=.68-.10*deep,lowLean=.70+.30*deep;
 const low=part(age,.15,.85),lift=part(age,.9,2.3),approach=part(age,2.3,2.8),start=b.recoveryFrom??[side*1.12,0,-.20];
 let hip=mix(plus(start,[0,S.hipHeight,0]),[lowX,lowY,lowZ],low);hip=mix(hip,[side*.40,S.hipHeight,-.20],lift);hip=mix(hip,[side*.27,S.hipHeight,-.20],approach);
 const lean=lowLean*low-(lowLean-.55)*lift-.15*approach,roll=side*.45*lift*(1-approach);
 const p={hip,lean,turn:0,roll,head:[-lean,0,-roll],tailAvoid:(.35+.15*deep)*low*(1-part(age,2.25,2.8)),leftGrip:side<0?part(age,.70,.85)*(1-part(age,1.8,2.05)):part(age,1.70,1.85),rightGrip:side>0?part(age,.70,.85)*(1-part(age,1.8,2.05)):part(age,1.70,1.85),leftReach:side<0?part(age,.45,.68)*(1-part(age,2.08,2.38)):part(age,1.40,1.68),rightReach:side>0?part(age,.45,.68)*(1-part(age,2.08,2.38)):part(age,1.40,1.68),leftPitch:0,rightPitch:0,seat:0,mode:"RecoverBicycle",stage:age<.85?"LowerBody":age<2.3?"LiftBicycle":"ReadyToMount",recoverWorld:true,progress:age/beg};
 for(const sign of [1,-1]){
  const tag=sign>0?"left":"right",u=part(age,sign>0?.05:.28,sign>0?.45:.73),initial=[start[0]+sign*.089789,0,start[2]+.03347394204],stance=[lowX+sign*.09,0,lowZ-.06],end=[side*.40+sign*.089789,0,-.16652605796];
  p[tag]=mix(initial,stance,u);p[tag][1]=.035*Math.sin(Math.PI*u);const step=part(lift,sign>0?.2:.4,sign>0?.8:1);p[tag]=mix(p[tag],end,step);p[tag][1]+=.035*Math.sin(Math.PI*step);p[tag][2]+=.28*Math.sin(Math.PI*step);p[tag]=mix(p[tag],[side*.27+sign*.089789,0,-.16652605796],approach);p[tag][1]+=.025*Math.sin(Math.PI*approach);
 }
 p.kneeSpread=.06+.24*low*(1-approach);p.kneeDrop=-.04*low*(1-approach);p.idleWristBob=(b.mountWristBob??0)*(1-low);guideWrists(p);
 const free=(side>0?"left":"right")+"Wrist";p[free]=mix(p[free],plus(p.hip,[side*.26,.15,-.11]),low*(1-approach)*(1-p[(side>0?"left":"right")+"Reach"]));return p;
}
function evaluate(b){if(b.mountAge<0)return recovery(b);if(b.dismountAge>=0)return dismount(b);if(b.mountAge<data.mount.duration)return mount(b);return seated(b);}
V.cycleReference={data,evaluate,copy:x=>JSON.parse(JSON.stringify(x)),smooth,pedal};globalThis.ValleyCycleReferenceData={...globalThis.ValleyCycleReferenceData,...data};
})();
