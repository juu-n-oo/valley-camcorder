using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class HouseKit
 {
  internal int scout {get;private set;}
  internal void ScoutSet(int n){
   // A retired colour palette is not a loadable body shell. A stale
   // selection must never spawn a car without its cabin dimensions.
   if(System.Array.IndexOf(Scouts,n)<0){
    Debug.LogWarning($"Unknown scout S{n}, selecting S{Scouts[0]}");
    n=Scouts[0];
   }
   Preset(1);scout=n;main=1;
   string[] colors=new[]{"","","28282f 34343d 33333a","4db8b9 ffc03b ffb929","d73130 ffe5ac 354e91","e898da e698da d9ec34","fa7724 ff882d 54c8ec","ffbd17 255742 245c40"}[n].Split(' ');
   paint["Body"]=Hex(colors[0]);paint["Roof"]=Hex(colors[1]);paint["Rim"]=Hex(colors[2]);
   paint["Front"]=Hex("f16e62");paint["Rear"]=Hex("c58ce8");
  }
 }
 public sealed partial class ValleyPlayer
 {
  internal bool ScoutArmed=>Car&&Car.Personal;
  bool StepScout(float dt,Controls input){
   var car=Car;var s=car.localSeat;
   if(s.Settled&&!car.DropRequested&&!car.CheckFlood()){
    car.ScoutLook(s,input.look.x*1.7f,input.look.y*1.7f);
    car.ScoutView(false);
    for(int i=0;i<4;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))&&car.Transfer(s,i))s=car.localSeat;
    if(input.jump)car.Roof(s);
    if(input.interact){
     if(s.hatch)car.Roof(s);
     else if(s.open||car.OnHandle&&!s.shattered)car.Window(s);
     else if(s.Inside&&car.AlliedPassenger)car.RequestDrop();
     else if(s.Inside&&Mathf.Abs(car.Speed)<1&&car.Clear(s,transform)){s.exit=true;}
    }
    if(s.Settled&&s.index==0){
     if(Input.GetKeyDown(KeyCode.L))car.Toggle();
     if(input.hand)car.Horn();
     if(car.assault&&s.Inside&&VehicleWheel()!=0)car.scoutPrimary=!car.scoutPrimary;
     if(s.Inside&&!s.exit&&Mathf.Abs(s.pan)<32&&Mathf.Abs(s.tilt)<24){
      var ray=new Ray(view.transform.position,view.transform.forward);
      float best=car.scoutPrimary?146:ValleyHouseArmor.ScoutRocketRange;
      var point=ray.GetPoint(best);
      car.rangePoint=car.FindSight(ray,point,best);
      if(car.scoutPrimary)car.AimScout(car.rangePoint,input.trigger&&!car.Repairing,input.triggerHeld&&!car.Repairing);
      else if(input.trigger)car.Launch(car.rangePoint);
     }
    }
   }
   if(!car.ReviewDrive)car.ScoutTick(dt,input);
   if(!Car)return true;
   s=car.localSeat;
   transform.SetPositionAndRotation(car.PositionInCar(s),car.RotationInCar(s));
   body.center=Vector3.up*(.803f+.52f*s.rise)*car.SizeFactor;body.enabled=s.Settled;
   car.ScoutView(false);
   bool armed=car.Personal;
   view.nearClipPlane=armed?Mathf.Max(.065f,vehicleNear):Mathf.Min(.045f,vehicleNear);
   if(armed){
    if(!Equipment.PresentationRoot.gameObject.activeSelf)Equipment.PresentationRoot.gameObject.SetActive(true);
    if(input.reload)Equipment.Reload();
    int ammo=Equipment.Ammo;
    Equipment.Advance(dt,true,input.trigger,input.triggerHeld,input.aim,input.look.x,input.look.y,0);
    hands.Drive(null,0,0,Equipment,false,0,dt);
    if(s.index==1&&!s.open&&Equipment.Ammo<ammo)car.BreakScreen();
   }else if(Equipment.PresentationRoot.gameObject.activeSelf){
    Equipment.StowImmediately();Equipment.PresentationRoot.gameObject.SetActive(false);
   }
   if(!armed)view.fieldOfView=Mathf.Lerp(view.fieldOfView,input.sirenHeld?39:78,dt*10);
   return true;
  }
 }
 internal sealed partial class ValleyHouseArmor
 {

  internal Vector3 HandTarget(int side)=>ContactPoint(Scout?localSeat:null,side);
 }
}
