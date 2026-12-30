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
            internal bool pivot;
            internal Collider front;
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
        Collider roadContact;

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
            if(detour.gear!=0){detour=default;detourRetry=pedestrianUntil;}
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
            var half=new Vector3(.936f*scale,1.20f*scale-step*.5f,1.83f*scale);
            for(int k=1;k<=2;k++){
                var p=Vector3.Lerp(pos,next,k*.5f);
                var r=Quaternion.Slerp(before,q,k*.5f);
                if(!ClearVehicleEnvelope(p,r,scale)||!amphibious&&
                   owner.world.Map.RiverAbove(p+Vector3.up*(ValleyWeather.Storm?.055f:.65f)))return false;
                int n=Physics.OverlapBoxNonAlloc(p+r*Vector3.up*(1.33f*scale+step*.5f),half,solids,r,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(n==solids.Length)return false;
                for(int i=0;i<n;i++)if(!Self(solids[i]))return false;
            }
            roadReseats++;
            reseatAfter=Time.time;
            at=next;rotation=q;Speed=Steer=0;
            return true;
        }

        float missedUntil;
        int missedGear;
        Vector3 missedAt;

        void CancelDetour()
        {
            detour=default;
            detourUntil=detourRetry=0;
            detourTry=0;
            detourDriver=null;
            missedUntil=0;roadReseats=0;strokeError=0;
            roadRejection=null;roadContact=null;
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
            FieldFrameReport.Trace($"DRIVE-ROUTE t={Time.time:F2} slot={driver.MatchSlot+1} kind={(Scout?"S":tracks?"T":"W")} state={phase} hp={Hull:F1} tries={detourTry} at={pos:F2} yaw={transform.eulerAngles.y:F1} gear={detour.gear} turn={detour.angle:F0} pivot={detour.pivot} budget={detour.metres:F2} moved={Vector3.Distance(pos,detourOrigin):F2} ground={drops} solid={solid} wet={wet} obstacle={(body?body.name:"-")} breakable={breakable} rams={detourRam} disabled={detourClear} live={(roadContact?roadContact.name:"-")} reject={roadRejection??"-"} strokeMm={strokeError*1000:F1} reseated={roadReseats}");
        }

        // Score an arc with the real wheelbase, body depth and ride height.
        // A narrow opening on a single ray is not sufficient support.
        bool TestRoadPose(ref Vector3 point,ref Quaternion heading,bool push,
                          ref int drops,ref int solidsHit,ref int wet,ref Collider blocker,out Collider breakable)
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
            heading=flat*Quaternion.FromToRotation(Vector3.up,(Vector3.up+tilt).normalized);
            if(!ClearVehicleEnvelope(point,heading,scale)){solidsHit++;return false;}
            int count=Physics.OverlapBoxNonAlloc(point+heading*Vector3.up*(1.33f*scale+step*.5f),
                new Vector3(.936f*scale,1.20f*scale-step*.5f,1.83f*scale),solids,heading,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==solids.Length){solidsHit++;return false;}
            for(int i=0;i<count;i++){
                var body=solids[i];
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
                    heading=Quaternion.AngleAxis(14*sign,Vector3.up)*heading;
                    if(!TestRoadPose(ref point,ref heading,false,ref drops,ref solidsHit,ref wet,ref blockedBy,out _)){
                        clear=false;break;
                    }
                }
                if(!clear)continue;
                int length=gear>0?7:8;
                for(int i=1;i<=length;i++){
                    float change=!pivot&&i<=5?yawStep:0;
                    yaw+=change;
                    heading=Quaternion.AngleAxis(change,Vector3.up)*heading;
                    point+=heading*Vector3.forward*(gear*.42f);
                    if(!TestRoadPose(ref point,ref heading,gear>0,ref drops,ref solidsHit,ref wet,ref blockedBy,out var obstacle))break;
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
                    if(progress>.65f){
                        // Remember the rejected lane for the subsequent
                        // normal scan, especially when reverse just ended.
                        rejectedLane=detourOrigin;
                        reconsiderUntil=Time.time+4.5f;
                    }
                    if(!complete&&progress<.095f){
                        missedAt=at;missedGear=detour.gear;missedUntil=Time.time+2.57f;
                    }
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
                detour=FindDetour(goal,out int drops,out int solid,out int wet,out var blocker);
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
                gas=detour.gear<0?(tracks?-.56f:Scout?-.25f:-.43f):
                    tracks?.36f:Scout?.142f:.224f;
                if(gas>0)YieldToTraffic(at,forward,ref gas,ref wheel,ref boost);
            }
            return true;
        }
    }
}
