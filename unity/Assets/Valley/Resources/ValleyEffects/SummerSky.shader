Shader "Valley/Hwayang Summer Sky"
{
    SubShader
    {
        Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "SummerClouds.hlsl"
            float4 _ValleySunDirection,_HwayangWeather;
            float _SkyClock,_SkyFlash;
            float4 _LightningAxis;
            struct SkyVertex {float4 position:SV_POSITION; float3 direction:TEXCOORD0;};
            SkyVertex vert(float4 vertex:POSITION)
            {
                SkyVertex o;
                o.position=UnityObjectToClipPos(vertex);
                o.direction=vertex.xyz;
                return o;
            }
            half4 frag(SkyVertex i):SV_Target
            {
                float3 ray=normalize(i.direction), sun=_ValleySunDirection.xyz;
                float skyHeight=saturate(ray.y);
                float3 clear=lerp(unity_FogColor.rgb,float3(.18,.40,.76),sqrt(skyHeight));
                float alignment=saturate(dot(ray,sun));
                clear+=float3(1,.82,.59)*(.25*pow(alignment,36)+3*smoothstep(.99994,.99999,alignment));
                float2 p=CloudStation(_WorldSpaceCameraPos,ray,_SkyClock);
                float mass=CloudMass(p);
                float cover=smoothstep(.46,.64,mass)*smoothstep(.008,.085,ray.y);
                float edge=saturate(.62+(mass-CloudMass(p+sun.xz*.22))*3.8);
                float3 cloud=lerp(float3(.39,.48,.58),float3(1.1,1.07,1.01),edge);
                cloud=lerp(unity_FogColor.rgb,cloud,smoothstep(0,.3,ray.y));
                float3 sky=lerp(clear,cloud,cover);
                float3 bank=lerp(float3(.52,.57,.63),float3(.066,.084,.116),_HwayangWeather.x);
                bank*=.45+mass*1.04+edge*.28;
                bank=lerp(unity_FogColor.rgb,bank,smoothstep(0,.46,skyHeight));
                bank+=_HwayangWeather.z*float3(1,.62,.17)*(.57*pow(alignment,14)+1.7*pow(alignment,190))*(1.2-cover*.55);
                float3 light=0;
                if(_SkyFlash>0 && ray.y>.015 && dot(ray.xz,_LightningAxis.xy)>.45){
                    float y=ray.y;
                    float x=dot(ray.xz,float2(-_LightningAxis.y,_LightningAxis.x));
                    float2 uv=float2(y*29,_LightningAxis.z);
                    float kink=(CloudNoise(uv)-.5)*.059+(CloudNoise(uv*4)-.5)*.016;
                    float path=x+kink+sin(y*16)*.048;
                    float branch=abs(path+.37*(.32-y)+kink*.48);
                    float channel=min(abs(path),branch+.16*max(0,y-.32));
                    float bolt=(1-smoothstep(.37,.57,y))*smoothstep(.02,.085,y);
                    light=_SkyFlash*float3(.67,.79,1)*bolt*(3.3*exp(-channel*615)+.5*exp(-channel*51));
                }
                // Compress only the bright end before the camera resolves to
                // LDR. Keep the sun disc and lightning free to peak at white.
                float3 daylight=lerp(sky,bank,_HwayangWeather.w);
                float3 hot=max(daylight-.64,0);
                daylight-=hot*hot/(hot+.36);
                daylight+=.28*smoothstep(.99984,.99997,alignment)*(1-cover)*(1-_HwayangWeather.w);
                return half4(daylight+light
                    +_SkyFlash*float3(.28,.48,1)*(.29+1.6*pow(saturate(dot(ray.xz,_LightningAxis.xy)),4)*(.42+mass)),1);
            }
            ENDCG
        }
    }
}
