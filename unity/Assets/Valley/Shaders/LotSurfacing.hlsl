#include "FieldFinish.hlsl"
#include "GarageLight.hlsl"
#include "Immersion28.hlsl"
#include "../Resources/ValleyEffects/SummerClouds.hlsl"

struct LotLight {
    float4 pos:SV_POSITION;
    float3 ws:TEXCOORD0;
    half3 norm:TEXCOORD1;
    half4 paint:TEXCOORD2;
    float4 part:TEXCOORD3;
    float4 local:TEXCOORD4;
    half4 dye:COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
LotLight Drive(LotApp a){
    UNITY_SETUP_INSTANCE_ID(a);
    LotLight o;
    UNITY_TRANSFER_INSTANCE_ID(a,o);
    o.ws=LotWarp(a,o.part.z,o.part.w);
    o.part.xy=a.tag;
    o.pos=TransformWorldToHClip(o.ws);
    o.norm=TransformObjectToWorldNormal(a.n);
    o.paint=CAR_PROP(_Enamel);
    o.dye=half4(SRGBToLinear(a.pigment.rgb),ComputeFogFactor(o.pos.z));
    o.local=float4(a.p.xyz,CAR_PROP(_Cracks).w);
    return o;
}
half4 CarFinish(LotLight i,FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target{
    UNITY_SETUP_INSTANCE_ID(i);
    float zone=round(i.part.y);
    LotCut(zone,i.part.z);
    float family=round(i.part.x);
    half gloss=.02;
    half wet=saturate(_HwayangWeather.x)*(1-i.local.a);
    half3 eye=GetWorldSpaceNormalizeViewDir(i.ws);
    half3 n=normalize(i.norm)*IS_FRONT_VFACE(front,1,-1);
    half3 base=i.dye.rgb;
    float3 v=i.local.xyz;
    float wear=i.paint.w;
    float4 masks=CAR_PROP(_Cracks);
    float4 hole=CAR_PROP(_Pock);
    half cloud=max(0,1-.71*i.local.a);
    half lining=1;
    half alpha=1;
    float2 strip=float2(v.x+v.z*.916,v.y-.045*v.z);
    half dust=CloudNoise(strip*4.92+v.y*.46);
    float dist=distance(i.ws,_WorldSpaceCameraPos);
    float nearFade=1-smoothstep(11,22,dist);
    half sunSpot=56;
    half3 reflected=half3(.28,.401,.541);
    if(family==1){
        float4 a=CAR_PROP(_DentA),b=CAR_PROP(_DentB);
        float4 dentPick=LotDepress(a,v)>LotDepress(b,v)?a:b;
        half amount=LotDepress(dentPick,v);
        float3 press=v-dentPick.xyz;
        float3 axis=TransformObjectToWorldDir(press,false);
        float3 offset=axis-dot(axis,n)*n;
        n=SafeNormalize(n-amount*offset*5.3);
        half oxidation=.36*saturate(n.y)*wear;
        half3 dye=i.paint.rgb;
        base*=lerp(dye,half3(.326,.284,.226),oxidation*.32);
        half skirt=saturate(.896-v.y)*wear*(.17+.77*dust);
        half dirt=.124*wear*dust+skirt*.46;
        base=lerp(base,half3(.129,.093,.069),dirt);
        float2 u=strip*float2(5,182);
        float scar=frac(u.y+v.x*.518);
        float grain=CloudNoise(u);
        float scuff=nearFade*step(.84,grain)*smoothstep(.77,.95,scar);
        base=lerp(base,half3(.39,.38,.356),scuff*wear);
        base*=1-amount*.69;
        float abrasion=amount*nearFade*smoothstep(.52,.79,grain);
        base=lerp(base,half3(.25,.237,.202),abrasion);
        gloss=lerp(.229,.074,wear)*(1-.55*amount);
        sunSpot=lerp(159,66,wear);
    }else if(family==2){
        gloss=.53;sunSpot=128;
    }else if(family==3){
        base*=.92+dust*.22;
        if(zone>=11&&dist<18){
            float tread=frac((v.z+v.y*.83)*34);
            base*=1-.43*smoothstep(.7,.82,tread)*saturate(1-abs(n.x));
        }
    }else if(family==8){
        half see=masks.z;
        base=lerp(half3(.146,.214,.223),half3(.014,.037,.046),see);
        alpha=lerp(.24,.602,see)+.076*dust;
        gloss=.332;
        sunSpot=137;
        if(i.part.w>.5){
            float2 delta=zone<3?float2(v.x-hole.x,v.y-hole.y):
                                 float2(v.z-hole.z,v.y-hole.y);
            float r=length(delta);
            float a=atan2(delta.y,delta.x);
            float wav=CloudNoise(delta*52)*.52;
            float spike=abs(sin(a*6+wav+r*1.64));
            float thick=max(fwidth(spike),.008);
            float rays=(1-smoothstep(.02,.056+thick,spike))*saturate(1-r*3.02);
            float ring=saturate(.87-r*3.15)*(1-smoothstep(.063,.169,abs(sin(r*72+wav*4))));
            half split=saturate(rays+ring+1-smoothstep(.013,.042,r));
            base=lerp(base,half3(.687,.772,.808),split);
            alpha+=split*.588;
            #if defined(VISIBLE_CABIN)
                if(hole.w>1.5)clip(r-.038-.029*wav);
            #endif
        }
    }else if(family==5){
        if(i.part.z>.5){base=half3(.031,.024,.018)+dust*.036;gloss=.024;}
        else{gloss=.191;base*=.898+.164*frac(128*strip.x);sunSpot=134;}
    }else if(family==6||family==9){
        lining=.51;
        if(family==9){
            base=lerp(base,base.bgr,wear);
            base*=.89+.17*dust;
        }
    }
    half r=1-saturate(dot(eye,n));
    half edge=r*r*r*r;
    half3 refl=reflect(-eye,n);
    half sky=smoothstep(-.12,.43,refl.y);
    reflected=lerp(half3(.125,.121,.106),reflected,sky);
    reflected+=half3(.071,.086,.091)*CloudNoise(refl.xz*7.68);
    reflected*=cloud;
    half3 ambient=(max(0,SampleSH(n))+.069)*lining*cloud;
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
    half3 direct=sun.color*sun.shadowAttenuation*sun.distanceAttenuation*cloud;
    half lit=saturate(dot(n,sun.direction));
    half spec=pow(saturate(dot(n,SafeNormalize(eye+sun.direction))),sunSpot);
    half3 color=base*(ambient+direct*(lit+.055));
    float shiny=gloss*(1+.326*wet);
    color+=reflected*shiny*(.39+edge)+direct*spec*shiny*lit*2.51;
    [branch] if(i.local.a>.5){
        float4 field=DeckData(i.ws);
        float tube=DeckLobe(i.ws-_DeckOrigin.xyz,n,eye,.079,field.a*6+8);
        half3 room=DeckRoom(i.ws,n,field);
        color=base*room*lining+.062*cloud*reflected+gloss*(.121*room+tube*(.8+edge));
        spec=tube;
    }
    #if defined(VISIBLE_CABIN)
        alpha=saturate(alpha+.353*edge+.431*spec);
    #else
        if(family==8)alpha=1;
    #endif
    #if defined(_ADDITIONAL_LIGHTS)
        uint total=GetAdditionalLightsCount();
        for(uint j=0;j<min(total,4u);j++){
            Light l=GetAdditionalLight(j,i.ws);
            color+=base*l.color*l.distanceAttenuation*saturate(dot(n,l.direction)*.81+.19);
        }
    #endif
    color=FieldFinish(color,i.ws,n);
    if(i.local.a>.5)return half4(DeckFog(color,i.ws,i.dye.a,1),alpha);
    color=WaterLight28(MixFog(color,i.dye.a),i.ws);
    return half4(ValleyCloudLight(color,i.ws,_HwayangWeather,_SkyClock),alpha);
}
