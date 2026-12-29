Shader "Valley/Balcony plaster and glass"
{
    Properties
    {
        [HideInInspector] _YardCut("Chip",Vector)=(0,0,0,0)
        [HideInInspector] _YardImpulse("Force",Vector)=(0,0,0,0)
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
                float4 _BaseColor, _YardCut, _YardImpulse;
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
                // Flexible panels give under a local hit. Only a damaged
                // instance gets a nonzero impulse from its owner.
                float3 delta=v.p.xyz-_YardCut.xyz;
                float dent=saturate(1-dot(delta,delta)*5.38);
                float3 bend=_YardImpulse.xyz*dent*dent*_YardImpulse.w*.059*_YardCut.w;
                o.pos=TransformObjectToWorld(v.p.xyz+bend);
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
                }else if(type==16){
                    // Interlocking stretcher bond on the barrier walk. Keep
                    // the stagger out of the derivatives used for filtering.
                    float2 course=plane*float2(4.92,9.67);
                    float2 aa=max(.002,fwidth(course));
                    course.x+=frac(.5*floor(course.y));
                    float2 brick=frac(course)-.5;
                    float block=CloudHash(floor(course));
                    float2 seam=abs(brick)-.5;
                    seam.x+=.065*(1-smoothstep(.13,.28,abs(brick.y)))-.025;
                    float2 joints=smoothstep(-.035-aa,-.006,seam)*saturate(.23/aa);
                    float grout=saturate(max(joints.x,joints.y));
                    c*=lerp(.75,1.17,block)*(.731+.22*mineral+.3*grain);
                    c=lerp(c,half3(.063,.053,.035),grout*.72);
                    c=lerp(c,c*half3(.56,.76,.48),smoothstep(.57,.84,residue)*(.22+.68*grout));
                    n=normalize(n+float3(-brick.x*joints.x*1.08,0,-brick.y*joints.y*1.4)*nearby);
                    gloss=lerp(.248,.076,grout);
                }else if(type==17){
                    float fleck=CloudNoise(plane*242.15);
                    // Old rubber surface with chalking, and a little grit
                    // exposed by foot traffic instead of glossy painted tile.
                    c*=.68+.38*mineral+.278*residue+.22*(grain-.5);
                    c=lerp(c,half3(.229,.185,.144),smoothstep(.675,.831,mineral)*residue);
                    c+=.069*smoothstep(.64,.835,fleck)*micro;
                    n=normalize(n+float3(grain-.5,0,fleck-.5)*.233*micro);
                    gloss=.12+.066*mineral;
                }else if(type>=24&&type<=28){
                    // Poured terrazzo, painted skim coat, glazed dado,
                    // woven door mat, and the 300 mm common-hall tile.
                    // The outdoor binder and play court retain groups 16/17.
                    wash=0;
                    float2 grid=plane*(type==28?3.333333:1.666667);
                    float2 aa=max(.001,fwidth(grid));
                    float2 delta=abs(frac(grid+.5)-.5);
                    float2 joint=(1-smoothstep(.002,.009+aa,delta))*saturate(.077/aa);
                    float rim=max(joint.x,joint.y);
                    float textureGrain=grain-.5;
                    if(type==24||type==28){
                        float2 scale=plane*117.48;
                        float2 cell=floor(scale);
                        float2 chip=frac(scale)-.5;
                        float fleck=CloudHash(cell);
                        float edge=dot(abs(chip),float2(.73,1.19))-.04*fleck;
                        float density=1-smoothstep(.12,.284,edge);
                        float shards=(fleck-.52)*density*micro;
                        float seams=rim*(type==28?.64:.18);
                        c*=(.922+.09*mineral+.044*residue+.081*textureGrain+.774*shards)*(1-.54*seams);
                        if(type==28)c*=.945+.11*CloudHash(floor(grid));
                        n=SafeNormalize(n+float3(chip.x,0,chip.y)*shards*.35);
                        gloss=.342+.103*mineral-.169*seams;
                        occlusion=1-.137*seams;
                    }else if(type==27){
                        float2 braid=cos(plane*float2(1640,635));
                        float nap=braid.x*.081+braid.y*.112;
                        c*=.68+.302*residue+.202*mineral+nap*micro;
                        gloss=.097;
                        occlusion=.79;
                    }else{
                        float chalk=CloudNoise(plane*float2(.83,4.74)+.16*residue);
                        c*=.915+.081*mineral+.059*grain;
                        c*=1-(type==26?.22:.127)*smoothstep(.51,.93,chalk)*residue;
                        n=SafeNormalize(n+float3(textureGrain,.18,-textureGrain)*(.12*nearby));
                        gloss=(type==26?.383:.116)+.058*mineral;
                    }
                    glow+=c*half3(.039,.036,.024);
                }else if(type>=120){
                    // ABS, elastomer, steel pins and enamel inlays. Part
                    // identity is written in the first UV by the asset.
                    metal=type==122?.83:0;
                    gloss=(type==123?.42:type==122?.68:type==121?.17:.32)+.064*(grain-.5);
                    float pearl=FieldNoise(plane*340)-.5;
                    n=normalize(n+half3(.066*pearl,.018*pearl,-.053*pearl)*micro);
                    float caseSoil=saturate((.084-i.local.y)*11.9);
                    c*=.969+.06*grain;
                    c=lerp(c,half3(.114,.084,.052),caseSoil*(.08+.34*residue));
                    occlusion=lerp(1,.72,caseSoil);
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
                [branch] if(_YardCut.w>.001){
                    float3 local=i.local-_YardCut.xyz;
                    float r=length(local);
                    float2 q=abs(n.y)>.65?local.xz:float2(local.x+local.z,local.y);
                    float f=FieldNoise(q*43.8);
                    float tear=(.037+.197*_YardCut.w)*(.53+.84*f);
                    float chip=1-smoothstep(.54*tear,tear,r);
                    float edge=1-smoothstep(.01,.051,abs(q.y+q.x*.35+.025*(f-.5)));
                    float scratch=edge*(1-smoothstep(.07,.364,r))*step(.22,_YardCut.w);
                    half3 raw=lerp(half3(.244,.12,.047),half3(.235,.244,.225),step(.6,_YardImpulse.w));
                    c=lerp(c,raw*(.47+f),saturate(.93*chip+.61*scratch));
                    n=SafeNormalize(n+_YardImpulse.xyz*(chip-.7*scratch)*.349*_YardCut.w);
                    gloss=lerp(gloss,.464,chip);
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
                half polish=lerp(gloss,.9,wash*saturate(n.y+.15)*.41);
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
