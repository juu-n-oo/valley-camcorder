Shader "Valley/School Ink"
{
 Properties {
    _Tint("Dye",Color)=(1,1,1,1)
    _Wear("Damage stage",Float)=0
    [HideInInspector] _ClothPivot("Garment height",Vector)=(0,0,0,0)
    _Paper("Paper",Float)=0
    [HideInInspector] _SoftForm("Rounded cloth and limbs",Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "../Shaders/FieldFinish.hlsl"
  CBUFFER_START(UnityPerMaterial)
    half4 _Tint;
    float _Wear, _Paper, _Neck, _SoftForm;
    float4 _Hem, _ClothPivot;
    float4 _JointX, _JointZ, _JointCentre;
  CBUFFER_END
  struct A { float3 p:POSITION; float3 n:NORMAL; half3 c:COLOR; };
  struct V {float4 p:SV_POSITION; half3 c:COLOR; float3 os:TEXCOORD0; float3 normal:TEXCOORD1; float3 ws:TEXCOORD2; float fog:TEXCOORD3;};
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
    float3 shift=_Hem.xyz*(.8+.2*sin(49*a.p.x+34*a.p.z+_Time.y*3.2));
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
    }
    o.os=bindPoint;
    o.ws=TransformObjectToWorld(a.p);
    o.p=TransformWorldToHClip(o.ws);
    o.normal=TransformObjectToWorldNormal(a.n);
    o.c=(a.c.r>.6 && a.c.g<.05 && a.c.b>.6)?_Tint.rgb:SRGBToLinear(a.c);
    o.fog=ComputeFogFactor(o.p.z);
    return o;
  }
  half4 frag(V i):SV_Target {
    float3 n=normalize(i.normal);
    Light l=GetMainLight(TransformWorldToShadowCoord(i.ws));
    half diff=dot(n,l.direction)*.5+.5;
    half tone=.61+.25*smoothstep(.44,.53,diff)+.19*smoothstep(.8,.86,diff);
    // Smooth only the mask and arms. Keep paper and guard graphics crisp.
    tone=lerp(tone,.61+.44*smoothstep(.24,.97,diff),_SoftForm);
    half edge=abs(dot(n,GetWorldSpaceNormalizeViewDir(i.ws)));
    half3 c=i.c*(.75+.25*l.shadowAttenuation)*tone;
    c*=.36+.64*smoothstep(.014,.18,edge);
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
    return half4(MixFog(FieldFinishAnchored(c,i.ws,n,SchoolAnchor(i.os,_ClothPivot.xy)),i.fog),1);
  }
  ENDHLSL
  Pass {
    Tags {"LightMode"="UniversalForward"}
    Cull Off
    HLSLPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma multi_compile_fog
    #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
    ENDHLSL
  }
  Pass {
    Tags {"LightMode"="ShadowCaster"}
    ColorMask 0
    HLSLPROGRAM
    #pragma vertex vert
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
