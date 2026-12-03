"use strict";
(()=>{
const V=Valley,B=V.weaponStance07,R=ValleyNajinRecipe,S=R.skeleton,rest=R.rig.map(j=>j.at);
const{point,direction,transform,multiply,plus,minus,times,unit,dot,cross,clamp,smooth}=V,lerp=(a,b,t)=>a+(b-a)*t,blend=(a,b,t)=>a.map((v,i)=>lerp(v,b[i],t)),length=v=>Math.hypot(...v);
const base={upper:B.upperBody,adjust:B.adjustWeapon,elbow:B.elbowPole},soleCache=new Map();
function land(a,p=a.player,b=a.bike){return !!p&&p.grounded&&!p.prone&&!p.swim.active&&!p.seat&&!p.tow06&&!p.waterRecover06&&!b?.riding&&!a.motion14?.fall&&p.eyeHeight>=1.3&&a.prone<.1&&a.duck<.1&&a.seat<.1;}
function active(a){return land(a)&&(a.motion14?.amount??0)>.001;}
function ground(a,x,z){const p=a.player,b=a.bike,w=point(a.root(p,b),[x,0,z]);return b?V.bicycleContact.install(b).ground(w[0],w[2],p.feet+.85)-p.feet:0;}
function update(a,p,b,fall,dt){
 const q=a.motion14??={amount:0,slope:0,wet:0,elapsed:1};q.fall=!!fall;const speed=Math.hypot(p.vx??0,p.vz??0),ok=land(a,p,b),rate=1-Math.exp(-Math.max(0,dt)*9);
 q.amount+=(Number(ok)*smooth(.035,.30,speed)-q.amount)*rate;
 const root=a.root(p,b),velocity=[p.vx??0,0,p.vz??0];if(speed>.05)q.move=unit([0,4,8].map(i=>dot(velocity,[root[i],root[i+1],root[i+2]])));q.move??=[0,0,-1];q.elapsed+=Math.max(0,dt);
 if(ok&&b&&speed>.05&&(q.elapsed>.10||q.world!==b?.world)){
  const f=unit(velocity),contact=V.bicycleContact.install(b),A=contact.ground(p.x+f[0]*.40,p.z+f[2]*.40,p.feet+.85),C=contact.ground(p.x-f[0]*.40,p.z-f[2]*.40,p.feet+.85);
  q.targetSlope=Number.isFinite(A)&&Number.isFinite(C)?clamp(Math.atan2(A-C,.80),-.55,.55):0;q.elapsed=0;q.world=b?.world;
 }else if(!ok||speed<.05)q.targetSlope=0;
 q.slope+=((q.targetSlope??0)-q.slope)*rate;q.up=smooth(.025,.35,Math.max(0,q.slope))*q.amount;q.down=smooth(.025,.35,Math.max(0,-q.slope))*q.amount;
 const surface=V.world?.waterLevel?.(p.x,p.z),depth=Number.isFinite(surface)?surface-p.feet:0,waterOK=!b?.riding&&!p.seat&&!p.tow06&&!p.waterRecover06&&!p.carried&&!p.prone&&!fall&&!p.swim.diving&&(p.swim.depth??0)<.20;
 q.depth=depth;q.surface=surface;q.wet+=(Number(waterOK)*smooth(.025,.48,depth)-q.wet)*rate;
 q.mode=p.swim.active?"swimming":q.wet>.15?"wading":q.down>.15?"downhill":q.up>.15?"uphill":speed>3.2?"run":speed>.10?"walk":"standing";
}
function gait(a,original){
 if(!active(a))return original;const q=a.motion14,speed=Math.hypot(a.player.vx??0,a.player.vz??0),run=smooth(2.65,4.8,speed),walkStride=Math.min(.32,speed*.20),stride=lerp(walkStride,.27,run)*(1+.12*q.up-.28*q.down),duty=clamp(lerp(.5-.04*smooth(1.6,2.8,speed),.18,run)+.055*q.down,.16,.55),bias=lerp(-.10,-.07,run)*smooth(.05,.6,speed)*Math.max(0,-q.move[2])+.10*q.up+.045*q.down;
 return{run:lerp(original.run,run,q.amount),stride:lerp(original.stride,stride,q.amount),duty:lerp(original.duty,duty,q.amount),bias:bias*q.amount};
}
function keys(t,rows){for(let i=1;i<rows.length;i++)if(t<=rows[i][0]){const[a,x]=rows[i-1],[b,y]=rows[i],u=clamp((t-a)/(b-a),0,1);return lerp(x,y,u*u*(3-2*u));}return rows.at(-1)[1];}
function foot(a,phase,gait,original){
 if(!active(a))return original;const{run,duty,stride}=gait,u=((phase%(2*Math.PI))+2*Math.PI)%(2*Math.PI),span=2*Math.PI*duty,stance=u<=span,t=stance?u/span:(u-span)/(2*Math.PI-span),q=a.motion14;
 const x=stance?1-2*t:keys(t,[[0,-1],[.23,-.86],[.55,-.08],[.82,.80],[1,1]]),height=lerp(.065,.335,run)+.045*q.up;
 const lift=stance?0:height*keys(t,[[0,0],[.23,1],[.48,.72],[.78,.22],[1,0]]),pitch=stance?lerp(.30,.12,run)*(1-smooth(0,.22,t))-lerp(.60,.72,run)*smooth(.58,1,t):keys(t,[[0,-lerp(.60,.72,run)],[.28,-.85],[.68,-.12],[1,lerp(.30,.12,run)]]);
 return{u,stance,t,x:x+(gait.bias??0)/Math.max(.001,stride),lift,pitch:pitch*(-q.move[2])};
}
function sole(bone,pitch){const k=bone+":"+pitch.toFixed(3);if(soleCache.has(k))return soleCache.get(k);const h=typeof NajinNativeHulls05!=="undefined"?NajinNativeHulls05.groups.find(x=>x.bone===bone):null,m=transform([0,0,0],pitch),y=h?-Math.min(...h.points.map(p=>direction(m,p)[1])):S.ankleOffset;if(soleCache.size>320)soleCache.clear();soleCache.set(k,y);return y;}
function hip(a,p,b,old,feet,gait){
 const q=a.motion14;if(!active(a))return old;const move=q.move,at=plus(old,times(move,-.055*q.down)),L=S.thigh+S.shin-.0015-.020*q.down;
 const bound=(ankle,side)=>{const h=plus(at,minus(rest[side<0?7:9],rest[0])),d=(ankle[0]-h[0])**2+(ankle[2]-h[2])**2;return ankle[1]+Math.sqrt(Math.max(.025,L*L-d));},support=[-1,1].filter(s=>feet[s].stance),half=((a.phase%Math.PI)+Math.PI)%Math.PI,span=2*Math.PI*gait.duty;
 let desired=S.hipHeight+.010*gait.run-.045*q.down,ceiling=Infinity;
 if(support.length){for(const s of support){ceiling=Math.min(ceiling,bound(feet[s].ankle,s));desired=Math.min(desired,S.hipHeight+.010*gait.run-(.010+.022*gait.run+.030*q.down)*Math.sin(Math.PI*feet[s].t)**2);}}
 else if(span<Math.PI){
  const t=clamp((half-span)/(Math.PI-span),0,1),next=((a.phase%(2*Math.PI)+2*Math.PI)%(2*Math.PI))<Math.PI?1:-1,current=-next,endpoint=(side,front)=>{const fi=side<0?19:20,pitch=(front?lerp(.30,.12,gait.run):-lerp(.60,.72,gait.run))*(-move[2]),xz=plus(rest[fi],times(move,(front?gait.stride:-gait.stride)+(gait.bias??0)));xz[1]=ground(a,xz[0],xz[2])+sole(fi,pitch);return bound(xz,side);};
  const start=Math.min(S.hipHeight+.010*gait.run,endpoint(current,false)),end=Math.min(S.hipHeight+.010*gait.run,endpoint(next,true));
  desired=lerp(start,end,t)+.055*gait.run*(1-.65*q.down)*Math.sin(Math.PI*t);
 }
 desired=Math.min(desired,ceiling);const key=[a.age,p.x,p.feet,p.z,a.phase,gait.stride,gait.bias].join("|");
 if(q.hipKey!==key){const previous=q.hipY??desired;q.hipY=Math.min(ceiling,previous+(desired-previous)*(1-Math.exp(-Math.max(0,a.dt??.016)*24)));q.hipKey=key;}
 at[1]=q.hipY;return at;
}
function freeWrist(a,side,old,shoulder,travel){if(!active(a))return old;const q=a.motion14,run=gait(a,{run:0,stride:0,duty:.5}).run,swing=-Math.cos(a.phase+(side<0?0:Math.PI)),amp=lerp(.17,.18,run)*travel,target=plus(shoulder,plus([side*.025,lerp(-.29,-.17+.045*swing,run),.010],times(q.move,amp*swing)));return blend(old,target,q.amount);}
B.elbowPole=function(a,side,s,w,pole){const old=base.elbow(a,side,s,w,pole);return active(a)&&!a.weaponWrists?.[side]?blend(old,[side*.40,-.75,.20],a.motion14.amount):old;};
function rotation(axis,angle){const[x,y,z]=unit(axis),c=Math.cos(angle),s=Math.sin(angle),t=1-c;return new Float32Array([t*x*x+c,t*x*y+s*z,t*x*z-s*y,0,t*x*y-s*z,t*y*y+c,t*y*z+s*x,0,t*x*z+s*y,t*y*z-s*x,t*z*z+c,0,0,0,0,1]);}
B.upperBody=function(a,hip,initial,mats){
 const prior=base.upper(a,hip,initial,mats),q=a.motion14;if(q)q.delta=transform([0,0,0]);if(!active(a)||q.up+q.down<1e-5)return prior;
 const oldTurn=prior?.turn??initial,up=direction(oldTurn,[0,1,0]),current=Math.atan2(dot(up,q.move),up[1]),wanted=current+.32*q.up+(-.25-current)*q.down,rot=rotation(cross([0,1,0],q.move),wanted-current),turn=multiply(rot,oldTurn),torso=prior?.torso??multiply(transform(hip),initial),delta=multiply(multiply(transform(hip),rot),transform(times(hip,-1)));
 for(const i of[15,1,16,17,18])mats[i]=multiply(delta,mats[i]);q.delta=delta;q.lean=wanted;
 if(a.coverPeek12)a.coverPeek12.delta=multiply(delta,a.coverPeek12.delta??transform([0,0,0]));
 return{torso:multiply(delta,torso),turn};
};
function head(a,root,turn,mats){const q=a.motion14;if(!active(a)||q.up+q.down<1e-5||Math.abs(V.coverPeek12?.angle(a)??0)>1e-6)return;
 const desired=multiply(V.animation.inverse(q.delta),mats[2]),look=V.neck06.angles(multiply(V.animation.inverse(turn),desired)),neckAt=Array.from(mats[16].slice(12,15)),offset=minus(rest[2],rest[16]),fit=V.neck06.frame(turn,neckAt,offset,look);let neck=fit.neck;
 if(a.weaponKind05==="rifle"){neck=multiply(neck,transform([0,0,0],.34*(a.weaponAim05??0)));neck.set(neckAt,12);}mats[16]=neck;mats[2]=fit.head;mats[2].set(point(neck,offset),12);a.neckAngles06=fit.angles;
}
function carrying(a){const p=a.player;return !!p?.ownsLauncher&&!p.holstered&&!p.carried&&!p.seat&&!p.tow06&&!p.waterRecover06&&!a.bike?.riding&&!a.motion14?.fall&&!a.weaponBusy07&&!a.weaponMoveBlocked10&&!a.weaponDoorUse07&&!p.prone;}
function waterCarry(a){return carrying(a)&&!a.player.swim.diving&&(a.player.swim.depth??0)<.20?(a.motion14?.wet??0)*(1-smooth(.1,.80,a.weaponAim05??0)):0;}
function compact(a){return carrying(a)&&!a.weaponShooting10?(a.motion14?.down??0)*(1-smooth(.10,.80,a.weaponAim05??0)):0;}
B.adjustWeapon=function(a,m,kind,cam){
 base.adjust(a,m,kind,cam);if(!cam||!carrying(a)||!["rifle","smg","pistol"].includes(kind))return;
 const q=a.motion14;if(!q)return;const wet=waterCarry(a),down=compact(a),up=q.up*(1-smooth(.10,.8,a.weaponAim05??0))*Number(!a.weaponShooting10),w=Math.max(wet,down);if(w<1e-5&&up<1e-5)return;
 const root=a.root(a.player,a.bike),body=multiply(V.animation.inverse(root),multiply(cam.toWorld,m)),scale=Math.hypot(m[0],m[1],m[2]),anchor=kind==="rifle"?[.044,-.157,.058+.028/scale]:kind==="pistol"?[.044,-.138,.058]:[.044,-.172,.063],palm=V.weaponAnchor05(m,anchor,1),pivot=point(body,palm);
 if(w>1e-5){const from=V.animation.decompose(body),s=point(V.animation.inverse(root),a.shoulderWorld(1)),water=wet>down,surface=Number(a.player.swim.active)*smooth(.32,.65,q.depth),target=water?[s[0]+.015,Math.max(s[1]+.015+.025*wet,q.depth+.23),s[2]-.095]:plus(s,[-.030,-.145,-.080]),rot=V.animation.decompose(transform([0,0,0],water?.25:.10,water?.20:.52,water?-.06+(kind==="smg"?1.31*surface:0):-.10)).slice(3,7),next=V.animation.matrix([0,0,0,...V.animation.slerp(from.slice(3,7),rot,clamp(w,0,1)),...from.slice(7,10)]);next.set(minus(blend(pivot,target,w),direction(next,palm)),12);body.set(next);}
 else{const rot=transform([0,0,0],-.10*up),next=multiply(rot,body);next.set(plus(plus(pivot,direction(rot,minus(Array.from(body.slice(12,15)),pivot))),[0,-.035*up,0]),12);body.set(next);}
 m.set(multiply(V.animation.inverse(cam.toWorld),multiply(root,body)));a.terrainWeapon14={kind,wet,down,up};
};
V.locomotion14={update,active,gait,foot,hip,freeWrist,head,compact,waterCarry,ground,sole};
})();
