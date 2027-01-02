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
   if(BattleRules.Has("--road-test"))player.valleyPopulation=0;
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
    var edge=estate.transform.Find("Beyond");
    long faces=0;
    var extent=new Bounds(Vector3.zero,Vector3.zero);
    if(edge)foreach(var part in edge.GetComponentsInChildren<MeshFilter>()){
     if(!part.sharedMesh){ok=false;continue;}
     var r=part.GetComponent<MeshRenderer>();
     ok&=r&&r.sharedMaterial&&r.sharedMaterial.shader.isSupported&&!part.GetComponent<Collider>();
     extent.Encapsulate(part.sharedMesh.bounds);
     faces+=part.sharedMesh.GetIndexCount(0)/3;
    }
    var horizon=edge?edge.Find("Horizon"):null;
    ok&=edge&&horizon&&horizon.childCount>0&&!horizon.GetComponentInChildren<Collider>()&&
     faces>0&&faces<710000&&extent.min.x< -49000&&extent.min.z< -49000&&extent.max.x>49000&&extent.max.z>49000;
    Debug.Log($"OUTSKIRTS sections={edge?.childCount} tris={faces} boundary={extent} live={ok}");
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
   if(BattleRules.Has("--road-test")){yield return ReviewRoads(estate,folder);yield break;}
   if(BattleRules.Has("--gallery-review")){yield return ReviewGallery(folder);yield break;}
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
    if(BattleRules.Has("--rim-tour")){
     var lens=player.view.transform;var origin=lens.position;var angle=lens.rotation;
     if(BattleRules.Has("--review-surface")){
      foreach(var tick in new[]{0,90,180,270}){
       lens.SetPositionAndRotation(estate.transform.position+new Vector3(0,121,148),Quaternion.Euler(15,tick,0));
       Save("Overbuild-"+tick);
      }
      lens.SetPositionAndRotation(origin,angle);
     }
     Debug.Log("BLOCK BOUNDARY "+(ok?"PASS":"FAIL"));
     Application.Quit(ok?0:1);yield break;
    }
   }
   if(BattleRules.Has("--lobby-return")){
    yield return ReviewAccess(estate,folder);
    ok&=lobbyWalked;
   }
   if(BattleRules.Has("--well-tour")){
    yield return ReviewWell(estate,folder);
    ok&=wellPass;
   }
   bool visit=BattleRules.Has("--tour-source");
   if(visit){
    var sky=player.GetComponent<ValleyWeather>();
    if(sky)sky.SetSky(ValleyWeather.Sky.Fair);
    yield return new WaitForSeconds(1.51f);
   }
   if(BattleRules.Has("--contact-turn")){
    // Reproduce the original failed 02:11 camera while retaining the
    // unobstructed door as the normal tour stop. Approach with real input.
    var a=estate.transform.TransformPoint(39.83f,ValleyTower.StreetHeight(39.83f,148.81f)+.041f,148.81f);
    var b=estate.transform.TransformPoint(3,ValleyTower.StreetHeight(3,173)+.041f,173);
    if(!GroundStop(a,out var beside,out float e)||e>.18f||
       !GroundStop(b,out var ramp,out float r)||r>.18f){
     Debug.LogError("CONTACT TURN expected positions obstructed");ok=false;
    }else foreach(string action in new[]{"warp","turn"}){
     player.rideControls=default;
     player.Equipment.BeginContactTurn(action);
     player.Warp(beside,356,-4);
     yield return null;yield return null;yield return null;yield return snap;
     Save("Contact-"+action+"-A");
     player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
     yield return new WaitForSeconds(.32f);
     player.rideControls=default;yield return null;
     var lens=player.view;
     float travel=(player.transform.position-beside).magnitude;
     var aim=lens.ViewportPointToRay(new Vector3(.5f,.5f,0));
     float range=999;
     string obstacle="";
     foreach(var hit in Physics.RaycastAll(aim,3,player.interactionMask,QueryTriggerInteraction.Ignore)){
      if(hit.transform.IsChildOf(player.transform)||hit.distance>=range)continue;
      range=hit.distance;obstacle=hit.collider.name;
     }
     if(action=="warp")player.Warp(ramp,174,-4);
     for(int frame=1;frame<=17;frame++){
      if(action=="turn"){
       float delta=Mathf.DeltaAngle(player.transform.eulerAngles.y,174);
       player.rideControls=new ValleyPlayer.Controls{look=new Vector2(Mathf.Clamp(delta,-46,46)/2.14f,0)};
      }
      yield return null;
      if(frame==1||frame==3||frame==5||frame==7||frame==11||frame==17){
       yield return snap; Save($"Contact-{action}-{frame:00}");
      }
     }
     player.rideControls=default;
     float error=Mathf.Abs(Mathf.DeltaAngle(player.transform.eulerAngles.y,174));
     bool pass=travel>.23f&&range<.48f&&error<3&&player.Health>0;
     Debug.Log($"CONTACT TURN position={action} move={travel:F3} gap={range:F3} near={obstacle} yawError={error:F2} pass={pass}");
     ok&=pass;
     player.Equipment.EndContactTurn();
     yield return null;
    }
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
    float angle=pose.time switch {473=>6,792=>12,3488=>11,_=>-4};
    player.Warp(stand,pose.yaw,angle);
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
   if(BattleRules.Has("--walk-boundary")){
    int spans=0,slits=0,runs=0;
    Physics.SyncTransforms();
    foreach(var item in estate.fittings){
     if(item.kind!="Masonry"||!item.key.StartsWith("Masonry/S",System.StringComparison.Ordinal))continue;
     spans++;
     // One vertical, its two open spaces, and the solid footing directly
     // below. Use actual colliders rather than the driving envelope.
     bool Solid(float at,float h){
      var t=item.transform;
      var ray=new Ray(t.TransformPoint(at,h,.56f),-t.forward);
      return Physics.Raycast(ray,out var hit,1.09f,player.interactionMask,QueryTriggerInteraction.Ignore)&&
       hit.collider.TryGetComponent<ValleyYardContact>(out var target)&&target.item==item;
     }
     float bar=-1.106f+2.588f*12/17;
     if(Solid(bar,1.65f)&&!Solid(bar+.076f,1.65f)&&!Solid(bar-.076f,1.65f)&&Solid(bar,.975f))slits++;
     else Debug.LogWarning($"BORDER apertures missing {item.key}");
    }
    var routes=new (string id,float x,float z,float yaw,float length)[]{
     ("Court",-166.18f,266.57f,90,32.1f),("Market",-209.53f,108.4f,0,72.5f),
     ("Stone",11.63f,299.76f,90,57.3f),("Play",121.385f,233.27f,0,21.62f)
    };
    if(BattleRules.Has("--walk-avenue")){
     routes=new (string id,float x,float z,float yaw,float length)[]{
      ("NorthMouth",-218,273,0,26.25f),("CentreMouth",-64,273,0,26.25f),("SouthMouth",216,273,0,26.25f),
      ("Scroll",-102,299.62f,90,30.9f),("Turning",-70,300.3f,90,19.3f),("Green",109,299.7f,90,88.1f)
     };
    }
    foreach(var c in routes){
     var dir=Quaternion.Euler(0,c.yaw,0)*Vector3.forward;
     var at=estate.transform.TransformPoint(new Vector3(c.x,ValleyTower.StreetHeight(c.x,c.z)+.045f,c.z));
     if(!GroundStop(at,out var foot,out var error)||error>.25f){
      Debug.LogError($"BORDER blocked at {c.id} {error:F2}");continue;
     }
     player.Warp(foot,c.yaw,-4);
     yield return null;yield return null;
     int frame=0;
     float start=Time.time,along=0,drift=0,last=player.transform.position.y,rise=0;
     player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
     while(Time.time-start<c.length*.97f+3&&along<c.length&&player.Health>0&&!field.Active){
      yield return null;
      var pos=player.transform.position;
      along=Vector3.Dot(dir,pos-foot);
      drift=Mathf.Max(drift,Mathf.Abs(Vector3.Dot(Vector3.Cross(dir,Vector3.up),pos-foot)));
      rise=Mathf.Max(rise,Mathf.Abs(last-pos.y));last=pos.y;
      if(frame<5&&along>(.043f+frame*.192f)*c.length){
       yield return snap;
       Save($"Border-{c.id}-{frame}");
       Debug.Log($"BORDER SHOT {c.id} {frame++} eye={player.view.transform.position-estate.transform.position:F3} yaw={player.view.transform.eulerAngles.y:F2}");
      }
     }
     player.rideControls=default;
     yield return null;
     bool completed=along>=c.length&&drift<.54f&&rise<.29f&&frame==5;
     if(completed)runs++;
     Debug.Log($"BORDER WALK {c.id} advanced={along:F2}/{c.length} lateral={drift:F3} step={rise:F3} frames={frame} passed={completed}");
    }
    bool complete=slits==25&&slits==spans&&runs==routes.Length;
    Debug.Log($"BORDER checked={slits}/{spans} runs={runs}/{routes.Length} pass={complete}");
    ok&=complete;
   }
   if(BattleRules.Has("--street-pairs")){
    // The numeric prefix is time in the separate reference recording.
    // Use the normal eye, gait and weapon camera. No survey lens override.
    var checks=new (string name,float x,float z,float yaw,float pitch)[]{
      ("0072-SouthAvenue",214.2f,232.5f,180,-8),
      ("0099-Market",214.74f,52.56f,181,-8),
      ("0126-Entrance",214.9f,-10.08f,180,-7),
      ("0162-LowerEnd",63.34f,-10.89f,271,-5),
      ("0212-Porch",46.02f,170.4f,331,-7),
      ("0290-Intake",-60.91f,35.61f,311,-9),
      ("0336-Approach",39.45f,30.82f,268,-5),
      ("0336-Arcade",36.15f,5.52f,69,-5),
      ("0342-Awnings",16.59f,30.74f,90,-6),
      ("0342-Canvas",62.86f,6.14f,290,-7),
      ("0405-Round",107.92f,160.19f,323,-9),
      ("0458-Median",90.39f,206.72f,104,-8),
      ("0458-Garden",6.11f,86.71f,15,-4),
      ("0458-Bus",3.08f,97.94f,30,-4),
      ("0458-Bed",6.27f,98.46f,57,11),
      ("0458-Arrival",9.25f,108.64f,34,-6),
      ("0534-Lane",106.64f,40.19f,353,-6),
      ("0600-Step",144.2f,13.22f,102,-9),
      ("0641-Rails",145.28f,195.41f,256,-25),
      ("0692-Canopy",-56.18f,-19.36f,8,-8),
      ("0692-Reading",-53.28f,-17.21f,6,-11),
      ("0695-Warning",-73.32f,-11.35f,280,6),
      ("0697-WestLine",-91,-10.6f,280,-4),
      ("0697-Windows",-49.01f,-6.64f,-12,-5),
      ("0698-Cross",-94.45f,-11.92f,349,-16),
      ("0698-Divide",-94.37f,-17.2f,347,-11),
      ("0698-Through",-54.67f,-5.93f,-1,-2),
      ("0701-Walk",-94.45f,-11.92f,281,-11),
      ("0730-Hansol",-84.82f,-1.5f,216,-12),
      ("0768-Play",-84.2f,234.43f,351,-4),
      ("0825-Civic",-116.11f,118.65f,142,-23),
      ("0907-Trees",-123.9f,-1.72f,179,-5),
      ("0961-Fence",-124.1f,89.46f,180,-4),
      ("1042-Signs",-175.02f,161.51f,180,-8),
      ("1058-Corner",-217.01f,115.4f,57,-9),
      ("1083-Songgang",-216.4f,15.87f,0,-5),
      ("1103-Crossroad",-218.67f,282.49f,13,-5),
      ("1103-Stop",-217.06f,261.84f,6,-6),
      ("1103-Kiosk",-214.73f,241.68f,29,-4),
      ("1115-Light",-132.92f,322.42f,126,-6),
      ("1115-Bay",-108.96f,308.32f,125,-5),
      ("1124-Boulevard",-78.7f,321.65f,211,-6),
      ("1142-EastGate",214.84f,295.93f,167,-6),
      ("1153-Lamp",214.37f,139.19f,183,-7),
      ("1168-School",213.92f,7.92f,180,-6),
      ("1188-Shop",35.41f,-10.7f,316,-10),
      ("1191-Route",-9.27f,-10.55f,269,-4),
      ("1212-Overlook",-94.45f,-11.92f,269,-4),
      ("1240-West",-218.48f,-13.23f,182,-6),
      ("1241-Gujeuk",-218.52f,-13.29f,142,-6)
    };
    // Poses measured while the recorded view was stationary for one second.
    // Rotate geographic bearings into the neighbourhood's road axes. The
    // western curb is inset in the playable quarter. Remain on safe ground.
    if(BattleRules.Has("--street-bearings")){
     var bearings=new (string name,float x,float z,float yaw,float pitch)[]{
      ("0053-View",218.1f,256.6f,215.37f,-12.63f),
      ("0059-View",218.1f,256.6f,12.32f,-8.9f),
      ("0071-View",218.1f,232.6f,188.75f,-5.74f),
      ("0119-View",213.9f,7.3f,182.34f,-17.67f),
      ("0130-View",213.9f,-14.5f,325.38f,-25.11f),
      ("0148-View",112.4f,-13f,283.06f,-10.65f),
      ("0172-View",57.2f,-13.9f,313.11f,-2.88f),
      ("0188-View",43.6f,29.5f,318.11f,-5.56f),
      ("0195-View",44.8f,80.9f,358.88f,-11.27f),
      ("0235-View",-6.1f,211.4f,1.81f,-10.75f),
      ("0256-View",-62.8f,193.9f,335.11f,-2.91f),
      ("0270-View",-63.3f,170.7f,293.48f,5.2f),
      ("0275-View",-63.3f,170.7f,200.86f,8.37f),
      ("0322-View",-0.4f,28.8f,143.58f,-15.08f),
      ("0348-View",29.9f,28.5f,357.87f,7.33f),
      ("0369-View",45.5f,122.3f,119.88f,-23.77f),
      ("0414-View",102.2f,239.5f,353.29f,3.34f),
      ("0433-View",88.9f,151f,6.2f,1.82f),
      ("0443-View",86.9f,175.1f,41.24f,-7.72f),
      ("0459-View",87.7f,206.7f,94.99f,-10.52f),
      ("0462-View",87.7f,206.7f,23.99f,-1.78f),
      ("0468-View",86.1f,162.2f,178.3f,-6.92f),
      ("0495-View",84.1f,79.2f,184.4f,7.45f),
      ("0501-View",89.36f,50.1f,85.22f,-11.97f),
      ("0564-View",166.8f,239.7f,159.09f,-7.84f),
      ("0722-View",-85.2f,59.9f,76.25f,-5.58f),
      ("0777-View",-83f,270.5f,74.23f,4.83f),
      ("0810-View",-85.2f,124f,173.43f,-6.41f),
      ("0865-View",-84.3f,202.4f,234.64f,-25.07f),
      ("0901-View",-122.4f,82.6f,207.09f,-20.4f),
      ("0911-View",-119.1f,-14.3f,288.9f,-15.71f),
      ("0922-View",-121.9f,58.4f,280.93f,-13.3f),
      ("0932-View",-139.7f,78f,3.62f,-6.76f),
      ("0978-View",-84.8f,194.5f,278.06f,-4.81f),
      ("0994-View",-176.7f,114.8f,191.54f,-17.73f),
      ("1073-View",-220f,10.9f,183.44f,-12.23f),
      ("1108-View",-198.1f,298.4f,160.31f,-22.53f),
      ("1113-View",-132.9f,298.9f,98.08f,-21.09f),
      ("1121-View",-78.7f,298.6f,90.17f,-18.78f),
      ("1197-View",-9.2f,-14.9f,44.11f,-17.97f),
      ("1209-View",-94.6f,-14f,264.79f,-9.21f),
      ("1244-View",-220f,-14.1f,2.07f,-9.22f)
     };
     int first=checks.Length;
     System.Array.Resize(ref checks,first+bearings.Length);
     System.Array.Copy(bearings,0,checks,first,bearings.Length);
    }
    if(BattleRules.Has("--street-lanes")){
     // Preserve the first survey views for independent comparison. The
     // alternative stands are identified explicitly, never scored instead.
     var lanes=new (string name,float x,float z,float yaw,float pitch)[]{
      ("0059-Lane",213.25f,246.2f,8f,-8.9f),
      ("0119-Lane",214.12f,20.7f,185f,-17.67f),
      ("0188-Lane",47.23f,31.91f,317f,-5.56f),
      ("0256-Lane",-2.69f,139.67f,24f,-2.91f),
      ("0270-Lane",4.2f,179.68f,274f,5.2f),
      ("0275-Lane",4f,179.24f,197f,8.37f),
      ("0322-Lane",4f,22.6f,141f,-15.08f),
      ("0348-Lane",41.55f,4.54f,9f,1.8f),
      ("0369-Lane",4.89f,135.7f,118f,4.8f),
      ("0414-Lane",108.3f,239.5f,353.29f,3.34f),
      ("0443-Lane",107.32f,175.1f,41.24f,-7.72f),
      ("0459-Lane",107.06f,206.7f,94.99f,-10.52f),
      ("0462-Lane",107.06f,206.7f,23.99f,-1.78f),
      ("0468-Lane",108.21f,162.2f,178.3f,-6.92f),
      ("0495-Lane",108.07f,79.2f,184.4f,7.45f),
      ("0501-Lane",108.71f,50.1f,85.22f,-11.97f),
      ("0722-Lane",-86.4f,62f,76.25f,-5.58f),
      ("0777-Lane",-82.78f,264f,74.23f,4.83f),
      ("0865-Lane",-89.06f,202.64f,234.64f,-25.07f),
      ("0922-Lane",-120.53f,54.7f,79f,-1f),
      ("0932-Lane",-138.7f,77.86f,309f,1f),
      ("1108-Lane",-193.91f,300.11f,96f,-6f),
      ("1113-Lane",-128.74f,300.22f,98f,-7f),
      ("1121-Lane",-76.57f,300.06f,91f,-6f),
      ("1197-Lane",3.3f,-13.25f,43f,-9f),
      ("0479-Walk",107.83f,119.03f,2f,13f),
      ("0481-Walk",108.17f,123.85f,1f,18f),
      ("0483-Walk",107.81f,127.89f,2f,22f),
      ("0488-Walk",108.32f,139.27f,357f,7f),
      ("0785-Walk",-64.22f,176.38f,188f,9f),
      ("0788-Walk",-64.02f,171.99f,290f,5f),
      ("0789-Walk",-63.21f,171.75f,195f,17f),
      ("0790-Walk",-64f,170.08f,185f,14f),
      ("0794-Walk",-63.9f,158.81f,177f,2f),
      ("3460-Walk",-143.51f,94.82f,198f,13f),
      ("3475-Walk",-143.12f,92.8f,225f,18f),
      ("3490-Walk",-144.01f,95.88f,242f,16f),
      ("4169-Walk",58.33f,299.69f,95f,6f),
      ("4190-Walk",118.56f,299.8f,92f,3f),
      ("4292-Walk",202.65f,298.91f,73f,12f),
      ("4385-Walk",204.72f,300.61f,3f,6f),
     };
     int site=checks.Length;
     System.Array.Resize(ref checks,site+lanes.Length);
     System.Array.Copy(lanes,0,checks,site,lanes.Length);
    }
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
     Vector3 angles=eye.eulerAngles;
     float heading=Mathf.DeltaAngle(c.yaw,angles.y),tilt=Mathf.DeltaAngle(c.pitch,angles.x);
     Debug.Log($"STREET VIEW {c.name} pos={stand-estate.transform.position:F2} delta={delta:F3} clear={lensClear} live={player.Health>0} yawError={heading:F2} pitchError={tilt:F2} fov={player.view.fieldOfView:F2}");
     Save("Street-"+c.name);
     if(lensClear&&player.Health>0)placed++;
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
    // A booth or shelter's glass is hit-tested separately. For camera placement
    // include its live panes in the frame's support checks as well.
    foreach(var fitting in estate.fittings)
     if(fitting.kind=="Pane"&&fitting.PaneFrame&&links.TryGetValue(fitting.PaneFrame.key,out var rails))
      rails.Add(fitting.transform);
    bool FindStop(Transform frame,Bounds bounds,System.Collections.Generic.List<Transform> solids,out Vector3 foot,out Quaternion pose){
     float height=player.view.transform.position.y-player.transform.position.y;
     height=Mathf.Clamp(height,.67f,1.34f);
     float distance=Mathf.Clamp(1.86f*bounds.extents.magnitude,1.11f,10);
     var aim=bounds.center;
     // A bus shelter pane pivots at the middle of the glass, above
     // the floor probe's reach. Use the installed frame's sill datum for
     // the feet while still targeting the centre of the selected pane.
     float floorY=frame.position.y;
     if(frame.TryGetComponent<ValleyYardItem>(out var unit)&&unit.kind=="Pane"&&unit.PaneFrame)
      floorY=unit.PaneFrame.transform.position.y;
     foreach(var step in YardStands(frame,bounds,floorY,distance,false)){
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
     bool front=YardReady()&&ReviewDrawn(model)&&center.z>0&&Mathf.Abs(center.x-.5f)<.19f&&Mathf.Abs(center.y-.5f)<.23f&&Mathf.Abs(player.transform.position.y-stand.y)<.31f;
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
   if(BattleRules.Has("--transit-review")){
    yield return ReviewTransit(estate,folder);
    ok&=transitReady;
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
   if(BattleRules.Has("--avenue-drive")){
    yield return ReviewRamps(estate,folder,true);
    ok&=garagePass;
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
