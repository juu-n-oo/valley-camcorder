"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),zlib=require("node:zlib");
const root=path.resolve(__dirname,".."),context={ValleyBlenderModels:{}};vm.createContext(context);
vm.runInContext(fs.readFileSync(path.join(root,"reference-forest-models.js"),"utf8"),context);
const models=context.ValleyBlenderModels;
test("Three forked broadleaf variants retain valid Blender geometry, photographed UVs and buried roots",()=>{
 for(let k=0;k<3;k++){
  const m=models["reference_broadleaf_"+k];assert(m&&m.parts.some(p=>p.slot==="leaves")&&m.parts.some(p=>p.slot==="bark"));
  assert(m.source.references.length===4);let rootY=Infinity,top=-Infinity;
  for(const part of m.parts){
   const bytes=Buffer.from(part.vertices,"base64"),v=new Float32Array(bytes.buffer,bytes.byteOffset,bytes.length/4);
   const ib=Buffer.from(part.indices,"base64"),indices=new Uint32Array(ib.buffer,ib.byteOffset,ib.length/4);
   assert(v.length%11===0&&indices.length%3===0);
   for(const i of indices)assert(i<v.length/11);
   for(let i=0;i<v.length;i+=11){
    assert([...v.slice(i,i+11)].every(Number.isFinite));assert(Math.abs(Math.hypot(v[i+3],v[i+4],v[i+5])-1)<.002);
    rootY=Math.min(rootY,v[i+1]);top=Math.max(top,v[i+1]);
    if(part.slot==="leaves")assert(v[i+6]>=-.001&&v[i+6]<=1.001&&v[i+7]>=-.001&&v[i+7]<=1.001);
   }
  }
  assert(rootY<0&&top>1);
 }
});
test("Worn pavers use four distinct chipped outlines rather than identical rectangular boxes",()=>{
 const shapes=[];
 for(let i=0;i<4;i++){const m=models["reference_paver_"+i];assert(m.parts[0].slot==="paving");shapes.push(m.parts[0].vertices);}
 assert.equal(new Set(shapes).size,4);
});
test("Surface provenance identifies all four original videos and a real forest photograph",()=>{
 const p=JSON.parse(fs.readFileSync(path.join(root,"assets/reference-terrain/provenance.json"),"utf8"));
 assert.equal(p.referenceClips.length,4);p.referenceClips.forEach(c=>assert(/^[a-f0-9]{64}$/.test(c.sha256)));
 for(const name of ["Gravel","Granite","ForestFloor","Bark"]){const b=fs.readFileSync(path.join(root,"assets/reference-terrain",name+".png"));assert.equal(b.readUInt32BE(16),512);assert.equal(b.readUInt32BE(20),512);}
 assert(p.referencePhoto.endsWith(".jpg"));
});
test("Photographed foliage contains opaque leaves and transparent sky gaps",()=>{
 const b=fs.readFileSync(path.join(root,"assets/reference-terrain/Leaves.png")),parts=[];let at=8;
 while(at<b.length){const size=b.readUInt32BE(at),kind=b.toString("ascii",at+4,at+8);if(kind==="IDAT")parts.push(b.subarray(at+8,at+8+size));at+=size+12;}
 const data=zlib.inflateSync(Buffer.concat(parts)),stride=1024*4+1;let empty=0,solid=0;
 for(let y=0;y<512;y++){assert.equal(data[y*stride],0);for(let x=0;x<1024;x++){const a=data[y*stride+1+x*4+3];empty+=a<40;solid+=a>220;}}
 assert(empty>1024*512*.12&&solid>1024*512*.20);
});
