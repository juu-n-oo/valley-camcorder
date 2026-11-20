"use strict";
(() => {
  const {unit,dot,smooth}=Valley;
  const direction=unit([-.57,.69,-.43]);
  function project(camera,submerged=0) {
    const facing=dot(camera.forward,direction),axes=camera.axes;
    if(facing<=.05)return {uv:[.5,.5],fade:0};
    const x=dot([axes[0],axes[1],axes[2]],direction)/(facing*camera.frustum[0]);
    const y=dot([axes[3],axes[4],axes[5]],direction)/(facing*camera.frustum[1]);
    const fade=(1-smooth(1,1.65,Math.max(Math.abs(x),Math.abs(y))))*smooth(.05,.30,facing)*(1-smooth(0,.08,submerged));
    return {uv:[x*.5+.5,y*.5+.5],fade};
  }
  const maskFragment=`#version 300 es
    precision highp float;
    in vec2 uv;out vec4 pixel;
    uniform highp sampler2D uDepth;
    uniform vec2 uSun;
    uniform vec2 uClip;
    uniform float uAspect;
    void main(){
      float depth=texture(uDepth,uv).r;
      float sky=step(.999998,depth);
      float distance=2.0*uClip.x*uClip.y/(uClip.y+uClip.x-(depth*2.0-1.0)*(uClip.y-uClip.x));
      vec2 d=(uv-uSun)*vec2(uAspect,1);
      float source=exp(-dot(d,d)/.018)*sky;
      pixel=vec4(source,sky,smoothstep(1.3,11.0,distance),1);
    }`;
  const resolveFragment=`#version 300 es
    precision highp float;
    in vec2 uv;out vec4 pixel;
    uniform sampler2D uScene;
    uniform sampler2D uSunMask;
    uniform vec2 uSun;
    uniform float uStrength;
    void main(){
      vec2 delta=(uSun-uv)*(.94/32.0),p=uv;
      float shafts=0.0,weight=1.0;
      for(int i=0;i<32;i++){
        p+=delta;
        if(all(greaterThanEqual(p,vec2(0)))&&all(lessThanEqual(p,vec2(1))))shafts+=texture(uSunMask,p).r*weight;
        weight*=.971;
      }
      float haze=texture(uSunMask,uv).b;
      vec3 sunlight=vec3(1,.88,.64)*(shafts/32.0)*uStrength*.72*haze;
      pixel=vec4(texture(uScene,uv).rgb+sunlight,1);
    }`;
  const flareGLSL=`
    float hexGhost(vec2 p,float radius){
      p=abs(p/radius);
      float edge=max(p.y,dot(p,vec2(.8660254,.5)));
      return (1.0-smoothstep(.64,1.02,edge))*.35+exp(-pow((edge-.86)*8.0,2.0))*.65;
    }
    vec3 lensFlare(vec2 at,vec2 sun,float aspect,float visible){
      vec2 d=(at-sun)*vec2(aspect,1),axis=vec2(.5)-sun;
      float r=length(d);
      vec3 glow=vec3(1,.84,.58)*(exp(-r*48.0)*.15+exp(-r*9.0)*.035);
      glow+=vec3(1,.89,.70)*exp(-abs(d.y)*240.0)*exp(-abs(d.x)*9.0)*.060;
      glow+=vec3(1,.48,.22)*hexGhost((at-(sun+axis*.64))*vec2(aspect,1),.037)*.032;
      glow+=vec3(.57,.80,.37)*hexGhost((at-(sun+axis*1.22))*vec2(aspect,1),.075)*.026;
      glow+=vec3(.50,.64,1)*hexGhost((at-(sun+axis*1.70))*vec2(aspect,1),.043)*.022;
      glow+=vec3(.98,.62,.27)*hexGhost((at-(sun+axis*2.12))*vec2(aspect,1),.104)*.025;
      return glow*visible;
    }`;
  Valley.sunlight={direction,project,maskFragment,resolveFragment,flareGLSL};
  if(typeof module!=="undefined")module.exports={direction,project};
})();
