"use strict";
(()=>{
const V=Valley,B=V.weaponStance07,P=V.pistolStance08,R=ValleyNajinRecipe,S=R.skeleton,rest=R.rig.map(x=>x.at);
const{plus,minus,times,unit,dot,cross,point,direction,transform,multiply,clamp,smooth}=V;
const profile=Object.freeze({hip:.10,chest:80,yaw:.25});
const mix=(a,b,t)=>a.map((x,i)=>x+(b[i]-x)*t),len=a=>Math.hypot(...a),rad=Math.PI/180;
const old=Object.fromEntries(["update","hip","leg","kneePole","elbowPole","upperBody","headProne","torsoYaw","adjustWeapon","aim"].map(k=>[k,B[k]]));
const previous={freeWrist:P.freeWrist,freeFrame:P.freeFrame,legHip:P.legHip,pelvisDetail:P.pelvisDetail,addSupport:P.addSupport,prepare:V.weaponRun09.prepareHeld,reach:V.weaponHands.reach,pistolPrepare:P.prepareHeld};
function state(a){return a.groundPose16;}
function live(a){return !!state(a)?.valid;}
function floorWeight(a){const q=state(a);return live(a)?clamp(q.prone+q.side+q.supine,0,1):0;}
function weight(a){return Math.max(floorWeight(a),live(a)?state(a).squat:0);}
function oneHand(a){return !a.weaponBusy07&&!a.weaponDoorUse07&&!!a.player?.prone&&!!state(a)?.armed&&live(a)&&(state(a).crawl??0)>.015;}
function local(a,w){return point(V.animation.inverse(a.root(a.player,a.bike)),w);}
function ground(a,x,z){if(!a.bike)return 0;const p=a.player,key=[a.age,p.x,p.z,p.feet,p.yaw].join("|");let c=a.__groundCache16;if(!c||c.key!==key||c.world!==a.bike.world)c=a.__groundCache16={key,world:a.bike.world,values:new Map()};const k=x.toFixed(4)+","+z.toFixed(4);if(c.values.has(k))return c.values.get(k);const w=point(a.root(p,a.bike),[x,0,z]),h=V.bicycleContact.install(a.bike).ground(w[0],w[2],p.feet+.45)-p.feet;c.values.set(k,h);return h;}
B.update=function(a,p,b,fall,dt){
 const result=old.update(a,p,b,fall,dt),q=a.groundPose16??={prone:0,side:0,supine:0,squat:0,crawl:0,moving:0,phase:0,feet:{},hands:{},support:{}},speed=Math.hypot(p.vx??0,p.vz??0),rate=1-Math.exp(-Math.max(0,dt)*11);
 q.valid=!!p.grounded&&!p.swim.active&&!p.seat&&!p.carried&&!p.tow06&&!p.waterRecover06&&!b?.riding&&!fall;
 q.armed=!!p.ownsLauncher&&!p.holstered&&["rifle","smg","pistol"].includes(a.weaponKind05);
 const mode=q.armed&&a.weaponKind05==="pistol"&&p.prone?(p.pistolFloor08??"prone"):"prone",on=Number(q.valid),moving=smooth(.035,.18,speed),floor=on*Number(p.prone);
 const targets={prone:floor*Number(mode==="prone"),side:floor*Number(mode==="side"),supine:floor*Number(mode==="supine"),squat:on*(1-Number(p.prone))*a.duck*(p.crouchPose16==="kneel"?moving:1),moving};
 for(const[k,to]of Object.entries(targets))q[k]+=(to-q[k])*(["prone","side","supine"].includes(k)?1-Math.exp(-Math.max(0,dt)*4):rate);
 q.crawl+=((q.valid&&!a.weaponBusy07&&!a.weaponDoorUse07?q.prone*moving:0)-q.crawl)*rate;
 q.phase+=dt*2*Math.PI*(p.prone?clamp(.65+speed*.75,.65,1.65):clamp(.8+speed*.60,.8,1.9))*moving;
 const root=a.root(p,b),velocity=[p.vx??0,0,p.vz??0];if(speed>.03)q.move=unit([0,4,8].map(i=>dot(velocity,[root[i],root[i+1],root[i+2]])));q.move??=[0,0,-1];q.speed=speed;
 q.grade=q.valid&&floor>.1?clamp(Math.atan2(ground(a,0,-.28)-ground(a,0,.12),.40),-.30,.30):0;
 q.mode=!q.valid?"inactive":q.crawl>.4?(q.armed?"one-hand-crawl":"crawl"):q.prone>.5?(a.weaponBusy07?"prone-reload":"supported-prone"):q.side>.5?"side":q.supine>.5?"supine":q.squat>.5?(q.moving>.2?"squat-walk":"deep-squat"):p.crouchPose16==="kneel"&&a.duck>.5?"kneel":"standing";
 return result;
};
function rotate(a,b,t){return V.animation.matrix([0,0,0,...V.animation.slerp(V.animation.decompose(a).slice(3,7),V.animation.decompose(b).slice(3,7),clamp(t,0,1)),1,1,1]);}
B.hip=function(a,at){let h=old.hip(a,at);if(!live(a))return h;const q=state(a),base=ground(a,0,.05),bob=.008*q.moving*Math.sin(q.phase*2),squat=[-.009*q.moving*Math.sin(q.phase),base+.34+bob,.12];h=mix(h,squat,q.squat);const f=floorWeight(a);if(f>1e-5)h=mix(h,[0,base+(profile.hip*q.prone+.22*q.side+.17*q.supine)/f,0],f);return h;};
B.upperBody=function(a,hip,initial,mats){
 const prior=old.upperBody(a,hip,initial,mats);if(!live(a)||weight(a)<1e-5)return prior;
 const q=state(a),f=floorWeight(a),w=clamp(f+q.squat,0,1),look=clamp((a.player.pitch??0)-(a.reloadLook06??0)*.5,-.45,.45),yaw=-(a.weaponTorsoYaw06??0)*(a.weaponStance06??0);
 let pp=0,sp=-18*rad,cp=-12*rad+.2*look,roll=0,cyaw=yaw;
 if(f>1e-5){const belly=(q.prone+q.side)/f,back=q.supine/f,t=f/Math.max(.00001,f+q.squat),fp=(-90*belly+90*back)*rad+q.grade,fs=(-86*belly+86*back)*rad+q.grade,fc=((-profile.chest*q.prone-52*q.side)/f+52*back)*rad+look+q.grade;pp+=(fp-pp)*t;sp+=(fs-sp)*t;cp+=(fc-cp)*t;roll=1.22*q.side/f*t;cyaw=yaw;}
 const lean=q.squat>.001?(V.coverPeek12?.angle(a)??0):0,peek=multiply(transform([0,0,0],0,0,-lean),transform([0,0,0],.055*Math.abs(lean)/.56)),frame=(pitch,y=0)=>multiply(transform([0,0,0],0,0,roll),transform([0,0,0],pitch,y)),pelvis=rotate(mats[0],frame(pp),w),spine=rotate(mats[15],multiply(peek,frame(sp,cyaw*.35)),w),chest=rotate(mats[1],multiply(peek,frame(cp,cyaw)),w);
 mats[0]=pelvis.slice();mats[0].set(hip,12);const sa=plus(hip,direction(multiply(peek,pelvis),minus(rest[15],rest[0]))),ca=plus(sa,direction(spine,minus(rest[1],rest[15])));mats[15]=spine.slice();mats[15].set(sa,12);mats[1]=chest.slice();mats[1].set(ca,12);
 const torso=chest.slice();torso.set(minus(ca,direction(chest,minus(rest[1],rest[0]))),12);for(const i of[16,17,18])mats[i]=multiply(torso,transform(minus(rest[i],rest[0])));q.chestPitch=cp;q.pelvisPitch=pp;return{torso,turn:chest};
};
B.headProne=function(a,swim){let n=old.headProne(a,swim);if(!live(a))return n;const q=state(a),f=floorWeight(a),look=clamp((a.player.pitch??0)-(a.reloadLook06??0)*.5,-.45,.45);n+=(12-.2*look/rad-8*a.duck-n)*q.squat;if(f>1e-5)n+=(((profile.chest*q.prone+52*q.side-52*q.supine)/f-(look+q.grade)/rad)-n)*f;return n;};
B.torsoYaw=function(a){const n=old.torsoYaw(a);return live(a)&&floorWeight(a)>.001?(n??.15)+(profile.yaw-(n??.15))*floorWeight(a):n;};
function circle(a,b,u,l){const axis=unit(minus(b,a)),d=clamp(len(minus(b,a)),Math.abs(u-l)+.0001,u+l-.0001),x=(u*u-l*l+d*d)/(2*d);return{axis,center:plus(a,times(axis,x)),radius:Math.sqrt(Math.max(0,u*u-x*x))};}
function supportedPole(a,side,start,end,u,l,height,fallback){
 const c=circle(start,end,u,l),down=[0,-1,0],perp=minus(down,times(c.axis,dot(down,c.axis)));if(len(perp)<1e-7||c.radius<1e-7)return{pole:fallback,reachable:false,height};
 const v=unit(perp),w=unit(cross(c.axis,v)),ratio=(height-c.center[1])/(c.radius*v[1]),cos=clamp(ratio,-1,1),sn=Math.sqrt(Math.max(0,1-cos*cos))*side,pole=plus(times(v,cos),times(w,sn));return{pole,reachable:Math.abs(ratio)<=1,height,predicted:plus(c.center,times(pole,c.radius))};
}
B.elbowPole=function(a,side,s,w,pole){const oldPole=old.elbowPole(a,side,s,w,pole);if(!live(a)||state(a).prone<1e-5)return oldPole;const q=state(a),c=circle(s,w,S.upperArm,S.forearm),height=ground(a,c.center[0],c.center[2])+.055,fit=supportedPole(a,side,s,w,S.upperArm,S.forearm,height,oldPole);q.support[side]=fit;return mix(unit(oldPole),fit.pole,q.prone);};
function sole16(bone,pitch,roll=0){const hull=typeof NajinNativeHulls05!=="undefined"?NajinNativeHulls05.groups.find(x=>x.bone===bone):null;if(!hull)return S.ankleOffset;const m=transform([0,0,0],pitch,0,roll);let low=Infinity;for(const p of hull.points)low=Math.min(low,direction(m,p)[1]);return -low+.0003;}
function walkingFoot(a,side){
 const q=state(a),p=a.player,key=[a.age,p.x,p.feet,p.z,q.phase].join("|");let c=q.feet[side]??={};if(c.key===key)return c.value;
 const root=a.root(p,a.bike),u=((q.phase/(2*Math.PI)+(side>0?.5:0))%1+1)%1,duty=.57,stance=u<duty,t=stance?u/duty:(u-duty)/(1-duty),cadence=clamp(.8+q.speed*.60,.8,1.9),lead=clamp(q.speed*duty/cadence*.5,.035,.22),at=[side*.14,0,-.10],front=plus(at,times(q.move,lead)),frontW=point(root,front);
 if(q.moving<.05){c.anchor=null;c.last=false;c.value={at:[at[0],ground(a,at[0],at[2])+V.weaponStance07.sole(side<0?19:20,0),at[2]],pitch:0};c.key=key;return c.value;}
 if(!c.anchor||stance&&!c.last)c.anchor=frontW;
 let w=c.anchor.slice();if(!stance){const v=t*t*(3-2*t);w=mix(w,frontW,v);}
 let xz=local(a,w),pitch=!stance?.10*Math.sin(Math.PI*t):0,lift=!stance?.045*Math.sin(Math.PI*t):0;xz[1]=ground(a,xz[0],xz[2])+V.weaponStance07.sole(side<0?19:20,pitch)+lift;
 c.last=stance;c.key=key;c.value={at:xz,pitch};return c.value;
}
B.leg=function(a,side,at,pitch){let out=old.leg(a,side,at,pitch);if(!live(a))return out;const q=state(a);if(q.squat>1e-5){const f=walkingFoot(a,side);out={at:mix(out.at,f.at,q.squat),pitch:out.pitch+(f.pitch-out.pitch)*q.squat,roll:(out.roll??0)*(1-q.squat)};}
 if(q.prone>1e-5){const phase=q.phase+(side>0?Math.PI:0),pull=Math.max(0,Math.sin(phase))*q.crawl,x=side*(.16+.07*pull),z=.56-.13*pull,fp=-.30+.10*pull,fr=side*.65,target=[x,ground(a,x,z)+sole16(side<0?19:20,fp,fr)+.018*pull,z];out={at:mix(out.at,target,q.prone),pitch:out.pitch+(fp-out.pitch)*q.prone,roll:(out.roll??0)+(fr-(out.roll??0))*q.prone};}return out;};
B.kneePole=function(a,side,h,ankle,pole){let out=old.kneePole(a,side,h,ankle,pole);if(!live(a))return out;const q=state(a);out=mix(out,[side*.42,.12,-1],q.squat);if(q.prone>1e-5){const c=circle(h,ankle,S.thigh,S.shin),fit=supportedPole(a,side,h,ankle,S.thigh,S.shin,ground(a,c.center[0],c.center[2])+.070,out);out=mix(out,fit.pole,q.prone);}return out;};
P.legHip=function(a,side,hip,pelvis){return weight(a)>1e-5?plus(hip,direction(pelvis,minus(rest[side<0?7:9],rest[0]))):previous.legHip(a,side,hip,pelvis);};
P.pelvisDetail=function(a,mats){previous.pelvisDetail(a,mats);if(floorWeight(a)>1e-5)mats[31]=multiply(mats[0],transform(minus(rest[31],rest[0])));};
function supportWrist(a,side){
 const q=state(a),p=a.player,key=[a.age,p.x,p.z,p.feet,q.phase].join("|");let c=q.hands[side]??={};if(c.key===key)return c.at;
 const root=a.root(p,a.bike),u=((q.phase/(2*Math.PI)+(!q.armed&&side>0?.5:0))%1+1)%1,stance=u<.60,t=stance?u/.60:(u-.60)/.40,lead=clamp(q.speed*.14,.035,.12),front=[side*.16,0,-.34-lead],frontW=point(root,front);
 if(!c.anchor||stance&&!c.last||q.crawl<.05)c.anchor=frontW;
 let world=c.anchor.slice();if(!stance)world=mix(world,frontW,t*t*(3-2*t));const at=local(a,world);at[1]=ground(a,at[0],at[2])+.020+(!stance?.060*Math.sin(Math.PI*t)*q.crawl:0);c.last=stance;c.key=key;c.at=at;c.stance=stance;return at;
}
function released(a,side){const q=state(a);return live(a)&&q.prone>.001&&(!q.armed||side===-1&&oneHand(a));}
P.freeWrist=function(a,side,wrist,torso,mats){const prior=previous.freeWrist(a,side,wrist,torso,mats);if(!released(a,side))return prior;const q=state(a),from=q.releaseFrame&&q.armed?local(a,point(q.releaseFrame,[0,0,0])):prior,t=q.armed?smooth(.015,.85,q.crawl):q.prone;return mix(from,supportWrist(a,side),t);};
P.freeFrame=function(a,root,side,wrist,normal){const prior=previous.freeFrame(a,root,side,wrist,normal);if(!released(a,side))return prior;const q=state(a),target=V.weaponHands.pose(root,{canonical:true,anchors:{palm:[0,0,0]}},side,wrist,[0,0,-1],[0,1,0]),t=q.armed?smooth(.015,.85,q.crawl):q.prone,from=q.armed&&q.releaseFrame?q.releaseFrame:prior,m=V.weaponActions06?.blendFrames?V.weaponActions06.blendFrames(from,target,t,side):target;m.set(point(root,wrist),12);return m;};
V.weaponRun09.prepareHeld=function(a,held,cam){previous.prepare(a,held,cam);if(!live(a))return;const q=state(a),left=held.opaque.find(x=>x.palette&&x.handSide===-1);if(left)q.releaseFrame=multiply(cam.toWorld,left.matrix??transform([0,0,0]));if(oneHand(a)){held.opaque=held.opaque.filter(x=>x.handSide!==-1);if(a.weaponWrists)delete a.weaponWrists[-1];if(a.weaponFrames06)delete a.weaponFrames06[-1];}};
function flatPalm(h){const free=V.handActing06.palette(h,.02),matrices=free.matrices.slice(),joints=free.joints.map(x=>({...x,angles:x.angles.slice()})),pads=free.pads.map(x=>x.slice());for(let i=0;i<4;i++){const a=[...V.handContact06.jointLimits(h.digits[i],i).lo.slice(0,3),[.025,0,-.015,-.035][i]],fit=V.handContact06.chain(h.digits[i],a);fit.mats.forEach((m,j)=>matrices.set(m,(1+i*3+j)*16));pads[i]=fit.tip;joints[i]={angles:a.slice(0,3),spread:a[3],abduction:0};}return{matrices,pads,joints};}
V.weaponHands.reach=function(out,h,m,grip,options={}){const a=V.activeNajin,yes=a&&h===a.hand&&released(a,options.side??-1),start=out.length,result=previous.reach(out,h,m,grip,options);if(yes){const q=state(a);q.flatPalm??=flatPalm(h);const source=V.handContact06.steady(h,-1,0)??V.handActing06.palette(h,.66),t=q.armed?smooth(.015,.85,q.crawl):q.prone,skin=V.handContact06.blendPalette(h,source,q.flatPalm,t);for(const part of out.slice(start))if(part.palette)part.palette=skin.matrices;}return result;};
// The support palm approaches the opposite side of the primary hand.
function placePistolSupport(a,held){if(a.weaponKind05!=="pistol"||a.weaponBusy07||a.weaponMoveBlocked10||a.weaponDoorUse07)return;const right=held.opaque.find(x=>x.palette&&x.handSide===1);if(!right)return;for(const left of held.opaque.filter(x=>x.palette&&x.handSide===-1)){if(left.supportPalm16)continue;const at=plus(point(right.matrix,a.hand.anchors.palm),direction(right.matrix,[.005,.066,-.010]));left.matrix=left.matrix.slice();left.matrix.set(minus(at,direction(left.matrix,a.hand.anchors.palm)),12);left.supportPalm16=true;}}
P.addSupport=function(a,held){previous.addSupport(a,held);placePistolSupport(a,held);};
P.prepareHeld=function(a,held,view){previous.pistolPrepare(a,held,view);placePistolSupport(a,held);};
B.aim=function(a,value){return old.aim(a,value)*(1-(oneHand(a)?state(a).crawl:0));};
B.adjustWeapon=function(a,m,kind,cam){
 old.adjustWeapon(a,m,kind,cam);if(!live(a)||!cam||!state(a).armed||floorWeight(a)<.001)return;
 const q=state(a),root=a.root(a.player,a.bike),invRoot=V.animation.inverse(root),body=multiply(invRoot,multiply(cam.toWorld,m)),f=floorWeight(a),scale=Math.hypot(m[0],m[1],m[2]);
 const carry=oneHand(a)?q.crawl:q.prone*(1-smooth(.15,.65,a.weaponAim05??0))*Number(!a.weaponBusy07);if(carry>.001){const target=transform([0,0,0],clamp(a.player.pitch??0,-.20,.30),0,0,scale),anchor=kind==="rifle"?[.044,-.157,.058+.028/scale]:kind==="pistol"?[.044,-.138,.058]:[.044,-.172,.063],h={...a.hand,weaponGrip05:true},wrist=V.weaponHands.pose(target,h,1,anchor),shoulder=local(a,a.shoulderWorld(1)),wanted=plus(shoulder,[.025,.020,-.14]);target.set(minus(wanted,point(wrist,[0,0,0])),12);const A=V.animation.decompose(body),C=V.animation.decompose(target),t=carry;body.set(V.animation.matrix([...mix(A.slice(0,3),C.slice(0,3),t),...V.animation.slerp(A.slice(3,7),C.slice(3,7),t),...A.slice(7,10)]));}
 if(f>.01&&a.weaponBusy07){const minimum=ground(a,body[12],body[14])+.245;body[13]=Math.max(body[13],minimum);q.minimumWeaponHeight=minimum;}
 m.set(multiply(V.animation.inverse(cam.toWorld),multiply(root,body)));
};
function sightSupport(a,value,constraints,radius,cam,matrix,kind){
 const q=state(a);if(q.prone<.98||oneHand(a)||a.weaponBusy07||(a.weaponAim05??0)<.55||constraints.length<2)return value;
 const inv=V.animation.inverse(a.root(a.player,a.bike)),camToBody=multiply(inv,cam.toWorld),sight=V.weaponView06?.sights?.[kind],rear=sight&&matrix?point(matrix,sight.rear)[2]+value[2]-matrix[14]:-1;
 const supportHeight=ground(a,0,-.50)+.055;
 const shoulderCam=side=>point(V.animation.inverse(cam.toWorld),a.shoulderWorld(side)),ends=constraints.map(c=>({c,s:point(inv,a.shoulderWorld(c.side)),offset:minus(shoulderCam(c.side),c.center)}));
 const assess=dz=>{const t=plus(value,[0,0,dz]);let error=Math.max(0,rear+dz+.038);for(const {c,s,offset} of ends){const w=point(camToBody,plus(offset,t)),d=len(minus(w,s));error=Math.max(error,d-radius);const fit=circle(s,w,S.upperArm,S.forearm),ry=fit.radius*Math.sqrt(Math.max(0,1-fit.axis[1]*fit.axis[1])),height=supportHeight;error=Math.max(error,fit.center[1]-ry-height,height-fit.center[1]-ry);}return{t,error,score:Math.max(0,error)+Math.abs(dz)*.002};};
 let best=assess(0);for(let dz=-.14;dz<=.1401;dz+=.005){const c=assess(dz);if(c.score<best.score)best=c;}const z=best.t[2]-value[2];for(let dz=z-.005;dz<=z+.0051;dz+=.001){const c=assess(dz);if(c.score<best.score)best=c;}q.aimSupportError=best.error;return best.error<.006?best.t:value;
}
function projectWeapon(a,value,constraints,radius,cam,matrix,kind){if(!live(a)||floorWeight(a)<.01)return value;if(!a.weaponBusy07)return sightSupport(a,value,constraints,radius,cam,matrix,kind);const q=state(a),root=a.root(a.player,a.bike),camLocal=local(a,cam.at),up=unit(direction(V.animation.inverse(cam.toWorld),direction(root,[0,1,0]))),minimum=(q.minimumWeaponHeight??.245)-camLocal[1],corrections=Array.from({length:constraints.length+1},()=>[0,0,0]);let out=value.slice();
 for(let pass=0;pass<36;pass++)for(let i=0;i<corrections.length;i++){const y=plus(out,corrections[i]);let projected;if(i===0)projected=plus(y,times(up,Math.max(0,minimum-dot(up,y))));else{const c=constraints[i-1],d=minus(y,c.center),L=len(d);projected=L>radius?plus(c.center,times(d,radius/L)):y;}corrections[i]=minus(y,projected);out=projected;}
 const error=Math.max(0,minimum-dot(up,out),...constraints.map(c=>len(minus(out,c.center))-radius));q.reloadReachError=error;return error<.002?out:value;}
function neckAt(a,torso,mats){if(!live(a)||state(a).prone<.001||a.weaponKind05==="pistol")return null;const frame=multiply(mats[1],transform([0,0,0],.75*state(a).prone*smooth(.55,.95,a.weaponAim05??0)));return point(frame,minus(rest[16],rest[1]));}
V.ground16={neckAt,profile,weight,proneWeight:floorWeight,oneHand,ground,projectWeapon,state,supportWrist,flatPalm,source:"User prone, crawl, squat and pistol grip references",elbowClearance:.055};
})();