#ifndef VALLEY_PHOTOGRAPHY
#define VALLEY_PHOTOGRAPHY
// Screen optics operate on linear light. The CRT/DV treatment remains
// available in the tape menu. HUD, reticle and lens are composed afterwards.
float4 _ValleyFinish,_ValleyOptics;
float3 Negative(float2 uv)
{
    float3 rgb=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;
    #ifdef UNITY_COLORSPACE_GAMMA
        rgb=SRGBToLinear(rgb);
    #endif
    return max(0,rgb);
}

float3 Shoulder(float3 c)
{
    // Scale all channels by the same amount, leaving mid-tones unchanged
    // and compressing specular highlights continuously to display white.
    float peak=max(c.x,max(c.y,c.z));
    float excess=max(0,peak-.63);
    float mapped=.63+.37*(excess/(excess+.37));
    return c*(peak>.63?mapped/max(peak,.001):1);
}

float HorizonPair(float2 uv,float2 offset,float centre,float radius)
{
    float a=centre-LinearEyeDepth(SampleSceneDepth(uv-offset),_ZBufferParams);
    float b=centre-LinearEyeDepth(SampleSceneDepth(uv+offset),_ZBufferParams);
    // Opposite samples cancel a plane, including steep ramps. Reject
    // unrelated silhouettes on both sides of the depth discontinuity.
    float2 slopes=float2(a,b)/max(.001,radius);
    float2 direction=slopes*rsqrt(1+slopes*slopes);
    // A shallow view along the floor has high, opposite slopes.
    // Keep close pairs at shoe and tyre edges. Reject rays that jump
    // across to unrelated geometry farther than the contact zone.
    float delta=max(abs(a),abs(b));
    float weight=1-smoothstep(max(.072,radius*2.7),max(.145,radius*5.1),delta);
    return max(0,direction.x+direction.y-.065)*weight;
}

float ContactExposure(float2 uv,float grade)
{
    float centre=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
    if(centre<.24||centre>22)return 1;
    float2 texel=abs(_BlitTexture_TexelSize.xy);
    float px=centre*2*texel.y/max(.05,abs(UNITY_MATRIX_P._m11));
    float radius=clamp(.056/max(.0001,px),1.35,9);
    float2 d=texel*radius;
    float r=radius*px;
    float occ=HorizonPair(uv,float2(d.x,0),centre,r)+HorizonPair(uv,float2(0,d.y),centre,r);
    if(grade>2.5){
        occ+=HorizonPair(uv,d*.53,centre,r*.75)+HorizonPair(uv,d*float2(-.53,.53),centre,r*.75);
        occ*=.58;
    }
    return 1-min(.285,occ*.192)*(1-smoothstep(9,21,centre));
}

float3 FieldImage(float2 p)
{
    float grade=_ValleyFinish.x;
    float3 light=Negative(p);
    UNITY_BRANCH if(grade>.5){
        light*=_ValleyFinish.y;
        UNITY_BRANCH if(grade>1.5){
            UNITY_BRANCH if(_ValleyOptics.x>.5)light*=ContactExposure(p,grade);
            UNITY_BRANCH if(_ValleyOptics.y>=.5){
                // Radius is measured in display pixels, not the tape raster.
                float2 tap=abs(_BlitTexture_TexelSize.xy)*float2(2.2,1.4);
                float2 crossTap=float2(-tap.y,tap.x);
                float3 bleed=(max(0,Negative(p-tap)-.92)+max(0,Negative(p+tap)-.92)+
                    max(0,Negative(p-crossTap)-.92)+max(0,Negative(p+crossTap)-.92))*.25;
                light+=min(bleed,2)*(grade>2.5?.046:.027);
            }
        }
        light=Shoulder(light);
    }
    return LinearToSRGB(saturate(light));
}
#endif
