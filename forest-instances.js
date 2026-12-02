"use strict";
(()=>{
 const {transform}=Valley;
 class Forest {
  constructor(renderer,trees){
   this.renderer=renderer;this.trees=trees;this.groups=[];
   for(let lod=0;lod<2;lod++)for(let v=0;v<3;v++){
    const name="reference_broadleaf_"+v+(lod===0?"_near":"");
    const meshes=Valley.blenderAssets.meshes(renderer,name,{bark:3,leaves:lod===0?51:4});
    const buffer=renderer.gl.createBuffer(),data=new Float32Array(trees.length*16);
    for(const mesh of meshes){
     const gl=renderer.gl;gl.bindVertexArray(mesh.vao);gl.bindBuffer(gl.ARRAY_BUFFER,buffer);
     for(let j=0;j<4;j++){gl.enableVertexAttribArray(8+j);gl.vertexAttribPointer(8+j,4,gl.FLOAT,false,64,j*16);gl.vertexAttribDivisor(8+j,1);}
    }
    this.groups.push({lod,variant:v,meshes,buffer,data,count:0});
   }
   this.matrices=trees.map(t=>{const m=transform([t.x,t.y-.035,t.z],0,t.angle??0,0,t.height);for(const i of [0,2,8,10])m[i]*=t.width??1;return m;});
  }
  draw(planes){
   const r=this.renderer,gl=r.gl,eye=r.meshView.at;
   for(const g of this.groups)g.count=0;
   for(let i=0;i<this.trees.length;i++){
    const t=this.trees[i],dx=t.x-eye[0],dz=t.z-eye[2],d2=dx*dx+dz*dz;
    if(d2>420*420)continue;
    const cy=t.y+t.height*.53,radius=t.height*.64;let visible=true;
    for(let p=0;p<24;p+=4)if(planes[p]*t.x+planes[p+1]*cy+planes[p+2]*t.z+planes[p+3]<-radius){visible=false;break;}
    if(!visible)continue;
    const g=this.groups[(d2<48*48?0:3)+(t.variant??0)];g.data.set(this.matrices[i],g.count++*16);
   }
   const universal=typeof r.staticMaterial06!=="function"||globalThis.ZulyUniversalShaders06;let u; if(universal){u=r.use("forest");r.bindMeshView(u);}
   for(const g of this.groups){
    if(!g.count)continue;
    gl.bindBuffer(gl.ARRAY_BUFFER,g.buffer);gl.bufferData(gl.ARRAY_BUFFER,g.data.subarray(0,g.count*16),gl.DYNAMIC_DRAW);
    for(const mesh of g.meshes){if(!universal){u=r.staticMaterial06(mesh.material,true);r.bindMeshView(u);}else gl.uniform1i(u.uMaterial,mesh.material);gl.uniform4fv(u.uColor,mesh.color);gl.bindVertexArray(mesh.vao);gl.drawElementsInstanced(gl.TRIANGLES,mesh.count,gl.UNSIGNED_INT,0,g.count);}
   }
   r.forestStats={trees:this.trees.length,near:this.groups.slice(0,3).reduce((n,g)=>n+g.count,0),far:this.groups.slice(3).reduce((n,g)=>n+g.count,0),drawCalls:this.groups.reduce((n,g)=>n+(g.count?g.meshes.length:0),0)};
   r.use("mesh");r.bindMeshView(r.programs.mesh.uniforms);
  }
 }
 Valley.Forest=Forest;
})();
