
"use strict";
(()=>{
const V=Valley,D=globalThis.NajinFace21;if(!D)return;
const loadImage=src=>new Promise((resolve,reject)=>{const i=new Image();i.onload=()=>resolve(i);i.onerror=()=>reject(new Error("Face asset failed: "+src));i.src=src;});
function pixels(image){const c=document.createElement("canvas");c.width=image.naturalWidth;c.height=image.naturalHeight;const ctx=c.getContext("2d",{willReadFrequently:true});ctx.drawImage(image,0,0);return{width:c.width,height:c.height,data:ctx.getImageData(0,0,c.width,c.height).data};}
function projectTexture(r,image){const gl=r.gl,t=gl.createTexture();r.bindTexture(12,t);gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,false);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,image);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);return t;}
async function loadAssets(renderer){
 if(renderer.face21Assets)return renderer.face21Assets;
 if(renderer.face21Loading)return renderer.face21Loading;
 renderer.face21Loading=(async()=>{
  const [base,field,ink,normal]=await Promise.all([D.assets.base,D.assets.fields,D.assets.ink,D.assets.normal].map(loadImage));
  renderer.gl.activeTexture(renderer.gl.TEXTURE0);
  return renderer.face21Assets={base:renderer.texture(base,false),field:pixels(field).data,ink:pixels(ink).data,normal:renderer.texture(normal,false),sprites:[]};
 })();return renderer.face21Loading;
}
function make(renderer){
 const a=renderer.face21Assets;if(!a)throw Error("Face21 must preload before the avatar is rendered.");
 const painter=V.face21Paint.createPainter(D.fields,a.field,a.sprites,D.source.scale,a.ink),gl=renderer.gl,texture=gl.createTexture();
 renderer.bindTexture(13,texture);gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,false);
 gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
 gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA8,painter.width,painter.height,0,gl.RGBA,gl.UNSIGNED_BYTE,painter.pixels);
 renderer.bindTexture(13,renderer.securityFeed?.texture||renderer.textures[0]);
 return{painter,texture,effect:{base:a.base,overlay:texture,normal:a.normal,map:D.map,gate:D.gate},renderer};
}
function update(state,blink,gaze){
 if(!state.painter.paint(blink,gaze))return false;
 const {renderer:r,painter:p,texture}=state,gl=r.gl,[x,y,x1,y1]=p.dirtyBounds;
 r.bindTexture(13,texture);gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);gl.pixelStorei(gl.UNPACK_ROW_LENGTH,p.width);
 try{gl.texSubImage2D(gl.TEXTURE_2D,0,x,y,x1-x+1,y1-y+1,gl.RGBA,gl.UNSIGNED_BYTE,p.pixels.subarray((y*p.width+x)*4));}
 finally{gl.pixelStorei(gl.UNPACK_ROW_LENGTH,0);r.bindTexture(13,r.securityFeed?.texture||r.textures[0]);}
 return true;
}
const api=V.face21={loadAssets,make,update,policy:"Clean original UV; no skin plates. Softened eye corners, bold upper line, fixed hollow pupil radii; shared textured hair shading."};
if(V.Najin){
 const N=V.Najin.prototype,render=N.render;
 N.render=function(p,b,fall){
  const out=render.call(this,p,b,fall),renderer=b?.renderer;
  const headParts=out.filter(part=>this.models.head.includes(part.mesh));
  if(!headParts.length)return out;
  const s=this.faceState06??(this.faceState06=V.face06.make()),o=V.face06.override,blink=o?.blink??s.blink,gaze=o?.gaze??s.gaze;
  let effect;
  if(renderer?.gl){
   this.faceState21??=make(renderer);update(this.faceState21,blink,gaze);effect=this.faceState21.effect;
  }else effect={source21:true,blink,gaze,map:D.map,gate:D.gate};
  if(renderer){this.neckJoin21??=V.blenderAssets.meshes(renderer,"najin_neck_join21",{neck21:56});const h=headParts[0];for(const mesh of this.neckJoin21)out.push({mesh,matrix:h.matrix,palette:h.palette});}
  for(const part of headParts)part.effect={...part.effect,face21:effect};
  for(const part of out)if(this.models.ponytail.includes(part.mesh))part.effect={...part.effect,face21:{...effect,hair:true}};
  return out;
 };
}
})();
