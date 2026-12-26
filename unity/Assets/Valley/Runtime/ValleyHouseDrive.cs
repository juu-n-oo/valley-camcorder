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
    var approach=new Vector3(-1.63f,start.y,-.805f);
    var p=Vector3.Lerp(start,approach,Fade(0,.215f));
    p=Vector3.Lerp(p,new Vector3(-.392f,.627f,-.805f),Fade(.308f,.695f));
    // Transfer height into the vehicle frame before crossing. A downhill
    // landing must not pull the hips through the raised track housing.
    p.y=Mathf.Lerp(start.y,.627f,Fade(.16f,.395f));
    p.y+=.106f*Fade(.21f,.39f)*(1-Fade(.52f,.74f))+SillLift(Board);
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
    if(h.collider.name=="Loose fragment")continue;
    // A desk top and a sill cannot support a wheel while the bumper is pushing them away.
    if(h.point.y>at.y+.21f&&ValleyMapInteractions.Breachable(h.collider,owner.world))continue;
    ground=h.point;best=h.distance;
   }
   return best<9;
  }
  bool Self(Collider c)=>c.transform.IsChildOf(transform)||Scout&&CrewCollider(c)||Human&&c.GetComponentInParent<ValleyPlayer>()==owner||npc&&c.GetComponentInParent<ValleyCharacterDemo>()==npc;
  internal static bool Room(Vector3 at,Vector3 dir){
   var q=Quaternion.LookRotation(dir);
   return !Physics.CheckBox(at+Vector3.up*1.49f,new(1.02f,1.17f,2.03f),q,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
    &&!Physics.CheckBox(at+q*new Vector3(-1.55f,1.11f,-.66f),new(.59f,.88f,.67f),q,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
    &&Physics.Raycast(at+q*new Vector3(-1.65f,.6f,-.55f),Vector3.down,1,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
  }
  internal bool Flooded {get;private set;}
  bool Afloat(Vector3 p)=>amphibious&&owner.world.Map.RiverAbove(p+Vector3.up*.08f);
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
  bool DoorLanding(Vector3 entry,int side,Transform actor,out Vector3 landing){
   landing=entry;
   // Search farther along the vehicle if a tree blocks the first landing.
   // Each additional candidate still needs a clear path from the doorway.
   for(int i=0;i<20;i++){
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
   if(Mathf.Abs(throttle)<.05f||Time.time<ramAgain||!ValleyMapInteractions.Breachable(obstacle,owner.world))return;
   ramAgain=Time.time+.22f;
   float force=(tracks?1.6f:Scout?.94f:1.25f)+Mathf.Abs(Speed)*.28f;
   if(obstacle is MeshCollider trunk&&owner.world.timberTiles.ContainsKey(trunk))
    force+=Mathf.Min(3.5f,Speed*Speed*(tracks?.13f:.085f));
   if(obstacle is BoxCollider&&obstacle.bounds.size.y>1.7f)point.y=transform.position.y+.86f;
   owner.Facilities.BreachImpact(obstacle,point,dir,force);
  }
  internal void StartRide(bool human){
   arrivalYaw=Mathf.DeltaAngle(transform.eulerAngles.y,(human?owner.transform:npc.transform).eulerAngles.y);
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
    door.localRotation=Quaternion.Euler(0,-97*Mathf.SmoothStep(0,1,Mathf.Min(Board,1-Board)*5.6f),0);
    if(Board!=previousBoard&&owner.sound){
     if(previousBoard==0||previousBoard==1)owner.sound.DoorCue(door.position,true);
     if(Board==1||Board==0)owner.sound.DoorCue(door.position,false);
    }
    if(Board==0&&Leaving){Release();return;}
    Animate(dt,false);return;
   }
   if(Flooded){Animate(dt,true);return;}
   Repairing=fix&&Hull<100&&Time.time-lastHit>1.8f;
   if(Repairing){repair+=dt;if(repair>.6f){if(repair-dt<=.6f)FieldTrace.Note(Scout?places[0].actor:npc,"repair");Hull=Mathf.Min(100,Hull+dt*10);RestoreTrim();}throttle=0;}
   else repair=0;
   float max=Scout?Mathf.Lerp(17,8,rough):Afloat(transform.position)?(tracks?4:5):fastHull?(tracks?8:13):tracks?6:10;
   if(Hull<=25){max=0;Speed=0;}else if(Hull<=45)max*=.36f;
   bool brake=serviceBrake||Speed*throttle<0||Repairing;
   pedalInput=brake?-1:Mathf.Abs(throttle)>.18f?1:0;
   Speed=Mathf.MoveTowards(Speed,throttle*max*(throttle<0?.45f:boost?1.57f:1),dt*(brake?15:throttle==0?5:Scout?11:7));
   Steer=Mathf.MoveTowards(Steer,steer,dt*5);
   var q=transform.rotation*Quaternion.Euler(0,max>0?Steer*dt*(tracks?68:Mathf.Clamp(Speed*33,-73,73)):0,0);
   // Decaying pitch impulse around the axles, settled by the terrain suspension.
   if(kickTime>0){
    kickTime=Mathf.Max(0,kickTime-dt);
    q*=Quaternion.Euler(-kickTime*dt*105,0,0);
   }
   var at=transform.position+q*Vector3.forward*(Speed*dt);
   if(Afloat(transform.position))at+=owner.world.Map.HullDrift(transform.position)*dt;
   float step=tracks?.69f:.235f;
   bool autoDriver=Scout?places[0].actor!=null:npc!=null;
   float scale=SizeFactor;
   bool ok=true;float y=0;Vector3 normal=Vector3.zero;
   for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
    var probe=at+q*new Vector3(a*.806f,0,b*1.38f)*scale;
    if(!DriveSurface(probe,out var p)||p.y-probe.y>step||probe.y-p.y>step+.41f){ok=false;continue;}
    if(autoDriver&&!amphibious&&owner.world.Map.RiverAbove(p+Vector3.up*(ValleyWeather.Storm?.055f:.55f)))ok=false;
    y+=p.y*.25f;normal+=new Vector3(-a*p.y/3.224f,0,-b*p.y/5.52f)/scale;
   }
   if(FlightSurface(at,out var ramp)){
    // Keep the chassis on the tread centreline at both ends of the flight,
    // where one axle is still over the flat landing.
    y=ramp.y;ok=true;
    var forward=Vector3.ProjectOnPlane(q*Vector3.forward,Vector3.up).normalized;
    var right=Vector3.Cross(Vector3.up,forward);
    float Sample(Vector3 d)=>FlightSurface(at+d,out var sample)?sample.y:ramp.y;
    normal=new Vector3(Sample(-right*.5f)-Sample(right*.5f),0,Sample(-forward*.5f)-Sample(forward*.5f));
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
     if(ok)Speed*=tracks?.89f:.76f;
    }
   }
   {
    at.y=Mathf.MoveTowards(at.y,y,dt*(tracks?5:3));
    var flat=Quaternion.Euler(0,q.eulerAngles.y,0);
    q=Quaternion.Slerp(q,flat*Quaternion.FromToRotation(Vector3.up,(Vector3.up+normal).normalized),dt*12);
    int count=Physics.OverlapBoxNonAlloc(at+q*Vector3.up*(1.33f*scale+step*.5f),new(.936f*scale,1.20f*scale-step*.5f,1.83f*scale),solids,q,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    for(int i=0;i<count;i++)if(!Self(solids[i])){
    if(StairContact(solids[i],at))continue;
     if(solids[i].name=="Loose fragment"&&solids[i].attachedRigidbody is Rigidbody debris&&!debris.isKinematic){
      debris.AddForce(q*Vector3.forward*Mathf.Sign(Speed)*3+Vector3.up,ForceMode.VelocityChange);
      continue;
     }
     ok=false;
     var push=q*Vector3.forward*Mathf.Sign(throttle);
     var probe=at+push*1.6f*scale+Vector3.up*.64f;
     var c=solids[i];
     if(!enabled&&stuck==0)Debug.Log($"BLOCK {c.name} {c.bounds} at={at}");
     if(c is MeshCollider m&&!m.convex&&owner.world.timberTiles.ContainsKey(m)){
      if(Mathf.Abs(throttle)>.05f&&Time.time>=ramAgain){
       ramAgain=Time.time+.22f;owner.Facilities.BreachImpact(m,at+Vector3.up*.65f,push,2.2f,2.15f*scale);
      }
     }else Ram(c,c is MeshCollider?probe:c.ClosestPoint(probe),push,throttle);
    }
   }
   if(autoDriver&&!amphibious&&owner.world.Map.RiverAbove(at+Vector3.up*(ValleyWeather.Storm?.055f:.65f)))ok=false;
   if(ok){transform.SetPositionAndRotation(at,q);stuck=0;CheckFlood();}
   else {Speed=0;stuck+=dt;}
   Animate(dt,brake);
   if(!Scout&&!Flooded)Weapons(fire&&!fix,hold&&!fix);
  }
  internal void Interrupt(){lastHit=Time.time;repair=0;Repairing=false;}
  Light cabinBounce;
  internal void Release(){
   if(cabinBounce)cabinBounce.enabled=false;
   if(Scout){foreach(var s in places)if(s.Taken)Remove(s);return;}
   Speed=Steer=0;Repairing=false;motor.volume=0;door.localRotation=Quaternion.identity;
   lit=false;Animate(.5f,false);
   if(!ExitClear())Outside=Entry;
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
  internal void Navigate(Vector3 goal,ref float gas,ref float steer,ref bool boost){
    if(ClimbOrder(goal,ref gas,ref steer,ref boost))return;
   if(gas==0)return;
   var p=transform.position;
   var forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
   if(gas<0){
    if(!DriveSurface(p-forward*3,out var back)||!amphibious&&owner.world.Map.RiverAbove(back+Vector3.up*(ValleyWeather.Storm?.055f:.48f))){
     gas=0;reverseUntil=0;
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
     int count=Physics.SphereCastNonAlloc(p+Vector3.up*(tracks?1.6f:1.22f)*SizeFactor,.89f*SizeFactor,dir,samples,run+1,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
     for(int j=0;j<count;j++){
      var h=samples[j];
      if(Self(h.collider)||h.normal.y>.65f)continue;
      if(ValleyMapInteractions.Breachable(h.collider,owner.world)){penalty+=target.sqrMagnitude<324?.5f:3;continue;}
      run=Mathf.Min(run,Mathf.Max(0,h.distance-1.1f));
     }
     float score=Mathf.Min(run,6)*2+run*.5f-penalty-Mathf.Abs(Mathf.DeltaAngle(angle,desired))*.087f;
     if(score<=best)continue;
     best=score;laneTurn=angle;laneSpeed=run;
    }
   }
   steer=Mathf.Clamp(laneTurn/32,-1,1);
   boost&=!(ValleyWeather.Storm&&Afloat(p))&&laneSpeed>15&&Mathf.Abs(laneTurn)<9;
   if(laneSpeed<2){gas=0;reverseUntil=Time.time+.75f;steerAvoid=laneTurn>=0?-1:1;}
   else if(laneSpeed<7||Mathf.Abs(laneTurn)>32)gas=Mathf.Min(gas,.38f);
  }
  internal int MainIndex=>primary;
  Vector3 lastRoad;
  float roadDelay;
  int failedTurns;
  bool RoadBlocked(float dt,bool stopped,float angle){
   var p=transform.position;
   if(stopped||(p-lastRoad).sqrMagnitude>25){
    failedTurns=0;roadDelay=0;lastRoad=p;
   }else if((roadDelay+=dt)>4){
    failedTurns++;roadDelay=0;scanAt=0;reverseUntil=Time.time+1.74f;
    steerAvoid=(angle>=0?1:-1)*(failedTurns%2==0?-1:1);
   }
   return failedTurns>=7;
  }
  internal void Patrol(float dt,ValleyCharacterDemo driver){
   if(!owner||driver.Health<=0||driver.Fallen){Release();return;}
   if(CheckFlood()){Drive(dt,0,0,false,false,false,false,true);return;}
   var p=transform.position;bool found=driver.Acquire(p);var enemy=driver.EnemyCentre;
   var delta=enemy-p;float range=delta.magnitude;
   var rival=driver.opponent?driver.opponent.armor:owner.Car;
   var lead=rival&&primary!=2?rival.transform.forward*rival.Speed*Mathf.Min(.85f,range/(primary==1?36:110)):Vector3.zero;
   var direction=transform.InverseTransformDirection(enemy+lead-mount.position);
   bool sight=found&&range<103&&!Obscured(mount.position,enemy)&&(!Physics.Linecast(mount.position+transform.forward*(1.52f*SizeFactor),enemy,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||driver.opponent&&(hit.collider.GetComponentInParent<ValleyCharacterDemo>()==driver.opponent||driver.opponent.armor&&hit.collider.GetComponentInParent<ValleyHouseArmor>()==driver.opponent.armor)||hit.collider.GetComponentInParent<ValleyPlayer>()||owner.Car&&hit.collider.GetComponentInParent<ValleyHouseArmor>()==owner.Car);
   if(Hull<=45&&order==Order.Assault&&Time.time>=nextDecision){
    nextDecision=Time.time+4;
    float best=-1;
    for(int i=-3;i<=3;i++){
     var away=Quaternion.Euler(0,i*24,0)*Vector3.ProjectOnPlane(-delta,Vector3.up).normalized;
     if(!Floor(p+away*12,out var candidate)||!Room(candidate,away)||Blocked(p,away))continue;
     float score=Vector3.Distance(enemy,candidate)-range+(Physics.Linecast(candidate+Vector3.up*1.3f,enemy,out var cover)&&!cover.collider.GetComponentInParent<ValleyPlayer>()?12:0);
     if(score>best){best=score;refuge=candidate;}
    }
    bool danger=sight&&(range<14||Time.time-lastHit<2&&Hull<=25);
    order=best>0&&!danger?Order.Withdraw:ExitClear()&&(!sight||range>6)?Order.Escape:Order.Hold;
    FieldTrace.Note(driver,order==Order.Withdraw?"withdraw":order==Order.Escape?"abandon":"hold");
    retreatEnd=Time.time+14;Debug.Log("HOUSE crew "+order);
   }
   if(order==Order.Withdraw){
    if(Hull>=95)order=Order.Assault;
    else if(Time.time>retreatEnd&&Hull<55)order=ExitClear()?Order.Escape:Order.Hold;
   }
   bool retreat=order==Order.Withdraw;
   var objective=retreat?refuge:driver.RoomOrder(driver.raidGoal??enemy);
   bool storm=tracks&&order==Order.Assault&&(flight>=0||driver.RoomAssault&&objective.y>p.y+.65f);
   if(retreat||order!=Order.Assault)flight=-1;
   var goal=storm?objective:retreat?refuge:sight?enemy:objective;
   var flat=Vector3.ProjectOnPlane(goal-p,Vector3.up);
   float turn=Vector3.SignedAngle(transform.forward,flat,Vector3.up);
   bool repairNow=retreat&&(Hull<=25||flat.magnitude<3||!sight&&Time.time-lastHit>3)||order==Order.Assault&&Hull<76&&!sight;
   if(RoadBlocked(dt,repairNow||flat.magnitude<4||sight&&Mathf.Abs(turn)<25,turn)
      &&order==Order.Assault&&Hull<=45&&ExitClear())order=Order.Escape;
   if(stuck>.32f&&Time.time>=reverseUntil){reverseUntil=Time.time+1.26f;steerAvoid=Mathf.Abs(laneTurn)>4?Mathf.Sign(laneTurn):failedTurns%2==0?1:-1;scanAt=0;stuck=0;}
   bool reverse=Time.time<reverseUntil;
   bool backing=retreat&&!reverse&&Mathf.Abs(turn)>98;
   if(backing)turn=Mathf.Sign(turn)*(180-Mathf.Abs(turn));
   bool indoors=storm||driver.RoomAssault&&!sight&&!retreat;
   float gas=flat.magnitude<(sight&&!retreat&&Mathf.Abs(turn)<25?9:indoors?.85f:2)||order==Order.Hold||order==Order.Escape?0:reverse||backing?-1:Mathf.Abs(turn)>48?.39f:.86f;
   if(!storm&&rival&&sight&&order==Order.Assault&&!reverse&&Mathf.Abs(turn)<24){
    float stand=primary==1?24:primary==2?8:21;
    if(range<stand*.62f)gas=-.68f;
    else if(range<stand&&Time.time>=reload[0])gas=0;
   }
   bool attack=sight&&Mathf.Abs(Vector3.SignedAngle(transform.forward,Vector3.ProjectOnPlane(delta,Vector3.up),Vector3.up))<28&&order!=Order.Escape&&!retreat;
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
    Debug.Log("HOUSE defensive smoke "+order);
   }
   slot=Time.time<reload[0]||primary==2&&range>18?1:0;
   float wheel=reverse?-steerAvoid:Mathf.Clamp(turn/34,-1,1);
   bool accelerate=!sight&&!indoors;
   if(indoors&&flat.magnitude<9)gas=Mathf.Min(gas,.48f);
   if(!storm&&attack&&rival&&Time.time<reload[0]&&gas>0)
    goal+=transform.right*((driver.GetHashCode()&2)==0?6:-6);
   Navigate(goal,ref gas,ref wheel,ref accelerate);
   if(attack&&rival&&Time.time<reload[0]&&gas>0&&Mathf.Abs(wheel)>.2f&&Speed>1&&Time.time-lastFlank>3){
    lastFlank=Time.time;FieldTrace.Note(driver,"flankDrive");
   }
   Drive(dt,gas,wheel,accelerate,repairNow,attack&&!screen,attack&&!screen,order==Order.Escape);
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
   if(!owner){Destroy(gameObject);return;}
   if(support)SupportTick();
   if(Scout&&!owner.Paused)CabinRain(Time.deltaTime,ValleyWeather.Storm);
   if(!Scout&&!Human&&!npc&&Board==0&&Time.time>parkUntil)Destroy(gameObject);
   if(Scout){if(!Human&&(!owner.Paused||owner.Staging)&&Time.deltaTime>0&&!ReviewDrive)ScoutTick(Mathf.Min(.045f,Time.deltaTime),default);return;}
   if(Human&&owner.Health<=0||npc&&(npc.Fallen||npc.Health<=0))Release();
   if(!Human&&!npc&&Board>0)Release();
  }
 }
}
