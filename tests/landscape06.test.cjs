"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
test('landscape arena keeps every original vertex and chunk triangle while culling ranges',()=>{
 const ctx={console,Float32Array,Uint32Array,Int32Array};ctx.window=ctx;vm.createContext(ctx);
 const G=path.resolve(__dirname,'..');vm.runInContext(fs.readFileSync(G+'/render.js','utf8'),ctx);
 const V=vm.runInContext('Valley',ctx),sources=new WeakMap(),draws=[];let id=0;
 const gl={TRIANGLES:4,UNSIGNED_INT:5125,getExtension:()=>({multiDrawElementsWEBGL(mode,counts,c,kind,offsets,o,n){draws.push({counts:Array.from(counts.slice(0,n)),offsets:Array.from(offsets.slice(0,n))});}}),uniformMatrix4fv(){},uniform4f(){},uniform1i(){},uniform4fv(){},bindVertexArray(){}};
 const renderer=Object.create(V.Renderer.prototype);Object.assign(renderer,{gl,cullPlanes:new Float32Array(24),meshView:{at:[0,0,0]},use:()=>({}),bindMeshView(){},mesh(shape,material,color){const v=shape.vertices,mesh={vao:++id,count:shape.indices.length,material,color,bounds:{min:[Math.min(v[0],v[11],v[22]),0,0],max:[Math.max(v[0],v[11],v[22]),1,1]}};sources.set(mesh,shape);return mesh;}});
 const shape=x=>({vertices:Float32Array.from([x,0,0,0,1,0,0,0,1,1,1,x+1,0,0,0,1,0,1,0,1,1,1,x,1,1,0,1,0,0,1,1,1,1]),indices:Uint32Array.from([0,1,2])}),color=[1,1,1,1],meshes=[renderer.mesh(shape(2),1,color),renderer.mesh(shape(-5),1,color),renderer.mesh(shape(6),2,color)];
 const world={solid:meshes};V.world={build:()=>world};V.meshSources=sources;ctx.ZulyUniversalShaders06=true;
 vm.runInContext(fs.readFileSync(G+'/landscape06.js','utf8'),ctx);V.world.build(renderer);
 assert.equal(world.arenaStats06.groups,2);assert.equal(world.arenaStats06.triangles,3);
 for(const g of world.solid.arena06){const arena=sources.get(g.arena);for(const row of g.rows){const original=sources.get(row.mesh);for(let i=0;i<original.indices.length;i++){const ai=arena.indices[row.offset/4+i];const oi=original.indices[i];assert.deepEqual(Array.from(arena.vertices.slice(ai*11,ai*11+11)),Array.from(original.vertices.slice(oi*11,oi*11+11)));}}}
 renderer.cullPlanes[0]=1;renderer.drawLandscape(world.solid);assert.equal(draws.flatMap(x=>x.counts).reduce((a,b)=>a+b,0),6);assert.equal(world.solid.length,3);
});
