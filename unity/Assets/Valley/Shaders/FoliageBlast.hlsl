#ifndef VALLEY_FOLIAGE_BLAST_INCLUDED
#define VALLEY_FOLIAGE_BLAST_INCLUDED
// A world-space pressure front moving through the canopy. Position xyz
// and inverse radius squared are shared by every draw and LOD tier.
float _ValleyBlastCount;
float4 _ValleyBlastSites[4], _ValleyBlastPulses[4];

float3 FoliageBlast(float3 p, float2 centre, float bend, float tip)
{
    float3 shift=0;
    // Keep the trunk and branches together. Finer motions inherit the
    // existing per-leaf weight and disappear at the petiole.
    float3 samplePoint=p;
    samplePoint.xz=lerp(centre,p.xz,.34);
    [loop] for(int i=0;i<min(4,(int)_ValleyBlastCount);i++){
        float4 site=_ValleyBlastSites[i];
        float3 ray=samplePoint-site.xyz;
        ray.y*=.56;
        float square=dot(ray,ray);
        float falloff=1-square*site.w;
        [branch] if(falloff>0){
            float4 wave=_ValleyBlastPulses[i];
            float age=wave.x-sqrt(square)*.024;
            [branch] if(age>0 && age<1.56){
                float2 outward=ray.xz*rsqrt(dot(ray.xz,ray.xz)+.30);
                float strength=wave.y*falloff*falloff*exp2(-3.65*age)*(1-smoothstep(1.14,1.56,age));
                float push=sin(11.8*age);
                float recoil=sin(24.0*age);
                shift.xz+=outward*(push+.14*recoil)*bend*strength;
                shift.y-=push*push*bend*strength*.13;
                if(tip>0){
                    float tremor=sin(43*age+dot(p,float3(1.84,3.52,-1.97)));
                    float flutter=tremor*tip*strength*saturate(age*24);
                    shift+=float3(-outward.y,.85,outward.x)*flutter;
                }
            }
        }
    }
    // Saturate concurrent events smoothly so foliage never snaps or detaches.
    return shift*rsqrt(1+dot(shift,shift)*1.8);
}

// Detail branches and all canopy LODs use elevation in world metres.
// The collision trunk and exposed root plates keep their ground seat.
float FoliageBend(float height)
{
    return .11*smoothstep(.63,3.2,height)+.40*smoothstep(1.65,9.2,height);
}
#endif
