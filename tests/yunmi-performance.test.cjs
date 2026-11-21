"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,"..");
class Audio {
 constructor(src){this.src=src;this.paused=true;this.ended=false;}
 play(){this.paused=false;return Promise.resolve();}
 pause(){this.paused=true;}
}
const ctx=vm.createContext({atob,Audio});
for(const file of ["render","blender-models","yunmi-models","blender-assets","animation","weapon-hands","yunmi-player"])
 vm.runInContext(fs.readFileSync(path.join(root,file+".js"),"utf8"),ctx,{filename:file});
const V=vm.runInContext("Valley",ctx),anchors=V.blenderAssets.get("yunmi_shirt").anchors;
const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})};
const player=()=>({x:0,z:0,feet:0,eyeHeight:1.51,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,prone:false,swim:{active:false,diving:false}});
function featureRegion(name,accept){
 const ranges=anchors.face.ranges,a=V.blenderAssets.get("yunmi_"+name).parts[0].shape.vertices;
 return Object.entries(ranges).filter(([key])=>accept(key)).flatMap(([,range])=>Array.from(a.subarray(range[0]*11,range[1]*11)));
}
test("Twenty-two expressions retain exactly the same mouth and eyebrows in every eyelid stage",()=>{
 assert.equal(anchors.expressions.length,22);
 const recipe=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi/Character.json")));
 assert.deepEqual(recipe.expressions,Array.from(anchors.expressions));
 for(const e of anchors.expressions){
  const base="face_"+e,mouth=featureRegion(base,k=>k.startsWith("mouth_")||k==="teeth"||k==="tongue"),brows=featureRegion(base,k=>k.startsWith("brow_"));
  assert(mouth.length>0,e+" has authored mouth geometry");
  for(let i=1;i<4;i++){
   const name=base+"_blink"+i;assert(recipe.facial.poses.some(p=>p.name===e));
   assert.deepEqual(featureRegion(name,k=>k.startsWith("mouth_")||k==="teeth"||k==="tongue"),mouth,e+" mouth");
   assert.deepEqual(featureRegion(name,k=>k.startsWith("brow_")),brows,e+" eyebrows");
  }
 }
});
test("Natural blinks traverse intermediate lids, fully close, reopen and vary their interval",()=>{
 const y=new V.Yunmi(renderer),p=player(),starts=[],stages=new Set();let previous=0,closed=0;
 for(let i=0;i<120*23;i++){
  y.update(1/120,p,null,false);
  const stage=Math.min(3,Math.floor(y.blink*3+.5));stages.add(stage);
  if(y.blink>0&&previous===0)starts.push(y.age);
  if(stage===3)closed++;previous=y.blink;
 }
 assert(stages.has(0)&&stages.has(1)&&stages.has(2)&&stages.has(3));
 assert(starts.length>=4&&closed>0);
 const gaps=starts.slice(1).map((t,i)=>t-starts[i]);assert(gaps.every(t=>t>=2.89&&t<=5.12));
 assert(Math.max(...gaps)-Math.min(...gaps)>.15);
 y.reviewExpression="worried";y.reviewBlink=1;assert.equal(y.faceName(),"face_worried_blink3");
});
test("Injury and fall interrupt effort immediately, with separate cooldowns and alternating takes",()=>{
 const y=new V.Yunmi(renderer);
 y.say("exert");const effort=y.activeVoice;assert.equal(y.lastVoiceTake,"exert");
 y.say("hurt");assert(effort.paused);assert.equal(y.lastVoiceTake,"hurt");
 y.say("fall");assert.equal(y.lastVoiceTake,"fall");
 const last=y.activeVoice;y.say("fall");assert.equal(y.activeVoice,last);
 y.age+=1.2;y.voiceCooldown=0;last.ended=true;y.say("fall");assert.equal(y.lastVoiceTake,"fall-02");
 y.age+=1.2;y.voiceCooldown=0;y.activeVoice.ended=true;y.say("fall");assert.equal(y.lastVoiceTake,"fall-03");
});
test("Every reaction is a unique, unclipped PCM take shared by browser and Unity",()=>{
 const meta=JSON.parse(fs.readFileSync(path.join(root,"assets/audio/yunmi/Manifest.json")));
 assert.equal(meta.engine,"Supertonic 3");assert.equal(meta.takes.length,15);
 assert.equal(new Set(meta.takes.map(t=>t.sha256)).size,15);
 for(const take of meta.takes){
  const f=take.file+".wav",a=fs.readFileSync(path.join(root,"assets/audio/yunmi",f));
  assert(a.equals(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/YunmiVoice",f))),f);
  assert.equal(a.readUInt16LE(22),1);assert.equal(a.readUInt32LE(24),44100);assert.equal(a.readUInt16LE(34),16);
  let peak=0,power=0,count=0;
  for(let i=44;i<a.length;i+=2){const x=a.readInt16LE(i)/32768;peak=Math.max(peak,Math.abs(x));power+=x*x;count++;}
  assert(peak>.4&&peak<.9);assert(Math.sqrt(power/count)>.02);assert(take.duration>.35&&take.duration<3.2);
 }
 assert.deepEqual(meta.banks,JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi/Character.json"))).voice.banks);
});
test("Visible forearms never borrow torso, thigh or shin weights",()=>{
 const body=V.blenderAssets.get("yunmi_body");assert.equal(body.jointCount,27);
 let count=0;
 for(const part of body.parts)for(let i=0;i<part.shape.vertices.length/11;i++){
  const a=part.shape.vertices,j=i*11,x=a[j],y=a[j+1];
  if(Math.abs(x)<.110||y<.925||y>.97)continue;
  for(let k=0;k<4;k++)if(part.weights[i*4+k]>.001){
   assert([x<0?3:5,x<0?4:6,x<0?23:24].includes(part.joints[i*4+k]),"arm weights stay on the corresponding arm and twist chain");
  }
  count++;
 }
 assert(count>30);
 const y=new V.Yunmi(renderer),p=player();y.thirdPerson=true;y.update(.02,p,null,false);
 const out=y.render(p,null,false);assert(out.some(r=>y.models.body.includes(r.mesh)));
 assert(!out.some(r=>y.models.legs.includes(r.mesh)),"third person does not overlap the old leg surfaces");
});
