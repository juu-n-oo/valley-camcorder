"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),vm=require("node:vm"),path=require("node:path");
const context={};vm.createContext(context);
for(const f of ["render.js","sunlight.js"])vm.runInContext(fs.readFileSync(path.join(__dirname,"..",f),"utf8"),context,{filename:f});
const V=vm.runInContext("Valley",context),light=V.sunlight.direction;
const yaw=Math.atan2(light[0],-light[2]),pitch=Math.asin(light[1]);
test("Looking into the sun centers the optical source; translation does not move a distant sun",()=>{
 const a=V.sunlight.project(V.camera([0,1.7,0],yaw,pitch,60,4/3));
 const b=V.sunlight.project(V.camera([248,57,-382],yaw,pitch,60,4/3));
 for(const p of [a,b]){assert(Math.abs(p.uv[0]-.5)<1e-6&&Math.abs(p.uv[1]-.5)<1e-6);assert(p.fade>.999);}
});
test("Looking away or submerging the lens suppresses sunlight effects",()=>{
 assert.equal(V.sunlight.project(V.camera([0,0,0],yaw+Math.PI,-pitch,60,4/3)).fade,0);
 assert.equal(V.sunlight.project(V.camera([0,0,0],yaw,pitch,60,4/3),1).fade,0);
});
test("Sun source follows head roll and viewport aspect and fades outside the lens",()=>{
 const normal=V.sunlight.project(V.camera([0,0,0],yaw+.14,pitch,60,4/3));
 const rolled=V.sunlight.project(V.camera([0,0,0],yaw+.14,pitch,60,4/3,Math.PI/2));
 assert(Math.abs(normal.uv[0]-.5)>.05);
 assert(Math.abs(rolled.uv[1]-.5)>.05);
 assert.equal(V.sunlight.project(V.camera([0,0,0],yaw+1.5,pitch,60,4/3)).fade,0);
 const wide=V.sunlight.project(V.camera([0,0,0],yaw+.14,pitch,60,2));
 assert(Math.abs(wide.uv[0]-.5)<Math.abs(normal.uv[0]-.5));
});
