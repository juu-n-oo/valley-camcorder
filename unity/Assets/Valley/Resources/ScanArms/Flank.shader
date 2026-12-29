Shader "Valley/Eagle slide"
{
 Properties {
  [MainTexture] _BaseMap("Scan",2D)="white"{}
  [MainColor] _BaseColor("Finish",Color)=(1,1,1,1)
  _Metallic("Metal",Range(0,1))=.27
  _Smoothness("Polish",Range(0,1))=.38
  _Cull("Cull",Float)=0
  _Cutoff("Clip",Float)=.5
  _Surface("Surface",Float)=0
  _ArmLayer("Detail",Float)=0
  _EtchOn("Projected lettering",Float)=0
  _Etch("Legend, calibre and bevel",2D)="black"{}
  _FinishAtlas("Fine normal XY / metal / gloss",2D)="gray"{}
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   Name "ForwardLit"
   Tags { "LightMode"="UniversalForwardOnly" }
   Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex LitPassVertex
   #pragma fragment LitPassFragment
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #pragma multi_compile_fog
   #define _NORMALMAP 1
   #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
   TEXTURE2D(_FinishAtlas);
   SAMPLER(sampler_FinishAtlas);
   float _ArmLayer;
   TEXTURE2D(_Etch);
   SAMPLER(sampler_Etch);
   float _EtchOn;
   // A single linear texture keeps metal, gloss and micro-normal detail
   // registered with the scan islands without three full colour reads.
   void ReceiverDetail(float2 uv,half amount,inout SurfaceData finish)
   {
    half4 layer=SAMPLE_TEXTURE2D(_FinishAtlas,sampler_FinishAtlas,uv);
    half2 slope=(layer.xy*2.0h-1.0h)*(.55h*amount);
    finish.normalTS=half3(slope,sqrt(saturate(1-dot(slope,slope))));
    finish.metallic=lerp(finish.metallic,.08h+.66h*layer.z,amount);
    finish.smoothness=lerp(finish.smoothness,.16h+.62h*layer.w,amount);
   }
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
   // The world uses hard shadows. Filter the receiver locally on the close-up
   // weapon so a single terrain shadow texel cannot bisect the inscription.
   float _ReviewSlide;
   float4 _EngravingAtlas;
   Light SlideSun(){return GetMainLight();}
   Light SlideSun(InputData data, half4 mask, AmbientOcclusionFactor ao)
   {
    Light sun=GetMainLight(data,mask,ao);
    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS) && !defined(_MAIN_LIGHT_SHADOWS_SCREEN)
     float nearWeight=1-smoothstep(.85,1.65,distance(data.positionWS,_WorldSpaceCameraPos));
     // URP sets _MainLightShadowmapSize only when the quality profile
     // supports soft shadows. The shipping hard-shadow preset leaves it
     // unset even though the depth map itself is valid.
     float4 atlas=_MainLightShadowmapSize.z>1?_MainLightShadowmapSize:_EngravingAtlas;
     #if defined(SHADER_API_D3D11) || defined(SHADER_API_VULKAN)
      uint w,h;
      _MainLightShadowmapTexture.GetDimensions(w,h);
      atlas=float4(1./max(1.,(float)w),1./max(1.,(float)h),w,h);
     #endif
     // Keep all samples on the same receiver plane. Reusing the centre
     // depth across the shadow grid left a hard diagonal through the type
     // even with filtered coverage. Solve the local plane in atlas texels.
     float3 pixel=float3(data.shadowCoord.xy*atlas.zw-.5,data.shadowCoord.z);
     float3 dx=ddx(pixel),dy=ddy(pixel);
     float det=dx.x*dy.y-dx.y*dy.x;
     float2 depthSlope=float2(dx.z*dy.y-dx.y*dy.z,dx.x*dy.z-dx.z*dy.x)
                       /(abs(det)>.0000000001?det:1.);
     // A silhouette or cascade jump has no reliable receiver derivative.
     float valid=step(.0000000001,abs(det))*(1-step(1.,max(length(dx.xy),length(dy.xy))));
     depthSlope=clamp(depthSlope,-.00075,.00075)*valid;
     [branch] if(nearWeight>0 && atlas.z>1 && _ReviewSlide!=5.){
      float2 center=floor(pixel.xy+.5);
      float2 d=pixel.xy-center;
      // Quadratic footprint. Adjacent weights are zero as the kernel
      // advances, so moving the action does not pop between cells.
      float2 wLeft=.5*(.5-d)*(.5-d);
      float2 wMid=.75-d*d;
      float2 wRight=.5*(.5+d)*(.5+d);
      half filtered=0;
      float source=data.shadowCoord.z;
      [unroll] for(int j=0;j<3;j++){
       [unroll] for(int k=0;k<3;k++){
        float2 off=float2(k-1,j-1);
        data.shadowCoord.xy=(center+.5+off)*atlas.xy;
        data.shadowCoord.z=source+dot(depthSlope,off-d);
        float x=k==0?wLeft.x:(k==1?wMid.x:wRight.x);
        float y=j==0?wLeft.y:(j==1?wMid.y:wRight.y);
        filtered+=GetMainLight(data,mask,ao).shadowAttenuation*(x*y);
       }
      }
      sun.shadowAttenuation=lerp(sun.shadowAttenuation,filtered,nearWeight);
     }
     if(_ReviewSlide==6.)sun.shadowAttenuation=1;
    #endif
    return sun;
   }
   #define GetMainLight SlideSun
   float3 ReadFlank(float2 uv, float3 world, float3 normal, out SurfaceData finish)
   {
    float3 result=normal;
    InitializeStandardLitSurfaceData(uv, finish);
    finish.normalTS=half3(0,0,1);
    if(_ArmLayer>1.5){
     ReceiverDetail(uv,1,finish);
     finish.emission+=finish.albedo*float3(.021,.027,.037);
    }
    else
    {
     // Keep the original normals, edge wear and highlights. Only remove the
     // baked dark lettering beneath the moving three-dimensional glyphs.
     float3 local=TransformWorldToObject(world)*1000;
     float3 p=float3(abs(local.x),local.yz);
     float2 edge=min(float2(p.z-21,p.y-40),float2(203-p.z,67-p.y));
     float fade=smoothstep(0,19,edge.x)*smoothstep(0,8,edge.y)*smoothstep(14.8,17.15,p.x);
     // Pull an average finish from the narrow, unmarked run on the scan.
     // Stretching that strip along the gun reproduced its UV seam as a band.
     half3 steel=(SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,float2(182,253)/510.,0).rgb
                 +SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,float2(182,239)/510.,0).rgb
                 +SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,float2(182,230)/510.,0).rgb)
                   *(_BaseColor.rgb/3.0);
     // Brushing follows the steel, independently of UV islands. Fade the marks
     // when they become narrower than the current sample footprint.
     float2 stroke=float2(local.z*.24,local.y*3.55);
     float fp=length(fwidth(stroke));
     float3 noise=frac(floor(stroke.xyx)*float3(.1031,.1030,.0973));
     noise+=dot(noise,noise.yzx+33.33);
     float grain=(frac((noise.x+noise.y)*noise.z)-.5)*(1-smoothstep(.45,1.65,fp));
     float wander=.35*sin(p.y*2.8+sin(p.z*.13))+.22*sin(p.z*.255+p.y*.81)+.43*sin(p.y*1.13-p.z*.072);
     steel*=1.03+.065*grain+.016*wander*saturate(1-fp*.35);
     // The scan has a 17.7 mm flank and a bevel falling to 13.8 mm at y=65.4.
     // Reconstruct a continuous shoulder normal across duplicated UV vertices.
     float chamfer=smoothstep(58.8,60.4,p.y);
     float rise=chamfer*(1-smoothstep(64.5,65.9,p.y));
     float3 side=TransformObjectToWorldNormal(float3(local.x<0?-1:1,.67*rise,0));
     float expected=17.7-.67*max(0,p.y-59.5);
     float strip=(1-smoothstep(.48,1.32,abs(p.x-expected)))*smoothstep(43.32,44.13,p.y)
       *(1-smoothstep(64.6,66.2,p.y))*smoothstep(24,36,p.z)*(1-smoothstep(192,198,p.z));
     // Keep the entire muzzle-side return in the same material as
     // the engraved side. Only resume the original scan at its round lip.
     float front=smoothstep(128,146,p.z)*(1-smoothstep(193,198,p.z))
        *smoothstep(43.22,44.12,p.y)*(1-smoothstep(61.0,64.9,p.y))
        *smoothstep(15.1,17.1,p.x);
     float mask=max(front,max(fade,strip));
     if(_ArmLayer>.5)ReceiverDetail(uv,1-mask,finish);
     finish.albedo=lerp(finish.albedo,steel,mask);
     finish.smoothness+=.047h*grain*mask;
     // Keep indirect skylight on the shadow side without washing out lettering.
     finish.emission+=finish.albedo*float3(.035,.047,.065);
     float3 flank=normalize(lerp(normal,side,strip));
     // The recessed top section is round in cross section. Join the split
     // highlights without carrying the flat engraving colour onto the barrel.
     float crown=smoothstep(64.2,66.1,p.y)*(1-smoothstep(75,81,p.y))
        *smoothstep(11.4,13.5,p.x)*(1-smoothstep(15.1,16.4,p.x))
        *smoothstep(29,48,p.z)*(1-smoothstep(119,143,p.z));
     float3 rolled=TransformObjectToWorldNormal(float3(local.x<0?-14.7:14.7,(p.y-71)*1.09,0));
     // Continue grain across the crown where the scanned diffuse map splits.
     finish.albedo=lerp(finish.albedo,steel*.88,crown*.79);
     float3 topNormal=normalize(lerp(flank,rolled,.98*crown));
     // Forward of the round shoulder, the side is a second, straight bevel.
     // Match the two slopes at the step. UVs and normals are discontinuous
     // at the scan's 116 mm island, including the pixels above the old mask.
     float upper=smoothstep(64.9,66.25,p.y);
     float joinX=13.92-.565*(p.y-66);
     float fit=lerp(expected,joinX,upper);
     float ramp=smoothstep(76.0,88.0,p.z)*(1-smoothstep(192,198,p.z))
        *smoothstep(61.0,64.0,p.y)*(1-smoothstep(75.1,76.95,p.y))
        *(1-smoothstep(.52,1.45,abs(p.x-fit)));
     float3 bevel=TransformObjectToWorldNormal(float3(local.x<0?-1:1,lerp(.67,.565,upper),0));
     finish.albedo=lerp(finish.albedo,steel*lerp(1,.91,upper),ramp);
     float3 finalNormal=normalize(lerp(topNormal,bevel,ramp));
     // Project the Blender relief onto both moving surfaces. This avoids
     // parallax of separate, paper-thin glyphs at grazing viewing angles.
     [branch] if(_EtchOn>.5){
      float2 at=float2((p.z-20.)/160.,(p.y-42.)/40.+step(0.,local.x)*.5);
      float flankCut=smoothstep(15.6,17.15,p.x)*smoothstep(44,46,p.y)*
         (1-smoothstep(58,60,p.y))*smoothstep(38,44,p.z)*(1-smoothstep(172,176,p.z));
      float3 texel=SAMPLE_TEXTURE2D(_Etch,sampler_Etch,at).rgb;
      float ink=smoothstep(.055,.9,texel.r)*flankCut;
      float2 slope=(texel.gb*2.-1.)*flankCut;
      slope=sign(slope)*max(abs(slope)-.012,0.);
      float3 chip=TransformObjectToWorldDir(float3(0,1,0))*slope.y+TransformObjectToWorldDir(float3(0,0,1))*slope.x;
      finalNormal=normalize(finalNormal+chip*.24);
      float ridge=saturate(dot(slope,slope));
      finish.albedo*=1.+.17*ridge;
      finish.albedo=lerp(finish.albedo,finish.albedo*.104,ink);
      finish.emission*=1.-.88*ink;
      finish.metallic=lerp(finish.metallic,.025,ink);
      finish.smoothness=lerp(finish.smoothness,.172,ink);
      finish.smoothness+=.061*ridge;
     }
     result=finalNormal;
    }
    return result;
   }
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   float4 _PalmShadeLeft, _PalmShadeRight, _ThumbContactL, _ThumbContactR;
   half4 SlideLighting(InputData data, SurfaceData surface)
   {
    half4 lit=0;
    if(_ReviewSlide>0 && _ReviewSlide<4.5){
     if(_ReviewSlide<1.5) lit=half4(surface.albedo,1);
     else if(_ReviewSlide<2.5) lit=half4(data.normalWS*.5+.5,1);
     else if(_ReviewSlide<3.5) lit=half4(MainLightRealtimeShadow(data.shadowCoord).xxx,1);
     else {
      AmbientOcclusionFactor ao=CreateAmbientOcclusionFactor(data,surface);
      Light probe=SlideSun(data,CalculateShadowMask(data),ao);
      lit=half4(probe.shadowAttenuation.xxx,1);
     }
    }
    else {
     data.bakedGI=SampleSH(data.normalWS);
     lit=UniversalFragmentPBR(data,surface);
     float gap=min(distance(data.positionWS,_PalmShadeLeft.xyz)+_PalmShadeLeft.w,
                   distance(data.positionWS,_PalmShadeRight.xyz)+_PalmShadeRight.w);
     float pad=min(distance(data.positionWS,_ThumbContactL.xyz)+_ThumbContactL.w,
                   distance(data.positionWS,_ThumbContactR.xyz)+_ThumbContactR.w);
     lit.rgb*=1-max(.32*(1-smoothstep(.009,.042,gap)),.46*(1-smoothstep(.002,.014,pad)));
    }
    return lit;
   }
   #define UniversalFragmentPBR(inputs,surface) SlideLighting(inputs,surface)
   #define InitializeStandardLitSurfaceData(uv, data) input.normalWS=ReadFlank(uv,input.positionWS,input.normalWS,data)
   #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
