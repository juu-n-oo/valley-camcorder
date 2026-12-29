Shader "Valley/Shop and guardhouse panes"
{
    Properties
    {
        [HideInInspector] _YardCut("Crack",Vector)=(0,0,0,0)
        _BaseColor("Surface",Color)=(1,1,1,1)
        [HideInInspector] _BaseMap("Unused",2D)="white"{}
        [HideInInspector] _Cull("Cull",Float)=2
        [HideInInspector] _ZWrite("Depth",Float)=1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Shaders/FieldFinish.hlsl"
            #include "../../Shaders/Immersion28.hlsl"
            #include "../ValleyEffects/SummerClouds.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _YardCut;
            CBUFFER_END
            float4 _HwayangWeather;
            float _SkyClock;
            struct A {
                float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; half4 c:COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V {
                float4 clipPos:SV_POSITION;
                float3 pos:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 pigment:TEXCOORD2;
                float3 local:TEXCOORD3;
                float3 optical:TEXCOORD4;
            };
            V Vert(A v){
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                o.pos=TransformObjectToWorld(v.p.xyz);
                o.clipPos=TransformWorldToHClip(o.pos);
                o.local=v.p.xyz;
                o.normal=TransformObjectToWorldNormal(v.n);
                o.optical=float3(length(TransformObjectToWorldDir(float3(1,0,0),false)),
                                 length(TransformObjectToWorldDir(float3(0,1,0),false)),0);
                o.pigment=half4(SRGBToLinear(v.c.rgb)*_BaseColor.rgb,ComputeFogFactor(o.clipPos.z));
                return o;
            }
            half4 Frag(V i):SV_Target{
                float3 eye=GetWorldSpaceNormalizeViewDir(i.pos);
                float3 n=SafeNormalize(i.normal);
                float2 local=i.local.xy;
                float2 delta=(local-_YardCut.xy)*i.optical.xy;
                float r=length(delta);
                float noise=FieldNoise(delta*46.3);
                float angle=atan2(delta.y,delta.x+.000001);
                float rays=abs(sin(7*angle+1.23*noise+sin(13*angle+.15)*.416));
                float ring=abs(sin((r+.018*noise)*83+sin(angle*3)*2.34));
                float damage=_YardCut.w;
                float etch=(1-smoothstep(.025,.11+min(.17,fwidth(rays)),rays));
                etch+=.74*(1-smoothstep(.062,.19+min(.18,fwidth(ring)),ring));
                float crack=saturate(etch*(1-smoothstep(.018,.062+.52*damage,r))+
                                     1-smoothstep(.006,.022,r))*step(.001,damage);
                // Fractured laminated pane stays in its gasket until the full
                // sheet releases. Geometry and collision are removed together.
                float frost=damage*saturate(.31-r)*2.77*noise;
                float fresnel=pow(1-saturate(abs(dot(n,eye))),4);
                float3 ray=reflect(-eye,n);
                float sky=smoothstep(-.34,.57,ray.y);
                half3 probe=GlossyEnvironmentReflection(ray,i.pos,.22,1,GetNormalizedScreenSpaceUV(i.clipPos));
                half3 reflected=probe*.55+lerp(half3(.081,.095,.075),half3(.31,.47,.558),sky);
                float drips=FieldNoise(local*float2(85,5))*(.31+.69*saturate(_HwayangWeather.x));
                float grime=smoothstep(.424,.499,max(abs(local.x),abs(local.y)))*.42+drips*.17;
                half3 tint=i.pigment.rgb*.32+reflected*(.647+.25*fresnel);
                float sun=pow(saturate(dot(ray,GetMainLight().direction)),164);
                tint+=GetMainLight().color*sun;
                float coat=saturate(.265+.48*fresnel+.13*grime+.54*crack+frost);
                tint=lerp(tint,half3(.667,.751,.772),saturate(.83*crack+.41*frost));
                return half4(MixFog(tint,i.pigment.a),coat);
            }
            ENDHLSL
        }
    }
}
