using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
 public sealed partial class ValleyTape
 {
  // The only driver is the normal player input loop. Staging places a
  // vehicle once per course. Nothing sets its throttle response, velocity,
  // pose, collision flags, damage or recovery once it has spawned.
  sealed class LookoutLane
  {
   internal int deck,hull;
   internal Vector3 datum,axis,heading,spawn;
   internal ValleyBay fixture,rail;
   internal Vector3 fixturePoint,railPoint;
   internal Collider[] supports;
   internal Vector3[] marks;
   internal bool coast,tyres,crawl;
   internal bool stairs=>deck==0;
   internal bool ledge=>deck==1314;
   internal string Label=>stairs?"Stairs-T"+hull:$"{deck}-{(tyres?"W":"T")}{hull}"+(coast?"-Coast":crawl?"-Tap":"");
   internal float Station(Vector3 at)=>Vector3.Dot(at-datum,axis);
   internal bool pass;
  }

  bool LookoutGround(Vector3 at,out Vector3 floor){
   floor=at;
   if(!Physics.Raycast(at+Vector3.up*.4f,Vector3.down,out var h,1.1f,player.interactionMask,QueryTriggerInteraction.Ignore)||
      h.normal.y<.8f||h.collider.TryGetComponent<ValleyBay>(out _))return false;
   floor=h.point;
   return true;
  }

  // Verify the actual floor/step solids at the start and the end. A thin
  // walkable board or tread must stay in place after the bumper passes.
  int LookoutSupports(LookoutLane lane,bool first){
   int intact=0;
   for(int i=0;i<lane.marks.Length;i++){
    if(!Physics.Raycast(lane.marks[i]+Vector3.up*.065f,Vector3.down,out var h,.13f,
       player.interactionMask,QueryTriggerInteraction.Ignore)||h.normal.y<.9f||
       h.collider is not BoxCollider box||!box.TryGetComponent<ValleySurface>(out var tag)||
       (!tag.stair&&tag.bank!="outdoorWood")||ValleyMapInteractions.Breachable(box,player.world))continue;
    if(first)lane.supports[i]=box;
    if(lane.supports[i]==box)intact++;
   }
   return intact;
  }

  bool LocateLookout(LookoutLane lane){
   Vector3 approach;
   if(lane.stairs){
    var route=player.field;
    if(route?.steps==null||route.steps.Length<54)return false;
    lane.datum=route.Tread(0);
    lane.axis=lane.heading=Vector3.ProjectOnPlane(route.Tread(17)-lane.datum,Vector3.up).normalized;
    approach=lane.datum-lane.axis*1.39f;
    lane.marks=new Vector3[18];
    for(int i=0;i<18;i++)lane.marks[i]=route.Tread(i);
   }else{
    var sites=player.Facilities.BreachAreas.FindAll(b=>b&&b.transform.parent.name=="Course "+lane.deck);
    var sign=sites.Find(b=>b.kind=="sign");
    var seat=sites.Find(b=>b.kind=="seat");
    if(!sign||!seat)return false;
    var t=sign.transform.parent;
    lane.datum=t.position;lane.axis=t.right;
    // 76 approaches a plain rail at 14 degrees. 1042 has a low bench
    // before the facing rail. 1314 begins at rest
    // just short of the board and tests reverse at the steep deck edge.
    // Use fresh segments, never restore or reposition a prior target.
    // 76's opposite bench faces a seam between two intact rails.
    var mark=lane.crawl?t.TransformPoint(1.162f,0,-1.528f):
      lane.coast?lane.tyres?t.TransformPoint(1.162f,0,1.488f):seat.transform.position:
      lane.deck==1042?seat.transform.position:lane.ledge?sign.transform.position:t.TransformPoint(1.162f,0,-3.10f);
    float closest=float.PositiveInfinity;
    foreach(var bay in sites)if(bay.kind=="bar"){
     float gap=Mathf.Abs(Vector3.Dot(bay.transform.position-mark,t.forward));
     if(gap<closest){closest=gap;lane.rail=bay;}
    }
    if(!lane.rail||lane.rail.Free||closest>lane.rail.body.size.z*.5f)return false;
    lane.fixture=lane.crawl?lane.rail:lane.coast?lane.tyres?lane.rail:seat:lane.deck==1042?seat:lane.ledge?sign:lane.rail;
    if(lane.fixture.Free)return false;
    lane.fixturePoint=lane.fixture.body.bounds.center;lane.railPoint=lane.rail.body.bounds.center;
    lane.heading=lane.deck==76&&!lane.coast?Quaternion.AngleAxis(-14,Vector3.up)*lane.axis:lane.axis;
    float x0=lane.ledge?-.17f:-3.25f;
    var aim=lane.deck==76&&!lane.coast?lane.railPoint:mark;
    approach=aim+lane.heading*((x0-lane.Station(aim))/Vector3.Dot(lane.heading,lane.axis));
    approach.y=t.position.y+.058f;
    float along=Vector3.Dot(mark-t.position,t.forward);
    lane.marks=new[]{t.TransformPoint(.59f,.058f,along)};
   }
   lane.supports=new Collider[lane.marks.Length];
   if(!LookoutGround(approach,out lane.spawn))return false;
   int anchors=LookoutSupports(lane,true);
   Debug.Log($"LOOKOUT route={lane.Label} start={lane.spawn:F3} axis={lane.heading:F3} fixture={lane.fixture?.kind} rail={lane.railPoint:F3} anchors={anchors}/{lane.marks.Length}");
   return anchors==lane.marks.Length;
  }

  // Observe the existing front suspension samples. A natural drop beyond
  // the 0.69 m tracked step + 0.41 m droop must not count as a fence snag.
  static float LookoutDrop(ValleyHouseArmor car,float ahead){
   float worst=0;
   for(int sign=-1;sign<=1;sign+=2){
    var probe=car.transform.TransformPoint(sign*.806f,0,1.38f)+car.transform.forward*ahead;
    if(!car.Floor(probe,out var floor))return float.PositiveInfinity;
    worst=Mathf.Max(worst,probe.y-floor.y);
   }
   return worst;
  }

  static bool LookoutOnDeck(LookoutLane lane,ValleyHouseArmor car){
   if(lane.stairs)return car.FlightSurface(car.transform.position,out _);
   for(int sign=-1;sign<=1;sign+=2){
    var p=car.transform.TransformPoint(sign*.806f,0,1.38f);
    if(!lane.supports[0].Raycast(new Ray(p+Vector3.up*.28f,Vector3.down),out var h,.56f)||
       Mathf.Abs(h.point.y-p.y)>.20f)return false;
   }
   return true;
  }

  // A separate fixed lens shows the actual leading corner and the floor
  // beyond it. The player camera remains attached to its normal chase rig.
  void LookoutFrame(Camera observer,string folder,LookoutLane lane,ValleyHouseArmor car,string label){
   if(!observer)return;
   var pivot=car.transform.position+lane.heading*.66f+Vector3.up*.64f;
   var side=Vector3.Cross(Vector3.up,lane.heading);
   var eye=pivot+side*(lane.deck==1042?-3.45f:3.45f)+Vector3.up*2.03f+lane.heading*.68f;
   if(lane.stairs)observer.transform.SetPositionAndRotation(player.view.transform.position,player.view.transform.rotation);
   else observer.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(pivot-eye));
   observer.Render();
   SaveIndexFrame(folder,"Lookout-"+lane.Label+"-"+label,observer.targetTexture);
  }

  IEnumerator DriveLookout(LookoutLane lane,Camera observer,StreamWriter table,string folder){
   var car=player.Car;
   var frame=new WaitForEndOfFrame();
   for(int f=0;f<180&&car&&player.Car==car&&!car.Ready;f++)yield return null;
   bool Driving()=>car&&player.Car==car&&car.Human&&car.Ready&&car.Tracked!=lane.tyres&&!car.ReviewDrive&&!car.Flooded;
   var proof=new ValleyHouseArmor.TreadScan();
   if(car)car.driveScan=proof;
   if(!Driving()||Vector3.Distance(car.transform.position,lane.spawn)>.08f||
      !lane.stairs&&(lane.fixture.Free||lane.rail.Free)){
    Debug.LogError($"LOOKOUT {lane.Label} driver or initial obstacles unavailable pass=False");yield break;
   }
   yield return frame;
   LookoutFrame(observer,folder,lane,car,"0-Ready");
   int ticks=0,stops=0,reverseStops=0,edgeStops=0,supported=0,onGrade=0;
   int firstEvent=-1,railEvent=-1,reverseTick=-1,backTick=-1,chips=0;
   float minRetention=1,touchSpeed=0,maxRise=0,sideError=0,worstStep=0,drop=0;
   float peak=lane.Station(lane.spawn),backFrom=peak;
   float reverseLimit=lane.stairs?-1.20f:-2.12f;
   bool reverse=false,finished=false,photoRise=false,physical=true;
   var lateral=Vector3.Cross(Vector3.up,lane.heading);
   // Arrival at the far edge is intentionally different from a jam under
   // power. Nose over a real drop only on 1314, then ask for S from rest.
   float railGoal=lane.deck==76?.015f:.080f;
   float crest=lane.stairs?lane.Station(lane.marks[17]):0;
   while(Driving()&&ticks<450){
    var prior=car.transform.position;
    float x=lane.Station(prior),speed=car.Speed;
    bool hit=lane.stairs||lane.fixture.Free,broken=lane.stairs||lane.rail.Free;
    // The game has digital keys. Feather W with neutral frames, and
    // hold it as the front corner reaches the obstacle. Never inject a
    // fractional velocity, invoke the ram or remove a collider here.
    int key;
    if(reverse)key=x<=reverseLimit?0:-1;
    else if(lane.stairs)key=speed<2.20f?1:0;
    else if(lane.crawl&&!hit)key=speed<.21f?1:0;
    else if(lane.ledge)key=1;
    else{
     float nose=car.SizeFactor*(1.85f*Vector3.Dot(lane.heading,lane.axis)+.925f*Mathf.Abs(Vector3.Dot(lateral,lane.axis)));
     var next=hit?lane.rail:lane.fixture;
     float station=lane.Station(hit?lane.railPoint:lane.fixturePoint)-next.body.size.x*.5f;
     key=speed<1.50f||x+nose>=station-.16f?1:0;
     if(lane.coast&&!hit){
      // Release W with the nose still 12 cm away, then leave it
      // untouched. Only the built-up momentum can release this target.
      key=x+nose>=station-.12f?0:speed<1.95f?1:0;
     }
    }
    player.rideControls=new ValleyPlayer.Controls{move=new Vector2(0,key)};
    yield return null;
    ticks++;
    if(!Driving())break;
    var at=car.transform.position;
    float nextX=lane.Station(at),v=car.Speed;
    float dx=Vector3.Dot(at-prior,lane.heading);
    float side=Vector3.Dot(at-lane.spawn,lateral);
    float dt=Mathf.Min(.045f,Time.deltaTime);
    float predicted=key==0?Mathf.Max(0,speed-5*dt):Mathf.Min(lane.tyres?13f:car.fastHull?8f:6f,speed+7*dt);
    bool impact=!hit&&lane.fixture.Free,rail=!broken&&lane.rail.Free;
    bool support=LookoutOnDeck(lane,car);
    if(support&&!reverse)supported++;
    if(lane.stairs&&!reverse&&support&&nextX>0&&nextX<crest)onGrade++;
    peak=Mathf.Max(peak,nextX);
    maxRise=Mathf.Max(maxRise,at.y-lane.spawn.y);
    sideError=Mathf.Max(sideError,Mathf.Abs(side));
    worstStep=Mathf.Max(worstStep,Mathf.Abs(at.y-prior.y));
    string snapshot=null;
    if(impact||rail){
     if(impact){firstEvent=ticks;touchSpeed=v;}
     if(rail)railEvent=ticks;
     // Sample only live chips from this site and this frame, not the
     // global pool left by a different test.
     var bay=impact?lane.fixture:lane.rail;
     int fresh=player.Facilities.CourseDebris(Time.time,impact?lane.fixturePoint:lane.railPoint);
     chips+=fresh;
     float fraction=v/Mathf.Max(.001f,predicted);
     minRetention=Mathf.Min(minRetention,fraction);
     bool powered=lane.coast&&impact?key==0&&proof.coast>0:lane.crawl&&impact?v<.5f:key==1;
     powered&=!reverse&&v>.01f&&dx>.0001f&&fresh>0&&bay.fatigue>0&&proof.frame==Time.frameCount;
     physical&=powered;
     Debug.Log($"LOOKOUT hit {lane.Label} tick={ticks} part={bay.kind} rail={rail} gas={key} speed={speed:F3}->{v:F3} keep={fraction:F3} movement={dx:F3} x={nextX:F3} debris={fresh} powered={powered}");
     snapshot=impact?"1-"+bay.kind:"2-bar";
    }
    if(!reverse&&lane.stairs&&!photoRise&&nextX>crest*.45f){snapshot="1-Grade";photoRise=true;}
    bool held=(key==1||lane.coast&&!hit&&predicted>.035f)&&v<=.001f&&dx<=.0005f;
    bool edge=false;
    if(held&&lane.ledge&&lane.fixture.Free&&lane.rail.Free&&nextX>.20f){
     drop=LookoutDrop(car,Mathf.Max(.015f,predicted*dt));
     edge=drop>1.10f;
    }
    if(edge)edgeStops++;
    else if(held)stops++;
    if(key<0&&speed<=0&&dx>=-.0005f)reverseStops++;
    if(reverse&&backTick<0&&dx<-.001f)backTick=ticks;
    if(!float.IsFinite(nextX+v+dx+side)||Mathf.Abs(dx)>Mathf.Abs(v)*dt+.025f)physical=false;
    table.WriteLine(System.FormattableString.Invariant($"{lane.Label},{ticks},{Time.frameCount},{(reverse?1:0)},{key},{dt:F4},{speed:F4},{v:F4},{dx:F4},{nextX:F4},{side:F4},{at.x:F4},{at.y:F4},{at.z:F4},{(impact?1:0)},{(rail?1:0)},{(support?1:0)},{(held?1:0)},{(edge?1:0)},{drop:F3}"));
    if(!reverse){
     bool turn=lane.stairs?nextX>=crest:lane.ledge?edgeStops>=5||nextX>.56f:nextX>=railGoal;
     // Still measure recovery after a failure. It never cancels a stall.
     if(turn||stops>=8||ticks>=245){
      reverse=true;reverseTick=ticks;backFrom=nextX;
      snapshot=lane.stairs?"2-Crest":edge?"3-Edge":stops>0?"3-Snag":"3-Nose";
     }
    }else{
     if(key==0&&nextX<=reverseLimit&&Mathf.Abs(v)<.01f){finished=true;break;}
     if(reverseStops>=12||sideError>1)break;
    }
    if(snapshot!=null&&observer){yield return frame;LookoutFrame(observer,folder,lane,car,snapshot);}
   }
   player.rideControls=default;
   yield return frame;
   if(!car){Debug.LogError($"LOOKOUT {lane.Label} lost driver pass=False");yield break;}
   LookoutFrame(observer,folder,lane,car,finished?"4-Returned":"4-Blocked");
   int anchors=LookoutSupports(lane,false);
   float final=lane.Station(car.transform.position),retreat=peak-final;
   bool cleared=lane.stairs?peak>=crest&&maxRise>2.45f&&onGrade>8:
     firstEvent>=0&&railEvent>=firstEvent&&lane.fixture.Free&&lane.rail.Free&&
     !lane.fixture.gameObject.activeInHierarchy&&!lane.rail.gameObject.activeInHierarchy&&
     minRetention>.998f&&chips>0&&peak>.115f&&(!lane.ledge||edgeStops>=5&&touchSpeed<1.8f);
   bool backed=finished&&reverseTick>0&&backTick>reverseTick&&retreat>1.8f&&
     reverseStops==0&&final<=reverseLimit&&Mathf.Abs(car.transform.position.y-lane.spawn.y)<.32f;
   bool distinct=lane.stairs?proof.hits==0:proof.freed>0&&proof.stalls==0&&
     (!lane.coast||proof.coast>0)&&(!lane.crawl||touchSpeed<.50f);
   Debug.Log($"LOOKOUT CLASS {lane.Label} hits={proof.hits} opened={proof.freed} coasting={proof.coast} stoppedOnHit={proof.stalls} touch={proof.entry:F3} point={proof.at:F3} lowStone={proof.rollOns} pass={distinct}");
   lane.pass=Driving()&&physical&&cleared&&distinct&&backed&&stops==0&&supported>1&&
     anchors==lane.marks.Length&&sideError<.32f&&worstStep<.45f;
   Debug.Log($"LOOKOUT {lane.Label} ticks={ticks} hit={firstEvent} rail={railEvent} touch={touchSpeed:F3} keep={minRetention:F3} stopped={stops} edge={edgeStops} drop={drop:F3} supported={supported} anchors={anchors}/{lane.marks.Length} peakX={peak:F3} rise={maxRise:F3} grade={onGrade} side={sideError:F3} step={worstStep:F3} reverseAt={backFrom:F3} returnTick={backTick} retreat={retreat:F3} end={final:F3} reverseStops={reverseStops} physical={physical} cleared={cleared} backed={backed} pass={lane.pass}");
   table.Flush();
  }

  IEnumerator ReviewLookoutDrive(string folder){
   var avatar=player.GetComponent<ValleyYunmi>();
   if(!avatar||player.Car||player.Bicycle||!player.rideTest||player.Facilities.ReplacedBays==0){
    Debug.LogError("LOOKOUT ground driver or fixtures unavailable pass=False");
    Application.Quit(1);yield break;
   }
   var lanes=new[]{
    new LookoutLane{deck=76,hull=3},
    new LookoutLane{deck=1042,hull=1},
    new LookoutLane{deck=1314,hull=2},
    new LookoutLane{deck=0,hull=1}
   };
   if(BattleRules.Has("--drive-obstacles")){
    System.Array.Resize(ref lanes,7);
    lanes[4]=new LookoutLane{deck=76,hull=1,coast=true};
    lanes[5]=new LookoutLane{deck=1042,hull=3,coast=true,tyres=true};
    lanes[6]=new LookoutLane{deck=1314,hull=2,crawl=true};
   }
   Camera observer=null;
   RenderTexture target=null;
   float oldDelta=Time.captureDeltaTime;
   bool chase=avatar.ThirdPerson;
   int passed=0;
   bool granite=BattleRules.Has("--drive-granite");
   bool under=BattleRules.Has("--drive-underpass");
   if(under&&!granite&&!BattleRules.Has("--drive-obstacles"))lanes=System.Array.Empty<LookoutLane>();
   try{
    Time.captureDeltaTime=1f/(BattleRules.Has("--lookout-60")?60:30);
    avatar.ThirdPerson=true;
    if(!BattleRules.Has("--lookout-quiet")){
     observer=new GameObject("Lookout impact observer").AddComponent<Camera>();
     observer.enabled=false;observer.CopyFrom(player.view);observer.enabled=false;
     observer.rect=new Rect(0,0,1,1);observer.fieldOfView=54;observer.nearClipPlane=.035f;
     observer.targetTexture=target=RenderTexture.GetTemporary(1024,768,24);
     observer.ResetWorldToCameraMatrix();observer.ResetProjectionMatrix();observer.ResetCullingMatrix();
    }
    using var table=new StreamWriter(Path.Combine(folder,"LookoutDrive.csv"),false);
    table.WriteLine("route,tick,frame,reverse,key,dt,beforeSpeed,afterSpeed,advance,station,lateral,x,y,z,fixtureReleased,railReleased,supported,poweredStop,ledgeStop,drop");
    if(under)yield return PassBelowDeck(observer,folder);
    foreach(var lane in lanes){
     if(!LocateLookout(lane)){
      Debug.LogError($"LOOKOUT {lane.Label} missing route, fixture or ground pass=False");continue;
     }
     var side=Vector3.Cross(Vector3.up,lane.heading);
     if(!LookoutGround(lane.spawn-side*1.00f-lane.heading*.33f,out var foot)){
      Debug.LogError($"LOOKOUT {lane.Label} door footing unavailable pass=False");continue;
     }
     player.rideControls=default;
     player.Warp(foot,Quaternion.LookRotation(lane.heading).eulerAngles.y);
     yield return null;
     var kit=new HouseKit();kit.Preset(lane.hull,!lane.tyres);
     var car=ValleyHouseArmor.Spawn(player,lane.spawn,lane.heading,kit);
     try{
      yield return DriveLookout(lane,observer,table,folder);
      if(lane.pass)passed++;
     }finally{
      player.rideControls=default;
      if(car){
       if(player.Car==car)car.Release();
       car.gameObject.SetActive(false);
       Destroy(car.gameObject);
      }
     }
     yield return null;
    }
    if(granite)yield return CrossTreadStone(observer,folder);
   }finally{
    player.rideControls=default;
    Time.captureDeltaTime=oldDelta;
    avatar.ThirdPerson=chase;
    if(observer){observer.targetTexture=null;Destroy(observer.gameObject);}
    if(target)RenderTexture.ReleaseTemporary(target);
   }
   int total=lanes.Length+(granite?1:0)+(under?1:0);
   int complete=passed+(granite&&stoneRidden?1:0)+(under&&platePassed?1:0);
   bool success=complete==total;
   Debug.Log($"LOOKOUT total={complete}/{total} deckLanes={passed}/{lanes.Length} stone={(!granite?"skip":stoneRidden.ToString())} underside={(!under?"skip":platePassed.ToString())} pass={success}");
   Application.Quit(success?0:1);
  }
 }
}
