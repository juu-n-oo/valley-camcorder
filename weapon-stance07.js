"use strict";
(()=>{
const V=Valley,R=ValleyNajinRecipe,S=R.skeleton,rest=R.rig.map(j=>j.at),{plus,minus,times,unit,dot,cross,point,direction,transform,multiply,clamp,smooth}=V;
const lerp=(a,b,t)=>a.map((x,i)=>x+(b[i]-x)*t),length=v=>Math.hypot(...v),soleCache=new Map();
function sole(bone,pitch){const key=bone+":"+pitch;if(soleCache.has(key))return soleCache.get(key);let low=-S.ankleOffset;const hull=typeof NajinNativeHulls05!=="undefined"?NajinNativeHulls05.groups.find(g=>g.bone===bone):null;if(hull){const m=transform([0,0,0],pitch);low=0;for(const q of hull.points)low=Math.min(low,direction(m,q)[1]);}const h=-low+.0003;soleCache.set(key,h);return h;}
function longGun(kind){return kind==="rifle"||kind==="smg";}
function update(a,p,b,fall,dt){const q=a.weaponPose07??={standing:0,kneel:0,prone:0,door:0,elbowSupport:{}};q.kind=a.weaponKind05;q.active=longGun(q.kind)&&!!p.ownsLauncher&&!p.holstered&&!p.carried&&!p.swim.active&&!p.seat&&!b?.riding&&!fall;
 const speed=Math.hypot(p.vx??0,p.vz??0),still=1-smooth(.025,.11,speed),aim=smooth(.55,.95,a.weaponAim05??0),clear=Number(!a.weaponBusy07),active=Number(q.active),rate=1-Math.exp(-Math.max(0,dt)*11);
 const targets={standing:active*still*(1-a.duck)*(1-a.prone),kneel:active*still*aim*clear*a.duck*(1-a.prone),prone:active*still*aim*clear*a.prone,door:active*Number(!!a.weaponDoorUse07)};
 for(const name of Object.keys(targets))q[name]+=(targets[name]-q[name])*rate;q.stationary=still;q.aim=aim;
 q.mode=q.door>.08?"door-retention":q.prone>.5?"supported-prone":q.kneel>.5?"one-knee-aim":q.active?"long-gun-ready":"inactive";return q;
}
function floor(a,x,z){const p=a.player,b=a.bike;if(!p?.grounded||!b||!V.bicycleContact)return 0;
 const key=[p.x,p.feet,p.z,p.yaw].join("|");let c=a.__stanceGround07;if(!c||c.key!==key||c.world!==b.world)c=a.__stanceGround07={key,world:b.world,values:new Map()};const k=x.toFixed(5)+":"+z.toFixed(5);if(c.values.has(k))return c.values.get(k);
 const root=a.root(p,b),at=point(root,[x,0,z]),value=V.bicycleContact.install(b).ground(at[0],at[2],p.feet+.35)-p.feet;if(c.values.size>24)c.values.clear();c.values.set(k,value);return value;
}
function kneeling(a){const knee=[rest[9][0],floor(a,rest[9][0],.025)+.070,.025],pitch=-.92,ax=.12,ay=floor(a,ax,.30)+sole(20,pitch),dz=Math.sqrt(Math.max(.001,S.shin*S.shin-(ay-knee[1])**2-(ax-knee[0])**2));
 const ankle=[ax,ay,knee[2]+dz],hip=[0,knee[1]+Math.sqrt(S.thigh*S.thigh-.030*.030),.055],front=[-.12,floor(a,-.12,-.285)+sole(19,0),-.285];return{hip,knee,right:ankle,left:front,pitch};
}
function hip(a,at){const q=a.weaponPose07;if(!q?.active&&Math.max(q?.standing??0,q?.kneel??0,q?.prone??0)<1e-5)return at;let h=lerp(at,[at[0],at[1]-.025,at[2]-.018],q.standing);if(q.kneel>1e-5)h=lerp(h,kneeling(a).hip,q.kneel);return lerp(h,[0,.135,0],q.prone);}
function walkingFoot(a,side,at){const q=a.weaponPose07;if(!q||q.standing<1e-5)return at;return plus(at,times([side*.032,0,side<0?-.095:.085],q.standing));}
function leg(a,side,at,pitch){const q=a.weaponPose07;if(!q)return{at,pitch};let out=at,p=pitch;if(q.kneel>1e-5){const k=kneeling(a);out=lerp(out,side<0?k.left:k.right,q.kneel);p+=(side<0?0:k.pitch-p)*q.kneel;}if(q.prone>1e-5){const fp=-1.30,target=[side*.16,floor(a,side*.16,.55)+sole(side<0?19:20,fp),.55];out=lerp(out,target,q.prone);p+=(fp-p)*q.prone;}return{at:out,pitch:p};}
function circle(a,b,u,l){const axis=unit(minus(b,a)),d=clamp(length(minus(b,a)),Math.abs(u-l)+.0001,u+l-.0001),x=(u*u-l*l+d*d)/(2*d);return{axis,center:plus(a,times(axis,x)),radius:Math.sqrt(Math.max(0,u*u-x*x))};}
function kneePole(a,side,h,ankle,base){const q=a.weaponPose07;if(!q)return base;let out=base;if(side>0&&q.kneel>1e-5){const c=circle(h,ankle,S.thigh,S.shin);out=lerp(unit(out),unit(minus(kneeling(a).knee,c.center)),q.kneel);}if(q.prone>1e-5)out=lerp(out,[side*.4,-1,.04],q.prone);return out;}
function elbowPole(a,side,shoulder,wrist,base){const q=a.weaponPose07;if(!q)return base;let out=lerp(base,lerp([side*.42,-.70,.18],[side*.85,-.42,.18],q.aim),clamp(q.standing+q.kneel,0,1)*(.65+.35*q.aim));if(q.prone<=1e-5)return out;
 const c=circle(shoulder,wrist,S.upperArm,S.forearm),down=[0,-1,0],perp=minus(down,times(c.axis,dot(down,c.axis)));if(length(perp)<1e-6||c.radius<1e-6)return out;
 const v=unit(perp),w=unit(cross(c.axis,v)),ground=floor(a,c.center[0],c.center[2])+.065,cos=clamp((ground-c.center[1])/(c.radius*v[1]),-1,1),sn=Math.sqrt(Math.max(0,1-cos*cos))*side,pole=plus(times(v,cos),times(w,sn));q.elbowSupport[side]={floor:ground,reachable:Math.abs((ground-c.center[1])/(c.radius*v[1]))<=1};return lerp(unit(out),pole,q.prone);
}
function torsoPitch(a){const q=a.weaponPose07;return q?-.045*q.standing+.13*q.kneel:0;}
function rotationBlend(a,b,t){const qa=V.animation.decompose(a).slice(3,7),qb=V.animation.decompose(b).slice(3,7);return V.animation.matrix([0,0,0,...V.animation.slerp(qa,qb,t),1,1,1]);}
function upperBody(a,hip,base,mats){const w=a.weaponPose07?.prone??0;if(w<1e-5)return null;const yaw=-(a.weaponTorsoYaw06??0)*(a.weaponStance06??0),pelvis=rotationBlend(base,transform([0,0,0],-Math.PI/2),w),spine=rotationBlend(base,transform([0,0,0],-78*Math.PI/180,yaw*.35),w),chest=rotationBlend(base,transform([0,0,0],-20*Math.PI/180,yaw),w),spineAt=plus(hip,direction(pelvis,minus(rest[15],rest[0]))),chestAt=plus(spineAt,direction(spine,minus(rest[1],rest[15])));mats[15]=spine.slice();mats[15].set(spineAt,12);mats[1]=chest.slice();mats[1].set(chestAt,12);const torso=chest.slice();torso.set(minus(chestAt,direction(chest,minus(rest[1],rest[0]))),12);for(const i of[16,17,18])mats[i]=multiply(torso,transform(minus(rest[i],rest[0])));return{torso,turn:chest};}
function headProne(a,swimming){const base=(swimming?90:72)*(a.prone??0);return base-52*(a.weaponPose07?.prone??0);}
function torsoYaw(a){const q=a.weaponPose07;if(!q?.active)return null;const normal=q.kind==="rifle"?.65+.38*smooth(.2,.995,a.weaponAim05??0):.55+.20*(a.weaponAim05??0);const supported=normal*(1-.86*q.prone);return supported+(.38-supported)*q.door;}
function clavicle(a,value){return value*(1-.5*(a.weaponPose07?.prone??0));}
function adjustWeapon(a,m,kind){const q=a.weaponPose07;if(!longGun(kind)||!q||q.door<1e-6)return;const w=q.door,t=transform([.035*w,-.055*w,.025*w],.05*w,-.10*w,-.06*w);m.set(multiply(t,m));}
function aim(a,value){return value*(1-(a.weaponPose07?.door??0));}
function doorBusy(hands,a){return !!hands?.action?.longGun07||(a?.weaponPose07?.door??0)>.08;}
function canUseDoor(a,item,cam,hand){if(!a?.canonical||item?.kind!=="door"||!item.grip)return false;const face=V.lodging.gripSide(item,cam.at),g=V.lodging.gripPose(item,face),x=unit(plus(times(g.normal,-1),times(g.up,-.10))),z=times(unit(cross(x,g.up)),-1),y=cross(times(z,-1),x),m=new Float32Array([...x,0,...y,0,...z,0,0,0,0,1]);m.set(minus(g.at,direction(m,hand.anchors.palm)),12);const wrist=point(m,[0,0,0]);return length(minus(wrist,a.shoulderWorld(-1)))<=S.upperArm+S.forearm-.030;}
V.weaponStance07={update,longGun,hip,walkingFoot,leg,kneePole,elbowPole,torsoPitch,upperBody,headProne,torsoYaw,clavicle,adjustWeapon,aim,doorBusy,canUseDoor,sole,kneeling};
})();