#ifndef VALLEY_FIELD_MATTER
#define VALLEY_FIELD_MATTER
// Paired arrays are in the same order as ValleyFieldMatter.Layout. All
// channels come from the same patch, including at changes in orientation.
TEXTURE2D_ARRAY(_FieldColourHeight);
SAMPLER(sampler_FieldColourHeight);
TEXTURE2D_ARRAY(_FieldNormalAR);
float _FieldScans;
// Evaluate quad derivatives in uniform flow before depth/material branches.
// Reproject the footprint, never differentiate the random layer index.
struct FieldFootprint { float3 x; float3 y; };
FieldFootprint FieldPixel(float3 p){
    FieldFootprint pixel;
    pixel.x=ddx(p);
    pixel.y=ddy(p);
    return pixel;
}
struct FieldTap{
    half3 rgb;
    half2 slope;
    half ao;
    half roughness;
    half height;
};
FieldTap FieldRead(float2 st,float slot,float2 dx,float2 dy)
{
    half4 a=SAMPLE_TEXTURE2D_ARRAY_GRAD(_FieldColourHeight,sampler_FieldColourHeight,st,slot,dx,dy);
    half4 b=SAMPLE_TEXTURE2D_ARRAY_GRAD(_FieldNormalAR,sampler_FieldColourHeight,st,slot,dx,dy);
    FieldTap v;
    v.rgb=a.rgb;
    v.slope=b.xy*2-1;
    v.ao=b.z;
    v.roughness=b.w;
    v.height=a.w;
    return v;
}
FieldTap FieldBlend(FieldTap first,FieldTap second,float blend)
{
    FieldTap v;
    v.rgb=lerp(first.rgb,second.rgb,blend);
    v.slope=lerp(first.slope,second.slope,blend);
    v.ao=lerp(first.ao,second.ao,blend);
    v.roughness=lerp(first.roughness,second.roughness,blend);
    v.height=lerp(first.height,second.height,blend);
    return v;
}
float FieldReach(float3 pos,float band)
{
    float limit=band*(.48+.26*_ValleyQuality.x);
    float3 ray=pos-_WorldSpaceCameraPos;
    return _FieldScans*(1-smoothstep(limit*limit*.36,limit*limit,dot(ray,ray)));
}
float2 GroundFoot(float3 v){return v.xz+float2(.096,.134)*v.y;}
float2 GroundTurn(float2 u){return float2(.8*u.x+.6*u.y,-.6*u.x+.8*u.y)*.789;}
FieldTap FieldFloor(FieldFootprint pixel,float2 metre,float scale,float slot,float noiseWeight)
{
    float2 p=metre*scale;
    float2 gradX=GroundFoot(pixel.x)*scale,gradY=GroundFoot(pixel.y)*scale;
    // The second patch is rotated and offset. Rotate its normal back so
    // neighbouring patches respond to the same incident light direction.
    float2 a=p+float2(.29,.16)*noiseWeight;
    FieldTap x=FieldRead(a,slot,gradX,gradY);
    UNITY_BRANCH if(_ValleyQuality.x>=.5){
        float2 b=GroundTurn(p)+float2(.93,.33);
        FieldTap y=FieldRead(b,slot,GroundTurn(gradX),GroundTurn(gradY));
        y.slope=half2(.8*y.slope.x-.6*y.slope.y,.6*y.slope.x+.8*y.slope.y);
        float balance=smoothstep(.35,.65,noiseWeight+.49*(y.height-x.height));
        x=FieldBlend(x,y,balance);
    }
    return x;
}
void FieldBark(FieldFootprint pixel,float3 p,float variant,float wet,half reach,inout half3 n,
    inout half3 colour,inout half ao,inout half smoothness)
{
    // Cylindrical UVs collapse on the end faces of some older trees.
    // Two orthogonal metre projections keep the fissures vertical on both.
    float slot=3+step(.5,variant);
    float2 scale=lerp(float2(.82,.72),float2(1.21,.605),step(.5,variant));
    float2 a=p.xy*scale;
    float2 b=p.zy*scale+float2(.312,.19);
    FieldTap x=FieldRead(a,slot,pixel.x.xy*scale,pixel.y.xy*scale);
    FieldTap z=FieldRead(b,slot,pixel.x.zy*scale,pixel.y.zy*scale);
    half k=smoothstep(.21,.8,abs(n.x));
    FieldTap v=FieldBlend(x,z,k);
    half3 bump=lerp(half3(x.slope,0),half3(0,z.slope.y,z.slope.x),k);
    n=normalize(n+(bump-dot(n,bump)*n)*(.67*reach));
    half3 warm=v.rgb*lerp(1.03,.54,wet);
    colour=lerp(colour,warm*(.91+.23*v.height),reach*.89);
    ao=lerp(ao,.42+.58*v.ao,reach);
    smoothness=lerp(smoothness,saturate(1-v.roughness+.39*wet),reach);
}
void FieldRock(FieldFootprint pixel,float3 p,half amount,half wet,half fromStream,
    inout half3 n,inout half3 colour,inout half ao,inout half smoothness)
{
    float3 a=p*.432;
    FieldTap x=FieldRead(a.zy,5,pixel.x.zy*.432,pixel.y.zy*.432);
    FieldTap y=FieldRead(a.xz,5,pixel.x.xz*.432,pixel.y.xz*.432);
    FieldTap z=FieldRead(a.xy,5,pixel.x.xy*.432,pixel.y.xy*.432);
    half3 weight=n*n;
    weight*=weight;
    weight/=max(.01,weight.x+weight.y+weight.z);
    half3 detail=half3(0,x.slope.y,x.slope.x)*weight.x+half3(y.slope.x,0,y.slope.y)*weight.y+
        half3(z.slope,0)*weight.z;
    n=normalize(n+(detail-dot(detail,n)*n)*(.54*amount));
    half3 pigments=x.rgb*weight.x+y.rgb*weight.y+z.rgb*weight.z;
    half tone=dot(pigments,half3(.23,.68,.09));
    half3 cool=lerp(pigments,tone*half3(1.018,1.015,.98),.68+.23*fromStream);
    // Preserve authored mineral bands, water marks and lichen underneath.
    colour*=lerp(1,clamp(.31+4.8*cool,.31,1.82),amount*.82);
    ao*=lerp(1,.54+.46*dot(weight,half3(x.ao,y.ao,z.ao)),amount);
    half rough=dot(weight,half3(x.roughness,y.roughness,z.roughness));
    smoothness=lerp(smoothness,lerp((1-rough)*.63,.78,wet),amount*.77);
}
#endif
