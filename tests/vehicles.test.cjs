"use strict";
const assert=require("node:assert/strict");
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const {test}=require("node:test");
const context=vm.createContext({atob});
for(const file of ["render","blender-models","blender-assets","roadview-layout","valley","roadview","roadview-interiors","props","roadview-vehicles"])
  vm.runInContext(fs.readFileSync(path.join(__dirname,"..",file+".js"),"utf8"),context,{filename:file});
const V=vm.runInContext("Valley",context);
const colors={plain:0,fabric:14,gloss:15,label:23,carPaint:39,carMetal:40,carGlass:41,
  carWood:42,carLeather:43,carTire:44,carLens:45,carOptic:48,carBay:49,carCarpet:50};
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
test("external lamp covers use the transparent pass while cabin pointers remain opaque",()=>{
  const visible=V.lodging.objects(scene,[0,0,0],0);
  const covers=scene.vehicles[0].parts.flatMap(p=>p.meshes).filter(m=>m.material===48);
  assert.ok(covers.length>=5);
  for(const mesh of covers){
    assert.ok(visible.glass.some(draw=>draw.mesh===mesh));
    assert.ok(!visible.opaque.some(draw=>draw.mesh===mesh));
  }
  const pointers=scene.vehicles[0].parts.filter(p=>p.kind==="carCabin").flatMap(p=>p.meshes).filter(m=>m.material===45);
  assert.ok(pointers.length);
  assert.ok(pointers.every(mesh=>visible.opaque.some(draw=>draw.mesh===mesh)));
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

const inspectionVertices=new Map();
function inspectionSurfaces(name,pick=()=>true) {
  const model=V.blenderAssets.get(name);
  assert.ok(model.origin && model.surfaces,"missing inspectable component data for "+name);
  return model.surfaces.filter(pick).map(surface=>{
    const part=model.parts.find(part=>part.slot===surface.slot),key=name+":"+surface.slot;
    if(!inspectionVertices.has(key)) {
      const vertices=new Float64Array(part.shape.vertices);
      for(let i=0;i<vertices.length;i+=11)for(let axis=0;axis<3;axis++)vertices[i+axis]+=model.origin[axis];
      inspectionVertices.set(key,vertices);
    }
    return {name:surface.name,shape:{vertices:inspectionVertices.get(key),
      indices:part.shape.indices.subarray(surface.first,surface.first+surface.count)}};
  });
}
function* inspectionPoints(surfaces) {
  for(const surface of surfaces) {
    const seen=new Set(),v=surface.shape.vertices;
    for(const index of new Set(surface.shape.indices)) {
      const p=Array.from(v.subarray(index*11,index*11+3)),key=p.map(x=>x.toFixed(6)).join(",");
      if(seen.has(key))continue;
      seen.add(key);yield p;
    }
  }
}
const inspectionColliders=surfaces=>surfaces.map(s=>V.world.meshCollider(s.shape,0));
const inspectionRay=(colliders,from,delta,limit)=>
  V.world.meshHit(colliders,from,V.plus(from,V.times(delta,limit)),delta,limit,"vehicle",true);

test("pristine exported hood normals follow one fair crown without alternating scan ripples",()=>{
  const [hood]=inspectionSurfaces("sedan_hood",s=>s.name.startsWith("Crowned outer panel"));
  const v=hood.shape.vertices;
  const rows=[...new Set(hood.shape.indices)].filter(i=>Math.abs(v[i*11])<.00001 && v[i*11+4]>.6)
    .map(i=>({z:v[i*11+2],angle:Math.atan2(v[i*11+5],v[i*11+4])})).sort((a,b)=>a.z-b.z);
  assert.equal(rows.length,27);
  const steps=rows.slice(1).map((p,i)=>Math.abs(p.angle-rows[i].angle));
  const variation=steps.reduce((a,b)=>a+b,0),span=Math.abs(rows.at(-1).angle-rows[0].angle);
  assert.ok(Math.max(...steps)<.035,"a transverse reflection kink remains");
  assert.ok(variation<span*1.1+.01,"the undamaged hood still has alternating convex/concave bands");
});

test("exported B-pillar lining and shoulder guides remain behind the closed outer frame and glass",()=>{
  const exterior=inspectionSurfaces("sedan_roof",s=>s.slot==="carPaint" || s.name.startsWith("Black B-pillar cover"));
  for(const end of ["front","rear"])for(const side of ["left","right"])
    exterior.push(...inspectionSurfaces("sedan_side_glass_"+end+"_"+side));
  const colliders=inspectionColliders(exterior);
  const inside=[...inspectionSurfaces("sedan_roof",s=>s.name.startsWith("Interior B-pillar trim")),
    ...inspectionSurfaces("sedan_upholstery",s=>/^(Seat belt height-adjustment plate|Adjustable upper seatbelt guide)/.test(s.name))];
  let checked=0,minimum=Infinity;
  for(const p of inspectionPoints(inside)) {
    if(p[1]<.985)continue;
    const side=Math.sign(p[0]),hit=inspectionRay(colliders,[side*1.65,p[1],p[2]],[-side,0,0],1.65);
    assert.ok(hit,"the outer B-pillar envelope is open");
    const gap=side*(hit.at[0]-p[0]);
    minimum=Math.min(minimum,gap);checked++;
  }
  assert.ok(checked>300);
  assert.ok(minimum>.008,"interior trim reaches the exterior: "+minimum);
});

test("closed exported lids contain their hinge hardware and the engine and luggage compartment",()=>{
  const covers=[...inspectionSurfaces("sedan_hood",s=>s.name.startsWith("Crowned outer panel")),
    ...inspectionSurfaces("sedan_trunk_lid",s=>s.name.startsWith("Crowned outer panel")),
    ...inspectionSurfaces("sedan_body_shell",s=>s.name.startsWith("Pressed fender shoulder"))];
  const colliders=inspectionColliders(covers);
  const hidden=/^(Pressed inner shell|Molded underside insulation|Stamped reinforcement rib|Pressed bonnet hinge|Moving bonnet hinge|Bonnet hinge landing|Pressed curved trunk hinge|Stamped hinge landing|Bolt through trunk hinge landing|Fabric-wrapped trunk lid wiring|Bonnet latch staple)/;
  const candidates=[...inspectionSurfaces("sedan_hood",s=>hidden.test(s.name)),
    ...inspectionSurfaces("sedan_trunk_lid",s=>hidden.test(s.name)),
    ...inspectionSurfaces("sedan_engine_and_boot")];
  let checked=0,minimum=Infinity;
  for(const p of inspectionPoints(candidates)) {
    if(Math.abs(p[0])>.64 || p[1]<.70)continue;
    const hit=inspectionRay(colliders,[p[0],2.1,p[2]],[0,-1,0],2);
    if(!hit)continue;
    const gap=hit.at[1]-p[1];minimum=Math.min(minimum,gap);checked++;
  }
  assert.ok(checked>12000);
  assert.ok(minimum>.008,"hardware breaches a closed lid: "+minimum);
});

test("boot trim stays inside the rear fascia and all six SONATA letters sit above their backing",()=>{
  const covers=[...inspectionSurfaces("sedan_trunk_lid",s=>s.name.startsWith("Decklid vertical face") ||
      s.name.startsWith("Satin garnish")),
    ...inspectionSurfaces("sedan_body_shell",s=>s.name.startsWith("Rounded rear bumper"))];
  const colliders=inspectionColliders(covers);
  let checked=0,minimum=Infinity;
  for(const p of inspectionPoints(inspectionSurfaces("sedan_engine_and_boot"))) {
    if(p[2]>-1.95 || p[1]<.59 || p[1]>.75 || Math.abs(p[0])>.64)continue;
    const hit=inspectionRay(colliders,[p[0],p[1],-3.2],[0,0,1],2.5);
    if(!hit)continue;
    minimum=Math.min(minimum,p[2]-hit.at[2]);checked++;
  }
  assert.ok(checked>900);
  assert.ok(minimum>.008,"boot trim intersects the exterior garnish");
  const letters=inspectionSurfaces("sedan_trunk_lid",s=>/^[SONAT](?:\.\d+)?$/.test(s.name));
  assert.equal(letters.length,6);
  const backing=inspectionColliders(inspectionSurfaces("sedan_trunk_lid",s=>s.name.startsWith("Satin garnish")));
  let minLetter=Infinity,maxLetter=0;
  for(const p of inspectionPoints(letters)) {
    const hit=inspectionRay(backing,[p[0],p[1],-3.2],[0,0,1],2);
    assert.ok(hit,"a SONATA glyph extends beyond the silver garnish");
    const gap=hit.at[2]-p[2];minLetter=Math.min(minLetter,gap);maxLetter=Math.max(maxLetter,gap);
  }
  assert.ok(minLetter>.0002 && maxLetter<.005,"garnish lettering is buried or floating: "+minLetter+", "+maxLetter);
});

test("the exported body and actual wheel stations match the manufacturer dimensions",()=>{
  const points=[...inspectionPoints(["sedan_body_shell","sedan_roof","sedan_hood","sedan_trunk_lid"]
    .flatMap(key=>inspectionSurfaces(key,s=>s.slot==="carPaint")))];
  const lo=[0,1,2].map(axis=>Math.min(...points.map(p=>p[axis]))),
    hi=[0,1,2].map(axis=>Math.max(...points.map(p=>p[axis])));
  assert.ok(Math.abs(hi[0]-lo[0]-1.820)<.00002,"body width");
  assert.ok(Math.abs(hi[2]-lo[2]-4.710)<.00002,"bumper-to-bumper body length");
  assert.ok(Math.abs(hi[1]-.002-1.420)<.00002,"roof-to-tire-contact height");
  const car=scene.vehicles[0],wheels=car.parts.filter(p=>p.kind==="carTire");
  const centers=wheels.map(p=>V.point(p.matrix,[0,0,0]));
  const longitudinal=centers.map(p=>V.dot(V.minus(p,car.at),V.direction(car.matrix,[0,0,1])));
  assert.ok(Math.abs(Math.max(...longitudinal)-Math.min(...longitudinal)-2.700)<.00002,"rendered axle spacing");
  const tire=inspectionSurfaces("sedan_tire",s=>s.name.startsWith("Molded directional tread"));
  const radial=[...inspectionPoints(tire)].map(p=>Math.hypot(p[1],p[2]));
  assert.ok(Math.max(...radial)-Math.min(...radial)>.12,"modeled sidewalls and bead remain present");
  const outer=radial.filter(r=>r>.31);
  assert.ok(Math.max(...outer)<.320 && Math.min(...outer)>.310,"the tire remains circular after body normalization");
});

test("closed glovebox returns cover both fixed hinge ends",()=>{
  const outer=[...inspectionSurfaces("sedan_dashboard",s=>s.name.startsWith("Lower glovebox fascia")),
    ...inspectionSurfaces("sedan_glove_box",s=>s.name.startsWith("Radiused glovebox front panel") ||
      s.name.startsWith("Radiused glovebox edge"))];
  const colliders=inspectionColliders(outer);
  const hinges=inspectionSurfaces("sedan_dashboard",s=>/^(Fixed glovebox hinge pin housing|Glovebox captive hinge pin)/.test(s.name));
  let checked=0,minimum=Infinity;
  for(const p of inspectionPoints(hinges)){
    const hit=inspectionRay(colliders,[p[0],p[1],-1.5],[0,0,1],3);
    assert.ok(hit,"a fixed glovebox hinge can be seen through its closed trim");
    minimum=Math.min(minimum,p[2]-hit.at[2]);checked++;
  }
  assert.ok(checked>100);
  assert.ok(minimum>.008,"glovebox hinge crosses its return: "+minimum);
});

test("console sockets sit below the radio and the coin wells remain open through both top layers",()=>{
  const radio=[...inspectionPoints(inspectionSurfaces("sedan_dashboard",s=>s.name.startsWith("Rounded OEM cassette radio faceplate")))];
  const lighter=[...inspectionPoints(inspectionSurfaces("sedan_dashboard",s=>s.name.startsWith("Polished lighter socket ring")))];
  assert.ok(Math.max(...lighter.map(p=>p[1]))<Math.min(...radio.map(p=>p[1])),"lighter overlaps the radio instead of the ashtray band");
  const caps=[...inspectionPoints(inspectionSurfaces("sedan_dashboard",s=>s.name.startsWith("Round snap-on accessory power outlet cap")))];
  const center=[0,1,2].map(k=>caps.reduce((n,p)=>n+p[k],0)/caps.length);
  const wood=inspectionColliders(inspectionSurfaces("sedan_dashboard",s=>s.slot==="carWood"));
  assert.ok(!inspectionRay(wood,[center[0],center[1],-1.5],[0,0,1],3),"wood still covers the power socket");
  const coin=V.blenderAssets.get("sedan_dashboard").anchors.coin_well;
  assert.ok(coin);
  const top=inspectionColliders(inspectionSurfaces("sedan_dashboard",s=>/^(Walnut gear trim|Tunnel top with actual)/.test(s.name)));
  // Use either side of the actual central divider.
  for(const side of [-1,1]){
    const p=[coin[0]+side*.013,coin[1],coin[2]];
    assert.ok(!inspectionRay(top,[p[0],1,p[2]],[0,-1,0],1),"a tunnel cap fills a coin opening");
    const floor=inspectionColliders(inspectionSurfaces("sedan_dashboard",s=>s.name.startsWith("Dark bottom of the two-well coin pocket")));
    const hit=inspectionRay(floor,[p[0],1,p[2]],[0,-1,0],1);
    assert.ok(hit && p[1]-hit.at[1]>.025,"coin recess has no usable depth");
  }
});

test("B-pillar lower lining terminates above the adjacent sill scuff plate",()=>{
  const trim=[...inspectionPoints(inspectionSurfaces("sedan_roof",s=>s.name.startsWith("Interior B-pillar trim")))];
  const sill=[...inspectionPoints(inspectionSurfaces("sedan_body_shell",s=>s.name.startsWith("Warm gray molded door sill scuff plate")))];
  assert.ok(trim.length>100 && sill.length>100);
  const trimFloor=Math.min(...trim.map(p=>p[1])),sillFloor=Math.min(...sill.map(p=>p[1]));
  assert.ok(trimFloor>sillFloor+.003,"the beige lining protrudes below the sill: "+trimFloor+" / "+sillFloor);
});

test("rear door jamb reinforcement follows the quarter opening inside the exterior sheet",()=>{
  const quarter=inspectionColliders(inspectionSurfaces("sedan_body_shell",s=>/^(Rear wing|Rear quarter panel)/.test(s.name)));
  const jamb=inspectionSurfaces("sedan_body_shell",s=>s.name.startsWith("Pressed rear door jamb following"));
  let count=0,minimum=Infinity,maximum=0;
  for(const p of inspectionPoints(jamb)){
    const side=Math.sign(p[0]),hit=inspectionRay(quarter,[side*1.65,p[1],p[2]],[-side,0,0],1.65);
    assert.ok(hit,"a free-standing rear jamb extends into the door aperture");
    const gap=side*(hit.at[0]-p[0]);minimum=Math.min(minimum,gap);maximum=Math.max(maximum,gap);count++;
  }
  assert.ok(count>300);
  assert.ok(minimum>.002 && maximum<.075,"rear jamb clearance "+minimum+" .. "+maximum);
});
