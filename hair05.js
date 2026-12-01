"use strict";(()=>{
const V=Valley,N=V.Najin.prototype,{plus,minus,times,dot,unit,point,direction,multiply,transform,clamp}=V,R=ValleyNajinRecipe,rest=R.rig.map(x=>x.at),old=N.render;
const length=v=>Math.hypot(...v),mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
function sphere(q,at,r){const d=minus(q,at),l=length(d);return l<r?plus(at,times(d,r/Math.max(1e-6,l))):q;}
function fixedHairLink05(q,p,L,colliders,floor){
 const end=v=>plus(p,times(unit(minus(v,p)),L));q=end(q);
 for(let pass=0;pass<6;pass++){
  for(const c of colliders){const R=c.r+.025,d=minus(c.at,p),D=length(d);if(length(minus(q,c.at))>=R)continue;
   if(D<1e-7){q=plus(p,[0,L,0]);continue;}
   const axis=times(d,1/D);
   if(D+L<=R+1e-7){q=minus(p,times(axis,L));continue;}
   const along=clamp((D*D+L*L-R*R)/(2*D),-L,L),delta=minus(q,p);let tangent=minus(delta,times(axis,dot(delta,axis)));
   if(length(tangent)<1e-7)tangent=V.cross(axis,Math.abs(axis[1])<.8?[0,1,0]:[1,0,0]);
   q=plus(p,plus(times(axis,along),times(unit(tangent),Math.sqrt(Math.max(0,L*L-along*along)))));
  }
  if(q[1]<floor){const dy=clamp(floor-p[1],-L,L),delta=minus(q,p),d=Math.hypot(delta[0],delta[2]),radius=Math.sqrt(Math.max(0,L*L-dy*dy));q=[p[0]+(d>1e-7?delta[0]/d:1)*radius,p[1]+dy,p[2]+(d>1e-7?delta[2]/d:0)*radius];}
 }
 return end(q);
}
function physics(a,p,b,root){
 const head=multiply(root,a.bodyMats[2]),anchor=point(head,minus(rest[11],rest[2])),h=a.__hair05??(a.__hair05={lastAge:-1,side:NajinSideLocks05.map(x=>({x:0,z:0,vx:0,vz:0})),deformations:new Map()});
 if(h.lastAge===a.age){if(h.head&&Array.from(head).every((x,i)=>Math.abs(x-h.head[i])<1e-6))return h;h.nodes=null;}
 const dt=clamp(a.age-h.lastAge,0,.05),n=5,target=[11,12,13,14].map(i=>point(head,minus(rest[i],rest[2])));target.push(point(head,plus(minus(rest[14],rest[2]),[0,-.09,-.02])));
 if(!h.nodes||length(minus(h.nodes[0],anchor))>.8){h.nodes=target.map(q=>q.slice());h.previous=target.map(q=>q.slice());h.lastHead=point(head,[0,0,0]);}
 const center=point(head,[0,0,0]),velocity=dt>0?times(minus(center,h.lastHead),1/dt):[0,0,0],headUp=direction(head,[0,1,0]),colliders=[{at:point(multiply(root,a.bodyMats[1]),[0,0,.015]),r:.12},{at:point(multiply(root,a.bodyMats[16]),[0,0,0]),r:.065},{at:point(multiply(root,a.bodyMats[3]),[0,0,0]),r:.068},{at:point(multiply(root,a.bodyMats[5]),[0,0,0]),r:.068}];
 h.acc=(h.acc??0)+dt;
 while(h.acc>=1/120){h.acc-=1/120;
  for(let i=1;i<n;i++){const q=h.nodes[i],v=times(minus(q,h.previous[i]),.94);h.previous[i]=q.slice();const spring=times(minus(target[i],q),85),gravity=plus([0,-9.81,0],times(headUp,9.81)),wind=times(velocity,-.55);h.nodes[i]=plus(plus(q,v),times(plus(plus(spring,gravity),wind),1/14400));}
  for(let pass=0;pass<12;pass++){h.nodes[0]=anchor.slice();for(let i=1;i<n;i++){const L=length(minus(target[i],target[i-1])),delta=minus(h.nodes[i],h.nodes[i-1]),d=length(delta),c=times(delta,(d-L)/Math.max(1e-6,d));if(i===1)h.nodes[i]=minus(h.nodes[i],c);else{h.nodes[i-1]=plus(h.nodes[i-1],times(c,.5));h.nodes[i]=minus(h.nodes[i],times(c,.5));}}
   for(let i=1;i<n;i++){for(const c of colliders)h.nodes[i]=sphere(h.nodes[i],c.at,c.r+.025);const floor=b?V.bicycleContact.install(b).ground(h.nodes[i][0],h.nodes[i][2],h.nodes[i][1]+.3):p.feet;h.nodes[i][1]=Math.max(floor+.025,h.nodes[i][1]);}
  }
 }
 for(let i=1;i<n;i++){const L=length(minus(target[i],target[i-1])),floor=b?V.bicycleContact.install(b).ground(h.nodes[i][0],h.nodes[i][2],h.nodes[i][1]+.3)+.025:p.feet+.025;h.nodes[i]=fixedHairLink05(h.nodes[i],h.nodes[i-1],L,colliders,floor);}
 const inv=V.animation.inverse(root);h.mats=[];
 for(let i=0;i<4;i++){const m=V.NajinMath.between(minus(target[i+1],target[i]),minus(h.nodes[i+1],h.nodes[i]));m.set(h.nodes[i],12);const headRot=head.slice();headRot[12]=headRot[13]=headRot[14]=0;const oriented=multiply(m,headRot);oriented.set(h.nodes[i],12);h.mats.push(multiply(inv,oriented));}
 // Angular springs for the two exact long-lock connected components; head and face vertices are excluded.
 const gravity=[0,4,8].map(i=>-head[i+1]),localVelocity=[0,4,8].map(i=>dot(velocity,[head[i],head[i+1],head[i+2]]));
 for(const side of h.side){const tx=clamp(-gravity[2]*.55-localVelocity[2]*.035,-.85,.85),tz=clamp(gravity[0]*.55+localVelocity[0]*.035,-.7,.7);const steps=Math.max(1,Math.ceil(dt*120)),step=dt/steps;for(let i=0;i<steps;i++){side.vx+=(70*(tx-side.x)-12*side.vx)*step;side.vz+=(70*(tz-side.z)-12*side.vz)*step;side.x+=side.vx*step;side.z+=side.vz*step;}}
 h.lastHead=center;h.lastAge=a.age;h.head=head;h.colliders=colliders;return h;
}
N.render=function(p,b,fall){const out=old.call(this,p,b,fall);if(!this.bodyMats||!out.length)return out;const hairStamp05=performance.now(),root=this.root(p,b),h=physics(this,p,b,root),oldPalette=this.bodyPalette;
 for(let i=0;i<4;i++)this.bodyMats[11+i]=h.mats[i];const palette=V.NajinMath.palette(this.bodyMats);this.bodyPalette=palette;for(const part of out)if(part.palette===oldPalette)part.palette=palette;
 h.contact05??={floor:0,spheres:new Float32Array(16)};h.contact05.floor=(b?V.bicycleContact.install(b).ground(h.head[12],h.head[14],h.head[13]+.3):p.feet)+.003;h.colliders.forEach((c,i)=>h.contact05.spheres.set([...c.at,c.r+.006],i*4));for(const part of out)if(this.models.ponytail.includes(part.mesh))part.effect={...part.effect,hairContact:h.contact05};
 if(this.thirdPerson){const reuseDeform05=h.deformAge05===this.age&&h.deformHead05===h.head;const asset=V.blenderAssets.get('najin_head'),headInv=V.animation.inverse(h.head),floor=(b?V.bicycleContact.install(b).ground(h.head[12],h.head[14],h.head[13]+.3):p.feet);
  for(let i=0;i<this.models.head.length;i++){const mesh=this.models.head[i],source=asset.parts[i].shape.vertices;let deform=h.deformations.get(mesh);if(!deform)h.deformations.set(mesh,deform={offsets:new Float32Array(source.length/11*3),dirty:true});const values=deform.offsets;
   if(!reuseDeform05)for(let sideIndex=0;sideIndex<NajinSideLocks05.length;sideIndex++){const lock=NajinSideLocks05[sideIndex],spring=h.side[sideIndex],pivot=lock.pivot;
    const hmat=h.head,ix=headInv;
    for(const id of lock.indices){const k=id*11,x=source[k],y=source[k+1],z=source[k+2],weight=clamp((1.48-y)/.11,0,1),rx=spring.x*weight,rz=spring.z*weight,cx=Math.cos(rx),sx=Math.sin(rx),cz=Math.cos(rz),sz=Math.sin(rz),dx=x-pivot[0],dy=y-pivot[1],dz=z-pivot[2],ry=dy*cx-dz*sx;
     const qx=pivot[0]+dx*cz-ry*sz-rest[2][0],qy=pivot[1]+dx*sz+ry*cz-rest[2][1],qz=pivot[2]+dy*sx+dz*cx-rest[2][2];
     let wx=hmat[12]+hmat[0]*qx+hmat[4]*qy+hmat[8]*qz,wy=Math.max(floor+.007,hmat[13]+hmat[1]*qx+hmat[5]*qy+hmat[9]*qz),wz=hmat[14]+hmat[2]*qx+hmat[6]*qy+hmat[10]*qz;
     for(const c of h.colliders){const dx=wx-c.at[0],dy=wy-c.at[1],dz=wz-c.at[2],l=Math.hypot(dx,dy,dz),r=c.r+.01;if(l<r&&l>1e-7){const a=r/l;wx=c.at[0]+dx*a;wy=c.at[1]+dy*a;wz=c.at[2]+dz*a;}}
     if(wy<floor+.007){wy=floor+.007;for(let pass=0;pass<2;pass++)for(const c of h.colliders){const dx=wx-c.at[0],dz=wz-c.at[2],dy=wy-c.at[1],rr=(c.r+.01)**2-dy*dy,dd=dx*dx+dz*dz;if(rr>0&&dd<rr){const radius=Math.sqrt(rr),L=Math.sqrt(dd);wx=c.at[0]+(L>1e-7?dx/L:1)*radius;wz=c.at[2]+(L>1e-7?dz/L:0)*radius;}}}
     values[id*3]=ix[12]+ix[0]*wx+ix[4]*wy+ix[8]*wz+rest[2][0]-x;values[id*3+1]=ix[13]+ix[1]*wx+ix[5]*wy+ix[9]*wz+rest[2][1]-y;values[id*3+2]=ix[14]+ix[2]*wx+ix[6]*wy+ix[10]*wz+rest[2][2]-z;
    }
   }if(!reuseDeform05)deform.dirty=true;for(const part of out)if(part.mesh===mesh)part.effect={...part.effect,deformation:deform};
  }
 h.deformAge05=this.age;h.deformHead05=h.head;}if(window.ZulyPerf?.active){const st=ZulyPerf.active.stages;st.hairPhysicsAndDeformation=(st.hairPhysicsAndDeformation??0)+performance.now()-hairStamp05;}return out;
};
})();
