Shader "Valley/Garage and access ramps"
{
    Properties
    {
        _BaseColor("Surface",Color)=(1,1,1,1)
        [HideInInspector] _BaseMap("Unused",2D)="white"{}
        [HideInInspector] _Cull("Cull",Float)=2
        [HideInInspector] _ZWrite("Depth",Float)=1
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Shaders/FieldFinish.hlsl"
            #include "../../Shaders/Immersion28.hlsl"
            #include "../../Shaders/GarageLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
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
                float group=floor(v.uv.x*.5+.01);
                o.optical=float3(v.uv.x-group*2,v.uv.y,group);
                o.pigment=half4(SRGBToLinear(v.c.rgb)*_BaseColor.rgb,ComputeFogFactor(o.clipPos.z));
                return o;
            }
            half4 Frag(V i,FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target{
                float3 p=i.pos;
                float3 n=SafeNormalize(i.normal)*IS_FRONT_VFACE(front,1,-1);
                float3 v=GetWorldSpaceNormalizeViewDir(p);
                float4 field=DeckData(p);
                float room=DeckShelter(p,field);
                float3 local=p-_DeckOrigin.xyz;
                float level=8+field.a*6;
                float h=local.y-level+3.84;
                float type=round(i.optical.z);
                float slab=smoothstep(.77,.96,n.y)*(1-smoothstep(.04,.22,h));
                float luma=lerp(1,field.r,slab);
                float2 uv=abs(n.y)>.65?local.xz:float2(abs(n.x)>abs(n.z)?local.z:local.x,local.y);
                float w=max(.0001,length(fwidth(uv)));
                float farFade=1-smoothstep(.015,.14,w);
                float grit=FieldNoise(uv*117)*(1-smoothstep(.002,.022,w));
                float mottling=.54*FieldNoise(uv*.63)+.31*FieldNoise(uv*3.71)+.15*FieldNoise(uv*19);
                float2 d=abs(frac(uv/4+.5)-.5)*4;
                float joints=(1-smoothstep(.005,.012+w,min(d.x,d.y)))*saturate(.05/w);
                float tread=abs(frac((local.x+3.04)*.1)-.5);
                float traffic=(1-smoothstep(.018,.053,abs(tread-.098)))*slab;
                half3 surface=i.pigment.rgb;
                float scuff=saturate(.25+FieldNoise(uv*float2(32,1.2))-.38);
                surface*=.869+.214*mottling+.038*grit-.21*joints*slab-.128*traffic*scuff;
                // Pigment 13 carries both tubes. No emissive parking lines.
                if(type==13)return half4(DeckFog(half3(2.08,2.34,2.4),p,i.pigment.a,room),1);
                float occlusion=lerp(.56,1,smoothstep(-.04,.21,h));
                occlusion=lerp(occlusion,1,slab);
                float sealed=slab*lerp(.75,1,scuff);
                float grooves=(mottling-.5)*.028+(grit-.5)*.005*farFade;
                float3 grainNormal=normalize(n+float3(grooves,0,grooves*.73)*slab);
                float rough=lerp(.153,.065,sealed)+.045*traffic;
                float shine=DeckLobe(local,grainNormal,v,rough,level);
                float glint=(.079+.031*step(5.5,type)+.207*sealed)*lerp(1,.22,joints*slab);
                half3 concrete=surface*DeckRoom(p,n,field)*occlusion+
                               half3(.948,.974,1)*glint*shine;
                Light source=GetMainLight(TransformWorldToShadowCoord(p));
                half3 key=source.color*source.shadowAttenuation;
                half3 outside=surface*(SampleSH(n)+.103+key*saturate(.17+.83*dot(n,source.direction)));
                half3 c=lerp(outside,concrete,room)*luma;
                #if defined(_ADDITIONAL_LIGHTS)
                uint total=GetAdditionalLightsCount();
                for(uint j=0;j<min(total,4u);++j){
                    Light lamp=GetAdditionalLight(j,p);
                    c+=surface*lamp.color*lamp.distanceAttenuation*saturate(dot(n,lamp.direction));
                }
                #endif
                c=DeckFog(c,p,i.pigment.a,room);
                return half4(c,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
}

