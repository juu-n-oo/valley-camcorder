Shader "Valley/Najin Face22" {
 Properties { _BaseMap("Base",2D)="white"{} _Ink("Open eyes",2D)="black"{} _Blink("Closed eyes",2D)="black"{} }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 struct Input { float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float3 ink:TEXCOORD1; float4 tint:COLOR; };
 struct Vary { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 ink:TEXCOORD1; float3 normal:TEXCOORD2; float skin:TEXCOORD3; };
 sampler2D _BaseMap,_Ink,_Blink;
 Vary vert(Input v){Vary o;o.pos=TransformObjectToHClip(v.pos.xyz);o.normal=TransformObjectToWorldNormal(v.normal);o.uv=v.uv;o.ink=v.ink;o.skin=smoothstep(.45,.55,v.tint.r);return o;}
 half4 frag(Vary i):SV_Target{
  float light=dot(normalize(i.normal),GetMainLight().direction);
  half3 base=tex2D(_BaseMap,i.uv).rgb*lerp(.83,1.04,smoothstep(-.6,.85,light));
  float blink=saturate(1-abs(frac(_Time.y/3.6)-.96)*48);
  half4 ink=lerp(tex2D(_Ink,i.ink.xy),tex2D(_Blink,i.ink.xy),blink);
  float mask=i.skin*i.ink.z*all(i.ink.xy>=0)*all(i.ink.xy<=1);
  return half4(base*(1-ink.a*mask)+ink.rgb*mask,1);
 }
 ENDHLSL
 } } }
