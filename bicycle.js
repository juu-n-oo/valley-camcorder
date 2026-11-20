"use strict";
(() => {
  const clamp=(v,a,b)=>Math.max(a,Math.min(b,v)), tau=Math.PI*2;
  const radii=.25, wheelbase=.9, fixed=1/120;
  const durations=[1.47,1.40,1.04,1.27,.97,1.84,1.87,1.30,5.07];
  class Siren {
    constructor(){this.next=0;this.index=-1;this.held=false;this.playing=false;this.age=0;this.broken=false;this.events=[];}
    press(){
      if(this.held||this.broken)return false;
      this.held=true;this.index=this.next;this.next=(this.next+1)%9;this.age=0;this.playing=true;
      this.events.push({type:"siren-start",index:this.index,loop:this.index<8});return true;
    }
    release(){this.held=false;this.stop();}
    stop(){if(this.playing)this.events.push({type:"siren-stop"});this.playing=false;this.age=0;}
    damage(){this.broken=true;this.release();}
    advance(dt){
      if(!this.playing)return;
      this.age+=dt;
      if(this.index===8&&this.age>=durations[8])this.stop();
    }
    get light(){return this.playing&&Math.floor(this.age*9)%2===0;}
  }
  class Bicycle {
    constructor(definitions={}){
      this.x=0;this.y=0;this.z=0;this.yaw=0;this.speed=0;this.steer=0;this.wheel=0;this.crank=0;
      this.pitch=0;this.brake=0;this.hard=false;this.time=0;this.remainder=0;
      this.mounted=false;this.mountAge=0;this.pushAge=-1;this.reverseAge=0;this.siren=new Siren();
      this.parts={};this.events=[];this.distance=0;this.beats=0;this.headYaw=0;
      for(const[key,m]of Object.entries(definitions))this.parts[key]={hp:m.hp,max:m.hp,kind:m.kind,broken:false,detached:false};
      this.tire=[1,1];this.bent=[0,0];this.brakes=[true,true];this.wheels=[true,true];this.beads=[];
      for(let axle=0;axle<2;axle++)for(let i=0;i<20;i++)this.beads.push({axle,angle:i*tau/28,r:.05+(i%5)*.027,v:0,color:i%5,hit:0});
    }
    mount(){if(this.mounted||!this.wheels.every(Boolean))return false;this.mounted=true;this.mountAge=0;this.speed=0;this.pushAge=-1;return true;}
    dismount(){this.mounted=false;this.siren.release();this.brake=0;this.headYaw=0;}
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
      if(this.mounted){
        this.mountAge+=dt;
        const ready=this.mountAge>=1.45;
        const steerTarget=clamp(input.turn||0,-1,1)*.61;
        this.steer+=(steerTarget-this.steer)*(1-Math.exp(-dt*10));
        this.hard=!!input.hard;this.brake=ready&&(input.brake||input.hard)?input.hard?1:.46:0;
        const brakePower=(this.brakes[0]? .64:0)+(this.brakes[1]? .36:0);
        const before=this.speed;
        if(this.brake&&(this.speed>.035||this.hard&&Math.abs(this.speed)>.035)){
          const amount=(this.hard?10.8:2.65)*brakePower*dt;
          this.speed=Math.sign(this.speed)*Math.max(0,Math.abs(this.speed)-amount);
        }else if(ready&&input.forward&&!this.brake&&this.wheels.every(Boolean)){
          if(Math.abs(this.speed)<.15&&this.pushAge<0){this.pushAge=0;this.events.push({type:"push"});}
          if(this.pushAge>=0&&this.pushAge<.73){this.pushAge+=dt;this.speed+=1.15*dt;}
          else this.speed+=1.85*dt*clamp(1-Math.max(0,this.speed)/7.1,0,1);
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
        const travel=this.speed*dt;
        this.yaw+=this.speed/wheelbase*Math.tan(-this.steer)*dt;
        const dx=Math.sin(this.yaw)*travel,dz=Math.cos(this.yaw)*travel;
        const hit=world.sweep?.([this.x,this.y+.4,this.z],[dx,0,dz],this);
        if(hit)this.crash(Math.abs(this.speed)*Math.max(.2,hit.incidence??1),this.speed>0);
        else{this.x+=dx;this.z+=dz;this.distance+=Math.abs(travel);}
        if(world.ground)this.y=world.ground(this.x,this.z);
        this.wheel+=travel/radii;
        if(this.speed>.08&&this.pushAge>=.73&&!this.brake)this.crank+=travel/1.13*tau;
        if(this.speed<.025&&!input.forward)this.pushAge=-1;
      }else{this.speed*=Math.exp(-dt*.7);this.pitch*=Math.exp(-dt*3);}
      const omega=this.speed/radii;
      for(const b of this.beads){
        const a=b.angle+this.wheel,acc=-9.81*Math.cos(a)+omega*omega*b.r;
        b.v=(b.v+acc*dt)*Math.exp(-dt*1.8);b.r+=b.v*dt;b.hit=Math.max(0,b.hit-dt);
        const stop=clamp(b.r,.04,.186);
        if(stop!==b.r){
          if(Math.abs(b.v)>.25&&b.hit===0&&Math.abs(this.speed)>.03){this.events.push({type:"bead",strength:Math.min(1,Math.abs(b.v)*.35),axle:b.axle});b.hit=.08;}
          b.r=stop;b.v*=-.16;
        }
      }
    }
    drain(){return this.events.splice(0);}
    feet(){
      const phase=this.crank, pedal=side=>[side*.114,.288-side*.125*Math.cos(phase),-.105-side*.125*Math.sin(phase)];
      let left=pedal(1),right=pedal(-1),mode="pedal";
      if(!this.mounted||this.mountAge<1.45){mode="mount";const t=clamp(this.mountAge/1.45,0,1);left=[.21,.055,-.17];right=[-.22,.055+.34*Math.sin(t*Math.PI),-.12];right=right.map((v,i)=>v+(pedal(-1)[i]-v)*clamp((t-.6)/.4,0,1));}
      else if(this.speed<-.025){mode="reverse";const t=this.time*5;left=[.2,.055+Math.max(0,Math.sin(t))*.055,-.11+Math.cos(t)*.19];right=[-.2,.055+Math.max(0,-Math.sin(t))*.055,-.11-Math.cos(t)*.19];}
      else if(this.pushAge>=0&&this.pushAge<.73){mode="push";const t=clamp(this.pushAge/.73,0,1);left=[.21,.055+Math.pow(Math.max(0,(t-.58)/.42),2)*.18,.03-.34*Math.sin(t*Math.PI*.7)];const f=clamp((t-.66)/.34,0,1);left=left.map((v,i)=>v+(pedal(1)[i]-v)*f);}
      else if(Math.abs(this.speed)<.08){mode="rest";left=[.21,.055,-.18];}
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
    const at=Valley.point(m,[-3.7,0,lodge.d/2+2.9]);
    at[1]=Math.max(Valley.world.height(at[0],at[2]),Valley.roadview.floor(world.road,at[0],at[2],lodge.y+.6).top);
    return {at,yaw:lodge.yaw+Math.PI*.5};
  }
  function geometry(renderer){
    const out={};
    for(const[name,m]of Object.entries(globalThis.ValleyBlenderModels||{}))if(name.startsWith("bicycle_"))out[name.slice(8)]=Valley.blenderAssets.meshes(renderer,name,{body:0,gloss:name==="bicycle_dome"?48:15,steel:0});
    return out;
  }
  globalThis.Valley??={};Valley.bicycle={Bicycle,Siren,definitions,parking,geometry,durations,wheelbase,radius:radii};
  if(typeof module!=="undefined")module.exports=Valley.bicycle;
})();
