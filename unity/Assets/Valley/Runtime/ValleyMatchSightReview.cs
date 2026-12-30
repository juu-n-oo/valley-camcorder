using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal bool ReviewObserver=>!armor&&!patrolBike&&!Fallen&&Health>0&&body&&body.gameObject.activeInHierarchy;
        internal bool IdentifiedPlayer=>selectedPlayer&&!opponent&&RecognisedContact;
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
        internal bool MarksmanOK{get;private set;}

        bool RangePad(Vector3 seed,bool hostile,out Vector3 pad){
            return Survey(seed,out pad)&&layout.Contains(pad)&&!Restricted(pad,hostile)&&
                player.world.Map.Walkable(pad)&&!player.world.Map.UnsafeBank(pad)&&
                !player.world.Map.RiverAbove(pad+Vector3.up*.15f)&&ValleyPlayer.StableFooting(pad)&&
                !Physics.CheckCapsule(pad+Vector3.up*.26f,pad+Vector3.up*1.18f,.22f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        bool OpenRange(ValleyCharacterDemo actor,int range,int attempt,out Vector3 origin,out Vector3 target){
            origin=target=default;
            var post=objectives[attempt%objectives.Count];
            if(post.disabled||post.home||post.InBuilding)return false;
            int pass=attempt/objectives.Count;
            var axis=Quaternion.AngleAxis((pass%24)*15,Vector3.up)*layout.North;
            var right=Vector3.Cross(Vector3.up,axis);
            float shift=(pass/24) switch{0=>0,1=>6,2=>-6,3=>14,_=>-14};
            var middle=post.point+right*shift;
            if(!RangePad(middle-axis*(range*.5f),true,out origin)||
               !RangePad(middle+axis*(range*.5f),false,out target)||Mathf.Abs(target.y-origin.y)>3)return false;
            var a=origin+Vector3.up*.66f;var b=target+Vector3.up*.61f;
            if(!actor.LookoutSight(origin,target)||actor.CanopyBlocked(a,b)||
               Physics.SphereCast(a,.13f,(b-a).normalized,out _,Vector3.Distance(a,b),
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            foreach(var other in player.rivals){
                if(!other||other==actor||other.Fallen||other.Health<=0)continue;
                if((other.Position-origin).sqrMagnitude<9*9||(other.Position-target).sqrMagnitude<9*9||
                   Enemies(actor,other)&&(other.Position-origin).sqrMagnitude<(range+4)*(range+4))return false;
            }
            return true;
        }

        // Separate live drill. Freeze bystanders only, then let the assigned
        // enemy discover, identify and engage the unmounted player. The actual
        // projectile and damage callbacks certify the lethal shot sequence.
        internal IEnumerator ReviewMarksman(string metres){
            MarksmanOK=false;
            if(!int.TryParse(metres,out var range)||range<55||range>130||!MatchLive||
               objectives.Count==0||Rules.mode!=BattleKind.Conquest||player.Health!=100||
               player.Car||player.Bicycle||player.Staging||player.PhoneActive||CombatBlocked){
                Debug.LogError("MATCH MARKSMAN CHECK needs --mode Conquest --match-marksman 55..130 and a healthy player on foot");
                yield break;
            }
            ValleyCharacterDemo observer=null;
            for(int i=1;i<=Rules.Players;i++){
                var next=Actor(i);
                if(!Alive(i)||!next||members[i].team==PlayerTeam||!next.ReviewObserver||!next.MayClimb||
                   !next.Sharpshooter||next.FloorActive||!MayAttack(next))continue;
                observer=next;break;
            }
            if(!observer){Debug.LogError("MATCH MARKSMAN CHECK no foot marksman, use --match-npcs 16");yield break;}
            var m=Member(observer);
            var prior=new Pose(observer.Position,observer.Figure.rotation);
            var order=observer.raidGoal;var duty=m.duty;
            float radius=observer.taskRange;
            var watch=observer.watchArea;
            var original=player.transform.position;
            float yaw=player.transform.eulerAngles.y;
            bool stopped=aiStopped,freeze=skipCapture,placed=false;
            var inspector=inspectingActor;
            var report=new PatrolLedger();
            try{
                aiStopped=true;skipCapture=true;inspectingActor=null;
                Vector3 origin=default,target=default;
                for(int i=0;i<120*objectives.Count&&!placed;i++){
                    placed=OpenRange(observer,range,i,out origin,out target);
                    if(!placed&&(i&15)==15)yield return null;
                }
                if(!placed){Debug.LogError("MATCH MARKSMAN CHECK no clear firing lane at "+range);yield break;}
                var facing=Vector3.ProjectOnPlane(target-origin,Vector3.up).normalized;
                player.Warp(target,Quaternion.LookRotation(-facing).eulerAngles.y);
                members[0].lastPosition=Where(0);
                observer.TrialPose(new Pose(origin,Quaternion.LookRotation(facing)),origin,BattleDuty.Sniper,.52f,report);
                m.lastPosition=origin;observer.watchArea=target;
                inspectingActor=observer;
                float began=Time.time,seen=-1,firstFire=-1,firstHit=-1,lethal=-1,drift=0;
                int before=observer.Throws,initial=player.Health,low=initial,firstHP=-1,atKill=-1;
                while(MatchLive&&observer&&observer.Health>0&&player.Health>0&&Time.time-began<14){
                    yield return null;
                    if(!observer)break;
                    float elapsed=Time.time-began;
                    if(seen<0&&observer.IdentifiedPlayer)seen=elapsed;
                    if(firstFire<0&&report.longShots>0)firstFire=elapsed;
                    if(player.Health<low){
                        low=player.Health;
                        if(firstHit<0){firstHit=elapsed;firstHP=low;}
                        if(low==0){lethal=elapsed;atKill=report.longShots;}
                    }
                    drift=Mathf.Max(drift,Vector3.ProjectOnPlane(observer.Position-origin,Vector3.up).magnitude);
                }
                int other=observer?observer.Throws-before-report.longShots:-1;
                bool sequence=(report.one==1&&report.humanHits==1&&firstHP==0)||
                    (report.pairs==1&&report.humanHits==2&&firstHP==50);
                MarksmanOK=MatchLive&&observer&&initial==100&&seen>=0&&firstFire>=seen&&firstHit>=firstFire&&
                    lethal>=firstHit&&low==0&&sequence&&report.longKills==1&&report.longHits==report.humanHits&&
                    report.farthest>=50&&other==0;
                Debug.Log($"MATCH MARKSMAN CHECK pass={MarksmanOK} range={range} slot={m.index} from={origin:F2} to={target:F2} seen={seen:F3} fire={firstFire:F3} hit={firstHit:F3} lethal={lethal:F3} hp={initial}/{firstHP}/{low} shots={report.longShots} atKill={atKill} hits={report.humanHits} oneHit={report.one} pair={report.pairs} farthest={report.farthest:F2} steady={report.braced} other={other} drift={drift:F2} muzzle={report.bore} blocked={report.line} recognition={report.recognition}");
            }finally{
                if(placed&&observer&&observer.Health>0){
                    observer.TrialPose(prior,order,duty,radius,null);
                    observer.watchArea=watch;m.lastPosition=observer.Position;m.nextOrder=0;
                }
                if(placed&&player.Health>0){
                    player.Warp(original-Vector3.up*.025f,yaw);
                    members[0].lastPosition=Where(0);
                }
                Physics.SyncTransforms();inspectingActor=inspector;aiStopped=stopped;skipCapture=freeze;
            }
        }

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
