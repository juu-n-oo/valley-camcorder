"use strict";
(()=>{
const V=Valley,N=V.Najin?.prototype;if(!N)return;
const render=N.render;
N.render=function(p,b,fall){
 let out=render.call(this,p,b,fall),head=out.find(x=>x.mesh.face06);if(!head||!b?.renderer)return out;
 this.eyeSurfaces15??=["left","right"].map(side=>({meshes:V.blenderAssets.meshes(b.renderer,"najin_eye15_"+side,{face:54}),metric:V.blenderAssets.get("najin_eye15_"+side).anchors.metric}));
 const s=this.faceState06,override=V.face06.override,blink=V.clamp(override?.blink??s?.blink??0,0,1),gaze=override?.gaze??s?.gaze??[0,0];
 out=out.filter(x=>!x.mesh.faceStroke06);
 for(const x of out)if(x.mesh.face06)x.effect={...x.effect,faceMorph:{blink:0,gaze:[0,0]}};
 for(const surface of this.eyeSurfaces15)for(const mesh of surface.meshes)out.push({mesh,matrix:head.matrix,palette:head.palette,effect:{eyeSurface15:{blink,gaze:[gaze[0]*.0019,gaze[1]*.0008],metric:surface.metric}}});
 return out;
};
V.eyeSurface15={source:"Original head-curved Blender surfaces; aperture and pupil are clipped together during blinks",aperture(blink,u=.5){const c=.44+.08*Math.sin(Math.PI*V.clamp(u,0,1));return{top:1+(c-1)*blink,bottom:c*blink};}};
})();