#ifndef VALLEY_FIELD_FINISH
#define VALLEY_FIELD_FINISH
float4 _FieldCoat, _FieldType, _FieldLower, _FieldUpper, _FieldTide;
float4 _PalmShadeLeft, _PalmShadeRight;
float4 _NajinWristL, _NajinWristR, _NajinForeL, _NajinForeR, _NajinPalmL, _NajinPalmR;
float3 WristFieldNormal(float3 p,float3 n,float3 eye){
    // Smooth the cap-to-cuff junction on both sides of the same wrist.
    // Distances are fractions of forearm length for the two camera scales.
    float3 dl=p-_NajinWristL.xyz,dr=p-_NajinWristR.xyz;
    bool nearerLeft=dot(dl,dl)<dot(dr,dr);
    float3 d=nearerLeft?dl:dr;
    float3 forward=nearerLeft?_NajinForeL.xyz:_NajinForeR.xyz;
    float span=nearerLeft?_NajinWristL.w:_NajinWristR.w;
    if(span>.001 && dot(d,d)<.116*span*span){
     // The hand and sleeve intersect at different depths. Use one rounded
     // light field that follows the inside and outside of the wrist bend.
     float3 palm=nearerLeft?_NajinPalmL.xyz:_NajinPalmR.xyz;
     float along=dot(d,forward);
     float towardPalm=smoothstep(-.17*span,.09*span,along);
     float3 across=lerp(d-forward*along,d-palm*dot(d,palm),towardPalm);
     float3 blended=SafeNormalize(across+.062*span*eye);
     float w=1-smoothstep(.172,.338,length(d)/span);
     n=SafeNormalize(lerp(n,blended,w));
    }
    return n;
}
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
// Local optical approximation, not a screen blur. Use separate spectral
// wrap widths at a silhouette and leave the two oil lobes undiffused.
// The same lighting function serves an authored arm, knuckle and nail.
half3 SkinForm(half3 pigment,float3 p,float3 n,float2 q,float nail,float cavity,float shadow){
    float3 v=GetWorldSpaceNormalizeViewDir(p);
    n=SafeNormalize(n);
    float pixel=length(fwidth(p));
    float uvFoot=length(fwidth(q));
    float fade=(1-smoothstep(.0005,.003,pixel))*(1-smoothstep(.0006,.0028,uvFoot));
    float pores=.56*FieldNoise(q*410)+.44*FieldNoise(q*705);
    float blotch=FieldNoise(q*42);
    // Approximate surface gradient in tangent space from a 6–12 micron
    // profile. Explicit screen footprint suppresses travelling speckle in motion.
    float bump=(pores-.5)*.000022*fade*(1-.72*nail);
    float3 dx=ddx(p), dy=ddy(p);
    float3 tx=cross(dy,n),ty=cross(n,dx);
    float area=dot(dx,tx);
    n=SafeNormalize(n-(tx*ddx(bump)+ty*ddy(bump))*(sign(area)/max(abs(area),1.e-10)));
    Light source=GetMainLight();
    float3 h=SafeNormalize(v+source.direction);
    float3 lit=source.color;
    float nv=saturate(abs(dot(n,v)));
    float nl=dot(n,source.direction);
    float sky=saturate(n.y*.5+.5);
    float nh=saturate(dot(n,h));
    float3 width=float3(.54,.38,.286);
    float3 scatter=saturate((nl+width)/(1+width));
    float spec=pow(nh,21)*.034+pow(nh,77)*(.034+.082*nail);
    float edge=pow(1-nv,3);
    float kelvin=saturate(.5+.5*nl);
    float3 up=lerp(float3(.325,.24,.186),float3(.468,.526,.597),sky);
    float3 sh=clamp(SampleSH(n),0,.65);
    float3 indirect=up*(.83+.07*shadow)+sh*.19;
    float3 direct=lit*scatter*(.409*shadow+.051)*(.86+.14*kelvin);
    float3 flesh=pigment*(1+float3(.012,.032,.045)*(blotch-.5)*(1-smoothstep(.005,.023,pixel))+
                          .047*(pores-.5)*fade);
    float redRim=(1-nail)*pow(saturate(dot(-source.direction,v)),4)*(1-nv)*shadow;
    float3 color=flesh*(indirect+direct)+lit*float3(.093,.022,.008)*redRim;
    color+=spec*shadow*lit*(.9+.1*sky)+(.016+edge*.046)*sky*sh;
    // Contact term is tied to the palms, not the camera or UV seams.
    return color*(1-.24*cavity);
}
// Shared with the inspector so its wetness and dirt masks follow the same waterline.
float3 FieldBands(float3 ws,float detail,float restY){
    float3 coat=_FieldCoat.xyz;
    if(_FieldType.x<2.5 && _FieldLower.w>0){
        // Blend adjoining bands on the same surface. A shallow crossing leaves a
        // wet cuff and its own drying history without darkening the entire shirt.
        float h=ws.y-_FieldType.z;
        // A lifted shoe retains its stained cuff. Immersion below is still
        // evaluated in world space and never uses the rest-pose position.
        float rel=restY>=0 ? (restY+.018*(detail-.5))/1.04 : (h+.018*(detail-.5))/_FieldLower.w;
        coat=lerp(_FieldLower.xyz,coat,smoothstep(.13,.53,rel));
        coat=lerp(coat,_FieldUpper.xyz,smoothstep(.67,.92,rel));
        if(_FieldTide.x>0){
            // Damp edge follows the clothing after leaving water. Keep a fine
            // wicking margin and avoid a hard horizontal stripe as the film dries.
            float wick=1-smoothstep(_FieldTide.x-.009,_FieldTide.x+.032,rel);
            float cuff=1-smoothstep(_FieldTide.w-.009,_FieldTide.w+.032,rel);
            coat.x=max(min(coat.x,_FieldTide.z),max(_FieldTide.y*wick,_FieldLower.x*cuff));
        }
        if(_FieldUpper.w>.001)
            coat.x=max(coat.x,1-smoothstep(_FieldUpper.w-.025,_FieldUpper.w+.028,h));
    }
    else if(_FieldType.x>2.5 && _FieldLower.w>0){
        float d=distance(TransformObjectToWorld(_FieldUpper.xyz),ws)*_FieldLower.w;
        coat=lerp(_FieldLower.xyz,coat,smoothstep(.15,.82,d));
    }
    return coat;
}
float3 SchoolAnchor(float3 bindPoint,float2 pivot){
    return pivot.y>0 ? float3(bindPoint.xy+bindPoint.z*float2(.63,-.84)+float2(3,0),max(0,pivot.x+bindPoint.y*pivot.y)) : float3(0,0,0);
}
half3 FieldFinishAnchored(half3 base,float3 ws,float3 normal,float3 anchor,bool bareSkin){
    half3 result=base;
    [branch] if(_FieldType.x>=.5){
    float3 local=TransformWorldToObject(ws);
    // Only the texture sticks to the rig. The waterline uses actual world
    // height, so walking and kneeling still change which parts get wet.
    bool boundCloth=anchor.x>2 && _FieldType.x<1.5;
    float2 q=boundCloth?anchor.xy-float2(3,0):local.xy+local.z*float2(.63,-.84);
    float3 n=SafeNormalize(normal),eye=GetWorldSpaceNormalizeViewDir(ws);
    float3 sun=SafeNormalize(GetMainLight().direction);
    float detail=FieldNoise(q*192);
    float restY=boundCloth ? max(anchor.z,0) : -1;
    float3 coat=FieldBands(ws,detail,restY);
    float wet=coat.x;
    bool person=_FieldType.x<1.5;
    // SkinForm has already integrated irradiance. A post-light RGB threshold
    // changed shaded skin to cloth halfway across the very same polygon.
    bool skin=person && (bareSkin || (base.r>base.g*1.18 && base.g>base.b*1.13 && base.r>.28));

    float mark=.49*FieldNoise(q*10)+.32*FieldNoise(q*36)+.19*detail;
    float ground=saturate(1-(boundCloth ? restY : ws.y-_FieldType.z)*1.04);
    float amount=saturate(coat.y+coat.z);
    float fade=boundCloth ? .019+.027*saturate(length(fwidth(q))*95) : 0;
    float dirt=smoothstep(.97-.51*amount-fade,.985-.44*amount+fade,mark+.15*ground)*saturate(amount*5);
    float mud=coat.z/max(.001,amount);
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
    // Secondary light should not wash all volume out of an already shaded
    // arm. Preserve the authored tint under dust, heat and a damp sheen.
    float3 light=clamp(.24+ambient*.58+key*(.22+.54*nl),.32,1.39);
    float3 color=base*light+(.025+wet*(.13+detail*.35))*(key*shine+rim*.39*ambient);
    // Sky irradiance, warm bounce and a broad soft reflection stay readable in fog.
    float sky=saturate(.5+.5*n.y);
    float3 reflected=reflect(-eye,n);
    float softbox=smoothstep(-.22,.82,reflected.y);
    float wrap=saturate(.39+.61*dot(n,sun));
    float3 fill=lerp(float3(.76,.66,.55),float3(.87,.96,1.07),sky);
    if(person){
        float flesh=skin?1:0;
        float3 warm=float3(.14,.053,.023)*(1-wrap)*flesh;
        float3 diffuse=base*(fill*(.35+.3*sky)+key*(.10+.31*wrap)+warm);
        // Keep a soft edge on cloth in overcast light and preserve the
        // chroma of sunlit skin. Use the same wet lobe as the base coat.
        float3 edgeLight=fill*(.68+.32*sky);
        color=lerp(color,diffuse,.83)+(.008+.026*flesh+.015*wet)*shine*key+
              (.024+.018*wet)*rim*edgeLight*sky;
        if(skin){
            float3 skinOil=key*shine*(.009+wet*(.088+.19*detail))+
                           rim*ambient*(.012+wet*.028);
            color=lerp(color,base+skinOil,(bareSkin?.925:.73)*(1-.75*dirt));
        }
        float peak=max(color.r,max(color.g,color.b));
        float excess=max(0,peak-.76);
        color*=1-excess*excess/((.26+excess)*max(.76,peak));
    }else{
        float polished=saturate(1-dot(base,float3(.28,.6,.12))*3);
        float3 sheen=float3(.74,.85,1)*(.009+.052*softbox+.033*rim)*(.36+.64*sky);
        color=color*fill*(.7+.36*wrap+.11*sky)+sheen*(.48+polished)*(1-.75*dirt);
        if(_FieldType.w>.5 && _FieldType.x>2.5){
            float gap=min(distance(ws,_PalmShadeLeft.xyz)+_PalmShadeLeft.w,
                          distance(ws,_PalmShadeRight.xyz)+_PalmShadeRight.w);
            color*=.59+.41*smoothstep(.029,.102,gap);
        }
    }
    if(person&&_FieldCoat.w>0){
        float heat=saturate(_FieldCoat.w);
        float scar=mark+heat*1.11-.14;
        float edge=smoothstep(.68,.83,scar)*saturate(heat*10);
        float3 ash=float3(.019,.015,.014)*(.45+detail+.3*sky);
        if(!skin){
            // Frayed, discoloured weave remains visible after the flame goes out.
            float seam=smoothstep(.52,.68,scar)*(1-edge)*saturate(heat*8);
            color=lerp(color,float3(.17,.072,.029)*(.58+detail+.17*fibre),seam);
            ash*=.85+.26*fibre+.46*smoothstep(.71,.83,detail);
        }
        color=lerp(color,ash,edge);
        color+=_FieldType.y*float3(1.7,.29,.012)*saturate(1-abs(scar-.82)*34)*(.45+.42*sin(_Time.y*21+q.y*124));
    }
    result=color;
    }
    return result;
}
half3 FieldFinishAnchored(half3 base,float3 ws,float3 normal,float3 anchor){
    return FieldFinishAnchored(base,ws,normal,anchor,false);
}
half3 FieldFinish(half3 base,float3 ws,float3 normal){
    return FieldFinishAnchored(base,ws,normal,float3(0,0,0));
}
#endif
