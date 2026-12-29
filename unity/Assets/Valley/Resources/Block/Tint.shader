Shader "Valley/Parked glass"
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
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "../../Shaders/LotPaint.hlsl"
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Drive
            #pragma fragment CarFinish
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_instancing
            #define VISIBLE_CABIN 1
            #include "../../Shaders/LotSurfacing.hlsl"
            ENDHLSL
        }
    }
}
