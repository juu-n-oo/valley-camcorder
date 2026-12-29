#ifndef VALLEY_SUMMER_CLOUDS
#define VALLEY_SUMMER_CLOUDS
// Terrain, water, sky and mist use one scale on both maps.
float4 _ValleyQuality;
float CloudHash(float2 cell)
{
    float3 h = frac(cell.xyx * float3(.1031,.1030,.0973));
    h += dot(h,h.yxz + 33.33);
    return frac((h.x + h.y) * h.z);
}
float CloudNoise(float2 p)
{
    float2 cell=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(CloudHash(cell),CloudHash(cell+float2(1,0)),f.x),
                lerp(CloudHash(cell+float2(0,1)),CloudHash(cell+1),f.x),f.y);
}
float2 CloudStation(float3 originWS,float3 direction,float seconds)
{
    return (originWS.xz + direction.xz * (1450-originWS.y)/max(.045,direction.y)
        - seconds*float2(2.2,.86))*.0019;
}
float CloudMass(float2 p)
{
    float total=0, weight=.54;
    int octaves=3+(int)_ValleyQuality.z;
    [loop] for(int i=0;i<octaves;i++)
    {
        total+=weight*CloudNoise(p);
        p=float2(.83*p.x-.56*p.y,.56*p.x+.83*p.y)*2.07+13.8;
        weight*=.49;
    }
    // Preserve the mean optical thickness at every quality tier.
    return total+.52*(weight-.015)/.51;
}
// Integrate distinct wind-sheared cloud heights along the camera ray.
// Low views fall back to the existing ground fog. No camera-facing cards.
float _ValleyCloudCompositor, _ValleySurveyClearance;
float3 ValleyCloudColumn(float3 rgb,float3 world,float4 weather,float clock)
{
    float3 eye=_WorldSpaceCameraPos.xyz;
    float height=eye.y-world.y;
    if(height<28) return rgb;
    float strength=smoothstep(28,165,height);
    float2 wind=clock*float2(3.9,1.47);
    if(weather.w<.5)
    {
        float2 p=(world.xz-wind)*.0042;
        float m=CloudMass(p+.29*CloudNoise(p*1.4));
        float shade=smoothstep(.34,.63,m);
        return rgb*lerp(1.0,float3(.47,.54,.63),strength*shade*(1-.46*_ValleySurveyClearance));
    }
    float transmission=1;
    float3 glow=0;
    float3 ray=(eye-world)/max(height,1);
    float3 tint=lerp(float3(.67,.73,.77),float3(.24,.30,.38),weather.x);
    tint=lerp(tint,float3(.95,.75,.42),weather.z);
    float layers=4+_ValleyQuality.w;
    float stride=6/layers;
    [loop] for(int j=0;j<(int)layers;j++)
    {
        float i=(j+.5)*stride-.5;
        float level=64+42*i;
        float2 p=(world.xz+ray.xz*(level-world.y)-wind*(.46+.09*i))*.006;
        p+=.22*CloudNoise(p*1.5+float2(i*.19,0));
        float m=CloudNoise(p+i*.11)*.61+CloudNoise(p*2.14+i*.16)*.28+CloudNoise(p*5.1)*.11;
        float a=smoothstep(.35,.77,m)*smoothstep(level-42,level+28,eye.y)
               *smoothstep(0,34,level-world.y)*(.28+.08*weather.x);
        // Exposure at map height looks through a thinner optical column.
        // Coverage, cloud movement and the terrain's sun shadow do not jump.
        a=saturate(a*stride*lerp(.76,.218,_ValleySurveyClearance));
        glow+=transmission*a*tint*(1.23-.55*m-.046*i);
        transmission*=1-a;
    }
    // Multiple scattering lowers distant ground contrast under dense
    // banks. Reuse accumulated inscatter; no extra cloud noise or passes.
    float scatter=(1-transmission)*(.19+.09*weather.x);
    float3 clouded=rgb*transmission+glow;
    clouded+=scatter*transmission*(tint*.82-rgb);
    float hazeLimit=lerp(.865,.62,_ValleySurveyClearance);
    return lerp(rgb,clouded,strength*hazeLimit);
}
float3 ValleyCloudLight(float3 rgb,float3 world,float4 weather,float clock)
{
    if(_ValleyCloudCompositor>.5)return rgb;
    return ValleyCloudColumn(rgb,world,weather,clock);
}
#endif
