using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyPlayer {
        // Read-only observations. Do not call StepFreeze or fake the interaction result.
        internal bool FriendlyFrame=>rideTest&&lastTickFrame==Time.frameCount&&BattleLive&&!InRange&&!managingPractice&&
                !Paused&&!PhoneActive&&!TalkingToRival&&!FreezePartner&&!freezeCandidate&&life>=freezeNoticeUntil&&
                (Prompt==null||!Prompt.Contains("NPC WIN")&&!Prompt.Contains("YOU WIN")&&!Prompt.Contains("FREEZE"));
        internal bool FriendlyGaze(ValleyCharacterDemo other,out string gate){
            gate="posture";
            if(!body.isGrounded||life<freezeReady||Swimming||Prone||held||seated||
                gesture!=Gesture.Idle||Equipment.Busy)return false;
            gate="height";var delta=other.Position-transform.position;
            if(Mathf.Abs(delta.y)>.28f)return false;
            delta.y=0;
            float gap=delta.magnitude;
            var aim=view.WorldToViewportPoint(other.Position+Vector3.up*.82f);
            gate="position";
            if(gap<.92f||gap>freezeDistance||Vector3.Dot(transform.forward,delta.normalized)<=.94f)return false;
            gate="frame";
            if(aim.z<=0||Mathf.Abs(aim.x-.5f)>=.22f||Mathf.Abs(aim.y-.5f)>=.30f)return false;
            if(Physics.Raycast(transform.position+Vector3.up,delta.normalized,out var h,gap,
                interactionMask,QueryTriggerInteraction.Ignore)&&h.collider.transform!=other.Figure){
                gate=h.collider.name;return false;
            }
            gate="clear";return true;
        }
    }

    internal sealed partial class ValleyCharacterDemo {
        internal bool FriendlyFoot=>ReviewObserver&&armed&&MayClimb&&!FloorActive&&GuardSlot<0&&
            !BusyDevice&&patrolCollider&&patrolCollider.enabled&&!patrolCollider.isTrigger&&remaining>0;
        internal bool FriendlyTarget(ValleyCharacterDemo hostile)=>opponent==hostile&&RecognisedContact;
        internal float FriendlyGap(CharacterController other){
            var centre=other.transform.TransformPoint(other.center);
            return Vector3.Distance(centre,patrolCollider.ClosestPoint(centre))-other.radius;
        }
    }

    public sealed partial class ValleyStrategicView {
        internal bool FriendlyReviewOK{get;private set;}

        // The crossing is perpendicular to the firing lane. Check both footprints and
        // the actual approach, without relying on fixed coordinates on either map.
        bool FriendlyLane(ValleyCharacterDemo ally,ValleyCharacterDemo foe,int i,out Vector3 near,
            out Vector3 far,out Vector3 entry,out Vector3 cross){
            entry=cross=default;
            if(!OpenRange(ally,16,i,out near,out far)||Restricted(near,ally.Opposition)||
                Restricted(far,foe.Opposition)||Mathf.Abs(near.y-far.y)>.85f)return false;
            cross=Vector3.Cross(Vector3.up,far-near).normalized;
            if(!RangePad(near-cross*1.35f,ally.Opposition,out entry)||Mathf.Abs(entry.y-near.y)>.10f)return false;
            for(int k=1;k<=10;k++){
                if(!RangePad(entry+cross*(.39f*k),ally.Opposition,out var pad)||Mathf.Abs(pad.y-near.y)>.12f)return false;
            }
            for(int k=-1;k<=1;k++){
                var basePoint=entry+Vector3.Cross(cross,Vector3.up)*(.31f*k);
                if(Physics.CapsuleCast(basePoint+Vector3.up*.32f,basePoint+Vector3.up*1.01f,.19f,
                    cross,3.9f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            }
            return true;
        }

        // Only assign tactical orders to the two actors under test. The rest of
        // the match, including capture, locomotion, damage and timers, stays live.
        sealed class FriendlyOrder {
            readonly ValleyCharacterDemo actor;
            readonly BattleMember member;
            readonly Pose prior;
            readonly Vector3? goal;
            readonly Vector3 watch;
            readonly float radius,next;
            readonly BattleDuty duty;
            internal FriendlyOrder(ValleyCharacterDemo who,BattleMember seat,Vector3 at,Vector3 direction,float now){
                actor=who;member=seat;next=seat.nextOrder;duty=seat.duty;
                prior=new Pose(who.Figure.position,who.Figure.rotation);
                watch=actor.watchArea;goal=actor.raidGoal;radius=actor.taskRange;
                member.nextOrder=now+40;
                actor.TrialPose(new Pose(at,Quaternion.LookRotation(direction)),at,BattleDuty.Reinforce,.55f,null);
                actor.watchArea=at+direction*12;member.lastPosition=at;
            }
            internal void Restore(){
                member.nextOrder=next;
                if(!actor||!actor.ReviewObserver)return;
                actor.TrialPose(prior,goal,duty,radius,null);
                actor.watchArea=watch;member.lastPosition=prior.position;
            }
        }

        internal IEnumerator ReviewFriendly(System.Action<string> save){
            FriendlyReviewOK=false;
            if(!MatchLive||Active||aiStopped||skipCapture||MapPaused||!Alive(0)||!player.rideTest||
               player.Car||player.Bicycle||Rules.mode!=BattleKind.Conquest||objectives.Count==0||
               BattleRules.Has("--match-natural")||BattleRules.Has("--loadout-check")){
                Debug.LogError("MATCH FRIENDLY requires a separate live Conquest deployment on foot");yield break;
            }
            ValleyCharacterDemo ally=null,foe=null;
            for(int i=1;i<=Rules.Players;i++){
                var candidate=Actor(i);
                if(!Alive(i)||!candidate||!candidate.FriendlyFoot||candidate.Sharpshooter)continue;
                if(player.Allied(candidate))ally??=candidate;else foe??=candidate;
            }
            if(!ally||!foe||!Enemies(ally,foe)){
                Debug.LogError("MATCH FRIENDLY missing deployed infantry, use --match-npcs 6 --match-funds 350");yield break;
            }
            Vector3 near=default,far=default,entry=default,cross=default;
            bool found=false;
            for(int i=0;i<120*objectives.Count&&!found;i++){
                found=FriendlyLane(ally,foe,i,out near,out far,out entry,out cross);
                if(!found&&(i&15)==15)yield return null;
            }
            if(!found||!ally||!foe||!ally.FriendlyFoot||!foe.FriendlyFoot){
                Debug.LogError("MATCH FRIENDLY no clear crossing or infantry left on foot");yield break;
            }
            var original=player.transform.position;
            float yaw=player.transform.eulerAngles.y;
            var a=Member(ally);var b=Member(foe);
            var body=player.GetComponent<CharacterController>();
            var gear=player.Equipment;
            var controls=player.rideControls;
            int fired=gear.Shots,own=members[0].shots,npc=a.shots,hp=ally.Health;
            int samples=0,keys=0,interruptions=0,blocked=0;
            float gaze=0,turn=0,skin=99,passed=-2,peakAim=0,moved=0;
            bool touched=false,sides=false,seen=false,aimedShot=false;
            FriendlyOrder guard=null,target=null;
            string stage="deploy",gate="init";
            var peers=new Vector3?[Rules.Players+1];
            for(int i=1;i<=Rules.Players;i++){
                var n=Actor(i);
                if(n&&n!=ally&&n!=foe&&n.ReviewObserver)peers[i]=n.Position;
            }
            float peerMove=0;
            float start=roundTime,limit=Time.realtimeSinceStartup+45;
            bool Sample(){
                samples++;
                if(!ally||!foe||!MatchLive||!Alive(0)||!Alive(a.index)||!Alive(b.index)||
                    Active||MapPaused||aiStopped||!player.view.enabled||!player.Allied(ally)||
                    !MayAttack(null)||!MayAttack(ally)||HoldActor(ally)||!player.FriendlyFrame)blocked++;
                for(int i=1;i<=Rules.Players;i++){
                    var n=Actor(i);if(!n)continue;
                    if(peers[i].HasValue&&n.ReviewObserver)
                        peerMove=Mathf.Max(peerMove,Vector3.Distance(n.Position,peers[i].Value));
                    if(n.InExchange||n.Answering||n.Response!=ValleyCharacterDemo.Greeting.Patrol||n.ExchangePhase>0)interruptions++;
                }
                if(ally&&ally.State==ValleyCharacterDemo.MatchState.Interrupted)interruptions++;
                return blocked==0&&interruptions==0&&Time.realtimeSinceStartup<limit;
            }
            try{
                yield return null;
                if(!Sample())yield break;
                guard=new FriendlyOrder(ally,a,near,-cross,roundTime);
                player.Warp(entry,Quaternion.LookRotation(cross).eulerAngles.y,4);
                members[0].lastPosition=entry;Physics.SyncTransforms();
                var lane=(far-near);lane.y=0;lane.Normalize();
                stage="gaze";
                player.rideControls=new ValleyPlayer.Controls{slot=1};
                float began=player.TapeTime,prior=began;
                bool facing=false;
                while(gaze<2&&player.TapeTime-began<5){
                    yield return null;
                    player.rideControls=default;
                    if(!Sample())yield break;
                    bool watching=player.FriendlyGaze(ally,out gate)&&gear.Selected==1&&gear.Visible;
                    gaze=watching&&facing?gaze+player.TapeTime-prior:0;
                    prior=player.TapeTime;facing=watching;
                }
                if(gaze<2||gear.Ammo<1||ally.Health!=hp)yield break;
                if(save!=null){yield return new WaitForEndOfFrame();save("03-Friendly-Gaze");}

                stage="turn";
                var heading=player.transform.forward;
                player.rideControls=new ValleyPlayer.Controls{freeze=true,look=Vector2.right*(3.3f/Mathf.Max(.1f,player.mouseGain))};
                keys++;yield return null;player.rideControls=default;
                turn=Vector3.Angle(heading,player.transform.forward);
                if(!Sample()||turn<3||!player.FriendlyGaze(ally,out gate))yield break;

                stage="brush";
                began=player.TapeTime;
                while(passed<.97f&&player.TapeTime-began<3.5f){
                    bool q=touched&&keys==1;
                    if(q)keys++;
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up,freeze=q,aim=q};
                    yield return null;player.rideControls=default;
                    if(!Sample()||!ally.FriendlyFoot)yield break;
                    float gap=ally.FriendlyGap(body);
                    skin=Mathf.Min(skin,gap);
                    bool side=(body.collisionFlags&CollisionFlags.Sides)!=0;
                    sides|=side;
                    bool first=!touched&&(gap<=.028f||side&&gap<=.065f);
                    touched|=first;
                    peakAim=Mathf.Max(peakAim,gear.Aim);
                    passed=Vector3.Dot(player.transform.position-ally.Position,cross);
                    moved=Vector3.Dot(player.transform.position-entry,cross);
                    if(first&&save!=null){yield return new WaitForEndOfFrame();save("03-Friendly-Brush");}
                }
                if(!touched||keys!=2||passed<.97f||moved<2||peakAim<.38f||ally.Health!=hp||a.shots!=npc)yield break;

                stage="engage";
                target=new FriendlyOrder(foe,b,far,lane,roundTime);
                ally.watchArea=far;ally.Order(far,BattleDuty.Attack,.7f);
                int ammo=gear.Ammo;
                began=player.TapeTime;
                bool shot=false;
                while(player.TapeTime-began<7){
                    int count=a.shots;
                    bool q=!shot&&ally.FriendlyTarget(foe);
                    if(q){keys++;shot=true;}
                    player.rideControls=new ValleyPlayer.Controls{freeze=q,trigger=q,triggerHeld=q};
                    yield return null;player.rideControls=default;
                    if(!Sample())yield break;
                    bool identified=ally.FriendlyTarget(foe);
                    seen|=identified;
                    aimedShot|=identified&&a.shots>count;
                    if(q&&save!=null){yield return new WaitForEndOfFrame();save("03-Friendly-Engage");}
                    if(shot&&aimedShot&&gear.Shots>fired&&members[0].shots>own)break;
                }
                FriendlyReviewOK=seen&&aimedShot&&peerMove>.85f&&keys==3&&ammo>gear.Ammo&&gear.Shots>fired&&members[0].shots>own&&
                    a.shots>npc&&roundTime-start>=2&&interruptions==0&&blocked==0;
            }finally{
                player.rideControls=controls;
                target?.Restore();guard?.Restore();
                if(guard!=null&&Alive(0)&&!player.Bicycle&&!player.Car){
                    player.Warp(original-Vector3.up*.025f,yaw);
                    members[0].lastPosition=original;
                }
                Physics.SyncTransforms();
                Debug.Log($"MATCH FRIENDLY pass={FriendlyReviewOK} stage={stage} gate={gate} ally={a.index} foe={b.index} from={entry:F2} guard={near:F2} range={far:F2} gaze={gaze:F3} turn={turn:F2} q={keys} skin={skin:F3} sides={sides} touched={touched} passed={passed:F2} moved={moved:F2} aim={peakAim:F2} seen={seen} aimedShot={aimedShot} peersM={peerMove:F2} gun={gear.Selected} local={gear.Shots-fired} recorded={members[0].shots-own} npc={a.shots-npc} frames={samples} exchanges={interruptions} blocked={blocked} tickSec={roundTime-start:F2}");
            }
        }
    }
}
