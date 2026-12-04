"use strict";
(()=>{
const V=Valley,N=V.Najin?.prototype;if(!N)return;
const render=N.render;
const aperture=(blink,u=.5)=>{
 const c=.46+.10*Math.sin(Math.PI*V.clamp(u,0,1)),b=V.clamp(blink,0,1);
 return{top:1+(c-1)*b,bottom:c*b};
};
const gazeOffset=g=>[V.clamp(Number.isFinite(g?.[0])?g[0]:0,-1,1)*.0019,
 V.clamp(Number.isFinite(g?.[1])?g[1]:0,-1,1)*.0008];
N.render=function(p,b,fall){
 let out=render.call(this,p,b,fall),head=out.find(x=>x.mesh.face06);
 if(!head||!b?.renderer)return out;
 this.eyeSurfaces19??=["left","right"].map(side=>({
  meshes:V.blenderAssets.meshes(b.renderer,"najin_eye15_"+side,{face:54}),
  metric:V.blenderAssets.get("najin_eye15_"+side).anchors.metric
 }));
 this.faceSkin19??=V.blenderAssets.meshes(b.renderer,"najin_face_skin19",{face:54});
 this.faceLines19??=V.blenderAssets.meshes(b.renderer,"najin_face_lines19",{face:54});
 const state=this.faceState06,override=V.face06.override;
 const blink=V.clamp(override?.blink??state?.blink??0,0,1);
 const gaze=gazeOffset(override?.gaze??state?.gaze);
 // The neutral head, mouth and eye coordinates never receive the legacy face morph.
 out=out.filter(x=>!x.mesh.faceStroke06);
 for(const x of out)if(x.mesh.face06)x.effect={...x.effect,faceMorph:{blink:0,gaze:[0,0]}};
 for(const mesh of this.faceSkin19)out.push({mesh,matrix:head.matrix,palette:head.palette});
 for(const surface of this.eyeSurfaces19)for(const mesh of surface.meshes)
  out.push({mesh,matrix:head.matrix,palette:head.palette,effect:{eyeSurface15:{blink,gaze,metric:surface.metric}}});
 for(const mesh of this.faceLines19)out.push({mesh,matrix:head.matrix,palette:head.palette});
 return out;
};
V.face19={source:"Blender R19 official-style fixed eye contours, clipped hollow pupils, fine brows and compact smile",
 aperture,gazeOffset,landmarks:Object.freeze({innerX:.025,outerX:.131,topInnerY:1.487,topOuterY:1.510,
 lowerInnerY:1.453,lowerOuterY:1.463,pupilRadius:.0145,mouthUpperY:1.422,mouthLowerY:1.408,mouthWidth:.044})};
V.eyeSurface15=V.face19;
})();
