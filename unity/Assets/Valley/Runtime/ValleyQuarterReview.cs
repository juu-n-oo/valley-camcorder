using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
 public sealed partial class ValleyTape
 {
  IEnumerator ReviewBlock(string folder)
  {
   Application.runInBackground=true;
   player.rideTest=true;
   var snap=new WaitForEndOfFrame();
   void Save(string label)=>SaveIndexFrame(folder,"Block-"+label,null);
   void Fail(string step){Debug.LogError("BLOCK FAIL "+step);Application.Quit(1);}
   ValleyBlock.Select(true);
   BattleRules.Selection=BattleRules.Settings();
   Open(Page.Maps);yield return snap;Save("00-Menu");
   Open(Page.Battle);yield return snap;Save("01-Lobby");
   player.StartValley(false);
   yield return null;
   var field=player.StrategicView;
   if(!ValleyQuarter.Live||!field||!field.Managed){Fail("installation");yield break;}
   var estate=ValleyQuarter.Site;
   var plan=estate.Sheet;
   field.PickRole(BattleRules.Has("--bear")?FieldRole.Bear:FieldRole.Rabbit);
   yield return snap;Save("02-Overview");
   bool ok=true;
   foreach(var p in plan.sites)
   {
    var at=field.MarkerFor(p.key);
    bool ground=field.FindSpawn(at,out var foot);
    float error=Vector2.Distance(new Vector2(at.x-estate.transform.position.x,at.z-estate.transform.position.z),new Vector2(p.x,p.z));
    Debug.Log($"BLOCK POST {p.key} at={at:F2} foot={foot:F2} delta={error:F2} permit={p.permit} safe={ground}");
    ok&=ground&&error<.075f;
   }
   string home=BattleRules.Has("--north-east")?"NE HQ":"SW HQ";
   if(!field.Choose(home,false)||!field.Deploy()){Fail("deploy "+home);yield break;}
   float timeout=Time.realtimeSinceStartup+80;
   while(field.Active&&Time.realtimeSinceStartup<timeout)yield return null;
   if(field.Active||!player.view.enabled||!field.MatchLive){Fail("arrival");yield break;}
   player.EndPhone(false);
   yield return snap;Save("03-Ground");
   field.OpenSurvey=true;yield return null;yield return snap;Save("04-Survey");field.OpenSurvey=false;
   if(BattleRules.Has("--light-chart")){
    var sky=player.GetComponent<ValleyWeather>();
    var tap=player.view.gameObject.AddComponent<ValleyMixTap>();tap.StartTap(44);
    foreach(var stage in new[]{ValleyWeather.Sky.Honey,ValleyWeather.Sky.Whiteout,ValleyWeather.Sky.Monsoon,ValleyWeather.Sky.Fair}){
     sky.SetSky(stage);
     yield return new WaitForSeconds(1.4f);
     yield return snap;
     Save("Sky"+stage);
     Debug.Log($"BLOCK SKY {stage} fog={RenderSettings.fogDensity:F5} ambient={RenderSettings.ambientIntensity:F2} sun={RenderSettings.sun.intensity:F2} at={player.view.transform.position} sources={player.sound.Ear:F2}");
    }
    tap.Flush(System.IO.Path.Combine(folder,"Courtyard.wav"));
    Destroy(tap);
   }
   int stable=0,clear=0,advanced=0,moved=0;
   int.TryParse(BattleRules.Param("--block-time"),out int stamp);
   float started=Time.unscaledTime;
   foreach(var pose in plan.shots)
   {
    if(stamp!=0&&pose.time!=stamp)continue;
    var origin=estate.transform.TransformPoint(ValleyQuarter.Point(pose.at));
    if(!GroundStop(origin,out var stand,out var delta)){
     Debug.LogWarning($"STOP {pose.time:0000} {pose.label} cannot stand {origin:F2}");continue;
    }
    stable++;
    if(delta<.26f)clear++;else moved++;
    player.Warp(stand,pose.yaw,-4);
    yield return null;yield return null;yield return null;
    yield return snap;
    Save("S"+pose.time.ToString("0000"));
    var entry=player.transform.position;
    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up,run=false};
    yield return new WaitForSeconds(.32f);
    player.rideControls=default;yield return null;
    var travel=player.transform.position-entry;
    float along=Vector3.Dot(Quaternion.Euler(0,pose.yaw,0)*Vector3.forward,travel);
    if(along>.25f)advanced++;
    bool same=Mathf.Abs(travel.y)<.95f&&Mathf.Abs(stand.y-entry.y)<.48f;
    ok&=same;
    Debug.Log($"STOP {pose.time:0000} {pose.label} plan={(origin-estate.transform.position):F2} foot={(stand-estate.transform.position):F2} correction={delta:F2} eye={(player.view.transform.position.y-player.transform.position.y):F2} walk={along:F2} lift={travel.y:F2} same={same}");
   }
   if(BattleRules.Has("--court-views")){
    var weather=player.GetComponent<ValleyWeather>();
    if(weather)weather.SetSky(ValleyWeather.Sky.Fair);
    int blocks=0,balconies=0,porches=0;
    foreach(var e in plan.geometry){
     if(e.kind=="Block")blocks++;
     if(e.kind=="Balcony")balconies++;
     if(e.kind=="Porch")porches++;
    }
    bool layout=blocks==21&&blocks==balconies&&blocks==porches&&plan.steps?.Length>=216;
    ok&=layout;
    Debug.Log($"COURT catalog towers={blocks} glazed={balconies} entries={porches} rises={plan.steps?.Length/54} valid={layout}");
    foreach(var (label,x,y,z,yaw,pitch) in new[]{
      ("Gate",69f,10.335f,121f,18f,-10f),
      ("Entry",71.3f,10.345f,125.35f,3f,4f),
      ("Tower",48f,10.354f,109f,16f,-36f),
      ("Uphill",-103f,14.250f,145f,96f,-24f),
      ("WestDoor",-94f,13.984f,138f,88f,-7f),
      ("Ramp",4f,10.778f,176f,180f,11f),
      ("SouthRamp",-26f,10.325f,92f,0f,8f),
      ("Arcade",51f,9.646f,2f,0f,-9f),
      ("Stair",60f,9.675f,12f,0f,-13f),
      ("Upper",60f,13.070f,21.6f,-82f,0f),
      ("North",51f,10.618f,165f,12f,-13f),
      ("Garage",4f,6.728f,140f,18f,-4f),
      ("Parking",-21f,6.663f,129f,142f,0f),
      ("Coupling",23f,10.649f,159f,276f,0f),
      ("WestShop",-168f,12.196f,101f,40f,-9f),
      ("Gallery",-94f,12.388f,101f,-37f,-27f)
    }){
     var from=estate.transform.TransformPoint(new Vector3(x,y,z));
     if(!GroundStop(from,out var stand,out var offset)){ok=false;Debug.LogWarning($"COURT STOP cannot stand {label} at={from}");continue;}
     player.Warp(stand,yaw,pitch);
     yield return null;yield return null;yield return null;yield return snap;
     Save("Court-"+label);
     bool arrived=Mathf.Abs(player.transform.position.y-stand.y)<.45f;
     Debug.Log($"COURT STOP {label} eye={(player.view.transform.position-estate.transform.position):F2} correction={offset:F2} floor={arrived}");
     ok&=arrived;
    }
   }
   if(BattleRules.Has("--yard-views")){
    int groups=0,examined=0,visible=0,unknown=0;
    var seen=new System.Collections.Generic.HashSet<int>();
    var ground=estate.transform.Find("Architectural limits");
    var links=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<Transform>>();
    for(int n=0;n<plan.volumes.Length;n++){
     var v=plan.volumes[n];
     if(v.group==null||!v.group.Contains('/'))continue;
     if(!links.TryGetValue(v.group,out var list))links[v.group]=list=new();
     list.Add(ground.GetChild(n));
    }
    bool FindStop(Transform frame,Bounds bounds,System.Collections.Generic.List<Transform> solids,out Vector3 foot,out Quaternion pose){
     float height=player.view.transform.position.y-player.transform.position.y;
     height=Mathf.Clamp(height,.67f,1.34f);
     float distance=Mathf.Clamp(1.86f*bounds.extents.magnitude,1.11f,10);
     var aim=bounds.center;
     for(int i=0;i<36;i++){
      var turn=(i%2==0?1:-1)*(i/2%9)*20-21;
      var dir=Quaternion.Euler(0,turn,0)*frame.forward;
      var spot=aim+dir*(distance*(i<18?1:.78f));
      spot.y=frame.position.y;
      if(!GroundStop(spot,out var step,out var off)||off>1.14f)continue;
      var eye=step+Vector3.up*height;
      var heading=aim-eye;
      if(heading.sqrMagnitude<.31f)continue;
      bool clear=true;
      foreach(var hit in Physics.RaycastAll(eye,heading.normalized,heading.magnitude,player.interactionMask,QueryTriggerInteraction.Ignore))
       if(!solids.Contains(hit.transform)&&!hit.transform.IsChildOf(player.transform)){clear=false;break;}
      if(!clear)continue;
      foot=step;pose=Quaternion.LookRotation(heading);return true;
     }
     foot=Vector3.zero;pose=Quaternion.identity;return false;
    }
    for(int n=0;n<plan.geometry.Length;n++){
     var e=plan.geometry[n];
     if(string.IsNullOrEmpty(e.group)||!e.group.Contains('/'))continue;
     var tr=estate.transform.Find(e.kind+" "+n);
     if(!tr||!tr.TryGetComponent<MeshRenderer>(out var model)||!links.TryGetValue(e.group,out var supports)){
      Debug.LogError($"YARD separate collision or model {e.group}");ok=false;unknown++;continue;
     }
     groups++;
     if(seen.Contains(e.id))continue;
     if(!FindStop(tr,model.bounds,supports,out var stand,out var angle))continue;
     seen.Add(e.id);examined++;
     var rot=angle.eulerAngles;
     player.Warp(stand,rot.y,Mathf.DeltaAngle(0,rot.x));
     yield return null;yield return null;yield return null;yield return snap;
     var center=player.view.WorldToViewportPoint(model.bounds.center);
     bool front=model.isVisible&&center.z>0&&Mathf.Abs(center.x-.5f)<.19f&&Mathf.Abs(center.y-.5f)<.23f&&Mathf.Abs(player.transform.position.y-stand.y)<.31f;
     if(front)visible++;
     Debug.Log($"YARD {e.group} catalog={e.id} screen={center:F2} floor={(stand-estate.transform.position):F2} front={front}");
     Save("Yard-"+e.kind+"-"+e.id);
    }
    var remaining=new System.Collections.Generic.HashSet<int>();
    foreach(var e in plan.geometry)
     if(!string.IsNullOrEmpty(e.group)&&e.group.Contains('/')&&!seen.Contains(e.id))remaining.Add(e.id);
    bool coverage=groups>=240&&visible==examined&&examined>=24&&remaining.Count==0&&unknown==0;
    Debug.Log($"YARD groups={groups} shots={examined} visible={visible} unseen={string.Join(",",remaining)} unlinked={unknown} pass={coverage}");
    ok&=coverage;
   }
   if(BattleRules.Has("--grove-path")){
    yield return ReviewCanopy(estate,folder);
    ok&=canopyPassed;
   }
   if(BattleRules.Has("--motor-pool")){
    yield return ReviewParking(estate,folder);
    ok&=parkingReady;
   }
   int total=stamp==0?plan.shots.Length:1;
   ok&=stable==total&&advanced>total*.8f;
   Debug.Log($"BLOCK TOUR {total} found={stable} direct={clear} moved={moved} advanced={advanced} seconds={Time.unscaledTime-started:F1} pass={ok}");
   Application.Quit(ok?0:1);
  }

  bool GroundStop(Vector3 expected,out Vector3 foot,out float delta)
  {
   for(int i=0;i<97;i++)
   {
    int ring=(i+11)/12;
    var point=expected+Quaternion.Euler(0,i*30+ring*13,0)*Vector3.forward*(ring*.55f);
    if(!Physics.Raycast(point+Vector3.up*.73f,Vector3.down,out var h,1.68f,player.interactionMask,QueryTriggerInteraction.Ignore)
     ||h.normal.y<.7f||!h.collider.TryGetComponent<ValleySurface>(out var floor)
     ||floor.bank is not ("asphalt" or "outdoorPath" or "terrain" or "indoorStone" or "outdoorStone"))continue;
    if(Physics.CheckCapsule(h.point+Vector3.up*.32f,h.point+Vector3.up*1.43f,.27f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
    foot=h.point;delta=Vector3.Distance(foot,expected);return true;
   }
   delta=-1;foot=default;return false;
  }
 }
}
