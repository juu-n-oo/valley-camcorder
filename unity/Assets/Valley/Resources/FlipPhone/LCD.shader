Shader "Valley/FlipLCD" {
Properties { _MainTex("Dots",2D)="white"{} _Power("Backlight",Float)=1 }
SubShader { Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
Pass {
Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
float4 _MainTex_TexelSize;
float _Power;
struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 eye:TEXCOORD1;};
V vert(float3 pos:POSITION,float2 uv:TEXCOORD0){
 V o;o.pos=TransformObjectToHClip(pos);o.uv=uv;
 o.eye=TransformWorldToObjectDir(GetWorldSpaceViewDir(TransformObjectToWorld(pos)));return o;
}
half4 frag(V i):SV_Target {
 float2 p=i.uv*_MainTex_TexelSize.zw;
 half3 rgb=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
 float band=saturate(1-abs(i.uv.x+i.uv.y*.5+i.eye.x*.6-.92)*4);
 float grid=saturate(1-fwidth(p.y))*.085*step(.85,frac(p.y));
 return half4(lerp(half3(.009,.017,.028),rgb*(1-grid),_Power)+band*band*.032,1);
}
ENDHLSL
}
}
}
