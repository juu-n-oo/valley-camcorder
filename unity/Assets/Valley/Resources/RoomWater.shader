Shader "Valley/RoomWater" {
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _LeakPoint;
    float4 _LeakFlow;
    float4 _SecondLeak;
    float4 _SecondFlow;
    float4 _DoorPlane;
    float4 _DoorCurrent;
   CBUFFER_END
   struct V {float4 p:SV_POSITION;float3 world:TEXCOORD0;float3 contact:TEXCOORD1;float2 second:TEXCOORD2;};
   V vert(float4 p:POSITION){
    V o;
    o.world=TransformObjectToWorld(p.xyz);
    // Join the bathroom and hall at their actual, changing water levels.
    float along=dot(o.world.xz-_DoorPlane.xy,_DoorPlane.zw);
    o.world.y+=(.5-smoothstep(-.0625,.0625,along))*_DoorCurrent.y;
    float h=o.world.y-_LeakPoint.w;
    float d=_LeakPoint.y-o.world.y;
    float vy=_LeakFlow.y;
    // Predict the centre of the actual outgoing arc on this sheet. Rising
    // water moves the contact upstream and eventually drowns the outlet.
    float flight=max(0,(vy+sqrt(max(0,vy*vy+21.58*d)))/10.79);
    o.contact=float3(_LeakPoint.xz+flight*_LeakFlow.xz,h);
    float vy2=_SecondFlow.y;
    float t2=max(0,(vy2+sqrt(max(0,vy2*vy2+21.58*(_SecondLeak.y-o.world.y))))/10.79);
    o.second=_SecondLeak.xz+t2*_SecondFlow.xz;
    o.world.y+=min(.0019,h*.15)*sin(dot(o.world.xz,float2(11,4))+_Time.y*3.8)*sin(o.world.z*6-_Time.y*2.3);
    o.p=TransformWorldToHClip(o.world);
    return o;
   }
   half4 frag(V i):SV_Target{
    float2 p=i.world.xz;
    float2 delta=p-i.contact.xy;
    float r=max(.001,length(delta));
    float time=_Time.y;
    float damping=saturate(1-10*max(fwidth(p.x),fwidth(p.y)));
    float2 swell=sin(float2(dot(p,float2(4.6,2.1)),dot(p,float2(-1.7,6.4)))+time*float2(1.6,-1.8));
    float2 crossSea=cos(float2(dot(p,float2(13,-5)),dot(p,float2(7,19)))+swell.yx*2+time*float2(2.1,3.5));
    float2 textureWaves=sin(float2(dot(p,float2(33,45)),dot(p,float2(61,-39)))+crossSea.yx*2-time*float2(5.2,7));
    float active=smoothstep(-.05,.08,_LeakPoint.y-i.world.y+_LeakFlow.y*_LeakFlow.y*.046);
    float disturbance=exp2(-r*2.65)*active;
    float ring=cos(r*55-time*17+.5*crossSea.x)+.52*sin(90*r-time*28+.72*textureWaves.y);
    float2 slope=swell*.025+crossSea*.013+textureWaves*.006;
    slope+=delta/r*ring*disturbance*.22;
    float foam2=0;
    [branch] if(_SecondLeak.w>.5){
     float2 a=p-i.second;
     float radius=max(.001,length(a));
     float strength=exp2(-radius*2.65)*smoothstep(-.05,.08,_SecondLeak.y-i.world.y+_SecondFlow.y*_SecondFlow.y*.046);
     float ripple=cos(54*radius-time*16.5+.6*crossSea.y)+.52*sin(91*radius-time*27+.7*textureWaves.x);
     slope+=a/radius*ripple*strength*.22;
     foam2=strength*strength*smoothstep(.35,1.19,ripple+textureWaves.y*.67)*damping;
    }
    // Fan out a shallow wave from the opening. Its pressure falls with
    // the measured outflow, independent of the original pipe jet.
    float2 fromDoor=p-_DoorPlane.xy;
    float2 across=float2(-_DoorPlane.w,_DoorPlane.z);
    float run=dot(fromDoor,_DoorPlane.zw);
    float side=dot(fromDoor,across);
    float spread=.49+.42*max(0,run);
    float intensity=_DoorCurrent.x*saturate(1-run*.48)*saturate(1-abs(side)/spread)*damping;
    float crest=sin(36*(run+side*side*.56)-time*14+crossSea.x);
    slope+=intensity*(crest*.15*_DoorPlane.zw+crossSea*.064);
    float3 n=normalize(float3(slope.x*damping,1,slope.y*damping));
    float3 v=GetWorldSpaceNormalizeViewDir(i.world);
    float rim=pow(1-saturate(abs(dot(n,v))),4);
    float3 axis=reflect(-v,n);
    float depth=saturate(i.contact.z*2.35);
    Light sun=GetMainLight();
    float glint=pow(saturate(dot(n,SafeNormalize(v+sun.direction))),210);
    // Broken skylight and grazing reflections, with a mostly transparent
    // centre at low water. Foam is limited to the point of impact.
    float window=smoothstep(.68,.89,abs(axis.x*.64+axis.z*.77))*smoothstep(.1,.31,axis.y);
    float foam=disturbance*disturbance*smoothstep(.35,1.19,ring+textureWaves.x*.67)*damping;
    foam=max(foam,foam2)+intensity*smoothstep(.28,1.25,crest+textureWaves.y*.55);
    half3 tint=lerp(half3(.046,.142,.17),half3(.04,.105,.112),depth);
    tint+=half3(.33,.49,.57)*(.14*window+rim*.85)+sun.color*glint*.59;
    tint+=half3(.64,.73,.71)*foam+(.007*swell.y+.006*crossSea.x)*damping;
    // Soft skylight catches the crests even on days without direct sun.
    float fleck=smoothstep(.032,.056,slope.x-.54*slope.y)*damping;
    tint+=half3(.19,.26,.29)*fleck*(.42+window+intensity);
    return half4(tint,saturate(.265+.24*depth+.42*rim+.34*foam+.13*glint+.09*fleck));
   }
   ENDHLSL
  }
 }
}