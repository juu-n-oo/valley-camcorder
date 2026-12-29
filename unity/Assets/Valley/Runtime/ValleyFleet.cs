using UnityEngine;
using System.Collections.Generic;
using System.IO;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  sealed class Skin {
   internal Material paint;
   internal LiftKit liftKit;
   internal readonly Dictionary<Mesh,PanelPattern> restPanels=new();
   internal Mesh[] pieces=new Mesh[32];
   internal float[] s=new float[10];
  }
  static readonly Dictionary<string,Skin> skins=new();
  // Generated from the original mesh by tools/unity/bake_fleet_fairings.py.
  // Apply before caching so all instances and the impact mesh share the new finish.
  static void Fair(string id,ref Vector3[] points,ref Vector2[] uv,int[] triangles,out Vector3[] normals){
   normals=null;
   var data=Resources.Load<TextAsset>("Fleet/Fairings");
   if(!data)return;
   using var r=new BinaryReader(new MemoryStream(data.bytes));
   int index=(id[1]-'1')*2+(id.EndsWith("T")?1:0);
   for(int k=0;k<=index;k++){
    int n=r.ReadInt32(),count=r.ReadInt32(),moves=r.ReadInt32(),patch=r.ReadInt32();
    if(k!=index){r.BaseStream.Position+=16L*moves+8L*patch;continue;}
    if(n!=points.Length||count!=triangles.Length)return;
    for(int j=0;j<moves;j++)points[r.ReadInt32()]+=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
    // Compute normals before splitting UV corners to preserve a continuous highlight.
    normals=new Vector3[n+patch*3];
    for(int j=0;j<count;j+=3){
     int a=triangles[j],b=triangles[j+1],c=triangles[j+2];
     var normal=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
     normals[a]+=normal;normals[b]+=normal;normals[c]+=normal;
    }
    for(int j=0;j<n;j++)normals[j]=normals[j].normalized;
    System.Array.Resize(ref points,n+patch*3);
    System.Array.Resize(ref uv,n+patch*3);
    for(int j=0;j<patch;j++){
     int start=r.ReadInt32();var paint=uv[r.ReadInt32()];
     for(int a=0;a<3;a++){
      normals[n]=normals[triangles[start+a]];points[n]=points[triangles[start+a]];uv[n]=paint;triangles[start+a]=n++;
     }
    }
   }
  }
  static readonly Dictionary<string,Texture2D> coats=new();
  static Mesh[] cowls;
  static void PrepareCoats(){
   cowls??=Resources.LoadAll<Mesh>("Fleet/Cowls");
   if(coats.Count!=0||!SystemInfo.SupportsTextureFormat(TextureFormat.BC7))return;
   long bytes=0;
   foreach(var tex in Resources.LoadAll<Texture2D>("Fleet/Coats")){
    coats[tex.name]=tex;
    for(int level=0;level<tex.mipmapCount;level++)
     bytes+=UnityEngine.Experimental.Rendering.GraphicsFormatUtility.ComputeMipmapSize(
      Mathf.Max(1,tex.width>>level),Mathf.Max(1,tex.height>>level),tex.graphicsFormat);
   }
   Debug.Log($"FLEET finishes={coats.Count} mipBytes={bytes}");
  }
  // Blender removes donor seat fragments before the live buckets are fitted.
  // Validate the original winding before Fair() splits UV corners. The serialized
  // mask is by face index so fairing, wheel and damage vertex ordering survives.
  static byte[] seatCuts;
  static int SeatMask(string id,int part,int vertices,int[] indices){
   if(part>4||part>0&&id[0]!='S')return -1;
   if(seatCuts==null)seatCuts=Resources.Load<TextAsset>("Fleet/SeatCuts")?.bytes??System.Array.Empty<byte>();
   uint key=0;
   for(int i=0;i<id.Length;i++)key|=(uint)id[i]<<(8*i);
   int pos=0;
   while(pos+17<=seatCuts.Length){
    int count=System.BitConverter.ToInt32(seatCuts,pos+9);
    int length=(count/3+7)/8;
    if(count<=0||length>seatCuts.Length-pos-17)return -1;
    if(seatCuts[pos+4]==part&&System.BitConverter.ToUInt32(seatCuts,pos)==key){
     uint hash=2166136261u;
     foreach(int value in indices)hash=unchecked((hash^(uint)value)*16777619u);
     if(count==indices.Length&&System.BitConverter.ToInt32(seatCuts,pos+5)==vertices&&
       System.BitConverter.ToUInt32(seatCuts,pos+13)==hash)return pos+17;
     Debug.LogWarning($"Seat mask topology mismatch {id} part {part}");
     return -1;
    }
    pos+=17+length;
   }
   return -1;
  }
  // Blender splits the enamel across the actual lintel and sill. Append the
  // fixed triangles only after face-indexed fairing, seat and cabin cuts.
  static byte[] headers;
  static BinaryReader OpenHeader(string id,BinaryReader shell){
   if(headers==null)headers=Resources.Load<TextAsset>("Fleet/Headers")?.bytes??System.Array.Empty<byte>();
   if(headers.Length==0)return null;
   var r=new BinaryReader(new MemoryStream(headers,false));
   int index=(id[1]-'1')*2+(id.EndsWith("T")?1:0);
   for(int k=0;k<index;k++){
    int bytes=r.ReadInt32();
    r.BaseStream.Position+=bytes;
   }
   r.ReadInt32();
   int vertices=shell.ReadInt32(),indices=shell.ReadInt32();
   shell.BaseStream.Position-=8;
   if(vertices==r.ReadInt32()&&indices==r.ReadInt32())return r;
   Debug.LogWarning("Header topology mismatch "+id);
   r.Dispose();
   return null;
  }
  static void AppendHeader(BinaryReader r,ref Vector3[] p,ref Vector2[] uv,ref int[] tris,ref Vector3[] normals){
   int start=p.Length,offset=tris.Length;
   int end=start+r.ReadInt32(),limit=offset+r.ReadInt32();
   System.Array.Resize(ref p,end);
   System.Array.Resize(ref uv,end);
   System.Array.Resize(ref tris,limit);
   for(int i=start;i<end;i++){
    p[i]=new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
    uv[i]=new(r.ReadSingle(),r.ReadSingle());
   }
   for(int i=offset;i<limit;i++)tris[i]=start+r.ReadUInt16();
   if(normals==null)return;
   System.Array.Resize(ref normals,end);
   for(int i=offset;i<limit;i+=3){
    int a=tris[i],b=tris[i+1],c=tris[i+2];
    var normal=Vector3.Cross(p[b]-p[a],p[c]-p[a]);
    normals[a]+=normal;normals[b]+=normal;normals[c]+=normal;
   }
   for(int i=start;i<end;i++)normals[i]=normals[i].normalized;
  }
  static Skin LoadShell(string id){
   if(skins.TryGetValue(id,out var skin))return skin;
   var data=Resources.Load<TextAsset>("Fleet/"+id);
   if(!data)return null;
   using var stream=new BinaryReader(new MemoryStream(data.bytes));
   int size=stream.ReadInt32();
   if(coats.TryGetValue(id,out var tex)&&tex)stream.BaseStream.Seek(size,SeekOrigin.Current);
   else{
    tex=new Texture2D(2,2,TextureFormat.RGB24,true){name=id+" enamel",anisoLevel=4};
    tex.LoadImage(stream.ReadBytes(size),true);
   }
   skin=new Skin{paint=new Material(Shader.Find("Universal Render Pipeline/Lit")){mainTexture=tex}};
   skin.paint.SetFloat("_Smoothness",.38f);
   for(int i=0;i<10;i++)skin.s[i]=stream.ReadSingle();
   BinaryReader header=null;
   for(int i=0;i<skin.pieces.Length;i++){
    int n=stream.ReadInt32(),count=stream.ReadInt32();
    if(n==0)continue;
    if(i==1&&header!=null){
     stream.BaseStream.Position+=20L*n+4L*count;
     n=count=0;
    }
    var points=new Vector3[n];var uv=new Vector2[n];
    for(int j=0;j<n;j++){
     points[j]=new(stream.ReadSingle(),stream.ReadSingle(),stream.ReadSingle());
     uv[j]=new(stream.ReadSingle(),stream.ReadSingle());
    }
    var triangles=new int[count];
    for(int j=0;j<count;j+=3){
     triangles[j]=stream.ReadInt32();triangles[j+2]=stream.ReadInt32();triangles[j+1]=stream.ReadInt32();
    }
    int seatMask=SeatMask(id,i,n,triangles);
    if(i==0&&id is "H3" or "H3T"){
     var lamps=new LiftKit(id,count);
     if(lamps.Valid)skin.liftKit=lamps;
    }
    Vector3[] normals=null;
    if(i==0&&id[0]=='H'){
     Fair(id,ref points,ref uv,triangles,out normals);
    }
    bool sealedCab=i==0&&id[0]=='H'&&(id[1] is '1' or '2' or '3');
    if(sealedCab||seatMask>=0){
     int end=0;
     for(int j=0,face=0;j<count;j+=3,face++){
      if(seatMask>=0&&(seatCuts[seatMask+(face>>3)]&(1<<(face&7)))!=0)continue;
      if(i==0&&skin.liftKit!=null&&(skin.liftKit.cut[face>>3]&(1<<(face&7)))!=0)continue;
      if(sealedCab){
       // Remove the donor's sealed interior volume, never the roof or outer pillars.
       var p=(points[triangles[j]]+points[triangles[j+1]]+points[triangles[j+2]])/3;
       if(Mathf.Abs(p.x)<.706f&&p.z> -1.184f&&p.z<skin.s[4]-.075f&&p.y>.795f&&p.y<1.847f)continue;
      }
      for(int a=0;a<3;a++)triangles[end++]=triangles[j+a];
     }
     System.Array.Resize(ref triangles,end);
    }
    if(i==0&&id[0]=='H')header=OpenHeader(id,stream);
    if(header!=null){
     AppendHeader(header,ref points,ref uv,ref triangles,ref normals);
     if(i==1){header.Dispose();header=null;}
    }
    var m=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32,name=id+" shell "+i,vertices=points,uv=uv,triangles=triangles};
    if(normals==null)m.RecalculateNormals();else m.normals=normals;
    m.RecalculateBounds();skin.pieces[i]=m;
    if(i<5||i==11)skin.restPanels[m]=new PanelPattern(points,triangles);
   }
   Resources.UnloadAsset(data);
   return skins[id]=skin;
  }
  static void RenderPart(Transform node,Mesh mesh,Material paint){
   node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
   node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint;
  }
  internal bool HasSkin {get;private set;}
  Skin fit;
  float DashboardY=>Mathf.Clamp((fit?.s[5]??1.13f)-.087f,1f,1.155f);
  float FrontRail=>design switch{4=>.129f,3=>.121f,7=>.106f,_=>.076f};
  float DashboardZ=>Mathf.Clamp((fit?.s[4]??.8f)-.014f,.696f,.82f);
  Vector3 SwitchAt=>new(0,DashboardY+.128f,.49f);
  float Rail(float z)=>fit==null?z:Mathf.LerpUnclamped(fit.s[1],fit.s[0],(z+1.2f)/2.4f);
  void Outfit(HouseKit k){
   string key=Scout?"S"+design:"H"+k.hull+(tracks?"T":"");
   using(new FieldTrace.Measurement("Outfit.Shell"))fit=LoadShell(key);
   if(support)cargoDoor=Node(transform,"Cargo hatch",new(0,1.11f,-1.74f));
   if(fit==null){Cabin();return;}
   using(new FieldTrace.Measurement("Outfit.Finish")){
    HasSkin=true;
    float[] h=fit.s;
    // Use the donor's physical pivots. Mesh coordinates themselves stay in the FBX basis.
    void Hide(Transform old){
     if(old)foreach(var r in old.GetComponentsInChildren<Renderer>(true))r.enabled=false;
    }
    if(Scout){
     Hide(transform.Find("S"+design));Hide(screen);Hide(transform.Find("Cab"));
     button.localPosition=SwitchAt;
     foreach(var s in places){
      var d=s.door;
      Hide(d);
      // The short S4 hood and the steep S3/S7 windscreens need
      // extra hand clearance. Preserve the second row knee space.
      s.railOffset=(s.index<2?1f:.54f)*FrontRail;
      // Move the crank spindle and its grip/IK target together, close to the
      // S3 front hinge. The handle used to sweep through the steering hand.
      if(design==3&&s.index<2&&s.crank)s.crank.localPosition=new(-.113f,.833f,-.151f);
      d.localPosition=new(s.Side*(h[3]+.026f),0,s.index<2?h[6]:h[7]);
     }
     foreach(Transform t in transform)if(t.name is "Chair" or "Bonnet")Hide(t);
     foreach(var rocket in rockets){
      var p=rocket.localPosition;
      rocket.localPosition=new(Mathf.Sign(p.x)*(h[3]+.065f),h[5]+.035f,p.z);
     }
    }else{
     Hide(transform.Find("Base"));Hide(transform.Find("H"+k.hull));Hide(transform.Find("C"+k.hull));Hide(door);
     door.localPosition=new(-h[3],.854f,-1.325f);
     Hide(seatBack);
    }
    Hide(helm);
    fit.paint.SetFloat("_Cull",0);
    helm.localPosition=Scout?new(-.415f,DashboardY-.028f,.452f-FrontRail):new(-.39f,1.29f,Mathf.Min(.215f,h[4]-.21f));
    trim.RemoveAll(t=>!t||t.name=="Lens");
    foreach(var wheel in wheels){
     var p=wheel.localPosition;
     wheel.localPosition=new(Mathf.Sign(p.x)*h[3],tracks?p.y:h[2],Rail(Scout?p.z*1.2f/1.34f:p.z));
     if(!tracks){
      Hide(wheel);
      wheel.localRotation=Quaternion.Euler(0,p.x<0?180:0,0);
     }
    }
    foreach(var link in links)link.localPosition=new(Mathf.Sign(link.localPosition.x)*h[3],0,0);
    if(Scout){
     for(int j=0;j<2;j++)if(fit.pieces[22+j]){
      Hide(rockets[j]);
      var b=fit.pieces[22+j].bounds;
      rockets[j].localPosition=new(b.center.x,b.center.y,b.min.z);
     }
    }
    // Keep the original lens contours, including the lift-up housings on F1.
    foreach(var lamp in lamps)Hide(lamp);
    foreach(Transform t in transform)if(t.name is "Lens" or "Round" or "Marker")Hide(t);
    foreach(string id in new[]{"Beam","Turn-1","Turn1","Stop","Back"}){
     paints[id].mainTexture=fit.paint.mainTexture;
     paints[id].color=Color.white;
    }
    if(popup&&fit.liftKit!=null)Hinges();
    for(int i=0;i<fit.pieces.Length;i++)if(fit.pieces[i]){
     if(radiant&&i>=24&&i<=27)continue;
     Transform parent=transform;
     Material surface=fit.paint;
     if(i>=26){
      surface=paints[i<28?"Beam":i==28?"Stop":i==29?"Back":i==30?"Turn-1":"Turn1"];
      if(popup&&i<28)parent=lamps[i-26];
     }
     else if(i>=24)parent=lamps[i-24];
     else if(i>=22)parent=rockets[i-22];
     else if(i>=16)parent=wheels[(i-16)/3*(wheels.Count/2)+(i-16)%3];
     else if(i>=12)parent=places[i-12].door.Find("Vent");
     else if(i==11)parent=transform.Find("Bonnet");
     else if(i==10)parent=screen;
     else if(i>=6)parent=places[i-6].pane;
     else if(i==5)parent=cargoDoor;
     else if(i>0)parent=Scout?places[i-1].door:door;
     var t=Node(transform,key+" enamel "+i,Vector3.zero);
     if(parent!=transform&&parent)t.SetParent(parent,true);
     // The enamel atlas contains black window blanks. Use the separate
     // moving glass skins and frame reveals in their place.
     if(Scout&&i>=6&&i<=10){Destroy(t.gameObject);continue;}
     RenderPart(t,fit.pieces[i],surface);
     if(i<5||i==11)panels.Add(t.GetComponent<MeshFilter>());
     if(i>=26)trim.Add(t);
    }
   }
   using(new FieldTrace.Measurement("Outfit.Dashboard"))Cabin();
   using(new FieldTrace.Measurement("Outfit.Lining"))Inside(key);
   using(new FieldTrace.Measurement("Outfit.Seats"))Upholstery();
   if(!Scout){
    using(new FieldTrace.Measurement("Outfit.Ports"))InstallPorts(10+2*(k.hull-1)+(tracks?1:0));
   }
  }
  static readonly List<(int group,int finish,Mesh mesh)> ports=new();
  static void PreparePorts(){
   if(ports.Count==0){
    using var reader=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Fleet/PortSet").bytes));
    int count=reader.ReadInt32();
    Vector3 ReadVector()=>new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
    for(int i=0;i<count;i++){
     int group=reader.ReadInt32(),paint=reader.ReadInt32(),size=reader.ReadInt32();
     var indices=new int[reader.ReadInt32()];
     var pos=new Vector3[size];var normals=new Vector3[size];
     for(int j=0;j<size;j++){pos[j]=ReadVector();normals[j]=ReadVector();}
     for(int j=0;j<indices.Length;j++)indices[j]=reader.ReadInt32();
     // The Blender roof-facing grids use Unity local axes without the lathe reflection.
     if(group>=10)System.Array.Reverse(indices);
     var mesh=new Mesh{name="Bay "+group,vertices=pos,normals=normals,triangles=indices};
     mesh.RecalculateBounds();
     ports.Add((group,paint,mesh));
    }
   }
  }
  void InstallPorts(int bonnet){
   PreparePorts();
   string[] swatches={"08090e","bfc5d2","343a47","dc8845","be3721","eee7d6","7cabb9"};
   var finishes=new Material[swatches.Length];
   for(int i=0;i<finishes.Length;i++){
    finishes[i]=Ink("Bay "+i,HouseKit.Hex(swatches[i]));
    finishes[i].SetFloat("_Smoothness",i==0?.06f:i==1?.74f:.44f);
    finishes[i].SetFloat("_Metallic",i is 1 or 2 or 3?.59f:0);
   }
   void Fit(int id,Transform parent){
    foreach(var part in ports)if(part.group==id)RenderPart(Node(parent,"Bay "+id,default),part.mesh,finishes[part.finish]);
   }
   foreach(var part in ports)if(part.group==bonnet){
    var enamel=Ink("Bonnet",HouseKit.Hex(part.finish.ToString("X6")));
    enamel.SetFloat("_Smoothness",.38f);
    RenderPart(Node(transform,"Bonnet shell",default),part.mesh,enamel);
   }
   var sill=new Vector3(0,fit.s[5]+.018f,fit.s[4]);
   Fit(0,Node(transform,"Sill cradle",sill));
   mount.localPosition=sill+new Vector3(.42f,.211f,-.061f);
   gun.localPosition=sill+new Vector3(.057f,.167f,-.047f);
   foam.localPosition=sill+new Vector3(-.141f,.162f,-.056f);
   Fit(primary==0?1:primary==1?3:2,mount);
   Fit(5,gun);Fit(6,foam);
   for(int i=0;i<rounds.Count;i++){
    rounds[i].localPosition=new((i%4-1.5f)*.136f,i<4?.077f:-.077f,0);
    Fit(4,rounds[i]);
   }
  }

  static Mesh cubeShape,rodShape;
  static Mesh Shape(PrimitiveType type){
   ref Mesh saved=ref (type==PrimitiveType.Cube?ref cubeShape:ref rodShape);
   if(!saved){
    var go=GameObject.CreatePrimitive(type);go.SetActive(false);
    saved=go.GetComponent<MeshFilter>().sharedMesh;Destroy(go);
   }
   return saved;
  }
  static readonly Dictionary<string,Mesh> tooling=new();
  void Cabin(){
   Ink("Tape",HouseKit.Hex("cb883f"));Ink("Rubber",HouseKit.Hex("12161c"));Ink("Vinyl",HouseKit.Hex("252933"));
   Ink("Wire",HouseKit.Hex("b6331d"));Ink("Dial",HouseKit.Hex("b9dfcc"));
   Ink("Seam",HouseKit.Hex("646972"));
   var parts=new Dictionary<string,List<CombineInstance>>();
   void Add(string mat,Vector3 p,Vector3 scale,Quaternion rot,PrimitiveType shape=PrimitiveType.Cube){
    if(!parts.TryGetValue(mat,out var batch))parts[mat]=batch=new();
    batch.Add(new CombineInstance{mesh=Shape(shape),transform=Matrix4x4.TRS(p,rot,scale)});
   }
   void Box(string mat,Vector3 p,Vector3 scale,float tilt=0)=>Add(mat,p,scale,Quaternion.Euler(tilt,0,0));
   void Line(string mat,Vector3 start,Vector3 end,float width){
    var d=end-start;
    Add(mat,(start+end)*.5f,new(width,d.magnitude*.5f,width),Quaternion.FromToRotation(Vector3.up,d),PrimitiveType.Cylinder);
   }
   void Cable(string mat,Vector3 a,Vector3 b,Vector3 c,Vector3 d,float width){
    var last=a;
    for(int i=1;i<=14;i++){
     float t=i/14f,u=1-t;
     var next=u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;
     Line(mat,last,next,width);last=next;
    }
   }
   float y=Scout?DashboardY:(fit?.s[5]??1f)+.008f,z=Scout?DashboardZ:(fit?.s[4]??.52f)-.131f;
   var center=new Vector3(0,y,z);
   Box("Vinyl",center+new Vector3(0,-.103f,0),new(1.48f,.21f,.223f));
   Box("Rubber",center,new(1.49f,.063f,.254f));
   Box("Seam",center+new Vector3(0,-.15f,-.116f),new(1.46f,.008f,.012f));
   for(int n=-1;n<=1;n++){
    var dial=center+new Vector3(-.409f+n*.118f,-.064f,-.132f);
    Line("Seam",dial,dial+Vector3.back*.014f,.112f);
    Line("Rubber",dial+Vector3.back*.014f,dial+Vector3.back*.018f,.10f);
    for(int j=0;j<=10;j++){
     var r=Quaternion.Euler(0,0,-122+j*24)*Vector3.up;
     var origin=dial+Vector3.back*.020f;
     Line("Dial",origin+r*.036f,origin+r*.044f,.003f);
    }
    Line("Wire",dial+Vector3.back*.022f,dial+new Vector3(n*.024f,.031f,-.022f),.005f);
   }
   for(int a=-1;a<=1;a+=2){
    for(int j=0;j<6;j++)Box("Rubber",center+new Vector3(.688f*a,-.038f-j*.013f,-.115f),new(.159f,.008f,.018f));
    Box("Rubber",center+new Vector3(-.406f+.093f*a,-.39f,-.09f),new(.084f,.132f,.028f),-28);
    for(int j=-2;j<=2;j++)Box("Seam",center+new Vector3(-.406f+.093f*a,-.39f+j*.019f,-.108f-j*.010f),new(.073f,.005f,.009f),-28);
   }
   if(Scout&&fit!=null){
    cowls??=Resources.LoadAll<Mesh>("Fleet/Cowls");
    for(int i=0;i<3;i++){
     string label="ValleyMesh-"+(design*10+i)+"-0";
     var mesh=System.Array.Find(cowls,m=>m.name==label);
     if(!mesh){Debug.LogWarning("Missing cowl "+label);continue;}
     RenderPart(Node(transform,"Cowl S"+design+" "+i,default),mesh,paints[i==0?"Rubber":i==1?"Vinyl":"Seam"]);
    }
   }
   if(!Scout){
    Box("Rubber",new(0,1.32f,-1.19f),new(1.38f,1.02f,.036f));

    Box("Vinyl",new(0,.49f,-.31f),new(1.62f,.065f,1.91f));

    float bottle=z-.241f;
    Line("Seam",new(.55f,.916f,bottle),new(.55f,1.22f,bottle),.19f);
    Line("Wire",new(.55f,.927f,bottle),new(.55f,1.20f,bottle),.201f);
    Cable("Rubber",new(.55f,1.23f,bottle),new(.46f,1.53f,bottle-.06f),new(.60f,1.07f,-.45f),new(.56f,(fit?.s[5]??1)+.218f,(fit?.s[4]??.45f)-.51f),.032f);
    for(int i=0;i<7;i++)Box("Rubber",new((i-3)*.19f,1.33f,-1.157f),new(.164f,.91f,.042f));

   }
   if(!Scout&&primary==1){
    var console=center+new Vector3(-.083f,.083f,-.077f);
    Box("Rubber",console+Vector3.down*.048f,new(.163f,.084f,.136f));
    Line("Wire",console,console+Vector3.up*.025f,.07f);
    for(int side=-1;side<=1;side+=2){
     Box("Tape",console+new Vector3(.061f*side,-.035f,0),new(.025f,.102f,.155f));
     var tip=new Vector3(.39f+.11f*side,1.245f,.68f);
     Cable(side<0?"Wire":"Rubber",console+Vector3.right*(.074f*side),console+new Vector3(.325f*side,.024f,-.12f),tip+new Vector3(-.08f*side,.14f,-.16f),tip,.015f);
    }
   }
   foreach(var pair in parts){
    string id=(Scout?"scout"+design:"house"+primary+"_"+fit?.s[4]+"_"+fit?.s[5])+pair.Key;
    if(!tooling.TryGetValue(id,out var mesh)){
     mesh=new Mesh{name=id};mesh.CombineMeshes(pair.Value.ToArray());tooling[id]=mesh;
    }
    RenderPart(Node(transform,id,Vector3.zero),mesh,paints[pair.Key]);
   }
  }
 }
}
