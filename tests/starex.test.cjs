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
test("independent Blender station surfaces retain Starex proportions and recognizable details",()=>{
  const model=V.blenderAssets.get("starex_body");
  assert.equal(model.source.model,"first-generation facelift Starex SVX");
  assert.ok(model.dimensions.length>4.6&&model.dimensions.height>1.9);
  const names=Object.keys(context.ValleyBlenderModels).filter(k=>k.startsWith("starex_"));
  assert.equal(names.length,54);
  for(const name of names) {
    const data=V.blenderAssets.get(name);assert.ok(data.origin&&data.surfaces.length);
    for(const p of data.parts)for(const n of p.shape.vertices)assert.ok(Number.isFinite(n),name+" has invalid geometry");
  }
  const surfaces=names.flatMap(k=>V.blenderAssets.get(k).surfaces.map(s=>s.name));
  for(const detail of ["Intercooler scoop crown","Vertical chrome grille blade","Five-spoke silver hubcap",
    "Charcoal lower cladding","Rear wiper","Sculpted leather seat back","Rounded center stack wood face","Ceiling air outlet"])
    assert.ok(surfaces.some(n=>n.startsWith(detail)),detail);
});
test("the body has open side-window holes and separately breakable glass",()=>{
  const car=cars[0],body=car.parts.find(p=>p.kind==="carBody"&&p.label==="Starex body");
  const from=[1.45,1.50,-.4],end=[.15,1.50,-.4],delta=V.minus(end,from);
  assert.equal(V.world.meshHit(body.shapes,from,end,delta,1,"vehicle",true),null,"paint must not cover the middle window");
  const glass=car.parts.filter(p=>p.transparent);
  assert.equal(glass.length,8);
  assert.ok(glass.every(p=>p.meshes.every(m=>m.material===41)));
});
test("paint and glass normals face outward at the bonnet and both door sides",()=>{
  for(const [key,axis,sign] of [["hood",1,1],["door_front_left",0,1],["door_front_right",0,-1],["glass_middle_left",0,1],["glass_rear_right",0,-1]]) {
    const slot=key.startsWith("glass_")?"carGlass":"carPaint";
    const v=V.blenderAssets.get("starex_"+key).parts.find(p=>p.slot===slot).shape.vertices;
    let sum=0;for(let i=0;i<v.length;i+=11)sum+=v[i+3+axis]*sign;
    assert.ok(sum/(v.length/11)>.5,key+" must face the incoming light and collision ray");
  }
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

test("supplied Starex FBX alignment is symmetric, bounded and keeps the measured axle datums fixed",()=>{
  const body=V.blenderAssets.get("starex_body"),fit=body.fitting,source=body.source;
  assert.equal(source.fbx,"9684791b-ad3d-4c97-b48f-d986085cf171");
  assert.equal(source.sourceSHA256,"9137f78c12ede2d062a0d2a3aa980ac55002027b6af7d5ab1cd09867caaa7ae4");
  assert.equal(source.referenceTriangles,66085);assert.ok(source.sampleCount>6000);
  assert.ok(source.medianDistanceAfter<source.medianDistanceBefore*.8);
  assert.ok(source.maximumDisplacement<.110);
  const mapped=p=>V.starex.fitPoint(p,fit),distance=(a,b)=>Math.hypot(...a.map((v,i)=>v-b[i]));
  for(const z of [-1.465,1.345])for(const side of [-1,1])
    assert.ok(distance(mapped([side*.81,.338,z]),[side*.81,.338,z])<1e-7);
  for(const z of [-2.3,-1.4,0,1.3,2.3])for(const y of [.3,1.1,1.85]){
    const a=mapped([.72,y,z]),b=mapped([-.72,y,z]);
    assert.ok(Math.hypot(a[0]+b[0],a[1]-b[1],a[2]-b[2])<1e-8);
    const d=.0001;
    for(let axis=0;axis<3;axis++){
      const p=[.72,y,z],q=p.slice();q[axis]+=d;
      const scale=distance(mapped(p),mapped(q))/d;
      assert.ok(scale>.82&&scale<1.18,"physical clearance must survive refitting");
    }
  }
});
test("new roof shoulders, offset intake and circular wheels match the FBX-guided silhouette",()=>{
  const points=(name,slot)=>{const data=V.blenderAssets.get("starex_"+name),v=data.parts.find(p=>p.slot===slot).shape.vertices;
    return Array.from({length:v.length/11},(_,i)=>Array.from(v.slice(i*11,i*11+3)));};
  const roof=points("roof","carPaint").filter(p=>Math.abs(p[2]+.5)<.05);
  const center=roof.filter(p=>Math.abs(p[0])<.1),edge=roof.filter(p=>Math.abs(p[0])>.62);
  assert.ok(center.length&&edge.length);
  assert.ok(Math.max(...center.map(p=>p[1]))-Math.min(...edge.map(p=>p[1]))>.09);
  const hood=V.blenderAssets.get("starex_hood"),part=hood.parts.find(p=>p.slot==="carPaint");
  const scoop=hood.surfaces.find(p=>p.name.startsWith("Intercooler scoop crown"));
  const xs=[];for(let i=scoop.first;i<scoop.first+scoop.count;i++)xs.push(part.shape.vertices[part.shape.indices[i]*11]);
  assert.ok(xs.reduce((a,b)=>a+b)/xs.length>.15,"scoop is offset toward the driver side");
  const tire=points("tire","carTire");
  assert.ok(Math.abs(Math.max(...tire.map(p=>Math.hypot(p[1],p[2])))-.339)<.004);
});


test("both headlamps, both rear clusters and rear corner stampings face the outside",()=>{
  function average(name,slot){
    const data=V.blenderAssets.get("starex_"+name),part=data.parts.find(p=>p.slot===slot),v=part.shape.vertices;
    const faces=data.surfaces.filter(s=>/^(Clear headlamp outer cover|Red rear brake lens|Clear rear indicator lens)/.test(s.name));
    const values=[];
    for(const face of faces)for(let i=face.first;i<face.first+face.count;i++){
      const at=part.shape.indices[i]*11;values.push([v[at+3],v[at+4],v[at+5]]);
    }
    assert.ok(values.length);return [0,1,2].map(k=>values.reduce((sum,n)=>sum+n[k],0)/values.length);
  }
  for(const side of ["left","right"]){
    assert.ok(average("lamp_front_"+side,"carLens")[2]>.7,"front lens "+side);
    for(const half of ["inner","outer"])
      assert.ok(average("glass_tail_"+half+"_"+side,"carLens")[2]<-.6,"rear lens "+half+" "+side);
  }
  const data=V.blenderAssets.get("starex_body"),part=data.parts.find(p=>p.slot==="carPaint"),v=part.shape.vertices;
  for(const surface of data.surfaces.filter(s=>s.name.startsWith("Rounded rear quarter return"))){
    let score=0,n=0;
    for(let i=surface.first;i<surface.first+surface.count;i++){
      const at=part.shape.indices[i]*11;
      score+=v[at+3]*Math.sign(v[at])-v[at+5];n++;
    }
    assert.ok(score/n>.25,"rear corner must receive outside light and physical contacts");
  }
});

test("photographed four-row cabin keeps twelve places and two separately hinged aisle chairs",()=>{
 const data=V.blenderAssets.get("starex_seats");
 assert.deepEqual(Array.from(data.layout18.rows),[3,3,3,3]);assert.equal(data.layout18.capacity,12);
 assert.equal(data.surfaces.filter(s=>s.name.startsWith("Sculpted leather seat back")).length,9);
 for(const car of cars)assert.equal(car.parts.filter(p=>p.jumpSeat18).length,2);
 assert.ok(V.blenderAssets.get("starex_windshield").surfaces.some(s=>s.name.startsWith("Rounded panoramic")));
 assert.ok(V.blenderAssets.get("starex_windscreen_frame").surfaces.some(s=>s.name.startsWith("Rounded windscreen aperture surround")));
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
