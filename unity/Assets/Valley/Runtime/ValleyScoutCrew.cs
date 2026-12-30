using UnityEngine;
namespace ValleyCamcorder
{
 public sealed partial class ValleyStrategicView
 {
  internal ValleyCharacterDemo FriendNear(Vector3 at){
   ValleyCharacterDemo best=null;float distance=100;
   foreach(var entry in participants){
    if(!entry.Key||entry.Value)continue;
    var actor=entry.Key.GetComponentInParent<ValleyCharacterDemo>();
    if(!actor||!actor.CanScout)continue;
    float d=(actor.Position-at).sqrMagnitude;if(d<distance){best=actor;distance=d;}
   }
   return best;
  }
 }
 internal sealed partial class ValleyCharacterDemo
 {
  internal bool CanScout=>patrol&&Health>0&&!Fallen&&!armor&&!patrolBike&&!InTransit&&!Swimming&&!InExchange;
  // An autonomous vehicle and its occupants have independent Update
  // calls. If the rig ran first it still has the previous frame's seat
  // transform. Move the solved rig as a unit, without a second AI, trigger,
  // reload or IK update. An exposed sidearm lives next to the skeleton.
  internal void FollowScoutSeat(ValleyHouseArmor car,ValleyHouseArmor.Place seat){
   if(armor!=car||!body||Fallen||Health<=0)return;
   var at=car.PositionInCar(seat);
   var facing=car.RotationInCar(seat);
   if((at-body.position).sqrMagnitude<1e-10f&&Quaternion.Dot(body.rotation,facing)>.9999999f)return;
   var weapon=patrolEagle?.root;
   if(weapon&&weapon.gameObject.activeSelf&&!weapon.IsChildOf(body)){
    var change=facing*Quaternion.Inverse(body.rotation);
    weapon.SetPositionAndRotation(at+change*(weapon.position-body.position),change*weapon.rotation);
   }
   body.SetPositionAndRotation(at,facing);
  }
  internal void ScoutPose(float dt){
   var car=armor;var s=car.FindSeat(this);if(s==null)return;
   var pos=car.PositionInCar(s);
   body.SetPositionAndRotation(pos,car.RotationInCar(s));
   patrolCollider.enabled=s.Settled;patrolCollider.height=.9f;patrolCollider.center=Vector3.up*(.819f+s.rise*.56f);
   float sit=car.SitInCar(s);
   FitCrew(car,s,sit);
   CrewLimbs(car,s,sit);
   if(!s.Exposed){patrolEagle?.Hide();return;}
   cooldown-=dt;
   if(patrolEagle==null){patrolEagle=new ValleyEagle(guide,transform,true,true);remaining=patrolEagle.Capacity;}
   if(remaining<=0&&cooldown<=0){remaining=patrolEagle.Capacity;cooldown=1.55f;}
   var target=car.ScoutTarget;
   var heading=target-(body.position+body.up*1.21f);
   bool attack=car.Threat&&Vector3.Dot(heading.normalized,body.forward)>.72f;
   if(attack&&guide.Teams&&guide.StrategicView.Managed){
    // A radioed sighting can open the hatch, but this passenger needs
    // a personal sighting before firing, with time to identify the target.
    attack=Acquire(body.position);
    if(attack){target=EnemyCentre;heading=target-(body.position+body.up*1.21f);
     attack=Vector3.Dot(heading.normalized,body.forward)>.72f;}
   }
   var turn=attack?Quaternion.LookRotation(heading):body.rotation;
   var chest=(joints[6].position+joints[12].position)*.5f;
   patrolEagle.Patrol(dt,chest+turn*new Vector3(.07f,.012f,.413f),turn,0,remaining);
   ReachMatch(12,patrolEagle.Contact(false,false).Point,body.right-body.up);
   ReachMatch(6,patrolEagle.Contact(true,false).Point,-body.right-body.up);
   if(!attack||cooldown>0||remaining<=0)return;
            if(guide.Teams&&guide.StrategicView.Managed&&
               (!car.SightFromCrew(this,patrolEagle.Muzzle,target)||!CrewRecognises()||NoSmallArms))return;
   var dir=(target-patrolEagle.Muzzle).normalized;
   patrolEagle.Fire(dir,this);
   guide.StrategicView?.Shot(this);
   FieldTrace.Note(this,"passengerShot");Throws++;remaining--;cooldown=.39f;
  }
 }
 internal sealed partial class ValleyHouseArmor
 {
  internal int Salvo=>launched;
  internal bool BrokenGlass=>!screen.gameObject.activeSelf;
  internal bool Hostile=>enemyTeam;
  internal bool Threat;
  internal Vector3 ScoutTarget;
  float invite,decision;
  internal bool ScoutDriver=>localSeat==places[0];
  internal bool OnHandle=>localSeat!=null&&Vector3.Angle(owner.view.transform.forward,localSeat.crank.position-owner.view.transform.position)<17;
  internal void Window(Place s){
   if(s.shattered||!s.Settled||s.hatch||s.rise>0)return;
   s.open=!s.open;Cue("Slam",.32f);
   if(s.open){s.pan=s.Side*68;s.tilt=0;}
  }
  internal void ScoutLook(Place s,float dx,float dy){
   s.pan=Mathf.DeltaAngle(0,s.pan+dx);
   if(s.open)s.pan=s.Side*Mathf.Clamp(s.Side*s.pan,0,120);
   s.tilt=Mathf.Clamp(s.tilt-dy,-68,73);
  }
  internal void ScoutView(bool chase){
   var s=localSeat;
   var eye=PositionInCar(s)+(transform.up*(Mathf.Lerp(Mathf.Min(1.134f,(fit?.s[9]??1.7f)-.525f),1.519f,s.rise))+transform.forward*.025f)*SizeFactor;
   var q=transform.rotation*Quaternion.Euler(s.tilt,s.pan,0);
   if(s.index==1)eye=PassengerEye(s,eye);
   // Turn around the shoulder so the headrest stays behind the eye.
   float glance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(115,164,Mathf.Abs(Mathf.DeltaAngle(0,s.pan))))*(1-s.lean)*(1-s.rise);
   eye-=transform.right*(s.Side*.415f*glance*SizeFactor);
   if(s.index<2)eye-=transform.forward*(.30f*PhaseRide(.75f,1,glance)*SizeFactor);
   eye-=transform.up*(.18f*s.lean*SizeFactor);
   eye+=s.rise*SizeFactor*(q*Vector3.forward*(.09f+.115f*PhaseRide(.84f,1,s.rise))-transform.forward*.025f);
   if(s.rise>0){
    var local=transform.InverseTransformPoint(eye);
    float clearance=PhaseRide(1.55f,1.695f,local.y)*(1-PhaseRide(1.98f,2.11f,local.y));
    local.x=Mathf.Lerp(local.x,Mathf.Clamp(local.x,-.29f,.29f),clearance);
    local.z=Mathf.Lerp(local.z,Mathf.Clamp(local.z,-.94f,-.515f),clearance);
    eye=transform.TransformPoint(local);
   }
   if(ReviewAngle){
    var pos=transform.TransformPoint(-3.164f,2.025f,3.312f);
    owner.view.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(transform.TransformPoint(0,1,0)-pos));return;
   }
   if(chase||!s.Settled){
    Vector3 focus=transform.TransformPoint(0,1.27f,0);
    Vector3 offset=s.Settled?q*new Vector3(0,1.449f,-5.12f):transform.TransformVector(s.Side*3.39f,1.08f,-2.47f);
    float length=offset.magnitude;
    foreach(var h in Physics.SphereCastAll(focus,.112f,offset.normalized,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
     if(!Self(h.collider))length=Mathf.Min(length,Mathf.Max(.31f,h.distance-.1f));
    var at=focus+offset.normalized*length;
    owner.view.transform.SetPositionAndRotation(at,Quaternion.LookRotation((s.Settled?eye+q*Vector3.forward*35:focus+transform.right*s.Side*.71f)-at));
    if(s.Settled)PortView(owner.view.transform,.31f);
   }else {owner.view.transform.SetPositionAndRotation(eye,q);ApplyShock(owner.view.transform);}
  }
  internal void BreakScreen(){
   if(!screen.gameObject.activeSelf)return;
   screen.gameObject.SetActive(false);Cue("Slam");Puff(transform.TransformPoint(0,1.49f,.91f),transform.forward,Color.cyan,18,.056f,4,.42f);
  }
  internal bool Launch(Vector3 point){
   if(TriggerLocked||launched>=2||Time.time<rocketGate||Repairing)return false;
   FieldTrace.Note(places[0].actor,"scoutLaunch");
   var dart=rockets[launched++];
   dart.gameObject.SetActive(false);
   var shot=Part("Dart");shot.SetParent(null);shot.localScale=dart.lossyScale;
   var dir=(point-dart.position).normalized;
   shot.SetPositionAndRotation(dart.position,Quaternion.LookRotation(dir));
   rocketGate=Time.time+.26f;
   Puff(dart.position,-dir,Color.white,27,.25f,6,.48f);
   owner.StartCoroutine(FieldTrace.Sample("ScoutCrew.Fly",Fly(shot,dir,true,places[0].actor,owner)));
   PortRelease(3,Mathf.Sign(transform.InverseTransformPoint(dart.position).x));
   if(launched==2&&!HumanDriver)rocketReset=Time.time+FeedTime(3);
   return true;
  }
  void Recruit(){
   if(Mathf.Abs(Speed)>.5f||Time.time<invite||!owner.StrategicView)return;
   invite=Time.time+.4f;
   foreach(var s in places){
    if(s.index==0||s.Taken||s==reservedDoor)continue;
    var entry=Threshold(s);
    ValleyCharacterDemo candidate=null;
    if(enemyTeam){
     float best=144;
     foreach(var actor in owner.rivals)if(actor&&actor.CanScout&&(!npc||(owner.StrategicView.Managed?!owner.StrategicView.Enemies(npc,actor):actor.Rabbit==npc.Rabbit))){
      float d=(actor.Position-entry).sqrMagnitude;if(d<best){best=d;candidate=actor;}
     }
    }else{
     candidate=owner.StrategicView.FriendNear(entry);
     float best=candidate?(candidate.Position-entry).sqrMagnitude:144;
     foreach(var actor in owner.rivals)if(owner.Allied(actor)&&actor.CanScout){
      float d=(actor.Position-entry).sqrMagnitude;if(d<best){best=d;candidate=actor;}
     }
    }
    if(!candidate||!owner.StrategicView.CanMount(candidate)||!Clear(s,candidate.transform))continue;
    var walk=entry-candidate.Position;
    if(Physics.SphereCast(candidate.Position+Vector3.up,.22f,walk.normalized,out var h,walk.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!h.transform.IsChildOf(candidate.transform))continue;
    Embark(s,candidate);s.outside=candidate.Position;
    return;
   }
  }
  void Scan(){
   if(Time.time<decision)return;
   decision=Time.time+.24f;
   var eye=transform.TransformPoint(0,1.56f,1.02f);
   var observer=places[0].actor;
   if(!observer)foreach(var s in places)if(s.actor&&s.Settled){observer=s.actor;break;}
   if(observer)ScoutTarget=observer.Acquire(eye-transform.up*.915f)?observer.EnemyCentre:eye+transform.forward*150;
   else{
    float best=85*85;ScoutTarget=eye+transform.forward*150;
    foreach(var actor in owner.rivals)if(actor&&!owner.Allied(actor)&&!actor.Fallen&&actor.Health>0){
     float d=(actor.Position-eye).sqrMagnitude;
     if(d<best){best=d;ScoutTarget=actor.Position+Vector3.up*1.18f;}
    }
   }
   var delta=ScoutTarget-eye;
   Threat=delta.sqrMagnitude<78*78&&observer&&SightFromCrew(observer,eye,ScoutTarget);
   if(Threat&&observer.IdentifiedCar)observer.ReportCar(ScoutTarget);
   float angle=Vector3.SignedAngle(transform.forward,Vector3.ProjectOnPlane(delta,transform.up),transform.up);
   foreach(var s in places)if(s.actor&&s.index!=0&&s.Settled){
    if(Threat&&places[0].Taken){
     if(s.index>=2&&!s.hatch&&roofSeat==null&&s.Inside)Roof(s);
     if(!s.hatch&&s.rise==0)s.open=!s.shattered&&angle*s.Side>=0&&angle*s.Side<121;
     s.pan=angle;
    }else{s.open=s.hatch=false;s.pan=0;}
   }
  }
  bool escaping;
  internal void ScoutTick(float dt,ValleyPlayer.Controls input){
   StepScout(dt,input);
   // Leave boarding, transfers and exits on their own tracks, even when
   // a door, pickup, flood or change of driver ends the step early.
   foreach(var seat in places)
    if(seat!=null&&seat.actor&&seat.Settled)seat.actor.FollowScoutSeat(this,seat);
  }
  void StepScout(float dt,ValleyPlayer.Controls input){
   if(CheckFlood()){
    DropRequested=false;
    escaping|=input.interact;
    foreach(var seat in places)if(seat.Taken){
     seat.open=seat.hatch=false;
     if((seat.actor||escaping)&&seat.Inside&&!seat.exit){
      seat.outside=SwimExit(Threshold(seat));seat.exit=true;
     }
     MoveSeat(seat,dt);
    }
    Animate(dt,true);
    if(Occupants==0&&Time.time>parkUntil)Destroy(gameObject);
    return;
   }
   if(!HumanDriver&&launched==2&&rocketReset<=0)rocketReset=Time.time+FeedTime(3);
   if(!HumanDriver&&launched==2&&Time.time>=rocketReset){
    feedCredit[3]=0;
    foreach(var r in rockets)r.gameObject.SetActive(true);
    launched=0;Cue("Slam");
   }
   button.localPosition=SwitchAt-Vector3.up*(Time.time<rocketGate?.014f:0);
   foreach(var s in places){
    if(!s.Taken){if(s.enter>0)Remove(s);continue;}
    if(s.human?owner.Health<=0:s.actor.Health<=0||s.actor.Fallen){Remove(s);continue;}
    if(s.actor&&s.enter==0&&Vector3.Distance(s.outside,Threshold(s))>.25f){
     s.outside=Vector3.MoveTowards(s.outside,Threshold(s),dt*3.45f);continue;
    }
    MoveSeat(s,dt);
   }
   if(Occupants==0){if(Time.time>parkUntil)Destroy(gameObject);return;}
   var driver=places[0];
   if(!driver.Taken&&(localSeat==null||replaceDriver)){
    Speed=0;
    foreach(var s in places)if(s.actor&&s.Settled){
     s.open=s.hatch=false;
     if(s.Inside&&Transfer(s,0))break;
    }
   }
   Scan();
   if(DropRequested&&!AlliedPassenger)DropRequested=false;
   if(DropRequested){StopForPassenger(dt);return;}
   CheckPickup(driver);
   if(driver.Taken&&(Time.time<boardingUntil||driver.human))Recruit();
   bool wait=!driver.Settled||WaitingForPlayer;
   foreach(var s in places)if(s.Taken&&!s.Settled)wait=true;
   if(driver.actor&&!Human&&Occupants<4&&Time.time<checkAt)wait=true;
   if(wait){Speed=0;Animate(dt,true);return;}
   float gas=input.move.y,steer=input.move.x;
   bool boost=input.run,fix=Input.GetKey(KeyCode.X);
   if(driver.actor){
    var goal=Threat?ScoutTarget:driver.actor.RoomOrder(driver.actor.raidGoal??(owner.Teams&&owner.StrategicView.Managed?transform.position+transform.forward*6:enemyTeam?owner.GameCentre:owner.transform.position+owner.transform.forward*20));
    if(!Threat&&CanRespond(driver.actor))goal=driver.actor.RespondToCar(goal);
    var d=Vector3.ProjectOnPlane(goal-transform.position,Vector3.up);
    float ang=Vector3.SignedAngle(transform.forward,d,Vector3.up);
    bool stranded=RoadBlocked(dt,Threat||d.magnitude<4||Hull<54||AlliedPassenger,ang);
    if(stranded&&Mathf.Abs(Speed)<1){
     foreach(var passenger in places)if(passenger.actor&&passenger.Settled){
      passenger.open=passenger.hatch=false;
      if(passenger.Inside&&Clear(passenger,passenger.actor.transform)){passenger.exit=true;}
     }
    }
    if(stuck>.31f&&Time.time>=reverseUntil&&(Threat||Hull>=54)&&d.sqrMagnitude>4)
     BeginBackout(Mathf.Abs(laneTurn)>4?Mathf.Sign(laneTurn):ang>=0?1:-1);
    bool reverse=Time.time<reverseUntil;
    steer=reverse?steerAvoid:Mathf.Clamp(ang/32,-1,1);
    bool indoors=driver.actor.RoomAssault&&!Threat;
    gas=reverse?-1:d.magnitude<(Threat?11:indoors?.83f:2)?0:Mathf.Abs(ang)>35?.34f:.88f;
    if(indoors&&d.magnitude<9)gas=Mathf.Min(gas,.28f);
    boost=!indoors&&!Threat&&Mathf.Abs(ang)<9;fix=Hull<=25||!Threat&&Hull<54;
    if(Threat||fix||indoors||AlliedPassenger||!DriveDetour(driver.actor,goal,ref gas,ref steer,ref boost))
     Navigate(goal,ref gas,ref steer,ref boost);
    if(Threat&&Mathf.Abs(ang)<16&&!fix&&driver.actor.CrewRecognises()&&
     SightFromCrew(driver.actor,transform.TransformPoint(0,1.56f,1.02f),driver.actor.EnemyCentre)){
     ScoutTarget=driver.actor.EnemyCentre;
     var plate=driver.actor.IdentifiedCar;
     if(plate&&owner.Teams&&owner.StrategicView.Managed){
      driver.actor.ReportCar(ScoutTarget);
      if(launched<2&&Time.time>=rocketGate&&VehicleSight(rockets[launched].position,plate,true,true,out var aim)&&Launch(aim))
       driver.actor.ReviewCounterShot(1);
     }else if(assault&&(launched==2||d.magnitude<14))AimScout(ScoutTarget,true,true);
     else if(d.magnitude>6)Launch(ScoutTarget);
    }
   }
   Drive(dt,gas,steer,boost,fix,false,false,false);
  }
  void ScoutHud(string supplies){
   var s=localSeat;if(!s.Settled)return;
   string text=Flooded?"E  OPEN DOOR / SWIM OUT":s.hatch||s.open?"E  RETRACT":OnHandle&&!s.shattered?"E  WINDOW":AlliedPassenger?"E  REQUEST STOP":"E  EXIT";
   if(Time.time<dropBlockedUntil)text="EXIT BLOCKED  /  TRY AGAIN";
   if(DropRequested)text=dropSearchUntil>0?"FINDING CLEAR EXIT":"STOPPING";
   if(!DropRequested&&s.index>=2)text+=s.hatch?"    SPACE  SIT":roofSeat==null?"    SPACE  ROOF":"    ROOF BUSY";
   string weapon="";
   if(s.index==0&&s.Inside){
    Reticle();
    weapon=scoutPrimary?FeedLabel(slot,slot==1?"MG":"FLAME"):FeedLabel(3,"ROCKET");
   }else if(Personal)weapon=$"AMMO  {owner.Equipment.Ammo}";
   owner.view.GetComponent<ValleyTape>().DrivePanel($"S{design}  SEAT {s.index+1}  {Occupants}/4",Speed,Hull,Repairing,repair,weapon,
    $"1-4 SEAT   V VIEW   {text}"+(s.index==0?"   R RELOAD   X REPAIR":""),supplies);
  }
 }
}
