Shader "Valley/Neighbouring district"
{
    Properties
    {
        [HideInInspector] _BaseColor("Base", Color)=(1,1,1,1)
        [HideInInspector] _BaseMap("Albedo", 2D)="white"{}
        [HideInInspector] _Hinterland("Land cover", 2D)="white"{}
        [HideInInspector] _Cull("Cull", Float)=2
        [HideInInspector] _ZWrite("Depth", Float)=1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Along
            #pragma fragment District
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../ValleyEffects/SummerClouds.hlsl"
            #include "../../Shaders/FieldFinish.hlsl"
            TEXTURE2D(_Hinterland);
            SAMPLER(sampler_Hinterland);
            float4 _HwayangWeather;
            float _SkyClock;
            struct Input {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 c:COLOR;};
            struct Vary {
                float4 clipPos:SV_POSITION;
                float3 p:TEXCOORD0;
                float2 uv:TEXCOORD1;
                half3 n:TEXCOORD2;
                half4 tone:TEXCOORD3;
                half3 indirect:TEXCOORD4;
            };
            Vary Along(Input i){
                Vary o;
                o.p=TransformObjectToWorld(i.p.xyz);
                o.clipPos=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(i.n);
                o.uv=i.uv;
                o.tone=half4(SRGBToLinear(i.c.rgb),ComputeFogFactor(o.clipPos.z));
                o.indirect=max(0,SampleSH(o.n))+.086;
                return o;
            }
            half4 District(Vary i):SV_Target{
                half3 n=normalize(i.n);
                half3 c=i.tone.rgb;
                float d=distance(_WorldSpaceCameraPos,i.p);
                float2 width=max(float2(.003,.003),fwidth(i.uv));
                half lit=0;
                UNITY_BRANCH if(i.uv.x< -10){
                    // Broad 4 m colour samples are independent of the lit ground
                    // polygons. Sector borders share the same U and V, including LODs.
                    float2 uv=float2(i.uv.x+32,i.uv.y);
                    float2 p=i.p.xz-float2(1500,300);
                    float seam=max(max(-610-p.x,p.x-590),max(-392-p.y,p.y-598));
                    float reach=max(abs(p.x),abs(p.y-128));
                    float amount=smoothstep(7,92,seam)*(1-smoothstep(3150,4000,reach));
                    half3 plot=SAMPLE_TEXTURE2D(_Hinterland,sampler_Hinterland,uv).rgb;
                    c=lerp(c,plot,amount);
                    c*=1-.16*saturate(_HwayangWeather.x)*saturate(n.y);
                }else if(i.uv.x>2){
                    // Bay counts come from the real size of each facade.
                    // Integrate repeated frames into the glass at long range.
                    float2 uv=frac(i.uv);
                    float2 extent=abs(uv-float2(.5,.565));
                    float2 lo=float2(.413,.326);
                    float2 glazed=1-smoothstep(lo-width*.6,lo+width*.6,extent);
                    float frame=max(.0,1-smoothstep(.012,.024+width.x*.6,extent.x));
                    float clear=1-smoothstep(.1,.56,max(width.x,width.y));
                    float pane=lerp(.483,glazed.x*glazed.y*(1-frame*clear*.9),clear);
                    float curtain=GrainHash(floor(i.uv)+floor(i.p.xz/96))*clear+.49*(1-clear);
                    half facing=saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.p)));
                    half3 glass=lerp(half3(.048,.094,.099),half3(.228,.278,.265),curtain);
                    glass+=half3(.074,.151,.19)*(1-facing);
                    c=lerp(c*(1-.16*clear*smoothstep(.79,1,uv.y)),glass,pane);
                    lit=pane*(.15+.26*(1-facing));
                }else{
                    // Break up broad earth colours in exactly the same world
                    // coordinates used for the slopes on either side of the map.
                    half leaf=saturate(6*(c.g-max(c.r,c.b)));
                    float v=FieldNoise(i.p.xz*.085)-.5;
                    c*=1+v*lerp(.10,.3,leaf);
                    c*=1-.16*saturate(_HwayangWeather.x)*saturate(n.y);
                }
                Light light=GetMainLight(TransformWorldToShadowCoord(i.p));
                half3 diffuse=light.color*(saturate(dot(n,light.direction))*light.shadowAttenuation*.31831);
                half3 color=c*(i.indirect+diffuse+lit);
                color=lerp(color,half3(.38,.485,.565),smoothstep(65,560,d)*.22);
                half3 shade=FieldFinish(color,i.p,n);
                half3 finish=MixFog(shade,i.tone.a);
                #if defined(FOG_EXP) || defined(FOG_EXP2) || defined(FOG_LINEAR)
                    // Keep the original near haze and all storm visibility. On clear
                    // days, fade distant ranges with their line-of-sight distance,
                    // independently of the perspective camera's far plane.
                    float air=1-exp2(-.000175*max(0,d-155));
                    float nearHaze=.125*(1-exp2(-d*.006));
                    float haze=lerp(nearHaze,1,air);
                    half3 hills=lerp(shade,unity_FogColor.rgb,haze);
                    finish=lerp(finish,hills,smoothstep(210,515,d)*(1-saturate(_HwayangWeather.w)));
                #endif
                return half4(ValleyCloudLight(finish,i.p,_HwayangWeather,_SkyClock),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
}
