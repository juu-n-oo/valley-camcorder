"use strict";
// Independent Rev02 patch. Render and contact use the same world triangles.
(()=>{
const V=Valley,raw=new WeakMap(),make=V.Renderer.prototype.mesh;
V.Renderer.prototype.mesh=function(shape,...args){const typed={...shape,vertices:shape.vertices instanceof Float32Array?shape.vertices:new Float32Array(shape.vertices),indices:shape.indices instanceof Uint32Array?shape.indices:new Uint32Array(shape.indices)};const mesh=make.call(this,typed,...args);raw.set(mesh,typed);return mesh;};
V.meshSources=raw;
const cellSize=2;
const surfaceMeshes05=new WeakMap();
function floorCells05(mesh,source){
 let bins=surfaceMeshes05.get(mesh);if(bins)return bins;bins=new Map();surfaceMeshes05.set(mesh,bins);const v=source.vertices,ids=source.indices;
 for(let i=0;i<ids.length;i+=3){const a=ids[i]*11,b=ids[i+1]*11,c=ids[i+2]*11,ax=v[a],ay=v[a+1],az=v[a+2],bx=v[b],by=v[b+1],bz=v[b+2],cx=v[c],cy=v[c+1],cz=v[c+2],ux=bx-ax,uz=bz-az,vx=cx-ax,vz=cz-az,det=ux*vz-uz*vx;if(Math.abs(det)<1e-10)continue;const sx=((by-ay)*vz-(cy-ay)*uz)/det,sz=(ux*(cy-ay)-vx*(by-ay))/det;if(Math.hypot(sx,sz)>1.2)continue;
 const minX=Math.min(ax,bx,cx),maxX=Math.max(ax,bx,cx),minZ=Math.min(az,bz,cz),maxZ=Math.max(az,bz,cz),face={ax,az,ux,uz,vx,vz,det,ay,sx,sz,minX,maxX,minZ,maxZ,material:mesh.material};
 for(let x=Math.floor((minX-.0000001)/cellSize);x<=Math.floor(maxX/cellSize);x++)for(let z=Math.floor((minZ-.0000001)/cellSize);z<=Math.floor(maxZ/cellSize);z++){const k=x+","+z;let row=bins.get(k);if(!row)bins.set(k,row=[]);row.push(face);}
 }return bins;
}
function surface(world){
 const cells=new Map(),solid=world.contactSolid??world.solid;
 function cell(ix,iz){
 const key=ix+","+iz;if(cells.has(key))return cells.get(key);const x0=ix*cellSize,z0=iz*cellSize,faces=[];
 for(const mesh of solid){const b=mesh.bounds,s=raw.get(mesh);if(!b||!s||b.max[0]<x0||b.min[0]>x0+cellSize||b.max[2]<z0||b.min[2]>z0+cellSize||[4,5,7,33].includes(mesh.material))continue;const rows=floorCells05(mesh,s).get(key);if(rows)for(const t of rows)faces.push(t);}
 cells.set(key,faces);return faces;
 }
 const fine=new Map(),fineSize=.125;let lastIX=Infinity,lastIZ=Infinity,lastRows;
 function nearby(x,z){const ix=Math.floor(x/fineSize),iz=Math.floor(z/fineSize);if(ix===lastIX&&iz===lastIZ)return lastRows;lastIX=ix;lastIZ=iz;let column=fine.get(ix);if(!column)fine.set(ix,column=new Map());if(column.has(iz))return lastRows=column.get(iz);const x0=ix*fineSize,z0=iz*fineSize,rows=cell(Math.floor(x/cellSize),Math.floor(z/cellSize)).filter(t=>t.maxX>=x0&&t.minX<=x0+fineSize&&t.maxZ>=z0&&t.minZ<=z0+fineSize);column.set(iz,rows);return lastRows=rows;}
 function height(x,z,reach=Infinity){let top=-Infinity;for(const t of nearby(x,z)){const dx=x-t.ax,dz=z-t.az,u=(dx*t.vz-dz*t.vx)/t.det,v=(t.ux*dz-t.uz*dx)/t.det;if(u<-.00001||v<-.00001||u+v>1.00001)continue;const y=t.ay+t.sx*dx+t.sz*dz;if(y<=reach&&y>top)top=y;}return top;}
 function query(x,z,reach=Infinity){
  let top=-Infinity,hit=null;
  for(const t of nearby(x,z)){
   const dx=x-t.ax,dz=z-t.az,u=(dx*t.vz-dz*t.vx)/t.det,v=(t.ux*dz-t.uz*dx)/t.det;
   if(u<-.00001||v<-.00001||u+v>1.00001)continue;
   const y=t.ay+t.sx*dx+t.sz*dz;
   if(y<=reach&&y>top){top=y;hit=t;}
  }
  return {height:top,normal:hit?V.unit([-hit.sx,1,-hit.sz]):[0,1,0],material:hit?.material??null,source:"render triangles"};
 }
 return {query,height,cells,fine};
}
function geometry(key){
 const a=V.blenderAssets.get("bicycle_"+key),points=[],seen=new Set();
 for(const {shape}of a.parts)for(let i=0;i<shape.vertices.length;i+=11){
  const q=Array.from(shape.vertices.slice(i,i+3)),s=q.map(x=>x.toFixed(6)).join(",");
  if(!seen.has(s)){seen.add(s);points.push(q);}
 }
 // Extreme points for 192 directions on three lateral bands; originals stay available for QA.
 const hull=a.source.contactHull||(()=>{
  const chosen=new Set();for(const side of [-1,0,1])for(let i=0;i<192;i++){
   const a=i*Math.PI*2/192,ny=Math.cos(a),nz=Math.sin(a);let best=-Infinity,j=-1;
   for(let k=0;k<points.length;k++){const p=points[k],d=p[1]*ny+p[2]*nz+side*p[0]*.6;if(d>best){best=d;j=k;}}
   chosen.add(j);
  }return [...chosen].map(i=>points[i]);
 })();
 return {points,hull,center:a.source.at.slice(),radius:Math.max(...points.map(p=>Math.hypot(p[1],p[2]))),minY:Math.min(...points.map(p=>p[1]))};
}
function localMatrix(b,key){return V.bicycleRev04.partLocal(b,key);}
function install(b){
 if(b.contact)return b.contact;
 const terrain=surface(b.world),wheels={front_tire:geometry("front_tire"),rear_tire:geometry("rear_tire"),training_left:geometry("training_left"),training_right:geometry("training_right")};
 const ground=(x,z,hint=b.sim.y)=>{const h=terrain.height(x,z,hint+.38);if(Number.isFinite(h))return h;return V.world.height(x,z);};
 let state="",matrix=null,log=null;
 function solve(){
  const s=b.sim,key=[s.x,s.z,s.yaw,s.steer,s.wheel,s.frontWheelAngle,s.pitch,s.tire.join(),s.lean,s.fallAngle,window.BikeExteriorOptions?.trainingWheels].join("|");
  if(key===state&&matrix){s.y=matrix[13];return matrix;}
  state=key;
  let angle=-Math.atan(s.motion.grade),height=s.y;
  const across=[Math.cos(s.yaw)*.20,-Math.sin(s.yaw)*.20],roll=Math.atan((ground(s.x+across[0],s.z+across[1],height)-ground(s.x-across[0],s.z-across[1],height))/.40)+(s.lean??0)+(s.fallAngle??0);
  const locals=Object.fromEntries(Object.keys(wheels).map(k=>[k,localMatrix(b,k)]));
  function required(theta,includeTraining=false,exact=false){
   const root=V.transform([s.x,0,s.z],theta,s.yaw,roll),rows=[];
   for(const [k,g]of Object.entries(wheels)){
    if(k.startsWith("training_")&&(!includeTraining||!window.BikeExteriorOptions?.trainingWheels))continue;
    const m=V.multiply(root,locals[k]),center=V.point(m,[0,0,0]);let lift=-Infinity,contact=null;
    for(const p of (exact?g.points:g.hull)){const x=m[12]+m[0]*p[0]+m[4]*p[1]+m[8]*p[2],y=m[13]+m[1]*p[0]+m[5]*p[1]+m[9]*p[2],z=m[14]+m[2]*p[0]+m[6]*p[1]+m[10]*p[2];if(y>center[1]+.025)continue;const floor=ground(x,z,height),r=floor-y;if(r>lift){lift=r;contact={at:[x,y,z],ground:floor};}}
    rows.push({key:k,lift,center,contact});
   }
   return rows;
  }
  // Fit the actual wheel envelopes, rather than a hard-coded body midpoint.
  for(let i=0;i<5;i++){
   const rows=required(angle),error=rows[0].lift-rows[1].lift;
   height=Math.max(...rows.map(r=>r.lift));if(Math.abs(error)<.00002)break;
   const next=required(angle+.0004),derivative=((next[0].lift-next[1].lift)-error)/.0004;
   if(Math.abs(derivative)<.05)break;
   angle-=V.clamp(error/derivative,-.12,.12);angle=V.clamp(angle,-.55,.55);
  }
  for(let i=0;i<2;i++){const rows=required(angle,false,true),error=rows[0].lift-rows[1].lift;height=Math.max(...rows.map(r=>r.lift));if(Math.abs(error)<.000002)break;const n=required(angle+.0004,false,true),derivative=((n[0].lift-n[1].lift)-error)/.0004;if(Math.abs(derivative)>.05)angle-=V.clamp(error/derivative,-.02,.02);}
  const total=angle+s.pitch,rows=required(total,true,true);
  height=Math.max(...rows.map(r=>r.lift));
  height=V.bicycleRev04.extraSupport(b,V.transform([s.x,0,s.z],total,s.yaw,roll),height,ground);
  s.contactRoll=roll;
  // Brake dive can unload the rear tire. Both envelopes still stay outside the ground.
  matrix=V.transform([s.x,height,s.z],total,s.yaw,roll);s.y=height;s.contactPitch=total;
  log={root:[s.x,height,s.z],rootScale:[1,1,1],terrainPitch:angle,crossSlopeRoll:roll,brakePitch:s.pitch,wheels:rows.map(r=>({...r,center:r.center.map((v,i)=>i===1?v+height:v),contact:{at:r.contact.at.map((v,i)=>i===1?v+height:v),ground:r.contact.ground},clearance:height-r.lift}))};
  return matrix;
 }
 const api={surface:terrain,ground,wheels,solve,localMatrix:k=>localMatrix(b,k),snapshot(full=false){
  solve();const report=JSON.parse(JSON.stringify(log));
  if(full)for(const row of report.wheels){
   const g=wheels[row.key],m=V.multiply(matrix,localsFor(row.key));let worst=Infinity,point=null,penetrating=0;
   for(const v of g.points){const p=V.point(m,v),y=ground(p[0],p[2],safetyHint()),c=p[1]-y;if(c<worst){worst=c;point={at:p,ground:y}}if(c<-.0005)penetrating++;}
   row.fullMesh={vertices:g.points.length,minimumClearance:worst,penetratingVertices:penetrating,worstPoint:point,localMinY:g.minY,outerRadius:g.radius,partOrigin:g.center,axis:"local X",scale:[1,1,1]};
  }
  return report;
 }};
 function safetyHint(){return b.sim.y;}
 function localsFor(k){return localMatrix(b,k);}
 b.contact=api;return api;
}
V.bicycleContact={install,geometry,steeringPivot:()=>globalThis.ValleyBlenderModels.bicycle_frame.anchors.steering};
})();
