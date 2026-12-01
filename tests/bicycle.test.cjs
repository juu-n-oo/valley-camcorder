"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),vm=require("node:vm"),crypto=require("node:crypto"),path=require("node:path");
const root=path.resolve(__dirname,".."),ctx={atob,console};vm.createContext(ctx);
for(const file of ["render.js","blender-models.js","bicycle-phase-b-models.js","blender-assets.js","bicycle.js"])vm.runInContext(fs.readFileSync(path.join(root,file),"utf8"),ctx,{filename:file});
const V=vm.runInContext("Valley",ctx),{Bicycle,Siren,definitions}=V.bicycle;
const make=()=>new Bicycle(definitions()),advance=(b,seconds,input={},hz=120)=>{for(let i=0;i<Math.round(seconds*hz);i++)b.advance(1/hz,input);};
const ready=()=>{const b=make();b.mount();advance(b,1.6);return b;};
test("Original nine recordings are present and identical in browser and Unity",()=>{
 const rows=JSON.parse(fs.readFileSync(path.join(root,"blender/bicycle-audio.json")));
 assert.equal(rows.length,9);
 rows.forEach(row=>{const browser=fs.readFileSync(path.join(root,"assets/audio/bicycle",row.file)),native=fs.readFileSync(path.join(root,"unity/Assets/Valley/Source/Recorded",row.file));assert(browser.equals(native));assert.equal(crypto.createHash("sha256").update(browser).digest("hex"),row.sha256);assert(row.seconds>.5);});
});
test("Legacy base siren API plays complete one-shot recordings before the runtime RMB adapter",()=>{
 const s=new Siren();
 for(let i=0;i<9;i++){
  assert(s.press());assert.equal(s.index,i);assert.equal(s.events.at(-1).loop,false);
  s.advance(.25);s.release();assert.equal(s.playing,true);
  assert.equal(s.press(),false);assert.equal(s.index,i);s.release();
  s.advance(12);assert.equal(s.playing,false);
 }
 assert(s.press());assert.equal(s.index,0);s.damage();assert.equal(s.playing,false);assert.equal(s.press(),false);
});
test("Siren sequence survives dismount; audio end rather than rounded durations owns browser playback",()=>{
 const b=ready();for(let i=0;i<4;i++){b.siren.press();b.siren.release();b.siren.advance(12);}
 b.siren.press();assert.equal(b.siren.index,4);b.siren.stop();b.dismount();b.mount();advance(b,1.5);
 b.siren.press();assert.equal(b.siren.index,5);
 const s=new Siren();s.externalTiming=true;s.press();s.release();s.advance(100);assert(s.playing);s.stop();assert(!s.playing);
});
test("Mounted Shift W reaches a faster speed while W retains normal driving",()=>{
 const normal=ready(),sprint=ready();advance(normal,12,{forward:true});advance(sprint,12,{forward:true,sprint:true});
 assert(sprint.speed>normal.speed*1.25);assert(sprint.distance>normal.distance);
});
test("W stationary push, pedals, reverse stepping and steering have distinct states",()=>{
 const b=ready();assert.equal(b.feet().mode,"rest");const heading=b.yaw;
 advance(b,.4,{turn:1});assert(b.steer>.5);assert.equal(b.yaw,heading);
 advance(b,.3,{forward:true});assert.equal(b.feet().mode,"push");
 advance(b,2,{forward:true});assert.equal(b.feet().mode,"pedal");assert(b.distance>1);
 advance(b,3,{hard:true});assert(Math.abs(b.speed)<.03);
 advance(b,2,{brake:true});assert(b.speed<-.3);assert.equal(b.feet().mode,"reverse");
});
test("Fixed-step driving is stable at 30, 60 and 120 display frames",()=>{
 const results=[30,60,120].map(hz=>{const b=make();b.mount();advance(b,1.6,{},hz);advance(b,6,{forward:true,turn:.25},hz);advance(b,1.2,{brake:true},hz);return [b.x,b.z,b.yaw,b.speed,b.crank];});
 for(const a of results.slice(1))a.forEach((v,i)=>assert(Math.abs(v-results[0][i])<1e-8));
});
test("Hard front brake causes rear lift and failed brakes alter stopping distance",()=>{
 const soft=ready(),hard=ready(),broken=ready();for(const b of [soft,hard,broken]){advance(b,8,{forward:true});}
 broken.damage("front_brake",80);broken.damage("rear_brake",80);
 const start=soft.distance;
 advance(soft,.3,{brake:true});advance(hard,.3,{hard:true});advance(broken,.3,{hard:true});
 assert(hard.speed<soft.speed);assert(soft.speed<broken.speed);assert(hard.pitch>.05);assert(soft.distance>start);
});
test("Spoke beads slide under gravity and collide audibly at the ends",()=>{
 const b=make(),top=b.beads[0],bottom=b.beads[14];top.r=.13;bottom.r=.08;
 advance(b,.5);assert(top.r<.08);assert(bottom.r>.15);
 b.mount();advance(b,1.5);advance(b,4,{forward:true});assert(b.drain().some(e=>e.type==="bead"));
 for(const bead of b.beads)assert(bead.r>=.04&&bead.r<=.186);
});
test("Accumulated damage independently deflates tyres, bends rims and breaks accessories",()=>{
 const b=ready();b.damage("front_tire",30);assert(b.tire[0]<.6&&b.tire[1]===1);
 b.damage("rear_rim",55);assert(b.bent[1]>.4&&!b.parts.rear_rim.detached);
 b.damage("basket",20);assert(!b.parts.basket.broken);b.damage("basket",30);assert(b.parts.basket.detached);
 b.siren.press();b.damage("siren",40);assert(b.siren.broken&&!b.siren.playing);
 b.damage("front_brake",80);assert(!b.brakes[0]&&b.brakes[1]);
});
test("A severe collision ejects rider and can release the wheel assembly",()=>{
 const b=ready();b.speed=7;b.crash(7);assert(!b.mounted);assert(b.drain().some(e=>e.type==="eject"));assert(!b.wheels[0]);assert.equal(b.mount(),false);
});
test("Blender components preserve hollow bicycle layout and rider-relative controls",()=>{
 const d=definitions();assert(Object.keys(d).length>=48);
 const a=V.blenderAssets.get("bicycle_frame").anchors;
 assert(a.right_button[0]<a.right_grip[0]+.1&&a.right_button[0]<0);assert(a.left_horn[0]>0);
 assert(Math.abs(a.front[2]-a.rear[2]-V.bicycle.wheelbase)<1e-6);
 for(const key of ["steering","basket","front_rim","rear_rim","front_tire","rear_tire","left_lever","right_lever","siren","dome","button","siren_wire","training_left","training_right"]){
  assert(d[key],key);const m=V.blenderAssets.get("bicycle_"+key);assert(m.parts.every(p=>p.shape.indices.length>0));
 }
 assert.equal(d.basket.parent,"steering");assert.equal(d.button.parent,"steering");
 for(const [key,v]of Object.entries(d))assert(v.hp>0&&v.at.length===3&&v.at.every(Number.isFinite),key);
});
