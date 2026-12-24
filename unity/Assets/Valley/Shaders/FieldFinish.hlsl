#ifndef VALLEY_FIELD_FINISH
#define VALLEY_FIELD_FINISH
float4 _FieldCoat, _FieldType;
float GrainHash(float2 p){
    float3 h=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
    h+=dot(h,h.yzx+33.33);
    return frac((h.x+h.y)*h.z);
}
float FieldNoise(float2 p){
    float2 f=frac(p),b=floor(p);
    f=f*f*(3-2*f);
    return lerp(lerp(GrainHash(b),GrainHash(b+float2(1,0)),f.x),
                lerp(GrainHash(b+float2(0,1)),GrainHash(b+1),f.x),f.y);
}
half3 FieldFinish(half3 base,float3 ws,float3 normal){
    half3 result=base;
    [branch] if(_FieldType.x>=.5){
    float3 local=TransformWorldToObject(ws);
    float2 q=local.xy+local.z*float2(.63,-.84);
    float3 n=SafeNormalize(normal),eye=GetWorldSpaceNormalizeViewDir(ws);
    float3 sun=SafeNormalize(GetMainLight().direction);
    float wet=_FieldCoat.x;
    bool person=_FieldType.x<1.5;
    bool skin=person && base.r>base.g*1.18 && base.g>base.b*1.13 && base.r>.28;
    float detail=FieldNoise(q*192);
    float mark=.49*FieldNoise(q*10)+.32*FieldNoise(q*36)+.19*detail;
    float ground=saturate(1-(ws.y-_FieldType.z)*1.04);
    float amount=saturate(_FieldCoat.y+_FieldCoat.z);
    float dirt=smoothstep(.97-.51*amount,.985-.44*amount,mark+.15*ground)*saturate(amount*5);
    float mud=_FieldCoat.z/max(.001,amount);
    float3 soil=lerp(float3(.54,.368,.194),float3(.115,.060,.022),mud)*(.56+.82*detail);
    float fibre=sin(1350*q.x)*sin(1280*q.y)*saturate(1-length(fwidth(q))*325);
    float weave=person&&!skin?.063*fibre:0;
    base*=1+weave+(detail-.5)*(skin?.068:.15);
    base=lerp(base,soil,dirt*.91);
    base*=1-wet*(person&&!skin?.37:.16);
    float shine=pow(saturate(dot(SafeNormalize(sun+eye),n)),lerp(18,74,wet));
    float rim=pow(1-saturate(abs(dot(eye,n))),3);
    float3 ambient=max(.14,SampleSH(n));
    float nl=saturate(dot(n,sun)*.65+.35);
    float3 key=GetMainLight().color;
    float3 light=clamp(.24+ambient*.58+key*(.22+.54*nl),.32,1.39);
    float3 color=base*light+(.025+wet*(.13+detail*.35))*(key*shine+rim*.39*ambient);
    if(person&&!skin&&_FieldCoat.w>0){
        float scar=mark+_FieldCoat.w*.6;
        color=lerp(color,float3(.019,.013,.011)*(.35+detail),smoothstep(.79,.9,scar));
        color+=_FieldType.y*float3(1.7,.29,.012)*saturate(1-abs(scar-.82)*34)*(.45+.42*sin(_Time.y*21+q.y*124));
    }
    result=color;
    }
    return result;
}
#endif
