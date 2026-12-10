"use strict";
const assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const {test}=require("node:test"),root=path.resolve(__dirname,"..");
const context=vm.createContext({atob});
for(const f of ["render","blender-models","starex-models","blender-assets","roadview-layout","valley","roadview","roadview-interiors","props","roadview-vehicles","roadview-starex"])
  vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),context,{filename:f});
const V=vm.runInContext("Valley",context);
const material={plain:0,fabric:14,gloss:15,label:23,carPaint:39,carMetal:40,carGlass:41,carWood:42,carLeather:43,carTire:44,carLens:45,carOptic:48,carBay:49,carCarpet:50};
const scene={material,items:[],props:[],renderer:{mesh:(shape,material)=>({shape,material})},
  collider:(x,y,z,size,yaw,kind,hit)=>V.roadview.boxAt([x,y,z],size,yaw,kind,hit)};
let registrations=0;
const signs={uv:(district,numbers,w,h,style)=>{
  assert.deepEqual([district,numbers,w,h,style],["대전00","가 0000",.342,.171,"plate"]);registrations++;
  return [[0,0],[1,0],[1,1],[0,1]];
}};
V.vehicles.build(scene,[{x:0,z:10,yaw:0,color:0x8b9297}],signs,()=>0);
const original=scene.vehicles[0];
V.starex.build(scene,[{x:0,z:0,yaw:0,color:0x8b9297},{x:8,z:0,yaw:1.2,color:0xe9e8df},
  {x:16,z:0,yaw:0,color:0x8b9297}],signs,()=>0);
const cars=scene.vehicles.slice(1);
const ticks=()=>{for(let i=0;i<35;i++)V.vehicles.tick(scene,.02,{x:100,z:100,feet:0,eyeHeight:1.6});};
function overlaps(a,b) {
  const axes=t=>[[Math.cos(t),-Math.sin(t)],[Math.sin(t),Math.cos(t)]],aa=axes(a.yaw),bb=axes(b.yaw),delta=[b.x-a.x,b.z-a.z];
  return [...aa,...bb].every(axis=>{
    const span=(basis,box)=>box.hx*Math.abs(axis[0]*basis[0][0]+axis[1]*basis[0][1])+box.hz*Math.abs(axis[0]*basis[1][0]+axis[1]*basis[1][1]);
    return Math.abs(delta[0]*axis[0]+delta[1]*axis[1])<span(aa,a)+span(bb,b);
  });
}
test("eight stable grey/white Starex sites preserve the eleven Sonatas and clear buildings and entries",()=>{
  const layout=V.roadLayout.layout(),again=V.roadLayout.layout();
  assert.equal(layout.parkedCars.length,11);assert.equal(layout.parkedVans.length,8);
  assert.equal(JSON.stringify(layout.parkedVans),JSON.stringify(again.parkedVans));
  assert.deepEqual([...new Set(layout.parkedVans.map(c=>c.color))].sort((a,b)=>a-b),[0x8b9297,0xe9e8df]);
  const vans=layout.parkedVans.map(c=>({...c,hx:1.19,hz:2.49}));
  for(const [i,van] of vans.entries()) {
    for(const other of [...vans.slice(0,i),...layout.parkedCars.map(c=>({...c,hx:1.10,hz:2.49}))])
      assert.equal(overlaps(van,other),false,"parked vehicle overlap at van "+i);
    for(const b of layout.buildings) {
      assert.equal(overlaps(van,{...b,hx:b.w/2+.15,hz:b.d/2+.15}),false,"van "+i+" / "+b.id);
      const entrance={x:b.x+Math.sin(b.yaw)*(b.d/2+1.0),z:b.z+Math.cos(b.yaw)*(b.d/2+1.0),yaw:b.yaw,hx:.85,hz:1.05};
      assert.equal(overlaps(van,entrance),false,"blocked entry "+b.id);
    }
  }
});
test("actual supplied FBX triangles and original UV coexist with editable photograph components",()=>{
 const body=V.blenderAssets.get("starex_body");assert.equal(body.source.model,"first-generation facelift Starex SVX");
 assert.equal(body.source.kind,"supplied FBX geometry and original UV");assert.ok(body.dimensions.length>4.6&&body.dimensions.height>1.9);
 const names=Object.keys(context.ValleyBlenderModels).filter(k=>k.startsWith("starex_"));assert.equal(names.length,55);
 for(const name of names){const data=V.blenderAssets.get(name);assert.ok(data.origin&&data.surfaces.length,name);for(const p of data.parts)for(const n of p.shape.vertices)assert.ok(Number.isFinite(n),name);}
 const surfaces=names.flatMap(k=>V.blenderAssets.get(k).surfaces.map(s=>s.name));for(const detail of["Photo40 five-spoke alloy","Sculpted leather seat back","Rounded center stack wood face","Ceiling air outlet","Actual 180 km/h cluster","Pitched cooling fan blade","Conduit moulded corrugation","Continuous rounded aperture weatherstrip"])assert.ok(surfaces.some(n=>n.startsWith(detail)),detail);
});

test("the body has open side-window holes and separately breakable glass",()=>{
  const car=cars[0],body=car.parts.find(p=>p.kind==="carBody"&&p.label==="Starex body");
  const from=[1.45,1.50,-.4],end=[.15,1.50,-.4],delta=V.minus(end,from);
  assert.equal(V.world.meshHit(body.shapes,from,end,delta,1,"vehicle",true),null,"paint must not cover the middle window");
  const glass=car.parts.filter(p=>p.transparent);
  assert.equal(glass.length,8);
  assert.ok(glass.every(p=>p.meshes.some(m=>m.material===41)) && glass.every(p=>p.meshes.every(m=>m.material===41 || (p.label==="Starex glass tailgate" && m.material===0))));
});
test("original FBX panel and transparent glass normals face outside",()=>{
 for(const[key,axis,sign]of[["hood",1,1],["door_front_left",0,1],["door_front_right",0,-1],["glass_middle_left",0,1],["glass_rear_right",0,-1]]){
 const slot=key.startsWith("glass_")?"carGlass":"carScan23",v=V.blenderAssets.get("starex_"+key).parts.find(p=>p.slot===slot).shape.vertices;let good=0;for(let i=0;i<v.length;i+=11)if(v[i+3+axis]*sign>0)good++;assert.ok(good/(v.length/11)>.65,key+" outside normals");}
});

test("new vans append to existing vehicles and both plates use the Sonata registration",()=>{
  assert.equal(scene.vehicles[0],original);assert.equal(scene.vehicles.length,4);
  assert.ok(registrations>=6);assert.equal(original.parts.filter(p=>p.kind==="carDoor").length,4);
  for(const c of cars) {
    assert.equal(c.parts.filter(p=>p.kind==="carDoor").length,3);
    assert.equal(c.parts.filter(p=>p.kind==="carLock").length,3);
    assert.equal(c.parts.filter(p=>p.tire).length,4);
    assert.equal(c.parts.filter(p=>p.kind==="carLid").length,2);
  }
});
test("a broken front pane exposes a black sill tab and unlocks only that van",()=>{
  const car=cars[0],tab=car.parts.find(p=>p.kind==="carLock");
  assert.equal(V.vehicles.use(tab),null);assert.equal(V.vehicles.use(tab.door),null);
  tab.pane.broken=true;assert.equal(V.vehicles.use(tab),"switch");
  assert.equal(car.locked,false);assert.equal(cars[1].locked,true);assert.equal(original.locked,true);
  const y=V.vehicles.grip(tab).at[1];ticks();
  assert.ok(Math.abs(V.vehicles.grip(tab).at[1]-y-.027)<1e-6);
  assert.ok(car.parts.filter(p=>p.kind==="carLock").every(p=>p.value===1&&!p.door.on));
});
test("the right sliding door translates rearward with its pane and handle, and closes exactly",()=>{
  const car=cars[0],door=car.parts.find(p=>p.label==="Starex door sliding right");
  const pane=car.parts.find(p=>p.parent===door&&p.transparent),at=Array.from(door.matrix),p0=Array.from(pane.at),g0=Array.from(V.vehicles.grip(door).at);
  assert.equal(V.vehicles.use(door),"door");ticks();
  assert.ok(Math.abs(door.matrix[14]-at[14]+.95)<1e-6);assert.ok(Math.abs(door.matrix[12]-at[12]+.10)<1e-6);
  assert.ok(Math.abs(pane.at[2]-p0[2]+.95)<1e-6);
  assert.ok(Math.abs(V.vehicles.grip(door).at[2]-g0[2]+.95)<1e-6);
  assert.equal(door.matrix[0],at[0]);assert.equal(door.matrix[10],at[10]);
  V.vehicles.use(door);ticks();
  assert.ok(Math.hypot(...door.matrix.map((n,i)=>n-at[i]))<1e-6);
});
test("front doors swing and the lifted rear glass and lamps follow the tailgate hinge",()=>{
  const car=cars[0],door=car.parts.find(p=>p.label==="Starex door front left");
  V.vehicles.use(door);ticks();assert.ok(Math.abs(door.matrix[0]-1)>.5);
  const tail=car.parts.find(p=>p.label==="Starex tailgate"),pane=car.parts.find(p=>p.parent===tail&&p.transparent);
  const p0=Array.from(pane.at);tail.latch=1;V.vehicles.use(tail);ticks();
  assert.ok(pane.at[1]>p0[1]+.25);assert.ok(Math.abs(pane.at[2]-p0[2])>.2);
  assert.ok(car.parts.filter(p=>p.parent===tail).length>=5);
});
test("repeated metal hits, tire deflation and glazing damage stay local to one van",()=>{
  const car=cars[1],next=cars[2],body=car.parts.find(p=>p.kind==="carBody"),v=body.skin.geometry.vertices;
  let k=0;for(let i=0;i<v.length;i+=11)if(v[i]>v[k])k=i;
  const at=V.point(body.matrix,Array.from(v.subarray(k,k+3))),normal=V.direction(body.matrix,Array.from(v.subarray(k+3,k+6)));
  for(let j=0;j<22;j++)V.vehicles.impact(body,at,normal,80,.7,1,j);
  assert.equal(body.damageStage,4);assert.ok(body.effect.deformation.offsets.some(n=>Math.abs(n)>.03));
  assert.equal(next.parts.find(p=>p.kind==="carBody").effect,undefined);
  const tire=car.parts.find(p=>p.tire);V.vehicles.impact(tire,tire.at,[1,0,0],80,3,1,0);
  for(let i=0;i<80;i++)V.vehicles.tick(scene,.02,{x:100,z:100,feet:0,eyeHeight:1.6});
  assert.equal(tire.air,0);assert.ok(tire.wheelDrop>.08);assert.equal(next.parts.find(p=>p.tire).air,1);
});

test("supplied FBX uses metre calibration and measured wheel stations with no analytic envelope fitting",()=>{
 const body=V.blenderAssets.get("starex_body");assert.equal(body.fitting,undefined);assert.equal(body.source.sourceSHA256,"9137f78c12ede2d062a0d2a3aa980ac55002027b6af7d5ab1cd09867caaa7ae4");
 assert.equal(body.scan23.rawTriangles,1888151);assert.ok(body.scan23.triangles>300000&&body.scan23.triangles<400000);
 const stations=body.scan23.wheelStations;assert.equal(stations.length,2);assert.ok(stations[0][2]>1.3&&stations[1][2]<-1.2);
 for(const p of body.parts.filter(p=>p.slot==="carScan23"))for(let i=0;i<p.shape.vertices.length;i+=11){const v=p.shape.vertices;assert.ok(v[i+6]>=0&&v[i+6]<=1&&v[i+7]>=0&&v[i+7]<=1);}
 for(const car of cars){const tires=car.parts.filter(p=>p.tire);for(const t of tires)assert.ok(stations.some(a=>Math.abs(t.pivot[2]-a[2])<1e-6));}
});

test("Faired roof crown and five-spoke wheels retain the source silhouette",()=>{
 const roof=V.blenderAssets.get("starex_roof").parts.find(p=>p.slot==="carPaint").shape.vertices;let lo=Infinity,hi=-Infinity;for(let i=0;i<roof.length;i+=11){lo=Math.min(lo,roof[i+1]);hi=Math.max(hi,roof[i+1]);}assert.ok(hi-lo>.08);
 const tire=V.blenderAssets.get("starex_tire").parts[0].shape.vertices;let radius=0;for(let i=0;i<tire.length;i+=11)radius=Math.max(radius,Math.hypot(tire[i+1],tire[i+2]));assert.ok(radius>.32&&radius<.40);
});

test("original headlamps and split tail clusters retain UV and outward normals",()=>{
 for(const side of["left","right"])for(const key of["lamp_front_"+side,"glass_tail_inner_"+side,"glass_tail_outer_"+side]){const p=V.blenderAssets.get("starex_"+key).parts.find(p=>p.slot==="carScan23"),v=p.shape.vertices;let score=0;for(let i=0;i<v.length;i+=11)score+=v[i+5]*(key.startsWith("lamp")?1:-1);assert.ok(score/(v.length/11)>.25,key);}
});

test("photographed four-row cabin keeps twelve places and two separately hinged aisle chairs",()=>{
 const data=V.blenderAssets.get("starex_seats");
 assert.deepEqual(Array.from(data.layout18.rows),[3,3,3,3]);assert.equal(data.layout18.capacity,12);
 assert.equal(data.surfaces.filter(s=>s.name.startsWith("Sculpted leather seat back")).length,9);
 for(const car of cars)assert.equal(car.parts.filter(p=>p.jumpSeat18).length,2);
 assert.ok(V.blenderAssets.get("starex_windshield").surfaces.some(s=>s.name==="Smooth laminated front windshield"));
 assert.ok(V.blenderAssets.get("starex_windscreen_frame").surfaces.some(s=>s.name.startsWith("Continuous rounded aperture weatherstrip")));
});
test("each aisle chair folds the back and support first, clears the passage, and unfolds exactly without moving adjacent vans",()=>{
 const car=cars[2],seat=car.parts.find(p=>p.jumpSeat18),children=car.parts.filter(p=>p.motionDriver===seat);
 assert.equal(children.length,2);assert.ok(children.every(p=>p.parent===seat));
 const before=[seat,...children].map(p=>Array.from(p.matrix)),other=cars[1].parts.filter(p=>p.jumpSeat18).map(p=>Array.from(p.matrix));
 assert.equal(V.vehicles.use(seat),"door");
 for(let i=0;i<7;i++)V.vehicles.tick(scene,.02,{x:100,z:100,feet:0,eyeHeight:1.6});
 assert.ok(seat.value>.25&&seat.value<.42);
 assert.ok(Math.abs(seat.matrix[0]-before[0][0])<1e-8,"cushion must wait for the backrest");
 assert.ok(Math.abs(children[0].matrix[5]-before[1][5])>.3,"backrest must fold before the cushion rises");
 ticks();
 let minimum=Infinity,top=-Infinity;
 const inverse=V.animation?.inverse;
 const local=p=>{const q=V.minus(p,car.at),c=Math.cos(car.yaw),s=Math.sin(car.yaw);return[q[0]*c-q[2]*s,q[1],q[0]*s+q[2]*c]};
 for(const p of[seat,...children])for(const m of p.meshes)for(let i=0;i<m.shape.vertices.length;i+=11){const q=local(V.point(p.matrix,m.shape.vertices.slice(i,i+3)));minimum=Math.min(minimum,q[0]);top=Math.max(top,q[1]);}
 assert.ok(minimum>-.42,"folded hardware must leave at least 34 cm of aisle: "+minimum);
 assert.ok(top<1.50,"folded seat must remain below the passenger windows");
 assert.equal(seat.solid.noWalk,true);
 V.vehicles.use(seat);ticks();
 for(const[i,p]of[seat,...children].entries())assert.ok(Math.hypot(...p.matrix.map((v,j)=>v-before[i][j]))<1e-7);
 assert.ok(cars[1].parts.filter(p=>p.jumpSeat18).every((p,i)=>Math.hypot(...p.matrix.map((v,j)=>v-other[i][j]))<1e-7));
});

test("photo-visible engine assemblies and independently sliding dash cup drawer are present",()=>{
 const surfaces=V.blenderAssets.get("starex_engine").surfaces.map(s=>s.name);for(const part of["Pressed slam panel with two inspection apertures","Intercooler moulded shroud with core aperture","Circular air filter lower housing","Battery retaining bridge","Coolant reservoir lower body","Brake vacuum booster drum","Washer fluid filler neck","Main firewall harness","Radiator aluminium cooling core"])assert.ok(surfaces.some(s=>s.startsWith(part)),part);
 const engine=V.blenderAssets.get("starex_engine");const centerX=label=>{const s=engine.surfaces.find(s=>s.name.startsWith(label)),p=engine.parts.find(p=>p.slot===s.slot);let sum=0;for(let j=s.first;j<s.first+s.count;j++)sum+=p.shape.vertices[p.shape.indices[j]*11];return sum/s.count;};assert.ok(centerX("Battery ribbed casing")>.3,"battery is at photo-right");assert.ok(centerX("Circular air filter lower housing")<-.3,"air cleaner is at photo-left");assert.ok(centerX("Coolant reservoir lower body")>.5,"coolant tank matches the photo-right wing");
 assert.equal(surfaces.filter(s=>s.startsWith("Pitched cooling fan blade")).length,14);assert.equal(surfaces.filter(s=>s.startsWith("Individual intercooler cooling fin")).length,53);
 const car=cars[2],drawer=car.parts.find(p=>p.label==="Starex dash cup drawer"),before=Array.from(drawer.matrix);V.vehicles.use(drawer);ticks();assert.ok(drawer.matrix[14]<before[14]-.20);V.vehicles.use(drawer);ticks();assert.ok(Math.hypot(...drawer.matrix.map((v,i)=>v-before[i]))<1e-7);
});
