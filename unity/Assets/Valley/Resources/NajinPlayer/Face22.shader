Shader "Valley/Najin Face22" {
 Properties { _Gaze("Eye fixation",Vector)=(0,0,0,0)  _Studio("Index lighting",Float)=0  _BaseMap("Base",2D)="white"{} _EyesTex("Eyes",2D)="black"{} _BrowsTex("Brows",2D)="black"{} _MouthTex("Mouth",2D)="black"{} }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 struct Input { float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float3 ink:TEXCOORD1; float4 tint:COLOR; };
 struct Vary { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 ink:TEXCOORD1; float3 normal:TEXCOORD2; float skin:TEXCOORD3; };
 float _Studio;
 float4 _Gaze;
 sampler2D _BaseMap,_EyesTex,_BrowsTex,_MouthTex;
 Vary vert(Input v){Vary o;o.pos=TransformObjectToHClip(v.pos.xyz);o.normal=TransformObjectToWorldNormal(v.normal);o.uv=v.uv;o.ink=v.ink;o.skin=smoothstep(.45,.55,v.tint.r);return o;}
 half4 frag(Vary i):SV_Target{
  float light=dot(normalize(i.normal),GetMainLight().direction);
  if(_Studio>.5)light=dot(normalize(i.normal),normalize(float3(.65,.87,.7)));
  half3 base=tex2D(_BaseMap,i.uv).rgb*lerp(.74,1.04,smoothstep(-.38,.72,light));
  float2 stamp=(i.ink.xy-.5)*float2(1.41,1.22)+float2(.5,.63);
  float mask=i.skin*i.ink.z*all(stamp>=0)*all(stamp<=1);
  // Shift each eye around its own center without splitting continuous expressions.
  float2 eyeUV=stamp;
  float dx=stamp.x-.5;
  float offset=.029*smoothstep(0,.078,abs(dx))*(1-smoothstep(.16,.39,abs(dx)))*sign(dx);
  eyeUV.x-=offset;
  eyeUV.y=.49+(stamp.y-.50)*.85;
  float2 lipUV=float2(stamp.x,.24+(stamp.y-.24)*1.12);
  half4 eyes=tex2D(_EyesTex,eyeUV),brows=tex2D(_BrowsTex,stamp-float2(.43*offset,0)),mouth=tex2D(_MouthTex,lipUV);
  // Per-expression white interior, in the atlas coordinates of the paired stamp.
  // Inverse-warp the pupil ring only, reducing the offset at the eyelid.
  if(_Gaze.z>.5 && abs(eyeUV.x-.5)<.29){
   bool wide=_Gaze.z==3, low=_Gaze.z==4;
   float2 center=float2(.5+sign(dx)*(wide?.151:_Gaze.z==2?.168:.162),wide?.504:low?.466:_Gaze.z==2?.467:.477);
   float2 rel=abs(eyeUV-center);
   float falloff=(1-smoothstep(.042,.092,rel.x))*(1-smoothstep(wide?.046:low?.018:.026,wide?.074:low?.030:.043,rel.y));
   float2 shift=_Gaze.xy*float2(low?.014:.023,wide?.012:low?.002:.004);
   eyes=tex2D(_EyesTex,eyeUV-shift*falloff);
  }
  half3 color=lerp(base,eyes.rgb,eyes.a*mask);
  color=lerp(color,brows.rgb,brows.a*mask);
  color=lerp(color,mouth.rgb,mouth.a*mask);
  return half4(color,1);
 }
 ENDHLSL
 } } }
