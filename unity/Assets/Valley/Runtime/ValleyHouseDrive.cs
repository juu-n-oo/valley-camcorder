using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  internal float SizeFactor=>transform.localScale.x;
  internal Vector3 HullTarget=>transform.TransformPoint(0,1.03f,0);
  internal void RollingStart(){
   if(Scout){localSeat.enter=localSeat.transfer=1;localSeat.door.localRotation=Quaternion.identity;}
   Board=1;Speed=3.4f;RollForward(0);
  }
  internal void RollForward(float dt){
   Drive(dt,3.4f/(Scout?17:tracks?6:10),0,false,false,false,false,false);
   if(!owner.Car)return;
   owner.transform.SetPositionAndRotation(Scout?PositionInCar(localSeat):Rider,transform.rotation);
   CameraPose(true);
  }
  internal bool Human;
  internal bool ReviewDrive;
  internal Vector3 Outside;
  internal float Sit=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.52f,Board));
  internal Vector3 Grip(int sign)=>helm.TransformPoint(sign*.192f,.041f,-.068f);
  internal Vector3 Rider {
   get{
    float Fade(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,Board));
    var start=transform.InverseTransformPoint(Outside);
    float line=EntryLine(null);
    var p=ApproachDoor(null,start,new Vector3(-1.63f,start.y,line),Board);
    p=Vector3.Lerp(p,new Vector3(-.392f,.627f,line),Fade(.308f,.695f));
    // Transfer height into the vehicle frame before crossing. A downhill
    // landing must not pull the hips through the raised track housing.
    p.y=Mathf.Lerp(start.y,.627f,Fade(.16f,.395f));
    p.y+=.106f*Fade(.21f,.39f)*(1-Fade(.52f,.74f))+SillLift(Board);
    p.z-=JambRetreat(Board);
    return Vector3.Lerp(transform.TransformPoint(p),Seat,Fade(.59f,.858f));
   }
  }
  float arrivalYaw;
  Quaternion BoardingBasis(float t){
   var flat=Vector3.ProjectOnPlane(transform.forward,Vector3.up);
   if(flat.sqrMagnitude<.001f)return transform.rotation;
   return Quaternion.Slerp(Quaternion.LookRotation(flat),transform.rotation,PhaseRide(.14f,.56f,t));
  }
  internal Quaternion Facing=>BoardingBasis(Board)*Quaternion.Euler(0,
   Mathf.DeltaAngle(0,Mathf.LerpAngle(Leaving?0:arrivalYaw,82,PhaseRide(0,.185f,Board)))*(1-PhaseRide(.505f,.759f,Board)),0);
  readonly RaycastHit[] samples=new RaycastHit[24];
  readonly Collider[] solids=new Collider[32];
  internal bool Floor(Vector3 at,out Vector3 ground){
   ground=default;float best=9;
   int count=Physics.RaycastNonAlloc(at+Vector3.up*1.25f,Vector3.down,samples,3,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   for(int i=0;i<count;i++){
    var h=samples[i];
    if(h.distance>=best||h.normal.y<.49f||Self(h.collider))continue;
    if(ValleyFallen.Live>0&&h.collider.TryGetComponent<ValleyFallen>(out _))continue;
    if(h.collider is CharacterController||h.collider.name=="Loose fragment"||
       h.collider is CapsuleCollider&&h.collider.GetComponentInParent<ValleyCharacterDemo>())continue;
    // A desk top and a sill cannot support a wheel while the bumper is pushing them away.
    if(h.point.y>at.y+.21f&&ValleyMapInteractions.Breachable(h.collider,owner.world))continue;
    ground=h.point;best=h.distance;
   }
   return best<9;
  }
  bool Self(Collider c)=>c.transform.IsChildOf(transform)||Scout&&CrewCollider(c)||Human&&c.GetComponentInParent<ValleyPlayer>()==owner||npc&&c.GetComponentInParent<ValleyCharacterDemo>()==npc;
  static readonly Collider[] doorOccupants=new Collider[16];
  internal static bool Room(Vector3 at,Vector3 dir,Transform buyer=null){
   var q=Quaternion.LookRotation(dir);
   const int mask=Physics.DefaultRaycastLayers;
   const QueryTriggerInteraction triggers=QueryTriggerInteraction.Ignore;
   if(Physics.CheckBox(at+Vector3.up*1.49f,new(1.02f,1.17f,2.03f),q,mask,triggers))return false;
   var centre=at+q*new Vector3(-1.55f,1.11f,-.66f);
   var extent=new Vector3(.59f,.88f,.67f);
   if(!buyer){
    if(Physics.CheckBox(centre,extent,q,mask,triggers))return false;
   }else{
    // An on-foot buyer already occupies the driver doorway, never the hull.
    int n=Physics.OverlapBoxNonAlloc(centre,extent,doorOccupants,q,mask,triggers);
    if(n==doorOccupants.Length)return false;
    for(int i=0;i<n;i++)if(!doorOccupants[i].transform.IsChildOf(buyer))return false;
   }
   return Physics.Raycast(at+q*new Vector3(-1.65f,.6f,-.55f),Vector3.down,1,mask,triggers);
  }
  internal bool Flooded {get;private set;}
  bool Afloat(Vector3 p)=>amphibious&&owner.world.Map.RiverAbove(p+Vector3.up*.08f);
  // The shell re-spaces track centres to the donor axle width in Outfit.
  float TrackHalfWidth=>(fit==null?.846f:fit.s[3])+.157f;
  bool DriveSurface(Vector3 at,out Vector3 p){
    if(FlightSurface(at,out p))return true;
   bool ground=Floor(at,out p);
   if(amphibious&&owner.world.Map.RiverAbove(at-Vector3.up*.55f)){
    float water=owner.world.Map.WaterLevel(at)-.16f;
    if(!ground||p.y<water){p=at;p.y=water;return true;}
   }
   return ground;
  }
  internal bool CheckFlood(){
   if(amphibious)return false;
   if(Flooded)return true;
   if(!owner.world.Map.RiverAbove(transform.position+Vector3.up*.96f))return false;
   Flooded=true;Speed=Steer=0;Repairing=lit=false;
   motor.Stop();music.Stop();Cue("Slam",.5f);
   return true;
  }
  Vector3 SwimExit(Vector3 point){
   float surface=owner.world.Map.WaterLevel(point);
   if(Floor(point,out var bed))point.y=Mathf.Max(bed.y,surface-1.08f);
   return point;
  }
  internal bool CanReachDoor(ValleyPlayer player){
   var delta=player.transform.position-Entry;
   if(delta.sqrMagnitude>1.75f*1.75f||Mathf.Abs(delta.y)>.56f||Vector3.Dot(delta,transform.right)>.25f)return false;
   var start=Entry+transform.right*.37f+Vector3.up*.82f;
   var path=player.transform.position+Vector3.up*.82f-start;
   int n=Physics.SphereCastNonAlloc(start,.19f,path.normalized,samples,path.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   for(int j=0;j<n;j++)if(!Self(samples[j].collider)&&!samples[j].transform.IsChildOf(player.transform))return false;
   return true;
  }
  internal bool ExitClear(ValleyPlayer boarding=null){
   if(Flooded){Outside=SwimExit(Entry);return true;}
   return DoorLanding(Entry,-1,boarding?boarding.transform:null,out Outside);
  }
  bool DoorLanding(Vector3 entry,int side,Transform actor,out Vector3 landing,bool exact=false){
   landing=entry;
   // Search farther along the vehicle if a tree blocks the first landing.
   // Each additional candidate still needs a clear path from the doorway.
   for(int i=0;i<(exact?1:20);i++){
    int lane=i%5;
    float offset=((lane+1)/2)*(lane%2==1?.53f:-.53f);
    var step=entry+transform.right*(side*(i/5)*.35f)+transform.forward*offset;
    if(!Floor(step,out var p)||Mathf.Abs(p.y-entry.y)>.48f||owner.world.Map.RiverAbove(p+Vector3.up*.5f))continue;
    bool blocked=false;
    int count=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*.31f,p+Vector3.up*1.34f,.29f,solids,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    for(int j=0;j<count;j++)if(!Self(solids[j])&&(!actor||!solids[j].transform.IsChildOf(actor))){blocked=true;break;}
    if(blocked)continue;
    var start=entry-transform.right*(side*.37f)+Vector3.up*.82f;
    var d=p+Vector3.up*.82f-start;
    int n=Physics.SphereCastNonAlloc(start,.19f,d.normalized,samples,d.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    for(int j=0;j<n;j++)if(!Self(samples[j].collider)&&(!actor||!samples[j].transform.IsChildOf(actor))){blocked=true;break;}
    if(!blocked){landing=p;return true;}
   }
   return false;
  }
  float ramAgain;
  Collider lastRam;
  // Try a tangent on a shallow strike. The original overlap test below
  // still rejects any surviving trunk, wall, other vehicle or occupant.
  bool Scrape(ref Vector3 at,Quaternion q,RaycastHit hit,float step,float scale,bool ai){
   var normal=Vector3.ProjectOnPlane(hit.normal,Vector3.up).normalized;
   var travel=at-transform.position;
   if(travel.sqrMagnitude<.000001f||normal.sqrMagnitude<.9f)return false;
   float closing=-Vector3.Dot(travel.normalized,normal);
   if(closing<.001f||closing>.53f)return false;
   var candidate=transform.position+Vector3.ProjectOnPlane(travel,normal)*.89f;
   candidate+=normal*Mathf.Min(.025f,travel.magnitude*.16f);
   for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
    var probe=candidate+q*new Vector3(i*.806f,0,j*1.38f)*scale;
    if(!DriveSurface(probe,out var p)||p.y-probe.y>step||probe.y-p.y>step+.41f)return false;
    if(ai&&!amphibious&&owner.world.Map.RiverAbove(p+Vector3.up*(ValleyWeather.Storm?.055f:.55f)))return false;
   }
   at=candidate;Speed*=1-.17f*closing;
   return true;
  }
  void Ram(Collider obstacle,Vector3 point,Vector3 dir,float throttle){
   if(Mathf.Abs(throttle)<.05f||lastRam==obstacle&&Time.time<ramAgain||!ValleyMapInteractions.Breachable(obstacle,owner.world))return;
   lastRam=obstacle;ramAgain=Time.time+.045f;
   // Impact energy belongs to the ram. Rifle and blast resistance stay independent.
   float force=(tracks?6.15f:5.18f)+Mathf.Min(2,Mathf.Abs(Speed)*.21f);
   if(obstacle is BoxCollider&&obstacle.bounds.size.y>1.7f)point.y=transform.position.y+.86f;
   owner.Facilities.BreachImpact(obstacle,point,dir,force,ram:true);
   if(traceDetours&&detourDriver&&detourTry>0){
    detourRam++;
    if(!obstacle||!obstacle.enabled||!obstacle.gameObject.activeInHierarchy)detourClear++;
   }
  }
  internal void StartRide(bool human){
   arrivalYaw=Mathf.DeltaAngle(transform.eulerAngles.y,(human?owner.transform:npc.transform).eulerAngles.y);
   CancelDetour();reconsiderUntil=pedestrianUntil=nextPedestrianReport=reseatAfter=0;
   Human=human;Board=0;Leaving=false;ExitClear();lastHealth=human?owner.Health:npc.Health;
  }
  float parkUntil=float.PositiveInfinity;
  float lastFlank=-5,lastHit=-20,repair,stuck,reverseUntil,steerAvoid,signalTimer;
  int lastHealth;
  internal bool Repairing;
  internal void Drive(float dt,float throttle,float steer,bool boost,bool fix,bool fire,bool hold,bool exit,bool serviceBrake=false){
   if(CheckFlood()){
    throttle=steer=0;fix=fire=hold=boost=false;
    if(!Scout&&npc)exit=true;
   }
   int hp=Human?owner.Health:npc?npc.Health:100;
   if(hp<lastHealth)Interrupt();
   lastHealth=hp;
   if(Board==0&&!Leaving)Outside=Human?owner.transform.position:Outside;
   if(exit&&Ready&&Mathf.Abs(Speed)<1&&ExitClear()){Leaving=true;}
   if(!Scout&&!Ready){
    Speed=0;float previousBoard=Board;Board=Mathf.MoveTowards(Board,Leaving?0:1,dt*.61f);
    door.localRotation=Quaternion.Euler(0,-97*DoorSwing(Board),0);
    if(Board!=previousBoard&&owner.sound){
     if(previousBoard==0||previousBoard==1)owner.sound.DoorCue(door.position,true);
     if(Board==1||Board==0)owner.sound.DoorCue(door.position,false);
    }
    if(Board==0&&Leaving){ReleaseRide(true);return;}
    Animate(dt,false);return;
   }
   if(Flooded){Animate(dt,true);return;}
   if(!Human&&Time.time<pedestrianUntil&&!Leaving&&!fix&&!Repairing){
    Speed=Steer=motorPedal=0;pedalInput=-1;
    Animate(dt,true);
    if(!Scout)Weapons(fire,hold);
    return;
   }
   Repairing=fix&&(Hull<100||MissingGlass)&&Time.time-lastHit>1.8f;
   if(Repairing){repair+=dt;if(repair>.6f){if(repair-dt<=.6f)FieldTrace.Note(Scout?places[0].actor:npc,"repair");Hull=Mathf.Min(100,Hull+dt*10);RestoreTrim();}throttle=0;}
   else repair=0;
   float max=Scout?Mathf.Lerp(17,8,rough):Afloat(transform.position)?(tracks?4:5):fastHull?(tracks?8:13):tracks?6:10;
   if(Hull<=25){max=0;Speed=0;}else if(Hull<=45)max*=.36f;
   bool brake=serviceBrake||Speed*throttle<0||Repairing;
   pedalInput=brake?-1:Mathf.Abs(throttle)>.18f?1:0;
   motorPedal=brake?0:Mathf.Min(1.52f,Mathf.Abs(throttle)*(boost?1.52f:1));
   Speed=Mathf.MoveTowards(Speed,throttle*max*(throttle<0?.45f:boost?1.57f:1),dt*(brake?15:throttle==0?5:Scout?11:7));
   Steer=Mathf.MoveTowards(Steer,steer,dt*5);
   var q=transform.rotation*Quaternion.Euler(0,max>0?Steer*dt*(tracks?68:Mathf.Clamp(Speed*33,-73,73)):0,0);
   // Decaying pitch impulse around the axles, settled by the terrain suspension.
   if(kickTime>0){
    kickTime=Mathf.Max(0,kickTime-dt);
    q*=Quaternion.Euler(-kickTime*dt*105,0,0);
   }
   var at=transform.position+q*Vector3.forward*(Speed*dt);
   var travel=at-transform.position;
   float previousLift=liftOver;
   at.y-=liftOver;
   if(Afloat(transform.position))at+=owner.world.Map.HullDrift(transform.position)*dt;
   float step=tracks?.69f:.235f;
   bool autoDriver=Scout?places[0].actor!=null:npc!=null;
   float scale=SizeFactor;
   bool ok=true;float y=0;Vector3 normal=Vector3.zero;
   Collider obstacleContact=null;
   for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
    var probe=at+q*new Vector3(a*.806f,0,b*1.38f)*scale;
    if(!DriveSurface(probe,out var p)||p.y-probe.y>step||probe.y-p.y>step+.41f){ok=false;continue;}
    if(autoDriver&&!amphibious&&owner.world.Map.RiverAbove(p+Vector3.up*(ValleyWeather.Storm?.055f:.55f)))ok=false;
    y+=p.y*.25f;normal+=new Vector3(-a*p.y/3.224f,0,-b*p.y/5.52f)/scale;
   }
   bool onSteps=FlightSurface(at,out _,out var grade);
   float rearRail=0,frontRail=0;
   if(onSteps){
    rearRail=Rail(-1.2f)*scale;frontRail=Rail(1.2f)*scale;
    normal=grade.Normal(Quaternion.Euler(0,q.eulerAngles.y,0),rearRail,frontRail,TrackHalfWidth*scale);
    ok=true;
   }
   if(Scout){
    rough=Mathf.MoveTowards(rough,Mathf.Clamp01(normal.magnitude*3+Mathf.Abs(at.y-y)*4),dt*4);
    q*=Quaternion.Euler(0,rough*Speed*dt*1.8f*Mathf.Sin(spin*1.63f),0);
   }
   // Sweep the leading bumper before floor probes so a stair or raised sill can take a hit.
   if(Mathf.Abs(Speed)>.01f){
    var dir=q*Vector3.forward*Mathf.Sign(Speed);
    float clearance=.32f;
    var center=transform.position+q*Vector3.up*((2.18f+clearance)*.5f*scale)+dir*(1.24f*scale);
    int hits=Physics.BoxCastNonAlloc(center,new Vector3(.925f,(2.18f-clearance)*.5f,.06f)*scale,dir,samples,q,.55f*scale+Mathf.Abs(Speed)*dt,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    RaycastHit first=default;
    for(int i=0;i<hits;i++){
     var h=samples[i];
     if(h.distance<=0||Self(h.collider)||Mathf.Abs(h.normal.y)>.66f)continue;
    if(StairContact(h.collider,at)||h.collider.name=="Loose fragment")continue;
     if(!first.collider||h.distance<first.distance)first=h;
    }
    if(first.collider&&(!ok||!Scrape(ref at,q,first,step,scale,autoDriver))
       &&ValleyMapInteractions.Breachable(first.collider,owner.world)){
     var obstacle=first.collider;
     Ram(obstacle,first.point,dir,throttle);
     // Fracture may disable a wall or remove just one tree from a shared
     // collider. Do not stop the hull if the lane has actually cleared.
     if(obstacle&&obstacle.enabled&&obstacle.gameObject.activeInHierarchy){
      int check=Physics.BoxCastNonAlloc(center,new Vector3(.925f,(2.18f-clearance)*.5f,.06f)*scale,
       dir,samples,q,.55f*scale+Mathf.Abs(Speed)*dt,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
      if(check==samples.Length)ok=false;
      for(int i=0;i<check;i++)if(samples[i].collider==obstacle&&samples[i].distance>0&&Mathf.Abs(samples[i].normal.y)<=.66f)ok=false;
     }
     if(ok)Speed*=tracks?.989f:.974f;
    }
   }
   {
    var flat=Quaternion.Euler(0,q.eulerAngles.y,0);
    q=Quaternion.Slerp(q,flat*Quaternion.FromToRotation(Vector3.up,(Vector3.up+normal).normalized),dt*12);
    if(onSteps)y=grade.Support(q,rearRail,frontRail,TrackHalfWidth*scale);
    at.y=Mathf.MoveTowards(at.y,y,dt*(tracks?5:3));
    if(!FallenSupport(ref at,ref q,scale,dt,travel))ok=false;
    int count=Physics.OverlapBoxNonAlloc(at+q*Vector3.up*(1.33f*scale+step*.5f),new(.936f*scale,1.20f*scale-step*.5f,1.83f*scale),solids,q,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    for(int i=0;i<count;i++)if(!Self(solids[i])){
    if(StairContact(solids[i],at))continue;
     if(ValleyFallen.Live>0&&solids[i].TryGetComponent<ValleyFallen>(out _))continue;
     if(solids[i].name=="Loose fragment"&&solids[i].attachedRigidbody is Rigidbody debris&&!debris.isKinematic){
      debris.AddForce(q*Vector3.forward*Mathf.Sign(Speed)*3+Vector3.up,ForceMode.VelocityChange);
      continue;
     }
     var push=q*Vector3.forward*Mathf.Sign(throttle);
     var probe=at+push*1.6f*scale+Vector3.up*.64f;
     var c=solids[i];
     if(!obstacleContact)obstacleContact=c;
     if(autoDriver&&stuck>.13f&&c is CapsuleCollider)PedestrianInside(c,scale);
     if(!enabled&&stuck==0)Debug.Log($"BLOCK {c.name} {c.bounds} at={at}");
     if(c is MeshCollider m&&!m.convex&&owner.world.timberTiles.ContainsKey(m)){
      if(Mathf.Abs(throttle)>.05f&&Time.time>=ramAgain){
       ramAgain=Time.time+.045f;owner.Facilities.BreachImpact(m,at+Vector3.up*.65f,push,8.8f,2.15f*scale,true);
      }
     }else Ram(c,c is MeshCollider?probe:c.ClosestPoint(probe),push,throttle);
     if(c&&c.enabled&&c.gameObject.activeInHierarchy&&!(ValleyFallen.Live>0&&c.TryGetComponent<ValleyFallen>(out _)))ok=false;
    }
   }
   if(autoDriver&&!amphibious&&owner.world.Map.RiverAbove(at+Vector3.up*(ValleyWeather.Storm?.055f:.65f)))ok=false;
   bool carBlocked=!ClearVehicleEnvelope(at,q,scale);
   if(carBlocked)ok=false;
   // A car that backed into a wall must first release its tail by
   // driving forward along the approach it just reversed through.
   bool releaseRear=autoDriver&&Speed>0&&throttle>0&&(Time.time<rockUntil||
    detourDriver&&detour.gear>0&&!aligning&&Time.time<detourUntil);
   bool releaseFront=autoDriver&&Speed<0&&throttle<0&&backClear>0&&Time.time<reverseUntil;
   if(!releaseRear&&!releaseFront)followingTrail=false;
   if(releaseRear&&(!ok||followingTrail)){
    followingTrail=!carBlocked&&FollowTrail(dt,step,scale,1,ref at,ref q);
    if(followingTrail){
     ok=true;
     if(!crept){crept=true;FieldTrace.Note(Scout?places[0].actor:npc,"reverseTrail");}
    }else if(!ok&&StraightRelease(dt,step,scale,1,ref at,ref q)){
     ok=true;
     if(!crept){crept=true;FieldTrace.Note(Scout?places[0].actor:npc,"reverseStraight");}
    }
   }else if(releaseFront&&(!ok||followingTrail)){
    bool clearOriginal=ok;
    followingTrail=!rearJammed&&!carBlocked&&FollowTrail(dt,step,scale,-1,ref at,ref q);
    if(followingTrail){
     ok=true;
     if(!crept){crept=true;FieldTrace.Note(Scout?places[0].actor:npc,"reverseTrail");}
    }else if(!clearOriginal&&!rearJammed&&StraightRelease(dt,step,scale,-1,ref at,ref q)){
     ok=true;
     if(!crept){crept=true;FieldTrace.Note(Scout?places[0].actor:npc,"reverseStraight");}
    }else if(!clearOriginal&&!rearJammed&&stuck>.18f){
     rearJammed=true;
     if(!carBlocked||!blockedNote)FieldTrace.Note(Scout?places[0].actor:npc,carBlocked?"queueBlocked":"reverseBlocked");
     blockedNote=true;
     // Give the following vehicle time to yield. At a static obstruction
     // rock the nose out or pivot, then reassess from the new heading.
     if(!carBlocked||stuck>.58f){
      reverseUntil=backClear=0;
      TryFreeNose(carBlocked,obstacleContact);
     }else rearJammed=false;
    }
   }
   if(!ok&&autoDriver&&detourDriver&&!onSteps){
    if(!carBlocked&&!obstacleContact&&SettleRoad(dt,step,scale,ref at,ref q))ok=true;
    if(!ok&&traceDetours){
     roadContact=obstacleContact;
     roadRejection=carBlocked?"traffic":obstacleContact?"envelope":
                   Time.time<pedestrianUntil?"pedestrian":"floorOrSweep";
    }
   }
   if(ok){
    if(!autoDriver||flight>=0||onSteps||Leaving)safeDepth=0;
    else if(!followingTrail&&Mathf.Abs(Speed)>.04f&&Time.time>=rockUntil)
     SaveTravelPose(transform.position,transform.rotation,Speed>0?1:-1);
    transform.SetPositionAndRotation(at,q);stuck=0;CheckFlood();
   }
   else {
    if(owner.Car==this&&owner.sound)owner.sound.BodyCheck(owner,Mathf.Abs(Speed));
    liftOver=previousLift;Speed=0;stuck+=dt;
    if(autoDriver&&Time.time<reverseUntil&&backClear>0)Steer=0;
   }
   Animate(dt,brake);
   if(!Scout&&!Flooded)Weapons(fire&&!fix,hold&&!fix);
  }
  // Capture *accepted* forward poses. Old corners are hints, never permission
  // to cross something that has moved or appeared since the outward pass.
  const int TrailCount=32;
  readonly Pose[] safeTrail=new Pose[TrailCount];
  int safeDepth,safeWrite,safeDirection;
  bool followingTrail;
  float safeTime;
  void SaveTravelPose(Vector3 before,Quaternion orientation,int direction){
   if(direction!=safeDirection){safeDepth=0;safeDirection=direction;}
   if(safeDepth>0){
    var last=safeTrail[(safeWrite+TrailCount-1)%TrailCount];
    float d=(before-last.position).sqrMagnitude;
    if(Time.time-safeTime>7||d>.81f)safeDepth=0;
    else if(d<.0081f&&Mathf.Abs(Quaternion.Dot(orientation,last.rotation))>.99975f)return;
   }
   safeTime=Time.time;
   safeTrail[safeWrite]=new Pose(before,orientation);
   safeWrite=(safeWrite+1)%TrailCount;
   safeDepth=Mathf.Min(safeDepth+1,TrailCount);
  }
  bool FollowTrail(float dt,float step,float scale,int direction,ref Vector3 at,ref Quaternion q){
   if(safeDepth<=0||direction==safeDirection||dt<=0||Time.time-safeTime>7||flight>=0||Afloat(transform.position))return false;
   var p=transform.position;
   var heading=transform.rotation;
   int slot=(safeWrite+TrailCount-1)%TrailCount;
   var previous=safeTrail[slot];
   var delta=previous.position-p;
   float gap=delta.magnitude;
   float yaw=Quaternion.Angle(heading,previous.rotation);
   // A stationary pivot or a final zero-displacement contact can share
   // the current origin. Skip duplicate origins only, never skip a corner.
   while(gap<.0001f&&safeDepth>1&&yaw<1.5f){
    safeDepth--;safeWrite=slot;
    slot=(slot+TrailCount-1)%TrailCount;
    previous=safeTrail[slot];delta=previous.position-p;
    gap=delta.magnitude;yaw=Quaternion.Angle(heading,previous.rotation);
   }
   // No side steps, wrong-way motion, teleports or unphysical yaw snaps.
   if(gap<.0001f||gap>.81f||yaw>12||direction*Vector3.Dot(delta,heading*Vector3.forward)<.78f*gap||
      (!tracks&&yaw>gap*35+.1f)){
    safeDepth=0;
    return false;
   }
   float length=Mathf.Min(direction*Speed*dt,Mathf.Min(.74f*dt,.048f));
   if(length<=0)return false;
   float fraction=Mathf.Min(1,length/Mathf.Max(.0001f,gap));
   if(yaw>.001f)fraction=Mathf.Min(fraction,dt*(tracks?68:73)/yaw);
   var candidate=p+delta*fraction;
   var rotation=Quaternion.Slerp(heading,previous.rotation,fraction);
   if(FlightSurface(candidate,out _)||!owner.world.Map.Walkable(candidate)||!ClearVehicleEnvelope(candidate,rotation,scale)||
      !amphibious&&owner.world.Map.RiverAbove(candidate+Vector3.up*(ValleyWeather.Storm?.055f:.65f)))return false;
   for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){
    var probe=candidate+rotation*new Vector3(.806f*x,0,1.38f*z)*scale;
    if(!DriveSurface(probe,out var ground)||ground.y-probe.y>step||probe.y-ground.y>step+.41f||
       !amphibious&&owner.world.Map.RiverAbove(ground+Vector3.up*(ValleyWeather.Storm?.055f:.55f)))return false;
   }
   int n=Physics.OverlapBoxNonAlloc(candidate+rotation*Vector3.up*(1.33f*scale+step*.5f),
      new(.936f*scale,1.20f*scale-step*.5f,1.83f*scale),solids,rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   if(n==solids.Length)return false;
   for(int i=0;i<n;i++)if(!Self(solids[i])&&!StairContact(solids[i],candidate))return false;
   if(fraction>=1){safeDepth--;safeWrite=slot;}
   at=candidate;q=rotation;Steer=0;Speed=direction*gap*fraction/dt;
   return true;
  }
  // Try to retrace the last accepted attitude when a steering correction
  // alone would swing the front corner into a post during reverse. No warp:
  // one real drive step, four floor checks and the original hull envelope.
  bool StraightRelease(float dt,float step,float scale,int direction,ref Vector3 at,ref Quaternion q){
   var rotation=transform.rotation;
   float distance=Mathf.Min(direction*Speed*dt,Mathf.Min(.74f*dt,.048f));
   if(distance<=0||flight>=0||Afloat(transform.position))return false;
   var candidate=transform.position+rotation*Vector3.forward*(distance*direction);
   if(!ClearVehicleEnvelope(candidate,rotation,scale))return false;
   float level=0;
   for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){
    var probe=candidate+rotation*new Vector3(.806f*x,0,1.38f*z)*scale;
    if(!DriveSurface(probe,out var ground)||ground.y-probe.y>step||probe.y-ground.y>step+.41f||
       !amphibious&&owner.world.Map.RiverAbove(ground+Vector3.up*(ValleyWeather.Storm?.055f:.55f)))return false;
    level+=ground.y*.25f;
   }
   if(FlightSurface(candidate,out _,out var grade))
    level=grade.Support(rotation,Rail(-1.2f)*scale,Rail(1.2f)*scale,TrackHalfWidth*scale);
   var straight=candidate;
   candidate.y=Mathf.MoveTowards(candidate.y,level,distance*.42f);
   if(!owner.world.Map.Walkable(candidate)||!amphibious&&owner.world.Map.RiverAbove(candidate+Vector3.up*(ValleyWeather.Storm?.055f:.65f)))return false;
   // Only a pure translation can prove separation along the longitudinal axis.
   // If the suspension correction would roll over an actor, retest every
   // obstacle at the original pitch/height before accepting that translation.
   var half=new Vector3(.936f*scale,1.20f*scale-step*.5f,1.83f*scale);
   var lift=rotation*Vector3.up*(1.33f*scale+step*.5f);
   bool separating=false;
   for(int pass=0;pass<2;pass++){
    separating=false;
    int count=Physics.OverlapBoxNonAlloc(candidate+lift,half,solids,rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    if(count==solids.Length)return false;
    for(int i=0;i<count;i++){
     var c=solids[i];
     if(Self(c)||StairContact(c,candidate))continue;
     if(c is not CapsuleCollider capsule||!capsule.GetComponentInParent<ValleyCharacterDemo>()||
        !CapsuleBehindFace(capsule,rotation,half,lift,direction))return false;
     separating=true;
    }
    if(!separating||pass==1)break;
    if(Mathf.Abs(straight.y-level)>.055f||!owner.world.Map.Walkable(straight)||
       !amphibious&&owner.world.Map.RiverAbove(straight+Vector3.up*(ValleyWeather.Storm?.055f:.65f)))return false;
    candidate=straight;
   }
   if(separating&&!crept)FieldTrace.Note(Scout?places[0].actor:npc,"reverseSeparate");
   at=candidate;q=rotation;Steer=0;Speed=distance*direction/dt;
   return true;
  }
  // A standing patrol capsule already touches this end of the safety box.
  // A pure longitudinal translation away from every point on the
  // trailing half cannot reduce that point's distance to the box.
  bool CapsuleBehindFace(CapsuleCollider c,Quaternion rotation,Vector3 half,Vector3 lift,int direction){
   if(c.direction!=1)return false;
   var tr=c.transform;
   var dimensions=tr.lossyScale;
   float radius=c.radius*Mathf.Max(Mathf.Abs(dimensions.x),Mathf.Abs(dimensions.z));
   float stem=Mathf.Max(0,c.height*.5f*Mathf.Abs(dimensions.y)-radius);
   var inv=Quaternion.Inverse(rotation);
   var centre=inv*(tr.TransformPoint(c.center)-(transform.position+lift));
   var axis=inv*tr.up*stem;
   float gap=-direction*centre.z-Mathf.Abs(axis.z)-half.z;
   // Pass two is a pure longitudinal translation with a confirmed
   // candidate overlap. Since the distance strictly increases, contact
   // must already exist at the original pose (including a tilted end cap).
   if(gap>=0&&gap<radius)return true;
   // On a pitched shoulder the lower cap may still touch the rear quarter
   // while the upper axis slopes slightly inside it. Keep the midpoint
   // beyond an end face, or the whole axis beyond a side face. Never
   // accept a crossing, a steering change or an enclosed pedestrian.
   return detourDriver&&gap<0&&-direction*centre.z>Mathf.Abs(axis.z)&&
          (-direction*centre.z>=half.z||Mathf.Abs(centre.x)-Mathf.Abs(axis.x)>=half.x);
  }
  internal void Interrupt(){lastHit=Time.time;repair=0;Repairing=false;}
  Light cabinBounce;
  internal void Release()=>ReleaseRide(false);
  void ReleaseRide(bool voluntary){
   safeDepth=0;followingTrail=false;
   // During the door animation a passing actor can occupy the landing.
   // Reverse the transition instead of enabling the controller inside them.
   if(voluntary){
    var previous=Outside;
    if(!ExitClear()){Outside=previous;Leaving=false;arrivalYaw=0;return;}
   }
   if(cabinBounce)cabinBounce.enabled=false;
   if(Scout){foreach(var s in places)if(s.Taken)Remove(s);return;}
   Speed=Steer=0;Repairing=false;motor.volume=0;door.localRotation=Quaternion.identity;
   lit=false;Animate(.5f,false);
   if(!voluntary&&!ExitClear())Outside=Entry;
   if(Human)owner.LeaveHouse(this);
   if(npc)npc.LeaveHouse(this);
   Human=false;npc=null;Leaving=false;Board=0;parkUntil=Time.time+180;
  }
  // Ignore the driver's own walls and seat while evaluating escape corridors.
  bool Blocked(Vector3 p,Vector3 away){
   int count=Physics.SphereCastNonAlloc(p+Vector3.up*1.28f,.86f,away,samples,11,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   for(int i=0;i<count;i++)if(!Self(samples[i].collider))return true;
   return false;
  }
  enum Order{Assault,Withdraw,Escape,Hold}
  Order order;
  internal bool Escaping=>order==Order.Escape;
  Vector3 refuge;
  float nextDecision,retreatEnd;
  float scanAt,laneTurn,laneSpeed;
  Vector3 backStart,backAxis;
  float backClear;
  bool crept,rearJammed,blockedNote;
  float rockUntil,rockSide,queueSince=-1,queueClear,ignoreApproach;
  int rockCount,repeatBackout;
  float rockGas,lastAttempt=-10;
  Vector3 jamSpot;
  float nextJamReport;
  void TryFreeNose(bool carBlocked,Collider blocker){
   // Vary the turn independently of the lane solver. Its requested
   // turn can itself flip each time, cancelling out simple alternation.
   if((transform.position-jamSpot).sqrMagnitude>2.25f)rockCount=0;
   jamSpot=transform.position;
   float side=rockCount==0||rockSide==0?steerAvoid:-rockSide;
   if(Mathf.Abs(side)<.1f)side=rockCount%2==0?1:-1;
   rockSide=side;
   rockCount++;
   rockGas=tracks&&rockCount%3!=0?0:Scout?.19f:.31f;
   rockUntil=Time.time+(tracks?.61f:.74f);
   // Preview the two arcs near the bumper; the live drive step still
   // checks terrain, water depth, impacts and full chassis clearance.
   bool FreeArc(float turn,float gas){
    // An arc ending in open space can still clip a post on the way out.
    return ArcClear(turn,gas,1f)&&(rockCount<2||ArcClear(turn,gas,.5f));
   }
   bool ArcClear(float turn,float gas,float fraction){
    float advance=gas==0?0:.32f*fraction;
    var q=transform.rotation*Quaternion.Euler(0,turn*(tracks?14:8)*fraction,0);
    var at=transform.position+q*Vector3.forward*advance;
    float step=tracks?.69f:.235f,scale=SizeFactor;
    if(!ClearVehicleEnvelope(at,q,scale))return false;
    int count=Physics.OverlapBoxNonAlloc(at+q*Vector3.up*(1.33f*scale+step*.5f),
     new(.936f*scale,1.20f*scale-step*.5f,1.83f*scale),solids,q,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    if(count==solids.Length)return false;
    for(int i=0;i<count;i++)if(!Self(solids[i])&&!StairContact(solids[i],at))return false;
    return true;
   }
   // A vehicle that actually reversed into the rear obstruction must
   // first retrace the curve. Pivoting in the alcove deletes clearance.
   if(!carBlocked&&safeDirection<0&&safeDepth>1&&Time.time-safeTime<7){
    rockSide=0;rockGas=.24f;
    rockUntil=Time.time+1.36f;
    followingTrail=true;
   }else if(!FreeArc(side,rockGas)){
    if(FreeArc(-side,rockGas))rockSide=-side;
    else if(FreeArc(0,.22f)){rockSide=0;rockGas=.22f;}
   }
   scanAt=0;
   // Keep ordinary matches silent. Diagnostic battles buffer one report
   // per blocked vehicle every eight seconds, flushed by FieldTrace.Finish.
   if(FieldTrace.FleetDiagnostics?Time.time>=nextJamReport:owner.rideTest&&(rockCount<=2||rockCount%5==0)){
    nextJamReport=Time.time+8;
    var actor=Scout?places[0].actor:npc;
    var bank=blocker&&blocker.TryGetComponent<ValleySurface>(out var surface)?surface.bank:"-";
    var walker=blocker?blocker.GetComponentInParent<ValleyCharacterDemo>():null;
    bool timber=blocker is MeshCollider mesh&&owner.world.timberTiles.ContainsKey(mesh);
    bool breach=blocker&&ValleyMapInteractions.Breachable(blocker,owner.world);
    FieldTrace.Record($"DRIVE-JAM t={Time.time:F1} who={actor?.name} at={jamSpot:F2} yaw={transform.eulerAngles.y:F0} queue={carBlocked} obstacle={(blocker?blocker.name:"terrain")} tries={rockCount} turn={rockSide} gas={rockGas:F2} landing={flight}/{landing} id={GetEntityId().GetHashCode()} role={(Scout?"S":tracks?"T":"W")} order={order} hp={Hull:F0} shape={(blocker?blocker.GetType().Name:"-")} bank={bank} timber={timber} breachable={breach} walker={(walker?walker.name:"-")} aboard={(walker&&(bool)walker.armor)} delta={(blocker?transform.InverseTransformPoint(blocker.bounds.center):Vector3.zero):F2}");
   }
  }
  // The high step clearance for climbing rubble misses low bumpers. Test
  // chassis footprints independently of that terrain contact volume.
  // The scout nose and tail reach 1.8945 and 1.8885 in local Z.
  // Keep that pair of bumpers clear before the chassis boxes can catch
  // on a slope. This margin applies only between vehicles.
  float BumperReach=>Scout?1.895f:1.84f;
  static float VehicleGap(Vector3 delta,Vector3 a,Vector3 b,float sa,float sb,float lengthA,float lengthB){
   var ar=Vector3.Cross(Vector3.up,a);
   var br=Vector3.Cross(Vector3.up,b);
   float c=Mathf.Abs(Vector3.Dot(a,b)),s=Mathf.Abs(Vector3.Dot(a,br));
   const float width=.935f;
   return Mathf.Max(
    Mathf.Max(Mathf.Abs(Vector3.Dot(delta,ar))-sa*width-sb*(c*width+s*lengthB),
              Mathf.Abs(Vector3.Dot(delta,a))-sa*lengthA-sb*(c*lengthB+s*width)),
    Mathf.Max(Mathf.Abs(Vector3.Dot(delta,br))-sb*width-sa*(c*width+s*lengthA),
              Mathf.Abs(Vector3.Dot(delta,b))-sb*lengthB-sa*(c*lengthA+s*width)));
  }
  bool ClearVehicleEnvelope(Vector3 at,Quaternion q,float scale){
   foreach(var car in blastVehicles){
    if(!car||car==this)continue;
    var d=car.transform.position-at;
    if(d.sqrMagnitude>36||!car.gameObject.activeInHierarchy)continue;
    float other=car.SizeFactor;
    if(Mathf.Abs(d.y)>1.25f*(scale+other))continue;
    var axis=Vector3.ProjectOnPlane(car.transform.forward,Vector3.up).normalized;
    float gap=VehicleGap(d,Vector3.ProjectOnPlane(q*Vector3.forward,Vector3.up).normalized,axis,scale,other,BumperReach,car.BumperReach);
    if(gap>=0)continue;
    // If spawned interlocked, allow a step that actually separates.
    float was=VehicleGap(car.transform.position-transform.position,
     Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized,axis,scale,other,BumperReach,car.BumperReach);
    if(gap<=was)return false;
   }
   return true;
  }
  bool YieldToTraffic(Vector3 p,Vector3 forward,ref float gas,ref float steer,ref bool boost){
   float nearest=float.PositiveInfinity;
   ValleyHouseArmor front=null;
   foreach(var car in blastVehicles){
    if(!car||car==this)continue;
    var d=car.transform.position-p;
    if(d.sqrMagnitude>100||Mathf.Abs(d.y)>1.5f||!car.gameObject.activeInHierarchy)continue;
    float along=Vector3.Dot(d,forward),span=SizeFactor+car.SizeFactor;
    if(along<=0||Vector3.Dot(car.transform.forward,forward)<.52f)continue;
    float lateral=Mathf.Abs(Vector3.Dot(d,transform.right));
    float gap=along-(BumperReach*SizeFactor+car.BumperReach*car.SizeFactor);
    if(lateral>span){
     // A backing leader can swing its rear corner across a staggered
     // follower. Test swept clearance rather than only the lane centre.
     if(lateral>2.6f*span||along>5||car.reverseUntil<=Time.time&&car.Speed>=-.25f)continue;
     var axis=Vector3.ProjectOnPlane(car.transform.forward,Vector3.up).normalized;
     float clearance=VehicleGap(d-axis*.68f,forward,axis,SizeFactor,car.SizeFactor,BumperReach,car.BumperReach);
     if(clearance>.24f)continue;
     gap=Mathf.Max(gap,clearance);
    }
    if(gap>=nearest)continue;
    front=car;nearest=gap;
   }
   if(front){
    float closing=Mathf.Max(0,Speed-front.Speed);
    bool retreat=front.reverseUntil>Time.time||front.Speed<-.25f;
    if(nearest<(retreat?1.3f:.81f)+closing*closing*.1f){
     if(queueSince<0){
      queueSince=Time.time;
      FieldTrace.Note(Scout?places[0].actor:npc,"trafficYield");
     }
     if(retreat)queueClear=Time.time+.38f;
     // A parked leader should still be overtaken after a short pause.
     if(retreat||Time.time<queueClear||Time.time-queueSince<.9f){
      gas=retreat&&nearest<1.08f?-1:0;
      // Hold the retreat long enough for the leader to finish turning.
      // Navigate checks the bank and Drive still resolves the full hull.
      if(gas<0&&Time.time-queueSince>.24f&&front.npc&&npc&&front.npc.Rabbit==npc.Rabbit&&flight<0&&
         (front.repeatBackout>0||Mathf.Abs(Vector3.Dot(front.transform.position-p,transform.right))>SizeFactor+front.SizeFactor))
       BeginBackout(Vector3.Dot(front.transform.position-p,transform.right)>0?-1:1);
      steer=0;boost=false;scanAt=0;
      return true;
     }
     return false;
    }
   }
   queueSince=-1;
   return false;
  }
  void BeginBackout(float turn){
   if(Time.time<pedestrianUntil||Time.time<reverseUntil||Time.time<rockUntil||Hull<=25||Flooded)return;
   crept=rearJammed=blockedNote=false;
   repeatBackout=Time.time-lastAttempt<4.5f&&(backStart-transform.position).sqrMagnitude<.64f?repeatBackout+1:0;
   lastAttempt=Time.time;
   backStart=transform.position;
   backAxis=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
   // The nose must first clear both sidewalls of a recess. Turning as
   // soon as reverse is selected wedges the front corner against them.
   backClear=3.95f*SizeFactor;
   reverseUntil=Time.time+Mathf.Min(Mathf.Max(Speed,0)/15,.85f)+(tracks?2.08f:1.68f);
   steerAvoid=repeatBackout%3==0?turn:repeatBackout%3==1?-1:1;
   scanAt=0;stuck=0;
   FieldTrace.Note(Scout?places[0].actor:npc,"backout");
  }
  internal void Navigate(Vector3 goal,ref float gas,ref float steer,ref bool boost){
   if(Hull<=25||Flooded){gas=steer=backClear=reverseUntil=0;boost=false;return;}
   // Do not let the approach turn override a real recovery request.
   // On the steps themselves keep the authored centreline and descent.
   if(flight>=0&&landing<=1&&gas<0&&Time.time<reverseUntil&&!FlightSurface(transform.position,out _)){
    flight=-1;ignoreApproach=reverseUntil+1.2f;
    FieldTrace.Note(Scout?places[0].actor:npc,"stairDetour");
   }
   if(flight<0&&Time.time<rockUntil){gas=rockGas;steer=rockSide;boost=false;return;}
   if(Time.time>=ignoreApproach&&ClimbOrder(goal,ref gas,ref steer,ref boost))return;
   if(gas==0)return;
   var p=transform.position;
   var forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
   if(gas>0&&YieldToTraffic(p,forward,ref gas,ref steer,ref boost)&&gas==0)return;
   if(gas<0){
    bool SafeRear(Vector3 at,out Vector3 ground)=>DriveSurface(at,out ground)&&
       (amphibious||!owner.world.Map.RiverAbove(ground+Vector3.up*(ValleyWeather.Storm?.055f:.48f)));
    // A three metre sample often misses a stair descent entirely. Follow
    // the actual support heights to distinguish steps from gaps and water.
    bool clear=SafeRear(p-forward*3,out _);
    if(!clear&&tracks&&SafeRear(p-forward,out var first)&&Mathf.Abs(first.y-p.y)<.77f&&
        SafeRear(first-forward,out var second)&&Mathf.Abs(second.y-first.y)<.77f&&
        SafeRear(second-forward,out var third)&&Mathf.Abs(third.y-second.y)<.77f)clear=true;
    if(!clear){
     if(backClear>0){
      FieldTrace.Note(Scout?places[0].actor:npc,"reverseUnsafeBank");
      // Do not re-queue a known unsafe reverse every frame. The regular
      // drive path still checks all wheels, traffic and flood clearance.
      TryFreeNose(false,null);
      ignoreApproach=rockUntil;
     }
     gas=steer=0;boost=false;reverseUntil=backClear=0;
    }else if(backClear>0&&Time.time<reverseUntil){
     float retreat=Vector3.Dot(backStart-p,backAxis);
     if(retreat>backClear+.25f&&stuck>.1f){steerAvoid=-steerAvoid;stuck=0;}
     float lockAmount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(backClear-.35f,backClear+.25f,retreat));
     // If the same straight path has twice failed to move the chassis,
     // try a shallow reverse arc before resuming the straight backout.
     if(repeatBackout>1&&repeatBackout%3!=0&&retreat<.62f)
      lockAmount=Mathf.Max(lockAmount,.72f*(1-Mathf.Clamp01(retreat/.62f)));
     // Tracks pivot with the steering command even when driving backwards.
     // Wheeled steering changes sign in reverse.
     steer=steerAvoid*(tracks?1:-1)*lockAmount;
     if(retreat>backClear+1.3f*SizeFactor){reverseUntil=backClear=0;gas=steer=0;}
    }
    return;
   }
   if(Time.time>=scanAt){
    scanAt=Time.time+.13f;
    var target=(amphibious||!ValleyWeather.Storm&&(goal-p).sqrMagnitude<324?goal:owner.Facilities.RoadGoal(p,goal))-p;
    if(ValleyWeather.Storm&&Afloat(p)){
     var flow=owner.world.Map.HullDrift(p);
     var course=Vector3.ProjectOnPlane(target,Vector3.up).normalized;
     target-=Vector3.ProjectOnPlane(flow,course)*(target.magnitude/(tracks?4f:5f));
     boost=false;
    }
    float desired=Vector3.SignedAngle(forward,Vector3.ProjectOnPlane(target,Vector3.up),Vector3.up);
    float best=float.NegativeInfinity;
    float horizon=Mathf.Clamp(6+Speed*1.3f,7,25);
    // Probe the intended route first. Unobstructed level ground gives
    // an upper score bound before any terrain samples or broadphase casts.
    // Do not immediately drive back into a recently jammed wall. This
    // soft penalty expires on its own and cannot waive a collision check.
    bool retried=Time.time<reconsiderUntil;
    var blockedDelta=Vector3.ProjectOnPlane((retried?rejectedLane:jamSpot)-p,Vector3.up);
    bool avoidJam=(retried||rockCount>=2&&Time.time-rockUntil<5)&&blockedDelta.sqrMagnitude>.49f&&blockedDelta.sqrMagnitude<25;
    float direct=Mathf.Clamp(desired,-88,88);
    for(int i=-5;i<=4;i++){
     float angle=i==-5?direct:i*22;
     if(i!=-5&&Mathf.Abs(angle-direct)<.01f)continue;
     float limit=Mathf.Floor(horizon);
     if(Mathf.Min(limit,6)*2+limit*.5f-Mathf.Abs(Mathf.DeltaAngle(angle,desired))*.087f<=best)continue;
     var probe=p;
     float run=0,penalty=0;
     for(float d=1;d<=horizon;d++){
      var way=Quaternion.AngleAxis(angle*Mathf.Min(1,d/Mathf.Max(3,Speed*.75f)),Vector3.up)*forward;
      if(!DriveSurface(probe+way,out var next)||Mathf.Abs(next.y-probe.y)>(tracks?.68f:.38f)
       ||!amphibious&&owner.world.Map.RiverAbove(next+Vector3.up*(ValleyWeather.Storm?.055f:.47f))||!owner.world.Map.Walkable(next))break;
      penalty+=Mathf.Abs(next.y-probe.y);
      probe=next;run=d;
     }
     var dir=Quaternion.AngleAxis(angle*.63f,Vector3.up)*forward;
     float width=rockCount>=2&&Time.time-rockUntil<5&&blockedDelta.sqrMagnitude<25 ? .936f : .89f;
     int count=Physics.SphereCastNonAlloc(p+Vector3.up*(tracks?1.6f:1.22f)*SizeFactor,width*SizeFactor,dir,samples,run+1,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
     for(int j=0;j<count;j++){
      var h=samples[j];
      if(Self(h.collider)||h.normal.y>.65f)continue;
      if(ValleyMapInteractions.Breachable(h.collider,owner.world)){penalty+=target.sqrMagnitude<324?.5f:3;continue;}
      run=Mathf.Min(run,Mathf.Max(0,h.distance-1.1f));
     }
     if(avoidJam&&run>1){
      float along=Vector3.Dot(blockedDelta,dir);
      if(along>0&&along<run+1)
       penalty+=(retried?13:6)*Mathf.Clamp01(1-(blockedDelta-dir*along).magnitude/(1.7f*SizeFactor));
     }
     float score=Mathf.Min(run,6)*2+run*.5f-penalty-Mathf.Abs(Mathf.DeltaAngle(angle,desired))*.087f;
     if(score<=best)continue;
     best=score;laneTurn=angle;laneSpeed=run;
    }
   }
   steer=Mathf.Clamp(laneTurn/32,-1,1);
   boost&=!(ValleyWeather.Storm&&Afloat(p))&&laneSpeed>15&&Mathf.Abs(laneTurn)<9;
   if(laneSpeed<2){
    gas=steer=0;
    BeginBackout(Mathf.Abs(laneTurn)>4?Mathf.Sign(laneTurn):failedTurns%2==0?1:-1);
   }
   else if(laneSpeed<7||Mathf.Abs(laneTurn)>32)gas=Mathf.Min(gas,.38f);
  }
  internal int MainIndex=>primary;
  Vector3 lastRoad;
  float roadDelay;
  int failedTurns;
  bool RoadBlocked(float dt,bool stopped,float angle){
   if(Time.time<pedestrianUntil)return false;
   var p=transform.position;
   if(stopped||(p-lastRoad).sqrMagnitude>25){
    if(detourDriver){
     if(detourTry>0&&(p-lastRoad).sqrMagnitude>25)ReportDetour(detourDriver,"free");
     CancelDetour();
    }
    failedTurns=0;roadDelay=0;lastRoad=p;
   }else if((roadDelay+=dt)>4){
    failedTurns++;roadDelay=0;
    if(detour.gear==0||Time.time>=detourUntil)BeginBackout((angle>=0?1:-1)*(failedTurns%2==0?-1:1));
   }
   return failedTurns>=7;
  }
  internal void Patrol(float dt,ValleyCharacterDemo driver){
   if(!owner||driver.Health<=0||driver.Fallen){Release();return;}
   if(CheckFlood()){Drive(dt,0,0,false,false,false,false,true);return;}
   // Boarding consumes drive input. Do not spend the recovery window
   // scanning or selecting reverse before the driver has settled.
   if(!Ready){Drive(dt,0,0,false,false,false,false,false);return;}
   var p=transform.position;bool found=driver.Acquire(p);var enemy=driver.EnemyCentre;
   var delta=enemy-p;float range=delta.magnitude;
   var rival=driver.opponent?driver.opponent.armor:owner.Car;
   var lead=rival&&primary!=2?rival.transform.forward*rival.Speed*Mathf.Min(.85f,range/(primary==1?36:110)):Vector3.zero;
   var direction=transform.InverseTransformDirection(enemy+lead-mount.position);
   bool sight=found&&range<103&&(!owner.Teams||owner.StrategicView.MayAttack(driver))&&
    SightFromCrew(driver,mount.position,enemy);
   bool armored=sight&&rival&&owner.Teams&&owner.StrategicView.Managed;
   if(armored){
    driver.ReportCar(enemy);
    if(primary==2)sight=false;
   }
   // A covered crew can repair without surrendering its vehicle. Reconsider a
   // blocked exit only after the current door animation has completed.
   if(order==Order.Escape&&Ready&&!Leaving&&Time.time>=nextDecision){
    nextDecision=Time.time+4;
    if(!ExitClear()){order=Order.Hold;FieldTrace.Note(driver,"holdBlockedExit");}
   }
   if(order==Order.Hold&&(Hull>=76||sight&&Hull>45&&Time.time>=nextDecision)){
    order=Order.Assault;scanAt=0;FieldTrace.Note(driver,"resumeAfterHold");
   }
   if(Hull<=45&&(order==Order.Assault||order==Order.Hold&&sight)&&Time.time>=nextDecision){
    nextDecision=Time.time+4;
    float best=-1;
    for(int i=-3;i<=3;i++){
     var away=Quaternion.Euler(0,i*24,0)*Vector3.ProjectOnPlane(-delta,Vector3.up).normalized;
     if(!Floor(p+away*12,out var candidate)||!Room(candidate,away)||Blocked(p,away))continue;
     float score=Vector3.Distance(enemy,candidate)-range+(Physics.Linecast(candidate+Vector3.up*1.3f,enemy,out var cover)&&!cover.collider.GetComponentInParent<ValleyPlayer>()?12:0);
     if(score>best){best=score;refuge=candidate;}
    }
    bool danger=sight&&(range<14||Time.time-lastHit<2&&Hull<=25);
    var prior=order;
    order=best>0&&!danger?Order.Withdraw:!sight?Order.Hold:range>6&&ExitClear()?Order.Escape:Order.Hold;
    if(order!=prior){
     FieldTrace.Note(driver,order==Order.Withdraw?"withdraw":order==Order.Escape?"abandon":"hold");
     retreatEnd=Time.time+14;FieldTrace.Record("HOUSE crew "+order);
    }
   }
   if(order==Order.Withdraw){
    if(Hull>=95||Time.time>retreatEnd&&Hull>=55){
     order=Order.Assault;scanAt=0;FieldTrace.Note(driver,"resumeAfterWithdraw");
    }else if(Time.time>retreatEnd){
     order=sight&&range>6&&ExitClear()?Order.Escape:Order.Hold;
     nextDecision=Time.time+4;
     FieldTrace.Note(driver,order==Order.Escape?"withdrawExit":"withdrawHold");
    }
   }
   bool retreat=order==Order.Withdraw;
   var objective=retreat?refuge:driver.RoomOrder(driver.raidGoal??(owner.Teams&&owner.StrategicView.Managed&&!sight?p+transform.forward*8:enemy));
   if(!sight&&!retreat&&order==Order.Assault&&primary<=1)objective=driver.RespondToCar(objective);
   bool storm=tracks&&order==Order.Assault&&(flight>=0||driver.RoomAssault&&objective.y>p.y+.65f);
   if(retreat||order!=Order.Assault)flight=-1;
   var goal=storm?objective:retreat?refuge:sight?enemy:objective;
   var flat=Vector3.ProjectOnPlane(goal-p,Vector3.up);
   float turn=Vector3.SignedAngle(transform.forward,flat,Vector3.up);
   bool repairNow=retreat&&(Hull<=25||flat.magnitude<3||!sight&&Time.time-lastHit>3)||
    (order==Order.Assault||order==Order.Hold)&&Hull<76&&!sight;
   if(stuck>.32f&&!repairNow&&Hull>25&&flat.magnitude>2&&order==Order.Assault)
    BeginBackout(Mathf.Abs(laneTurn)>4?Mathf.Sign(laneTurn):failedTurns%2==0?1:-1);
   bool reverse=Time.time<reverseUntil;
   bool backing=retreat&&!reverse&&Mathf.Abs(turn)>98;
   // Aim the rear axis at the refuge. Tracks pivot with the same yaw in both gears.
   if(backing)turn=Mathf.DeltaAngle(180,turn);
   bool indoors=storm||driver.RoomAssault&&!sight&&!retreat;
   float gas=flat.magnitude<(sight&&!retreat&&Mathf.Abs(turn)<25?9:indoors?.85f:2)||order==Order.Hold||order==Order.Escape?0:reverse||backing?-1:Mathf.Abs(turn)>48?.39f:.86f;
   if(!storm&&rival&&sight&&order==Order.Assault&&!reverse&&Mathf.Abs(turn)<24){
    float stand=primary==1?24:primary==2?8:21;
    if(range<stand*.62f)gas=-.68f;
    else if(range<stand&&Time.time>=reload[0])gas=0;
   }
   // An aligned enemy farther than the intended stand-off is still a
   // driving objective. Suppress recovery only for a deliberate halt.
   if(RoadBlocked(dt,!Ready||repairNow||gas==0||Hull<=25,turn)
      &&order==Order.Assault&&Hull<=45&&ExitClear()){
    order=Order.Escape;nextDecision=Time.time+4;gas=0;FieldTrace.Note(driver,"blockedRoadExit");
   }
   bool attack=sight&&Mathf.Abs(Vector3.SignedAngle(transform.forward,Vector3.ProjectOnPlane(delta,Vector3.up),Vector3.up))<28&&order!=Order.Escape&&!retreat;
   if(attack&&armored&&primary<=1&&Time.time>=next[0]&&Time.time>=reload[0]){
    var origin=mount.position+mount.forward*SizeFactor*(primary==0?.45f:.31f);
    if(VehicleSight(origin,rival,primary==1,false,out var aim))
     direction=transform.InverseTransformDirection(aim-origin);
    else attack=false;
   }
   if(attack){
    yaw=Mathf.Clamp(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,-28,28);
    pitch=Mathf.Clamp(-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg,-21,9);
   }
   // Screen a withdrawal, a bail-out, or an exposed driver under fire.
   bool threat=sight&&Hull<90&&(range<12||Time.time-lastHit<2);
   bool screen=(retreat||order==Order.Escape||threat||Time.time-lastHit<1.5f&&Hull<=25)&&!Obscured(p+Vector3.up,enemy)
    &&Time.time>=reload[2]&&Ready;
   if(screen){
    slot=2;Weapons(true,false);
    FieldTrace.Record("HOUSE defensive smoke "+order);
   }
   slot=armored&&primary<=1?0:Time.time<reload[0]||primary==2&&range>18?1:0;
   // Only a wheeled chassis reverses the steering response in reverse. The
   // dedicated obstacle recovery in Navigate supplies its own steering lock.
   float wheel=reverse?-steerAvoid:Mathf.Clamp(turn/34,-1,1)*(gas<0&&!tracks?-1:1);
   bool accelerate=!sight&&!indoors;
   if(indoors&&flat.magnitude<9)gas=Mathf.Min(gas,.48f);
   if(!storm&&attack&&rival&&Time.time<reload[0]&&gas>0)
    goal+=transform.right*((driver.GetHashCode()&2)==0?6:-6);
   if(repairNow||order==Order.Hold||order==Order.Escape){
    gas=wheel=reverseUntil=backClear=stuck=0;accelerate=false;
   }else if(sight||storm||retreat||indoors||!DriveDetour(driver,goal,ref gas,ref wheel,ref accelerate))
    Navigate(goal,ref gas,ref wheel,ref accelerate);
   if(attack&&rival&&Time.time<reload[0]&&gas>0&&Mathf.Abs(wheel)>.2f&&Speed>1&&Time.time-lastFlank>3){
    lastFlank=Time.time;FieldTrace.Note(driver,"flankDrive");
   }
   bool fire=attack&&!screen&&driver.CrewRecognises();
   int priorRounds=used[0];
   Drive(dt,gas,wheel,accelerate,repairNow,fire,fire,order==Order.Escape);
   if(armored&&fire&&used[0]>priorRounds)driver.ReviewCounterShot(primary);
  }
  readonly float[] cargoReady=new float[2];
  float cargoTime,cargoCheck;
  Transform cargoDoor;
  internal bool CargoReady(bool aid)=>Time.time>=cargoReady[aid?1:0]&&Time.time>=cargoTime;
  internal void DropCargo(bool aid){
   cargoReady[aid?1:0]=Time.time+240;
   cargoTime=Time.time+1.35f;
  }
  void SupportTick(){
   float left=cargoTime-Time.time;
   if(cargoDoor)cargoDoor.localRotation=Quaternion.Euler(86*Mathf.Clamp01(Mathf.Min(left,1.35f-left)*3.5f),0,0);
   if(Flooded||Hull<=0||Repairing||left>0||!owner.Teams)return;
   if(npc){
    if(Time.time<cargoCheck||npc.Health<=0)return;
    cargoCheck=Time.time+2;
    bool medic=npc.Health<83||owner.Resupply.InjuredAlly(npc);
    if(medic&&CargoReady(true))owner.Resupply.Place(npc,true,this);
    else if(CargoReady(false)&&(Scout?Threat:npc.Throws>0||used[0]>0||used[1]>0))owner.Resupply.Place(npc,false,this);
   }else if(Human&&(Scout?ScoutDriver&&localSeat.Inside:Ready)&&!owner.Paused){
    if(Input.GetKeyDown(KeyCode.J))owner.Resupply.Place(null,false,this);
    if(Input.GetKeyDown(KeyCode.K))owner.Resupply.Place(null,true,this);
   }
  }
  void Update(){
   using var entryAudit=ValleyEntryReview.Measure(2);
    using var frameTimer=new FieldTrace.Measurement("HouseDrive.Update");
   if(!owner){Destroy(gameObject);return;}
   // The pilot's actor waits through staging. Keep autonomous scouting,
   // recruitment and supply on the same clock. At the end only the film
   // owns the remaining braking motion.
   if(owner.StrategicView&&owner.StrategicView.CombatBlocked)return;
   if(support)SupportTick();
   if(Scout&&!owner.Paused)CabinRain(Time.deltaTime,ValleyWeather.Storm);
   if(!Scout&&!Human&&!npc&&Board==0&&Time.time>parkUntil)Destroy(gameObject);
   if(Scout){if(!Human&&(!owner.Paused||owner.Staging)&&Time.deltaTime>0&&!ReviewDrive)ScoutTick(Mathf.Min(.045f,Time.deltaTime),default);return;}
   if(Human&&owner.Health<=0||npc&&(npc.Fallen||npc.Health<=0))Release();
   if(!Human&&!npc&&Board>0)Release();
  }
 }
}
