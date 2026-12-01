"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),vm=require("node:vm"),path=require("node:path");
const root=path.resolve(__dirname,".."),context={atob,console};vm.createContext(context);
for(const f of ["render.js","blender-models.js","bicycle-phase-b-models.js","blender-assets.js","bicycle.js","movement-sound.js"])vm.runInContext(fs.readFileSync(path.join(root,f),"utf8"),context,{filename:f});
const V=vm.runInContext("Valley",context),{Bicycle}=V.bicycle;
function run(b,seconds,input={},ground=()=>0,hz=120){for(let i=0;i<Math.round(seconds*hz);i++)b.advance(1/hz,input,{ground});}
function ready(){const b=new Bicycle();b.mount();run(b,1.6);return b;}
test("Uphill pedaling raises the hips, lowers cadence and increases breathing effort",()=>{
 const flat=ready(),hill=ready();flat.speed=hill.speed=4;
 run(flat,5,{forward:true});run(hill,5,{forward:true},(x,z)=>z*Math.tan(Math.PI/18));
 assert(hill.speed>0&&hill.speed<flat.speed);assert(hill.motion.rpm<flat.motion.rpm*.65);
 assert(hill.motion.standing>.98&&hill.motion.hip[1]>.13);assert.equal(hill.feet().mode,"climb");assert(hill.motion.effort>.9);
 for(const [side,foot]of [[1,hill.feet().left],[-1,hill.feet().right]]){
   assert(Math.abs(foot[1]-(.288-side*.125*Math.cos(hill.crank)))<1e-10);
   assert(Math.abs(foot[2]-(-.105-side*.125*Math.sin(hill.crank)))<1e-10);
 }
});
test("Cresting a continuous hill smoothly returns the rider to the saddle",()=>{
 const b=ready();b.speed=4;let crest=Infinity;
 const ground=(x,z)=>.12*Math.min(z,crest);run(b,4,{forward:true},ground);
 assert(b.motion.standing>.98);crest=b.z;const before=b.motion.standing;
 run(b,1/30,{forward:true},ground);assert(Math.abs(b.motion.standing-before)<.1);
 run(b,3,{forward:true},ground);assert(b.motion.standing<.003&&b.motion.hip[1]<.001);
 assert.equal(b.feet().mode,"pedal");assert(b.motion.effort<.4);
});
test("Unpowered downhill acceleration increases with grade while the freewheel leaves pedals still",()=>{
 const gentle=ready(),steep=ready();
 run(gentle,4,{},(x,z)=>-.05*z);run(steep,4,{},(x,z)=>-.15*z);
 assert(gentle.speed>1);assert(steep.speed>gentle.speed*2);
 for(const b of [gentle,steep]){assert.equal(b.driveForce,0);assert(!b.motion.active&&!b.motion.backDriven);assert.equal(b.crank,0);assert.equal(b.motion.rpm,0);assert.equal(b.feet().mode,"coast");assert.equal(b.motion.effort,0);}
 const crank=steep.crank;run(steep,2,{hard:true},(x,z)=>-.15*z);
 assert(Math.abs(steep.speed)<.04);assert(!steep.motion.backDriven&&steep.motion.rpm<.01);assert(steep.crank-crank<2);
});
test("Engaging W while already coasting engages the pedals without a stationary push",()=>{
 const b=ready();run(b,3,{},(x,z)=>-.12*z);assert.equal(b.pushAge,-1);
 run(b,.5,{forward:true},(x,z)=>-.12*z);assert(b.pushAge>=.73);assert(b.motion.active);assert(!b.motion.backDriven);
});
test("Pedal camera sway stays small, stronger uphill, and settles at rest without changing head look",()=>{
 const b=ready();b.headYaw=.9;b.speed=3;let flat=0,hill=0;
 for(let i=0;i<240;i++){run(b,1/120,{forward:true});flat=Math.max(flat,Math.abs(b.motion.camera.y));}
 for(let i=0;i<480;i++){run(b,1/120,{forward:true},(x,z)=>z*.16);hill=Math.max(hill,Math.abs(b.motion.camera.y));const c=b.motion.camera;assert(Math.abs(c.roll)<.009&&Math.abs(c.pitch)<.01);}
 assert(flat>.003&&hill>flat*1.5&&hill<.01);assert.equal(b.headYaw,.9);
 run(b,3,{hard:true});assert(Math.abs(b.motion.camera.y)<1e-9);
});
test("Hill driving, posture, passive pedaling and camera phase are fixed-step stable",()=>{
 const rows=[30,60,120].map(hz=>{const b=ready();b.speed=3;run(b,3,{forward:true},(x,z)=>.15*z,hz);run(b,3,{},(x,z)=>-.12*z,hz);return [b.z,b.speed,b.crank,b.motion.standing,b.motion.rpm,b.motion.camera.y];});
 for(const row of rows.slice(1))row.forEach((v,i)=>assert(Math.abs(v-rows[0][i])<1e-9));
});
test("Cycling effort selects the recorded hard breaths uphill and recovers downhill",()=>{
 const audio=new V.MovementSound({},null,()=>.5),played=[];audio.play=(bank)=>{played.push(bank);return .5;};
 for(let i=0;i<240;i++)audio.breathe(1/60,.98,false,true);
 assert(played.includes("runBreathHard"));const first=played.length;
 for(let i=0;i<360;i++)audio.breathe(1/60,0,false,true);
 assert(played.slice(first).includes("recoveryBreath")&&played.slice(first).includes("deepBreath"));
 audio.breathe(1,1,true,true);assert.equal(audio.load,0);
});
test("Very slow rolling still begins with the original foot push",()=>{
 const b=ready();b.speed=.2;run(b,.1,{forward:true});assert.equal(b.feet().mode,"push");
 run(b,1,{forward:true});assert.equal(b.feet().mode,"pedal");
});
