Shader "Valley/Chipped plaster"
{
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   Tags { "LightMode"="UniversalForwardOnly" }
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   struct A {float3 p:POSITION; float3 n:NORMAL; half3 color:COLOR;};
   struct V {float4 p:SV_POSITION; half3 color:COLOR; float3 w:TEXCOORD0; float3 n:TEXCOORD1; float fog:TEXCOORD2;};
   V vert(A input){
    V o;
    o.w=TransformObjectToWorld(input.p);
    o.p=TransformWorldToHClip(o.w);
    o.color=lerp(SRGBToLinear(input.color),input.color,.38);
    o.n=TransformObjectToWorldNormal(input.n);
    o.fog=ComputeFogFactor(o.p.z);
    return o;
   }
   half4 frag(V i):SV_Target {
    float3 view=GetWorldSpaceNormalizeViewDir(i.w);
    float3 n=normalize(i.n);
    n=dot(n,view)<0?-n:n;
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.w));
    float3 chip=frac(floor(i.w*184)*.1031);
    chip+=dot(chip,chip.yxz+33.33);
    float fleck=frac((chip.x+chip.y)*chip.z);
    half3 light=max(half3(.19,.164,.14),SampleSH(n))+
        sun.color*(.06+.76*saturate(dot(n,sun.direction)))*sun.shadowAttenuation;
    half3 rgb=i.color*light*(1+.25*(fleck-.5)*saturate(1-length(fwidth(i.w))*87));
    return half4(MixFog(rgb,i.fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
