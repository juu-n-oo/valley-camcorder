"use strict";
(()=>{
const V=Valley,previous=V.cycleGrip.palette,cache=new WeakMap(),center=[.092,.0308],radius=.017,safe=radius+.0067;
const lerp=(a,b,t)=>a.map((x,i)=>x+(b[i]-x)*t);
function contact(h,i,wanted=null){
 let c=cache.get(h);if(!c)cache.set(h,c=new Map());const key=i+':'+(wanted?wanted.map(x=>x.toFixed(5)).join(','):'bar');if(c.has(key))return c.get(key);
 const d=h.digits[i],spec={kind:'cylinder',center,safe,positive:true};let best=null;
 const candidates=wanted?[wanted]:Array.from({length:54},(_,j)=>{const a=.05+j*.035;return[center[0]+safe*Math.cos(a),center[1]+safe*Math.sin(a),d.tip[2]];});
 for(const target of candidates){const q=V.cycleFingerIK.solve(d,target,spec);if(!q||q.error>.001||q.clear<safe-.00015)continue;const theta=Math.atan2(target[1]-center[1],target[0]-center[0]),cost=q.angles.reduce((s,x)=>s+x*x,0)*.004+Math.abs(theta-[.95,1.30,1.10,.30][i])*.003;if(!best||cost<best.cost)best={...q,target,cost};}
 if(!best&&wanted){const free=V.handActing06.palette(h,0),q=V.handContact06.digit(d,wanted,[...free.joints[i].angles,0],i);best={...q,target:wanted,clear:0};}
 if(!best)throw Error('Native positive bicycle grip has no reachable surface for '+d.name);
 c.set(key,best);if(c.size>1024)c.delete(c.keys().next().value);return best;
}
V.cycleGrip.palette=function(h,grip,controls={}){
 if(!h.canonical||!V.handContact06)return previous(h,grip,controls);
 const g=V.clamp(grip,0,1),free=V.handActing06.palette(h,0),mats=free.matrices.slice(),pads=free.pads.map(p=>p.slice()),joints=free.joints.map(j=>({...j,angles:j.angles.slice()})),targets=[],constraints=[],arm=controls.arm;
 if(g<.001)return{...free,targets:[],contactErrors:[0,0,0,0,0]};
 for(let i=0;i<4;i++){
  const bare=contact(h,i),brake=i<2&&arm?.leverTargets?V.clamp((controls.brake??0)*2.3,0,1):0,target=brake?lerp(bare.target,V.cycleGrip.local(arm.handMatrix,arm.leverTargets[i]),brake):bare.target,fit=brake?contact(h,i,target):bare,a=fit.angles.map((x,j)=>V.clamp(free.joints[i].angles[j]+(x-free.joints[i].angles[j])*(j===0?g*g*g:1-Math.pow(1-g,3))+(j===2?.22*Math.sin(Math.PI*g):0),-.04,[1.54,1.78,1.36][j])),spread=(fit.spread??0)*g+(i<2?.12*(1-i*.5)*Math.sin(Math.PI*g):0),q=V.handContact06.chain(h.digits[i],[...a,spread]);
  q.mats.forEach((m,j)=>mats.set(m,(1+i*3+j)*16));pads[i]=q.tip;joints[i]={angles:a,spread};targets.push(g>.999?target:q.tip);constraints.push({clear:fit.clear,error:fit.error});
 }
 const d=h.digits[4];let target=[.068,.052,.050];
 if(controls.buttonTarget){const end=V.cycleGrip.local(arm.handMatrix,controls.buttonTarget),hover=[end[0]-.003,end[1]-.003,end[2]];target=lerp(hover,end,controls.siren??0);}
 if(controls.hornTarget)target=lerp(target,V.cycleGrip.local(arm.handMatrix,controls.hornTarget),controls.horn??0);
 const q=V.handContact06.digit(d,target,[.08,.12,.12,.4,0],4),a=[...q.angles,q.spread,q.abduction].map((x,i)=>x*g+(i<3?free.joints[4].angles[i]*(1-g):i===3?free.joints[4].spread*(1-g):0)),thumb=V.handContact06.chain(d,a);
 thumb.mats.forEach((m,j)=>mats.set(m,(13+j)*16));pads[4]=thumb.tip;joints[4]={angles:a.slice(0,3),spread:a[3],abduction:a[4]};targets.push(g>.999?target:thumb.tip);
 return{matrices:mats,pads,joints,targets,fingerConstraints:constraints,contactErrors:pads.map((p,i)=>Math.hypot(...V.minus(p,targets[i])))};
};
V.bikeHand06={contact,center,radius,safe};
})();
(()=>{
const V=Valley,previous=V.cycleGrip.palette,source=V.blenderAssets.get('najin_hand').parts[0];
function skinPoint(index,palette){if(V.skinning15&&V.blenderAssets.get('najin_hand').skinning15==='dualQuaternion'){const v=source.shape.vertices;return V.skinning15.point(Array.from(v.subarray(index*11,index*11+3)),source.joints.subarray(index*4,index*4+4),source.weights.subarray(index*4,index*4+4),palette);}const v=source.shape.vertices,p=[v[index*11],v[index*11+1],v[index*11+2]],out=[0,0,0];for(let k=0;k<4;k++){const weight=source.weights[index*4+k];if(weight<=0)continue;const bone=source.joints[index*4+k],q=V.point(palette.subarray(bone*16,bone*16+16),p);for(let j=0;j<3;j++)out[j]+=q[j]*weight;}return out;}
function sample(base,rows,t){const all=[base,...(rows??[])];let lo=all[0],hi=all.at(-1);for(let i=1;i<all.length;i++)if(t<=all[i].pressure){lo=all[i-1];hi=all[i];break;}const u=V.clamp((t-lo.pressure)/Math.max(1e-6,hi.pressure-lo.pressure),0,1);return{parameters:lo.parameters.map((a,i)=>a.map((x,j)=>x+(hi.parameters[i][j]-x)*u)),padVertices:u<.5?lo.padVertices:hi.padVertices,padTargets:lo.padTargets.map((a,i)=>a.map((x,j)=>x+(hi.padTargets[i][j]-x)*u))};}
V.cycleGrip.palette=function(h,grip,c={}){
 const side=-(c.arm?.side??-1),data=V.bikeGripProfiles06?.[side];if(!h.canonical||!data)return previous(h,grip,c);
 const g=V.clamp(grip,0,1),free=V.handActing06.palette(h,0),base=data.grip,brake=sample(base,data.brake,V.clamp(c.brake??0,0,1)),button=side===1?sample(base,data.button,V.clamp(c.siren??0,0,1)):base,parameters=base.parameters.map(a=>a.slice()),vertices=base.padVertices.slice(),surface=base.padTargets.map(a=>a.slice());
 for(let i=0;i<2;i++){parameters[i]=brake.parameters[i];vertices[i]=brake.padVertices[i];surface[i]=brake.padTargets[i];}
 if(side===1){parameters[4]=button.parameters[4];vertices[4]=base.padVertices[4];surface[4]=button.padTargets[4];}
 if(side===-1&&(c.horn??0)>.001)return previous(h,grip,c);
 const matrices=new Float32Array(256),joints=[];matrices.set(V.transform([0,0,0]));
 parameters.forEach((target,i)=>{const a=target.map((x,j)=>{const start=j<3?free.joints[i].angles[j]:j===3?free.joints[i].spread:0,blend=i===4?g:j===0?g*g*g:1-Math.pow(1-g,3);return start+(x-start)*blend+(i<4&&j===2?.22*Math.sin(Math.PI*g):0);}),q=V.handContact06.chain(h.digits[i],a);q.mats.forEach((m,j)=>matrices.set(m,(1+i*3+j)*16));joints.push({angles:a.slice(0,3),spread:a[3],abduction:a[4]??0});});
 const pads=vertices.map(vi=>skinPoint(vi,matrices)),gaps=pads.map((p,i)=>Math.hypot(...V.minus(p,surface[i]))),targets=pads.map((p,i)=>{const gap=i===4&&side===1?.0025*(1-V.clamp(c.siren??0,0,1)):.0001;return g>.999?V.plus(surface[i],V.times(V.unit(V.minus(p,surface[i])),gap)):p.slice();}),contactErrors=pads.map((p,i)=>Math.hypot(...V.minus(p,targets[i])));
 return{matrices,pads,joints,targets,contactErrors,contactActive:g>.999,skinPadVertices:vertices,skinSurfaceGaps:gaps,fingerConstraints:[],source:'Original native four-weight finger-pad vertices against authored grip, lever and button triangles'};
};
V.bikeHand06.skinPoint=skinPoint;
})();