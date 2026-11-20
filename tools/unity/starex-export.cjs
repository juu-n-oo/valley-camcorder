"use strict";
// Refresh the Starex mesh records in an existing full map bake; preserve all other records and the registration atlas.
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),zlib=require("node:zlib");
const assert=require("node:assert/strict"),meshBundle=require("./mesh-bundle.cjs");
const root=path.resolve(__dirname,"../.."),source=process.argv[2]?path.resolve(process.argv[2]):path.join(root,"unity/Assets/Valley/Source");
const world=JSON.parse(fs.readFileSync(path.join(source,"World.json"))),c=vm.createContext({atob});
for(const f of ["render","blender-models","starex-models","blender-assets","roadview-layout","valley","roadview","roadview-interiors","props","roadview-vehicles","roadview-starex"])
  vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),c,{filename:f});
const V=vm.runInContext("Valley",c),sites=V.roadLayout.layout().parkedVans;
const material={plain:0,fabric:14,gloss:15,label:23,carPaint:39,carMetal:40,carGlass:41,carWood:42,carLeather:43,carTire:44,carLens:45,carOptic:48,carBay:49,carCarpet:50};
const scene={material,items:[],props:[],renderer:{mesh:(shape,material)=>({shape,material})},
  collider:(x,y,z,size,yaw,kind,hit)=>V.roadview.boxAt([x,y,z],size,yaw,kind,hit)};
const indices=world.objects.flatMap((item,i)=>item.label.startsWith("Starex ")?[i]:[]);
const bodies=indices.filter(i=>world.objects[i].label==="Starex body");
assert.equal(bodies.length,sites.length,"Run the full map exporter when the parking layout changes");
V.starex.build(scene,sites,{uv:()=>[[0,0],[1,0],[1,1],[0,1]]},(x,z)=>{
  const i=sites.findIndex(s=>s.x===x&&s.z===z),old=world.objects[bodies[i]];
  assert.ok(Math.hypot(old.matrix[12]-x,old.matrix[14]-z)<.00006,"Parking layout changed");
  return old.matrix[13]-(sites[i].lot?.030:.014);
});
const items=scene.items.filter(p=>p.meshes.length||p.use);
assert.equal(items.length,indices.length,"Run the full map exporter when fixture topology changes");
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
  assert.equal(at,bytes.length);bundles.push({file,rows,dirty:false});
}
const changed=new Set(),known=new Map();
for(const [i,item] of items.entries()){
  const old=world.objects[indices[i]];assert.equal(old.label,item.label);assert.equal(old.kind,item.kind);
  const rows=old.meshes.map(id=>records.get(id));
  assert.equal(item.meshes.length,rows.length,"Material topology changed");
  for(const mesh of item.meshes){
    if(mesh.material===23)continue; // These UVs refer to the existing RoadSigns atlas.
    const row=rows.find(r=>r.material===mesh.material);assert.ok(row);
    if(known.has(row.id)){assert.equal(known.get(row.id),mesh);continue;}
    known.set(row.id,mesh);
    const next=zlib.gunzipSync(meshBundle([mesh],[0])).subarray(8);next.writeInt32LE(row.id,0);
    if(!next.equals(row.bytes)){row.bytes=next;changed.add(row.id);}
  }
}
for(const bundle of bundles){
  if(!bundle.rows.some(row=>changed.has(row.id)))continue;
  const header=Buffer.alloc(8);header.write("VCM1");header.writeInt32LE(bundle.rows.length,4);
  fs.writeFileSync(path.join(source,"Meshes",bundle.file),zlib.gzipSync(Buffer.concat([header,...bundle.rows.map(r=>r.bytes)]),{level:6}));
}
const linksPath=path.join(source,"../Resources/ValleyMap/Fixtures.json");
if(fs.existsSync(linksPath)){
  const links=JSON.parse(fs.readFileSync(linksPath));
  for(const [i,car] of scene.vehicles.entries()){
    const cabin=car.cabin,entry=links.vehicles[world.objects[bodies[i]].car];assert.ok(entry);
    entry.cabin=[cabin.halfX,cabin.rear,cabin.front,cabin.floor,cabin.ceiling];
  }
  fs.writeFileSync(linksPath,JSON.stringify(links).replaceAll('},{"id":','},\n{"id":'));
}
console.log("Updated",changed.size,"Starex meshes; other vehicle, terrain, fixture and registration records preserved.");
