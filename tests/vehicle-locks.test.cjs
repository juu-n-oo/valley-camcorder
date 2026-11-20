"use strict";
const assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const {test}=require("node:test");
const c=vm.createContext({atob});
for(const f of ["render","blender-models","blender-assets","roadview-layout","valley","roadview","roadview-interiors","props","roadview-vehicles"])
  vm.runInContext(fs.readFileSync(path.join(__dirname,"..",f+".js"),"utf8"),c,{filename:f});
const V=vm.runInContext("Valley",c);
const distance=(a,b)=>Math.hypot(...a.map((v,i)=>v-b[i]));
const colors={plain:0,fabric:14,gloss:15,label:23,carPaint:39,carMetal:40,carGlass:41,
  carWood:42,carLeather:43,carTire:44,carLens:45,carOptic:48,carBay:49,carCarpet:50};
test("the four handle-mounted grey lock tabs replace the window-sill pins",()=>{
  const tab=V.blenderAssets.get("sedan_door_lock");
  assert.equal(tab.source.reference,"43845_11_img.jpg");
  assert.ok(tab.dimensions.height<.035&&tab.dimensions.width<.032&&tab.dimensions.depth<.022);
  assert.ok(tab.surfaces.some(s=>s.name.includes("Raised grey lock rocker")));
  const witness=tab.parts.find(p=>p.slot==="carLens").shape.vertices;
  const y=Array.from({length:witness.length/11},(_,i)=>witness[i*11+1]);
  assert.ok(Math.max(...y)-Math.min(...y)<.002,"red is a narrow witness, not a button");
  for(const side of ["left","right"])for(const end of ["front","rear"]){
    const {lock,release}=V.blenderAssets.get("sedan_door_"+end+"_"+side).anchors;
    assert.ok(lock[1]-release[1]>.01&&lock[1]-release[1]<.02);
    assert.ok(release[2]-lock[2]>.04&&release[2]-lock[2]<.052,"tab belongs at rear of handle cup");
  }
});
test("all four tabs face the cabin, unlock together, and carry their hand targets with the door",()=>{
  const scene={material:colors,items:[],props:[],renderer:{mesh:(shape,material)=>({shape,material})},
    collider:(x,y,z,size,yaw,kind,hit)=>V.roadview.boxAt([x,y,z],size,yaw,kind,hit)};
  V.vehicles.build(scene,[{x:0,z:0,yaw:.63,color:0x0a0b0d},{x:8,z:0,yaw:0,color:0x0a0b0d}],
    {uv:()=>[[0,0],[1,0],[1,1],[0,1]]},()=>0);
  const car=scene.vehicles[0],tabs=car.parts.filter(p=>p.kind==="carLock");
  assert.equal(tabs.length,4);
  for(const tab of tabs){
    const contact=V.vehicles.grip(tab),relative=V.minus(contact.at,car.at);
    assert.ok(V.dot(relative,contact.normal)<-.6,"tab face and hand approach face inward");
    assert.equal(contact.pointing,true);
    assert.ok(!tab.grip.top);
    assert.ok(distance(contact.at,V.point(tab.matrix,[.020,.002,0]))<.00001);
    const from=V.plus(contact.at,V.times(contact.normal,.15)),travel=V.times(contact.normal,-1);
    assert.ok(tab.useTrace(from,travel,.3),"hand-use ray reaches the tab");
    assert.ok(!V.vehicles.available(tab));
    assert.equal(V.vehicles.use(tab),null);
    const body=tab.door,handle=car.parts.find(p=>p.kind==="carHandle"&&p.door===body);
    const handlePoint=V.vehicles.grip(handle).at;
    assert.ok(distance(contact.at,handlePoint)<.08,"contact sits beside the interior release");
    assert.ok(tab.use.top-tab.use.bottom<.07);
  }
  tabs[0].pane.broken=true;
  assert.equal(V.vehicles.use(tabs[0]),"switch");
  assert.equal(car.locked,false);assert.equal(scene.vehicles[1].locked,true);
  assert.ok(tabs.every(tab=>tab.on&&!tab.door.on),"unlocking does not open doors");
  const closed=tabs.map(tab=>Array.from(tab.matrix));
  for(let i=0;i<30;i++)V.vehicles.tick(scene,.02,{x:100,z:100,feet:0,eyeHeight:1.5});
  assert.ok(tabs.every((tab,i)=>tab.value===1&&distance(tab.matrix.slice(0,3),closed[i].slice(0,3))>.2));
  const first=tabs[0],at=Array.from(V.vehicles.grip(first).at);
  assert.equal(V.vehicles.use(first.door),"door");
  for(let i=0;i<30;i++)V.vehicles.tick(scene,.02,{x:100,z:100,feet:0,eyeHeight:1.5});
  const moved=V.vehicles.grip(first).at;
  assert.ok(distance(at,moved)>.2);
  assert.ok(distance(moved,V.point(first.matrix,first.grip.at))<.00001);
  assert.ok(Math.hypot(first.use.x-moved[0],first.use.z-moved[2])<.00001,"use target follows swung door");
});
