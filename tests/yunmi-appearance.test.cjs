"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob});
for(const f of ["render","blender-models","yunmi-models","blender-assets","animation","weapon-hands","yunmi-player"])
 vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),ctx,{filename:f});
const V=vm.runInContext("Valley",ctx);
function vertices(key){return V.blenderAssets.get("yunmi_"+key).parts.flatMap(p=>
 Array.from({length:p.shape.vertices.length/11},(_,i)=>Array.from(p.shape.vertices.subarray(i*11,i*11+11))));}
test("The primary camisole opening leaves the reference neck and upper chest visible",()=>{
 const rig=V.blenderAssets.get("yunmi_shirt").anchors.rig;
 const chin=Math.min(...vertices("head").map(v=>v[1]))+rig[2].at[1];
 const collar=vertices("shirt").filter(v=>Math.abs(v[0])<.055&&Math.abs(v[2])>.06&&v[1]>1.12);
 const opening=Math.max(...collar.map(v=>v[1]));
 assert(chin-opening>.070&&chin-opening<.215,"the open camisole leaves 70–215 mm between jaw and neckline");
 const recipe=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi/Character.json")));
 assert(recipe.parts.some(p=>p.name==="hand_relaxed"),"native idle hands use the softly curled asset");
 const posed=vertices("hand_relaxed"),flat=vertices("hand");
 assert(Math.max(...posed.map(v=>v[1]))-Math.min(...posed.map(v=>v[1]))>
        Math.max(...flat.map(v=>v[1]))-Math.min(...flat.map(v=>v[1]))+.01,"resting fingers form a real curved volume");
});
test("A standing character keeps soft knees and elbows near the body without forced symmetric bows",()=>{
 const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})},y=new V.Yunmi(renderer);
 const p={x:0,z:0,feet:0,eyeHeight:1.51,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,prone:false,swim:{active:false,diving:false}};
 y.thirdPerson=true;y.update(.02,p,null,false);y.render(p,null,false);
 for(const [upper,lower]of [[7,8],[9,10]]){
  const hip=V.point(y.jointMatrices[upper],[0,0,0]),knee=V.point(y.jointMatrices[lower],[0,0,0]);
  const ankle=V.point(y.jointMatrices[lower],[0,-.400,0]);
  const bend=Math.PI-Math.acos(Math.max(-1,Math.min(1,V.dot(V.unit(V.minus(hip,knee)),V.unit(V.minus(ankle,knee))))));
  assert(bend<.40,"resting knee is softly bent by less than 23 degrees");
 }
 assert(Math.abs(y.jointMatrices[4][12])<.24&&Math.abs(y.jointMatrices[6][12])<.24,"elbows do not stick sideways");
 assert(Math.abs(y.jointMatrices[4][13]-y.jointMatrices[6][13])>.001,"idle arms have a slight natural asymmetry");
});
test("Neutral face ink stays in thin strokes rather than large black eye-corner patches",()=>{
 const asset=V.blenderAssets.get("yunmi_face_neutral");
 for(const {shape:{vertices:a,indices}}of asset.parts)for(let i=0;i<indices.length;i+=3){
  const ids=Array.from(indices.subarray(i,i+3),n=>n*11);
  if(!ids.every(n=>a[n+8]<.5&&a[n+9]<.5))continue;
  const points=ids.map(n=>Array.from(a.subarray(n,n+3)));
  const area=Math.hypot(...V.cross(V.minus(points[1],points[0]),V.minus(points[2],points[0])))*.5;
  assert(area<.00002,"dark facial triangles remain fine line art");
 }
 assert(asset.parts.every(p=>p.slot==="face"),"eye whites and ink keep the flat drawing material");
});

test("The primary garment silhouettes and palette retain the supplied camisole and full-length trousers",()=>{
 const shirt=vertices("shirt"),pants=vertices("shorts");
 const green=shirt.filter(v=>v[9]>v[8]*1.03&&v[9]>v[10]*1.03).length/shirt.length;
 const dark=pants.filter(v=>(v[8]+v[9]+v[10])/3<.30).length/pants.length;
 assert(green>.35,"the visible top is chestnut-haired Yunmi's dark green camisole");
 assert(dark>.80,"full-length trousers retain the dark primary palette");
 assert(Math.min(...pants.map(v=>v[1]))<.16&&Math.max(...pants.map(v=>v[1]))>.89,
  "trousers run from the waist to the shoe tops instead of ending as shorts");
});
test("The rebuilt head has a tapered cheek-to-chin silhouette rather than the old square jaw",()=>{
 const head=vertices("head"),front=head.filter(v=>v[2]<-.035);
 const width=2*Math.max(...front.map(v=>Math.abs(v[0])));
 const jaw=front.filter(v=>v[1]>-.111&&v[1]<-.094);
 const chin=front.filter(v=>v[1]>-.138&&v[1]<-.120);
 assert(width>.21&&width<.25,"face width stays close to the reviewed 238 mm skin design");
 assert(jaw.length&&chin.length);
 assert(2*Math.max(...jaw.map(v=>Math.abs(v[0])))/width<.81,"lower jaw narrows below the cheeks");
 assert(2*Math.max(...chin.map(v=>Math.abs(v[0])))/width<.65,"chin remains a soft tapered point");
});

test("The swept fringe leaves both neutral iris centres visible from the front",()=>{
 const anchors=V.blenderAssets.get("yunmi_shirt").anchors,face=V.blenderAssets.get("yunmi_face_neutral").parts[0].shape.vertices;
 const hair=V.blenderAssets.get("yunmi_hair");
 for(const tag of ["left","right"]){
  const range=anchors.face.ranges["eye_"+tag+"_white"];
  const [cx,cy]=anchors.face.landmarks.eyeCenters[tag==="left"?0:1];
  let closest=null,best=Infinity;
  for(let i=range[0];i<range[1];i++){
   const d=(face[i*11]-cx)**2+(face[i*11+1]-cy)**2;
   if(d<best){best=d;closest=Array.from(face.slice(i*11,i*11+3));}
  }
  assert(closest);
  const origin=[cx,cy,-.55],limit=closest[2]-origin[2]-.001;
  let obstruction=Infinity;
  for(const {shape:{vertices:a,indices}} of hair.parts)for(let i=0;i<indices.length;i+=3){
   const p=[0,1,2].map(k=>Array.from(a.slice(indices[i+k]*11,indices[i+k]*11+3)));
   const e1=V.minus(p[1],p[0]),e2=V.minus(p[2],p[0]),h=V.cross([0,0,1],e2),det=V.dot(e1,h);
   if(Math.abs(det)<1e-10)continue;
   const s=V.minus(origin,p[0]),u=V.dot(s,h)/det;if(u<0||u>1)continue;
   const q=V.cross(s,e1),v=V.dot([0,0,1],q)/det;if(v<0||u+v>1)continue;
   const t=V.dot(e2,q)/det;if(t>0)obstruction=Math.min(obstruction,t);
  }
  assert(obstruction>=limit,"hair must not cover the "+tag+" iris centre");
 }
});
