Shader "Hidden/Valley/Tape Signal"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "DV tape signal"
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex TapeVertex
            #pragma fragment Tape
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _ValleyTapeSignal, _ValleyLens, _ValleyGlassDrift;
            float _ValleyBlastExposure, _IndexGain, _TapeNoise;
            #include "ValleySunlight.hlsl"
            #include "ValleyPhotography.hlsl"
            #include "../Resources/ValleyEffects/SummerClouds.hlsl"
            float4 _ValleySunDirection, _HwayangWeather;
            float _SkyClock;
            // Resolve cloud transmission after the last transparent tree,
            // shell, glass pane and road decal. Project along the real view ray.
            float4 AerialSignal(float2 uv)
            {
                float z=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
                #endif
                float3 world=ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP);
                float3 src=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;
                float2 d=abs(_BlitTexture_TexelSize.xy)*.83;
                // A narrow tent footprint suppresses sub-pixel leaf sparkle in
                // the panorama without filtering the separate map text/HUD.
                float3 mean=(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv+d,0).rgb+
                    SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv-d,0).rgb+
                    SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv+float2(-d.x,d.y),0).rgb+
                    SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv+float2(d.x,-d.y),0).rgb)*.25;
                float altitude=smoothstep(165,510,_WorldSpaceCameraPos.y-world.y);
                float difference=abs(dot(mean-src,float3(.299,.587,.114)));
                src=lerp(src,mean,altitude*(.18+.38*smoothstep(.025,.24,difference)));
                float3 weathered=ValleyCloudColumn(src,world,_HwayangWeather,_SkyClock);
                return float4(_ValleyFinish.x>.5?Shoulder(max(0,weathered)):weathered,1);
            }

            float Hash(float2 p)
            {
                float3 q=frac(float3(p.xyx)*.1031);
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }

            float3 SampleSignal(float2 uv)
            {
                float3 color=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                color=LinearToSRGB(saturate(color));
                #endif
                return color;
            }

            // In-cockpit DV transport. The recording contains the camera image only.
            // Unstable sync replays strips of different real exposures.
            TEXTURE2D(_PortFrame0);
            TEXTURE2D(_PortFrame1);
            TEXTURE2D(_PortFrame2);
            TEXTURE2D(_PortFrame3);
            float4 _PortFeed;  // monitor, defocus, vapour, iris
            float4 _PortTape;  // transport, phase, reel depth, clock
            float3 PortRead(float2 p,float fieldId)
            {
                float3 x;
                if(fieldId<1)      x=SAMPLE_TEXTURE2D_LOD(_PortFrame0,sampler_LinearClamp,p,0).rgb;
                else if(fieldId<2) x=SAMPLE_TEXTURE2D_LOD(_PortFrame1,sampler_LinearClamp,p,0).rgb;
                else if(fieldId<3) x=SAMPLE_TEXTURE2D_LOD(_PortFrame2,sampler_LinearClamp,p,0).rgb;
                else               x=SAMPLE_TEXTURE2D_LOD(_PortFrame3,sampler_LinearClamp,p,0).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                x=LinearToSRGB(saturate(x));
                #endif
                return x;
            }
            float3 PortSync(float2 uv,float3 scene,float screenY)
            {
                float phase=_PortTape.x, t=_PortTape.y;
                const float3 blank=float3(.0196,.01176,.73725);
                if(phase<.5)return scene;
                bool recover=phase>2.5;
                if(!recover&&phase>1.5&&t>.53)return blank;
                if(phase<1.5){
                    // Captured 480-line fields, 51.983 s in REC_Video_00000005.
                    // The blades meet slightly above centre. Preserve four black
                    // fields and the original stepped cadence at any display rate.
                    float field=floor(t*60+.001);
                    if(field>=6 && field<20){
                        float k=min(field-6,19-field);
                        if(k>=5)return 0;
                        float2 rows=k<1?float2(0,461):k<2?float2(51,407):
                            k<3?float2(105,356):k<4?float2(157,302):float2(210,251);
                        if(field>=15) rows=k<1?float2(0,460):k<2?float2(53,408):
                            k<3?float2(105,355):k<4?float2(158,303):float2(209,249);
                        // Blit UVs can be flipped by the final pass. The blades live
                        // in screen space, independent of any source texture orientation.
                        float row=screenY*480;
                        #if !UNITY_UV_STARTS_AT_TOP
                            row=480-row;
                        #endif
                        if(row<rows.x || row>=rows.y)return 0;
                    }
                    float3 frozen=_PortTape.z>.5?PortRead(uv,0):scene;
                    return frozen;
                }
                float pos=recover?max(0,.51-.65*t):t;
                if(pos>.505||_PortTape.z<.5&&!recover)return blank;
                if(_PortTape.z<.5)return lerp(blank,scene,smoothstep(.24,.85,t));
                float3 snapshot=PortRead(uv,0);
                if(pos<.068)return recover?lerp(snapshot,scene,smoothstep(.64,.86,t)):snapshot;
                float fieldTime=floor(_PortTape.w*.61);
                float scan=uv.y*10.4+.26*Hash(float2(fieldTime,3));
                float stripe=floor(scan);
                float pick=Hash(float2(stripe,fieldTime));
                float fine=Hash(float2(floor(uv.y*471),fieldTime));
                float jump=floor(pick*6)-2;
                float2 offset=float2((Hash(float2(fieldTime,stripe+5))-.5)*.154+.009*(fine-.45),
                    jump*.091+step(.77,pick)*.019);
                float2 local=frac(uv+offset);
                float chan=floor(frac(pick*8.91)*4);
                float3 strip=PortRead(local,chan);
                if(recover&&pick>.48)strip=SampleSignal(local);
                float join=smoothstep(.0,.071,frac(scan));
                float3 tx=lerp(float3(fine*.53,fine*.46,fine*.57),strip,join);
                float gain=.16*(1-smoothstep(.22,.47,pos));
                float3 ghost=lerp(blank,tx,gain);
                return lerp(tx,ghost,smoothstep(.211,.32,pos));
            }

            float2 ValleyHeatHaze(float2 uv,float2 local)
            {
                // A narrow band near lit, distant surfaces. Opaque near objects and
                // the clear sky retain their original image coordinates.
                if(local.y<.17 || local.y>.68)return 0;
                float raw=SampleSceneDepth(uv);
                float eye=LinearEyeDepth(raw,_ZBufferParams);
                if(eye<22 || eye>185)return 0;
                float2 below=uv-float2(0,.006*_ValleyTapeSignal.z);
                float floorDepth=LinearEyeDepth(SampleSceneDepth(below),_ZBufferParams);
                float nearFloor=1-smoothstep(2.5,17,abs(eye-floorDepth));
                float luma=dot(SampleSignal(below),float3(.299,.587,.114));
                float heat=smoothstep(22,42,eye)*(1-smoothstep(132,185,eye))*
                    nearFloor*smoothstep(.44,.75,luma);
                float t=_Time.y;
                float phase=local.x*92+local.y*265+t*4.5;
                return float2(sin(phase)*.00088+sin(phase*.61-t*1.78)*.00039,
                    cos(phase*.78+t*1.38)*.00043)*heat*_ValleyTapeSignal.yz;
            }

            // Camera-wide quantities are identical across the triangle. Resolve
            // the sun disc against this camera's depth texture just once per
            // vertex. Radial light shafts still use the full per-pixel depth.
            float2 SunDisc(){
                float mass=CloudMass(CloudStation(_WorldSpaceCameraPos,_ValleySunDirection.xyz,_SkyClock));
                float transmission=1-smoothstep(.46,.64,mass)*step(.01,_ValleySunDirection.y);
                return float2(transmission,ValleySunVisibility(ValleySunUV()));
            }
            struct SignalVaryings{
                float4 positionCS:SV_POSITION;
                float2 texcoord:TEXCOORD0;
                nointerpolation float2 sunlight:TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            SignalVaryings TapeVertex(Attributes a){
                UNITY_SETUP_INSTANCE_ID(a);
                SignalVaryings o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                Varyings v=Vert(a);
                o.positionCS=v.positionCS;
                o.texcoord=v.texcoord;
                o.sunlight=0;
                if(_ValleyCloudCompositor<.5&&_ValleySunStrength.z<.5&&_ValleySunlight.z>.001)
                    o.sunlight=SunDisc();
                return o;
            }
            float4 Tape(SignalVaryings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                const float3 weights=float3(.299,.587,.114);
                float2 uv=input.texcoord;
                if(_ValleyCloudCompositor>.5)return AerialSignal(uv);
                float frame=floor(_ValleyTapeSignal.w*29.97);
                float2 tape=max(1,min(_BlitTexture_TexelSize.zw,float2(650,436)));
                float2 viewUV=(uv-.5)/max(_ValleyTapeSignal.yz,.1)+.5;
                float scanline=floor(viewUV.y*tape.y);
                float jog=(Hash(float2(floor(scanline*.48),frame))-.5)*.40/tape.x;
                float track=smoothstep(.999,1,Hash(float2(floor(scanline*.31),floor(frame*.15))));
                float loss=smoothstep(.94,.995,Hash(float2(floor(frame/5),13)));
                float slip=loss*(Hash(float2(floor(scanline/9),frame))-.5)*.014;
                float3 c;
                float vignette=1;
                UNITY_BRANCH if(_TapeNoise<.5){
                    float2 sampleUV=uv;
                    UNITY_BRANCH if(_ValleyOptics.z>.5)sampleUV+=ValleyHeatHaze(uv,viewUV)*.23;
                    c=FieldImage(sampleUV);
                }else{
                    float2 p=uv+_TapeNoise*float2(jog+track*.0025+slip,loss*.001*sin(frame))+ValleyHeatHaze(uv,viewUV);
                    float2 dx=float2(1/tape.x,0),dy=float2(0,.83/tape.y);
                    float3 middle=SampleSignal(p);
                    float3 left=SampleSignal(p-dx*1.24),right=SampleSignal(p+dx*1.24);
                    float3 vertical=(SampleSignal(p+dy)+SampleSignal(p-dy))*.5;
                    float3 signal=middle*.61+(left+right)*.147+vertical*.096;
                    float3 colors=signal*.44+SampleSignal(p-dx*2.7+dy*.28)*.32+SampleSignal(p+dx*2.05)*.24;
                    // Existing taps suffice to damp isolated single-pixel
                    // highlights in distant foliage without widening hard edges.
                    UNITY_BRANCH if(_ValleySunStrength.w>.5){
                        float3 sides=.5*(left+right);
                        float h=dot(middle-sides,weights),v=dot(middle-vertical,weights);
                        float isolated=smoothstep(.045,.31,min(abs(h),abs(v)))*step(0,h*v);
                        float3 edge=lerp(sides,vertical,smoothstep(-.16,.16,abs(h)-abs(v)));
                        signal=lerp(signal,edge,.28*isolated);
                        colors=lerp(colors,edge,.13*isolated);
                    }
                    float luma=dot(signal,weights);
                    float contrast=lerp(luma,smoothstep(.038,.929,luma),.39);
                    c=contrast+(colors-dot(colors,weights))*.91;
                    float nearbyLight=dot(vertical*.60+(left+right)*.20,weights);
                    c+=float3(.118,.105,.082)*max(nearbyLight-luma,0)*smoothstep(.69,.98,nearbyLight);
                    c.r+=(right.r-left.r)*.073;
                    c.b-=(right.b-left.b)*.077;
                    c*=lerp(float3(.979,1.012,.982),float3(1.021,1.014,.995),smoothstep(.22,.60,luma));
                    float fine=Hash(float2(floor(viewUV.x*tape.x),scanline)+float2(frame*7.17,frame*.37))-.5;
                    float chroma=Hash(float2(floor(viewUV.x*tape.x*.44),floor(scanline*.5))+frame*.63)-.5;
                    float raster=(fmod(scanline+fmod(frame,2),2)-.5)*.007;
                    vignette=1-.102*pow(length((viewUV-.5)*float2(1.20,1.09)),1.7);
                    c+=_TapeNoise*(fine*lerp(.026,.012,luma)+chroma*float3(.008,-.004,.010)+raster);
                }
                if(_ValleySunlight.z>.001&&max(_ValleySunStrength.x,_ValleySunStrength.y)>.001)
                {
                    float2 disc=input.sunlight;
                    UNITY_BRANCH if(_ValleySunStrength.z>.5)disc=SunDisc();
                    float transmission=disc.x;
                    UNITY_BRANCH if(transmission>.001){
                        float2 sun=ValleySunUV();
                        // Preserve cloud structure against the sun. Bright surfaces
                        // accept less additive glare than shadows and silhouettes.
                        float3 rays=transmission*ValleyShafts(viewUV,uv,sun);
                        float3 room=saturate(1-c);
                        c+=rays*room/(room+rays+.0001);
                        c+=transmission*ValleyLensFlare(viewUV,sun,disc.y);
                    }
                }
                c=saturate(lerp(c,float3(1,.928,.79),_ValleyBlastExposure*.73)*vignette);
                if(_ValleyLens.x>.001){
                    // URP can use either a full-screen target or an intermediate
                    // already cropped to the tape. Do not crop that UV twice.
                    // Convert both axes to raster pixels, then apply the one
                    // display-height scale shared by the rim and reticle.
                    float2 stepUV=max(float2(abs(ddx(uv.x)),abs(ddy(uv.y))),1e-7);
                    float2 raster=rcp(stepUV);
                    float aspect=max(.01,_ValleyLens.y);
                    float height=max(1,min(raster.y,raster.x/aspect));
                    float2 lens=(uv-.5)*(raster/height)-_ValleyGlassDrift.xy*float2(aspect,1);
                    float r=length(lens);
                    float2 d=abs(lens);
                    // Give the eye ring breathing room without changing zoom.
                    float edge=smoothstep(.354,.452,r);
                    float radius=lerp(.66,.448,_ValleyLens.x);
                    float pixel=max(max(.00072,_ValleyLens.z),rcp(height));
                    float inside=1-smoothstep(radius-.003,radius+.004,r);
                    float lip=1-smoothstep(.001,.004,abs(r-radius-.010));
                    float3 glass=c*lerp(float3(.984,1,1.006),float3(.56,.62,.63),edge);
                    // Fine cross wires, a clear central gap and subdued stadia.
                    float m=min(d.x,d.y),l=max(d.x,d.y);
                    float wire=1-smoothstep(.32*pixel,1.03*pixel,m);
                    float post=(1-smoothstep(.003,.003+pixel,m))*smoothstep(.167,.172,l);
                    float marks=abs(frac(l/.0375+.5)-.5)*.0375;
                    float tick=(1-smoothstep(.25*pixel,.97*pixel,marks))*(1-smoothstep(.006,.006+pixel,m))*(1-step(.166,l));
                    float lines=max(post,max(tick,wire))*smoothstep(.006,.008,l);
                    if(_ValleyLens.w>1.5){
                        // Fine centre with heavy posts on the outer half of the glass.
                        lines=max(wire,post*smoothstep(.209,.216,l));
                    }else if(_ValleyLens.w>.5){
                        float ring=1-smoothstep(.52*pixel,1.5*pixel,abs(r-.041));
                        float bars=post*smoothstep(.194,.205,l);
                        lines=max(ring,bars);
                    }
                    // A narrow pale edge keeps the fine wires legible against
                    // shadowed foliage while the central gap stays clear.
                    float dark=1-smoothstep(.10,.34,dot(glass,float3(.21,.72,.07)));
                    float border=(1-smoothstep(.84*pixel,1.67*pixel,m))*smoothstep(.007,.010,l)*(1-smoothstep(.142,.17,l));
                    if(_ValleyLens.w>.5&&_ValleyLens.w<1.5)border=0;
                    glass+=float3(.18,.20,.19)*dark*border;
                    glass=lerp(glass,float3(.023,.024,.025),lines*.93);
                    if(_ValleyLens.w<1.5)glass=lerp(glass,float3(.94,.32,.14),1-smoothstep(pixel,pixel*2,r));
                    float3 rim=c*.065+float3(.017,.019,.022)+lip*float3(.06,.069,.076);
                    c=lerp(c,lerp(rim,glass,inside),_ValleyLens.x);
                }
                if(_PortFeed.z>.0001){
                    float depth=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                    float veil=exp2(-_PortFeed.z*min(710,depth)*.19);
                    float3 fog=lerp(float3(.879,.918,.967),float3(.993,.993,.996),uv.y*.66);
                    c=lerp(fog,c,veil);
                }
                UNITY_BRANCH if(_PortFeed.x>.5){
                    float2 pitch=max(abs(_BlitTexture_TexelSize.xy),float2(1.0/720,1.0/480));
                    float2 stepFocus=pitch*float2(1.1+2.58*_PortFeed.y,.57+2.67*_PortFeed.y);
                    float3 blurred=.25*(SampleSignal(uv+stepFocus)+SampleSignal(uv-stepFocus)+
                        SampleSignal(uv+stepFocus*float2(1,-1))+SampleSignal(uv+stepFocus*float2(-1,1)));
                    float3 trail=SampleSignal(uv-float2(pitch.x*2.48,0));
                    float3 bleed=trail-dot(trail,weights)-c+dot(c,weights);
                    float veil=1-_PortFeed.z;
                    c+=((blurred-c)*(.12+.535*_PortFeed.y)+.158*bleed)*veil;
                    float glow=smoothstep(.685,1,dot(blurred,weights));
                    c+=(.109*glow*(1-c)+float3(.017,.012,.0))*veil;
                    c*=1+_PortFeed.w;
                    if(_PortTape.z>.5&&_PortTape.x<.5)c=lerp(c,PortRead(uv,0),.049);
                    c=PortSync(uv,c,input.positionCS.y/_ScaledScreenParams.y);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                c=SRGBToLinear(c);
                #endif
                return float4(saturate(c*(1+_IndexGain)),1);
            }
            ENDHLSL
        }
    }
}
