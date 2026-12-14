Shader "Valley/Yunmi Ink"
{
 Properties{_BaseColor("Colour",Color)=(1,1,1,1) _Outline("Ink width",Float)=.0016 _Contour("Contour amount",Float)=1 _DirectionalShade("Directional shading",Range(0,1))=0 _SolidTint("Raw surface RGB",Vector)=(1,1,1,0)}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Name "Yunmi colour" Tags{"LightMode"="UniversalForward"} Cull Off ZWrite On
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Immersion28.hlsl"
   float _RiverStone28;
   float Mineral(float3 p)
   {
    float3 u=frac(p);
    u=u*u*(3-2*u);
    float m=dot(floor(p),float3(1,57,113));
    float4 q=m+float4(0,57,113,170);
    float4 k=lerp(frac(sin(q)*17836.23),frac(sin(q+1)*17836.23),u.x);
    return lerp(lerp(k.x,k.y,u.y),lerp(k.z,k.w,u.y),u.z);
   }
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial) float4 _BaseColor;float _Outline;float _Contour;float _DirectionalShade;float4 _SolidTint; CBUFFER_END
   struct A{float4 p:POSITION;float3 n:NORMAL;float4 c:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float4 c:COLOR;};
   V Vert(A a){UNITY_SETUP_INSTANCE_ID(a);V o;o.w=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(a.n);o.c=a.c;return o;}
   half4 Frag(V i):SV_Target{
    float3 n=normalize(i.n),eye=normalize(_WorldSpaceCameraPos-i.w);
    float band=lerp(1,lerp(.96,1,smoothstep(-.45,.55,dot(n,GetMainLight().direction))),_Contour);
    float light=dot(n,GetMainLight().direction);
    float characterShade=lerp(.70,.88,smoothstep(-.34,.10,light));
    characterShade=lerp(characterShade,1.04,smoothstep(.17,.68,light));
    band=lerp(band,characterShade,_DirectionalShade);
    float3 c=lerp(i.c.rgb*_BaseColor.rgb,_SolidTint.rgb,_SolidTint.a)*band;
    float ink=1-smoothstep(.010,.038,abs(dot(n,eye)));c=lerp(c,float3(.065,.065,.055),ink*.52*_Contour);
    #ifndef UNITY_COLORSPACE_GAMMA
    c=SRGBToLinear(c);
    #endif
    if(_RiverStone28>.5)
    {
     float3 u=i.w+float3(.18,.53,.22);
     float patches=Mineral(u*3.73);
     float grain=Mineral(u*35.3);
     float flecks=Mineral(u*112.5);
     float moss=smoothstep(.49,.72,.60*patches+.26*grain+.14*flecks)*saturate(n.y+.36);
     float vein=1-smoothstep(.012,.06,abs(Mineral(u*float3(2.9,11.3,3.1))+.14*grain-.49));
     c*=.48+.42*patches+.45*grain+.37*flecks;
     c=lerp(c+vein*.046,float3(.071,.118,.028)*(.36+grain+flecks*.46),moss);
     c*=.62+.48*saturate(dot(n,normalize(float3(.31,.81,.56))));
    }
    return half4(WaterLight28(c,i.w),1);
   }
   ENDHLSL
  }
  Pass{
   Name "Yunmi depth" Tags{"LightMode"="DepthOnly"} Cull Off ZWrite On ColorMask 0
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A{float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};struct V{float4 p:SV_POSITION;};
   V Vert(A a){UNITY_SETUP_INSTANCE_ID(a);V o;o.p=TransformObjectToHClip(a.p.xyz);return o;}
   half4 Frag(V i):SV_Target{return 0;}
   ENDHLSL
  }
 }
}
