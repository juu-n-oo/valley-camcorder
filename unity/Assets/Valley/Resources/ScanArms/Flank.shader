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
    float2 edge=min(float2(p.z-26,p.y-40),float2(136-p.z,67-p.y));
    float fade=smoothstep(0,19,edge.x)*smoothstep(0,8,edge.y)*smoothstep(14.8,17.15,p.x);
    float2 cleanUV=float2(181.3+1.65*saturate((p.y-47)/12),510-248-36*saturate((p.z-45)/72))/510;
    half3 steel=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,cleanUV).rgb*_BaseColor.rgb;
    // The scan has a 17.7 mm flank and a bevel falling to 13.8 mm at y=65.4.
    // Reconstruct a continuous shoulder normal across duplicated UV vertices.
    float chamfer=smoothstep(58.8,60.4,p.y);
    float rise=chamfer*(1-smoothstep(64.5,65.9,p.y));
    float3 side=TransformObjectToWorldNormal(float3(local.x<0?-1:1,.67*rise,0));
    float expected=17.7-.67*max(0,p.y-59.5);
    float strip=(1-smoothstep(.48,1.32,abs(p.x-expected)))*smoothstep(42.8,46,p.y)
      *(1-smoothstep(64.6,66.2,p.y))*smoothstep(23,44,p.z)*(1-smoothstep(132,157,p.z));
    finish.albedo=lerp(finish.albedo,steel,max(fade,strip*.94));
    float3 flank=normalize(lerp(normal,side,strip));
    // The recessed top section is round in cross section. Join the split
    // highlights without carrying the flat engraving colour onto the barrel.
    float crown=smoothstep(64.2,66.1,p.y)*(1-smoothstep(75,81,p.y))
       *smoothstep(11.4,13.5,p.x)*(1-smoothstep(15.1,16.4,p.x))
       *smoothstep(29,48,p.z)*(1-smoothstep(119,143,p.z));
    float3 rolled=TransformObjectToWorldNormal(float3(local.x,(p.y-71)*1.09,0));
    return normalize(lerp(flank,rolled,.98*crown));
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