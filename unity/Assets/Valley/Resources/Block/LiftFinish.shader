Shader "Valley/Apartment lift"
{
    Properties
    {
        [HideInInspector] _LiftCar("Level, direction, light circuits, landing",Vector)=(1,0,0,0)
        [HideInInspector] _LiftTap("Key, stroke, focus, spare",Vector)=(0,0,0,0)
        [HideInInspector] _Inside("Cabin coating",Float)=0
        [HideInInspector] _Cull("Cull",Float)=2
        [HideInInspector] _BaseMap("Unused",2D)="white"{}
        [HideInInspector] _BaseColor("Surface",Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags {"Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "../../Shaders/FieldFinish.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Inside;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(Circuit)
            UNITY_DEFINE_INSTANCED_PROP(float4,_LiftCar)
            UNITY_DEFINE_INSTANCED_PROP(float4,_LiftTap)
        UNITY_INSTANCING_BUFFER_END(Circuit)
        struct InLift {
            float4 p:POSITION;
            float3 n:NORMAL;
            half4 paint:COLOR;
            float2 code:TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        // Only the sprung ivory insert and the recessed number move. The
        // lamp surrounds are fixed. The depth prepass uses this same travel.
        float3 KeyPosition(InLift v,float4 tap){
            float3 p=v.p.xyz;
            if((v.code.x==11||v.code.x==13)&&tap.x==v.code.y)
                p.z+=(v.code.y<18?1:-1)*.004*tap.y;
            return p;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex LiftVert
            #pragma fragment LiftFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            struct Vary {
                float4 clip:SV_POSITION;
                float3 pos:TEXCOORD0;
                float3 local:TEXCOORD1;
                half3 normal:TEXCOORD2;
                half4 paint:TEXCOORD3;
                nointerpolation float3 code:TEXCOORD4;
                half3 axis:TEXCOORD5;
            };
            bool Segment(int floorNumber, int slot){
                int numeral=slot<7?(floorNumber>=10?1:0):(floorNumber>=10?floorNumber-10:floorNumber);
                if(slot<7&&numeral==0)return false;
                int mask=numeral==0?63:numeral==1?6:numeral==2?91:numeral==3?79:numeral==4?102:
                         numeral==5?109:numeral==6?125:numeral==7?7:numeral==8?127:111;
                return (mask&(1<<(slot<7?slot:slot-7)))!=0;
            }
            Vary LiftVert(InLift v){
                UNITY_SETUP_INSTANCE_ID(v);
                float4 tap=UNITY_ACCESS_INSTANCED_PROP(Circuit,_LiftTap);
                float4 car=UNITY_ACCESS_INSTANCED_PROP(Circuit,_LiftCar);
                Vary o;
                o.local=KeyPosition(v,tap);
                o.pos=TransformObjectToWorld(o.local);
                o.clip=TransformWorldToHClip(o.pos);
                o.normal=TransformObjectToWorldNormal(v.n);
                o.axis=abs(v.n);
                o.paint=half4(SRGBToLinear(v.paint.rgb),ComputeFogFactor(o.clip.z));
                int type=(int)v.code.x;
                int slot=(int)v.code.y;
                float lit=0;
                if(type==8||type==14)lit=Segment((int)(type==8?car.x:car.w),slot)?1:0;
                if(type==9)lit=((slot==1&&car.y>0)||(slot==2&&car.y<0))?1:0;
                if(type==10||type==11){
                    lit=(((int)car.z&(1<<slot))!=0||tap.x==slot&&tap.y>.01)?1:0;
                }
                o.code=float3(type,lit,tap.z==slot&&slot>0?1:0);
                return o;
            }
            float Grain(float2 uv){
                float3 p=frac(float3(uv,uv.y)*float3(.1031,.11369,.13787));
                p+=dot(p,p.yzx+19.19);
                return frac((p.x+p.y)*p.z);
            }
            half4 LiftFrag(Vary i):SV_Target{
                int tag=(int)i.code.x;
                half lit=i.code.y,focus=i.code.z;
                half3 c=i.paint.rgb;
                half3 n=normalize(i.normal);
                float3 eye=_WorldSpaceCameraPos-i.pos;
                float3 view=normalize(eye);
                float3 p=i.local;
                float2 uv=i.axis.y>.65?p.xz:i.axis.x>.63?p.zy:p.xy;
                float2 dx=fwidth(uv);
                float pattern=Grain(floor(uv*float2(168,15)))-.5;
                float scratch=Grain(floor(uv*float2(661,49)))-.5;
                float nearGrain=1-smoothstep(.0011,.0068,max(dx.x,dx.y));
                half3 light;
                if(_Inside>.5){
                    // Two banks of ceiling lamps produce cool, broad pools
                    // rather than an outdoor sky reflection in the cabin.
                    float3 toLamp=float3(p.x<0?-.553:.553,2.137,-1.33)-p;
                    float diff=saturate(dot(n,normalize(toLamp)));
                    float foot=1-smoothstep(0,.55,p.y);
                    light=half3(.875,.884,.825)*(.60+.29*diff+.087*n.y-.18*foot);
                }else{
                    Light sun=GetMainLight(TransformWorldToShadowCoord(i.pos));
                    light=half3(.32,.305,.258)+max(0,SampleSH(n))*.42+
                       sun.color*sun.shadowAttenuation*saturate(dot(sun.direction,n))*.45;
                }
                half3 color=c*light;
                if(tag==1||tag==2||tag==5||tag==7){
                    float3 ray=reflect(-view,n);
                    float grazing=pow(1-saturate(dot(view,n)),3);
                    float sheen=exp2(-9*abs(ray.y-.68))+.47*exp2(-34*abs(ray.y-.23));
                    float stripe=sin(uv.x*7.7+dot(ray.xz,float2(3.5,-2.8))+.53*ray.y);
                    float relief=.074*pattern+.158*scratch;
                    float rough=(tag==5?.14:tag==7?.035:.092);
                    color*=.90+.138*stripe+nearGrain*relief;
                    color+=rough*(.28+.71*grazing+sheen)*half3(.935,.967,.986);
                }else if(tag==6||tag==0||tag==3){
                    color*=1+.14*nearGrain*(pattern+scratch);
                }else if(tag==4){
                    color=c*(1.31+.045*pattern);
                }else if(tag==8||tag==9){
                    color=lerp(half3(.041,.018,.009),half3(2.1,.39,.046),lit);
                }else if(tag==10){
                    color=lerp(half3(.062,.045,.032),half3(1.86,.52,.052),lit);
                    color+=focus*half3(.24,.20,.075);
                }else if(tag==11){
                    color*=.95+.24*focus;
                    color+=lit*half3(.164,.057,.012);
                }else if(tag==14&&lit<.5){
                    color=SRGBToLinear(half3(55,109,100)/255)*light;
                }
                half3 finished=FieldFinish(color,i.pos,n);
                return half4(MixFog(finished,i.paint.a),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            Cull Back ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            float4 DepthVert(InLift v):SV_POSITION{
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(KeyPosition(v,UNITY_ACCESS_INSTANCED_PROP(Circuit,_LiftTap)));
            }
            half DepthFrag(float4 p:SV_POSITION):SV_Target{return p.z;}
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
    }
}
