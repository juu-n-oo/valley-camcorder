using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  internal sealed class Place
  {
   internal int index;
   internal int Side=>index%2==0?-1:1;
   // Door pivots belong to the shell. This adjustment only moves
   // the seat rail, hip, leg targets, and corresponding eye point.
   internal float railOffset;
   internal float Z=>(index<2?.155f:-.676f)-railOffset;
   internal Vector3 Cushion=>new(.415f*Side,.345f,Z);
   internal Transform door,pane,crank;
   internal ValleyCharacterDemo actor;
   internal bool human,exit,open,hatch,shattered;
   internal bool Taken=>human||actor;
   internal float arrivalYaw,enter,glass,lean,rise,transfer,pan,tilt;
   internal bool approached;
   internal Vector3 outside,from;
   internal bool Settled=>Taken&&enter>=1&&transfer>=1&&!exit;
   internal bool Exposed=>open&&lean>.94f||hatch&&rise>.94f;
   internal bool Inside=>rise==0&&lean==0&&glass==0&&!open&&!hatch;
   internal void CopyOccupant(Place source,Vector3 start){
    human=source.human;actor=source.actor;source.human=false;source.actor=null;
    source.enter=0;enter=1;transfer=0;from=start;pan=tilt=0;
   }
  }
  internal readonly Place[] places=new Place[4];
  internal Place localSeat,roofSeat;
  internal bool Scout=>design!=0;
  internal bool Personal=>Scout&&localSeat!=null&&localSeat.Settled&&(localSeat.Exposed||localSeat.index==1&&localSeat.Inside&&Mathf.Abs(localSeat.pan)<52);
  int design;
  Transform screen,button;
  readonly Transform[] rockets=new Transform[2];
  float boardingUntil,checkAt,rocketReset,rocketGate,rough;
  int launched;
  bool enemyTeam,replaceDriver;
  internal int Occupants{get{int count=0;foreach(var s in places)if(s.Taken)count++;return count;}}
  internal Place FindSeat(ValleyCharacterDemo actor){
   foreach(var s in places)if(s.actor==actor)return s;
   return null;
  }
  void BuildScout(HouseKit k,Skin shell){
   // Keep animation pivots and collision zones. A loaded shell already
   // owns the body, door, wheel, roof and glass silhouettes.
   Transform Guide(string key,Vector3 p=default,Transform parent=null)=>
    shell!=null?Node(parent?parent:transform,key,p):Part(key,p,parent);
   design=k.scout;enemyTeam=npc&&!owner.Allied(npc);
   Ink("Accent",k.paint["Rim"]);Ink("Tape",HouseKit.Hex("cb883f"));
   var glass=paints["Glass"]=new Material(owner.Facilities.ParticleMaterial);
   glass.SetColor("_BaseColor",new Color(.035f,.055f,.09f,1));
   glass.SetFloat("_Kind",41);glass.SetFloat("_Opacity",.14f);glass.SetFloat("_Cull",2);
   glass.SetShaderPassEnabled("ShadowCaster",false);
   if(shell==null){Part("S"+design);Part("Cab");}
   screen=Guide("Screen");Block(new(0,1.465f,.809f),new(1.66f,.595f,.027f),screen);
   button=Part("Switch",new(0,1.299f,.75f));
   helm=Guide("Helm",new(-.415f,1.018f,.62f));
   Block(new(0,.341f,0),new(1.83f,.33f,3.77f));
   Block(new(0,.768f,1.344f),new(1.78f,.586f,1.101f));
   Block(new(0,.788f,-1.49f),new(1.78f,.635f,.797f));
   Block(new(0,1.831f,.197f),new(1.758f,.119f,1.093f));
   Block(new(0,1.494f,design<=4?-1.61f:-1.108f),new(1.736f,.81f,.085f));
   for(int a=-1;a<=1;a+=2){
    Block(new(.684f*a,1.827f,-.723f),new(.423f,.113f,.83f));
    int side=(a+1)/2;
    var station=new Vector3(a*.876f,1.144f,1.073f);
    var rocket=rockets[side]=shell!=null&&shell.pieces[22+side]?
     Node(transform,"Dart",station):Part("Dart",station);
    rocket.localScale=new(1,1,1.215f);
    if(design!=2&&a==1)continue;
    var grill=Guide("Bonnet",design==2?new(.391f*a,.023f,.337f):Vector3.zero);
    if(design==2)grill.localScale=new(.834f,1,.781f);
    Block(new(0,1.101f,1.366f),new(.94f,.062f,.839f),grill);
    trim.Add(grill);

   }

   for(int i=0;i<4;i++){
    var s=places[i]=new Place{index=i};
    var d=s.door=Node(transform,"Door "+i,new(.879f*s.Side,0,s.Z+.548f));
    var skin=Node(d,"Shell",default);skin.localScale=new(s.Side,1,1);
    if(shell==null){
     var panel=Part("Panel",default,skin);
     if(design==3)panel.Find("PanelBody").GetComponent<Renderer>().sharedMaterial=paints[i<2?"Front":"Rear"];
    }
    s.pane=Node(d,"Glass guide",default);if(shell==null)Part("Slide",default,s.pane);
    s.crank=Guide("Winder",new(-.113f,.939f,-.265f),skin);
    // Mirror the artwork only. BoxCollider requires positive world scale.
    var plate=Node(d,design==2?"Shield":"Vent",default);
    if(shell==null)Part(plate.name,default,plate).localScale=new(s.Side,1,1);
    Block(new(s.Side*.064f,.814f,-.473f),new(.05f,.361f,.628f),plate);
    trim.Add(plate);
    if(shell==null)Part("Chair",new(.415f*s.Side,0,s.Z));
    Block(new(0,.805f,-.45f),new(.096f,.71f,.89f),d);
    Block(new(0,1.46f,-.45f),new(.031f,.57f,.806f),s.pane);
   }
   door=places[0].door;
   boardingUntil=Time.time+8;checkAt=Time.time+1.8f;
  }
  internal Vector3 Threshold(Place s)=>transform.TransformPoint(1.76f*s.Side,0,s.Z-.111f);
  internal bool Clear(Place s,Transform actor){
   return DoorLanding(Threshold(s),s.Side,actor,out s.outside);
  }
  internal void Embark(Place s,ValleyCharacterDemo ai){
   if(walkDoor==s)CancelWalk("seatTaken");
   s.approached=false;
   s.arrivalYaw=Mathf.DeltaAngle(transform.eulerAngles.y,(ai?ai.transform:owner.transform).eulerAngles.y);
   s.actor=ai;s.human=!ai;s.enter=0;s.transfer=1;s.pan=s.tilt=0;s.exit=false;
   if(ai){ai.BoardHouse(this);if(s.index==0)npc=ai;}
   else{localSeat=s;Human=true;owner.BoardHouse(this);}
   if(!Clear(s,ai?ai.transform:owner.transform))s.outside=Threshold(s);
   if(!ai)s.outside=owner.transform.position;
   checkAt=Mathf.Min(boardingUntil,Time.time+2.25f);
  }
  internal bool CrewCollider(Collider c){
   var actor=c.GetComponentInParent<ValleyCharacterDemo>();
   return actor&&actor.armor==this;
  }
  const float DoorReach=1.05f;
  const float PickupRange=11f;
  Place reservedDoor;
  Vector3 lastWalker;
  float waitDeadline,progressDeadline,bestGap;
  bool sampled,offered;
  internal bool WaitingForPlayer=>reservedDoor!=null;
  internal bool AtPassengerDoor=>WaitingForPlayer&&
   (Threshold(reservedDoor)-owner.transform.position).sqrMagnitude<=DoorReach*DoorReach;

  Place NearestDoor(bool passengerOnly,bool checkClear){
   Place best=null;
   float limit=checkClear?DoorReach*DoorReach:float.PositiveInfinity;
   foreach(var seat in places){
    if(seat.Taken||passengerOnly&&seat.index==0)continue;
    float gap=(Threshold(seat)-owner.transform.position).sqrMagnitude;
    if(gap>limit||checkClear&&!Clear(seat,owner.transform))continue;
    best=seat;limit=gap;
   }
   return best;
  }

  // Sample the pedestrian's own movement, so a passing car cannot trigger a pickup.
  void CheckPickup(Place driver){
   var walker=owner.transform.position;
   var toCar=Vector3.ProjectOnPlane(transform.position-walker,Vector3.up);
   if(!driver.actor||!owner.Allied(driver.actor)||!owner.CanBoardScout||
      Occupants>=4||Mathf.Abs(Speed)>1||toCar.sqrMagnitude>PickupRange*PickupRange||
      Mathf.Abs(walker.y-transform.position.y)>2.25f){
    reservedDoor=null;sampled=false;
    if(toCar.sqrMagnitude>PickupRange*PickupRange||!driver.actor)offered=false;
    return;
   }
   if(offered&&!WaitingForPlayer)return;
   var seat=NearestDoor(true,false);
   if(seat==null){reservedDoor=null;return;}
   float gap=Vector3.Distance(walker,Threshold(seat));
   float now=Time.time;
   if(!WaitingForPlayer){
    if(!sampled){lastWalker=walker;sampled=true;}
    var stride=Vector3.ProjectOnPlane(walker-lastWalker,Vector3.up);
    if(gap>1.35f){
     if(stride.sqrMagnitude<.04f)return;
     lastWalker=walker;
     if(Vector3.Dot(stride.normalized,toCar.normalized)<.52f)return;
    }
    offered=true;
    waitDeadline=now+6;
    progressDeadline=now+1.8f;
    bestGap=gap;
   }
   if(gap<bestGap-.18f||gap<=1.35f){
    bestGap=gap;
    progressDeadline=now+1.8f;
   }
   reservedDoor=now>=waitDeadline||now>=progressDeadline||gap>bestGap+1.25f?null:seat;
  }

  internal bool JoinPlayer(){
   if(Flooded)return false;
   if(!owner.CanBoardScout||Human||Mathf.Abs(Speed)>1)return false;
   if(Occupants>0&&(enemyTeam||places[0].actor&&!owner.Allied(places[0].actor)))return false;
   var seat=NearestDoor(false,true);
   if(seat==null)return false;
   reservedDoor=null;offered=true;
   enemyTeam=false;Embark(seat,null);return true;
  }
  internal bool AlliedPassenger=>localSeat!=null&&localSeat.index!=0&&owner.Allied(places[0].actor);
  internal bool DropRequested {get;private set;}
  float dropSearchUntil,dropBlockedUntil;
  internal void RequestDrop(){
   DropRequested=true;
   dropSearchUntil=dropBlockedUntil=0;
  }
  void StopForPassenger(float dt){
   // Brake to zero before using the same floor and doorway test as a manual exit.
   // If the first stop is obstructed, creep forward briefly and check again.
   bool searching=dropSearchUntil>0;
   if(searching&&Time.time>=dropSearchUntil){
    DropRequested=false;dropBlockedUntil=Time.time+2;
    return;
   }
   if(searching&&!Clear(localSeat,owner.transform)){
    Drive(dt,.09f,0,false,false,false,false,false);
    return;
   }
   if(Speed!=0){
    Drive(dt,0,0,false,false,false,false,false,serviceBrake:true);
    return;
   }
   Animate(dt,true);
   if(!Clear(localSeat,owner.transform)){
    if(!searching)dropSearchUntil=Time.time+5;
    return;
   }
   DropRequested=false;
   localSeat.exit=true;

  }

  void Remove(Place s){
   if(s.index==0)CancelWalk("driverOut");
   if(s.approached&&s.actor){DoorRecord(s,s.actor.Fallen||s.actor.Health<=0?"fallen":"exit");s.actor.LeftScout();}
   s.approached=false;
   Outside=s.outside;
   if(s==roofSeat){roofSeat=null;OpenLiner(0);}
   if(s.human){
    DropRequested=false;dropBlockedUntil=0;
    // Do not treat the passenger stepping down as a fresh pickup.
    offered=true;reservedDoor=null;
    owner.LeaveHouse(this);Human=false;localSeat=null;
   }
   if(s.actor)s.actor.LeaveHouse(this);
   s.actor=null;s.human=s.exit=s.open=s.hatch=false;
   s.rise=s.lean=s.enter=s.glass=0;
   s.door.localRotation=Quaternion.identity;s.pane.localPosition=Vector3.zero;s.crank.localRotation=Quaternion.identity;
   if(s.index==0){replaceDriver=Occupants>0;npc=null;Speed=0;checkAt=Time.time+1.2f;}
   if(Occupants==0){parkUntil=Time.time+180;motor.volume=0;lit=false;Animate(.5f,false);}
  }
  internal bool Transfer(Place s,int to){
   var dest=places[to];
   if(dest.Taken||!s.Settled||!s.Inside||Mathf.Abs(Speed)>1)return false;
   bool drove=s.index==0;
   if(drove||dest==walkDoor)CancelWalk("transfer");
   dest.approached=s.approached;s.approached=false;
   dest.CopyOccupant(s,s.Cushion);
   if(dest.human)localSeat=dest;
   if(drove)npc=null;
   if(to==0){replaceDriver=false;npc=dest.actor;}
   return true;
  }
  internal bool Roof(Place s){
   if(s.index<2||!s.Settled||s.glass>0||s.open||roofSeat!=null&&roofSeat!=s)return false;
   s.hatch=!s.hatch;roofSeat=s;return true;
  }
  internal Vector3 PositionInCar(Place s){
   float Phase(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,s.enter));
   var edge=new Vector3(1.47f*s.Side,.305f,EntryLine(s));
   var start=transform.InverseTransformPoint(s.outside);
   var p=Vector3.Lerp(ApproachDoor(s,start,edge,s.enter),s.Cushion,Phase(.30f,.762f));
   p.y+=.055f*Phase(.21f,.37f)*(1-Phase(.56f,.78f))+SillLift(s.enter);
   // In the short rear aperture the tyre projects into the step. Weight
   // the inside foot and lift the hip forward before settling back.
   float arch=RearArch(s)*Phase(.29f,.475f)*(1-Phase(.53f,.716f));
   p.y+=.097f*arch;
   // Delay the forward shift until the trailing knee is through the
   // short doorway. Turning here pushes it through the closed front door.
   p.z+=.012f*arch;
   if(s.index<2&&(TightFrontDoor||design==5||design==7))
    p.z-=(design==5?.102f:design==7?.079f:.039f)*Phase(.365f,.485f)*(1-Phase(.51f,.605f));
   if(s.index>=2&&design==3)
    p.z-=.025f*Phase(.165f,.27f)*(1-Phase(.39f,.50f));
   // Clear the high left wheel cover before the S4 rear passenger
   // swings the right knee and forearm across the back of the opening.
   if(s.index==2&&design==4){
    float pastArch=Phase(.335f,.48f)*(1-Phase(.514f,.636f));
    p.z+=.119f*pastArch;
    p.y+=.041f*pastArch;
   }
   if(s.transfer<1)p=Vector3.Lerp(s.from,s.Cushion,Mathf.SmoothStep(0,1,s.transfer))+Vector3.up*(.13f*Mathf.Sin(s.transfer*Mathf.PI));
   p+=new Vector3(.556f*s.Side,.324f,0)*s.lean;
   if(s.transfer<1&&Mathf.Abs(s.from.z-s.Cushion.z)>.4f){
    float u=s.transfer;
    p=Vector3.Lerp(s.from,new(0,.39f,s.from.z),PhaseRide(0,.31f,u));
    p=Vector3.Lerp(p,new(0,.39f,s.Cushion.z),PhaseRide(.31f,.69f,u));
    p=Vector3.Lerp(p,s.Cushion,PhaseRide(.69f,1,u));
   }
   p.x=Mathf.Lerp(p.x,0,PhaseRide(.12f,.52f,s.rise));
   p.z=Mathf.Lerp(p.z,-.605f,PhaseRide(.12f,.52f,s.rise));
   p.y=Mathf.Lerp(p.y,.668f,PhaseRide(.35f,.94f,s.rise));
   return transform.TransformPoint(p);
  }
  internal Quaternion RotationInCar(Place s)=>BoardingBasis(s.enter)*Quaternion.Euler(0,
   Mathf.DeltaAngle(0,Mathf.LerpAngle(s.exit?0:s.arrivalYaw,-s.Side*86,PhaseRide(0,.185f,s.enter)))*(1-PhaseRide(design==3&&s.index<2?.57f:.50f,.81f,s.enter))+s.pan*Mathf.Max(s.lean,s.rise),0);
  internal float SitInCar(Place s)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.51f,s.enter))*(1-PhaseRide(.31f,.9f,s.rise));
  internal Vector3 Foot(Place s,float side)=>transform.TransformPoint(.415f*s.Side+side*.11f,.55f,s.Z+.267f);
  internal Vector3 Palm(Place s,int side){
   if(side==s.Side&&s.glass>0&&s.glass<1)return s.crank.TransformPoint(-.07f,-.119f,0);
   if(s.index==0&&s.lean==0)return Grip(side);
   return PositionInCar(s)+RotationInCar(s)*new Vector3(.16f*side,.43f,.228f)*SizeFactor;
  }
  internal void MoveSeat(Place s,float dt){
   s.transfer=Mathf.MoveTowards(s.transfer,1,dt*1.48f);
   float before=s.enter;
   if(s.exit&&!Flooded&&before>.57f&&before-dt*.613f<=.57f){
    var prior=s.outside;
    if(!Clear(s,s.human?owner.transform:s.actor.transform)){
     s.outside=prior;s.exit=false;s.arrivalYaw=0;
     if(s.approached)DoorRecord(s,"doorBlocked");
     if(s.human)dropBlockedUntil=Time.time+2;
    }
   }
   s.enter=Mathf.MoveTowards(s.enter,s.exit?0:1,dt*.613f);
   if(s.approached&&before<1&&s.enter==1)DoorRecord(s,"seated");
   if(before!=s.enter&&owner.sound){
    if(before==0||before==1)owner.sound.DoorCue(s.door.position,true);
    if(s.enter==0||s.enter==1)owner.sound.DoorCue(s.door.position,false);
   }
   s.door.localRotation=Quaternion.Euler(0,-s.Side*(95+7*RearArch(s))*DoorSwing(s.enter),0);
   if(s.exit&&s.enter==0){
    var previous=s.outside;
    if(!Flooded&&(!Clear(s,s.human?owner.transform:s.actor.transform)||(s.outside-previous).sqrMagnitude>.12f*.12f)){
     s.outside=previous;s.exit=false;s.arrivalYaw=0;
     if(s.approached)DoorRecord(s,"exitOccupied");
     if(s.human)dropBlockedUntil=Time.time+2;
     return;
    }
    Remove(s);return;
   }
   if(s.shattered)s.open=false;
   if(!s.open||s.glass>=1)s.lean=Mathf.MoveTowards(s.lean,s.open?1:0,dt*2.24f);
   if(s.lean==0)s.glass=Mathf.MoveTowards(s.glass,s.open?1:0,dt*1.07f);
   s.pane.localPosition=Vector3.down*(s.glass*.628f);
   s.crank.localRotation=Quaternion.Euler(720*Mathf.SmoothStep(0,1,s.glass),0,0);
   s.rise=Mathf.MoveTowards(s.rise,s.hatch?1:0,dt*.862f);
   if(s==roofSeat){OpenLiner(s.rise);if(!s.hatch&&s.rise==0)roofSeat=null;}
  }
 }
}
