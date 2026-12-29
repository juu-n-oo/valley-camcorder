Shader "Valley/Parked finish"
{
    Properties { 
        _Enamel("Paint",Vector)=(.6,.7,.8,.5)
        _Cracks("Damage",Vector)=(0,0,.4,0)
        _DentA("First crease",Vector)=(0,0,0,0)
        _DentB("Second crease",Vector)=(0,0,0,0)
        _Pock("Chip",Vector)=(0,0,0,0)
     }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "../../Shaders/LotPaint.hlsl"
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Drive
            #pragma fragment CarFinish
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_instancing
            
            #include "../../Shaders/LotSurfacing.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual Cull Off ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Dark
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            float4 Cast(LotApp v,out float2 chip:TEXCOORD0):SV_POSITION{
                UNITY_SETUP_INSTANCE_ID(v);
                float b,c;float3 p=LotWarp(v,b,c);chip=float2(v.tag.y,b);
                float3 n=TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir=normalize(_LightPosition-p);
                #else
                    float3 dir=_LightDirection;
                #endif
                n=dot(n,dir)<0?-n:n;
                float4 pos=TransformWorldToHClip(ApplyShadowBias(p,n,dir));
                #if UNITY_REVERSED_Z
                    pos.z=min(pos.z,pos.w*UNITY_NEAR_CLIP_VALUE);
                #else
                    pos.z=max(pos.z,pos.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return pos;
            }
            half4 Dark(float2 chip:TEXCOORD0):SV_Target{LotCut(chip.x,chip.y);return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On Cull Off ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Depth
            #pragma fragment Shade
            #pragma multi_compile_instancing
            float4 Depth(LotApp v,out float2 chip:TEXCOORD0):SV_POSITION{
                UNITY_SETUP_INSTANCE_ID(v);
                float b,c;float3 p=LotWarp(v,b,c);chip=float2(v.tag.y,b);return TransformWorldToHClip(p);
            }
            half4 Shade(float4 p:SV_POSITION,float2 chip:TEXCOORD0):SV_Target{LotCut(chip.x,chip.y);return p.z;}
            ENDHLSL
        }
    }
}
