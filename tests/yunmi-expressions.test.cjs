"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob});
for(const file of ["render","blender-models","yunmi-models","blender-assets","animation","weapon-hands","yunmi-player"])
 vm.runInContext(fs.readFileSync(path.join(root,file+".js"),"utf8"),ctx,{filename:file});
const V=vm.runInContext("Valley",ctx),A=V.blenderAssets.get("yunmi_shirt").anchors;
function feature(expression,label){
 const range=A.face.ranges[label];assert(range,"missing facial feature "+label);
 const a=V.blenderAssets.get("yunmi_face_"+expression).parts[0].shape.vertices;
 return Array.from({length:range[1]-range[0]},(_,i)=>Array.from(a.slice((range[0]+i)*11,(range[0]+i)*11+3)));
}
function bounds(expression,label){
 const a=feature(expression,label),min=[0,1,2].map(k=>Math.min(...a.map(p=>p[k]))),max=[0,1,2].map(k=>Math.max(...a.map(p=>p[k])));
 return {min,max,width:max[0]-min[0],height:max[1]-min[1]};
}
function area(expression,label){
 const range=A.face.ranges[label],{shape:{vertices:a,indices}}=V.blenderAssets.get("yunmi_face_"+expression).parts[0];
 let total=0;
 for(let i=0;i<indices.length;i+=3){
  const ids=Array.from(indices.slice(i,i+3));if(!ids.every(n=>n>=range[0]&&n<range[1]))continue;
  const [p,q,r]=ids.map(n=>[a[n*11],a[n*11+1]]);
  total+=Math.abs((q[0]-p[0])*(r[1]-p[1])-(q[1]-p[1])*(r[0]-p[0]))/2;
 }
 return total;
}
function ribbonSamples(expression,label){
 const a=feature(expression,label),out=[];
 for(let i=0;i<a.length;i+=2)out.push(a[i].map((v,k)=>(v+a[i+1][k])/2));
 return out;
}
test("The reference surprise, horror, rage, grin and dejected drawings remain distinct selectable expressions",()=>{
 for(const expression of ["neutral","smile","laugh","surprised","horrified","angry","rage","sad","grin"]){
  assert(A.expressions.includes(expression),expression);
  assert(V.blenderAssets.get("yunmi_face_"+expression).parts.length);
 }
 const landmarks=A.face.landmarks;
 assert.equal(landmarks.nose,false);
 assert(!Object.keys(A.face.ranges).some(k=>/nose/.test(k)));
});
test("Surprise has round eyes and a small O while horror opens a much larger mouth",()=>{
 const surprise=bounds("surprised","mouth_inside"),horror=bounds("horrified","mouth_inside");
 assert(surprise.width>.018&&surprise.width<.041,"startle mouth is a small O");
 assert(surprise.height>.015&&surprise.height<.045,"startle O stays compact");
 assert(horror.width>surprise.width*1.8&&horror.height>surprise.height*1.7,"horror is not a resized neutral or startle mouth");
 assert(area("horrified","mouth_inside")>area("surprised","mouth_inside")*3.5,"horror has a visibly larger dark cavity");
 for(const expression of ["surprised","horrified"]){
  for(const tag of ["left","right"]){
   const eye=bounds(expression,"eye_"+tag+"_white"),iris=bounds(expression,"pupil_"+tag);
   assert(eye.width/eye.height>.72&&eye.width/eye.height<1.35,expression+" uses round whites");
   assert(eye.height>bounds("neutral","eye_"+tag+"_white").height*1.7,expression+" visibly opens the lids");
   assert(iris.width<eye.width*.20&&iris.height<eye.height*.20,expression+" pupils are tiny rather than neutral U-shaped irises");
  }
 }
});
test("Laughter closes both eyes into lifted crescents and opens a rounded bowl mouth",()=>{
 for(const tag of ["left","right"]){
  assert(area("laugh","eye_"+tag+"_white")<area("neutral","eye_"+tag+"_white")*.015,"laugh sclera fully closes");
  assert(area("laugh","pupil_"+tag)<area("neutral","pupil_"+tag)*.015,"laugh iris disappears with the lid");
  const lid=ribbonSamples("laugh","eye_"+tag+"_upper"),mid=lid[Math.floor(lid.length/2)];
  assert(mid[1]>(lid[0][1]+lid.at(-1)[1])/2+.012,"closed lid forms the reference happy crescent");
 }
 assert(bounds("laugh","mouth_inside").height>.040,"laugh mouth opens beyond a subtle smile");
 assert(area("laugh","tongue")>1e-5,"lower tongue shape remains visible");
 assert(area("laugh","teeth")<1e-7,"open laugh does not inherit clenched teeth");
});
test("Anger tilts both eye corners and brows upward outside, with clearly clenched teeth",()=>{
 for(const tag of ["left","right"]){
  for(const label of ["eye_"+tag+"_upper","brow_"+tag]){
   const line=ribbonSamples("angry",label),inner=tag==="left"?line.at(-1):line[0],outer=tag==="left"?line[0]:line.at(-1);
   assert(outer[1]>inner[1]+(label.startsWith("brow")?.020:.012),"angry "+label+" points down toward the centre");
  }
 }
 assert(area("angry","teeth")>1e-4,"gritted teeth are a real white block");
 assert(area("grin","teeth")>1e-4,"grin has its own white smile rather than the laugh mouth");
 assert(bounds("rage","mouth_inside").height>bounds("angry","mouth_inside").height*1.8,"rage expands the mouth beyond clenched anger");
});
test("Dejection raises inner brows and turns the small mouth downward",()=>{
 for(const tag of ["left","right"]){
  const line=ribbonSamples("sad","brow_"+tag),inner=tag==="left"?line.at(-1):line[0],outer=tag==="left"?line[0]:line.at(-1);
  assert(inner[1]>outer[1]+.014,"sad inner brow rises above its outer end");
 }
 const lip=ribbonSamples("sad","mouth_upper"),middle=lip[Math.floor(lip.length/2)],corners=(lip[0][1]+lip.at(-1)[1])/2;
 assert(middle[1]>corners+.002,"dejected mouth corners turn downward");
 assert(bounds("sad","mouth_inside").width<.065,"dejected mouth stays small");
 assert(area("sad","teeth")<1e-7,"dejection does not inherit a grin");
});


test("Eye whites never fold into crossed or inverted patches",()=>{
 for(const expression of A.expressions)for(const tag of ["left","right"]){
  const key="eye_"+tag+"_white",range=A.face.ranges[key];
  const {shape:{vertices:a,indices}}=V.blenderAssets.get("yunmi_face_"+expression).parts[0];
  for(let i=0;i<indices.length;i+=3){
   const ids=Array.from(indices.slice(i,i+3));if(!ids.every(n=>n>=range[0]&&n<range[1]))continue;
   const [p,q,r]=ids.map(n=>[a[n*11],a[n*11+1]]);
   const signed=((q[0]-p[0])*(r[1]-p[1])-(q[1]-p[1])*(r[0]-p[0]))/2;
   assert(signed<2e-9,expression+" "+tag+" sclera has no crossed or inverted patches");
  }
 }
});
test("Iris outlines stay behind the actual sloping upper and lower lids",()=>{
 for(const expression of A.expressions)for(const tag of ["left","right"]){
  const key="eye_"+tag+"_white";if(area(expression,key)<1e-7)continue;
  const upper=ribbonSamples(expression,"eye_"+tag+"_upper"),lower=ribbonSamples(expression,"eye_"+tag+"_lower");
  function at(line,x){
   if(x<=line[0][0])return line[0][1];
   for(let i=1;i<line.length;i++)if(x<=line[i][0]){
    const t=(x-line[i-1][0])/(line[i][0]-line[i-1][0]);
    return line[i-1][1]*(1-t)+line[i][1]*t;
   }
   return line.at(-1)[1];
  }
  for(const p of feature(expression,"pupil_"+tag)){
   assert(p[1]<=at(upper,p[0])+.00085,expression+" "+tag+" iris is clipped under the upper lid");
   assert(p[1]>=at(lower,p[0])-.00085,expression+" "+tag+" iris stays above the lower lid");
  }
 }
});

test("Moving the shared gaze cannot expose either iris through an expressive eyelid",()=>{
 const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})},face=new V.YunmiFace(renderer);
 for(const expression of A.expressions)for(const gaze of [[-1,-1],[-1,1],[1,-1],[1,1]])for(const blink of [0,.35,.7]){
  face.update(.02,expression,blink,gaze,true);
  function points(label){
   const [start,end]=A.face.ranges[label],out=[];
   for(let i=start;i<end;i++)out.push([0,1,2].map(k=>face.base[i*3+k]+face.deformation.offsets[i*3+k]));
   return out;
  }
  for(const tag of ["left","right"]){
   if(area(expression,"eye_"+tag+"_white")<1e-7)continue;
   const upper=points("eye_"+tag+"_upper"),lower=points("eye_"+tag+"_lower");
   const line=a=>Array.from({length:a.length/2},(_,i)=>a[i*2].map((v,k)=>(v+a[i*2+1][k])/2));
   function at(a,x){
    const p=line(a);if(x<=p[0][0])return p[0][1];
    for(let i=1;i<p.length;i++)if(x<=p[i][0]){
     const t=(x-p[i-1][0])/(p[i][0]-p[i-1][0]);return p[i-1][1]*(1-t)+p[i][1]*t;
    }return p.at(-1)[1];
   }
   for(const p of points("pupil_"+tag)){
    assert(p[1]<=at(upper,p[0])+.00085,expression+" "+tag+" gaze stays under upper lid");
    assert(p[1]>=at(lower,p[0])-.00085,expression+" "+tag+" gaze stays above lower lid");
   }
  }
 }
});
