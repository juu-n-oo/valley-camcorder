using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  internal float Headroom=>Scout?fit.s[9]:1.88f;
  internal float InnerWidth=>Scout?Mathf.Min(.788f,fit.s[3]-.067f):Mathf.Min(.721f,fit.s[3]-.085f);
  internal float FrontLimit=>Scout?Mathf.Max(.365f,fit.s[4]-.139f):.18f;
  static float PhaseRide(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
  internal float RideStage(Place s)=>s==null?Board:s.enter;
  internal float SillLift(float stage){
   float clearance=Scout?.108f:amphibious?.137f:.074f;
   return clearance*PhaseRide(.315f,.47f,stage)*(1-PhaseRide(.59f,.775f,stage));
  }
  internal float BendIn(Place s){
   float stage=RideStage(s);
   return PhaseRide(.075f,.32f,stage)*(1-PhaseRide(.58f,.89f,stage));
  }
  // Keep heel targets behind the padded lower dash and the next seat.
  internal Vector3 RestFoot(Place s,int sign){
   var seat=s==null?new Vector3(-.392f,.627f,-.253f):s.Cushion;
   float forward=s==null?Mathf.Min(.37f,fit.s[4]-.278f-seat.z):
    s.index<2?Mathf.Min(.385f,DashboardZ-.197f-seat.z):.311f;
   return transform.TransformPoint(seat+new Vector3(sign*.111f,s==null?.042f:.025f,forward));
  }
  internal Vector3 Toe(Place s,int sign,Vector3 seated){
   int side=s==null?-1:s.Side;
   float phase=RideStage(s);
   var seat=s==null?new Vector3(-.392f,.627f,-.253f):s.Cushion;
   var outside=transform.InverseTransformPoint(s==null?Outside:s.outside);
   outside.z-=side*sign*.107f;
   if(phase<.64f){
    var stance=transform.TransformPoint(outside);
    if(Floor(stance,out var hit)&&Mathf.Abs(hit.y-stance.y)<.19f)stance=hit;
    outside=transform.InverseTransformPoint(stance+Vector3.up*(.088f*SizeFactor));
   }
   float u=sign==side?PhaseRide(.321f,.631f,phase):PhaseRide(.175f,.502f,phase);
   var step=new Vector3(side*(InnerWidth+.21f),seat.y+.271f,s==null?-.81f:s.Z-.045f);
   // Lift first, cross the sill second. The same arc runs backwards on exit.
   var p=Vector3.Lerp(outside,step,PhaseRide(.135f,.53f,u));
   p.y=Mathf.Lerp(outside.y,step.y,PhaseRide(0,.402f,u))+.06f*Mathf.Sin(Mathf.PI*u);
   var foot=transform.InverseTransformPoint(seated);
   p=Vector3.Lerp(p,foot,PhaseRide(.53f,1,u));
   // Wait for the heel to clear the sill before lowering it.
   float onSill=PhaseRide(.35f,.53f,u)*(1-PhaseRide(.61f,.83f,phase));
   float clearance=seat.y+.283f+SillLift(phase)*.57f;
   p.y+=onSill*Mathf.Max(0,clearance-p.y);
   if(s!=null&&s.rise>0)
    p=Vector3.Lerp(p,new Vector3(.132f*sign,.44f,-.548f),PhaseRide(0,.54f,s.rise));
   return transform.TransformPoint(p);
  }
  internal Vector3 ContactPoint(Place s,int sign){
   float t=RideStage(s);
   int side=s==null?-1:s.Side;
   var hinge=s==null?door:s.door;
   float span=s==null?.91f:s.index<2?fit.s[6]-fit.s[7]:fit.s[7]-fit.s[8];
   var outer=hinge.TransformPoint(side*.077f,s==null?.645f:1.079f,s==null?.693f:-span*.808f);
   var inner=hinge.TransformPoint(-side*.088f,s==null?.69f:1.034f,s==null?.64f:-span*.642f);
   var hand=s==null?Grip(sign):Palm(s,sign);
   if(t<1){
    // Rear-hinged house doors swing toward the trailing hand. Front-hinged
    // scout doors open toward the other hand. Release before crossing the jamb.
    bool latch=sign==(s==null?-side:side);
    var origin=s==null?Rider:PositionInCar(s);
    var facing=s==null?Facing:RotationInCar(s);
    float sit=s==null?Sit:SitInCar(s);
    var folded=origin+facing*new Vector3(sign*.128f,Mathf.Lerp(.91f,.435f,sit),.326f)*SizeFactor;
    var local=transform.InverseTransformPoint(folded);
    float crossing=PhaseRide(.19f,.37f,t)*(1-PhaseRide(.62f,.79f,t));
    float center=s==null?-.805f:hinge.localPosition.z-span*.5f;
    float room=Mathf.Max(.11f,span*.5f-.17f);
    local.z=Mathf.Lerp(local.z,Mathf.Clamp(local.z,center-room,center+room),crossing);
    folded=transform.TransformPoint(local);
    if(latch){
     var handle=Vector3.Lerp(outer,inner,PhaseRide(.11f,.22f,t));
     folded=Vector3.Lerp(folded,handle,PhaseRide(0,.078f,t)*(1-PhaseRide(.115f,.29f,t)));
    }
    return Vector3.Lerp(folded,hand,PhaseRide(latch?.76f:.71f,latch?.975f:.93f,t));
   }
   if(s!=null&&s.rise>0){
    var lip=transform.TransformPoint(.369f*sign,Headroom+.061f,-.471f);
    var grasp=PhaseRide(0,.214f,s.rise)*(1-PhaseRide(.819f,.985f,s.rise));
    return Vector3.Lerp(hand,lip,grasp);
   }
   return hand;
  }
  internal float GripBlend(Place s,int sign){
   float stage=RideStage(s);
   int side=s==null?-1:s.Side;
   if(stage<.91f){
    float grasp=sign==(s==null?-side:side)?PhaseRide(0,.08f,stage)*(1-PhaseRide(.13f,.28f,stage)):0;
    return Mathf.Lerp(.35f,.96f,Mathf.Max(grasp,PhaseRide(.72f,.91f,stage)));
   }
   if(s!=null&&s.rise>0)return PhaseRide(0,.21f,s.rise)*(1-PhaseRide(.84f,.99f,s.rise));
   if(s!=null&&s.Side==sign&&s.glass>0&&s.glass<1)return 1;
   if(s!=null&&s.index!=0)return 1-PhaseRide(.91f,.99f,stage)*.79f;
   return .96f-.13f*Mathf.Max(0,sign*Steer);
  }
  internal Vector3 PalmUp(Place s,int sign){
   var up=-transform.right*sign;
   if(s!=null&&s.rise>0)return -transform.up;
   if(s!=null&&s.Side==sign&&s.glass>0&&s.glass<1)return s.crank.up;
   return RideStage(s)>.91f&&(s==null||s.index==0)?-helm.right*sign:up;
  }
 }
 internal sealed partial class ValleyCharacterDemo
 {
  // Measurements in vehicle space. Re-evaluate after each change of outfit or pose.
  MeshFilter[] crewAccessories;
  void FitCrew(ValleyHouseArmor car,ValleyHouseArmor.Place place,float sit){
   if(sit<=0)return;
   var h=car.transform;
   bool scout=place!=null;
   float side=scout?place.Side:-1;
   float lean=scout?place.lean:0;
   float rise=scout?place.rise:0;
   float inside=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.74f,scout?place.enter:car.Board));
   float tuck=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,.96f,scout?place.enter:car.Board));
   var hip=joints[1];
   float scale=car.SizeFactor;
   // Reserve space for the seat back, dashboard, neighbour and window sill.
   Vector3 seat=scout?place.Cushion:new Vector3(-.392f,.627f,-.253f);
   var target=h.InverseTransformPoint(body.position);
   target.y=seat.y+.12f+lean*.24f;
   if(scout&&place.transfer<1)target.y+=.05f*Mathf.Sin(place.transfer*Mathf.PI);
   target.x-=side*(.039f*inside+.43f*lean);
   target.z+=.036f;
   hip.position=Vector3.Lerp(hip.position,h.TransformPoint(target),sit);
   joints[2].rotation=Quaternion.AngleAxis((8+22*tuck)*sit,h.right)*joints[2].rotation;
   if(lean>0)joints[2].rotation=Quaternion.AngleAxis(-side*44*lean,h.forward)*joints[2].rotation;
   float glance=Mathf.Sin(Time.time*1.21f+side*1.68f+(place==null?0:place.index));
   OrientHead(new Vector3(8*tuck,side*16*tuck+glance*5,-side*3*tuck-glance)*sit);
   // Include mask ears, helmet, hood and shoulder gear when measuring the headroom.
   var head=h.InverseTransformPoint(joints[5].position);
   var bounds=new Bounds(head,new Vector3(.329f,.39f,.345f));
   crewAccessories??=body.GetComponentsInChildren<MeshFilter>(true);
   foreach(var part in crewAccessories){
    if(!part||!part.gameObject.activeInHierarchy||!part.sharedMesh||!part.transform.IsChildOf(joints[5]))continue;
    var local=h.worldToLocalMatrix*part.transform.localToWorldMatrix;
    var box=part.sharedMesh.bounds;
    for(int corner=0;corner<8;corner++){
     var v=box.extents;
     if((corner&1)==0)v.x=-v.x;
     if((corner&2)==0)v.y=-v.y;
     if((corner&4)==0)v.z=-v.z;
     bounds.Encapsulate(local.MultiplyPoint3x4(box.center+v));
    }
   }
   float ceiling=car.Headroom-.046f;
   // Sloping pillars leave less clearance at the crown than at the beltline.
   float margin=car.InnerWidth-.038f-.048f*Mathf.InverseLerp(ceiling-.32f,ceiling,bounds.max.y);
   float top=Mathf.Max(0,bounds.max.y-ceiling);
   float outer=side>0?bounds.max.x:-bounds.min.x;
   float shift=inside*Mathf.Max(0,outer-margin);
   if(scout&&place.transfer>=1&&inside>.98f){
    float inner=side>0?bounds.min.x:-bounds.max.x;
    shift=Mathf.Min(shift,inner-.021f);
   }
   float front=scout?(place.index<2?car.FrontLimit:-.145f):.164f;
   float aft=Mathf.Max(0,bounds.max.z-front);
   // Fold forward only while crossing the door. Leaning and rising use the openings.
   float closed=sit*(1-Mathf.SmoothStep(0,1,lean*2))*(1-Mathf.SmoothStep(0,1,rise*2));
   hip.position-=scale*closed*(h.up*top+h.right*side*shift+h.forward*inside*aft);
  }
  void CrewLimbs(ValleyHouseArmor car,ValleyHouseArmor.Place s,float sit){
   FlexGloves(Time.deltaTime,car,s);
   var h=car.transform;
   for(int k=0;k<2;k++){
    int leg=9+k*6,sign=k*2-1;
    float side=s!=null?s.Side:-1;
    bool wheel=s==null||s.index==0;
    var seat=s==null?new Vector3(-.392f,.627f,-.253f):s.Cushion;
    Vector3 foot=car.RestFoot(s,sign);
    if(s!=null)foot=Vector3.Lerp(foot,car.Foot(s,sign),s.lean);
    bool inSeat=car.RideStage(s)>.985f&&(s==null||s.transfer>=1&&s.rise<.02f&&s.lean<.02f);
    float clearance=car.InnerWidth-.086f;
    Vector3 Constrain(Vector3 goal,float reach){
     var p=h.InverseTransformPoint(goal);
     p.x=side*Mathf.Clamp(p.x*side,.037f,clearance);
     p.z=Mathf.Min(p.z,seat.z+reach);
     return h.TransformPoint(p);
    }
    if(inSeat)foot=Constrain(foot,.42f);
    ReachMatch(leg,car.Toe(s,sign,foot),h.forward+.47f*h.up);
    var hand=car.ContactPoint(s,sign);
    if(inSeat&&!wheel)hand=Constrain(hand,.429f);
    var close=joints[leg-3].position+h.forward*.12f-h.up*.26f;
    ReachMatch(leg-3,Vector3.Lerp(close,hand,Mathf.Clamp01(car.RideStage(s)*6)),Vector3.Lerp(body.right*sign*.13f+body.forward*.19f-h.up,h.right*(sign*.18f-side*.12f)-h.up,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,.86f,car.RideStage(s)))));
    // Solve again with an inward bend when the elbow or knee touches the door.
    if(inSeat){
     for(int joint=leg-3;joint<=leg;joint+=3){
      var mid=h.InverseTransformPoint(joints[joint+1].position);
      if(side*mid.x<=clearance&&side*mid.x>=.048f)continue;
      var inward=side*(side*mid.x>clearance?-1:1);
      var pole=(joint==leg?h.forward+h.up*.47f:-h.up)+h.right*(inward*.82f);
      ReachMatch(joint,joints[joint+2].position,pole);
     }
    }
   }
  }
  internal Bounds OccupantBounds(Transform frame){
   var bounds=new Bounds(frame.InverseTransformPoint(joints[1].position),Vector3.zero);
   foreach(var node in joints)bounds.Encapsulate(frame.InverseTransformPoint(node.position));
   foreach(var part in body.GetComponentsInChildren<MeshFilter>()){
    var relative=frame.worldToLocalMatrix*part.transform.localToWorldMatrix;
    if(!part.sharedMesh||!part.sharedMesh.isReadable)continue;
    foreach(var point in part.sharedMesh.vertices)bounds.Encapsulate(relative.MultiplyPoint3x4(point));
   }
   var skin=body.GetComponent<SkinnedMeshRenderer>();
   if(skin&&skin.enabled){
    var baked=new Mesh();
    skin.BakeMesh(baked);
    var relative=frame.worldToLocalMatrix*body.localToWorldMatrix;
    foreach(var point in baked.vertices)bounds.Encapsulate(relative.MultiplyPoint3x4(point));
    Destroy(baked);
   }
   return bounds;
  }

 }
}
