// Branch transport is stored per vertex. Obstructions share a position
// field with the authored granite seats, independent of camera and resolution.
TEXTURE2D(_CreekStones); SAMPLER(sampler_CreekStones);
float4 _CreekGrid;
float4 OutcropWake(float2 position,float2 flow,float2 side,float rise,float time,float grain)
{
    if (_CreekGrid.z<=0) return 0;
    float2 cell=floor((position-_CreekGrid.xy)*.5)+.5;
    float4 mark=SAMPLE_TEXTURE2D_LOD(_CreekStones,sampler_CreekStones,cell*_CreekGrid.zw,0);
    if (mark.b<=0) return 0;
    float radius=mark.b*2;
    float above=mark.a*2-.4-rise;
    float wetted=1-smoothstep(.015,.28,above);
    float2 arm=position-(_CreekGrid.xy+cell*2+(mark.rg-.5)*12);
    float reach=dot(arm,flow);
    float across=dot(arm,side);
    float drain=1-smoothstep(1.97,3.52,length(arm));
    float z=reach/max(.45,radius);
    float distanceFromRim=abs(length(arm)-radius*.88);
    float dash=.31+.69*smoothstep(.31,.74,grain);
    float lip=(1-smoothstep(.11,.58,distanceFromRim))
                *(1-smoothstep(.03,.81,z))*dash;
    float shoulder=abs(across)-radius*(.92+.18*z)+.24*(grain-.5);
    float trough=1-smoothstep(.08,.46,abs(shoulder));
    float standing=sin(z*8.3-time*4.57+grain*1.75);
    float tracks=smoothstep(-.48,.22,z)*trough*(.59+.41*standing);
    float shadow=smoothstep(0,.84,z)*(1-smoothstep(.09,.96,abs(across)/radius));
    float strength=drain*wetted;
    return strength*float4(lip,tracks,shadow,(trough+lip)*sign(across));
}
float2 Raindrop(float2 q,float t,float seed,out float white)
{
    // One short wave packet per cell. No global oscillation or particle
    // emitters attached to the camera. Soft envelope at every tile edge.
    float2 key=floor(q);
    float3 phase=frac(float3(key.x,key.y,key.x)*float3(.1071,.1013,.1179)+seed);
    phase+=dot(phase,phase.yzx+17.35);
    float3 random3=frac((phase.xzy+phase.yzz)*phase.zyx);
    float age=frac(t+random3.z);
    float2 radial=frac(q)-(.31+.38*random3.xy);
    float r=length(radial);
    float edge=r-.255*age;
    float pulse=(1-smoothstep(.02,.066,abs(edge)))*(1-smoothstep(.38,1.,age))*smoothstep(.025,.14,age);
    float wave=sin(edge*86);
    white=.21*pulse*saturate(wave);
    return radial/max(.014,r)*(pulse*wave);
}
float2 MovingSurface(float2 q,float t,float2 direction,float2 across,float4 wave,
                     float footprint,float agitation,float rain,out float drops)
{
    // Phase fronts are fixed in world coordinates through a bend. The
    // local tangent rotates the velocity and ripple anisotropy only.
    float3 phi=float3(dot(q,float2(2.15,3.31)),dot(q,float2(-5.09,7.37)),
                      dot(q,float2(16.10,6.52)))+wave.xyz*float3(.48,.61,.83);
    float3 small=sin(phi-fmod(t*float3(2.39,4.85,8.11),6.2831853));
    small*=1-smoothstep(float3(.21,.079,.037),float3(.64,.29,.13),footprint.xxx);
    float2 slope=direction*(.039*wave.x+.023*wave.y+.016*wave.z+.016*small.y)
               +across*(.025*wave.y-.012*wave.x+.019*wave.z+.017*small.z)
               +float2(.013*small.x+.014*small.y,.019*small.x-.017*small.z);
    slope*=.78+.46*agitation;
    float resolved=rain*(1-smoothstep(.01,.057,footprint));
    drops=0;
    if(resolved>0){
        float a,b;
        float2 ripple=Raindrop(q*1.76,t*2.06,.82,a)+Raindrop(q*2.27+15.21,t*2.67,.16,b);
        slope+=ripple*(resolved*.145);
        drops=resolved*(a+b);
    }
    return slope;
}
