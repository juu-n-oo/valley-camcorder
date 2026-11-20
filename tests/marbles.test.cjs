"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob});
for(const name of ["render","blender-models","yunmi-models","marble-models","blender-assets","animation","weapon-hands","launcher","rifle","marbles","spiral"])
 vm.runInContext(fs.readFileSync(path.join(root,name+".js"),"utf8"),ctx,{filename:name});
const V=vm.runInContext("Valley",ctx),renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})};
const toy=V.launcher.build(renderer);toy.rifle=V.rifle.build(renderer);toy.spiral=V.spiral.build(renderer);
const identity=V.transform([0,0,0]),still={amount:0,power:0,phase:0},cores=toy.spiral.marbles.map(m=>m.core),shells=toy.spiral.marbles.map(m=>m.shell);
const ballCount=parts=>parts.filter(p=>cores.includes(p.mesh)).length;
test("Six Blender variants have round aqua shells and enclosed three-colour twisted vanes",()=>{
 assert.equal(V.marbles.radius,.018);assert.equal(toy.spiral.marbles.length,6);
 for(let i=0;i<6;i++){
  const asset=V.blenderAssets.get("smg_marble_"+i);assert.equal(asset.source.features.length,3);
  for(const part of asset.parts){
   const {vertices:v,indices}=part.shape;assert(v.every(Number.isFinite));assert(indices.every(n=>n<v.length/11));
   for(let j=0;j<v.length;j+=11){
    const r=Math.hypot(...v.slice(j,j+3));
    if(part.slot==="glass"){assert(Math.abs(r-V.marbles.radius)<.000002);assert((v[j]*v[j+3]+v[j+1]*v[j+4]+v[j+2]*v[j+5])/r>.999);}
    else assert(r<V.marbles.radius*.85);
   }
  }
  assert.equal(cores[i].material,15);assert.equal(shells[i].material,53);assert(!toy.cars.includes(cores[i]));
 }
 assert.equal(V.marbles.build(renderer),toy.spiral.marbles);
});
test("A full spiral magazine contains twenty complete core-and-shell marbles, with mechanical clearance",()=>{
 const mag=V.spiral.newMagazine(false),parts=V.spiral.magazineParts(toy.spiral,identity,mag);
 assert.equal(mag.cars.length,20);assert.equal(ballCount(parts.opaque),20);assert.equal(parts.glassParts.length,20);
 for(const p of parts.opaque.filter(p=>cores.includes(p.mesh))){
  const r=V.marbles.radius*Math.hypot(p.matrix[0],p.matrix[1],p.matrix[2]);
  assert(Math.abs(p.matrix[12])+r<.101);assert(r*2<.051);
 }
 assert(parts.glassParts.every(p=>shells.includes(p.mesh)));
});
test("Each consumed round removes one marble and lifts the next round into the feed position",()=>{
 const mag=V.spiral.newMagazine(false);
 for(let remaining=20;remaining>=0;remaining--){
  const parts=V.spiral.magazineParts(toy.spiral,identity,mag);
  assert.equal(ballCount(parts.opaque),remaining);assert.equal(parts.glassParts.length,remaining);
  if(remaining){const top=parts.opaque.find(p=>cores.includes(p.mesh));assert(Math.abs(top.matrix[13]-(-.82*.051+.003))<1e-6);}
  mag.cars.shift();mag.steps++;
 }
});
test("Feed rail uses the same marble exactly once and reaches the actual muzzle",()=>{
 const mag=V.spiral.newMagazine(false);
 for(const progress of [.2,.69,.71,.9,1]){
  const parts=V.spiral.assemble(toy,identity,mag,{feedsCar:true,progress},null,still,null,0,null);
  assert.equal(ballCount(parts.opaque),20);assert(Array.isArray(parts.glass));
  assert.equal(parts.glass.filter(p=>shells.includes(p.mesh)).length,20);
  assert(!parts.opaque.some(p=>toy.cars.includes(p.mesh)));
  if(progress===1){
   const outgoing=parts.opaque.find(p=>cores.includes(p.mesh));
   for(let i=0;i<3;i++)assert(Math.abs(outgoing.matrix[12+i]-V.spiral.muzzle[i])<1e-6);
  }
 }
});
test("Inspection, partial reload, sealed replacement and dropped launchers retain glass ammunition",()=>{
 const mag=V.spiral.newMagazine(false);mag.cars.shift();mag.steps=1;
 for(const time of [0,1.83,2.96,3.4,4.7,5.52]){
  const p=V.spiral.assemble(toy,identity,mag,null,null,still,null,0,{time});
  assert.equal(ballCount(p.opaque),19);assert.equal(p.glass.filter(r=>shells.includes(r.mesh)).length,19);
 }
 const incoming=V.spiral.newMagazine(true);
 for(const time of [0,.58,.95,1.30,1.72,2.4,3.0]){
  const change={time,outgoing:mag,incoming,uncap:true,stashing:true,gesture:"index"};
  const p=V.spiral.assemble(toy,identity,mag,null,change,still,null,0,null);
  assert(!p.opaque.some(r=>toy.cars.includes(r.mesh)));
  assert.equal(ballCount(p.opaque),p.glass.filter(r=>shells.includes(r.mesh)).length);
 }
 const loose=V.spiral.looseLauncher(toy,identity,mag,null);
 assert.equal(ballCount(loose.opaque),19);assert.equal(loose.glass.length,20);
});
test("Native equipment maps SMG slots and projectiles to compound marbles while other launchers keep minicars",()=>{
 const data=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyGear/Equipment.json"),"utf8"));
 const smg=data.gears.find(g=>g.kind==="smg");assert.equal(smg.ammoKind,"marble");assert.equal(smg.capacity,20);
 assert.equal(data.marbleRadius,V.marbles.radius);assert.equal(data.marbleIds.length,6);assert.equal(data.marbleShells.length,6);
 assert.deepEqual(smg.looseCars,data.marbleIds);assert.equal(smg.slots.length,200);
 assert(!smg.looseCars.some(id=>data.carIds.includes(id)));
 for(const g of data.gears.filter(g=>g.kind!=="smg")){assert.equal(g.ammoKind,"minicar");assert.deepEqual(g.looseCars,data.carIds);}
});
