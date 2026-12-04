"use strict";
const {test}=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),crypto=require("node:crypto");
const G=path.resolve(__dirname,".."),PNG=require("./helpers/face21-png.cjs"),c={ValleyBlenderModels:{}};vm.createContext(c);vm.runInContext(fs.readFileSync(G+"/head-source21.js","utf8"),c);vm.runInContext(fs.readFileSync(G+"/hair-mask22.js","utf8"),c);
const D=c.NajinFace21,M=c.ValleyBlenderModels.najin_head,manifest=JSON.parse(fs.readFileSync(G+"/"+D.manifest)),sha=b=>crypto.createHash("sha256").update(b).digest("hex"),asset=f=>PNG.read(G+"/"+D.assetRoot+"/"+f),floats=s=>new Float32Array(Uint8Array.from(Buffer.from(s,"base64")).buffer),vertices=floats(M.parts[0].vertices);
function painter(){return require("../face21-paint.js").createPainter(D.fields,asset("face-fields22.png").data,[],D.source.scale,asset("static-ink22.png").data);}
function channels(v,cols){const b=Buffer.alloc(v.length/11*cols.length*4);for(let i=0;i<v.length/11;i++)for(let k=0;k<cols.length;k++)b.writeFloatLE(v[i*11+cols[k]],(i*cols.length+k)*4);return b;}
test("active model uses cleaned UV and current hair indices without discarded face surfaces",()=>{
 const html=fs.readFileSync(G+"/index.html","utf8");assert.equal(D.version,22);assert.ok(html.indexOf('src="head-source21.js"')>html.indexOf('src="rig-weights17.js"'));assert.ok(html.includes('src="hair-mask22.js"'));assert.ok(!html.includes('src="hair-mask05.js"'));
 for(const x of["face-clean15","eye-surface15","face-morph06","face-stroke06"])assert.ok(!html.includes('src="'+x));
});
test("face depth polish retains original frontal layout, UV and rig",()=>{
 assert.equal(vertices.length/11,294546);assert.equal(sha(channels(vertices,[0,1])),manifest.originalXYSHA256);assert.equal(sha(channels(vertices,[6,7])),manifest.originalUVSHA256);
 assert.equal(sha(Buffer.from(M.parts[0].joints,"base64")),manifest.originalJointsSHA256);assert.equal(sha(Buffer.from(M.parts[0].weights,"base64")),manifest.originalWeightsSHA256);
 assert.ok(manifest.geometry.maxFaceDepthChangeMetres<=.006001);assert.ok(manifest.geometry.hairPositionsBitIdentical);assert.equal(manifest.geometry.hairBrowDepthChangeMaxMetres,0);assert.ok(manifest.geometry.lowerNeckPositionsBitIdentical);assert.equal(M.jointCount,32);assert.equal(M.skinning15,"dualQuaternion");
});
test("delivered texture assets match the reviewed originals",()=>{for(const[f,h]of Object.entries(manifest.assets))assert.equal(sha(fs.readFileSync(G+"/"+D.assetRoot+"/"+f)),h);});
test("skin between eyes and mouth is transparent, with only one connected mouth",()=>{
 const a=painter();for(let y=702;y<767;y++)for(let x=200;x<825;x++)assert.equal(a.pixels[(y*a.width+x)*4+3],0);
 const ids=new Set(a.mouthCache.filter(i=>a.pixels[i+3]>96).map(i=>i/4));let components=0;
 while(ids.size){components++;const stack=[ids.values().next().value];ids.delete(stack[0]);while(stack.length){const i=stack.pop();for(const j of[i-1,i+1,i-a.width,i+a.width])if(ids.delete(j))stack.push(j);}}
 assert.equal(components,1);assert.equal(D.fields.mouth.mouthCount,1);
});
test("blink/gaze change only eyes and never introduce skin pixels or closed-eye whites",()=>{
 const a=painter(),frozen=()=>{const b=Buffer.from(a.pixels);for(const eye of a.eyeCache)for(const q of eye)b.fill(0,q.at,q.at+4);return b;},staticInk=frozen();let previous=Infinity;
 for(const blink of[0,.25,.5,.75,1]){
  let centerWhites;
  for(const gaze of[[-1,-1],[-1,1],[0,0],[1,-1],[1,1]]){
   a.paint(blink,gaze);assert.ok(frozen().equals(staticInk),"mouth/brow changed during eyes animation");let whites=0,badSkin=0,badPremult=0;
   for(const eye of a.eyeCache)for(const q of eye){const at=q.at,r=a.pixels[at],g=a.pixels[at+1],b=a.pixels[at+2],alpha=a.pixels[at+3];
    if(Math.min(r,g,b)>150&&Math.max(r,g,b)-Math.min(r,g,b)<20)whites++;
    if(alpha>250&&r-g>20&&g-b>10)badSkin++;
    if(Math.max(r,g,b)>alpha+1)badPremult++;
   }
   assert.equal(badSkin,0,"skin was painted into eye");assert.equal(badPremult,0);
   if(blink===1)assert.equal(whites,0);if(gaze[0]===0)centerWhites=whites;
  }assert.ok(centerWhites<=previous);previous=centerWhites;
 }
});
test("rounded neutral contour keeps bold upper line and fixed pupil scale",()=>{
 const a=painter();const dark=(x,y)=>{const i=(y*a.width+x)*4;return a.pixels[i+3]>128&&Math.max(a.pixels[i],a.pixels[i+1],a.pixels[i+2])<45;};
 let upper=0,lower=0;for(let y=560;y<586;y++)upper+=dark(290,y);for(let y=677;y<692;y++)lower+=dark(290,y);assert.ok(upper>=7&&upper>=lower*1.5);
 assert.deepEqual(Array.from(D.fields.eyes[0].pupil),[370.5,616.5,36.5,37.5]);assert.deepEqual(Array.from(D.fields.eyes[1].pupil),[654,615.5,36,38.5]);
 const neutral=Buffer.from(a.pixels);a.paint(0,[1,-1]);let alphaChanged=0;for(const e of a.eyeCache)for(const q of e)alphaChanged+=a.pixels[q.at+3]!==neutral[q.at+3];assert.equal(alphaChanged,0,"gaze changed aperture");
});
test("current front-lock physics masks exclude all facial skin",()=>{
 let checked=0;for(const lock of c.NajinSideLocks05)for(const id of lock.indices){assert.ok(id<vertices.length/11);assert.ok(vertices[id*11+8]<.01,"face vertex moved as hair");assert.ok(vertices[id*11+1]<1.4921);checked++;}assert.ok(checked>20000);
});
test("canonical neck and its weights are preserved exactly",()=>{
 const n=c.ValleyBlenderModels.najin_neck_join21;assert.equal(sha(Buffer.from(n.parts[0].vertices,"base64")),manifest.neckVertexSHA256);assert.equal(sha(Buffer.from(n.parts[0].weights,"base64")),manifest.neckWeightSHA256);
 const w=floats(n.parts[0].weights);for(let i=0;i<w.length;i+=4)assert.ok(Math.abs(w[i]+w[i+1]+w[i+2]+w[i+3]-1)<.00001);assert.equal(n.parts[0].slot,"neck21");
});
test("renderer composes premultiplied feature ink after separate skin/hair lighting",()=>{
 const s=fs.readFileSync(G+"/render.js","utf8");assert.ok(s.includes("paint22.rgb*ownership22"));assert.ok(s.includes("hairNormal22"));assert.ok(s.includes("pigment22.a"));assert.ok(!s.includes("hairSafeCleanup21"));
 const runtime=fs.readFileSync(G+"/face21.js","utf8");assert.ok(runtime.includes("hair:true"));assert.ok(!runtime.includes("D.assets.clean"));assert.ok(!runtime.includes("D.assets.classes"));
});
