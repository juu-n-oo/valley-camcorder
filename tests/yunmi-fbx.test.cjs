"use strict";
const test=require("node:test"),assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),crypto=require("node:crypto");
const root=path.resolve(__dirname,".."),c=vm.createContext({atob});
for(const f of ["render","blender-models","yunmi-models","blender-assets","animation","weapon-hands","yunmi-player"])
 vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),c,{filename:f});
const V=vm.runInContext("Valley",c),A=V.blenderAssets.get("yunmi_shirt").anchors;
const renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})};
const player=()=>({x:0,z:0,feet:0,eyeHeight:1.51,yaw:0,pitch:0,health:100,grounded:true,vx:0,vy:0,vz:0,prone:false,swim:{active:false,diving:false}});
const distance=(a,b)=>Math.hypot(...V.minus(a,b));
function xyz(name){const a=V.blenderAssets.get("yunmi_face_"+name).parts[0].shape.vertices;return Float32Array.from({length:a.length/11*3},(_,i)=>a[Math.floor(i/3)*11+i%3]);}
function rangeBounds(points,range){const min=[Infinity,Infinity,Infinity],max=[-Infinity,-Infinity,-Infinity];for(let i=range[0];i<range[1];i++)for(let j=0;j<3;j++){min[j]=Math.min(min[j],points[i*3+j]);max[j]=Math.max(max[j],points[i*3+j]);}return {min,max};}
test("The supplied FBX is retained as a packed reference with a clean fitted scalp and retained ponytail",()=>{
 const meta=JSON.parse(fs.readFileSync(path.join(root,"blender/yunmi-landmarks.json")));
 assert.equal(meta.face.nose,false);assert.equal(meta.height,1.68);
 assert(fs.statSync(path.join(root,"blender/yunmi-reference.blend")).size>1000000);
 for(const key of ["hair","ponytail"]){const asset=V.blenderAssets.get("yunmi_"+key);assert.equal(asset.source.sha256,A.reference.sha256);assert.equal(asset.source.retainedFbxSurface,key==="ponytail");}
 if(fs.existsSync(meta.input))assert.equal(crypto.createHash("sha256").update(fs.readFileSync(meta.input)).digest("hex"),A.reference.sha256);
});
test("Fitted body has clavicles, neck, ankle/toe controls and sixteen finger joints per hand",()=>{
 assert.equal(A.rig.length,27);assert.equal(V.blenderAssets.get("yunmi_hand").jointCount,16);
 for(const name of ["Spine","Neck","LeftClavicle","RightClavicle","LeftFoot","RightFoot","LeftToe","RightToe","LeftForearmTwist","RightShinTwist"])
  assert(A.rig.some(b=>b.name===name),name);
 const byName=Object.fromEntries(A.rig.map(b=>[b.name,b]));
 for(const side of ["Left","Right"]){
  assert(Math.abs(distance(byName[side+"Upper"].at,byName[side+"Forearm"].at)-A.skeleton.upperArm)<1e-6);
  assert(Math.abs(distance(byName[side+"Thigh"].at,byName[side+"Shin"].at)-A.skeleton.thigh)<1e-6);
 }
});
test("Eye centres, widths and inner gap are symmetric and match the reviewed landmarks",()=>{
 const p=xyz("neutral"),l=rangeBounds(p,A.face.ranges.eye_left_white),r=rangeBounds(p,A.face.ranges.eye_right_white);
 assert(Math.abs((l.max[0]-l.min[0])-.070)<1e-5);assert(Math.abs((r.max[0]-r.min[0])-.070)<1e-5);
 const lc=(l.min[0]+l.max[0])/2,rc=(r.min[0]+r.max[0])/2;
 assert(Math.abs(lc+.064)<1e-5&&Math.abs(rc-.064)<1e-5);
 assert(Math.abs(r.min[0]-l.max[0]-.058)<1e-5);
 assert(Math.abs(l.min[1]-r.min[1])<1e-5);
 const reviewed=A.face.landmarks;
 assert.equal(reviewed.width,.238);assert.equal(reviewed.eyeWidth,.070);
 assert.equal(reviewed.innerGap,.058);assert.equal(reviewed.pupilWidth,.027);
 assert.deepEqual(Array.from(reviewed.eyeCenters,c=>Array.from(c)),[[-.064,-.024],[.064,-.024]]);
 assert.equal(reviewed.eyeLineHeight,1.476);assert.deepEqual(Array.from(reviewed.mouthCenter),[0,-.096]);
 const eyeY=(l.min[1]+l.max[1])/2,mouth=rangeBounds(p,A.face.ranges.mouth_upper);
 assert(Math.abs(eyeY-reviewed.eyeCenters[0][1])<.006,"actual neutral eyes follow the reviewed vertical anchors");
 assert(Math.abs((mouth.min[1]+mouth.max[1])/2-reviewed.mouthCenter[1])<.005,"mouth sits low in the compact reference face");
 assert((r.min[0]-l.max[0])/(l.max[0]-l.min[0])>.80,"primary portrait spacing is not crowded");
 for(const tag of ["left","right"]){
  const iris=rangeBounds(p,A.face.ranges["pupil_"+tag]),eye=tag==="left"?l:r;
  const width=iris.max[0]-iris.min[0];
  assert(width>.026&&width<.031,"visible iris outline retains the reviewed 27 mm design");
  assert(iris.min[0]>eye.min[0]+.005&&iris.max[0]<eye.max[0]-.005,"iris stays inside its own eye");
 }
 assert(!Object.keys(A.face.ranges).some(n=>n.includes("nose")));
});
test("Every expression uses one stable topology and continuous blink morphs shared with Unity",()=>{
 const recipe=JSON.parse(fs.readFileSync(path.join(root,"unity/Assets/Valley/Resources/ValleyYunmi/Character.json")));
 assert.equal(recipe.facial.poses.length,22);
 const neutral=V.blenderAssets.get("yunmi_face_neutral").parts[0];
 assert.equal(recipe.facial.vertices,neutral.shape.vertices.length/11);
 assert.equal(recipe.facial.vertices,A.face.vertices);
 assert(recipe.facial.vertices>2000,"the face retains the authored continuous surface resolution");
 for(const range of Object.values(A.face.ranges))assert(range[0]>=0&&range[1]<=recipe.facial.vertices&&range[1]>range[0]);
 for(const e of A.expressions){
  const open=xyz(e),closed=xyz(e+"_blink3"),native=recipe.facial.poses.find(p=>p.name===e);
  assert(Buffer.from(open.buffer).equals(Buffer.from(native.open,"base64")));
  assert(Buffer.from(closed.buffer).equals(Buffer.from(native.closed,"base64")));
  for(const suffix of ["","_blink1","_blink2","_blink3"]){
   const part=V.blenderAssets.get("yunmi_face_"+e+suffix).parts[0];
   assert.equal(part.shape.vertices.length,neutral.shape.vertices.length);
   assert.deepEqual(Array.from(part.shape.indices),Array.from(neutral.shape.indices));
  }
 }
 assert.equal(recipe.parts.filter(p=>p.name.startsWith("face_")).length,1,"native renders a single continuously deformed drawing surface");
});
test("Pupils share gaze direction, stay bounded and disappear behind closed eyelids",()=>{
 const face=new V.YunmiFace(renderer),base=xyz("neutral");
 face.update(.02,"neutral",0,[1,.5],true);
 const moves=[];
 for(const key of ["pupil_left","pupil_right"]){const i=A.face.ranges[key][0]*3;moves.push(face.deformation.offsets[i]);assert(Math.abs(face.deformation.offsets[i]-.006)<1e-6);assert(face.deformation.offsets[i+1]>=-.0005&&face.deformation.offsets[i+1]<=.0015+1e-6,"uppermost iris vertices respect the eyelid while gaze moves");}
 assert.equal(A.face.landmarks.gazeMaxX,.006);assert.equal(A.face.landmarks.gazeMaxY,.003);
 assert.equal(moves[0],moves[1]);
 face.update(.02,"neutral",1,[1,.5],true);
 const closed=xyz("neutral_blink3");for(let i=0;i<base.length;i++)assert(Math.abs(base[i]+face.deformation.offsets[i]-closed[i])<1e-6);
});
test("Expression transitions and eyelids travel through intermediate geometry",()=>{
 const face=new V.YunmiFace(renderer);face.update(.02,"neutral",0,[0,0],true);const a=face.deformation.offsets.slice();
 face.update(1/120,"surprised",.173,[0,0]);const mid=face.deformation.offsets.slice();
 assert(face.weights[0]>.5&&face.weights[4]>0&&face.weights[4]<.5);
 face.update(.02,"surprised",1,[0,0],true);const b=face.deformation.offsets;
 let moved=0;for(let i=0;i<a.length;i++)if(Math.abs(mid[i]-a[i])>1e-6&&Math.abs(mid[i]-b[i])>1e-6)moved++;
 assert(moved>200,"the rendered face interpolates rather than swapping binary meshes");
});
test("Wave, thought and surprise move actual wrists and articulated finger palettes",()=>{
 const y=new V.Yunmi(renderer),p=player();y.thirdPerson=true;
 const wrists={};const hands={};let waveHandTop=-Infinity;
 for(const g of ["idle","wave","think","surprise"]){
  y.reviewGesture=g;y.update(.02,p,null,false);const out=y.render(p,null,false);
  wrists[g]=[-1,1].map(side=>Array.from(V.point(y.jointMatrices[side<0?4:6],[0,-A.skeleton.forearm,0])));
  hands[g]=out.filter(o=>o.palette?.length===256).map(o=>Array.from(o.palette));
  assert.equal(hands[g].length,2);
  if(g==="wave"){
   for(const drawn of out.filter(o=>o.palette?.length===256&&o.handSide===1)){
    const mesh=drawn.mesh,skin=mesh.skin,a=mesh.shape.vertices;
    for(let i=0;i<a.length/11;i++){
     const rest=Array.from(a.slice(i*11,i*11+3)),point=[0,0,0];
     for(let k=0;k<4;k++){
      const weight=skin.weights[i*4+k];if(!weight)continue;
      const matrix=drawn.palette.subarray(skin.joints[i*4+k]*16,skin.joints[i*4+k]*16+16),p=V.point(matrix,rest);
      for(let j=0;j<3;j++)point[j]+=p[j]*weight;
     }
     waveHandTop=Math.max(waveHandTop,V.point(drawn.matrix,point)[1]);
    }
   }
  }
  for(const [upper,lower]of [[3,4],[5,6]]){
   assert(Math.abs(Math.hypot(...y.jointMatrices[upper].slice(4,7))-1)<.025);
   assert(Math.abs(Math.hypot(...y.jointMatrices[lower].slice(4,7))-1)<.025);
  }
 }
 assert(wrists.wave[1][1]>1.38&&waveHandTop>A.face.landmarks.eyeLineHeight,"waving palm rises beside the face and its fingers clear the eye line");assert(wrists.think[0][1]>1.29&&wrists.think[0][1]<1.33);assert(wrists.surprise.every(w=>w[1]>1.32));
 assert.notDeepEqual(hands.idle[1],hands.wave[1]);
});
test("The planted foot stays in world space during a walking stance",()=>{
 const y=new V.Yunmi(renderer),p=player();y.thirdPerson=true;y.phase=3.6;p.vz=-1.5;
 const at=[];
 for(let i=0;i<12;i++){p.z-=1.5/60;y.update(1/60,p,null,false);y.render(p,null,false);at.push(V.point(y.root(p,null),V.point(y.jointMatrices[19],[0,0,0])));}
 for(const point of at)assert(Math.hypot(point[0]-at[0][0],point[2]-at[0][2])<.00001);
});


test("Anger lowers the inner brows, worry raises them, and neutral does not inherit a smile",()=>{
 function midpoint(e,key,end){
  const a=xyz(e),r=A.face.ranges[key],i=(end?r[1]-2:r[0])*3;
  return [(a[i]+a[i+3])/2,(a[i+1]+a[i+4])/2];
 }
 for(const e of ["angry","hurt","focused"])for(const tag of ["left","right"]){
  const inner=midpoint(e,"brow_"+tag,tag==="left"),outer=midpoint(e,"brow_"+tag,tag!=="left");
  assert(inner[1]<outer[1]-.025,e+" has lowered inner brows");
 }
 for(const e of ["worried","embarrassed"])for(const tag of ["left","right"]){
  const inner=midpoint(e,"brow_"+tag,tag==="left"),outer=midpoint(e,"brow_"+tag,tag!=="left");
  assert(inner[1]>outer[1]+.025,e+" has raised inner brows");
 }
 const neutral=xyz("neutral"),smile=xyz("smile"),angry=xyz("angry"),mid=A.face.ranges.mouth_upper[0]+48;
 assert(smile[mid*3+1]<neutral[mid*3+1]-.004,"the smile has a distinct upward corner curve");
 assert(angry[mid*3+1]>neutral[mid*3+1]+.010,"clenched teeth do not inherit a smiling upper lip");
});
