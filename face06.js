"use strict";
(()=>{
const V=Valley;
function make(seed=630071){const rng=V.random(seed);return {rng,time:0,blink:0,gaze:[0,0],target:[0,0],nextGaze:.6+rng(),nextBlink:2.1+rng()*3.5,blinkStart:-99,close:.08,hold:0,open:.14,events:[]};}
function advance(s,dt,context={}){
 s.time+=Math.max(0,dt);
 if(s.time>=s.nextBlink){s.blinkStart=s.time;s.close=.065+s.rng()*.030;s.hold=s.rng()<.12?.07+s.rng()*.08:s.rng()*.025;s.open=.105+s.rng()*.060;s.nextBlink=s.time+(context.swim?1.9:2.5)+s.rng()*(context.swim?2.9:4.1);s.events.push({time:s.time,close:s.close,hold:s.hold,open:s.open});if(s.events.length>40)s.events.shift();}
 const age=s.time-s.blinkStart,ease=x=>{x=V.clamp(x,0,1);return x*x*(3-2*x)};
 s.blink=age<s.close?ease(age/s.close):age<s.close+s.hold?1:1-ease((age-s.close-s.hold)/s.open);
 if(s.time>=s.nextGaze){s.target=[(s.rng()-.5)*1.35,(s.rng()-.5)*.86];s.nextGaze=s.time+.55+s.rng()*2.1;}
 let target=context.aim?[0,0]:context.carry?[.18,-.30]:context.steer?[V.clamp(context.steer*.8,-.55,.55),-.14]:s.target;
 const a=1-Math.exp(-dt*34);for(let i=0;i<2;i++)s.gaze[i]+=(target[i]-s.gaze[i])*a;
 return s;
}
function typed(encoded,Type){const b=atob(encoded),u=new Uint8Array(b.length);for(let i=0;i<b.length;i++)u[i]=b.charCodeAt(i);return new Type(u.buffer);}
let fields;
function install(a,renderer){
 if(globalThis.NajinFace21||!renderer?.gl||!globalThis.NajinFaceMorph06)return;
 if(!fields){const d=NajinFaceMorph06,ids=typed(d.ids,Uint32Array);fields={};for(const [key,location]of [['blink',8],['gazeX',9],['gazeY',10],['color',11],['normal',12]]){
  const dst=new Float32Array(d.vertexCount*3);if(d[key]){const src=typed(d[key],Float32Array);for(let i=0;i<ids.length;i++)dst.set(src.subarray(i*3,i*3+3),ids[i]*3);}fields[key]={location,data:dst};
 }}
 const gl=renderer.gl;for(const mesh of a.models.head){if(mesh.face06)continue;gl.bindVertexArray(mesh.vao);for(const f of Object.values(fields)){const buffer=gl.createBuffer();gl.bindBuffer(gl.ARRAY_BUFFER,buffer);gl.bufferData(gl.ARRAY_BUFFER,f.data,gl.STATIC_DRAW);gl.enableVertexAttribArray(f.location);gl.vertexAttribPointer(f.location,3,gl.FLOAT,false,0,0);gl.vertexAttribDivisor(f.location,0);}mesh.face06=true;}
}
function lineRadius(b){const smooth=x=>{x=V.clamp(x,0,1);return x*x*(3-2*x)};return b<=.02?0:b<.24?(.00125/.0038)*smooth((b-.02)/.22):b<=.55?.00125/.0038:b>=.9?1:(.00125/.0038)*(1+.9*smooth((b-.55)/.35))*(1+.6*smooth((b-.55)/.35));}
function strokes(a,renderer){
 if(globalThis.NajinFace21||a.faceStrokes06||!renderer?.gl||!globalThis.NajinFaceStroke06)return;a.faceStrokes06=[];
 for(const d of NajinFaceStroke06.parts){const vertices=typed(d.vertices,Float32Array),indices=typed(d.indices,Uint32Array),joints=new Uint16Array(d.count*4),weights=new Float32Array(d.count*4);for(let i=0;i<d.count;i++){joints[i*4]=2;weights[i*4]=1;}
 const mesh=renderer.mesh({vertices,indices},54,undefined,null,{count:a.rig.length,joints,weights}),gl=renderer.gl;gl.bindVertexArray(mesh.vao);gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());gl.bufferData(gl.ARRAY_BUFFER,typed(d.blink,Float32Array),gl.STATIC_DRAW);gl.enableVertexAttribArray(8);gl.vertexAttribPointer(8,3,gl.FLOAT,false,0,0);mesh.faceStroke06=true;a.faceStrokes06.push(mesh);
 }
}
const api=V.face06={make,advance,install,override:null};
if(V.Najin){
 const N=V.Najin.prototype,update=N.update,render=N.render;
 N.update=function(dt,p,b,fall){update.call(this,dt,p,b,fall);this.faceState06??=make();advance(this.faceState06,dt,{swim:p.swim.active,aim:(this.weaponAim05??0)>.5,carry:!!p.carried,steer:b?.riding?b.sim.steer:0});this.blink=this.faceState06.blink;};
 N.render=function(p,b,fall){const out=render.call(this,p,b,fall);install(this,b?.renderer);strokes(this,b?.renderer);const s=this.faceState06??(this.faceState06=make()),override=api.override,blink=override?.blink??s.blink,gaze=override?.gaze??s.gaze;
  for(const part of out)if(part.mesh.face06)part.effect={...part.effect,faceMorph:{blink,gaze:[gaze[0]*(1-blink*.92),gaze[1]*(1-blink*.92)]}};
  const head=out.find(x=>x.mesh.face06);if(head&&blink>.02)for(const mesh of this.faceStrokes06??[])out.push({mesh,matrix:head.matrix,palette:head.palette,effect:{faceMorph:{blink:lineRadius(blink),gaze:[0,0]}}});
  return out;
 };
}
})();
