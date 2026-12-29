Shader "Valley/Najin Face22" {
 Properties { _Gaze("Eye fixation",Vector)=(0,0,0,0)  _Studio("Index lighting",Float)=0  _BaseMap("Base",2D)="white"{} _EyesTex("Eyes",2D)="black"{} _BrowsTex("Brows",2D)="black"{} _MouthTex("Mouth",2D)="black"{} }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
 #include "../../Shaders/FieldFinish.hlsl"
 #include "../../Shaders/Immersion28.hlsl"
 struct Input { float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float3 ink:TEXCOORD1; float4 tint:COLOR; };
 struct Vary { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 ink:TEXCOORD1; float3 normal:TEXCOORD2; float skin:TEXCOORD3; float3 world:TEXCOORD4; half3 key:TEXCOORD5; };
 float _Studio;
 float4 _Gaze, _FaceResponse;
 sampler2D _BaseMap,_EyesTex,_BrowsTex,_MouthTex;
 Vary vert(Input v){Vary o;o.world=TransformObjectToWorld(v.pos.xyz);o.pos=TransformObjectToHClip(v.pos.xyz);o.normal=TransformObjectToWorldNormal(v.normal);o.uv=v.uv;o.ink=v.ink;o.skin=smoothstep(.45,.55,v.tint.r);
  // The face has its own ink ramp. Give it the same scene key as the
  // garment, while leaving the flat catalogue swatches unmodified.
  o.key=half3(1,1,1);
  if(_Studio<.5){
   half3 sky=max(0,SampleSH(o.normal));
   o.key=clamp(.52+.27*GetMainLight().color+.14*sky,.54,1.045);
  }
  return o;
 }
 half4 frag(Vary i):SV_Target{
  float3 n=SafeNormalize(i.normal);
  float light=dot(n,_Studio>.5?normalize(float3(.65,.87,.7)):GetMainLight().direction);
  half3 pigment=tex2D(_BaseMap,i.uv).rgb;
  // The front underside of the chin was painted as hair in both the atlas
  // and the binary vertex mask. Bind-space limits stop before the moving
  // side locks. Use the adjacent cheek pigment with the normal skin lighting.
  float across=abs(i.ink.x-.5);
  float jaw=(1-smoothstep(.123,.162,across))*smoothstep(.081,.108,i.ink.y)
           *(1-smoothstep(.150,.165,i.ink.y))*smoothstep(.30,.95,i.ink.z);
  #ifdef UNITY_COLORSPACE_GAMMA
  const half3 chin=half3(.933,.753,.631);
  #else
  const half3 chin=half3(.855,.527,.356);
  #endif
  half3 base=lerp(pigment,chin,jaw)*lerp(.74,1.04,smoothstep(-.38,.72,light));
  float2 stamp=(i.ink.xy-.5)*float2(1.41,1.22)+float2(.5,.63);
  float mask=i.skin*i.ink.z*all(stamp>=0)*all(stamp<=1);
  // The Blender vertex mask separates chestnut hair and skin. Follow the
  // tilt of each lock in bind coordinates, even when the head rotates.
  float wrap=saturate(.52+.48*light);
  float sweep=i.ink.y+.07*abs(i.ink.x-.5)-.037*n.y;
  // Anchor colour variation to each lock in bind space. Fade fine lines
  // before the spacing drops below two screen pixels.
  float strand=across+.60*(i.ink.y-.6)*saturate(across*4.4);
  float phase=116*strand+1.2*sin(32*strand)+.63*sin(15*i.ink.y+6*strand);
  float visibility=1-smoothstep(1.1,3.1,fwidth(phase));
  float lock=cos(phase)*visibility;
  float fibres=cos(phase*2.7)*(1-smoothstep(.45,1.1,fwidth(phase)));
  float band=abs(sweep-.653+.008*lock+.004*fibres);
  float ribbon=(1-smoothstep(.006,.054,band))*(.76+.29*lock+.09*fibres);
  float shine=(.24+.76*wrap)*ribbon*smoothstep(.007,.078,base.r);
  // Long copper glints taper at the part and along the silhouette.
  float furrow=smoothstep(.70,.997,-lock)*(.34+.66*saturate((i.ink.y-.38)*4));
  float specular=(1-smoothstep(.008,.025,band))*(.48+.52*smoothstep(-.84,.16,lock))*visibility;
  float rim=1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.world)));
  float inkEdge=1-.59*smoothstep(.60,.95,rim);
  half3 hair=base*half3(1.26,1.08,1.03)*(1+.117*lock+.050*fibres-.37*furrow)
   +half3(.254,.09,.042)*shine+half3(.21,.067,.029)*specular*shine;
  hair*=inkEdge;
  half3 skin=base*lerp(half3(.966,.864,.811),half3(1,.937,.893),wrap);
  float2 cheek=float2((abs(stamp.x-.5)-.243)/.163,(stamp.y-.359)/.091);
  float flush=(1-smoothstep(.0,1,dot(cheek,cheek)))*i.ink.z;
  skin*=half3(1,.994-.085*flush,.965-.084*flush);
  skin*=1-.074*mask*(1-smoothstep(.19,.40,stamp.y));
  // The long specular lobe follows the head rather than a fixed UV band.
  if(_Studio<.5){
   float3 up=TransformObjectToWorldDir(float3(0,1,0));
   float3 tangent=up-dot(n,up)*n;
   float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
   float3 h=SafeNormalize(eye+GetMainLight().direction);
   float along=dot(SafeNormalize(tangent),h);
   float lobe=pow(saturate(1-along*along),24)*saturate(dot(n,h))*saturate(3*dot(tangent,tangent));
   float wet=saturate(_FaceResponse.y);
   hair=hair*(1-.22*wet)+half3(.069,.038,.021)*lobe*wrap*(.64+.36*lock+wet);
   skin=skin*(1-.085*wet)+half3(.073,.064,.052)*wet*wrap*pow(saturate(dot(n,h)),36);
  }
  base=lerp(hair,skin,max(i.skin,jaw));
  float lid=_Gaze.z>.5?saturate(_FaceResponse.x):0;
  // Shift each eye around its own center without splitting continuous expressions.
  float2 eyeUV=stamp;
  float dx=stamp.x-.5;
  float offset=(_Gaze.z==1?.037:.045)*smoothstep(0,.096,abs(dx))*(1-smoothstep(.17,.41,abs(dx)))*sign(dx);
  // Retain the inner corners. Open up the outer white of each eye
  // without pulling the tips of the lashes through the hairline.
  float wing=smoothstep(.13,.32,abs(dx))*(1-smoothstep(.34,.445,abs(dx)));
  eyeUV.x-=offset+(_Gaze.z==1?.035:.026)*wing*sign(dx);
  eyeUV.y=.49+(stamp.y-.50)*.85;
  // Pivot closure below the centreline, leaving brow and mouth unchanged.
  eyeUV.y=saturate(.451+(eyeUV.y-.451)/max(.29,1-.83*lid));
  float2 lipUV=float2(stamp.x,.24+(stamp.y-.24)*1.12);
  // The small U sits closer to the eyes on the model sheet. Keep the
  // shouting, grimacing and open-mouth atlas coordinates untouched.
  if(_Gaze.w>.5)lipUV=float2(.5+.88*dx,.24+(stamp.y-.268)*1.16);
  if(_Gaze.z==1){
   // Round the temple; the outside corner tucks back toward the cheek.
   float bend=smoothstep(.20,.33,abs(eyeUV.x-.5));
   float lowLid=1-smoothstep(.42,.548,eyeUV.y);
   eyeUV.x+=sign(dx)*bend*(.019*lowLid-.007);
   eyeUV.y+=.008*bend*lowLid;
  }
  float2 browUV=stamp-float2(.62*offset,0);
  // Stretch the neutral arch vertically about its inner tip. Keep the
  // two ends thin and fixed even when the neutral eyes blink.
  if(_Gaze.w>.5){
   float arc=(abs(dx)-.223)/.148;
   browUV.x=.5+(browUV.x-.5)*.93;
   browUV.y-=.075*saturate(1-arc*arc);
  }
  half4 eyes=tex2D(_EyesTex,eyeUV),brows=tex2D(_BrowsTex,browUV),mouth=tex2D(_MouthTex,lipUV);
  // Per-expression white interior, in the atlas coordinates of the paired stamp.
  // Inverse-warp the pupil ring only, reducing the offset at the eyelid.
  if(_Gaze.z>.5 && abs(eyeUV.x-.5)<.29){
   bool wide=_Gaze.z==3, low=_Gaze.z==4;
   float2 center=float2(.5+sign(dx)*(wide?.151:_Gaze.z==2?.168:.162),wide?.504:low?.466:_Gaze.z==2?.467:.477);
   float2 rel=abs(eyeUV-center);
   float falloff=(1-smoothstep(.042,.092,rel.x))*(1-smoothstep(wide?.046:low?.018:.026,wide?.074:low?.030:.043,rel.y));
   float2 shift=_Gaze.xy*float2(low?.014:.023,wide?.012:low?.002:.004);
   float2 sampleUV=eyeUV-shift*falloff;
   if(_Gaze.z==1){
    // Remove the stationary ring inside the white, then redraw it in face
    // space so the gaze cannot drag the lash or leave an old ring behind.
    float side=sign(dx);
    float oldRing=length(eyeUV-center);
    float erase=1-smoothstep(.033,.038,oldRing);
    eyes.rgb=lerp(eyes.rgb,1,erase);
    // The neutral ring sits below the lash in the original paired stamp.
    // Leave clearance at the top of the gaze range, even at the outer edge.
    float2 iris=(float2(dx,eyeUV.y-.475)-float2(side*.174+.016*_Gaze.x,.005*_Gaze.y))/float2(.049,.0335);
    float radius=length(iris);
    float aaRing=max(.01,fwidth(radius)*.55);
    float coverage=1-smoothstep(.112-aaRing,.112+aaRing,abs(radius-.892));
    eyes.rgb=lerp(eyes.rgb,half3(.003,.002,.001),coverage);
   }else eyes=tex2D(_EyesTex,sampleUV);
  }
  // Reinforce the dark lash and iris edges without thickening the whites.
  half ink=1-smoothstep(.12,.76,eyes.r);
  half3 color=lerp(base,eyes.rgb*(1-.22*ink),saturate(eyes.a*(1+.23*ink))*mask);
  // The original line art carries the brow and the outer tip of the
  // lashes across the near fringe. Keep both off the rear hair shell.
  float front=i.ink.z*(1-smoothstep(.39,.445,abs(dx)));
  float browMask=_Gaze.w>.5?front:mask;
  color=lerp(color,brows.rgb*.62,saturate(brows.a*1.36)*browMask);
  float t=saturate((abs(dx)-.332)/.199);
  float curve=.571+.028*t+.037*t*t-.096*lid*(1-t);
  float aa=max(fwidth(stamp.y),.001);
  float thickness=.0062*(1-t*t);
  float lash=1-smoothstep(max(0,thickness-aa*.55),thickness+aa*.55,abs(stamp.y-curve));
  lash*=smoothstep(.332,.365,abs(dx))*(1-smoothstep(.79,1,t))*i.ink.z;
  if(_Gaze.z==1)color=lerp(color,half3(.004,.002,.001),lash);
  color=lerp(color,mouth.rgb,mouth.a*mask);
  color*=i.key;
  if(_Studio<.5 && _FaceResponse.z+_FaceResponse.w>0){
   float variation=.5+.24*sin(97*i.ink.y+5*sin(38*i.ink.x))+.23*sin(64*i.ink.x+3*sin(51*i.ink.y));
   float dust=smoothstep(.58,1,variation+.36*_FaceResponse.z)*_FaceResponse.z;
   color=lerp(color,half3(.21,.134,.08),dust*.35);
   float burn=smoothstep(.04,1,_FaceResponse.w*(.94+.31*variation));
   color=lerp(color,half3(.015,.012,.010)*(.8+.38*variation),burn);
  }
  // The 191 skin vertices that overlap neck_join21 lie between ink
  // heights .099 and .116. Finish those in the body colour space after
  // facial shading, then fall off before the chin and expression artwork.
  float neckline=i.skin*(1-smoothstep(.116,.134,i.ink.y))*(1-smoothstep(.082,.097,across));
  [branch] if(neckline>0 && _Studio<.5){
   float shade=lerp(.70,.88,smoothstep(-.34,.10,light));
   shade=lerp(shade,1.04,smoothstep(.17,.68,light));
   float3 throat=float3(.885,.662,.551)*shade;
   float edge=1-smoothstep(.010,.038,abs(dot(n,GetWorldSpaceNormalizeViewDir(i.world))));
   throat=lerp(throat,float3(.065,.065,.055),edge*.52*.13);
   #ifndef UNITY_COLORSPACE_GAMMA
   throat=SRGBToLinear(throat);
   #endif
   float sky=saturate(.5+.5*n.y);
   float shadow=GetMainLight(TransformWorldToShadowCoord(i.world+.0025*n)).shadowAttenuation;
   throat*=lerp(lerp(float3(.595,.508,.475),float3(.731,.771,.832),sky),1,shadow);
   color=lerp(color,WaterLight28(FieldFinish(throat,i.world,n),i.world),neckline);
  }
  return half4(color,1);
 }
 ENDHLSL
 } } }
