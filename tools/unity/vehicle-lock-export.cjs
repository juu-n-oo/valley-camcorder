"use strict";
// Update the four door liners and shared lock rocker without rebuilding the landscape.
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),zlib=require("node:zlib");
const assert=require("node:assert/strict"),meshBundle=require("./mesh-bundle.cjs");
const root=path.resolve(__dirname,"../.."),source=path.join(root,"unity/Assets/Valley/Source");
const linksPath=path.join(root,"unity/Assets/Valley/Resources/ValleyMap/Fixtures.json");
const worldPath=path.join(source,"World.json"),world=JSON.parse(fs.readFileSync(worldPath));
const links=JSON.parse(fs.readFileSync(linksPath)),before=JSON.parse(JSON.stringify(world));
const context=vm.createContext({atob});
for(const file of ["render","blender-models","blender-assets","roadview-layout","valley","roadview","roadview-interiors","props","roadview-vehicles"])
  vm.runInContext(fs.readFileSync(path.join(root,file+".js"),"utf8"),context,{filename:file});
const V=vm.runInContext("Valley",context);
const material={plain:0,fabric:14,gloss:15,label:23,carPaint:39,carMetal:40,carGlass:41,
  carWood:42,carLeather:43,carTire:44,carLens:45,carOptic:48,carBay:49,carCarpet:50};
const scene={material,items:[],props:[],renderer:{mesh:(shape,material)=>({shape,material})},
  collider:(x,y,z,size,yaw,kind,hit)=>V.roadview.boxAt([x,y,z],size,yaw,kind,hit)};
const sites=V.roadLayout.layout().parkedCars;
const sonataCars=new Set(world.objects.filter(item=>item.label.startsWith("Sonata ")).map(item=>item.car));
const oldCars=links.vehicles.filter((item,i)=>sonataCars.has(i));
assert.equal(sites.length,oldCars.length);
const heights=new Map(sites.map((site,i)=>{
  const old=oldCars[i];
  assert.ok(Math.hypot(old.at[0]-site.x,old.at[2]-site.z)<.00001);
  assert.ok(Math.abs(old.yaw-site.yaw)<.00001);
  return [site,old.at[1]-(site.lot ? .030 : .014)];
}));
V.vehicles.build(scene,sites,{uv:()=>[[0,0],[1,0],[1,1],[0,1]]},(x,z)=>
  heights.get(sites.find(site=>site.x===x&&site.z===z)));
const items=[...scene.items,...scene.props].filter(item=>item.meshes?.length||item.use||item.installed);
const indices=world.objects.flatMap((item,i)=>sonataCars.has(item.car)||
  item.parent>=0&&sonataCars.has(world.objects[item.parent].car)?[i]:[]);
assert.equal(items.length,indices.length,"Vehicle fixture topology changed");
const owners=new Map(items.map((item,i)=>[item,indices[i]]));
for(const [i,item] of items.entries()){
  const old=world.objects[indices[i]];
  assert.equal(old.kind,item.kind);
  assert.equal(old.parent,owners.get(item.parent??item.installed?.parent)??-1);
}
// Keep every unrelated packed record byte-for-byte intact, including mesh IDs.
const bundles=[],records=new Map();
for(const file of fs.readdirSync(path.join(source,"Meshes")).filter(f=>f.endsWith(".valleymesh"))){
  const bytes=zlib.gunzipSync(fs.readFileSync(path.join(source,"Meshes",file)));
  assert.equal(bytes.toString("ascii",0,4),"VCM1");
  const bundle={file,rows:[],dirty:false};let at=8;
  for(let i=0;i<bytes.readUInt32LE(4);i++){
    const id=bytes.readInt32LE(at),material=bytes.readInt32LE(at+4);
    const length=20+bytes.readInt32LE(at+8)*29+bytes.readInt32LE(at+12)*bytes.readInt32LE(at+16);
    assert.ok(!records.has(id),"Duplicate native mesh "+id);
    const record={id,material,bytes:bytes.subarray(at,at+length),bundle};
    bundle.rows.push(record);records.set(id,record);at+=length;
  }
  assert.equal(at,bytes.length);bundles.push(bundle);
}
let next=Math.max(...records.keys())+1;
const known=new Map(),replacements=new Map(),selected=new Set();
function pack(mesh,old){
  if(known.has(mesh))return known.get(mesh);
  const id=old?.id??next++,bundle=old?.bundle;
  const encoded=zlib.gunzipSync(meshBundle([mesh],[0])).subarray(8);
  encoded.writeInt32LE(id,0);
  known.set(mesh,id);
  if(replacements.has(id))assert.ok(replacements.get(id).equals(encoded),"Conflicting replacement "+id);
  replacements.set(id,encoded);
  if(old){old.bytes=encoded;old.bundle.dirty=true;}
  else {
    assert.ok(pack.destination);
    pack.destination.rows.push({id,material:mesh.material,bytes:encoded,bundle:pack.destination});
    pack.destination.dirty=true;
  }
  return id;
}
const rounded=list=>Array.from(list,n=>Math.round(n*100000)/100000);
for(const [i,item] of items.entries()){
  if(item.kind!=="carDoor"&&item.kind!=="carLock")continue;
  const id=indices[i],entry=world.objects[id],old=entry.meshes.map(key=>records.get(key));
  assert.ok(old.length&&old.every(Boolean));
  const byMaterial=new Map(old.map(record=>[record.material,record]));
  assert.equal(byMaterial.size,old.length);
  pack.destination=old[0].bundle;
  entry.meshes=Array.from(item.meshes,mesh=>pack(mesh,byMaterial.get(mesh.material)));
  entry.matrix=rounded(item.matrix);entry.swing=item.swing??0;entry.pitch=item.pitch??0;
  entry.travel=item.move?rounded(item.move):null;
  entry.grip=rounded(item.grip.at);
  entry.useSize=[item.use.hx*2,item.use.top-item.use.bottom,item.use.hz*2];
  const link=links.fixtures.find(part=>part.id===id);assert.ok(link);
  link.useAt=[item.use.x,(item.use.top+item.use.bottom)*.5,item.use.z];
  link.useSize=entry.useSize;link.grip=entry.grip;
  selected.add(id);
}
assert.equal(selected.size,sites.length*8);
for(let i=0;i<world.objects.length;i++)if(!selected.has(i))assert.deepEqual(world.objects[i],before.objects[i]);
for(const key of Object.keys(world))if(key!=="objects")assert.deepEqual(world[key],before[key]);
for(const bundle of bundles.filter(b=>b.dirty)){
  const header=Buffer.alloc(8);header.write("VCM1");header.writeUInt32LE(bundle.rows.length,4);
  fs.writeFileSync(path.join(source,"Meshes",bundle.file),
    zlib.gzipSync(Buffer.concat([header,...bundle.rows.map(row=>row.bytes)]),{level:6}));
}
fs.writeFileSync(worldPath,JSON.stringify(world));
fs.writeFileSync(linksPath,JSON.stringify(links).replaceAll('},{"id":','},\n{"id":'));
console.log("Updated",selected.size,"door/lock fixtures,",known.size,"meshes in",
  bundles.filter(b=>b.dirty).map(b=>b.file).join(", "),"; other map records unchanged.");
