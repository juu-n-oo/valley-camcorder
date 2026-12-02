"use strict";
(() => {
  const clamp=(v,a,b)=>Math.max(a,Math.min(b,v)), tau=Math.PI*2;
  const dimensions=globalThis.ValleyBlenderModels.bicycle_frame.dimensions;
  const radii=dimensions.wheelRadius, wheelbase=dimensions.wheelbase, fixed=1/120;
  const durations=[1.47,1.40,1.04,1.27,.97,1.84,1.87,1.30,5.07];
  class Siren {
    constructor(){this.next=0;this.index=-1;this.held=false;this.playing=false;this.age=0;this.broken=false;this.events=[];}
    press(){
      if(this.held||this.broken)return false;
      this.held=true;if(this.playing)return false;
      this.held=true;this.index=this.next;this.next=(this.next+1)%9;this.age=0;this.playing=true;
      this.events.push({type:"siren-start",index:this.index,loop:false});return true;
    }
    release(){this.held=false;}
    stop(){if(this.playing)this.events.push({type:"siren-stop"});this.playing=false;this.age=0;}
    damage(){this.broken=true;this.release();this.stop();}
    advance(dt){
      if(!this.playing)return;
      this.age+=dt;
      if(!this.externalTiming&&this.age>=durations[this.index])this.stop();
    }
    get light(){return this.playing&&Math.floor(this.age*9)%2===0;}
  }
  // Metres travelled per crank revolution; passive downhill rotation adds no drive force.
  const gearing=2*Math.PI*radii*2;
  class RidingMotion {
    constructor(){this.grade=0;this.standing=0;this.rpm=0;this.effort=0;this.phase=0;this.active=false;this.backDriven=false;this.climbing=false;}
    sample(dt,grade){this.grade+=(clamp(grade,-.65,.65)-this.grade)*(1-Math.exp(-dt*6));}
    step(dt,{ready,pedaling,braking,speed}){
      this.active=!!(ready&&pedaling&&!braking&&speed>-.025);
      this.backDriven=false;
      this.climbing=this.active&&(this.grade>(this.climbing ? .018 : .04));
      this.standing+=((this.climbing?1:0)-this.standing)*(1-Math.exp(-dt*(this.climbing?3.8:3.2)));
      const load=clamp((this.grade-.025)/.15,0,1);
      const targetRPM=(this.active||this.backDriven)?Math.max(0,speed)*60/gearing*(this.active?1-.38*load:1):0;
      this.rpm+=(targetRPM-this.rpm)*(1-Math.exp(-dt*(braking?18:5)));
      if(this.rpm<.01)this.rpm=0;
      if(this.active){this.rpm=Math.max(0,speed)*60/gearing;this.phase+=Math.max(0,speed)*tau/gearing*dt;}
      const targetEffort=this.active ? .18+.80*load : 0;
      this.effort+=(targetEffort-this.effort)*(1-Math.exp(-dt*(targetEffort>this.effort?1.8:.65)));
    }
    get hip(){return [Math.sin(this.phase)*.012*this.standing,.14*this.standing,.075*this.standing];}
    get camera(){
      const moving=clamp(this.rpm/35,0,1),pedaling=this.active?1:this.backDriven ? .22 : 0;
      const amount=moving*pedaling,up=this.standing,stroke=Math.sin(this.phase*2),rock=Math.sin(this.phase);
      return {x:rock*(.0015+.003*up)*amount,y:stroke*(.0035+.0055*up)*amount,
        pitch:stroke*(.0035+.006*up)*amount,roll:rock*(.0026+.0055*up)*amount};
    }
  }
  function beadPairs(beads){const out=[],dist=(p,a,b)=>{const d=b.map((v,k)=>v-a[k]),w=p.map((v,k)=>v-a[k]),t=clamp(w.reduce((s,v,k)=>s+v*d[k],0)/d.reduce((s,v)=>s+v*v,0),0,1);return Math.hypot(...w.map((v,k)=>v-t*d[k]));};for(let i=0;i<beads.length;i++)for(let j=i+1;j<beads.length;j++){const a=beads[i],b=beads[j];if(a.axle!==b.axle)continue;const A=a.a.map((v,k)=>v+a.axis[k]*a.min),B=a.a.map((v,k)=>v+a.axis[k]*a.max),C=b.a.map((v,k)=>v+b.axis[k]*b.min),D=b.a.map((v,k)=>v+b.axis[k]*b.max),u=B.map((v,k)=>v-A[k]),v=D.map((v,k)=>v-C[k]),w=A.map((v,k)=>v-C[k]),dot=(x,y)=>x.reduce((s,v,k)=>s+v*y[k],0),aa=dot(u,u),bb=dot(u,v),cc=dot(v,v),dd=dot(u,w),ee=dot(v,w),den=aa*cc-bb*bb;let d=Math.min(dist(A,C,D),dist(B,C,D),dist(C,A,B),dist(D,A,B));if(den>1e-12){const t=(bb*ee-cc*dd)/den,q=(aa*ee-bb*dd)/den;if(t>=0&&t<=1&&q>=0&&q<=1)d=Math.min(d,Math.hypot(...w.map((x,k)=>x+t*u[k]-q*v[k])));}if(d<a.radius+b.radius+.00001)out.push([a,b]);}return out;}
  class Bicycle {
    constructor(definitions={}){
      this.x=0;this.y=0;this.z=0;this.yaw=0;this.speed=0;this.steer=0;this.wheel=0;this.frontWheelAngle=0;this.rearWheelAngle=0;this.trainingWheelAngles=[0,0];this.crank=0;
      this.motion=new RidingMotion();this.driveForce=0;this.pitch=0;this.brake=0;this.hard=false;this.time=0;this.remainder=0;
      this.mounted=false;this.mountAge=0;this.mountSide=1;this.mountFrom=null;this.dismountAge=-1;this.exitPose=null;this.pushAge=-1;this.pushPlant=null;this.reverseAge=0;this.siren=new Siren();
      this.parts={};this.events=[];this.distance=0;this.beats=0;this.headYaw=0;
      for(const[key,m]of Object.entries(definitions))this.parts[key]={hp:m.hp,max:m.hp,kind:m.kind,broken:false,detached:false};
      this.tire=[1,1];this.bent=[0,0];this.brakes=[true,true];this.wheels=[true,true];this.beads=[];
      for(let axle=0;axle<2;axle++)for(const d of globalThis.ValleyBlenderModels['bicycle_spoke_decor_'+(axle?'rear':'front')].anchors.beads)this.beads.push({...d,axle,s:d.s,v:0,color:d.id%5,hit:0});this.beadPairs=beadPairs(this.beads);this.frontBrakeInput=0;this.rearBrakeInput=0;this.brakeMode="both";this.brakeMapping={left:"front",right:"rear"};this.lean=0;this.fallAngle=0;this.fallTarget=0;
    }
    mount(side=1,origin=null){if(this.mounted||!this.wheels.every(Boolean))return false;this.mounted=true;this.mountAge=0;this.mountSide=side<0?-1:1;this.mountFrom=origin;this.dismountAge=-1;this.exitPose=null;this.speed=0;this.pushAge=-1;this.motion=new RidingMotion();this.motion.phase=this.crank;return true;}
    beginDismount(side=this.mountSide){if(!this.mounted||this.dismountAge>=0)return false;this.exitPose=Valley.cycleReference?Valley.cycleReference.copy(this.riderPose()):null;this.mountSide=side;this.dismountAge=0;this.siren.release();return true;}
    riderPose(){return Valley.cycleReference?Valley.cycleReference.evaluate(this):null;}
    dismount(){this.dismountAge=-1;this.exitPose=null;this.mounted=false;this.siren.release();this.brake=0;this.headYaw=0;}
    damage(key,amount,impulse=0){
      const p=this.parts[key];if(!p||p.detached||amount<=0)return false;
      p.hp=Math.max(0,p.hp-amount);
      const axle=key.startsWith("front")?0:key.startsWith("rear")?1:-1;
      if(p.kind==="rubber"&&key.endsWith("tire"))this.tire[axle]=clamp(p.hp/p.max,.12,1);
      if(p.kind==="wheel"&&axle>=0)this.bent[axle]=1-p.hp/p.max;
      if(p.hp>0)return false;
      p.broken=true;
      if(p.kind==="siren")this.siren.damage();
      if(p.kind==="brake"&&axle>=0)this.brakes[axle]=false;
      if(p.kind==="plastic"||p.kind==="siren"||key.endsWith("rim")&&impulse>4){
        p.detached=true;this.events.push({type:"fracture",part:key,plastic:p.kind==="plastic"||p.kind==="siren"});
        if(key.endsWith("rim")){this.wheels[axle]=false;this.events.push({type:"detach-wheel",axle});}
      }
      return true;
    }
    crash(normalSpeed,front=true){
      if(normalSpeed<1.1)return;
      const axle=front?"front":"rear";this.damage(axle+"_rim",normalSpeed*17,normalSpeed);
      this.damage(axle+"_tire",normalSpeed*8,normalSpeed);this.damage(axle+"_brake",normalSpeed*10,normalSpeed);
      this.damage("frame",normalSpeed*8,normalSpeed);this.damage("basket",normalSpeed*13,normalSpeed);
      this.events.push({type:"crash",strength:normalSpeed});
      if(this.mounted&&normalSpeed>3.8)this.eject(normalSpeed,"collision");
      this.speed*=-.12;
    }
    eject(force,cause){if(!this.mounted)return;this.dismount();this.events.push({type:"eject",force,cause,yaw:this.yaw});}
    advance(dt,input={},world={}){
      this.remainder+=Math.min(.15,Math.max(0,dt));
      while(this.remainder+1e-9>=fixed){this.step(fixed,input,world);this.remainder-=fixed;}
      this.events.push(...this.siren.events.splice(0));
    }
    step(dt,input,world){
      this.time+=dt;this.siren.advance(dt);
      const ground=world.ground;
      const half=wheelbase*.5,fx=Math.sin(this.yaw)*half,fz=Math.cos(this.yaw)*half;
      const grade=ground?(ground(this.x+fx,this.z+fz)-ground(this.x-fx,this.z-fz))/wheelbase:0;
      this.motion.sample(dt,grade);this.driveForce=0;
      if(this.mounted){
        this.mountAge+=dt;
        const exiting=this.dismountAge>=0;if(exiting){this.dismountAge+=dt;input={hard:true};}
        const ready=this.mountAge>=(Valley.cycleReference?.data.mount.duration??1.45),pushDuration=Valley.cycleReference?.data.push.duration??.73;
        const steerTarget=ready?clamp(input.turn||0,-1,1)*.61/(1+.075*this.speed*this.speed):0;
        this.steer+=clamp((steerTarget-this.steer)*(1-Math.exp(-dt*10)),-1.5*dt,1.5*dt);
        this.hard=!!input.hard;const demand=ready&&(input.brake||input.hard)?input.hard?1:.46:0;this.brake+=(demand-this.brake)*(1-Math.exp(-dt*25));if(this.brake<.00001)this.brake=0;
        this.frontBrakeInput=this.brakeMode==="rear"?0:this.brake;this.rearBrakeInput=this.brakeMode==="front"?0:this.brake;
        const brakePower=(this.brakes[0]? .64*this.frontBrakeInput:0)+(this.brakes[1]? .36*this.rearBrakeInput:0);
        const before=this.speed;
        // Gravity acts along the road, including while coasting with no W input.
        if(ready&&this.wheels.every(Boolean))this.speed-=9.81*this.motion.grade/Math.hypot(1,this.motion.grade)*dt;
        if(this.brake&&(this.speed>.035||this.hard&&Math.abs(this.speed)>.035)){
          const amount=(this.hard?10.8:2.65/.46)*brakePower*dt;
          this.speed=Math.sign(this.speed)*Math.max(0,Math.abs(this.speed)-amount);
        }else if(ready&&input.forward&&!this.brake&&this.wheels.every(Boolean)){
          if(this.pushAge<0){this.pushAge=Math.abs(this.speed)<.35?0:pushDuration;if(this.pushAge===0){this.events.push({type:"push"});const c=Math.cos(this.yaw),s=Math.sin(this.yaw);this.pushPlant=[this.x+c*this.mountSide*.26+s*(-.16),this.y,this.z-s*this.mountSide*.26+c*(-.16)];}}
          const load=clamp((this.motion.grade-.025)/.15,0,1),top=(input.sprint?10.3:7.1)/(1+5*Math.max(0,this.motion.grade));
          if(this.pushAge>=0&&this.pushAge<pushDuration){this.pushAge+=dt;this.driveForce=1.15;}
          else this.driveForce=(input.sprint?1.65:1)*(1.85+1.4*load)*clamp(1-Math.max(0,this.speed)/top,0,1);
          this.speed+=this.driveForce*dt;
        }
        if(ready&&input.brake&&!input.hard&&this.speed<=.035&&this.brakes.some(Boolean)){
          this.reverseAge+=dt;
          if(this.reverseAge>.48)this.speed=Math.max(-.72,this.speed-.78*dt);
        }else this.reverseAge=0;
        if(!input.forward&&!input.brake&&!input.hard)this.speed*=Math.exp(-dt*(.19+(2-this.tire[0]-this.tire[1])*1.4));
        if(!this.wheels.every(Boolean))this.speed*=Math.exp(-dt*7);
        this.speed*=Math.exp(-dt*(2-this.tire[0]-this.tire[1])*.6);
        // Braking pitch is coupled to front contact and deceleration.
        const decel=Math.max(0,(before-this.speed)/dt);
        const pitchTarget=this.hard&&this.brakes[0]&&before>3.5?Math.min(.24,decel*.023):0;
        this.pitch+=(pitchTarget-this.pitch)*(1-Math.exp(-dt*(pitchTarget?8:4)));
        const travel=this.speed*dt/Math.hypot(1,this.motion.grade);
        this.frontWheelHeading=Math.atan2(globalThis.ValleyBlenderModels.bicycle_frame.anchors.steering_axis[1]*Math.sin(this.steer),Math.cos(this.steer));
        this.yawRate=this.speed/wheelbase*Math.tan(this.frontWheelHeading);
        this.yaw+=this.yawRate*dt;
        const limit=globalThis.BikeExteriorOptions?.trainingWheels ? .012:.36,target=-Math.atan(this.speed*this.yawRate/9.81);
        this.lean+=(clamp(target,-limit,limit)-this.lean)*(1-Math.exp(-dt*5));
        this.balanceOverload=(!globalThis.BikeExteriorOptions?.trainingWheels&&ready&&Math.abs(this.speed)>3&&Math.abs(target)>.48)?(this.balanceOverload??0)+dt:Math.max(0,(this.balanceOverload??0)-dt*2);
        if(this.balanceOverload>.32){this.eject(Math.abs(this.speed),"balance");this.balanceOverload=0;}
        const dx=Math.sin(this.yaw)*travel,dz=Math.cos(this.yaw)*travel;
        const hit=world.sweep?.([this.x,this.y+.4,this.z],[dx,0,dz],this);
        if(hit)this.crash(Math.abs(this.speed)*Math.max(.2,hit.incidence??1),this.speed>0);
        else{this.x+=dx;this.z+=dz;this.distance+=Math.abs(travel);}
        if(world.ground)this.y=world.ground(this.x,this.z);
        this.wheel+=this.speed*dt/radii;this.rearWheelAngle=this.wheel;this.frontWheelAngle+=this.speed*dt/(radii*Math.max(.6,Math.cos(this.frontWheelHeading??0)));this.trainingWheelAngles[0]+=(this.speed-this.yawRate*.255)*dt/.070;this.trainingWheelAngles[1]+=(this.speed+this.yawRate*.255)*dt/.070;
        this.motion.step(dt,{ready,pedaling:!!input.forward&&this.wheels.every(Boolean),braking:!!this.brake,speed:this.speed});
        this.crank=this.motion.phase;
        if(this.speed<.025&&!input.forward){this.pushAge=-1;this.pushPlant=null;}
      }else{this.speed*=Math.exp(-dt*.7);this.pitch*=Math.exp(-dt*3);this.motion.step(dt,{ready:false,pedaling:false,braking:true,speed:0});}
      if(this.dismountAge>=0&&this.dismountAge>.12)this.speed*=Math.exp(-dt*12);
      this.stepBeads(dt,world);
      world.contact?.();
    }
    stepBeads(dt,world={},rotation=null){
      const omegas=rotation??[this.speed/(radii*Math.max(.6,Math.cos(this.frontWheelHeading??0))),this.speed/radii],previous=this.previousOmegas??omegas,alphas=omegas.map((v,i)=>(v-previous[i])/dt);this.previousOmegas=omegas;
      for(const b of this.beads){
        const omega=omegas[b.axle],alpha=alphas[b.axle],d=b.axis,q=b.a.map((v,i)=>v+d[i]*b.s),worldDirection=world.beadDirection?.(b)??[d[0],d[1]*Math.cos(this.wheel)-d[2]*Math.sin(this.wheel),d[1]*Math.sin(this.wheel)+d[2]*Math.cos(this.wheel)];
        const centrifugal=omega*omega*(q[1]*d[1]+q[2]*d[2]),euler=-alpha*(-q[2]*d[1]+q[1]*d[2]),gravity=-9.81*worldDirection[1];
        let acc=gravity+centrifugal+euler;const friction=.55;
        if(Math.abs(b.v)<.001&&Math.abs(acc)<friction)b.v=0;
        else {acc-=Math.sign(Math.abs(b.v)>.001?b.v:acc)*friction;b.v=(b.v+acc*dt)*Math.exp(-dt*2.5);}
        const before=b.s;b.s+=b.v*dt;b.hit=Math.max(0,b.hit-dt);
        const stop=clamp(b.s,b.min,b.max);
        if(stop!==b.s){if(Math.abs(b.v)>.12&&b.hit===0){this.events.push({type:"bead",strength:Math.min(1,Math.abs(b.v)*.35),axle:b.axle});b.hit=.08;}b.s=stop;b.v*=-.10;}
        b.r=Math.hypot(q[1],q[2]);b.force={gravity,centrifugal,euler,omega};b.lastDelta=b.s-before;
      }
      for(let pass=0;pass<3;pass++)for(const [a,b]of this.beadPairs){const pa=a.a.map((v,k)=>v+a.axis[k]*a.s),pb=b.a.map((v,k)=>v+b.axis[k]*b.s),delta=pa.map((v,k)=>v-pb[k]),distance=Math.hypot(...delta),size=a.radius+b.radius;if(distance>=size||distance<1e-8)continue;const n=delta.map(x=>x/distance),da=n.reduce((s,v,k)=>s+v*a.axis[k],0),db=n.reduce((s,v,k)=>s+v*b.axis[k],0),den=da*da+db*db;if(den<.00001)continue;const correction=(size-distance)/den;a.s=clamp(a.s+da*correction,a.min,a.max);b.s=clamp(b.s-db*correction,b.min,b.max);const speed=a.v*da-b.v*db;if(speed<0){const impulse=-speed*1.05/den;a.v+=impulse*da;b.v-=impulse*db;}}
    }
    drain(){return this.events.splice(0);}
    feet(){
      if(Valley.cycleReference){const p=this.riderPose();return {left:p.left,right:p.right,mode:p.mode};}
      const pushDuration=.73,phase=this.crank, pedal=side=>[side*.114,.288-side*.125*Math.cos(phase),-.105-side*.125*Math.sin(phase)];
      let left=pedal(1),right=pedal(-1),mode="pedal";
      if(!this.mounted||this.mountAge<1.45){mode="mount";const t=clamp(this.mountAge/1.45,0,1);left=[.21,.055,-.17];right=[-.22,.055+.34*Math.sin(t*Math.PI),-.12];right=right.map((v,i)=>v+(pedal(-1)[i]-v)*clamp((t-.6)/.4,0,1));}
      else if(this.speed<-.025){mode="reverse";const t=this.time*5;left=[.2,.055+Math.max(0,Math.sin(t))*.055,-.11+Math.cos(t)*.19];right=[-.2,.055+Math.max(0,-Math.sin(t))*.055,-.11-Math.cos(t)*.19];}
      else if(this.pushAge>=0&&this.pushAge<pushDuration){mode="push";const t=clamp(this.pushAge/.73,0,1);left=[.21,.055+Math.pow(Math.max(0,(t-.58)/.42),2)*.18,.03-.34*Math.sin(t*Math.PI*.7)];const f=clamp((t-.66)/.34,0,1);left=left.map((v,i)=>v+(pedal(1)[i]-v)*f);}
      else if(Math.abs(this.speed)<.08){mode="rest";left=[.21,.055,-.18];}
      if(mode==="pedal")mode=this.motion.climbing?"climb":this.motion.backDriven?"downhill":this.motion.active?"pedal":"coast";
      return {left,right,mode};
    }
  }
  const definitions=()=>{
    const out={};
    for(const[name,m]of Object.entries(globalThis.ValleyBlenderModels||{}))if(name.startsWith("bicycle_"))out[name.slice(8)]={...m.source,at:m.source.at,meshes:name};
    return out;
  };
  function parking(world){
    const lodge=world.road.layout.buildings.find(b=>b.id==="muljon"),m=Valley.transform([lodge.x,lodge.y,lodge.z],0,lodge.yaw);
    // Front courtyard, outside the porch and the existing parked sedan.
    const at=Valley.point(m,[-3.7,0,lodge.d/2+5.0]);
    at[1]=Math.max(Valley.world.height(at[0],at[2]),Valley.roadview.floor(world.road,at[0],at[2],lodge.y+.6).top);
    return {at,yaw:lodge.yaw+Math.PI*.5};
  }
  function geometry(renderer){
    const out={};
    for(const[name,m]of Object.entries(globalThis.ValleyBlenderModels||{}))if(name.startsWith("bicycle_"))out[name.slice(8)]=Valley.blenderAssets.meshes(renderer,name,{body:0,gloss:name==="bicycle_dome"?48:15,steel:0});
    return out;
  }
  globalThis.Valley??={};Valley.bicycle={Bicycle,RidingMotion,Siren,gearing,definitions,parking,geometry,durations,wheelbase,radius:radii};
  if(typeof module!=="undefined")module.exports=Valley.bicycle;
})();
