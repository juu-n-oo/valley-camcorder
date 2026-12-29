Shader "Valley/Review/Human Diagnostics"
{
 Properties {
   _BaseMap("Source",2D)="white"{}
   _BaseColor("Base",Color)=(1,1,1,1)
   _Tint("Tint",Color)=(1,1,1,1)
   _SolidTint("Surface",Vector)=(1,1,1,0)
   _ClothPivot("Garment height",Vector)=(0,0,0,0)
   _Channel("Pass",Float)=0
   _Paint("Material",Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
   struct A {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 c:COLOR;float3 anchor:TEXCOORD3;};
   struct V {float4 p:SV_POSITION;float3 n:TEXCOORD0;float2 uv:TEXCOORD1;half4 c:COLOR;float3 world:TEXCOORD2;float3 anchor:TEXCOORD3;};
   float _Channel,_Paint;
   half4 _BaseColor,_Tint,_SolidTint;
   #include "../Shaders/FieldFinish.hlsl"
   float4 _FaceResponse,_ClothPivot;
   sampler2D _BaseMap;
   V vert(A a){
    V o;
    o.p=TransformObjectToHClip(a.p.xyz);
    o.n=TransformObjectToWorldNormal(a.n);
    o.world=TransformObjectToWorld(a.p.xyz);
    o.uv=a.uv;o.c=a.c;
    o.anchor=_ClothPivot.y>0?SchoolAnchor(a.p.xyz,_ClothPivot.xy):a.anchor;
    return o;
   }
   half4 frag(V i):SV_Target{
    float3 n=SafeNormalize(i.n);
    if(_Channel==1)return half4(.03,.98,.72,1);
    if(_Channel==2)return half4(n*.5+.5,1);
    if(_Channel==3){
     half3 paint=_BaseColor.rgb*tex2D(_BaseMap,i.uv).rgb;
     if(_Paint==1)paint=i.c.r>.6&&i.c.g<.05&&i.c.b>.6?_Tint.rgb:SRGBToLinear(i.c.rgb);
     if(_Paint==2)paint=SRGBToLinear(lerp(_BaseColor.rgb*i.c.rgb,_SolidTint.rgb,_SolidTint.a));
     return half4(paint,1);
    }
    if(_Channel==4){
     float w=saturate(i.c.r);
     return half4(w,1-abs(w*2-1),1-w,1);
    }
    float3 local=TransformWorldToObject(i.world);
    bool bound=i.anchor.x>2&&_FieldType.x<1.5;
    float2 q=bound?i.anchor.xy-float2(3,0):local.xy+local.z*float2(.63,-.84);
    float3 bands=FieldBands(i.world,FieldNoise(q*192),bound?max(0,i.anchor.z):-1);
    float wet=_Paint==3?_FaceResponse.y:bands.x;
    if(_Channel==9){
     float dust=saturate(bands.y),mud=saturate(bands.z);
     if(_Paint==3){dust=_FaceResponse.z;mud=0;}
     return half4(dust+.37*mud,.37*dust,.06+.92*mud,1);
    }
    if(_Channel==5){
     float width=sqrt(2/(2+lerp(18,74,wet)));
     return half4(width,width,width,1);
    }
    if(_Channel==6)return half4(max(0,SampleSH(n)),1);
    if(_Channel==7){
     float r=saturate(.39+.61*dot(GetMainLight().direction,n));
     return half4(r,r,r,1);
    }
    return half4(.03,.12+.57*wet,.13+.87*wet,1);
   }
   ENDHLSL
  }
 }
}
