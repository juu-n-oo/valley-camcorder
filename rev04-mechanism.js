"use strict";
(()=>{
const V=Valley,{transform,multiply,point,direction,plus,minus,times,unit,cross,dot,clamp}=V;
function turn(axis,a,p=[0,0,0]){const [x,y,z]=unit(axis),c=Math.cos(a),s=Math.sin(a),t=1-c,m=new Float32Array([t*x*x+c,t*x*y+s*z,t*x*z-s*y,0,t*x*y-s*z,t*y*y+c,t*y*z+s*x,0,t*x*z+s*y,t*y*z-s*x,t*z*z+c,0,0,0,0,1]);m.set(minus(p,direction(m,p)),12);return m;}
const anchors=()=>ValleyBlenderModels.bicycle_frame.anchors;
const steerMatrix=a=>turn(anchors().steering_axis,a,anchors().steering);
function partLocal(b,key){
 const s=b.sim,d=b.defs[key],src=ValleyBlenderModels["bicycle_"+key].source;
 if(src.spinWith)return partLocal(b,src.spinWith);
 let at=d.at.slice(),pitch=0,yaw=0,roll=0;
 if(/^(front|rear)_(tire|rim)$/.test(key))pitch=key.startsWith("front")?s.frontWheelAngle??s.wheel:s.rearWheelAngle??s.wheel;
 if(/^training_(left|right)$/.test(key))pitch=s.trainingWheelAngles?.[key.endsWith("left")?0:1]??s.wheel*V.bicycle.radius/.070;
 if(key==="crank"||key==="front_sprocket")pitch=s.crank;
 if(key==="rear_sprocket")pitch=s.crank*2;
 if(key.startsWith("pedal_")){const side=key.endsWith("left")?1:-1,c=anchors().crank;at=[side*.125,c[1]-side*.105*Math.cos(s.crank),c[2]-side*.105*Math.sin(s.crank)];}
 if(key.endsWith("_lever")){const side=key.startsWith("left")?1:-1,mapped=s.brakeMapping?.[side>0?"left":"right"]??(side>0?"front":"rear");yaw=side*.44*(s[mapped+"BrakeInput"]??s.brake);}
 if(key.includes("_caliper_"))roll=(key.endsWith("left")?1:-1)*(s[key.startsWith("front")?"frontBrakeInput":"rearBrakeInput"]??s.brake)*.21;
 if(key==="button")at[1]-=.005*(s.buttonDepth??0);
 let m=transform(at,pitch,yaw,roll);
 if(key==="steering"||b.isSteered(key))m=multiply(steerMatrix(s.steer),m);
 if(key.endsWith("_tire"))m[5]*=.74+.26*s.tire[key.startsWith("front")?0:1];

 return m;
}
const beadMatrices=new WeakMap();function beadDirection(b,bead){const s=b.sim;let c=beadMatrices.get(s);if(!c||c.time!==s.time||c.front!==s.frontWheelAngle||c.roll!==s.contactRoll){const rot=transform([0,0,0],s.contactPitch??-Math.atan(s.motion.grade),s.yaw,s.contactRoll??s.lean??0),front=transform([0,0,0],s.frontWheelAngle??s.wheel),rear=transform([0,0,0],s.rearWheelAngle??s.wheel);c={time:s.time,front:s.frontWheelAngle,roll:s.contactRoll,m:[multiply(rot,multiply(steerMatrix(s.steer),front)),multiply(rot,rear)]};beadMatrices.set(s,c)}return unit(direction(c.m[bead.axle],bead.axis));}
function chainPosition(source,t){t=((t%source.links)+source.links)%source.links;for(const s of source.segments){if(t<=s.units+1e-7){const u=t/s.units;if(s.kind==="line")return s.a.map((x,i)=>x+(s.b[i]-x)*u);const a=s.start+s.delta*u;return [0,s.center[1]+s.radius*Math.sin(a),s.center[2]+s.radius*Math.cos(a)];}t-=s.units;}return source.nodes[0];}
function upload(b,row){const gl=b.renderer.gl;gl.bindVertexArray(row.mesh.vao);gl.bindBuffer(gl.ARRAY_BUFFER,gl.getVertexAttrib(0,gl.VERTEX_ATTRIB_ARRAY_BUFFER_BINDING));gl.bufferSubData(gl.ARRAY_BUFFER,0,row.vertices);gl.bindVertexArray(null);}
function makeRows(b,key){
 const model=ValleyBlenderModels["bicycle_"+key],asset=V.blenderAssets.get("bicycle_"+key);
 return asset.parts.map(({shape},i)=>{const buf=Uint8Array.from(atob(model.parts[i].dynamicIds),c=>c.charCodeAt(0)),ids=new Uint16Array(buf.buffer);return {mesh:b.models[key][i],base:shape.vertices,vertices:new Float32Array(shape.vertices),indices:shape.indices,ids};});
}
function dynamic(b){
 const s=b.sim;
 if(!b.__dynamic){b.__dynamic={};for(const key of ["chain","spoke_decor_front","spoke_decor_rear"])b.__dynamic[key]=makeRows(b,key);}
 if(b.__chainPhase!==s.crank){
  b.__chainPhase=s.crank;const source=ValleyBlenderModels.bicycle_chain.source,phase=s.crank/(2*Math.PI)*source.frontTeeth,frames=[];
  for(let i=0;i<source.links;i++){const a=chainPosition(source,i+phase),c=chainPosition(source,i+phase+1),t=unit(minus(c,a)),normal=unit(cross(t,[1,0,0]));frames.push({at:times(plus(a,c),.5),tangent:t,normal});}
  for(const row of b.__dynamic.chain){const v=row.vertices,base=row.base;
   for(let j=0;j<v.length;j+=11){const i=j/11,id=row.ids[i],a=source.linkFrames[id],c=frames[id];
    const p0=base[j]-a.at[0],p1=base[j+1]-a.at[1],p2=base[j+2]-a.at[2],n0=base[j+3],n1=base[j+4],n2=base[j+5],y=p0*a.normal[0]+p1*a.normal[1]+p2*a.normal[2],z=p0*a.tangent[0]+p1*a.tangent[1]+p2*a.tangent[2],ny=n0*a.normal[0]+n1*a.normal[1]+n2*a.normal[2],nz=n0*a.tangent[0]+n1*a.tangent[1]+n2*a.tangent[2];
    v[j]=c.at[0]+p0;v[j+1]=c.at[1]+c.normal[1]*y+c.tangent[1]*z;v[j+2]=c.at[2]+c.normal[2]*y+c.tangent[2]*z;
    v[j+3]=n0;v[j+4]=c.normal[1]*ny+c.tangent[1]*nz;v[j+5]=c.normal[2]*ny+c.tangent[2]*nz;
   }upload(b,row);
  }
 }
 for(const [axle,key]of ["spoke_decor_front","spoke_decor_rear"].entries()){
  const original=ValleyBlenderModels["bicycle_"+key].anchors.beads,beads=s.beads.filter(q=>q.axle===axle);
  for(const row of b.__dynamic[key]){for(let j=0;j<row.vertices.length;j+=11){const id=row.ids[j/11],d=original[id],delta=beads[id].s-d.s;for(let k=0;k<3;k++)row.vertices[j+k]=row.base[j+k]+d.axis[k]*delta;}upload(b,row);}
 }
}
const supportCache={};
function supportHull(key){
 if(supportCache[key])return supportCache[key];
 const model=V.blenderAssets.get("bicycle_"+key),pts=[];for(const {shape}of model.parts)for(let j=0;j<shape.vertices.length;j+=11)pts.push([shape.vertices[j],shape.vertices[j+1],shape.vertices[j+2]]);
 const selected=new Set();
 for(let i=0;i<32;i++)for(const z of [-.25,0,.25]){const a=i*Math.PI*2/32,n=[Math.cos(a),Math.sin(a),z];let best=-Infinity,idx=0;for(let j=0;j<pts.length;j++){const d=dot(pts[j],n);if(d>best){best=d;idx=j;}}selected.add(idx);}
 return supportCache[key]=[...selected].map(i=>pts[i]);
}
const supportKeys=["frame","fork","steering","left_grip","right_grip","basket","basket_mount","backrest","saddle","chain_cover","front_fender","rear_fender","siren","training_arm_left","training_arm_right","siren_mount"];
function extraSupport(b,root,height,ground){
 if(Math.abs(b.sim.fallAngle??0)<.20)return height;let highest=height,worst=null;
 for(const key of Object.keys(b.defs)){if(key.startsWith("rider_")||key.startsWith("bead_")||b.sim.parts[key]?.detached||key.startsWith("training_")&&!window.BikeExteriorOptions.trainingWheels||key.startsWith("spoke_decor_")&&!window.BikeExteriorOptions.spokeBeads)continue;const m=multiply(root,partLocal(b,key));for(const p of supportHull(key)){const q=point(m,p),y=ground(q[0],q[2],b.sim.y),h=y-q[1];if(h>highest){highest=h;worst={key,at:q,ground:y};}}}
 b.sim.fallenSupport=worst;return highest+.00015;
}
V.bicycleRev04={turn,steerMatrix,partLocal,beadDirection,chainPosition,dynamic,extraSupport,supportHull};
})();

(()=>{
const V=Valley,M=V.bicycleRev04,baseY=.01157,compression=.55,raw=()=>V.blenderAssets.get("bicycle_horn");
let touchY=null;
function surface(){if(touchY!==null)return touchY;let highest=-Infinity;const x=.024,z=0;for(const {shape}of raw().parts){const v=shape.vertices,f=shape.indices;for(let i=0;i<f.length;i+=3){const a=f[i]*11,b=f[i+1]*11,c=f[i+2]*11;if(v[a+8]>.2||v[a+1]<.008)continue;const den=(v[b+2]-v[c+2])*(v[a]-v[c])+(v[c]-v[b])*(v[a+2]-v[c+2]);if(Math.abs(den)<1e-12)continue;const u=((v[b+2]-v[c+2])*(x-v[c])+(v[c]-v[b])*(z-v[c+2]))/den,w=((v[c+2]-v[a+2])*(x-v[c])+(v[a]-v[c])*(z-v[c+2]))/den;if(u>=-1e-6&&w>=-1e-6&&u+w<=1+1e-6)highest=Math.max(highest,u*v[a+1]+w*v[b+1]+(1-u-w)*v[c+1]);}}if(!Number.isFinite(highest))throw Error("ET cap surface not found");return touchY=highest;}
M.hornContact=function(b){const y=baseY+(surface()-baseY)*(1-compression*(b.sim.hornPressure??0));return V.plus(ValleyBlenderModels.bicycle_horn.source.at,[.024,y+.0032,0]);};
const dynamic=M.dynamic;
M.dynamic=function(b){dynamic(b);const amount=b.sim.hornPressure??0;if(b.__hornAmount===amount)return;b.__hornAmount=amount;const k=1-compression*amount;if(!b.__hornRows)b.__hornRows=raw().parts.map(({shape},i)=>({mesh:b.models.horn[i],base:shape.vertices,vertices:new Float32Array(shape.vertices)}));for(const row of b.__hornRows){for(let j=0;j<row.vertices.length;j+=11){if(row.base[j+1]<.008||row.base[j+8]>.2)continue;row.vertices[j+1]=baseY+(row.base[j+1]-baseY)*k;const n=[row.base[j+3],row.base[j+4]/k,row.base[j+5]],L=Math.hypot(...n);for(let i=0;i<3;i++)row.vertices[j+3+i]=n[i]/L;}const gl=b.renderer.gl;gl.bindVertexArray(row.mesh.vao);gl.bindBuffer(gl.ARRAY_BUFFER,gl.getVertexAttrib(0,gl.VERTEX_ATTRIB_ARRAY_BUFFER_BINDING));gl.bufferSubData(gl.ARRAY_BUFFER,0,row.vertices);gl.bindVertexArray(null);}};
M.hornCap={baseY,compression,surface};
})();
