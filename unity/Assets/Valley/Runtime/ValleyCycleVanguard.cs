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
        internal void StartVanguard(){
            if(!guide||!guide.Teams||!guide.StrategicView||!guide.StrategicView.Managed)return;
            CyclingLeg=false;rideContactUntil=rideReplan=0;tagPhase=0;tagged=false;
            ResetExitArc();
            var view=guide.StrategicView;
            if(cyclePreference<0)cyclePreference=view.RidePriority(this);
            view.RideBoarded(this);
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
                if(unit&&unit.armor&&unit.armor.Ready){
                    var group=riderStats[members[i].team];
                    if(unit.armor.Scout)group.peakScout=Mathf.Max(group.peakScout,unit.armor.Speed);
                    else group.peakHull=Mathf.Max(group.peakHull,unit.armor.Speed);
                }
                if(bike&&bike.Ready&&!bike.Dismounting){
                    if(bike.Speed<-.28f)BeginRecovery(unit,0);
                    if(bike.SteepWheel())BeginRecovery(unit,3);
                    var r=riderStats[members[i].team];r.peak=Mathf.Max(r.peak,bike.Speed);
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
        sealed class CycleCounts {
            internal readonly int[] started=new int[rideKinds],left=new int[rideKinds],
                expired=new int[rideKinds],resumed=new int[rideKinds];
            internal float peak,peakScout,peakHull;
            internal int mounts,issued;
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
                Debug.Log($"MATCH VANGUARD round={round} side={side.name} funds={InitialFunds} peakMps={s.peak:F2} scoutMps={s.peakScout:F2} armorMps={s.peakHull:F2} price={Rules.cyclePrice} paid={s.issued} mounts={s.mounts} firstBike={s.firstPost:F2} at={s.firstId??"-"} firstFoot={s.firstFoot:F2} firstMotor={s.firstMotor:F2} firstAttack={s.firstAttack:F2} gun={s.attacks[0]} wand={s.attacks[1]} club={s.attacks[2]} sword={s.attacks[3]}");
            }
        }
    }
}
