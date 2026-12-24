using System.Collections.Generic;
using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  // Bake each moving assembly in pivot space, keeping one draw per finish.
  sealed class TrimBuilder {
   readonly Dictionary<string,List<CombineInstance>> groups=new();
   static readonly Dictionary<string,Mesh> library=new();
   readonly ValleyHouseArmor car;
   readonly Transform pivot;
   readonly string id;
   public TrimBuilder(ValleyHouseArmor c,Transform p,string name){car=c;pivot=p;id=name;}
   static Mesh Patch(string key,int m,int n,System.Func<float,float,Vector3> sample,bool reverse=false){
    if(library.TryGetValue(key,out var mesh))return mesh;
    var v=new Vector3[(m+1)*(n+1)];var f=new int[m*n*6];int idx=0;
    for(int j=0;j<=n;j++)for(int i=0;i<=m;i++){
     int a=i+j*(m+1);
     v[a]=sample((float)i/m,(float)j/n);
     if(i==m||j==n)continue;
     int b=a+1,c=a+m+1;
     f[idx++]=a;f[idx++]=b;f[idx++]=c;f[idx++]=c;f[idx++]=b;f[idx++]=c+1;
    }
    if(reverse)System.Array.Reverse(f);
    mesh=new Mesh{name=key,vertices=v,triangles=f};mesh.RecalculateNormals();
    return library[key]=mesh;
   }
   void Add(string paint,Mesh mesh,Vector3 pos,Vector3 size,Quaternion rot){
    if(!groups.TryGetValue(paint,out var g))groups[paint]=g=new();
    g.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(pos,rot,size)});
   }
   static float Round(float x,float p)=>Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),p);
   public void Pad(string mat,Vector3 p,Vector3 dim,float tilt=0,float angle=0,bool round=false){
    var shape=Patch(round?"ovoid":"piped cushion",32,16,(u,v)=>{
     float lon=u*2*Mathf.PI,lat=(v-.5f)*Mathf.PI,k=round?1:.38f;
     float w=Round(Mathf.Cos(lat),k)*.5f;
     return new Vector3(w*Round(Mathf.Cos(lon),k),Round(Mathf.Sin(lat),k)*.5f,w*Round(Mathf.Sin(lon),k));
    },true);
    Add(mat,shape,p,dim,Quaternion.Euler(tilt,0,angle));
   }
   public void Rim(string mat,Vector3 p,float radius,float thickness,bool sideways=false){
    string name="Turned "+radius+" "+thickness;
    var shape=Patch(name,80,14,(u,v)=>{
     float a=u*2*Mathf.PI,b=v*2*Mathf.PI,r=radius+thickness*Mathf.Cos(b);
     return new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,thickness*Mathf.Sin(b));
    });
    Add(mat,shape,p,Vector3.one,Quaternion.Euler(0,sideways?90:0,0));
   }
   public void Rod(string mat,Vector3 a,Vector3 b,float diameter){
    var d=b-a;
    Add(mat,Shape(PrimitiveType.Cylinder),(a+b)*.5f,new(diameter,d.magnitude*.5f,diameter),Quaternion.FromToRotation(Vector3.up,d));
   }
   public void Bonnet(int hull,float start,float height){
    // Close the aperture left by the baked-in donor weapons. Roll the lip into the surviving paint.
    float end=hull switch{1=>1.24f,2=>1.73f,3=>1.14f,4=>1.55f,_=>1.49f};
    float width=hull switch{3=>.58f,4=>.51f,_=>.82f};
    Add("Body",Patch(id+"Crown",48,32,(u,v)=>{
     float a=u*2-1,b=Mathf.Max(0,(v-.8f)*5),edge=Mathf.Abs(a);
     float arch=.046f*(1-a*a)+.016f*Mathf.Sin(v*Mathf.PI);
     float fall=hull==3?.12f*v*v:hull==1?.064f*v*v:.024f*v*v;
     return new Vector3(a*width*(1-.048f*b*b),height+.017f+arch-fall-.125f*Mathf.Pow(edge,12)-.125f*b*b,Mathf.Lerp(start-.075f,end,v));
    },true),Vector3.zero,Vector3.one,Quaternion.identity);
   }
   public void Glass(string label,System.Func<float,float,Vector3> sample,bool reverse){
    Add("Shade",Patch(id+label,20,12,sample,reverse),Vector3.zero,Vector3.one,Quaternion.identity);
   }
   public void Finish(){
    foreach(var item in groups){
     string key=id+" / "+item.Key;
     if(!library.TryGetValue(key,out var mesh)){
      mesh=new Mesh{name=key,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
      mesh.CombineMeshes(item.Value.ToArray());library[key]=mesh;
     }
     var node=Node(pivot,key,default);
     RenderPart(node,mesh,car.paints[item.Key]);
     if(item.Key=="Shade")node.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
   }
  }
  readonly Transform[] cuffs=new Transform[2];
  internal void CoverWrist(bool left,Vector3 elbow,Transform hand,bool visible){
   int i=left?0:1;
   if(!visible){
    if(cuffs[i])cuffs[i].gameObject.SetActive(false);
    return;
   }
   var sleeve=cuffs[i];
   if(!sleeve){
    sleeve=cuffs[i]=Node(transform,"Knitted cuff",default);
    var b=new TrimBuilder(this,sleeve,"Ribbed sleeve");
    b.Rod("Leather",new(0,0,-.93f),new(0,0,-.18f),.090f);
    b.Pad("Leather",new(0,0,-.76f),new(.103f,.108f,.59f),0,0,true);
    b.Rod("Rubber",new(0,0,-.27f),new(0,0,.049f),.094f);
    for(int n=0;n<7;n++)b.Rim(n==1?"Seam":"Vinyl",new(0,0,.025f-n*.041f),.047f,.0029f);
    b.Pad("Rubber",new(0,0,.016f),new(.093f,.091f,.119f),0,0,true);
    b.Finish();
   }
   sleeve.gameObject.SetActive(true);
   var d=hand.position-elbow;
   float scale=Mathf.Clamp(hand.lossyScale.x,.61f,.81f)/SizeFactor;
   sleeve.SetPositionAndRotation(hand.position,Quaternion.LookRotation(d.sqrMagnitude>.00001f?d:hand.forward,hand.up));
   sleeve.localScale=new(scale,scale,Mathf.Clamp(d.magnitude,.09f,.45f)/SizeFactor);
  }
  internal void HideCuffs(){foreach(var cuff in cuffs)if(cuff)cuff.gameObject.SetActive(false);}
  void Upholstery(){
   Ink("Shade",HouseKit.Hex("151720")).SetFloat("_Smoothness",.36f);
   Ink("Leather",HouseKit.Hex("24212a"));
   Ink("Piping",HouseKit.Hex("918676"));
   Ink("Stitch",HouseKit.Hex("bba78e"));
   Ink("Steel",HouseKit.Hex("878c91")).SetFloat("_Metallic",.74f);
   var wheel=new TrimBuilder(this,helm,"Leather helm");
   wheel.Rim("Leather",default,.193f,.021f);
   wheel.Rim("Seam",new(0,0,-.012f),.177f,.002f);
   wheel.Rim("Rubber",default,.195f,.018f);
   for(int i=0;i<56;i++){
    var q=Quaternion.Euler(0,0,i*360f/56);
    wheel.Rod("Stitch",q*new Vector3(-.003f,.181f,-.016f),q*new Vector3(.004f,.184f,-.019f),.0016f);
   }
   foreach(float a in new[]{-1f,1f}){
    wheel.Pad("Leather",new(.129f*a,.014f,0),new(.133f,.05f,.03f),0,9*a);
    wheel.Pad("Steel",new(.125f*a,.007f,-.016f),new(.109f,.012f,.005f),0,9*a);
    wheel.Pad("Leather",new(.161f*a,.061f,-.005f),new(.048f,.087f,.043f),0,22*a,true);
    wheel.Pad("Rubber",new(.039f*a,-.113f,0),new(.026f,.159f,.024f),0,-14*a);
   }
   wheel.Pad("Leather",new(0,0,-.006f),new(.182f,.138f,.064f));
   wheel.Pad("Rubber",new(0,0,-.032f),new(.158f,.102f,.026f));
   wheel.Rim("Steel",new(0,0,-.047f),.023f,.003f);
   wheel.Pad("Steel",new(0,0,-.047f),new(.035f,.011f,.006f),0,25);
   wheel.Finish();
   if(!Scout){
    Bucket(seatBack,new(-.392f,.614f,-.28f));
    var latch=new TrimBuilder(this,door,"Door pulls");
    latch.Pad("Rubber",new(.046f,.69f,.64f),new(.044f,.096f,.24f));
    latch.Pad("Steel",new(.088f,.69f,.64f),new(.036f,.028f,.187f),7);
    latch.Rod("Steel",new(-.066f,.645f,.693f),new(-.004f,.645f,.693f),.021f);
    latch.Pad("Steel",new(-.077f,.645f,.693f),new(.058f,.073f,.073f));
    latch.Finish();
   }
   else{
    var old=transform.Find("Cab/CabDark");
    if(old)old.GetComponent<Renderer>().enabled=false;
    var liner=new TrimBuilder(this,transform,"Recessed footwell");
    liner.Pad("Rubber",new(0,.191f,-.169f),new(1.735f,.083f,2.26f));
    liner.Pad("Vinyl",new(0,1.209f,.75f),new(.254f,.123f,.218f));
    liner.Rod("Steel",new(0,1.65f,.686f),new(0,1.79f,.686f),.011f);
    liner.Finish();
    foreach(var s in places){Bucket(transform,s.Cushion);DoorTrim(s);}
    var h=fit.s;
    var front=new TrimBuilder(this,screen,"Windshield "+design);
    float top=design==4?.316f:design==7?.203f:design==3?.082f:.167f;
    front.Glass("front",(u,v)=>new((u-.5f)*Mathf.Lerp(1.625f,1.503f,v),Mathf.Lerp(h[5]-.045f,h[9]+.022f,v),
       Mathf.Lerp(h[4]-.042f,top,v)-.107f*Mathf.Pow(2*u-1,2)),false);
    front.Finish();
    var rear=new TrimBuilder(this,transform,"Tailgate glass "+design);
    rear.Glass("rear",(u,v)=>new((u-.5f)*1.46f,Mathf.Lerp(h[5]-.03f,h[9],v),
       Mathf.Lerp(design==7?-1.087f:-1.73f,design==7?-.904f:-1.56f,v)+.093f*Mathf.Pow(2*u-1,2)),true);
    rear.Finish();
   }
  }
  void Bucket(Transform t,Vector3 p){
   var b=new TrimBuilder(this,t,"Seat "+p);
   b.Pad("Vinyl",p+new Vector3(0,-.043f,.055f),new(.617f,.148f,.548f));
   b.Pad("Leather",p+new Vector3(0,.366f,-.219f),new(.556f,.806f,.165f),-9);
   b.Pad("Vinyl",p+new Vector3(0,.39f,-.149f),new(.381f,.638f,.084f),-9);
   for(int i=-2;i<=2;i++){
    b.Rod("Seam",p+new Vector3(i*.064f,.13f,-.066f),p+new Vector3(i*.064f,.652f,-.147f),.005f);
    b.Rod("Seam",p+new Vector3(i*.064f,.032f,-.09f),p+new Vector3(i*.064f,.032f,.255f),.004f);
   }
   foreach(float a in new[]{-1f,1f}){
    b.Pad("Leather",p+new Vector3(.239f*a,.385f,-.157f),new(.119f,.713f,.197f),-9,0,true);
    b.Pad("Leather",p+new Vector3(.25f*a,.003f,.052f),new(.124f,.137f,.534f),0,0,true);
    b.Rod("Steel",p+new Vector3(.104f*a,.722f,-.26f),p+new Vector3(.104f*a,.867f,-.27f),.022f);
    b.Rod("Piping",p+new Vector3(.185f*a,.114f,-.074f),p+new Vector3(.185f*a,.659f,-.158f),.006f);
   }
   b.Pad("Leather",p+new Vector3(0,.927f,-.27f),new(.399f,.253f,.184f),-5);
   b.Pad("Vinyl",p+new Vector3(0,.924f,-.199f),new(.336f,.185f,.05f),-5);
   b.Finish();
  }
  void DoorTrim(Place s){
   float a=s.Side;var h=fit.s;
   float length=s.index<2?h[6]-h[7]:h[7]-h[8];
   var b=new TrimBuilder(this,s.door,"Inner door "+design+" "+s.index);
   b.Pad("Rubber",new(.056f*a,1.079f,-length*.808f),new(.035f,.072f,.198f));
   b.Pad("Steel",new(.077f*a,1.079f,-length*.808f),new(.027f,.028f,.164f));
   b.Pad("Vinyl",new(-.012f*a,.811f,-length*.5f),new(.065f,.669f,length*.973f));
   b.Pad("Leather",new(-.047f*a,.839f,-length*.5f),new(.029f,.424f,length*.88f));
   b.Pad("Rubber",new(-.073f*a,.833f,-length*.651f),new(.078f,.06f,.278f),5);
   b.Pad("Rubber",new(-.064f*a,1.025f,-length*.642f),new(.031f,.084f,.213f));
   b.Pad("Steel",new(-.086f*a,1.035f,-length*.642f),new(.03f,.023f,.166f),-7);
   b.Rod("Seam",new(-.054f*a,1.117f,-length*.95f),new(-.054f*a,1.117f,-length*.049f),.009f);
   b.Finish();
   var crank=new TrimBuilder(this,s.crank,"Rotary handle");
   crank.Rim("Steel",default,.034f,.006f,true);
   crank.Rod("Leather",new(.057f,0,0),new(-.012f,0,0),.062f);
   crank.Pad("Steel",new(-.013f,-.059f,0),new(.018f,.152f,.035f),0,-8);
   crank.Rod("Steel",new(0,-.119f,0),new(-.081f,-.119f,0),.019f);
   crank.Pad("Rubber",new(-.063f,-.119f,0),new(.071f,.049f,.049f));
   crank.Rim("Seam",new(-.088f,-.119f,0),.021f,.0024f,true);
   crank.Finish();
   var glass=new TrimBuilder(this,s.pane,"Side glass "+design+" "+s.index);
   glass.Glass("window",(u,v)=>{
    float front=s.index<2?Mathf.Lerp(.01f,design==4?.16f:.341f,v):.012f;
    return new Vector3(a*(-.031f-.068f*v*v+.022f*Mathf.Sin(u*Mathf.PI)),Mathf.Lerp(h[5]-.06f,h[9],v),-Mathf.Lerp(front,length-.015f,u));
   },a<0);
   glass.Finish();
  }
 }
}
