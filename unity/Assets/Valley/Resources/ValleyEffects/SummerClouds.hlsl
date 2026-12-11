#ifndef VALLEY_SUMMER_CLOUDS
#define VALLEY_SUMMER_CLOUDS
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
    for(int i=0;i<5;i++)
    {
        total+=weight*CloudNoise(p);
        p=float2(.83*p.x-.56*p.y,.56*p.x+.83*p.y)*2.07+13.8;
        weight*=.49;
    }
    return total;
}
#endif
