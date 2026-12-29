Shader "Valley/Street enamel"
{
    Properties
    {
        _BaseColor("Fabric and steel",Color)=(1,1,1,1)
        _EmissionColor("Lens",Color)=(0,0,0,0)
        [HideInInspector] _Studio("Light tent",Float)=0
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
            Cull Back ZWrite On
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
            #include "../ValleyEffects/SummerClouds.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _EmissionColor;
                float _Studio;
                float4 _Paint[22];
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
                uint key=(uint)clamp(round(v.uv.x),0,21);
                float4 repl=_Paint[key];
                float brightness=max(v.c.r,max(v.c.g,v.c.b));
                float3 pigment=lerp(v.c.rgb,repl.rgb*saturate(brightness*repl.w*.76)/.76,step(.001,repl.w));
                o.pigment=half4(SRGBToLinear(saturate(pigment))*_BaseColor.rgb,ComputeFogFactor(o.clipPos.z));
                o.optical=float3(abs(v.uv.y),step(0,-v.uv.y),v.uv.x);
                return o;
            }
            half4 Frag(V i):SV_Target{
                half3 n=normalize(i.normal);
                float3 p=i.pos;
                half3 v=GetWorldSpaceNormalizeViewDir(p);
                half gloss=i.optical.x,metal=.64*i.optical.y;
                half3 c=i.pigment.rgb;
                half3 glow=_EmissionColor.rgb*(i.optical.z==20||gloss>.77?.62:0);
                float2 film=i.local.zy+i.local.x*float2(.61,.79);
                half rangeWeight=1-smoothstep(.7,4.7,distance(p,_WorldSpaceCameraPos));
                [branch] if(rangeWeight>0){
                    half speck=GrainHash(floor(film*541))-.5;
                    half vinyl=1-step(.48,gloss);
                    half grain=sin(film.x*1840)*sin(film.y*1920)*.04*vinyl;
                    half rub=(speck*(.042+vinyl*.086)+grain)*rangeWeight;
                    gloss=saturate(gloss-rub);
                    c*=1+rub;
                }
                // A fixed soft box, rim and floor return keep the selector readable at night.
                if(_Studio>.5){
                    half3 l=normalize(half3(-.46,.82,.51));
                    half3 fill=normalize(half3(.7,.4,-.3));
                    half key=saturate(dot(n,l));
                    half wrap=saturate(dot(n,fill));
                    half3 r=reflect(-v,n);
                    half src=pow(saturate(dot(l,r)),exp2(3+5*gloss));
                    half strip=pow(saturate(1-abs(r.y-.55)),17)*saturate(.6+r.z);
                    half rim=pow(saturate(1-dot(n,v)),3);
                    half3 lit=c*(.32+.72*key+.32*wrap+.08*n.y);
                    lit+=(src*.22+strip*.24+rim*.078)*gloss*(1+metal);
                    return half4(lit+glow,1);
                }
                InputData d=(InputData)0;
                d.positionWS=p;
                d.positionCS=i.clipPos;
                d.normalWS=n;
                d.viewDirectionWS=v;
                d.shadowCoord=TransformWorldToShadowCoord(p);
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clipPos);
                d.bakedGI=max(0,SampleSH(n))+lerp(half3(.072,.054,.042),half3(.078,.098,.135),saturate(n.y*.5+.5));
                d.shadowMask=1;
                SurfaceData s=(SurfaceData)0;
                s.albedo=c;
                s.normalTS=half3(0,0,1);
                s.occlusion=1;
                s.metallic=metal;
                half polish=lerp(gloss,.9,saturate(_HwayangWeather.x)*saturate(n.y+.15)*.41);
                float3 dx=ddx(n),dy=ddy(n);
                s.smoothness=1-sqrt(saturate((1-polish)*(1-polish)+min(.13,.17*(dot(dx,dx)+dot(dy,dy)))));
                s.alpha=1;
                s.emission=glow;
                half3 color=UniversalFragmentPBR(d,s).rgb;
                half3 surface=WaterLight28(MixFog(FieldFinish(color,p,n),i.pigment.a),p);
                return half4(ValleyCloudLight(surface,p,_HwayangWeather,_SkyClock),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
}
