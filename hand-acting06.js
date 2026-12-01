"use strict";
(()=>{
const V=Valley,cache=new WeakMap(),r=Math.PI/180;
function turn(p,axis,angle){const [x,y,z]=V.unit(axis),c=Math.cos(angle),s=Math.sin(angle),t=1-c,m=new Float32Array([t*x*x+c,t*x*y+s*z,t*x*z-s*y,0,t*x*y-s*z,t*y*y+c,t*y*z+s*x,0,t*x*z+s*y,t*y*z-s*x,t*z*z+c,0,0,0,0,1]);m.set(V.minus(p,V.direction(m,p)),12);return m;}
const closed=[[68,74,57],[69,72,58],[70,71,56],[72,69,53],[19,15,12]],relaxed=[[5,9,5],[6,11,6],[7,12,7],[8,13,8],[3,4,3]];
function palette(hand,run){
 run=V.clamp(run,0,1);const key=Math.round(run*1000);let c=cache.get(hand);if(!c)cache.set(hand,c=new Map());if(c.has(key))return c.get(key);
 run=key/1000;const matrices=new Float32Array(256),pads=[],joints=[];matrices.set(V.transform([0,0,0]));
 for(let i=0;i<5;i++){
  const d=hand.digits[i],thumb=i===4,spread=thumb?.64*run:([.035,.012,-.015,-.045][i])*(1-run);
  let parent=turn(d.root,[0,1,0],spread),angles=[];
  for(let j=0;j<3;j++){const a=(relaxed[i][j]+(closed[i][j]*(i<4?.91:1)-relaxed[i][j])*run)*r;angles.push(a);parent=V.multiply(parent,turn(d.joints[j],[0,0,1],a));matrices.set(parent,(1+i*3+j)*16);}
  pads.push(V.point(parent,d.tip));joints.push({angles,spread});
 }
 const value={matrices,pads,joints,run};c.set(key,value);if(c.size>256)c.delete(c.keys().next().value);return value;
}
V.handActing06={palette,closed,relaxed,description:"Native right-hand bind basis, positive palmar flexion, independent MCP/PIP/DIP and thumb opposition. Physical object contacts retain their own solver."};
})();
