using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        internal bool RoadInsideFlight(ValleyCharacterDemo walker){
            foreach(var entry in motorPool){
                var car=entry.Key;
                if(!ValleyCharacterDemo.RunningHull(car))continue;
                if(walker.CarInFlight(car))return true;
            }
            return false;
        }
    }

    internal sealed partial class ValleyCharacterDemo {
        // Live hulls can enter an approved arc before the pedestrian lands. Book
        // just the remaining fraction of a committed jump, never the approach.
        static readonly List<ValleyCharacterDemo> jumping=new(8);
        static readonly bool traceFlights=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--fleet-trace")>=0;
        bool flightReported;
        float lastFlightClock=-1;
        internal static bool RunningHull(ValleyHouseArmor car)=>car&&car.gameObject.activeInHierarchy&&
            (car.Human||car.npc||car.MatchDriverReady||car.Board>0||car.Leaving||Mathf.Abs(car.Speed)>.02f);
        bool LiveFlight=>hurdleTime>0&&armed&&!arena&&!Fallen&&Health>0&&!patrolBike&&!armor&&
            isActiveAndEnabled&&guide&&guide.Teams&&guide.StrategicView&&guide.StrategicView.MatchLive;

        // Fixed carBody/carLid scenery and lot pieces stay subject to ordinary
        // ground, clearance and drop tests. Neither is driveable equipment.
        bool RoadHurdle(Collider obstacle,bool landing){
            if(!obstacle)return false;
            var hull=obstacle.GetComponentInParent<ValleyHouseArmor>();
            if(hull){
                if(RunningHull(hull)){
                    if(ledger!=null)ledger.hullStops++;
                    return true;
                }
                // An empty issued car can still be boarded. Never use its roof
                // as a landing pad, even when currently unmanned.
                if(ledger!=null)ledger.emptyHulls++;
                return landing;
            }
            var bike=obstacle.GetComponentInParent<ValleyBicycle>();
            return bike&&(landing||bike.Occupied);
        }
        bool BookFlight(){
            if(!armed||arena||!guide||!guide.Teams||!guide.StrategicView||!guide.StrategicView.Managed)return true;
            if(guide.StrategicView.RoadInsideFlight(this)){
                if(ledger!=null)ledger.flightRetry++;
                return false;
            }
            for(int i=jumping.Count-1;i>=0;i--){
                var walker=jumping[i];
                if(!walker||walker==this||!walker.LiveFlight)jumping.RemoveAt(i);
            }
            jumping.Add(this);flightReported=false;lastFlightClock=guide.StrategicView.MatchTime;
            if(ledger!=null)ledger.flightStarts++;
            return true;
        }
        static Vector3 Absolute(Vector3 value)=>new(Mathf.Abs(value.x),Mathf.Abs(value.y),Mathf.Abs(value.z));

        // Local bounds of a swept capsule over part of the curve. The horizontal
        // easing is monotonic. Height above the chord is at most peak * dt^2.
        // Use separate extents for car travel and walking, so opposed movement
        // between the two endpoints cannot be missed. Pitch and roll are included.
        static float ArcGap(Vector3 start,Vector3 end,float crest,float actorSize,
            Vector3 origin,Quaternion inverse,float size,Vector3 shift){
            var up=inverse*Vector3.up;
            var change=end-start;
            float height=Mathf.Abs(change.y)+crest;
            change.y=0;
            var centre=inverse*((start+end-shift)*.5f-origin)+up*(1.02f*actorSize+crest*.5f)-
                Vector3.up*(1.30f*size);
            var half=(Absolute(inverse*change)+Absolute(inverse*shift)+Absolute(up)*(height+1.54f*actorSize))*.5f+
                Vector3.one*(actorSize*.25f+.03f)+new Vector3(1.02f,1.30f,1.94f)*size;
            var gap=Absolute(centre)-half;
            return Mathf.Max(Mathf.Max(gap.x,gap.y),gap.z);
        }

        internal bool CarInFlight(ValleyHouseArmor car){
            var root=car.transform;
            var at=root.position;
            float duration=Mathf.Max(.4f,hurdleSpan),size=car.SizeFactor;
            float reach=4.5f+size*3+Mathf.Abs(car.Speed)*duration;
            if((at-hurdleFrom).sqrMagnitude>reach*reach)return false;
            var inverse=Quaternion.Inverse(root.rotation);
            var travel=root.forward*(car.Speed*duration);
            var prev=hurdleFrom;
            float scale=ActorScale;
            for(int j=0;j<6;j++){
                var next=HurdlePoint((j+1)/6f);
                if(ArcGap(prev,next,hurdlePeak/36f,scale,at,inverse,size,default)<=0||
                    ArcGap(prev,next,hurdlePeak/36f,scale,at+travel*(j/6f),inverse,size,travel/6)<=0)return true;
                prev=next;
            }
            return false;
        }

        bool CrossingEnvelope(ValleyHouseArmor car,Vector3 candidate,Quaternion rotation,float size){
            float radius=4.5f+3*size;
            if((candidate-hurdleTo).sqrMagnitude>radius*radius)return false;
            var inverse=Quaternion.Inverse(rotation);
            var prior=car?Quaternion.Inverse(car.transform.rotation):Quaternion.identity;
            var at=car?car.transform.position:default;
            float step=(1-hurdleTime)/6,scale=ActorScale,crest=hurdlePeak*step*step;
            var prev=Position;
            bool touching=false,leaving=false;
            for(int j=1;j<=6;j++){
                var next=HurdlePoint(hurdleTime+j*step);
                float after=ArcGap(prev,next,crest,scale,candidate,inverse,size,default);
                if(after<=0){
                    if(!car)return true;
                    float before=ArcGap(prev,next,crest,scale,at,prior,size,default);
                    if(before>0||after<before-.00001f)return true;
                    touching=true;
                    leaving|=after>before+.00001f;
                }
                prev=next;
            }
            return touching&&!leaving;
        }

        // A null car is a proposed departure checked before funds are debited.
        internal static bool ReservedFlight(ValleyHouseArmor car,Vector3 candidate,Quaternion rotation,float size)=>
            jumping.Count>0&&FlightCheck(car,candidate,rotation,size,true);
        static bool FlightCheck(ValleyHouseArmor car,Vector3 candidate,Quaternion rotation,float size,bool report){
            if(jumping.Count==0)return false;
            for(int i=jumping.Count-1;i>=0;i--){
                var walker=jumping[i];
                if(!walker||!walker.LiveFlight){jumping.RemoveAt(i);continue;}
                if(!walker.CrossingEnvelope(car,candidate,rotation,size))continue;
                if(!report)return true;
                if(walker.ledger!=null)walker.ledger.flightTests++;
                if(!walker.flightReported){
                    walker.flightReported=true;
                    if(walker.ledger!=null)walker.ledger.flightHolds++;
                    if(traceFlights)FieldFrameReport.Trace($"DRIVE-FLIGHT t={Time.time:F2} match={walker.guide.StrategicView.MatchTime:F2} slot={walker.MatchSlot+1} from={walker.hurdleFrom:F2} to={walker.hurdleTo:F2} phase={walker.hurdleTime:F2} candidate={candidate:F2} spawn={!car}");
                }
                return true;
            }
            return false;
        }

        internal sealed class LandingReview {
            bool airborne;
            int jumps,samples,reserved,free,ended,grounded;
            Vector3 first,last;
            internal void Step(ValleyCharacterDemo actor){
                if(actor.LiveFlight){
                    if(!airborne){
                        if(jumps++==0)first=actor.hurdleFrom;
                        airborne=true;
                    }
                    samples++;
                    var at=actor.hurdleTo;
                    float size=ValleyNajin.ChildScale;
                    var lane=Vector3.ProjectOnPlane(at-actor.hurdleFrom,Vector3.up).normalized;
                    var yaw=Quaternion.LookRotation(lane);
                    // Probe the reservation query without creating a test vehicle,
                    // claiming a slot or reporting these queries as real braking.
                    if(FlightCheck(null,at,yaw,size,false))reserved++;
                    if(!FlightCheck(null,at+Vector3.Cross(Vector3.up,lane)*3f,yaw,size,false))free++;
                    return;
                }
                if(!airborne)return;
                airborne=false;ended++;last=actor.Position;
                bool clear=!FlightCheck(null,actor.hurdleTo,Quaternion.identity,ValleyNajin.ChildScale,false);
                if(clear&&actor.GroundBelow(last+Vector3.up*.13f,.30f,out var floor)&&
                    floor.normal.y>=.62f&&Mathf.Abs(last.y-floor.point.y)<.15f&&
                    !floor.collider.GetComponentInParent<ValleyHouseArmor>()&&
                    !floor.collider.GetComponentInParent<ValleyBicycle>())grounded++;
            }
            internal bool Check(){
                bool good=jumps>0&&samples>0&&reserved==samples&&free==samples&&ended==jumps&&grounded==jumps;
                Debug.Log($"MATCH FLIGHT CHECK pass={good} jumps={jumps} samples={samples} protected={reserved} adjacent={free} landings={ended} clearAndGrounded={grounded} from={first:F3} to={last:F3}");
                return good;
            }
        }
    }
}
