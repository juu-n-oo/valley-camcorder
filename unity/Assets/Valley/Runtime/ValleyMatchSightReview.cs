using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal bool ReviewObserver=>!armor&&!patrolBike&&!Fallen&&Health>0&&body&&body.gameObject.activeInHierarchy;
        internal bool ReviewAcquired(){
            ClearContact();
            return Acquire(Position)&&selectedPlayer&&CanSee(guide.GameCentre);
        }
        internal bool ReviewTrigger()=>ReadyToShoot(Position+Vector3.up*.915f,guide.GameCentre);
        internal bool ReviewRetainedTarget()=>selectedPlayer&&CanSee(guide.GameCentre);
        internal bool ReviewRearClose()=>!InField(-Figure.forward*1.45f);
        internal float ReviewDelay=>recogniseAt-Time.time;
    }

    public sealed partial class ValleyStrategicView {
        internal bool ReviewSightOK{get;private set;}
        static bool ReviewCanopy(ValleyCharacterDemo observer){
            if(!ValleyQuarter.Live)return true;
            var grove=ValleyQuarter.Site.garden;
            if(!grove)return false;
            for(int i=0;i<grove.Count;i++){
                if(grove.Model(i)>=5)continue;
                // A horizontal ray through an actual rendered crown, then the
                // same ray high above it. No proxy wall is used in this check.
                var crown=Vector3.LerpUnclamped(grove.Root(i),grove.Center(i),1.39f);
                var a=crown-Vector3.right*4;
                var b=crown+Vector3.right*4;
                bool dense=observer.CanopyBlocked(a,b);
                bool clear=!observer.CanopyBlocked(a+Vector3.up*28,b+Vector3.up*28);
                Debug.Log($"MATCH CANOPY crown={i} cover={CanopyLoss(a,b):F2} blocked={dense} clear={clear}");
                return dense&&clear;
            }
            return false;
        }
        // Audit the real scan and muzzle gate independently. Never call Fire or
        // synthetically apply damage. Time advances normally throughout this probe.
        internal IEnumerator ReviewSight(System.Action<string> save){
            ReviewSightOK=false;
            ValleyCharacterDemo observer=null;
            for(int i=1;i<=Rules.Players;i++){
                var candidate=Actor(i);
                if(!candidate||!candidate.ReviewObserver||TeamOf(candidate)==PlayerTeam)continue;
                observer=candidate;
                if(candidate.Sharpshooter)break;
            }
            if(!observer||!MatchLive){Debug.LogError("MATCH SIGHT no deployed observer");yield break;}
            var start=Where(0);
            var facing=Vector3.ProjectOnPlane(player.view.transform.forward,Vector3.up).normalized;
            Vector3 site=default;
            bool found=false;
            for(int i=0;i<72&&!found;i++){
                int step=(i+1)/2;
                var d=Quaternion.Euler(0,(i%2==0?1:-1)*(step%12)*15,0)*facing;
                if(!Survey(start+d*(7-i/24*1.5f),out var p)||Mathf.Abs(p.y-start.y)>.48f||
                    Physics.CheckCapsule(p+Vector3.up*.28f,p+Vector3.up*1.13f,.235f,player.interactionMask,QueryTriggerInteraction.Ignore)||
                    ClosedToControl(p+Vector3.up*.915f,player.GameCentre)||
                    observer.CanopyBlocked(p+Vector3.up*.915f,player.GameCentre))continue;
                float limit=(player.GameCentre-p).sqrMagnitude+.15f;
                found=true;
                for(int j=1;j<=Rules.Players;j++){
                    var other=Actor(j);
                    if(other&&Enemies(observer,other)&&!other.Fallen&&other.Health>0&&
                        (other.Position-p).sqrMagnitude<limit){found=false;break;}
                }
                if(found)site=p;
            }
            if(!found){Debug.LogError("MATCH SIGHT no clear approach");yield break;}
            bool stopped=aiStopped;
            var actor=observer.Figure;
            using var held=new FrozenLoadout(observer);
            var previous=actor.position;
            var orientation=actor.rotation;
            var screen=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var face=Quaternion.LookRotation(Vector3.ProjectOnPlane(start-site,Vector3.up));
            var zone=new BattlePost("Probe",site,10,2){height=3};
            try{
                aiStopped=true;
                screen.name="Closeable observation screen";
                screen.transform.SetPositionAndRotation((site+start)*.5f+Vector3.up*1.17f,face);
                screen.transform.localScale=new Vector3(3,3,.18f);
                screen.SetActive(false);
                actor.SetPositionAndRotation(site,face*Quaternion.Euler(0,180,0));
                Physics.SyncTransforms();
                bool rear=!observer.ReviewAcquired();
                observer.ClearContact();
                bool closeRear=observer.ReviewRearClose();
                actor.rotation=face;
                Physics.SyncTransforms();
                bool open=observer.ReviewAcquired();
                float reaction=observer.ReviewDelay;
                bool waiting=!observer.ReviewTrigger();
                bool clearZone=EligiblePost(zone,start);
                yield return new WaitForSeconds(.5f);
                bool ready=observer.ReviewTrigger();
                yield return new WaitForEndOfFrame();
                save("03-SightOpen");
                screen.SetActive(true);
                Physics.SyncTransforms();
                bool blocked=!observer.ReviewTrigger();
                bool wall=!EligiblePost(zone,start);
                // Keep the same candidate in memory while covered, then reopen.
                // A fresh scan or ClearContact here would mask a stale timer bug.
                bool lost=!observer.ReviewRetainedTarget();
                yield return new WaitForSeconds(.75f);
                screen.SetActive(false);
                Physics.SyncTransforms();
                bool reopened=observer.ReviewRetainedTarget()&&!observer.ReviewTrigger();
                float repeatedDelay=observer.ReviewDelay;
                yield return new WaitForSeconds(.5f);
                bool regained=observer.ReviewTrigger();
                screen.SetActive(true);
                Physics.SyncTransforms();
                bool unseen=!observer.ReviewAcquired();
                yield return new WaitForEndOfFrame();
                save("03-SightWall");
                screen.transform.position=start+Vector3.up*1.75f;
                screen.transform.localScale=new Vector3(3,.12f,3);
                Physics.SyncTransforms();
                bool floor=!EligiblePost(zone,start+Vector3.up*1.82f);
                float expected=Rules.difficulty==0?.38f:Rules.difficulty==2?.13f:.23f;
                ReviewSightOK=ReviewCanopy(observer)&&rear&&closeRear&&open&&waiting&&ready&&blocked&&lost&&reopened&&regained&&unseen&&
                    clearZone&&wall&&floor&&Mathf.Abs(reaction-expected)<.005f&&Mathf.Abs(repeatedDelay-expected)<.005f;
                Debug.Log($"MATCH SIGHT pass={ReviewSightOK} scope={observer.Sharpshooter} level={Rules.difficulty} reaction={reaction:F3} rear={rear} closeRear={closeRear} lost={lost} reopen={reopened} retry={repeatedDelay:F3} regained={regained} open={open} wait={waiting} ready={ready} block={blocked} unseen={unseen} zone={clearZone} wall={wall} floor={floor}");
            }finally{
                screen.SetActive(false);Destroy(screen);
                actor.SetPositionAndRotation(previous,orientation);
                observer.ClearContact();
                aiStopped=stopped;
                Physics.SyncTransforms();
            }
        }
    }
}
