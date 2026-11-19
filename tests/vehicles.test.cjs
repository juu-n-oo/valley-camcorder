"use strict";
const assert=require("node:assert/strict");
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const {test}=require("node:test");
const context=vm.createContext({atob});
for(const file of ["render","blender-models","blender-assets","roadview-layout","valley","roadview","roadview-interiors","props","roadview-vehicles"])
  vm.runInContext(fs.readFileSync(path.join(__dirname,"..",file+".js"),"utf8"),context,{filename:file});
const V=vm.runInContext("Valley",context);
const colors={plain:0,fabric:14,gloss:15,label:23,carPaint:39,carMetal:40,carGlass:41,
  carWood:42,carLeather:43,carTire:44,carLens:45};
const scene={material:colors,items:[],props:[],renderer:{mesh:(shape,material)=>({shape,material})},
  collider:(x,y,z,extent,yaw,kind,hit)=>V.roadview.boxAt([x,y,z],extent,yaw,kind,hit)};
const plates={uv:(district,numbers,w,h,style)=>{
  assert.deepEqual([district,numbers,style],["대전00","가 0000","plate"]);
  return [[0,0],[1,0],[1,1],[0,1]];
}};
V.vehicles.build(scene,[{x:0,z:0,yaw:0,color:0x0a0b0d},{x:8,z:0,yaw:0,color:0x0a0b0d}],plates,()=>0);

function overlap(a,b) {
  const axes=yaw=>[[Math.cos(yaw),-Math.sin(yaw)],[Math.sin(yaw),Math.cos(yaw)]];
  const aa=axes(a.yaw),bb=axes(b.yaw),delta=[b.x-a.x,b.z-a.z];
  return [...aa,...bb].every(axis=>{
    const project=(basis,hx,hz)=>hx*Math.abs(V.dot([...axis,0],[...basis[0],0]))+
      hz*Math.abs(V.dot([...axis,0],[...basis[1],0]));
    return Math.abs(delta[0]*axis[0]+delta[1]*axis[1])<project(aa,a.hx,a.hz)+project(bb,b.hx,b.hz);
  });
}
test("seeded parking spans the roads and all lodge forecourts without overlapping footprints",()=>{
  const layout=V.roadLayout.layout(),again=V.roadLayout.layout(),other=V.roadLayout.layout(17);
  assert.equal(layout.parkedCars.length,11);
  assert.equal(JSON.stringify(layout.parkedCars),JSON.stringify(again.parkedCars));
  assert.notEqual(JSON.stringify(layout.parkedCars),JSON.stringify(other.parkedCars));
  assert.equal(new Set(layout.parkedCars.map(car=>car.color)).size,3);
  assert.equal(new Set(layout.parkedCars.filter(car=>car.lodge).map(car=>car.lodge)).size,3);
  const cars=layout.parkedCars.map(car=>({...car,hx:1.08,hz:2.48}));
  for(let i=0;i<cars.length;i++) {
    for(let j=0;j<i;j++)assert.equal(overlap(cars[i],cars[j]),false,"cars "+i+"/"+j);
    for(const building of layout.buildings)
      assert.equal(overlap(cars[i],{...building,hx:building.w/2+.10,hz:building.d/2+.10}),false,
        "car "+i+" overlaps "+building.id);
  }
});
test("all vehicle window panes and lamp covers break through the common projectile impact path",()=>{
  const panes=scene.vehicles[0].parts.filter(part=>part.kind==="glass");
  assert.ok(panes.length>=10);
  for(const pane of panes) {
    const first=V.vehicles.impact(pane,pane.at,[0,0,1],55,.12,1,0);
    assert.equal(first.broken,false);
    assert.ok(pane.hp>0);
    const broken=V.vehicles.impact(pane,pane.at,[0,0,1],55,2,1,1);
    assert.equal(broken.broken,true);
    assert.equal(pane.hp,0);
    assert.equal(pane.broken,true);
  }
});
test("repeated body hits deepen through four stages and leave the next car's shared asset intact",()=>{
  const car=scene.vehicles[0],door=car.parts.find(part=>part.kind==="carDoor");
  const next=scene.vehicles[1].parts.find(part=>part.kind==="carDoor");
  const {vertices}=door.skin.geometry;
  let index=0;
  for(let i=0;i<vertices.length;i+=11)if(Math.abs(vertices[i])>Math.abs(vertices[index]))index=i;
  const normal=Array.from(vertices.subarray(index+3,index+6));
  let previous=0,previousStage=0;
  for(let shot=0;shot<32;shot++) {
    const offset=door.effect?.deformation.offsets.subarray(index/11*3,index/11*3+3)??[0,0,0];
    const local=V.plus(Array.from(vertices.subarray(index,index+3)),offset);
    V.vehicles.impact(door,V.point(door.matrix,local),normal,80,.55,1,shot);
    const offsets=door.effect.deformation.offsets;
    const depth=Math.hypot(...offsets.subarray(index/11*3,index/11*3+3));
    if(door.damageStage>previousStage && previousStage>0) assert.ok(depth>previous+.002);
    previousStage=door.damageStage;
    assert.ok(depth>=previous-1e-7);
    assert.ok(depth<=.240001);
    if(shot<4)assert.ok(depth>previous+.002);
    previous=depth;
    assert.equal(next.effect,undefined);
  }
  assert.equal(door.damageStage,4);
  assert.ok(previous>.17);
});
test("FBX retopology provenance and separate transparent panes survive the export",()=>{
  for(const name of ["body_shell","hood","roof","door_front_left"]) {
    const data=context.ValleyBlenderModels["sedan_"+name];
    assert.equal(data.source?.fbx,"1430e179-cb3c-4812-a49c-823c99d9116d");
  }
  for(const name of ["windshield","back_glass","side_glass_front_left","side_glass_rear_right"]) {
    const parts=V.blenderAssets.get("sedan_"+name).parts;
    assert.ok(parts.every(part=>part.slot==="carGlass"));
  }
});

test("a running torso collision dents the contacted vehicle while a walking contact does not",()=>{
  const from=[9.35,.72,.20];
  assert.equal(V.vehicles.bodyImpact(scene,from,[-2.6,0,0],0),null);
  const hit=V.vehicles.bodyImpact(scene,from,[-5.05,0,0],1);
  assert.ok(hit && hit.result.bent);
  assert.equal(hit.fixture.car,scene.vehicles[1]);
  assert.ok(hit.fixture.effect.deformation.offsets.some(value=>Math.abs(value)>.005));
});

test("deep door dents keep the liner behind the painted exterior",()=>{
  const door=scene.vehicles[1].parts.filter(part=>part.kind==="carDoor")[1];
  const inner=door.skins.find(skin=>skin.material===colors.carLeather);
  const v=door.skin.geometry.vertices,iv=inner.geometry.vertices;
  let zmin=Infinity,zmax=-Infinity;
  for(let i=0;i<v.length;i+=11){zmin=Math.min(zmin,v[i+2]);zmax=Math.max(zmax,v[i+2]);}
  const side=Math.sign(door.pivot[0]),middle=(zmin+zmax)/2;
  let index=-1,score=Infinity;
  for(let i=0;i<v.length;i+=11) {
    if(v[i+3]*side<.8)continue;
    const distance=(v[i+1]-.34)**2+(v[i+2]-middle)**2;
    if(distance<score){score=distance;index=i;}
  }
  assert.ok(index>=0);
  const p=Array.from(v.subarray(index,index+3)),normal=V.unit(Array.from(v.subarray(index+3,index+6)));
  let liner=-1,nearest=Infinity;
  for(let i=0;i<iv.length;i+=11) {
    const delta=V.minus(p,Array.from(iv.subarray(i,i+3))),gap=V.dot(delta,normal);
    if(gap<.015||gap>.28)continue;
    const tangent=V.minus(delta,V.times(normal,gap)),distance=V.dot(tangent,tangent);
    if(distance<nearest){nearest=distance;liner=i;}
  }
  assert.ok(liner>=0 && nearest<.0144,"liner behind the impact");
  for(let hit=0;hit<24;hit++) {
    const offset=door.effect?.deformation.offsets.subarray(index/11*3,index/11*3+3)??[0,0,0];
    V.vehicles.impact(door,V.point(door.matrix,V.plus(p,offset)),V.direction(door.matrix,normal),80,.7,1,hit);
  }
  const outerOffset=door.effect.deformation.offsets.subarray(index/11*3,index/11*3+3);
  const linerEffect=door.meshEffects.get(inner.mesh);
  assert.ok(linerEffect);
  const linerOffset=linerEffect.deformation.offsets.subarray(liner/11*3,liner/11*3+3);
  assert.ok(Math.hypot(...linerOffset)>.15);
  const outerAfter=V.plus(p,outerOffset),innerAfter=V.plus(Array.from(iv.subarray(liner,liner+3)),linerOffset);
  assert.ok(V.dot(V.minus(outerAfter,innerAfter),normal)>.005,"liner stays inside the steel");
});
test("an impact cannot deform the opposite side of the same body shell",()=>{
  const body=scene.vehicles[0].parts.find(part=>part.kind==="carBody");
  const v=body.skin.geometry.vertices;
  let index=0;
  for(let i=0;i<v.length;i+=11)if(v[i]>v[index])index=i;
  const p=Array.from(v.subarray(index,index+3)),normal=Array.from(v.subarray(index+3,index+6));
  V.vehicles.impact(body,V.point(body.matrix,p),normal,80,.8,1,0);
  const offsets=body.effect.deformation.offsets;
  let opposite=0;
  for(let i=0,j=0;i<v.length;i+=11,j+=3)if(v[i]<-.5) {
    assert.equal(Math.hypot(offsets[j],offsets[j+1],offsets[j+2]),0);opposite++;
  }
  assert.ok(opposite>100);
});

test("intrusion moves only the struck car's cabin",()=>{
  const car=scene.vehicles[1],cabin=car.parts.find(part=>part.kind==="carCabin");
  assert.ok(cabin.meshEffects && [...cabin.meshEffects.values()].some(effect=>effect.deformation.offsets.some(n=>Math.abs(n)>.1)));
  const neighbor=scene.vehicles[0].parts.find(part=>part.kind==="carCabin");
  const snapshot=part=>JSON.stringify([...(part.meshEffects?.values()??[])].map(effect=>Array.from(effect.deformation.offsets)));
  const before=snapshot(neighbor);
  const door=car.parts.filter(part=>part.kind==="carDoor")[1],v=door.skin.geometry.vertices;
  let index=0,amount=-1;
  const offsets=door.effect.deformation.offsets;
  for(let i=0,j=0;i<v.length;i+=11,j+=3) {
    const distance=Math.hypot(offsets[j],offsets[j+1],offsets[j+2]);
    if(distance>amount){amount=distance;index=i;}
  }
  const local=V.plus(Array.from(v.subarray(index,index+3)),Array.from(offsets.subarray(index/11*3,index/11*3+3)));
  V.vehicles.impact(door,V.point(door.matrix,local),V.direction(door.matrix,Array.from(v.subarray(index+3,index+6))),80,.6,1,30);
  assert.equal(snapshot(neighbor),before);
});
