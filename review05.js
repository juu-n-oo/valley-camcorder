if(new URLSearchParams(location.search).has("bicycleReview")||new URLSearchParams(location.search).has("rev05QA")){"use strict";
(()=>{
const V=Valley,M=V.bicycleRev04,views={quarter:{at:[1.9,1.50,2.6],focus:[0,.83,0]},front:{at:[0,1.05,3.1],focus:[0,.85,0]},left:{at:[2.85,1.03,0],focus:[0,.86,0]},right:{at:[-2.85,1.03,0],focus:[0,.86,0]},rear:{at:[-.7,1.4,-2.9],focus:[0,.86,0]},hands:{at:[.5,1.17,.05],focus:[0,.94,.26],fov:40},chain:{at:[-.48,.40,-.11],focus:[-.04,.27,-.26],fov:42}};
window.BikeExteriorView="quarter";
const nav=document.createElement("div");nav.id="rev04-nav";nav.hidden=new URLSearchParams(location.search).has("rev05QA");nav.style.cssText="position:fixed;z-index:20000;top:0;left:0;right:0;padding:8px;background:#fff;color:#222;font:13px Malgun Gothic,sans-serif;border-bottom:1px solid #aaa";
nav.innerHTML='<b>REV06 · 사용자 미승인 · 검토 후보</b> · F 승차/하차 · W/A/S/D 주행 · S/Space 제동 · RMB 사이렌 · C 시점 · B 후방 · 마우스 시선<br>';
const buttons=[["first","1인칭"],["down","아래 보기"],["quarter","사선"],["front","정면"],["left","측면"],["right","반대측"],["rear","후면"],["hands","손 확대"],["chain","체인"]];
for(const [key,label]of buttons){const b=document.createElement("button");b.textContent=label;b.onclick=()=>M.review.setView(key);nav.append(b);}
for(const [key,label]of [["spokeBeads","구슬"],["trainingWheels","보조바퀴"],["chainCover","체인커버"]]){const l=document.createElement("label"),c=document.createElement("input");c.type="checkbox";c.checked=true;c.onchange=()=>BikeExteriorOptions[key]=c.checked;l.append(c,label);nav.append(l);}
const status=document.createElement("span");status.style.marginLeft="12px";nav.append(status);document.body.append(nav);
const timer=setInterval(()=>{
const r=window.ValleyBicycleReview;if(!r||r.__rev04)return;clearInterval(timer);r.__rev04=true;
const b=r.bicycle,origin=[b.sim.x,b.sim.y,b.sim.z],yaw=b.sim.yaw,originalWorld=r.map;
const api=M.review={r,origin,yaw,originalWorld,view:"quarter",setView(v){this.view=v==="down"?"first":v;BikeExteriorView=this.view;r.avatar.thirdPerson=this.view!=="first";if(v==="down")r.player.pitch=-1.0;},setFallen(side){b.sim.dismount();b.stop();M.setFallen(b,side);},plane(sx=0,sz=0){
 const v=[];for(const [x,z]of [[-25,-25],[25,-25],[-25,25],[25,25]])v.push(origin[0]+x,origin[1]+sx*x+sz*z,origin[2]+z,0,1,0,0,0,.76,.76,.76);
 const mesh=r.renderer.mesh({vertices:Float32Array.from(v),indices:Uint32Array.from([0,2,1,1,2,3])},0);
 return {...originalWorld,solid:[mesh],contactSolid:[mesh],water:[],forestInstances:[],props:[],road:{...originalWorld.road,cells:new Map(),glass:[],interior:{...originalWorld.road.interior,items:[],monitors:[],leaks:[]}}};
},setWorld(world){b.world=world;delete b.contact;this.world=world;},reset({world=this.world??originalWorld,training=true,side=1,mounted=false,speed=0,fall=null}={}){
 if(b.water06)Object.assign(b.water06,{active:false,state:"RidingOnLand",floatAmount:0,lift:0,liftVelocity:0,deep:false,dismountAge:-1,tow:null,contacts:[],pendingMount:false,shallowStable:0,shallowRecovered:false,recoveryRequested:false});r.player.tow06=null;r.player.waterRecover06=false;r.player.waterRelease06=null;r.player.waterEntryEye06=null;Object.assign(r.player.swim,{active:false,amount:0,depth:0,targetDepth:0,vertical:0,diving:false});
 b.sim.dismount();b.stop();b.ragdoll=null;b.pendingMount05=false;b.exit=null;b.pendingDismount=false;b.__frameKey=null;this.setWorld(world);
 Object.assign(b.sim,{x:origin[0],y:origin[1],z:origin[2],yaw,speed:0,steer:0,wheel:0,frontWheelAngle:0,rearWheelAngle:0,trainingWheelAngles:[0,0],previousOmegas:null,crank:0,pitch:0,lean:0,fallAngle:0,fallTarget:0,remainder:0,mountAge:0,pushAge:-1,frontBrakeInput:0,rearBrakeInput:0,buttonDepth:0,thumbProgress:0,thumbQueued:false,lastH:false,brakeMode:"both"});
 b.hornHeld=false;b.sim.hornPressure=0;b.sim.events=[];b.sim.tire=[1,1];b.sim.brakes=[true,true];b.sim.wheels=[true,true];b.sim.bent=[0,0];for(const q of Object.values(b.sim.parts)){q.hp=q.max;q.broken=q.detached=false;}b.debris=[];r.avatar.weaponWrists={};r.avatar.__hair05=null;r.avatar.speed=0;r.avatar.phase=0;r.avatar.footLocks={};r.avatar.lastStance={};r.avatar.releasedFoot={};
 for(const bead of b.sim.beads){bead.s=ValleyBlenderModels["bicycle_spoke_decor_"+(bead.axle?"rear":"front")].anchors.beads[bead.id].s;bead.v=0;}
 BikeExteriorOptions.trainingWheels=training;BikeExteriorOptions.spokeBeads=true;
 b.matrix();const at=V.point(b.matrix(),[side*(fall?1.12:.65),0,-.20]);Object.assign(r.player,{x:at[0],feet:b.contact.ground(at[0],at[2]),z:at[2],yaw:Math.PI-yaw,pitch:-.35,vx:0,vy:0,vz:0,holstered:true,prone:false,seat:null});
 r.player.viewBase=r.player.ground=r.player.feet;r.player.eyeHeight=1.480553907;
 if(fall)M.setFallen(b,fall,true);
 if(mounted){b.mount(r.player);b.sim.mountAge=5;b.sim.pushAge=1;b.sim.speed=speed;}
 this.setView(this.view);return M.snapshot(b);
},snapshot(){return M.snapshot(b);}};
api.setView(new URLSearchParams(location.search).has("rev05QA")?"first":"quarter");
const original=r.renderer.frame;
r.renderer.frame=function(camera,time,world,objects,held,particles,ripples,glass,blast,interaction,characters){
 let cam=camera;const choice=window.BikeReviewCamera||views[api.view];
 if(choice){const root=b.matrix(),at=window.BikeReviewAbsoluteCamera?.at||V.point(root,choice.at),focus=window.BikeReviewAbsoluteCamera?.focus||V.point(root,choice.focus),d=V.minus(focus,at);cam=V.camera(at,Math.atan2(d[0],-d[2]),Math.atan2(d[1],Math.hypot(d[0],d[2])),choice.fov||50,camera.frustum[0]/camera.frustum[1]);}
 const dome=new Set(b.models.dome),lens=objects.filter(p=>dome.has(p.mesh));objects=objects.filter(p=>!dome.has(p.mesh));glass=[...glass,...lens];
 if(window.BikeReviewWorld)world=BikeReviewWorld;else if(api.world&&api.world!==originalWorld){world=api.world;const allowed=new Set(Object.values(b.models).flat());objects=objects.filter(p=>allowed.has(p.mesh));particles=[];}
 status.textContent=(b.sim.interactionState??"기립")+" · "+b.sim.speed.toFixed(2)+" m/s";
 return original.call(this,cam,time,world,objects,held,particles,ripples,glass,blast,interaction,characters);
};
for(const [label,values,setter]of [["제동 검수",["양쪽","앞만","뒤만"],i=>b.sim.brakeMode=["both","front","rear"][i]]]){const l=document.createElement("label"),select=document.createElement("select");for(const v of values){const o=document.createElement("option");o.textContent=v;select.append(o);}select.onchange=()=>setter(select.selectedIndex);l.append(label,select);nav.append(l);}
for(const [label,action]of [["검수 평면",()=>{api.reset({world:api.plane()});}],["실제 맵",()=>{api.reset({world:originalWorld});}],["왼쪽 넘어짐",()=>api.setFallen("left")],["오른쪽 넘어짐",()=>api.setFallen("right")]]){const el=document.createElement("button");el.textContent=label;el.onclick=action;nav.append(el);}
},50);
})();
}