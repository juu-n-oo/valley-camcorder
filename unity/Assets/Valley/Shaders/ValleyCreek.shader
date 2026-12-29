Shader "Valley/Creek Granite"
{
 Properties
 {
    _Granite("River granite",2D)="white"{}
    _GraniteSurface("Granite XY AO roughness",2D)="white"{}
    _Shingle("Shingle",2D)="white"{}
    _ShingleSurface("Shingle XY AO roughness",2D)="white"{}
    [HideInInspector] _RiverStone28("Reach",Float)=1
 }
 SubShader
 {
    Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
    Pass
    {
        Name "Creek"
        Tags{"LightMode"="UniversalForward"}
        Cull Off ZWrite On
        HLSLPROGRAM
        #pragma target 3.5
        #pragma vertex Vert
        #pragma fragment Frag
        #pragma multi_compile_fog
        #pragma multi_compile_instancing
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Immersion28.hlsl"
        #include "../Resources/ValleyEffects/SummerClouds.hlsl"
        TEXTURE2D(_Granite); SAMPLER(sampler_Granite);
        TEXTURE2D(_GraniteSurface); SAMPLER(sampler_GraniteSurface);
        TEXTURE2D(_Shingle); SAMPLER(sampler_Shingle);
        TEXTURE2D(_ShingleSurface); SAMPLER(sampler_ShingleSurface);
        float4 _HwayangWeather;
        float _SkyClock;
        CBUFFER_START(UnityPerMaterial)
            float _RiverStone28;
        CBUFFER_END
        struct Input {
            float4 p:POSITION;float3 n:NORMAL;half3 tone:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Vary {
            float4 p:SV_POSITION;
            float3 ws:TEXCOORD0;
            half3 n:TEXCOORD1;
            half3 tone:COLOR;
            half fog:TEXCOORD2;
            float above:TEXCOORD3;
        };
        Vary Vert(Input i)
        {
            UNITY_SETUP_INSTANCE_ID(i);
            Vary o;
            o.ws=TransformObjectToWorld(i.p.xyz);
            o.p=TransformWorldToHClip(o.ws);
            o.n=TransformObjectToWorldNormal(i.n);
            o.tone=i.tone;
            o.fog=ComputeFogFactor(o.p.z);
            // Two reaches and three cascades use different authored datums.
            float water=o.ws.z>300?-1.358:.022;
            o.above=o.ws.y-water;
            if(_RiverStone28>1.5){
                float dz=max(0,14-i.p.z);
                water=_RiverStone28>5.5?.014*dz*dz+.16:_RiverStone28>3.5?0:-1.38*saturate((i.p.z-.1985617*i.p.x)/2.8);
                o.above=i.p.y-water;
            }
            return o;
        }
        // The three projection frames are world aligned. Project the summed
        // surface gradient back onto the tangent plane; no seams at axis ties.
        half4 Frag(Vary i):SV_Target
        {
            float3 p=i.ws;
            half3 n=normalize(i.n);
            half3 rgb,push;
            half2 surface;
            bool shingle=_RiverStone28>1.1 && _RiverStone28<1.4;
            [branch] if(shingle){
                float2 q=(p.xz+float2(.35,-.26)*p.y)/2.90;
                half4 a=SAMPLE_TEXTURE2D(_ShingleSurface,sampler_ShingleSurface,q);
                rgb=SAMPLE_TEXTURE2D(_Shingle,sampler_Shingle,q).rgb;
                push=half3(a.x-.5,0,a.y-.5)*1.32;
                surface=a.zw;
            }else{
                float3 q=p/3;
                float2 x=q.zy+float2(.193,.46),y=q.xz,z=q.xy+float2(.668,.74);
                half3 weights=n*n;
                weights*=weights;
                weights/=max(.01,weights.x+weights.y+weights.z);
                half4 a=SAMPLE_TEXTURE2D(_GraniteSurface,sampler_GraniteSurface,x);
                half4 b=SAMPLE_TEXTURE2D(_GraniteSurface,sampler_GraniteSurface,y);
                half4 c=SAMPLE_TEXTURE2D(_GraniteSurface,sampler_GraniteSurface,z);
                rgb=weights.x*SAMPLE_TEXTURE2D(_Granite,sampler_Granite,x).rgb
                   +weights.y*SAMPLE_TEXTURE2D(_Granite,sampler_Granite,y).rgb
                   +weights.z*SAMPLE_TEXTURE2D(_Granite,sampler_Granite,z).rgb;
                surface=a.zw*weights.x+b.zw*weights.y+c.zw*weights.z;
                push=half3(0,a.y-.5,a.x-.5)*weights.x
                    +half3(b.x-.5,0,b.y-.5)*weights.y
                    +half3(c.x-.5,c.y-.5,0)*weights.z;
                push*=2.26;
            }
            half3 normal=normalize(n+push-n*dot(n,push));
            half luma=dot(rgb,half3(.24,.68,.08));
            // Only fracture recesses hold the dark, wet deposit. The tops
            // bleach in sunlight as in the Hwayang bank footage.
            half dry=smoothstep(-.052,.31,i.above-_HwayangWeather.y+.34*(surface.x-.81)+.15*(luma-.27));
            // The dry waterline and the transient film from rain are independent.
            half damp=saturate(_HwayangWeather.x)*saturate(.45+.48*n.y-.24*surface.x);
            dry*=1-damp;
            half wet=1-dry;
            half ao=lerp(.19,1,surface.x);
            rgb=lerp(luma.xxx,rgb,shingle?.87:.67);
            rgb*=clamp(i.tone*1.83,.37,1.38)*(shingle?1.06:1.25);
            rgb*=lerp(half3(.49,.53,.54),half3(1.03,1,.96),dry);
            Light sun=GetMainLight(TransformWorldToShadowCoord(p));
            half ndl=saturate(dot(normal,sun.direction));
            half3 sky=lerp(half3(.29,.23,.19),half3(.63,.71,.8),saturate(n.y*.55+.51));
            half3 ambient=lerp(sky,clamp(SampleSH(normal),.055,1.08),.58);
            half3 incoming=sun.color*sun.shadowAttenuation;
            rgb*=ao*ambient+(.035+ndl*.43)*incoming*lerp(ao,1,.56);
            float3 v=SafeNormalize(_WorldSpaceCameraPos-p);
            half nh=saturate(dot(normal,SafeNormalize(v+sun.direction)));
            half rough=max(.14,surface.y*(1-.62*wet));
            // Widen highlights when a pixel integrates different facet normals.
            float3 slopeX=ddx(normal),slopeY=ddy(normal);
            float variance=min(.11,.14*(dot(slopeX,slopeX)+dot(slopeY,slopeY)));
            float exponent=lerp(146,9,rough);
            float keep=rcp(1+variance*exponent);
            float power=exponent*keep;
            half edge=1-saturate(dot(normal,v));
            half fresnel=.035+.27*Pow4(edge);
            half exposed=smoothstep(-.072,.067,i.above-_HwayangWeather.y);
            rgb+=incoming*(ndl*ao*fresnel)*pow(nh,power)*keep*(.41+1.88*wet)*lerp(.18,1.,exposed);
            rgb+=sky*(.22*wet*fresnel*ao);
            half haze=smoothstep(36,148,_WorldSpaceCameraPos.y-p.y)*_HwayangWeather.w;
            rgb=lerp(rgb,unity_FogColor.rgb,.24*haze);
            return half4(ValleyCloudLight(WaterLight28(MixFog(rgb,i.fog),p),p,_HwayangWeather,_SkyClock),1);
        }
        ENDHLSL
    }
    UsePass "Valley/Yunmi Ink/Yunmi depth"
    Pass
    {
        Name "Creek shadow"
        Tags{"LightMode"="ShadowCaster"}
        ColorMask 0 ZWrite On Cull Off
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #pragma multi_compile_instancing
        #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        float3 _LightDirection;
        float3 _LightPosition;
        struct Input{float4 p:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
        float4 Vert(Input i):SV_POSITION
        {
            UNITY_SETUP_INSTANCE_ID(i);
            float3 p=TransformObjectToWorld(i.p.xyz),n=TransformObjectToWorldNormal(i.n);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction=normalize(_LightPosition-p);
            #else
                float3 direction=_LightDirection;
            #endif
            float4 clip=TransformWorldToHClip(ApplyShadowBias(p,n,direction));
            return ApplyShadowClamping(clip);
        }
        half4 Frag():SV_Target{return 0;}
        ENDHLSL
    }
 }
}
