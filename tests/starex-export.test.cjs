"use strict";
const {test}=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs");
const path=require("node:path"),zlib=require("node:zlib"),vm=require("node:vm"),root=path.resolve(__dirname,"..");
const source=path.join(root,"unity/Assets/Valley/Source"),world=JSON.parse(fs.readFileSync(path.join(source,"World.json")));
const c=vm.createContext({atob});
for(const f of ["render","blender-models","starex-models","blender-assets","roadview-layout","valley","roadview","roadview-interiors","props","roadview-vehicles","roadview-starex"])
  vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),c,{filename:f});
const V=vm.runInContext("Valley",c),sites=V.roadLayout.layout().parkedVans;
const material={plain:0,fabric:14,gloss:15,label:23,carPaint:39,carMetal:40,carGlass:41,carWood:42,carLeather:43,carTire:44,carLens:45,carOptic:48,carBay:49,carCarpet:50};
const ids=world.objects.flatMap((o,i)=>o.label.startsWith("Starex ")?[i]:[]);
const bodies=ids.filter(i=>world.objects[i].label==="Starex body"),boxes=[];
const scene={material,items:[],props:[],renderer:{mesh:(shape,material)=>({shape,material})},
  collider:(x,y,z,size,yaw,kind,hit)=>{const b=V.roadview.boxAt([x,y,z],size,yaw,kind,hit);boxes.push(b);return b;}};
V.starex.build(scene,sites,{uv:()=>[[0,0],[1,0],[1,1],[0,1]]},(x,z)=>{
  const i=sites.findIndex(s=>s.x===x&&s.z===z);return world.objects[bodies[i]].matrix[13]-(sites[i].lot?.030:.014);
});
const items=scene.items.filter(p=>p.meshes.length||p.use),queues=new Map();
for(const id of ids){const o=world.objects[id],key=o.car+"|"+o.label;if(!queues.has(key))queues.set(key,[]);queues.get(key).push(id);}
const itemIds=items.map(item=>{const site=scene.vehicles.indexOf(item.car),car=world.objects[bodies[site]].car;return queues.get(car+"|"+item.label).shift();}),owners=new Map(items.map((p,i)=>[p,itemIds[i]]));
const records=new Map();
for(const f of fs.readdirSync(path.join(source,"Meshes")).filter(f=>f.endsWith(".valleymesh"))){
  const bytes=zlib.gunzipSync(fs.readFileSync(path.join(source,"Meshes",f)));let at=8;
  for(let i=0;i<bytes.readInt32LE(4);i++){
    const id=bytes.readInt32LE(at),n=bytes.readInt32LE(at+8),count=bytes.readInt32LE(at+12),width=bytes.readInt32LE(at+16);
    records.set(id,{material:bytes.readInt32LE(at+4),n,bytes:bytes.subarray(at,at+20+n*29+count*width)});
    at+=20+n*29+count*width;
  }
  assert.equal(at,bytes.length);
}
const close=(a,b,tolerance=1e-5)=>assert.ok(Math.hypot(...Array.from(a,(v,i)=>v-b[i]))<tolerance);
test("every baked Starex mesh, moving pivot and handle matches the live Blender assembly",()=>{
  assert.equal(items.length,ids.length);
  for(const [i,item] of items.entries()){
    const recipe=world.objects[itemIds[i]];assert.equal(recipe.label,item.label);close(item.matrix,recipe.matrix,2e-5);
    assert.equal(recipe.parent,owners.get(item.parent)??-1);
    assert.equal(item.meshes.length,recipe.meshes.length);
    for(const mesh of item.meshes){
      const row=recipe.meshes.map(id=>records.get(id)).find(r=>r.material===mesh.material);
      assert.ok(row);assert.equal(row.n,mesh.shape.vertices.length/11);
      for(const v of [0,Math.floor(row.n/3),Math.floor(row.n/2),row.n-1]){
        const actual=[0,1,2].map(axis=>row.bytes.readFloatLE(20+v*29+axis*4));
        close(actual,mesh.shape.vertices.slice(v*11,v*11+3),2e-6);
      }
    }
    if(item.grip)close(recipe.grip,item.grip.at);
    if(item.motionRange){close(recipe.motionRange,item.motionRange);assert.equal(recipe.motionDriver,owners.get(item.motionDriver)??-1);assert.equal(recipe.roll,item.roll||0);assert.equal(recipe.pitch,item.pitch||0);}
  }
});
test("Starex plate UVs are the existing Sonata registration and follow the new front and rear panels",()=>{
  const uv=row=>Array.from({length:row.n},(_,i)=>[row.bytes.readFloatLE(38+i*29),row.bytes.readFloatLE(42+i*29)]).flat();
  const sonata=world.objects.find(o=>o.label==="Sonata carBody");
  const common=sonata.meshes.map(id=>records.get(id)).find(r=>r.material===23);assert.ok(common);
  for(const recipe of world.objects.filter(o=>o.label==="Starex body"||o.label==="Starex tailgate")){
    const row=recipe.meshes.map(id=>records.get(id)).find(r=>r.material===23);assert.ok(row);close(uv(row),uv(common),1e-7);
  }
});
test("baked collisions and use targets follow the same FBX field as the visible geometry",()=>{
  const links=JSON.parse(fs.readFileSync(path.join(source,"../Resources/ValleyMap/Fixtures.json")));
  for(const [i,item] of items.entries()){
    const id=itemIds[i],expected=boxes.filter(b=>b.fixture===item&&!b.noWalk&&b.top>b.bottom),actual=world.boxes.filter(b=>b.owner===id);
    assert.equal(actual.length,expected.length,item.label);
    for(let j=0;j<actual.length;j++){
      const b=expected[j];close(actual[j].at,[b.x,(b.top+b.bottom)/2,b.z]);close(actual[j].size,[b.hx*2,b.top-b.bottom,b.hz*2]);
    }
    if(item.use){
      const entry=links.fixtures.find(e=>e.id===id);assert.ok(entry);
      close(entry.useAt,[item.use.x,(item.use.top+item.use.bottom)/2,item.use.z]);close(entry.grip,item.grip.at);
    }
  }
});

test("all map mesh records survive adding the new folding-seat fixtures",()=>{for(const o of world.objects)for(const id of o.meshes)assert.ok(records.has(id),o.label+" references missing mesh "+id);const seats=world.objects.filter(o=>o.label.startsWith("Starex jump seat ")&&o.kind==="carStorage");assert.equal(seats.length,16);assert.equal(world.objects.filter(o=>o.motionDriver>=0&&o.motionRange?.length===2).length,32);});
