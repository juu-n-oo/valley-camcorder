"use strict";
(()=>{
const clamp=(x,a=0,b=1)=>Math.max(a,Math.min(b,x));
const smooth=(a,b,x)=>{const t=clamp((x-a)/(b-a));return t*t*(3-2*t);};
function createPainter(meta,field,sprites=[],sourceScale=1,staticPixels){
 const [width,height]=meta.size,pixels=staticPixels?new Uint8Array(staticPixels):new Uint8Array(width*height*4),eyeCache=[[],[]],mouthCache=[];
 const unit=sourceScale*.30/width,eyeBounds=[width,height,0,0];
 for(let y=0;y<height;y++)for(let x=0;x<width;x++){
  const at=(y*width+x)*4,tag=field[at+2];
  if(pixels[at+3]&&y>700)mouthCache.push(at);
  if(tag!==1&&tag!==2)continue;
  const side=tag-1,e=meta.eyes[side],col=clamp(x-e.bounds[0],0,e.heightByColumn.length-1)|0;
  const top=e.topByColumn[col],bottom=e.bottomByColumn[col],slope=((e.topByColumn[Math.min(col+1,e.topByColumn.length-1)]-e.topByColumn[Math.max(0,col-1)])/2);
  eyeCache[side].push({at,x,y,u:clamp((x-e.bounds[0])/(e.bounds[2]-e.bounds[0])),top,bottom,h:Math.max(1,bottom-top),slope,lidTop:e.lidTopByColumn[col],lidDx:Math.max(e.upperBounds[0]-x,x-e.upperBounds[1],0),lidU:clamp((x-e.upperBounds[0])/(e.upperBounds[1]-e.upperBounds[0])),dx:Math.max(e.bounds[0]-x,x-e.bounds[2],0),sdf:(field[at]/255-.5)*2*meta.eyeDistanceRange});
  eyeBounds[0]=Math.min(eyeBounds[0],x);eyeBounds[1]=Math.min(eyeBounds[1],y);eyeBounds[2]=Math.max(eyeBounds[2],x);eyeBounds[3]=Math.max(eyeBounds[3],y);
 }
 let last=null;
 function paint(blink=0,gaze=[0,0]){
  blink=clamp(Number.isFinite(blink)?blink:0);const gx=clamp(Number.isFinite(gaze?.[0])?gaze[0]:0,-1,1),gy=clamp(Number.isFinite(gaze?.[1])?gaze[1]:0,-1,1);
  const key=[Math.round(blink*4096),Math.round(gx*2048),Math.round(gy*2048)].join(":");if(key===last)return false;last=key;
  const sx=-gx*.0019/unit,sy=-gy*.0008/unit,fade=1-smooth(.985,1,blink);
  for(let side=0;side<2;side++)for(const p of eyeCache[side]){
   const center=p.top+p.h*(.46+.07*Math.sin(Math.PI*p.u)),top=p.top+(center-p.top)*blink,bottom=p.bottom+(center-p.bottom)*blink;
   const edge=Math.min(p.sdf,p.y-top,bottom-p.y),white=smooth(-.65,.65,edge)*fade;
   const lower=(1-smooth(meta.eyeStrokePixels,meta.eyeStrokePixels+.8,Math.abs(edge)))*(1-smooth(0,.9,p.dx))*(1-smooth(.95,1,blink));
   const taper=.25+.75*Math.pow(Math.sin(Math.PI*p.lidU),.35),upperWidth=meta.upperEyeStrokePixels*taper*(1-.40*blink);
   // Rounded caps and a continuous top curve; no hard x cutoff or skin fill.
   const lidTop=p.lidTop+(center-p.lidTop)*blink,topDistance=Math.hypot(p.lidDx,Math.max(lidTop-p.y,0)/Math.sqrt(1+p.slope*p.slope));
   const upper=(1-smooth(upperWidth,upperWidth+.85,topDistance))*(1-smooth(.2,1.5,p.y-lidTop));
   const e=meta.eyes[side],pd=(Math.hypot((p.x-sx-e.pupil[0])/e.pupil[2],(p.y-sy-e.pupil[1])/e.pupil[3])-1)*Math.min(e.pupil[2],e.pupil[3]);
   const pupil=(1-smooth(2.4,3.2,Math.abs(pd)))*white,ink=Math.max(lower,upper,pupil);
   const alpha=ink+white*(1-ink);
   for(let k=0;k<3;k++)pixels[p.at+k]=Math.round(clamp(([245,248,247][k]*white*(1-ink)+[9,7,6][k]*ink),0,255));
   pixels[p.at+3]=Math.round(alpha*255);
  }return true;
 }
 paint(0,[0,0]);
 return{pixels,width,height,paint,eyeCache,mouthCache,dirtyBounds:eyeBounds,unit,sourceSpriteSizes:sprites.map(s=>[s.width,s.height])};
}
const api={createPainter};if(typeof module!=="undefined")module.exports=api;if(globalThis.Valley)Valley.face21Paint=api;
})();