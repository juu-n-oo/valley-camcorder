using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
 // Installed only by --house-review --gunnery-review. Read the live driver
 // and shot paths rather than filling a magazine or advancing a shot by hand.
 internal sealed class ValleyGunneryProbe
 {
  internal KeyCode key;
  internal float wheel;
  internal int solidHits;
  internal ValleyHouseArmor solidCar;
  internal ValleyBicycle solidCycle;
  internal float solidRange,solidCosine;
  internal string solidPart;
  internal void HunterImpact(RaycastHit hit,Vector3 dir,float distance){
   solidHits++;
   solidCar=hit.collider.GetComponentInParent<ValleyHouseArmor>();
   solidCycle=hit.collider.GetComponentInParent<ValleyBicycle>();
   solidRange=distance;solidCosine=-Vector3.Dot(dir,hit.normal);
   solidPart=hit.transform.name;
  }
  internal int polls;
  internal bool Poll(KeyCode binding){polls++;return key==binding;}

  sealed class Flight{
   internal Vector3 origin,initial,previous;
   internal TrailRenderer ribbon;
   internal float age;
   internal bool ended,contact;
  }
  readonly List<Flight> flights=new();
  internal int Fired=>flights.Count;
  internal int chords,heads,finished,impacts,early,peak;
  internal bool reused;
  internal float relativeError,motion,maxStep,distance,slow,drop,residual,noWindResidual,detached,projected;
  internal ParticleSystem points;

  internal int Fire(Vector3 at,Vector3 velocity,Vector3 carrier,TrailRenderer ribbon){
   int active=1;
   foreach(var f in flights)if(!f.ended){active++;reused|=f.ribbon==ribbon;}
   peak=Mathf.Max(active,peak);
   relativeError=Mathf.Max(relativeError,Mathf.Abs((velocity-carrier).magnitude-89));
   motion=Mathf.Max(motion,carrier.magnitude);
   flights.Add(new Flight{origin=at,initial=velocity,previous=velocity,ribbon=ribbon});
   return flights.Count-1;
  }
  internal void Track(int id,Vector3 end,Vector3 velocity,float dt,bool contact){
   var f=flights[id];
   if(contact){f.contact=true;return;}
   if(f.contact)return;
   chords++;f.age+=dt;
   distance=Mathf.Max(distance,(end-f.origin).magnitude);
   maxStep=Mathf.Max(maxStep,dt);
   slow=Mathf.Max(slow,f.initial.magnitude-velocity.magnitude);
   drop=Mathf.Max(drop,f.initial.y*f.age-(end.y-f.origin.y));
   // Compare the measured acceleration with the midpoint drag law, both with
   // and without wind. A straight ray or a gravity-only path must fail.
   Vector3 air=(velocity+f.previous)*.5f,relative=air-ValleyFlight.Wind;
   Vector3 drag=(velocity-f.previous)/dt+Vector3.up*9.81f;
   residual=Mathf.Max(residual,(drag+relative*relative.magnitude*.0046f).magnitude);
   noWindResidual=Mathf.Max(noWindResidual,(drag+air*air.magnitude*.0046f).magnitude);
   f.previous=velocity;
  }
  internal void Light(Camera cam,TrailRenderer tail,ParticleSystem sparks,Vector3 end,float diameter,float scale){
   int n=tail.positionCount;
   if(!cam||n<2||!tail.enabled||!tail.sharedMaterial||!sparks)return;
   points=sparks;
   float error=Mathf.Min((tail.GetPosition(0)-end).magnitude,(tail.GetPosition(n-1)-end).magnitude);
   detached=Mathf.Max(detached,error);
   var p=cam.WorldToViewportPoint(end);
   if(scale>0&&p.z>6&&p.x>0&&p.x<1&&p.y>0&&p.y<1){
    projected=Mathf.Max(projected,diameter/scale);heads++;
   }
  }
  internal void Finish(int id,float travel){
   var f=flights[id];f.ended=true;finished++;
   if(f.contact)impacts++;
   else if(travel<105.99f)early++;
  }

  // Hide only this test volley, without advancing simulation. Limit the
  // comparison to cells along the actual visible segments, outside the muzzle.
  internal void Sample(Camera cam,List<Renderer> renderers,List<Vector2> centers){
   if(points)renderers.Add(points.GetComponent<ParticleSystemRenderer>());
   foreach(var f in flights){
    var t=f.ribbon;
    if(!t||t.positionCount<2||renderers.Contains(t))continue;
    renderers.Add(t);
    for(int i=0;i<t.positionCount;i+=2){
     Vector3 pos=t.GetPosition(i);
     if((pos-f.origin).sqrMagnitude<25)continue;
     var p=cam.WorldToViewportPoint(pos);
     if(p.z>0&&p.x>=0&&p.x<=1&&p.y>=0&&p.y<=1)centers.Add(new Vector2(p.x,p.y));
    }
   }
  }
 }

 internal sealed partial class ValleyHouseArmor
 {
  internal ValleyGunneryProbe gunneryProbe;
 }

 public sealed partial class ValleyTape
 {
  static int BurstPixels(ValleyGunneryProbe probe,Camera camera){
   var renderers=new List<Renderer>();var centers=new List<Vector2>();
   probe.Sample(camera,renderers,centers);
   if(centers.Count==0)return 0;
   Texture2D lit=null,dark=null;
   try{
    lit=RenderWorldReview();
    foreach(var renderer in renderers)renderer.forceRenderingOff=true;
    dark=RenderWorldReview();
    if(!FrameHasRange(lit)||!FrameHasRange(dark)||lit.width!=dark.width||lit.height!=dark.height)return -1;
    var sampled=new HashSet<int>();
    int pixels=0;
    foreach(var center in centers){
     int x0=(int)(center.x*lit.width),y0=(int)(center.y*lit.height);
     for(int y=Mathf.Max(0,y0-6);y<Mathf.Min(lit.height,y0+7);y++)
      for(int x=Mathf.Max(0,x0-6);x<Mathf.Min(lit.width,x0+7);x++){
       if(!sampled.Add(y*lit.width+x))continue;
       Color32 a=lit.GetPixel(x,y),b=dark.GetPixel(x,y);
       int gain=a.r+a.g-b.r-b.g;
       if(a.r>a.b+8&&(gain>24||gain+2*(b.b-a.b)>58))pixels++;
      }
    }
    return pixels;
   }finally{
    foreach(var renderer in renderers)if(renderer)renderer.forceRenderingOff=false;
    if(lit)Destroy(lit);if(dark)Destroy(dark);
   }
  }

  IEnumerator ReviewGunnery(ValleyHouseArmor car,string folder){
   if(BattleRules.Has("--garage-lost")){yield return ReviewLostScout(car,folder);yield break;}
   if(BattleRules.Has("--reticle-review")){yield return ReviewVehicleSights(car,folder);yield break;}
   bool scout=BattleRules.Has("--gunnery-scout"),images=!BattleRules.Has("--gunnery-no-images");
   string kit=scout?"S4":"H3";
   int feed=scout?3:0;
   int Spent()=>scout?car.Salvo:car.used[0];
   var end=new WaitForEndOfFrame();
   var avatar=player.GetComponent<ValleyYunmi>();
   bool Seated()=>car&&player.Car==car&&car.HumanDriver&&(scout?car.localSeat!=null&&car.localSeat.Settled&&car.localSeat.Inside:car.Ready);
   car.ReviewDrive=false;
   player.rideControls=default;
   for(int f=0;f<480&&!Seated();f++)yield return null;
   if(!avatar||!Seated()||car.Scout!=scout||scout&&!car.assault){
    Debug.LogError($"GUNNERY {kit} driver unavailable pass=False");Application.Quit(1);yield break;
   }
   if(scout&&BattleRules.Has("--scout-range-review")){yield return ReviewScoutRange(car,folder);yield break;}
   var probe=new ValleyGunneryProbe();
   float saved=Time.captureDeltaTime;
   bool ok=false;
   try{
    car.gunneryProbe=probe;
    Time.captureDeltaTime=1f/40;
    avatar.ThirdPerson=false;
    for(int f=0;f<5;f++)yield return null;
    yield return end;
    var cabin=player.view.transform.position;
    probe.key=KeyCode.C;probe.polls=0;
    player.rideControls=new ValleyPlayer.Controls{inspect=true};
    yield return null;yield return end;
    bool cHeld=!avatar.ThirdPerson&&probe.polls==1&&Vector3.Distance(cabin,player.view.transform.position)<.3f;
    probe.key=KeyCode.None;
    // Aim into open sky from the actual depot. Change ports through the
    // same wheel and trigger dispatch used during a normal seated update.
    player.rideControls=new ValleyPlayer.Controls{look=new Vector2(0,6/Mathf.Max(.15f,player.mouseGain))};
    yield return null;yield return end;
    player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
    yield return null;yield return end;
    float emptyAt=Time.time,smokedAt=0;
    bool primary=Spent()==1;
    player.rideControls=default;
    for(int f=0;f<16;f++)yield return null;
    yield return end;
    // Empty both scout tubes so the first refill and the full rack time
    // are independently observed on the real launch path.
    if(scout){
     player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
     yield return null;yield return end;
     player.rideControls=default;
     emptyAt=Time.time;
     primary&=Spent()==2;
     for(int f=0;f<12;f++)yield return null;
     yield return end;
    }
    int missing=scout?2:1;
    int first=-1,chase=-1;
    bool vOut=false;
    for(int f=0;f<44;f++){
     probe.wheel=f==0?1:0;
     probe.key=f==22?KeyCode.V:KeyCode.None;probe.polls=0;
     player.rideControls=new ValleyPlayer.Controls{trigger=f==0,triggerHeld=true,move=f>=25?new Vector2(0,.24f):default};
     yield return null;yield return end;
     if(f==22)vOut=avatar.ThirdPerson&&probe.polls==1&&Vector3.Distance(cabin,player.view.transform.position)>.55f;
     if(images&&(f==18||f==40)){
      SaveIndexFrame(folder,$"Gunner-{kit}-"+(f==18?"Cabin":"Chase"),null);
      int pixels=BurstPixels(probe,player.view);
      if(f==18)first=pixels;else chase=pixels;
     }
    }
    bool selection=scout?car.scoutPrimary&&car.slot==1:car.slot==1;
    probe.key=KeyCode.C;probe.polls=0;
    player.rideControls=new ValleyPlayer.Controls{inspect=true};
    yield return null;yield return end;
    bool cOut=avatar.ThirdPerson&&probe.polls==1;
    var outside=player.view.transform.position;
    probe.key=KeyCode.V;probe.polls=0;
    player.rideControls=default;
    yield return null;yield return end;
    bool vIn=!avatar.ThirdPerson&&probe.polls==1&&Vector3.Distance(outside,player.view.transform.position)>.55f;
    probe.key=KeyCode.None;
    bool view=cHeld&&vOut&&cOut&&vIn;
    Debug.Log($"GUNNERY VIEW {kit} C1={cHeld} V3={vOut} C3={cOut} V1={vIn} cabinPixels={first} chasePixels={chase} images={images} pass={view}");
    if(!scout){
     probe.wheel=1;
     player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
     yield return null;yield return end;
     smokedAt=Time.time;
     probe.wheel=-1;player.rideControls=default;
     yield return null;yield return end;
     probe.wheel=0;
    }
    int count=car.used[1];
    bool loaded=primary&&selection&&count>=8&&count==probe.Fired&&(scout||car.used[2]==1);
    // Main and smoke tubes were emptied, so they must already be
    // refilling. The partly spent MG must have waited for the R edge.
    bool automatic=car.Feeding(feed)&&car.FeedProgress(feed)>0&&!car.Feeding(1)&&car.FeedProgress(1)==0
     &&(scout||car.Feeding(2)&&car.FeedProgress(2)>0);
    float tappedAt=Time.time,mgAt=-1,mainAt=-1,firstAt=-1,smokeAt=-1;
    player.rideControls=new ValleyPlayer.Controls{reload=true,reloadHeld=true,triggerHeld=true};
    yield return null;yield return end;
    player.rideControls=default;
    float pressed=car.FeedProgress(1);
    for(int f=0;f<5;f++){yield return null;yield return end;}
    if(images)SaveIndexFrame(folder,$"Gunner-{kit}-Feeds",null);
    int remaining=car.used[1];
    float frac=car.FeedProgress(feed),belt=car.FeedProgress(1),smoke=car.FeedProgress(2);
    bool simultaneous=Spent()==missing&&remaining>0&&remaining<count&&frac>0&&(scout||smoke>0);
    bool latched=pressed>0&&pressed<1&&car.Feeding(1)&&count-remaining+belt>pressed;
    // Observe all three independent clocks without another reload input.
    // 16 fps deliberately crosses the chassis integration cap of 45 ms.
    Time.captureDeltaTime=1f/16;
    for(int f=0;f<100;f++){
     yield return null;yield return end;
     if(mgAt<0&&car.used[1]==0)mgAt=Time.time-tappedAt;
     if(firstAt<0&&Spent()<missing)firstAt=Time.time-emptyAt;
     if(mainAt<0&&Spent()==0)mainAt=Time.time-emptyAt;
     if(Time.time-tappedAt>=(scout?5.1f:3.15f))break;
    }
    bool independent=mgAt<mainAt&&Mathf.Abs(mgAt-count*3.1f/108)<.066f&&Mathf.Abs(firstAt-(scout?2.4f:2.7f))<.066f
     &&Mathf.Abs(mainAt-(scout?4.8f:2.7f))<.066f
     &&(scout||Mathf.Abs(car.FeedProgress(2)*28-(Time.time-smokedAt))<.004f);
    if(!scout&&BattleRules.Has("--gunnery-smoke")){
     Time.captureDeltaTime=1f/12;
     for(int f=0;f<340&&car.used[2]>0;f++){
      yield return null;yield return end;
      if(car.used[2]==0)smokeAt=Time.time-smokedAt;
     }
     independent&=Mathf.Abs(smokeAt-28)<.087f&&car.FeedProgress(2)==0&&!car.Feeding(2);
    }
    bool full=Spent()==0&&car.used[1]==0&&car.FeedProgress(feed)==0&&car.FeedProgress(1)==0&&probe.Fired==count
     &&!car.Feeding(feed)&&!car.Feeding(1);
    player.rideControls=default;
    yield return null;yield return end;
    bool feeds=loaded&&automatic&&simultaneous&&latched&&independent&&full;
    bool pixelsOk=!images||first>0&&chase>0;
    bool trace=probe.heads>0&&probe.projected>=3&&probe.detached<.01f&&!probe.reused&&probe.peak>1&&pixelsOk;
    bool flight=probe.chords>0&&probe.motion>.05f&&probe.relativeError<.002f&&probe.maxStep<=ValleyFlight.MaxStep+.000001f
     &&probe.distance>14&&probe.slow>2&&probe.drop>.05f&&probe.residual<.08f&&probe.noWindResidual>.1f
     &&probe.finished==probe.Fired&&probe.early==0;
    ok=Seated()&&view&&feeds&&flight&&trace;
    Debug.Log($"GUNNERY FEED {kit} primary={primary} select={selection} spent={count} partialMG={remaining} credit={frac:F4}/{belt:F4}/{smoke:F4} automatic={automatic} simultaneous={simultaneous} latched={latched} mg={mgAt:F3}/{count*3.1f/108:F3} first={firstAt:F3} main={mainAt:F3} smoke={smokeAt:F3} full={full} pass={feeds}");
    Debug.Log($"GUNNERY BALLISTICS {kit} fired={probe.Fired} finished={probe.finished} contact={probe.impacts} short={probe.early} carrier={probe.motion:F3} error={probe.relativeError:F4} subMs={probe.maxStep*1000:F3} d={probe.distance:F2} loss={probe.slow:F2} drop={probe.drop:F3} dragResidual={probe.residual:F4} calmResidual={probe.noWindResidual:F4} pass={flight}");
    Debug.Log($"GUNNERY TRACER {kit} simultaneous={probe.peak} reused={probe.reused} heads={probe.heads} widthPx={probe.projected:F2} endpointError={probe.detached:F5} pixels={first}/{chase} pass={trace}");
    if(BattleRules.Has("--gunnery-empty")){
     // Consume a complete, already topped-off belt via the driver.
     // Release on empty. No additional R edge may be required.
     Time.captureDeltaTime=1f/30;
     int initialShots=probe.Fired;
     bool clean=Seated()&&selection&&car.slot==1&&car.Capacity==108&&car.used[1]==0;
     for(int f=0;f<400&&clean&&Seated()&&car.used[1]<108;f++){
      player.rideControls=new ValleyPlayer.Controls{trigger=f==0,triggerHeld=true};
      yield return null;yield return end;
      clean&=car&&car.used[1]==probe.Fired-initialShots&&!car.Feeding(1);
     }
     player.rideControls=default;
     float dry=Time.time;
     int missingBelt=car?car.used[1]:0;
     int previous=missingBelt;
     bool working=false;
     for(int f=0;f<110&&clean&&Seated()&&previous>0;f++){
      yield return null;yield return end;
      if(!Seated()){clean=false;break;}
      int left=car.used[1];
      working|=left>0&&left<missingBelt&&car.Feeding(1);
      clean&=left<=previous&&probe.Fired==initialShots+108;
      previous=left;
     }
     float duration=Time.time-dry;
     bool filled=clean&&Seated()&&working&&missingBelt==108&&previous==0&&
      !car.Feeding(1)&&car.FeedProgress(1)==0&&Mathf.Abs(duration-3.1f)<.036f;
     ok&=filled;
     Debug.Log($"GUNNERY EMPTY {kit} fired={probe.Fired-initialShots} spent={missingBelt}->{previous} working={working} seconds={duration:F3} pass={filled}");
    }
    Debug.Log($"GUNNERY RESULT {kit} view={view} feeds={feeds} flight={flight} trace={trace} pass={ok}");
   }finally{
    player.rideControls=default;if(car)car.gunneryProbe=null;
    Time.captureDeltaTime=saved;
   }
   Application.Quit(ok?0:1);
  }
 }
}
