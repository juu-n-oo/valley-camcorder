"use strict";
(()=>{
const clamp=(x,a=0,b=1)=>Math.max(a,Math.min(b,x));
const smooth=(a,b,x)=>{const t=clamp((x-a)/(b-a));return t*t*(3-2*t);};
function rgbAt(f,x,y){
 const b=f.box,nx=(x-(b[0]+b[2])/2)/Math.max(1,(b[2]-b[0])/2),ny=(y-(b[1]+b[3])/2)/Math.max(1,(b[3]-b[1])/2),q=[1,nx,ny,nx*nx,nx*ny,ny*ny],c=f.coefficients;
 return[0,1,2].map(k=>clamp(q.reduce((s,v,i)=>s+v*c[i][k],0))*255);
}
function createPainter(meta,field,sprites,sourceScale,staticPixels){
 const [width,height]=meta.size,pixels=staticPixels?new Uint8Array(staticPixels):new Uint8Array(width*height*4),eyeCache=[[],[]],mouthCache=[];
 const unit=sourceScale*.30/width,eyeBounds=[width,height,0,0];
 for(let y=0;y<height;y++)for(let x=0;x<width;x++){
  const at=(y*width+x)*4,b=field[at+2];if(!b)continue;
  if(b>=128){
   const alpha=(b-128)/127;if(alpha<=0)continue;
   const c=rgbAt(meta.mouth.skin,x,y),dist=field[at]/255*meta.mouthDistanceRange,line=1-smooth(meta.mouthStrokePixels,meta.mouthStrokePixels+.9,dist);
   for(let k=0;k<3;k++)pixels[at+k]=Math.round(c[k]*(1-line)+[43,24,13][k]*line);
   pixels[at+3]=Math.round(alpha*255);mouthCache.push(at);continue;
  }
  const side=x<width/2?0:1,e=meta.eyes[side],alpha=b/127,u=clamp((x-e.bounds[0])/Math.max(1,e.bounds[2]-e.bounds[0])),col=clamp(x-e.bounds[0],0,e.heightByColumn.length-1)|0;
  if(field[at]===0){const skin=rgbAt(e.skin,x,y);for(let k=0;k<3;k++)pixels[at+k]=Math.round(skin[k]);pixels[at+3]=Math.round(alpha*255);continue;}
  eyeCache[side].push({at,x,y,u,v:(e.bottomByColumn[col]-y)/Math.max(1,e.heightByColumn[col]),sdf:(field[at]/255-.5)*2*meta.eyeDistanceRange,h:Math.max(1,e.heightByColumn[col]),skin:rgbAt(e.skin,x,y),paper:[245,248,247],alpha});
  eyeBounds[0]=Math.min(eyeBounds[0],x);eyeBounds[1]=Math.min(eyeBounds[1],y);eyeBounds[2]=Math.max(eyeBounds[2],x);eyeBounds[3]=Math.max(eyeBounds[3],y);
 }
 let last=null;
 function paint(blink=0,gaze=[0,0]){
  blink=clamp(Number.isFinite(blink)?blink:0);const gx=clamp(Number.isFinite(gaze?.[0])?gaze[0]:0,-1,1),gy=clamp(Number.isFinite(gaze?.[1])?gaze[1]:0,-1,1);
  const key=[Math.round(blink*4096),Math.round(gx*2048),Math.round(gy*2048)].join(":");if(key===last)return false;last=key;
  const sx=-gx*.0019/unit,sy=-gy*.0008/unit,fade=1-smooth(.985,1,blink);
  for(let side=0;side<2;side++)for(const p of eyeCache[side]){
   const center=.46+.10*Math.sin(Math.PI*p.u),top=1+(center-1)*blink,bottom=center*blink,edge=Math.min(p.sdf,(p.v-bottom)*p.h,(top-p.v)*p.h);
   const white=smooth(-.65,.65,edge)*fade,topEdge=(top-p.v)*p.h,lowerRim=1-smooth(meta.eyeStrokePixels,meta.eyeStrokePixels+.8,Math.abs(edge));
   const upperWidth=(meta.upperEyeStrokePixels??10)*(1-.35*blink),upperRim=(1-smooth(upperWidth,upperWidth+.85,-topEdge))*smooth(-1.4,-.4,-topEdge)*(1-smooth(0,1,Math.max(-p.sdf-upperWidth,0)));
   const horizontal=(p.x>=meta.eyes[side].bounds[0]&&p.x<=meta.eyes[side].bounds[2])?1:0;
   const rim=Math.max(lowerRim,upperRim)*horizontal,e=meta.eyes[side],pupilDistance=(Math.hypot((p.x-sx-e.pupil[0])/e.pupil[2],(p.y-sy-e.pupil[1])/e.pupil[3])-1)*Math.min(e.pupil[2],e.pupil[3]),pupilInk=(1-smooth(2.4,3.2,Math.abs(pupilDistance)))*white;
   for(let k=0;k<3;k++){let c=p.skin[k]*(1-white)+p.paper[k]*white;c=c*(1-pupilInk)+[17,14,12][k]*pupilInk;c=c*(1-rim)+[9,7,6][k]*rim;pixels[p.at+k]=Math.round(clamp(c,0,255));}
   pixels[p.at+3]=Math.round(p.alpha*255);
  }
  return true;
 }
 paint(0,[0,0]);
 return{pixels,width,height,paint,eyeCache,mouthCache,dirtyBounds:eyeBounds,unit,sourceSpriteSizes:sprites.map(s=>[s.width,s.height])};
}
const api={createPainter};if(typeof module!=="undefined")module.exports=api;if(globalThis.Valley)Valley.face21Paint=api;
})();