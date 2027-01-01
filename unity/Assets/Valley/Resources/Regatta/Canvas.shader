Shader "Valley/Regatta"
{
    Properties
    {
        [HideInInspector] _BaseColor("Base", Color)=(1,1,1,1)
        [HideInInspector] _BaseMap("Albedo", 2D)="white"{}
        [HideInInspector] _Cull("Cull", Float)=2
        _Stain("Age",Range(0,1))=0
        _Pigment("Fabric",Color)=(1,1,1,1)
        _Burn("Burner",Range(0,1))=0
        _Signal("Monitor",Range(0,1))=1
        [HideInInspector] _ZWrite("Depth", Float)=1
        [HideInInspector] _SrcBlend("Source", Float)=1
        [HideInInspector] _DstBlend("Background", Float)=0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Along
            #pragma fragment Regatta
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../ValleyEffects/SummerClouds.hlsl"
            #include "../../Shaders/FieldFinish.hlsl"
            float4 _HwayangWeather;
            float _SkyClock;
            half _Stain,_Burn,_Signal;
            half4 _Pigment;
            struct Input {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 c:COLOR;};
            struct Vary {
                float4 clipPos:SV_POSITION;
                float3 p:TEXCOORD0;
                float2 uv:TEXCOORD1;
                half3 n:TEXCOORD2;
                half4 tone:TEXCOORD3;
                half3 indirect:TEXCOORD4;
                float3 local:TEXCOORD5;
            };
            Vary Along(Input i){
                Vary o;
                o.local=i.p.xyz;
                if (i.uv.x>32 && i.uv.x<35) {
                    float h=i.p.y;
                    float t=_Time.y*7.1;
                    float2 gust=float2(t+4*h,1.61*t-3.75*h);
                    float a=i.uv.x*3.141593;
                    float flicker=.58*sin(5*a-t*2+h*8)+.42*sin(9*a+3*t-h*16);
                    i.p.xz*=.83+.17*flicker+.18*h/2.9;
                    i.p.xz+=h*.063*sin(gust);
                    i.p.y*=.94+.112*flicker+.035*sin(2.7*t);
                }
                o.p=TransformObjectToWorld(i.p.xyz);
                o.clipPos=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(i.n);
                o.uv=i.uv;
                o.tone=half4(SRGBToLinear(i.c.rgb),ComputeFogFactor(o.clipPos.z));
                o.indirect=max(0,SampleSH(o.n))+.086;
                return o;
            }
            float grain(float2 p) {
                float3 a=frac(p.xyx*.1031);
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float wood(float2 p) {
                float2 a=floor(p), b=smoothstep(0,1,frac(p));
                return lerp(lerp(grain(a),grain(a+float2(1,0)),b.x),
                    lerp(grain(a+float2(0,1)),grain(a+1),b.x),b.y);
            }
            half mending(float2 uv) {
                float2 w=max(fwidth(uv),.001);
                float2 d=abs(frac(uv+.5)-.5);
                half seam=1-smoothstep(.003,.016+w.x,d.x);
                half stitches=(1-smoothstep(.013,.031+w.x,d.x))*
                    smoothstep(.3,.64,sin(uv.y*6.283185*4))*(1-saturate(w.y*6));
                half welt=(1-smoothstep(.02,.074+w.y,d.y))*(1-saturate(w.y*1.6));
                return 1+(.26*stitches-.36*seam)*(1-saturate(w.x*2))
                      -.095*welt-.028*cos(uv.y*6.283185)*(1-saturate(w.y*3));
            }
            half4 Regatta(Vary i):SV_Target{
                float3 p=i.local;
                half3 n=normalize(i.n);
                half3 eye=GetWorldSpaceNormalizeViewDir(i.p);
                float d=distance(_WorldSpaceCameraPos,i.p);
                int tag=(int)floor(.25*i.uv.x);
                float2 uv=float2((i.uv.x-4*tag-.5)*.5,i.uv.y);
                half3 c=i.tone.rgb*_Pigment.rgb;
                half3 emission=0;
                half lustre=.021;
                half fresnel=pow(1-saturate(dot(eye,n)),3.0);
                half focus=1-smoothstep(14,54,d);
                if(tag==1){
                    lustre=.39;
                    c*=.94+.08*wood((p.xz+p.y*.56)*67);
                    c+=fresnel*.071;
                }
                if(tag==2){
                    float2 q=float2(35*p.x+11*p.y,1.4*p.z+3*p.y);
                    q.x+=.73*sin(3.1*q.y+q.x*.5)+1.1*wood(.32*q);
                    float pattern=wood(q*float2(2,1))+.5*wood(q*float2(7,2));
                    c*=lerp(.92,.715+.346*pattern,focus);
                    lustre=.058;
                }
                if(tag==3 || tag==4){
                    float2 tile=tag==3?float2(20*uv.x,46*uv.y):float2(12*uv.x,15*uv.y);
                    c*=mending(tile);
                    c+=fresnel*c*.13;
                    c+=(tag==3?(1-smoothstep(6.9,9.8,p.y)):0)*half3(1,.325,.02)*_Burn*.47;
                    if(tag==4 && p.y<8.36 && p.y>6.63)
                       emission+=_Burn*half3(1,.22,.018)*2.35/(dot(p.xz,p.xz)+.1);
                }
                if(tag==5)emission=c*1.78;
                if(tag==6){
                    float v=dot(p,float3(29,87,21));
                    c*=1-.145*focus*abs(sin(v));
                }
                if(tag==8){
                    // Three independently deformed skins. Keep the mouth and
                    // the hollow interior visible through the edge of the jet.
                    float t=_Time.y;
                    float y=saturate(uv.y);
                    float inner=smoothstep(.009,.31,c.b);
                    float3 v=normalize(float3(p.x,.002,p.z));
                    float2 stripe=v.xz*4.73+float2(-.4,.63)*p.y;
                    float a=wood(stripe+float2(1.1,4.7)*(p.y-t*3.92));
                    float b=wood(stripe*2.17+float2(3.63,-1.2)*(p.y-t*2.9));
                    float pulse=.64*a+.36*b;
                    float hot=saturate(.74*inner+.73*pulse+.26-.89*y-.27*fresnel);
                    half3 amber=lerp(half3(1.18,.051,.004),half3(1.81,.497,.039),smoothstep(.02,.68,hot));
                    half3 jet=lerp(amber,half3(1.9,1.37,.42),smoothstep(.56,1,hot));
                    jet=lerp(jet,half3(.366,.559,1.9),.82*(1-smoothstep(.011,.18,y+.106*b)));
                    float alive=saturate(.97-.88*y+.55*(pulse-.44)+.16*inner);
                    float opacity=(.31+.37*inner+.32*pulse)*(1-.83*fresnel)*smoothstep(.085,.59,alive);
                    return half4(MixFog(jet,i.tone.a),saturate(opacity));
                }
                if(tag==9){
                    // The wave is evaluated in the vessel frame. A ship turning
                    // through the sun cannot leave its stripe on the world grid.
                    float u=p.z*3.1+p.x*.27;
                    float lineY=-1.67+.23*sin(u)+.088*sin(2*u-.49);
                    float y=p.y-lineY;
                    c=lerp(c,half3(.005,.197,.195),(1-smoothstep(-.012,.01,y))*smoothstep(-2.48,-2.46,p.y));
                    c=lerp(c,half3(.965,.71,.36),
                       max(1-smoothstep(.071,.096,abs(y)),1-smoothstep(.026,.043,abs(p.y+2.455))));
                    c*=mending(float2(uv.x*60,uv.y*10));
                    lustre=.132;
                }
                if(tag==10){
                    lustre=.89;
                    c=lerp(c,half3(.04,.28,.46),fresnel*.84);
                    c+=.122*smoothstep(-.1,.91,n.y);
                }
                if(tag==11)c*=.9+.1*step(0,sin(p.x*241)*sin(p.z*193));
                if(tag==12){
                    half scanline=abs(sin(310*p.y));
                    emission=lerp(half3(.005,.003,.89),half3(.098,.212,.198),_Signal)*(.66+.28*scanline);
                    emission+=.117*step(.72,frac(p.y*31))*step(.6,frac(p.x*17))*_Signal;
                }
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.p));
                half nl=saturate(dot(n,sun.direction));
                half spec=pow(saturate(dot(n,normalize(sun.direction+eye))),tag==10?86.0:38.0)*lustre;
                half3 direct=sun.color*(sun.shadowAttenuation*nl*.31831);
                half3 baked=i.indirect*.862+.078;
                if(p.y<-.11 && p.y>-2.51 && abs(p.z)<3.25 && abs(p.x)<2.25){
                    half lamp=rcp(1+dot(p.xz,p.xz)*.45);
                    baked=half3(.184,.094,.044)+lamp*half3(.31,.176,.102);
                    direct*=.18;
                }
                half3 color=c*(direct+baked)+direct*spec*1.9+emission;
                color*=1-_Stain*(.42+.46*wood(p.xz*1.34+p.y))*smoothstep(.23,.61,wood(p.xz*1.96+p.y));
                color=MixFog(FieldFinish(color,i.p,n),i.tone.a);
                return half4(ValleyCloudLight(color,i.p,_HwayangWeather,_SkyClock),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
}
