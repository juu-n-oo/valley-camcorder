using UnityEngine;
using System.Collections;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // Set only by the isolated QA drill. The order fixes the destination,
        // not the stair chosen, velocity, direction, grounding or animation.
        Vector3? reviewLanding;
        internal void CheckFlightGoal(Vector3? destination){
            reviewLanding=destination;
            decisionFrame=-100;decisionAge=0;
            firstStep=-1;landingCount=landingIndex=0;
            nextFlightSearch=0;path.Clear();
            if(!destination.HasValue)patrolVelocity=Vector3.zero;
        }
        Vector3 FlightDecision(Vector3 at){
            State=MatchState.Chase;
            lastSeen=reviewLanding.Value;
            if(FloorMove(at,lastSeen,out var velocity))return velocity;
            var turn=Vector3.ProjectOnPlane(lastSeen-at,Vector3.up);
            return turn.magnitude<.18f?Vector3.zero:turn.normalized*Mathf.Min(1.6f,turn.magnitude*4);
        }
        internal int InspectTread=>firstStep;
    }

    public sealed partial class ValleyStrategicView {
        internal bool ClimbPassed{get;private set;}
        // A crew member occupies the very point being photographed. The
        // normal end-film camera must avoid ALL NPCs; a QA photo instead
        // needs its optical path to end on the intended subject. Retain
        // every wall, floor, railing, bystander and door as an occluder.
        bool ClearReviewSight(Vector3 eye,Vector3 point,Transform subject,Transform mount=null){
            var ray=point-eye;
            if(ray.sqrMagnitude<.04f)return false;
            int n=Physics.SphereCastNonAlloc(eye,.045f,ray.normalized,filmHits,ray.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==filmHits.Length)return false;
            for(int i=0;i<n;i++){
                var t=filmHits[i].collider.transform;
                if(subject&&t.IsChildOf(subject)||mount&&t.IsChildOf(mount))continue;
                return false;
            }
            return true;
        }
        bool SightOfClimb(Vector3 at,Vector3 axis,Transform subject){
            var target=at+Vector3.up*.66f;
            for(int i=0;i<16;i++){
                var eye=target+Quaternion.Euler(0,((i/2+2)%8)*45,0)*axis*(i%2==0?1.68f:1.08f)+Vector3.up*.33f;
                if(LensInside(eye)||!ClearReviewSight(eye,target,subject)||!ClearReviewSight(eye,at+Vector3.up*.22f,subject))continue;
                var look=Quaternion.LookRotation(target-eye);
                deskPitch=look.eulerAngles.x;deskYaw=look.eulerAngles.y;
                strategic.transform.SetPositionAndRotation(eye,look);
                return true;
            }
            return false;
        }
        internal IEnumerator ReviewClimb(int index,System.Action<string> save){
            ClimbPassed=false;
            var f=player.field;
            if(f==null||index<0||index>=f.Flights){Debug.LogError($"MATCH CLIMB unknown stair {index}");yield break;}
            int slot=-1;
            for(int k=1;k<=Rules.Players;k++)if(Alive(k)&&Actor(k).ReviewObserver){slot=k;break;}
            if(slot<1){Debug.LogError("MATCH CLIMB no active infantry");yield break;}
            int lower=index*18,second=f.Landing(lower,1),upper=(second<0?lower:second)+17;
            int count=second<0?1:2;
            var bottom=f.Tread(lower);var top=f.Tread(upper);
            var along=Vector3.ProjectOnPlane(f.Tread(lower+17)-bottom,Vector3.up).normalized;
            var unit=Actor(slot);
            var position=unit.Figure.position;var rotation=unit.Figure.rotation;
            var stop=aiStopped;var fov=strategic.fieldOfView;
            try{
                aiStopped=true;DeskCamera(2);strategic.fieldOfView=64;
                unit.Figure.SetPositionAndRotation(bottom+Vector3.up*.025f,Quaternion.LookRotation(along));
                Physics.SyncTransforms();
                bool ok=true;
                for(int leg=0;leg<2;leg++){
                    var goal=leg==0?top:bottom;
                    int initial=unit.stairsUsed,turn=unit.turnsPassed;
                    unit.CheckFlightGoal(goal);
                    float peak=0,walk=0;int frames=0,takes=0,mid=0;
                    var prev=unit.Position;
                    bool arrived=false;
                    float timeout=Time.realtimeSinceStartup+15+13*count;
                    while(frames<750*count&&Time.realtimeSinceStartup<timeout&&MatchLive){
                        unit.AdvancePatrol(.02f);frames++;
                        var point=unit.Position;
                        float dy=Mathf.Abs(point.y-prev.y);
                        walk+=Vector3.Distance(prev,point);
                        peak=Mathf.Max(peak,dy);prev=point;
                        bool passed=unit.stairsUsed-initial>=count;
                        arrived=passed&&Mathf.Abs(point.y-goal.y)<.32f&&Vector3.Distance(point,goal)<.59f;
                        if(save!=null&&(arrived||dy>.46f||takes<count&&unit.stairsUsed-initial==takes&&
                           unit.InspectTread>=0&&Mathf.Abs(unit.InspectTread%18-8)<=2)){
                            if(SightOfClimb(point,along,unit.Figure)){
                                string stem=leg==0?"Up":"Down";
                                yield return new WaitForEndOfFrame();
                                save($"03-Climb-{index}-{stem}-{takes++}");
                                if(!arrived&&dy<=.46f)mid++;
                            }
                        }
                        if(dy>.46f||arrived)break;
                        yield return null;
                    }
                    bool passedLeg=arrived&&peak<=.46f&&(save==null||mid>=count);
                    ok&=passedLeg;
                    Debug.Log($"MATCH CLIMB flight={index} next={(second<0?-1:second/18)} leg={leg} frames={frames} upOrDown={unit.stairsUsed-initial}/{count} turns={unit.turnsPassed-turn} peakDy={peak:F3} meters={walk:F2} goal={goal} actual={unit.Position} tread={unit.InspectTread} arrived={arrived} shots={takes} mid={mid} pass={passedLeg}");
                    // Preserve a camera failure but still measure a valid return leg.
                    if(!arrived||peak>.46f)break;
                }
                ClimbPassed=ok;
            }finally{
                unit.CheckFlightGoal(null);
                unit.Figure.SetPositionAndRotation(position,rotation);
                Physics.SyncTransforms();
                aiStopped=stop;strategic.fieldOfView=fov;DeskCamera(0);
            }
        }
    }
}
