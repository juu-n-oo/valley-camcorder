"use strict";
(()=>{
const V=Valley,{point,minus,dot,clamp}=V,mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
function local(m,p){const q=minus(p,[m[12],m[13],m[14]]);return [0,4,8].map(i=>dot(q,[m[i],m[i+1],m[i+2]]));}
function palette(hand,grip,controls={}){
 const g=clamp(grip,0,1),curve=controls.graspCurve??[3,3,-.25,.2],arm=controls.arm,targets=[],free=hand.__cycleFree??(hand.__cycleFree=V.weaponHands.palette(hand,.16));if(g<=.001)return {...free,targets:[],contactErrors:[0,0,0,0,0]};
 for(let i=0;i<4;i++){
  const d=hand.digits[i],wrap=ValleyNajinCycleWrap[i].target;
  let target=wrap;
  if(i<2&&arm?.leverTargets){const brake=controls.brake??0;target=mix(wrap,local(arm.handMatrix,arm.leverTargets[i]),clamp(brake*2.3,0,1));}
  targets.push(g>.001?mix(d.tip,target,g):null);
 }
 const d=hand.digits[4];let thumb=[.070,-.0452,.030];
 if(controls.buttonTarget){const end=local(arm.handMatrix,controls.buttonTarget),hover=[end[0]-.003,end[1]+.003,end[2]];thumb=mix(hover,end,controls.siren??0);}
 if(controls.hornTarget)thumb=mix(thumb,local(arm.handMatrix,controls.hornTarget),controls.horn??0);
 const center=[.092,-.0272],start=Math.atan2(d.tip[1]-center[1],d.tip[0]-center[0]),end=Math.atan2(thumb[1]-center[1],thumb[0]-center[0])+Math.PI*2,r0=Math.hypot(d.tip[0]-center[0],d.tip[1]-center[1]),r1=Math.hypot(thumb[0]-center[0],thumb[1]-center[1]),angle=start+(end-start)*g,radius=r0+(r1-r0)*g,arc=[center[0]+radius*Math.cos(angle),center[1]+radius*Math.sin(angle),d.tip[2]+(thumb[2]-d.tip[2])*g];targets.push(g>.001?(controls.buttonTarget||((controls.horn??0)>.01)?mix(d.tip,thumb,g):arc):null);
 const solved={matrices:free.matrices.slice(),pads:free.pads.map(p=>p.slice()),joints:free.joints.map(j=>({...j,angles:j.angles.slice()}))};solved.fingerConstraints=[];for(let i=0;i<4;i++){const d=hand.digits[i],full=targets[i]?targets[i]:d.tip,fit=g>.999?V.cycleFingerIK.solve(d,full):null,state=fit??ValleyNajinCycleWrap[i],angles=state.angles.map((a,j)=>clamp(free.joints[i].angles[j]*(1-(j===0?Math.pow(g,curve[0]):1-Math.pow(1-g,curve[1])))+a*(j===0?Math.pow(g,curve[0]):1-Math.pow(1-g,curve[1]))+(j===2?curve[2]*Math.sin(Math.PI*g):0),j===2?-1.36:-1.78,.1)),spread=(state.spread??0)*g+(i<2?curve[3]*(1-i*.5)*Math.sin(Math.PI*g):0),q=V.cycleFingerIK.pose(d,angles,spread);q.mats.forEach((m,j)=>solved.matrices.set(m,(1+i*3+j)*16));solved.pads[i]=q.tip;solved.joints[i]={angles,spread};solved.fingerConstraints.push(fit?{clear:fit.clear,error:fit.error}:null);}if(targets[4]){const thumb=V.canonicalThumbIK(hand.digits[4],targets[4]);thumb.mats.forEach((m,j)=>solved.matrices.set(m,(13+j)*16));solved.pads[4]=thumb.tip;solved.joints[4]={angles:thumb.angles,spread:thumb.spread};}solved.targets=targets;solved.contactErrors=solved.pads.map((p,i)=>targets[i]?Math.hypot(...minus(p,targets[i])):0);return solved;
}
V.cycleGrip={palette,local};
})();
