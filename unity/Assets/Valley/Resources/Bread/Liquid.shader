Shader "Valley/BreadLiquid" {
 Properties { _BaseMap("Paint",2D)="white"{} _Tilt("Slosh",Float)=0 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
 float _Tilt;
 struct V { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; float3 model:TEXCOORD1; float3 normal:TEXCOORD2; };
 V vert(float3 pos:POSITION,float2 uv:TEXCOORD0,float3 normal:NORMAL){
    V o; o.clip=TransformObjectToHClip(pos); o.uv=uv; o.model=pos; o.normal=TransformObjectToWorldNormal(normal);return o;
 }
 half4 frag(V i):SV_Target {
    half3 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
    float3 p=i.model;
    float level=.313+_Tilt*p.x+.012*sin(20*p.x+_Time.y*5)*abs(_Tilt)*6;
    float h=level-p.y;
    if(p.y<.396&&p.y>.032&&paint.g<.14&&paint.b>paint.g*.86&&paint.r<.45){
        half3 juice=lerp(half3(.19,.018,.29),half3(.53,.085,.74),saturate(1-h*5));
        paint=lerp(paint*.72+half3(.03,.02,.05),juice,.62*smoothstep(-.003,.003,h));
        paint+=.32*exp(-abs(h)*280);
    }
    Light l=GetMainLight();
    half3 n=normalize(i.normal);
    return half4(paint*(max(.27,SampleSH(n))+l.color*saturate(dot(n,l.direction))),1);
 }
 ENDHLSL
 }
 }
}