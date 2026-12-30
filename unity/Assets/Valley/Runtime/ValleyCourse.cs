using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Random=UnityEngine.Random;

namespace ValleyCamcorder
{
 // Separate colliders for a strip of stonework, an enamel plate, a
 // rail or a seat. Their parent carries no contact of its own.
 internal sealed class ValleyBay : MonoBehaviour
 {
  public Mesh[] looseParts;
  public bool Furniture=>looseParts!=null;
  public string kind;
  public BoxCollider body;
  public float fatigue;
  public bool loose;
  public ValleyBay left,right,sign;
  public bool Stone=>kind=="course";
  internal ValleyBay owner;
  internal Action release;
  public bool Rail=>kind is "bar" or "end" or "trail";
  public bool Free=>owner?owner.Free:!body||!body.enabled;
 }

 internal sealed partial class ValleyMapInteractions
 {
  #pragma warning disable 0649
  [Serializable] sealed class BaySpec {
   public int id,sign;
   public int[] loose;
   public float[] at,size;
   public float yaw,lift;
   public string kind;
  }
  [Serializable] sealed class Ribbon {public int proxy;public int[] clear;public BaySpec[] parts;}
  [Serializable] sealed class CoursePlan {public Ribbon[] ribbons;public BaySpec[] debris;}
  #pragma warning restore 0649
  readonly Dictionary<string,List<Mesh>> rubbleParts=new();
  readonly List<ValleyBay> bays=new();
  Material courseFinish,roomFinish;
  readonly List<ValleyBay> settings=new(75);
  int retiredCount,retiredProxies,damageBursts;
  void FitCourse(ValleyManifest map)
  {
   var plans=Resources.Load<TextAsset>("FieldCourse/Roster");
   var data=Resources.Load<TextAsset>("FieldCourse/Retired");
   if(!plans||!data)return;
   var sheet=JsonUtility.FromJson<CoursePlan>(plans.text);
   var models=new Dictionary<int,Mesh>();
   foreach(var model in Resources.LoadAll<Mesh>("FieldCourse/Banks")){
    var split=model.name.Split('-');if(split.Length==3)models[int.Parse(split[1])]=model;
   }
   Material lettering=null;
   var filters=new Dictionary<string,MeshFilter>();
   foreach(var f in player.world.GetComponentsInChildren<MeshFilter>(true)){
    if(!f||!f.sharedMesh||f.GetComponentInParent<ValleyFixture>())continue;
    var name=f.sharedMesh.name;
    if(!name.StartsWith("ValleyMesh-",StringComparison.Ordinal))continue;
    if(name.EndsWith("-23",StringComparison.Ordinal)&&!lettering&&f.TryGetComponent<Renderer>(out var r))lettering=r.sharedMaterial;
    filters.TryAdd(name,f);
   }
   // Match the builder by contact centre and local size. On another bake
   // fail before deactivating anything if a dependency is missing.
   static Vector3Int Key(Vector3 p)=>Vector3Int.RoundToInt(p*100);
   var originals=new Dictionary<Vector3Int,BoxCollider>();
   foreach(var box in player.world.GetComponentsInChildren<BoxCollider>(true))
    if(box&&box.TryGetComponent<ValleySurface>(out var s)&&s.bank is ("indoorStone" or "outdoorWood")&&!s.stair&&
       !box.GetComponentInParent<ValleyFixture>())originals.TryAdd(Key(box.transform.TransformPoint(box.center)),box);
   if(player.world.TryGetComponent<ValleyPavingEdges>(out var paving))
    foreach(var seat in paving.Seated)originals[Key(seat.start)]=seat.box;
   var retire=new HashSet<BoxCollider>();
   foreach(var row in sheet.ribbons){
    foreach(int j in row.clear){
     var b=map.boxes[j];
     if(!originals.TryGetValue(Key(ValleyManifest.Point(b.at)),out var old)||
        (old.size-ValleyManifest.Size(b.size)).sqrMagnitude>.0004f){
      Debug.LogWarning($"Field course dependency {j} changed at {ValleyManifest.Point(b.at)} found={old?.name} size={old?.size}");return;
     }
     retire.Add(old);
    }
    foreach(var s in row.parts)if(!models.ContainsKey(s.id)||s.sign>=0&&(!lettering||!models.ContainsKey(s.sign))){Debug.LogWarning("Field course model missing");return;}
   }
   using var archive=new BinaryReader(new MemoryStream(data.bytes));
   var replacements=new List<(MeshFilter f,byte[] omit)>();
   for(;;){
    int i=archive.ReadInt32(),style=archive.ReadInt32(),n=archive.ReadInt32();
    if(i<0)break;
    string name=$"ValleyMesh-{i}-{style}";
    if(!filters.TryGetValue(name,out var f)||!f.sharedMesh.isReadable||f.sharedMesh.GetIndexCount(0)!=3*n){
     Debug.LogWarning($"Field course visual {name} changed");return;
    }
    replacements.Add((f,archive.ReadBytes((n+7)/8)));
   }
   // Bind complete rail strips before the proximity mask for old benches
   // runs. The original bench at proxy 718 touched the end cap of rail
   // 717. Removing those three faces broke the strip's nine-bay topology.
   // Only a batch verified against every rail contact has its own cut path.
   FitTrailRails(filters,originals.Values);
   var indices=new List<int>();
   foreach(var change in replacements){
    var f=change.f;
    if(separateRails.Contains(f))continue;
    var original=f.sharedMesh;
    original.GetTriangles(indices,0);
    int count=0;
    for(int i=0;i<indices.Count/3;i++){
     if((change.omit[i>>3]&(1<<(i&7)))!=0){retiredCount++;continue;}
     for(int j=0;j<3;j++)indices[count++]=indices[3*i+j];
    }
    var remain=Instantiate(original);
    remain.name=original.name;
    remain.SetTriangles(indices,0,count,0,true);
    if(count==0)f.GetComponent<MeshRenderer>().enabled=false;
    f.sharedMesh=remain;
    damagedTiles.Add(remain);
   }
   foreach(var old in retire){old.enabled=false;retiredProxies++;}
   FitDesks(filters,originals.Values);
   courseFinish=new Material(Shader.Find("Valley/Weathered Surface")){name="Fired clay and granite",enableInstancing=true};
   courseFinish.SetFloat("_Kind",98);
   courseFinish.SetFloat("_Smoothness",.126f);
   roomFinish=new Material(courseFinish){name="Timber and upholstery"};
   roomFinish.SetFloat("_Kind",100);
   var sections=Create("Restored masonry and deck fittings",Vector3.zero,player.world.transform);
   foreach(var row in sheet.ribbons){
    var reference=map.boxes[row.proxy];
    var at=ValleyManifest.Point(reference.at);
    // Paving may already have pulled the seat back 39 cm from the path.
    if(originals.TryGetValue(Key(at),out var seated)&&retire.Contains(seated))
     at=seated.transform.TransformPoint(seated.center);
    var root=Create("Course "+row.proxy,at,sections);
    root.rotation=ValleyManifest.Turn(reference.yaw);
    ValleyBay prev=null;
    var rails=new List<ValleyBay>();
    foreach(var s in row.parts){
     var t=Create(s.kind,root.position,root);
     t.SetLocalPositionAndRotation(ValleyQuarter.Point(s.at),Quaternion.Euler(0,s.yaw,0));
     t.gameObject.AddComponent<MeshFilter>().sharedMesh=models[s.id];
     t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=courseFinish;
     var piece=t.gameObject.AddComponent<ValleyBay>();
     piece.kind=s.kind;piece.body=t.gameObject.AddComponent<BoxCollider>();
     piece.body.size=ValleyQuarter.Point(s.size);
     piece.body.center=new Vector3(0,piece.body.size.y*.5f+s.lift,0);
     t.gameObject.AddComponent<ValleySurface>().bank=piece.Stone?"outdoorStone":"outdoorWood";
     if(piece.Rail)DeckRails(piece,models[s.id]);
     if(s.loose is {Length:>0}){
      piece.looseParts=Array.ConvertAll(s.loose,id=>models[id]);
      t.GetComponent<MeshRenderer>().sharedMaterial=roomFinish;
      settings.Add(piece);
      if(s.kind=="settee"){
       Shoe(piece,new(0,.541f,-.278f),new(s.size[0]-.13f,.512f,.161f));
       Shoe(piece,new(0,.101f,.416f),new(.95f,.199f,.191f));
       for(int i=-1;i<=1;i+=2)Shoe(piece,new((s.size[0]*.5f-.071f)*i,.393f,-.041f),new(.133f,.344f,.543f));
      }else if(s.kind=="treads"){
       piece.body.center=new(0,.206f,-.105f);
       Shoe(piece,new(0,.105f,.223f),new(.773f,.213f,.227f));
      }
     }
     if(prev&&piece.Stone&&prev.Stone){prev.right=piece;piece.left=prev;}
     if(piece.kind=="bar")rails.Add(piece);
     if(piece.kind=="backrest"){
      var back=t.gameObject.AddComponent<BoxCollider>();
      back.size=new Vector3(.098f,.414f,1.689f);
      back.center=new(.21f,.655f,0);
     }
     if(s.sign>=0){
      var face=Create("Enamel label",t.position,t);
      face.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
      face.gameObject.AddComponent<MeshFilter>().sharedMesh=models[s.sign];
      face.gameObject.AddComponent<MeshRenderer>().sharedMaterial=lettering;
      foreach(var rail in rails)if(Mathf.Abs(rail.transform.localPosition.z)<=rail.body.size.z*.5f+.711f)rail.sign=piece;
     }
     prev=piece;
     bays.Add(piece);
    }
   }
   foreach(var s in sheet.debris){
    if(!rubbleParts.TryGetValue(s.kind,out var group))rubbleParts[s.kind]=group=new();
    group.Add(models[s.id]);
   }
   LoadBreaks();
   ReserveShards(104);
   FitEaves(filters);
   foreach(var step in settings)foreach(var part in step.looseParts)shardDraw.TryAdd(part,new Rendering{poses=new Matrix4x4[shards.Length],indoor=true});
   if(Debug.isDebugBuild||FieldTrace.Timing)Debug.Log($"COURSES install bays={bays.Count} proxies={retiredProxies} faces={retiredCount}");
  }

  void DamageBay(ValleyBay bay,Vector3 hit,Vector3 push,float energy,bool ram)
  {
   if(!bay||bay.Free||energy<=0)return;
   if(bay.owner)bay=bay.owner;
   float strength=bay.Stone?2.1f:bay.kind=="sign"?.39f:bay.Rail?.67f:.85f;
   var near=NearbyDebris(hit);
   bool tile=bay.Stone&&bay.transform.InverseTransformPoint(hit).y>bay.body.center.y+bay.body.size.y*.5f-.23f;
   bay.fatigue+=energy*(tile?1.6f:1);
   if(!ram&&bay.fatigue<strength){
    Contact(hit,-push,push,bay.Stone?"rock":"wood",Mathf.Min(energy,.9f));
    if(near)Eject(tile?"clay":bay.Stone?"stone":"splinter",hit,push,.22f,.28f,2);
    if(tile)Cue("ceramic",hit,.29f);
    return;
   }
   var t=bay.transform;
   var foot=t.TransformPoint(bay.body.center-Vector3.up*(bay.body.size.y*.5f));
   var h=bay.body.size.y;
   if(bay.kind=="trail")foot=hit-t.up*(h*.5f);
   else if(bay.Rail){foot=t.position;h=1.12f;}
   bay.release?.Invoke();
   bay.body.enabled=false;
   bay.gameObject.SetActive(false);
   damageBursts++;
   if(bay.Furniture){TipSetting(bay,hit,push);return;}
   if(bay.Stone){
    Cue("structure-collapse",hit,.65f);
    if(near){
     var center=foot+t.up*(h*.44f);
     Eject("stone",center,push,1.12f,.44f,14,t.forward);
     Eject("clay",foot+t.up*(h-.056f),push,.94f,.54f,13,t.forward);
     Eject("plaster",center,push,.84f,.52f,8,t.forward);
     var dust=AtmosphereParticles(center,"Loess and ground clay",ParticleLook.Mist,false,.45f,1.53f,.13f,.37f,.62f,2.3f,.29f,new Color(.57f,.51f,.41f,.47f));
     dust.Emit(17);
     Cue("ceramic",foot+t.up*h,.58f);
    }
    // A full width breach for a bumper, with neither invisible shoulders
    // nor a cascade that deletes the remainder of the wall.
    if(ram){
     float along=t.InverseTransformPoint(hit).z;
     foreach(var edge in new[]{bay.left,bay.right})
      if(edge&&!edge.Free&&Mathf.Abs(t.InverseTransformPoint(edge.transform.position).z-along)<1.1f+edge.body.size.z*.5f)
       DamageBay(edge,edge.body.ClosestPoint(hit),push,4,false);
    }
   }else {
    bool sign=bay.kind=="sign";
    Cue(bay.Rail?"ArmorPing":"structure-collapse",hit,bay.Rail?.54f:.37f);
    if(near){
     Eject("splinter",foot+t.up*(h*.66f),push,.8f,.53f,sign?5:10,t.forward);
     Eject("bolt",foot+t.up*(h*.44f),push,.73f,.43f,4,t.forward);
     if(sign)Eject("plaque",foot+t.up*.36f,push,.98f,.51f,3,t.forward);
    }
    if(bay.sign&&!bay.sign.Free)DamageBay(bay.sign,bay.sign.body.bounds.center,push,2,false);
   }
  }
  void Shoe(ValleyBay bay,Vector3 center,Vector3 size){
   var box=bay.gameObject.AddComponent<BoxCollider>();box.center=center;box.size=size;
  }

  // Push each large broken component from its own hinge or pedestal.
  // These are cosmetic, so a player or a vehicle never gets pinned in the
  // opening by a secondary physics body. They share the swept chip pool.
  void TipSetting(ValleyBay bay,Vector3 hit,Vector3 push){
   var t=bay.transform;
   if(shards==null||!NearbyDebris(hit)||bay.looseParts==null)return;
   var force=Vector3.ProjectOnPlane(push,Vector3.up).normalized;
   bool seating=bay.kind=="settee";
   foreach(var mesh in bay.looseParts){
    // The two metre settee base is one welded export, not a loose
    // cushion. Its frame breaks into the wood and fixings below.
    if(seating&&mesh.bounds.size.sqrMagnitude>1.25f*1.25f)continue;
    if(bay.kind=="treads"&&mesh.bounds.size.y<.055f){
     // A stair board is almost eighty centimetres long. Shed the
     // damaged fibres at the tread, not a second intact flying step.
     Eject("splinter",t.TransformPoint(mesh.bounds.center),push,.46f,.28f,2,t.right);
     continue;
    }
    ref ChipState s=ref shards[chipWrite];chipWrite=(chipWrite+1)%shards.Length;
    s=default;
    s.shape=mesh;s.start=Time.time;s.expire=s.start+Random.Range(15,29);s.scale=1;
    s.offset=mesh.bounds.center;
    s.p=t.TransformPoint(s.offset);
    var delta=s.p-hit;
    s.rotation=t.rotation;
    s.full=true;
    Vector3 extent=mesh.bounds.extents;
    s.flatAxis=extent.z<extent.x&&extent.z<extent.y?Vector3.forward:extent.x<extent.y?Vector3.right:Vector3.up;
    s.radius=Mathf.Clamp(Vector3.Dot(extent,s.flatAxis),.018f,.28f);
    s.v=(force+delta.normalized*.57f)*Random.Range(.53f,1.7f)+Vector3.up*Random.Range(.53f,.87f);
    s.spin=Vector3.Cross(Vector3.up,s.v)*Random.Range(102,271)+Random.insideUnitSphere*88;
    // A heavy pad or tread drops off its support instead of being
    // launched like a small chip. Keep independent authored fittings.
    if(mesh.bounds.size.sqrMagnitude>.49f){s.v*=.42f;s.spin*=.43f;}
    coastTo=Mathf.Max(coastTo,s.expire);
   }
   Eject("splinter",hit,push,.871f,.3f,10,t.right);
   Eject("bolt",hit,push,.34f,.16f,3,t.right);
   if(bay.kind=="tealeaf"){
    Cue("ceramic",hit,.52f);Eject("plaster",hit,push,.28f,.09f,9,t.right);
   }
   Cue("wood-splinter",hit,.81f);
   Cue("structure-collapse",hit,seating?.34f:.21f);
  }
  void LostSetting(Vector3 at,Vector3 dir,bool bothSides){
   foreach(var b in settings){
    if(!b||b.Free)continue;
    var t=b.transform;
    var q=t.InverseTransformPoint(at);
    if(q.y<-.13f||q.y>2.69f)continue;
    if(Mathf.Abs(q.z)>(bothSides?1.12f:1.47f)||Mathf.Abs(q.x)>b.body.size.x*.5f+.72f)continue;
    DamageBay(b,b.body.ClosestPoint(at),dir,9,true);
   }
  }

  // A single bounded pool is shared across all structures, including the
  // clay bounce chain on steps. Debris never registers traffic obstacles.
  struct ChipState {
   public Mesh shape;
   public float expire,scale,radius,start;
   public int hops;
   public Vector3 p,v,spin;
   public Quaternion rotation;
   public bool ceramic,full;
   public Vector3 offset,flatAxis;
   public Collider bed;
   public float bedDue;
  }
  sealed class Rendering {
   public Matrix4x4[] poses;
   public bool indoor;
   public int n;
  }
  ChipState[] shards;
  readonly Dictionary<Mesh,Rendering> shardDraw=new();
  int chipWrite,clatterCount;
  float coastTo,clatterDue,woodDue;
  void ReserveShards(int n){
   shards=new ChipState[n];
   foreach(var bank in rubbleParts.Values)foreach(var mesh in bank)
    shardDraw[mesh]=new Rendering{poses=new Matrix4x4[n]};
  }
  // Exported pieces are in metres and are not interchangeable unit
  // meshes. Limit the entire size distribution for each physical blank,
  // rather than giving all large variants the same clipped length.
  static float ChipScale(string family,Vector3 dimensions,float nominal,float roll,float stock)
  {
   float limit=family switch {
    "bolt"=>.103f,"plaque"=>.145f,"splinter"=>.172f,
    "brick"=>.162f,"plaster"=>.146f,"stone"=>.32f,_=>float.PositiveInfinity
   };
   float diagonal=dimensions.magnitude;
   return diagonal>1e-6f?Mathf.Min(nominal,Mathf.Min(limit,stock)/(1.21f*diagonal))*roll:0;
  }
  void Eject(string family,Vector3 center,Vector3 push,float size,float width,int count,Vector3 along=default,
             float stock=float.PositiveInfinity)
  {
   if(shards==null||!rubbleParts.TryGetValue(family,out var bank))return;
   var dir=push.normalized;
   bool tile=family=="clay";
   var now=Time.time;
   int first=Random.Range(0,bank.Count);
   for(int i=0;i<count;i++){
    ref ChipState s=ref shards[chipWrite];
    chipWrite=(chipWrite+1)%shards.Length;
    s=default;s.shape=bank[(first+i)%bank.Count];
    s.ceramic=tile;
    s.start=now;
    var bounds=s.shape.bounds;
    s.scale=ChipScale(family,bounds.size,size,Random.Range(.54f,1.21f),stock);
    s.expire=now+Random.Range(16,28);
    coastTo=Mathf.Max(coastTo,s.expire);
    // Sweep around the true middle. The shortest veneers are less
    // than 5 mm thick, so a fixed 13 mm radius floats above the floor.
    s.offset=bounds.center;
    s.radius=Mathf.Clamp(s.scale*bounds.extents.y,.0008f,.12f);
    s.p=center+along*(width*Random.Range(-1f,1f))+Random.insideUnitSphere*(tile?.085f:.126f);
    s.v=dir*Random.Range(.35f,1.85f)+Random.onUnitSphere*Random.Range(.21f,tile?2.83f:2f);
    s.v.y=Mathf.Clamp(s.v.y+(tile?.75f:.46f),-.88f,3.4f);
    s.spin=Random.onUnitSphere*Random.Range(120,740);
    s.rotation=Random.rotation;
    s.hops=0;
   }
  }
  // A passing actor can intercept the sweep, but must not become a
  // permanent shelf for a splinter. Only re-query on that exceptional path.
  readonly RaycastHit[] chipFloor=new RaycastHit[8];
  bool ChipSweep(Vector3 at,Vector3 step,float range,out RaycastHit hit)
  {
   const QueryTriggerInteraction ignore=QueryTriggerInteraction.Ignore;
   if(!Physics.Raycast(at,step,out hit,range,Physics.DefaultRaycastLayers,ignore))return false;
   if(!hit.rigidbody&&hit.collider is not CharacterController)return true;
   int count=Physics.RaycastNonAlloc(at,step,chipFloor,range,Physics.DefaultRaycastLayers,ignore);
   float nearest=float.MaxValue;
   for(int k=0;k<count;k++){
    var candidate=chipFloor[k];
    if(candidate.rigidbody||candidate.collider is CharacterController||candidate.distance>=nearest)continue;
    nearest=candidate.distance;hit=candidate;
   }
   return nearest<float.MaxValue;
  }
  void TickCourse()
  {
   if(shards==null||Time.time>=coastTo||!courseFinish)return;
   var now=Time.time;
   float dt=Time.deltaTime;
   var listener=player.view.transform.position;
   for(int i=0;i<shards.Length;i++){
    ref ChipState s=ref shards[i];
    if(s.expire<=now||!s.shape)continue;
    if(s.hops==4&&now>=s.bedDue){
     // A later hit may have removed the very shelf or rail under a
     // resting piece. Wake it or retire old debris on the next sweep.
     if(!s.bed||!s.bed.enabled||!s.bed.gameObject.activeInHierarchy){s.hops=0;s.bed=null;}
     s.bedDue=now+.19f;
    }
    if(dt>0&&s.hops<4){
     // Swept contacts prevent a small chip from crossing a floor in a
     // long frame. Only moving pieces need a ray.
     float life=now-s.start;
     if(life>3f){s.expire=now;continue;}
     var step=s.v*dt+Physics.gravity*(.5f*dt*dt);
     s.v+=Physics.gravity*dt;
     float travel=step.magnitude;
     if(travel>.0001f&&ChipSweep(s.p,step,travel+s.radius,out var contact)){
      var normal=contact.normal;
      float speed=Vector3.Dot(-s.v,normal);
      s.p=contact.point+normal*(s.radius+.002f);
      bool ground=normal.y>.36f;
      bool skitter=s.ceramic&&normal.y>.6f&&normal.y<.9993f;
      s.v=Vector3.Reflect(s.v,normal)*(s.ceramic?.49f:.312f);
      if(skitter)s.v=Vector3.ProjectOnPlane(s.v,normal)+.14f*normal+.47f*Vector3.ProjectOnPlane(Vector3.down,normal).normalized;
      if(ground)s.hops++;
      s.spin*=.55f;
      if(ground&&(s.hops>=4||s.v.sqrMagnitude<.18f)){
       s.hops=4;s.bed=contact.collider;s.bedDue=now+.07f+.011f*(i%11);
       var up=s.full?s.rotation*s.flatAxis:s.rotation*Vector3.up;
       if(s.full&&Vector3.Dot(up,normal)<0)up=-up;
       s.rotation=Quaternion.FromToRotation(up,normal)*s.rotation;
       if(!s.full)s.p=contact.point+normal*(s.radius+.0004f);
       if(s.full&&speed>.48f&&now>woodDue){
        woodDue=now+.083f;
        Cue("floor-land",contact.point,Mathf.Clamp(.135f*speed,.07f,.53f));
       }
      }
      if(s.ceramic&&speed>.65f&&now>=clatterDue&&(s.p-listener).sqrMagnitude<32*32){
       clatterDue=now+Random.Range(.078f,.15f);
       Cue("ceramic",contact.point,Mathf.Clamp(.085f*speed,.09f,.39f));
       clatterCount++;
      }
     }else s.p+=step;
     if(s.hops<4)s.rotation=Quaternion.Euler(s.spin*dt)*s.rotation;
    }
    if((s.p-listener).sqrMagnitude>78*78)continue;
    var draw=shardDraw[s.shape];
    float scale=s.scale*Mathf.SmoothStep(0,1,Mathf.Clamp01((s.expire-now)*.93f));
    draw.poses[draw.n++]=Matrix4x4.TRS(s.p-s.rotation*(s.offset*scale),s.rotation,Vector3.one*scale);
   }
   var furnish=new RenderParams(roomFinish){receiveShadows=true,shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On};
   var opt=new RenderParams(courseFinish){receiveShadows=true,shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On};
   foreach(var item in shardDraw){
    var r=item.Value;
    if(r.n==0)continue;
    Graphics.RenderMeshInstanced(r.indoor?furnish:opt,item.Key,0,r.poses,r.n);
    r.n=0;
   }
  }
 }
}
