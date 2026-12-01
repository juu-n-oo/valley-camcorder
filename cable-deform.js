"use strict";
(()=>{
const V=Valley;
function weight(p,path,weights){
 let best=Infinity,w=0;
 for(let i=0;i<path.length-1;i++){const a=path[i],d=V.minus(path[i+1],a),den=V.dot(d,d),t=V.clamp(V.dot(V.minus(p,a),d)/den,0,1),q=V.plus(a,V.times(d,t)),dist=V.dot(V.minus(p,q),V.minus(p,q));if(dist<best){best=dist;w=weights[i]+(weights[i+1]-weights[i])*t;}}
 return w;
}
V.bicycleCableDeform=function(b){
 if(b.__cableSteer===b.sim.steer)return;b.__cableSteer=b.sim.steer;
 const key='right_cable',source=ValleyBlenderModels['bicycle_'+key].source;if(!source.steeringWeights)return;
 if(!b.__cableData){const asset=V.blenderAssets.get('bicycle_'+key);b.__cableData=asset.parts.map(({shape},i)=>{const base=new Float32Array(shape.vertices),weights=new Float64Array(base.length/11);for(let j=0;j<base.length;j+=11)weights[j/11]=weight(Array.from(base.slice(j,j+3)),source.cablePath,source.steeringWeights);return {base,vertices:new Float32Array(base),weights,shape,mesh:b.models[key][i]};});let built=-1,cached=[];b.__cableVersion05=0;Object.defineProperty(b.colliders,key,{enumerable:true,configurable:true,get(){if(built!==b.__cableVersion05){cached=b.__cableData.map(row=>V.world.meshCollider({vertices:row.vertices,indices:row.shape.indices},0));built=b.__cableVersion05;}return cached;}});}
 const pivot=V.bicycleContact.steeringPivot(),axis=ValleyBlenderModels.bicycle_frame.anchors.steering_axis,L=Math.hypot(...axis),ax=axis[0]/L,ay=axis[1]/L,az=axis[2]/L,gl=b.renderer.gl;
 for(const row of b.__cableData){const v=row.vertices,base=row.base;for(let i=0;i<v.length;i+=11){const angle=b.sim.steer*row.weights[i/11],c=Math.cos(angle),s=Math.sin(angle),t=1-c,x=base[i]-pivot[0],y=base[i+1]-pivot[1],z=base[i+2]-pivot[2],d=ax*x+ay*y+az*z,nx=base[i+3],ny=base[i+4],nz=base[i+5],nd=ax*nx+ay*ny+az*nz;
 v[i]=pivot[0]+x*c+(ay*z-az*y)*s+ax*d*t;v[i+1]=pivot[1]+y*c+(az*x-ax*z)*s+ay*d*t;v[i+2]=pivot[2]+z*c+(ax*y-ay*x)*s+az*d*t;
 v[i+3]=nx*c+(ay*nz-az*ny)*s+ax*nd*t;v[i+4]=ny*c+(az*nx-ax*nz)*s+ay*nd*t;v[i+5]=nz*c+(ax*ny-ay*nx)*s+az*nd*t;}
 gl.bindVertexArray(row.mesh.vao);row.buffer05??=gl.getVertexAttrib(0,gl.VERTEX_ATTRIB_ARRAY_BUFFER_BINDING);gl.bindBuffer(gl.ARRAY_BUFFER,row.buffer05);gl.bufferSubData(gl.ARRAY_BUFFER,0,v);gl.bindVertexArray(null);}
 b.__cableVersion05++;
};
})();
