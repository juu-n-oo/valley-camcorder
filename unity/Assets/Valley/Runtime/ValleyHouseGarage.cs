using UnityEngine;
namespace ValleyCamcorder
{
 public sealed partial class ValleyStrategicView
 {
  internal bool houseSelected;
  internal static readonly HouseKit houseProfile=new(),scoutProfile=new();
  static ValleyStrategicView(){houseProfile.Preset(1);scoutProfile.ScoutSet(3);}
  // Keep the ordinary wheel/track selection and its custom paint intact.
  static HouseKit ridgeProfile;
  internal static HouseKit ArmorProfile{
   get{
    if(!ValleyBlock.TrackOnly)return houseProfile;
    if(ridgeProfile==null){
     ridgeProfile=new HouseKit{main=houseProfile.main};
     ridgeProfile.Preset(houseProfile.hull,true);
     foreach(var paint in houseProfile.paint)ridgeProfile.paint[paint.Key]=paint.Value;
    }
    return ridgeProfile;
   }
  }
  internal HouseKit kit=houseProfile;
  internal void ChooseHouse(){
   if(ValleyBlock.TrackOnly&&(!ValleyBlock.Allows(kit)||kit==houseProfile))kit=ArmorProfile;
   if(Managed&&selected!=null&&DeploymentAllowed!=null&&!DeploymentAllowed(selected.label,kit.scout>0?3:2))
    kit=(ValleyBlock.TrackOnly||DeploymentAllowed(selected.label,2))?ArmorProfile:scoutProfile;
   if(kit.paint.Count==0)kit.Preset(1,ValleyBlock.TrackOnly);
   houseSelected=true;cycleSelected=false;
  }
 }
 public sealed partial class ValleyPlayer
 {
  internal ValleyHouseArmor Car;
  float vehicleNear,originalFov,originalHeight,originalRadius;
  internal float CabinNear=>vehicleNear;
  Vector3 originalCenter,eyeLocal;
  internal void BoardHouse(ValleyHouseArmor car){
   ClearEntry();Car=car;Equipment.StowImmediately();SetDrawn(false,false);bareHands=false;
   vehicleNear=view.nearClipPlane;originalFov=view.fieldOfView;eyeLocal=view.transform.localPosition;
   originalHeight=body.height;originalCenter=body.center;originalRadius=body.radius;
   body.enabled=false;body.radius=.205f*car.SizeFactor;body.height=.87f*car.SizeFactor;body.center=Vector3.up*(.793f*car.SizeFactor);
   Equipment.PresentationRoot.gameObject.SetActive(false);
   if(!car.Scout)car.StartRide(true);
  }
  internal void LeaveHouse(ValleyHouseArmor car){
   car.HideCuffs();car.ExtinguishCourtesy();
   if(car.Scout)Equipment.StowImmediately();
   Car=null;body.enabled=false;body.height=originalHeight;body.radius=originalRadius;body.center=originalCenter;
   view.nearClipPlane=vehicleNear;view.fieldOfView=originalFov;view.transform.localPosition=eyeLocal;
   Equipment.PresentationRoot.gameObject.SetActive(true);
   Warp(car.Outside,car.transform.eulerAngles.y);
  }
  internal bool CanBoardScout=>(!Teams||StrategicView.CanMount(null))&&!Staging&&!Car&&!Bicycle&&!held&&!seated&&!Swimming&&!Incapacitated&&!BicycleFall&&Health>0;
  // Both avatar implementations share the same single binding. Review input
  // is dispatched only while the dedicated driver probe owns this vehicle.
  internal bool ViewKeyDown(){
            if(phoneViewFrame==Time.frameCount)return false;
   const KeyCode viewKey=KeyCode.V;
   if(rideTest&&reentryViewPress){reentryViewPress=false;return true;}
   if(rideTest&&Car&&Car.gunneryProbe!=null)return Car.gunneryProbe.Poll(viewKey);
   return Input.GetKeyDown(viewKey);
  }
  float VehicleWheel()=>rideTest&&Car&&Car.gunneryProbe!=null?Car.gunneryProbe.wheel:Input.mouseScrollDelta.y;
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
   if(Health<=0){
    // A rider can be lost without the entire shell being destroyed.
    // Release the seat before recovery, including closed single-seat cars.
    if(Car.Scout)Car.ReleaseLostRider();else Car.Release();
    return true;
   }
   // Feed on scaled driver time, independent of the chassis's 45 ms cap.
   // Tapping R is enough. Passenger weapons keep their normal input below.
   Car.HandFeed(Time.deltaTime,input.reload);
   if(Car.Scout)return StepScout(dt,input);
   if(Car.Flooded)Prompt="E  OPEN DOOR / SWIM OUT";
   else if(Input.GetKeyDown(KeyCode.L))Car.Toggle();
   if(!Car.Flooded&&input.hand)Car.Horn();
   var wheel=VehicleWheel();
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
  internal void ReleaseLostRider(){
   var seat=localSeat;
   if(!Scout||!Human||seat==null||!seat.human||!owner||owner.Health>0)return;
   // Keep passengers and any surviving driver. Use the current door,
   // never the distant point where the ride originally started.
   if(CheckFlood())seat.outside=SwimExit(Threshold(seat));
   else if(!Clear(seat,owner.transform))seat.outside=owner.transform.position;
   Remove(seat);
  }
  internal void Toggle()=>lit=!lit;
  internal void Horn(){music.Stop();music.Play();}
  bool outside;
  internal void ExtinguishCourtesy(){if(cabinBounce)cabinBounce.enabled=false;}
  internal int InspectCabin;
  internal bool ReviewAngle,ReviewStream,ReviewLiner,ReviewBoard;
  internal void CameraPose(bool chase){
   // A dim roof courtesy lamp follows the open door. Ease toward bounced
   // windshield light for a seated first-person view.
   if(!cabinBounce){
    cabinBounce=Node(transform,"Interior bounce",new(-.074f,Headroom-.158f,Scout?.044f:-.375f)).gameObject.AddComponent<Light>();
    cabinBounce.range=1.58f*SizeFactor;cabinBounce.color=new(1,.935f,.843f);
    cabinBounce.intensity=0;cabinBounce.shadows=LightShadows.None;
   }
   float entry=Scout&&localSeat!=null?localSeat.enter:Board;
   float open=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(entry,1-entry)*5.4f));
   cabinBounce.intensity=Mathf.Lerp(chase&&InspectCabin==0?0:.156f,.36f,open);
   cabinBounce.enabled=cabinBounce.intensity>.001f;
   if(InspectCabin!=0){
    var at=Scout?new Vector3(-.062f,Headroom-.23f,.008f):new Vector3(-.09f,1.60f,-.412f);
    if(InspectCabin==2)at=Scout?new Vector3(-.39f,Headroom-.24f,.337f):new Vector3(-.395f,1.55f,-.118f);
    var aim=InspectCabin==1?new Vector3(-.21f,1.22f,.56f):InspectCabin==2?new Vector3(-.84f,1.19f,Scout?.16f:-.79f):
       InspectCabin==3?new Vector3(.83f,1.20f,-.46f):new Vector3(0,1.38f,-1.32f);
    if(InspectCabin==6){
     at=new Vector3(0,Headroom-.714f,-.32f);
     aim=new Vector3(0,Headroom,-.574f);
    }
    if(InspectCabin==5){
     at=Scout?new Vector3(-1.025f,1.341f,-.084f):new Vector3(-1.087f,1.455f,-.718f);
     aim=helm.localPosition;
    }
    owner.view.nearClipPlane=.024f;
    owner.view.transform.SetPositionAndRotation(transform.TransformPoint(at),transform.rotation*Quaternion.LookRotation(aim-at));return;
   }
   if(ReviewBoard&&!ReviewLiner){
    float side=Scout?localSeat.Side:-1;
    float z=Scout?localSeat.Z:-.64f;
    var focus=transform.TransformPoint(side*.81f,1.06f,z);
    var pos=transform.TransformPoint(side*2.64f,1.48f,z+(Scout?-.98f:.85f));
    owner.view.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(focus-pos));return;
   }
   if(Scout){ScoutView(chase);return;}
   var v=owner.view.transform;
   outside=chase||!Ready;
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
   if(InspectCabin!=0)return;
   if(!owner||owner.Paused||owner.StrategicView&&(owner.StrategicView.Active||
       owner.StrategicView.MatchEnded||owner.StrategicView.OpenSurvey||owner.StrategicView.MenuIntercept))return;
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
   Reticle();
   var mode=slot==1?"MG":slot==2?"SMOKE":primary==0?"CANNON":primary==1?"ROCKET":"FLAME";
   var state=Hull<=25?"DISABLED":tracks?"TRACK":"EV";
   owner.view.GetComponent<ValleyTape>().DrivePanel(state,Speed,Hull,Repairing,repair,FeedLabel(slot,mode),
    "E EXIT   V VIEW   R RELOAD   X REPAIR   L LIGHT   H HORN",supplies);
   GUI.color=old;
  }
 }
}
