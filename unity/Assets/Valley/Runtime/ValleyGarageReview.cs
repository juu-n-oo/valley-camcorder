using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
 public sealed partial class ValleyTape
 {
  bool garagePass;
  // Surveying marks at the two public portals. Project the START onto
  // the actual collider. The remainder is input driven, never snapped.
  static Vector3 DeckMark(Transform site,int lane,float station)
  {
   float x=lane==0?4:-26,z=lane==0?164-station:100+station;
   float grade=9.5f+Mathf.SmoothStep(0,1,Mathf.InverseLerp(9,255,z))*1.7f
    +.24f*Mathf.Sin(.025f*z)+.22f*Mathf.Cos(.018f*x)
    +.024f*Mathf.Sin(x*.51f+z*.16f)+.012f*Mathf.Cos(x*.79f-z*.66f);
   return site.TransformPoint(x,grade-3.84f*Mathf.Clamp01(station/24),z);
  }

  IEnumerator ReviewRamps(ValleyQuarter estate,string folder,bool avenue=false)
  {
   garagePass=false;
   var site=estate.transform;
   var snap=new WaitForEndOfFrame();
   int wheel=HouseKit.Houses.Length,standard=wheel*2;
   int all=standard+HouseKit.Scouts.Length,passed=0;
   bool quiet=BattleRules.Has("--garage-quiet");
   // ReviewDrive steps the chassis directly. Require a live driver too,
   // including scouts whose normal occupant tick is suppressed in this test.
   bool InControl()=>player.Health>0&&!player.Rewinding&&player.view.enabled&&
      player.StrategicView.MatchLive&&!player.StrategicView.Active&&!player.StrategicView.MatchEnded;
   if(!InControl()){
    Debug.LogError($"RAMP blocked before launch {YardState()}");
    yield break;
   }
   // The eastern kerb is part of the playable street. Stop before the
   // boundary so the back axle, camera and the rider remain inside it.
   int runs=avenue?6:4;
   float distance=avenue?25.6f:32;
   string area=avenue?"Avenue":"Garage";
   Vector3 Mark(int lane,float station){
    if(!avenue)return DeckMark(site,lane,station);
    float x=lane==0?-218:lane==1?-64:216;
    float z=273+station;
    return site.TransformPoint(x,ValleyTower.StreetHeight(x,z),z);
   }
   using var table=new StreamWriter(Path.Combine(folder,area+".csv"),false);
   table.WriteLine("lane,direction,kit,tick,progress,lateral,gradeError,x,y,z");
   player.rideControls=default;
   // Both approaches, downhill and uphill. First run the controller for
   // each chassis at 50 Hz. Leave rigidbody bicycles to FixedUpdate.
   for(int j=0;j<runs;j++){
    int lane=j/2;bool up=j%2==1;
    float from=avenue?(up?distance:0):(up?28:-4);
    var start=Mark(lane,from);
    if(!GroundStop(start,out var foot,out float adjust)||adjust>.25f){
     Debug.LogError($"RAMP launch {j} failed at {start:F3}, offset={adjust:F3}");continue;
    }
    Vector3 line=(!avenue&&lane==0)!=up?Vector3.back:Vector3.forward;
    var side=Vector3.Cross(Vector3.up,line);
    float yaw=Quaternion.LookRotation(line).eulerAngles.y;
    for(int c=0;c<=all;c++){
     bool cycle=c==all;
     var kit=new HouseKit();
     if(!cycle&&c<standard)kit.Preset(HouseKit.Houses[c%wheel],c>=wheel);
     else if(!cycle)kit.ScoutSet(HouseKit.Scouts[c-standard]);
     string label=cycle?"B":c<standard?(c<wheel?"H":"T")+kit.hull:"S"+kit.scout;
     bool view=!quiet&&(cycle||label=="H1"||label=="T3"||label=="S3");
     player.Warp(foot-side*(cycle?.68f:1.46f),yaw,3);
     yield return null;
     if(!YardReady()){
      Debug.LogError($"RAMP blocked lane={j} kit={label} before boarding {YardState()}");
      yield break;
     }
     ValleyHouseArmor car=null;ValleyBicycle bike=null;
     if(cycle){
      bike=Instantiate(ValleyBicycle.Template,foot+Vector3.up*.026f,Quaternion.LookRotation(-line));
      bike.gameObject.SetActive(true);bike.KeepFinish();
      player.fleet.Add(bike);ValleyExposure.Bind(player,bike);Physics.SyncTransforms();
      player.rideControls=new ValleyPlayer.Controls{range=true};
      yield return null;player.rideControls=default;
      float wait=Time.time+3;
      while(player.Bicycle==bike&&!bike.Ready&&Time.time<wait)yield return null;
     }
     else{
      car=ValleyHouseArmor.Spawn(player,foot,line,kit);
      car.ReviewDrive=true;
      car.RollingStart();Physics.SyncTransforms();
     }
     float progress=0,cross=0,err=0,peak=0,air=0;
     int photo=0,sides=0,both=0;
     var prev=foot;
     var fixedTick=new WaitForFixedUpdate();
     bool Driving()=>InControl()&&(cycle?bike&&player.Bicycle==bike&&bike.Ready&&bike.CanRide:
         car&&player.Car==car&&car.Human&&!car.Flooded);
     float deadline=Time.time+25f;
     int tick=0;
     while(Driving()&&progress<distance&&tick<1200&&(!cycle||Time.time<deadline)){
      if(cycle){
       // Use the normal F/forward/steering inputs, including the same
       // brake as a rider. Pace the descent at a safe garage speed.
       float sideError=Vector3.Dot(bike.Body.position-foot,side);
       float heading=Vector3.SignedAngle(bike.Forward,line,Vector3.up);
       float steering=Mathf.Clamp((heading-10*sideError)*.027f,-.51f,.51f);
       float throttle=bike.Speed>6.3f?-1:bike.Speed<5.45f?1:0;
       player.rideControls=new ValleyPlayer.Controls{move=new Vector2(steering,throttle)};
       yield return fixedTick;
       if(bike.wheels[0].isGrounded&&bike.wheels[1].isGrounded){both++;air=0;}
       else air+=Time.fixedDeltaTime;
       if(air>.5f)sides++;
      }
      else{
       car.Drive(.02f,.63f,0,false,false,false,false,false);
       if(tick%12==0)yield return null;
      }
      tick++;
      var at=cycle?bike.Body.position:car.transform.position;
      progress=Vector3.Dot(at-foot,line);
      float off=Vector3.Dot(at-foot,side);
      cross=Mathf.Max(cross,Mathf.Abs(off));
      peak=Mathf.Max(peak,Mathf.Abs(at.y-prev.y));
      float dy=at.y-Mark(lane,from+(up?-progress:progress)).y;
      err=Mathf.Max(err,Mathf.Abs(dy));
      prev=at;
      if(tick%5==0)table.WriteLine(System.FormattableString.Invariant($"{lane},{(up?1:-1)},{label},{tick},{progress:F3},{off:F3},{dy:F3},{at.x:F3},{at.y:F3},{at.z:F3}"));
      if(progress<-.4f||cross>2.6f||err>1||peak>.52f)break;
      if(view&&photo<2&&progress>(avenue?(photo==0?3:22):(photo==0?11:up?25:24))){
       yield return snap;
       SaveIndexFrame(folder,$"{area}-{j}-{label}-{++photo}",null);
      }
     }
     bool pass=progress>=distance&&cross<1.92f&&err<.42f&&peak<.33f&&Driving()&&sides==0;
     Debug.Log($"RAMP {j} {label} up={up} m={progress:F2} lateral={cross:F3} grade={err:F3} step={peak:F3} both={both}/{tick} end={prev:F3} pass={pass}");
     table.Flush();
     if(!pass){
      string state=cycle?$"bound={player.Bicycle==bike} ready={bike&&bike.Ready} ride={bike&&bike.CanRide}":
         $"bound={player.Car==car} human={car&&car.Human} flooded={car&&car.Flooded}";
      Debug.LogError($"RAMP stopped lane={j} kit={label} tick={tick} {state} {YardState()}");
     }
     if(cycle){
      float braking=Time.time+5;
      player.rideControls=new ValleyPlayer.Controls{jumpHeld=true};
      while(player.Bicycle==bike&&(Mathf.Abs(bike.Speed)>.23f||bike.Rolling)&&Time.time<braking)yield return null;
      float speed=bike.Body.linearVelocity.magnitude;
      player.rideControls=new ValleyPlayer.Controls{range=true,jumpHeld=true};
      yield return null;player.rideControls=default;
      bool began=bike.Dismounting;
      float leave=Time.time+3,eyeDelta=0;
      while(player.Bicycle==bike&&Time.time<leave){
       var before=player.view.transform.position;
       yield return null;
       if(!player.Bicycle)eyeDelta=Vector3.Distance(before,player.view.transform.position);
      }
      bool exit=began&&!player.Bicycle&&!player.BicycleFall&&eyeDelta<.18f;
      Debug.Log($"RAMP {j} bicycle exit={exit} began={began} speed={speed:F3} at={bike.Body.position:F3} eyeJump={eyeDelta:F4} prompt={player.Prompt} fall={(bool)player.BicycleFall}");
      if(exit){
       player.rideControls=new ValleyPlayer.Controls{range=true};
       yield return null;player.rideControls=default;
       float again=Time.time+3;
       while(player.Bicycle==bike&&!bike.Ready&&Time.time<again)yield return null;
       bool boarded=player.Bicycle==bike&&bike.Ready;
       if(boarded){
        player.rideControls=new ValleyPlayer.Controls{range=true,jumpHeld=true};
        yield return null;player.rideControls=default;
        again=Time.time+3;
        while(player.Bicycle==bike&&Time.time<again)yield return null;
       }
       exit=boarded&&!player.Bicycle&&!player.BicycleFall;
       Debug.Log($"RAMP {j} bicycle remount={boarded} secondExit={exit} prompt={player.Prompt}");
      }
      if(!exit)yield break;
      player.fleet.Remove(bike);bike.gameObject.SetActive(false);Destroy(bike.gameObject);
     }
     else{
      car.Release();car.gameObject.SetActive(false);Destroy(car.gameObject);
     }
     if(pass)passed++;
     yield return null;
    }
   }
   garagePass=passed==runs*(all+1);
   Debug.Log($"RAMP {(avenue?"AVENUE":"GARAGE")} {passed}/{runs*(all+1)} pass={garagePass}");
  }
 }
}
