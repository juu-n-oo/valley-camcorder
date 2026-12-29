using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  internal float Headroom=>Scout?fit.s[9]:1.88f;
  // Clearance of the inner door panel at elbow height, in cabin units.
  internal float OuterElbow=>Mathf.Min(InnerWidth-.086f,design==4?.552f:design==3?.536f:.655f);
  internal float CushionInset=>design==4?.075f:design==3?.061f:.039f;
  internal float InnerWidth=>Scout?Mathf.Min(.788f,fit.s[3]-.067f):Mathf.Min(.721f,fit.s[3]-.085f);
  internal float FrontLimit=>Scout?Mathf.Max(.365f,fit.s[4]-.139f):.18f;
  static float PhaseRide(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
  internal float RideStage(Place s)=>s==null?Board:s.enter;
  internal float CrewRoll(){
   // Thoracic response trails the cabin shock and damps before the next turn.
   float t=Time.time-shockTime;
   if(t<0||t>=.28f)return 0;
   return shockSide*shockForce*2.85f*Mathf.Sin(t*35)*Mathf.Exp(-t*14);
  }
  // Pull away from the leading edge first. Once past the arc, step sideways
  // into the aperture. Exit retraces the same path, including on inclines.
  static float DoorSwing(float phase)=>PhaseRide(.063f,.254f,phase)*(1-PhaseRide(.813f,1,phase));
  float DoorSpan(Place s)=>s==null?.91f:s.index<2?fit.s[6]-fit.s[7]:fit.s[7]-fit.s[8];
  internal float RearTub(Place s)=>design==7&&s!=null&&s.index>=2?1:0;
  internal bool TightFrontDoor=>Scout&&(design==3||design==4);
  internal bool LowWindshield=>design==3;
  internal bool RaisedDash=>Scout&&design==4;
  // Doorway clearance is measured in the local cabin frame. Move the
  // knee behind the leading pillar before drawing it across the seat rail.
  internal Vector3 OutsideKnee(float stage){
   float aft=PhaseRide(.34f,.48f,stage)*(1-PhaseRide(.51f,.614f,stage));
   float inward=PhaseRide(.552f,.675f,stage)*(1-PhaseRide(.72f,.845f,stage));
   float height=fastHull&&!popup||amphibious&&tracks?1:.52f;
   return transform.TransformDirection(new Vector3(fastHull&&(!popup||tracks)?.51f*inward:0,
      0,-.36f*height*aft));
  }
  internal Vector3 EntryClearance(Place s,bool compact){
   // Shuttle the hips past the rear wheel tub while the upper arm is
   // still in the door. On the short S3, elevate a thick uniform over
   // the binding, but lower a wide brim around the sloped windshield.
   if(s.index>=2&&design==7)return new Vector3(-s.Side*.036f,.048f,.109f);
   if(s.index>=2&&design==4)return new Vector3(-s.Side*.027f,.038f,.063f);
   if(design==3){
    if(s.index>=2)return new Vector3(-s.Side*.041f,compact?0:.046f,.054f);
    // Keep the hip above the sill; the extra duck comes from bending
    // the spine, not pushing the knee down through the sill.
    return new Vector3(-s.Side*(compact?.015f:.041f),compact?-.035f:.046f,.043f);
   }
   return new Vector3(0,0,s.index<2?.088f:.061f);
  }
  float RearArch(Place s)=>s!=null&&s.index>=2?Mathf.InverseLerp(.74f,.63f,DoorSpan(s)):0;
  // At mid-step the thigh sweeps the leading vertical frame (H3/H4
  // z=-.419 and tracked H5 z=-.449). Translate both support points
  // and the pelvis along the same local arc, without raising the head
  // into the header. Entry and exit share the continuous path.
  float JambRetreat(float phase){
   float offset=fastHull&&!popup?(tracks?.061f:.042f):
     popup&&tracks?.039f:amphibious&&tracks?.054f:0;
   return offset*PhaseRide(.324f,.477f,phase)*(1-PhaseRide(.527f,.675f,phase));
  }
  float EntryLine(Place s){
   // The wheeled amphibian has a deeper front jamb at knee height.
   if(s==null){
    if(amphibious)return tracks?-.823f:-.807f;
    if(fastHull&&!popup)return tracks?-.828f:-.813f;
    return popup&&tracks?-.810f:-.779f;
   }
   // Keep the near elbow behind the hinge of the short rear aperture.
   float width=DoorSpan(s);
   // A steep, short dashboard pushes the open hinge farther into the
   // shoulder arc. On a long bonnet the rear shoulder needs the opposite
   // correction at the aft post. Fade between those measured aperture types.
   float leading=Mathf.Max(Mathf.InverseLerp(.74f,.63f,fit.s[4]),s.index<2?Mathf.InverseLerp(1.69f,1.55f,Headroom)*.77f:0);
   float trailing=s.index>=2?Mathf.InverseLerp(.76f,.91f,fit.s[4]):Mathf.InverseLerp(-.30f,-.38f,fit.s[7]);
   return s.door.localPosition.z-.5f*width-.061f-.066f*Mathf.InverseLerp(.74f,.63f,width)-.081f*leading+.063f*trailing;
  }
  Vector3 StandBack(Place s,Vector3 start){
   if(s==null)return new Vector3(-Mathf.Max(1.975f,-door.localPosition.x+1.03f),start.y,-.178f);
   var pivot=s.door.localPosition;
   float width=DoorSpan(s);
   return new Vector3(s.Side*Mathf.Max(2.04f,Mathf.Abs(pivot.x)+width+.255f),start.y,pivot.z-width-.159f);
  }
  Vector3 ApproachDoor(Place s,Vector3 start,Vector3 edge,float t){
   if(t>=.346f)return edge;
   var clear=Vector3.Lerp(start,StandBack(s,start),PhaseRide(0,.144f,t));
   // Wait outside the arc of a rear-hinged door while its far
   // corner still crosses the helmet. Then step into the opening.
   return Vector3.Lerp(clear,edge,PhaseRide(s==null?.208f:.16f,.346f,t));
  }
  internal float SillLift(float stage){
   // The pop-up tracked chassis has an additional lip under the shorts.
   float clearance=Scout?.134f:amphibious?.137f:popup&&tracks?.150f:support&&tracks?.123f:.074f;
   return clearance*PhaseRide(.315f,.47f,stage)*(1-PhaseRide(.59f,.775f,stage));
  }
  internal float ClearHeader(float stage){
   // Carry the crown low through the header, then sit up as the feet settle.
   // On the short-nose chassis the wheel sits 185 mm closer. The
   // visor clears the header first, then the neck must rise before the
   // driver faces the wheel (the doorway is still open at that point).
   if(fastHull&&!popup||amphibious)return 16*PhaseRide(.29f,.48f,stage)*(1-PhaseRide(.53f,.69f,stage));
   float extra=popup&&tracks?22:support&&tracks?20:16;
   return extra*PhaseRide(.29f,.48f,stage)*(1-PhaseRide(.665f,.875f,stage));
  }
  internal float BendIn(Place s){
   float stage=RideStage(s);
   // Do not swing the cap toward the windshield when turning into a scout
   // seat. Finish straightening while the face is still looking across the car.
   if(s!=null){
    // Keep the crown below the compact header, but only until clear of it.
    float low=Mathf.InverseLerp(1.69f,1.55f,Headroom);
    float bend=(1+.46f*low+.19f*RearArch(s))*PhaseRide(.171f,.375f,stage)*(1-PhaseRide(.49f,.713f,stage));
    if(design==3&&s.index<2)
     bend+=.39f*PhaseRide(.48f,.595f,stage)*(1-PhaseRide(.606f,.716f,stage));
    return bend;
   }
   // The amphibian has a high wheel. A wide visor must be upright
   // before the driver rotates from the doorway toward the rim.
   if(amphibious)return PhaseRide(.075f,.32f,stage)*(1-PhaseRide(.54f,.73f,stage));
   if(fastHull&&!popup)return PhaseRide(.075f,.32f,stage)*(1-PhaseRide(.56f,.75f,stage));
   return PhaseRide(.075f,.32f,stage)*(1-PhaseRide(.58f,.89f,stage));
  }
  // Keep heel targets behind the padded lower dash and the next seat.
  internal Vector3 RestFoot(Place s,int sign){
   var seat=s==null?new Vector3(-.392f,.627f,-.253f):s.Cushion;
   float forward=s==null?Mathf.Min(.37f,fit.s[4]-.278f-seat.z):
    s.index<2?Mathf.Min(.385f,DashboardZ-.197f-seat.z):.311f;
   // On the short-wheelbase scout the outer shoe must stay behind its arch.
   if(s!=null&&s.index<2&&sign==s.Side)
    forward-=.097f*Mathf.InverseLerp(1.02f,.91f,fit.s[0]);
   // Keep the heel above the raised foot pan of wheeled support bodies.
   float heel=s==null?(support?.127f:.113f):s.index<2?.079f:.049f;
   if(s==null){
    // The reference point is the ankle. Leave the toe box and the
    // padded return below the dash on opposite sides of the bulkhead.
    forward=Mathf.Min(forward,fit.s[4]-.398f-seat.z);
    heel-=.038f;
   }
   // The S3 front wheel housings protrude at x=+/-0.57. Bring the
   // outside toe inboard without moving the pedal-side heel.
   float lateral=.111f*sign;
   if(design==3&&s!=null&&s.index<2&&sign==s.Side){
    lateral-=sign*.064f;
    forward-=.041f;
   }
   // Keep the passenger's outside shoe inside the vinyl return. Rear
   // seat rubber stops are shallower and permit a wider heel spacing.
   if(s!=null&&sign==s.Side&&(design==7||design==4)&&s.index>0){
    lateral-=sign*(s.index==1?(design==7?.088f:.061f):design==7?.052f:0);
    if(s.index==1)forward-=.025f;
   }
   return transform.TransformPoint(seat+new Vector3(lateral,heel,forward));
  }
  internal Vector3 Toe(Place s,int sign,Vector3 seated){
   int side=s==null?-1:s.Side;
   float phase=RideStage(s);
   var seat=s==null?new Vector3(-.392f,.627f,-.253f):s.Cushion;
   var outside=transform.InverseTransformPoint(s==null?Outside:s.outside);
   float unweight=0;
   if(phase<.64f){
    bool first=sign!=side;
    float stepBack=PhaseRide(first?.013f:.068f,first?.129f:.196f,phase);
    var shift=StandBack(s,outside)-outside;
    outside+=Vector3.ClampMagnitude(shift,.49f)*stepBack;
    unweight=.055f*Mathf.Sin(stepBack*Mathf.PI);
   }
   outside.z-=side*sign*.107f;
   if(phase<.64f){
    var stance=transform.TransformPoint(outside);
    if(Floor(stance,out var hit)&&Mathf.Abs(hit.y-stance.y)<.19f)stance=hit;
    outside=transform.InverseTransformPoint(stance+Vector3.up*((.088f+unweight)*SizeFactor));
   }
   float u=sign==side?PhaseRide(.321f,.631f,phase):PhaseRide(.175f,.502f,phase);
   var step=new Vector3(side*(InnerWidth+.21f),seat.y+.291f,EntryLine(s));
   if(s!=null&&sign==side){
    step.z-=.028f*RearArch(s);
    if(s.index<2&&(design==4||design==3))step.z-=.066f;
   }
   if(s!=null&&s.index==2&&design==4)
    step.z+=.108f*PhaseRide(.335f,.48f,phase)*(1-PhaseRide(.514f,.636f,phase));
   // Lift first, cross the sill second. The same arc runs backwards on exit.
   var p=Vector3.Lerp(outside,step,PhaseRide(.135f,.53f,u));
   p.y=Mathf.Lerp(outside.y,step.y,PhaseRide(0,.402f,u))+.06f*Mathf.Sin(Mathf.PI*u);
   var foot=transform.InverseTransformPoint(seated);
   p=Vector3.Lerp(p,foot,PhaseRide(.53f,1,u));
   if(s==null&&sign==side&&fastHull&&(!popup||tracks)){
    float draw=PhaseRide(.55f,.68f,phase)*(1-PhaseRide(.727f,.846f,phase));
    p.x+=.056f*draw;
   }
   // Wait for the heel to clear the sill before lowering it.
   float onSill=PhaseRide(.35f,.53f,u)*(1-PhaseRide(.61f,.83f,phase));
   float clearance=seat.y+.302f+SillLift(phase)*.57f;
   if(fastHull&&!popup&&!tracks||s==null&&support&&tracks)clearance+=.053f;
   if(s==null&&fastHull&&!popup&&sign==side){
    // Clear the outside toe over the H4 lip, then plant normally.
    float stepUp=PhaseRide(.37f,.485f,phase)*(1-PhaseRide(.53f,.64f,phase));
    clearance+=.079f*stepUp;
   }
   if(s!=null&&s.index>=2&&sign==side&&(design==7||design==4)){
    // Lift the toe of a boot past the wheel cover before drawing it
    // inboard. The cover is highest on S7, below the rear door.
    float stepUp=PhaseRide(.365f,.487f,phase)*(1-PhaseRide(.53f,.636f,phase));
    clearance+=(design==7?.151f:.109f)*stepUp;
    p.z+=(design==7?.066f:.036f)*stepUp;
   }
   p.y+=onSill*Mathf.Max(0,clearance-p.y);
   if(s==null)p.z-=JambRetreat(phase)*(sign==side?1:.46f);
   if(s!=null&&s.rise>0)
    p=Vector3.Lerp(p,new Vector3(.132f*sign,.44f,-.548f),PhaseRide(0,.54f,s.rise));
   if(s!=null&&s.index>=2&&sign==side){
    // Plant the outside heel behind the front backrest. Blending the
    // standing target here used to swing both boot tips into its shell.
    float pass=PhaseRide(.56f,.682f,phase)*(1-PhaseRide(.728f,.875f,phase));
    p.z=Mathf.Lerp(p.z,Mathf.Min(p.z,seat.z+.255f),pass);
   }
   return transform.TransformPoint(p);
  }
  internal Vector3 ContactPoint(Place s,int sign){
   float t=RideStage(s);
   int side=s==null?-1:s.Side;
   var hinge=s==null?door:s.door;
   float span=DoorSpan(s);
   var outer=hinge.TransformPoint(side*.077f,s==null?.645f:1.079f,s==null?.693f:-span*.808f);
   var hand=s==null?Grip(sign):Palm(s,sign);
   // Grip is specified at the rim. Leave room for the human rider's palm
   // depth on the steeply raked glass over the compact dashboard.
   if(s!=null&&s.human&&s.index==0&&!(sign==s.Side&&s.glass>0&&s.glass<1))
    hand-=helm.TransformVector(0,.014f,.043f)*(1-s.lean)*(1-s.rise);
   if(s!=null&&s.human&&s.index==0){
    // On a short steep windshield, wrap the fingers around the near
    // half of the rim instead of pointing the knuckles through the glass.
    float steep=Mathf.InverseLerp(.74f,.63f,fit.s[4]);
    if(!(sign==s.Side&&s.glass>0&&s.glass<1)){
     hand-=helm.TransformVector(0,.034f,.063f)*steep*(1-s.lean)*(1-s.rise);
     if((design==3||design==7)&&s.lean==0){
      // Follow the lower rim on steep windscreens. Rotate about the hub
      // in wheel space so steering retains the grip radius and depth.
      var rim=helm.InverseTransformPoint(Grip(sign));
      float angle=design==3?18f:9f;
      var lower=Quaternion.AngleAxis(-sign*angle,Vector3.forward)*rim;
      hand+=helm.TransformVector(lower-rim)*(1-s.rise);
     }
    }
   }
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
    float center=EntryLine(s);
    float room=Mathf.Max(.095f,span*.5f-.224f);
    local.z=Mathf.Lerp(local.z,Mathf.Clamp(local.z,center-room,center+room),crossing);
    // Fold the door-side arm in until it has cleared the upholstered reveal.
    if(sign==side){
     float tuck=PhaseRide(.37f,.56f,t)*(1-PhaseRide(.7f,.85f,t));
     local.x-=side*.054f*tuck;
    }
    if(s!=null&&s.index>=2){
     // Keep the fingertips behind the headrest as the person turns.
     float backrest=PhaseRide(.565f,.70f,t);
     local.z=Mathf.Lerp(local.z,Mathf.Min(local.z,s.Z+.253f),backrest);
    }
    if(s!=null&&s.index==2&&design==4)
     local.z+=.102f*PhaseRide(.335f,.48f,t)*(1-PhaseRide(.514f,.636f,t));
    if(s!=null&&s.index==0){
     // Hold both wrists behind the lower rim until the torso has
     // turned. The final reach still ends at the original grip points.
     float wrap=PhaseRide(.37f,.51f,t)*(1-PhaseRide(.72f,.87f,t));
     var hub=transform.InverseTransformPoint(helm.position);
     local.z=Mathf.Lerp(local.z,Mathf.Min(local.z,hub.z-.204f),wrap);
     local.y-=.043f*wrap;
    }
    folded=transform.TransformPoint(local);
    if(latch){
     // Release the exterior pull before the rim sweeps past the wrist.
     // Blending straight through to the inner handle pierced the door skin.
     folded=Vector3.Lerp(folded,outer,PhaseRide(0,.061f,t)*(1-PhaseRide(.107f,.167f,t)));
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
    float grasp=sign==(s==null?-side:side)?PhaseRide(0,.061f,stage)*(1-PhaseRide(.107f,.167f,stage)):0;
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
   target.y=seat.y+.12f+lean*.24f+car.SillLift(car.RideStage(place));
   if(scout&&place.transfer<1)target.y+=.05f*Mathf.Sin(place.transfer*Mathf.PI);
   target.x-=side*(car.CushionInset*inside+.43f*lean);
   // The compact rear tub starts just behind the cushion. Carry the
   // clothed spine forward slightly rather than into the wheel housing.
   target.z+=.036f+.078f*inside*(scout&&place.index>=2?car.RearTub(place):0);
   hip.position=Vector3.Lerp(hip.position,h.TransformPoint(target),sit);
   // The short S3 glass slopes back to the crown. Bring the upper
   // back upright before the visor sweeps through the glass, while
   // retaining the planted hip and both hand targets.
   float recline=scout&&place.index<2&&car.LowWindshield&&look!=null?
    13*inside*(1-lean)*(1-rise):0;
   // S4 has the highest hub. Unwind the forward lean before the
   // helmet reaches the upper arc, retaining the hip and wrist goals.
   if(scout&&place.index==0&&car.RaisedDash&&look!=null&&look.helmet>0)
    recline+=7.5f*inside*(1-lean)*(1-rise);
   joints[2].rotation=Quaternion.AngleAxis((8+22*tuck-recline)*sit,h.right)*joints[2].rotation;
   float roll=car.CrewRoll();
   if(roll!=0)joints[2].rotation=Quaternion.AngleAxis(roll*sit,h.forward)*joints[2].rotation;
   if(lean>0)joints[2].rotation=Quaternion.AngleAxis(-side*44*lean,h.forward)*joints[2].rotation;
   float glance=Mathf.Sin(Time.time*1.21f+side*1.68f+(place==null?0:place.index));
   OrientHead(new Vector3(8*tuck+.84f*recline,side*16*tuck+glance*5,-side*3*tuck-glance)*sit);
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
    if(wheel&&s!=null&&!(sign==s.Side&&s.glass>0&&s.glass<1)){
     // The crew IK endpoint is the wrist; its glove continues beyond
     // the joint. Approach the rim from the driver side.
     // The bent left cuff hits the bottom spoke when the glove is
     // aimed parallel to the column. Bring the wrist back at the rim;
     // apply the same small clearance on right and left while steering.
     hand-=h.forward*(.064f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,.955f,s.enter))*(1-s.lean)*(1-s.rise));
    }
    if(inSeat&&!wheel){
     hand=Constrain(hand,.429f);
     var p=h.InverseTransformPoint(hand);
     p.x=side*Mathf.Clamp(p.x*side,.151f,car.OuterElbow-.037f);
     hand=h.TransformPoint(p);
    }
    var close=joints[leg-3].position+h.forward*.12f-h.up*.26f;
    // Hands stay on the rim or the lap. The inner elbows fold toward
    // their own seats instead of crossing the rear bench centreline.
    float fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,.86f,car.RideStage(s)));
    float lateral=s==null?sign*.18f-side*.12f:side*(sign==side?-.33f:.12f);
    var poleArm=Vector3.Lerp(body.right*sign*.13f+body.forward*.19f-h.up,h.right*lateral-h.up,fold);
    // On the upright scout wheel keep the elbow guard behind the lower
    // arc. Preserve the wrist target and both link lengths throughout.
    var pullBack=wheel&&s!=null?h.forward*(1.16f*fold*(1-s.lean)*(1-s.rise)):Vector3.zero;
    ReachMatch(leg-3,Vector3.Lerp(close,hand,Mathf.Clamp01(car.RideStage(s)*6)),poleArm-pullBack);
    // Solve again with an inward bend when the elbow or knee touches the door.
    if(inSeat){
     for(int joint=leg-3;joint<=leg;joint+=3){
      var mid=h.InverseTransformPoint(joints[joint+1].position);
      float limit=joint==leg||s==null?clearance:car.OuterElbow;
      float center=joint==leg||s==null?.048f:.118f;
      if(side*mid.x<=limit&&side*mid.x>=center)continue;
      var inward=side*(side*mid.x>limit?-1:1);
      var pole=(joint==leg?h.forward+h.up*.47f:-h.up)+h.right*(inward*.82f);
      ReachMatch(joint,joints[joint+2].position,joint==leg?pole:pole-pullBack);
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
    skin.BakeMesh(baked,true);
    var relative=frame.worldToLocalMatrix*body.localToWorldMatrix;
    foreach(var point in baked.vertices)bounds.Encapsulate(relative.MultiplyPoint3x4(point));
    Destroy(baked);
   }
   return bounds;
  }

 }
}
