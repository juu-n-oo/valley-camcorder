Shader "Valley/Spill curtain" {
 SubShader {
  Tags {"Queue"="Transparent+1" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   Cull Off ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Surge;
   CBUFFER_END
   struct Input {float3 positionOS:POSITION; float2 tex:TEXCOORD0;half4 pigment:COLOR;};
   struct V {float4 p:SV_POSITION; float3 positionWS:TEXCOORD0;float2 uv:TEXCOORD1;half density:TEXCOORD2;};
   V vert(Input v){
    V o;float3 p=v.positionOS;
    float t=saturate(v.tex.y);float u=v.tex.x;
    float dist=t*t;
    float clock=_Time.y*5.1+_Surge.z-t*4.7;
    p.x+=t*.025*cos(2.1*clock+13*u);
    p.z+=dist*.054*sin(clock-.6*u)+.009*sin(clock*1.55+17*u);
    o.uv=v.tex;
    o.density=v.pigment.b;
    o.positionWS=TransformObjectToWorld(p);
    o.p=TransformWorldToHClip(o.positionWS);
    return o;
   }
   half4 frag(V i):SV_Target{
    float u=i.uv.x,t=saturate(i.uv.y);
    float phase=_Surge.z+_Time.y*rcp(max(.28,_Surge.y))-t;
    float limit=1-smoothstep(.018,.115,fwidth(u));
    float bend=sin(10.6*u+phase*7)+.27*sin(23*u-phase*8);
    float streak=sin(59*u+phase*8+2*bend)*.27+.37*cos(22*u+phase*16+bend);
    float light=sin(79*u-phase*63+streak*3)*.32+sin(141*u-phase*42+2*bend)*.47;
    float seam=smoothstep(.0,.136,min(u,1-u)+streak*.073);
    float foam=saturate(.13+.22*t+limit*light*.48+streak*.48);
    float bubbly=smoothstep(.77,1,t)*smoothstep(.3,.58,foam);
    float lace=lerp(.89, smoothstep(-.22,.23,i.density*.85+streak+.55*light-.63*t),limit);
    half3 normal=normalize(half3(.21*streak,1-smoothstep(.0,.22,t)+.29*light,-1));
    normal=TransformObjectToWorldNormal(normal);
    float3 v=GetWorldSpaceNormalizeViewDir(i.positionWS);
    Light sun=GetMainLight();
    float sky=pow(1-saturate(abs(dot(normal,v))),3);
    float glint=pow(saturate(abs(dot(normal,SafeNormalize(v+sun.direction)))),53);
    half3 tint=lerp(half3(.123,.284,.319),half3(.72,.89,.91),.27+.45*foam+.25*sky);
    tint+=glint*sun.color*.58+.24*bubbly+.13*light*limit;
    float alpha=(.45+.36*foam+.18*bubbly)*seam*lace*_Surge.x;
    return half4(tint,saturate(alpha));
   }
   ENDHLSL
  }
 }
}
