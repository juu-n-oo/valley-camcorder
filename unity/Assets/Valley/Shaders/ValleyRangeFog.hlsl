#ifndef VALLEY_RANGE_FOG_INCLUDED
#define VALLEY_RANGE_FOG_INCLUDED
// Keep the colour of the terrain, the instanced trees and the distant
// crown meshes continuous at their shared contour. Weather visibility
// always takes priority over the longer clear-day sight lines.
half3 ValleyRangeFog(half3 shade, half sceneFog, float d, half weather, bool ridge)
{
    half3 finish=MixFog(shade,sceneFog);
    #if defined(FOG_EXP) || defined(FOG_EXP2) || defined(FOG_LINEAR)
        float falloff=ridge?lerp(.000118,.000235,smoothstep(4900,15600,d)):.000175;
        float air=1-exp2(-falloff*max(0,d-155));
        float nearHaze=.125*(1-exp2(-d*.006));
        float haze=lerp(nearHaze,1,air);
        half3 hills=lerp(shade,unity_FogColor.rgb,haze);
        float fade=ridge?smoothstep(105,284,d):smoothstep(210,515,d);
        finish=lerp(finish,hills,fade*(1-saturate(weather)));
    #endif
    return finish;
}
#endif
