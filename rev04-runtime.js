"use strict";
(()=>{
const V=Valley,M=V.bicycleRev04,P=V.bicycle.World.prototype,{transform,multiply,point,direction,plus,minus,times,dot,clamp}=V;
const ease=x=>{x=clamp(x,0,1);return x*x*(3-2*x)},mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
globalThis.BikeExteriorOptions={spokeBeads:true,trainingWheels:true,chainCover:true};
const oldUpdate=P.update,oldMount=P.mount,oldDraw=P.draw;
function relative(m,p){const q=minus(p,[m[12],m[13],m[14]]);return [0,4,8].map(i=>dot(q,[m[i],m[i+1],m[i+2]]));}
P.matrix=function(){return V.bicycleContact.install(this).solve();};
P.steered=function(p){return point(M.steerMatrix(this.sim.steer),p);};
P.partMatrix=function(key){return multiply(this.matrix(),M.partLocal(this,key));};
function bodyTurn05(b){const s=b.sim;if(!s.mounted)return 0;const exit=s.dismountAge;if(exit>=0)return (s.headYaw??0)*ease((exit-3)/.8);const age=s.mountAge<0?(s.recoveryDuration??2.8)+s.mountAge:s.mountAge;return (s.entryTurn05??0)*(1-ease(age/.8));}
P.riderRootMatrix=function(){const s=this.sim,base=s.mountAge<0?transform([s.x,V.bicycleContact.install(this).ground(s.x,s.z),s.z],0,s.yaw):this.matrix(),turn=bodyTurn05(this);if(Math.abs(turn)<1e-7)return base;const pivot=s.dismountAge>=0?(s.exitLocal??[0,0,0]):s.mountAge<0?(s.recoveryFrom??s.mountFrom??[0,0,0]):(s.mountFrom??[0,0,0]);return multiply(base,multiply(transform(pivot,0,-turn),transform(V.times(pivot,-1))));};
P.riderSteered=function(q){return relative(this.riderRootMatrix(),point(this.matrix(),this.steered(q)));};
P.riderFrame=function(){
 const s=this.sim,key=[s.time,s.steer,s.crank,s.fallAngle,s.mountAge,s.dismountAge,s.thumbProgress,s.buttonDepth,s.frontBrakeInput,s.rearBrakeInput,s.headYaw,this.riderPlayer?.pitch].join("|");
 if(key===this.__frameKey)return this.__riderFrame;this.__frameKey=key;
 const pose=s.riderPose(),head=pose.head??[0,0,0],entryAge=s.mountAge<0?(s.recoveryDuration??2.8)+s.mountAge:s.mountAge,entryLook=s.dismountAge<0?(s.entryLookExtra05??0)*(1-ease(entryAge/.8)):0,look=clamp((s.headYaw??0)+entryLook-bodyTurn05(this),-1.25,1.25);pose.head=[head[0]-clamp(this.riderPlayer?.pitch??0,-.65,.65),clamp(head[1]-look,-1.25,1.25),head[2]-(s.mountAge<0?0:(s.contactRoll??s.lean??0))];const frame=V.cycleAnatomy.frame(pose,q=>this.riderSteered(q));
 for(const arm of frame.arms){
  const side=arm.side,tag=side>0?"left":"right",mapped=s.brakeMapping?.[tag]??(side>0?"front":"rear"),lever=tag+"_lever";
  arm.leverTargets=[[side*.014,-.0019,.020],[side*.034,-.0089,.034]].map(q=>relative(this.riderRootMatrix(),point(this.partMatrix(lever),q)));
  const button=ValleyBlenderModels.bicycle_button.source.at,buttonTop=[button[0],button[1]+.00801-.005*(s.buttonDepth??0)+.0032,button[2]],horn=M.hornContact(this);
  arm.controls={brake:s[mapped+"BrakeInput"]??s.brake,siren:s.thumbProgress??0,horn:s.hornPressure??0,...(side<0?{buttonTarget:this.riderSteered(buttonTop)}:{hornTarget:this.riderSteered(horn)})};
 }
 this.__riderFrame=frame;return frame;
};
P.hands=function(){return [];};
P.riderEye=function(){return point(this.riderRootMatrix(),this.riderFrame().eye);};
M.headCamera=function(eye,f,up,player,fov,aspect){f=V.unit(f);up=V.unit(up);const right=V.unit(V.cross(f,[0,1,0])),normalUp=V.unit(V.cross(right,f)),roll=Math.atan2(-dot(up,right),dot(up,normalUp)),yaw=Math.atan2(f[0],-f[2]),pitch=Math.atan2(f[1],Math.hypot(f[0],f[2]))+(player.pitch-clamp(player.pitch,-.65,.65));return V.camera(eye,yaw,pitch,fov,aspect,roll);};
P.camera=function(player,aspect){const t=this.sim.mountAge,exit=this.sim.dismountAge;const entry=this.entryFov05??64,target=this.wasHolstered?64:56;let fov=entry+(72-entry)*ease(Math.max(0,t)/.45);if(exit>=0)fov=72+(target-72)*ease((exit-3.3)/.5);const root=this.riderRootMatrix(),frame=this.riderFrame();return M.headCamera(point(root,frame.eye),direction(root,frame.forward),direction(root,frame.up),player,fov,aspect);};
M.walkingCamera=function(avatar,player,bike,aspect,fov=null){avatar.render(player,bike,null);const m=multiply(avatar.root(player,bike),avatar.bodyMats[2]),eye=point(m,[.0006557918618947963,.12825414096536125,-.16138185604342534]);return M.headCamera(eye,direction(m,[0,0,-1]),direction(m,[0,1,0]),player,fov??(64+16*V.smooth(2.8,5.05,avatar.speed??0)),aspect);};
P.mount=function(player){
 if(this.sim.mounted||this.ragdoll?.canonical&&!this.ragdoll.done)return false;
 this.entryFov05=player.holstered?64+16*V.smooth(2.8,5.05,Valley.activeNajin?.speed??0):56-11*(Valley.activeNajin?.weaponAim05??0);this.riderPlayer=player;this.sim.mountWristBob=.007*Math.sin((Valley.activeNajin?.age??0)*1.7);const fallen=Math.abs(this.sim.fallAngle??0)>.35;this.sim.mountAfterRecovery=fallen;
 if(!oldMount.call(this,player))return false;this.sim.entryTurn05=this.sim.headYaw;this.sim.entryLookExtra05=this.sim.headYaw-clamp(this.sim.headYaw,-1.25,1.25);this.sim.headYaw=clamp(this.sim.headYaw,-1.25,1.25);this.__mountEyeDelta=null;this.pendingDismount=false;
 if(fallen){const side=this.sim.fallAngle<0?1:-1,root=transform([this.sim.x,V.bicycleContact.install(this).ground(this.sim.x,this.sim.z),this.sim.z],0,this.sim.yaw),at=point(this.matrix(),this.steered(ValleyBlenderModels.bicycle_frame.anchors[side>0?"right_grip":"left_grip"]));this.sim.recoveryGripLocal=relative(root,at);this.sim.recoveryGripHeight=this.sim.recoveryGripLocal[1];this.sim.recoveryFrom=relative(transform([this.sim.x,V.bicycleContact.install(this).ground(this.sim.x,this.sim.z),this.sim.z],0,this.sim.yaw),this.from);this.sim.recoveryDuration=2.8;this.sim.mountAge=-2.8;this.sim.recoveryStart=this.sim.fallAngle;this.sim.mountSide=this.sim.fallAngle<0?1:-1;this.sim.mountFrom=[this.sim.mountSide*.27,0,-.20];}
 return true;
};
P.dismount=function(player){if(!this.riding)return false;this.pendingDismount=true;return true;};
P.startExit=function(player){
 const s=this.sim,side=s.mountSide,exitLocal=[side*.48,0,-.20],at=point(this.matrix(),exitLocal);at[1]=V.bicycleContact.install(this).ground(at[0],at[2]);
 if(!V.roadview.walkable(this.world.road,at[0],at[2],at[1],.20,globalThis.ValleyNajinRecipe.height))return false;
 s.beginDismount(side);s.exitLocal=relative(this.matrix(),at);this.exit={at,side};this.pendingDismount=false;return true;
};
P.finishDismount=function(player){
 const s=this.sim,frame=this.riderFrame(),root=this.riderRootMatrix(),at=point(root,[frame.hip[0],0,frame.hip[2]]);
 at[1]=V.bicycleContact.install(this).ground(at[0],at[2]);player.yaw=Math.PI-s.yaw+(s.headYaw??0);s.dismount();this.stop();[player.x,player.feet,player.z]=at;player.ground=player.viewBase=at[1];player.eyeHeight=1.480553907;player.holstered=this.wasHolstered;this.exit=null;this.viewFrom=null;this.lastExit={at,finishedAt:s.time};
};
M.updateButton=function(b,dt,keys){
 const s=b.sim,active=s.mountAge>=V.cycleReference.data.mount.duration&&s.dismountAge<0,wanted=active&&keys.has("KeyH");
 if(wanted&&!s.lastH)s.thumbQueued=true;s.lastH=wanted;
 const target=wanted||s.thumbQueued?1:0;s.thumbProgress=(s.thumbProgress??0)+(target-(s.thumbProgress??0))*(1-Math.exp(-dt*20));
 s.buttonDepth=ease(((s.thumbProgress??0)-.70)/.25);
 if(s.thumbProgress>.94&&s.thumbQueued){s.siren.press();s.thumbQueued=false;s.hornContactTime=s.time;}
 if(!wanted&&!s.thumbQueued)s.siren.release();
};
P.update=function(dt,keys,player,audio,onFall){
 const s=this.sim;
 if(s.mountAge<0){const age=(s.recoveryDuration??2.8)+s.mountAge;s.fallAngle=s.recoveryStart*(1-ease((age-.85)/1.6));s.fallTarget=0;}
 else if(!s.mounted)s.fallAngle=(s.fallAngle??0)+((s.fallTarget??0)-(s.fallAngle??0))*(1-Math.exp(-dt*5));
 const braking=this.pendingDismount&&Math.abs(s.speed)>.20;
 if(this.pendingDismount&&!braking&&s.mountAge>=V.cycleReference.data.mount.duration)this.startExit(player);
 const useKeys=braking?new Set([...keys,"Space"]):keys;
 oldUpdate.call(this,dt,useKeys,player,audio,onFall);
 if(s.mounted){const f=this.riderFrame(),root=this.riderRootMatrix(),p=point(root,[f.hip[0],0,f.hip[2]]);player.x=p[0];player.z=p[2];player.feet=player.viewBase=root[13];}
 s.interactionState=s.mounted?s.riderPose().stage??s.riderPose().mode:Math.abs(s.fallAngle??0)>.35?(s.fallAngle<0?"FallenLeft":"FallenRight"):"Walking";
};
P.draw=function(){
 if(!this.__colors){for(const k of ["training_left","training_right"])this.models[k]=V.blenderAssets.meshes(this.renderer,"bicycle_"+k,{body:0,gloss:15,steel:0});this.__colors=true;}
 V.bicycleCableDeform(this);M.dynamic(this);
 const disabled=new Set();
 for(const [key,meshes]of Object.entries(this.models)){
  const src=ValleyBlenderModels["bicycle_"+key].source;
  if((src.optional==="trainingWheels"&&!BikeExteriorOptions.trainingWheels)||(src.optional==="spokeBeads"&&!BikeExteriorOptions.spokeBeads)||(key==="chain_cover"&&!BikeExteriorOptions.chainCover))for(const mesh of meshes)disabled.add(mesh);
 }
 const saved=this.sim.beads;this.sim.beads=[];let out=oldDraw.call(this);this.sim.beads=saved;return out.filter(p=>!disabled.has(p.mesh));
};
M.setFallen=function(b,side,instant=false){if(b.riding)return false;b.sim.speed=0;b.sim.fallTarget=(side==="left"?-1:1)*1.32;if(instant)b.sim.fallAngle=b.sim.fallTarget;return true;};
M.snapshot=function(b){
 const s=b.sim,f=b.riding?b.riderFrame():null,root=b.riderRootMatrix(),world=p=>point(root,p);
 return {time:s.time,state:s.interactionState,position:[s.x,s.y,s.z],yaw:s.yaw,yawRate:s.yawRate??0,speed:s.speed,steer:s.steer,crank:s.crank,wheel:s.wheel,frontWheel:s.frontWheelAngle,rearWheel:s.rearWheelAngle,frontWheelHeading:s.frontWheelHeading,lean:s.lean,fall:s.fallAngle,frontBrake:s.frontBrakeInput,rearBrake:s.rearBrakeInput,H:s.lastH,buttonDepth:s.buttonDepth,thumbProgress:s.thumbProgress,hornPressure:s.hornPressure??0,eye:f?world(f.eye):null,hip:f?world(f.hip):null,arms:f?.arms.map(a=>({side:a.side,grip:a.grip,shoulder:world(a.shoulder),elbow:world(a.elbow),wrist:world(a.wrist),target:world(a.desiredWrist),handError:a.contactError,reachError:a.reachError,foot:world(a.shoe),footError:a.soleError,knee:world(a.knee),fingerErrors:a.handSolution?.contactErrors,fingerPads:a.handSolution?.pads.map(q=>point(multiply(root,a.handMatrix),q)),fingerJoints:a.handSolution?.joints})),beads:s.beads.map(q=>({axle:q.axle,id:q.id,s:q.s,v:q.v,min:q.min,max:q.max,forces:q.force}))};
};
})();
