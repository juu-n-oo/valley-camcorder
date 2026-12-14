#ifndef VALLEY_IMMERSION_28
#define VALLEY_IMMERSION_28
float _ValleyImmersion;
float3 WaterLight28(float3 color,float3 world)
{
    if (_ValleyImmersion<=0) return color;
    float depth=_ValleyImmersion;
    float3 ray=world-_WorldSpaceCameraPos;
    float path=length(ray);
    float2 s=world.xz*2.65+world.y*float2(.51,.27);
    float t=_Time.y;
    s+=.41*sin(s.yx*1.23+t*float2(.67,-.51));
    float caustic=abs(sin(s.x*1.43+t*.72)+cos(s.y*1.79-t*.97)+.44*sin(s.x+s.y+t*.52));
    float lines=(1-smoothstep(.015,.22,caustic))*exp(-.47*max(0,depth-ray.y));
    float deep=smoothstep(.13,2.96,depth);
    float3 haze=lerp(float3(.105,.285,.215),float3(.016,.082,.062),deep);
    float3 light=color*float3(.76,1.03,.87)*(1-.43*deep)*(1+lines*1.72);
    return lerp(color,lerp(haze,light,exp(-path*(.083+.139*deep))),smoothstep(.0,.17,depth));
}
#endif
