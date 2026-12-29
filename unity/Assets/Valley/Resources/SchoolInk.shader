Shader "Valley/School Ink"
{
 Properties {
    _Tint("Dye",Color)=(1,1,1,1)
    _Wear("Damage stage",Float)=0
    [HideInInspector] _ClothPivot("Garment height",Vector)=(0,0,0,0)
    _Paper("Paper",Float)=0
    [HideInInspector] _SoftForm("Rounded cloth and limbs",Float)=0
    [HideInInspector] _PlayerWrist("Use local player wrist frame",Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  #include "../Shaders/FieldFinish.hlsl"
  #include "../Shaders/Immersion28.hlsl"
  CBUFFER_START(UnityPerMaterial)
    half4 _Tint;
    float _Wear, _Paper, _Neck, _SoftForm, _PlayerWrist, _HemClock;
    float4 _Hem, _ClothPivot;
    float4 _JointX, _JointZ, _JointCentre;
    float4 _PackTurn, _PackShift;
  CBUFFER_END
  struct A { float3 p:POSITION; float3 n:NORMAL; half3 c:COLOR; };
  struct V {float4 p:SV_POSITION; half4 c:TEXCOORD4; float3 os:TEXCOORD0; float3 normal:TEXCOORD1; float3 ws:TEXCOORD2; float fog:TEXCOORD3;};
  V vert(A a){
    V o;
    float f=saturate((a.p.y-_Hem.w)/.085);
    float edge=1-f*f*(3-2*f);
    float slope=-6*f*(1-f)/.085;
    if(_Neck>0){
        float u=saturate((a.p.y-_Neck+.062)/.062);
        float collar=.32*u*u*(3-2*u);
        if(collar>edge){edge=collar;slope=1.92*u*(1-u)/.062;}
    }
    float clothTime=_HemClock>0?_HemClock-1:_Time.y;
    float3 shift=_Hem.xyz*(.8+.2*sin(49*a.p.x+34*a.p.z+clothTime*3.2));
    // Normal follows the height-dependent bend; all colour, depth and
    // shadow passes use this same displaced surface.
    a.n.y-=dot(a.n,shift)*slope/max(.7,1+shift.y*slope);
    float3 bindPoint=a.p;
    a.p+=shift*edge;
    // The same skin weights are used for the visible pass, shadows and
    // depth. A shared seam avoids exposing the upper and lower leg caps.
    if(_JointCentre.w>0){
        float dy=bindPoint.y-_JointX.w;
        float w=_JointCentre.w*(1-smoothstep(0.0,.255,abs(dy)));
        float3 sy=normalize(cross(_JointZ.xyz,_JointX.xyz));
        float3 seam=_JointCentre.xyz+_JointX.xyz*bindPoint.x+sy*dy+
                    _JointZ.xyz*(bindPoint.z-_JointZ.w);
        a.p=lerp(a.p,seam,w);
        float3 n=_JointX.xyz*a.n.x+sy*a.n.y+_JointZ.xyz*a.n.z;
        a.n=lerp(a.n,n,w);
    }else if(_JointCentre.w<0 && bindPoint.y<-.045){
        // A separate folded hem hangs off the waist. Lift only the
        // quadrant over the advancing leg. Preserve trim and wind motion.
        float t=saturate((-.045-bindPoint.y)/.42);
        float w=-_JointCentre.w*t*(.82+.18*t*(3-2*t));
        float f=saturate((bindPoint.z+.107)/.241);
        float2 bend=float2(_JointX.w,_JointZ.w);
        float2 reach=max(-bend,0)+bend*(f*(.42+.58*f*(3-2*f)));
        float signX=reach.x>reach.y?1:-1;
        float u=saturate((bindPoint.x*signX+.048)/.257);
        float across=u*u*(3-2*u);
        float lift=max(reach.x,reach.y)-across*abs(reach.x-reach.y);
        float3 up=normalize(cross(_JointZ.xyz,_JointX.xyz));
        float3 x=_JointX.xyz*(1+.22*abs(bindPoint.x<0?bend.x:bend.y));
        float3 z=_JointZ.xyz*(1+.171*lift);
        float3 fit=_JointCentre.xyz+x*a.p.x+up*(a.p.y+.47+lift)+z*a.p.z;
        // Differentiate the two lift weights so the highlight turns with
        // the changing drape in both the colour and shadow passes.
        float dx=(reach.y-reach.x)*6*u*(1-u)/.257;
        float dz=lerp(bend.x,bend.y,signX>0?across:1-across)*(.42+3.48*f*(1-f))/.241;
        dz=(f>0 && f<1)?dz:0;
        float3 n=x*(a.n.x-a.n.y*dx)+up*a.n.y+z*(a.n.z-a.n.y*dz);
        a.n=lerp(a.n,n,w);
        a.p=lerp(a.p,fit,w);
    }
    // Mesh 38 has no vertices between z = -.098 and -.037. The
    // connecting strap triangles bridge this interval. Keep the entire
    // clasp side fixed and rotate the rear shell, zip and handle as one.
    // The shadow and depth passes call the same vertex function.
    [branch] if(_PackShift.w>0 && bindPoint.z<-.070){
        float3 axis=_PackTurn.xyz;
        float3 v=2*cross(axis,a.p);
        a.p+=_PackTurn.w*v+cross(axis,v)+_PackShift.xyz;
        v=2*cross(axis,a.n);
        a.n+=_PackTurn.w*v+cross(axis,v);
    }
    o.os=bindPoint;
    o.ws=TransformObjectToWorld(a.p);
    o.p=TransformWorldToHClip(o.ws);
    o.normal=TransformObjectToWorldNormal(a.n);
    // These two extended-range VCM paints occur only on uncovered
    // arms, palms and digits, even when a shirt shares the same mesh.
    // Classify the source pigment before dyeing, not the chosen outfit.
    // Fitted forearms include a colour transition to the articulated
    // hand. The shared mesh is all skin, including the new cuff rings.
    bool flesh=_PlayerWrist>1.5 || all(abs(a.c*180-half3(183,141,112))<.5);
    bool nail=all(abs(a.c*180-half3(197,154,130))<.5);
    half3 cloth=(a.c.r>.6 && a.c.g<.05 && a.c.b>.6)?_Tint.rgb:SRGBToLinear(a.c);
    o.c=half4((flesh||nail)?a.c:cloth,nail?2:flesh?1:0);
    o.fog=ComputeFogFactor(o.p.z);
    return o;
  }
  half4 frag(V i):SV_Target {
    float3 n=normalize(i.normal);
    bool skin=i.c.w>.5;
    float3 eye=GetWorldSpaceNormalizeViewDir(i.ws);
    if(skin&&_PlayerWrist>.5)n=WristFieldNormal(i.ws,n,eye);
    Light l=GetMainLight(TransformWorldToShadowCoord(i.ws+(skin?.0024:0)*n));
    half diff=dot(n,l.direction)*.5+.5;
    half tone=.61+.25*smoothstep(.44,.53,diff)+.19*smoothstep(.8,.86,diff);
    // Smooth only the mask and arms. Keep paper and guard graphics crisp.
    tone=lerp(tone,.61+.44*smoothstep(.24,.97,diff),_SoftForm);
    half edge=abs(dot(n,eye));
    half3 c=i.c.rgb*(.75+.25*l.shadowAttenuation)*tone;
    c*=.36+.64*smoothstep(.014,.18,edge);
    [branch] if(skin){
        float cavity=0;
        if(_PlayerWrist>.5 && _FieldType.w>.5){
            float gap=min(distance(i.ws,_PalmShadeLeft.xyz)+_PalmShadeLeft.w,
                          distance(i.ws,_PalmShadeRight.xyz)+_PalmShadeRight.w);
            cavity=1-smoothstep(.009,.048,gap);
        }
        c=SkinForm(i.c.rgb,i.ws,n,i.os.xy+i.os.z*float2(.75,-.66),
                   saturate(i.c.w-1),cavity,l.shadowAttenuation);
        #ifndef UNITY_COLORSPACE_GAMMA
        c=SRGBToLinear(c);
        #endif
    }
    if(_Wear>.5){
        float2 q=i.os.xy+float2(.33,.55)*i.os.z;
        float wear=0;
        [unroll] for(int j=0;j<4;j++){
            float2 v=q+float2(.031*j-.053,.075*j-.119);
            float d=abs(v.x+v.y*(.62-j*.42)+.009*sin(v.y*123+j)+.003*sin(v.y*318));
            float w=.0006+.00068*_Wear;
            wear=max(wear,step(j+.5,_Wear)*(1-smoothstep(w,w+max(fwidth(d),.0004),d))*step(abs(v.y),.046*_Wear));
        }
        float torn=smoothstep(.15,.228,abs(q.y)+.056*sin(q.x*62)+.042*cos(q.x*137));
        c=lerp(c,half3(.9,.77,.53),torn*_Paper*saturate((_Wear-1)*.34));
        c=lerp(c,_Paper>.5?half3(.92,.82,.65):half3(.38,.34,.31),wear);
        c*=1-.33*step(3.5,_Wear);
    }
    half3 lit=FieldFinishAnchored(c,i.ws,n,SchoolAnchor(i.os,_ClothPivot.xy),skin);
    // The local player's articulated hands use the same aerial fog
    // falloff. Preserve the patrol's visibility limit at a distance.
    float mist=_FieldType.w>.5?smoothstep(12,48,_WorldSpaceCameraPos.y-i.ws.y):1;
    return half4(WaterLight28(lerp(lit,MixFog(lit,i.fog),mist),i.ws),1);
  }
  ENDHLSL
  Pass {
    Tags {"LightMode"="UniversalForward"}
    Cull Off
    HLSLPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma multi_compile_fog
    #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
    #pragma multi_compile_fragment _ _SHADOWS_SOFT
    ENDHLSL
  }
  Pass {
    Tags {"LightMode"="ShadowCaster"}
    ColorMask 0
    HLSLPROGRAM
    #pragma vertex CastRig
    #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 _LightDirection,_LightPosition;
    V CastRig(A a){
        V o=vert(a);
        #if _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 l=SafeNormalize(_LightPosition-o.ws);
        #else
            float3 l=_LightDirection;
        #endif
        o.p=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.ws,o.normal,l)));
        return o;
    }
    #pragma fragment depth
    half4 depth(V i):SV_Target{return 0;}
    ENDHLSL
  }
  Pass {
    Tags {"LightMode"="DepthOnly"}
    ColorMask 0
    HLSLPROGRAM
    #pragma vertex vert
    #pragma fragment depth
    half4 depth(V i):SV_Target{return 0;}
    ENDHLSL
  }
 }
}
