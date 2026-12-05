"use strict";
// Authored Blender parts share the existing vehicle interaction and damage system.
(() => {
  const V=Valley,{rgb,minus,plus,times,transform}=V;
  const {makeAssets,part,box,handle,opening,vehicleModel}=V.vehicles.assembly;
  const zero=[0,0,0],matOptic=m=>({...m,carLens:m.carOptic});
  // The collision envelope uses exactly the field exported with the Blender geometry.
  function fitPoint(point,fit) {
    if(!fit)return point.slice();
    const [sx,oy,sy,sz]=fit.normalization,x=point[0]/sx,y=(point[1]-oy)/sy,z=point[2]/sz;
    const t=[1,z];
    for(let i=2;i<=fit.zDegree;i++)t.push(2*z*t[i-1]-t[i-2]);
    return point.map((v,axis)=>{
      let k=0,d=0;
      for(const a of axis===0?[1,3]:[0,2])for(let b=0;b<=fit.yDegree;b++)
        for(let c=0;c<=fit.zDegree;c++)d+=x**a*y**b*t[c]*fit.coefficients[axis][k++];
      return v+d;
    });
  }
  function fittedBox(car,item,center,size,options) {
    if(item.tire)return box(car,item,center,size,options);
    const fit=V.blenderAssets.get("starex_body").fitting,origin=item.assetOrigin??zero;
    const points=[];
    for(const x of [-.5,.5])for(const y of [-.5,.5])for(const z of [-.5,.5])
      points.push(fitPoint(plus(plus(center,origin),[x*size[0],y*size[1],z*size[2]]),fit));
    const low=zero.map((_,i)=>Math.min(...points.map(p=>p[i])));
    const high=zero.map((_,i)=>Math.max(...points.map(p=>p[i])));
    return box(car,item,minus(times(plus(low,high),.5),origin),minus(high,low),options);
  }
  function registration(builder,at,front,signs) {
    const f=front?1:-1,w=.342,h=.171,[x,y,z]=at;
    builder.quad([[x-f*w/2,y-h/2,z],[x+f*w/2,y-h/2,z],
      [x+f*w/2,y+h/2,z],[x-f*w/2,y+h/2,z]],rgb(0xf2f0df),null,
      signs.uv("대전00","가 0000",w,h,"plate"));
  }
  function build(scene,sites,signs,height) {
    const m=scene.material,asset=makeAssets(scene);
    scene.vehicles??=[];
    for(const site of sites) {
      const {x,z,yaw,color}=site,at=[x,height(x,z)+(site.lot?.030:.014),z];
      const car={scene,model:"starex",yaw,color,at,matrix:transform(at,0,yaw),paint:rgb(color),
        parts:[],accessories:[],locked:true,moving:false,wheelRadius:.338,
        cabin:{halfX:.76,rear:-1.96,front:1.15,floor:.28,ceiling:1.12}};
      scene.vehicles.push(car);
      function add(kind,key,{materials=m,paint=false,ray=[],dent=false,...options}={}) {
        const data=V.blenderAssets.get("starex_"+key),origin=data.origin??zero;
        materials={...materials,carScan23:color===0xe9e8df?59:58,carPhoto23:60,carWood23:61};
        if(data.parts.some(p=>p.slot==="carScan23"))ray=[...ray,materials.carScan23];
        const compiled=asset((paint?color+" ":"")+key,p=>{
          vehicleModel(p,materials,"starex_"+key,paint?car.paint:undefined);
          if(key==="body")registration(p(m.label),data.anchors.plate_front,true,signs);
          if(key==="tailgate")registration(p(m.label),data.anchors.plate,false,signs);
        },{ray,dent});
        const center=compiled.shapes.length ? [0,1,2].map(i=>
          (Math.min(...compiled.shapes.map(s=>s.min[i]))+Math.max(...compiled.shapes.map(s=>s.max[i])))*.5):zero;
        return part(car,kind,compiled,{pivot:minus(origin,options.parent?.assetOrigin??zero),center,
          assetOrigin:origin,label:"Starex "+key.replaceAll("_"," "),...options});
      }
      const body=add("carBody","body",{paint:true,ray:[m.carPaint,m.plain,m.carMetal],dent:true});
      fittedBox(car,body,[0,.311,-.30],[1.63,.085,3.39],{kind:"rock",follow:false});
      fittedBox(car,body,[0,.53,2.17],[1.65,.45,.34],{kind:"rock",follow:false});
      fittedBox(car,body,[0,.34,-2.29],[1.73,.20,.23],{kind:"rock",follow:false});
      fittedBox(car,body,[.858,.83,-1.45],[.13,1.12,1.64],{kind:"rock",follow:false});
      fittedBox(car,body,[-.858,.83,-1.66],[.13,1.12,1.10],{kind:"rock",follow:false});
      const roof=add("carBody","roof",{paint:true,ray:[m.carPaint],dent:true});
      fittedBox(car,roof,[0,1.94,-.70],[1.26,.07,2.72],{kind:"rock",follow:false});
      add("carBody","windscreen_frame",{paint:true,ray:[m.carPaint,m.plain],dent:true});
      const windshield=add("glass","windshield",{ray:[m.carGlass],transparent:true,hp:.81});
      fittedBox(car,windshield,[0,1.56,1.09],[1.52,.55,.16],{kind:"rock"});
      add("carTrim","wipers");
      for(const [key,pitch,center,size] of [
        ["hood",-1.75,[0,1.11,1.84],[1.46,.10,.75]],
        ["tailgate",1.42,[0,1.13,-2.29],[1.47,1.42,.10]]
      ]) {
        const data=V.blenderAssets.get("starex_"+key),pivot=data.origin;
        const lid=add("carLid",key,{paint:true,ray:[m.carPaint,m.plain],dent:true,...opening(0),pitch,latch:0});
        handle(lid,data.anchors.pull,key==="hood"?[.55,.15,.16]:[.47,.13,.18],
          {top:key==="hood",normal:[0,0,key==="hood"?1:-1],action:"lid"});
        lid.solid=fittedBox(car,lid,minus(center,pivot),size,{kind:"rock"});
        if(key==="tailgate") {
          add("glass","glass_tailgate",{parent:lid,ray:[m.carGlass],transparent:true,hp:.54});
          for(const side of ["left","right"]) {
            add("carTrim","socket_tail_inner_"+side,{parent:lid});
            add("glass","glass_tail_inner_"+side,{parent:lid,materials:matOptic(m),ray:[m.carOptic],opaqueGlass:true,hp:.35});
          }
        }
      }
      for(const [key,side,sliding] of [["front_left",1,false],["front_right",-1,false],["sliding_right",-1,true]]) {
        const data=V.blenderAssets.get("starex_door_"+key),a=data.anchors,pivot=data.origin;
        const door=add("carDoor","door_"+key,{paint:true,ray:[m.carPaint,m.plain],dent:true,
          ...opening(sliding?0:-side*1.22),move:sliding?[-.10,0,-.95]:undefined});
        handle(door,a.pull,[.12,.13,.19],{normal:[side,0,0],action:"door"});
        door.solid=fittedBox(car,door,minus([side*.867,.79,sliding?-.40:.83],pivot),
          [.13,.88,sliding?1.18:1.16],{kind:"rock"});
        const pane=add("glass","glass_"+key,{parent:door,door,ray:[m.carGlass],hp:.44,transparent:true});
        fittedBox(car,pane,minus([side*.804,1.51,sliding?-.40:.72],pane.assetOrigin),
          [.12,.57,sliding?1.08:.89],{kind:"rock"});
        const lock=add("carLock","lock",{parent:door,door,pane,pivot:a.lock,
          ...opening(0),move:[0,.027,0],label:"Starex window sill lock"});
        handle(lock,[0,.024,0],[.072,.078,.080],{top:true,pointing:true,action:"unlock"});
        const inner=part(car,"carHandle",null,{parent:door,door,pane,label:"Starex inside door release"});
        handle(inner,a.release,[.07,.10,.16],{normal:[-side,0,0],action:"door"});
        if(!sliding) {
          add("carTrim","mirror_"+key,{parent:door,paint:true,ray:[m.plain]});
          add("glass","mirror_glass_"+key,{parent:door,door,ray:[m.carMetal],opaqueGlass:true,hp:.25});
        }
      }
      for(const [key,side,z] of [["middle_left",1,-.40],["rear_left",1,-1.60],["rear_right",-1,-1.60]]) {
        const pane=add("glass","glass_"+key,{ray:[m.carGlass],transparent:true,hp:.50});
        fittedBox(car,pane,[side*.804,1.51,z],[.12,.57,1.02],{kind:"rock"});
      }
      for(const side of ["left","right"]) {
        add("carTrim","lamp_socket_front_"+side);
        add("glass","lamp_front_"+side,{materials:matOptic(m),ray:[m.carOptic],opaqueGlass:true,hp:.37});
        add("carTrim","fog_socket_"+side);
        add("glass","fog_glass_"+side,{materials:matOptic(m),ray:[m.carOptic],opaqueGlass:true,hp:.30});
        add("carTrim","socket_tail_outer_"+side);
        add("glass","glass_tail_outer_"+side,{materials:matOptic(m),ray:[m.carOptic],opaqueGlass:true,hp:.35});
      }
      for(const side of [-1,1]) for(const station of V.blenderAssets.get("starex_body").scan23.wheelStations) {
        const pivot=[side*station[0],station[1],station[2]],turn=side<0?Math.PI:0;
        const tire=add("carTire","tire",{pivot,turn,tire:true,air:1,wheelDrop:0,hp:.39,ray:[m.carTire]});
        tire.hub=add("carTrim","hub",{pivot,turn,ray:[m.carMetal]});
        fittedBox(car,tire,zero,[.24,.676,.676],{kind:"rock"});
      }
      const seats=add("carCabin","seats",{interior:true,dent:true});
      for(const [z,xs] of [[.63,[-.49,0,.49]],[-.18,[.07,.52]],[-.93,[.07,.52]],[-1.68,[-.49,0,.49]]])for(const x of xs)
        fittedBox(car,seats,[x,.56,z],[.43,.32,.45],{kind:"rock",follow:false});
      for(let row=1;row<=2;row++){
        const key="jump_seat_"+row,data=V.blenderAssets.get("starex_"+key);
        const seat=add("carStorage",key,{...opening(0),roll:-Math.PI/2,motionRange:[.42,1],jumpSeat18:true,interior:true,dent:true,ray:[m.carLeather,m.plain]});
        handle(seat,data.anchors.pull,[.15,.10,.16],{top:true,action:"storage"});
        seat.solid=fittedBox(car,seat,[-.24,-.005,0],[.425,.13,.43],{kind:"rock"});
        add("carTrim",key+"_back",{parent:seat,motionDriver:seat,motionRange:[0,.42],pitch:Math.PI/2,interior:true,dent:true});
        add("carTrim",key+"_leg",{parent:seat,motionDriver:seat,motionRange:[0,.42],pitch:Math.PI/2,interior:true,dent:true});
      }
      const dash=add("carCabin","dashboard",{interior:true,dent:true});
      fittedBox(car,dash,[0,.91,1.19],[1.55,.36,.26],{kind:"rock",follow:false});
      const floor=add("carTrim","floor",{interior:true,dent:true});
      fittedBox(car,floor,[0,.357,-.28],[1.59,.018,3.36],{kind:"rock",follow:false});
      add("carTrim","ceiling_fittings",{interior:true,dent:true});
      add("glass","rearview_glass",{ray:[m.carMetal],opaqueGlass:true,hp:.23});
      const drawer=add("carStorage","dash_cup_drawer",{...opening(0),move:[0,0,-.235],interior:true,ray:[m.plain]});
      handle(drawer,V.blenderAssets.get("starex_dash_cup_drawer").anchors.pull,[.24,.055,.09],{action:"storage"});
      add("carTrim","engine",{interior:true,ray:[m.carBay],dent:true});
      for(const [key,pitch,size,top] of [["glove_box",-1.02,[.43,.14,.12],false],
        ["center_tray",-1.20,[.30,.10,.20],true]]) {
        const lid=add("carStorage",key,{...opening(0),pitch,interior:true,dent:true,ray:[m.carLeather,m.plain]});
        handle(lid,V.blenderAssets.get("starex_"+key).anchors.pull,size,{top,action:"storage"});
      }
    }
  }
  V.starex={build,fitPoint};
})();
