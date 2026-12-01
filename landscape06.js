"use strict";
(()=>{
const V=Valley,P=V.Renderer.prototype,build=V.world.build,original=P.drawLandscape;
V.world.build=function(renderer,...args){
 const world=build.call(this,renderer,...args);
 if(!renderer.gl?.getExtension)return world;
 const by=new Map();
 for(const mesh of world.solid){
  const shape=V.meshSources.get(mesh);if(!shape||mesh.joints)continue;
  const key=mesh.material+":"+Array.from(mesh.color)+":"+(V.isDefaultMeshColor(mesh.color)?1:0);
  let g=by.get(key);if(!g)by.set(key,g={material:mesh.material,color:mesh.color,rows:[]});
  g.rows.push({mesh,shape});
 }
 const groups=[];
 for(const g of by.values()){
  const v=new Float32Array(g.rows.reduce((n,r)=>n+r.shape.vertices.length,0)),ids=new Uint32Array(g.rows.reduce((n,r)=>n+r.shape.indices.length,0));
  let vo=0,io=0;for(const row of g.rows){row.offset=io*4;v.set(row.shape.vertices,vo);for(const n of row.shape.indices)ids[io++]=n+vo/11;vo+=row.shape.vertices.length;}
  g.arena=renderer.mesh({vertices:v,indices:ids},g.material,g.color);
  g.counts=new Int32Array(g.rows.length);g.offsets=new Int32Array(g.rows.length);
  groups.push(g);
 }
 world.solid.arena06=groups;
 world.arenaStats06={groups:groups.length,chunks:groups.reduce((n,g)=>n+g.rows.length,0),triangles:groups.reduce((n,g)=>n+g.arena.count/3,0),source:"Unchanged Float32 vertex attributes and triangle winding; original per-chunk frustum bounds retained."};
 return world;
};
P.drawLandscape=function(meshes){
 if(!meshes.arena06||window.ZulyOriginalDraw06)return original.call(this,meshes);
 const gl=this.gl,ext=this.__multi06??(this.__multi06=gl.getExtension("WEBGL_multi_draw")),eye=this.meshView.at;
 for(const g of meshes.arena06){
  let n=0;g.visible??=[];g.visible.length=0;
  for(const r of g.rows)if(V.visibleBounds(r.mesh.bounds,this.cullPlanes)){
   const b=r.mesh.bounds;let d=0;for(let k=0;k<3;k++){const a=Math.max(0,b.min[k]-eye[k],eye[k]-b.max[k]);d+=a*a;}r.depth=d;g.visible.push(r);
  }
  if(!g.visible.length)continue;
  g.visible.sort((a,b)=>a.depth-b.depth);
  for(const r of g.visible){g.counts[n]=r.mesh.count;g.offsets[n++]=r.offset;}
  const u=window.ZulyUniversalShaders06?this.use("mesh"):this.staticMaterial06(g.material);
  this.bindMeshView(u);gl.uniformMatrix4fv(u.uModel,false,V.transform([0,0,0]));gl.uniform4f(u.uProp,0,0,1,0);gl.uniform1i(u.uMaterial,g.material);gl.uniform4fv(u.uColor,g.color);
  gl.bindVertexArray(g.arena.vao);
  if(ext){ext.multiDrawElementsWEBGL(gl.TRIANGLES,g.counts,0,gl.UNSIGNED_INT,g.offsets,0,n);
   const p=window.ZulyPerf?.active;if(p){p.draws++;let count=0;for(let i=0;i<n;i++)count+=g.counts[i];p.vertices+=count;p.triangles+=count/3;}
  }else for(let i=0;i<n;i++)gl.drawElements(gl.TRIANGLES,g.counts[i],gl.UNSIGNED_INT,g.offsets[i]);
 }
 this.bindMeshView(this.use("mesh"));
};
})();
