Shader "Valley/Field Finish" {
Properties {
    [MainTexture] _BaseMap("Paint",2D)="white"{}
    [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
    _Metallic("Metal",Range(0,1))=0
    _Smoothness("Gloss",Range(0,1))=.45
}
SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
    Tags {"LightMode"="UniversalForward"}
    HLSLPROGRAM
    #pragma vertex Vert
    #pragma fragment Frag
    #pragma multi_compile_fog
    #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "../Shaders/FieldFinish.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    float4 _BaseMap_ST,_BaseColor;
    float _Smoothness,_Metallic;
    struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 n:TEXCOORD1;float3 w:TEXCOORD2;float fog:TEXCOORD3;};
    V Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0){
        V o;o.pos=TransformObjectToHClip(p);o.w=TransformObjectToWorld(p);
        o.uv=TRANSFORM_TEX(uv,_BaseMap);o.n=TransformObjectToWorldNormal(n);
        o.fog=ComputeFogFactor(o.pos.z);return o;
    }
    half4 Frag(V i):SV_Target{
        float3 n=normalize(i.n);
        Light l=GetMainLight(TransformWorldToShadowCoord(i.w));
        float3 v=GetWorldSpaceNormalizeViewDir(i.w);
        half3 pigment=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
        half3 body=FieldFinish(pigment,i.w,n);
        float shine=pow(saturate(dot(n,normalize(v+l.direction))),lerp(12,98,_Smoothness));
        half3 fill=lerp(half3(.49,.438,.391),half3(.49,.544,.626),saturate(.5+n.y*.5));
        float nl=dot(n,l.direction);
        float facing=saturate(.18+.82*nl);
        float3 envelope=lerp(fill,.77+.24*facing+.06*n.y,l.shadowAttenuation);
        body*=envelope;
        // Materials can be created one simulation step before their first
        // field coating. Maintain a directional response on that frame too.
        if(_FieldType.x<.5)
            body=pigment*(fill*.83+.18*max(0,SampleSH(n))+l.color*facing*.51*l.shadowAttenuation);
        float grazing=pow(1-saturate(dot(n,v)),5);
        half3 reflected=SampleSH(reflect(-v,n));
        body+=max(0,reflected)*(.03+.24*grazing)*_Smoothness*(.34+.66*l.shadowAttenuation);
        body+=shine*l.color*l.shadowAttenuation*lerp(.05,.39,_Metallic)*_Smoothness;
        return half4(MixFog(body,i.fog),1);
    }
    ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 UsePass "Universal Render Pipeline/Lit/DepthNormals"
}
}
