using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
 internal sealed partial class ValleyMapInteractions
 {
  internal System.Collections.Generic.List<ValleyBay> TrailRails=>trailRails;
  internal int BreakVersions=>fractureVariants;
  internal int TrailFaces(){
   int faces=0;
   foreach(var f in separateRails)if(f&&f.sharedMesh)faces+=(int)f.sharedMesh.GetIndexCount(0)/3;
   return faces;
  }
  // A former wall, sill, rail, or counter may span several draw batches.
  // Query the still-live filters each time. Damaged tiles switch to copies.
  internal IEnumerable<MeshFilter> BreachDraws(Transform source){
   if(scenery!=null)foreach(var filter in scenery)yield return filter;
   foreach(var filter in separateRails)yield return filter;
   if(source)foreach(var filter in source.GetComponentsInChildren<MeshFilter>(true))yield return filter;
  }
  internal int DeskRemnants(ValleyBay bay){
   int active=0;
   foreach(var item in indexed)if(item&&item.kind is ("sill" or "door" or "glass")&&item.gameObject.activeInHierarchy){
    var p=bay.transform.InverseTransformPoint(item.transform.position);
    if(Mathf.Abs(p.z)>bay.body.size.z*.5f||Mathf.Abs(p.x)>.16f||p.y<-.6f||p.y>1.4f)continue;
    foreach(var r in item.GetComponentsInChildren<Renderer>())if(r.enabled)active++;
    foreach(var c in item.GetComponentsInChildren<Collider>())if(c.enabled&&!c.isTrigger)active++;
   }
   return active;
  }

  internal bool InspectSplinters(string key,float since,Vector3 mid,bool tapped)
  {
   int pieces=0,faces=0;
   float widest=0;
   if(shards!=null)foreach(var piece in shards){
    if(piece.start<since||piece.expire<=Time.time||!piece.shape||(piece.p-mid).sqrMagnitude>=16)continue;
    float d=piece.shape.bounds.size.magnitude*piece.scale;
    widest=Mathf.Max(widest,d);
    if(piece.shape.GetIndexCount(0)>36)faces++;
    pieces++;
   }
   bool ok=pieces>0&&faces==pieces&&widest>0&&widest<.19f;
   Debug.Log($"BREACH-SIZE {key} tap={tapped} chips={pieces} faceted={faces} diameterMm={widest*1000:F1} pass={ok}");
   return ok;
  }

  // Use the same radius, drag and live hit path as SendProbe. A reflected
  // round cannot pass by merely leaving the intended collider untouched.
  internal float ThroughGap(Vector3 centre,Vector3 normal)
  {
   var shot=new GameObject("Open rail review");
   shot.transform.position=centre-normal*.43f;
   var round=shot.AddComponent<ValleyToyCar>();
   round.enabled=false;
   round.Begin(player,normal*33,.0002f,false,.006f);
   round.SourceWeapon=9;
   for(int i=0;i<3;i++)if(!round.AdvanceShot(.010f))break;
   // Same interpolation as the instrumented projectile's display frame.
   round.SendMessage("LateUpdate");
   float travel=Vector3.Dot(shot.transform.position-centre,normal);
   float outgoing=Vector3.Dot(round.Velocity,normal);
   Destroy(shot);
   return outgoing>28?travel:-1;
  }
 }

 public sealed partial class ValleyTape
 {
  IEnumerator ReviewBreakage(string folder)
  {
   var scene=player.Facilities;
   var walker=player.GetComponent<CharacterController>();
   if(!walker||!scene){Debug.LogError("BREACH setup failed");Application.Quit(1);yield break;}
   player.rideTest=true;
   var snap=new WaitForEndOfFrame();
   int mask=player.interactionMask;
   const QueryTriggerInteraction ignore=QueryTriggerInteraction.Ignore;
   bool Floor(Vector3 at,out RaycastHit ground)=>
    Physics.Raycast(at+Vector3.up*.3f,Vector3.down,out ground,1.55f,mask,ignore)&&
    ground.normal.y>.84f&&!ground.collider.TryGetComponent<ValleyBay>(out _);
   bool Line(Vector3 target,Vector3 normal,out RaycastHit hit)=>
    Physics.Raycast(target-normal*.42f,normal,out hit,.84f,mask,ignore);
   void Save(string name)=>SaveIndexFrame(folder,"Breach-"+name,null);
   Physics.SyncTransforms();
   var trails=scene.TrailRails;
   bool urban=ValleyQuarter.Live;
   bool good=scene.BreakVersions==36;
   bool revisit=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--breach-return")>=0;
   var returnTo=new List<(string key,Vector3 feet,Vector3 aim,Vector3 mid,Vector3 normal,Transform root,int intact,float when)>();
   // Check five columns against a section through the original solid.
   // This is independent of collider state and reads the current index
   // buffer (not all vertices, which can include unused retired faces).
   int DrawHits(Transform source,Vector3 mid,Vector3 normal,bool counter)
   {
    var seen=new HashSet<MeshFilter>();
    int hits=0;
    var local=Quaternion.Inverse(Quaternion.LookRotation(normal,Vector3.up));
    foreach(var f in scene.BreachDraws(source)){
     if(!f||!f.gameObject.activeInHierarchy||!seen.Add(f)||!f.TryGetComponent<Renderer>(out var draw)||
        !draw.enabled||draw.forceRenderingOff||draw.bounds.SqrDistance(mid)>(counter?2.16f:.74f)||!f.sharedMesh)continue;
     var mesh=f.sharedMesh;
     if(!mesh.isReadable){
      Debug.LogError($"BREACH unreadable surface={mesh.name} at={mid:F2} (add --retain-static-meshes)");good=false;
      continue;
     }
     var points=mesh.vertices;var indices=mesh.triangles;
     var matrix=f.transform.localToWorldMatrix;
     for(int i=0;i<points.Length;i++)points[i]=local*(matrix.MultiplyPoint3x4(points[i])-mid);
     for(int i=-2;i<=2;i++){
      float x=.163f*i+.002f;
      hits+=ThroughFront(points,indices,new Vector3(x,.003f,0));
      if(counter){
       hits+=ThroughFront(points,indices,new Vector3(x,.526f,0));
       hits+=ThroughFront(points,indices,new Vector3(x,.966f,0));
      }
     }
    }
    return hits;
   }
   int original=scene.TrailFaces();
   int tested=0;
   ValleyBay walk=null;
   if(!urban)foreach(var rail in trails){
    var mid=rail.body.bounds.center;var n=rail.transform.right;
    var opening=mid+Vector3.up*.25f;
    if(!Line(mid,n,out var hit)||hit.collider!=rail.body)continue;
    if(Line(opening,n,out var top)&&top.collider.transform==rail.transform)continue;
    tested++;
    if(walk||rail.body.size.z<1.29f||Line(opening,n,out _))continue;
    if(!Floor(mid-n*1.33f,out var a)||!Floor(mid+n*.67f,out var b)||
       Mathf.Abs(a.point.y-b.point.y)>.12f||Mathf.Abs(mid.y-a.point.y-.40f)>.095f)continue;
    if(Physics.SphereCast(mid-n*1.23f,walker.radius,n,out var stop,1.68f,mask,ignore)&&stop.collider==rail.body)
     walk=rail;
   }
   if(!urban){
    Debug.Log($"BREACH spans={trails.Count} faces={original} live={tested} variants={scene.BreakVersions} walk={walk}");
    good&=walk&&trails.Count==385&&original==60060&&tested>=trails.Count*.93f;
   }
   int stages=0;
   IEnumerator Shoot(string key,BoxCollider beam,Vector3 axis,float gap,ValleyBay bay,ValleyYardItem fence,bool crossing)
   {
    var mid=beam.bounds.center;
    var gate=mid+Vector3.up*gap;
    bool Gone()=>fence?fence.Load>=fence.toughness:bay.Free;
    float Damage()=>fence?fence.Load:bay.owner?bay.owner.fatigue:bay.fatigue;
    if(!Floor(mid-axis*1.33f,out var near)){
     Debug.LogError($"BREACH {key} missing solid approach");good=false;yield break;
    }
    yield return ApproachCourse(near.point,gate);
    yield return snap;Save(key+"-0-intact");
    if(revisit){
     var root=fence?fence.transform:bay.owner?bay.owner.transform:bay.transform;
     returnTo.Add((key,near.point,gate,mid,axis,root,DrawHits(root,mid,axis,false),Time.time));
    }
    bool solid=Line(mid,axis,out var hit)&&hit.collider==beam;
    bool opening=!Line(gate,axis,out _);
    var ahead=scene.ThroughGap(gate,axis);
    bool untouched=Damage()==0;
    int shots=0;float first=0,burst=Time.time;
    int startCount=fence?ValleyQuarter.Site.movingPieces:0;
    int tapCount=startCount;
    bool firstIntact=false;
    while(solid&&!Gone()&&shots<16){
     burst=Time.time;
     scene.SendProbe(hit,axis);shots++;
     if(shots==1){
      first=Damage();
      firstIntact=!Gone()&&beam.enabled;
      if(fence)tapCount=ValleyQuarter.Site.movingPieces;
      else firstIntact&=scene.InspectSplinters(key,burst,mid,true);
     }
     if(!Gone())yield return null;
    }
    yield return new WaitForSeconds(.103f);yield return snap;Save(key+"-1-fracture");
    int chips=fence?ValleyQuarter.Site.movingPieces:scene.CourseDebris(burst,mid);
    bool clear=!Line(mid,axis,out _);
    bool pass=solid&&opening&&untouched&&ahead>.16f&&first>0&&Gone()&&clear&&chips>0;
    pass&=firstIntact;
    pass&=fence?ValleyQuarter.Site.InspectFittings(key,startCount,tapCount):scene.InspectSplinters(key,burst,mid,false);
    if(fence){
     foreach(var c in fence.solids)pass&=!c.enabled;
     pass&=!fence.GetComponent<MeshRenderer>().enabled;
    }
    if(crossing){
     var from=player.transform.position;
     var target=mid+axis*(walker.radius+.24f);
     int steps=0;
     while(walker.enabled&&steps++<37&&Vector3.Dot(target-player.transform.position,axis)>.005f){
      walker.Move(axis*.071f-Vector3.up*.036f);
      yield return null;
     }
     var to=player.transform.position;
     float width=fence?beam.size.x:beam.size.z;
     bool through=Vector3.Dot(to-mid,axis)>walker.radius+.043f&&Mathf.Abs(to.y-from.y)<.34f&&
      Mathf.Abs(Vector3.Dot(to-mid,Vector3.Cross(axis,Vector3.up)))+walker.radius<width*.5f;
     Debug.Log($"BREACH walk from={from:F3} to={to:F3} radius={walker.radius:F3} steps={steps} pass={through}");
     pass&=through;
    }
    yield return new WaitForSeconds(.32f);yield return snap;Save(key+"-2-clear");
    Debug.Log($"BREACH {key} gap={opening} behind={ahead:F3} clean={untouched} contact={solid} first={first:F3} shots={shots} clear={clear} pieces={chips} pass={pass}");
    stages++;good&=pass;
   }
   if(!urban){
    if(walk)yield return Shoot("Trail",walk.body,walk.transform.right,.25f,walk,null,true);
    int cut=original-scene.TrailFaces();
    Debug.Log($"BREACH removed={cut} expected=156");
    good&=cut==156;
    var deck=scene.BreachAreas.Find(b=>b.kind=="bar"&&b.transform.parent.name=="Course 76"&&
     Mathf.Abs(b.transform.localPosition.z+3.1f)<.08f);
    if(deck)yield return Shoot("Deck",deck.body,deck.transform.right,.29f,deck,null,false);
    else good=false;
   }else{
    // Resolve a walkable crossing from the live estate. New building
    // layouts can put benches, planters or walls beside a different span.
    // Reject those approaches before breaking anything. Inspect every link.
    bool StandClear(Vector3 feet){
     float r=walker.radius;
     return !Physics.CheckCapsule(feet+Vector3.up*(r+.042f),
      feet+Vector3.up*(Mathf.Max(2*r,walker.height)-r+.042f),r,mask,ignore);
    }
    int fences=0,linked=0,apertures=0,hittable=0;
    ValleyYardItem choice=null;
    Vector3 through=default;
    foreach(var item in ValleyQuarter.Site.fittings){
     if(!item||item.kind!="Fence")continue;
     fences++;
     bool whole=item.solids.Count==24;
     foreach(var section in item.solids)
      whole&=section&&section.enabled&&!section.isTrigger&&section.TryGetComponent<ValleyYardContact>(out var contact)&&contact.item==item;
     if(!whole)continue;
     linked++;
     var bar=item.solids[0];var normal=bar.transform.forward;var mid=bar.bounds.center;
     if(Line(mid-Vector3.up*.31f,normal,out _))continue;
     apertures++;
     if(!Line(mid,normal,out var stem)||stem.collider!=bar)continue;
     hittable++;
     if(choice)continue;
     for(int sign=1;sign>=-1;sign-=2){
      var n=normal*sign;
      if(!Floor(mid-n*1.33f,out var from)||!Floor(mid+n*.67f,out var to)||
         Mathf.Abs(from.point.y-to.point.y)>.14f||Mathf.Abs(mid.y-from.point.y-.841f)>.18f||
         !StandClear(from.point)||!StandClear(to.point))continue;
      choice=item;through=n;break;
     }
    }
    Debug.Log($"BREACH courtCount={fences} linked24={linked} open={apertures} solid={hittable} choice={choice?.name} axis={through:F2}");
    good&=fences>0&&fences==linked&&choice;
    if(choice){
     int revision=ValleyQuarter.Site.AccessRevision;
     yield return Shoot("Court",choice.solids[0],through,-.31f,null,choice,true);
     good&=ValleyQuarter.Site.AccessRevision>revision;
    }
   }
   int count=0;
   if(!urban)foreach(var desk in scene.receptionDesks){
    count++;
    var t=desk.transform;
    var axis=t.right;var mid=desk.body.bounds.center;
    var ledge=mid+Vector3.up*.525f;
    if(!Floor(mid-axis*1.33f,out var stand)){Debug.LogError($"BREACH desk {count} missing floor");good=false;continue;}
    yield return ApproachCourse(stand.point,ledge);
    yield return snap;Save($"Desk{count}-0-intact");
    if(revisit)returnTo.Add(($"Desk{count}",stand.point,ledge,mid,axis,t,DrawHits(t,mid,axis,true),Time.time));
    bool baseHit=Line(mid,axis,out var lower)&&lower.collider==desk.body;
    bool shelfHit=Line(ledge,axis,out var upper)&&upper.collider.gameObject==desk.gameObject&&upper.collider!=desk.body;
    int shots=0,faces=0,glassBefore=scene.PaneChipCount;
    foreach(var f in desk.GetComponentsInChildren<MeshFilter>())faces+=(int)f.sharedMesh.GetIndexCount(0)/3;
    float burst=Time.time;
    while(baseHit&&shelfHit&&!desk.Free&&shots<14){
     burst=Time.time;
     scene.SendProbe((shots++&1)==0?upper:lower,axis);
     if(!desk.Free)yield return null;
    }
    yield return new WaitForSeconds(.11f);yield return snap;Save($"Desk{count}-1-fracture");
    int chips=scene.CourseDebris(burst,mid);
    bool sized=scene.InspectSplinters($"Desk{count}",burst,mid,false);
    yield return new WaitForSeconds(.76f);yield return snap;Save($"Desk{count}-2-clear");
    bool clear=!Line(mid,axis,out _)&&!Line(ledge,axis,out _)&&!Line(mid+Vector3.up*.98f,axis,out _);
    bool floor=Floor(mid,out var ground)&&Mathf.Abs(ground.point.y-stand.point.y)<.14f;
    bool hidden=scene.DeskRemnants(desk)==0;
    foreach(var view in desk.GetComponentsInChildren<Renderer>(true))hidden&=!view.enabled||!view.gameObject.activeInHierarchy;
    int bursts=scene.PaneChipCount-glassBefore;
    bool glass=bursts>0&&scene.PaneVaried;
    bool pass=baseHit&&shelfHit&&desk.Free&&clear&&floor&&hidden&&faces>=580&&chips>0&&(!revisit||glass);
    pass&=sized;
    Debug.Log($"BREACH desk={count} faces={faces} base={baseHit} ledge={shelfHit} shots={shots} pieces={chips} panes={bursts} varied={glass} clear={clear} hidden={hidden} floor={floor} pass={pass}");
    good&=pass;
   }
   if(revisit){
    foreach(var check in returnTo){
     yield return ApproachCourse(check.feet,check.aim);
     while(Time.time-check.when<2.2f)yield return null;
     yield return snap;Save(check.key+"-3-return");
     bool desk=check.key.StartsWith("Desk",System.StringComparison.Ordinal);
     int left=DrawHits(check.root,check.mid,check.normal,desk);
     int obstructed=0;
     for(int k=-2;k<=2;k++){
      var p=check.mid+Vector3.Cross(Vector3.up,check.normal).normalized*(k*.163f+.002f);
      if(Line(p,check.normal,out _))obstructed++;
      if(desk&&(Line(p+Vector3.up*.526f,check.normal,out _)||Line(p+Vector3.up*.966f,check.normal,out _)))obstructed++;
     }
     bool gone=check.intact>0&&left==0&&obstructed==0;
     Debug.Log($"BREACH-RETURN {check.key} age={Time.time-check.when:F2} rays={(desk?15:5)} rendered={check.intact}->{left} blocked={obstructed} pass={gone}");
     good&=gone;
    }
   }
   good&=urban?stages==1:count==3&&stages==2;
   Debug.Log($"BREACH rails={stages} quarter={ValleyQuarter.Live} counters={count} pass={good}");
   Application.Quit(good?0:1);
  }
 }
}
