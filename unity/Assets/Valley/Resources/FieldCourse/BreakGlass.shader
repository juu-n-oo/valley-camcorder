Shader "Valley/Window cut faces"
{
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PaneVert
            #pragma fragment PaneColor
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct CutIn {
                float4 vertex:POSITION;
                float3 normal:NORMAL;
                half4 color:COLOR;
            };
            struct CutOut {
                float4 pos:SV_POSITION;
                float3 ws:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 pigment:COLOR0;
                half fog:TEXCOORD2;
            };
            CutOut PaneVert(CutIn v)
            {
                CutOut o;
                o.ws=TransformObjectToWorld(v.vertex.xyz);
                o.pos=TransformWorldToHClip(o.ws);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.pigment=v.color;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 PaneColor(CutOut i):SV_Target
            {
                half3 n=normalize(i.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(i.ws);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 r=reflect(-v,n);
                half edge=1-saturate(dot(v,n));
                half shimmer=edge*edge*edge;
                half3 sky=max(0,SampleSH(r));
                half3 face=max(0,SampleSH(n));
                half glint=pow(saturate(dot(r,sun.direction)),54);
                half3 fill=lerp(half3(.084,.168,.166),half3(.718,.91,1),smoothstep(-.22,.72,r.y));
                half3 color=(face+sky)*.56+fill*(.15+.41*shimmer);
                color*=lerp(half3(.769,.93,.908),half3(1,1,1),i.pigment.g);
                color+=sun.color*sun.shadowAttenuation*(glint*2.7+.165*abs(dot(sun.direction,n)));
                return half4(MixFog(color,i.fog),i.pigment.a*saturate(.417+.25*shimmer+.39*glint));
            }
            ENDHLSL
        }
    }
}
