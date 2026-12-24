using UnityEngine;
namespace ValleyCamcorder
{
 public sealed partial class ValleyStrategicView
 {
  internal bool houseSelected;
  internal static readonly HouseKit houseProfile=new(),scoutProfile=new();
  static ValleyStrategicView(){houseProfile.Preset(1);scoutProfile.ScoutSet(3);}
  internal HouseKit kit=houseProfile;
  int channel;
  Vector2 garageScroll;
  static readonly string[] channels={"Body","Wall","Door","Tire","Rim","Roof","Frame"};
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
   EquipmentOptions(kit,ref channel);
   GUILayout.EndScrollView();GUILayout.EndArea();
  }
  internal const string HunterName="차량 사냥 장갑차",FlameName="화염방사 장갑차";
  internal const string RocketArmorName="몰살 장갑차";
  static Font armorFont;
  internal static Font ArmorFont=>armorFont?armorFont:armorFont=Font.CreateDynamicFontFromOSFont(TapeOsd.Korean,16);
  internal static void EquipmentOptions(HouseKit kit,ref int channel){
   GUILayout.Label("MATCHING SET");
   GUILayout.BeginHorizontal();
   if(kit.scout>0){
    for(int i=2;i<=7;i++)if(GUILayout.Button(i.ToString()))kit.ScoutSet(i);
   }else for(int i=1;i<=5;i++)if(GUILayout.Button(i.ToString()))kit.Preset(i);
   GUILayout.EndHorizontal();
   int Row(string name,int value,int count){
    GUILayout.BeginHorizontal();
    if(GUILayout.Button("<",GUILayout.Width(33)))value=(value+count-1)%count;
    if(name==RocketArmorName||name==HunterName||name==FlameName)GUILayout.Label(name==RocketArmorName?name+"  /  8":name,new GUIStyle(GUI.skin.label){font=ArmorFont},GUILayout.ExpandWidth(true));
    else GUILayout.Label(name,GUILayout.ExpandWidth(true));
    if(GUILayout.Button(">",GUILayout.Width(33)))value=(value+1)%count;
    GUILayout.EndHorizontal();return value;
   }
   if(kit.scout!=0){
    GUILayout.Label("SCOUT 0"+kit.scout+"    /    2 ROCKETS");
    GUILayout.Label("1-4   SEATS      SPACE   ROOF");
    GUILayout.Label("E   LOOK AT WINDOW CRANK");
   }else{
   kit.hull=1+Row("CHASSIS   0"+kit.hull,kit.hull-1,5);
   kit.cabin=1+Row(new[]{"","COTTAGE","SUN","CASTLE","MUSHROOM","ORBIT"}[kit.cabin],kit.cabin-1,5);
   kit.wheel=1+Row("WHEELS   0"+kit.wheel,kit.wheel-1,5);
   if(GUILayout.Button(kit.tracks?"TRACKS":"TIRES"))kit.tracks=!kit.tracks;
   kit.main=Row(new[]{HunterName,RocketArmorName,FlameName}[kit.main],kit.main,3);
   }
   kit.horn=1+Row("HORN   /   0"+kit.horn,kit.horn-1,5);
   var palette=kit.scout==0?channels:kit.scout==3?new[]{"Body","Front","Rear","Roof","Rim","Tire"}:new[]{"Body","Roof","Rim","Tire"};
   channel%=palette.Length;
   channel=Row("PAINT   /   "+palette[channel],channel,palette.Length);
   var key=palette[channel];var c=kit.paint[key];
   var old=GUI.color;GUI.color=c;GUILayout.Box(Texture2D.whiteTexture,GUILayout.ExpandWidth(true),GUILayout.Height(14));GUI.color=old;
   for(int i=0;i<3;i++){
    GUILayout.BeginHorizontal();GUILayout.Label("RGB"[i].ToString(),GUILayout.Width(21));c[i]=GUILayout.HorizontalSlider(c[i],0,1);GUILayout.EndHorizontal();
   }
   kit.paint[key]=c;
   GUILayout.Label("HOLD X TO REPAIR   /   E TO EXIT");
  }
 }
 public sealed partial class ValleyPlayer
 {
  internal ValleyHouseArmor Car;
  float originalFov,originalHeight,originalRadius;
  Vector3 originalCenter,eyeLocal;
  internal void BoardHouse(ValleyHouseArmor car){
   Car=car;Equipment.StowImmediately();SetDrawn(false,false);bareHands=false;
   originalFov=view.fieldOfView;eyeLocal=view.transform.localPosition;
   originalHeight=body.height;originalCenter=body.center;originalRadius=body.radius;
   body.enabled=false;body.radius=.205f*car.SizeFactor;body.height=.87f*car.SizeFactor;body.center=Vector3.up*(.793f*car.SizeFactor);
   Equipment.PresentationRoot.gameObject.SetActive(false);
   if(!car.Scout)car.StartRide(true);
  }
  internal void LeaveHouse(ValleyHouseArmor car){
   if(car.Scout)Equipment.StowImmediately();
   Car=null;body.enabled=false;body.height=originalHeight;body.radius=originalRadius;body.center=originalCenter;
   view.fieldOfView=originalFov;view.transform.localPosition=eyeLocal;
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
   armor=car;patrolCollider.enabled=false;
   if(matchProp)matchProp.gameObject.SetActive(false);
   if(patrolCase)patrolCase.HideImmediately();
   patrolEagle?.Hide();if(!car.Scout)car.StartRide(false);
  }
  internal void LeaveHouse(ValleyHouseArmor car){
   body.localScale=Vector3.one*.76f;armor=null;patrolCollider.height=2.04f;patrolCollider.center=Vector3.up*1.02f;
   if(Fallen)return;
   body.position=car.Outside;patrolCollider.enabled=true;BeginRegrip();
  }
  void CrewPose(float dt){
   if(armor.Scout){ScoutPose(dt);return;}
   var car=armor;car.Patrol(dt,this);if(!armor)return;
   body.SetPositionAndRotation(car.Rider,car.Facing);
   patrolCollider.height=.88f;patrolCollider.center=Vector3.up*.819f;patrolCollider.enabled=car.Ready;
   float sit=car.Sit;body.localScale=Vector3.one*Mathf.Lerp(.76f,car.SizeFactor,sit);
   joints[1].position=Vector3.Lerp(joints[1].position,body.position+body.up*(.49f*car.SizeFactor),sit);
   joints[2].rotation=Quaternion.AngleAxis(24*sit,body.right)*joints[2].rotation;
   joints[1].position-=body.up*Mathf.Max(0,car.transform.InverseTransformPoint(joints[5].position).y-1.78f)*sit*car.SizeFactor;
   for(int i=0;i<2;i++){
    int leg=9+i*6,sign=i*2-1;
    ReachMatch(leg,Vector3.Lerp(joints[leg+2].position,body.TransformPoint(sign*.123f,.31f,.421f),sit),body.forward+body.up);
    ReachMatch(leg-3,Vector3.Lerp(joints[leg-1].position,car.Grip(sign),Mathf.SmoothStep(0,1,(car.Board-.6f)*3)),body.right*sign-body.up);
   }
  }
 }
 internal sealed partial class ValleyHouseArmor
 {
  internal bool Occupied=>npc;
  internal void Toggle()=>lit=!lit;
  internal void Horn(){music.Stop();music.Play();}
  bool outside;
  internal bool ReviewAngle;
  internal void CameraPose(bool chase){
   if(Scout){ScoutView(chase);return;}
   var v=owner.view.transform;
   outside=chase||!Ready;
   var target=Muzzle+Active.forward*34;
   if(outside){
    var focus=transform.TransformPoint(0,1.44f,0);
    var pos=Ready?transform.TransformPoint(0,3.23f,-5.63f):transform.TransformPoint(-4.37f,2.14f,1.83f);
    if(ReviewAngle){
     pos=transform.TransformPoint(-2.91f,1.72f,3.29f);target=transform.TransformPoint(0,1.21f,0);
     v.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos));return;
    }
    if(!Ready)target=transform.TransformPoint(-.71f,1.26f,-.49f);
    foreach(var h in Physics.SphereCastAll(focus,.14f,(pos-focus).normalized,(pos-focus).magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
     if(!Self(h.collider)&&h.distance<(pos-focus).magnitude)pos=focus+(pos-focus).normalized*Mathf.Max(.25f,h.distance-.12f);
    v.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos));
   }else{
    var pos=transform.TransformPoint(-.386f,1.589f,-.264f);
    v.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos,transform.up));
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
    if(AtPassengerDoor)GUI.Box(new Rect(Screen.width*.5f-104,Screen.height*.68f,208,30),"E   /   BOARD ALLIED SCOUT");
    return;
   }
   if(!Scout&&!Ready)return;
   if(Scout){ScoutHud();return;}
   float w=Screen.width,h=Screen.height;var old=GUI.color;
   if(!outside){
    GUI.color=Color.white;
    GUI.DrawTexture(new Rect(0,0,w,h),CabinShade());
   }
   GUI.color=Color.white;
   GUI.Label(new Rect(w/2-5,h/2-11,20,22),"+");
   var mode=slot==1?"MG":slot==2?"SMOKE":primary==0?ValleyStrategicView.HunterName:primary==1?ValleyStrategicView.RocketArmorName:ValleyStrategicView.FlameName;
   var state=Repairing?"REPAIR":Hull<=25?"DISABLED":tracks?"TRACK":"EV";
   var ammo=reload[slot]>Time.time?$"{reload[slot]-Time.time:F1}s":$"{Capacity-used[slot]} / {Capacity}";
   var hud=new Rect(w*.5f-203,h-76,406,55);
   GUI.color=new Color(.023f,.05f,.16f,.9f);GUI.DrawTexture(hud,Texture2D.whiteTexture);GUI.color=Color.white;
   var style=GUI.skin.box;
   if(slot==0)style=new GUIStyle(style){font=ValleyStrategicView.ArmorFont,fontSize=13};
   GUI.Box(hud,$"{state}    {Hull:F0}%     {Speed*3.6f:F0} km/h      {mode}   {ammo}\nE  EXIT     C / V  VIEW     X  REPAIR     L  LIGHTS     H  HORN",style);
   GUI.color=old;
  }
 }
}
