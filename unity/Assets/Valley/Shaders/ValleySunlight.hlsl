#ifndef VALLEY_SUNLIGHT_INCLUDED
#define VALLEY_SUNLIGHT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
float4 _ValleySunlight, _ValleySunStrength;

float2 ValleySunUV()
{
    float2 sun=_ValleySunlight.xy;
    return sun;
}
float ValleySky(float2 local)
{
    if(any(local<0)||any(local>1))return 0;
    float2 uv=(local-.5)*_ValleyTapeSignal.yz+.5;
    float depth=SampleSceneDepth(uv);
    #if UNITY_REVERSED_Z
    return step(depth,.000002);
    #else
    return step(.999998,depth);
    #endif
}
float ValleySunVisibility(float2 sun)
{
    float2 tap=float2(.003,.003*_ValleySunlight.w);
    float visible=ValleySky(sun)*.4;
    [unroll]for(int i=0;i<4;i++)
    {
        float angle=i*1.5707963;
        visible+=ValleySky(sun+float2(cos(angle),sin(angle))*tap)*.1;
        visible+=ValleySky(sun+float2(cos(angle+.785398),sin(angle+.785398))*tap*1.4)*.05;
    }
    return visible*smoothstep(-.02,.03,sun.x)*smoothstep(-.02,.03,1-sun.x)*
        smoothstep(-.02,.03,sun.y)*smoothstep(-.02,.03,1-sun.y);
}
float3 ValleyShafts(float2 local,float2 screen,float2 sun)
{
    float distance=LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams);
    float3 result=0;
    UNITY_BRANCH if(distance>1.3&&_ValleySunStrength.x>=.0001)
    {
        float2 p=local,delta=(sun-local)*(.94/32);
        float shafts=0,weight=1;
        [loop]for(int i=0;i<32;i++)
        {
            p+=delta;
            float2 d=(p-sun)*float2(_ValleySunlight.w,1);
            shafts+=ValleySky(p)*exp(-dot(d,d)/.018)*weight;
            weight*=.971;
        }
        result=float3(1,.88,.64)*(shafts/32)*.72*smoothstep(1.3,11,distance)*
        _ValleySunlight.z*_ValleySunStrength.x;
    }
    return result;
}
float ValleyHexGhost(float2 p,float radius)
{
    p=abs(p/radius);
    float edge=max(p.y,dot(p,float2(.8660254,.5)));
    return (1-smoothstep(.64,1.02,edge))*.35+exp(-((edge-.86)*(edge-.86)*64))*.65;
}
float3 ValleyLensFlare(float2 at,float2 sun,float visible)
{
    float3 result=0;
    UNITY_BRANCH if(visible>.00001&&_ValleySunStrength.y>0)
    {
        float aspect=_ValleySunlight.w;
        float2 d=(at-sun)*float2(aspect,1),axis=.5-sun;
        float r=length(d);
        float3 glow=float3(1,.84,.58)*(exp(-r*48)*.15+exp(-r*9)*.035);
        glow+=float3(1,.89,.70)*exp(-abs(d.y)*240)*exp(-abs(d.x)*9)*.060;
        glow+=float3(1,.48,.22)*ValleyHexGhost((at-(sun+axis*.64))*float2(aspect,1),.037)*.032;
        glow+=float3(.57,.80,.37)*ValleyHexGhost((at-(sun+axis*1.22))*float2(aspect,1),.075)*.026;
        glow+=float3(.50,.64,1)*ValleyHexGhost((at-(sun+axis*1.70))*float2(aspect,1),.043)*.022;
        glow+=float3(.98,.62,.27)*ValleyHexGhost((at-(sun+axis*2.12))*float2(aspect,1),.104)*.025;
        result=glow*visible*_ValleySunlight.z*_ValleySunStrength.y;
    }
    return result;
}
#endif
