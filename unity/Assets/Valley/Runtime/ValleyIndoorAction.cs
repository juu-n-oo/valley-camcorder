using UnityEngine;
namespace ValleyCamcorder
{
 public sealed partial class ValleyPlayer
 {
  // Advance sections enter from opposite ends of a lodge. Use actual walkable
  // floor hits, and never place reinforcements in a room after the opening.
  readonly int[] breachFlight=new int[PatrolCapacity];
  int breachDeployed;
  // Temporary A/B diagnostics. Keep the forward assault and first infantry
  // pair at the lodge, free the second pair for the surveyed A approach.
  static readonly bool legacyLodge=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--old-lodge-start")>=0;
  bool LodgeStart(int slot,out Vector3 point,out Vector3 axis){
   point=axis=default;
   if(field?.steps==null||slot is not (4 or 5 or 24 or 25 or 26 or 27)||(breachDeployed&(1<<slot))!=0)return false;
   if(slot>=26&&!legacyLodge)return false;
   breachDeployed|=1<<slot;
   bool vehicle=slot<6;
   for(int k=0;k+17<field.steps.Length/3;k+=18){
    var a=field.Tread(k);
    var run=Vector3.ProjectOnPlane(field.Tread(k+17)-a,Vector3.up).normalized;
    int pair=-1;
    for(int j=k+18;j+17<field.steps.Length/3;j+=18){
     var d=field.Tread(j)-a;
     if(Mathf.Abs(d.y)<.35f&&d.magnitude>8&&d.magnitude<28){pair=j;break;}
    }
    if(pair<0||a.y>4.6f)continue;
    int flight=slot%2==0?k:pair;
    var foot=field.Tread(flight);
    run=Vector3.ProjectOnPlane(field.Tread(flight+17)-foot,Vector3.up).normalized;
    var side=Vector3.Cross(Vector3.up,run);
    if(Vector3.Dot(field.Tread(slot%2==0?pair:k)-foot,side)<0)side=-side;
    for(int i=0;i<(vehicle?64:24);i++){
     var p=vehicle?foot-run*(1.72f+.54f*(i%16))+side*(i/16*.91f):
      foot+side*(2.1f+i%6*.47f)+run*((slot<26?1:4.2f)+i/6*.5f);
     if(!Physics.Raycast(p+Vector3.up*.75f,Vector3.down,out var hit,1.55f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.88f)continue;
     if(vehicle){
      // Same scaled chassis as the drive sweep. An unscaled 4 m
      // clearance test wrongly rejects covered approaches and low lintels.
      if(Physics.CheckBox(hit.point+Vector3.up*.91f,new Vector3(.71f,.73f,1.40f),Quaternion.LookRotation(run),
          Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
      if(world.Map.RiverAbove(hit.point+Vector3.up*.48f))continue;
      bool supported=true;
      for(int edge=-1;edge<=1;edge+=2)
       if(!Physics.Raycast(hit.point+side*(edge*.59f)+Vector3.up*.46f,Vector3.down,1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))supported=false;
      if(!supported)continue;
     }else if(!hit.collider.TryGetComponent<ValleySurface>(out var floor)||floor.bank is not ("indoorStone" or "indoorWood")||
       Physics.CheckCapsule(hit.point+Vector3.up*.35f,hit.point+Vector3.up*1.18f,.31f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
     bool clear=true;
     foreach(var unit in rivals)if(unit&&(unit.Position-hit.point).sqrMagnitude<(vehicle?12:1.5f)){clear=false;break;}
     if(!clear)continue;
     breachFlight[slot]=flight+1;
     point=hit.point;axis=vehicle?run:default;
     StrategicView.MarkLodgeSection(slot);
     return true;
    }
   }
   return false;
  }
 }
 public sealed partial class ValleyStrategicView
 {
  internal void MarkLodgeSection(int slot)=>deployedWings|=1L<<slot;
 }
 internal sealed partial class ValleyCharacterDemo
 {
  Vector3 roomMarker;
  float roomUntil,roomRest;
  internal void Breach(int index,bool tracked){
   var f=guide.field;
   var a=f.Tread(index);var b=f.Tread(index+17);
   var axis=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
   if(tracked)roomMarker=b+axis*.67f;
   else{
    var side=Vector3.Cross(Vector3.up,axis);
    roomMarker=a+axis*2;
    for(int j=0;j+17<f.steps.Length/3;j+=18){
     var d=f.Tread(j)-a;
     if(Mathf.Abs(d.y)>.4f||d.magnitude<8||d.magnitude>28)continue;
     roomMarker+=side*Vector3.Dot(side,d)*.54f;break;
    }
   }
   roomUntil=Time.time+32;
   FieldTrace.Note(this,tracked?"stormStairs":"sweepRooms",roomMarker);
  }
  internal bool RoomAssault=>Time.time<roomUntil;
  internal bool holdSector;
  internal float turnUntil,turnRetry;
  internal int turnSign;
  internal Vector3 turnPoint;
  internal Vector3 RoomOrder(Vector3 goal){
   if(raidGoal.HasValue&&goal==raidGoal.Value){
    if(holdSector)return goal;
    if(Time.time<turnUntil){
     if(!armor&&!Swimming&&!RoomAssault&&(Position-turnPoint).sqrMagnitude>121&&
        (Position-goal).sqrMagnitude>18*18)return turnPoint;
     turnUntil=0;
    }
    // Finish an ongoing stair route. Do not start another room sweep
    // when the flag is already on the near side of the building.
    if(!RoomAssault&&(retake||(Position-goal).sqrMagnitude<24*24))return goal;
   }
   if(!guide||guide.field?.steps==null||patrolBike||Swimming||Time.time<roomRest)return goal;
   if(Time.time<roomUntil){
    if((Position-roomMarker).sqrMagnitude<2.25f)roomUntil=Mathf.Min(roomUntil,Time.time+5);
    return roomMarker;
   }
   if(roomUntil>0){roomUntil=0;roomRest=Time.time+18+squadSlot%5;return goal;}
   // Keep assault groups on the flags. Send a rotating pair of sections into nearby lodgings.
   int phase=(int)(Time.time/45);
   if(!armor&&(squadSlot/2+phase)%5>2||armor&&!armor.Tracked&&(squadSlot+phase)%3==2)return goal;
   int n=guide.field.steps.Length/3;
   float best=armor?125:97;
   float approach=PostSweepDistance(goal);
   int start=-1;
   for(int k=0;k+17<n;k+=18){
    var foot=guide.field.Tread(k);
    if(Mathf.Abs(foot.y-Position.y)>4.6f||foot.y-Position.y>1.25f)continue;
    float toDoor=DistanceXZ(Position,foot),fromDoor=DistanceXZ(foot,goal);
    if(!SweepOnRoute(approach,toDoor,fromDoor))continue;
    float cost=toDoor+.14f*fromDoor;
    if(guide.Teams&&guide.StrategicView.Managed)cost+=guide.field.StairCost(k);
    if(cost>=best)continue;
    start=k;best=cost;
   }
   if(start<0){roomRest=Time.time+3;return goal;}
   var a=guide.field.Tread(start);
   var b=guide.field.Tread(start+17);
   var run=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
   var hall=Vector3.Cross(Vector3.up,run);
   for(int k=0;k+17<n;k+=18){
    var other=guide.field.Tread(k);
    if(Mathf.Abs(other.y-a.y)<.45f&&DistanceXZ(a,other)>6&&DistanceXZ(a,other)<28){
     if(Vector3.Dot(other-a,hall)<0)hall=-hall;
     break;
    }
   }
   bool climb=armor?armor.Tracked:(squadSlot+phase)%2==0;
   if(climb){
    roomMarker=b+run*.63f;
    if(guide.Teams&&guide.StrategicView.Managed){
     // Return flights may run in the opposite direction. Walk the actual
     // linked landings and rotate patrols through each accessible level.
     int current=start,total=1;
     int Next(int flight)=>guide.field.Landing(flight,1);
     while(total<n/18&&(current=Next(current))>=0)total++;
     int additional=(phase+squadSlot/2)%total;
     guide.field.ReserveLanding(start);
     current=start;
     for(int k=0;k<additional;k++)current=Next(current);
     var landing=guide.field.Tread(current+17);
     roomMarker=landing+Vector3.ProjectOnPlane(landing-guide.field.Tread(current),Vector3.up).normalized*.63f;
     if(BattleRules.Developer)Debug.Log($"MATCH STAIRS slot={MatchSlot} route={start} landing={current} count={total} goal={roomMarker}");
    }else if((phase+squadSlot)%3==0)
     for(int k=0;k+17<n;k+=18){
      var next=guide.field.Tread(k);
      if(DistanceXZ(a,next)<.35f&&Mathf.Abs(next.y-b.y)<.4f)roomMarker=guide.field.Tread(k+17)+run*.63f;
     }
   }else roomMarker=a+hall*(2.4f+squadSlot%4)+run*(1+squadSlot%3);
   roomUntil=Time.time+(armor?32:42);
   FieldTrace.Note(this,climb?"stormStairs":"sweepRooms",roomMarker);
   return roomMarker;
  }
 }
 internal sealed partial class ValleyHouseArmor
 {
  internal bool Tracked=>tracks;
  // Step centres are sampled from each actual building, including stacked return flights.
  // FieldRoute stores tread top centres. A straight track rolls over the
  // leading edges instead. The lodge steps project 13 mm past their pitch.
  readonly struct TrackGrade {
   readonly Vector3 axis;
   readonly float s,span,first,top,rise,grade;
   internal TrackGrade(Vector3 at,Vector3 a,Vector3 b){
    var line=Vector3.ProjectOnPlane(b-a,Vector3.up);
    span=line.magnitude;
    axis=line/span;
    rise=(b.y-a.y)/17;
    grade=(b.y-a.y)/span;
    first=a.y;top=b.y;
    s=Vector3.Dot(at-a,axis)+span/34+.013f;
   }
   float Height(float station)=>Mathf.Clamp(first+grade*station,first-rise,top);
   internal Vector3 Normal(Quaternion flat,float rear,float front,float width){
    // Take the pitch over the full belt footprint to ease into both landings.
    float along=Vector3.Dot(flat*Vector3.forward,axis);
    float cross=Mathf.Abs(Vector3.Dot(flat*Vector3.right,axis))*width;
    float hi=Mathf.Max(front*along,rear*along)+cross;
    float lo=Mathf.Min(front*along,rear*along)-cross;
    float slope=(Height(s+hi)-Height(s+lo))/(hi-lo);
    return Quaternion.Inverse(flat)*(-axis*slope);
   }
   internal float Support(Quaternion rotation,float rear,float front,float width){
    // The smoothed attitude can lag behind the grade. Support both belts
    // at the ends and at the crest, including backward travel and turning.
    var forward=rotation*Vector3.forward;
    var side=rotation*Vector3.right*width;
    float along=Vector3.Dot(axis,forward);
    float cross=Vector3.Dot(axis,side);
    float y=float.NegativeInfinity;
    for(int k=-1;k<=1;k+=2){
     float origin=s+cross*k;
     float end=Mathf.Max(Height(origin+rear*along)-rear*forward.y,
                         Height(origin+front*along)-front*forward.y);
     if(Mathf.Abs(along)>.001f){
      float crest=(span-origin)/along;
      if(crest>rear&&crest<front)end=Mathf.Max(end,top-crest*forward.y);
     }
     y=Mathf.Max(y,end-side.y*k);
    }
    return y;
   }
  }
  internal bool FlightSurface(Vector3 at,out Vector3 surface)=>FlightSurface(at,out surface,out _);
  bool FlightSurface(Vector3 at,out Vector3 surface,out TrackGrade grade){
   surface=at;grade=default;
   if(!tracks||owner.field?.steps==null)return false;
   var route=owner.field;
   float best=.77f;
   for(int k=0;k+17<route.steps.Length/3;k+=18){
    var a=route.Tread(k);var b=route.Tread(k+17);
    var line=Vector3.ProjectOnPlane(b-a,Vector3.up);
    var delta=Vector3.ProjectOnPlane(at-a,Vector3.up);
    float t=Vector3.Dot(delta,line)/line.sqrMagnitude;
    if(t<-.19f||t>1.19f||(delta-line*t).sqrMagnitude>.76f*.76f)continue;
    float y=Mathf.Lerp(a.y,b.y,t);
    if(Mathf.Abs(y-at.y)>=best)continue;
    best=Mathf.Abs(y-at.y);surface.y=y;
    grade=new TrackGrade(at,a,b);
   }
   return best<.77f;
  }
  bool StairContact(Collider c,Vector3 point){
   if(!tracks||!c.TryGetComponent<ValleySurface>(out var tag))return false;
   if(tag.stair)return true;
   if(c is not BoxCollider box||box.size.y>.24f||tag.bank!="outdoorWood")return false;
   var top=c.bounds.center+Vector3.up*c.bounds.extents.y;
   return FlightSurface(top,out var at)&&Mathf.Abs(at.y-top.y)<.14f&&Mathf.Abs(top.y-point.y)<.85f;
  }
  int flight=-1,landing;
  float flightExpiry,approachHeight,holdLandingUntil;
  // A lodge has two flights above one another. A track cannot spin in
  // the side corridor: even the scaled hull's swept diameter exceeds its
  // width. Use the two end bays to turn and reverse along the hall, then
  // drive over the very same course in the opposite order on the way out.
  sealed class LodgeLink
  {
   internal readonly Vector3[] path=new Vector3[8];
   internal int lower,upper,check,seek;
   internal bool returning;
   internal float deadline,best;
   internal Vector3 run;
   internal int Gear(int i)=>i>=2&&i<=4?-1:1;
   internal void Aim(int index){
    seek=index;best=float.PositiveInfinity;deadline=Time.time+2.4f;
   }
  }
  LodgeLink lodge;
  bool CommittedLanding=>flight>=0&&(landing==5||lodge!=null);
  void LogLink(string state){
   if(!traceDetours||!npc)return;
   FieldFrameReport.Trace($"DRIVE-LINK t={Time.time:F2} who={npc.name} state={state} from={lodge?.lower??-1} to={lodge?.upper??-1} flight={flight} phase={landing} leg={lodge?.seek??-1} back={lodge?.returning??false} position={transform.position:F3} yaw={transform.eulerAngles.y:F1} speed={Speed:F2} hp={Hull:F1}");
  }
  void EndFlight(){
   lodge=null;flight=-1;landing=0;
  }
  void BackDown(float wait){
   landing=5;holdLandingUntil=Time.time+wait;flightExpiry=holdLandingUntil+16;
   reverseUntil=backClear=rockUntil=0;
  }
  bool JoinLanding(Vector3 a,Vector3 b,Vector3 run,Vector3 side){
   var f=owner.field;
   int upper=f.Landing(flight,1);
   if(upper<0||f.Landing(upper,-1)!=flight+17)return false;
   var entry=f.Tread(upper);
   var advance=Vector3.ProjectOnPlane(f.Tread(upper+17)-entry,Vector3.up).normalized;
   // Only the paired, parallel flights can share this corridor. Keep the
   // destination on the actual slab, not at the lower stair's foot height.
   if(Mathf.Abs(entry.y-b.y)>.42f||Vector3.ProjectOnPlane(entry-a,Vector3.up).sqrMagnitude>.16f||
      Vector3.Dot(run,advance)<.995f)return false;
   entry.y=b.y;
   var h=new LodgeLink{lower=flight,upper=upper,run=run};
   // Measured from the flight ends. Side offsets follow the 1.73 m
   // passage between the railing and the rooms in all three lodges.
   h.path[0]=b+run*.25f;
   h.path[1]=b+run*1.74f+side*.31f;
   h.path[2]=b+run*2.93f+side*1.47f;
   h.path[3]=b+run*.94f+side*1.87f;
   h.path[4]=entry-advance*.94f+side*1.87f;
   h.path[5]=entry-advance*2.93f+side*1.47f;
   h.path[6]=entry-advance*1.74f+side*.31f;
   h.path[7]=entry-advance*.67f;
   lodge=h;landing=2;flightExpiry=Time.time+34;
   reverseUntil=backClear=rockUntil=0;
   LogLink("survey");
   return true;
  }

  // Preflight is deliberately conservative and never applies damage. The
  // normal drive step still checks every pad, bumper, actor and wall live.
  bool LandingFits(Vector3 p,Quaternion q){
   var map=owner.world.Map;
   float scale=SizeFactor;
   if(!map.Walkable(p)||!ClearVehicleEnvelope(p,q,scale))return false;
   for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
    var patch=p+q*new Vector3(.806f*a,0,1.38f*b)*scale;
    if(!DriveSurface(patch,out var ground)||Mathf.Abs(ground.y-p.y)>.56f||
       map.RiverAbove(ground+Vector3.up*.055f))return false;
   }
   float step=.69f;
   var half=new Vector3(.936f*scale+.036f,1.20f*scale-step*.5f,1.83f*scale+.036f);
   int n=Physics.OverlapBoxNonAlloc(p+Vector3.up*(1.33f*scale+step*.5f),half,solids,q,
       Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   if(n==solids.Length)return false;
   for(int j=0;j<n;j++)if(!Self(solids[j])&&!StairContact(solids[j],p))return false;
   return true;
  }
  bool InspectLeg(LodgeLink h,int i){
   var path=h.path;
   Quaternion Face(int k)=>Quaternion.LookRotation(k<0||k>=path.Length-1?h.run:(path[k+1]-path[k])*h.Gear(k));
   var from=Face(i-1);var to=Face(i);
   int turns=Mathf.Max(1,Mathf.CeilToInt(Quaternion.Angle(from,to)/9));
   for(int j=0;j<=turns;j++)
    if(!LandingFits(path[i],Quaternion.Slerp(from,to,j/(float)turns)))return false;
   if(i==path.Length-1)return true;
   int samples=Mathf.CeilToInt(Vector3.Distance(path[i],path[i+1])/.34f);
   for(int j=1;j<samples;j++)
    if(!LandingFits(Vector3.Lerp(path[i],path[i+1],j/(float)samples),to))return false;
   return true;
  }
  void ReturnAcross(){
   if(lodge==null||lodge.returning)return;
   if(landing!=2){BackDown(0);return;}
   if(lodge.seek==0){
    LogLink("cancel");
    lodge=null;BackDown(0);return;
   }
   lodge.returning=true;lodge.Aim(lodge.seek-1);
   LogLink("turnBack");
  }
  void LandingInputs(ref float gas,ref float steer){
   gas=steer=0;
   var h=lodge;var pos=transform.position;
   void Brake()=>Speed=Mathf.MoveTowards(Speed,0,Time.deltaTime*14);
   if(h.check<h.path.Length){
    // Spread the checks across ticks while coming to rest, before leaving
    // the straight line that would let us reverse down the first flight.
    Brake();
    if(!InspectLeg(h,h.check)){
     LogLink("blocked"+h.check);
     FieldTrace.Note(npc,"landingClosed",pos);
     lodge=null;BackDown(1.2f);return;
    }
    if(++h.check==h.path.Length){
     h.Aim(1);LogLink("clear");
     FieldTrace.Note(npc,"landingTransfer",pos);
    }
    return;
   }
   var forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
   int prior=h.seek+(h.returning?1:-1);
   var target=h.path[h.seek];
   int gear=h.returning?-h.Gear(h.seek):h.Gear(prior);
   var line=(target-h.path[prior]).normalized;
   var delta=Vector3.ProjectOnPlane(target-pos,Vector3.up);
   float left=Vector3.Dot(delta,line);
   var cross=delta-line*left;
   bool arrived=(delta.magnitude<.075f||left<.049f&&left>-.13f&&cross.sqrMagnitude<.095f*.095f)&&
                Mathf.Abs(target.y-pos.y)<.44f;
   if(arrived){
    Brake();
    if(Mathf.Abs(Speed)>.08f||Mathf.Abs(Steer)>.16f)return;
    int next=h.seek+(h.returning?-1:1);
    if(next>=0&&next<h.path.Length){h.Aim(next);LogLink("leg");return;}
    float align=Vector3.SignedAngle(forward,h.run,Vector3.up);
    if(Mathf.Abs(align)>3){steer=Mathf.Clamp(align/13,-1,1);return;}
    if(h.returning){
     flight=h.lower;LogLink("returned");
     FieldTrace.Note(npc,"landingReturned",pos);
     lodge=null;BackDown(.2f);
    }else{
     flight=h.upper;landing=1;approachHeight=pos.y;flightExpiry=Time.time+19;
     LogLink("upperEntry");FieldTrace.Note(npc,"treadEntry",pos);
    }
    return;
   }
   // If the corridor changes while en route, reverse the already travelled
   // part of this leg first. Never cut diagonally back across the stairwell.
   if(delta.magnitude<h.best-.10f){h.best=delta.magnitude;h.deadline=Time.time+2.4f;}
   if(Time.time>h.deadline){
    if(!h.returning){Brake();ReturnAcross();return;}
    h.deadline=Time.time+4;LogLink("waiting");
   }
   var heading=gear*(line*Mathf.Max(left,.42f)+cross);
   float turn=Vector3.SignedAngle(forward,heading,Vector3.up);
   steer=Mathf.Clamp(turn/13,-1,1);
   if(Mathf.Abs(turn)>5){Brake();return;}
   gas=gear*Mathf.Clamp(left*.53f,.055f,.365f)*(gear<0?2:1);
  }
  bool ClimbOrder(Vector3 goal,ref float gas,ref float steer,ref bool boost){
   if(!tracks||owner.field?.steps==null||gas<0&&flight<0)return false;
   var f=owner.field;var pos=transform.position;
   if(flight>=0&&Time.time>flightExpiry){
    if(lodge==null)flight=-1;
    else if(landing!=5)ReturnAcross();
   }
   if(flight<0&&goal.y>pos.y+.86f){
    float best=25;
    for(int k=0;k+17<f.steps.Length/3;k+=18){
     var entry=f.Tread(k);
     if(Mathf.Abs(entry.y-pos.y)>1.05f||Vector3.ProjectOnPlane(f.Tread(k+17)-goal,Vector3.up).magnitude>6)continue;
     float d=Vector3.Distance(entry,pos);
     if(d<best){flight=k;best=d;landing=0;approachHeight=pos.y;flightExpiry=Time.time+28;
      // The floor under a landing shares its horizontal coordinates with
      // the top. Only resume a climb on this particular flight and level.
      var line=Vector3.ProjectOnPlane(f.Tread(k+17)-entry,Vector3.up);
      var offset=Vector3.ProjectOnPlane(pos-entry,Vector3.up);
      float t=Vector3.Dot(offset,line)/Mathf.Max(.001f,line.sqrMagnitude);
      if(t>0&&t<=1&&(offset-t*line).sqrMagnitude<.36f*.36f&&
         Mathf.Abs(pos.y-Mathf.Lerp(entry.y,f.Tread(k+17).y,t))<.42f)landing=1;
     }
    }
   }
   if(flight<0)return false;
   if(landing==2&&lodge!=null){boost=false;LandingInputs(ref gas,ref steer);return true;}
   var a=f.Tread(flight);var b=f.Tread(flight+17);
   var run=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
   var side=Vector3.Cross(Vector3.up,run);
   for(int k=0;k+17<f.steps.Length/3;k+=18){
    var offset=f.Tread(k)-a;
    if(Mathf.Abs(offset.y)<.48f&&offset.magnitude>7&&offset.magnitude<28){
     if(Vector3.Dot(offset,side)<0)side=-side;
     break;
    }
   }
   if(landing==5){
    // Hold the firing position, then back down along the tread centreline.
    // A U-turn on the narrow run traps the hull against the outer wall.
    boost=false;steer=gas=0;
    if(Time.time<holdLandingUntil)return true;
    var cross=Vector3.Dot(pos-a,side);
    float heading=Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward,Vector3.up),
        run+side*Mathf.Clamp(cross*.65f,-.20f,.20f),Vector3.up);
    steer=Mathf.Clamp(heading/19,-1,1);
    if(Mathf.Abs(heading)<22)gas=-.67f;
    float end=Vector3.Dot(pos-a,run);
    if(lodge!=null&&end<-.57f&&Mathf.Abs(pos.y-lodge.path[7].y)<.44f){
     // This is the intermediate landing, not ground. Back through the
     // upper bay, cross the same aisle, then descend the lower flight.
     gas=steer=0;landing=2;lodge.returning=true;lodge.Aim(6);
     flightExpiry=Time.time+34;
     LogLink("upperExit");FieldTrace.Note(npc,"landingReturn",pos);
     return true;
    }
    if(end< -1.15f&&lodge==null){
     FieldTrace.Note(npc,"returnGround",pos);
     gas=0;EndFlight();stuck=0;reverseUntil=0;
    }
    return true;
   }
   Vector3 target=a-run*.67f;
   float along=Vector3.Dot(pos-a,run);
   if(landing==0&&along>-.78f&&along<.65f&&Mathf.Abs(pos.y-a.y)<.56f&&Mathf.Abs(Vector3.Dot(pos-a,side))<.36f){
    landing=1;FieldTrace.Note(npc,"treadEntry",pos);
   }
   if(landing==1){
    float across=Vector3.Dot(pos-a,run);
    target=a+run*Mathf.Min(Vector3.Dot(b-a,run)+.89f,across+1.17f);
   }
   var delta=Vector3.ProjectOnPlane(target-pos,Vector3.up);
   if(landing==1&&pos.y>b.y-.23f&&Vector3.Dot(pos-b,run)>-.12f){
    if(pos.y-approachHeight>2.1f)FieldTrace.Note(npc,"upperLanding",pos);
    if(lodge!=null||goal.y<b.y+.8f||!JoinLanding(a,b,run,side))BackDown(5);
    gas=steer=0;boost=false;return true;
   }else if(delta.magnitude<(landing==0?.27f:.32f)){
    if(landing==1||Mathf.Abs(pos.y-target.y)>.66f){
     // Reaching the plan projection on another floor is not arrival.
     FieldTrace.Note(npc,"stairWrongLevel",pos);
     if(lodge!=null){BackDown(0);gas=steer=0;boost=false;return true;}
     flight=-1;ignoreApproach=Time.time+3;
     BeginBackout(Mathf.Sign(Vector3.Dot(pos-a,side)));
     gas=steer=0;boost=false;return true;
    }
    FieldTrace.Note(npc,"treadEntry",pos);
    landing=1;
   }
   float yaw=Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward,Vector3.up),delta,Vector3.up);
   boost=false;steer=Mathf.Clamp(yaw/24,-1,1);
   gas=Mathf.Abs(yaw)>19?0:Mathf.Min(.52f,delta.magnitude*.38f);
   if(Mathf.Abs(yaw)>19||landing!=1&&delta.magnitude<1)Speed=Mathf.MoveTowards(Speed,0,Time.deltaTime*14);
   return true;
  }
 }
}
