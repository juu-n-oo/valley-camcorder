Shader "Valley/Yunmi Ink"
{
 Properties{
 [HideInInspector] _ArmSkin("Exposed skin (1 arm, 2 leg)",Float)=0
 [HideInInspector] _ShoulderOrigin("Shoulder centre and arm length",Vector)=(0,0,0,0)
 [HideInInspector] _ElbowDirection("Forearm direction",Vector)=(0,0,0,0)
 [HideInInspector] _ShoulderAxis("Upper arm direction",Vector)=(0,0,0,0)
 [HideInInspector] _ViewCollar("First person collar",Vector)=(0,0,0,0) _Studio("Index lighting",Float)=0 _BaseColor("Colour",Color)=(1,1,1,1) [HideInInspector] _ShoeTint("Leather",Color)=(1,1,1,1) _Outline("Ink width",Float)=.0016 _Contour("Contour amount",Float)=1 _DirectionalShade("Directional shading",Range(0,1))=0 _SolidTint("Raw surface RGB",Vector)=(1,1,1,0)}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Name "Yunmi colour" Tags{"LightMode"="UniversalForward"} Cull Off ZWrite On
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Immersion28.hlsl"
   #include "../Resources/ValleyEffects/SummerClouds.hlsl"
   float4 _HwayangWeather;
   float _SkyClock;
   float4 _ViewCollar;
   float _RiverStone28;
   float Mineral(float3 p)
   {
    float3 u=frac(p);
    u=u*u*(3-2*u);
    float m=dot(floor(p),float3(1,57,113));
    float4 q=m+float4(0,57,113,170);
    float4 k=lerp(frac(sin(q)*17836.23),frac(sin(q+1)*17836.23),u.x);
    return lerp(lerp(k.x,k.y,u.y),lerp(k.z,k.w,u.y),u.z);
   }
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "FieldFinish.hlsl"
   CBUFFER_START(UnityPerMaterial) float _Studio;float4 _BaseColor;float4 _ShoeTint;float _Outline;float _Contour;float _DirectionalShade;float _ArmSkin;float4 _SolidTint; float4 _ShoulderOrigin; float4 _ShoulderAxis; float4 _ElbowDirection; CBUFFER_END
   struct A{float4 p:POSITION;float3 n:NORMAL;float4 c:COLOR;float3 anchored:TEXCOORD3;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float4 c:COLOR;half fog:TEXCOORD2;float3 anchored:TEXCOORD3;};
   V Vert(A a){UNITY_SETUP_INSTANCE_ID(a);V o;o.w=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(a.n);
    o.c=a.c;o.c.rgb*=lerp(float3(1,1,1),_ShoeTint.rgb,saturate(a.c.a));o.anchored=a.anchored;o.fog=ComputeFogFactor(o.p.z);return o;}
   half4 Frag(V i):SV_Target{
    if(_ViewCollar.w>0)clip(distance(i.w,_ViewCollar.xyz)-_ViewCollar.w);
    float3 n=normalize(i.n),eye=normalize(_WorldSpaceCameraPos-i.w);
    // Both sides of the deltoid seam use the same rounded light field.
    // Evaluate in world space to avoid a facet boundary at different mesh densities.
    if(_ShoulderOrigin.w>0){
     float3 d=(i.w-_ShoulderOrigin.xyz)/_ShoulderOrigin.w;
     float3 axis=_ShoulderAxis.xyz;
     // Blend the two closest axis points across the elbow rather than
     // returning to unrelated split mesh normals at the joint.
     float3 offset=d-axis;
     float3 proximal=d-axis*saturate(dot(d,axis));
     float3 distal=offset-_ElbowDirection.xyz*max(0,dot(offset,_ElbowDirection.xyz));
     float towardForearm=smoothstep(-.18,.18,length(proximal)-length(distal));
     float3 radial=lerp(proximal,distal,towardForearm);
     // Smooth the inner fold when the forearm doubles back across the upper arm.
     float joint=1-smoothstep(.16,.43,length(offset));
     radial=lerp(radial,offset,.35*joint);
     // Use distance along the forearm alone for the return to the wrist.
     // A flexed elbow can place the wrist behind the upper arm projection.
     float distalT=dot(offset,_ElbowDirection.xyz);
     float weight=1-smoothstep(.9,1.25,distalT);
     float3 soft=SafeNormalize(radial+eye*(.069+.021*joint)+float3(0,.012,0));
     float3 bendNormal=SafeNormalize(lerp(n,soft,.84));
     n=SafeNormalize(lerp(n,bendNormal,weight));
    }
    // The body mesh also contains the inside of the collar. Its
    // anchored heights start at .793, with all leg points below .457.
    bool arm=_ArmSkin>.5 && _ArmSkin<1.5;
    bool leg=_ArmSkin>=1.5 && i.anchored.z<.54;
    bool limb=arm||leg;
    [branch] if(arm) n=WristFieldNormal(i.w,n,eye);
    float band=lerp(1,lerp(.96,1,smoothstep(-.45,.55,dot(n,GetMainLight().direction))),_Contour);
    float light=dot(n,GetMainLight().direction);
    float characterShade=lerp(.70,.88,smoothstep(-.34,.10,light));
    characterShade=lerp(characterShade,1.04,smoothstep(.17,.68,light));
    band=lerp(band,characterShade,_DirectionalShade);
    float3 c=lerp(i.c.rgb*_BaseColor.rgb,_SolidTint.rgb,_SolidTint.a)*band;
    float ink=1-smoothstep(.010,.038,abs(dot(n,eye)));c=lerp(c,float3(.065,.065,.055),ink*.52*_Contour);
    if(_Studio<.5 && _RiverStone28<.5 && _FieldType.x<.5 && _SolidTint.a>.5){
     float sky=saturate(.5+.5*n.y);
     float wrap=saturate(.38+.62*light);
     c*=lerp(float3(.47,.37,.32),float3(.72,.78,.84),sky)+GetMainLight().color*(.065+.23*wrap);
     c+=.035*pow(saturate(dot(n,SafeNormalize(eye+GetMainLight().direction))),20);
    }
    bool bareSkin=(limb || (_SolidTint.a>.5 && _SolidTint.r>_SolidTint.g && _SolidTint.g>_SolidTint.b)) && _Studio<.5 && _RiverStone28<.5;
    [branch] if(bareSkin){
     float gap=min(distance(i.w,_PalmShadeLeft.xyz)+_PalmShadeLeft.w,
                   distance(i.w,_PalmShadeRight.xyz)+_PalmShadeRight.w);
     float pocket=(_FieldType.w>.5 && !leg)?1-smoothstep(.009,.048,gap):0;
     float plate=arm ? 1-saturate(i.c.a) : 0;
     float3 pigment=lerp(i.c.rgb*_BaseColor.rgb,_SolidTint.rgb,_SolidTint.a);
     float3 local=TransformWorldToObject(i.w);
     float2 uv=i.anchored.x>2 ? i.anchored.xy : local.xy+local.z*float2(.75,-.66);
     Light sun=GetMainLight(TransformWorldToShadowCoord(i.w+.0024*n));
     c=SkinForm(pigment,i.w,n,uv,plate,pocket,sun.shadowAttenuation);
    }
    if(_Studio>.5){
     if(dot(n,eye)<0)n=-n;
     float3 key=normalize(float3(.65,.87,.7));
     float wrap=saturate(.25+.75*dot(n,key));
     float edge=pow(1-saturate(abs(dot(eye,n))),3)*saturate(dot(n,normalize(float3(-1,.41,-.32))));
     float gloss=pow(saturate(dot(n,normalize(key+eye))),26);
     if(_Studio>1.5)wrap=.37+.63*wrap;
     c=lerp(i.c.rgb*_BaseColor.rgb,_SolidTint.rgb,_SolidTint.a)*
       (float3(.46,.49,.56)+float3(.65,.60,.54)*wrap+.09*n.y)+gloss*.105+edge*float3(.18,.23,.33);
    }
    #ifndef UNITY_COLORSPACE_GAMMA
    c=SRGBToLinear(c);
    #endif
    if(_RiverStone28>6.5 || (_RiverStone28>4.5 && _RiverStone28<5.5) || (_RiverStone28>2.5 && _RiverStone28<3.5))
    {
     float3 local=TransformWorldToObject(i.w);
     bool branch=_RiverStone28>4.5;
     float run=branch?local.z:local.z-.1985617*local.x;
     float lane=local.x+.07*sin(4.7*run+local.x*3.1);
     float speed=1.35+.51*sin(lane*2.15)+.54*saturate(run*.54);
     float rate=_RiverStone28>6.5?1.45:branch?.67:1.93;
     float drift=run-_Time.y*rate+.13*sin(lane*6.4+_Time.y*speed);
     float froth=Mineral(float3(lane*8,drift*2.5,_Time.y*.75));
     float beads=Mineral(float3(lane*33,drift*14,_Time.y*1.7));
     float wash=smoothstep(1.94,2.95,run)*(1-smoothstep(3.1,4.58,run));
     float fleck=Mineral(float3(lane*87,drift*47,_Time.y*2.6));
     float white=smoothstep(.35,.88,froth*.45+beads*.3+fleck*.25+wash*.133);
     // Leave gaps between foam trails to reveal the moving river underneath.
     if(branch && _RiverStone28<6.5)clip(white+.14*fleck+.13*saturate(local.y*19)-.53);
     white*=(.52+.48*fleck)*(branch?.60:1);
     float glint=pow(saturate(dot(reflect(-eye,n),normalize(float3(.3,.84,-.5)))),45);
     if(_RiverStone28>6.5)
     {
      // Avoid large rectangular highlights from per-face stream normals.
      float2 ripple=float2(froth-.5,beads-.5);
      float3 micro=normalize(float3(.29+ripple.x,.94,ripple.y*.68));
      glint=pow(saturate(dot(reflect(-eye,micro),normalize(float3(.3,.84,-.5)))),28);
      white*=.55+.42*smoothstep(.34,.73,beads);
     }
     c=lerp(float3(.072,.111,.118),float3(.68,.8,.78),white)+glint*.34;
    }
    else if(_RiverStone28>.5)
    {
     // Stop resolving subpixel grains, veins and pin highlights from the
     // tactical camera. Keep the bank's authored pigment and waterline.
     float rangeToEye=distance(i.w,_WorldSpaceCameraPos);
     float detail=1-smoothstep(12,64,rangeToEye);
     float patches=.5,grain=.5,flecks=.5,vein=0;
     [branch] if(detail>0){
      float3 u=i.w+float3(.18,.53,.22);
      patches=lerp(.5,Mineral(u*3.73),detail);
      float fine=1-smoothstep(3,18,rangeToEye);
      [branch] if(fine>0){
       grain=lerp(.5,Mineral(u*35.3),fine);
       flecks=lerp(.5,Mineral(u*112.5),fine*fine);
      }
      vein=detail*(1-smoothstep(.012,.06,abs(Mineral(u*float3(2.9,11.3,3.1))+.14*grain-.49)));
     }
     bool gravel=_RiverStone28>1.1 && _RiverStone28<1.4;
     float wet=0;
     if(gravel){
      float elevation=i.w.y-(i.w.z>300 ? -1.358 : .022)-_HwayangWeather.y;
      wet=1-smoothstep(-.035,.26,elevation+.13*(patches-.5)+.052*(grain-.5));
      float strata=Mineral(float3(i.w.xz*.47,2.6));
      c*=lerp(.86,1.15,strata)*lerp(1,.43,wet);
     }else if(_RiverStone28>1.5){
      float3 rock=TransformWorldToObject(i.w);
      float water=_RiverStone28>5.5?.014*pow(max(0,14-rock.z),2)+.16:_RiverStone28>3.5?0:-1.38*saturate((rock.z-.1985617*rock.x)/2.8);
      wet=1-smoothstep(.02,.46,rock.y-water-_HwayangWeather.y+.1*(grain-.5));
      c*=1-.32*wet;
     }
     float moss=smoothstep(.49,.72,.60*patches+.26*grain+.14*flecks)*saturate(n.y+.36);
     c*=.48+.42*patches+.45*grain+.37*flecks;
     c=lerp(c+vein*.046,float3(.071,.118,.028)*(.36+grain+flecks*.46),moss);
     // Diffuse sky and the actual sun replace the fixed sunny-day glint.
     Light daylight=GetMainLight();
     float wrapped=saturate(.34+.66*dot(n,daylight.direction));
     float sky=saturate(.5+.5*n.y);
     float3 bounce=lerp(float3(.46,.40,.36),float3(.61,.67,.72),sky);
     c*=bounce+daylight.color*(.065+.24*wrapped);
     if(wet>0 && detail>0){
      float glint=pow(saturate(dot(reflect(-eye,n),daylight.direction)),26);
      c+=daylight.color*wet*detail*glint*(gravel?.048:.15);
     }
     float mist=smoothstep(36,148,_WorldSpaceCameraPos.y-i.w.y)*_HwayangWeather.w;
     c=lerp(c,unity_FogColor.rgb,.24*mist);
    }
    [branch] if(_Studio<.5 && _RiverStone28<.5 && !limb && _SolidTint.a<.5 && _DirectionalShade>.5){
     float sky=saturate(.5+.5*n.y);
     float shadow=GetMainLight(TransformWorldToShadowCoord(i.w+.0025*n)).shadowAttenuation;
     c*=lerp(lerp(float3(.595,.508,.475),float3(.731,.771,.832),sky),1,shadow);
    }
    half3 pigment=FieldFinishAnchored(c,i.w,n,i.anchored,bareSkin);
    // River banks, gravel and driftwood share the terrain fog at eye level.
    float aerial=_RiverStone28>.5 ? 1 : smoothstep(12,48,_WorldSpaceCameraPos.y-i.w.y);
    pigment=lerp(pigment,MixFog(pigment,i.fog),aerial);
    return half4(ValleyCloudLight(WaterLight28(pigment,i.w),i.w,_HwayangWeather,_SkyClock),1);
   }
   ENDHLSL
  }
  // Character rig positions are already deformed by the skinning stage.
  // Do not borrow Lit/ShadowCaster: its cull and clip properties belong
  // to another material and would lose the approved two-sided silhouette.
  Pass{
   Name "Najin body shadow" Tags{"LightMode"="ShadowCaster"} Cull Off ZWrite On ColorMask 0
   HLSLPROGRAM
   #pragma vertex BodyCast
   #pragma fragment Silhouette
   #pragma multi_compile_instancing
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
   float3 _LightDirection, _LightPosition;
   struct RigVertex { float4 p:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID };
   float4 BodyCast(RigVertex a):SV_POSITION{
    UNITY_SETUP_INSTANCE_ID(a);
    float3 p=TransformObjectToWorld(a.p.xyz);
    float3 n=TransformObjectToWorldNormal(a.n);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
     float3 l=SafeNormalize(_LightPosition-p);
    #else
     float3 l=_LightDirection;
    #endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,l)));
   }
   half4 Silhouette():SV_Target{return 0;}
   ENDHLSL
  }
  Pass{
   Name "Yunmi depth" Tags{"LightMode"="DepthOnly"} Cull Off ZWrite On ColorMask 0
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A{float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};float4 _ViewCollar;struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;};
   V Vert(A a){UNITY_SETUP_INSTANCE_ID(a);V o;o.w=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.w);return o;}
   half4 Frag(V i):SV_Target{if(_ViewCollar.w>0)clip(distance(i.w,_ViewCollar.xyz)-_ViewCollar.w);return 0;}
   ENDHLSL
  }
 }
}
