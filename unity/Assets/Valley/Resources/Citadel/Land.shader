Shader "Valley/Gyejok summit"
{
    Properties
    {
        _BaseColor("Surface",Color)=(1,1,1,1)
        _BaseMap("Colour",2D)="white"{}
        _Micro("Normal XY, occlusion, roughness",2D)="white"{}
        _Path("Gravel",2D)="black"{}
        _TrailGrain("Gravel surface",2D)="white"{}
        _Litter("Leaves and stones",2D)="black"{}
        _LitterGrain("Litter surface",2D)="white"{}
        _Bed("Surface",Float)=0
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
            #include "../../Shaders/ValleyRangeFog.hlsl"
            #include "../../Shaders/Immersion28.hlsl"
            #include "../ValleyEffects/SummerClouds.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Micro);
            TEXTURE2D(_Path); TEXTURE2D(_TrailGrain);
            TEXTURE2D(_Litter); TEXTURE2D(_LitterGrain);
            CBUFFER_START(UnityPerMaterial)
                float _Bed;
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
                o.optical=float3(v.uv,0);
                o.pigment=half4(SRGBToLinear(v.c.rgb)*_BaseColor.rgb,ComputeFogFactor(o.clipPos.z));
                return o;
            }
            half4 Frag(V i):SV_Target{
                half3 n=normalize(i.normal);
                float3 p=i.pos;
                half3 v=GetWorldSpaceNormalizeViewDir(p);
                half3 an=abs(n);
                float2 ground=i.local.xz;
                // Vertical stones have metre-space grain on their exposed
                // faces. Trail width is measured on the walking surface.
                bool top=_Bed<.5||an.y>max(an.x,an.z);
                bool east=an.x>an.z;
                float2 q=top?ground:east?i.local.zy:i.local.xy;
                float2 uv=q*(_Bed<.5?.44:.88);
                float2 alt=float2(.57*uv.x+.82*uv.y,.82*uv.x-.57*uv.y)*.676+float2(.336,.275);
                half wash=saturate(_HwayangWeather.x);
                half swath=FieldNoise(ground*.079);
                half patchTone=FieldNoise(q*.394+swath*.64);
                half grit=FieldNoise(q*3.95);
                half blendWeight=smoothstep(.21,.78,patchTone)*.93;
                float texelSpan=max(length(ddx(uv)),length(ddy(uv)));
                half contact=1-smoothstep(.013,.164,texelSpan);
                // Apply the same coordinate change to the scan and its relief.
                // Each packed map is linear RGBA, including the roughness channel.
                half3 surf=lerp(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb,
                    SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,alt).rgb,blendWeight);
                half4 primary=SAMPLE_TEXTURE2D(_Micro,sampler_BaseMap,uv);
                half4 secondary=SAMPLE_TEXTURE2D(_Micro,sampler_BaseMap,alt);
                half biasXY=_Bed<.5?.5:.558;
                half2 tn2=secondary.rg-biasXY;
                half2 tn=2*lerp(primary.rg-biasXY,half2(.57*tn2.x+.82*tn2.y,.82*tn2.x-.57*tn2.y),blendWeight);
                half2 aoR=lerp(primary.ba,secondary.ba,blendWeight);
                half occlusion=lerp(1,aoR.x,.41+.41*contact);
                half gloss=saturate(.084+.49*(1-aoR.y));
                half metal=0;
                half3 c=i.pigment.rgb;
                half strength=.12+.67*contact;
                half value=dot(surf,half3(.24,.63,.13));
                if(_Bed<.5){
                    // Ground-space wear is generated from the same roads as the
                    // clearance field. Woodland and bare banks share the second UV.
                    half wood=saturate(-i.optical.y);
                    half broken=(patchTone-.5)*.85+(grit-.5)*.58*contact+(swath-.5)*.23;
                    half way=1-smoothstep(-1.25,.57,i.optical.x+broken);
                    half bank=saturate(i.optical.y-.6*way);
                    float2 walkUV=ground*.344+float2(.22,.73);
                    float2 crossUV=float2(ground.x*.8-ground.y*.6,ground.x*.6+ground.y*.8)*.289;
                    float2 leafUV=ground*.58+float2(.61,.38);
                    half3 gravel=lerp(SAMPLE_TEXTURE2D(_Path,sampler_BaseMap,walkUV).rgb,
                        SAMPLE_TEXTURE2D(_Path,sampler_BaseMap,crossUV).rgb,blendWeight);
                    half4 pathFine=SAMPLE_TEXTURE2D(_TrailGrain,sampler_BaseMap,walkUV);
                    half4 pathCross=SAMPLE_TEXTURE2D(_TrailGrain,sampler_BaseMap,crossUV);
                    half2 slopeCross=pathCross.rg-.5;
                    pathCross.rg=.5+half2(.8*slopeCross.x+.6*slopeCross.y,.8*slopeCross.y-.6*slopeCross.x);
                    pathFine=lerp(pathFine,pathCross,blendWeight);
                    half3 duff=SAMPLE_TEXTURE2D(_Litter,sampler_BaseMap,leafUV).rgb;
                    half4 duffFine=SAMPLE_TEXTURE2D(_LitterGrain,sampler_BaseMap,leafUV);
                    half3 grass=c*clamp(.245+value*2.95,.26,2.12);
                    grass*=lerp(half3(.86,.92,.91),half3(1.17,1.05,.86),swath);
                    half burnout=saturate((patchTone+.58*swath+.18*grit-1.08)*2.17);
                    grass=lerp(grass,surf*half3(.88,.83,.56),burnout*.54*(1-wood));
                    half3 soil=gravel*half3(1.11,.965,.79)*(.78+.35*swath+.19*(value-.25));
                    // Dark leaf litter along the trail shoulders, exposed banks, and
                    // a diminishing amount of detail as the trees meet the far hills.
                    half band=1-smoothstep(.02,1.64,abs(i.optical.x+broken));
                    half litter=saturate(bank*.84+band*(.36+.57*patchTone)+wood*(.57+.36*swath)+.09*way);
                    half3 stones=duff*lerp(half3(3.38,3.24,2.75),half3(1.03,1.41,1.06),wood);
                    c=lerp(lerp(grass,soil,way),stones,litter);
                    c=lerp(c,i.pigment.rgb,wood*(1-way)*(.22+.78*(1-contact)));
                    tn=lerp(lerp(tn,pathFine.rg*2-1,way),duffFine.rg*2-1,litter);
                    aoR=lerp(lerp(aoR,pathFine.ba,way),duffFine.ba,litter);
                    occlusion=lerp(1,aoR.x,.25+.55*contact);
                    gloss=.057+.43*(1-aoR.y)+way*(.038+.17*wash);
                    strength*=1-.24*way;
                }else if(_Bed<1.5){
                    // Mica, wet seams and lichen. Coping pieces and the face of
                    // each staggered course remain independently bevelled geometry.
                    half lichen=smoothstep(.79,1.19,swath*.38+patchTone*.72+.25*grit);
                    c=lerp(c,c*half3(.62,.81,.37),lichen);
                    c*=clamp(.33+4.26*value,.39,1.81)*(.921+.16*grit);
                    c+=.19*(surf-value)*contact;
                    // The close stones have real bevels. Their supporting
                    // wall remains when those details are culled. Match the
                    // colour and integrate the course lines over a pixel.
                    if(i.optical.y< -7){
                        float h=-i.optical.y-8;
                        float row=floor(h/.315);
                        float2 run=float2((i.optical.x+.37*row)*1.26,h/.315);
                        float2 edge=abs(frac(run)-.5);
                        float2 aa=max(float2(.025,.025),fwidth(run)*.65);
                        half2 ridge=1-smoothstep(.46-aa,.46+aa,edge);
                        half clear=1-smoothstep(.3,1.35,max(aa.x,aa.y));
                        half farWall=smoothstep(67,125,distance(p,_WorldSpaceCameraPos));
                        half blockShade=FieldNoise(floor(run)*6.377);
                        c*=lerp(1,1.97+(.66*(blockShade-.5)-.53*(1-ridge.x*ridge.y))*clear,farWall);
                    }
                    c=max(0,c);
                    gloss+=.059*grit;
                    strength*=.89;
                }else{
                    float2 water=ground*1.91+float2(.27,-.16)*_Time.y;
                    half a=FieldNoise(water)-.5;
                    half b=FieldNoise(1.42*water.yx-_Time.y*.63)-.5;
                    tn=half2(a,b);
                    half sky=pow(1-saturate(dot(v,n)),3);
                    half3 bed=half3(.028,.126,.107)*(1+a*.21+b*.14);
                    half3 reflection=lerp(half3(.121,.215,.167),half3(.367,.504,.58),
                        smoothstep(.15,.87,swath+a*.25));
                    c=lerp(bed,reflection,.27+.73*sky);
                    gloss=.84;metal=.19;strength=.133;occlusion=.92;
                }
                c*=1-wash*.24;
                half3 bumps=top?half3(tn.x,0,tn.y):east?half3(0,tn.y,tn.x):half3(tn,0);
                n=normalize(n+bumps*strength);
                half3 glow=c*half3(.057,.069,.081);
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
                half3 coat=ValleyRangeFog(FieldFinish(color,p,n),i.pigment.a,
                    distance(p,_WorldSpaceCameraPos),_HwayangWeather.w,true);
                half3 surface=WaterLight28(coat,p);
                return half4(ValleyCloudLight(surface,p,_HwayangWeather,_SkyClock),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
}
