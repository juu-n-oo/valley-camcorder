Shader "Valley/Neighbouring district"
{
    Properties
    {
        [HideInInspector] _BaseColor("Base", Color)=(1,1,1,1)
        [HideInInspector] _BaseMap("Albedo", 2D)="white"{}
        [HideInInspector] _Summit("Summit origin and enable",Vector)=(0,0,0,0)
        [HideInInspector] _Hinterland("Land cover", 2D)="white"{}
        [HideInInspector] _Cull("Cull", Float)=2
        [HideInInspector] _ZWrite("Depth", Float)=1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Along
            #pragma fragment District
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../ValleyEffects/SummerClouds.hlsl"
            #include "../../Shaders/FieldFinish.hlsl"
            #include "../../Shaders/ValleyRangeFog.hlsl"
            TEXTURE2D(_Hinterland);
            SAMPLER(sampler_Hinterland);
            float4 _HwayangWeather;
            float _SkyClock;
            float4 _Summit;
            struct Input {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 c:COLOR;};
            struct Vary {
                float4 clipPos:SV_POSITION;
                float3 p:TEXCOORD0;
                float2 uv:TEXCOORD1;
                half3 n:TEXCOORD2;
                half4 tone:TEXCOORD3;
                half3 indirect:TEXCOORD4;
            };
            Vary Along(Input i){
                Vary o;
                o.p=TransformObjectToWorld(i.p.xyz);
                o.clipPos=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(i.n);
                if(_Summit.z>.5&&i.uv.x>-6&&i.uv.x< -2){
                    // Blender supplies a shared radial vector at the crown rim.
                    // Use it for ambient and direct light on both sides of a seam.
                    float2 radius=i.uv+float2(4,0);
                    o.n=normalize(half3(radius.x,.76,radius.y));
                }
                o.uv=i.uv;
                o.tone=half4(SRGBToLinear(i.c.rgb),ComputeFogFactor(o.clipPos.z));
                o.indirect=max(0,SampleSH(o.n))+.086;
                return o;
            }
            half4 District(Vary i):SV_Target{
                half3 n=normalize(i.n);
                half3 c=i.tone.rgb;
                float d=distance(_WorldSpaceCameraPos,i.p);
                float2 width=max(float2(.003,.003),fwidth(i.uv));
                half lit=0;
                half water=0;
                UNITY_BRANCH if(i.uv.x< -10){
                    // Broad 4 m colour samples are independent of the lit ground
                    // polygons. Sector borders share the same U and V, including LODs.
                    float2 uv=float2(i.uv.x+32,i.uv.y);
                    float2 p=i.p.xz-float2(1500,300);
                    float seam=max(max(-610-p.x,p.x-590),max(-392-p.y,p.y-598));
                    float reach=max(abs(p.x),abs(p.y-128));
                    float amount=smoothstep(7,92,seam)*(1-smoothstep(3150,4000,reach));
                    if(_Summit.z>.5){
                        float2 local=i.p.xz-_Summit.xy;
                        seam=max(max(-136-local.x,local.x-152),max(-212-local.y,local.y-304));
                        reach=max(abs(local.x),abs(local.y));
                        amount=smoothstep(5,69,seam)*(1-smoothstep(7350,8150,reach));
                    }
                    half3 plot=SAMPLE_TEXTURE2D(_Hinterland,sampler_Hinterland,uv).rgb;
                    c=lerp(c,plot,amount);
                    if(_Summit.z>.5){
                        // Water is the only blue-dominant land-cover class in
                        // Range.png. Respect its filtered edges along each inlet.
                        water=amount*smoothstep(.016,.064,plot.b-plot.r);
                        // Subdivide the shadow of a wood at the scale of the
                        // neighbouring canopies rather than at triangle scale.
                        half green=saturate(16*(c.g-max(c.r,c.b)));
                        half groves=FieldNoise(i.p.xz*.058+i.p.y*.024);
                        half canopy=FieldNoise(i.p.xz*.22+groves*.64);
                        c*=1+green*((groves-.5)*.54+(canopy-.5)*.38);
                        n=normalize(lerp(n,normalize(n+half3(groves-.5,.13,canopy-.5)),.38*green));
                        half band=FieldNoise(i.p.xz*.0062);
                        half wind=FieldNoise(i.p.xz*float2(.011,.054)+float2(_Time.y*.023,band));
                        half3 lake=lerp(half3(.034,.145,.17),half3(.113,.325,.4),.59*band+.41*wind);
                        c=lerp(c,lake,water);
                        n=normalize(lerp(n,half3(0,1,0),water));
                    }
                    c*=1-.16*saturate(_HwayangWeather.x)*saturate(n.y);
                }else if(i.uv.x>2){
                    // Bay counts come from the real size of each facade.
                    // Integrate repeated frames into the glass at long range.
                    float2 uv=frac(i.uv);
                    float2 extent=abs(uv-float2(.5,.565));
                    float2 lo=float2(.413,.326);
                    float2 glazed=1-smoothstep(lo-width*.6,lo+width*.6,extent);
                    float frame=max(.0,1-smoothstep(.012,.024+width.x*.6,extent.x));
                    float clear=1-smoothstep(.1,.56,max(width.x,width.y));
                    float pane=lerp(.483,glazed.x*glazed.y*(1-frame*clear*.9),clear);
                    float curtain=GrainHash(floor(i.uv)+floor(i.p.xz/96))*clear+.49*(1-clear);
                    half facing=saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.p)));
                    half3 glass=lerp(half3(.048,.094,.099),half3(.228,.278,.265),curtain);
                    glass+=half3(.074,.151,.19)*(1-facing);
                    c=lerp(c*(1-.16*clear*smoothstep(.79,1,uv.y)),glass,pane);
                    lit=pane*(.15+.26*(1-facing));
                    if(_Summit.z>.5){
                        // Retain broad stair cores, stacked balconies and the
                        // shaded line under each slab as the bay pattern recedes.
                        float section=frac((i.uv.x-4)*.235);
                        half endWall=1-smoothstep(.095,.19,abs(section-.5));
                        half balcony=1-smoothstep(.061,.164+width.y*.35,abs(uv.y-.1));
                        // Retain the much wider horizontal bands of the
                        // window rows when a window is only a pixel wide.
                        half nearby=1-smoothstep(.36,1.17,width.y);
                        half ribbon=1-smoothstep(.19,.32+width.y*.12,abs(uv.y-.56));
                        c=lerp(c,glass*half3(.77,.84,.91),nearby*ribbon*.69);
                        c=lerp(c,i.tone.rgb*.86,nearby*endWall*.7);
                        c*=1-nearby*balcony*.49;
                        lit*=.68+.18*facing;
                    }
                }else{
                    // Break up broad earth colours in exactly the same world
                    // coordinates used for the slopes on either side of the map.
                    half leaf=saturate(6*(c.g-max(c.r,c.b)));
                    float v=FieldNoise(i.p.xz*.085)-.5;
                    c*=1+v*lerp(.10,.3,leaf);
                    if(_Summit.z>.5&&leaf>.026){
                        // The distant oak and pine masses overlap the instanced
                        // forest. Break up broad polygon faces without cutout cards.
                        float2 crown=i.p.xz+float2(.51,-.4)*i.p.y;
                        half lobe=FieldNoise(crown*.46);
                        half tuft=FieldNoise(crown*1.47+lobe*.71);
                        half visible=1-smoothstep(240,1210,d);
                        half branch=FieldNoise(crown*.167+float2(.015,.055)*i.p.y);
                        half cluster=FieldNoise(crown*.067+branch*.85);
                        c*=1+(.42*(lobe-.5)+.37*(tuft-.5))*visible
                             +.53*(branch-.5)+.31*(cluster-.5);
                        half3 up=normalize(half3(branch-.5,.87,cluster-.5)+
                            half3(lobe-.5,0,tuft-.5)*visible);
                        n=normalize(lerp(n,up,.6+.15*visible));
                    }
                    c*=1-.16*saturate(_HwayangWeather.x)*saturate(n.y);
                }
                Light light=GetMainLight(TransformWorldToShadowCoord(i.p));
                half3 diffuse=light.color*(saturate(dot(n,light.direction))*light.shadowAttenuation*.31831);
                half3 color=c*(i.indirect+diffuse+lit);
                // The reservoir reflects the sky above the near bank, while
                // the diffuse bed still responds to cloud and time of day.
                if(water>0){
                    half sky=1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.p)));
                    half3 reflected=lerp(half3(.10,.244,.338),half3(.277,.482,.59),sky*sky);
                    color=lerp(color,reflected*saturate(i.indirect+light.color*.46),.59*water);
                }
                color=lerp(color,half3(.38,.485,.565),smoothstep(65,560,d)*(_Summit.z>.5?lerp(.22,.105,smoothstep(620,1700,d)):.22));
                half3 shade=FieldFinish(color,i.p,n);
                half3 finish=ValleyRangeFog(shade,i.tone.a,d,_HwayangWeather.w,_Summit.z>.5);
                return half4(ValleyCloudLight(finish,i.p,_HwayangWeather,_SkyClock),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
}
