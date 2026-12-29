using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
 // All lengths in the plans are metres in the local game frame, east / up /
 // north. Unlike legacy manifests the arrays in this file already use Unity Z.
 // Authored geometry is exported by tools/unity/upper_lower.py.
 internal sealed partial class ValleyQuarter : MonoBehaviour
 {
#pragma warning disable 0649
  [Serializable] internal sealed class Entry
  {
   public int id,style;
   public float[] at,size;
   public float tilt,yaw,limit;
   public string bank,kind,group;
  }
  [Serializable] internal sealed class Post
  {
   public string key,code,title;
   public float x,z;
   public int permit,time;
  }
  [Serializable] internal sealed class Stop
  {
   public int time;
   public float[] at;
   public float yaw;
   public string label,confidence;
  }
  [Serializable] internal sealed class Road { public float[] a,b; public float width; }
  [Serializable] internal sealed class Plan
  {
   public int version;
   public float[] offset,bounds,steps;
   public Entry[] geometry,volumes;
   public Post[] sites;
   public Stop[] shots;
   public Road[] roads;
  }
#pragma warning restore 0649
  readonly Dictionary<int,Material> finishes=new();
  readonly Dictionary<string,Post> posts=new();
  internal Plan Sheet {get;private set;}
  internal ValleyPlanting garden;
  internal ValleyParking parking;
  internal static ValleyQuarter Site {get;private set;}
  internal static bool Live=>Site&&Site.isActiveAndEnabled;
  internal static string Label(string key)=>Live&&key!=null&&Site.posts.TryGetValue(key,out var post)?post.code:null;
  internal bool Allows(string key,int type)
  {
   if(type<0||type>3||string.IsNullOrEmpty(key))return false;
   return posts.TryGetValue(key,out var post)?(post.permit&(1<<type))!=0:type==0;
  }
  internal static Vector3 Point(float[] a)=>new(a[0],a[1],a[2]);
  Material Finish(int style)
  {
   if(finishes.TryGetValue(style,out var old))return old;
   bool road=style is 91 or 92 or 96 or 97;
   Shader facade=style==95?Resources.Load<Shader>("Block/Veranda"):road?Resources.Load<Shader>("Block/Yard"):null;
   if((style==95||road)&&!facade)Debug.LogError("Quarter material missing "+style);
   var skin=new Material(facade?facade:Shader.Find("Valley/Weathered Surface")){
    name="Quarter "+style,enableInstancing=true};
   if(!facade){
    skin.SetFloat("_Kind",style);
    skin.SetFloat("_Smoothness",style==94?.41f:style==93?.22f:.12f);
   }
   if(facade&&road){
    (string key,float scale)=style switch{91=>("Tar",4.04f),92=>("Blocks",2.5f),96=>("Grove",2f),_=>("Walk",2f)};
    Texture2D Sheet(string name){
     var found=Resources.Load<Texture2D>("Block/Materials/"+key+name);
     if(!found)Debug.LogError("Quarter texture missing "+key+name);
     return found;
    }
    skin.SetTexture("_BaseMap",Sheet("Albedo"));
    skin.SetTexture("_Micro",Sheet("Relief"));
    skin.SetTexture("_Channels",Sheet("Wear"));
    skin.SetFloat("_InvTile",1/scale);
    skin.SetFloat("_Bed",style);
   }
   skin.SetFloat("_Cull",2);
   return finishes[style]=skin;
  }
  // Local XYZ tread tops, bottom-to-top groups of 18. FieldRoute uses
  // exported world XYZ with Z reversed, unlike the block mesh instances.
  internal float[] Flights()
  {
   var source=Sheet.steps;
   if(source==null||source.Length==0)return Array.Empty<float>();
   if(source.Length%54!=0){
    Debug.LogError($"QUARTER malformed stairs {source.Length} floats");
    return Array.Empty<float>();
   }
   var steps=new float[source.Length];int write=0;
   for(int first=0;first<source.Length;first+=54){
    bool valid=true;
    Vector3 last=default;
    for(int i=0;i<54;i+=3){
     int k=first+i;
     var p=transform.TransformPoint(new Vector3(source[k],source[k+1],source[k+2]));
     if(!(p.sqrMagnitude<float.PositiveInfinity)||i>0&&(!(p.y>last.y)||p.y-last.y>.38f||(p-last).sqrMagnitude>2.25f)){valid=false;break;}
     steps[write+i]=p.x;steps[write+i+1]=p.y;steps[write+i+2]=-p.z;
     last=p;
    }
    if(valid)write+=54;
    else Debug.LogError($"QUARTER rejected reversed or broken flight {first/54}");
   }
   if(write<steps.Length)Array.Resize(ref steps,write);
   Debug.Log($"QUARTER stair routes={write/54} authored={source.Length/54}");
   return steps;
  }
  Transform Place(Transform root,Entry e,string name)
  {
   var tr=new GameObject(name).transform;
   tr.SetParent(root,false);
   tr.SetLocalPositionAndRotation(Point(e.at),Quaternion.Euler(e.tilt,e.yaw,0));
   if(!string.IsNullOrEmpty(e.bank)){
    var surface=tr.gameObject.AddComponent<ValleySurface>();
    surface.bank=e.bank;surface.architecture=true;
   }
   return tr;
  }
  internal bool Assemble()
  {
   var manifest=Resources.Load<TextAsset>("Block/Plans");
   if(!manifest)return false;
   Sheet=JsonUtility.FromJson<Plan>(manifest.text);
   if(Sheet==null||Sheet.version!=1||Sheet.geometry==null||Sheet.sites==null||Sheet.volumes==null)return false;
   transform.position=Point(Sheet.offset);
   var library=new Dictionary<string,Mesh>();
   foreach(var mesh in Resources.LoadAll<Mesh>("Block/Quarter"))library[mesh.name]=mesh;
   foreach(var data in Sheet.geometry)if(!library.ContainsKey("ValleyMesh-"+data.id+"-0")){
    Debug.LogError("QUARTER missing part "+data.id+" of "+library.Count);return false;
   }
   foreach(var post in Sheet.sites)posts.Add(post.key,post);
   int faces=0,sections=0;
   foreach(var e in Sheet.geometry)
   {
    var mesh=library["ValleyMesh-"+e.id+"-0"];
    var tr=Place(transform,e,(e.kind!=""?e.kind:"Section")+" "+sections++);
    tr.localScale=Point(e.size);
    tr.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
    var render=tr.gameObject.AddComponent<MeshRenderer>();
    render.sharedMaterial=Finish(e.style);
    if(e.limit>0){
     // Fine detailing sits on top of a closed shell. Unity culls it per
     // camera (including the high view); collision and silhouettes persist.
     var level=tr.gameObject.AddComponent<LODGroup>();
     var bounds=mesh.bounds;
     level.SetLODs(new[]{new LOD(Mathf.Clamp(.866f*Vector3.Max(bounds.size,Vector3.one).magnitude/e.limit,.02f,.81f),new Renderer[]{render})});
     level.localReferencePoint=bounds.center;
     level.size=Mathf.Max(1,bounds.size.magnitude);
    }
    if(!string.IsNullOrEmpty(e.bank))tr.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh;
    faces+=(int)mesh.GetIndexCount(0)/3;
   }
   var volumes=new GameObject("Architectural limits").transform;
   volumes.SetParent(transform,false);
   int j=0;
   foreach(var e in Sheet.volumes)
   {
    var tr=Place(volumes,e,(e.kind!=""?e.kind:"Limit")+" "+j++);
    tr.gameObject.AddComponent<BoxCollider>().size=Point(e.size);
   }
   parking=gameObject.AddComponent<ValleyParking>();
   if(!parking.Install()){Debug.LogError("QUARTER invalid parking");return false;}
   garden=gameObject.AddComponent<ValleyPlanting>();
   if(!garden.Install()){Debug.LogError("QUARTER invalid garden");return false;}
   Debug.Log($"QUARTER {library.Count} shapes, {sections} sections, {faces} placed triangles, {j} limits, {Sheet.roads.Length} lanes");
   return true;
  }
  void OnEnable(){Site=this;}
  void OnDisable(){if(Site==this)Site=null;}
  void OnDestroy(){foreach(var material in finishes.Values)if(material)Destroy(material);}
 }

 public sealed partial class ValleyPlayer
 {
  ValleyQuarter quarter;
  ValleyManifest.Landmark[] valleyMarks;
  float[] valleyLimits;
  Transform riverTrees;
  bool restoredTrees,atEstate;
  FieldRoute oldRoute;
  internal bool OpenTheatre(out ValleyStrategicLayout chart)
  {
   chart=null;
   var data=Resources.Load<TextAsset>(ValleyBlock.Active?"Block/Posts":"HwayangStrategic");
   if(!data)return false;
   var map=world.Map;
   var registration=JsonUtility.FromJson<ValleyStrategicLayout>(data.text);
   if(!ValleyBlock.Active&&!atEstate){
    if(!registration.Register(map))return false;
    ValleyStrategicView.DeploymentAllowed=null;
    chart=registration;return true;
   }
   if(ValleyBlock.Active)
   {
    if(!quarter){
     var o=new GameObject(ValleyBlock.English);
     o.SetActive(false);
     quarter=o.AddComponent<ValleyQuarter>();
     if(!quarter.Assemble()){Destroy(o);quarter=null;return false;}
     valleyMarks=map.landmarks;valleyLimits=map.fieldBounds;
     riverTrees=world.transform.Find("Forest and riverbanks");
     restoredTrees=riverTrees&&riverTrees.gameObject.activeSelf;
     oldRoute=field;
    }
    var r=quarter.Sheet.bounds;
    var center=quarter.transform.position;
    // Register anchors only on the map they belong to. Keep the other
    // landmarks for systems holding references to the original scene.
    var marks=new ValleyManifest.Landmark[valleyMarks.Length+2];
    Array.Copy(valleyMarks,marks,valleyMarks.Length);
    ValleyManifest.Landmark Anchor(string id,float x)=>new(){id=id,at=new[]{center.x+x,center.y,-center.z}};
    marks[^2]=Anchor("gameWest",-110);
    marks[^1]=Anchor("gameEast",94);
    map.landmarks=marks;
    map.fieldBounds=new[]{center.x+r[0],center.x+r[1],-center.z-r[3],-center.z-r[2]};
   }
   else {map.landmarks=valleyMarks;map.fieldBounds=valleyLimits;}
   if(!registration.Register(map)){
    map.landmarks=valleyMarks;map.fieldBounds=valleyLimits;return false;
   }
   chart=registration;
   if(atEstate==ValleyBlock.Active)return true;
   atEstate=ValleyBlock.Active;
   quarter.gameObject.SetActive(atEstate);
   if(riverTrees&&restoredTrees)riverTrees.gameObject.SetActive(!atEstate);
   ValleyStrategicView.DeploymentAllowed=atEstate?quarter.Allows:null;
   map.StrategicBounds=chart;
   Physics.SyncTransforms();
   SwitchField(chart);
   return true;
  }
  void SwitchField(ValleyStrategicLayout chart)
  {
   trailCount=0;
   bases.Clear();baseLabels.Clear();stations.Clear();postBase.Clear();bays.Clear();
   field=atEstate?new FieldRoute {steps=quarter.Flights(),bags=Array.Empty<float>(),posts=Array.Empty<float>()}:oldRoute;
   foreach(var p in chart.points)if(p.available)
   {
    int site=bases.Count;
    var origin=chart.World(p.pixel);
    bases.Add(origin);baseLabels.Add(p.id);
    int before=stations.Count;
    bool isHQ=p.id.EndsWith(" HQ",StringComparison.Ordinal);
    int count=atEstate?(isHQ?48:24):24;
    for(int k=0;k<count;k++)
    {
     int ix=site*72+k*3;
     var guess=!atEstate&&ix<field.posts.Length?FieldRoute.Point(field.posts,ix):
      origin+Quaternion.Euler(0,30*(k%12)+k/12*14,0)*Vector3.forward*(atEstate?2.5f+3.45f*(k/12):k<12?5:10);
     if(!Physics.Raycast(guess+Vector3.up*75,Vector3.down,out var h,100,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
      ||h.normal.y<.84f||!StableFooting(h.point)||!chart.Contains(h.point)||world.Map.RiverAbove(h.point))continue;
     if(atEstate&&(!h.collider.TryGetComponent<ValleySurface>(out var s)||
        s.bank is not ("asphalt" or "outdoorPath" or "terrain")||h.point.y>24))continue;
     if(Physics.CheckCapsule(h.point+Vector3.up*.42f,h.point+Vector3.up*1.7f,.39f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
     stations.Add(h.point);postBase.Add(site);
     if((isHQ||atEstate&&quarter.Allows(p.id,1))&&!bays.Exists(b=>b.site==site&&(b.point-h.point).sqrMagnitude<10))
      bays.Add(new Bay{point=h.point,site=site});
    }
    Debug.Log($"POST {p.id} {stations.Count-before} usable, {bays.FindAll(b=>b.site==site).Count} berths");
   }
   SelectPatrolBase(null);
  }
 }
}
