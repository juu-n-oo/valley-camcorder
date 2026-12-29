Shader "Valley/Starex Reference Surface"
{
 Properties {
  _BaseMap("Original FBX / photo atlas",2D)="white"{}
  _NormalMap("Original normal",2D)="bump"{}
  _FinishMap("Roughness metallic",2D)="white"{}
  _PanelPivot("Rest panel coordinates",Vector)=(0,0,0,0)
  _Kind("Surface class",Float)=58
  _BaseColor("Tint",Color)=(1,1,1,1)
 }
 SubShader {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass {
   Tags{"LightMode"="UniversalForward"}
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
   TEXTURE2D(_NormalMap);SAMPLER(sampler_NormalMap);
   TEXTURE2D(_FinishMap);SAMPLER(sampler_FinishMap);
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseColor;float4 _PanelPivot;float _Kind;
   CBUFFER_END
   struct A {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float4 color:COLOR;};
   struct V {float4 p:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;float mask:TEXCOORD3;half fog:TEXCOORD4;float3 panel:TEXCOORD5;};
   V Vert(A a) {V o;o.panel=a.p.xyz+_PanelPivot.xyz;o.world=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.world);o.n=TransformObjectToWorldNormal(a.n);o.uv=a.uv;o.mask=a.color.r;o.fog=ComputeFogFactor(o.p.z);return o;}
   half4 Frag(V i):SV_Target {
    // 55..57 are the smooth replacement body panels. These use measured
    // geometric normals and no UV atlas. Their paint matches 58/59.
    bool lens=_Kind==53||_Kind==54;
    bool shell=_Kind>=52 && _Kind<=57;
    half3 enamel=(_Kind==56||_Kind==59)?half3(.79,.78,.72):half3(.49,.515,.53);
    half3 base=shell?(_Kind==57?half3(.115,.124,.13):enamel):SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
    half3 n=normalize(i.n),view=GetWorldSpaceNormalizeViewDir(i.world);
    if(dot(n,view)<0)n=-n;
    half rough=.48,metal=0;
    if(shell){
     rough=(_Kind==57||_Kind==52) ? .48 : .30;metal=(_Kind==57||_Kind==52) ? 0 : .23;
     if(lens){
      base=(_Kind==53) ? half3(.46,.004,.009) : half3(.57,.58,.56);
      rough=.16;metal=.42;
     }
    }else if(_Kind<60) {
     half2 rm=SAMPLE_TEXTURE2D(_FinishMap,sampler_FinishMap,i.uv).rg;rough=rm.r;metal=rm.g;
     float3 dx=ddx(i.world),dy=ddy(i.world);float2 ux=ddx(i.uv),uy=ddy(i.uv);
     float det=ux.x*uy.y-ux.y*uy.x;float3 t=dx*uy.y-dy*ux.y,b=-dx*uy.x+dy*ux.x;
     if(abs(det)>1e-8&&dot(t,t)>1e-8&&dot(b,b)>1e-8) {
      half3 normal=SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,i.uv).xyz*2-1;
      n=normalize(n*.84+(normalize(t)*sign(det)*normal.x+normalize(b)*sign(det)*normal.y+n*normal.z)*.16);
     }
     if(_Kind==59){half lum=dot(base,half3(.299,.587,.114));base=lerp(base,half3(.99,.98,.94)*min(1,lum*1.42+.12),i.mask*.88);}
    }
    // Preserve the scan on glass, lamps, wheels and front fascia. Long decimated
    // triangles spanning several UV islands use a continuous factory finish.
    if(!shell && _PanelPivot.w>.5 && _Kind<60){
     float3 p=i.panel;
     float x=abs(p.x);
     if(_PanelPivot.w>1.5){
      // Only remove fragments covered by the replacement body panels.
      if(p.z>2.172 && p.y<1.193 && p.y>.255)discard;
      // The baked scan used an interrupted bumper around the number
      // plate. Only cut the area inside the new full-width return lips.
      if(x<.503 && p.z< -2.133 && p.y>.313 && p.y<.707)discard;
      if(p.z< -2.01 && p.y<.755){
       float shoulder=(1-smoothstep(.486,.646,x))*smoothstep(2.033,2.195,-p.z)*(1-smoothstep(.702,.755,p.y));
       base=lerp(base,half3(.058,.067,.069),shoulder);
       rough=lerp(rough,.48,shoulder);
       metal=lerp(metal,0,shoulder);
       n=normalize(lerp(n,normalize(i.n),shoulder));
      }
      if(x>.807&&p.z> -1.415&&p.z<2.2&&p.y<1.193&&p.y>.327){
       float dz=min(abs(p.z+1.435),abs(p.z-1.315));
       if(p.y>.327+sqrt(max(0,.157609-dz*dz)))discard;
      }
     }
     if(_PanelPivot.w>2.5){
      // The new induction duct sits on a continuous pressed sheet. Blend
      // away the former cavity's baked shadow on this bonnet only.
      float f=(1-smoothstep(.191,.260,abs(p.x-.203)))*smoothstep(1.734,1.828,-p.z)*(1-smoothstep(2.105,2.169,-p.z));
      base=lerp(base,enamel,f);
      rough=lerp(rough,.30,f);metal=lerp(metal,.23,f);
      n=normalize(lerp(n,normalize(i.n),f));
     }
     float side=smoothstep(.76,.84,x)*(1-smoothstep(1.73,1.89,-p.z));
     float rear=smoothstep(2.08,2.21,p.z);
     float sheet=max(side,rear)*smoothstep(.27,.34,p.y)*(1-smoothstep(1.08,1.14,p.y));
     float seam=abs(p.y-.732);
     float paint=smoothstep(.728,.736,p.y);
     // Match the replacement panel enamel at this seam.
     half3 panel=lerp(half3(.115,.124,.13),enamel,paint);
     panel*=1-.48*(1-smoothstep(.002,.007,seam));
     float rib=min(abs(p.y-.52),abs(p.y-.60));
     panel*=1-.20*side*(1-smoothstep(.004,.022,rib));
     base=lerp(base,panel,sheet);
     rough=lerp(rough,.48-.18*paint,sheet);metal=lerp(metal,.23*paint,sheet);
     float3 axis=normalize(float3(p.x<0?-1:1,0,0)*(1-rear)+float3(0,0,1)*rear);
     half3 normalWS=TransformObjectToWorldNormal(axis);
     if(dot(normalWS,view)<0)normalWS=-normalWS;
     n=normalize(lerp(n,normalWS,.78*sheet));
    }
    if(_Kind==52)base=half3(.058,.067,.069);
    Light light=GetMainLight(TransformWorldToShadowCoord(i.world));
    half diff=saturate(dot(n,light.direction));half visibility=lerp(.52,1,light.shadowAttenuation);
    half3 colour=base*(SampleSH(n)*.72+light.color*(.28+diff*.57)*visibility);
    half gloss=pow(saturate(dot(n,normalize(light.direction+view))),lerp(90,12,rough));
    half rim=pow(1-saturate(dot(n,view)),4);
    colour+=light.color*gloss*(_Kind==61?.18:.08+metal*.17)+half3(.56,.64,.66)*rim*(_Kind<60?.07:0);
    // Clear coat follows the reflected sky and the current weather lighting.
    half3 ray=reflect(-view,n);
    half fresnel=.04+.96*pow(1-saturate(dot(view,n)),5);
    half polish=1-saturate(rough);
    half3 bounce=max(0,SampleSH(ray));
    half sky=smoothstep(-.08,.34,ray.y);
    half3 reflected=bounce+half3(.20,.26,.32)*sky*light.color*visibility;
    if(_Kind<60){
     half amount=(.12+.63*polish)*(.15+fresnel*.65+.19*metal);
     colour=lerp(colour,reflected,amount);
     colour+=light.color*visibility*pow(saturate(dot(ray,light.direction)),134)*.22*polish;
    }else if(_Kind==61){
     colour+=reflected*(.042+.18*fresnel);
    }
    if(lens){
     // Molded ribs and small reflector facets inside the red and clear
     // lenses. Lock the pattern to the moving liftgate and filter by pixel
     // footprint so it fades cleanly to the untextured colour at distance.
     float x=abs(i.panel.x);
     float2 prism=float2(x*48,(i.panel.y-.45*(x-.62)*(x-.62))*123);
     half2 resolved=1-smoothstep(.22,.66,fwidth(prism));
     half2 facet=(1-4*abs(frac(prism)-.5))*resolved;
     half3 dye=(_Kind==53) ? half3(1,.011,.021) : half3(.94,.91,.84);
     half roll=saturate(dot(ray,light.direction)*.42+.42);
     half flash=saturate(roll+facet.y*.18+facet.x*.073);
     colour*=.77+.13*facet.y+.07*facet.x;
     colour+=dye*(flash*flash*.13+pow(flash,8)*.24)*visibility*light.color;
     colour+=.085*reflected+.23*gloss*light.color*visibility;
    }
    return half4(MixFog(colour*_BaseColor.rgb,i.fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}