// Upper & Lower car park. Packed material index, then independent damage
// zone in uv0. Colour and damage are instanced, including in shadow passes.
#ifndef VALLEY_VARNISH
#define VALLEY_VARNISH
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

UNITY_INSTANCING_BUFFER_START(Parked)
    UNITY_DEFINE_INSTANCED_PROP(float4, _Enamel)
    UNITY_DEFINE_INSTANCED_PROP(float4, _Cracks)
    UNITY_DEFINE_INSTANCED_PROP(float4, _DentA)
    UNITY_DEFINE_INSTANCED_PROP(float4, _DentB)
    UNITY_DEFINE_INSTANCED_PROP(float4, _Pock)
UNITY_INSTANCING_BUFFER_END(Parked)
#define CAR_PROP(n) UNITY_ACCESS_INSTANCED_PROP(Parked,n)

float4 _HwayangWeather;
float _SkyClock;
float _LotWindow;

struct LotApp {
    float4 p:POSITION;
    half3 n:NORMAL;
    float2 tag:TEXCOORD0;
    half4 pigment:COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

float LotBits(float state, float n){
    return fmod(floor(state*exp2(-n)+.0001),2);
}
float LotDepress(float4 dent, float3 p){
    float3 delta=p-dent.xyz;
    float r2=dot(delta,delta);
    return dent.w*saturate(1-r2/(.093+.279*dent.w));
}
float3 LotWarp(LotApp i,out float broken,out float crack){
    float3 local=i.p.xyz;
    float4 state=CAR_PROP(_Cracks);
    float zone=round(i.tag.y);
    broken=LotBits(state.x,zone);
    crack=LotBits(state.y,zone);
    if(zone>=11){
        // Flatten the bottom of a punctured tyre without burying its hub.
        local.y=lerp(local.y,max(.004,local.y-.073*saturate(1-local.y*2.58)),broken);
        local.x*=1+broken*.011*saturate(1-local.y*6);
    }else if(zone<.5 && i.tag.x<3.5){
        float d=max(LotDepress(CAR_PROP(_DentA),local),LotDepress(CAR_PROP(_DentB),local));
        local-=SafeNormalize(float3(local.x,local.y*.51,local.z*.67))*d*.118;
    }
    return TransformObjectToWorld(local);
}
void LotCut(float zone,float broken){
    // The mirror, seal and reflector occupy the same zone.
    if(zone>0.5 && zone<6.5)clip(.5-broken);
}
#endif
