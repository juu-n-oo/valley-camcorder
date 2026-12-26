Shader "Valley/RoomWater" {
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   struct V {float4 p:SV_POSITION;float3 world:TEXCOORD0;};
   V vert(float4 p:POSITION){
    V o;
    o.world=TransformObjectToWorld(p.xyz);
    o.world.y+=.002*sin(o.world.x*13+_Time.y*4)*sin(o.world.z*8-_Time.y*3);
    o.p=TransformWorldToHClip(o.world);
    return o;
   }
   half4 frag(V i):SV_Target{
    float2 p=i.world.xz;
    float a=sin(dot(p,float2(9,5))+_Time.y*3);
    float b=cos(dot(p,float2(-4,14))-_Time.y*4+a);
    float3 n=normalize(float3(a*.055,1,b*.055));
    float3 v=GetWorldSpaceNormalizeViewDir(i.world);
    float rim=pow(1-saturate(dot(n,v)),4);
    Light sun=GetMainLight();
    half spec=pow(saturate(dot(n,SafeNormalize(v+sun.direction))),96);
    return half4(lerp(half3(.075,.23,.26),half3(.56,.74,.77),rim)+sun.color*spec*.42+.026*a*b,.38+.32*rim);
   }
   ENDHLSL
  }
 }
}