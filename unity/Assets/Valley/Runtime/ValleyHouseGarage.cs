using UnityEngine;
namespace ValleyCamcorder
{
 public sealed partial class ValleyStrategicView
 {
  internal bool houseSelected;
  internal static readonly HouseKit houseProfile=new(),scoutProfile=new();
  static ValleyStrategicView(){houseProfile.Preset(1);scoutProfile.ScoutSet(3);}
  internal HouseKit kit=houseProfile;
  Vector2 garageScroll;
  static readonly string[] modelNames={"","COTTAGE","SUN","CASTLE","MUSHROOM","ORBIT"};
  static readonly string[] weapons={HunterName,RocketArmorName+"  /  8",FlameName};
  internal void ChooseHouse(){
   if(kit.paint.Count==0)kit.Preset(1);
   houseSelected=true;cycleSelected=false;
  }
  void Garage(float scale){
   if(selected==null||!Solo&&!houseSelected)return;
   float w=Mathf.Clamp(276*scale,212,Screen.width*.36f);
   float h=Mathf.Min(430,Screen.height*.76f);
   bool right=!Solo&&strategic.WorldToScreenPoint(selected.marker).x<Screen.width*.5f;
   var area=new Rect(right?Screen.width-w-14:14,Screen.height-h-79,w,h);
   if(!houseSelected){
    if(GUI.Button(new Rect(area.x,area.yMax-82,w,38),"SCOUT   /   4 SEATS")){kit=scoutProfile;ChooseHouse();}
    if(GUI.Button(new Rect(area.x,area.yMax-38,w,38),"HOUSE ARMOR   +")){kit=houseProfile;ChooseHouse();}
    return;
   }
   GUI.color=new Color(.027f,.05f,.126f,.95f);
   GUI.DrawTexture(area,Texture2D.whiteTexture);GUI.color=Color.white;
   GUILayout.BeginArea(area,GUI.skin.box);
   garageScroll=GUILayout.BeginScrollView(garageScroll);
   if(GUILayout.Button(kit.scout!=0?"SCOUT    /    BACK TO FOOT":"HOUSE ARMOR    /    BACK TO FOOT"))houseSelected=false;
   GUILayout.BeginHorizontal();
   if(GUILayout.Toggle(kit.scout==0,"HOUSE ARMOR",GUI.skin.button)&&kit.scout!=0)kit=houseProfile;
   if(GUILayout.Toggle(kit.scout!=0,"SCOUT",GUI.skin.button)&&kit.scout==0)kit=scoutProfile;
   GUILayout.EndHorizontal();
   GUILayout.Label($"COST  {DeploymentPrice}    /    SCORE  {player.CombatScore}");
   EquipmentOptions(kit);
   GUILayout.EndScrollView();GUILayout.EndArea();
  }
  internal const string HunterName="차량 사냥 장갑차",FlameName="화염방사 장갑차";
  internal const string RocketArmorName="몰살 장갑차";
  static Font armorFont;
  internal static Font ArmorFont=>armorFont?armorFont:armorFont=Font.CreateDynamicFontFromOSFont(TapeOsd.Korean,16);
  internal static void EquipmentOptions(HouseKit kit){
   bool scout=kit.scout!=0;
   GUILayout.Label(kit.Role+"   /   "+(scout?"SCOUT":"HOUSE"));
   GUILayout.BeginHorizontal();
   foreach(int i in scout?HouseKit.Scouts:HouseKit.Houses){
    bool active=scout?kit.scout==i:kit.hull==i;
    string label=scout?i==5?"A1":i==4?"A2":i==7?"S1":"S2":i==3?"F1":i==4?"F2":i==1?"S1":i==2?"S2":"AMP";
    if(GUILayout.Toggle(active,label,GUI.skin.button,GUILayout.Height(29))&&!active){
     if(scout)kit.ScoutSet(i);else kit.Preset(i,kit.tracks);
    }
   }
   GUILayout.EndHorizontal();
   if(scout){
    GUILayout.Label("SCOUT 0"+kit.scout+"    /    2 ROCKETS");
    if(kit.Assault){
     kit.flameScout=GUILayout.SelectionGrid(kit.flameScout?1:0,new[]{"MG","FLAME"},2)==1;
     GUILayout.Label("WHEEL   /   SWITCH WEAPON");
    }
    GUILayout.Label("1-4   SEATS      SPACE   ROOF");
    GUILayout.Label("E   LOOK AT WINDOW CRANK");
   }else{
    bool tracks=GUILayout.SelectionGrid(kit.tracks?1:0,new[]{"WHEELS","TRACKS"},2)==1;
    if(tracks!=kit.tracks)kit.Preset(kit.hull,tracks);
    GUILayout.Label(modelNames[kit.hull]+(kit.tracks?"   /   TRACKS":"   /   WHEELS"));
    GUILayout.Space(8);
    GUILayout.Label("PRIMARY WEAPON");
    var style=new GUIStyle(GUI.skin.button){font=ArmorFont,fontSize=15};
    for(int i=0;i<weapons.Length;i++){
     if(GUILayout.Toggle(kit.main==i,weapons[i],style,GUILayout.Height(32)))kit.main=i;
    }
   }
   if(kit.Support)GUILayout.Label("J  SUPPLY     K  FIRST AID");
   GUILayout.Label("HOLD X TO REPAIR   /   E TO EXIT");
  }
 }
 public sealed partial class ValleyPlayer
 {
  internal ValleyHouseArmor Car;
  float vehicleNear,originalFov,originalHeight,originalRadius;
  internal float CabinNear=>vehicleNear;
  Vector3 originalCenter,eyeLocal;
  internal void BoardHouse(ValleyHouseArmor car){
   Car=car;Equipment.StowImmediately();SetDrawn(false,false);bareHands=false;
   vehicleNear=view.nearClipPlane;originalFov=view.fieldOfView;eyeLocal=view.transform.localPosition;
   originalHeight=body.height;originalCenter=body.center;originalRadius=body.radius;
   body.enabled=false;body.radius=.205f*car.SizeFactor;body.height=.87f*car.SizeFactor;body.center=Vector3.up*(.793f*car.SizeFactor);
   Equipment.PresentationRoot.gameObject.SetActive(false);
   if(!car.Scout)car.StartRide(true);
  }
  internal void LeaveHouse(ValleyHouseArmor car){
   car.HideCuffs();
   if(car.Scout)Equipment.StowImmediately();
   Car=null;body.enabled=false;body.height=originalHeight;body.radius=originalRadius;body.center=originalCenter;
   view.nearClipPlane=vehicleNear;view.fieldOfView=originalFov;view.transform.localPosition=eyeLocal;
   Equipment.PresentationRoot.gameObject.SetActive(true);
   Warp(car.Outside,car.transform.eulerAngles.y);
  }
  internal bool CanBoardScout=>!Staging&&!Car&&!Bicycle&&!held&&!seated&&!Swimming&&!Incapacitated&&!BicycleFall&&Health>0;
  bool StepHouse(float dt,Controls input){
   if(input.interact&&!waterTow&&CanBoardScout&&!input.reloadHeld){
    foreach(var car in FindObjectsByType<ValleyHouseArmor>())
     if(car.Flooded)continue;
     else if(car.Scout){if(car.JoinPlayer()){input.interact=false;break;}}
     else if(!car.Human&&!car.Occupied&&car.CanReachDoor(this)){
      BoardHouse(car);car.Outside=transform.position;input.interact=false;break;
     }
   }
   if(!Car)return false;
   if(input.inspect){var avatar=GetComponent<ValleyYunmi>();avatar.ThirdPerson=!avatar.ThirdPerson;}
   if(Car.Scout)return StepScout(dt,input);
   if(Car.Flooded)Prompt="E  OPEN DOOR / SWIM OUT";
   else if(Input.GetKeyDown(KeyCode.L))Car.Toggle();
   if(!Car.Flooded&&input.hand)Car.Horn();
   var wheel=Input.mouseScrollDelta.y;
   if(wheel!=0)Car.slot=(Car.slot+(wheel>0?1:2))%3;
   Car.yaw=Mathf.Clamp(Car.yaw+input.look.x*1.45f,-28,28);Car.pitch=Mathf.Clamp(Car.pitch-input.look.y*1.45f,-21,9);
   if(!Car.ReviewDrive)Car.Drive(dt,input.move.y,input.move.x,input.run,Input.GetKey(KeyCode.X),input.trigger,input.triggerHeld,input.interact);
   if(!Car)return true;
   transform.SetPositionAndRotation(Car.Rider,Car.Facing);body.enabled=Car.Ready;
   view.fieldOfView=Mathf.Lerp(view.fieldOfView,input.sirenHeld?34:78,dt*10);
   return true;
  }
 }
 internal sealed partial class ValleyCharacterDemo
 {
  internal ValleyHouseArmor armor;
  internal void BoardHouse(ValleyHouseArmor car){
   crewAccessories=null;armor=car;patrolCollider.enabled=false;
   if(matchProp)matchProp.gameObject.SetActive(false);
   if(patrolCase)patrolCase.HideImmediately();
   explosives?.Hide();patrolEagle?.Hide();if(!car.Scout)car.StartRide(false);
  }
  internal void LeaveHouse(ValleyHouseArmor car){
   armor=null;patrolCollider.height=2.04f;patrolCollider.center=Vector3.up*1.02f;
   if(Fallen)return;
   body.position=car.Outside;patrolCollider.enabled=true;BeginRegrip();
  }
  void CrewPose(float dt){
   if(armor.Scout){ScoutPose(dt);return;}
   var car=armor;car.Patrol(dt,this);if(!armor)return;
   body.SetPositionAndRotation(car.Rider,car.Facing);
   patrolCollider.height=.88f;patrolCollider.center=Vector3.up*.819f;patrolCollider.enabled=car.Ready;
   float sit=car.Sit;
   FitCrew(car,null,sit);
   CrewLimbs(car,null,sit);
  }
 }
 internal sealed partial class ValleyHouseArmor
 {
  internal bool Occupied=>npc;
  internal void Toggle()=>lit=!lit;
  internal void Horn(){music.Stop();music.Play();}
  bool outside;
  internal bool ReviewAngle,ReviewStream,ReviewLiner,ReviewBoard;
  internal void CameraPose(bool chase){
   if(ReviewBoard&&!ReviewLiner){
    var focus=transform.TransformPoint(-.81f,1.06f,Scout?.12f:-.64f);
    var pos=transform.TransformPoint(-3.44f,1.59f,Scout?-1.28f:.81f);
    owner.view.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(focus-pos));return;
   }
   if(Scout){ScoutView(chase);return;}
   var v=owner.view.transform;
   outside=chase||!Ready;
   if(!outside&&!cabinBounce){
    cabinBounce=Node(transform,"Windshield bounce",new(-.21f,1.55f,.053f)).gameObject.AddComponent<Light>();
    cabinBounce.range=1.03f;cabinBounce.color=new(.84f,.91f,1f);
    cabinBounce.intensity=.094f;cabinBounce.shadows=LightShadows.None;
   }
   if(cabinBounce)cabinBounce.enabled=!outside;
   owner.view.nearClipPlane=outside?owner.CabinNear:Mathf.Min(.045f,owner.CabinNear);
   var target=Muzzle+Active.forward*34;
   if(outside){
    var focus=transform.TransformPoint(0,1.44f,0);
    var pos=Ready?transform.TransformPoint(0,3.23f,-5.63f):transform.TransformPoint(-4.37f,2.14f,1.83f);
    if(ReviewLiner){
     pos=transform.TransformPoint(-2.31f,1.53f,.03f);target=door.TransformPoint(.065f,.46f,.52f);
     v.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos));return;
    }
    if(ReviewStream){
     pos=transform.TransformPoint(-2.91f,1.72f,3.29f);
     target=Muzzle+Active.forward*.78f;
     v.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos));return;
    }
    if(ReviewAngle){
     pos=transform.TransformPoint(-2.91f,1.72f,3.29f);target=transform.TransformPoint(0,1.21f,0);
     v.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos));return;
    }
    if(!Ready)target=transform.TransformPoint(-.71f,1.26f,-.49f);
    foreach(var h in Physics.SphereCastAll(focus,.14f,(pos-focus).normalized,(pos-focus).magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
     if(!Self(h.collider)&&h.distance<(pos-focus).magnitude)pos=focus+(pos-focus).normalized*Mathf.Max(.25f,h.distance-.12f);
    v.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos));
   }else{
    var pos=transform.TransformPoint(-.386f,1.63f,-.15f);
    v.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos,transform.up));ApplyShock(v);
   }
  }
  static Texture2D shade;
  static Texture2D CabinShade(){
   if(shade)return shade;
   // Soft falloff around the windscreen avoids a hard shadow edge across the wrists.
   const int n=192;
   shade=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
   var pixels=new Color32[n*n];
   for(int i=0;i<pixels.Length;i++){
    float x=(i%n+.5f)/n,y=1-(i/n+.5f)/n;
    float dx=Mathf.Abs((x-.586f)/.364f),dy=Mathf.Abs((y-.352f)/.30f);
    float distance=Mathf.Pow(Mathf.Pow(dx,5)+Mathf.Pow(dy,5),.2f);
    float falloff=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1.04f,distance));
    pixels[i]=new Color32(0,0,4,(byte)(falloff*(196+27*Mathf.Clamp01(dx-1))));
   }
   shade.SetPixels32(pixels);shade.Apply(false,true);return shade;
  }
  void OnGUI(){
   if(!owner||owner.Paused||owner.StrategicView&&owner.StrategicView.Active)return;
   if(!Human){
    if(AtPassengerDoor)owner.view.GetComponent<ValleyTape>().VehiclePanel("E   /   BOARD ALLIED SCOUT");
    return;
   }
   if(!Scout&&!Ready)return;
   string supplies=null;
   if(support&&(!Scout||ScoutDriver)){
    string TimeLeft(int i)=>cargoReady[i]<=Time.time?"READY":Mathf.CeilToInt(cargoReady[i]-Time.time)+"s";
    supplies=$"J  SUPPLY  {TimeLeft(0)}      K  FIRST AID  {TimeLeft(1)}";
   }
   if(Scout){ScoutHud(supplies);return;}
   float w=Screen.width,h=Screen.height;var old=GUI.color;
   if(!outside){
    GUI.color=Color.white;
    GUI.DrawTexture(new Rect(0,0,w,h),CabinShade());
   }
   GUI.color=Color.white;
   GUI.Label(new Rect(w/2-5,h/2-11,20,22),"+");
   var mode=slot==1?"MG":slot==2?"SMOKE":primary==0?"CANNON":primary==1?"ROCKET":"FLAME";
   var state=Repairing?"REPAIR":Hull<=25?"DISABLED":tracks?"TRACK":"EV";
   var ammo=reload[slot]>Time.time?$"{reload[slot]-Time.time:F1}S":$"{Capacity-used[slot]} / {Capacity}";
   owner.view.GetComponent<ValleyTape>().VehiclePanel($"{state}   {Hull:F0}%    {Speed*3.6f:F0} KM/H    {mode}   {ammo}",
    "E EXIT    V VIEW    X REPAIR    L LIGHTS    H HORN",supplies);
   GUI.color=old;
  }
 }
}
