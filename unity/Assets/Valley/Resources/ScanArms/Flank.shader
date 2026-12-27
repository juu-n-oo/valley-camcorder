Shader "Valley/Eagle slide"
{
 Properties {
  [MainTexture] _BaseMap("Scan",2D)="white"{}
  [MainColor] _BaseColor("Finish",Color)=(1,1,1,1)
  _Metallic("Metal",Range(0,1))=.27
  _Smoothness("Polish",Range(0,1))=.38
  _Cull("Cull",Float)=0
  _Cutoff("Clip",Float)=.5
  _Surface("Surface",Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   Name "ForwardLit"
   Tags { "LightMode"="UniversalForwardOnly" }
   Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex LitPassVertex
   #pragma fragment LitPassFragment
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
   float3 ReadFlank(float2 uv, float3 world, float3 normal, out SurfaceData finish)
   {
    InitializeStandardLitSurfaceData(uv, finish);
    // Keep the original normals, edge wear and highlights. Only remove the
    // baked dark lettering beneath the moving three-dimensional glyphs.
    float3 local=TransformWorldToObject(world)*1000;
    float3 p=abs(local);
    float2 edge=min(float2(p.z-34,p.y-42),float2(125-p.z,62-p.y));
    float fade=smoothstep(0,12,edge.x)*smoothstep(0,6,edge.y)*smoothstep(14.8,17.15,p.x);
    float2 cleanUV=float2(181.3+1.65*saturate((p.y-47)/12),510-248-36*saturate((p.z-45)/72))/510;
    half3 steel=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,cleanUV).rgb*_BaseColor.rgb;
    // Preserve bevels while joining the coplanar UV islands of the scan.
    float3 side=TransformObjectToWorldNormal(float3(local.x<0?-1:1,0,0));
    float facing=dot(normalize(normal),side);
    finish.albedo=lerp(finish.albedo,steel,fade);
    return normalize(lerp(normal,side,fade*smoothstep(.72,.95,facing)));
   }
   #define InitializeStandardLitSurfaceData(uv, data) input.normalWS=ReadFlank(uv,input.positionWS,input.normalWS,data)
   #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}