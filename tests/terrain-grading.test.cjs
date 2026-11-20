"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const context={atob};vm.createContext(context);
for(const file of ["render.js","roadview-layout.js"])vm.runInContext(fs.readFileSync(path.join(__dirname,"..",file),"utf8"),context,{filename:file});
const L=vm.runInContext("Valley.roadLayout",context),map=L.layout();
test("Woodland trails cut gradual shoulders into a tall hillside instead of a narrow dirt wall",()=>{
 const route=map.crossTrail,q=route.at(route.max-.6);
 for(const side of [-1,1]){
  let previous=q.y;
  for(let edge=0;edge<=12;edge+=.5){
   const d=(route.half+edge)*side,y=map.grade(q.x+q.nx*d,q.z+q.nz*d,q.y+40);
   assert(y-q.y<.35+edge*.28,"The slope immediately beside the trail must remain low and wooded");
   assert(Math.abs(y-previous)<.38,"The trail shoulder must not jump into an exposed wall");
   previous=y;
  }
 }
});
test("Leaving the combat outline permits a physical return journey before the outer terrain limit",()=>{
 const b=L.bounds,z=(b.far+b.near)/2;
 assert.equal(L.within(b.left-2,z),false);
 assert.equal(L.explorable(b.left-2,z),true);
 assert.equal(L.explorable(b.left-101,z),false);
});
