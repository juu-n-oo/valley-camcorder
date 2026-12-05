"use strict";
(() => {
  const names={base:"starex-source23-base.jpg",normal:"starex-source23-normal.png",
    rm:"starex-source23-rm.png",cabin:"starex-cabin23.png"};
  Valley.starexSurface23={async load(renderer){
    const rows=await Promise.all(Object.entries(names).map(async([key,file])=>{
      const img=new Image();img.src="assets/textures/"+file+"?v=23";await img.decode();
      renderer.gl.activeTexture(renderer.gl.TEXTURE0+14);
      return[key,renderer.texture(img,false)];
    }));
    renderer.starex23=Object.fromEntries(rows);
    renderer.bindTexture(11,renderer.surfaceTextures[0]);renderer.bindTexture(12,renderer.roadLabels||renderer.textures[0]);
    renderer.bindTexture(13,renderer.securityFeed?.texture||renderer.textures[0]);renderer.bindTexture(14,renderer.lobbyPrint||renderer.textures[0]);
  }};
})();
