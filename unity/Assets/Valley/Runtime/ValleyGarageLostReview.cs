using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
 public sealed partial class ValleyStrategicView
 {
  internal int LostScoutLife=>members[0].deployments;
  internal bool LostScoutReturn=>MatchLive&&stage==Stage.Selecting&&members[0].dead&&CanDeploy(members[0]);
 }

 internal sealed partial class ValleyHouseArmor
 {
  // A negative shot test means little if the driver is still on cooldown.
  internal bool LostScoutCanShoot=>HumanDriver&&localSeat!=null&&localSeat.Inside&&localSeat.Settled&&
   Mathf.Abs(localSeat.pan)<32&&Mathf.Abs(localSeat.tilt)<24&&!scoutPrimary&&assault&&
   !Feeding(3)&&!Repairing&&!Flooded&&launched<rockets.Length&&Time.time>=rocketGate;
 }

 public sealed partial class ValleyTape
 {
  // Use the live river and solid bed. Set up immersion only once. Do not
  // mark the vehicle flooded or invoke the seat or death updates by hand.
  bool LostScoutRiver(out Vector3 bed){
   bed=default;
   var map=player.world.Map;
   foreach(var bank in map.river){
    var p=new Vector3((bank.left+bank.right)*.5f,0,-bank.z);
    float surface=map.WaterLevel(p);
    p.y=surface+.32f;
    if(!map.Walkable(p)||!Physics.Raycast(p,Vector3.down,out var hit,9,player.interactionMask,QueryTriggerInteraction.Ignore)||
       hit.normal.y<.76f||surface-hit.point.y<1.72f)continue;
    var spot=hit.point+Vector3.up*.025f;
    if(player.LimitAt(spot)!=ValleyPlayer.Limit.None||!map.RiverAbove(spot+Vector3.up*.96f))continue;
    // Both sides of the car must be under the same stretch of water.
    if(!map.RiverAbove(spot+Vector3.right*1.65f+Vector3.up*.8f)||
       !map.RiverAbove(spot-Vector3.right*1.65f+Vector3.up*.8f))continue;
    bed=spot;return true;
   }
   return false;
  }

  // Start in the valley with --house-review --gunnery-review --gunnery-scout
  // --garage-lost --mode Sandbox --match-npcs 0 --match-funds 10000.
  // Only the two passenger fixtures and the initial immersion are staged.
  // Driver input, projectiles, the seat controller and all three returns
  // use the live player. No review drive, manual respawn or Space shortcut.
  IEnumerator ReviewLostScout(ValleyHouseArmor car,string folder){
   var map=player.StrategicView;
   var end=new WaitForEndOfFrame();
   var crew=new ValleyCharacterDemo[2];
   bool pictures=BattleRules.Has("--garage-lost-images"),success=false;
   int completed=0;
   string stage="launch";
   bool Live()=>map.MatchLive&&!map.Active&&!map.MatchEnded&&player.Health>0&&!player.Rewinding&&
    player.view.enabled&&!player.Paused;
   bool Pilot()=>Live()&&car&&player.Car==car&&car.Scout&&car.assault&&!car.ReviewDrive&&
    car.HumanDriver&&car.localSeat!=null&&car.localSeat.Settled&&car.localSeat.Inside;
   void ClearCrew(){
    if(car&&car.Scout&&!car.Human&&car.Occupants>0)car.Release();
    for(int k=0;k<crew.Length;k++){
     if(crew[k])Destroy(crew[k].gameObject);
     crew[k]=null;
    }
   }
   try{
    if(!map||!map.MatchLive||map.Rules.mode!=BattleKind.Sandbox||map.Rules.npcs!=0||
       !player.rideTest||!BattleRules.Has("--gunnery-scout")){
     Debug.LogError("LOST requires --house-review --gunnery-review --gunnery-scout --mode Sandbox --match-npcs 0 --match-funds 10000");
     yield break;
    }
    if(!LostScoutRiver(out var bed)){stage="no submerged bed";yield break;}
    string home=map.Home;
    Debug.Log($"LOST START home={home} bed={bed:F2} depth={player.world.Map.WaterLevel(bed)-bed.y:F2}");
    for(int run=0;run<3;run++){
     bool wet=run==2,reload=run==1;
     string name=wet?"water":reload?"reload":"fire";
     stage=name+" ready";
     int life=map.LostScoutLife;
     player.rideControls=default;
     var until=Time.realtimeSinceStartup+7;
     while((!Pilot()||Mathf.Abs(car.Speed)>.015f)&&Time.realtimeSinceStartup<until)yield return null;
     if(!Pilot()||car.Occupants!=1||Mathf.Abs(car.Speed)>.015f||car.Salvo!=0||car.Flooded)yield break;
     stage=name+" passengers";
     for(int k=0;k<crew.Length;k++){
      var seat=car.places[k+1];
      var start=car.Threshold(seat);
      var actor=crew[k]=player.Facilities.CreateAnimationDemo();
      actor.BeginPatrol(start,map.HomeRabbit,player.transform,1);
      actor.ArmForMatch();actor.enabled=false;
      car.Embark(seat,actor);
     }
     bool Riders()=>car&&crew[0]&&crew[1]&&crew[0].Health>0&&crew[1].Health>0&&
      crew[0].armor==car&&crew[1].armor==car&&car.FindSeat(crew[0])!=null&&car.FindSeat(crew[1])!=null;
     until=Time.realtimeSinceStartup+8;
     while(Pilot()&&Time.realtimeSinceStartup<until&&(!car.places[1].Settled||!car.places[2].Settled))yield return null;
     if(!Pilot()||!Riders()||car.Occupants!=3||!car.places[1].Settled||!car.places[2].Settled)yield break;
     stage=name+" live fire";
     yield return end;
     player.rideControls=new ValleyPlayer.Controls{look=new Vector2(0,7/Mathf.Max(.15f,player.mouseGain))};
     yield return null;yield return end;
     if(!Pilot()||!car.LostScoutCanShoot)yield break;
     player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
     yield return null;yield return end;
     player.rideControls=default;
     if(!Pilot()||car.Salvo!=1)yield break;
     // The fire trial must have a live second round at the moment the
     // driver is lost. In the feed trial let a single tap keep working.
     stage=name+" live feed";
     if(reload)player.rideControls=new ValleyPlayer.Controls{reloadHeld=true,reload=true};
     yield return null;yield return end;
     player.rideControls=default;
     float credit=car.FeedProgress(3);
     if(reload?!(credit>0&&credit<1):credit!=0)yield break;
     yield return new WaitForSeconds(.36f);yield return end;
     if(!Pilot()||!Riders()||car.Salvo!=1||car.LostScoutCanShoot==reload||
        (reload?car.FeedProgress(3)<=credit:car.FeedProgress(3)!=0))yield break;
     // In the second dry run establish that throttle reached the player
     // controller before checking that the same held input cannot keep it going.
     if(reload){
      stage=name+" throttle";
      player.rideControls=new ValleyPlayer.Controls{move=Vector2.up*.5f};
      until=Time.realtimeSinceStartup+2;
      do{
       yield return null;yield return end;
      }while(Pilot()&&Mathf.Abs(car.Speed)<.33f&&Time.realtimeSinceStartup<until);
      if(!Pilot()||Mathf.Abs(car.Speed)<.33f||!car.Feeding(3)||car.LostScoutCanShoot)yield break;
     }
     if(wet){
      stage=name+" immersion";
      car.transform.SetPositionAndRotation(bed,Quaternion.identity);
      Physics.SyncTransforms();
      yield return null;yield return end;
      if(!Pilot()||!car.Flooded||!player.world.Map.RiverAbove(car.transform.position+Vector3.up*.96f)||
         !Riders()||!car.places[1].exit||!car.places[2].exit)yield break;
     }
     if(pictures)SaveIndexFrame(folder,"Lost-"+name+"-aboard",null);
     credit=car.FeedProgress(3);
     stage=name+" lethal input";
     var origin=car.transform.position;
     float moving=car.Speed;
     int personal=player.Equipment.Shots;
     var controls=new ValleyPlayer.Controls{trigger=!reload,triggerHeld=true,reload=reload,reloadHeld=reload,
      move=new Vector2(.45f,1),run=true};
     player.rideControls=controls;
     player.FireDamage(player.Health);
     if(player.Health!=0||player.Car!=car)yield break;
     yield return null;yield return end;
     if(!car)yield break;
     bool released=!player.Car&&!car.Human&&!car.HumanDriver&&car.localSeat==null&&car.Occupants==2&&Riders();
     float separation=Vector3.Distance(player.transform.position,origin);
     bool locked=released&&separation<4&&player.Health==0;
     // A held direction, trigger and R must not leak through a stale player
     // binding. Stop measuring chassis motion before a new pilot takes over.
     float drift=0,speed=0;
     controls.trigger=controls.reload=false;
     int frames=0;
     float holdUntil=Time.time+.15f;
     do{
      var step=Vector3.ProjectOnPlane(car.transform.position-origin,Vector3.up);
      drift=Mathf.Max(drift,step.magnitude);speed=Mathf.Max(speed,Mathf.Abs(car.Speed));
      locked&=!player.Car&&!car.Human&&!car.HumanDriver&&car.Salvo==1&&car.FeedProgress(3)==credit&&
       player.Equipment.Shots==personal&&Riders()&&car.Flooded==wet;
      frames++;
      if(Time.time>=holdUntil||frames>=60)break;
      player.rideControls=controls;
      yield return null;yield return end;
      if(!car)yield break;
     }while(true);
     player.rideControls=default;
     bool stopped=locked&&drift<.01f&&speed<.02f&&frames>1;
     Debug.Log($"LOST CONTROL {name} life={life} wet={car.Flooded} released={released} riders={car.Occupants} range={separation:F3} frames={frames} rockets={car.Salvo}/1 feed={car.FeedProgress(3):F6}/{credit:F6} speed={moving:F3}->{speed:F3} drift={drift:F4} pass={stopped}");
     if(!stopped)yield break;
     if(pictures)SaveIndexFrame(folder,"Lost-"+name+"-out",null);
     stage=name+" survivors";
     until=Time.realtimeSinceStartup+7;
     bool Transferred()=>wet?car.Occupants==0&&!crew[0].armor&&!crew[1].armor:
      car.Occupants==2&&Riders()&&car.places[0].actor&&car.places[0].Settled;
     while(car&&!Transferred()&&Time.realtimeSinceStartup<until)yield return null;
     bool saved=car&&Transferred()&&crew[0].Health>0&&crew[1].Health>0&&!player.Car&&!car.Human;
     Debug.Log($"LOST CREW {name} expected={(wet?"escape":"takeover")} alive={crew[0].Health}/{crew[1].Health} pass={saved}");
     if(!saved)yield break;
     ClearCrew();
     // Retire our observed fixture only after both passengers have passed.
     car.gameObject.SetActive(false);Destroy(car.gameObject);
     stage=name+" automatic map";
     until=Time.realtimeSinceStartup+45;
     while(!map.LostScoutReturn&&!map.MatchEnded&&Time.realtimeSinceStartup<until)yield return null;
     bool automatic=map.LostScoutReturn&&player.AutoMapOpened&&player.MapCountdown==0&&
      player.holdRespawn==0&&!player.Car&&map.LostScoutLife==life;
     Debug.Log($"LOST RETURN {name} life={life} automatic={automatic} countdown={player.MapCountdown} hold={player.holdRespawn:F2}");
     if(!automatic||!map.Choose(home,false))yield break;
     stage=name+" redeploy";
     if(!wet){
      map.ChooseHouse();
      map.kit.ScoutSet(4);map.kit.flameScout=false;
     }
     if(!map.Deploy())yield break;
     until=Time.realtimeSinceStartup+38;
     while(map.Active&&!map.MatchEnded&&Time.realtimeSinceStartup<until)yield return null;
     if(player.PhoneActive)player.EndPhone(false);
     yield return null;
     car=player.Car;
     bool back=Live()&&map.LostScoutLife==life+1&&(wet?!car:Pilot());
     Debug.Log($"LOST DEPLOY {name} next={map.LostScoutLife} hp={player.Health} car={(bool)car} pass={back}");
     if(!back)yield break;
     completed++;
    }
    stage="walk";
    float walk=0;
    foreach(var axis in new[]{Vector2.up,Vector2.right,Vector2.left,Vector2.down}){
     var start=player.transform.position;
     var direction=player.transform.right*axis.x+player.transform.forward*axis.y;
     player.rideControls=new ValleyPlayer.Controls{move=axis};
     yield return new WaitForSeconds(.48f);
     player.rideControls=default;
     walk=Mathf.Max(walk,Vector3.Dot(player.transform.position-start,direction));
     if(walk>.25f)break;
    }
    success=completed==3&&walk>.25f&&Live()&&!player.Car&&!player.Bicycle&&!player.Staging;
    Debug.Log($"LOST WALK travel={walk:F3} hp={player.Health} pass={success}");
   }finally{
    player.rideControls=default;
    Debug.Log($"LOST SCOUT tests={completed}/3 stage={stage} pass={success}");
    if(!success){
     string detail=car?$"riders={car.Occupants} speed={car.Speed:F3} wet={car.Flooded} ready={car.LostScoutCanShoot} rockets={car.Salvo} feed={car.FeedProgress(3):F5}":"no vehicle";
     Debug.LogError($"LOST failed stage={stage} hp={player.Health} seat={(bool)player.Car} rewind={player.Rewinding} active={map&&map.Active} {detail}");
    }
    ClearCrew();
    Application.Quit(success?0:1);
   }
  }
 }
}
