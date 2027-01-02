Shader "Valley/Estate trees and hedges"
{
    Properties {
        _BaseColor("Tint",Color)=(1,1,1,1)
        [HideInInspector] _RidgeAtmosphere("Mountain vegetation",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _RidgeAtmosphere;
        CBUFFER_END
        #include "../../Shaders/FoliageBlast.hlsl"
        float4 _HwayangWeather;
        float _SkyClock;
        struct A {
            float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; half4 c:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        // Keep stems fixed at ground level. Secondary motion only affects
        // blade tips. The same gust moves a branch and its cast shadow.
        float3 flex(A v){
            float3 p=TransformObjectToWorld(v.p.xyz);
            float3 root=TransformObjectToWorld(float3(0,0,0));
            float wave=dot(root.xz,float2(.23,.16));
            float t=_Time.y;
            float wet=saturate(_HwayangWeather.x);
            float pressure=(.72+.28*sin(t*.92+wave*.61))*(1+wet*1.56);
            float stiff=smoothstep(1.36,9.87,v.p.y);
            float gust=sin(t*1.88+wave)*.091+sin(t*1.05+wave*.29)*.062;
            float flutterWeight=v.uv.x>1.5?saturate(v.uv.y)*(.005+.022*saturate(v.p.y*1.7)):0;
            // The azalea lobes flex at the lip but stay anchored to the shoot.
            if(v.uv.x>12)flutterWeight*=.115;
            float flutter=sin(t*5.6+p.x*3.23-p.z*2.42+p.y*2.75)*flutterWeight;
            [branch] if(_ValleyBlastCount>0 && v.p.y>.025){
                float baseFlex=FoliageBend(p.y-root.y);
                float hedge=smoothstep(.07,1.55,v.p.y)*.064;
                p+=FoliageBlast(p,root.xz,baseFlex+hedge,flutterWeight*2.45);
            }
            float bend=(stiff*gust+flutter)*pressure;
            return p+float3(.85*bend,flutter*.52,-.472*bend);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_instancing
            #include "../../Shaders/FieldFinish.hlsl"
            #include "../../Shaders/ValleyRangeFog.hlsl"
            #include "../../Shaders/Immersion28.hlsl"
            #include "../ValleyEffects/SummerClouds.hlsl"
            #include "../../Shaders/FieldMatter.hlsl"
            struct V {
                float4 clipPos:SV_POSITION;
                float3 p:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 pigment:TEXCOORD2;
                float4 leaf:TEXCOORD3;
            };
            V Vert(A v){
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                o.p=flex(v);
                o.clipPos=TransformWorldToHClip(o.p);
                o.normal=TransformObjectToWorldNormal(v.n);
                float type=floor(v.uv.x*.5+.01);
                o.leaf=float4(v.uv.x-type*2,v.uv.y,type,v.p.y);
                if(type<.5)o.leaf.z=.45*frac(dot(TransformObjectToWorld(float3(0,0,0)).xz,float2(.274,.861)));
                o.pigment=half4(SRGBToLinear(v.c.rgb)*_BaseColor.rgb,ComputeFogFactor(o.clipPos.z));
                return o;
            }
            half4 Frag(V i, FRONT_FACE_TYPE f:FRONT_FACE_SEMANTIC):SV_Target{
                float3 p=i.p;
                FieldFootprint pixel=FieldPixel(p);
                half3 n=normalize(i.normal)*IS_FRONT_VFACE(f,1,-1);
                half3 v=GetWorldSpaceNormalizeViewDir(p);
                half3 c=i.pigment.rgb;
                float2 uv=i.leaf.xy;
                half wet=saturate(_HwayangWeather.x);
                half ambient=.87;
                half spec=.032;
                float grain;
                Light light=GetMainLight(TransformWorldToShadowCoord(p));
                half nl=dot(n,light.direction);
                half through=0;
                if(i.leaf.z<.5){
                    float2 rings=uv*float2(17,1.81);
                    float split=CloudNoise(rings)+.314*CloudNoise(rings*4.82);
                    float grooves=1-abs(.5-frac(rings.x+split*1.26))*2;
                    float local=1-smoothstep(.07,.59,fwidth(rings.x));
                    grain=lerp(1,.645+.567*split+.166*grooves,local);
                    c*=grain*lerp(.584,1.,smoothstep(-.04,.62,i.leaf.w));
                    c=lerp(c,half3(.16,.196,.063),.26*step(.82,split)*local);
                    c*=1-.224*wet;
                    ambient=.67;
                    half reach=FieldReach(p,36);
                    UNITY_BRANCH if(reach>.001){
                        half finish=.17;
                        FieldBark(pixel,p,i.leaf.z/.45,wet,reach,n,c,ambient,finish);
                        nl=dot(n,light.direction);
                        spec=.018+.064*finish;
                    }
                }else if(i.leaf.z>5.5){
                    half rim=smoothstep(.31,.98,uv.y);
                    half throat=1-rim;
                    half spots=throat*smoothstep(.64,.98,cos(30.0*uv.x+2.7*uv.y));
                    c*=lerp(half3(.81,.51,.74),half3(1.13,1.022,1.018),rim)*(1-.165*wet-.124*spots);
                    ambient=lerp(.739,.956,rim);
                    through=saturate(.144-.57*nl)*(.245+.167*rim);
                    spec=.033+.096*wet;
                }else{
                    float s=abs(uv.x-.5);
                    float widthAA=max(fwidth(uv.x),.001);
                    float veins=abs(.5-frac(uv.y*7.17-s*2.32))*2;
                    float rib=1-smoothstep(.008,.022+widthAA,s);
                    float pattern=(rib*.24+.094*smoothstep(.8,.98,veins))*saturate(.04/widthAA);
                    half lift=lerp(.836,1.07,uv.y);
                    c*=lift*(1+pattern)*(1-wet*.116);
                    ambient=lerp(.46,.9,saturate(i.leaf.w*(i.leaf.z>3.5?1.53:.195)));
                    // Different thickness at the blade edge, midrib and core.
                    half rim=smoothstep(.21,.47,s);
                    half tissue=saturate(.77+.24*rim-.255*pattern+.089*uv.y);
                    half interLeaf=saturate(dot(-light.direction,v));
                    half back=saturate(.23-.825*nl);
                    through=(back*.348+.164*interLeaf*interLeaf*interLeaf*interLeaf)*tissue;
                    c*=lerp(half3(.93,.975,.86),half3(1.083,1.061,.993),tissue);
                    spec=.044+.066*wet;
                }
                half3 indirect=(max(0,SampleSH(n))+.095)*ambient;
                half3 direct=light.color*light.shadowAttenuation*light.distanceAttenuation;
                half facing=saturate(nl*.854+.146);
                half sheen=pow(saturate(dot(SafeNormalize(v+light.direction),n)),lerp(15,49,wet));
                half3 color=c*(indirect+direct*(facing+half3(.968,1,.668)*through));
                color+=sheen*spec*direct*facing;
                #if defined(_ADDITIONAL_LIGHTS)
                    uint total=GetAdditionalLightsCount();
                    for(uint k=0;k<min(total,4u);k++){
                        Light l=GetAdditionalLight(k,p);
                        color+=c*l.color*l.distanceAttenuation*saturate(dot(n,l.direction)*.78+.22);
                    }
                #endif
                color=lerp(color,half3(.38,.485,.565),smoothstep(65,560,distance(p,_WorldSpaceCameraPos))*.22);
                half3 baseShade=FieldFinish(color,p,n);
                half3 coat=_RidgeAtmosphere>.5?
                    ValleyRangeFog(baseShade,i.pigment.a,distance(p,_WorldSpaceCameraPos),_HwayangWeather.w,true):
                    MixFog(baseShade,i.pigment.a);
                half3 shaded=WaterLight28(coat,p);
                return half4(ValleyCloudLight(shaded,p,_HwayangWeather,_SkyClock),1);
            }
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
            float4 Cast(A v):SV_POSITION{
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p=flex(v);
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
            half4 Dark():SV_Target{return 0;}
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
            float4 Depth(A v):SV_POSITION{
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformWorldToHClip(flex(v));
            }
            half4 Shade(float4 p:SV_POSITION):SV_Target{return p.z;}
            ENDHLSL
        }
    }
}
