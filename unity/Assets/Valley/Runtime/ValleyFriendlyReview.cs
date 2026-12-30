using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyPlayer {
        // Read-only observations. Do not call StepFreeze or fake the interaction result.
        internal bool FriendlyFrame=>rideTest&&lastTickFrame==Time.frameCount&&BattleLive&&!InRange&&!managingPractice&&
                !Paused&&!PhoneActive&&!TalkingToRival&&!FreezePartner&&!freezeCandidate&&life>=freezeNoticeUntil&&
                (Prompt==null||!Prompt.Contains("NPC WIN")&&!Prompt.Contains("YOU WIN")&&!Prompt.Contains("FREEZE"));
        internal string FriendlyInputState=>$"frame={Time.frameCount} input={lastTickFrame} controls={rideTest} live={BattleLive} range={InRange} practice={managingPractice} pause={Paused} phone={PhoneActive} talking={TalkingToRival} partner={FreezePartner!=null} candidate={freezeCandidate!=null} notice={life<freezeNoticeUntil} rewind={Rewinding} staging={Staging}";
        // Reticle evidence only, not a substitute for the projectile hit callback.
        internal string FriendlyReticle(Vector3 lane){
            var ray=view.ViewportPointToRay(new Vector3(.5f,.5f,0));
            var heading=Vector3.ProjectOnPlane(ray.direction,Vector3.up);
            bool hit=Physics.Raycast(ray,out var first,20,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            return $"reticleAngle={Vector3.Angle(heading,lane):F1} reticleFirst={(hit?first.collider.name:"clear20")}";
        }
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
        internal float FriendlyScanRange=>SightLimit;
        internal string FriendlyWatch(ValleyCharacterDemo target){
            if(!body||!target||!target.body)return "actors-unavailable";
            // Do not call Acquire, ConfirmContact, CanSee or ReadyToShoot here.
            // Those methods can affect the decision or consume a firing check.
            var from=SightOrigin(Position);
            var to=target.FootCentre;
            bool same=opponent==target;
            bool clear=same&&SightLine(from,to,out _);
            string first="clear";
            if(Physics.Linecast(from,to,out var wall,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                var unit=wall.collider.GetComponentInParent<ValleyCharacterDemo>();
                first=unit?"slot"+(unit.MatchSlot+1):wall.collider.GetComponentInParent<ValleyPlayer>()?"player":wall.collider.name;
            }
            return $"state={State} focus={(opponent?opponent.MatchSlot+1:selectedPlayer?0:-1)} recognised={same&&RecognisedContact} personal={FrontPersonal} cone={InField(to-from)} bodyLine={(same?clear?"open":"blocked":"untracked")} first={first} leaves={CanopyBlocked(from,to)} denied={FrontDenial} wait={cooldown:F2} rounds={remaining} pose={lowAim:F2} from={from:F2} to={to:F2}";
        }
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

        // Report clearance to the *other* units' current acquisition range.
        // This estimates opportunity only. A hit still requires a real line of fire.
        float FriendlyClearance(ValleyCharacterDemo ally,ValleyCharacterDemo foe,Vector3 a,Vector3 b,out int nearest){
            nearest=-1;
            float margin=float.PositiveInfinity;
            for(int i=1;i<=Rules.Players;i++){
                var other=Actor(i);
                if(!other||other==ally||other==foe||!Alive(i))continue;
                float distance=float.PositiveInfinity;
                if(Enemies(other,ally))distance=Vector3.Distance(a,other.Position);
                if(Enemies(other,foe))distance=Mathf.Min(distance,Vector3.Distance(b,other.Position));
                float free=distance-other.FriendlyScanRange;
                if(free<margin){nearest=i;margin=free;}
            }
            return margin;
        }

        // Optional second image of the very same frame. The normal player
        // capture still faces across the lane, perpendicular to the guard.
        // Only an explicit offscreen render observes this temporary lens.
        string FriendlyLinePhoto(System.Action<string> save,ValleyCharacterDemo ally,ValleyCharacterDemo foe){
            var cam=player.view;
            if(!cam||!cam.enabled||!ally||!foe||player.transform.IsChildOf(cam.transform))return "unavailable";
            var a=ally.Position+Vector3.up*.73f;
            var b=foe.Position+Vector3.up*.73f;
            var forward=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
            if(forward.sqrMagnitude<.9f)return "overlap";
            var right=Vector3.Cross(Vector3.up,forward);
            // Avoid clipping a wall or standing behind an unrelated actor.
            // Preserve any obstacle actually located between guard and target.
            for(int i=0;i<4;i++){
                var eye=a-forward*2.7f+Vector3.up*.91f+right*((i%2==0?1:-1)*(i<2?1.4f:.83f));
                if(Physics.CheckSphere(eye,.18f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                   Physics.Linecast(eye,a,out var h,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                   h.collider.GetComponentInParent<ValleyCharacterDemo>()!=ally)continue;
                var lens=cam.transform;
                Vector3 old=lens.localPosition;
                Quaternion rotation=lens.localRotation;
                try{
                    lens.SetPositionAndRotation(eye,Quaternion.LookRotation((a-eye).normalized+(b-eye).normalized));
                    save("03-Friendly-Line");
                    return $"frame{Time.frameCount}@{eye:F2}";
                }finally{lens.SetLocalPositionAndRotation(old,rotation);}
            }
            return "no-view";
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
            bool separate=BattleRules.Has("--friend-clear");
            bool linePhoto=BattleRules.Has("--friend-line")&&BattleRules.Has("--review-surface")&&save!=null;
            int candidateIndex=-1,skipped=0;
            bool found=false;
            for(int i=0;i<120*objectives.Count&&!found;i++){
                found=FriendlyLane(ally,foe,i,out near,out far,out entry,out cross);
                // Preserve original ordering and coordinates unless explicitly
                // testing a separate lane. Keep the other squads fully active.
                // The extra 30 m covers about six seconds of infantry approach.
                if(found&&separate&&FriendlyClearance(ally,foe,near,far,out _)<30){
                    skipped++;found=false;
                }
                if(found)candidateIndex=i;
                if(!found&&(i&15)==15)yield return null;
            }
            if(!found||!ally||!foe||!ally.FriendlyFoot||!foe.FriendlyFoot){
                Debug.LogError($"MATCH FRIENDLY no clear crossing or infantry left on foot separate={separate} rejectedByRange={skipped}");yield break;
            }
            var original=player.transform.position;
            float yaw=player.transform.eulerAngles.y;
            var a=Member(ally);var b=Member(foe);
            var body=player.GetComponent<CharacterController>();
            var gear=player.Equipment;
            var controls=player.rideControls;
            int fired=gear.Shots,own=members[0].shots,npc=a.shots,hp=ally.Health;
            int samples=0,keys=0,interruptions=0,blocked=0;
            int foeShots=b.shots,abortFrame=-1,issuedFrame=-1,observedFrame=-1,source=-1;
            float margin=FriendlyClearance(ally,foe,near,far,out int closest);
            string halt="none",witness="none",reticle="none",lineView=linePhoto?"not-triggered":"off";
            int otherAtEngage=-1;
            float engageMargin=float.PositiveInfinity;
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
            // Same stop conditions as the original audit, in the same order.
            // Distinguish a combat casualty from an input or exchange failure.
            string StopReason(){
                if(!ally)return "missing-ally";
                if(!foe)return "missing-foe";
                if(!MatchLive)return "match-ended";
                if(!Alive(0))return "player-inactive";
                if(!Alive(a.index))return "ally-inactive";
                if(!Alive(b.index))return "foe-inactive";
                if(Active)return "map";
                if(MapPaused)return "map-paused";
                if(aiStopped)return "ai-stopped";
                if(!player.view.enabled)return "view-off";
                if(!player.Allied(ally))return "team-change";
                if(!MayAttack(null))return "player-fire-disabled";
                if(!MayAttack(ally))return "ally-fire-disabled";
                if(HoldActor(ally))return "ally-held";
                return player.FriendlyFrame?null:"player-input";
            }
            bool Sample(){
                samples++;
                string reason=StopReason();
                if(reason!=null){halt=reason;blocked++;}
                for(int i=1;i<=Rules.Players;i++){
                    var n=Actor(i);if(!n)continue;
                    if(peers[i].HasValue&&n.ReviewObserver)
                        peerMove=Mathf.Max(peerMove,Vector3.Distance(n.Position,peers[i].Value));
                    if(n.InExchange||n.Answering||n.Response!=ValleyCharacterDemo.Greeting.Patrol||n.ExchangePhase>0){
                        interruptions++;if(source<0)source=i;
                    }
                }
                if(ally&&ally.State==ValleyCharacterDemo.MatchState.Interrupted){interruptions++;if(source<0)source=a.index;}
                bool timely=Time.realtimeSinceStartup<limit;
                if(blocked==0&&interruptions==0&&timely)return true;
                abortFrame=Time.frameCount;
                if(reason==null)halt=interruptions>0?"interrupted":"deadline";
                return false;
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
                engageMargin=FriendlyClearance(ally,foe,ally.Position,far,out otherAtEngage);
                target=new FriendlyOrder(foe,b,far,lane,roundTime);
                ally.watchArea=far;ally.Order(far,BattleDuty.Attack,.7f);
                int ammo=gear.Ammo;
                began=player.TapeTime;
                bool shot=false;
                while(player.TapeTime-began<7){
                    int count=a.shots;
                    bool q=!shot&&ally.FriendlyTarget(foe);
                    if(q){keys++;shot=true;issuedFrame=Time.frameCount;witness=ally.FriendlyWatch(foe);}
                    player.rideControls=new ValleyPlayer.Controls{freeze=q,trigger=q,triggerHeld=q};
                    yield return null;player.rideControls=default;
                    if(!Sample())yield break;
                    bool identified=ally.FriendlyTarget(foe);
                    seen|=identified;
                    aimedShot|=identified&&a.shots>count;
                    if(identified&&a.shots>count&&observedFrame<0)observedFrame=Time.frameCount;
                    if(q)reticle=player.FriendlyReticle(lane);
                    if(q&&save!=null){
                        yield return new WaitForEndOfFrame();
                        save("03-Friendly-Engage");
                        if(linePhoto)lineView=FriendlyLinePhoto(save,ally,foe);
                    }
                    if(shot&&aimedShot&&gear.Shots>fired&&members[0].shots>own)break;
                }
                FriendlyReviewOK=seen&&aimedShot&&peerMove>.85f&&keys==3&&ammo>gear.Ammo&&gear.Shots>fired&&members[0].shots>own&&
                    a.shots>npc&&roundTime-start>=2&&interruptions==0&&blocked==0;
            }finally{
                player.rideControls=controls;
                // Read the actual participants before TrialPose restores their home positions.
                try{
                    string Hit(BattleMember who){
                        int attacker=who.lastDamager;
                        return attacker>=0&&attacker<who.damageTime.Length&&who.damageTime[attacker]>=start?
                            $"{attacker}@{who.damageTime[attacker]:F2}":"none";
                    }
                    Debug.Log($"MATCH FRIEND-CHECK candidate={candidateIndex} separate={separate} skipped={skipped} nearest={closest} marginM={margin:F2} engageNearest={otherAtEngage} engageMarginM={engageMargin:F2} halt={halt} abortFrame={abortFrame} interruptedBy={source} qFromFrame={issuedFrame} allyShotFrame={observedFrame} lens={lineView} {player.FriendlyInputState}");
                    Debug.Log($"MATCH FRIEND-FIRE playerHp={player.Health} allyHp={(ally?ally.Health:-1)} foeHp={(foe?foe.Health:-1)} playerHitBy={Hit(members[0])} allyHitBy={Hit(a)} foeHitBy={Hit(b)} foeShots={b.shots-foeShots} time={roundTime:F2} during=[{witness}] playerView=[{reticle}] final=[{(ally?ally.FriendlyWatch(foe):"none")}]");
                }finally{target?.Restore();guard?.Restore();}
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
