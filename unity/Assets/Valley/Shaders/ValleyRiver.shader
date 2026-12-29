Shader "Valley/River"
{
    SubShader
    {
        Tags {"Queue"="Transparent-8" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            #include "../Resources/ValleyEffects/SummerClouds.hlsl"
            TEXTURE2D(_ValleyRiverFlow); SAMPLER(sampler_ValleyRiverFlow);
            float _ValleyWaterDetail;
            float4 _HwayangWeather;
            float _CurrentClock,_SkyClock;
            TEXTURE2D(_RiverBanks); SAMPLER(sampler_RiverBanks);
            float4 _ValleyRiverStations;
            float4 _ValleyDrop;
            float4 _ValleyDownstreamJoin;
            float4 _ValleyRipples[24];
            int _ValleyRippleCount;

            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                float bed:TEXCOORD1;
                half fog:TEXCOORD2;
                float coverage:TEXCOORD3;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS.y+=_HwayangWeather.y;
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.bed=v.uv.x;
                o.coverage=v.uv.y<.5?-1:v.uv.y-1;
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float Noise(float2 p)
            {
                float2 i=floor(p),v=frac(p);
                v=v*v*(3-2*v);
                float4 j=float4(0,1,57,58)+dot(i,float2(1,57));
                float4 h=frac(sin(j*2.263)*43758.5453123);
                return lerp(lerp(h.x,h.y,v.x),lerp(h.z,h.w,v.x),v.y);
            }
            float ViewDepth(float raw)
            {
                if(unity_OrthoParams.w<.5)return LinearEyeDepth(raw,_ZBufferParams);
                #if UNITY_REVERSED_Z
                    raw=1-raw;
                #endif
                return lerp(_ProjectionParams.y,_ProjectionParams.z,raw);
            }
            half4 Frag(Varyings input):SV_Target
            {
                float3 p=input.positionWS;
                float2 uv=GetNormalizedScreenSpaceUV(input.positionCS);
                float2 q=p.xz;
                float t=_Time.y+_CurrentClock;
                bool flood=input.coverage>3.5;
                float rise=_HwayangWeather.y;
                if(flood)clip(rise-input.bed);
                float depth=max(.005,rise-input.bed);
                float channel=smoothstep(.12,1.6,depth);
                // Deep pools move slowly while the discontinuous shoals break into ripples.
                float flow=lerp(1.23,.70,channel)*lerp(.87,1.19,Noise(q*.038));
                float2 direction=float2(0,1);
                if(_ValleyRiverStations.z>2)
                {
                    float station=saturate((-p.z-_ValleyRiverStations.x)/
                        (_ValleyRiverStations.y-_ValleyRiverStations.x));
                    station=(.5+station*(_ValleyRiverStations.z-1))/_ValleyRiverStations.z;
                    direction=normalize(SAMPLE_TEXTURE2D(_ValleyRiverFlow,sampler_ValleyRiverFlow,float2(station,.5)).rg*2-1);
                }
                if(input.coverage>1.5&&p.z>330)
                    direction=normalize(lerp(float2(.38,1),float2(1,.05),smoothstep(367,502,p.z)));
                float stationDrop=-p.z-(p.x-_ValleyDrop.x)*_ValleyDrop.y;
                float over=smoothstep(_ValleyDrop.z-.62,_ValleyDrop.z+.15,stationDrop)
                         *(1-smoothstep(_ValleyDrop.w,_ValleyDrop.w+.38,stationDrop));
                float scatter=Noise(q*.67);
                float current=flow*(1+over*2.1);
                float2 crossFlow=float2(direction.y,-direction.x);
                float2 moving=q-direction*t*.21*flow;
                moving+=crossFlow*(scatter-.5)*(.63+.7*over);
                float eddy=Noise(moving*.43);

                float2 stream=float2(dot(moving,float2(direction.y,-direction.x)),dot(moving,direction));
                stream+=float2(Noise(moving*.23+31),Noise(moving*.32-19))*2.8;
                float main=Noise(stream*float2(.74,2.6))*2-1;
                float shortWave=Noise(stream*float2(2.4,4.7)+float2(t*.26,main))*2-1;
                float chop=Noise(stream*float2(4.8,8.1)+float2(eddy,t*.37))*2-1;
                float2 wake=0;
                float waterRings=0, trough=0, foam=0;
                float detail=1-smoothstep(.085,.31,max(length(ddx(q)),length(ddy(q))));
                [loop] for(int i=0;i<_ValleyRippleCount;i++)
                {
                    float4 ripple=_ValleyRipples[i];
                    float age=t-ripple.z;
                    if(age<0 || age>=3.8) continue;
                    float2 offset=q-ripple.xy;
                    float front=.11+age*(1.42+.71*min(ripple.w,1.6));
                    float foamRadius=.30+.48*ripple.w+age*.58;
                    if(max(abs(offset.x),abs(offset.y))>max(front+.44,foamRadius)) continue;
                    float radius=length(offset);
                    float rim=radius-front;
                    float width=lerp(.48,1.48,smoothstep(.22,1.18,ripple.w))+age*.11;
                    float packet=smoothstep(-width,-width*.32,rim)*(1-smoothstep(.08,.44,rim));
                    float power=packet*ripple.w*exp(-age*lerp(1.40,.66,saturate(ripple.w)))*(1-smoothstep(2.72,3.8,age));
                    float crest=cos((rim+.048*main+.031*shortWave)*lerp(21.5,13,smoothstep(.25,3.3,age)));
                    float2 outward=offset/max(.06,radius);
                    float light=clamp(.65+dot(outward,float2(-.22,.19))+.13*shortWave,.22,1);
                    float breaks=lerp(.35,1,smoothstep(-.54,.80,shortWave*.62+main*.73));
                    wake+=outward*power*(crest*.17*detail+sin(rim*5.8)*.15);
                    waterRings+=power*(.021+.45*detail*light*breaks*smoothstep(.35,.93,crest));
                    trough+=power*.27*detail*smoothstep(.21,.95,-crest);
                    if(age<1.19 && radius<foamRadius)
                    {
                        float bubbles=smoothstep(.40,1.13,ripple.w)*(1-smoothstep(.24,1.19,age));
                        float ring=cos((radius-foamRadius*.34-age*.13)*15+main*.61);
                        foam=max(foam,bubbles*(.35+.65*smoothstep(-.38,.97,ring))
                            *(1-smoothstep(foamRadius*.35,foamRadius,radius)));
                    }
                }
                wake=clamp(wake,-.30,.30);
                float3 normal=normalize(float3(main*.031+shortWave*.038+chop*.018+wake.x,1,
                    main*.097+shortWave*.066+chop*.024+wake.y));
                float3 view=GetWorldSpaceNormalizeViewDir(p);
                float eye=-TransformWorldToView(p).z;
                float scene=ViewDepth(SampleSceneDepth(uv));
                // Use the opaque bottom actually drawn here. In the shoal reaches
                // uv.x is constant across the whole ribbon, and protruding boulders,
                // piers and wet bars can interrupt even the deepest pool.
                float viewUp=max(.13,abs(view.y));
                float gap=clamp((scene-eye)*viewUp,0,2);
                float edgeDepth=gap;
                float wash=0;
                if(view.y>=0 && edgeDepth<.34 && detail>.01){
                    float pressure=saturate(.42+.24*current+.15*shortWave+.14*main+.12*chop);
                    float tip=.039+pressure*.106+.026*sin(3.05*t+4.9*main+scatter*6);
                    float crestLine=1-smoothstep(.012,.048,abs(edgeDepth-tip*.52));
                    float edgeFoam=1-smoothstep(.014,tip*1.4,edgeDepth);
                    float2 drift=q-direction*(.16*t)+.026*float2(chop,shortWave);
                    float clusters=Noise(drift*8+eddy);
                    float flecks=Noise(drift*29+shortWave*.34);
                    float washBand=lerp(clusters,(clusters+flecks)*.5,detail);
                    wash=detail*saturate((edgeFoam*pressure+.31*crestLine)*
                             smoothstep(.27,.73,washBand+.06*chop+.09*shortWave));
                }
                float visibleDepth=min(depth,max(0,scene-eye));
                float refraction=(.0025+.010*smoothstep(.018,.80,visibleDepth))*smoothstep(.008,.15,edgeDepth);
                float2 warped=clamp(uv+normal.xz*refraction,.001,.999);
                float distorted=ViewDepth(SampleSceneDepth(warped));
                float3 bottom=SampleSceneColor(distorted+0.013>eye ? warped : uv);
                float latticeA=sin(q.x*5.1+q.y*3.8+t*1.5+shortWave*.68);
                float latticeB=sin(q.x*3.2-q.y*4.6-t*1.1+main*.83);
                float caustic=smoothstep(.62,.98,1-abs(latticeA*latticeB));
                float illuminated=(1-smoothstep(.26,1.45,visibleDepth))*smoothstep(.019,.13,visibleDepth)*detail;
                bottom*=1+caustic*illuminated*.19;
                float fresnel=.021+.85*pow(1-saturate(dot(normal,view)),4.5);
                float3 reflected=reflect(-view,normal);
                float sky=smoothstep(.03,.32,reflected.y);
                float haze=Noise(reflected.xz*7.8+reflected.y*3.7);
                float2 cloudStation=CloudStation(p,reflected,t);
                half cloud=smoothstep(.46,.64,CloudMass(cloudStation));
                half3 skyReflection=lerp(half3(.27,.43,.58),half3(.83,.85,.83),cloud);
                half3 reflection=lerp(half3(.037,.077,.031)*(.70+.67*haze),skyReflection,sky);
                // Fade screen-space hits to the sky and riparian canopy near frame edges.
                if(_ValleyWaterDetail>.5 && fresnel>.045 && reflected.y>0){
                    [loop] for(int n=1;n<=9;n++){
                        float travel=.49*n*n;
                        float3 ray=p+reflected*travel;
                        float4 projected=ComputeScreenPos(TransformWorldToHClip(ray));
                        if(projected.w<=0)break;
                        float2 st=projected.xy/projected.w;
                        float edge=min(min(st.x,st.y),min(1-st.x,1-st.y));
                        if(edge<=0)break;
                        float delta=-TransformWorldToView(ray).z-ViewDepth(SampleSceneDepth(st));
                        if(delta<0)continue;
                        float weight=saturate(edge*12)*saturate(1-delta/(.42+n*.68));
                        // Screen rays exit at different iterations. The opaque
                        // buffer has just a base level, so no quad derivatives.
                        float2 sampleUV=ClampAndScaleUVForBilinear(
                            UnityStereoTransformScreenSpaceTex(st),_CameraOpaqueTexture_TexelSize.xy);
                        half3 bank=SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_CameraOpaqueTexture,sampleUV,0).rgb;
                        reflection=lerp(reflection,bank,weight*.89);
                        break;
                    }
                }
                // Nearest pier along each generated bridge deck.
                bool third=q.y< -200;
                float2 axis=third?float2(.072,-.9974):float2(.8834,.4686);
                float2 relative=q-(third?float2(-331.603,-410.818):float2(-42.1,165.266));
                float along=dot(relative,axis)+(third?29.3875:30.1505)-1.1;
                float2 offset=relative-axis*(dot(relative,axis)-along+6.2*round(along/6.2));
                float lee=dot(offset,direction);
                float width=abs(dot(offset,crossFlow));
                if(along>0 && along<56 && lee>0 && lee<4)
                    foam=max(foam,.42*(1-lee*.25)*(1-smoothstep(.25,.88,abs(width-.23*lee))));
                half3 water=lerp(half3(.204,.226,.144),half3(.019,.079,.054),smoothstep(.05,1.66,depth));
                water=lerp(bottom,water,1-exp(-visibleDepth*1.55));
                float3 lightDirection=GetMainLight().direction;
                float glint=pow(max(0,dot(normal,normalize(view+lightDirection))),108);
                float glints=smoothstep(.46,.94,shortWave*.61+main*.16+chop*.26)*pow(fresnel,.64);
                half3 result=lerp(water,reflection,fresnel);
                float bubbles=foam*smoothstep(.28,.78,Noise(q*12.3+float2(t*.72,-t*.53)));
                result*=1-min(.32,trough);
                result+=half3(.86,.89,.76)*(glint*.42+glints*.15+min(.76,waterRings)+bubbles*.69);
                float chute=dot(q,crossFlow)+.23*Noise(q*2.2);
                float lane=Noise(float2(chute*3.1,dot(q,direction)*.85-t*current*.52));
                float whitewater=over*smoothstep(.31,.76,lane+.11*shortWave);
                float toe=exp(-abs(stationDrop-_ValleyDrop.z)*2.7);
                float riffle=(1-channel)*smoothstep(.63,.85,scatter)*smoothstep(.45,.87,lane);
                result=lerp(result,half3(.81,.89,.83),saturate(whitewater*.75+toe*lane*.61+riffle*.46));
                if(view.y<0) result=lerp(half3(.048,.147,.112),skyReflection,.38*saturate(-view.y)+.14*shortWave)+glints*.32;
                float alpha=saturate(.68+fresnel*.48+visibleDepth*.28+waterRings*.48+bubbles*.29);
                float coverage=input.coverage;
                if(_ValleyDownstreamJoin.z>.5&&coverage<1.5&&(p.z>330||(p.z< -195&&p.z> -650)))discard;
                coverage=min(coverage,1);
                if(coverage<0)
                    coverage=_ValleyDownstreamJoin.z>.5
                        ?1-smoothstep(_ValleyDownstreamJoin.x,_ValleyDownstreamJoin.y,-p.z):1;
                float silt=saturate(_HwayangWeather.x*.5+_HwayangWeather.y*.42);
                float churn=CloudNoise(p.xz*.81-float2(.1,t*.94));
                result=lerp(result,float3(.31,.164,.066)*(.59+churn*.75)+result*.29,silt);
                alpha=lerp(alpha,.98,silt);
                // Smooth toe at normal levels, and preserve the higher foaming front
                // where the first few cm of the flood skirt overrun the dry bed.
                if(view.y>=0){
                    half3 suds=lerp(half3(.72,.84,.8),half3(.49,.416,.30),silt);
                    result=lerp(result,suds,wash*.89);
                    float fade=max(smoothstep(.001,.142,edgeDepth),wash*smoothstep(.001,.024,edgeDepth));
                    alpha=lerp(alpha,1,wash*.86)*fade;
                    if(flood)alpha*=smoothstep(0,.065,rise-input.bed);
                }
                return half4(ValleyCloudLight(MixFog(result,input.fog),input.positionWS,_HwayangWeather,_SkyClock),alpha*coverage);
            }
            ENDHLSL
        }
    }
}
