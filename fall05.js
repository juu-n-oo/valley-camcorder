"use strict";(()=>{
const V=Valley,P=V.bicycle.World.prototype,N=V.Najin.prototype,{plus,minus,times,dot,cross,unit,clamp,transform,multiply,point,direction}=V,R=ValleyNajinRecipe,S=R.skeleton,rest=R.rig.map(x=>x.at),M=V.NajinMath;
const mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t),ease=t=>{t=clamp(t,0,1);return t*t*(3-2*t)},at=m=>[m[12],m[13],m[14]],len=v=>Math.hypot(...v);
function basis(up,back,pos){up=unit(up);let right=unit(cross(up,back));if(len(right)<.1)right=[1,0,0];back=unit(cross(right,up));const m=new Float32Array([...right,0,...up,0,...back,0,...pos,1]);return m;}
function blendRotation(a,b,t,pos){const A=V.animation.decompose(a),B=V.animation.decompose(b),q=V.animation.slerp(A.slice(3,7),B.slice(3,7),t);return V.animation.matrix([...pos,...q,...B.slice(7,10)]);}
function collisionRows(b){const matrices={},caps=[];for(const c of NajinBikeCollision05.capsules){const m=matrices[c.key]??(matrices[c.key]=b.partMatrix(c.key)),a=point(m,c.a),e=point(m,c.b);caps.push({a,b:e,r:c.radius,min:a.map((v,i)=>Math.min(v,e[i])-c.radius),max:a.map((v,i)=>Math.max(v,e[i])+c.radius)});}const wheels=['front_tire','rear_tire'].map(k=>{const m=b.partMatrix(k);return {m,inv:V.animation.inverse(m)}});return {caps,wheels};}
function bikeContact(q,R,rows){let hit=false;
 for(const c of rows.caps){if(q.some((v,i)=>v<c.min[i]-R||v>c.max[i]+R))continue;const dx=c.b[0]-c.a[0],dy=c.b[1]-c.a[1],dz=c.b[2]-c.a[2],d2=dx*dx+dy*dy+dz*dz,t=clamp(((q[0]-c.a[0])*dx+(q[1]-c.a[1])*dy+(q[2]-c.a[2])*dz)/Math.max(1e-10,d2),0,1),x=q[0]-c.a[0]-dx*t,y=q[1]-c.a[1]-dy*t,z=q[2]-c.a[2]-dz*t,L=x*x+y*y+z*z,r=R+c.r;if(L<r*r&&L>1e-12){const k=r/Math.sqrt(L)-1;q[0]+=x*k;q[1]+=y*k;q[2]+=z*k;hit=true;}}
 for(const w of rows.wheels){const m=w.inv,x=m[12]+m[0]*q[0]+m[4]*q[1]+m[8]*q[2],y=m[13]+m[1]*q[0]+m[5]*q[1]+m[9]*q[2],z=m[14]+m[2]*q[0]+m[6]*q[1]+m[10]*q[2],r=Math.hypot(y,z);if(r<.233&&Math.abs(x)<R+.003){const push=(x<0?-1:1)*(R+.003)-x;q[0]+=w.m[0]*push;q[1]+=w.m[1]*push;q[2]+=w.m[2]*push;hit=true;}else{const d=r-.234,L=Math.hypot(x,d),rad=R+.016;if(L<rad&&L>1e-7){const k=rad/L-1,dx=x*k,dy=y/Math.max(r,1e-7)*d*k,dz=z/Math.max(r,1e-7)*d*k;q[0]+=w.m[0]*dx+w.m[4]*dy+w.m[8]*dz;q[1]+=w.m[1]*dx+w.m[5]*dy+w.m[9]*dz;q[2]+=w.m[2]*dx+w.m[6]*dy+w.m[10]*dz;hit=true;}}}
 return hit;
}
const update=P.update,render=N.render,root=N.root,cam=N.camera;
P.update=function(dt,keys,p,audio,onFall){const a=V.activeNajin;if(this.riding&&a?.bodyMats){const r=a.root(p,this);this.__fallSource={mats:a.bodyMats.map(m=>multiply(r,m)),speed:this.sim.speed,yaw:this.sim.yaw,at:[this.sim.x,this.sim.y,this.sim.z]};}
 const f=this.ragdoll;if(f?.canonical&&!f.done&&f.elapsed<2){const k=Math.exp(-dt*2.5);this.sim.x+=f.bikeVelocity[0]*dt;this.sim.z+=f.bikeVelocity[2]*dt;f.bikeVelocity=f.bikeVelocity.map(v=>v*k);this.sim.wheel+=f.speed*dt/.25*k;}
 update.call(this,dt,keys,p,audio,onFall);
 nativeBikeImpacts05(this,dt);
};
function nativeBikeImpacts05(b,dt){
 const r=b.ragdoll;if(!r?.canonical||r.elapsed>3.2||r.elapsed<.01||b.riding||dt<=0)return;
 const root=b.matrix(),prior=b.__impactRootY05??root[13],rise=root[13]-prior;b.__impactRootY05=root[13];b.__impactRows05??={};r.bikeGroundEvents05??=[];
 const groups=[["frame",["frame","fork","training_arm_left","training_arm_right"],1100,.10],["handle",["steering","left_grip","right_grip","basket"],2100,.045],["wheel",["front_tire","rear_tire"],230,.075],["training-wheel",BikeExteriorOptions.trainingWheels?["training_left","training_right"]:[],370,.055]];
 for(const [kind,keys,hz,span]of groups){let low=Infinity,hit=null,part=null;
  for(const key of keys){if(b.sim.parts[key]?.detached)continue;const m=b.partMatrix(key);for(const q of V.bicycleRev04.supportHull(key)){const at=point(m,q),gap=at[1]-ground(b,at);if(gap<low){low=gap;hit=at;part=key;}}}
  if(!hit)continue;const old=b.__impactRows05[kind],incident=old?Math.max(0,(old.y-hit[1]+rise)/dt):0,enter=old&&old.gap>.014&&low<=.014;
  if(low<=.014&&(enter||incident>.65)&&r.elapsed>(old?.next??0)){const strength=clamp(incident,.2,8),gain=Math.min(.27,.022+strength*.027);b.noise(span,gain,hz);if(kind==="frame"||kind==="handle")b.tone(hz*.31,.045,gain*.32);const event={time:r.elapsed,kind,part,normalSpeed:incident,gain,gap:low,source:"native-support-hull-ground"};r.bikeGroundEvents05.push(event);r.contacts.push(event);b.__impactRows05[kind]={gap:low,y:hit[1],next:r.elapsed+.22};}else b.__impactRows05[kind]={gap:low,y:hit[1],next:old?.next??0};
 }
}
P.makeRagdoll=function(p,force,cause){const a=V.activeNajin,src=this.__fallSource;if(!src||!a)return;const m=src.mats,n=[at(m[2]),at(m[1]),at(m[0]),at(m[3]),at(m[4]),point(m[4],minus(times(rest[23],2),plus(rest[4],rest[4]))),at(m[5]),at(m[6]),point(m[6],minus(times(rest[24],2),plus(rest[6],rest[6]))),at(m[7]),at(m[8]),at(m[19]),at(m[9]),at(m[10]),at(m[20])];
 // Wrist position is the original forearm's end, measured from the same native rest rig.
 n[5]=point(m[4],minus(minus(times(rest[23],2),rest[4]),rest[4]));n[8]=point(m[6],minus(minus(times(rest[24],2),rest[6]),rest[6]));
 for(const [fi,q]of [[19,[0,-S.ankleOffset,-.11]],[20,[0,-S.ankleOffset,-.11]],[19,[0,-S.ankleOffset,.055]],[20,[0,-S.ankleOffset,.055]]])n.push(point(m[fi],q));
 n.push(point(m[2],[0,.15,0]),point(m[2],[0,0,-.14]));
 const pairs=[[0,1],[1,2],[1,3],[1,6],[2,3],[2,6],[3,6],[2,9],[2,12],[9,12],[1,9],[1,12],[3,9],[6,12],[3,4],[4,5],[6,7],[7,8],[9,10],[10,11],[12,13],[13,14],[11,15],[11,17],[15,17],[14,16],[14,18],[16,18],[0,19],[0,20],[19,20]];
 const speed=src.speed,normal=(cause==="collision"?this.lastCollisionNormal:null)??direction(transform([0,0,0],0,src.yaw),[-Math.sign(this.sim.steer||1),0,0]),velocity=plus(direction(transform([0,0,0],0,src.yaw),[0,.7,Math.max(-8,Math.min(8,speed))]),times(normal,Math.min(2,force*.20)));
 this.sim.fallTarget=Math.sign(this.sim.steer||-normal[0]||1)*1.32;this.rmbHeld=false;this.sim.siren.release();this.stopAudio();a.weaponWrists=null;a.presentationHands=null;
 this.__impactRows05=null;this.__impactRootY05=null;this.ragdoll={canonical:true,p:n,previous:n.map((q,i)=>minus(q,times(plus(velocity,[0,i%3*.08,0]),1/120))),links:pairs.map(([i,j])=>[i,j,len(minus(n[j],n[i]))]),age:0,elapsed:0,acc:0,speed,force,bikeVelocity:times(velocity,.48),contacts:[],nextSound:0,player:p,startYaw:p.yaw,state:"Falling",settled:0};
};
function ground(b,q){return V.bicycleContact.install(b).ground(q[0],q[2],q[1]+.3);}
function raiseNativeContact05(b,r,anchors,depth,kind){
 let impact=0;
 for(const i of anchors){impact=Math.max(impact,(r.previous[i][1]-r.p[i][1])*120);r.p[i][1]+=depth;r.previous[i][1]=Math.min(r.previous[i][1]+depth,r.p[i][1]);r.frictionSeen05??={};
  if(r.frictionSeen05[i]!==r.physicsStep05){const dx=r.p[i][0]-r.previous[i][0],dz=r.p[i][2]-r.previous[i][2],d=Math.hypot(dx,dz),scale=Math.max(0,1-(.65*9.81/14400)/Math.max(1e-8,d));r.previous[i][0]=r.p[i][0]-dx*scale;r.previous[i][2]=r.p[i][2]-dz*scale;r.frictionSeen05[i]=r.physicsStep05;}
 }
 if(impact>.7&&r.elapsed>r.nextSound){r.contacts.push({time:r.elapsed,kind,normalSpeed:impact,source:"native-surface-ground"});b.noise(.07+Math.min(.1,impact*.01),Math.min(.32,.025+impact*.028),kind==="head"?470:kind==="shoe"?1050:680);r.nextSound=r.elapsed+.14;}
}
function clothGround05(b,r){
 const matrices=fallMatrices(r),skin=M.palette(matrices),p=r.p[2],floor=ground(b,p),sx=(ground(b,[p[0]+.15,p[1],p[2]])-floor)/.15,sz=(ground(b,[p[0],p[1],p[2]+.15])-floor)/.15;
 for(const shape of NajinNativeCloth05){const data=shape.typed??(shape.typed=Float32Array.from(shape.data));let low=Infinity,hit=null,source=0;
  for(let k=0;k<data.length;k+=11){const x=data[k],y=data[k+1],z=data[k+2];let X=0,Y=0,Z=0;for(let a=0;a<4;a++){const w=data[k+7+a];if(w<1e-7)continue;const j=data[k+3+a]*16;X+=w*(skin[j]*x+skin[j+4]*y+skin[j+8]*z+skin[j+12]);Y+=w*(skin[j+1]*x+skin[j+5]*y+skin[j+9]*z+skin[j+13]);Z+=w*(skin[j+2]*x+skin[j+6]*y+skin[j+10]*z+skin[j+14]);}const gap=Y-floor-sx*(X-p[0])-sz*(Z-p[2]);if(gap<low){low=gap;hit=[X,Y,Z];source=k;}}
  const depth=ground(b,hit)+.003-hit[1];if(depth<=0)continue;const anchors=new Set();
  for(let a=0;a<4;a++){if(data[source+7+a]<1e-5)continue;const j=data[source+3+a];let ids=[2,1,3,6];if([7,8,19,21,25,29].includes(j))ids=[2,9,10,11,15,17];else if([9,10,20,22,26,30].includes(j))ids=[2,12,13,14,16,18];else if([3,4,23,27].includes(j))ids=[3,4,5];else if([5,6,24,28].includes(j))ids=[6,7,8];for(const i of ids)anchors.add(i);}
  raiseNativeContact05(b,r,anchors,depth,"body");r.matrixVersion05=(r.matrixVersion05??0)+1;r.clothGroundContacts05=(r.clothGroundContacts05??0)+1;
 }
}
function nativeGround05(b,r){
 const p=r.p,up=unit(minus(p[1],p[2])),right=unit(minus(p[6],p[3])),back=unit(cross(right,up));
 const matrices={torso:basis(up,back,p[2]),head:basis(minus(p[19],p[0]),minus(p[0],p[20]),p[0]),shoe_left:basis(minus(p[11],times(plus(p[15],p[17]),.5)),minus(p[17],p[15]),p[11]),shoe_right:basis(minus(p[14],times(plus(p[16],p[18]),.5)),minus(p[18],p[16]),p[14])};
 for(const shape of NajinNativeHulls05.groups){const m=matrices[shape.name],floor=ground(b,at(m)),sx=(ground(b,[m[12]+.15,m[13],m[14]])-floor)/.15,sz=(ground(b,[m[12],m[13],m[14]+.15])-floor)/.15;let lowest=Infinity,hit=null;
  for(const q of shape.points){const x=m[0]*q[0]+m[4]*q[1]+m[8]*q[2]+m[12],y=m[1]*q[0]+m[5]*q[1]+m[9]*q[2]+m[13],z=m[2]*q[0]+m[6]*q[1]+m[10]*q[2]+m[14],gap=y-floor-sx*(x-m[12])-sz*(z-m[14]);if(gap<lowest){lowest=gap;hit=[x,y,z];}}
  const depth=ground(b,hit)+.003-hit[1];if(depth<=0)continue;
  raiseNativeContact05(b,r,shape.anchors,depth,shape.name.startsWith("shoe")?"shoe":shape.name==="head"?"head":"body");
  r.nativeGroundContacts05=(r.nativeGroundContacts05??0)+1;
 }
}
function shoeSupport05(rotation,bone){const shape=NajinNativeHulls05.groups.find(x=>x.bone===bone);let y=0;for(const q of shape.points)y=Math.min(y,rotation[1]*q[0]+rotation[5]*q[1]+rotation[9]*q[2]);return -y+.002;}
P.stepRagdoll=function(dt){const r=this.ragdoll;if(!r?.canonical||r.done)return;r.elapsed+=dt;r.age=Math.min(3.1,r.elapsed);r.acc+=dt;
 if(r.getup){getup(this,r,dt);return;}
 const bikeRows=collisionRows(this);
 const radii=[.075,.105,.11,.045,.04,.035,.045,.04,.035,.065,.055,.055,.065,.055,.055,.018,.018,.018,.018,.18,.07];
 while(r.acc>=1/120){r.acc-=1/120;r.physicsStep05=(r.physicsStep05??0)+1;
  let energy=0;
  for(let i=0;i<r.p.length;i++){const q=r.p[i],previous=r.previous[i];let vv=0;for(let k=0;k<3;k++){const v=(q[k]-previous[k])*.995;previous[k]=q[k];q[k]=(q[k]+v)+(k===1?-9.81/14400:0);vv+=v*v;}energy+=vv*14400;}
  for(let pass=0;pass<18;pass++){r.matrixVersion05=(r.matrixVersion05??0)+1;
   for(const [i,j,L]of r.links){const a=r.p[i],b=r.p[j],x=b[0]-a[0],y=b[1]-a[1],z=b[2]-a[2],l=Math.hypot(x,y,z),f=(l-L)/Math.max(.000001,l)*.5;const dx=x*f,dy=y*f,dz=z*f;a[0]+=dx;a[1]+=dy;a[2]+=dz;b[0]-=dx;b[1]-=dy;b[2]-=dz;}
   for(let i=0;i<r.p.length;i++){const q=r.p[i];if(pass%3===2&&bikeContact(q,radii[i],bikeRows)){r.bikeContactCount=(r.bikeContactCount??0)+1;if(r.elapsed>(r.nextBikeSound??0)){const speed=Math.min(8,len(minus(q,r.previous[i]))*120);r.contacts.push({time:r.elapsed,node:i,kind:"body-bike",normalSpeed:speed});this.noise(.09,Math.min(.25,.035+speed*.028),1500);this.tone(210,.045,Math.min(.12,.015+speed*.015));r.nextBikeSound=r.elapsed+.25;}}const floor=ground(this,q)+radii[i];if(q[1]<floor){const impact=Math.max(0,(r.previous[i][1]-q[1])*120);q[1]=floor;r.previous[i][1]=q[1]+impact*.04/120;for(const k of [0,2])r.previous[i][k]=q[k]+(r.previous[i][k]-q[k])*.73;if(pass===0&&impact>.7&&r.elapsed>r.nextSound){const kind=i===19||i===0?"head":i>=9&&i<=18?"shoe":"body";r.contacts.push({time:r.elapsed,node:i,kind,normalSpeed:impact});this.noise(.055+Math.min(.10,impact*.01),Math.min(.32,.025+impact*.028),kind==="head"?470:kind==="shoe"?1050:680);r.nextSound=r.elapsed+.14;}}
   }
   // Large head and torso volumes cannot pass through one another.
   for(const [i,j,min]of [[19,2,.24],[19,10,.23],[19,13,.23],[5,2,.13],[8,2,.13],[10,13,.11]]){const d=minus(r.p[j],r.p[i]),l=len(d);if(l<min&&l>1e-6){const c=times(d,(min-l)/l*.5);r.p[i]=minus(r.p[i],c);r.p[j]=plus(r.p[j],c);}}
   if(pass%3===2)nativeGround05(this,r);if(pass%6===5)clothGround05(this,r);
  }
  r.energy=energy/r.p.length;r.settled=r.energy<.035?r.settled+1/120:0;
 }
 if(r.elapsed>1.6&&(r.settled>.28||r.elapsed>4.8)){r.getup={age:0,start:r.p.map(q=>q.slice()),matrices:fallMatrices(r),origin:[r.p[2][0],ground(this,r.p[2]),r.p[2][2]],yaw:r.startYaw};r.state="GroundPush";}
};
function fallMatrices(r){if(r.cachedMatrixVersion05===r.matrixVersion05&&r.cachedMatrices05)return r.cachedMatrices05;const p=r.p.map(q=>q.slice()),m=rest.map(q=>transform(q)),up=unit(minus(p[1],p[2])),right=unit(minus(p[6],p[3])),back=unit(cross(right,up)),torso=basis(up,back,p[2]);m[0]=torso;m[1]=basis(up,back,p[1]);for(const i of [15,16,17,18,31])m[i]=multiply(torso,transform(minus(rest[i],rest[0])));m[2]=basis(minus(p[19],p[0]),minus(p[0],p[20]),p[0]);
 for(const [u,t,fi,sh,el,wr,h,k,an,toe,heel,side]of [[3,7,19,3,4,5,9,10,11,15,17,-1],[5,9,20,6,7,8,12,13,14,16,18,1]]){
  const arm=V.cycleAnatomy.solve(p[sh],p[wr],S.upperArm,S.forearm,minus(p[el],p[sh])),leg=V.cycleAnatomy.solve(p[h],p[an],S.thigh,S.shin,minus(p[k],p[h]));p[el]=arm.middle;p[wr]=arm.end;p[k]=leg.middle;p[an]=leg.end;
  m[u]=M.span(p[sh],p[el],rest[u],rest[u+1]);const rw=minus(times(rest[side<0?23:24],2),rest[u+1]);m[u+1]=M.span(p[el],p[wr],rest[u+1],rw);
  m[t]=M.span(p[h],p[k],rest[t],rest[t+1]);m[t+1]=M.span(p[k],p[an],rest[t+1],rest[fi]);m[fi]=basis(minus(p[an],times(plus(p[toe],p[heel]),.5)),minus(p[heel],p[toe]),p[an]);m[fi+2]=multiply(m[fi],transform(minus(rest[fi+2],rest[fi])));
  m[side<0?23:24]=M.span(mix(p[el],p[wr],.5),p[wr],rest[side<0?23:24],rw);m[side<0?25:26]=M.span(mix(p[k],p[an],.5),p[an],rest[side<0?25:26],rest[fi]);
  m[side<0?27:28]=basis(up,back,p[el]);m[side<0?29:30]=basis(up,back,p[k]);
 }
 V.neck06?.limit(m);
 for(let i=11;i<=14;i++)m[i]=multiply(m[2],transform(minus(rest[i],rest[2])));
 r.cachedMatrixVersion05=r.matrixVersion05;r.cachedMatrices05=m;return m;
}
function getup(b,r,dt){const g=r.getup;g.age+=dt;const age=g.age,start=g.start,p=r.player,origin=g.origin,root=transform(origin,0,-g.yaw),inv=m=>{const d=minus(m,origin);return [0,4,8].map(i=>dot(d,[root[i],root[i+1],root[i+2]]));},initial=g.start.map(inv);
 const enter=ease(age/.55),rise=ease((age-.55)/1.05),stand=ease((age-1.6)/.6),hipY=.25+rise*.34+stand*(S.hipHeight-.0006-.59),hip=mix(initial[2],[0,hipY,0],enter);hip[1]+=.12*Math.sin(Math.PI*enter);
 const lean=1.30*(1-rise)+.32*rise*(1-stand),torso=blendRotation(multiply(V.animation.inverse(root),g.matrices[0]),transform(hip,-lean),enter,hip),world=rest.map(q=>multiply(root,transform(q))),local=rest.map(q=>transform(q));local[0]=torso;for(const i of [1,15,16,17,18,31])local[i]=multiply(torso,transform(minus(rest[i],rest[0])));
 const headLocal=g.headLocal05??(g.headLocal05=point(V.animation.inverse(g.matrices[0]),g.start[0])),headAt=point(torso,mix(headLocal,minus(rest[2],rest[0]),enter));local[2]=blendRotation(multiply(V.animation.inverse(root),g.matrices[2]),transform(headAt,clamp(p.pitch??0,-.65,.65)*stand),enter,headAt);
 for(const [side,u,t,fi,sh,el,wr,h,k,an]of [[-1,3,7,19,3,4,5,9,10,11],[1,5,9,20,6,7,8,12,13,14]]){
  const ankle=mix(initial[an],[rest[fi][0],S.ankleOffset,-.18*(1-rise)+rest[fi][2]*rise],enter),footRotation=blendRotation(multiply(V.animation.inverse(root),g.matrices[fi]),transform([0,0,0]),enter,[0,0,0]);ankle[1]=Math.max(ankle[1],shoeSupport05(footRotation,fi));const lh=plus(hip,minus(rest[t],rest[0])),L=V.cycleAnatomy.solve(lh,ankle,S.thigh,S.shin,mix(minus(initial[k],initial[h]),[side*.12,0,-1],enter));local[t]=M.span(lh,L.middle,rest[t],rest[t+1]);local[t+1]=M.span(L.middle,L.end,rest[t+1],rest[fi]);local[fi]=blendRotation(multiply(V.animation.inverse(root),g.matrices[fi]),transform(L.end),enter,L.end);local[fi+2]=multiply(local[fi],transform(minus(rest[fi+2],rest[fi])));
  const shoulder=point(torso,minus(rest[u],rest[0])),rw=minus(times(rest[side<0?23:24],2),rest[u+1]),free=point(torso,minus(rw,rest[0]));free[1]+=.007*Math.sin(V.activeNajin.age*1.7);
  const target=mix([side*.20,.018,-.35],free,ease((age-.65)/1.2)),wrist=mix(initial[wr],target,enter),A=V.cycleAnatomy.solve(shoulder,wrist,S.upperArm,S.forearm,mix(minus(initial[el],initial[sh]),[side*.7,-.3,.45],enter));
  local[u]=M.span(shoulder,A.middle,rest[u],rest[u+1]);local[u+1]=M.span(A.middle,A.end,rest[u+1],rw);local[side<0?23:24]=M.span(mix(A.middle,A.end,.5),A.end,rest[side<0?23:24],rw);local[side<0?25:26]=M.span(mix(L.middle,L.end,.5),L.end,rest[side<0?25:26],rest[fi]);local[side<0?27:28]=transform(A.middle);local[side<0?29:30]=transform(L.middle);
 }
 V.neck06?.limit(local);
 for(let i=11;i<=14;i++)local[i]=multiply(local[2],transform(minus(rest[i],rest[2])));r.worldMats=local.map(m=>multiply(root,m));r.state=age<.65?"GroundPush":age<1.6?"KneelToFeet":"StandUp";
 if(age>=2.2){r.done=true;r.recovered=true;r.age=3.3;[p.x,p.feet,p.z]=origin;p.viewBase=p.ground=p.feet;p.eyeHeight=1.480553907;p.yaw=g.yaw;p.holstered=b.wasHolstered;p.grounded=true;const a=V.activeNajin;a.footLocks={};a.speed=0;r.state="Walking";}
}
function bodyRender(a,p,b){const r=b.ragdoll,m=r.worldMats??fallMatrices(r),skin=M.palette(m),out=[];a.bodyMats=m;a.bodyPalette=skin;
 for(const [name,meshes]of Object.entries(a.models)){if((name==="head"||name==="ponytail")&&!a.thirdPerson)continue;for(const mesh of name==="body"&&!a.thirdPerson&&a.fpBody?a.fpBody:meshes)out.push({mesh,matrix:transform([0,0,0]),palette:skin});}
 for(const [side,u,tw]of [[-1,3,23],[1,5,24]]){const rw=minus(times(rest[tw],2),rest[u+1]),wrist=point(m[u+1],minus(rw,rest[u+1])),elbow=at(m[u+1]),armForward=unit(minus(wrist,elbow)),floor=ground(b,wrist),plant=r.getup?1-ease((r.getup.age-.65)/1.2):1-ease((wrist[1]-floor-.045)/.14),flat=unit([armForward[0],0,armForward[2]]),groundForward=len(flat)>.1?flat:direction(transform([0,0,0],0,-r.startYaw),[0,0,-1]),hand=V.weaponHands.pose(transform([0,0,0]),{canonical:true,anchors:{palm:[0,0,0]}},side,wrist,unit(mix(armForward,groundForward,plant)),unit(mix([side,0,0],[0,-1,0],plant)));for(const j of [8,9,10])hand[j]*=-1;V.weaponHands.reach(out,a.hand,hand,.06+.85*(1-ease(r.elapsed/.18)),{side});}
 return out;
}
N.root=function(p,b){if(b?.ragdoll?.canonical&&!b.ragdoll.done)return transform([0,0,0]);return root.call(this,p,b);};
N.render=function(p,b,fall){if(b?.ragdoll?.canonical&&!b.ragdoll.done)return bodyRender(this,p,b);return render.call(this,p,b,fall);};
function fallCamera(b,p,aspect,third=false){const r=b.ragdoll,m=(r.worldMats??fallMatrices(r))[2],eye=point(m,[.00065579,.12825414,-.161381856]),f=direction(m,[0,0,-1]),up=direction(m,[0,1,0]);if(third){const focus=at((r.worldMats??fallMatrices(r))[1]),yaw=r.startYaw;let pos=plus(focus,[-Math.sin(yaw)*2.6,.55,Math.cos(yaw)*2.6]);const hit=V.world.traceShot(b.world,focus,pos,false);if(hit)pos=mix(focus,pos,Math.max(.12,hit.fraction-.06));const d=unit(minus(focus,pos));return V.camera(pos,Math.atan2(d[0],-d[2]),Math.asin(d[1]),60,aspect);}const right=unit(cross(f,[0,1,0])),normal=unit(cross(right,f)),roll=Math.atan2(-dot(up,right),dot(up,normal));return V.camera(eye,Math.atan2(f[0],-f[2]),Math.atan2(f[1],Math.hypot(f[0],f[2])),72,aspect,roll);}
N.camera=function(p,b,aspect,map){if(b?.ragdoll?.canonical&&!b.ragdoll.done)return fallCamera(b,p,aspect,true);return cam.call(this,p,b,aspect,map);};
V.canonicalFall={render:bodyRender,matrices:fallMatrices,camera:fallCamera};
})();
