"use strict";
(()=>{
 const V=Valley,{unit,dot,cross,minus,times,point,direction,multiply,transform,clamp}=V;
 function turn(p,axis,a){
  const [x,y,z]=unit(axis),c=Math.cos(a),s=Math.sin(a),t=1-c;
  const m=new Float32Array([t*x*x+c,t*x*y+s*z,t*x*z-s*y,0,t*x*y-s*z,t*y*y+c,t*y*z+s*x,0,t*x*z+s*y,t*y*z-s*x,t*z*z+c,0,0,0,0,1]);
  m.set(minus(p,direction(m,p)),12);return m;
 }
 function digit(d,angles,spread=0){
  let m=turn(d.root,[0,1,0],spread);const matrices=[];
  for(let j=0;j<3;j++){const v=minus(d.joints[j+1],d.joints[j]),axis=unit([-v[2],0,v[0]]);m=multiply(m,turn(d.joints[j],axis,angles[j]));matrices.push(m);}
  return {matrices,points:d.joints.map((p,j)=>point(matrices[Math.min(j,2)],p)),tip:point(matrices[2],d.tip)};
 }
 function pose(hand,states){
  const matrices=new Float32Array(256);matrices.set(transform([0,0,0]));
  const pads=[],chains=[];
  for(let i=0;i<5;i++){
   const state=states[i],d=digit(hand.digits[i],state.angles,state.spread);
   d.matrices.forEach((m,j)=>matrices.set(m,(1+i*3+j)*16));pads.push(d.tip);chains.push(d.points);
  }
  return {matrices,pads,chains,joints:states};
 }
 function palette(hand,grip,controls={}){
  const data=globalThis.ValleyCycleReferenceData.hand,states=[];
  const horn=controls.side>0?clamp(controls.horn??0,0,1):0;
  const button=controls.side<0?clamp(controls.siren??0,0,1):0;
  const brake=clamp(controls.brake??0,0,1);
  for(let i=0;i<5;i++){
   let a=data.wrap[i];
   if(i<2)a={angles:a.angles.map((v,j)=>v+(data.brake[i].angles[j]-v)*brake),spread:a.spread+(data.brake[i].spread-a.spread)*brake};
   if(i===4){
    const target=controls.side>0?data.horn:data.button,amount=controls.side>0?horn:button;
    a={angles:a.angles.map((v,j)=>v+(target.angles[j]-v)*amount),spread:a.spread+(target.spread-a.spread)*amount};
   }
   const relaxed=data.relaxed[i],g=clamp(grip,0,1)*(i<4?1-horn*.5:1);
   states.push({angles:relaxed.angles.map((v,j)=>v+(a.angles[j]-v)*g),spread:relaxed.spread+(a.spread-relaxed.spread)*g});
  }
  return pose(hand,states);
 }
 V.cycleGrip={turn,digit,pose,palette};
})();
