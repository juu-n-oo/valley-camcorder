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
   if(BattleRules.Has("--theatre-turn")){
    // Use the actual deployment route; an editor-only visibility toggle
    // would not verify the switch or restoration of pre-hidden parts.
    var renders=new System.Collections.Generic.List<MeshRenderer>();
    renders.AddRange(player.world.GetComponentsInChildren<MeshRenderer>(true));
    foreach(var go in player.world.gameObject.scene.GetRootGameObjects())
     if(go.name=="02  Facilities and props")renders.AddRange(go.GetComponentsInChildren<MeshRenderer>(true));
    var prior=renders.ConvertAll(r=>r.forceRenderingOff);
    int pass=0;
    foreach(var target in new[]{true,true,false,true,false}){
     ValleyBlock.Select(target);
     if(!player.OpenTheatre(out var sheet)||sheet==null){Fail("switch");yield break;}
     int wrong=0,visible=0;
     for(int i=0;i<renders.Count;i++){
      var r=renders[i];
      if(!r||r.forceRenderingOff!=(target||prior[i]))wrong++;
      if(r&&!r.forceRenderingOff&&r.enabled&&r.gameObject.activeInHierarchy)visible++;
     }
     bool correct=renders.Count>1500&&wrong==0&&ValleyQuarter.Live==target&&
                  (target?visible==0:visible>1000);
     Debug.Log($"THEATRE audit={pass++} upper={target} total={renders.Count} visible={visible} wrong={wrong} pass={correct}");
     if(!correct){Fail("renderer state");yield break;}
    }
    ValleyBlock.Select(true);
   }
   player.StartValley(false);
   yield return null;
   var field=player.StrategicView;
   if(!ValleyQuarter.Live||!field||!field.Managed){Fail("installation");yield break;}
   var estate=ValleyQuarter.Site;
   var plan=estate.Sheet;
   field.PickRole(BattleRules.Has("--bear")?FieldRole.Bear:FieldRole.Rabbit);
   yield return snap;Save("02-Overview");
   bool ok=true;
   if(BattleRules.Has("--district-check")){
    int sections=0;long budget=0;
    foreach(var e in plan.geometry)if(e.kind=="District"){
     sections++;
     ok&=string.IsNullOrEmpty(e.bank)&&e.style==104;
    }
    foreach(var filter in estate.GetComponentsInChildren<MeshFilter>(true)){
     if(!filter.name.StartsWith("District "))continue;
     var renderer=filter.GetComponent<MeshRenderer>();
     ok&=renderer&&renderer.sharedMaterial&&renderer.sharedMaterial.shader.isSupported&&
         renderer.sharedMaterial.shader.name=="Valley/Neighbouring district"&&!filter.GetComponent<Collider>();
     if(filter.sharedMesh)budget+=filter.sharedMesh.GetIndexCount(0)/3;
    }
    ok&=sections>0&&budget>0;
    Debug.Log($"DISTRICT sections={sections} tris={budget} installed={ok}");
   }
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
   if(BattleRules.Has("--district-check")){
    var sky=player.GetComponent<ValleyWeather>();
    if(sky)sky.SetSky(ValleyWeather.Sky.Fair);
    yield return new WaitForSeconds(1.5f);
    var checks=new (string id,float x,float z,float yaw)[]{
     ("forest",-216,138,268),("south",-64,-17,180),("arcade",-157,-11,218),
     ("courts",214,137,84),("north",-64,275,-2),("bus",165,-12,119)
    };
    foreach(var c in checks){
     Vector3 at=new Vector3(c.x,0,c.z)+estate.transform.position;
     at.y=25;
     if(!Physics.Raycast(at,Vector3.down,out var ground,24,~0,QueryTriggerInteraction.Ignore)){
      Debug.LogError("District road missing "+c.id);ok=false;continue;
     }
     player.Warp(ground.point+Vector3.up*.05f,c.yaw,-6);
     for(int i=0;i<9;i++)yield return null;
     yield return snap;
     Save("District-"+c.id);
     Debug.Log($"DISTRICT view={c.id} at={(player.view.transform.position-estate.transform.position):F2} floor={ground.collider.name}");
    }
   }
   bool visit=BattleRules.Has("--tour-source");
   if(visit){
    var sky=player.GetComponent<ValleyWeather>();
    if(sky)sky.SetSky(ValleyWeather.Sky.Fair);
    yield return new WaitForSeconds(1.51f);
   }
   int stable=0,clear=0,advanced=0,moved=0,readable=0;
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
    if(visit){
     var lens=player.view;
     var p=lens.transform.position;
     var ray=lens.ViewportPointToRay(new Vector3(.5f,.5f,0));
     float nearest=999;
     string subject="Horizon";
     foreach(var h in Physics.RaycastAll(ray,255,player.interactionMask,QueryTriggerInteraction.Ignore)){
      if(h.distance<nearest&&!h.transform.IsChildOf(player.transform)){nearest=h.distance;subject=h.transform.name;}
     }
     // A legal capsule can still be looking straight into the parapet.
     // Score the view and the walk independently at every comparison stop.
     bool openLens=nearest>=1.28f&&player.Health>0&&lens.enabled&&!field.Active;
     if(openLens)readable++;
     else Debug.LogWarning($"STOP OCCLUDED {pose.time:0000} near={nearest:F2} subject={subject} HP={player.Health:F1}");
     var orient=lens.transform.rotation.eulerAngles;
     bool limited=field.Restricted(player.transform.position,false);
     Debug.Log($"CAMERA shot={pose.time:0000} side={home} restricted={limited} local={(p-estate.transform.position):F3} yaw={orient.y:F2} pitch={Mathf.DeltaAngle(0,orient.x):F2} fov={lens.fieldOfView:F2} aimed={nearest:F2} object={subject}");
    }
    var entry=player.transform.position;
    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up,run=false};
    yield return new WaitForSeconds(.32f);
    player.rideControls=default;yield return null;
    var travel=player.transform.position-entry;
    float along=Vector3.Dot(Quaternion.Euler(0,pose.yaw,0)*Vector3.forward,travel);
    if(along>.25f)advanced++;
    bool same=Mathf.Abs(travel.y)<.36f&&Mathf.Abs(stand.y-entry.y)<.24f&&player.Health>0;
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
    bool layout=blocks==23&&ValleyTower.All.Length==blocks+3&&blocks==balconies&&blocks==porches&&plan.steps?.Length>=216;
    ok&=layout;
    Debug.Log($"COURT catalog towers={blocks} glazed={balconies} entries={porches} rises={plan.steps?.Length/54} valid={layout}");
    foreach(var (label,x,y,z,yaw,pitch) in new[]{
      ("Gate",47f,10.558f,146f,270f,-10f),
      ("Entry",39.2f,10.571f,146f,270f,-4f),
      ("Tower",-6f,10.680f,146f,90f,-36f),
      ("Uphill",-126f,14.906f,162f,90f,-24f),
      ("WestDoor",-114f,14.927f,162f,90f,-7f),
      ("Ramp",4f,10.817f,176f,180f,11f),
      ("SouthRamp",-26f,10.410f,92f,0f,8f),
      ("Arcade",51f,9.722f,2f,0f,-9f),
      ("Stair",60f,9.675f,12f,0f,-13f),
      ("Upper",60f,13.070f,21.6f,-82f,0f),
      ("North",47f,10.672f,165f,12f,-13f),
      ("Garage",4f,6.728f,140f,18f,-4f),
      ("Parking",-21f,6.663f,129f,142f,0f),
      ("Coupling",17.5f,10.699f,159f,276f,0f),
      ("WestShop",-195f,11.535f,81f,0f,-9f),
      ("Gallery",-126f,10.545f,27f,90f,-27f),
      ("Schoolyard",-82f,17.444f,260f,214f,-5f),
      ("Civic",-82f,16.344f,218f,270f,-3f),
      ("Sports",-126f,17.664f,245f,270f,-7f),
      ("UpperStreet",-174f,13.971f,141f,180f,-13f),
      ("ParkingRows",108f,9.874f,53f,0f,-6f),
      ("Garden",47f,10.305f,88f,290f,-9f),
      ("LowerStreet",165f,10.104f,128f,174f,-11f)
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
   if(BattleRules.Has("--street-pairs")){
    // The numeric prefix is time in the separate reference recording.
    // Use the normal eye, gait and weapon camera. No survey lens override.
    var checks=new (string name,float x,float z,float yaw,float pitch)[]{
      ("0072-SouthAvenue",213.55f,101.97f,180,-7),
      ("0099-Market",213.94f,72.28f,180,-6),
      ("0126-Entrance",213.56f,14.79f,180,-4),
      ("0162-LowerEnd",211,-10.52f,269,-6),
      ("0212-Porch",36.89f,2.1f,12,-11),
      ("0290-Intake",-24,91.56f,14,-5),
      ("0336-Arcade",36.15f,5.52f,69,-5),
      ("0342-Canvas",62.86f,6.14f,290,-7),
      ("0405-Round",108,99.92f,205,-3),
      ("0458-Garden",2.21f,121,179,-4),
      ("0458-Bus",3.08f,97.94f,30,-4),
      ("0458-Bed",6.27f,98.46f,57,11),
      ("0458-Arrival",9.25f,108.64f,34,-6),
      ("0534-Lane",108,147,3,-10),
      ("0600-Step",-53.32f,144.7f,12,-1),
      ("0641-Rails",47,166,288,-32),
      ("0692-Canopy",-46.68f,-11.71f,-30,-9),
      ("0692-Reading",-53.28f,-17.21f,6,-11),
      ("0695-Warning",-86.55f,-12,270,6),
      ("0697-Windows",-48.99f,-5.977f,-13,-4),
      ("0698-Divide",-78.67f,-14.2f,346,-23),
      ("0698-Through",-54.67f,-5.93f,-1,-2),
      ("0701-Walk",-70,-12.36f,71,-3),
      ("0730-Hansol",-176,14.72f,53,-13),
      ("0768-Play",-174,78,27,-10),
      ("0825-Civic",-83,215.5f,161,-29),
      ("0907-Trees",-82,194,321,-6),
      ("0961-Fence",-63.66f,142,182,-2),
      ("1042-Signs",-125.61f,161,359,-7),
      ("1058-Corner",-217.06f,75.15f,52,-11),
      ("1083-Songgang",-216.85f,107.18f,0,-5),
      ("1103-Stop",-216.78f,235.48f,9,-2),
      ("1103-Kiosk",-214.73f,241.68f,29,-4),
      ("1115-Light",-123.29f,322.36f,120,-9),
      ("1115-Bay",-108.96f,308.32f,125,-5),
      ("1124-Boulevard",58.56f,323.1f,222,-4),
      ("1142-EastGate",214.84f,295.93f,167,-6),
      ("1153-Lamp",213.28f,261,180,-7),
      ("1168-School",213.91f,96.8f,180,-6),
      ("1191-Route",161,-10.46f,270,-3),
      ("1212-Overlook",128.43f,-10.54f,269,-8),
      ("1241-Gujeuk",-50.53f,-10.76f,269,-5)
    };
    int placed=0;
    foreach(var c in checks){
     float h=ValleyTower.StreetHeight(c.x,c.z);
     var expected=estate.transform.TransformPoint(new Vector3(c.x,h+.041f,c.z));
     if(!GroundStop(expected,out var stand,out float delta)){
      Debug.LogWarning($"STREET VIEW no ground {c.name}");continue;
     }
     player.Warp(stand,c.yaw,c.pitch);
     yield return null;yield return null;yield return null;yield return snap;
     var eye=player.view.transform;
     bool lensClear=delta<.26f&&Vector3.Distance(player.transform.position,stand)<.38f&&
       !Physics.Raycast(eye.position,eye.forward,.721f,player.interactionMask,QueryTriggerInteraction.Ignore);
     Debug.Log($"STREET VIEW {c.name} pos={stand-estate.transform.position:F2} delta={delta:F3} clear={lensClear}");
     Save("Street-"+c.name);
     if(lensClear)placed++;
    }
    ok&=placed==checks.Length;
    Debug.Log($"STREET PAIRS {placed}/{checks.Length}");
   }
   if(BattleRules.Has("--south-walk")){
    var sky=player.GetComponent<ValleyWeather>();
    if(sky)sky.SetSky(ValleyWeather.Sky.Fair);
    const float axis=-54.675f;
    int passes=0;
    // Start on the pavement and actually drive the normal player controls
    // from one street to the next. Don't snap the capsule to a path.
    foreach(int direction in new[]{1,-1}){
     float z=direction==1?-5.82f:16.02f;
     var start=estate.transform.TransformPoint(new Vector3(axis,ValleyTower.StreetHeight(axis,z)+.034f,z));
     if(!GroundStop(start,out var foot,out var delta)||delta>.25f)continue;
     player.Warp(foot,direction==1?0:180,0);
     yield return null;yield return null;
     float through=0,dev=0,step=0,clock=Time.time,last=player.transform.position.y;
     int sector=0;
     player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
     while(through<21.25f&&Time.time-clock<14&&player.Health>0&&!field.Active){
      yield return null;
      var pos=player.transform.position;
      through=direction*(pos.z-foot.z);
      dev=Mathf.Max(dev,Mathf.Abs(pos.x-foot.x));
      step=Mathf.Max(step,Mathf.Abs(pos.y-last));last=pos.y;
      if(sector<3&&through>3.6f+sector*6.85f){
       yield return snap;Save($"Reading-Walk-{direction}-{sector}");sector++;
      }
     }
     player.rideControls=default;yield return null;
     bool crossed=through>=21.25f&&dev<.65f&&step<.29f&&sector==3;
     Debug.Log($"SOUTH through={through:F2} run={direction} heightStep={step:F3} lateral={dev:F3} passed={crossed}");
     if(crossed)passes++;
    }
    int panes=0,removals=0,poles=0,ends=0,restored=0;
    var tested=new System.Collections.Generic.List<ValleyYardItem>();
    foreach(var item in estate.fittings){
     if(item.kind=="Utility"){poles++;ends+=item.CableCount;ok&=item.CableState(true);}
     if(item.kind!="Pane")continue;
     var window=estate.transform.InverseTransformPoint(item.transform.position);
     if(Mathf.Abs(window.z+3.248f)>.09f||window.x< -53.19f||window.x> -45.68f)continue;
     panes++;tested.Add(item);
     float z=-5.907f;
     var spot=estate.transform.TransformPoint(new Vector3(window.x,ValleyTower.StreetHeight(window.x,z)+.032f,z));
     if(!GroundStop(spot,out var landing,out var shift)||shift>.27f){
      Debug.LogError($"SOUTH no footing at {window:F3} gap={shift:F3}");continue;
     }
     var aim=Quaternion.LookRotation(item.transform.position-landing-Vector3.up*1.21f);
     player.Warp(landing,0,Mathf.DeltaAngle(0,aim.eulerAngles.x));
     yield return null;yield return null;yield return snap;
     var eye=player.view.transform.position;
     var v=(item.transform.position-eye).normalized;
     if(!Physics.Raycast(eye,v,out var hit,4.5f,player.interactionMask,QueryTriggerInteraction.Ignore)||
        !item.solids.Contains(hit.collider as BoxCollider)){
      Debug.LogError($"SOUTH blocked at {window:F3} by {hit.collider}");continue;
     }
     var pane=item.GetComponent<MeshRenderer>();
     if(!ReviewDrawn(pane)){Debug.LogError($"SOUTH pane not visible at {window:F3}");continue;}
     Save($"Reading-Window-{panes}-0");
     int bursts=player.Facilities.PaneChipCount;
     player.Facilities.BreachImpact(hit.collider,hit.point,v,item.toughness*2);
     yield return new WaitForSeconds(.11f);yield return snap;Save($"Reading-Window-{panes}-1");
     int cleared=0;
     // Test nine points inside this light, avoiding the fixed upper rail.
     for(int py=-1;py<=1;py++)for(int px=-1;px<=1;px++){
      var pos=item.transform.TransformPoint(new Vector3(.374f*px,py>0?.426f:py*.367f,0));
      var start=pos+item.transform.forward*.31f;
      if(Physics.Raycast(start,-item.transform.forward,out var back,3,player.interactionMask,QueryTriggerInteraction.Ignore)&&
       back.distance>1.125f&&back.distance<2.42f)cleared++;
     }
     bool spray=player.Facilities.PaneChipCount==bursts+1&&player.Facilities.PaneVaried;
     int changed=0,live=0;
     for(int layer=0;layer<2;layer++){
      var chips=player.Facilities.ReviewCutFace(layer,out int remaining);
      if(remaining>0&&ReviewDrawn(chips))changed++;
      live+=remaining;
     }
     Debug.Log($"SOUTH SLIVERS burst={player.Facilities.PaneChipCount-bursts} varied={player.Facilities.PaneVaried} live={live} visible={changed}/2");
     spray&=changed==2&&live>=6;
     bool cut=!pane.enabled&&!hit.collider.enabled&&item.state==ValleyYardItem.Condition.Removed;
     Debug.Log($"SOUTH GLASS at={window:F3} open={cleared}/9 removed={cut} chips={spray}");
     if(cleared==9&&cut&&spray)removals++;
    }
    estate.RestoreCourt();yield return null;
    foreach(var panel in tested)
     if(panel.GetComponent<MeshRenderer>().enabled&&panel.solids[0].enabled&&panel.Load==0)restored++;
    bool south=passes==2&&panes==6&&removals==6&&restored==6&&poles==18&&ends==32;
    Debug.Log($"SOUTH REVIEW passage={passes}/2 glass={removals}/{panes} restored={restored} masts={poles} anchors={ends} passed={south}");
    ok&=south;
   }
   if(BattleRules.Has("--corner-reflections")){
    yield return CheckCorners(estate,folder);
    ok&=cornerReady;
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
     if(e.kind=="CableRun"){
      var span=estate.transform.Find(e.kind+" "+n);
      var ends=e.group.Split('|');
      bool anchored=span&&span.TryGetComponent<MeshRenderer>(out var skin)&&skin.enabled&&
         ends.Length==2&&ends[0]!=ends[1]&&links.ContainsKey(ends[0])&&links.ContainsKey(ends[1]);
      if(!anchored){Debug.LogError("YARD suspended span missing support "+e.group);ok=false;}
      else seen.Add(e.id);
      continue;
     }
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
     bool front=ReviewDrawn(model)&&center.z>0&&Mathf.Abs(center.x-.5f)<.19f&&Mathf.Abs(center.y-.5f)<.23f&&Mathf.Abs(player.transform.position.y-stand.y)<.31f;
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
   if(BattleRules.Has("--yard-damage")){
    yield return ReviewYardDamage(estate,folder);
    ok&=yardDamageReady;
   }
   if(BattleRules.Has("--grove-path")){
    yield return ReviewCanopy(estate,folder);
    ok&=canopyPassed;
   }
   if(BattleRules.Has("--motor-pool")){
    yield return ReviewParking(estate,folder);
    ok&=parkingReady;
   }
   if(BattleRules.Has("--room-review")){
    yield return ReviewBlockConditions(estate,folder);
    ok&=micChecks;
   }
   if(BattleRules.Has("--tower-review")){
    yield return ReviewPublicFloors(folder);
    ok&=publicFloorPass;
   }
   if(BattleRules.Has("--lift-review")){
    yield return ReviewLifts(estate,folder);
    ok&=liftChecks;
   }
   if(BattleRules.Has("--gallery-test")){
    // Test both inclines at walking speed in each direction. No camera
    // proxy, transform correction or forced elevation after spawning.
    var bookmark=System.Array.Find(plan.shots,p=>p.time==2581);
    Vector3 datum=estate.transform.TransformPoint(ValleyQuarter.Point(bookmark.at));
    var wing=ValleyTower.Find(314);
    if(wing==null){Fail("gallery wing missing");yield break;}
    Vector3 Point(float u,float v){
     var p=wing.World(new Vector3(u,0,v),wing.first);
     p.y=datum.y;
     return p;
    }
    int passed=0;
    foreach(var (label,first,last) in new[]{
      ("Inbound",Point(-8,9),Point(-8,-9)),
      ("Return",Point(-8,-9),Point(-8,9)),
      ("Corner",Point(7,9),Point(7,-9)),
      ("Ramp",Point(7,-9),Point(7,9)),
      ("Link",Point(-8.6f,4.74f),Point(8.6f,4.74f)),
      ("Reverse",Point(8.6f,4.74f),Point(-8.6f,4.74f))})
    {
     if(!GroundStop(first,out var start,out var correction)||correction>1){
      Debug.LogWarning($"GALLERY no approach {label} correction={correction:F2}");continue;
     }
     var dir=(last-first).normalized;
     player.Warp(start,Quaternion.LookRotation(dir).eulerAngles.y,3);
     yield return null;yield return null;
     float t=Time.unscaledTime,progress=0,drift=0,lift=0,peak=0,len=(last-first).magnitude;
     var prev=player.transform.position;
     int captured=0;
     player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
     while(Time.unscaledTime-t<12&&progress<len-.21f){
      yield return null;
      var here=player.transform.position;
      progress=Vector3.Dot(here-first,dir);
      drift=Mathf.Max(drift,Mathf.Abs(Vector3.Dot(here-first,Vector3.Cross(Vector3.up,dir))));
      lift=Mathf.Max(lift,Mathf.Abs(here.y-prev.y));
      peak=Mathf.Max(peak,Mathf.Abs(datum.y-here.y));
      prev=here;
      if(captured<3&&progress>len*(.05f+captured*.36f)){
       yield return snap;Save("Gallery-"+label+"-"+(++captured));
      }
     }
     player.rideControls=default;yield return null;
     bool clearLine=progress>=len-.23f&&drift<.39f&&lift<.36f&&peak<1.39f;
     if(clearLine)passed++;
     Debug.Log($"GALLERY {label} travel={progress:F2}/{len:F2} drift={drift:F3} lift={lift:F3} delta={peak:F3} walk={clearLine}");
    }
    ok&=passed==6;
    Debug.Log($"GALLERY WORK {passed}/6");
   }
   if(BattleRules.Has("--garage-drive")){
    yield return ReviewRamps(estate,folder);
    ok&=garagePass;
   }
   int total=stamp==0?plan.shots.Length:1;
   ok&=stable==total&&advanced==total&&(!visit||readable==total)&&clear==total;
   Debug.Log($"BLOCK TOUR {total} found={stable} direct={clear} moved={moved} advanced={advanced} openLens={readable} seconds={Time.unscaledTime-started:F1} pass={ok}");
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
