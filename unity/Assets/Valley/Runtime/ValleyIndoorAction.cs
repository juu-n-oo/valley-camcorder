using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyCharacterDemo
 {
  Vector3 roomMarker;
  float roomUntil,roomRest;
  internal bool RoomAssault=>Time.time<roomUntil;
  internal Vector3 RoomOrder(Vector3 goal){
   if(!guide||guide.field?.steps==null||patrolBike||Swimming||Time.time<roomRest)return goal;
   if(Time.time<roomUntil){
    if((Position-roomMarker).sqrMagnitude<2.25f)roomUntil=Mathf.Min(roomUntil,Time.time+5);
    return roomMarker;
   }
   if(roomUntil>0){roomUntil=0;roomRest=Time.time+18+squadSlot%5;return goal;}
   // Keep assault groups on the flags. Send a rotating pair of sections into nearby lodgings.
   int phase=(int)(Time.time/45);
   if(!armor&&(squadSlot+phase)%5>1||armor&&(squadSlot+phase)%3==2)return goal;
   int n=guide.field.steps.Length/3;
   float best=armor?88:74;
   int start=-1;
   for(int k=0;k+17<n;k+=18){
    var foot=guide.field.Tread(k);
    if(Mathf.Abs(foot.y-Position.y)>4.6f||foot.y-Position.y>1.25f)continue;
    float cost=DistanceXZ(Position,foot)+.14f*DistanceXZ(foot,goal);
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
    if((phase+squadSlot)%3==0)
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
  internal bool FlightSurface(Vector3 at,out Vector3 surface){
   surface=at;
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
  float flightExpiry;
  bool ClimbOrder(Vector3 goal,ref float gas,ref float steer,ref bool boost){
   if(!tracks||owner.field?.steps==null||gas<0)return false;
   var f=owner.field;var pos=transform.position;
   if(Time.time>flightExpiry)flight=-1;
   if(flight<0&&goal.y>pos.y+.86f){
    float best=17;
    for(int k=0;k+17<f.steps.Length/3;k+=18){
     var entry=f.Tread(k);
     if(Mathf.Abs(entry.y-pos.y)>.55f||Vector3.ProjectOnPlane(f.Tread(k+17)-goal,Vector3.up).magnitude>6)continue;
     float d=Vector3.Distance(entry,pos);
     if(d<best){flight=k;best=d;landing=0;flightExpiry=Time.time+24;}
    }
   }
   if(flight<0)return false;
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
   Vector3 target=landing switch {
    0=>a-run*.94f,1=>b+run*.89f,2=>b+run*.89f+side*1.92f,
    3=>a-run*.89f+side*1.92f,_=>a-run*.89f};
   if(landing==1){
    float across=Vector3.Dot(pos-a,run);
    target=a+run*Mathf.Min(Vector3.Dot(b-a,run)+.89f,across+1.17f);
   }
   var delta=Vector3.ProjectOnPlane(target-pos,Vector3.up);
   if(delta.magnitude<.35f){
    if(landing==1&&goal.y<b.y+.8f||landing==4){flight=-1;gas=0;return true;}
    landing++;
   }
   float yaw=Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward,Vector3.up),delta,Vector3.up);
   boost=false;steer=Mathf.Clamp(yaw/24,-1,1);
   gas=Mathf.Abs(yaw)>22?0:Mathf.Min(.45f,delta.magnitude*.29f);
   return true;
  }
 }
}
