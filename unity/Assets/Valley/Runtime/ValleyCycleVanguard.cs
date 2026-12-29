using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        int cyclePreference=-1;
        // Slots 0..3 are firearm, wand, club, sword. Reserve a preference
        // exactly once on first mounting; recovering a dropped bike preserves it.
        internal int VanguardRole=>cyclePreference>=0?cyclePreference:(Mathf.Max(0,squadSlot)/2)%4;
        internal void VanguardAttack(int kind){
            if(passCounter!=null&&(uint)kind<4&&patrolBike)passCounter[kind]++;
            if(patrolBike&&guide&&guide.Teams)guide.StrategicView?.RecordRideAttack(this,kind);
        }
        // A render frame can span several physics ticks. Keep an NPC's
        // single-handed turn within its planned lateral acceleration as
        // the wheels pick up speed. Never set the velocity or the bank.
        float passTurnLoad,passSpeed;
        internal int PassBrakes,PassTurns;
        internal void LimitPassInput(float speed,ref float push,ref float turn){
            if(passTurnLoad<=0||speed<2.4f)return;
            if(push>0&&speed>=passSpeed){
                push=0;
                if(passCounter!=null)PassBrakes++;
            }
            float safe=Mathf.Atan(passTurnLoad/(speed*speed))*Mathf.Rad2Deg;
            if(Mathf.Abs(turn)<=safe)return;
            turn=Mathf.Clamp(turn,-safe,safe);
            if(passCounter!=null)PassTurns++;
        }
        internal void StartVanguard(){
            passTurnLoad=0;PassBrakes=PassTurns=0;
            if(!guide||!guide.Teams||!guide.StrategicView||!guide.StrategicView.Managed)return;
            CyclingLeg=false;rideContactUntil=rideReplan=0;tagPhase=0;tagged=false;
            ResetExitArc();
            var view=guide.StrategicView;
            if(cyclePreference<0)cyclePreference=view.RidePriority(this);
            view.RideBoarded(this);
        }
        // The actor waits during deployment. The rigidbody must wait too:
        // otherwise it rides away for several seconds with no pilot updates.
        string dispatchSite;
        internal Vector3 DispatchPoint{get;private set;}
        internal bool WaitingForStart=>dispatchSite!=null&&guide&&guide.StrategicView&&
            guide.StrategicView.Managed&&!guide.StrategicView.MatchLive;
        internal void QueuePatrolDeparture(string site){
            dispatchSite=site;DispatchPoint=patrolBike.transform.position;
        }
        void LeaveGate(ValleyBicycle bike,Vector3 forward,bool clear){
            string site=dispatchSite;dispatchSite=null;
            // Reuse the player's rollout only after normal mounting, a fresh
            // wheel scan and another check for crossing traffic. If blocked,
            // the pilot starts from rest through the normal controls.
            bool launch=clear&&bike.Ready&&!bike.Dismounting&&bike.Pilot==this&&bike.CanRide&&
                (bike.transform.position-DispatchPoint).sqrMagnitude<.36f&&
                guide.StrategicView.LaunchClear(site,bike.transform.position,forward,this);
            if(launch)bike.LaunchFromHQ();
            guide.StrategicView.RideDeparture(this,launch);
        }
        internal bool CyclingLeg;
        float rideContactUntil,rideReplan;
        Vector3 arcOrigin,escapeAxis;
        float arcSince,cycleEscapeUntil;
        int arcTrials;
        void ResetExitArc(){
            arcOrigin=patrolBike.transform.position;arcSince=Time.time;
            cycleEscapeUntil=0;arcTrials=0;
        }
        // A short reverse repeatedly followed by the same turn never reaches a
        // continuous low-speed timeout. Measure displacement in the world too.
        bool ExitArc(Vector3 forward,bool arrived,bool fighting,ref Vector3 delta){
            float now=Time.time;
            if(arrived||fighting||delta.sqrMagnitude<9||
                Vector3.ProjectOnPlane(patrolBike.transform.position-arcOrigin,Vector3.up).sqrMagnitude>12.25f){
                ResetExitArc();return false;
            }
            if(now<backUntil)return false;
            if(now<cycleEscapeUntil){
                delta=escapeAxis*6;return false;
            }
            if(now-arcSince<5.65f||patrolBike.Body.linearVelocity.sqrMagnitude>1.44f)return false;
            if(arcTrials>=2)return true;
            // Try each side at most once. No forced movement: use the normal
            // terrain, rear clearance, traffic and current steering checks.
            float sign=((rosterOrder+arcTrials)&1)==0?1:-1;
            arcTrials++;arcSince=now;
            if(!CycleGround(patrolBike.transform.position,out var ground))return false;
            if(LaneDistance(ground.point,forward,sign*71,2.4f,2.72f,out _)>=2.68f){
                escapeAxis=Quaternion.AngleAxis(sign*71,Vector3.up)*forward;
                cycleEscapeUntil=now+2.72f;
                delta=escapeAxis*6;laneAge=routeDue=blockedRide=0;
                FieldTrace.Note(this,"cycleExitArc");
            }
            return false;
        }
        internal void RecordRoadImpact(Collision collision){
            if(guide&&guide.Teams&&guide.StrategicView)guide.StrategicView.RecordRiderCollision(this,collision);
        }
        bool RideDestination(bool visible,float gap,float rise){
            if(visible)rideContactUntil=Time.time+1.65f;
            if(Mathf.Abs(rise)>3&&gap<10)return true;
            // Do not end an attack pass when the front wheel reaches the
            // enemy. Brief occlusion or turning past a target isn't parking.
            if(visible||Time.time<rideContactUntil)return false;
            if(gap>7)return false;
            if(CyclingLeg){
                var member=guide.StrategicView.Member(this);
                if(member!=null&&Time.time>=rideReplan){member.nextOrder=0;rideReplan=Time.time+.47f;}
                return false;
            }
            return gap<Mathf.Clamp(taskRange,.95f,3.3f);
        }
    }

    public sealed partial class ValleyStrategicView {
        // Cross the neutral perimeter before turning. Only choose a sweep
        // inside an unobstructed capture zone on the rider's current floor.
        bool RideSweep(ValleyCharacterDemo unit,BattleMember member,ref Vector3 aim,ref float range){
            if(!Rules.Posts||(uint)member.task>=objectives.Count||member.item>=0||
                unit.RoomAssault||unit.Swimming||
                member.duty is not (BattleDuty.Attack or BattleDuty.Capture or BattleDuty.Reinforce or BattleDuty.Defend))return false;
            var post=objectives[member.task];
            float radius=post.interiorRadius;
            if(post.home||post.disabled||post.locked||radius<5.5f)return false;
            var here=unit.Position;
            var radial=Vector3.ProjectOnPlane(here-post.point,Vector3.up);
            if(radial.sqrMagnitude>post.radius*post.radius)return true;
            if(!EligiblePost(post,here))return false;
            var forward=Vector3.ProjectOnPlane(unit.patrolBike.Forward,Vector3.up).normalized;
            bool centre=radial.sqrMagnitude<3;
            var across=centre?forward:radial.normalized;
            float sign=Vector3.Dot(Vector3.Cross(Vector3.up,across),forward)>=0?1:-1;
            float best=float.NegativeInfinity;
            Vector3 chosen=default;
            for(int k=0;k<4;k++){
                float arc=centre?24+44*(k/2):76+37*(k/2);
                var ray=Quaternion.AngleAxis((k%2==0?sign:-sign)*arc,Vector3.up)*across;
                if(!SafeZonePad(post.point+ray*(radius*.62f),out var pad)||
                    Mathf.Abs(pad.y-here.y)>1.1f||!EligiblePost(post,pad)||
                    ClosedToControl(here+Vector3.up*.8f,pad+Vector3.up*.8f))continue;
                var step=Vector3.ProjectOnPlane(pad-here,Vector3.up);
                if(step.sqrMagnitude<4)continue;
                float score=Vector3.Dot(forward,step.normalized)-.19f*CanopyLoss(here+Vector3.up,pad+Vector3.up);
                if(score<=best)continue;
                best=score;chosen=pad;
                if(best>.9f)break;
            }
            if(float.IsNegativeInfinity(best))return false;
            aim=chosen;range=.82f;
            if(riderStats!=null)riderStats[member.team].sweeps++;
            return true;
        }
        readonly int[] waveOfRiders=new int[ValleyPlayer.PatrolCapacity+1];
        internal int RidePriority(ValleyCharacterDemo actor){
            int side=TeamOf(actor);
            return side>=0&&side<waveOfRiders.Length?waveOfRiders[side]++%4:0;
        }
        internal void RideBoarded(ValleyCharacterDemo actor){
            var m=Member(actor);
            if(m==null)return;
            m.nextOrder=0;
            if(riderStats!=null)riderStats[m.team].mounts++;
        }
        bool startsStable=true;
        void CheckStartPositions(){
            startsStable=true;
            if(riderStats==null)return;
            int count=0;float drift=0;
            for(int i=1;i<=Rules.Players;i++){
                var actor=Actor(i);
                if(!actor||!actor.patrolBike)continue;
                var bike=actor.patrolBike;
                count++;
                drift=Mathf.Max(drift,Vector3.Distance(bike.transform.position,actor.DispatchPoint));
                startsStable&=actor.WaitingForStart&&bike.Pilot==actor&&!bike.Ready&&
                    bike.Body.constraints==RigidbodyConstraints.FreezeAll;
            }
            startsStable&=drift<.08f;
            Debug.Log($"MATCH START LINE count={count} driftM={drift:F3} held={startsStable}");
        }
        internal void RideDeparture(ValleyCharacterDemo actor,bool rolling){
            if(riderStats==null||!MatchLive)return;
            var group=riderStats[TeamOf(actor)];group.departed++;
            if(rolling)group.rolling++;
        }
        internal void RideRecovered(ValleyCharacterDemo actor){
            if(riderStats!=null&&MatchLive)riderStats[TeamOf(actor)].regained++;
        }
        internal void RideExit(ValleyCharacterDemo actor,bool safe,bool arrival,bool interrupted,
            ValleyCharacterDemo.BikeBalance reason=ValleyCharacterDemo.BikeBalance.Free){
            if(riderStats==null||!MatchLive)return;
            var group=riderStats[TeamOf(actor)];
            if(interrupted){
                group.forced++;
                switch(reason){
                    case ValleyCharacterDemo.BikeBalance.Down:group.rolled++;break;
                    case ValleyCharacterDemo.BikeBalance.Stuck:group.leanStopped++;break;
                    case ValleyCharacterDemo.BikeBalance.Water:group.submerged++;break;
                }
            }
            else if(!safe)group.unsafeExit++;
            else if(arrival)group.parked++;
            else group.stalled++;
        }
        internal void RecordRideAttack(ValleyCharacterDemo actor,int kind){
            if(riderStats==null||!MatchLive||(uint)kind>=4)return;
            var s=riderStats[TeamOf(actor)];
            s.attacks[kind]++;
            if(s.firstAttack<0)s.firstAttack=roundTime;
        }
        // Each event opens a six-second window on a specific rider+bicycle.
        // Repeated contacts within a window do not restart the timer. A rider
        // ejection, replacement bike or death never counts as forward progress.
        struct FollowUp {
            internal ValleyBicycle bike;
            internal int team;
            internal float due;
            internal Vector3 from;
        }
        const int rideKinds=7;
        static readonly string[] rideChecks={"reverse","wall","moving","grade","riderLoss","bikeHit","contact"};
        FollowUp[] follow;
        internal void RecordRiderCollision(ValleyCharacterDemo rider,Collision collision){
            if(riderStats==null||!MatchLive||collision.contactCount==0)return;
            var c=collision.collider;
            bool wall=false;
            for(int i=0;i<collision.contactCount;i++)
                if(Mathf.Abs(collision.GetContact(i).normal.y)<.42f){wall=true;break;}
            int kind=c.attachedRigidbody||c.GetComponentInParent<ValleyCharacterDemo>()?2:wall?1:6;
            BeginRecovery(rider,kind);
        }
        void BeginRecovery(ValleyCharacterDemo rider,int kind){
            if(follow==null||!rider||!MatchLive||!rider.patrolBike)return;
            var who=Member(rider);if(who==null||who.dead)return;
            ref var window=ref follow[who.index*rideKinds+kind];
            if(window.due>0)return;
            var b=rider.patrolBike;
            window.team=who.team;window.bike=b;window.due=roundTime+6;window.from=b.transform.position;
            riderStats[who.team].started[kind]++;
        }
        void CheckRiders(){
            if(follow==null)return;
            for(int i=1;i<=Rules.Players;i++){
                var unit=Alive(i)?Actor(i):null;
                var bike=unit?unit.patrolBike:null;
                if(unit&&unit.armor&&unit.armor.DrivesMatchVehicle(unit)){
                    var group=riderStats[members[i].team];
                    if(unit.armor.Scout)group.peakScout=Mathf.Max(group.peakScout,unit.armor.Speed);
                    else group.peakHull=Mathf.Max(group.peakHull,unit.armor.Speed);
                }
                if(bike&&bike.Ready&&!bike.Dismounting){
                    if(bike.Speed<-.28f)BeginRecovery(unit,0);
                    if(bike.SteepWheel())BeginRecovery(unit,3);
                    var r=riderStats[members[i].team];r.peak=Mathf.Max(r.peak,bike.Speed);
                    ref var sample=ref r.roles[unit.VanguardRole];
                    sample.seated++;
                    if(unit.PassSaw)sample.visible++;
                    if(bike.Speed>1)sample.moving++;
                    if(bike.Speed>12.8f)sample.fast++;
                    if(unit.PassGear==1)sample.winding++;
                }
                for(int k=0;k<rideKinds;k++){
                    ref var w=ref follow[i*rideKinds+k];if(w.due<=0)continue;
                    var s=riderStats[w.team];
                    if(!bike||bike!=w.bike||!bike.CanRide||bike.Dismounting){
                        s.left[k]++;w=default;continue;
                    }
                    var changed=bike.transform.position-w.from;
                    changed.y=0;
                    if(bike.Speed>.9f&&changed.sqrMagnitude>=4&&Vector3.Dot(changed,bike.Forward)>1){
                        s.resumed[k]++;w=default;
                    }else if(roundTime>=w.due){s.expired[k]++;w=default;}
                }
            }
        }
        struct RoleSample {
            internal int seated,moving,visible,fast,winding;
        }
        sealed class CycleCounts {
            internal readonly RoleSample[] roles=new RoleSample[4];
            internal readonly int[] started=new int[rideKinds],left=new int[rideKinds],
                expired=new int[rideKinds],resumed=new int[rideKinds];
            internal float peak,peakScout,peakHull;
            internal int mounts,issued,sweeps,departed,rolling,forced,unsafeExit,parked,stalled;
            internal int regained,rolled,leanStopped,submerged;
            internal readonly int[] attacks=new int[4];
            internal float firstAttack=-1,firstPost=-1,firstFoot=-1,firstMotor=-1;
            internal string firstId;
        }
        CycleCounts[] riderStats;
        // Only allocate the active teams × sites when a vanguard review starts.
        // Keep arrival order even when an ally has already completed capture.
        struct Reach {
            internal int pedal,foot,driver;
        }
        Reach[] approachTimes;
        void BeginApproachReview(){
            if(riderStats!=null&&Rules.Posts)approachTimes=new Reach[sides.Length*objectives.Count];
        }
        void ResetCycleCounts(){
            System.Array.Clear(waveOfRiders,0,waveOfRiders.Length);
            riderStats=null;follow=null;approachTimes=null;
            if(!BattleRules.Has("--match-vanguard"))return;
            follow=new FollowUp[waveOfRiders.Length*rideKinds];
            riderStats=new CycleCounts[waveOfRiders.Length];
            for(int i=0;i<riderStats.Length;i++)riderStats[i]=new CycleCounts();
        }
        internal void CountCycleBuy(ValleyCharacterDemo actor){
            if(actor&&riderStats!=null)riderStats[TeamOf(actor)].issued++;
        }
        void RiderEntered(int i,int k){
            if(riderStats==null||i==0||k<0)return;
            var a=Actor(i);
            var post=objectives[k];
            if(post.home||!a)return;
            if(approachTimes!=null){
                ref var reached=ref approachTimes[members[i].team*objectives.Count+k];
                if(a.patrolBike){if(reached.pedal==0)reached.pedal=elapsedTicks;}
                else if(a.armor){if(reached.driver==0)reached.driver=elapsedTicks;}
                else if(reached.foot==0)reached.foot=elapsedTicks;
            }
            if(post.owner==members[i].team)return;
            var s=riderStats[members[i].team];
            if(a.patrolBike){
                if(s.firstPost<0){s.firstPost=roundTime;s.firstId=post.id;}
            }else if(a.armor){
                if(s.firstMotor<0)s.firstMotor=roundTime;
            }else if(s.firstFoot<0)s.firstFoot=roundTime;
        }
        void ReportCycles(int round){
            if(riderStats==null)return;
            foreach(var side in sides){
                var s=riderStats[side.id];
                if(approachTimes!=null)for(int k=0;k<objectives.Count;k++){
                    var a=approachTimes[side.id*objectives.Count+k];
                    if(a.pedal==0&&a.driver==0&&a.foot==0)continue;
                    Debug.Log($"MATCH ARRIVAL round={round} side={side.name} site={objectives[k].id} bikeTick={a.pedal} footTick={a.foot} motorTick={a.driver}");
                }
                for(int k=0;k<rideKinds;k++){
                    int pending=s.started[k]-s.resumed[k]-s.left[k]-s.expired[k];
                    Debug.Log($"MATCH RIDE CHECK round={round} side={side.name} kind={rideChecks[k]} samples={s.started[k]} recovered={s.resumed[k]} ejectedOrLeft={s.left[k]} stopped={s.expired[k]} pending={pending}");
                }
                for(int role=0;role<s.roles.Length;role++){
                    var sample=s.roles[role];
                    Debug.Log($"MATCH RIDE ROLE round={round} side={side.name} role={role} seated={sample.seated} moving={sample.moving} openPace={sample.fast} visible={sample.visible} wandPose={sample.winding}");
                }
                Debug.Log($"MATCH RIDE DEPOT round={round} side={side.name} departed={s.departed} rolling={s.rolling} parked={s.parked} stalled={s.stalled} unsafeExit={s.unsafeExit} forced={s.forced}");
                Debug.Log($"MATCH RIDE BALANCE round={round} side={side.name} regained={s.regained} rolled={s.rolled} stoppedTilt={s.leanStopped} water={s.submerged} otherForced={s.forced-s.rolled-s.leanStopped-s.submerged}");
                Debug.Log($"MATCH VANGUARD round={round} side={side.name} funds={InitialFunds} peakMps={s.peak:F2} scoutMps={s.peakScout:F2} armorMps={s.peakHull:F2} price={Rules.cyclePrice} paid={s.issued} mounts={s.mounts} sweeps={s.sweeps} firstBike={s.firstPost:F2} at={s.firstId??"-"} firstFoot={s.firstFoot:F2} firstMotor={s.firstMotor:F2} firstAttack={s.firstAttack:F2} gun={s.attacks[0]} wand={s.attacks[1]} club={s.attacks[2]} sword={s.attacks[3]}");
            }
        }
    }
}
