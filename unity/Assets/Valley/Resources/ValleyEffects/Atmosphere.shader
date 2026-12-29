Shader "Valley/Atmosphere"
{
    Properties
    {
        _Mode("Particle type", Float) = 0
        _Softness("Depth fade distance", Float) = 0.2
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _Softness;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS:POSITION;
                half4 color:COLOR;
                float2 uv:TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 world:TEXCOORD1;
                float depth:TEXCOORD2;
                half fog:TEXCOORD3;
                float3 jetNormal:TEXCOORD4;
                half4 color:COLOR;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                if(_Mode < -1.5){
                    float t=v.positionOS.z;
                    float phase=t*72-_Time.y*47;
                    float2 axis=v.positionOS.xy;
                    float wave=sin(phase+axis.x*4)+.61*sin(phase*2.7+axis.y*6)+.41*cos(phase*4-axis.x*9);
                    float bend=sin(phase*.54+axis.y*2.7);
                    float radius=_Mode < -2.5 ? (.18+.88*sin(t*2.98))*(1-.68*t) : .029+1.24*t;
                    v.positionOS.xy=radius*(axis*(.83+.153*wave+.08*bend)+.15*float2(sin(phase*.45),cos(phase*.57)));
                    o.jetNormal=TransformObjectToWorldDir(float3(axis,0));
                }else o.jetNormal=0;
                o.world=TransformObjectToWorld(v.positionOS);
                o.positionCS=TransformWorldToHClip(o.world);
                o.depth=-TransformWorldToView(o.world).z;
                o.fog=ComputeFogFactor(o.positionCS.z);
                o.uv=v.uv;
                o.color=v.color;
                return o;
            }
            float Noise(float2 p)
            {
                float2 cell=floor(p), g=frac(p);
                g=g*g*(3-2*g);
                float4 n=frac(sin(dot(cell,float2(11.81,35.13))+float4(0,11.81,35.13,46.94))*43758.54);
                return lerp(lerp(n.x,n.y,g.x),lerp(n.z,n.w,g.x),g.y);
            }
            half4 Frag(Varyings input):SV_Target
            {
                float2 uv=input.uv;
                float edgeDistance=_Mode < -1.5 ? .055 : _Softness;
                float2 p=uv*2-1;
                float radial=length(p);
                float opacity=0;
                half3 color=input.color.rgb;
                if(_Mode < -1.5){
                    float t=uv.y;
                    float3 n=normalize(input.jetNormal);
                    float facing=abs(dot(n,GetWorldSpaceNormalizeViewDir(input.world)));
                    float2 q=float2(t*24-_Time.y*29,dot(n,float3(3,6,4)));
                    float swirl=Noise(q)+.44*Noise(q*2.7+2.1);
                    float lobes=Noise(q*float2(3,1.4)+swirl*2.2);
                    float edge=facing+.43*(swirl-.76)+.34*(lobes-.5)-.24*t-.36*t*t;
                    color=lerp(half3(1.48,.16,.009),half3(2,1.23,.31),smoothstep(.02,.53,edge));
                    color=lerp(color,half3(3.4,2.95,2.43),smoothstep(.52,.91,edge));
                    opacity=smoothstep(.03,.59,edge)*(1-smoothstep(.51,1,t))*(.58+.35*lobes);
                    opacity*=saturate(input.depth*4);
                }
                else if(_Mode<2.5)
                {
                    float2 q=p*3.5+input.world.xz*.31+float2(.0,-_Time.y*(_Mode<1.5 ? 3.9 : .36));
                    float curl=Noise(q*.71+float2(3.7,9.1));
                    float billow=.55*Noise(q+curl*.72)+.32*Noise(q*2.2)+.13*Noise(q*4.7);
                    float edge=radial+(.52-billow)*.77;
                    float bounds=1-smoothstep(.86,1,max(abs(p.x),abs(p.y)));
                    if(_Mode<-.5)
                    {
                        float heat=1-smoothstep(.22,1.08,edge);
                        float radialGlow=exp(-3.6*radial*radial);
                        color=lerp(half3(1.5,.25,.018),half3(3.1,2.62,1.78),heat*heat);
                        opacity=bounds*(.66*heat+.21*radialGlow)*(.84+.16*curl);
                    }
                    else if(_Mode<.5)
                    {
                        float heat=(1-smoothstep(.06,.97,edge))*(.64+.55*curl);
                        opacity=(1-smoothstep(.32,1,edge))*(.71+.29*billow)*bounds;
                        color=lerp(half3(.84,.105,.013),half3(1.82,1.39,.63),smoothstep(.1,.81,heat));
                    }
                    else if(_Mode<1.5)
                    {
                        float spine=(curl-.5)*.59*uv.y;
                        float width=lerp(.84,.08,pow(saturate(uv.y),.82))*(.63+.68*billow);
                        float tongue=abs(p.x-spine)+(.47-billow)*.32;
                        float tip=.76+.22*curl;
                        // Dense sprites flattened against the ground otherwise share a
                        // straight seam. Reuse the plume field for an uneven ember bed.
                        float bed=(.54-billow)*.13+(curl-.5)*.08;
                        edgeDistance*=lerp(1.0,3.4,saturate(input.depth*.105))*(1.33-.64*billow);
                        opacity=(1-smoothstep(width*.52,width,tongue))*smoothstep(max(0,bed),.205+bed,uv.y)
                            *(1-smoothstep(tip-.17,tip,uv.y))*bounds;
                        float heat=(1-smoothstep(width*.06,width*.77,tongue))*(1-smoothstep(.22,.88,uv.y));
                        color=lerp(half3(.77,.068,.011),half3(1.76,1.20,.45),smoothstep(.03,.89,heat));
                    }
                    else
                    {
                        opacity=(1-smoothstep(.14,1,edge))*(.37+.63*billow)*bounds;
                        color*=.38+billow*.91+uv.y*.20;
                    }
                }
                else if(_Mode<3.5)
                {
                    float drop=length(float2(p.x/lerp(.67,1,smoothstep(-.83,.46,p.y)),p.y));
                    // Thin, translucent centre and a pair of narrow glints on the curved rim.
                    float glint=1-smoothstep(.035,.31,length((p-float2(-.31,.41))*float2(1.4,.84)));
                    float rim=smoothstep(.44,.77,drop);
                    float catchlight=smoothstep(.26,.83,p.x-p.y);
                    float key=saturate(dot(_MainLightColor.rgb,float3(.2126,.7152,.0722))*.73);
                    opacity=(1-smoothstep(.72,1,drop))*(.19+.31*rim+.48*glint+.21*catchlight);
                    color=color*(.54+.38*rim)*(.45+.55*key)+(.19*catchlight+.94*glint)*_MainLightColor.rgb;
                }
                else if(_Mode<4.5)
                {
                    float mist=1-saturate(dot(p,p));
                    opacity=mist*mist;
                }
                else
                {
                    opacity=1-smoothstep(.07,.96,radial);
                    color=lerp(color*.76,half3(1.64,1.11,.43),opacity);
                }
                float2 screen=GetNormalizedScreenSpaceUV(input.positionCS);
                float scene=LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams);
                float fade=saturate((scene-input.depth)/edgeDistance);
                if(_Mode>.5 && _Mode<1.5)fade=fade*fade*(3-2*fade);
                opacity*=(_Mode < -1.5 ? 1 : input.color.a)*fade;
                if(_Mode>2.5 && _Mode<4.5) opacity*=smoothstep(.14,.49,input.depth);
                clip(opacity-.006);
                return half4(MixFog(color,input.fog),opacity);
            }
            ENDHLSL
        }
    }
}
