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
   public int[] parts;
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
  [Serializable] internal sealed class Road { public float[] a,b; public float width; public bool slope; }
  [Serializable] internal sealed class Plan
  {
   public int version;
   public float[] offset,bounds,steps;
   public Entry[] geometry,volumes;
   public ValleyTower.Address[] towers;
   public Post[] sites;
   public Stop[] shots;
   public Road[] roads;
  }
#pragma warning restore 0649
  readonly Dictionary<int,Material> finishes=new();
  readonly Dictionary<string,Post> posts=new();
  internal Plan Sheet {get;private set;}
  internal ValleyPlanting garden;
  internal ValleyHallBatches halls;
  internal ValleyParking parking;
  internal static ValleyQuarter Site {get;private set;}
  internal static bool Live=>Site&&Site.isActiveAndEnabled;
  internal static string Label(string key)=>Live&&key!=null&&Site.posts.TryGetValue(key,out var post)?post.code:null;
  // Stone is shared by paving, façades and rooftops. A finite cap in
  // world Y admits the hall on the upper terrace and rejects valid
  // street positions if the block origin moves. Use the local grade.
  internal static bool StreetSurface(Vector3 point){
   if(!Live)return true;
   var local=point-Site.transform.position;
   return Mathf.Abs(local.y-ValleyTower.StreetHeight(local.x,local.z))<=1.25f;
  }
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
   Shader facade=style==106?Resources.Load<Shader>("Block/Pane"):style==105?Resources.Load<Shader>("Block/Deck"):style==104?Resources.Load<Shader>("Block/District"):style==95?Resources.Load<Shader>("Block/Veranda"):road?Resources.Load<Shader>("Block/Yard"):null;
   if((style==95||style==104||style==105||style==106||road)&&!facade)Debug.LogError("Quarter material missing "+style);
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
    var lanes=Resources.Load<Texture2D>("Block/Lanes");
    if(!lanes)Debug.LogError("Quarter lane field missing");
    skin.SetTexture("_Lanes",lanes);
    skin.SetFloat("_InvTile",1/scale);
    skin.SetFloat("_Bed",style);
   }
   skin.SetFloat("_Cull",2);
   if(style==105)BindDeck(skin);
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
    if(e.kind is "StairRun" or "StairRest" or "GalleryEntry" or "GalleryStep")surface.stair=true;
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
   if(!ValleyTower.Mount(this)){Debug.LogError("QUARTER invalid public routes");return false;}
   FieldStartup.Stamp("lighting");
   if(!ReadDeckLighting()){Debug.LogError("QUARTER missing basement bake");return false;}
   FieldStartup.Stamp("models");
   var library=new Dictionary<string,Mesh>();
   foreach(var mesh in ValleyDistrictLibrary.Geometry("Block/Quarter"))library[mesh.name]=mesh;
   if(!PrepareGallerySteps(library)){Debug.LogError("QUARTER missing gallery step kit");return false;}
   FieldStartup.Stamp("place");
   foreach(var data in Sheet.geometry)if(!library.ContainsKey("ValleyMesh-"+data.id+"-0")){
    Debug.LogError("QUARTER missing part "+data.id+" of "+library.Count);return false;
   }
   foreach(var post in Sheet.sites)posts.Add(post.key,post);
   var beyond=ValleyDistrictLibrary.Geometry("Block/Beyond");
   bool expanded=Array.Exists(beyond,m=>m&&m.name=="ValleyMesh-208000-0");
   halls=gameObject.AddComponent<ValleyHallBatches>();
   bool grouped=halls.Collect(Sheet,library);
   int faces=0,sections=0;
   foreach(var e in Sheet.geometry)
   {
    var mesh=library["ValleyMesh-"+e.id+"-0"];
    // Replace only the old outer sectors beyond the surveyed cut line.
    // Leave the authored blocks closest to play and their bank records intact.
    if(expanded&&e.style==104&&string.IsNullOrEmpty(e.bank)){
     var centre=mesh.bounds.center;
     if(Mathf.Abs(centre.x)>600||centre.z< -400||centre.z>600)continue;
    }
    bool batch=grouped&&ValleyHallBatches.Accept(e);
    faces+=(int)mesh.GetIndexCount(0)/3;
    sections++;
    if(batch&&string.IsNullOrEmpty(e.bank))continue;
    var tr=Place(transform,e,(e.kind!=""?e.kind:"Section")+" "+(sections-1));
    tr.localScale=Point(e.size);
    // A shared display mesh still needs solid bars at each real-world position.
    if(!string.IsNullOrEmpty(e.bank))tr.gameObject.AddComponent<MeshCollider>().sharedMesh=e.kind=="GalleryStep"?galleryFooting:mesh;
    if(batch)continue;
    tr.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
    var render=tr.gameObject.AddComponent<MeshRenderer>();
    render.sharedMaterial=Finish(e.style);
    RegisterFitting(e,tr,render,library);
    if(e.style==104){
     // Sectors outside the last cascade need not be submitted to three
     // shadow maps. Their material still receives projected shadows.
     var b=mesh.bounds;
     if(b.max.x<-305||b.min.x>215||b.max.z<-112||b.min.z>408)
      render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    if(e.limit>0){
     // Fine detailing sits on top of a closed shell. Unity culls it per
     // camera (including the high view); collision and silhouettes persist.
     var level=tr.gameObject.AddComponent<LODGroup>();
     var bounds=mesh.bounds;
     level.SetLODs(new[]{new LOD(Mathf.Clamp(.866f*Vector3.Max(bounds.size,Vector3.one).magnitude/e.limit,.02f,.81f),new Renderer[]{render})});
     level.localReferencePoint=bounds.center;
     level.size=Mathf.Max(1,bounds.size.magnitude);
    }

   }
   // A mesh can be referenced both by a drawn part and by an interaction
   // on another floor. Build the exclusion set over the entire address list.
   var keep=new HashSet<Mesh>();
   foreach(var e in Sheet.geometry){
    if(!string.IsNullOrEmpty(e.bank)||!string.IsNullOrEmpty(e.group)||e.parts?.Length>0)
     keep.Add(library["ValleyMesh-"+e.id+"-0"]);
    if(e.parts!=null)foreach(var id in e.parts)keep.Add(library["ValleyMesh-"+id+"-0"]);
   }
   FieldStartup.FinishScenery("estate",library.Values,keep);
   // Render-only districts have their own Blender mesh library. They
   // must never enter the building, breakage, navigation or depot tables.
   var hills=new GameObject("Horizon").transform;
   hills.SetParent(transform,false);
   var exterior=new GameObject("Beyond").transform;
   exterior.SetParent(transform,false);
   var outside=Finish(104);
   if(expanded)outside.SetTexture("_Hinterland",ValleyDistrictLibrary.LandCover);
   foreach(var mesh in beyond){
    var part=new GameObject(mesh.name);
    // Only the inner mill and residence group lies within the flight margin.
    bool remote=expanded&&mesh.name.StartsWith("ValleyMesh-208",StringComparison.Ordinal)&&
     mesh.name.Length=="ValleyMesh-208000-0".Length;
    part.transform.SetParent(remote?hills:exterior,false);
    part.AddComponent<MeshFilter>().sharedMesh=mesh;
    var show=part.AddComponent<MeshRenderer>();
    show.sharedMaterial=outside;
    show.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    show.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
    show.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
   }
   ValleyAirRim.Install(exterior,790);
   hills.SetParent(exterior,false);
   FieldStartup.FinishScenery("outskirts",beyond);
   if(beyond.Length==0)Debug.LogError("QUARTER missing skyline");
   // Indexed entries remain in their original order for the fitting and
   // damage registries. Wheels ride the continuous painted profile below.
   var tops=ValleyDistrictLibrary.Geometry("Block/RoadTops");
   bool smooth=tops.Length==12&&Array.TrueForAll(tops,t=>t&&t.vertexCount>0);
   if(smooth){
       var road=new GameObject("Raised road surfaces").transform;
       road.SetParent(transform,false);
       foreach(var mesh in tops){
           var top=new GameObject(mesh.name);
           top.transform.SetParent(road,false);
           var surface=top.AddComponent<ValleySurface>();
           surface.bank="asphalt";surface.architecture=true;surface.speedTable=true;
           top.AddComponent<MeshCollider>().sharedMesh=mesh;
       }
   }else Debug.LogError("QUARTER missing speed table profiles");

   var volumes=new GameObject("Architectural limits").transform;
   volumes.SetParent(transform,false);
   int j=0;
   foreach(var e in Sheet.volumes)
   {
    var tr=Place(volumes,e,(e.kind!=""?e.kind:"Limit")+" "+j++);
    if(smooth&&e.kind=="Bump")continue;
    var bound=tr.gameObject.AddComponent<BoxCollider>();
    bound.size=Point(e.size);
    FittingLimit(e,bound);
   }
   FieldStartup.Stamp("lift");
   foreach(var a in Sheet.towers)if(a.threshold?.Length==3){
    var landing=a.Node(a.threshold,1)-transform.position;
    if(!ValleyLift.Build(transform,landing,a.turn,a.top,a.number))return false;
   }
   FieldStartup.Stamp("garage");
   parking=gameObject.AddComponent<ValleyParking>();
   if(!parking.Install()){Debug.LogError("QUARTER invalid parking");return false;}
   BindDeck(parking.enamel);BindDeck(parking.tint);
   FieldStartup.Stamp("trees");
   garden=gameObject.AddComponent<ValleyPlanting>();
   if(!garden.Install()){Debug.LogError("QUARTER invalid garden");return false;}
   FieldStartup.Stamp("districtReady");
   foreach(var item in fittings)if(item.solids.Count==0){
    Debug.LogError("Unlinked yard fitting "+item.name);return false;
   }
   Debug.Log($"FACILITIES {fittings.Count} incl glass, groups={byGroup.Count}");
   Debug.Log($"QUARTER {library.Count} shapes, {sections} sections, {faces} placed triangles, {j} limits, {Sheet.roads.Length} lanes");
   return true;
  }
  void OnEnable(){Site=this;}
  void OnDisable(){if(Site==this)Site=null;}
  void OnDestroy(){ValleyTower.Unmount(this);if(garageField)Destroy(garageField);foreach(var material in finishes.Values)if(material)Destroy(material);}
 }

 public sealed partial class ValleyPlayer
 {
  ValleyQuarter quarter;
  ValleyManifest.Landmark[] valleyMarks;
  float[] valleyLimits;
  Transform riverTrees;
  bool restoredTrees,atEstate,atFortress;
  ValleyCitadel fortress;
  FieldRoute oldRoute;
  // The three play areas share one scene. The apartment district is over a
  // kilometre away but still inside the aerial camera's far plane. Stop
  // submitting the old landscape, its shadows and its fixtures in this
  // theatre. Leave actors, physics, water state and interactive scripts
  // alone. This is deliberately independent of the menu selection.
  readonly List<MeshRenderer> parkedLandscape=new();
  readonly List<MeshRenderer> sceneDrawables=new();
  void ShowHwayang(bool visible){
   if(visible){
    int restored=0;
    foreach(var r in parkedLandscape)if(r){r.forceRenderingOff=false;restored++;}
    parkedLandscape.Clear();
    if(BattleRules.Developer)Debug.Log($"THEATRE restored={restored} lower=True");
    return;
   }
   if(parkedLandscape.Count!=0)return;
   void Park(Transform root){
    if(!root)return;
    root.GetComponentsInChildren<MeshRenderer>(true,sceneDrawables);
    foreach(var r in sceneDrawables){
     if(!r||r.forceRenderingOff)continue; // retain replacement masks, including Starex panels
     r.forceRenderingOff=true;
     parkedLandscape.Add(r);
    }
    sceneDrawables.Clear();
   }
   Park(world.transform);
   // This is a sibling, not a child of the landscape. Include disabled
   // fixture states so opening a door or rematching cannot reveal them.
   foreach(var go in world.gameObject.scene.GetRootGameObjects())
    if(go.name=="02  Facilities and props")Park(go.transform);
   if(BattleRules.Developer)Debug.Log($"THEATRE parked={parkedLandscape.Count} lower=False");
  }
  internal bool OpenTheatre(out ValleyStrategicLayout chart)
  {
   chart=null;
   var data=Resources.Load<TextAsset>(ValleyBlock.PostAsset);
   if(!data)return false;
   var map=world.Map;
   var registration=JsonUtility.FromJson<ValleyStrategicLayout>(data.text);
   bool summer=ValleyBlock.Active,summit=ValleyBlock.Citadel;
   bool visiting=summer||summit;
   if(!visiting&&!atEstate&&!atFortress){
    if(!registration.Register(map))return false;
    ValleyStrategicView.DeploymentAllowed=null;
    chart=registration;return true;
   }
   // Preserve the Hwayang anchors before visiting either remote field.
   // A direct exchange between those fields cannot replace this snapshot.
   if(valleyMarks==null){
    valleyMarks=map.landmarks;valleyLimits=map.fieldBounds;
    riverTrees=world.transform.Find("Forest and riverbanks");
    restoredTrees=riverTrees&&riverTrees.gameObject.activeSelf;
    oldRoute=field;
   }
   if(summer&&!quarter){
    var o=new GameObject(ValleyBlock.English);
    o.SetActive(false);
    quarter=o.AddComponent<ValleyQuarter>();
    FieldStartup.Stamp("district");
    if(!quarter.Assemble()){Destroy(o);quarter=null;return false;}
    o.AddComponent<ValleyCourtSound>().Bind(this,quarter);
   }
   if(summit&&!fortress){
    var o=new GameObject(ValleyBlock.FortressName);
    o.SetActive(false);
    fortress=o.AddComponent<ValleyCitadel>();
    FieldStartup.Stamp("summit");
    if(!fortress.Assemble()){
     Debug.LogError("SUMMIT missing or invalid landscape");
     Destroy(o);fortress=null;return false;
    }
    world.GetComponent<ValleySummerAmbience>()?.BindRidge(o.transform);
   }
   var previousMarks=map.landmarks;
   var previousLimits=map.fieldBounds;
   if(visiting){
    if(summit)fortress.RestoreCourt();else quarter.RestoreCourt();
    var r=summit?fortress.Sheet.bounds:quarter.Sheet.bounds;
    var center=summit?fortress.transform.position:quarter.transform.position;
    var marks=new ValleyManifest.Landmark[valleyMarks.Length+2];
    Array.Copy(valleyMarks,marks,valleyMarks.Length);
    ValleyManifest.Landmark Anchor(string id,float x)=>new(){id=id,at=new[]{center.x+x,center.y,-center.z}};
    marks[^2]=summit?Anchor("ridgeWest",-100):Anchor("gameWest",-110);
    marks[^1]=summit?Anchor("ridgeEast",100):Anchor("gameEast",94);
    map.landmarks=marks;
    map.fieldBounds=new[]{center.x+r[0],center.x+r[1],-center.z-r[3],-center.z-r[2]};
   }
   else {map.landmarks=valleyMarks;map.fieldBounds=valleyLimits;}
   if(!registration.Register(map)){
    map.landmarks=previousMarks;map.fieldBounds=previousLimits;return false;
   }
   chart=registration;
   atEstate=summer;atFortress=summit;
   if(quarter)quarter.gameObject.SetActive(atEstate);
   if(fortress)fortress.gameObject.SetActive(atFortress);
   ShowHwayang(!visiting);
   if(riverTrees&&restoredTrees)riverTrees.gameObject.SetActive(!visiting);
   ValleyStrategicView.DeploymentAllowed=atFortress?ValleyBlock.Allows:atEstate?quarter.Allows:null;
   map.StrategicBounds=chart;
   Physics.SyncTransforms();
   SwitchField(chart);
   return true;
  }
  void SwitchField(ValleyStrategicLayout chart)
  {
   trailCount=0;
   bases.Clear();baseLabels.Clear();stations.Clear();postBase.Clear();bays.Clear();
   field=atEstate||atFortress?new FieldRoute {steps=atEstate?quarter.Flights():Array.Empty<float>(),bags=Array.Empty<float>(),posts=Array.Empty<float>()}:oldRoute;
   foreach(var p in chart.points)if(p.available)
   {
    int site=bases.Count;
    var origin=chart.World(p.pixel);
    bases.Add(origin);baseLabels.Add(p.id);
    int before=stations.Count;
    bool isHQ=p.id.EndsWith(" HQ",StringComparison.Ordinal);
    int count=atEstate||atFortress?(isHQ?48:24):24;
    for(int k=0;k<count;k++)
    {
     int ix=site*72+k*3;
     var guess=!atEstate&&!atFortress&&ix<field.posts.Length?FieldRoute.Point(field.posts,ix):
      origin+Quaternion.Euler(0,30*(k%12)+k/12*14,0)*Vector3.forward*(atEstate||atFortress?2.5f+3.45f*(k/12):k<12?5:10);
     if(!Physics.Raycast(guess+Vector3.up*75,Vector3.down,out var h,100,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
      ||h.normal.y<.84f||!StableFooting(h.point)||!chart.Contains(h.point)||world.Map.RiverAbove(h.point))continue;
     if(atFortress&&(!ValleyCitadel.Spawnable(h.point)||!h.collider.TryGetComponent<ValleySurface>(out var rock)||rock.bank!="terrain"))continue;
     if(atEstate&&(!h.collider.TryGetComponent<ValleySurface>(out var s)||
        s.bank is not ("asphalt" or "outdoorPath" or "terrain")||!ValleyQuarter.StreetSurface(h.point)))continue;
     if(Physics.CheckCapsule(h.point+Vector3.up*.42f,h.point+Vector3.up*1.7f,.39f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
     stations.Add(h.point);postBase.Add(site);
     if((isHQ||atEstate&&quarter.Allows(p.id,1)||atFortress&&p.vehicleLimit>0)&&(!atFortress||ValleyCitadel.Spawnable(h.point,true))&&!bays.Exists(b=>b.site==site&&(b.point-h.point).sqrMagnitude<10))
      bays.Add(new Bay{point=h.point,site=site});
    }
    Debug.Log($"POST {p.id} {stations.Count-before} usable, {bays.FindAll(b=>b.site==site).Count} berths");
   }
   SelectPatrolBase(null);
  }
 }
}
