Shader "Valley/Weathered Surface"
{
    Properties
    {
        [HideInInspector] _GlassWater("Surface Y, wet, override, radius",Vector)=(0,0,0,0)
        [HideInInspector] _SuiteReflection("Vanity glass", 2D) = "black" {}
        [HideInInspector] _PaneSize("Pane half extents", Vector) = (0,0,0,0)
        [HideInInspector] _MirrorCenter("Glass center", Vector) = (0,0,0,0)
        _BaseMap("Albedo", 2D) = "white" {}
        _GroundCover("Leaf litter", 2D) = "white" {}
        _PaverGravel("Exposed soil grains", 2D) = "white" {}
        [HideInInspector] _GlazeImpactA("Recent porcelain impact",Vector)=(0,0,0,0)
        [HideInInspector] _GlazeImpactB("Previous porcelain impact",Vector)=(0,0,0,0)
        [HideInInspector] _SootOrigin("Blast centre and radius",Vector)=(0,0,0,0)
        _BaseColor("Tint", Color) = (1,1,1,1)
        [HDR] _EmissionColor("Local emission", Color) = (0,0,0,0)
        [HideInInspector] _DiecastRoll("Mini-car axle rotation", Vector)=(0,0,0,0)
        _Kind("Surface class", Float) = 0
        _Opacity("Opacity", Range(0,1)) = 1
        _Smoothness("Smoothness", Range(0,1)) = .20
        _Metallic("Metallic", Range(0,1)) = 0
        _Cutoff("Cutout", Range(0,1)) = .43
        [HideInInspector] _FabricWind("Fabric wind", Vector) = (0,0,0,0)
        [HideInInspector] _FabricTouch("Fabric contact", Vector) = (0,0,0,-2)
        [HideInInspector] _FabricPush("Fabric contact direction", Vector) = (0,0,0,0)
        [HideInInspector] _CanopyFade("Canopy fade level", Float) = 0
        [HideInInspector] _CanopyDistances("Canopy fade bands", Vector) = (0,0,0,0)
        [HideInInspector] _CanopyEye("Canopy camera", Vector) = (0,0,0,0)
        [HideInInspector] _Cull("Cull", Float) = 0
        [HideInInspector] _SrcBlend("Source blend", Float) = 1
        [HideInInspector] _DstBlend("Destination blend", Float) = 0
        [HideInInspector] _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   #include "Immersion28.hlsl"

        #include "FoliageBlast.hlsl"
        // Stable across tiers, depth, shadows and wind. Leave the collision trunk fixed.
        float4 _HwayangWeather;
        float4 _ValleyDrop;
        float _CreekLower;
        float _SkyClock;
        float4 _ValleyFollowCentre;
        void ClearForeground(float kind,float3 world,float2 pixel)
        {
            if(_ValleyFollowCentre.w==0 || !(kind==62 || kind==86 || kind==88 || kind==4 || kind==52 || kind==54 || kind==51))return;
            float3 ray=_ValleyFollowCentre.xyz-_WorldSpaceCameraPos;
            float3 p=world-_WorldSpaceCameraPos;
            float t=dot(ray,p)/max(.01,dot(ray,ray));
            [branch] if(_ValleyFollowCentre.w<0){
                if(dot(p,p)>.82)return;
                float3 radial=p-ray*saturate(t);
                float radius=lerp(.34,-_ValleyFollowCentre.w,saturate(t));
                float soft=smoothstep(.76,1.43,dot(radial,radial)/(radius*radius));
                float grain=frac(52.982*frac(dot(floor(pixel),float2(.06711056,.00583715))));
                clip(soft-grain-.00001);
                return;
            }
            if(t>=1 || t<0)return;
            float3 delta=p-t*ray;
            float3 radii=lerp(float3(.36,.35,.36),float3(.48,_ValleyFollowCentre.w,.48),t);
            float3 normalized=delta/radii;
            float fringe=frac(52.982*frac(dot(floor(pixel),float2(.06711056,.00583715))));
            float fade=smoothstep(.67,1.47,dot(normalized,normalized))+smoothstep(.82,1.0,t);
            clip(fade-fringe-.00001);
        }
        // Blender assigns the tyre, tread and hub vertices a signed
        // axle pivot. Rotate both position and normal in all three passes.
        void RollDiecast(inout float4 p, inout float3 normal, inout float2 uv, float kind, float2 roll)
        {
            [branch] if(kind==15 && uv.x==-64)
            {
                float2 edge=p.yz-float2(-.00755,uv.y);
                uv=p.xz;
                p.yz+=edge*roll.y+float2(-edge.y,edge.x)*roll.x;
                float2 n=normal.yz;
                normal.yz+=n*roll.y+float2(-n.y,n.x)*roll.x;
            }
        }
        float3 CrownShape(float3 pos)
        {
            #if defined(VALLEY_TREE)
            float2 root=TransformObjectToWorld(float3(0,0,0)).xz;
            float3 habit=frac(root.xyx*float3(.713,.387,.547)+root.yxy*float3(.253,.671,.319))-.5;
            float height=length(mul((float3x3)unity_ObjectToWorld,float3(0,1,0)));
            float blend=smoothstep(1.9,3.65,height*pos.y);
            float rise=saturate(pos.y);
            float gust=sin(_Time.y*2.36+dot(root,float2(.127,.081)))+.4*sin(_Time.y*4.1+habit.y*6);
            pos.xz+=_HwayangWeather.x*rise*rise*float2(.069,.037)*(.85+gust);
            pos.xz+=blend*(pos.xz*(habit.xy*.62+.07)+habit.yz*rise*rise*.31);
            float side=dot(pos.xz,habit.xz);
            pos.xz*=1+blend*side*1.33;
            pos.y+=blend*side*habit.y*.76;
            float sector=sin(dot(pos.xz,float2(11,8))+habit.z*6+rise*7);
            pos.xz*=1+blend*(.22+.19*sector);
            pos.xz+=habit.xy*blend*(rise-.37)*.19;
            pos.y+=blend*(.07*sector+.09*habit.x)*length(pos.xz);
            float twist=(rise-.47)*blend*habit.x*3.17;
            pos.xz+=float2(-pos.z,pos.x)*twist;
            pos.y+=blend*(rise*(1-rise)*habit.z*.79+dot(pos.xz,habit.yz)*.47);
            #endif
            return pos;
        }

        // Both the ash-coloured stems and their blades receive the same
        // branch displacement in colour, depth and shadow. The blade term
        // is zero at the petiole. Grass has a much faster local wave.
        float3 WindPose(float3 p,float localY,float2 uv,float kind)
        {
            if(kind==4||kind==51)
            {
                float sway=sin(dot(p.xz,float2(.11,.085))+_Time.y*1.15);
                p.xz+=float2(.148,.077)*sway*uv.y*uv.y;
            }
            if(kind==5)
            {
                // The original verge blades store root, bend and tip at
                // UV heights 0, .61 and 1. Their positions are map-space.
                float blade=saturate(uv.y);
                float gust=sin(dot(p.xz,float2(1.16,.89))-_Time.y*2.86);
                p.xz+=float2(.84,.58)*(gust*.023+.016)*blade*blade;
            }
            if(kind==3||kind==52||kind==54||kind==62||kind==88)
            {
                bool low=kind==88;
                bool shrub=kind==62;
                float storm=saturate(_HwayangWeather.x);
                float drive=dot(p.xz,float2(.143,.088))-_Time.y*(1.55+.65*storm);
                float gust=sin(drive)+.33*sin(drive*1.82+p.z*.211);
                float mobility=low?smoothstep(.015,.33,localY):
                    shrub?smoothstep(-.48,.46,localY):smoothstep(.40,.96,localY);
                float power=low?.025:shrub?.032:.048;
                p.xz+=float2(.88,.48)*power*mobility*gust*(1+storm*.65);
                if(uv.x>=0&&(kind==52||shrub||low))
                {
                    float flutter=sin(dot(p,float3(1.5,2.87,1.06))-_Time.y*(low?6.37:4.18));
                    float amp=uv.y*uv.y*mobility*(low?.017:shrub?.008:.0065);
                    p+=float3(.53,.62,-.36)*flutter*(1+.58*storm)*amp;
                }
            }
            [branch] if(_ValleyBlastCount>0){
                #if defined(VALLEY_TREE)
                    float3 origin=TransformObjectToWorld(float3(0,0,0));
                    float bend=FoliageBend(p.y-origin.y);
                    bool leafy=kind==4||kind==51||kind==52;
                    float blade=leafy&&uv.x>=0?saturate(uv.y):0;
                    if(bend>0)p+=FoliageBlast(p,origin.xz,bend,.14*bend*blade*blade);
                #else
                    if(kind==86){
                        float3 origin=TransformObjectToWorld(float3(0,0,0));
                        float bend=FoliageBend(p.y-origin.y);
                        if(bend>0)p+=FoliageBlast(p,origin.xz,bend,0);
                    }
                    if(kind==5||kind==62||kind==88){
                        float blade=saturate(uv.y);
                        float bend=kind==62?smoothstep(-.48,.46,localY)*.164:
                            kind==88?smoothstep(.045,.33,localY)*.077:blade*blade*.085;
                        if(bend>0)p+=FoliageBlast(p,p.xz,bend,uv.x>=0?bend*.3*blade:0);
                    }
                #endif
            }
            return p;
        }

        float CanopyDistance(float mode,float3 eye)
        {
            return mode>0?distance(eye,TransformObjectToWorld(float3(0,mode>3.5?0:.55,0))):0;
        }

        void ClipCanopy(float mode,float distanceToCrown,float4 bands,float2 pixel)
        {
            if(mode<=0)return;
            float first=smoothstep(bands.x,bands.y,distanceToCrown);
            float second=smoothstep(bands.z,bands.w,distanceToCrown);
            float threshold=frac(52.9829189*frac(dot(floor(pixel),float2(.06711056,.00583715))));
            if(mode<1.5)clip(threshold-first);
            else if(mode<2.5 || mode>4.5)
            {
                clip(first-threshold);
                clip(threshold-second);
            }
            else if(mode<3.5)clip(second-threshold);
            else clip(threshold-first);
        }
        ENDHLSL
        Pass
        {
            Name "Weathered surface"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            Cull [_Cull]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ VALLEY_TREE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "FieldFinish.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_HwayangMatter); SAMPLER(sampler_HwayangMatter);
            // Reflect within each padded quadrant and preserve derivatives across repeats.
            half3 Matter(float2 st,float2 origin)
            {
                float2 q=1-abs(frac(st*.5)*2-1);
                return SAMPLE_TEXTURE2D_GRAD(_HwayangMatter,sampler_HwayangMatter,
                    origin+.012+.476*q,ddx(st)*.476,ddy(st)*.476).rgb;
            }
            TEXTURE2D(_SuiteReflection); SAMPLER(sampler_SuiteReflection);
            TEXTURE2D(_GroundCover); SAMPLER(sampler_GroundCover);
            TEXTURE2D(_ValleyBiome);
            float4 _ValleyBiomeGrid;
            TEXTURE2D(_PaverGravel); SAMPLER(sampler_PaverGravel);
            CBUFFER_START(UnityPerMaterial)
                float4 _SootOrigin;
                float4 _GlazeImpactA, _GlazeImpactB;
                float4 _BaseColor, _EmissionColor, _MirrorCenter, _PaneSize;
                float4 _FabricWind, _FabricTouch, _FabricPush;
                float4 _CanopyDistances, _CanopyEye;
                float _CanopyFade;
                float4 _GlassWater, _DiecastRoll;
                float _Kind, _Opacity, _Smoothness, _Metallic, _Cutoff, _Cull, _SrcBlend, _DstBlend, _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS:POSITION;
                float3 normalOS:NORMAL;
                float2 uv:TEXCOORD0;
                float4 color:COLOR;
                float2 pavingEdge:TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            #include "../Resources/ValleyEffects/SummerClouds.hlsl"
            #include "FieldMatter.hlsl"
            float4 _ValleySunDirection;
            float4 _HwayangOrigin, _HwayangAxes;
            float _HwayangExposure;
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                half3 normalWS:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half3 color:TEXCOORD3;
                half fog:TEXCOORD4;
                float3 positionOS:TEXCOORD5;
                float lodDistance:TEXCOORD6;
                float2 pavingEdge:TEXCOORD7;
                half cloudLight:TEXCOORD8;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                RollDiecast(input.positionOS,input.normalOS,input.uv,_Kind,_DiecastRoll.xy);
                float3 local=CrownShape(input.positionOS.xyz);
                if (_FabricWind.x>0)
                {
                    float drape=saturate((local.y-_FabricWind.y)*_FabricWind.z);
                    float phase=dot(local.xz,float2(4.1,3.6))+_Time.y*3.7+_FabricWind.w;
                    local+=input.normalOS*_FabricWind.x*drape*(sin(phase)*.64+sin(phase*1.57)*.36);
                    float age=_Time.y-_FabricTouch.w;
                    float proximity=1-saturate(distance(input.positionOS.xyz,_FabricTouch.xyz)*5);
                    local+=_FabricPush.xyz*proximity*proximity*sin(age*22)*saturate(1-age*3.3);
                }
                output.positionWS=TransformObjectToWorld(local);
                output.positionWS=WindPose(output.positionWS,local.y,input.uv,_Kind);
                output.positionCS=TransformWorldToHClip(output.positionWS);
                output.normalWS=TransformObjectToWorldNormal(input.normalOS);
                output.uv=input.uv;
                output.lodDistance=CanopyDistance(_CanopyFade,_CanopyEye.xyz);
                output.color=SRGBToLinear(input.color.rgb);
                #if defined(VALLEY_TREE)
                float2 stem=TransformObjectToWorld(float3(0,0,0)).xz;
                float tone=frac(dot(stem,float2(.197,.739)));
                output.color*=lerp(half3(.86,1.01,.9),half3(1.42,1.23,.76),tone);
                #endif
                if((_Kind==52 || _Kind==62)&&input.uv.x>=0){
                    float hue=frac(dot(TransformObjectToWorld(float3(0,0,0)).xz,float2(.117,.632)));
                    output.color*=lerp(half3(.63,.78,.58),half3(1.04,.96,.61),hue);
                }
                output.positionOS=input.positionOS.xyz;
                output.pavingEdge=input.pavingEdge;
                if(_Kind==3||_Kind==54)output.pavingEdge.x=frac(dot(TransformObjectToWorld(float3(0,0,0)).xz,float2(.274,.861)));
                float2 station=CloudStation(output.positionWS,_ValleySunDirection.xyz,_SkyClock);
                output.cloudLight=1-(1-smoothstep(30,160,_WorldSpaceCameraPos.y-output.positionWS.y))*.42*smoothstep(.46,.64,CloudNoise(station)*.61+CloudNoise(float2(.83*station.x-.56*station.y,.56*station.x+.83*station.y)*2.07+13.8)*.30+.05)*step(.01,_ValleySunDirection.y);
                output.fog=ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float Hash(float2 p)
            {
                float3 q=frac(float3(p.xyx)*.1031);
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }

            float Noise(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }

            // Mix independent orientations at different scales in world space.
            // Offset each corner of a triangular world-space lattice. Sharing
            // offsets across adjacent triangles avoids seams. Preserve gradients
            // across the random jumps so mip choice stays stable in motion.
            float2 SoilShift(float2 p)
            {
                return float2(CloudHash(p),CloudHash(p+float2(73.15,43.31)));
            }
            float2 SoilMacro(float2 v)
            {
                return float2(.54*v.x-.8417*v.y,.8417*v.x+.54*v.y)*.357;
            }
            half3 SoilSample(TEXTURE2D_PARAM(tex,samp),float2 p)
            {
                float2 dx=ddx(p),dy=ddy(p);
                half3 colour=0;
                UNITY_BRANCH if(_ValleyQuality.x<.5){
                    colour=SAMPLE_TEXTURE2D_GRAD(tex,samp,p,dx,dy).rgb;
                }else{
                    float2 grid=float2(p.x-.57735*p.y,1.15470*p.y)*.67;
                    float2 lower=floor(grid), f=frac(grid);
                    float upper=step(1,f.x+f.y);
                    float2 uv0=p+SoilShift(lower+upper);
                    float2 uv1=p+SoilShift(lower+float2(1,0));
                    float2 uv2=p+SoilShift(lower+float2(0,1));
                    float3 weights=float3(abs(1-f.x-f.y),lerp(f,1-f.yx,upper));
                    weights*=weights;
                    weights/=max(.001,weights.x+weights.y+weights.z);
                    half3 a=SAMPLE_TEXTURE2D_GRAD(tex,samp,uv0,dx,dy).rgb;
                    half3 b=SAMPLE_TEXTURE2D_GRAD(tex,samp,uv1,dx,dy).rgb;
                    half3 c=SAMPLE_TEXTURE2D_GRAD(tex,samp,uv2,dx,dy).rgb;
                    half3 mixed=weights.x*a+weights.y*b+weights.z*c;
                    // At a glancing angle the former single high mip restored
                    // the diagonal repeat. Keep the coarse signal decorrelated.
                    half3 broad=SAMPLE_TEXTURE2D_GRAD(tex,samp,SoilMacro(p),SoilMacro(dx),SoilMacro(dy)).rgb;
                    float farView=smoothstep(.026,.245,max(length(dx),length(dy)));
                    colour=lerp(mixed,broad,.09+.32*farView);
                }
                return colour;
            }

            half3 Stone(float3 p, half3 n)
            {
                half3 w=pow(abs(n),3);
                w/=max(.005,w.x+w.y+w.z);
                p.y+=p.x*.15-p.z*.092;
                return SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.zy*float2(.45,.29)).rgb*w.x+
                    SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xz*.51).rgb*w.y+
                    SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xy*float2(.45,.29)).rgb*w.z;
            }

            // Gravity along the pane. The head advances into a narrow, fading trail.
            float RainGlass(float2 pane, float time, float seed)
            {
                float lane=floor(pane.x);
                float phase=Hash(float2(lane,seed));
                float y=pane.y+time*(.42+.92*phase)+phase*13;
                float drift=.075*sin(pane.y*4+phase*17)+.023*sin(pane.y*12+phase*8);
                float x=frac(pane.x)-.25-.5*phase+drift;
                float t=frac(y)-.09;
                float width=max(.012,fwidth(pane.x)*.58);
                float bead=length(float2(x,t*7));
                float head=1-smoothstep(.038,.064+width,bead);
                float tail=(1-smoothstep(.006,.023+width,abs(x)))*smoothstep(-.014,.02,t)*(1-smoothstep(.05,.68,t));
                return saturate(head+.64*tail)*saturate(.2/width);
            }

            // xyz are world metres. w<0 is painted masonry, w>0 is glaze.
            // The crack root is attached to the actual shell, not its solid box.
            // Separate the exposed bisque lip from the concave, shaded impact.
            half3 GlazeFracture(float3 p,float4 mark)
            {
                float3 d=p-mark.xyz;
                float r=length(d),size=abs(mark.w);
                half3 result=0;
                [branch] if(r<size&&size>0)
                {
                    float2 uv=p.xz+float2(.62,-.75)*p.y;
                    float split=(Noise(uv*98)-.5)*.006+(Noise(uv*28)-.5)*.013;
                    float3 cuts=abs(float3(d.x+.33*d.y-.51*d.z,d.y-.47*d.x+.36*d.z,d.z+.65*d.x+.54*d.y)+split);
                    float fork=abs(.84*d.y-.54*d.x-.43*d.z+split*1.4+.022);
                    float fissure=min(cuts.x,min(cuts.y,cuts.z));
                    float fine=1-smoothstep(.0006,.0027,min(fissure,fork)*.95);
                    float radius=r/size;
                    float jagged=radius+split*min(16,2.5/size);
                    float fracture=fine*(1-smoothstep(.26,1,radius));
                    float crater=1-smoothstep(.094,.167,jagged);
                    float rim=1-smoothstep(.16,.238,jagged);
                    result=half3(fracture,crater,rim);
                }
                return result;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target
            {
                ClearForeground(_Kind,input.positionWS,input.positionCS.xy);
                ClipCanopy(_CanopyFade,input.lodDistance,_CanopyDistances,input.positionCS.xy);
                float3 p=input.positionWS;
                FieldFootprint scanPixel=FieldPixel(p);
                half3 n=normalize(input.normalWS);
                float2 plane = abs(n.y)>.64 ? p.xz : float2(abs(n.x)>abs(n.z) ? -p.z : p.x,p.y);
                half3 albedo=input.color*_BaseColor.rgb*input.cloudLight;
                half rough=_Smoothness;
                half alpha=_Opacity;
                half3 emissions=0;
                half occlusion=1;
                float relief=0;
                // Exclude building and prop material paths for instanced trees.
                #if !defined(VALLEY_TREE)
                // The two hand slots used by the live viewmodel have a fine
                // skin texture. The old universal stone relief (11 mm) was
                // much larger than the folds on a finger and erased the highlights.
                [branch] if (_Kind==7 || (_Kind==15 && _FieldType.x>0 && _FieldType.x<1.5)){
                    half3 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
                    half3 tint=albedo*lerp(1,tex,.21);
                    float3 palmN=IS_FRONT_VFACE(front,n,-n);
                    palmN=WristFieldNormal(p,palmN,GetWorldSpaceNormalizeViewDir(p));
                    float gap=min(distance(p,_PalmShadeLeft.xyz)+_PalmShadeLeft.w,
                                  distance(p,_PalmShadeRight.xyz)+_PalmShadeRight.w);
                    float contact=_FieldType.w>.5?1-smoothstep(.009,.048,gap):0;
                    Light sun=GetMainLight(TransformWorldToShadowCoord(p+.0024*palmN));
                    float2 uv=input.uv*.164;
                    half3 skin=SkinForm(tint,p,palmN,uv,_Kind==15?1:0,contact,sun.shadowAttenuation);
                    half3 shaded=FieldFinishAnchored(skin,p,palmN,float3(0,0,0),true);
                    return half4(ValleyCloudLight(WaterLight28(MixFog(shaded,input.fog),p),p,_HwayangWeather,_SkyClock),alpha);
                }
                [branch] if (_Kind==87)
                {
                    float3 cloth=input.positionOS;
                    float panel=clamp(round(cloth.x/1.61),-1,1);
                    float u=(cloth.x-panel*1.61)/1.421+.5;
                    float v=(cloth.y-1.49+.003*sin(3.14159*u))/1.386+.5;
                    float2 scrollUV=float2((panel+1+clamp(u,.004,.996))/3,clamp(v,.003,.997));
                    half3 pigment=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,scrollUV).rgb;
                    pigment*=(.51+.16*v+.07*Noise(cloth.xy*75))*half3(1,.97,.91);
                    return half4(ValleyCloudLight(WaterLight28(MixFog(FieldFinish(pigment,p,n),input.fog),p),p,_HwayangWeather,_SkyClock),1);
                }
                [branch] if (_Kind==85)
                {
                    // Metre-scale joint shadows and millimetre-scale granite grain.
                    float2 section=float2(p.z+.31*p.x,p.y+.12*p.z);
                    float aspect=saturate(1-abs(n.y));
                    float2 graniteUV=lerp(p.xz,section,aspect);
                    float mottling=Noise(graniteUV*.87)+.42*Noise(graniteUV*3.5);
                    float grain=Noise(graniteUV*48)+.58*Noise(graniteUV*145);
                    float layers=abs(frac(section.y*.61+.073*Noise(section*1.5)+.18*Noise(section*.43))-.5);
                    float splits=abs(frac(p.z*.42+.032*p.y+.11*Noise(section*1.12))-.5);
                    float seam=(1-smoothstep(.002,.017,min(layers,splits)))*aspect*(1-step(100,abs(p.z)));
                    float ochre=smoothstep(.57,.92,Noise(section*float2(1.48,.22)))*saturate(mottling);
                    float moss=smoothstep(.92,1.22,mottling+.29*n.y);
                    float wet=1-smoothstep(.01,.58,p.y+grain*.09);
                    albedo*=lerp(.49,1.66,saturate(.57*mottling+.29*grain))*lerp(half3(1,1,1),half3(1.25,.78,.41),ochre);
                    albedo=lerp(albedo,half3(.062,.098,.027),moss*.82);
                    albedo*=1-.46*wet;
                    float forestRock=step(100,abs(p.z));
                    float3 weights=pow(abs(n),4);
                    weights/=max(.001,weights.x+weights.y+weights.z);
                    float pores=dot(weights,float3(Noise(p.yz*23),Noise(p.xz*23),Noise(p.xy*23)));
                    float3 stoneNoise=float3(Noise(p.yz*4.7),Noise(p.xz*4.7),Noise(p.xy*4.7));
                    float minerals=dot(stoneNoise,weights);
                    float3 vein=p*.81+minerals*.042;
                    half3 granite=Matter(vein.zy,0)*weights.x+Matter(vein.xz,0)*weights.y+Matter(vein.xy,0)*weights.z;
                    albedo*=clamp(.31+granite*2.78,.41,1.85);
                    albedo*=lerp(.5,1.18,pores)*lerp(.51,1.04,forestRock)*(.71+.55*minerals);
                    albedo+=half3(.12,.106,.084)*smoothstep(.68,.93,pores+.12*grain);
                    albedo*=1-.37*forestRock*(1-smoothstep(5.65,6.7,p.y));
                    albedo=lerp(albedo,half3(.064,.093,.038),forestRock*smoothstep(.55,.87,Noise(p.xz*2)+.17*grain)*.52);
                    occlusion=1-.77*seam;
                    rough=lerp(.19+.13*grain,.72,wet);
                    relief=.003*grain+.015*minerals+.006*pores+.012*(1-seam);
                }
                else if (_Kind==5)
                {
                    // Preserve the authored changes from olive to yellow,
                    // including on the shaded side of a lone blade.
                    half height=saturate(input.uv.y);
                    half green=saturate(input.color.g*4.6h);
                    half3 tissue=lerp(half3(.047,.084,.018),half3(.137,.229,.057),green);
                    n*=IS_FRONT_VFACE(front,1,-1);
                    n=normalize(n+half3(0,.27,.0));
                    albedo=lerp(albedo,tissue*input.cloudLight,.63h)*(.78h+.51h*height);
                    emissions=albedo*(.065h+.145h*height);
                    occlusion=.64h+.32h*height;
                    rough=.15h;
                }
                else if (_Kind==88)
                {
                    n*=IS_FRONT_VFACE(front,1,-1);
                    // Separate the glossy green tissue, dry curls and woody ribs.
                    half dry=1-step(-2.5,input.uv.x);
                    half fresh=step(0,input.uv.x);
                    half height=saturate((input.positionOS.y+.015)*3);
                    half vein=1-smoothstep(.009,.032+fwidth(input.uv.x),abs(input.uv.x-.5));
                    half sunbreak=Noise(p.xz*1.31)*.74+Noise(p.xz*17.7)*.26;
                    half3 leaf=lerp(half3(.061,.137,.054),half3(.188,.305,.091),sunbreak);
                    albedo*=lerp(lerp(half3(.53,.52,.39),half3(.45,.33,.21),dry),leaf*(.79+.47*height+.13*vein),fresh);
                    half back=saturate(dot(normalize(p-_WorldSpaceCameraPos),_ValleySunDirection.xyz));
                    emissions=albedo*half3(.75,.95,.68)*fresh*height*(.08+.27*back*back);
                    occlusion=lerp(.58,.99,height);
                    rough=lerp(.103,.235,fresh);
                }
                else if (_Kind==86)
                {
                    n*=IS_FRONT_VFACE(front,1,-1);
                    float chlorophyll=smoothstep(.001,.025,input.color.g-input.color.r);
                    float variance=Noise(p.xz*1.9)*.57+Noise(p.xz*17)*.43;
                    albedo*=lerp(1,half3(.74,1.07,.68)*(.82+.54*saturate(n.y)),chlorophyll);
                    albedo*=lerp(.41,1.06,variance)*half3(.91,.87,.68);
                    emissions=albedo*.16*chlorophyll;
                    occlusion=.74+.22*variance;
                    rough=.17;
                }
                else if (_Kind==82)
                {
                    float3 cloth=TransformWorldToObject(p);
                    float2 uv=abs(n.y)>.65?cloth.xz:cloth.xy;
                    float weave=Noise(uv*320)*.09+Noise(uv*48)*.045;
                    albedo*=.954+weave;
                    rough=.065;
                    emissions=albedo*.09;
                }
                else if (_Kind==81 || _Kind==83)
                {
                    if(_Kind==83)
                    {
                        float3 planeDelta=TransformWorldToObject(p)-_MirrorCenter.xyz;
                        bool rectangular=_MirrorCenter.w>.5;
                        float2 glass=planeDelta.xy/(rectangular?float2(-.304,.309):float2(-.367,.452));
                        if (_MirrorCenter.w>1.5)
                        {
                            // The side panes and the rear-view pane are separate,
                            // contoured Blender parts. Keep their actual outlines.
                            float3 normal=float3(_PaneSize.zw,sqrt(saturate(1-dot(_PaneSize.zw,_PaneSize.zw))));
                            float3 right=normalize(float3(normal.z,0,-normal.x));
                            glass=float2(dot(planeDelta,right),dot(planeDelta,cross(normal,right)))/_PaneSize.xy;
                        }
                        if(rectangular || (abs(planeDelta.z)<.002 && dot(glass,glass)<1))
                        {
                            half3 reflected=SAMPLE_TEXTURE2D(_SuiteReflection,sampler_SuiteReflection,.5+.5*glass).rgb;
                            return half4(reflected*half3(.88,.94,.94)+half3(.02,.027,.026),1);
                        }
                    }
                    // Local projections keep the grain along boards and upright on posts.
                    float3 local=TransformWorldToObject(p);
                    float3 axis=abs(TransformWorldToObjectDir(n));
                    float2 uv=axis.y>.64 ? local.xz : float2(axis.x>axis.z?local.z:local.x,local.y);
                    float2 boards=axis.y>.64?uv:uv.yx;
                    half3 pigment=input.color;
                    float timber=smoothstep(.025,.106,pigment.r-pigment.g)*saturate(4.95-5*pigment.r);
                    float red=smoothstep(.045,.19,pigment.r-pigment.g);
                    float warm=Noise(boards*float2(1.2,4.2));
                    float curl=boards.y+.011*sin(boards.x*3.8)+.018*warm;
                    float pore=Noise(float2(boards.x*4,curl*91));
                    float fine=1-smoothstep(.002,.024,fwidth(curl));
                    float rings=sin(curl*291+warm*8)*fine;
                    float paper=Noise(uv*90)*.12+Noise(uv*13)*.075;
                    float worn=.925+paper+.035*Noise(uv*2);
                    float wood=.83+.27*warm+.21*pore+.06*rings;
                    albedo*=lerp(worn,wood,timber);
                    albedo*=.81+.27*Noise(uv*2.65)+.24*pore;
                    float gilt=smoothstep(.22,.48,pigment.r)*smoothstep(.08,.21,pigment.g-pigment.b);
                    if(gilt>.01 && abs(p.x+140)<16 && abs(p.z+477)<25){
                        float rim=pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(p))),3);
                        emissions+=albedo*gilt*(.19+.34*rim);
                    }
                    rough=lerp(.13,.34,timber)+gilt*(.32+.1*pore);
                    half shade=lerp(.04,.19,saturate(timber+red));
                    emissions=albedo*half3(1,.88,.69)*shade;
                    if(pigment.r>.966 && pigment.g>.95 && n.y<-.92)
                        emissions+=half3(.92,.78,.56);
                }
                else if (_Kind==1)
                {
                    float2 ground=p.xz+float2(Noise(p.xz*.18+12.7),Noise(p.xz*.14-23.1))*.86;
                    half3 gravel=SoilSample(TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap),ground*.76);
                    half3 litter=SoilSample(TEXTURE2D_ARGS(_GroundCover,sampler_GroundCover),ground*.83);
                    half stain=Noise(ground*.23)*.49+Noise(ground*.69)*.31+Noise(ground*2.03)*.20;
                    half clay=smoothstep(.25,.74,Noise(ground*.47+3.8)*.64+Noise(ground*1.87)*.36);
                    gravel*=lerp(half3(.78,.80,.81),half3(1.28,1.21,1.12),clay);
                    half wet=1-smoothstep(-.17,.25,p.y);
                    half slope=smoothstep(.34,.83,abs(n.y));
                    float2 cellSize=_ValleyBiomeGrid.zz;
                    half4 ecology=SAMPLE_TEXTURE2D_GRAD(_ValleyBiome,sampler_LinearClamp,
                        (p.xz-_ValleyBiomeGrid.xy)*cellSize,scanPixel.x.xz*cellSize,scanPixel.y.xz*cellSize)*_ValleyBiomeGrid.w;
                    half root=ecology.a;
                    half bank=ecology.b*(1.-.5*root);
                    half organicMass=saturate(ecology.r*.71+ecology.g*.48);
                    half verge=saturate(organicMass*(.75+.46*stain)+.13*root);
                    half cover=saturate(max(input.uv.x*(1-.51*bank),verge))*slope;
                    wet=saturate(wet+.23*bank*(1.-clay)+.074*root);
                    litter=lerp(litter,Matter(ground*.78,.5)*1.48,.68);
                    half3 surface=lerp(gravel,litter,cover);
                    albedo*=surface*lerp(.66,1.11,stain)*lerp(1,.64,wet);
                    float filterWidth=max(length(ddx(ground)),length(ddy(ground)))/(.54+.23*_ValleyQuality.x);
                    float flecks=lerp(Noise(ground*73),.5,smoothstep(.004,.017,filterWidth));
                    float fallen=smoothstep(.69,.86,Noise(ground*float2(13,27)))*slope*(1-smoothstep(.02,.075,filterWidth));
                    albedo=albedo*(.78+.55*flecks)+fallen*half3(.12,.065,.019);
                    albedo*=lerp(half3(1,1,1),half3(.64,.93,.47),smoothstep(.58,.91,clay)*cover);
                    rough=lerp(.17+.09*flecks,.62,wet);
                    occlusion=lerp(.77,1,smoothstep(.09,.61,dot(surface,half3(.3,.59,.11))));
                    relief=dot(surface,half3(.3,.59,.11))*.032+flecks*.002+fallen*.006;
                    half scanned=FieldReach(p,43);
                    UNITY_BRANCH if(scanned>.001){
                        float2 metre=GroundFoot(p);
                        float bed=Noise(metre*.21+.51*stain);
                        FieldTap riverSoil=FieldFloor(scanPixel,metre,.574,0,bed);
                        // Canopy runoff accumulates at the drip line. The low
                        // greenery must not turn the whole bed into fine pine
                        // duff. Keep broad leaves in irregular pockets around
                        // mature stems, with exposed roots and stream shingle.
                        float crown=ecology.r;
                        float shelter=saturate(crown*1.33-.37*root);
                        float residueField=Noise(metre*.247+float2(6.41,12.13));
                        float patches=.72*residueField+.28*(1-bed)+.19*(1-shelter)+.20*bank+.10*root;
                        float seed=Noise(metre*.92+stain*1.1);
                        bool needle=patches>.681;
                        FieldTap organic=FieldFloor(scanPixel,metre,.637,needle?2:1,seed);
                        // The displacement images have distinct black levels.
                        // Remove their measured median before a height mix.
                        organic.height+=needle?.230:.033;
                        UNITY_BRANCH if(abs(patches-.681)<.108){
                            FieldTap other=FieldFloor(scanPixel,metre,.637,needle?1:2,seed);
                            other.height+=needle?.033:.230;
                            float plate=abs(patches-.681);
                            float boundary=.5+plate*6.24;
                            float blend=smoothstep(0,1,boundary+2.95*(organic.height-other.height)*(1-smoothstep(.032,.108,plate)));
                            organic=FieldBlend(other,organic,blend);
                        }
                        float density=saturate(cover*(.73+.39*bed)+.22*shelter*slope-.29*bank*(1.-root));
                        float barkLitter=smoothstep(.18,.804,density+.24*(seed-.46)+
                                             (organic.height-riverSoil.height+.069)*1.61);
                        FieldTap bedLayer=FieldBlend(riverSoil,organic,barkLitter);
                        half3 soilRGB=lerp(bedLayer.rgb,dot(bedLayer.rgb,half3(.23,.67,.1)).xxx,.17);
                        float soilWet=saturate(max(wet,.83*_HwayangWeather.x));
                        half3 target=soilRGB*input.cloudLight*(.73+.34*stain)*lerp(1,.53,soilWet);
                        albedo=lerp(albedo,target,scanned*.861);
                        half3 micro=half3(bedLayer.slope.x,0,bedLayer.slope.y);
                        n=normalize(n+(micro-dot(micro,n)*n)*(.72*scanned));
                        rough=lerp(rough,lerp(1-bedLayer.roughness,.67,soilWet),scanned);
                        occlusion=lerp(occlusion,.39+.61*bedLayer.ao,scanned);
                        relief=lerp(relief,(.009+bedLayer.height*.014)*(.77+.23*bedLayer.ao),scanned);
                    }
                    // The opaque bed has no second air/rock highlight below
                    // the water sheet. Keep a thin wet lip on exposed gravel.
                    float levelStation=-p.z-(p.x-_ValleyDrop.x)*_ValleyDrop.y;
                    half bankLevel=_CreekLower*(1-saturate((levelStation-_ValleyDrop.z)/max(.01,_ValleyDrop.w-_ValleyDrop.z)));
                    half beneath=(1-smoothstep(-.15,.035,p.y-bankLevel-_HwayangWeather.y))*saturate(bank*1.7);
                    rough=lerp(rough,.13,beneath);
                    // Combined root shade, sheltered moss and silt approaching the shore.
                    occlusion*=1-.19*root;
                    albedo*=lerp(half3(1,1,1),half3(.68,.94,.51),ecology.g*clay*slope);
                    albedo*=lerp(half3(1,1,1),half3(1.16,1.05,.9),bank*(1.-wet));
                    half deposit=saturate(min(input.pavingEdge.x,-input.pavingEdge.y))*(1-smoothstep(.30,.53,p.y));
                    if(deposit>0)
                    {
                        half grit=Noise(p.xz*93);
                        half3 sand=lerp(half3(.37,.296,.186),half3(.54,.449,.306),stain);
                        sand*=.55+grit*.34+gravel*.78;
                        albedo=lerp(albedo,sand*input.cloudLight*lerp(1,.58,wet),deposit);
                        relief=lerp(relief,grit*.0014+gravel.g*.008,deposit);
                    }
                }
                else if (_Kind==2 || _Kind==89)
                {
                    half3 stone=Stone(p,n);
                    // Grove cover shares the upland palette. Its separate
                    // meshes do not inherit a water line when fractured.
                    half river=_Kind==89?0:step(1.5,input.pavingEdge.x);
                    half natural=_Kind==89?1:step(1.5,abs(input.pavingEdge.x));
                    float2 q=p.xz+p.y*float2(.41,-.73);
                    float weather=Noise(q*.66);
                    half moss=smoothstep(.54,.81,weather)*saturate(.4+n.y*.63);
                    float stain=Noise(q*3.1);
                    float mineral=Noise(p.xz*27+p.y*float2(19,29));
                    float band=p.y*1.65+p.x*.32+p.z*.18+weather*.52+stain*.08;
                    float seam=abs(frac(band)-.5);
                    float2 split=q*float2(.82,1.74);
                    float joint=abs(frac(dot(split,float2(.46,.38))+.17*weather+
                        .055*Noise(q*4.2)+.013*Noise(q*15))-.5);
                    float fracture=(1-smoothstep(.004,.023+fwidth(joint),joint))*smoothstep(.28,.66,stain);
                    half layers=(1-smoothstep(.01,.067,seam))*(1-river);
                    half wet=river*(1-smoothstep(.015,.31,p.y-input.pavingEdge.y+(stain-.5)*.14));
                    half3 granite=lerp(half3(.38,.403,.427),half3(.65,.604,.504),weather);
                    granite*=.79+.34*Noise(q*1.49)+.13*Noise(q*10.7);
                    half3 slope=lerp(half3(.158,.148,.14),half3(.255,.181,.127),Noise(q*.33));
                    half3 baseStone=lerp(slope,granite,river);
                    half grain=dot(stone,half3(.30,.58,.12));
                    half3 rock=baseStone*(.82+grain*.38+stain*.18)*lerp(.81,1.17,mineral);
                    rock*=lerp(half3(1,1,1),half3(.47,.67,.32),moss*(1-river*.84));
                    rock*=(1-.32*fracture-.29*layers)*(1-.51*wet);
                    albedo=lerp(albedo*stone*lerp(.86,1.11,mineral),rock*input.cloudLight,natural);
                    relief=grain*.008+mineral*.004-natural*(fracture*.006+layers*.012);
                    // Discontinuous dark seepage along exposed, steep joints.
                    float trickle=Noise(q*.16+p.xz*3.7);
                    half seep=natural*(1-river)*smoothstep(.67,.81,trickle)*saturate(1-abs(n.y)*1.7)*smoothstep(.28,.61,weather);
                    albedo*=1-.28*seep;
                    rough=lerp(.26,.76,max(wet,seep));
                    half scanWeight=FieldReach(p,_Kind==89?19:62)*natural;
                    UNITY_BRANCH if(scanWeight>.001)FieldRock(scanPixel,p,scanWeight,max(max(wet,seep),.87*_HwayangWeather.x),
                        river,n,albedo,occlusion,rough);
                }
                else
                #endif
                if ((_Kind==52 || _Kind==62) && input.uv.x< -1)
                {
                    n*=IS_FRONT_VFACE(front,1,-1);
                    albedo*=half3(.62,.49,.38)*(.79+.43*Noise(p.xz*37.4));
                    rough=.129;
                    occlusion=.82;
                }
                else if (_Kind==4 || _Kind==51 || _Kind==52 || _Kind==62)
                {
                    half4 leaf=1;
                    if(_Kind!=52 && _Kind!=62)
                    {
                        leaf=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv);
                        if(_Kind==4)clip(leaf.a-_Cutoff);
                    }
                    n*=IS_FRONT_VFACE(front,1,-1);
                    if(_Kind==52 || _Kind==62)
                    {
                        float2 blade=input.uv;
                        half detail=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,float2(.415,.725)+blade*float2(.065,.047)).g;
                        half midrib=1-smoothstep(.007,.025+fwidth(blade.x),abs(blade.x-.5));
                        float diagonal=blade.y*5.6-abs(blade.x-.5)*1.42;
                        half veins=1-smoothstep(.026,.08+fwidth(diagonal),abs(frac(diagonal+.5)-.5));
                        veins*=saturate(1-abs(blade.x-.5)*1.6);
                        leaf.rgb=half3(.24,.42,.12)*(.79+.42*detail);
                        float wear=(Noise(blade*7.13+floor(p.xz*3))-.5)*.084;
                        half margin=smoothstep(.38,.48,abs(blade.x-.5)+wear);
                        leaf.rgb*=half3(1+.16*margin,1+.022*margin,1-.13*margin);
                        leaf.rgb*=1+.21*midrib+.10*veins;
                    }
                    if(_Kind==62)leaf.rgb*=half3(.61,.69,.54);
                    albedo*=leaf.rgb*((_Kind==52 || _Kind==62)?lerp(.82,1.09,input.uv.y):lerp(.66,1.13,input.uv.y));
                    Light sun=GetMainLight(TransformWorldToShadowCoord(p));
                    half opposite=saturate(dot(-n,sun.direction));
                    half through=pow(saturate(dot(normalize(p-_WorldSpaceCameraPos),sun.direction)),2.2);
                    half leafLuma=dot(leaf.rgb,half3(.30,.59,.11));
                    half thickness=smoothstep(.06,.41,leafLuma);
                    emissions=albedo*half3(.98,1.21,.52)*sun.color*
                        (.027+.59*opposite*through*thickness*lerp(.12,1,sun.shadowAttenuation));
                    float species=Noise(p.xz*.074);
                    albedo*=lerp(half3(.77,.99,.68),half3(1.24,1.19,.77),species);
                    emissions+=albedo*half3(.16,.22,.082)*(.47+opposite);
                    rough=lerp(.18,.33,leafLuma);
                    occlusion=lerp(.65,1,input.uv.y);
                }
                else if (_Kind==3 || _Kind==54)
                {
                    half3 bark=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,float2(input.uv.x,p.y*.63)).rgb;
                    albedo*=bark;
                    float barkScale=Noise(float2(plane.x*49+p.y*2,p.y*4));
                    float grooves=Noise(float2(plane.x*25+Noise(plane*3)*2,p.y*2.1));
                    albedo=albedo*(.67+.59*barkScale)+half3(.044,.032,.021)*(.42+.58*barkScale);
                    half3 ridges=Matter(float2(plane.x+.026*grooves,p.y)*.93,float2(0,.5));
                    albedo*=(.58+.81*grooves)*clamp(.38+4.5*ridges,.42,1.81);
                    bark=lerp(bark,ridges,.74);
                    relief=dot(bark,half3(.3,.57,.13))*.026+.006*barkScale+.014*grooves;
                    half scanWeight=FieldReach(p,_Kind==3?36:14);
                    UNITY_BRANCH if(scanWeight>.001){
                        FieldBark(scanPixel,p,input.pavingEdge.x,_HwayangWeather.x,scanWeight,n,albedo,occlusion,rough);
                        albedo*=lerp(1,input.cloudLight,scanWeight*.87);
                        relief*=1-.86*scanWeight;
                    }
                }
                #if !defined(VALLEY_TREE)
                else if (_Kind==17 || _Kind==18 || _Kind==63)
                {
                    half3 fired=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,plane*3.9).rgb;
                    half3 aggregate=Matter(plane*.84,0);
                    float streak=Noise(plane*float2(8,.44));
                    albedo*=clamp(.61+aggregate*1.14+.165*streak,.65,1.32);
                    float mortar;
                    if(_Kind==18)
                    {
                        float2 cell=plane*float2(5.0,13.5);
                        cell.x+=frac(floor(cell.y)*.5);
                        float2 edge=.5-abs(frac(cell)-.5);
                        mortar=1-smoothstep(.023,.050+max(fwidth(cell.x),fwidth(cell.y))*.64,min(edge.x,edge.y));
                        albedo=lerp(albedo*(.52+fired*.76)*(.73+Hash(floor(cell))*.27),half3(.15,.135,.111),mortar*.66);
                        relief=.002*(1-mortar);
                    }
                    else
                    {
                        // Slide 17 U blocks. Route UVs are in metres. Shear the shared joint
                        // lines before indexing blocks so adjacent teeth fit at half offsets.
                        float2 course=input.uv/.110;
                        float pixel=max(fwidth(course.x),fwidth(course.y));
                        float fade=1-smoothstep(.18,.75,pixel);
                        float tooth=clamp(4*abs(frac(course.x+.18)-.5)-1,-.88,.88);
                        course.y+=tooth*.087;
                        course.x+=.082*clamp(4*abs(frac(course.y+.17)-.5)-1,-.88,.88);
                        float2 cell=float2(.5*course.x+frac(.5*floor(course.y)),course.y);
                        float2 edge=(.5-abs(frac(cell)-.5))*float2(.22,.11);
                        float gap=min(edge.x,edge.y);
                        float wear=Noise(input.uv*49);
                        float aa=min(.013,pixel*.055);
                        float joint=.00155+.0012*wear;
                        mortar=1-smoothstep(joint-aa,joint+.00065+aa,gap);
                        float bevel=smoothstep(.001,.0055+aa,gap);
                        half tone=Hash(floor(cell));
                        half grit=Noise(input.uv*157);
                        half3 cement=albedo*(.59+fired*.61)*lerp(.79,1.06,tone);
                        cement*=lerp(half3(.88,.91,.98),half3(1.06,.97,.84),Noise(input.uv*.9));
                        cement*=.91+.18*grit;
                        half3 soilJoint=half3(.066,.052,.037)*(.71+.61*wear)*input.cloudLight;
                        albedo=lerp(albedo*(.54+fired*.52),lerp(cement*(.78+.22*bevel),soilJoint,mortar),fade);
                        relief=fade*(.0028*bevel+.00038*grit);
                        mortar*=fade;
                        rough=.23;
                    }
                    if(_Kind==63)
                    {
                        float2 ground=p.xz;
                        float side=max(0,input.pavingEdge.x-abs(input.uv.x));
                        float edgeMetres=min(side,input.pavingEdge.y);
                        float disturbance=Noise(ground*.95)*.52+Noise(ground*4.1)*.31+Noise(ground*15)*.17;
                        float intrusion=lerp(.10,.56,disturbance*disturbance);
                        float buried=1-smoothstep(intrusion*.35,intrusion,edgeMetres);
                        float jointDirt=mortar*(1-smoothstep(.1,.9,edgeMetres))*.76;
                        half3 soil=SoilSample(TEXTURE2D_ARGS(_PaverGravel,sampler_PaverGravel),ground*.76);
                        half3 litter=SoilSample(TEXTURE2D_ARGS(_GroundCover,sampler_GroundCover),ground*.83);
                        half3 verge=lerp(soil,litter,smoothstep(.28,.75,disturbance));
                        verge*=lerp(.70,1.0,Noise(ground*.23));
                        float grit=Noise(ground*117);
                        albedo=lerp(albedo*(.89+.18*grit),verge,max(buried,jointDirt));
                        relief=lerp(relief+.0011*grit,.011*dot(verge,half3(.3,.59,.11)),buried);
                        rough=lerp(.23,.12,max(buried,jointDirt));
                    }
                }
                else if (_Kind==64)
                {
                    float2 ground=p.xz;
                    half3 litter=SoilSample(TEXTURE2D_ARGS(_GroundCover,sampler_GroundCover),ground*.83);
                    float wear=Noise(ground*1.44)*.54+Noise(ground*9.7)*.30+Noise(ground*36)*.16;
                    float embedded=smoothstep(.27,.73,wear);
                    float aggregate=Noise(ground*90);
                    half3 stone=albedo*lerp(.44,.74,aggregate);
                    albedo=lerp(stone,litter*.81,embedded*.91);
                    rough=.87;
                    relief=.003*aggregate;
                }
                else if (_Kind==21)
                {
                    float2 q=input.uv;
                    // Split the sheet into slower glassy channels and aerated streaks.
                    float lateral=p.x+.15*sin(q.y*4+p.x*2.4)+.05*sin(_Time.y+p.x*6+q.y*7);
                    float channel=Noise(float2(lateral*.74,.135*_Time.y));
                    float speed=lerp(1.15,2.02,channel);
                    float travel=q.y*(1.36-.30*saturate(q.y))-_Time.y*speed;
                    float ribbon=Noise(float2(lateral*2.6,travel*1.57));
                    float spray=Noise(float2(lateral*14,travel*5.8));
                    half foam=smoothstep(.29,.93,.45*ribbon+.24*spray+.31*channel);
                    half impact=smoothstep(.72,1.12,q.y)*(1-smoothstep(1.18,1.94,q.y));
                    foam=lerp(foam,.54+.45*spray,impact);
                    rough=.82+.16*spray;
                    if(q.y>1.16) clip((1-smoothstep(1.22,1.94,q.y))*foam-.075);
                    albedo=lerp(half3(.069,.115,.095),half3(.79,.85,.82),foam);
                    emissions=albedo*.20;
                }
                else if (_Kind==53)
                {
                    float3 eyeDir=GetWorldSpaceNormalizeViewDir(p);
                    half edge=pow(1-saturate(dot(n,eyeDir)),5);
                    // Less contrast across a water/glass boundary than an air/glass one.
                    float band=clamp(fwidth(p.y),.00065,.002);
                    half wet=_GlassWater.y*smoothstep(-band,band,_GlassWater.x-p.y);
                    half submerged=lerp(smoothstep(.0,.15,_ValleyImmersion),wet,_GlassWater.z);
                    float pixels=_GlassWater.w*_ScreenParams.y*UNITY_MATRIX_P._m11/max(.001,abs(TransformWorldToView(p).z));
                    half distant=submerged*_GlassWater.z*(1-smoothstep(6,27,pixels));
                    // Filter the narrow reflected lobe as the diameter falls below six pixels.
                    half tiny=distant*(1-smoothstep(2,6,pixels));
                    edge=lerp(edge,.048,tiny);
                    half f0=lerp(.04,.004,submerged);
                    half fresnel=f0+(1-f0)*edge;
                    Light key=GetMainLight(TransformWorldToShadowCoord(p));
                    half3 direct=key.color*key.shadowAttenuation*key.distanceAttenuation;
                    half3 sky=max(SampleSH(reflect(-eyeDir,n)),0);
                    half3 glint=direct*pow(saturate(dot(reflect(-eyeDir,n),key.direction)),110);
                    float2 screenUV=GetNormalizedScreenSpaceUV(input.positionCS);
                    float2 bend=TransformWorldToViewDir(n).xy*lerp(.0035,.0011,submerged)*(1-edge);
                    half3 transmitted=SampleSceneColor(saturate(screenUV-bend*(1-.85*distant)*(1-tiny)));
                    // Keep the coloured core legible. Highlights follow the scene light.
                    half back=pow(saturate(dot(-eyeDir,key.direction)),4);
                    half rimLight=back*smoothstep(.25,.9,1-saturate(dot(n,eyeDir)));
                    glint=lerp(glint,direct*pow(saturate(dot(reflect(-eyeDir,n),key.direction)),12)*.125,tiny);
                    glint*=1-.65*distant;
                    half waterEdge=submerged*smoothstep(.35,.92,1-saturate(dot(n,eyeDir)));
                    alpha*=saturate(.14*tiny+.105*distant+.16*waterEdge+lerp(.145,.10,submerged)+.61*fresnel+.15*rimLight+.24*saturate(dot(glint,half3(.21,.72,.07))));
                    rough=.965;
                    albedo*=half3(.19,.32,.29);
                    // Suppress glass seen across the water plane as the optical path grows.
                    float side=(_WorldSpaceCameraPos.y-_GlassWater.x)*(p.y-_GlassWater.x);
                    float path=abs(p.y-_GlassWater.x)/max(.12,abs(eyeDir.y));
                    if(_GlassWater.y>.5 && side<0)alpha*=.52*exp(-path*12);
                    emissions=transmitted*half3(.68,.90,.84)*(1-fresnel)+sky*fresnel+min(glint,3)*lerp(.46,.18,submerged)
                        +min(direct,2)*rimLight*half3(.23,.36,.32)
                        +waterEdge*half3(.09,.20,.18)*saturate(.25+n.y);
                }
                else if (_Kind==84)
                {
                    float2 uv=TransformWorldToObject(p).xy;
                    float2 edge=max(0,_PaneSize.xy-abs(uv));
                    half rim=1-smoothstep(.004,.042,min(edge.x,edge.y));
                    half streak=Noise(uv*float2(90,3))*.55+Noise(uv*float2(19,5))*.45;
                    half dust=saturate(rim*streak+.08*streak);
                    half grazing=pow(saturate(1-abs(dot(n,GetWorldSpaceNormalizeViewDir(p)))),4);
                    rough=.93-.36*dust;
                    albedo=lerp(half3(.21,.29,.31),half3(.48,.45,.37),dust);
                    alpha=.095+.52*grazing+.22*dust;
                    // Fluted privacy panes carry a diffuse milky body behind the glossy rim.
                    // Fade the fine surface grain to its mean below a pixel.
                    float2 cell=uv*float2(187,152);
                    float footprint=length(fwidth(cell));
                    if(_PaneSize.w>.5){
                        half textureWeight=1-smoothstep(.42,1.45,footprint);
                        half grain=(Noise(cell)-.5)*textureWeight;
                        half cloud=Noise(uv*float2(9,13))-.5;
                        half bevel=smoothstep(.002,.012,min(edge.x,edge.y));
                        rough=.39+.18*grain-.12*dust;
                        albedo=lerp(half3(.17,.24,.23),half3(.40,.50,.48)+grain*.135+cloud*.055,bevel);
                        albedo=lerp(albedo,half3(.38,.32,.24),dust*.48);
                        alpha=saturate(.605+.178*bevel+.13*grazing+.13*grain+.08*cloud+.11*dust);
                    }
                }
                else if (_Kind==6 || _Kind==24 || _Kind==32 || _Kind==41 || _Kind==48)
                {
                    half grazing=pow(1-abs(dot(n,GetWorldSpaceNormalizeViewDir(p))),3);
                    alpha*=_Kind==41 ? .72+grazing*.28 : _Kind==48 ? .42+grazing*.50 : .26+grazing*.65;
                    if(_Kind!=48)albedo=lerp(albedo,half3(.44,.57,.58),grazing);
                }
                else if (_Kind==23) albedo*=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
                else if (_Kind==33)
                {
                    half3 frame=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
                    half scan=.87h+.13h*sin(input.uv.y*750);
                    albedo=frame*half3(.71h,.86h,.81h)*scan;
                }
                else if (_Kind==37)
                {
                    float2 sootUV=(input.uv-.5)*2;
                    float uneven=Noise(input.uv*16)*.30+Noise(input.uv*49)*.15;
                    alpha*=1-smoothstep(.20,.91,length(sootUV)+uneven);
                    clip(alpha-.004);
                    albedo=half3(.020h,.017h,.014h)*(1+uneven);
                    rough=.09h;
                }
                else if (_Kind==42)
                {
                    float2 q=input.positionOS.xy*420.0+input.positionOS.z*float2(280.0,410.0);
                    float2 warp=float2(Noise(q*.095),Noise(q*.11+2.7))-.5;
                    float fiber=Noise(q*float2(.47,1.75)+warp*3.0)*.55+Noise(q*2.8)*.45;
                    float burl=Noise(q*.28+warp*3.0);
                    half figure=smoothstep(.22,.78,burl*.38+fiber*.62);
                    albedo*=lerp(half3(.45,.32,.27),half3(1.51,1.12,.91),figure);
                    rough=.69h;
                    relief=.00007*fiber;
                }
                else if (_Kind==50)
                {
                    float2 q=input.positionOS.xz*355.0+input.positionOS.y*float2(287.0,327.0);
                    float fibers=Noise(q)*.70+Noise(q*2.7+8.1)*.30;
                    albedo*=lerp(.37h,1.48h,smoothstep(.40,.65,fibers));
                    rough=.12h;relief=.00022*fibers;
                }
                else if (_Kind==43)
                {
                    float2 q=input.positionOS.xz*321.0+input.positionOS.y*float2(277.0,319.0);
                    float grain=Noise(q)*.067+Noise(q*.38)*.030;
                    float pinholes=0;
                    if(input.uv.x>10)
                    {
                        float2 cells=float2(input.uv.x-16.0,input.uv.y)*309.0;
                        pinholes=1-smoothstep(.073,.19,length(frac(cells)-.5));
                        pinholes*=1-smoothstep(.23,.86,length(fwidth(cells)));
                    }
                    albedo*=.949+grain-pinholes*.32;
                    rough=.31h;
                    relief=.00035*(.3+grain-pinholes*.24);
                }
                else if (_Kind==10 || _Kind==11 || _Kind==12 || _Kind==16 || _Kind==14 ||
                         _Kind==13 || _Kind==19 || _Kind==20 || _Kind==22 || _Kind==25 || _Kind==26 ||
                         _Kind==27 || _Kind==28 || _Kind==35 || _Kind==36 || _Kind==46)
                {
                    float2 surfaceUV=(_Kind==13 || _Kind==26) ? plane*float2(2.8,.64) :
                        _Kind==19 || _Kind==20 || _Kind==22 || _Kind==25 || _Kind==27 ? plane*1.55 : input.uv;
                    half3 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,surfaceUV).rgb;
                    albedo*=.63+tex*.46;
                    relief=dot(tex,half3(.3,.59,.11))*.011;
                    if(_Kind==26 || _Kind==28 || _Kind==35 || _Kind==36)
                    {
                        float2 q=_Kind==26 ? input.uv*float2(6.9,1.35) : input.uv*4.8;
                        q.y+=_Kind==26 ? Hash(float2(floor(q.x),3)) : 0;
                        float2 edge=.5-abs(frac(q)-.5);
                        float joint=smoothstep(.016,.038,min(edge.x,edge.y));
                        albedo*=lerp(.74,1,joint);
                    }
                }

                #endif
                #if !defined(VALLEY_TREE)
                // Local coordinates remain fixed as the camera crosses a window or a doorway.
                float3 offset=p-_HwayangOrigin.xyz;
                float2 roomXZ=float2(dot(offset.xz,_HwayangAxes.xy),dot(offset.xz,float2(-_HwayangAxes.y,_HwayangAxes.x)));
                float2 limits=_HwayangAxes.zw-abs(roomXZ);
                float edge=min(limits.x,limits.y);
                float room=smoothstep(-.18,.16,edge)*step(-.12,offset.y)*step(offset.y,_HwayangOrigin.w)*step(.1,_HwayangOrigin.w);
                [branch] if(_GlazeImpactA.w<0){
                    half3 cut=max(GlazeFracture(p,_GlazeImpactA),GlazeFracture(p,_GlazeImpactB));
                    half grit=Noise(p.xz*121+p.y*93);
                    half3 broken=lerp(half3(.36,.296,.217),half3(.67,.564,.438),grit);
                    albedo=lerp(albedo,broken,cut.z);
                    albedo*=1-.73*max(cut.x,cut.y);
                    rough=lerp(rough,.935,cut.z);
                    relief-=(.015+.01*grit)*cut.y+.004*cut.x;
                }
                half3 bounce=0;
                if(room>0){
                    float2 faceUV=abs(n.y)>.65?roomXZ:plane;
                    float plaster=Noise(faceUV*4.9)*.44+Noise(faceUV*86)*.56;
                    float storey=_HwayangOrigin.w>6?frac((offset.y+.008)/2.76)*2.76:offset.y;
                    float ambient=1-.32*exp(-max(0,edge)*7)-.25*exp(-abs(storey)*9)*(1-abs(n.y));
                    float lamp=pow(saturate(1-length(frac(roomXZ/4.3)-.5)*1.28),2);
                    bounce=half3(.35,.341,.33)*room*ambient*(.86+.48*lamp+.38*exp(-abs(edge)*.43));
                    if(_HwayangOrigin.w<6)bounce*=half3(.71,.58,.46);
                    if(_Kind!=33 && _Kind!=23 && _Kind!=84){
                        albedo*=(.862+.23*plaster)*(.69+.36*ambient);
                        if(_Kind==81 || _Kind==83){
                            half3 wood=Matter(plane*float2(.57,1.42),float2(.5,0));
                            albedo*=clamp(.62+wood*half3(1.4,2.7,4.4),.61,1.42);
                            relief+=wood.r*.003;
                        }
                        relief+=.00081*plaster;
                        if(n.y>.86 && abs(storey)<.12 && _HwayangOrigin.w>6 && _Kind!=81){
                            float2 courses=roomXZ/float2(.31,1.24);
                            courses.y+=floor(courses.x)*.5;
                            float2 jointUV=abs(frac(courses)-.5);
                            float joint=1-smoothstep(.001,.005,min(jointUV.x*.31,jointUV.y*1.24));
                            float traffic=Noise(roomXZ*.53)+.16*plaster;
                            float polish=smoothstep(.12,.74,traffic)*(1-joint);
                            float3 reflection=reflect(-GetWorldSpaceNormalizeViewDir(p),n);
                            float sheen=pow(saturate(1-reflection.y),3);
                            emissions+=half3(.064,.073,.086)*sheen*polish*ambient;
                            albedo*=(1-.26*joint)*(.83+.19*traffic);
                            rough=lerp(.34+.18*polish,.24,joint);
                            relief+=.001*(1-joint);
                        }
                    }
                }
                if(_Kind==84 || _Kind==6 || _Kind==24){
                    float3 ray=reflect(-GetWorldSpaceNormalizeViewDir(p),n);
                    emissions+=half3(.052,.082,.092)*smoothstep(-.08,.39,ray.y)*(.4+.6*Noise(ray.xz*18));
                }
                if(_Kind==0 || _Kind==13 || _Kind==17 || _Kind==18 || _Kind==26){
                    // Band-limit gravel relief so distant terrain does not shimmer on turns.
                    float footprint=max(length(ddx(plane)),length(ddy(plane)));
                    float nearby=1-smoothstep(.006,.029,footprint/(.54+.23*_ValleyQuality.x));
                    float chips=Noise(plane*28.7);
                    float fleck=Noise(plane*85.1)*(1-smoothstep(.002,.009,footprint));
                    float basinNoise=Noise(plane*.58+.12*chips);
                    float hollows=smoothstep(.33,.8,basinNoise+.14*(chips-.5));
                    albedo*=lerp(half3(1.06,1.02,.97),half3(.78,.81,.79),hollows);
                    albedo*=1+nearby*(.31*(chips-.48)+.16*fleck);
                    occlusion*=1-.13*nearby*(1-chips);
                    rough=clamp(rough+.12*hollows-.075*chips,.06,.78);
                    relief+=nearby*(.0031*chips+.00094*fleck);
                    float distPier=min(distance(p.xz,float2(-42.10,165.27)),distance(p.xz,float2(-331.60,-410.82)));
                    if(distPier<32 && p.y<6){
                        half3 ballast=Matter(plane*1.34,0);
                        float pits=Noise(plane*54)*.54+.46*ballast.g;
                        float runoff=Noise(plane*float2(6,.36)+pits*.042);
                        albedo*=clamp(.66+.92*ballast+.19*runoff,.61,1.24);
                        relief+=ballast.g*.005;
                        float wash=1-smoothstep(.12,.91,p.y+.19*Noise(plane*3));
                        albedo*= (.70+.36*pits+.21*Noise(plane*1.63))*lerp(half3(1,1,1),half3(.44,.52,.34),wash);
                        rough=.22+wash*.4;
                        relief+=.002*pits;
                    }
                    if(_Kind==13 || _Kind==26){
                        float wear=smoothstep(.69,.94,Noise(plane*float2(15,76)))*saturate(.5+n.y);
                        albedo=lerp(albedo,half3(.235,.155,.088),wear*.48);
                    }
                }
                #else
                half3 bounce=0;
                #endif
                if(relief>0)
                {
                    float3 dx=ddx(p),dy=ddy(p),a=cross(dy,n),b=cross(n,dx);
                    float determinant=dot(dx,a);
                    n=normalize(n-
                        sign(determinant)*(ddx(relief)*a+ddy(relief)*b)/max(abs(determinant),.0003));
                }

                #if !defined(VALLEY_TREE)
                // Mask fixtures by their room in the existing, rotated lodge frame.
                float2 bathXZ=abs(roomXZ);
                float bath=step(6,_HwayangOrigin.w)*step(2.7,offset.y)*room*
                    (1-smoothstep(1.93,2.12,bathXZ.x))*smoothstep(4.25,4.68,bathXZ.y);
                float3 tileTint=1;
                half3 porcelain=0;
                [branch] if(bath>0){
                    float wallY=frac((offset.y+.008)/2.76)*2.76;
                    float corner=min(abs(bathXZ.x-.09),abs(bathXZ.y-4.77));
                    float falloff=.65+.35*smoothstep(.02,.6,corner);
                    float foot=1-.38*exp(-wallY*7);
                    float2 wallNormal=abs(float2(dot(n.xz,_HwayangAxes.xy),dot(n.xz,float2(-_HwayangAxes.y,_HwayangAxes.x))));
                    float2 tilePlane=abs(n.y)>.7?roomXZ:float2(wallNormal.x>.94?bathXZ.y:bathXZ.x,wallY);
                    float2 grid=tilePlane/float2(.219,.216);
                    float2 groutDist=abs(frac(grid+.5)-.5);
                    float grout=1-smoothstep(.003,.014+min(.055,fwidth(grid.x)*.4),min(groutDist.x,groutDist.y));
                    float back=abs(_HwayangOrigin.z+112.466)<1?5.07:4.77;
                    float onSide=step(.995,wallNormal.x)*step(bathXZ.x,.15);
                    float onBack=step(.995,wallNormal.y)*step(abs(bathXZ.y-back),.13);
                    float flatWall=saturate(onSide+onBack+step(.98,n.y)*step(wallY,.04));
                    float enamel=saturate(5*(max(input.color.g,input.color.r)-min(input.color.r,input.color.g))-.4);
                    float patina=Noise(tilePlane*36)*.16+Noise(tilePlane*7)*.23;
                    tileTint=lerp(1,half3(.95,.965,1)*foot*falloff*(.78+patina)*(1-grout*flatWall*.45),bath);
                    albedo*=lerp(1,.58,enamel*bath);
                    bounce*=1-.72*bath;
                    emissions*=1-.83*bath;
                    // Broad ceiling light and contact shadows under the sanitary ware.
                    float2 floorXY=float2(bathXZ.x,bathXZ.y-back);
                    float bowl=length((floorXY-float2(1.344,.46))*float2(1.35,.92));
                    float pedestal=length(floorXY-float2(1.344,1.984));
                    float gap=max(0,min(min(bowl-.24,pedestal-.115),abs(floorXY.x-.964)-.047));
                    float ao=1-.61*exp(-gap*10-wallY*9);
                    float3 localLamp=float3(.95-bathXZ.x,2.45-wallY,back+1.07-bathXZ.y);
                    float2 lampXZ=localLamp.xz*sign(roomXZ);
                    float2 lampWorld=lampXZ.x*_HwayangAxes.xy+lampXZ.y*float2(-_HwayangAxes.y,_HwayangAxes.x);
                    float3 L=normalize(float3(lampWorld.x,localLamp.y,lampWorld.y));
                    float3 H=normalize(L+GetWorldSpaceNormalizeViewDir(p));
                    float spec=pow(saturate(dot(n,H)),63);
                    half3 ceramic=lerp(input.color,albedo,.16);
                    ceramic*=lerp(half3(.87,.94,1.03),half3(.85,1.01,1),enamel);
                    porcelain=ao*ceramic*(.54+.42*saturate(dot(n,L)))+spec*.18;
                    [branch] if(_GlazeImpactA.w>0){
                        half3 chip=max(GlazeFracture(p,_GlazeImpactA),GlazeFracture(p,_GlazeImpactB));
                        half grit=Noise(p.xz*237+p.y*141);
                        half3 rim=half3(.46,.374,.302)*(.81+.54*grit);
                        half damage=max(.91*chip.x,.97*chip.y);
                        porcelain=lerp(porcelain,rim,chip.z)*(1-.94*damage);
                        albedo=lerp(albedo,rim,chip.z)*(1-.94*damage);
                        bounce*=1-.93*damage;
                        relief-=.012*chip.y+.003*chip.x;
                    }
                    rough=lerp(rough,.46,bath);
                }
                float temple=1-smoothstep(3.25,4.8,min(distance(p.xz,float2(-139.78,-477.26)),distance(p.xz,float2(-130,-488.1))));
                float shrine=1-smoothstep(3.18,3.58,distance(p.xz,float2(-130,-488.1)));
                temple*=smoothstep(7.85,8.07,p.y)*(1-smoothstep(10.62+shrine*.6,11.12+shrine*.6,p.y));
                float gilding=0;
                [branch] if(temple>0){
                    float3 woodLocal=TransformWorldToObject(p);
                    float2 surface=abs(n.y)>.69?woodLocal.xz:float2(woodLocal.x+woodLocal.z,woodLocal.y);
                    float grainFine=Noise(surface*float2(6,93)+Noise(surface*5)*1.9);
                    float dust=Noise(surface*27)*.37+Noise(surface*96)*.38+.25*Noise(surface*3);
                    gilding=smoothstep(.13,.43,input.color.r-input.color.b)*smoothstep(.12,.38,input.color.g)*temple;
                    float carving=smoothstep(.12,.42,input.color.r-input.color.g);
                    albedo*=lerp(1,.46+.64*dust+.30*grainFine,temple);
                    albedo=lerp(albedo,half3(.41,.225,.073)*(.44+.82*dust),gilding*(1-.55*shrine));
                    rough=lerp(rough,.22+.12*carving+.28*gilding+.13*grainFine,temple);
                    emissions*=1-.87*temple;
                    bounce*=1-.53*temple;
                    occlusion*=1-temple*.36*(1-dust);
                }
                #else
                float gilding=0;
                #endif
                // Quarter overlays use real metres, so the aggregate and the
                // aggregate's wear keep their scale across adjacent chunks.
                [branch] if(_Kind==91 || _Kind==92)
                {
                    float2 uv=p.xz;
                    float fade=1-smoothstep(.011,.061,max(fwidth(uv.x),fwidth(uv.y)));
                    float stain=Noise(uv*.36);
                    float worn=Noise(uv*2.6+stain*1.3);
                    float loose=Noise(uv*24.3);
                    float grain=lerp(.46,Noise(uv*129+.7*loose),fade);
                    float grains=loose*.53+grain*.47;
                    float pit=smoothstep(.72,.9,grain)*fade;
                    float polish=smoothstep(.40,.79,stain+.23*(worn-.5));
                    float wash=_HwayangWeather.x;
                    float rain=wash*smoothstep(.27,.82,.4*stain+.53*worn+.07*grain);
                    if(_Kind==91){
                        albedo*=.63+polish*.34+grains*.57;
                        albedo+=.08*pit+.016*smoothstep(.72,.97,loose)*fade;
                        albedo*=lerp(half3(.94,.98,1.05),half3(1.14,.985,.89),worn);
                        rough=lerp(.168+.09*worn,.75,rain);
                    }else{
                        albedo*=.66+.38*grains+.19*worn;
                        albedo*=lerp(half3(1.13,1,.89),half3(.78,.856,.811),stain);
                        rough=lerp(.13+.043*worn,.64,rain);
                    }
                    float crest=(grains-.5)*.235*fade;
                    n=normalize(n+half3(crest,0,(grain-loose)*.093*fade));
                    albedo*=1-rain*.29;
                    emissions+=albedo*half3(.054,.057,.069);
                }
                [branch] if((_Kind==93 || _Kind==94) && p.x>1100)
                {
                    float2 project=abs(n.y)>.63?p.xz:float2(p.x+p.z,p.y);
                    float stain=Noise(project*.92);
                    float grain=Noise(project*17.6+stain);
                    albedo*=.857+.162*stain+.098*grain;
                    emissions+=albedo*half3(.06,.072,.083);
                    rough+=.12*grain;
                }
                // The root ball has no road verge textures or paving UV.
                [branch] if(_Kind==97)
                {
                    float3 stud=TransformWorldToObject(p);
                    float2 uv=stud.xz+float2(.62,-.72)*stud.y;
                    float lumps=Noise(uv*15.3);
                    float grit=Noise(uv*160.6);
                    float roots=Noise(uv*55.8+lumps*2);
                    float seam=smoothstep(.29,.86,.58*roots+.49*grit);
                    albedo=_BaseColor.rgb*(.35+.48*lumps+.34*roots+.49*grit);
                    albedo*=.57+.43*seam;
                    albedo+=half3(.073,.054,.032)*smoothstep(.79,.91,grit);
                    occlusion=lerp(.62,1.,seam);
                    rough=.12+.16*lumps-.07*grit;
                }
                [branch] if(_Kind==100)
                {
                    float3 localFurniture=TransformWorldToObject(p);
                    float2 planeUV=abs(n.y)>.65?localFurniture.xz:float2(localFurniture.x+localFurniture.z,localFurniture.y);
                    float wrinkle=Noise(planeUV*35.7);
                    float grain=Noise(planeUV*161+wrinkle);
                    float along=Noise(planeUV*float2(4,173)+Noise(planeUV*float2(4,11))*1.6);
                    float wood=smoothstep(.008,.1,albedo.r-albedo.b);
                    float rubbed=smoothstep(.62,.93,wrinkle+.28*grain);
                    albedo*=lerp(.81+.27*grain+.14*wrinkle,.752+.28*along+.19*grain,wood);
                    rough=lerp(.319+.22*rubbed,.386+.117*grain,wood);
                    emissions+=albedo*.047;
                    n=normalize(n+half3(.049*grain,-.021*wrinkle,.047*along)-.017);
                }
                [branch] if(_Kind==98)
                {
                    // Local projection keeps the minerals fixed on tumbling shards.
                    float3 stud=TransformWorldToObject(p);
                    float2 plank=abs(n.y)>.66?stud.xz:float2(stud.z+stud.x,stud.y);
                    float glaze=1-smoothstep(.026,.072,albedo.r-albedo.b);
                    float fibre=Noise(plank*float2(8,133)+Noise(plank*6)*1.2);
                    float grain=Noise(plank*59)+.46*Noise(plank*139);
                    float chalk=smoothstep(.67,.95,Noise(plank*12+grain*.5))*smoothstep(.58,1.13,grain);
                    float pore=1-smoothstep(.08,.32,grain);
                    float erosion=saturate(Noise(plank*4)*.45+.55*grain);
                    albedo*=lerp(.71+.37*erosion+.16*fibre,.81+.24*grain,glaze);
                    albedo+=.052*chalk*(1-glaze);
                    albedo*=1-.48*pore;
                    rough=lerp(.13,.29,glaze)+.055*erosion;
                    n=normalize(n-.0013*half3(ddx(grain),ddy(grain),.04));
                }
                [branch] if(_SootOrigin.w>0)
                {
                    float3 delta=p-_SootOrigin.xyz;
                    delta.y*=delta.y>0?.73:1.18;
                    float2 uv=p.xz+float2(.47,.81)*p.y;
                    float curl=Noise(uv*2.8)*.21+Noise(uv*12)*.11+Noise(uv*43)*.05;
                    float soot=1-smoothstep(.16,1,length(delta)/_SootOrigin.w+curl-.16);
                    albedo*=lerp(half3(1,1,1),half3(.16,.13,.10),soot);
                }
                InputData lighting=(InputData)0;
                lighting.positionWS=p;
                lighting.positionCS=input.positionCS;
                lighting.normalWS=n;
                lighting.viewDirectionWS=GetWorldSpaceNormalizeViewDir(p);
                lighting.shadowCoord=TransformWorldToShadowCoord(p);
                lighting.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);
                // Separate cool sky fill from warm reflected light on downward faces.
                half skyWeight=saturate(.5+.5*n.y);
                half3 indirect=lerp(half3(.082,.064,.049),half3(.073,.093,.122),skyWeight);
                lighting.bakedGI=max(0,SampleSH(n))+bounce+indirect*lerp(.57,1.,saturate(occlusion));
                lighting.shadowMask=half4(1,1,1,1);
                SurfaceData material=(SurfaceData)0;
                material.albedo=albedo;
                material.normalTS=half3(0,0,1);
                if(_HwayangWeather.x>.5 && n.y>.68 && (_Kind==0||_Kind==13||_Kind==17||_Kind==18||_Kind==22||_Kind==26)){
                    float2 q=p.xz*float2(.68,.37);
                    float pool=smoothstep(.55,.74,CloudNoise(q)*.79+.21*CloudNoise(q*3.7))*smoothstep(.87,.99,n.y);
                    float2 slope=normalize(n.xz+float2(.001,.001));
                    float2 flow=float2(dot(p.xz,slope),dot(p.xz,float2(-slope.y,slope.x)));
                    float run=(1-smoothstep(.03,.13,abs(sin(flow.y*2.7+CloudNoise(p.xz*.83)*3))))*(1-smoothstep(.925,.999,n.y));
                    float ripple=CloudNoise(p.xz*8-_Time.y*slope*4);
                    float water=saturate(pool+run);
                    material.albedo=lerp(material.albedo*.57,half3(.16,.21,.23)*(.65+ripple*.56),water*.71);
                    rough=lerp(.56,.985,water);
                    material.emission+=water*half3(.08,.108,.128)*ripple;
                }
                if(_HwayangWeather.x>.5 && (_Kind==6||_Kind==24||_Kind==32||_Kind==41||_Kind==84)){
                    float3 localNormal=normalize(TransformWorldToObjectNormal(n));
                    float2 pane=float2(abs(localNormal.x)>abs(localNormal.z)?input.positionOS.z:input.positionOS.x,input.positionOS.y);
                    float drops=RainGlass(pane*float2(13,1.45),_Time.y,8)+.56*RainGlass(pane*float2(24,2.6),_Time.y*1.32,31);
                    drops=saturate(drops)*(1-smoothstep(6,19,distance(_WorldSpaceCameraPos,p)));
                    alpha=lerp(alpha,.87,drops);
                    albedo=lerp(albedo,half3(.49,.67,.83),drops);
                    emissions+=half3(.16,.22,.28)*drops;
                    rough=lerp(rough,.99,drops);
                }
                // Reduce subpixel glints on distant bumpy terrain and curved polished trim.
                float3 nxAA=ddx(n),nyAA=ddy(n);
                float varianceAA=min(.12,.19*(dot(nxAA,nxAA)+dot(nyAA,nyAA)));
                material.smoothness=1-sqrt(saturate((1-rough)*(1-rough)+varianceAA));
                material.metallic=lerp(_Metallic,.64,gilding);
                material.occlusion=occlusion;
                material.alpha=alpha;
                // Preserve the flute response of the H3 and H3T sealed beams under power.
                half3 lampGlow=_Kind==99 ? _EmissionColor.rgb*(.115+input.color*1.18) : _EmissionColor.rgb;
                material.emission+=lampGlow+emissions+(_Kind==30 || _Kind==33 ? albedo*.83 : 0);
                half4 color=UniversalFragmentPBR(lighting,material);
                #if !defined(VALLEY_TREE)
                color.rgb*=1+.145*_HwayangExposure*room;
                [branch] if(bath>0){
                    float stained=step(.035,input.color.g-input.color.r);
                    float doorWood=step(.066,input.color.r-input.color.g)*step(.25,bathXZ.y-5.16)*step(1.72,bathXZ.x);
                    float3 diffuse=min(color.rgb,1.32)*.155+porcelain*.745;
                    diffuse*=lerp(1,half3(.28,.47,.49),stained);
                    diffuse*=lerp(1,.63,doorWood);
                    float blush=saturate(4*(input.color.r-input.color.g))*step(input.color.g,input.color.b+.08);
                    diffuse*=lerp(1,half3(1.11,.82,.91),blush);
                    color.rgb=lerp(color.rgb,lerp(tileTint,1,.18)*diffuse/(1+diffuse*.44),bath);
                }
                [branch] if(temple>0){
                    float3 muted=color.rgb*lerp(.91,1.07,shrine);
                    float3 frontNormal=normalize(float3(-.82,.36,.26));
                    float sunlit=saturate(dot(n,frontNormal));
                    muted*=lerp(.67,1.23,sunlit);
                    muted*=lerp(.66,1.08,smoothstep(.024,.29,dot(muted,half3(.3,.6,.1))));
                    float3 asset=TransformWorldToObject(p);
                    float3 axisUS=abs(asset);
                    float altarTop=(1-smoothstep(.75,.86,asset.y))*smoothstep(.57,.65,asset.y)*step(1.2,axisUS.z);
                    muted*=lerp(1,half3(1,.48,.31),altarTop*(1-shrine));
                    float opening=exp(-abs(asset.x+1.98)*1.04)*(1-shrine);
                    muted+=half3(.28,.19,.135)*opening*(.44+.56*sunlit)*saturate(1.25-asset.y*.26);
                    muted+=half3(.125,.041,.02)*altarTop*(.6+.4*n.y)*(1-shrine);
                    float giltFleck=Noise(asset.xy*122+asset.z*38)*.58+Noise(asset.yz*31)*.42;
                    muted*=1+gilding*(giltFleck-.5)*.86;
                    float2 candleOffset=axisUS.xz-float2(.53,1.59);
                    if(shrine>.5)candleOffset=float2(abs(asset.x-1.61*round(asset.x/1.61))-.51,axisUS.z-.98);
                    float candleRadius=length(float3(candleOffset,asset.y-lerp(1.293,1.104,shrine)));
                    float wax=smoothstep(.34,.65,input.color.r)*step(.18,input.color.g);
                    float3 sideLight=normalize(float3(-.62,.52,-.3));
                    float glint=pow(saturate(dot(n,normalize(sideLight+lighting.viewDirectionWS))),23);
                    muted+=half3(.28,.148,.054)*gilding*(.09+3.9*glint);
                    float3 reflected=reflect(-lighting.viewDirectionWS,n);
                    float glow=pow(saturate(dot(reflected,normalize(float3(-.72,.23,.65)))),16);
                    muted+=gilding*half3(.68,.39,.135)*glow;
                    muted*=1-.32*gilding*(1-saturate(.34+n.y*.73+sunlit*.48));
                    float window=pow(saturate(dot(reflected,normalize(float3(.48,.28,-.79)))),10);
                    muted+=half3(.69,.40,.10)*gilding*(1-shrine)*(window+.12*saturate(n.y));
                    muted+=albedo*half3(.65,.43,.25)*exp(-candleRadius*3.9);
                    muted+=half3(.41,.31,.19)*input.color*(.18+.48*shrine)*saturate(.76+.24*n.y);
                    float iconZone=step(.81,asset.y)*step(1.49,axisUS.z)*step(axisUS.z,2.32)*(1-shrine);
                    float falloff=smoothstep(-.35,.73,dot(n,normalize(float3(-.87,.33,.35))));
                    float leafGold=iconZone*gilding;
                    muted*=lerp(1,half3(1.08,.92,.75)*(.55+.82*falloff),leafGold);
                    muted+=half3(.42,.30,.12)*leafGold*pow(saturate(dot(reflected,normalize(float3(-.84,.19,-.41)))),39);
                    // Softer diffuse gilding across the continuous face, polished accents on the robe.
                    float faceScale=axisUS.x>.48?.78:1;
                    float3 bust=float3((axisUS.x-(axisUS.x>.48?.94:0))/faceScale,(asset.y-.79)/faceScale,(axisUS.z-1.985)/faceScale);
                    float skinArea=(1-smoothstep(.145,.17,abs(bust.x)))*smoothstep(.813,.863,bust.y)*(1-smoothstep(1.088,1.128,bust.y))*step(bust.z,-.05);
                    half3 softGold=half3(.63,.367,.132)*(.38+.56*sunlit+.1*giltFleck+.11*saturate(n.y));
                    muted=lerp(muted,softGold,skinArea*leafGold*.62);
                    float lum=dot(muted,half3(.3,.59,.11));
                    muted=lerp(muted,lum.xxx,.115+.135*shrine);
                    float rim=pow(1-abs(dot(n,lighting.viewDirectionWS)),2);
                    muted+=half3(.18,.096,.027)*gilding*(.28+rim);
                    float key=saturate(dot(n,normalize(float3(-.78,.58,.24))));
                    muted*=lerp(1,.81+.58*key+.12*n.y,skinArea*leafGold);
                    float robe=leafGold*(1-smoothstep(.74,.84,bust.y))*smoothstep(.197,.28,bust.y);
                    float fold=saturate(.57+.39*n.y+.19*key);
                    muted*=lerp(1,half3(1.05,.91,.74)*(.36+.85*fold+.35*giltFleck),robe);
                    muted+=half3(.34,.194,.057)*robe*pow(fold,7);
                    muted*=lerp(1,half3(1,.91,.70),leafGold);
                    // Sparse vertical staining under old gilding and at the robe seams.
                    float patina=Noise(asset.xy*float2(96,16)+asset.z*24);
                    muted*=1-leafGold*(.28*smoothstep(.68,.91,patina)+.15*(1-giltFleck));
                    muted+=half3(.095,.061,.03)*leafGold*(.4+.6*key);
                    float flame=(1-smoothstep(.011,.052,candleRadius))*wax;
                    muted+=half3(.14,.048,.009)*exp(-18*candleRadius);
                    muted=pow(max(muted,.0001),1.075);
                    color.rgb=lerp(color.rgb,muted/(1+.55*muted)+half3(1,.58,.18)*flame,temple);
                }
                #endif
                float haze=smoothstep(65,560,distance(p,_WorldSpaceCameraPos))*.22;
                color.rgb=lerp(color.rgb,half3(.38,.485,.565),haze);
                return half4(ValleyCloudLight(WaterLight28(MixFog(FieldFinish(color.rgb,p,n),input.fog),p),p,_HwayangWeather,_SkyClock),alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Photographed foliage shadows"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ VALLEY_TREE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _EmissionColor, _MirrorCenter, _PaneSize;
                float4 _FabricWind, _FabricTouch, _FabricPush;
                float4 _CanopyDistances, _CanopyEye;
                float _CanopyFade;
                float4 _GlassWater, _DiecastRoll;
                float _Kind, _Opacity, _Smoothness, _Metallic, _Cutoff, _Cull, _SrcBlend, _DstBlend, _ZWrite;
            CBUFFER_END
            float3 _LightDirection, _LightPosition;
            struct ShadowAttributes
            {
                float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct ShadowVaryings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float lodDistance:TEXCOORD1;};
            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ShadowVaryings output;
                RollDiecast(input.positionOS,input.normalOS,input.uv,_Kind,_DiecastRoll.xy);
                float3 local=CrownShape(input.positionOS.xyz);
                float3 p=WindPose(TransformObjectToWorld(local),local.y,input.uv,_Kind);
                float3 n=TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 light=normalize(_LightPosition-p);
                #else
                float3 light=_LightDirection;
                #endif
                output.positionCS=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,light)));
                output.uv=input.uv;
                output.lodDistance=CanopyDistance(_CanopyFade,_CanopyEye.xyz);return output;
            }
            half4 ShadowFrag(ShadowVaryings input):SV_Target
            {
                ClipCanopy(_CanopyFade,input.lodDistance,_CanopyDistances,input.positionCS.xy);
                if(_Kind==4)clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).a-_Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ VALLEY_TREE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _EmissionColor, _MirrorCenter, _PaneSize;
                float4 _FabricWind, _FabricTouch, _FabricPush;
                float4 _CanopyDistances, _CanopyEye;
                float _CanopyFade;
                float4 _GlassWater, _DiecastRoll;
                float _Kind, _Opacity, _Smoothness, _Metallic, _Cutoff, _Cull, _SrcBlend, _DstBlend, _ZWrite;
            CBUFFER_END
            struct DepthAttributes
            {
                float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct DepthVaryings {float3 positionWS:TEXCOORD2;float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float lodDistance:TEXCOORD1;};
            DepthVaryings DepthVert(DepthAttributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                DepthVaryings output;
                RollDiecast(input.positionOS,input.normalOS,input.uv,_Kind,_DiecastRoll.xy);
                float3 local=CrownShape(input.positionOS.xyz);
                if(_FabricWind.x>0)
                {
                    float drape=saturate((local.y-_FabricWind.y)*_FabricWind.z);
                    float phase=dot(local.xz,float2(4.1,3.6))+_Time.y*3.7+_FabricWind.w;
                    local+=input.normalOS*_FabricWind.x*drape*(sin(phase)*.64+sin(phase*1.57)*.36);
                    float age=_Time.y-_FabricTouch.w;
                    float proximity=1-saturate(distance(input.positionOS.xyz,_FabricTouch.xyz)*5);
                    local+=_FabricPush.xyz*proximity*proximity*sin(age*22)*saturate(1-age*3.3);
                }
                float3 p=WindPose(TransformObjectToWorld(local),local.y,input.uv,_Kind);
                output.positionCS=TransformWorldToHClip(p);output.uv=input.uv;output.positionWS=p;
                output.lodDistance=CanopyDistance(_CanopyFade,_CanopyEye.xyz);return output;
            }
            half4 DepthFrag(DepthVaryings input):SV_Target
            {
                ClearForeground(_Kind,input.positionWS,input.positionCS.xy);
                ClipCanopy(_CanopyFade,input.lodDistance,_CanopyDistances,input.positionCS.xy);
                if(_Kind==4)clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).a-_Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
