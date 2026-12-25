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
  // H5 and H5T share the shell profile but use different hinge coordinates.
  void AmphibiousLiner(){
   var b=new TrimBuilder(this,door,tracks?"H5T watertight liner":"H5 watertight liner");
   Vector3 P(float x,float y,float z)=>new Vector3(x,y,z)-door.localPosition;
   void Pad(string mat,float x,float y,float z,float thick,float tall,float wide)=>
    b.Pad(mat,P(x,y,z),new(thick,tall,wide));
   // Keep the door card inside the donor's curved outer skin. Echo the
   // eight-sided window and the narrow moulding around the original cabin.
   Ink("Pearl",Color.Lerp(paints["Wall"].color,HouseKit.Hex("eacbac"),.32f)).SetFloat("_Smoothness",.38f);
   Ink("Seafoam",Color.Lerp(paints["Frame"].color,HouseKit.Hex("6de3b4"),.54f)).SetFloat("_Smoothness",.52f);
   Ink("Lagoon",HouseKit.Hex("22636a")).SetFloat("_Smoothness",.32f);
   Ink("Storm blue",HouseKit.Hex("323951")).SetFloat("_Smoothness",.34f);
   Pad("Rubber",-.968f,1.321f,-.814f,.109f,.987f,.859f);
   Pad("Pearl",-.919f,1.324f,-.814f,.087f,.957f,.829f);
   Pad("Seafoam",-.880f,1.523f,-.812f,.046f,.488f,.722f);
   Pad("Lagoon",-.856f,1.523f,-.812f,.025f,.438f,.671f);
   Pad("Storm blue",-.850f,1.523f,-.812f,.026f,.402f,.633f);
   Vector3 Seal(float a){
    float Round(float v)=>Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),.30f);
    return P(-.890f,1.322f+.465f*Round(Mathf.Cos(a)),-.814f+.398f*Round(Mathf.Sin(a)));
   }
   for(int k=0;k<64;k++)b.Rod("Lagoon",Seal(k*Mathf.PI/32),Seal((k+1)*Mathf.PI/32),.013f);
   // Thin return lips, a pair of hinge barrels and a flush scuff plate.
   foreach(float z in new[]{-1.158f,-.47f}){
    foreach(float y in new[]{.944f,1.698f}){
     b.Rod("Steel",P(-.904f,y,z),P(-.868f,y,z),.016f);
     b.Rod("Seam",P(-.867f,y-.004f,z),P(-.867f,y+.004f,z),.002f);
    }
   }
   Pad("Lagoon",-.872f,1.06f,-.814f,.037f,.266f,.673f);
   Pad("Storm blue",-.856f,1.065f,-.814f,.032f,.212f,.62f);
   for(int i=0;i<3;i++)Pad("Lagoon",-.840f,1.018f+i*.041f,-.814f,.011f,.011f,.496f-i*.029f);
   Pad("Seafoam",-.843f,1.27f,-.814f,.100f,.064f,.61f);
   Pad("Lagoon",-.828f,1.289f,-.814f,.092f,.039f,.555f);
   Pad("Piping",-.782f,1.287f,-.814f,.003f,.003f,.496f);
   // Curved grab handle, with a brushed inset and recessed thumb release.
   Pad("Rubber",-.835f,1.501f,-.727f,.024f,.097f,.30f);
   Vector3 GripPoint(float t)=>P(-.824f+.069f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),.48f),
       1.492f+.025f*Mathf.Sin(t*Mathf.PI),-.847f+.24f*t);
   for(int k=0;k<16;k++)b.Rod(k<3||k>12?"Steel":"Pearl",GripPoint(k/16f),GripPoint((k+1)/16f),.029f);
   Pad("Lagoon",-.829f,1.509f,-.985f,.036f,.082f,.112f);
   Pad("Steel",-.811f,1.509f,-.985f,.023f,.047f,.081f);
   Pad("Door",-.798f,1.509f,-.963f,.008f,.023f,.021f);
   foreach(float y in new[]{1.08f,1.641f}){
    b.Rod("Steel",P(door.localPosition.x,y-.063f,-1.317f),P(door.localPosition.x,y+.063f,-1.317f),.041f);
    Pad("Lagoon",door.localPosition.x,y,-1.239f,.05f,.091f,.172f);
    Pad("Steel",door.localPosition.x+.023f,y,-1.234f,.017f,.032f,.12f);
   }
   b.Finish();
   var box=door.GetComponentInChildren<BoxCollider>();
   if(box&&box.transform==door){
    box.center=P(-.97f,1.317f,-.814f);
    box.size=new(.196f,1.04f,.886f);
   }
  }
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
    if(amphibious){AmphibiousLiner();return;}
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
    var liner=new TrimBuilder(this,transform,"Recessed footwell "+design);
    liner.Pad("Rubber",new(0,.191f,-.169f),new(1.735f,.083f,2.26f));
    float dash=DashboardY,depth=DashboardZ;
    liner.Pad("Vinyl",new(0,dash-.024f,(depth+.39f)*.5f),new(.24f,.105f,depth-.39f));
    liner.Pad("Rubber",new(0,dash+.068f,.49f),new(.224f,.082f,.17f));
    liner.Pad("Vinyl",new(0,dash*.5f,depth+.085f),new(1.6f,dash-.16f,.105f));
    liner.Pad("Vinyl",new(0,.57f,-1.205f),new(1.57f,.79f,.076f));
    foreach(int side in new[]{-1,1}){
     liner.Pad("Tape",new(side*.087f,dash+.11f,.49f),new(.021f,.006f,.157f));
     liner.Pad("Rubber",new(side*.757f,.34f,-.19f),new(.076f,.32f,2.04f));
     liner.Pad("Vinyl",new(side*.68f,fit.s[9]-.018f,-.45f),new(.212f,.054f,1.36f));
    }
    liner.Rod("Rubber",new(0,dash+.075f,.57f),new(.128f,dash+.03f,depth),.01f);
    liner.Finish();
    foreach(var s in places){Bucket(transform,s.Cushion);DoorTrim(s);}
    var h=fit.s;
    var front=new TrimBuilder(this,screen,"Windshield "+design);
    float top=design==4?.316f:design==7?.203f:design==3?.082f:.167f;
    foreach(int side in new[]{-1,1})
     front.Rod("Vinyl",new(side*.8f,h[5]-.04f,h[4]-.149f),new(side*.749f,h[9],top-.107f),.037f);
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
