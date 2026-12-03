"use strict";
const vm=require("node:vm"),core=require("./cover12-fixture.cjs"),{V,renderer,recipe}=core,hulls=vm.runInContext("NajinNativeHulls05",core.ctx);
let toy;
function ready(kind="rifle",{speed=2.6,grade=0,yaw=0,armed=true,aim=0,water=-100,swim=false}={}){
 const f=core.ready(kind,{yaw});Object.assign(f.p.swim,{active:swim,amount:swim?1:0,phase:0,power:0,depth:0,diving:false});Object.assign(f.p,{ownsLauncher:armed,holstered:!armed,grounded:!swim,longGunTwoHand10:true});f.a.weaponAim05=aim;
 f.travel=V.unit(V.direction(f.a.root(f.p,f.b),[0,0,-1]));f.grade=grade;f.base=grade?10:0;f.floor=(x,z)=>f.base+grade*(x*f.travel[0]+z*f.travel[2]);
 const vertices=[];for(const[x,z]of[[-100,-100],[100,-100],[-100,100],[100,100]])vertices.push(x,f.floor(x,z),z,0,1,0,0,0,1,1,1);
 const mesh=renderer.mesh({vertices:Float32Array.from(vertices),indices:Uint32Array.from([0,2,1,1,2,3])});f.b.world={...f.b.world,solid:[mesh],contactSolid:[mesh]};delete f.b.contact;
 V.world.waterLevel=()=>water;f.p.feet=f.p.ground=f.floor(f.p.x,f.p.z);f.p.vx=f.travel[0]*speed;f.p.vz=f.travel[2]*speed;return f;
}
function step(f,dt=1/60){f.p.x+=f.p.vx*dt;f.p.z+=f.p.vz*dt;if(!f.p.swim.active)f.p.feet=f.p.ground=f.floor(f.p.x,f.p.z);f.a.update(dt,f.p,f.b,false);return f.render();}
function advance(f,frames=90){for(let i=0;i<frames;i++)step(f);return f;}
function weapon(f){
 if(!toy){toy=V.launcher.build(renderer);toy.weaponSupport.weaponGrip05=true;toy.rifle=V.rifle.build(renderer);toy.spiral=V.spiral.build(renderer);}
 const kind=f.a.weaponKind05,model=kind==="rifle"?V.rifle:kind==="smg"?V.spiral:V.launcher,aim=f.a.weaponAim05,cam=V.bicycleRev04.walkingCamera(f.a,f.p,f.b,1.5,56-11*aim),swim=f.p.swim,raw=model.pose(aim,0,0,0,{slide:0,lift:0,twist:0},null,0,swim,1.5,null,null),loaded=kind==="smg"?V.spiral.newMagazine():{cars:[0,1,2,3,4,5],belt:0},probe=m=>model.assemble(toy,m,loaded,null,null,swim,{angle:0,position:1,on:true},0,null,aim),m=f.a.weaponPose(raw,model,kind,aim,cam,probe),held=probe(m);
 V.pistolStance08.prepareHeld(f.a,held,cam);V.weaponRun09.prepareHeld(f.a,held,cam);f.a.fitHeld(held,cam);f.a.weaponWrists={};for(const h of held.opaque)if(h.palette)f.a.weaponWrists[h.handSide]=V.point(V.multiply(cam.toWorld,h.matrix),[0,0,0]);f.render();
 let low=Infinity;for(const h of held.opaque)if(!h.palette&&!h.effect){const shape=V.meshSources.get(h.mesh);if(!shape)continue;const world=V.multiply(cam.toWorld,h.matrix??V.transform([0,0,0]));for(let i=0;i<shape.vertices.length;i+=11)low=Math.min(low,world[1]*shape.vertices[i]+world[5]*shape.vertices[i+1]+world[9]*shape.vertices[i+2]+world[13]);}
 return{m,cam,held,low,model,world:V.multiply(cam.toWorld,m)};
}
function metrics(f){
 const rows=[],root=f.a.root(f.p,f.b),at=i=>Array.from(f.a.bodyMats[i].slice(12,15));
 for(const side of[-1,1]){const h=at(side<0?7:9),k=at(side<0?8:10),a=at(side<0?19:20),bone=side<0?19:20,mat=V.multiply(root,f.a.bodyMats[bone]);let sole=Infinity;for(const p of hulls.groups.find(x=>x.bone===bone).points){const w=V.point(mat,p);sole=Math.min(sole,w[1]-f.floor(w[0],w[2]));}rows.push({side,flex:Math.acos(V.clamp(V.dot(V.unit(V.minus(k,h)),V.unit(V.minus(a,k))),-1,1))*180/Math.PI,stance:f.a.__freeFeet05?.[side]?.stance,hip:at(0)[1],ankle:a,sole});}
 return rows;
}
module.exports={...core,ready,step,advance,weapon,metrics};
