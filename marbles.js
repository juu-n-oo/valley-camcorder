"use strict";
(()=>{
 const radius=globalThis.ValleyBlenderModels.smg_marble_0.dimensions.radius,variantCount=6,cache=new WeakMap();
 function build(renderer){
  if(cache.has(renderer))return cache.get(renderer);
  const models=Array.from({length:variantCount},(_,i)=>{
   const name="smg_marble_"+i,definition=Valley.blenderAssets.get(name);
   const meshes=Valley.blenderAssets.meshes(renderer,name,{glass:53,ribbon:15});
   return {core:meshes[definition.parts.findIndex(p=>p.slot==="ribbon")],shell:meshes[definition.parts.findIndex(p=>p.slot==="glass")]};
  });
  cache.set(renderer,models);return models;
 }
 function add(opaque,glass,models,index,matrix){
  const m=models[index%models.length];
  opaque.push({mesh:m.core,matrix,ammoKind:"marble"});glass.push({mesh:m.shell,matrix,ammoKind:"marble"});
 }
 Valley.marbles={build,add,radius,variantCount};
})();
