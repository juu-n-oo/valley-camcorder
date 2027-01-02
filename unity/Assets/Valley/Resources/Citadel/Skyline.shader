Shader "Valley/Outlying fronts"
{
    Properties
    {
        [HideInInspector] _Eddies("Periodic turbulence", 3D) = "white" {}
        [HideInInspector] _Front("Layer, seed, onset, lifetime", Vector) = (0,0,0,1)
        [HideInInspector] _Moment("Battle seconds", Float) = 0
        [HideInInspector] _Budget("Ray samples", Float) = 24
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-12" }
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            ZWrite Off
            ZTest LEqual
            Cull Back
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PlumeVertex
            #pragma fragment PlumePixel
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Shaders/ValleyRangeFog.hlsl"

            TEXTURE3D(_Eddies);
            SAMPLER(sampler_Eddies);
            float4 _HwayangWeather;
            CBUFFER_START(UnityPerMaterial)
            float4 _Front;
            float _Moment;
            float _Budget;
            CBUFFER_END

            struct Vertex { float3 local:POSITION;float2 param:TEXCOORD0; };
            struct View
            {
                float4 pos:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 world:TEXCOORD1;
                float3 curve:TEXCOORD2;
                float fog:TEXCOORD3;
            };
            float2 Eddies(float3 at)
            {
                return SAMPLE_TEXTURE3D_LOD(_Eddies,sampler_Eddies,at,0).rg;
            }
            View PlumeVertex(Vertex v)
            {
                View o;
                float t=v.param.x;
                float age=_Moment-_Front.z;
                float3 p=v.local;
                o.curve=float3(v.param,0);
                if(_Front.x==4){
                    // A continuous wake. Its leading edge accelerates, with the
                    // older strip widening and losing its shape in the crosswind.
                    float travel=saturate(age/_Front.w);
                    float tip=travel*(.53+.47*travel);
                    float behind=max(0,tip-t);
                    float fade=behind+max(0,age-_Front.w)*.19;
                    float2 wave=Eddies(float3(t*1.88,_Moment*.056,_Front.y))-.5;
                    p.xz*=.68+min(3.7,2.2*fade);
                    p.xz+=wave*(.7+fade*6.1);
                    p.x+=sin(t*3.14159)*5.1+fade*3;
                    p.xz*=1-smoothstep(tip,tip+.02,t);
                    o.curve.z=tip;
                }
                if(_Front.x==5){
                    float q=saturate(age/_Front.w);
                    p*=.18+.95*(1-(1-q)*(1-q));
                    p.y-=q*q*.27;
                }
                o.local=p;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 PlumePixel(View i):SV_Target
            {
                float mode=_Front.x;
                float seed=_Front.y;
                float age=_Moment-_Front.z;
                float dist=length(i.world-_WorldSpaceCameraPos);
                float rain=saturate(_HwayangWeather.w);
                float visibility=1-smoothstep(.2,1,rain)*smoothstep(700,4100,dist);
                if(mode==4){
                    float diff=i.curve.z-i.curve.x;
                    clip(diff);
                    float ageTail=max(0,age-_Front.w);
                    float light=(1-smoothstep(.003,.039,diff))*(1-smoothstep(0,.11,ageTail));
                    float2 w=Eddies(i.local*.32+float3(seed,age*.13,seed));
                    float a=saturate(.72-.37*diff+(.27-w.x)*.74)*(1-smoothstep(.31,4.8,ageTail+diff*1.14));
                    float3 smoke=ValleyRangeFog(half3(.71,.677,.55)*(.45+.55*w.g),i.fog,dist,rain,true);
                    float3 glow=light*float3(6.1,2.47,.38);
                    return half4((a*smoke+glow)*visibility,saturate(a+light)*visibility);
                }
                if(mode==5){
                    float life=age/_Front.w;
                    float k=saturate(1-life*(.96+.62*i.curve.y));
                    float amp=smoothstep(.12,.65,i.curve.x)*k*visibility;
                    return half4(amp*half3(3.7,1.12,.16),amp);
                }

                // Entrance and exit of the view ray through the Blender domain.
                // The camera remains outside every fire even at full altitude.
                float3 ray=normalize(i.local-TransformWorldToObject(_WorldSpaceCameraPos));
                float3 dst=(1-i.local*sign(ray))/max(abs(ray),.00001);
                float span=min(dst.x,min(dst.y,dst.z));
                int steps=mode>=2?15:(int)_Budget;
                float stepLength=max(.0001,span/steps);
                float jitter=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711,.00584))));
                float3 at=i.local+ray*(stepLength*(.32+.36*jitter));
                float3 delta=ray*stepLength;
                float3 offset=float3(seed,seed*.47,seed*.33);
                float life=saturate(age/_Front.w);
                float3 sum=0;
                float coverage=0;
                float daylight=saturate(dot(_MainLightColor.rgb,float3(.28,.55,.17))*.56);
                float3 haze=ValleyRangeFog(half3(0,0,0),i.fog,dist,rain,true);
                float3 sun=normalize(_MainLightPosition.xyz+float3(.001,.001,.001));
                float air=exp2(-dist*.000108);
                float breath=sin(_Moment*.247+seed)*.07+sin(_Moment*.647+seed*.8)*.042;
                float burn=(mode==0?.064:mode==1?.121:.84)+breath*(mode==2?.77:.18);
                [loop] for(int j=0;j<steps;j++,at+=delta){
                    float h=saturate(at.y*.5+.5);
                    float3 dye;
                    float mass;
                    if(mode==3||mode==6){
                        // The pressure front grows before the denser soot rolls
                        // upward. The same volume provides a soft exhaust head.
                        bool exhaust=mode==6;
                        float3 rel=at;
                        rel.y-=exhaust?0:life*.43-.16;
                        float d=length(rel);
                        float r=exhaust?.87:.16+.58*(1-exp(-age*3));
                        if(d>r+.2)continue;
                        float2 whirl=Eddies(rel*.55+offset-float3(0,age*.27,0));
                        float lobe=d+(whirl.x-.48)*.46;
                        float hot=exhaust?1:exp(-2.35*age);
                        float core=saturate(1-lobe/r);
                        float3 light=float3(7.2,1.35,.11)*hot*core+
                            float3(8,5.6,2.55)*(1-smoothstep(.008,.14,age))*core;
                        float trail=exhaust?1:1-smoothstep(.38,1,life);
                        mass=(exhaust?core*core:saturate((r-lobe)*3.5)*trail)*stepLength*4;
                        dye=haze+air*(light+lerp(.024,.129,whirl.y)*daylight);
                    }else{
                        // Buoyant eddies move up through a slower, sheared
                        // envelope. Shape and illumination are sampled in 3D.
                        bool front=mode==2;
                        float speed=front?.61:(mode==1?.071:.043);
                        float2 shift=(front?float2(.23,.09):float2(.72,.22))*(h*h*1.03-.47);
                        float2 centred=at.xz-shift;
                        float3 p=float3(centred.x,h*(front?1.26:1.75),centred.y);
                        float3 uv=p*float3(.45,.52,.43)+offset;
                        uv.y-=_Moment*speed;
                        float2 macro=Eddies(uv);
                        float2 warp=Eddies(uv*1.91+float3(macro.y*.14,_Moment*.027,macro.x*.21));
                        float2 eddy=front?macro:Eddies(uv*float3(.62,1.12,.68)+float3(seed*.13,.08,0));
                        float2 roll=centred+(macro-.5)*(.3+.18*h)+(eddy-.5)*(.16+.21*h);
                        // Ascending pockets broaden, fold back and break up near
                        // the cap. Keep the lit side and core spatially coherent.
                        float fold=eddy.x*.59+macro.y*.41;
                        float radius=front?(.87-.71*h):(.225+.448*sqrt(h)+(.11+.32*h)*(fold-.4));
                        float edge=length(roll*float2(front?.78:1,1));
                        if(edge>radius+.35)continue;
                        float grain=Eddies(uv*4.61+float3(warp.y*.18,0,warp.x*.2)).x;
                        float density=(radius-edge)*2.32+(macro.x-.49)*.83+(warp.x-.46)*.73+(grain-.5)*.59;
                        density+=front?(warp.y-.51)*h*.91:(eddy.y-.47)*.77;
                        float skirt=smoothstep(0,.214,1-max(abs(at.x),abs(at.z)));
                        float top=1-smoothstep(.53+.25*fold,.985,h+.068*(.5-macro.x));
                        float stress=saturate(density*1.92)*top*skirt*smoothstep(0,.055,h);
                        if(stress<=.001)continue;
                        float3 rim=normalize(float3(roll.x,warp.y-.18,roll.y)+.001);
                        float shade=saturate(.12+dot(rim,sun)*.58+.49*warp.y+.46*grain-.65*density);
                        float soot=saturate(.29+.98*density+.32*eddy.y-.35*shade);
                        float scatter=lerp(mode==0?.083:.16,mode==0?.003:.029,soot)*(.19+.81*daylight);
                        float heat=1-smoothstep(burn*.17,burn*(.54+macro.y*.84+warp.y*.22),h);
                        float glow=heat*saturate(.13+warp.x*.94+macro.y*.61-h*.37);
                        float g2=glow*glow;
                        float3 ember=float3(3.82,.72,.041)*g2+float3(1.48,1.21,.21)*(g2*g2*g2*glow);
                        float3 smoke=scatter*float3(1.07,1,.97)+.0025;
                        float absorb=soot*(mode==0?.83:front?.26:.58)*(1-.72*rain);
                        dye=haze*(1-absorb)+air*(smoke+ember+float3(.36,.045,.002)*heat);
                        mass=stress*stepLength*(front?2.48:mode==0?6.14:4.07);
                    }
                    float alpha=saturate(mass)*(1-coverage);
                    coverage+=alpha;
                    sum+=dye*alpha;
                    if(coverage>.987)break;
                }
                return half4(sum*visibility,coverage*visibility);
            }
            ENDHLSL
        }
    }
}
