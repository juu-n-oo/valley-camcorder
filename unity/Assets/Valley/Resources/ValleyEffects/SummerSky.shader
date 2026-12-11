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
            float4 _ValleySunDirection;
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
                float2 p=CloudStation(_WorldSpaceCameraPos,ray,_Time.y);
                float mass=CloudMass(p);
                float cover=smoothstep(.46,.64,mass)*smoothstep(.008,.085,ray.y);
                float edge=saturate(.62+(mass-CloudMass(p+sun.xz*.22))*3.8);
                float3 cloud=lerp(float3(.39,.48,.58),float3(1.1,1.07,1.01),edge);
                cloud=lerp(unity_FogColor.rgb,cloud,smoothstep(0,.3,ray.y));
                return half4(lerp(clear,cloud,cover),1);
            }
            ENDCG
        }
    }
}
