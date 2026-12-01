"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),{V,ctx,root}=require('./helpers/rev05-fixture.cjs');vm.runInContext(fs.readFileSync(root+'/face06.js','utf8'),ctx);
test('natural blinks have irregular holds and durations while gaze remains bounded and smooth',()=>{
 const s=V.face06.make(20261202);let last=s.gaze.slice(),blink=0;for(let i=0;i<60*120;i++){V.face06.advance(s,1/120);assert.ok(s.blink>=0&&s.blink<=1);assert.ok(Math.abs(s.gaze[0])<.68&&Math.abs(s.gaze[1])<.44);assert.ok(Math.hypot(...s.gaze.map((x,j)=>x-last[j]))<.3);last=s.gaze.slice();if(s.blink>.95)blink++;}
 assert.ok(s.events.length>=8&&s.events.length<20);assert.ok(blink>10);assert.ok(new Set(s.events.map(e=>e.close.toFixed(3))).size>3);for(const e of s.events)assert.ok(e.close+e.hold+e.open<.42);
});
test('official face morph keeps neutral bind vertices and limits pupil displacement to tiny eye-surface motion',()=>{
 vm.runInContext(fs.readFileSync(root+'/face-morph06.js','utf8'),ctx);const d=ctx.NajinFaceMorph06,decode=(s,T)=>{const b=Buffer.from(s,'base64');return new T(b.buffer.slice(b.byteOffset,b.byteOffset+b.byteLength));},ids=decode(d.ids,Uint32Array),x=decode(d.gazeX,Float32Array),y=decode(d.gazeY,Float32Array);
 assert.equal(d.vertexCount,182512);assert.ok(ids.length>1000&&ids.length<20000);assert.ok(Math.max(...ids)<d.vertexCount);let maxX=0,maxY=0;for(let i=0;i<x.length;i+=3){maxX=Math.max(maxX,Math.hypot(x[i],x[i+1],x[i+2]));maxY=Math.max(maxY,Math.hypot(y[i],y[i+1],y[i+2]));}assert.ok(maxX<.0021&&maxY<.001);assert.match(d.source,/original C1 blink and C2 pupil controls/);
});
