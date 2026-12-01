"use strict";
(() => {
  const {transform,multiply,point,direction,minus,plus,times,clamp}=Valley;
  class WorldBicycle {
    constructor(renderer,world){
      this.renderer=renderer;this.world=world;this.models=Valley.bicycle.geometry(renderer);this.defs=Valley.bicycle.definitions();
      this.colliders=Object.fromEntries(Object.entries(this.defs).map(([k,d])=>[k,Valley.blenderAssets.get(d.meshes).parts.map(p=>Valley.world.meshCollider(p.shape,0))]));
      const palette=[[.78,.11,.14],[.93,.78,.14],[.12,.48,.75],[.2,.63,.38]];
      for(const key of ["training_left","training_right"]){
        const tint=palette[Math.floor(Math.random()*palette.length)];
        this.models[key]=Valley.blenderAssets.get("bicycle_"+key).parts.map(({slot,shape})=>{
          const vertices=new Float32Array(shape.vertices);
          for(let i=0;i<vertices.length;i+=11)if(Math.max(...vertices.slice(i+8,i+11))>.45)vertices.set(tint,i+8);
          return renderer.mesh({vertices,indices:shape.indices},slot==="gloss"?15:0);
        });
      }
      this.sim=new Valley.bicycle.Bicycle(this.defs);const park=Valley.bicycle.parking(world);
      [this.sim.x,this.sim.y,this.sim.z]=park.at;this.sim.yaw=park.yaw;
      this.sirens=typeof Audio==="undefined"?[]:Array.from({length:9},(_,i)=>{const a=new Audio("assets/audio/bicycle/bicycle-siren-"+i+".mp3");a.preload="auto";return a});
      this.sim.siren.externalTiming=this.sirens.length>0;
      this.exit=null;this.ridden=false;this.debris=[];this.audio=null;this.ragdoll=null;this.lastBead=0;
    }
    get riding(){return this.sim.mounted;}
    get near(){return p=>Math.hypot(p.x-this.sim.x,p.feet-this.sim.y,p.z-this.sim.z)<1.8;}
    matrix(){const b=this.sim;return multiply(transform([b.x,b.y,b.z],-Math.atan(b.motion.grade),b.yaw),multiply(transform([0,.25,.465],b.pitch),transform([0,-.25,-.465])));}
    steered(p){const b=this.sim;const pivotCoord=Valley.bicycleContact.steeringPivot(),m=multiply(transform(pivotCoord,0,b.steer),transform(times(pivotCoord,-1)));return point(m,p);}
    mount(player){
      const m=this.matrix(),delta=minus([player.x,player.feet,player.z],[m[12],m[13],m[14]]),origin=[0,4,8].map(i=>Valley.dot(delta,[m[i],m[i+1],m[i+2]]));
      if(!this.sim.mount(origin[0]<0?-1:1,origin))return false;this.exit=null;
      this.from=[player.x,player.feet,player.z];this.wasHolstered=player.holstered;player.holstered=true;
      this.viewFrom=[player.x,(player.viewBase??player.feet)+(player.eyeHeight??1.51),player.z];
      this.sim.headYaw=Math.atan2(Math.sin(player.yaw-(Math.PI-this.sim.yaw)),Math.cos(player.yaw-(Math.PI-this.sim.yaw)));
      player.vx=player.vy=player.vz=0;player.prone=false;this.ridden=true;return true;
    }
    dismount(player){
      if(this.exit)return true;
      if(Math.abs(this.sim.speed)>1.2||this.sim.mountAge<Valley.cycleReference.data.mount.duration)return false;
      const m=this.matrix(),side=this.sim.mountSide;
      for(const exitSide of [side,-side]){
        const at=point(m,[exitSide*.54,0,0]),floor=Valley.roadview.floor(this.world.road,at[0],at[2],this.sim.y+.6).top;
        at[1]=Math.max(Valley.world.height(at[0],at[2]),floor);
        if(!Valley.roadview.walkable(this.world.road,at[0],at[2],at[1],.28,1.64))continue;
        this.sim.beginDismount(exitSide);this.exit={at,side:exitSide};this.stop();return true;
      }return false;
    }
    finishDismount(player){
      const at=this.exit.at;
      if(!Valley.roadview.walkable(this.world.road,at[0],at[2],at[1],.28,1.64)){this.sim.dismountAge=-1;this.exit=null;return;}
      this.sim.dismount();this.stop();[player.x,player.feet,player.z]=at;
      player.viewBase=player.ground=at[1];player.eyeHeight=1.51;player.holstered=this.wasHolstered;this.exit=null;this.viewFrom=null;
    }
    stop(){this.sim.siren.release();this.sim.siren.stop();for(const a of this.sirens){a.pause();a.currentTime=0;}}
    update(dt,keys,player,audio,onFall){
      this.audio=audio;
      const b=this.sim;
      Valley.bicycleRev04?.updateButton?.(this,dt,keys);
      if(b.mounted&&b.dismountAge<0){
        const j=false;
        if(j&&!this.hornHeld)this.tone(510,.38,.17);this.hornHeld=j;
      }
      b.hornPressure=(b.hornPressure??0)+((this.hornHeld?1:0)-(b.hornPressure??0))*(1-Math.exp(-dt*18));
      b.sirenPressure=(b.sirenPressure??0)+((b.siren.held?1:0)-(b.sirenPressure??0))*(1-Math.exp(-dt*22));
      b.advance(dt,{forward:keys.has("KeyW"),sprint:keys.has("ShiftLeft")||keys.has("ShiftRight"),turn:Number(keys.has("KeyA"))-Number(keys.has("KeyD")),brake:keys.has("KeyS"),hard:keys.has("Space")},{
        ground:(x,z)=>Valley.bicycleContact.install(this).ground(x,z,b.y),
        contact:()=>Valley.bicycleContact.install(this).solve(),
        beadDirection:bead=>Valley.bicycleRev04.beadDirection(this,bead),
        sweep:(from,delta)=>{
          if(Math.hypot(...delta)<.000001)return null;
          const ray=times(delta,1+.45/Math.hypot(...delta));
          for(const box of Valley.roadview.boxesNear(this.world.road,from[0],from[2],1.2)){
            if(box.noWalk||box.top<from[1]-.15||box.bottom>from[1]+.5)continue;
            const hit=Valley.roadview.hitBox(box,from,ray,1,.09);
            if(hit){this.lastCollisionNormal=hit.normal;return {incidence:Math.abs(Valley.dot(Valley.unit(delta),hit.normal))};}
          }
          return null;
        }
      });
      for(const e of b.drain()){
        if(e.type==="siren-start")this.playSiren(e);
        if(e.type==="siren-stop")this.stopAudio();
        if(e.type==="bead"&&b.time-this.lastBead>.012){this.lastBead=b.time;this.noise(.035,e.strength*.1,1700);}
        if(e.type==="crash")this.noise(.65,Math.min(.9,e.strength*.15),700);
        if(e.type==="fracture")this.breakPart(e.part);
        if(e.type==="detach-wheel"){this.breakPart(e.axle===0?"front_tire":"rear_tire");}
        if(e.type==="eject"){
          this.stop();this.makeRagdoll(player,e.force,e.cause);player.holstered=this.wasHolstered;onFall?.(e.force);
        }
      }
      if(b.mounted){
        const t=clamp(b.mountAge/Valley.cycleReference.data.mount.duration,0,1),ease=t*t*(3-2*t),at=point(this.matrix(),[0,0,-.22]);
        player.x=this.from[0]+(at[0]-this.from[0])*ease;player.z=this.from[2]+(at[2]-this.from[2])*ease;
        player.feet=player.viewBase=b.y;player.eyeHeight=1.51;player.ground=b.y;
        player.yaw=Math.PI-b.yaw+b.headYaw;player.grounded=true;
        player.vx=player.vz=player.vy=0;
        if(this.exit&&b.dismountAge>=Valley.cycleReference.data.dismount.duration)this.finishDismount(player);
      }
      this.updateDebris(dt);
      if(this.ragdoll){
        this.stepRagdoll(dt);
        if(this.ragdoll && this.ragdoll.age<3.2){
          const head=this.ragdoll.p[0],hip=this.ragdoll.p[2];
          player.x=hip[0];player.z=hip[2];player.vx=player.vy=player.vz=0;
          player.feet=player.viewBase=head[1]-1.49;player.eyeHeight=1.49;
        }else if(this.ragdoll && !this.ragdoll.recovered){
          const hip=this.ragdoll.p[2],floor=Math.max(Valley.world.height(hip[0],hip[2]),Valley.roadview.floor(this.world.road,hip[0],hip[2],hip[1]+.4).top);
          player.x=hip[0]+.45;player.z=hip[2];player.feet=player.viewBase=player.ground=floor;player.eyeHeight=1.43;player.holstered=this.wasHolstered;
          this.ragdoll.recovered=true;
        }
      }
    }
    stopAudio(){for(const a of this.sirens){a.pause();a.currentTime=0;}}
    tone(hz,span,volume){if(this.audio?.context)this.audio.note(this.audio.context.currentTime,span,"square",[hz,hz*.77],volume,1800);}
    noise(span,volume,hz){if(this.audio?.context)this.audio.hiss(this.audio.context.currentTime,span,hz,volume);}
    partMatrix(key){
      const b=this.sim,d=this.defs[key];let at=d.at.slice(),pitch=0,yaw=0,roll=0,scale=1;
      if(/^(front|rear)_(rim|tire)$/.test(key)){pitch=b.wheel;roll=Math.sin(b.wheel*2)*b.bent[key.startsWith("front")?0:1]*.14;}
      if(key==="crank")pitch=b.crank;
      if(key.startsWith("pedal_")){const s=key.endsWith("left")?1:-1;at=[s*.114,.288-s*.125*Math.cos(b.crank),-.105-s*.125*Math.sin(b.crank)];}
      if(key.startsWith("training_")&&!key.includes("arm"))pitch=b.wheel*3;
      if(key.endsWith("_lever"))yaw=(key.startsWith("left")?-1:1)*b.brake*.42;
      if(key.includes("_caliper_"))roll=(key.endsWith("left")?1:-1)*b.brake*.21;
      if(key==="button"&&b.siren.held)at[1]-=.005;
      let local=transform(at,pitch,yaw,roll,scale);
      const steered=key==="steering"||this.isSteered(key);
      if(steered){
        const pivot=Valley.bicycleContact.steeringPivot();
        const base=multiply(transform(pivot,0,b.steer),transform(times(pivot,-1)));
        local=multiply(base,local);
      }
      if(key.endsWith("_tire"))local[5]*=.74+.26*b.tire[key.startsWith("front")?0:1];
      if(key==="horn"&&this.hornHeld)local[5]*=.74;
      return multiply(this.matrix(),local);
    }
    isSteered(key){let p=this.defs[key]?.parent;while(p){if(p==="steering")return true;p=this.defs[p]?.parent;}return false;}
    draw(){
      const out=[],b=this.sim;
      for(const[key,meshes]of Object.entries(this.models)){
        if(key.startsWith("bead_")||key.startsWith("rider_")||b.parts[key]?.detached)continue;
        const matrix=this.partMatrix(key);
        for(const mesh of meshes)out.push({mesh,matrix});
        if(key==="dome"&&b.siren.light)for(const mesh of meshes)out.push({mesh,matrix,effect:{glow:1}});
      }
      for(const bead of b.beads){
        if(!b.wheels[bead.axle])continue;
        const number=Math.round(bead.angle*28/(Math.PI*2))%28,side=number%2?1:-1;
        const angle=number*Math.PI*2/28,lace=angle+side*.15;
        const hub=[side*.027,.029*Math.cos(lace),.029*Math.sin(lace)],tip=[side*.009,.199*Math.cos(angle),.199*Math.sin(angle)];
        const t=Math.max(0,Math.min(1,(bead.r-.029)/.170)),at=hub.map((v,i)=>v+(tip[i]-v)*t);
        const x=Valley.unit(tip.map((v,i)=>v-hub[i])),z=Valley.unit(Valley.cross(x,[0,1,0])),y=Valley.cross(z,x);
        const align=new Float32Array([...x,0,...y,0,...z,0,...at,1]);
        const matrix=multiply(this.partMatrix((bead.axle===0?"front":"rear")+"_rim"),align);
        for(const mesh of this.models["bead_"+bead.color])out.push({mesh,matrix});
      }
      if(b.mounted&&!Valley.Yunmi)out.push(...this.rider());
      for(const d of this.debris)for(const mesh of d.meshes)out.push({mesh,matrix:multiply(transform(d.at,d.age*2,d.age*3,d.age*4),d.matrix)});
      if(this.ragdoll&&!Valley.Yunmi)out.push(...this.drawRagdoll());
      return out;
    }
    rider(){
      const out=[],b=this.sim,feet=b.feet(),m=this.matrix();
      for(const side of [-1,1]){
        const h=b.motion.hip,hip=[side*.11+h[0],.88+h[1],-.255+h[2]],foot=side>0?feet.left:feet.right;
        const delta=minus(foot,hip),len=Math.hypot(...delta),axis=Valley.unit(delta);
        const x=(.42*.42-.43*.43+len*len)/(2*Math.max(.01,len));
        const pole=Valley.unit(minus([side*.3,0,1],times(axis,Valley.dot([side*.3,0,1],axis))));
        const knee=plus(plus(hip,times(axis,x)),times(pole,Math.sqrt(Math.max(.0001,.42*.42-x*x))));
        out.push(...this.segment("rider_thigh",point(m,hip),point(m,knee),.42));
        out.push(...this.segment("rider_shin",point(m,knee),point(m,foot),.43));
        for(const mesh of this.models.rider_boot)out.push({mesh,matrix:multiply(m,transform(foot))});
      }
      return out;
    }
    segment(key,a,b,rest){
      const up=Valley.unit(minus(b,a)),right=Valley.unit(Valley.cross(up,[0,0,1])),forward=Valley.cross(right,up);
      const m=transform(times(plus(a,b),.5));
      m.set([...right,0],0);m.set([...times(up,Math.hypot(...minus(b,a))/rest),0],4);m.set([...forward,0],8);
      return this.models[key].map(mesh=>({mesh,matrix:m}));
    }
    riderFrame(){return Valley.cycleAnatomy.frame(this.sim.riderPose(),p=>this.steered(p),{horn:this.sim.hornPressure??0});}
    riderEye(player){
      const b=this.sim,m=this.matrix(),frame=this.riderFrame(),sway=b.motion.camera;
      let eye=point(m,plus(frame.eye,[sway.x,sway.y,0]));
      const entering=Valley.cycleReference.smooth(b.mountAge/.45);
      if(this.viewFrom&&entering<1)eye=eye.map((v,i)=>this.viewFrom[i]+(v-this.viewFrom[i])*entering);
      if(this.exit&&b.dismountAge>=0){
        const duration=Valley.cycleReference.data.dismount.duration;
        const settle=Valley.cycleReference.smooth((b.dismountAge-(duration-.42))/.42);
        const standing=plus(this.exit.at,[0,1.51,0]);eye=eye.map((v,i)=>v+(standing[i]-v)*settle);
      }
      return eye;
    }
    camera(player,aspect){
      const b=this.sim,pose=b.riderPose(),s=b.motion.camera,settle=Valley.cycleReference.smooth(b.mountAge/.45);
      // The actual neck/head drives eye translation; the player's free gaze stays independent.
      const head=pose.head??[0,0,0],eye=this.riderEye(player);
      return Valley.camera(eye,player.yaw,
        player.pitch+s.pitch,57,aspect,s.roll);
    }
    hands(toy,aspect){
      if(!this.riding)return[];
      return Valley.firstPerson.bicycleHands(toy,this.riderFrame(),this.matrix(),
        {siren:this.sim.sirenPressure??0,horn:this.sim.hornPressure??0,brake:this.sim.brake,steered:p=>this.steered(p)});
    }

    trace(from,to){
      let best=null;const delta=minus(to,from);
      for(const[key,d]of Object.entries(this.defs)){
        if(key.startsWith("bead")||key.startsWith("rider")||this.sim.parts[key]?.detached)continue;
        const matrix=this.partMatrix(key);
        for(const shape of this.colliders[key]){
          const inv=p=>{const q=minus(p,[matrix[12],matrix[13],matrix[14]]);return[0,4,8].map(i=>Valley.dot(q,[matrix[i],matrix[i+1],matrix[i+2]]));};
          const start=inv(from),end=inv(to);
          const hit=Valley.world.meshHit([shape],start,end,minus(end,start),1,"bicycle",true);
          if(hit&&(!best||hit.fraction<best.fraction))best={...hit,at:point(matrix,hit.at),normal:Valley.unit(direction(matrix,hit.normal)),key,bicycle:this,kind:"bicycle"};
        }
      }
      return best;
    }
    hit(hit,energy,velocity){
      this.sim.damage(hit.key,energy*24,Math.hypot(...velocity)*.17);
      if(this.riding&&energy>.65)this.sim.eject(Math.abs(this.sim.speed)+3,"projectile");
      this.noise(.08,.2,1200);
    }
    breakPart(key){
      if(!this.models[key])return;
      this.sim.parts[key].detached=true;
      const matrix=this.partMatrix(key),origin=point(matrix,[0,0,0]);
      const bins=Array.from({length:6},()=>[]);
      for(const {slot,shape}of Valley.blenderAssets.get("bicycle_"+key).parts){
        const groups=Array.from({length:6},()=>[]);
        for(let i=0;i<shape.indices.length;i+=3){
          const ids=Array.from(shape.indices.slice(i,i+3)),center=ids.reduce((p,id)=>p.map((v,j)=>v+shape.vertices[id*11+j]/3),[0,0,0]);
          const bin=Math.min(5,Number(center[0]>0)+Number(center[1]>0)*2+Number(center[2]>0)*2);
          groups[bin].push(...ids);
        }
        groups.forEach((indices,i)=>{if(indices.length)bins[i].push(this.renderer.mesh({vertices:shape.vertices,indices},slot==="gloss"?15:0));});
      }
      for(const meshes of bins)if(meshes.length){
        const basis=matrix.slice();basis[12]=basis[13]=basis[14]=0;
        this.debris.push({key,meshes,matrix:basis,at:origin.slice(),velocity:[(Math.random()-.5)*3,1+Math.random()*2,(Math.random()-.5)*3],age:0});
      }
    }
    updateDebris(dt){for(const d of this.debris){d.age+=dt;d.velocity[1]-=9.81*dt;d.at=plus(d.at,times(d.velocity,dt));const ground=Valley.world.height(d.at[0],d.at[2]);if(d.at[1]<ground){d.at[1]=ground;d.velocity=d.velocity.map((v,i)=>i===1?Math.abs(v)*.22:v*.7);}}this.debris=this.debris.filter(d=>d.age<22);}
    makeRagdoll(player,force){
      const m=this.matrix(),nodes=[[0,1.43,-.18],[0,1.14,-.2],[0,.88,-.25],[.2,1.25,-.17],[.3,1.04,.05],[.27,1.01,.28],[-.2,1.25,-.17],[-.3,1.04,.05],[-.27,1.01,.28],[.11,.86,-.25],[.2,.52,.02],[.14,.14,-.12],[-.11,.86,-.25],[-.2,.52,.02],[-.14,.14,-.12]];
      const vel=direction(m,[0,2.2,Math.max(3,force)]),p=nodes.map(v=>point(m,v));
      const links=[[0,1],[1,2],[1,3],[3,4],[4,5],[1,6],[6,7],[7,8],[2,9],[9,10],[10,11],[2,12],[12,13],[13,14]];
      this.ragdoll={p,previous:p.map(v=>minus(v,times(vel,1/120))),links:links.map(([a,b])=>[a,b,Math.hypot(...minus(p[a],p[b]))]),age:0,acc:0};
    }
    stepRagdoll(dt){
      const r=this.ragdoll;r.age+=dt;r.acc+=dt;
      while(r.acc>=1/120){
        r.acc-=1/120;
        for(let i=0;i<r.p.length;i++){const p=r.p[i],prev=r.previous[i];r.previous[i]=p.slice();r.p[i]=plus(plus(p,times(minus(p,prev),.996)),[0,-9.81/14400,0]);}
        for(let j=0;j<9;j++)for(const[a,b,len]of r.links){const d=minus(r.p[b],r.p[a]),span=Math.hypot(...d);const correction=times(d,(span-len)/Math.max(.0001,span)*.5);r.p[a]=plus(r.p[a],correction);r.p[b]=minus(r.p[b],correction);}
        for(let i=0;i<r.p.length;i++){const p=r.p[i],floor=Math.max(Valley.world.height(p[0],p[2]),Valley.roadview.floor(this.world.road,p[0],p[2],p[1]+.2).top)+.07;if(p[1]<floor){p[1]=floor;r.previous[i][0]=p[0]+(r.previous[i][0]-p[0])*.7;r.previous[i][2]=p[2]+(r.previous[i][2]-p[2])*.7;}}
      }
      if(r.age>12)this.ragdoll=null;
    }
    drawRagdoll(){const out=[],r=this.ragdoll;for(const[a,b]of r.links){let key="rider_forearm",len=.296;if(a===1&&b===2){key="rider_torso";len=.43;}else if([9,12].includes(a)){key="rider_thigh";len=.42;}else if([10,13].includes(a)){key="rider_shin";len=.43;}else if([3,6].includes(a)){key="rider_upper_arm";len=.325;}out.push(...this.segment(key,r.p[a],r.p[b],len));}return out;}
  }
  Valley.bicycle.World=WorldBicycle;
})();
