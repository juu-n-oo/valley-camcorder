Shader "Valley/Estate paving and verges"
{
    Properties
    {
        _BaseColor("Surface",Color)=(1,1,1,1)
        _BaseMap("Colour",2D)="white"{}
        _Micro("Grain",2D)="bump"{}
        _Channels("Occlusion and roughness",2D)="white"{}
        _Lanes("Contact, soil, curb and wheel wear",2D)="black"{}
        _Bed("Surface",Float)=91
        _InvTile("Scale",Float)=1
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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Micro); TEXTURE2D(_Channels);
            TEXTURE2D(_Lanes); SAMPLER(sampler_Lanes);
            CBUFFER_START(UnityPerMaterial)
                float _InvTile; float _Bed;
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
            half4 Frag(V i):SV_Target{
                half3 n=normalize(i.normal);
                float3 p=i.pos;
                half3 v=GetWorldSpaceNormalizeViewDir(p);
                float2 ground=i.local.xz;
                float2 uv=ground*_InvTile;
                float wash=saturate(_HwayangWeather.x);
                float dW=max(length(ddx(uv)),length(ddy(uv)));
                float contact=1-smoothstep(.014,.111,dW/(.54+.23*_ValleyQuality.x));
                float variation=CloudNoise(ground*.094);
                float shadow=CloudNoise(ground*.39+.44*variation);
                half3 surf=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                half3 tangentN=SAMPLE_TEXTURE2D(_Micro,sampler_BaseMap,uv).rgb*2-1;
                half2 aoR=SAMPLE_TEXTURE2D(_Channels,sampler_BaseMap,uv).rg;
                if (_Bed==91||_Bed==96) {
                    // A second, rotated sample breaks repetition in the natural aggregate only.
                    float2 pivot=float2(uv.y,-uv.x)*.839+.398;
                    half factor=smoothstep(.217,.832,variation)*.76;
                    surf=lerp(surf,SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,pivot).rgb,factor);
                    half3 relief=SAMPLE_TEXTURE2D(_Micro,sampler_BaseMap,pivot).rgb*2-1;
                    tangentN=lerp(tangentN,half3(-relief.y,relief.x,relief.z),factor);
                    aoR=lerp(aoR,SAMPLE_TEXTURE2D(_Channels,sampler_BaseMap,pivot).rg,factor);
                }
                half3 c=surf*i.pigment.rgb;
                half intensity=dot(c,half3(.215,.714,.071));
                c=lerp(c,intensity.xxx,_Bed==91?.46:_Bed==96?.0:.31);
                half3 glow=0;
                half metal=0,occlusion=lerp(1,aoR.x,.83);
                half gloss=saturate(1-aoR.y);
                half film=lerp(.76,1,smoothstep(.09,.42,variation*.59+shadow*.41));
                c*=film*(.9+.2*variation)*lerp(1,.68,wash);
                if(_Bed==91){
                    // Cool, bitumen-rich roadbed. A few patched bays age at a different rate.
                    float2 fragmentCells=ground*float2(.116,.089);
                    float2 pad=abs(frac(fragmentCells+.014*shadow)-.5);
                    half patchy=step(.89,CloudHash(floor(fragmentCells)))*(1-smoothstep(.31,.339,max(pad.x,pad.y)));
                    c*=half3(.964,.993,1.032)*(1-.23*patchy);
                    gloss=saturate(.26*gloss+.193+.095*patchy);
                }
                // Metre-space field from the same Blender lot as the vehicle
                // tyres and footings. It filters away over distance.
                half4 lane=SAMPLE_TEXTURE2D(_Lanes,sampler_Lanes,(ground+float2(240,106))/480.0);
                half shade=saturate(lane.r*(.88+.18*shadow));
                half dirt=saturate(lane.g*(.794+.58*shadow));
                half dross=saturate(lane.b*lerp(.56,1.09,variation+shadow*.19));
                half path=saturate(lane.a*(_Bed==91?1:.08));
                half drag=saturate(dross*.45+dirt*.66);
                half granular=CloudNoise(ground*9.223+tangentN.xy*.2);
                if(_Bed==96){
                    half leafBed=smoothstep(.13,.93,dirt*.92+granular*.41);
                    c=lerp(c,c*half3(1.06,.621,.468)+half3(.017,.009,.005),leafBed*.82);
                }else{
                    c=lerp(c,c*half3(.74,.791,.588),drag*lerp(.31,.92,shadow));
                    c*=1+(.29*granular-.083)*dross-.105*path;
                }
                c*=1-.497*shade;
                occlusion*=1-.56*shade;
                gloss=saturate(gloss+.166*path+.057*drag-.099*dross+wash*(.17*drag+.085*path));
                half strength=(.19+.673*contact)*(_Bed==96?1:.636)*(1-.258*path+.19*dross);
                n=normalize(n+half3(tangentN.x,0,tangentN.y)*strength);
                glow=c*half3(.057,.069,.081);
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
                s.occlusion=occlusion;
                s.metallic=metal;
                half polish=lerp(gloss,.9,saturate(_HwayangWeather.x)*saturate(n.y+.15)*.41);
                float3 dx=ddx(n),dy=ddy(n);
                s.smoothness=1-sqrt(saturate((1-polish)*(1-polish)+min(.13,.17*(dot(dx,dx)+dot(dy,dy)))));
                s.alpha=1;
                s.emission=glow;
                half3 color=UniversalFragmentPBR(d,s).rgb;
                color=lerp(color,half3(.38,.485,.565),smoothstep(85,580,distance(p,_WorldSpaceCameraPos))*.22);
                half3 surface=WaterLight28(MixFog(FieldFinish(color,p,n),i.pigment.a),p);
                return half4(ValleyCloudLight(surface,p,_HwayangWeather,_SkyClock),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
}
