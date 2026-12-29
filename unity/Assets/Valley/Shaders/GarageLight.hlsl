#ifndef VALLEY_GARAGE_LIGHT
#define VALLEY_GARAGE_LIGHT
// XY = plan axes in metres. Empty rows in the 7 x 15 light table are
// service holes. Both actual lamps and contacts come from block_deck.py.
TEXTURE2D(_DeckField); SAMPLER(sampler_DeckField);
float4 _DeckTubes[105];
float4 _DeckOrigin;
float4 DeckData(float3 world){
    float2 uv=(world.xz-_DeckOrigin.xz+float2(38, -90))/float2(72,90);
    return SAMPLE_TEXTURE2D(_DeckField,sampler_DeckField,uv);
}
float4 NearestDeckTube(float2 q){
    float2 cell=clamp(round((q-float2(-36.55,91))/float2(10,6)),0,float2(6,14));
    return _DeckTubes[(int)cell.x+7*(int)cell.y];
}
// Integrate around the closest point on the finite fixture as the view
// changes. Glossy paint is narrow. The sealed concrete lobe spreads at
// grazing incidence. All ray distances are in local, unscaled metres.
half DeckLobe(float3 p,float3 n,float3 v,float rough,float slabY){
    float3 ray=reflect(-v,n);
    float t=max(0,slabY-.728-p.y)/max(.045,ray.y);
    float2 probe=p.xz+min(t,48.0)*ray.xz;
    float4 light=NearestDeckTube(probe);
    float3 d=light.xyz-p;
    float travel=d.y/max(.045,ray.y);
    float2 miss=abs(d.xz-ray.xz*travel);
    miss.x=max(0,miss.x-.694);
    miss.y=max(0,miss.y-.096)*max(.32,ray.y);
    float blur=.079+rough*min(13.0,length(d));
    float w=dot(miss,miss)/(blur*blur);
    float2 mask=smoothstep(0,float2(1.28,1.04),float2(5,3)-abs(probe-light.xz));
    float intensity=light.w*mask.x*mask.y*smoothstep(.045,.19,ray.y);
    return intensity*step(.001,d.y)*(.73/(1+5*w*w)+.27/(1+w))/(1+.22*travel);
}
// Avoid outdoor rain fog and direct sunlight inside a closed underground
// room. The outdoor part of the view is still attenuated at each portal.
half DeckShelter(float3 p,float4 data){
    float3 local=p-_DeckOrigin.xyz;
    float height=data.a*6+8;
    float above=height-local.y;
    float2 edge=min(local.xz-float2(-38,90),float2(34,180)-local.xz);
    return saturate(1+min(edge.x,edge.y))*smoothstep(-.03,.54,above)*(1-data.z*.68);
}
half3 DeckRoom(float3 p,float3 n,float4 data){
    float3 local=p-_DeckOrigin.xyz;
    float4 lamp=NearestDeckTube(local.xz);
    float3 dir=lamp.xyz-local;
    float cone=saturate(dot(n,SafeNormalize(dir))*.81+.19);
    float low=saturate(.5-.5*n.y);
    half3 bounce=lerp(half3(.207,.214,.221),half3(.117,.112,.099),low);
    half3 fill=half3(.916,.965,1)*data.g;
    return bounce+fill*(.42+.64*cone*lamp.w)+half3(.194,.224,.261)*data.b;
}
half3 DeckFog(half3 shaded,float3 p,float fog,half cover){
    float3 eye=GetCameraPositionWS()-_DeckOrigin.xyz;
    float2 d=min(eye.xz-float2(-38,90),float2(34,180)-eye.xz);
    float room=saturate(.5+min(d.x,d.y))*saturate(12-eye.y);
    return lerp(MixFog(shaded,fog),shaded,cover*room*.97);
}
#endif
