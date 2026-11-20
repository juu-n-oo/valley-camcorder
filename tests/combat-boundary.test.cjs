"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),Boundary=require("../combat-boundary.js");
test("Entering the outside area displays ten seconds and kills exactly once at the deadline",()=>{
 const b=new Boundary();assert.equal(b.step(0,false),false);assert(b.active);assert.equal(b.seconds,10);
 assert.equal(b.step(9.999,false),false);assert.equal(b.seconds,1);
 assert.equal(b.step(.001,false),true);assert(!b.active&&b.expired);assert.equal(b.remaining,0);
 assert.equal(b.step(30,false),false);
});
test("Returning before expiry cancels the warning and a later exit gets a full ten seconds",()=>{
 const b=new Boundary();b.step(7.5,false);b.step(.02,true);assert(!b.active);assert.equal(b.remaining,10);
 assert.equal(b.step(9.5,false),false);assert.equal(b.seconds,1);assert.equal(b.step(.5,false),true);
});
test("Countdown is independent of frame rate and does not expire early",()=>{
 for(const hz of [10,30,60,144]){
  const b=new Boundary();for(let i=0;i<hz*10-1;i++)assert.equal(b.step(1/hz,false),false);
  assert.equal(b.step(1/hz,false),true);assert.equal(b.seconds,0);
 }
});
test("Paused time and negative deltas cannot consume the return window",()=>{
 const b=new Boundary();b.step(2,false);for(let i=0;i<200;i++)b.step(0,false);b.step(-10,false);
 assert.equal(b.remaining,8);assert(!b.expired);assert.equal(b.step(8,false),true);
});
test("Death and respawn clear a previous warning without applying another death",()=>{
 const b=new Boundary();b.step(6,false);assert.equal(b.step(10,false,false),false);assert(!b.active);
 assert.equal(b.remaining,10);assert.equal(b.step(9,false,true),false);
 b.step(0,true,true);assert(!b.active);assert.equal(b.step(10,false),true);
});
