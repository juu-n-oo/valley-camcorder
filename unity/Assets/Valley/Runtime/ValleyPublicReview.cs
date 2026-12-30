using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Address=ValleyCamcorder.ValleyTower.Address;

namespace ValleyCamcorder
{
 public sealed partial class ValleyTape
 {
  bool publicFloorPass;
  readonly struct Checkpoint
  {
   internal readonly Vector3 target;
   internal readonly int level;
   internal readonly string label;
   internal readonly bool capture;
   internal Checkpoint(Vector3 target,int level,string label=null,bool capture=false){
    this.target=target;this.level=level;this.label=label;this.capture=capture;
   }
  }

  static List<Checkpoint> PublicRoute(Address a)
  {
   var plan=new List<Checkpoint>();
   bool deck=a.first<0;
   bool mall=a.layout=="shop";
   plan.Add(new(a.Node(a.gate,a.first),0,"Street"));
   if(deck){
    var lane=a.legs[0];
    for(int i=lane.Length-2;i>=0;i--)
     plan.Add(new(lane[i],i==0?-1:0,i==0?"B1":"",i==0||i==5));
    plan.Add(new(a.Node(a.post,-1),-1,"Parking",true));
    for(int i=0;i<lane.Length;i++)
     plan.Add(new(lane[i],0,i==lane.Length-1?"Outside":null,i==3));
    return plan;
   }
   void Tenants(int floor){
    foreach(int s in new[]{-1,1})foreach(int arm in new[]{1,-1}){
     float z=arm*((s<0?3.512f:5.705f)*.5f+.058f);
     var aisle=a.World(new Vector3(0,0,z),floor);
     var door=a.World(new Vector3(s*1.575f,0,z),floor);
     int id=(a.number-801)*8+(floor-1)*4+(s>0?1:0)+(arm<0?2:0);
     plan.Add(new(aisle,floor));
     plan.Add(new(door,floor,$"Shop-{id}-Front",true));
     plan.Add(new(a.World(new Vector3(s*2.68f,0,z),floor),floor,$"Shop-{id}-Inside",true));
     plan.Add(new(door,floor));
     plan.Add(new(aisle,floor));
    }
   }
   plan.Add(new(a.Node(a.inside,1),1,"Entrance",true));
   plan.Add(new(a.Node(a.hall,1),1,"Lobby",true));
   if(mall)Tenants(1);
   int last=0;
   for(int i=0;i<a.legs.Length;i++){
    var path=a.legs[i];
    last=path.Length-1;
    for(int k=1;k<path.Length;k++){
     bool end=k==last;
     string tag=end?"L"+(i+2):i==0&&k==4?"Turn":null;
     plan.Add(new(path[k],end?i+2:0,tag,end&&(i==a.legs.Length-1||i==0||i==5)||tag=="Turn"));
    }
   }
   if(mall)Tenants(a.top);
   else plan.Add(new(a.Node(a.post,a.top),a.top,"Vista",true));
   plan.Add(new(a.Node(a.hall,a.top),a.top));
   for(int i=a.legs.Length-1;i>=0;i--){
    var path=a.legs[i];
    for(int k=path.Length-2;k>=0;k--)
     plan.Add(new(path[k],k==0?i+1:0,k==0?"Back"+(i+1):null,k==last-2&&i==a.legs.Length-1));
   }
   plan.Add(new(a.Node(a.inside,1),1,"Exit"));
   plan.Add(new(a.Node(a.gate,1),0,"Outside",true));
   return plan;
  }

  // Sample the collision scene that shipped with the player. A successful
  // ray to a floor is not enough: test the standing capsule above it as well.
  IEnumerator ReviewPublicFloors(string folder)
  {
   publicFloorPass=false;
   string filter=BattleRules.Param("--tower-review")??"scan";
   string selected=","+filter+",";
   // Fixed-step batch runs exercise the real controller between ground-level
   // checkpoints without charging for a render every 1/60th. No skips or
   // changes to the route, movement code or floor acceptance tolerances.
   bool batch=BattleRules.Has("--tower-batch");
   bool quiet=batch||BattleRules.Has("--tower-quiet");
   int ticks=0;
   var frames=new WaitForEndOfFrame();
   var occupied=new Collider[12];
   int samples=0,addresses=0,walked=0,complete=0,landings=0,wrong=0,blocked=0,doors=0,seated=0;
   float worst=0;
   bool scan=filter=="scan";
   Physics.SyncTransforms();
   using var report=new StreamWriter(Path.Combine(folder,"Landings.csv"),false);
   report.WriteLine("building,floor,sample,x,y,z,actualY,reason,collider");
   var own=player.GetComponent<CharacterController>();
   void Probe(Address a,int level,string name,Vector3 target,bool checkAddress)
   {
    samples++;
    string cause=null,hit="";
    Vector3 p=target;
    if(!Physics.Raycast(p+Vector3.up*.59f,Vector3.down,out var h,1.21f,
     player.interactionMask,QueryTriggerInteraction.Ignore))cause="floor";
    else{
     hit=h.collider.name;p=h.point;
     float dy=Mathf.Abs(p.y-target.y);
     worst=Mathf.Max(worst,dy);
     if(dy>.347f||h.normal.y<.699f)cause="grade";
     else{
      if(checkAddress&&(!ValleyTower.TryLocate(p,out int no,out int storey,out var room)||no!=a.number||level!=storey)){
       cause="address";wrong++;
      }
      int count=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*.388f,p+Vector3.up*1.43f,.259f,occupied,
       player.interactionMask,QueryTriggerInteraction.Ignore);
      for(int i=0;i<count;i++)if(occupied[i]!=own&&!occupied[i].transform.IsChildOf(player.transform)){
       cause="occupied";hit=occupied[i].name;break;
      }
     }
    }
    if(cause==null&&player.LimitAt(p)!=ValleyPlayer.Limit.None)cause="out-of-bounds";
    if(cause==null&&player.StrategicView&&player.StrategicView.Restricted(p,true))cause="far-hq";
    if(cause==null&&checkAddress)landings++;
    if(cause!=null){
     blocked++;
     if(blocked<=12)Debug.LogWarning($"ROUTE GAP {a.number} {level} {name} {cause} {hit} p={p:F3} goal={target:F3}");
    }
    if(cause!=null||checkAddress)report.WriteLine(FormattableString.Invariant($"{a.number},{level},{name},{target.x:F3},{target.y:F3},{target.z:F3},{p.y:F3},{cause},{hit}"));
   }
   foreach(var a in ValleyTower.All){
    addresses++;
    for(int f=a.first;f<=a.top;f++){
     Probe(a,f,"hall",a.Node(a.hall,f),true);
     Probe(a,f,"post",a.Node(a.post,f),true);
     if(a.lift?.Length==3)Probe(a,f,"call",a.Node(a.lift,f),true);
    }
    int sample=0;
    void Leg(Vector3 start,Vector3 finish,int f){
     int n=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(start,finish)/.17f));
     for(int k=0;k<n;k++)Probe(a,f,"s"+(++sample),Vector3.Lerp(start,finish,(float)k/n),false);
    }
    if(a.first>0){
     Leg(a.Node(a.gate,1),a.Node(a.inside,1),1);
     Leg(a.Node(a.inside,1),a.Node(a.hall,1),1);
    }
    for(int f=0;f<a.legs.Length;f++){
     var path=a.legs[f];
     for(int k=1;k<path.Length;k++)Leg(path[k-1],path[k],a.first+f);
    }
    if(a.layout=="shop"){
     var test=PublicRoute(a);
     for(int k=1;k<test.Count;k++)if(test[k].label?.EndsWith("-Inside")==true){
      Leg(test[k-1].target,test[k].target,test[k].level);
      Probe(a,test[k].level,test[k].label,test[k].target,true);doors++;
     }
    }
    yield return null;
   }
   report.Flush();
   Debug.Log($"ROUTE FLOOR {addresses} samples={samples} validPoints={landings} doors={doors} issues={blocked} wrong={wrong} grade={worst:F3}");
   using var csv=new StreamWriter(Path.Combine(folder,"PlayerClimb.csv"),false);
   csv.WriteLine("building,stage,step,x,y,z,atFloor,maxStep,pass");
   foreach(var a in ValleyTower.All){
    if(scan||filter!="all"&&!selected.Contains(","+a.number+","))continue;
    walked++;
    var points=PublicRoute(a);
    var pos=points[0].target;
    if(!GroundStop(pos,out var foot,out float correction)||correction>.7f){
     Debug.LogWarning($"CLIMB no ground {a.number} at {pos:F3} offset={correction:F3}");continue;
    }
    player.rideControls=default;
    player.Warp(foot,a.yaw+180,8);
    yield return null;yield return null;yield return null;
    Vector3 last=player.transform.position;
    float maxRise=0,travel=0;
    bool passed=true;
    int reads=0;
    for(int k=1;k<points.Count;k++){
     var check=points[k];
     float allowance=3.8f+Vector3.Distance(last,check.target);
     float ttl=Time.unscaledTime+allowance;
     int begin=ticks;
     string label=check.label??"p"+k;
     float residual;
     do{
      Vector3 here=player.transform.position;
      float dy=Mathf.Abs(here.y-last.y);
      maxRise=Mathf.Max(dy,maxRise);
      travel+=Vector3.Distance(here,last);
      last=here;
      var delta=check.target-here;
      var flat=new Vector3(delta.x,0,delta.z);
      residual=flat.magnitude;
      if(residual<.146f&&Mathf.Abs(delta.y)<.376f)break;
      if(dy>.62f||player.Health<=0||(batch?ticks-begin>60*allowance:Time.unscaledTime>ttl)){passed=false;break;}
      Vector3 heading=flat.normalized;
      float bearing=Mathf.Atan2(heading.x,heading.z)*Mathf.Rad2Deg;
      float lean=Mathf.Clamp(-Mathf.Atan2(delta.y,Mathf.Max(.461f,residual))*Mathf.Rad2Deg,-19,23)+6;
      float frame=batch?1f/60:Mathf.Clamp(Time.unscaledDeltaTime,.006f,.046f);
      float rotate=Mathf.Clamp(Mathf.DeltaAngle(player.transform.eulerAngles.y,bearing),-352*frame,352*frame);
      float pitch=Mathf.DeltaAngle(player.view.transform.localEulerAngles.x,lean);
      var axis=Quaternion.Euler(0,-player.transform.eulerAngles.y-rotate,0)*heading;
      player.rideControls=new ValleyPlayer.Controls{
       move=new Vector2(axis.x,axis.z)*Mathf.Clamp(residual*2.26f,.32f,1),
       look=new Vector2(rotate/2.14f,-Mathf.Clamp(pitch,-99*frame,99*frame)/2.07f)
      };
      if(batch){
       player.Step(frame,player.rideControls);
       player.rideControls=default;
       if(++ticks%12==0)yield return null;
      }
      else yield return null;
     }while(true);
     player.rideControls=default;
     bool located=ValleyTower.TryLocate(last,out var no,out var floor,out var room);
     if(check.level!=0&&(!located||no!=a.number||floor!=check.level))passed=false;
     if(check.level!=0)reads++;
     csv.WriteLine(FormattableString.Invariant($"{a.number},{label},{k},{last.x:F3},{last.y:F3},{last.z:F3},{floor},{maxRise:F3},{passed}"));
     if(!quiet&&(check.capture||!passed)){
      if(check.label=="Vista"){
       // Look through the public gallery or half-height stair opening.
       for(int frame=0;frame<22;frame++){
        float y=Mathf.DeltaAngle(player.transform.eulerAngles.y,a.yaw);
        float x=Mathf.DeltaAngle(player.view.transform.localEulerAngles.x,16f);
        player.rideControls=new ValleyPlayer.Controls{look=new Vector2(Mathf.Clamp(y,-11,11)/2.14f,-Mathf.Clamp(x,-5,5)/2.07f)};
        yield return null;
       }
       player.rideControls=default;
      }
      yield return frames;
      double began=Time.realtimeSinceStartupAsDouble;
      SaveIndexFrame(folder,$"Tower-{a.number}-{k:D3}-{label}",null);
      // Allow one stationary tick for the screenshot. The next movement's
      // time limit starts only after the actual write, including USB stalls.
      Debug.Log($"CLIMB PHOTO {a.number} {k} {label} writeMs={(Time.realtimeSinceStartupAsDouble-began)*1000:F1}");
      yield return null;
     }
     if(!passed){
      Debug.LogWarning($"CLIMB failed {a.number} {k} {label} here={last:F3} target={check.target:F3} actual={no}/{floor}/{room} expected={check.level} remaining={residual:F2} hp={player.Health} limit={player.WarningCause}");break;
     }
     if(check.label?.EndsWith("-Inside")==true)seated++;
    }
    if(passed)complete++;
    csv.Flush();
    Debug.Log($"CLIMB {a.number} floors={a.top} laps={points.Count-1} confirmed={reads} length={travel:F2} step={maxRise:F3} pass={passed}");
   }
   player.rideControls=default;
   publicFloorPass=addresses==26&&addresses==ValleyTower.All.Length&&doors==16&&blocked==0&&complete==walked&&(scan||walked>0);
   Debug.Log($"PUBLIC REVIEW {complete}/{walked} shops={seated} scan={scan} pass={publicFloorPass} batch={batch} ticks={ticks}");
  }
 }
}
