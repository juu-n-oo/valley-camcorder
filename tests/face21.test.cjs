
"use strict";
const {test}=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),p=require("node:path"),vm=require("node:vm"),crypto=require("node:crypto");
const G=p.resolve(__dirname,".."),PNG=require("./helpers/face21-png.cjs"),c={ValleyBlenderModels:{}};vm.createContext(c);vm.runInContext(fs.readFileSync(p.join(G,"head-source21.js"),"utf8"),c);
const D=c.NajinFace21,M=c.ValleyBlenderModels.najin_head,manifest=JSON.parse(fs.readFileSync(p.join(G,"blender/najin-fbx-face21-manifest.json"))),sha=b=>crypto.createHash("sha256").update(b).digest("hex"),asset=f=>PNG.read(p.join(G,"assets/characters/najin-face21",f));
function painter(){return require("../face21-paint.js").createPainter(D.fields,asset("face-fields21.png").data,D.fields.eyes.map(e=>asset(e.sprite.file)),D.source.scale,asset("static-clean21.png").data);}
test("active page loads exact FBX head after rig weights, without discarded face surfaces",()=>{
 const html=fs.readFileSync(p.join(G,"index.html"),"utf8");assert.ok(html.indexOf('src="head-source21.js"')>html.indexOf('src="rig-weights17.js"'));for(const x of ["face-clean15","eye-surface15","face-morph06","face-stroke06"])assert.ok(!html.includes('src="'+x));for(const x of ["face21-paint.js","face21.js"])assert.ok(html.includes(x));
});
test("source geometry, original UV and triangle topology stay fixed",()=>{
 const b=Buffer.from(M.parts[0].vertices,"base64"),v=new Float32Array(Uint8Array.from(b).buffer),n=v.length/11,xyz=Buffer.alloc(n*12),uv=Buffer.alloc(n*8);for(let i=0;i<n;i++){for(let k=0;k<3;k++)xyz.writeFloatLE(v[i*11+k],i*12+k*4);for(let k=0;k<2;k++)uv.writeFloatLE(v[i*11+6+k],i*8+k*4);}
 assert.equal(n,294546);assert.equal(sha(xyz),manifest.positionSHA256);assert.equal(sha(uv),manifest.uvSHA256);assert.equal(sha(Buffer.from(M.parts[0].indices,"base64")),manifest.indexSHA256);assert.equal(M.jointCount,32);assert.equal(M.skinning15,"dualQuaternion");
});
test("all delivered texture assets match the reviewed version",()=>{for(const[f,h]of Object.entries(manifest.assets))assert.equal(sha(fs.readFileSync(p.join(G,"assets/characters/najin-face21",f))),h);});
test("blink and gaze change only eyes; closed lids have no white or pupil leakage",()=>{
 const a=painter(),base=Buffer.from(a.pixels),eyes=new Set(a.eyeCache.flat().map(q=>q.at));let previousWhite=Infinity;
 for(const blink of[0,.25,.5,.75,1]){
  let whiteAtCenter;
  for(const gx of[-1,0,1])for(const gy of[-1,0,1]){
   a.paint(blink,[gx,gy]);let whites=0;
   for(let i=0;i<a.pixels.length;i+=4)if(!eyes.has(i))for(let k=0;k<4;k++)assert.equal(a.pixels[i+k],base[i+k],"animation changed mouth, brow or fringe");
   for(const e of a.eyeCache)for(const q of e){
    const r=a.pixels[q.at],g=a.pixels[q.at+1],b=a.pixels[q.at+2];
    if(Math.min(r,g,b)>150&&Math.abs(r-g)<18&&Math.abs(r-b)<25)whites++;
    if(blink===0&&q.sdf>8&&q.v>.15&&q.v<.85)assert.ok(!(r-g>20&&g-b>10),"skin color invaded open sclera");
   }
   if(blink===1)assert.equal(whites,0,"closed eyes leaked white");
   if(gx===0&&gy===0)whiteAtCenter=whites;
  }
  assert.ok(whiteAtCenter<=previousWhite);previousWhite=whiteAtCenter;
 }
});
test("bold upper eyelid remains thicker than the lower line",()=>{
 const a=painter(),rgb=(x,y)=>Array.from(a.pixels.subarray((y*a.width+x)*4,(y*a.width+x)*4+3)),dark=(x,y)=>Math.max(...rgb(x,y))<50;
 let upper=0,lower=0;for(let y=560;y<586;y++)upper+=dark(290,y);for(let y=677;y<692;y++)lower+=dark(290,y);assert.ok(upper>=7);assert.ok(upper>=lower*1.5);
});
test("neutral contours are smooth and gaze preserves aperture and pupil scale",()=>{
 for(const e of D.fields.eyes){for(let x=20;x<e.topByColumn.length-20;x++){const q=e.topByColumn;assert.ok(Math.abs(q[x+1]-2*q[x]+q[x-1])<.6);}assert.ok(e.pupil[2]>=35&&e.pupil[2]<=38);assert.ok(e.pupil[3]>=36&&e.pupil[3]<=40);}
 const a=painter(),first=Buffer.from(a.pixels);a.paint(0,[1,-1]);for(const eye of a.eyeCache)for(const q of eye)assert.equal(a.pixels[q.at+3],first[q.at+3],"gaze changed eye footprint");
});
test("one connected mouth line replaces the three FBX mouth marks",()=>{
 const a=painter(),ids=new Set(a.mouthCache.filter(i=>Math.max(a.pixels[i],a.pixels[i+1],a.pixels[i+2])<80).map(i=>i/4));let components=0;
 while(ids.size){components++;const stack=[ids.values().next().value];ids.delete(stack[0]);while(stack.length){const i=stack.pop();for(const j of[i-1,i+1,i-a.width,i+a.width])if(ids.delete(j))stack.push(j);}}
 assert.equal(components,1);assert.equal(D.fields.mouth.mouthCount,1);
});
test("false brows on the fringe and original black brow wedges are covered",()=>{
 const clean=asset("static-clean21.png");for(const[x,y,minR]of[[290,402,50],[715,401,50],[435,490,180],[584,490,180]]){const at=(y*clean.width+x)*4;assert.ok(clean.data[at+3]>100);assert.ok(clean.data[at]>minR);}
});

test("painted facial features cannot be classified as hair",()=>{const v=new Float32Array(Uint8Array.from(Buffer.from(M.parts[0].vertices,"base64")).buffer);let checked=0;for(let i=0;i<v.length;i+=11){const u=v[i]*D.map[0]+D.map[2],y=v[i+1]*D.map[1]+D.map[3];if(u*1024>280&&u*1024<730&&y*1024>730&&y*1024<835&&v[i+2]<D.gate-.005){assert.ok(v[i+8]>.99,"mouth pigment was classified as hair");checked++;}}assert.ok(checked>100);});
test("restored neck reaches the collar and retains valid rig weights",()=>{const n=c.ValleyBlenderModels.najin_neck_join21;assert.ok(n);const part=n.parts[0],v=new Float32Array(Uint8Array.from(Buffer.from(part.vertices,"base64")).buffer),j=new Uint16Array(Uint8Array.from(Buffer.from(part.joints,"base64")).buffer),w=new Float32Array(Uint8Array.from(Buffer.from(part.weights,"base64")).buffer);let low=Infinity,high=-Infinity;for(let i=0;i<v.length;i+=11){low=Math.min(low,v[i+1]);high=Math.max(high,v[i+1]);}assert.ok(low<1.25&&high<1.3451);for(let i=0;i<w.length;i+=4){assert.ok(Math.abs(w[i]+w[i+1]+w[i+2]+w[i+3]-1)<.00001);for(let k=0;k<4;k++)assert.ok(j[i+k]<32);}assert.equal(part.slot,"neck21");});
