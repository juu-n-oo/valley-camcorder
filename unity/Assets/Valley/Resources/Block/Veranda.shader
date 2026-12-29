Shader "Valley/Balcony plaster and glass"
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
                float type=round(i.optical.z);
                half gloss=.183,metal=0,occlusion=1;
                half3 c=i.pigment.rgb,glow=0;
                float2 chart=i.optical.xy;
                float2 plane=abs(n.y)>.65?p.xz:float2(abs(n.x)>abs(n.z)?p.z:p.x,p.y);
                float pixel=max(fwidth(plane.x),fwidth(plane.y));
                float nearby=1-smoothstep(.008,.076,pixel);
                float micro=1-smoothstep(.0023,.014,pixel);
                float wash=saturate(_HwayangWeather.x);
                float mineral=CloudNoise(plane*.78);
                float residue=CloudNoise(plane*float2(7.34,.874)+.33*mineral);
                float grain=lerp(.478,CloudNoise(plane*75.46),nearby);
                [branch] if((type>=1&&type<=4)||type==8){
                    // Separate glazing, aluminium divider and privacy treatments.
                    // Keep micro detail filtered at oblique angles and in flight.
                    float grazing=pow(saturate(1-dot(n,v)),3);
                    float2 d=min(chart,1-chart);
                    float edge=smoothstep(0,.036,min(d.x,d.y));
                    float3 ray=reflect(-v,n);
                    half3 reflected=GlossyEnvironmentReflection(ray,p,.23,1,GetNormalizedScreenSpaceUV(i.clipPos));
                    reflected=max(reflected,.36*max(SampleSH(ray),0));
                    half3 skyline=lerp(half3(.045,.067,.043),half3(.39,.54,.61),smoothstep(-.16,.46,ray.y));
                    glow+=min(2,reflected+.22*skyline)*(.135+.29*grazing)*edge;
                    gloss=.807-.09*residue;
                    metal=.086;
                    float voids=1-smoothstep(.025,.087,min(d.x,d.y));
                    occlusion=1-.36*voids;
                    c*=.75+.24*edge+.046*mineral;
                    if(type==2){
                        float fold=sin(chart.x*77+sin(chart.y*5.43)*.8);
                        c*=.98+.115*fold+.081*sin(chart.x*39+chart.y);
                    }else if(type==3){
                        float blinds=smoothstep(.33,.74,frac(plane.y*19));
                        c*=1+nearby*(blinds-.44)*.214;
                    }else if(type==4){
                        float2 mesh=abs(frac(plane*118)-.5);
                        float strands=1-smoothstep(.054,.2,min(mesh.x,mesh.y));
                        c*=.878-.145*strands*micro;gloss-=.147;
                    }
                    if(wash>.12&&nearby>.1){
                        float2 tile=plane*float2(28,4.5);
                        float speed=CloudHash(float2(floor(tile.x),7));
                        tile.y-=_Time.y*(.65+.39*speed);
                        float2 bead=(frac(tile)-float2(.5,.5))*float2(1,4);
                        float drop=1-smoothstep(.052,.153,length(bead));
                        glow+=.205*wash*nearby*drop;
                    }
                }else if(type==5){
                    float2 uv=chart-.5;
                    uv.x=uv.x*1.68+.224;
                    float r=length(uv);
                    float grid=cos(uv.y*131);
                    float vents=lerp(.54,.5+.5*cos(r*127),nearby);
                    float fan=smoothstep(.057,.104,r)*(1-smoothstep(.392,.438,r));
                    c*=1-.73*fan+.26*fan*vents;
                    c*=1-step(.341,uv.x)*(.28+.22*grid*nearby);
                    gloss=.366;metal=.28;
                }else if(type==6){
                    gloss=.586+.16*grain;metal=.61;
                    c*=.89+.108*mineral+.12*grain;
                }else if(type==12){
                    c*=.58+.42*nearby*(.5+.5*cos(plane.y*117));metal=.376;
                }else if(type==13){
                    glow+=half3(.24,.189,.146);
                }else{
                    float powder=.859+.129*mineral+.14*grain;
                    float streak=saturate((residue-.581)*2.53)*smoothstep(.32,.77,mineral);
                    c*=powder*(1-.136*streak);
                    float dirt=1-smoothstep(.28,1.7,i.local.y+.165*residue);
                    c*=1-dirt*.268;
                    gloss=.115+.098*residue+.036*mineral;
                    if(type==7||type==11||type==9||type==10){
                        float2 grid=plane*(type==9?float2(4.56,12.07):type==11?float2(4.13,6.329):type==10?float2(3.14,3.14):float2(1.087,2.179));
                        if(type==9)grid.x+=floor(grid.y)*.5;
                        float2 delta=abs(frac(grid+.5)-.5);
                        float2 aa=max(fwidth(grid),.002);
                        float2 seam=(1-smoothstep(.004,.019+aa,delta))*saturate(.095/aa);
                        float grout=max(seam.x,seam.y);
                        c=lerp(c*(.934+.115*CloudHash(floor(grid))),type==9?half3(.322,.279,.235):c*.501,grout*.79);
                        c*=1+.18*(grain-.5);
                        gloss+=type==9?0:.135;
                    }
                    float relief=grain*nearby-.5*nearby;
                    n=normalize(n+half3(.061*relief,.088*relief,.095*relief));
                }
                c*=1-.123*wash;
                glow+=c*half3(.042,.048,.067);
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
                color=lerp(color,half3(.38,.485,.565),smoothstep(65,560,distance(p,_WorldSpaceCameraPos))*.22);
                half3 surface=WaterLight28(MixFog(FieldFinish(color,p,n),i.pigment.a),p);
                return half4(ValleyCloudLight(surface,p,_HwayangWeather,_SkyClock),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
}
