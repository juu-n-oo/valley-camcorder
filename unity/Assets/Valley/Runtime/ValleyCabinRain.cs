using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  internal float RainDepth {get;private set;}
  Mesh poolMesh,dropMesh;
  Vector3[] poolPoints,dropPoints;
  float dripTime,roofCheck;
  bool roofBlocked;
  const int W=25,L=30,Drops=36;
  void WetFloor(){
   int[] indices=new int[(W-1)*(L-1)*6];int n=0;
   poolPoints=new Vector3[W*L];
   for(int z=0;z<L-1;z++)for(int x=0;x<W-1;x++){
    int a=z*W+x;
    indices[n++]=a;indices[n++]=a+W;indices[n++]=a+1;
    indices[n++]=a+1;indices[n++]=a+W;indices[n++]=a+W+1;
   }
   poolMesh=new Mesh{name="Footwell water",vertices=poolPoints,triangles=indices};
   var water=Ink("Clear water",new Color(.135f,.226f,.265f,.61f));
   water.SetFloat("_Surface",1);water.SetFloat("_Smoothness",.97f);
   water.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);water.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
   water.SetFloat("_ZWrite",0);water.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");water.renderQueue=3000;
   var pool=Node(transform,"Rain under seats",default);
   RenderPart(pool,poolMesh,water);pool.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
   dropPoints=new Vector3[Drops*4];
   int[] tris=new int[Drops*6];
   for(int i=0;i<Drops;i++){
    int a=i*4,j=i*6;tris[j]=a;tris[j+1]=a+1;tris[j+2]=a+2;tris[j+3]=a;tris[j+4]=a+2;tris[j+5]=a+3;
   }
   dropMesh=new Mesh{name="Rain through sunroof",vertices=dropPoints,triangles=tris};
   var glint=Ink("Rain streak",new Color(.53f,.69f,.7f));
   glint.SetFloat("_Cull",0);glint.EnableKeyword("_EMISSION");glint.SetColor("_EmissionColor",new Color(.27f,.39f,.41f));
   var drops=Node(transform,"Hatch streaks",default);
   RenderPart(drops,dropMesh,glint);drops.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
  }
  internal void CabinRain(float dt,bool rain){
   if(!rain&&RainDepth<=0)return;
   if(roofCheck<=Time.time){
    roofCheck=Time.time+.55f;
    roofBlocked=Physics.Raycast(transform.TransformPoint(0,2.22f,-.64f),Vector3.up,10,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   }
   bool wet=rain&&!roofBlocked;
   RainDepth=Mathf.Clamp(RainDepth+dt*(wet?.0014f:-.00078f),0,.128f);
   if((transform.position-owner.view.transform.position).sqrMagnitude>225&&!Human)return;
   if(!poolMesh)WetFloor();
   dripTime+=dt;
   if(dripTime<.033f)return;
   dripTime=0;
   float t=Time.time;
   var gravity=transform.InverseTransformDirection(Vector3.up);
   for(int j=0;j<L;j++)for(int i=0;i<W;i++){
    float x=(float)i/(W-1)*1.44f-.72f,z=(float)j/(L-1)*1.568f-1.016f;
    float wave=.0038f*Mathf.Sin(14*x+4*t)*Mathf.Cos(16*z-6*t);
    float ring=Mathf.Repeat(t*2,1);
    float radius=Mathf.Sqrt(x*x+(z+.61f)*(z+.61f));
    if(wet)wave+=.012f*(1-ring)*Mathf.Exp(-410*(radius-ring*.47f)*(radius-ring*.47f));
    float y=.233f+RainDepth+wave-Mathf.Clamp(x*gravity.x+z*gravity.z,-.06f,.06f);
    poolPoints[j*W+i]=new(x,RainDepth>0?Mathf.Max(.231f,y):.18f,z);
   }
   poolMesh.vertices=poolPoints;poolMesh.RecalculateNormals();poolMesh.RecalculateBounds();
   for(int i=0;i<Drops;i++){
    float f=Mathf.Repeat(t*(2.6f+.1f*(i%7))+i*.618f,1);
    float x=.326f*Mathf.Sin(i*8.23f+Mathf.Floor(t*2)*.3f);
    float z=-.625f+.301f*Mathf.Cos(i*3.53f);
    float bottom=(Mathf.Abs(x)>.15f?.755f:.241f+RainDepth);
    var p=new Vector3(x,Mathf.Lerp(2.07f,bottom,f),z);
    var w=Vector3.right*(wet?.0025f:0);
    var line=Vector3.up*.075f;
    if(f>.91f){w*=4;line=Vector3.forward*.016f;}
    int a=i*4;dropPoints[a]=p-w;dropPoints[a+1]=p+w;dropPoints[a+2]=p+w+line;dropPoints[a+3]=p-w+line;
   }
   dropMesh.vertices=dropPoints;dropMesh.RecalculateBounds();
  }
 }
}
