"use strict";
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const root=path.resolve(__dirname,"../.."),ctx={atob,btoa,console,performance};
ctx.window=ctx;ctx.addEventListener=()=>{};vm.createContext(ctx);
for(const n of ["render","bicycle-contact","blender-models","bicycle-phase-b-models","yunmi-models","najin-models","native-anatomy15-models","miniature15-models","face-clean15","rig-weights17","bicycle-hand-model","blender-assets","animation","joint-skin15","neck06","weapon-hands","hand-acting06","first-person","yunmi-player","najin-player","bicycle-reference-data","bicycle-reference","bicycle-grip","bicycle-rider","bicycle","bicycle-world","rev04-mechanism","finger-wrap-data","finger-solver","thumb-solver","rev04-runtime","runtime05-physics","native-body-hulls05","camera05","siren05","weapon-contact-palettes06","weapon-reload-palettes06","hand-contact06","bike-grip-profiles06","bike-hand-remap15","bike-hand06","weapon-stance07","pistol-stance08","weapon-run09","weapon-move10","pistol-move11","cover-peek12","rifle-view13","locomotion14","ground-poses16","anatomy17"])
 vm.runInContext(fs.readFileSync(path.join(root,n+".js"),"utf8"),ctx,{filename:n+".js"});
const V=vm.runInContext("Valley",ctx),recipe=ctx.ValleyNajinRecipe;
V.world={height:()=>0,meshCollider:()=>({}),traceShot:()=>null};
let walkable=true;V.roadview={floor:()=>({top:0}),walkable:()=>walkable,boxesNear:()=>[]};
const renderer={mesh(shape,material=0,color,uv,skin){const min=[Infinity,Infinity,Infinity],max=[-Infinity,-Infinity,-Infinity],v=shape.vertices;for(let j=0;j<v.length;j+=11)for(let k=0;k<3;k++){min[k]=Math.min(min[k],v[j+k]);max[k]=Math.max(max[k],v[j+k]);}const mesh={shape,material,color,skin,bounds:{min,max},count:shape.indices.length};V.meshSources.set(mesh,shape);return mesh;}};
const floorShape={vertices:new Float32Array([-20,0,-20,0,1,0,0,0,1,1,1,20,0,-20,0,1,0,0,0,1,1,1,20,0,20,0,1,0,0,0,1,1,1,-20,0,20,0,1,0,0,0,1,1,1]),indices:new Uint32Array([0,2,1,0,3,2])};
const plane=renderer.mesh(floorShape),world={solid:[plane],road:{layout:{buildings:[{id:"muljon",x:0,y:0,z:0,yaw:0,d:1}]}}};
function fixture(side=1,{mounted=true,yaw=Math.PI,pitch=0}={}){
 walkable=true;const b=new V.bicycle.World(renderer,world),s=b.sim;Object.assign(s,{x:0,z:0,y:0,yaw:0});ctx.BikeExteriorOptions={trainingWheels:true,spokeBeads:true,chainCover:true};
 const p={x:side*.76,z:.12,feet:0,viewBase:0,eyeHeight:1.480553907,yaw,pitch,holstered:true,vx:0,vy:0,vz:0,grounded:true,ground:0,health:100,prone:false,seat:null,swim:{active:false}};
 const a=new V.Najin(renderer);a.update(0,p,b,false);a.render(p,b,false);const before=V.bicycleRev04.walkingCamera(a,p,b,1.5);
 if(mounted&&!b.mount(p))throw Error("mount rejected");a.update(0,p,b,false);
 const render=()=>a.render(p,b,false),step=(dt,keys=new Set())=>{b.update(dt,keys,p,null,()=>{});a.update(dt,p,b,false);return render();};
 return {b,s,p,a,before,render,step,advance(seconds,keys=new Set(),hz=120){for(let i=0;i<Math.round(seconds*hz);i++)step(1/hz,keys);},setWalkable(v){walkable=v;}};
}
module.exports={V,ctx,recipe,renderer,world,root,fixture,dist:(a,b)=>Math.hypot(...V.minus(a,b))};
