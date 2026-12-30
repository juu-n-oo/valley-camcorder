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
    Add("Glass",Patch(id+label,20,12,sample,reverse),Vector3.zero,Vector3.one,Quaternion.identity);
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
     if(item.Key=="Glass")node.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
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
  // Use the donor sill, glass rake and hinge stations. All door returns live in
  // hinge space, glazing travels separately. Keep the scout roof hatch clear.
  // The outer shell and each door keep their original textured contours.
  // These baked returns are in the already animated hinge/slider frames.
  static readonly Dictionary<int,Mesh> scoutReturns=new();
  bool linedScout;
  bool MatchReturns(){
   if(!Scout||fit==null)return false;
   if(!scoutReturns.TryGetValue(100*design,out var test)||!test){
    scoutReturns.Clear();
    foreach(var mesh in Resources.LoadAll<Mesh>("Fleet/ScoutSeals")){
     var words=mesh.name.Split('-');
     if(words.Length==3&&int.TryParse(words[1],out var key))scoutReturns[key]=mesh;
    }
   }
   int roofParts=design is 3 or 4?10:8;
   for(int i=0;i<32;i++){
    if(i>=roofParts&&i<20||i==5&&design==7)continue;
    if(!scoutReturns.TryGetValue(design*100+i,out var piece)||!piece){
     Debug.LogError($"Missing scout return S{design} part {i}");return false;
    }
   }
   return true;
  }
  void ReturnPart(Transform pivot,string label,int piece,string colour){
   var marker=Node(pivot,label+" / "+colour,default);
   RenderPart(marker,scoutReturns[design*100+piece],paints[colour]);
   if(colour=="Glass")marker.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
  }
  float InsideCrown=>Headroom+(design==3?.017f:design==4?.044f:design==5?.012f:.061f);
  void FitOverhead(string key){
   string title="Cabin returns "+key;
   ReturnPart(transform,title,0,"Felt");
   ReturnPart(transform,title,1,"Binding");
   // The shutter halves telescope into the narrow eaves. Their dimensions
   // stay constant, including when a passenger climbs through the opening.
   for(int i=0;i<4;i++){
    var leaf=roofPanels[i]=Node(transform,"Hatch liner "+i,default);
    ReturnPart(leaf,key+" shutter "+i,6,"Felt");
    if(i<2)ReturnPart(leaf,key+" shutter "+i,7,"Rubber");
   }
   OpenLiner(0);
  }
  readonly Transform[] roofPanels=new Transform[4];
  internal void OpenLiner(float rise){
   float open=PhaseRide(0,.32f,rise);
   for(int i=0;i<roofPanels.Length;i++)if(roofPanels[i]){
    var leaf=roofPanels[i];
    if(linedScout){
     float centre=i<2?Mathf.Lerp(.091f,.436f,open):Mathf.Lerp(.273f,.449f,open);
     leaf.localPosition=new Vector3((i%2*2-1)*centre,InsideCrown-(i<2?.036f:.024f),-.691f);
    }else leaf.localPosition=new Vector3((2*i-1)*(.181f+.351f*open),Headroom-.026f,-.691f);
   }
  }
  void Overhead(TrimBuilder b,string key){
   linedScout=MatchReturns();
   if(linedScout){FitOverhead(key);return;}
   float roof=Scout?Headroom:1.833f;
   float nose=Scout?Mathf.Clamp(fit.s[6]-.125f,.316f,.51f):fit.s[4]-.085f;
   float rear=Scout?(design==7?-1.11f:-1.631f):-1.245f;
   // Tuck the perimeter bead behind the side window seals.
   foreach(int sign in new[]{-1,1}){
    float x=sign*(Scout?.69f:.694f);
    b.Rod("Binding",new(x,roof-.02f,rear),new(x,roof-.02f,nose),.052f);
    b.Rod("Stitch",new(x*.965f,roof-.036f,rear+.06f),new(x*.965f,roof-.036f,nose-.03f),.005f);
   }
   foreach(float z in new[]{nose-.018f,rear+.027f}){
    b.Pad("Binding",new(0,roof-.018f,z),new(1.418f,.068f,.091f));
    b.Rod("Piping",new(-.64f,roof-.051f,z),new(.64f,roof-.051f,z),.007f);
   }
   if(Scout){
    b.Pad("Felt",new(0,roof+.012f,(nose+.113f)*.5f),new(1.429f,.064f,nose-.034f));
    b.Pad("Felt",new(0,roof+.012f,rear+.061f),new(1.427f,.064f,.171f));
    for(int i=0;i<2;i++){
     int sign=i*2-1;
     var panel=roofPanels[i]=Node(transform,"Hatch liner "+i,default);
     var leaf=new TrimBuilder(this,panel,key+" shutter "+i);
     leaf.Pad("Felt",default,new(.367f,.024f,.61f));
     leaf.Pad("Binding",new(-sign*.168f,-.007f,0),new(.031f,.026f,.61f));
     leaf.Pad("Rubber",new(-sign*.103f,-.015f,.174f),new(.081f,.013f,.079f));
     leaf.Pad("Piping",new(-sign*.103f,-.023f,.174f),new(.052f,.009f,.012f));
     leaf.Finish();
    }
    OpenLiner(0);
   }else{
    foreach(float z in new[]{-.88f,-.41f}){
     b.Rod("Binding",new(-.69f,roof-.011f,z),new(.69f,roof-.011f,z),.038f);
     b.Rod("Piping",new(-.659f,roof-.03f,z),new(.659f,roof-.03f,z),.005f);
    }
    foreach(float x in new[]{-.389f,.389f}){
     b.Pad("Binding",new(x,roof-.028f,nose-.13f),new(.507f,.043f,.202f));
     b.Pad("Felt",new(x,roof-.045f,nose-.13f),new(.469f,.019f,.171f));
    }
   }
  }
  bool recessedLeaf;
  void Inside(string key){
   recessedLeaf=key is "H2T" or "H4" or "H4T";
   Ink("Leather",HouseKit.Hex("24212a"));
   Ink("Piping",HouseKit.Hex("918676"));
   Ink("Stitch",HouseKit.Hex("bba78e"));
   Ink("Steel",HouseKit.Hex("878c91")).SetFloat("_Metallic",.74f);
   var h=fit.s;
   var tint=Scout?paints["Accent"].color:paints["Frame"].color;
   Ink("Binding",Color.Lerp(HouseKit.Hex("404453"),tint,.34f)).SetFloat("_Smoothness",.42f);
   Ink("Felt",Color.Lerp(HouseKit.Hex("605d63"),Scout?tint:paints["Wall"].color,.21f)).SetFloat("_Smoothness",.16f);
   if(!Scout){
    var g=paints["Glass"]=new Material(owner.Facilities.ParticleMaterial);
    g.SetColor("_BaseColor",new Color(.05f,.087f,.12f,1));g.SetFloat("_Kind",41);
    g.SetFloat("_Opacity",.12f);g.SetShaderPassEnabled("ShadowCaster",false);
   }
   paints["Glass"].SetFloat("_Cull",0);
   var b=new TrimBuilder(this,transform,"Cabin returns "+key);
   Overhead(b,key);
   float lampZ=Scout?.012f:-.185f;
   float lampY=linedScout?InsideCrown:Headroom;
   b.Pad("Binding",new(0,lampY-.065f,lampZ),new(.225f,.037f,.093f));
   b.Pad("Stitch",new(0,lampY-.083f,lampZ),new(.171f,.011f,.063f));
   // Wrap the instrument beam all the way to the cowl and each kick panel.
   float deck=Scout?DashboardY:h[5]+.008f;
   float dashZ=Scout?DashboardZ:h[4]-.131f;
   float floor=Scout?.242f:.525f;
   var hub=helm.localPosition;
   var column=new Vector3(hub.x,deck-.132f,dashZ+.035f);
   b.Pad("Vinyl",new(0,deck-.18f,dashZ+.039f),new(1.477f,.321f,.249f));
   b.Pad("Leather",new(0,deck+.012f,dashZ+.026f),new(1.494f,.059f,.284f));
   b.Pad("Binding",new(0,deck-.206f,dashZ-.096f),new(1.451f,.027f,.038f));
   b.Pad("Leather",new(-.405f,deck+.049f,dashZ-.062f),new(.477f,.084f,.199f));
   b.Rod("Steel",hub,column,.053f);
   b.Rod("Rubber",Vector3.Lerp(hub,column,.17f),column,.097f);
   b.Rod("Binding",Vector3.Lerp(hub,column,.19f),Vector3.Lerp(hub,column,.24f),.101f);
   b.Pad("Vinyl",column+Vector3.back*.112f,new(.235f,.16f,.151f));
   foreach(int a in new[]{-1,1}){
    b.Pad("Vinyl",new(a*.692f,(deck+floor)*.5f,dashZ),new(.088f,deck-floor,.256f));
    b.Pad("Binding",new(a*.732f,deck-.135f,dashZ+.01f),new(.046f,.283f,.236f));
    b.Pad("Leather",new(a*.748f,deck-.137f,dashZ+.01f),new(.022f,.235f,.194f));
    for(int j=0;j<4;j++)b.Pad("Rubber",new(a*.76f,deck-.107f-.019f*j,dashZ+.01f),new(.01f,.01f,.114f));
    b.Rod("Steel",new(a*.757f,deck-.221f,dashZ),new(a*.763f,deck-.221f,dashZ),.015f);
    for(int j=0;j<4;j++)b.Pad("Rubber",new(a*.606f,deck+.041f,dashZ+.035f+j*.017f),new(.245f,.008f,.009f));
   }
   if(!Scout){
    // Recess the extinguisher on the passenger side, clear of the cowl.
    float ez=dashZ-.241f;
    b.Pad("Rubber",new(.55f,.895f,ez),new(.24f,.053f,.249f));
    b.Pad("Vinyl",new(.55f,.702f,ez),new(.199f,.376f,.192f));
    foreach(float yy in new[]{.966f,1.148f}){
     b.Rod("Steel",new(.55f,yy-.012f,ez),new(.55f,yy+.012f,ez),.214f);
     b.Pad("Rubber",new(.55f,yy,ez+.122f),new(.123f,.051f,.115f));
    }
    b.Pad("Rubber",new(.55f,1.243f,ez),new(.121f,.06f,.085f));
    b.Pad("Steel",new(.55f,1.274f,ez),new(.176f,.019f,.042f),0,9);
    b.Pad("Rubber",new(.11f,deck+.034f,h[4]-.064f),new(1.047f,.042f,.171f));
    foreach(float xx in new[]{-.141f,.057f,.42f}){
     b.Pad("Binding",new(xx,deck+.069f,h[4]-.055f),new(.152f,.055f,.155f));
     b.Rod("Steel",new(xx,deck+.08f,h[4]-.052f),new(xx,deck+.168f,h[4]-.052f),.072f);
    }
   }else{
    b.Pad("Leather",new(0,deck+.05f,.573f),new(.212f,.112f,.277f));
    b.Pad("Binding",new(0,deck+.096f,.499f),new(.142f,.037f,.132f));
   }
   if(Scout){
    float roof=h[9],rear=design==7?-1.087f:-1.73f;
    if(!linedScout){
     b.Pad("Felt",new(0,roof+.015f,-.118f),new(1.51f,.058f,.574f));
     float back=Mathf.Min(-1.085f,rear+.12f);
     b.Pad("Felt",new(0,roof+.015f,(back-.97f)*.5f),new(1.46f,.059f,-back-.93f));
     b.Rod("Binding",new(-.361f,roof-.019f,-.392f),new(.361f,roof-.019f,-.392f),.037f);
     b.Rod("Binding",new(-.361f,roof-.019f,-.991f),new(.361f,roof-.019f,-.991f),.037f);
     b.Rod("Rubber",new(-.716f,roof-.007f,back),new(.716f,roof-.007f,back),.041f);
    }
    b.Pad("Leather",new(0,.72f,(rear-1.12f)*.5f),new(1.56f,.11f,Mathf.Abs(rear+1.12f)+.12f));
    b.Pad("Vinyl",new(0,(h[5]+.65f)*.5f,rear+.048f),new(1.51f,h[5]-.61f,.1f));
    foreach(int a in new[]{-1,1}){
     float x=a*(h[3]-.084f);
     if(!linedScout){
      b.Rod("Binding",new(a*.361f,roof-.019f,-.392f),new(a*.361f,roof-.019f,-.991f),.037f);
      b.Pad("Rubber",new(a*.51f,roof-.032f,-.715f),new(.059f,.04f,.284f));
      b.Rod("Steel",new(a*.511f,roof-.067f,-.802f),new(a*.511f,roof-.067f,-.628f),.017f);
      foreach(float end in new[]{-.802f,-.628f})
       b.Rod("Steel",new(a*.511f,roof-.068f,end),new(a*.511f,roof-.037f,end),.018f);
      b.Pad("Felt",new(a*.56f,roof+.011f,-.684f),new(.363f,.058f,.638f));
     }
     b.Pad("Rubber",new(x,.445f,(h[6]+h[8])*.5f),new(.105f,.119f,h[6]-h[8]+.09f));
     b.Pad("Binding",new(x,.493f,(h[6]+h[8])*.5f),new(.064f,.024f,h[6]-h[8]));
     b.Pad("Vinyl",new(x,(h[5]+.42f)*.5f,(h[8]+rear)*.5f),new(.113f,h[5]-.38f,Mathf.Abs(h[8]-rear)+.14f));
     if(linedScout)continue;
     float back=Mathf.Min(-1.085f,rear+.12f);
     b.Rod("Felt",new(x,h[5],h[8]),new(a*.698f,roof,h[8]+.05f),.086f);
     b.Rod("Rubber",new(x,h[5],h[7]),new(x-a*.067f,roof,h[7]),.038f);
     b.Rod("Binding",new(x-a*.067f,roof-.028f,h[6]-.29f),new(a*.70f,roof-.028f,h[8]),.046f);
     if(rear<h[8]-.14f){
      b.Glass("quarter"+a,(u,v)=>new(a*Mathf.Lerp(.775f,.696f,v),Mathf.Lerp(h[5],roof,v),Mathf.Lerp(h[8],rear+.17f*v,u)),a<0);
      b.Rod("Felt",new(a*.753f,h[5],rear+.055f),new(a*.685f,roof,rear+.19f),.107f);
     }
    }
   }else{
    float z=h[4]-.05f,y=h[5],w=.701f;
    b.Pad("Felt",new(0,1.855f,(z-1.24f)*.5f),new(1.443f,.072f,z+1.31f));
    b.Pad("Vinyl",new(0,1.15f,-1.211f),new(1.442f,1.39f,.094f));
    b.Pad("Rubber",new(0,.525f,(z-1.25f)*.5f),new(1.451f,.038f,z+1.31f));
    b.Pad("Vinyl",new(0,(y+.46f)*.5f,z),new(1.45f,y-.41f,.088f));
    b.Pad("Vinyl",new(w,.831f,(z-1.24f)*.5f),new(.088f,.72f,z+1.32f));
    b.Pad("Felt",new(-w,(y+.46f)*.5f,(z-.36f)*.5f),new(.076f,y-.41f,z+.39f));
    b.Pad("Felt",new(-w,(y+1.81f)*.5f,-.363f),new(.081f,1.85f-y,.072f));
    b.Rod("Rubber",new(-w,y,-.354f),new(-w,y,z),.043f);
    b.Glass("vent",(u,v)=>new(-w,Mathf.Lerp(y,1.815f,v),Mathf.Lerp(-.365f,z,u)),true);
    b.Pad("Rubber",new(-w,.65f,-.806f),new(.14f,.256f,.984f));
    b.Pad("Binding",new(-w,.781f,-.806f),new(.126f,.027f,.95f));
    b.Pad("Felt",new(-w,1.33f,-1.21f),new(.101f,1.1f,.175f));
    foreach(int a in new[]{-1,1}){
     b.Pad("Felt",new(w*a,(1.84f+y)*.5f,z-.025f),new(.112f,1.91f-y,.154f));
     b.Rod("Rubber",new(a*.703f,y,z-.041f),new(a*.703f,1.818f,z-.041f),.026f);
     b.Rod("Binding",new(a*.71f,1.795f,-1.187f),new(a*.71f,1.795f,z),.041f);
    }
    b.Glass("windshield",(u,v)=>new((u-.5f)*1.444f,Mathf.Lerp(y,1.834f,v),z-.026f-.08f*v*v),true);
    b.Glass("right",(u,v)=>new(.75f,1.13f+.697f*v,Mathf.Lerp(-1.176f,z,u)),false);
    b.Pad("Binding",new(.704f,1.15f,(z-1.16f)*.5f),new(.08f,.063f,z+1.22f));
    b.Pad("Felt",new(.751f,1.454f,-1.145f),new(.122f,.764f,.13f));
    if(!amphibious){
     var d=new TrimBuilder(this,door,key+" inner leaf");
     // These donor doors taper to 0.864 m from the centre at the
     // header. Keep the entire card on the cabin side of that surface,
     // between its hinge and front edge. The hinge stays on the enamel.
     float x=h[3]-(recessedLeaf?.810f:.86f);
     float centre=recessedLeaf?.478f:.51f;
     d.Pad("Rubber",new(x,.46f,centre),recessedLeaf?new(.078f,.90f,.840f):new(.078f,.93f,.954f));
     d.Pad("Felt",new(x+.034f,.457f,centre),recessedLeaf?new(.061f,.86f,.815f):new(.061f,.89f,.91f));
     d.Pad("Vinyl",new(x+.062f,.194f,centre),new(.041f,.372f,.778f));
     d.Pad("Binding",new(x+.081f,.381f,centre),new(.093f,.06f,.81f));
     d.Pad("Binding",new(x+.064f,.66f,centre),new(.026f,.444f,.772f));
     d.Pad("Leather",new(x+.077f,.66f,centre),new(.02f,.405f,.725f));
     for(int i=0;i<3;i++)d.Pad("Seam",new(x+.083f,.132f+.054f*i,centre),new(.011f,.008f,.61f-.032f*i));
     d.Pad("Rubber",new(x+.095f,.69f,.636f),new(.031f,.108f,.273f));
     d.Pad("Steel",new(x+.127f,.69f,.64f),new(.037f,.029f,.19f),7);
     d.Finish();
    }
   }
   b.Finish();
  }
  void Upholstery(){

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
    // The donor already has its own exterior knob, and the card
    // carries its interior pull. The generic second lever cuts the skin.
    if(recessedLeaf)return;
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
     if(!linedScout)liner.Pad("Vinyl",new(side*.68f,fit.s[9]-.018f,-.45f),new(.212f,.054f,1.36f));
    }
    liner.Rod("Rubber",new(0,dash+.075f,.57f),new(.128f,dash+.03f,depth),.01f);
    liner.Finish();
    foreach(var s in places){Bucket(transform,s.Cushion);DoorTrim(s);}
    if(linedScout){
     ReturnPart(screen,"Windshield "+design,2,"Vinyl");
     ReturnPart(screen,"Windshield "+design,3,"Glass");
     ReturnPart(transform,"Tailgate glass "+design,4,"Glass");
     if(design!=7)ReturnPart(transform,"Quarter glass "+design,5,"Glass");
     return;
    }
    var h=fit.s;
    var front=new TrimBuilder(this,screen,"Windshield "+design);
    float top=GlassCrown;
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
   // All four scouts already have a coloured exterior pull in the
   // enamel. Recess only the inner card below the pressed belt line.
   float endY=Mathf.Min(1.145f,h[5]-.024f);
   float inset=design==3?.052f:design==7?.035f:.012f;
   float thickness=design==3?.027f:design==7?.043f:.065f;
   float leather=design==3?.062f:design==7?.056f:.047f;
   if(linedScout&&s.index>=2&&design is (3 or 4)){
    // On the short rear doors the lining and cushion both follow the
    // round wheel housing. Keep the original handle and control pivots.
    ReturnPart(s.door,"Inner door arch "+design+" "+s.index,6+s.index,"Leather");
   }else{
    b.Pad("Vinyl",new(-inset*a,(endY+.477f)*.5f,-length*.5f),new(thickness,endY-.477f,length*.973f));
    b.Pad("Leather",new(-leather*a,.839f,-length*.5f),new(.029f,.424f,length*.88f));
   }
   b.Pad("Rubber",new(-.073f*a,.833f,-length*.651f),new(.078f,.06f,.278f),5);
   b.Pad("Rubber",new(-.064f*a,1.025f,-length*.642f),new(.031f,.084f,.213f));
   b.Pad("Steel",new(-.086f*a,1.035f,-length*.642f),new(.03f,.023f,.166f),-7);
   b.Rod("Seam",new(-leather*a,endY-.028f,-length*.95f),new(-leather*a,endY-.028f,-length*.049f),.009f);
   b.Finish();
   var crank=new TrimBuilder(this,s.crank,"Rotary handle");
   crank.Rim("Steel",default,.034f,.006f,true);
   crank.Rod("Leather",new(.057f,0,0),new(-.012f,0,0),.062f);
   crank.Pad("Steel",new(-.013f,-.059f,0),new(.018f,.152f,.035f),0,-8);
   crank.Rod("Steel",new(0,-.119f,0),new(-.081f,-.119f,0),.019f);
   crank.Pad("Rubber",new(-.063f,-.119f,0),new(.071f,.049f,.049f));
   crank.Rim("Seam",new(-.088f,-.119f,0),.021f,.0024f,true);
   crank.Finish();
   if(linedScout){
    string name="Reveal "+design+" "+s.index;
    ReturnPart(s.door,name,20+3*s.index,"Rubber");
    ReturnPart(s.door,name,21+3*s.index,"Vinyl");
    ReturnPart(s.pane,"Side glass "+design+" "+s.index,22+3*s.index,"Glass");
    return;
   }
   var frame=new TrimBuilder(this,s.door,"Reveal "+design+" "+s.index);
   // Follow the curved glass at each height without bridging across the opening.
   Vector3 RailAt(float v,bool rear){
    float z=rear?length-.015f:s.index<2?Mathf.Lerp(.01f,design==4?.16f:.341f,v):.012f;
    return new(a*(-.04f-.068f*v*v),Mathf.Lerp(h[5]-.06f,h[9],v),-z);
   }
   for(int j=0;j<8;j++)foreach(bool aft in new[]{false,true}){
    var p=RailAt(j/8f,aft);var q=RailAt((j+1)/8f,aft);
    frame.Rod("Rubber",p,q,.034f);
    frame.Rod("Binding",p-Vector3.right*(a*.017f),q-Vector3.right*(a*.017f),.016f);
   }
   frame.Rod("Rubber",RailAt(1,false),RailAt(1,true),.043f);
   frame.Pad("Vinyl",new(-.021f*a,(h[5]+1.053f)*.5f,-length*.5f),new(.077f,Mathf.Max(.04f,h[5]-1.04f),length*.985f));
   frame.Pad("Rubber",new(-.037f*a,h[5]-.009f,-length*.5f),new(.073f,.029f,length*.979f));
   frame.Pad("Binding",new(-.068f*a,h[5]-.028f,-length*.5f),new(.021f,.023f,length*.952f));
   for(int j=0;j<12;j++)frame.Rod("Stitch",new(-.062f*a,.714f,-length*(.138f+.06f*j)),new(-.062f*a,.714f,-length*(.17f+.06f*j)),.0028f);
   frame.Finish();
   var glass=new TrimBuilder(this,s.pane,"Side glass "+design+" "+s.index);
   glass.Glass("window",(u,v)=>{
    float front=s.index<2?Mathf.Lerp(.01f,design==4?.16f:.341f,v):.012f;
    return new Vector3(a*(-.031f-.068f*v*v+.022f*Mathf.Sin(u*Mathf.PI)),Mathf.Lerp(h[5]-.06f,h[9],v),-Mathf.Lerp(front,length-.015f,u));
   },a<0);
   glass.Finish();
  }
 }
}
