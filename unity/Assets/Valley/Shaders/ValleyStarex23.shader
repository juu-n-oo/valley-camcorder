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
   float4 _HwayangWeather;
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
    half3 enamel=(_Kind==56||_Kind==59)?half3(.79,.78,.72):half3(.387,.416,.442);
    half3 base=shell?(_Kind==57?half3(.074,.081,.085):enamel):SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
    half3 n=normalize(i.n),view=GetWorldSpaceNormalizeViewDir(i.world);
    if(dot(n,view)<0)n=-n;
    half rough=.48,metal=0;
    if(shell){
     rough=(_Kind==57||_Kind==52) ? .48 : .30;metal=(_Kind==57||_Kind==52) ? 0 : .23;
     if(lens){
      base=(_Kind==53) ? half3(.137,.0023,.0048) : half3(.26,.278,.275);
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
     half3 panel=lerp(half3(.074,.081,.085),enamel,paint);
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
    // No flat key on the unlit skirt. Below the beltline the undercut and
    // rolled bumpers see more bounce from the road than the sky.
    half horizon=smoothstep(-.17,.21,n.y);
    half3 skyFill=lerp(half3(.095,.081,.069),half3(.147,.173,.201),horizon);
    half3 indirect=max(0,SampleSH(n))*.58+skyFill;
    half3 colour=base*(indirect+light.color*(.053+.69*diff)*visibility);
    if(shell){
     float2 sheet=float2(abs(i.panel.x),i.panel.y);
     if(abs(i.panel.z)>2.225 && sheet.x<.42 && _Kind!=52){
      float2 d=float2(sheet.x-.286,abs(sheet.y-.713)-.126);
      float well=1-smoothstep(-.013,.05,length(max(0,d))+min(0,max(d.x,d.y)));
      float seam=smoothstep(.805,.886,sheet.y)*(1-smoothstep(.888,.913,sheet.y));
      colour*=1-.17*well-.21*seam;
     }
     colour*=lerp(.735,1,smoothstep(.26,.65,sheet.y));
    }
    if(_Kind>=60)colour+=base*half3(.128,.104,.079)*(.48+.52*horizon);
    half gloss=pow(saturate(dot(n,normalize(light.direction+view))),lerp(90,12,rough));
    half rim=pow(1-saturate(dot(n,view)),4);
    colour+=light.color*gloss*(_Kind==61?.18:.08+metal*.17)+half3(.56,.64,.66)*rim*(_Kind<60?.07:0);
    // Clear coat follows the reflected sky and the current weather lighting.
    half3 ray=reflect(-view,n);
    half fresnel=.04+.96*pow(1-saturate(dot(view,n)),5);
    half polish=1-saturate(rough);
    half3 bounce=max(0,SampleSH(ray));
    half sky=smoothstep(-.08,.34,ray.y);
    half wetEnamel=saturate(_HwayangWeather.x*1.36)*saturate(.68+.46*n.y);
    half film=(_Kind<60 && _Kind>54)?wetEnamel:0;
    half3 probe=GlossyEnvironmentReflection(ray,i.world,rough*(1-.38*film),1,GetNormalizedScreenSpaceUV(i.p));
    half3 ambient=lerp(half3(.056,.046,.038),half3(.264,.321,.415),sky)*visibility;
    half3 reflected=lerp(bounce,clamp(probe,0,2.6),.71)+light.color*ambient;
    if(_Kind<60){
     half amount=(.13+.76*polish)*(.159+fresnel*.72+.24*metal+.155*film);
     // Body reflections straddle the environment horizon. Preserve the
     // cladding's grain and the high crease independent of sky intensity.
     if(_Kind>=55 && _Kind<=59){
      half roadView=1-smoothstep(-.16,.135,ray.y);
      half scuff=saturate(1.3-1.72*n.y);
      reflected=lerp(reflected,SampleSH(half3(0,-1,0))*.29+half3(.034,.030,.026),roadView*scuff*.54);
      half shoulder=smoothstep(.755,.97,i.panel.y)*(1-smoothstep(1.035,1.16,i.panel.y));
      colour*=1-shoulder*(.08+.074*roadView);
     }
     if(shell&&!lens)amount*=.76+.46*smoothstep(.45,1.,i.panel.y);
     colour=lerp(colour,reflected,saturate(amount));
     colour+=light.color*visibility*pow(saturate(dot(ray,light.direction)),134)*.22*polish;
    }else if(_Kind==61){
     colour+=reflected*(.042+.18*fresnel);
    }
    if(lens){
     // Molded ribs and small reflector facets inside the red and clear
     // lenses. Lock the pattern to the moving liftgate and filter by pixel
     // footprint so it fades cleanly to the untextured colour at distance.
     float x=abs(i.panel.x);
     // Unwrap both the rear face and quarter return. The same
     // local-coordinate grooves survive opening the gate and braking.
     float backDepth=abs(i.panel.z);
     float run=x+smoothstep(.748,.901,x)*max(0.,2.219-backDepth);
     float2 prism=float2(run*65,(i.panel.y-.42*(x-.62)*(x-.62))*115);
     half2 resolved=1-smoothstep(.22,.66,fwidth(prism));
     half2 facet=(1-4*abs(frac(prism)-.5))*resolved;
     half3 dye=(_Kind==53) ? half3(1,.011,.021) : half3(.94,.91,.84);
     half roll=saturate(dot(ray,light.direction)*.42+.42);
     half flash=saturate(roll+facet.y*.18+facet.x*.073);
     colour*=.77+.13*facet.y+.07*facet.x;
     colour+=dye*(flash*flash*.13+pow(flash,8)*.24)*visibility*light.color;
     // A convex cover, dark backing cup and two reflector wells per side.
     // Use the authored local panel frame to keep caustics inside a moving
     // segmented lens. The high spots are reflections, not emissive lights.
     float lateral=min(abs(run-.569),min(abs(run-.824),abs(run-1.017)));
     float ring=length(float2(lateral*9.8,(i.panel.y-1.014)*10.6));
     float cup=saturate(1-ring*ring);
     float bell=pow(saturate(1-abs(ring-.61)),9);
     float stripe=smoothstep(-.45,.54,ray.y);
     half spot=pow(cup,7.0);
     half incident=saturate(dot(n,view));
     half opticsFill=lerp(.23,.64,visibility);
     half3 optics=dye*(.024+.115*cup+.13*bell+.041*stripe)*opticsFill;
     optics+=dye*(1.16*spot+.35*bell*cup)*incident*(visibility+.11);
     optics+=dye*pow(roll,7)*(.34+.31*bell)*light.color*visibility;
     optics*=.86+.115*facet.y+.105*facet.x;
     half3 lensDiffuse=lerp(colour*half3(.98,.83,.86),optics,.71);
     if(_Kind==53)lensDiffuse*=half3(.92,.34,.42);
     else lensDiffuse+=half3(.128,.138,.144)*stripe*incident*visibility;
     half polarity=pow(saturate(1-abs(dot(n,view)-.7)*2),4);
     lensDiffuse+=dye*(.009+.033*polarity)*incident;
     colour=lensDiffuse+reflected*(.029+.134*fresnel+.056*stripe)+.235*gloss*light.color*visibility;
    }
    return half4(MixFog(colour*_BaseColor.rgb,i.fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}