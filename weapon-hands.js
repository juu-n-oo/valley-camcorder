"use strict";

(() => {
  const {plus,minus,times,dot,cross,unit,multiply,transform,direction,point,clamp,mix}=Valley;
  const ident=()=>transform([0,0,0]);
  const around=(p,a)=>{const m=transform([0,0,0],0,0,a);m.set(minus(p,direction(m,p)),12);return m;};
  function axisTurn(p,axis,angle) {
    const [x,y,z]=unit(axis),c=Math.cos(angle),s=Math.sin(angle),t=1-c;
    const m=new Float32Array([t*x*x+c,t*x*y+s*z,t*x*z-s*y,0,
      t*x*y-s*z,t*y*y+c,t*y*z+s*x,0,t*x*z+s*y,t*y*z-s*x,t*z*z+c,0,0,0,0,1]);
    m.set(minus(p,direction(m,p)),12);return m;
  }
  function make(renderer,sleeve,keyOverride) {
    const key=keyOverride??(globalThis.ValleyBlenderModels.najin_hand?"najin_hand":globalThis.ValleyBlenderModels.yunmi_hand?"yunmi_hand":"female_support_hand");
    const asset=Valley.blenderAssets.get(key),digits=asset.anchors.digits;
    return {female:true,canonical:key==="najin_hand",yunmi:key==="najin_hand"||key==="yunmi_hand"||key==="najin_cycle_hand",skin:Valley.blenderAssets.meshes(renderer,key,{toon:52}),sleeve:Valley.blenderAssets.meshes(renderer,key==="najin_hand"?"najin_sleeve":key==="yunmi_hand"?"yunmi_sleeve":"female_whole_sleeve",key==="najin_hand"||key==="yunmi_hand"?{sleeve:55}:undefined)[0],anchors:asset.anchors,
      fingers:digits.slice(0,4).map(d=>({root:d.root,tip:minus(d.tip,d.root),pivots:d.joints.slice(1,3).map(p=>minus(p,d.root))})),
      digits,thumb:null};
  }
  function local(matrix,p) {
    const delta=minus(p,[matrix[12],matrix[13],matrix[14]]);
    return [0,4,8].map(i=>{const a=[matrix[i],matrix[i+1],matrix[i+2]];return dot(a,delta)/dot(a,a);});
  }
  function pose(parent,hand,side,palm,forward=[0,-.13,-1],up=[-side,.055,0]) {
    const f=unit(direction(parent,forward));let u=unit(minus(direction(parent,up),times(f,dot(direction(parent,up),f))));if(Math.hypot(...u)<.1){const fallback=Math.abs(f[1])<.85?[0,1,0]:[0,0,1];u=unit(minus(fallback,times(f,dot(fallback,f))));}
    const r=unit(cross(u,f)),axes=[f,times(u,-1),times(r,hand.canonical?side:-side)];
    const m=new Float32Array([...axes[0],0,...axes[1],0,...axes[2],0,0,0,0,1]);
    m.set(minus(point(parent,palm),direction(m,hand.anchors.palm)),12);return m;
  }
  function pinchPose(parent,car,hand) {
    const f=unit(direction(parent,[0,0,-1])),u=unit(direction(parent,[0,1,0])),r=unit(cross(u,f));
    const center=point(car,[0,.016,0]);
    const palm=plus(center,plus(times(r,hand.yunmi?-.033:.055),plus(times(f,-.027),times(u,.015))));
    const basis=new Float32Array([...f,0,...times(u,hand.yunmi?1:-1),0,...times(r,hand.yunmi?-1:1),0,0,0,0,1]);
    basis.set(minus(palm,direction(basis,hand.anchors.palm)),12);
    return basis;
  }
  // Reference drawing silhouettes. Curls are independent; thumb opposition is
  // separate from flexion, so open palms and finger guns remain recognizable.
  const actingPoses=Object.freeze({
    wave:{curl:[.04,.02,.06,.10,.08],spread:[0.12,0.03,-0.06,-0.14],opposition:.04},
    think:{curl:[.07,.68,.83,.91,.42],spread:[0.035,0,-0.025,-0.045],opposition:.45},
    splayed:{curl:[.06,.02,.05,.09,.14],spread:[0.19,0.06,-0.09,-0.24],opposition:-.12},
    cover_mouth:{curl:[.20,.25,.30,.35,.38],spread:[0.025,0,-0.015,-0.025],opposition:.48},
    open_palm:{curl:[.06,.08,.11,.15,.12],spread:[0.1,0.025,-0.045,-0.11],opposition:.10},
    finger_gun:{curl:[.015,.93,.95,.96,.05],spread:[0.035,0,-0.01,-0.025],opposition:-.45},
    fist:{curl:[.98,1,1,1,.81],spread:[0,0,0,0],opposition:.90},
    clasp:{curl:[.72,.80,.84,.88,.52],spread:[0.02,0,-0.01,-0.025],opposition:.52},
    relaxed:{curl:[.19,.25,.33,.40,.24],spread:[0.045,0.01,-0.02,-0.05],opposition:.26}
  });
  function palette(hand,grip,{extension=0,pinch=0,curl=0,trigger=-1,targets,acting}={}) {
    const result=new Float32Array(16*16);result.set(ident());
    const pads=[],joints=[];
    const gesture=hand.yunmi&&acting?actingPoses[acting.name]:null;
    // Physical contacts and trigger pressure retain priority over an acting hand.
    const actingWeight=gesture&&!targets&&trigger<0?clamp(acting.amount??1,0,1):0;
    for(let i=0;i<5;i++) {
      const d=hand.digits[i],thumb=i===4;
      let closing=clamp(grip*.88+curl*.45,0,1);
      if(pinch>.5&&targets&&(i===2||i===3))closing=.93;
      if(hand.yunmi&&pinch>.5&&targets&&i===0)closing=.95;
      if(i===0)closing*=1-extension;
      const gripDegrees=thumb?[25,37,41]:[[43,68,35],[51,79,44],[57,83,47],[63,85,52]][i];
      const fistDegrees=[[84,102,66],[86,104,68],[88,102,66],[88,98,62],[43,52,55]][i];
      const degrees=gripDegrees.map((a,j)=>mix(a,fistDegrees[j],acting?.name==="fist"?actingWeight:0));
      if(i===0&&trigger>=0)closing=mix(.34,.87,trigger);
      if(actingWeight)closing=mix(closing,gesture.curl[i],actingWeight);
      const splay=thumb?0:(gesture?.spread?.[i]??0)*actingWeight;
      const opposition=mix(-.66*closing-.24*pinch,-.90*(gesture?.opposition??0),actingWeight);
      let parent=axisTurn(d.root,[0,1,0],thumb?opposition:splay);
      const matrices=[],angles=[];let spread=splay;
      for(let j=0;j<3;j++){
        const angle=-degrees[j]*Math.PI/180*closing;
        angles[j]=angle;parent=multiply(parent,around(d.joints[j],angle));matrices.push(parent);
      }
      if(targets?.[i]){
        const target=targets[i];
        for(let pass=0;pass<24;pass++)for(let j=2;j>=0;j--){
          const pivot=point(matrices[j],d.joints[j]),tip=point(matrices[2],d.tip);
          const from=minus(tip,pivot),to=minus(target,pivot);
          let axis=j===0&&!hand.yunmi?cross(from,to):direction(matrices[j],[0,0,1]);
          if(Math.hypot(...axis)<.000001)continue;
          axis=unit(axis);
          const a=minus(from,times(axis,dot(from,axis))),b=minus(to,times(axis,dot(to,axis)));
          let change=clamp(Math.atan2(dot(axis,cross(a,b)),dot(a,b)),-.12,.12);
          const limit=(thumb?[52,74,74]:[88,102,78])[j]*Math.PI/180;
          if(hand.yunmi){change=clamp(angles[j]+change,-limit,.06)-angles[j];angles[j]+=change;}
          const turn=axisTurn(pivot,axis,change);
          for(let k=j;k<3;k++)matrices[k]=multiply(turn,matrices[k]);
          if(hand.yunmi&&j===0){
            const axis=unit(direction(matrices[0],[0,1,0])),from=minus(point(matrices[2],d.tip),pivot),to=minus(target,pivot);
            const a=minus(from,times(axis,dot(from,axis))),b=minus(to,times(axis,dot(to,axis)));
            const limit=thumb?1.05:.64;
            let delta=clamp(Math.atan2(dot(axis,cross(a,b)),dot(a,b)),-.12,.12);
            delta=clamp(spread+delta,-limit,limit)-spread;spread+=delta;
            const bend=axisTurn(pivot,axis,delta);for(let k=0;k<3;k++)matrices[k]=multiply(bend,matrices[k]);
          }
        }
      }
      for(let j=0;j<3;j++)result.set(matrices[j],(1+i*3+j)*16);
      pads.push(point(matrices[2],d.tip));joints.push({angles,spread});
    }
    return {matrices:result,pads,joints};
  }
  function reach(out,hand,matrix,grip,options={}) {
    if(hand.weaponGrip05&&Valley.weaponPoseProbe05){out.push({mesh:hand.skin[0],matrix,palette:[],handSide:options.side??-1});return {pads:[],targets:options.targets,joints:[]};}
    const contact=options.targets?.weaponContact05&&Valley.weaponContactPalettes05?.[(Valley.activeNajin?.weaponKind05??'pistol')+':'+(options.side??-1)];
    let solved;const calibrated06=hand.weaponGrip05&&options.targets?.weaponContact05&&Valley.handContact06?.steady(hand,options.side??-1,Math.max(0,options.trigger??0),options.targets.map(p=>p&&local(matrix,p)));if(calibrated06){solved=options.targets.steadyAmount06===undefined?calibrated06:Valley.handContact06.blendPalette(hand,Valley.handActing06.palette(hand,.14),calibrated06,options.targets.steadyAmount06);}else if(hand.weaponGrip05&&Valley.handContact06&&options.targets){solved=Valley.handContact06.solve(hand,options.targets.map(p=>p&&local(matrix,p)),{...options,grip,contact06:options.targets.contact06});}else if(hand.weaponGrip05&&Valley.handContact06){solved=Valley.handActing06.palette(hand,clamp(grip*.93,0,1));}else if(options.anatomy06&&Valley.handActing06&&!options.targets){solved=Valley.handActing06.palette(hand,options.anatomy06.run??0);}else if(contact){contact.typed??=Float32Array.from(contact.palette);solved={matrices:contact.typed,pads:hand.digits.map((d,i)=>point(contact.typed.subarray((3+i*3)*16,(4+i*3)*16),d.tip)),joints:contact.parameters.map(p=>({angles:p.slice(0,3),spread:p[3]}))};}else{
    const targets=options.targets?.map(p=>p&&local(matrix,p));
    solved=options.bicycle&&Valley.cycleGrip?Valley.cycleGrip.palette(hand,grip,options.bicycle):palette(hand,grip,{...options,targets});
    if(hand.weaponGrip05&&targets?.[4]&&Valley.canonicalThumbIK){const thumb=Valley.canonicalThumbIK(hand.digits[4],targets[4]);thumb.mats.forEach((m,j)=>solved.matrices.set(m,(13+j)*16));solved.pads[4]=thumb.tip;solved.joints[4]={angles:thumb.angles,spread:thumb.spread};}
    }
    for(const mesh of hand.skin)out.push({mesh,matrix,palette:solved.matrices,handSide:options.side??-1});
    return {pads:solved.pads.map(p=>point(matrix,p)),targets:options.targets,joints:solved.joints};
  }
  function gripTargets(parent,palm,side,trigger,thumb) {
    const out=Array.from({length:4},(_,i)=>point(parent,[-side*.029,palm[1]+.038-i*.026,palm[2]-.044]));
    if(trigger)out[0]=point(parent,trigger);
    out.push(point(parent,thumb??[-side*.043,palm[1]+.052,palm[2]+.012]));return out;
  }
  function carTargets(car) {
    const yunmi=!!globalThis.ValleyBlenderModels.yunmi_hand;
    return [[.0172,yunmi?.011:.016,yunmi?-.018:.006],[yunmi?.014:.010,yunmi?.004:.006,.009],null,null,[-.0172,.016,-.005]].map(p=>p&&point(car,p));
  }
  Valley.weaponHands={make,pose,pinchPose,palette,reach,carTargets,gripTargets,actingPoses};
})();
