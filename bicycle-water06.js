"use strict";
(()=>{
const V=Valley,{plus,minus,times,dot,cross,unit,clamp,point,direction,multiply,transform}=V,STEP=1/120,G=9.81,RHO=1000;
const length=v=>Math.hypot(...v),lerp=(a,b,t)=>a.map((x,i)=>x+(b[i]-x)*t),smooth=(a,b,t)=>{t=clamp((t-a)/(b-a),0,1);return t*t*(3-2*t)};
const parameters=Object.freeze({bikeMass:12.8,riderMass:28,bikeVolume:.0109,riderVolume:.0306,linearDragCoefficient:.94,angularDrag:3.4,fixedStep:STEP,towStiffness:450,towDamping:55,towForceLimit:92,handoffTolerance:.006,maximumReach:ValleyNajinRecipe.skeleton.upperArm+ValleyNajinRecipe.skeleton.forearm-.012,note:"Authored gameplay mass, displacement and drag; not measurements of the reference person or bicycle."});
function quatMultiply(a,b){return[a[3]*b[0]+a[0]*b[3]+a[1]*b[2]-a[2]*b[1],a[3]*b[1]-a[0]*b[2]+a[1]*b[3]+a[2]*b[0],a[3]*b[2]+a[0]*b[1]-a[1]*b[0]+a[2]*b[3],a[3]*b[3]-a[0]*b[0]-a[1]*b[1]-a[2]*b[2]];}
class WaterBody{
 constructor(matrix,{mass=parameters.bikeMass,center=[0,.42,-.025],inertia=[1.15,.65,1.00],velocity=[0,0,0],angular=[0,0,0]}={}){this.position=Array.from(matrix.slice(12,15));this.rotation=V.animation.decompose(matrix).slice(3,7);this.mass=mass;this.center=center.slice();this.inertia=inertia.slice();this.velocity=velocity.slice();this.angular=angular.slice();this.force=[0,0,0];this.torque=[0,0,0];this.version=0;}
 matrix(){if(this.cachedVersion!==this.version){this.cachedMatrix=V.animation.matrix([...this.position,...this.rotation,1,1,1]);this.cachedVersion=this.version;}return this.cachedMatrix;}
 worldCenter(){return point(this.matrix(),this.center);}
 inverseInertia(v){const m=this.matrix(),local=[0,4,8].map(i=>dot(v,[m[i],m[i+1],m[i+2]]));return direction(m,local.map((x,i)=>x/this.inertia[i]));}
 pointVelocity(at){return plus(this.velocity,cross(this.angular,minus(at,this.worldCenter())));}
 setMass(mass,center,inertia){const before=this.worldCenter();this.mass=mass;this.center=center.slice();this.inertia=inertia.slice();this.velocity=plus(this.velocity,cross(this.angular,minus(this.worldCenter(),before)));}
 reset(){this.force=[0,-this.mass*G,0];this.torque=[0,0,0];}
 addForce(force,at=this.worldCenter()){this.force=plus(this.force,force);this.torque=plus(this.torque,cross(minus(at,this.worldCenter()),force));}
 impulse(force,at=this.worldCenter()){this.velocity=plus(this.velocity,times(force,1/this.mass));this.angular=plus(this.angular,this.inverseInertia(cross(minus(at,this.worldCenter()),force)));}
 integrate(dt){const com=this.worldCenter();this.velocity=plus(this.velocity,times(this.force,dt/this.mass));this.angular=plus(this.angular,times(this.inverseInertia(this.torque),dt));const speed=length(this.angular);if(speed>5)this.angular=times(this.angular,5/speed);const a=length(this.angular)*dt,axis=a>1e-9?unit(this.angular):[1,0,0],s=Math.sin(a*.5);this.rotation=quatMultiply([...times(axis,s),Math.cos(a*.5)],this.rotation);const n=Math.hypot(...this.rotation);this.rotation=this.rotation.map(x=>x/n);const nextCom=plus(com,times(this.velocity,dt));this.version++;this.position=[0,0,0];this.version++;const offset=direction(this.matrix(),this.center);this.position=minus(nextCom,offset);this.version++;}
 kineticEnergy(){const m=this.matrix(),w=[0,4,8].map(i=>dot(this.angular,[m[i],m[i+1],m[i+2]]));return .5*this.mass*dot(this.velocity,this.velocity)+.5*w.reduce((s,x,i)=>s+x*x*this.inertia[i],0);}
}
function sphereFraction(depth,radius){const t=clamp((depth+radius)/(2*radius),0,1);return t*t*(3-2*t);}
function applyFluid(body,samples,water,dt,current=()=>[0,0,0]){
 let displaced=0,buoyancy=0,drag=0;const matrix=body.matrix(),count=samples.length;
 for(const sample of samples){const at=point(matrix,sample.at),surface=water(at[0],at[2]),fraction=sphereFraction(surface-at[1],sample.radius);sample.immersion=fraction;sample.world=at;sample.surface=surface;if(fraction<=0)continue;const volume=sample.volume*fraction,up=RHO*G*volume;displaced+=volume;buoyancy+=up;body.addForce([0,up,0],at);const relative=minus(body.pointVelocity(at),current(at)),speed=length(relative),k=.5*RHO*parameters.linearDragCoefficient*(sample.area??.018)*fraction,cap=body.mass/Math.max(.00001,dt*count*1.5),force=times(relative,-Math.min(k*speed+60*(sample.area??.018)*fraction,cap));body.addForce(force,at);drag+=length(force);}
 const immersed=clamp(displaced/samples.reduce((s,x)=>s+x.volume,0),0,1),angular=times(body.angular,-parameters.angularDrag*immersed*body.mass*.035);body.torque=plus(body.torque,angular);return{displaced,buoyancy,drag,immersion:immersed};
}
function baseVolumes(){const A=ValleyBlenderModels.bicycle_frame.anchors;return[
 {name:"front-wheel",at:A.front,radius:.225,volume:.0021,area:.021},{name:"rear-wheel",at:A.rear,radius:.225,volume:.0021,area:.021},
 {name:"main-frame",at:[0,.46,.09],radius:.19,volume:.0019,area:.022},{name:"rear-frame",at:[0,.45,-.29],radius:.16,volume:.0017,area:.019},
 {name:"saddle",at:A.seat,radius:.075,volume:.0007,area:.010},{name:"siren",at:[0,.87,.37],radius:.085,volume:.0014,area:.013},
 {name:"left-grip",at:A.left_grip,radius:.035,volume:.0005,area:.004},{name:"right-grip",at:A.right_grip,radius:.035,volume:.0005,area:.004}].map(x=>({...x,at:x.at.slice()}));}
function riderVolumes(frame){const p=frame.hip,c=Array.from(frame.chestMatrix.slice(12,15)),head=point(frame.headMatrix,[0,.105,0]),out=[{name:"pelvis",at:plus(p,[0,.055,0]),radius:.145,volume:.0058,area:.055},{name:"chest",at:lerp(p,c,.72),radius:.17,volume:.0090,area:.072},{name:"head",at:head,radius:.165,volume:.0046,area:.031}];for(const a of frame.arms){const tag=a.side>0?"left":"right";out.push({name:tag+"-thigh",at:lerp(a.hip,a.knee,.5),radius:.09,volume:.003,area:.025},{name:tag+"-shin",at:lerp(a.knee,a.ankle,.5),radius:.055,volume:.0012,area:.014},{name:tag+"-upper-arm",at:lerp(a.shoulder,a.elbow,.5),radius:.052,volume:.0008,area:.012},{name:tag+"-forearm",at:lerp(a.elbow,a.wrist,.5),radius:.04,volume:.0006,area:.010});}return out;}
function localPose(b,w){
 const s=b.sim,base=V.cycleReference.copy(V.cycleReference.evaluate(s)),a=w.floatAmount??0,lift=w.lift??0;
 base.mode="water";base.stage=w.state;base.hip=plus(base.hip,[0,lift,.08*a]);const startingLean=base.lean??.46;base.lean=startingLean+.50*a;base.pelvisPitch=(base.pelvisPitch??startingLean*.86)+.22*a;
 for(const tag of ["left","right"]){const phase=s.time*2.0+(tag==="left"?0:Math.PI),leg=[(tag==="left"?1:-1)*(.115+.012*Math.sin(phase)),base.hip[1]-.45+.026*Math.sin(phase),base.hip[2]-.19+.045*Math.cos(phase)];base[tag]=lerp(base[tag],leg,smooth(.05,.8,a));base[tag+"Pitch"]=(base[tag+"Pitch"]??0)*(1-a);base[tag+"Grip"]=1;base[tag+"Reach"]=1;}
 const release=w.dismountAge>=0?smooth(0,.58,w.dismountAge):0;
 let t=0;if(release){t=smooth(0,.85,w.dismountAge);base.hip=plus(base.hip,[w.exitSide*.22*t,.04*t,-.13*t]);base.lean+=(1.099557-base.lean)*t;base.pelvisPitch+=(base.lean-base.pelvisPitch)*t;base.turn=(base.turn??0)-(s.headYaw??0)*t;base.pelvisTurn06=base.turn*(.25+.75*t);base.spineTurn06=base.turn*(.5+.5*t);base.chestTurn06=base.turn*(.8+.2*t);const rotation=transform([0,0,0],0,-(s.headYaw??0)*t);for(const tag of ["left","right"]){const side=tag==="left"?1:-1,phase=s.time*2+(side>0?0:Math.PI),leg=plus(base.hip,direction(rotation,[side*(.10+.018*Math.sin(phase)),-.20+.04*Math.sin(phase),-.48-.04*Math.cos(phase)]));base[tag]=lerp(base[tag],leg,t);base[tag+"Grip"]=1-release;base[tag+"Reach"]=1-release;base[tag+"Wrist"]=plus(base.hip,direction(rotation,[side*.18,.15,.16]));}}
 base.head=[-base.lean,(s.headYaw??0)*t,0];return base;
}
function transition(w,state){if(w.state===state)return;w.transitions.push({time:w.age,from:w.state,to:state});if(w.transitions.length>120)w.transitions.shift();w.state=state;w.stateAge=0;}
function attach(b){if(b.water06)return b.water06;return b.water06={active:false,state:"RidingOnLand",stateAge:0,age:0,floatAmount:0,lift:0,liftVelocity:0,deep:false,dismountAge:-1,exitSide:1,transitions:[],volumes:baseVolumes(),remainder:0,contacts:[],tow:null,maxTension:0,stats:{steps:0,maxGroundCorrection:0,maxAngularSpeed:0,maxDriveWhileDisabled:0},version:0};}
function sample(b,w,frame=null){
 const m=w.active?w.body.matrix():b.matrix(),water=V.world.waterLevel??(()=>-1e6),A=ValleyBlenderModels.bicycle_frame.anchors,points={frontWheel:A.front,rearWheel:A.rear,mainFrame:[0,.47,-.04],saddle:A.seat};
 if(frame){points.pelvis=frame.hip;points.chest=Array.from(frame.chestMatrix.slice(12,15));points.shoulders=times(plus(frame.left.shoulder,frame.right.shoulder),.5);points.head=point(frame.headMatrix,[0,.105,0]);}
 const measured={};for(const[name,p]of Object.entries(points)){const bodyPoint=["pelvis","chest","shoulders","head"].includes(name),at=point(bodyPoint&&b.sim.mounted?b.riderRootMatrix():m,p),surface=water(at[0],at[2]);measured[name]={at,surface,depth:surface-at[1],submerged:sphereFraction(surface-at[1],name==="head"?.165:name==="mainFrame"?.20:.12)};}
 const grips=[A.left_grip,A.right_grip].map(p=>point(m,b.steered(p))),gripDepth=grips.reduce((s,p)=>s+water(p[0],p[2])-p[1],0)/2,volume=w.volumes.reduce((s,p)=>s+p.volume*sphereFraction(water(...[point(m,p.at)[0],point(m,p.at)[2]])-point(m,p.at)[1],p.radius),0);
 return{points:measured,grips,gripDepth,bikeFraction:volume/parameters.bikeVolume};
}
function groundContacts(b,w,dt){
 const body=w.body,matrix=body.matrix(),install=V.bicycleContact.install(b),keys=Object.keys(b.defs).filter(k=>!k.startsWith("rider_")&&!k.startsWith("bead_")&&(!k.startsWith("training_")||globalThis.BikeExteriorOptions?.trainingWheels)&&(!k.startsWith("spoke_decor_")||globalThis.BikeExteriorOptions?.spokeBeads)),rows=[];
 for(const key of keys){if(b.sim.parts[key]?.detached)continue;const local=V.bicycleRev04.partLocal(b,key),m=multiply(matrix,local),hull=V.bicycleRev04.supportHull(key);let worst=null;
  for(const p of hull){const at=point(m,p),query=install.surface.query(at[0],at[2],at[1]+.060),floor=Number.isFinite(query.height)?query.height:V.world.height(at[0],at[2]),depth=floor-at[1];if(depth>-.001&&(!worst||depth>worst.depth))worst={key,at,depth,normal:query.normal??[0,1,0]};}
  if(worst)rows.push(worst);
 }
 const deepest=rows.reduce((a,b)=>a.depth>b.depth?a:b,{depth:0,normal:[0,1,0]});
 if(deepest.depth>0){const n=deepest.normal,correction=Math.min(.12,deepest.depth/Math.max(.25,n[1]));body.position=plus(body.position,times(n,correction+.00002));body.version++;w.stats.maxGroundCorrection=Math.max(w.stats.maxGroundCorrection,deepest.depth);}
 for(const row of rows){const at=plus(row.at,[0,Math.max(0,deepest.depth),0]),n=row.normal,relative=body.pointVelocity(at),vn=dot(relative,n),r=minus(at,body.worldCenter()),den=1/body.mass+dot(n,cross(body.inverseInertia(cross(r,n)),r));if(vn<0)body.impulse(times(n,-vn*1.015/Math.max(1e-6,den)),at);const tangent=minus(relative,times(n,vn)),speed=length(tangent);if(speed>.001){const amount=Math.min(speed*body.mass*.035,body.mass*G*dt*.24/Math.max(1,rows.length));body.impulse(times(tangent,-amount/speed),at);}}
 w.contacts=rows;return rows;
}
function obstacleSweep(b,w,before){
 const boxes=V.roadview.boxesNear?.(b.world.road,w.body.position[0],w.body.position[2],1.4)??[];if(!boxes.length)return;
 const after=w.body.matrix(),A=ValleyBlenderModels.bicycle_frame.anchors,probes=[A.front,A.rear,A.crank,A.seat,A.left_grip,A.right_grip];let nearest=null;
 for(const p of probes){const from=point(before,p),delta=minus(point(after,p),from);if(length(delta)<1e-8)continue;for(const box of boxes){if(box.noWalk)continue;const hit=V.roadview.hitBox(box,from,delta,1,.06);if(hit&&(!nearest||(hit.fraction??0)<(nearest.fraction??0)))nearest=hit;}}
 if(!nearest)return;const n=nearest.normal??[0,0,1],old=Array.from(before.slice(12,15)),delta=minus(w.body.position,old);w.body.position=plus(old,times(delta,clamp((nearest.fraction??0)-.002,0,1)));w.body.rotation=V.animation.decompose(before).slice(3,7);w.body.version++;const v=dot(w.body.velocity,n);if(v<0)w.body.velocity=minus(w.body.velocity,times(n,v));w.body.angular=times(w.body.angular,.7);w.blocked=true;w.obstacleContacts=(w.obstacleContacts??0)+1;
}
function enter(b,w,matrix){const s=b.sim;Object.assign(w,{floatAmount:0,lift:0,liftVelocity:0,deep:false,dismountAge:-1,exitHipWorld:null,exitVelocity:null,contacts:[],shallowStable:0,pendingMount:false,recoveryIntegralRotation:[0,0,0],recoveryIntegralY:0,recoveryTargetVersion:-1,recoveryTarget:null,landHandoff08:null});w.active=true;w.body=new WaterBody(matrix,{velocity:[Math.sin(s.yaw)*s.speed,0,Math.cos(s.yaw)*s.speed],angular:[0,s.yawRate??0,0]});w.remainder=0;w.lastMounted=s.mounted;w.wheelOmega=[s.speed/V.bicycle.radius,s.speed/V.bicycle.radius];w.landControlSteps=0;transition(w,s.mounted?"EnteringWater":"FreeSwimming");b.__frameKey=null;}
function shouldEnter(b,w){const s=b.sim;if(!V.world.waterLevel||b.ragdoll?.canonical&&!b.ragdoll.done)return false;const A=ValleyBlenderModels.bicycle_frame.anchors,m=b.matrix(),p=point(m,A.crank),floor=V.bicycleContact.install(b).ground(s.x,s.z,s.y),surface=V.world.waterLevel(s.x,s.z),wet=V.world.wetAt?V.world.wetAt(s.x,s.z,floor+.03):true;const depth=surface-floor;if(w.shallowRecovered){if(depth>.62||depth<.15)w.shallowRecovered=false;else return false;}return wet&&depth>.30&&surface-p[1]>.025;}
function advance(b,w,dt,keys,external=[]){
 const s=b.sim;w.age+=dt;w.stateAge+=dt;w.version++;const previous=w.measure,hipWet=previous?.points.pelvis?.submerged??0,target=s.mounted?smooth(.10,.92,hipWet):0,rate=1-Math.exp(-Math.min(.1,dt)*2.8);w.floatAmount+=(target-w.floatAmount)*rate;
 const targetLift=.22*w.floatAmount,acc=(targetLift-w.lift)*36-w.liftVelocity*12;w.liftVelocity+=acc*Math.min(.06,dt);w.lift=clamp(w.lift+w.liftVelocity*Math.min(.06,dt),0,.24);
 const attached=s.mounted&&(w.dismountAge<0||w.dismountAge<.58),pose=s.mounted?localPose(b,w):null,frame=pose?V.cycleAnatomy.frame(pose,p=>b.riderSteered(p)):null,rider=frame&&attached?riderVolumes(frame):[];
 if(rider.length){const relative=multiply(V.animation.inverse(w.body.matrix()),b.riderRootMatrix());for(const volume of rider)volume.at=point(relative,volume.at);}
 const samples=[...w.volumes,...rider],center=attached?[0,.71,-.08]:[0,.42,-.025],mass=parameters.bikeMass+(attached?parameters.riderMass:0),inertia=attached?[5.8,3.0,4.8]:[1.15,.65,1.0];
 if(w.body.mass!==mass)w.body.setMass(mass,center,inertia);
 w.measure=sample(b,w,frame);
 if(s.mounted&&w.dismountAge<0){const p=w.measure.points,nearHead=p.head&&p.head.depth>-.32,almost=w.measure.bikeFraction>.88,feetFree=w.floatAmount>.38;
  if(!w.deep&&almost&&feetFree&&nearHead&&w.measure.gripDepth>.16){w.deep=true;transition(w,"DeepWaterDisabled");}
  else if(w.deep&&w.measure.bikeFraction<.70&&w.measure.gripDepth<.04&&w.floatAmount<.2){w.deep=false;transition(w,"PartiallySubmerged");}
  if(w.dismountAge<0&&!w.deep)transition(w,w.lift>.025?"FloatingOffSaddle":w.measure.bikeFraction>.28?"PartiallySubmerged":"EnteringWater");
 }
 w.remainder+=clamp(dt,0,.15);
 while(w.remainder+1e-9>=STEP){
  w.remainder-=STEP;s.time+=STEP;s.siren.advance(STEP);s.mountAge+=s.mounted?STEP:0;w.body.reset();w.fluid=applyFluid(w.body,samples,V.world.waterLevel,STEP,V.world.waterCurrent??(()=>[0,0,0]));
  const steerTarget=clamp(Number(keys.has("KeyA"))-Number(keys.has("KeyD")),-1,1)*.46;s.steer+=(steerTarget-s.steer)*(1-Math.exp(-STEP*6));
  const rearContact=w.contacts.some(x=>x.key==="rear_tire"),ready=s.mounted&&s.mountAge>=V.cycleReference.data.mount.duration&&w.dismountAge<0,canDrive=ready&&!w.deep&&w.floatAmount<.30&&rearContact;
  const moving=dot(w.body.velocity,direction(w.body.matrix(),[0,0,1])),drive=canDrive&&keys.has("KeyW")&&!keys.has("KeyS")&&!keys.has("Space")?Math.max(0,1-moving/4.8)*mass*1.85:0;w.canPedal=canDrive;s.driveForce=drive/mass;
  if(w.deep)w.stats.maxDriveWhileDisabled=Math.max(w.stats.maxDriveWhileDisabled,Math.abs(drive));
  if(drive){const forward=unit(direction(w.body.matrix(),[0,0,1])),at=point(w.body.matrix(),ValleyBlenderModels.bicycle_frame.anchors.rear);w.body.addForce(times(forward,drive),at);w.body.torque=plus(w.body.torque,[0,-moving*Math.tan(s.steer)*mass*.15,0]);}
  const braking=ready&&(keys.has("KeyS")||keys.has("Space"));s.brake+=(Number(braking)-s.brake)*(1-Math.exp(-STEP*20));s.frontBrakeInput=s.brake;s.rearBrakeInput=s.brake;if(braking&&rearContact)w.body.addForce(times(w.body.velocity,-mass*3.8),w.body.worldCenter());
  for(const source of external){const e=typeof source==="function"?source(w.body,STEP):source;if(e)w.body.addForce(e.force,e.at);}
  const before=w.body.matrix().slice();w.body.integrate(STEP);obstacleSweep(b,w,before);groundContacts(b,w,STEP);
  w.wheelOmega=w.wheelOmega.map(x=>x*Math.exp(-STEP*(.9+2*w.fluid.immersion)));if(w.contacts.some(x=>x.key==="front_tire"))w.wheelOmega[0]=moving/V.bicycle.radius;if(rearContact)w.wheelOmega[1]=moving/V.bicycle.radius;
  s.frontWheelAngle+=w.wheelOmega[0]*STEP;s.rearWheelAngle+=w.wheelOmega[1]*STEP;s.wheel=s.rearWheelAngle;
  s.motion.step(STEP,{ready:canDrive,pedaling:drive>0,braking,speed:Math.max(0,moving)});s.crank=s.motion.phase;s.stepBeads(STEP,{beadDirection:bead=>V.bicycleRev04.beadDirection(b,bead)},w.wheelOmega);
  w.stats.steps++;w.stats.maxAngularSpeed=Math.max(w.stats.maxAngularSpeed,length(w.body.angular));
 }
 const m=w.body.matrix();[s.x,s.y,s.z]=w.body.position;s.yaw=Math.atan2(m[8],m[10]);s.contactPitch=Math.atan2(-m[9],Math.hypot(m[8],m[10]));s.contactRoll=Math.atan2(m[1],m[5]);s.speed=dot(w.body.velocity,direction(m,[0,0,1]));s.fallAngle=s.contactRoll;s.lean=0;s.interactionState=w.state;b.__frameKey=null;
 return {pose,frame,measure:w.measure,fluid:w.fluid};
}
function snapshot(b){const w=attach(b);return{active:w.active,state:w.state,stateAge:w.stateAge,deep:w.deep,floatAmount:w.floatAmount,lift:w.lift,canPedal:!!w.canPedal,body:w.body?{position:w.body.position.slice(),velocity:w.body.velocity.slice(),angular:w.body.angular.slice(),mass:w.body.mass,energy:w.body.kineticEnergy(),matrix:Array.from(w.body.matrix())}:null,measurement:w.measure,contacts:w.contacts.map(x=>({key:x.key,depth:x.depth})),tow:w.tow?{side:w.tow.side,age:w.tow.age,tension:w.tow.tension}:null,stats:{...w.stats},transitions:w.transitions.slice()};}
V.bicycleWater06={WaterBody,parameters,sphereFraction,applyFluid,baseVolumes,riderVolumes,localPose,attach,sample,enter,shouldEnter,advance,transition,snapshot,STEP};
})();