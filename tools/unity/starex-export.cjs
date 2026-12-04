"use strict";
// Refresh Starex geometry, pivots, collision and use points in the existing map.
// Unrelated records and the Sonata's registration atlas stay byte-identical.
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),zlib=require("node:zlib");
const assert=require("node:assert/strict"),meshBundle=require("./mesh-bundle.cjs");
const root=path.resolve(__dirname,"../.."),source=process.argv[2]?path.resolve(process.argv[2]):path.join(root,"unity/Assets/Valley/Source");
const worldPath=path.join(source,"World.json"),world=JSON.parse(fs.readFileSync(worldPath)),c=vm.createContext({atob});
for(const f of ["render","blender-models","starex-models","blender-assets","roadview-layout","valley","roadview","roadview-interiors","props","roadview-vehicles","roadview-starex"])
  vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),c,{filename:f});
const V=vm.runInContext("Valley",c),sites=V.roadLayout.layout().parkedVans;
const material={plain:0,fabric:14,gloss:15,label:23,carPaint:39,carMetal:40,carGlass:41,carWood:42,carLeather:43,carTire:44,carLens:45,carOptic:48,carBay:49,carCarpet:50};
const boxes=[],scene={material,items:[],props:[],renderer:{mesh:(shape,material)=>({shape,material})},
  collider:(x,y,z,size,yaw,kind,hit)=>{const b=V.roadview.boxAt([x,y,z],size,yaw,kind,hit);boxes.push(b);return b;}};
let indices=world.objects.flatMap((item,i)=>item.label.startsWith("Starex ")?[i]:[]),indexSet=new Set(indices);
const bodies=indices.filter(i=>world.objects[i].label==="Starex body");
const protectedIds=new Set(world.objects.filter((_,i)=>!indexSet.has(i)).flatMap(o=>o.meshes));
const unrelated=JSON.stringify(world.objects.filter((_,i)=>!indexSet.has(i)));
const otherBoxes=JSON.stringify(world.boxes.filter(b=>!indexSet.has(b.owner)));
assert.equal(bodies.length,sites.length,"Run the full map exporter when the parking layout changes");
V.starex.build(scene,sites,{uv:()=>[[0,0],[1,0],[1,1],[0,1]]},(x,z)=>{
  const i=sites.findIndex(s=>s.x===x&&s.z===z),old=world.objects[bodies[i]];
  assert.ok(Math.hypot(old.matrix[12]-x,old.matrix[14]-z)<.00006,"Parking layout changed");
  return old.matrix[13]-(sites[i].lot?.030:.014);
});
const items=scene.items.filter(p=>p.meshes.length||p.use),existing=new Map();
for(const id of indices){const row=world.objects[id],key=row.car+"|"+row.label;if(!existing.has(key))existing.set(key,[]);existing.get(key).push(id);}
indices=items.map(item=>{const site=scene.vehicles.indexOf(item.car),car=world.objects[bodies[site]].car,key=car+"|"+item.label,queue=existing.get(key);if(queue?.length)return queue.shift();const id=world.objects.length;world.objects.push({kind:item.kind,label:item.label,car,meshes:[],parent:-1,door:-1,pane:-1});indexSet.add(id);return id;});
assert.ok([...existing.values()].every(q=>!q.length),"A previous Starex fixture was removed");
const owners=new Map(items.map((item,i)=>[item,indices[i]]));
const records=new Map(),bundles=[];
for(const file of fs.readdirSync(path.join(source,"Meshes")).filter(p=>p.endsWith(".valleymesh"))){
  const bytes=zlib.gunzipSync(fs.readFileSync(path.join(source,"Meshes",file)));
  assert.equal(bytes.toString("ascii",0,4),"VCM1");
  let at=8;const rows=[];
  for(let i=0;i<bytes.readInt32LE(4);i++){
    const id=bytes.readInt32LE(at),material=bytes.readInt32LE(at+4),length=20+bytes.readInt32LE(at+8)*29+bytes.readInt32LE(at+12)*bytes.readInt32LE(at+16);
    assert.ok(!records.has(id));const row={id,material,bytes:bytes.subarray(at,at+length)};
    records.set(id,row);rows.push(row);at+=length;
  }
  assert.equal(at,bytes.length);bundles.push({file,rows});
}
const changed=new Set(),known=new Map(),usedIds=new Map();
let nextId=Math.max(...records.keys())+1;
const added=bundles.find(b=>b.file==="starex-detail.valleymesh")??{file:"starex-detail.valleymesh",rows:[]};
const pos=list=>Array.from(list,v=>Math.round(v*100000)/100000);
for(const [i,item] of items.entries()){
  const old=world.objects[indices[i]];assert.equal(old.label,item.label);assert.equal(old.kind,item.kind);
  const rows=old.meshes.map(id=>records.get(id)),meshIds=[];
  for(const mesh of item.meshes){
    let row=rows.find(r=>r.material===mesh.material);
    if(known.has(mesh)){meshIds.push(known.get(mesh));continue;}
    if(!row){row={id:nextId++,material:mesh.material,bytes:Buffer.alloc(0)};records.set(row.id,row);added.rows.push(row);}
    if(mesh.material===23){
      // Retain the atlas coordinates and tint while moving the rigid plate onto the new stamping.
      assert.equal(mesh.shape.vertices.length/11,row.bytes.readInt32LE(8),"Plate topology changed");
      for(let v=0;v<mesh.shape.vertices.length/11;v++){
        const at=20+v*29;
        mesh.shape.vertices[v*11+6]=row.bytes.readFloatLE(at+18);
        mesh.shape.vertices[v*11+7]=row.bytes.readFloatLE(at+22);
        for(let k=0;k<3;k++)mesh.shape.vertices[v*11+8+k]=row.bytes[at+26+k]/180;
      }
    }
    const next=zlib.gunzipSync(meshBundle([mesh],[0])).subarray(8);next.writeInt32LE(row.id,0);
    if(usedIds.has(row.id))assert.ok(next.equals(usedIds.get(row.id)),"Conflicting shared Starex mesh");
    usedIds.set(row.id,next);known.set(mesh,row.id);meshIds.push(row.id);
    if(!next.equals(row.bytes)){row.bytes=next;changed.add(row.id);}
  }
  const grip=item.grip,use=item.use;
  world.objects[indices[i]]={...old,meshes:meshIds,matrix:pos(item.matrix),
    swing:item.swing||0,slide:item.slide||0,pitch:item.pitch||0,travel:item.move?pos(item.move):null,
    ...(item.motionRange?{roll:item.roll||0,motionRange:pos(item.motionRange),motionDriver:owners.get(item.motionDriver)??-1}:{}),
    open:item.value>=.5,locked:!!item.locked||(item.kind==="carDoor"&&!!item.car.locked)||(item.kind==="carLid"&&item.latch<1),
    grip:grip?.at?pos(grip.at):null,useSize:use?[use.hx*2,use.top-use.bottom,use.hz*2]:null,
    on:!!item.on,hp:item.hp||0,parent:owners.get(item.parent)??-1,door:owners.get(item.door)??-1,pane:owners.get(item.pane)??-1};
  if(item.base)world.objects[indices[i]].closed=pos(item.base);
}
if(added.rows.length&&!bundles.includes(added))bundles.push(added);
assert.equal(new Set(bundles.map(b=>b.file)).size,bundles.length,"Duplicate mesh bundle target");
assert.equal(new Set(bundles.flatMap(b=>b.rows.map(r=>r.id))).size,records.size,"A mesh record would be lost");
for(const id of changed)assert.ok(!protectedIds.has(id),"A Starex update would change another object");
for(const bundle of bundles){
  if(!bundle.rows.some(row=>changed.has(row.id)))continue;
  const header=Buffer.alloc(8);header.write("VCM1");header.writeInt32LE(bundle.rows.length,4);
  fs.writeFileSync(path.join(source,"Meshes",bundle.file),zlib.gzipSync(Buffer.concat([header,...bundle.rows.map(r=>r.bytes)]),{level:6}));
}
const newBoxes=boxes.filter(b=>!b.noWalk&&b.top>b.bottom).map(b=>({
  at:pos([b.x,(b.top+b.bottom)*.5,b.z]),size:pos([b.hx*2,b.top-b.bottom,b.hz*2]),yaw:Math.atan2(b.s,b.c),
  owner:owners.get(b.fixture),bank:b.kind==="wood"?"outdoorWood":b.kind==="rock"?"outdoorStone":"indoorStone",stair:b.stair||0}));
let inserted=false;
world.boxes=world.boxes.flatMap(b=>{
  if(!indexSet.has(b.owner))return [b];
  if(inserted)return [];inserted=true;return newBoxes;
});
assert.ok(inserted);
assert.equal(JSON.stringify(world.objects.filter((_,i)=>!indexSet.has(i))),unrelated);
assert.equal(JSON.stringify(world.boxes.filter(b=>!indexSet.has(b.owner))),otherBoxes);
fs.writeFileSync(worldPath,JSON.stringify(world));
const linksPath=path.join(source,"../Resources/ValleyMap/Fixtures.json"),links=JSON.parse(fs.readFileSync(linksPath));
const otherLinks=JSON.stringify(links.fixtures.filter(e=>!indexSet.has(e.id)));
for(const entry of links.fixtures){
  if(!indexSet.has(entry.id))continue;
  const item=items[indices.indexOf(entry.id)],use=item.use;
  assert.ok(use);entry.useAt=[use.x,(use.top+use.bottom)*.5,use.z];
  entry.useSize=[use.hx*2,use.top-use.bottom,use.hz*2];entry.grip=item.grip?.at;
}
const linkedIds=new Set(links.fixtures.map(e=>e.id));
for(const [i,item]of items.entries())if(item.use&&!linkedIds.has(indices[i])){const use=item.use;links.fixtures.push({id:indices[i],label:item.label,useAt:[use.x,(use.top+use.bottom)*.5,use.z],useSize:[use.hx*2,use.top-use.bottom,use.hz*2],grip:item.grip?.at});}
for(const [i,car] of scene.vehicles.entries()){
  const a=car.cabin,entry=links.vehicles[world.objects[bodies[i]].car];assert.ok(entry);
  entry.cabin=[a.halfX,a.rear,a.front,a.floor,a.ceiling];
}
assert.equal(JSON.stringify(links.fixtures.filter(e=>!indexSet.has(e.id))),otherLinks);
fs.writeFileSync(linksPath,JSON.stringify(links).replaceAll('},{"id":','},\n{"id":'));
console.log("Updated",changed.size,"Starex meshes,",indices.length,"fixtures and",newBoxes.length,"collision boxes.");
console.log("Preserved all unrelated world objects, collision boxes, use links and existing registration UVs.");
