using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // Run only after the ordinary lane planner and a complete backout
        // failed to move an NPC five metres. These samples choose inputs.
        // Drive is still the sole authority on impacts and accepted poses.
        struct Detour
        {
            internal float score,metres,angle;
            internal int gear;
            internal bool pivot,straight;
            internal Collider front;
            internal ValleyBicycle parked;
            internal BoxCollider flank;
        }
        Detour detour;
        Vector3 detourOrigin,detourFacing,detourAxis;
        float detourAt,detourUntil,detourRetry,detourReport;
        int detourTry,detourRam,detourClear;
        bool aligning;
        ValleyCharacterDemo detourDriver;
        static readonly bool traceDetours=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--fleet-trace")>=0;

        // All of this state is local to a delayed AI driver. A human
        // pilot, boarding animation, or moving vehicle never enters it.
        float pedestrianUntil,nextPedestrianReport,reseatAfter;
        int roadReseats;
        string roadRejection;
        float strokeError;
        Collider roadContact,stalledContact;

        // Like ResolveHull, retry a full broadphase buffer before
        // deciding. A scout and the parts of a nearby bicycle can fill
        // the first 32 slots by themselves. Saturation still fails closed.
        int RoadContacts(Vector3 at,Quaternion q,float step,float scale,out Collider[] contacts)
        {
            var centre=at+q*Vector3.up*(1.33f*scale+step*.5f);
            var half=new Vector3(.936f*scale,1.20f*scale-step*.5f,1.83f*scale);
            return ClearanceBox(centre,half,q,out contacts);
        }

        int ClearanceBox(Vector3 centre,Vector3 half,Quaternion q,out Collider[] contacts)
        {
            contacts=solids;
            int count=Physics.OverlapBoxNonAlloc(centre,half,contacts,q,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count<contacts.Length)return count;
            crowdedHull??=new Collider[96];
            contacts=crowdedHull;
            return Physics.OverlapBoxNonAlloc(centre,half,contacts,q,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        void PedestrianInside(Collider obstacle,float scale)
        {
            if(obstacle is not CapsuleCollider capsule||Mathf.Abs(Speed)>.85f)return;
            var actor=capsule.GetComponentInParent<ValleyCharacterDemo>();
            if(!actor||actor.Fallen||actor.Health<=0)return;
            var near=Quaternion.Inverse(transform.rotation)*
                (capsule.transform.TransformPoint(capsule.center)-transform.position);
            // A player or pedestrian touching the outside of the safety
            // envelope must still permit movement away from that face.
            if(Mathf.Abs(near.x)>=.936f*scale||Mathf.Abs(near.z)>=1.83f*scale)return;
            var pilot=Scout?places[0].actor:npc;
            if(!pilot||pilot==actor||!DrivesMatchVehicle(pilot))return;
            pedestrianUntil=Time.time+.23f;
            reverseUntil=backClear=rockUntil=0;stuck=0;
            if(detour.gear!=0){ReportReleaseEnd("yield");detour=default;detourRetry=pedestrianUntil;}
            if(traceDetours&&Time.time>=nextPedestrianReport){
                nextPedestrianReport=Time.time+4;
                FieldFrameReport.Trace($"DRIVE-YIELD t={Time.time:F2} slot={pilot.MatchSlot+1} pedestrian={actor.MatchSlot+1} at={transform.position:F2} offset={near:F2} scale={scale:F2}");
            }
        }

        // The last accepted axle attitude can have a tyre just above the
        // step threshold on an uneven shoulder. A retry at zero velocity
        // then fails before Drive gets to update the suspension. Recover
        // only the resting height and pitch/roll, never X/Z or steering.
        bool SettleRoad(float dt,float step,float scale,ref Vector3 at,ref Quaternion rotation)
        {
            if(Time.time<reseatAfter||Time.time<pedestrianUntil||!detourDriver||detourTry<1||
               flight>=0||Repairing||Leaving||Hull<=25||liftOver>.002f||Mathf.Abs(Speed)>.85f)return false;
            reseatAfter=Time.time+.16f;
            var pos=transform.position;
            if(Afloat(pos)||FlightSurface(pos,out _)||!owner.world.Map.Walkable(pos))return false;
            var before=transform.rotation;
            float mean=0,peak=-1;
            int outliers=0;
            var tilt=Vector3.zero;
            bool FloorAt(Vector3 probe,out Vector3 ground)=>
                DriveSurface(probe,out ground)&&(amphibious||
                    !owner.world.Map.RiverAbove(ground+Vector3.up*(ValleyWeather.Storm?.055f:.55f)));
            for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2){
                var probe=pos+before*new Vector3(.806f*side,0,1.38f*end)*scale;
                if(!FloorAt(probe,out var ground))return false;
                float offset=ground.y-probe.y;
                float error=Mathf.Max(offset-step,-offset-step-.41f);
                if(error>0)outliers++;
                peak=Mathf.Max(peak,error);
                mean+=ground.y*.25f;
                tilt+=new Vector3(-side*ground.y/3.224f,0,-end*ground.y/5.52f)/scale;
            }
            strokeError=peak;
            // Never use the suspension to climb a new step or bridge a gap.
            if(peak<-.022f||peak>.16f||outliers>2||tilt.sqrMagnitude>.48f)return false;
            var level=Quaternion.Euler(0,before.eulerAngles.y,0);
            var target=level*Quaternion.FromToRotation(Vector3.up,(Vector3.up+tilt).normalized);
            var q=Quaternion.RotateTowards(before,target,Mathf.Min(1.05f,dt*26));
            float lo=float.NegativeInfinity,hi=float.PositiveInfinity;
            for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2){
                var corner=q*new Vector3(.806f*side,0,1.38f*end)*scale;
                if(!FloorAt(pos+corner,out var floor))return false;
                lo=Mathf.Max(lo,floor.y-corner.y-step);
                hi=Mathf.Min(hi,floor.y-corner.y+step+.41f);
            }
            if(lo>hi)return false;
            float pad=Mathf.Min(.042f,(hi-lo)*.4f);
            var next=pos;
            next.y=Mathf.MoveTowards(pos.y,Mathf.Clamp(mean,lo+pad,hi-pad),Mathf.Min(.043f,dt*1.48f));
            if(Mathf.Max(lo-next.y,next.y-hi)>=peak-.0001f)return false;
            for(int k=1;k<=2;k++){
                var p=Vector3.Lerp(pos,next,k*.5f);
                var r=Quaternion.Slerp(before,q,k*.5f);
                if(!ClearVehicleEnvelope(p,r,scale)||!amphibious&&
                   owner.world.Map.RiverAbove(p+Vector3.up*(ValleyWeather.Storm?.055f:.65f)))return false;
                int n=RoadContacts(p,r,step,scale,out var contacts);
                if(n==contacts.Length)return false;
                for(int i=0;i<n;i++)if(!Self(contacts[i]))return false;
            }
            roadReseats++;
            reseatAfter=Time.time;
            at=next;rotation=q;Speed=Steer=0;
            return true;
        }

        float missedUntil;
        int missedGear,nearRefusals,cyclePushes;
        Vector3 missedAt;
        float contactTime,cycleAfter;
        ValleyBicycle lastCycle;
        Vector3 firstCycle;
        int pushesOnCycle;

        // A parked bicycle can settle into a safety box after the car
        // stopped. Transfer a small impulse only on measured, persistent
        // contact. The failed Drive step stays failed. No vehicle, actor
        // or bike transform is changed here and the next frame repeats
        // the full bumper, floor, pedestrian and body checks.
        void TransferCycleContact(Collider contact,float step,float scale,float throttle)
        {
            if(Time.time<cycleAfter||Time.time<pedestrianUntil||Mathf.Abs(throttle)<.04f||
               Mathf.Abs(Speed)>.85f||flight>=0||liftOver>.002f||Leaving||Human||Repairing||Hull<=25||
               !MatchDriverReady||!DrivesMatchVehicle(detourDriver)||stuck<.13f)return;
            cycleAfter=Time.time+.24f;
            var bike=contact.GetComponentInParent<ValleyBicycle>();
            if(!bike||bike.Occupied||bike.Claim||bike.Owner is ValleyPlayer||bike.Dismounting)return;
            var body=bike.Body;
            if(!body||body.isKinematic||!body.detectCollisions||body.constraints!=RigidbodyConstraints.None||
               body.linearVelocity.sqrMagnitude>.16f||body.angularVelocity.sqrMagnitude>1.56f)return;
            var p=transform.position;
            var q=transform.rotation;
            if(Afloat(p))return;
            int count=RoadContacts(p,q,step,scale,out var touching);
            if(count==touching.Length)return;
            bool actual=false;
            for(int i=0;i<count;i++){
                var c=touching[i];
                if(Self(c)||Released(c))continue;
                if(!c.transform.IsChildOf(bike.transform))return;
                if(c==contact)actual=true;
            }
            if(!actual)return;
            var centre=bike.FrameCentre;
            if(lastCycle!=bike){
                lastCycle=bike;firstCycle=centre;pushesOnCycle=0;
            }
            if(pushesOnCycle>=5||(centre-firstCycle).sqrMagnitude>.36f)return;
            // Work outwards through the nearest side or end. A bicycle
            // underneath the central floor needs a different exit.
            var local=Quaternion.Inverse(q)*(centre-p);
            float dx=Mathf.Abs(local.x)-.936f*scale,dz=Mathf.Abs(local.z)-1.83f*scale;
            if(Mathf.Max(dx,dz)<-.22f||Mathf.Max(dx,dz)>.66f)return;
            var axis=dx>dz?Vector3.right*Mathf.Sign(local.x):Vector3.forward*Mathf.Sign(local.z);
            var away=Vector3.ProjectOnPlane(q*axis,Vector3.up).normalized;
            if(away.sqrMagnitude<.99f)return;
            // Guard the receiving space separately. No push at a ledge,
            // into water or a nearby pedestrian, fixture or parked car.
            var goal=centre+away*.42f;
            if(!owner.world.Map.Walkable(goal)||FlightSurface(goal,out _)||
               !DriveSurface(goal,out var floor,out var bed)||!bed.collider||
               bed.collider.transform.IsChildOf(bike.transform)||bed.normal.y<.94f||
               Mathf.Abs(floor.y-bike.transform.position.y)>.24f||
               owner.world.Map.RiverAbove(floor+Vector3.up*.055f))return;
            count=ClearanceBox(floor+Vector3.up*.78f,new Vector3(.69f,.66f,.66f),Quaternion.LookRotation(away),out touching);
            if(count==touching.Length)return;
            for(int i=0;i<count;i++){
                var c=touching[i];
                if(!Self(c)&&!c.transform.IsChildOf(bike.transform))return;
            }
            float impulse=body.mass*Mathf.Clamp(.56f-Vector3.Dot(body.linearVelocity,away),0,.62f);
            body.AddForce(away*impulse,ForceMode.Impulse);
            pushesOnCycle++;cyclePushes++;
            if(traceDetours)FieldFrameReport.Trace($"DRIVE-CYCLE t={Time.time:F2} slot={detourDriver.MatchSlot+1} at={p:F2} bike={centre:F2} away={away:F2} impulse={impulse:F2} pushes={pushesOnCycle} moved={Vector3.Distance(centre,firstCycle):F2}");
        }

        // When even the first few centimetres of every arc are blocked,
        // test one straight withdrawal. A wall never gets an overlap waiver.
        // A parked cycle is eligible only if it already touches the trailing
        // end and the entire translation can only reduce that intersection.
        static readonly bool noRoadRelease=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--no-road-release")>=0;
        BoxCollider[] releaseBoxes;
        string releaseStatus;
        float releaseLimit,releaseEdge;
        int releaseSteps,releaseRejects,releaseFrame=-1;
        string releaseBlock;
        bool ReleaseStop(string reason){
            releaseStatus=reason;
            if(detour.straight){releaseRejects++;releaseBlock=reason;}
            return false;
        }
        void ReportReleaseEnd(string result)
        {
            if(!traceDetours||!detour.straight||!detourDriver)return;
            var p=transform.position;
            if(result=="complete"){
                int count=RoadContacts(p,transform.rotation,tracks?.69f:.235f,SizeFactor,out var hits);
                bool clear=count<hits.Length;
                for(int i=0;i<count;i++)if(!Self(hits[i])){clear=false;break;}
                result=clear?"clear":"contact";
            }
            float moved=Vector3.ProjectOnPlane(p-detourOrigin,Vector3.up).magnitude;
            FieldFrameReport.Trace($"DRIVE-AXIAL t={Time.time:F2} slot={detourDriver.MatchSlot+1} try={detourTry} event=end mode={(detour.flank?"wall":"cycle")} at={p:F2} gear={detour.gear} status={result} moved={moved:F3} steps={releaseSteps} refused={releaseRejects} last={releaseBlock??"-"}");
        }
        static Vector3 AxialAbs(Vector3 v)=>new(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z));
        static bool StationaryCycle(ValleyBicycle bike){
            if(!bike||bike.Occupied||bike.Claim||bike.Dismounting||bike.Owner is ValleyPlayer)return false;
            var body=bike.Body;
            return body&&!body.isKinematic&&body.detectCollisions&&body.constraints==RigidbodyConstraints.None&&
                body.linearVelocity.sqrMagnitude<=.16f&&body.angularVelocity.sqrMagnitude<=1.56f;
        }
        bool AxialSweep(Detour path,float distance,float scale,bool preview)
        {
            if(!detourDriver||!DrivesMatchVehicle(detourDriver)||Human||Leaving||Repairing||Hull<=25||
               flight>=0||Flooded||Time.time<pedestrianUntil||liftOver>.002f||distance<=0)
                return ReleaseStop("driver");
            var bike=path.parked;
            var p=transform.position;
            var q=transform.rotation;
            var inv=Quaternion.Inverse(q);
            int sign=path.gear;
            var axis=q*Vector3.forward*sign;
            if(Afloat(p)||FlightSurface(p,out _))return ReleaseStop("terrain");
            if(bike){
                if(!StationaryCycle(bike))return ReleaseStop("claimed");
                var local=inv*(bike.FrameCentre-p);
                if(-sign*local.z<=.08f||Mathf.Max(Mathf.Abs(local.x)-.936f*scale,Mathf.Abs(local.z)-1.83f*scale)<0)
                    return ReleaseStop("inside");
            }else{
                var wall=path.flank;
                if(!wall||!wall.enabled||!wall.gameObject.activeInHierarchy)return ReleaseStop("gone");
                var point=p+Vector3.up*(1.3f*scale);
                var normal=Vector3.ProjectOnPlane(point-wall.ClosestPoint(point),Vector3.up).normalized;
                float apart=Vector3.Dot(axis,normal);
                if(apart<.004f||apart>.32f)return ReleaseStop("angle");
            }

            // Include the full road box, the bumper sweep and every installed
            // chassis box. For a longitudinal slide the leading slab must be
            // empty. A trailing object can touch a box only on the far side of
            // its centre. For a rotated box insist it lies beyond the far face.
            float width=.936f*scale,reach=Mathf.Max(1.83f,BumperReach)*scale;
            float bottom=.32f*scale,top=2.53f*scale,limit=0;
            releaseBoxes??=GetComponentsInChildren<BoxCollider>(true);
            foreach(var box in releaseBoxes){
                if(!box||!box.enabled||!box.gameObject.activeInHierarchy)continue;
                var node=box.transform;
                var centre=inv*(node.TransformPoint(box.center)-p);
                var r=inv*node.rotation;
                var h=Vector3.Scale(AxialAbs(node.lossyScale),box.size)*.5f;
                var x=AxialAbs(r*Vector3.right);var y=AxialAbs(r*Vector3.up);var z=AxialAbs(r*Vector3.forward);
                var extent=x*h.x+y*h.y+z*h.z;
                width=Mathf.Max(width,Mathf.Abs(centre.x)+extent.x);
                reach=Mathf.Max(reach,Mathf.Abs(centre.z)+extent.z);
                bottom=Mathf.Min(bottom,centre.y-extent.y);
                top=Mathf.Max(top,centre.y+extent.y);
                bool aligned=x.z<.00001f&&y.z<.00001f;
                limit=Mathf.Max(limit,-sign*centre.z+(aligned?0:extent.z));
            }
            var delta=axis*distance;
            var centreLine=p+q*Vector3.up*((top+bottom)*.5f)+delta*.5f;
            var half=new Vector3(width,(top-bottom)*.5f,reach+distance*.5f);
            int n=ClearanceBox(centreLine,half,q,out var hits);
            if(n==hits.Length)return ReleaseStop("full");
            releaseLimit=limit;releaseEdge=reach;
            for(int i=0;i<n;i++){
                var c=hits[i];
                if(Self(c))continue;
                if(!bike||!c.transform.IsChildOf(bike.transform))return ReleaseStop("occupied");
                var b=c.bounds;
                float near=-Vector3.Dot(axis,b.center-p)-Vector3.Dot(AxialAbs(axis),b.extents);
                releaseEdge=Mathf.Min(releaseEdge,near);
                if(near<=limit+.006f)return ReleaseStop("crossing");
                // DriveDetour normally hands control back at 88 percent.
                if(preview&&near+distance*.88f<reach+.025f)return ReleaseStop("short");
            }
            int count=preview?Mathf.CeilToInt(distance/.16f):2;
            float step=tracks?.69f:.235f;
            for(int i=1;i<=count;i++){
                var point=p+delta*((float)i/count);
                if(!owner.world.Map.Walkable(point)||FlightSurface(point,out _)||Afloat(point)||
                   !ClearVehicleEnvelope(point,q,scale)||owner.world.Map.RiverAbove(point+Vector3.up*.65f))
                    return ReleaseStop("route");
                float mean=0;
                for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2){
                    var probe=point+q*new Vector3(.806f*side,0,1.38f*end)*scale;
                    if(!DriveSurface(probe,out var floor,out var bed)||!bed.collider||bed.rigidbody||
                       bed.normal.y<.82f||floor.y-probe.y>step||probe.y-floor.y>step+.41f||
                       owner.world.Map.RiverAbove(floor+Vector3.up*(ValleyWeather.Storm?.055f:.55f)))
                        return ReleaseStop("pads");
                    mean+=floor.y*.25f;
                }
                if(Mathf.Abs(point.y-mean)>.055f)return ReleaseStop("ride");
            }
            releaseStatus=preview?"ready":"step";
            return true;
        }
        bool PlanStraight(Collider blocker,out Detour path)
        {
            path=default;
            if(noRoadRelease||liftOver>.002f||flight>=0)return false;
            float scale=SizeFactor;
            var p=transform.position;
            var q=transform.rotation;
            int n=RoadContacts(p,q,tracks?.69f:.235f,scale,out var hits);
            if(n==hits.Length)return false;
            ValleyBicycle bike=null;
            for(int i=0;i<n;i++){
                var hit=hits[i];
                if(Self(hit))continue;
                var ownerBike=hit.GetComponentInParent<ValleyBicycle>();
                if(!ownerBike||bike&&ownerBike!=bike)return false;
                bike=ownerBike;
            }
            // The first few millimetres of steering and suspension travel
            // can snag a cable even when the resting box just clears it.
            // A witness chooses a gear only. AxialSweep retests every hit.
            if(!bike&&stalledContact&&stalledContact.enabled&&
               stalledContact.bounds.SqrDistance(p)<3.24f)
                bike=stalledContact.GetComponentInParent<ValleyBicycle>();
            if(bike){
                if(!StationaryCycle(bike))return false;
                path.parked=bike;
                path.gear=Vector3.Dot(bike.FrameCentre-p,transform.forward)>0?-1:1;
            }else{
                // Only a fixed long building wall, never a gate, a prop
                // or a vehicle. Choose the gear pointing away from its face.
                if(blocker is not BoxCollider wall||wall.attachedRigidbody||
                   !wall.GetComponentInParent<ValleyQuarter>()||wall.bounds.size.y<2.5f||
                   Mathf.Max(wall.bounds.size.x,wall.bounds.size.z)<3||CanOpenLane(wall))return false;
                var point=p+Vector3.up*(1.3f*scale);
                var normal=Vector3.ProjectOnPlane(point-wall.ClosestPoint(point),Vector3.up);
                path.flank=wall;
                path.gear=Vector3.Dot(normal,transform.forward)>0?1:-1;
            }
            path.straight=true;
            path.front=blocker;
            releaseSteps=releaseRejects=0;releaseBlock=null;
            releaseLimit=releaseEdge=0;
            path.metres=1.12f;
            bool clear=AxialSweep(path,path.metres,scale,true);
            if(!clear&&(releaseStatus is "occupied" or "route" or "pads" or "ride")){
                path.metres=.54f;
                clear=AxialSweep(path,path.metres,scale,true);
            }
            if(traceDetours){
                FieldFrameReport.Trace($"DRIVE-AXIAL t={Time.time:F2} slot={detourDriver.MatchSlot+1} try={detourTry} event=plan mode={(bike?"cycle":"wall")} at={p:F2} gear={path.gear} metres={path.metres:F2} status={releaseStatus} trailing={releaseEdge:F3} limit={releaseLimit:F3}");
            }
            return clear;
        }

        string RoadWitness()
        {
            if(!roadContact)return "owner=-";
            var other=roadContact.GetComponentInParent<ValleyHouseArmor>();
            var bike=roadContact.GetComponentInParent<ValleyBicycle>();
            var actor=roadContact.GetComponentInParent<ValleyCharacterDemo>();
            string key=other?"car"+(other.npc?other.npc.MatchSlot+1:0):
                       bike?(bike.Occupied?"ridden":bike.Claim?"reserved":"cycle"):
                       actor?"foot"+(actor.MatchSlot+1):"scene";
            var parent=roadContact.transform.parent;
            string part=parent?parent.name.Replace(' ','_'):"-";
            float gap=other?RoadGap(other.transform.position-transform.position,transform.rotation,
                other.transform.rotation,SizeFactor,other.SizeFactor,other):-1;
            return $"owner={key} part={part} shape={roadContact.GetType().Name} centre={roadContact.bounds.center:F2} age={Time.time-contactTime:F2} tiltGap={gap:F3}";
        }

        void CancelDetour()
        {
            ReportReleaseEnd("cancel");
            detour=default;releaseFrame=-1;
            detourUntil=detourRetry=0;
            detourTry=0;
            detourDriver=null;
            missedUntil=0;roadReseats=0;strokeError=0;
            roadRejection=null;roadContact=stalledContact=null;
            nearRefusals=cyclePushes=pushesOnCycle=0;
            lastCycle=null;releaseStatus=null;releaseSteps=0;
        }

        // Natural matches do not start the campaign event buffer. Keep
        // optional delayed-vehicle samples in the ordinary player log.
        void ReportDetour(ValleyCharacterDemo driver,string phase,int drops=0,int solid=0,int wet=0,Collider hit=null)
        {
            if(!traceDetours||!driver)return;
            bool done=phase=="free"||phase=="partial"||phase=="retry";
            if(Time.time<detourReport&&(!done||phase=="retry"&&detourTry>2))return;
            detourReport=Time.time+3;
            var pos=transform.position;
            var body=hit?hit:detour.front;
            bool breakable=body&&ValleyMapInteractions.Breachable(body,owner.world);
            FieldFrameReport.Trace($"DRIVE-ROUTE t={Time.time:F2} slot={driver.MatchSlot+1} kind={(Scout?"S":tracks?"T":"W")} state={phase} hp={Hull:F1} tries={detourTry} at={pos:F2} yaw={transform.eulerAngles.y:F1} gear={detour.gear} turn={detour.angle:F0} pivot={detour.pivot} budget={detour.metres:F2} moved={Vector3.Distance(pos,detourOrigin):F2} ground={drops} solid={solid} wet={wet} obstacle={(body?body.name:"-")} breakable={breakable} rams={detourRam} disabled={detourClear} live={(roadContact?roadContact.name:"-")} reject={roadRejection??"-"} strokeMm={strokeError*1000:F1} reseated={roadReseats} nearRefused={nearRefusals} cyclePushes={cyclePushes} {RoadWitness()} axial={releaseStatus??"-"} axialSteps={releaseSteps}");
        }

        // Score an arc with the real wheelbase, body depth and ride height.
        // A narrow opening on a single ray is not sufficient support.
        bool TestRoadPose(ref Vector3 point,ref Quaternion heading,bool push,
                          ref int drops,ref int solidsHit,ref int wet,ref Collider blocker,out Collider breakable,float settle=1)
        {
            breakable=null;
            float scale=SizeFactor,step=tracks?.69f:.235f;
            if(!owner.world.Map.Walkable(point)||FlightSurface(point,out _)){drops++;return false;}
            float level=0;
            var tilt=Vector3.zero;
            for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2){
                var patch=point+heading*new Vector3(.806f*side,0,1.38f*end)*scale;
                if(!DriveSurface(patch,out var floor)||floor.y-patch.y>step||patch.y-floor.y>step+.41f){
                    drops++;return false;
                }
                if(!amphibious&&owner.world.Map.RiverAbove(floor+Vector3.up*(ValleyWeather.Storm?.055f:.55f))){
                    wet++;return false;
                }
                level+=floor.y*.25f;
                tilt+=new Vector3(-side*floor.y/3.224f,0,-end*floor.y/5.52f)/scale;
            }
            point.y=level;
            var flat=Quaternion.Euler(0,heading.eulerAngles.y,0);
            var target=flat*Quaternion.FromToRotation(Vector3.up,(Vector3.up+tilt).normalized);
            heading=settle>=1?target:Quaternion.Slerp(heading,target,settle);
            if(!ClearVehicleEnvelope(point,heading,scale)){solidsHit++;return false;}
            int count=RoadContacts(point,heading,step,scale,out var contacts);
            if(count==contacts.Length){solidsHit++;return false;}
            for(int i=0;i<count;i++){
                var body=contacts[i];
                if(Self(body)||StairContact(body,point)||body.name=="Loose fragment"||
                    ValleyFallen.Live>0&&body.TryGetComponent<ValleyFallen>(out _))continue;
                blocker=body;
                // A push can only approach a reachable destructible surface
                // from the front. No damage is dealt by this prediction.
                var axis=heading*Vector3.forward;
                if(push&&
                   Vector3.Dot(body.bounds.ClosestPoint(point+axis*(1.82f*scale))-point,axis)>.65f*scale&&
                   CanOpenLane(body)&&
                   (body!=lastRam||Time.time>ramAgain+1.25f||(lastRamPoint-point).sqrMagnitude>4)){
                    // The live bumper resolves several separate rails in
                    // nearest-first order. Prediction deals no damage.
                    if(!breakable)breakable=body;
                    continue;
                }
                solidsHit++;return false;
            }
            return true;
        }

        Detour FindDetour(Vector3 goal,out int drops,out int solidsHit,out int wet,out Collider blockedBy)
        {
            drops=solidsHit=wet=0;
            blockedBy=null;
            var best=new Detour{score=float.NegativeInfinity};
            var origin=transform.position;
            var initial=transform.rotation;
            var forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
            var aim=Vector3.ProjectOnPlane(goal-origin,Vector3.up).normalized;
            float desired=Vector3.SignedAngle(forward,aim,Vector3.up);
            // Wheels trace a curve in both gears. A track can also centre
            // itself before advancing. Check the intermediate sweep, too.
            for(int pick=0;pick<(tracks?16:10);pick++){
                bool pivot=pick>=10;
                int gear=pick>=5&&!pivot?-1:1;
                int lane=pivot?0:pick%5-2;
                int sign=(pick&1)==0?1:-1;
                float yawStep=lane*(tracks?4.8f:6f);
                float yaw=pivot?sign*(42+(pick-10)/2*42):0;
                int steps=Mathf.RoundToInt(Mathf.Abs(yaw)/14);
                var heading=initial;
                var point=origin;
                bool clear=true;
                for(int i=1;i<=steps;i++){
                    // A 14-degree pivot can skip the corner of a bumper.
                    if(i==1){
                        heading=Quaternion.AngleAxis(3*sign,Vector3.up)*heading;
                        if(!TestRoadPose(ref point,ref heading,false,ref drops,ref solidsHit,ref wet,ref blockedBy,out _,.65f)){
                            nearRefusals++;clear=false;break;
                        }
                    }
                    heading=Quaternion.AngleAxis((i==1?11:14)*sign,Vector3.up)*heading;
                    if(!TestRoadPose(ref point,ref heading,false,ref drops,ref solidsHit,ref wet,ref blockedBy,out _)){
                        clear=false;break;
                    }
                }
                if(!clear)continue;
                int length=gear>0?7:8;
                for(int i=1;i<=length;i++){
                    float change=!pivot&&i<=5?yawStep:0;
                    yaw+=change;
                    Collider obstacle=null;
                    // Check the first 45 mm and first half segment. Wheel
                    // lock builds over the first 0.2 s in Drive. A turn
                    // already at full lock 42 cm away is not an entrance.
                    // Keep the same total distance and heading per arc.
                    for(int sub=i==1?0:2;sub<3;sub++){
                        float arc=i>1?1:sub==0?.04f:sub==1?.34f:.62f;
                        float travelStep=i>1?.42f:sub==0?.045f:sub==1?.165f:.21f;
                        heading=Quaternion.AngleAxis(change*arc,Vector3.up)*heading;
                        point+=heading*Vector3.forward*(gear*travelStep);
                        if(!TestRoadPose(ref point,ref heading,gear>0,ref drops,ref solidsHit,ref wet,
                                         ref blockedBy,out var stop,sub==0?.65f:sub==1?.82f:1)){
                            if(sub<2)nearRefusals++;
                            clear=false;break;
                        }
                        if(stop&&!obstacle)obstacle=stop;
                    }
                    if(!clear)break;
                    float distance=i*.42f;
                    if(i<3&&!obstacle)continue;
                    var travel=Vector3.ProjectOnPlane(point-origin,Vector3.up);
                    float score=distance*2.4f+Vector3.Dot(travel,aim)*.48f-
                        Mathf.Abs(Mathf.DeltaAngle(yaw,desired))*.022f;
                    if(gear<0)score-=.42f;
                    // A clear pose at 42 cm may still have no way into it.
                    // Prefer the other gear after a zero-distance attempt.
                    if(Time.time<missedUntil&&gear==missedGear&&(origin-missedAt).sqrMagnitude<.64f)
                        score-=4.7f;
                    if(obstacle)score-=1.72f;
                    if(pivot)score-=.32f;
                    // Once stuck, straight approaches with no change in
                    // heading should lose a close tie to a usable side arc.
                    if(lane==0&&!pivot&&gear>0)score-=1.63f;
                    if(detourTry>1){
                        float facing=Vector3.Dot(detourAxis,travel.normalized);
                        score-=2.1f*Mathf.InverseLerp(.78f,1,facing);
                    }
                    if(score>best.score){
                        best=new Detour{score=score,metres=distance,angle=yaw,gear=gear,pivot=pivot,front=obstacle};
                    }
                    if(obstacle)break;
                }
            }
            return best;
        }

        static int detourFrame=-1;
        float reconsiderUntil;
        Vector3 rejectedLane;

        bool DriveDetour(ValleyCharacterDemo driver,Vector3 goal,ref float gas,ref float wheel,ref bool boost)
        {
            if(Time.time<pedestrianUntil){gas=wheel=0;boost=false;return true;}
            if(!driver||failedTurns<2||flight>=0||!MatchDriverReady||Leaving||Flooded||
                Repairing||Hull<=25||Afloat(transform.position)||gas==0||
                !DrivesMatchVehicle(driver)||Vector3.ProjectOnPlane(goal-transform.position,Vector3.up).sqrMagnitude<25)
                return false;
            if(driver!=detourDriver){
                CancelDetour();
                detourDriver=driver;
                detourRam=detourClear=0;
                detourReport=0;
            }
            var at=transform.position;
            var forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
            if(detour.gear!=0){
                float progress=Vector3.ProjectOnPlane(at-detourOrigin,Vector3.up).magnitude;
                bool complete=progress>=detour.metres*.88f;
                if(complete||Time.time>=detourUntil||Time.time-detourAt>.45f&&stuck>.28f){
                    if(progress>.65f||detour.straight&&detour.parked&&progress>.28f){
                        // Remember the rejected lane for the subsequent
                        // normal scan, especially when reverse just ended.
                        rejectedLane=detour.straight&&detour.parked?detour.parked.FrameCentre:detourOrigin;
                        reconsiderUntil=Time.time+4.5f;
                    }
                    if(!complete&&progress<.095f){
                        missedAt=at;missedGear=detour.gear;missedUntil=Time.time+2.57f;
                    }
                    ReportReleaseEnd(complete?"complete":"retry");
                    ReportDetour(driver,complete?"partial":"retry");
                    if(detour.gear<0&&reverseUntil<=detourUntil+.001f){
                        reverseUntil=backClear=0;
                        if(gas<0)gas=wheel=0;
                    }
                    detour=default;
                    scanAt=0;
                    detourRetry=Time.time+(complete?.76f:.37f);
                    return false;
                }
            }else{
                if(Time.time<detourRetry||Mathf.Abs(Speed)>.82f||detourFrame==Time.frameCount)return false;
                detourFrame=Time.frameCount;
                detourAt=Time.time;
                detourOrigin=at;
                detourTry++;
                int beforeNear=nearRefusals;
                detour=FindDetour(goal,out int drops,out int solid,out int wet,out var blocker);
                // An arc can clear at 45 mm while Drive stalls at its first
                // millimetre. Once that actually happens, retrying that arc
                // indefinitely is worse than a verified straight separation.
                bool missed=Time.time<missedUntil&&(at-missedAt).sqrMagnitude<.04f;
                if((detour.gear==0||missed)&&solid>=8&&nearRefusals-beforeNear>=8&&
                    PlanStraight(blocker,out var straight))detour=straight;
                if(detour.gear==0){
                    detourRetry=Time.time+1.62f;
                    ReportDetour(driver,"closed",drops,solid,wet,blocker);
                    return false;
                }
                detourFacing=Quaternion.AngleAxis(detour.angle,Vector3.up)*forward;
                detourAxis=(Quaternion.AngleAxis(detour.angle*(detour.pivot?1:.64f),Vector3.up)*forward)*detour.gear;
                aligning=detour.pivot;
                detourUntil=Time.time+1.44f+detour.metres*.61f+(aligning?Mathf.Abs(detour.angle)/65:0);
                rockUntil=0;
                reverseUntil=backClear=0;
                if(detour.gear<0){
                    backStart=at;backAxis=forward;backClear=detour.metres;
                    reverseUntil=detourUntil;rearJammed=false;
                }
                ReportDetour(driver,"plan",drops,solid,wet,detour.front?detour.front:blocker);
            }
            boost=false;
            float turn=Vector3.SignedAngle(forward,detourFacing,Vector3.up);
            if(aligning&&Mathf.Abs(turn)<5)aligning=false;
            if(aligning){
                gas=0;wheel=Mathf.Clamp(turn/13,-1,1);
            }else{
                // A wheel steers in the opposite direction when backing.
                // All movement, including the final metre of a push, goes
                // through the same Drive sweeps and speed limits as before.
                wheel=Mathf.Clamp(turn/19,-1,1)*(tracks?1:detour.gear);
                if(detour.straight){wheel=0;releaseFrame=Time.frameCount;}
                gas=detour.gear<0?(tracks?-.56f:Scout?-.25f:-.43f):
                    tracks?.36f:Scout?.142f:.224f;
                if(gas>0)YieldToTraffic(at,forward,ref gas,ref wheel,ref boost);
            }
            return true;
        }
    }
}
