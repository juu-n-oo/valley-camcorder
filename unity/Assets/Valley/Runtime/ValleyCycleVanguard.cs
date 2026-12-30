using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        int cyclePreference=-1;
        internal static readonly bool ClassicRide=HasLaneFlag("--match-bike-classic");
        // Optional audit only. Keep two recent upright samples and latch
        // the first bad attitude, before the recovery brake obscures it.
        internal struct RideFrame {
            internal float time,speed,up,front,side,yaw,pitchRate,rollRate;
            internal float request,steer,brake,grade,clear,angle,cap,throttle,slip;
            internal int grip;
        }
        internal struct RideHistory {
            internal RideFrame before,stable,lean,now;
            internal Vector3 origin;
            internal float duration,peak,contactTime,closing;
            internal int contacts,kind;
        }
        internal sealed class RideMeters {
            internal float seconds,fast,metres,peak,power,soft,hard,free,turnTrim,pedalTrim;
            internal int raised,refitted,blocked,damaged,danger,timeout,repeat;
            internal int paired,otherExit,exits,neither,extensions,crests,rollbacks;
            internal float shortTime,shortMetres,quickTime,crestTime,trafficTime,takeUp,rollbackTime;
        }
        internal RideMeters rideMeters;
        internal RideHistory rideHistory;
        void ReadRide(float speed,float rawTurn,float rawPush,float turn,float push){
            var totals=rideMeters;
            var bike=patrolBike;
            var rigid=bike.Body;
            var rotation=rigid.rotation;
            var axis=rotation*Vector3.back;
            var right=rotation*Vector3.left;
            var spin=rigid.angularVelocity;
            int grip=0;
            for(int k=0;k<4;k++)if(bike.wheels[k].isGrounded)grip|=1<<k;
            var f=new RideFrame{
                time=Time.fixedTime,speed=speed,up=(rotation*Vector3.up).y,front=axis.y,side=right.y,
                yaw=spin.y,pitchRate=Vector3.Dot(spin,right),rollRate=Vector3.Dot(spin,axis),
                request=turn,steer=bike.Steer,brake=bike.Brake,grade=bike.Motion.Grade,
                clear=laneClear,angle=laneAngle,cap=laneLimit,throttle=push,grip=grip,
                slip=Vector3.Dot(rigid.linearVelocity,right)
            };
            float dt=Time.fixedDeltaTime;
            ref var h=ref rideHistory;
            if(h.duration==0){h.before=h.stable=f;h.origin=rigid.position;}
            h.now=f;h.duration+=dt;h.peak=Mathf.Max(h.peak,speed);
            if(f.up>=.76f){
                h.lean=default;
                if(f.time-h.stable.time>=.11f){h.before=h.stable;h.stable=f;}
            }else if(h.lean.time==0)h.lean=f;
            totals.seconds+=dt;totals.peak=Mathf.Max(totals.peak,speed);
            totals.metres+=Mathf.Max(0,speed)*dt;
            if(speed>12.8f)totals.fast+=dt;
            if(push>0)totals.power+=dt;
            if(f.brake>.8f)totals.hard+=dt;
            else if(f.brake>0)totals.soft+=dt;
            if((grip&3)==0)totals.free+=dt;
            if(rawTurn!=turn)totals.turnTrim+=dt;
            if(rawPush!=push)totals.pedalTrim+=dt;
        }
        // Slots 0..3 are firearm, wand, club, sword. Reserve a preference
        // exactly once on first mounting; recovering a dropped bike preserves it.
        internal int VanguardRole=>cyclePreference>=0?cyclePreference:(Mathf.Max(0,squadSlot)/2)%4;
        internal void VanguardAttack(int kind){
            if(passCounter!=null&&(uint)kind<4&&patrolBike)passCounter[kind]++;
            if(patrolBike&&guide&&guide.Teams)guide.StrategicView?.RecordRideAttack(this,kind);
        }
        // Match the physical wheelbase. The racks carry short bicycles,
        // so the same steering angle at jogging pace can already use up
        // the available cornering grip. Leave close passes on their own
        // envelope and never change a wheel, rigidbody or rider manually.
        bool roadPilot,cruising;
        internal bool BracedForRoad=>roadPilot;

        float passTurnLoad,passSpeed;
        internal int PassBrakes,PassTurns;
        internal void LimitPassInput(float speed,ref float push,ref float turn){
            float rawTurn=turn,rawPush=push;
            if(passTurnLoad>0&&speed>=(cruising?1.6f:2.4f)){
                // Wheel steering follows input with ~100 ms lag. Coast if
                // the actual lock is still too great for the current pace.
                bool coast=speed>=passSpeed;
                if(cruising){
                    var b=patrolBike;
                    float bound=Mathf.Atan(passTurnLoad/(speed*speed))*Mathf.Rad2Deg;
                    if(Mathf.Abs(b.Steer)>bound*1.1f+.06f)coast=true;
                    if(speed>2.6f&&(!b.wheels[0].isGrounded||!b.wheels[1].isGrounded||
                       (b.Body.rotation*Vector3.up).y<.944f))coast=true;
                }
                if(push>0&&coast){
                    push=0;
                    if(passCounter!=null)PassBrakes++;
                }
                // Preview part of the next pedal stroke while accelerating,
                // even when several physics ticks share the same input.
                float next=speed+(cruising&&push>0?Mathf.Min(1,.43f+Time.fixedDeltaTime*9):0);
                float safe=Mathf.Atan(passTurnLoad/(next*next))*Mathf.Rad2Deg;
                if(Mathf.Abs(turn)>safe){
                    turn=Mathf.Clamp(turn,-safe,safe);
                    if(passCounter!=null)PassTurns++;
                }
            }
            if(rideMeters!=null)ReadRide(speed,rawTurn,rawPush,turn,push);
        }
        internal void StartVanguard(){
            passTurnLoad=0;PassBrakes=PassTurns=0;
            rideMeters=null;
            roadPilot=cruising=false;
            if(!guide||!guide.Teams||!guide.StrategicView||!guide.StrategicView.Managed)return;
            roadPilot=!ClassicRide;
            CyclingLeg=false;rideContactUntil=rideReplan=0;tagPhase=0;tagged=false;
            ResetExitArc();
            var view=guide.StrategicView;
            if(cyclePreference<0)cyclePreference=view.RidePriority(this);
            view.RideBoarded(this);
        }
        // The actor waits during deployment. The rigidbody must wait too:
        // otherwise it rides away for several seconds with no pilot updates.
        string dispatchSite;
        float dispatchedAt,dispatchBearing;
        internal Vector3 DispatchPoint{get;private set;}
        internal bool WaitingForStart=>dispatchSite!=null&&guide&&guide.StrategicView&&
            guide.StrategicView.Managed&&!guide.StrategicView.MatchLive;
        internal void QueuePatrolDeparture(string site){
            dispatchSite=site;DispatchPoint=patrolBike.transform.position;
            dispatchedAt=Time.time;dispatchBearing=0;
        }
        void LeaveGate(ValleyBicycle bike,Vector3 forward,bool emergency,bool fighting,float turn,float limit){
            string site=dispatchSite;dispatchSite=null;
            // Reuse the player's rollout only after normal mounting, a fresh
            // wheel scan and another check for crossing traffic. If blocked,
            // the pilot starts from rest through the normal controls.
            string result=fighting?"combat":bike.Speed>=.5f?"moving":laneClear<6?"short":
                limit<5?"limit":Mathf.Abs(turn)>15?"turn":bike.transform.up.y<=.92f?"lean":
                emergency?"brake":!bike.Ready||bike.Dismounting||bike.Pilot!=this||!bike.CanRide?"unfit":
                (bike.transform.position-DispatchPoint).sqrMagnitude>=.36f?"drift":
                !guide.StrategicView.LaunchClear(site,bike.transform.position,forward,this)?"blocked":"roll";
            if(result=="roll")bike.LaunchFromHQ();
            guide.StrategicView.RideDeparture(this,result,turn,laneClear,limit,dispatchBearing,
                Time.time-dispatchedAt,arcTrials,Time.time<cycleEscapeUntil);
        }
        internal bool CyclingLeg;
        float rideContactUntil,rideReplan;
        Vector3 arcOrigin,escapeAxis;
        float arcSince,cycleEscapeUntil;
        int arcTrials,previousExit;
        void ResetExitArc(){
            arcOrigin=patrolBike.transform.position;arcSince=Time.time;
            cycleEscapeUntil=0;arcTrials=previousExit=0;
        }
        // A short reverse repeatedly followed by the same turn never reaches a
        // continuous low-speed timeout. Measure displacement in the world too.
        bool ExitArc(Vector3 forward,bool arrived,bool fighting,ref Vector3 delta){
            float now=Time.time;
            // The staging clock can run while the bicycle is held at
            // the depot. Waiting for deployment isn't a failed drive.
            // Begin measuring displacement when the pilot takes control.
            if(roadPilot&&dispatchSite!=null){ResetExitArc();return false;}
            if(arrived||fighting||delta.sqrMagnitude<9||
                Vector3.ProjectOnPlane(patrolBike.transform.position-arcOrigin,Vector3.up).sqrMagnitude>12.25f){
                ResetExitArc();return false;
            }
            if(now<backUntil)return false;
            if(now<cycleEscapeUntil){
                delta=escapeAxis*6;return false;
            }
            // A stationary rider has a 6.4 s low-speed window. Waiting
            // another 5.65 s to inspect the other side can miss it entirely.
            float delay=roadPilot&&blockedRide>2.75f?3.3f:5.65f;
            if(now-arcSince<delay||patrolBike.Body.linearVelocity.sqrMagnitude>1.44f)return false;
            if(arcTrials>=2)return true;
            int sign=previousExit!=0?-previousExit:((rosterOrder+arcTrials)&1)==0?1:-1;
            arcTrials++;arcSince=now;
            if(!CycleGround(patrolBike.transform.position,out var ground))return false;
            // Use the same curvature as the low-speed lane planner. These
            // short probes only choose a goal. Normal steering, ground and
            // crossing-traffic checks must pass again before the rider moves.
            float arc=roadPilot?Mathf.Clamp(2.7f+Mathf.Max(0,patrolBike.Speed)*.48f,3,7):2.4f;
            const float length=2.72f;
            bool first=LaneDistance(ground.point,forward,sign*71,arc,length,out float risk)>=length-.01f;
            if(roadPilot){
                bool other=LaneDistance(ground.point,forward,-sign*71,arc,length,out float opposing)>=length-.01f;
                if(rideMeters!=null)rideMeters.paired++;
                // If both sides were clear, favour continuing towards the
                // objective on the gentler surface. Never keep selecting a
                // previously unproductive side on the second attempt.
                if(other&&previousExit==0){
                    var lateral=Vector3.Cross(Vector3.up,forward);
                    float toward=Vector3.Dot(delta.normalized,lateral)*sign;
                    if(!first||opposing+toward*.62f<risk){
                        if(!first&&rideMeters!=null)rideMeters.otherExit++;
                        sign=-sign;first=true;
                    }
                }
                if(!first&&!other&&rideMeters!=null)rideMeters.neither++;
            }
            if(first){
                if(roadPilot)previousExit=sign;
                if(rideMeters!=null)rideMeters.exits++;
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
        internal ValleyCharacterDemo.RideMeters LiftMeter(ValleyCharacterDemo actor){
            if(riderStats==null||!MatchLive)return null;
            var m=Member(actor);
            return m==null?null:riderStats[m.team].drive;
        }
        internal void RideBoarded(ValleyCharacterDemo actor){
            var m=Member(actor);
            if(m==null)return;
            m.nextOrder=0;
            if(riderStats!=null){
                var group=riderStats[m.team];
                group.mounts++;
                actor.rideMeters=group.drive;
                actor.rideHistory=default;
            }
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
        internal void RideDeparture(ValleyCharacterDemo actor,string result,float bend,float clear,float limit,
            float bearing,float wait,int attempts,bool escape){
            if(riderStats==null||!MatchLive)return;
            var m=Member(actor);if(m==null)return;
            var group=riderStats[m.team];group.departed++;
            if(result=="roll")group.rolling++;
            if(rideStarts<rideStartLog.Length)rideStartLog[rideStarts]=new RideStart{
                side=m.team,slot=m.index,cause=result,at=roundTime,bend=bend,space=clear,cap=limit,
                bearing=bearing,wait=wait,attempts=attempts,escape=escape
            };
            rideStarts++;
        }
        internal void RideRecovered(ValleyCharacterDemo actor){
            if(riderStats!=null&&MatchLive)riderStats[TeamOf(actor)].regained++;
        }
        internal void RideExit(ValleyCharacterDemo actor,bool safe,bool arrival,bool interrupted,
            ValleyCharacterDemo.BikeBalance reason=ValleyCharacterDemo.BikeBalance.Free){
            if(riderStats==null||!MatchLive)return;
            var member=Member(actor);if(member==null)return;
            var group=riderStats[member.team];
            if(interrupted){
                group.forced++;
                if(rideLosses<lostRides.Length&&actor.patrolBike){
                    var rigid=actor.patrolBike.Body;
                    lostRides[rideLosses]=new RideLoss{
                        side=member.team,slot=member.index,role=actor.VanguardRole,at=roundTime,
                        health=actor.Health,operable=actor.patrolBike.CanRide&&!actor.patrolBike.NeedsService,
                        point=rigid.position,up=(rigid.rotation*Vector3.up).y,reason=reason,log=actor.rideHistory
                    };
                }
                rideLosses++;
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
            ref var log=ref rider.rideHistory;
            log.contacts++;log.kind=kind;log.contactTime=Time.fixedTime;log.closing=0;
            for(int k=0;k<collision.contactCount;k++)
                log.closing=Mathf.Max(log.closing,Mathf.Abs(Vector3.Dot(collision.relativeVelocity,collision.GetContact(k).normal)));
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
        // Capture during the run with no per-frame allocations. Format
        // the bounded log after frame sampling has stopped. Grip bits are
        // 1 front, 2 rear, 4 and 8 the additional training wheels.
        struct RideStart {
            internal int side,slot;
            internal string cause;
            internal float at,bend,space,cap,bearing,wait;
            internal int attempts;
            internal bool escape;
        }
        struct RideLoss {
            internal int side,slot,role,health;
            internal bool operable;
            internal ValleyCharacterDemo.BikeBalance reason;
            internal Vector3 point;
            internal float at,up;
            internal ValleyCharacterDemo.RideHistory log;
        }
        int rideStarts,rideLosses;
        RideStart[] rideStartLog;
        RideLoss[] lostRides;
        void ReportRideLog(int round){
            for(int k=0;k<Mathf.Min(rideStarts,rideStartLog.Length);k++){
                var a=rideStartLog[k];
                Debug.Log($"MATCH RIDE START round={round} side={a.side} slot={a.slot} t={a.at:F1} decision={a.cause} waitS={a.wait:F2} escapeTries={a.attempts} escaping={a.escape} desiredDeg={a.bearing:F1} turnDeg={a.bend:F1} clearM={a.space:F1} capMps={a.cap:F1}");
            }
            for(int k=0;k<Mathf.Min(rideLosses,lostRides.Length);k++){
                var e=lostRides[k];var log=e.log;var a=log.before;
                var f=log.lean.time>0?log.lean:log.now;
                string tilt=log.lean.time<=0?"none":Mathf.Abs(f.side)>Mathf.Abs(f.front)?"side":f.front<0?"noseDown":"noseUp";
                string hit=log.contacts>0?rideChecks[log.kind]:"none";
                float delay=log.contacts>0?f.time-log.contactTime:-1;
                string why=e.reason==ValleyCharacterDemo.BikeBalance.Free?"Forced":e.reason.ToString();
                float advance=log.duration>0?Vector3.Distance(e.point,log.origin):0;
                Debug.Log($"MATCH RIDE LOSS round={round} side={e.side} slot={e.slot} role={e.role} t={e.at:F2} reason={why} operable={e.operable} health={e.health} tilt={tilt} pos={e.point:F2}"+
                    $" deltaM={advance:F1} ridingS={log.duration:F2} valid={log.duration>0} peakMps={log.peak:F2} endUp={e.up:F2} preS={f.time-a.time:F2}"+
                    $" speed={a.speed:F2} steer={a.steer:F2} request={a.request:F2} throttle={a.throttle:F0} brake={a.brake:F2} grade={a.grade:F3} wheels={a.grip} slip={a.slip:F2}"+
                    $" clear={a.clear:F2} turn={a.angle:F1} laneCap={a.cap:F1} onsetMps={f.speed:F2}"+
                    $" onsetSteer={f.steer:F2} onsetBrake={f.brake:F2} onsetWheels={f.grip} onsetUp={f.up:F2} frontY={f.front:F2} sideY={f.side:F2}"+
                    $" spinYPR={f.yaw:F2},{f.pitchRate:F2},{f.rollRate:F2} contacts={log.contacts} lastHit={hit} closing={log.closing:F2} hitToOnsetS={delay:F2}");
            }
            if(rideStarts>rideStartLog.Length||rideLosses>lostRides.Length)
                Debug.Log($"MATCH RIDE LIMIT starts={rideStarts}/{rideStartLog.Length} losses={rideLosses}/{lostRides.Length}");
        }
        sealed class CycleCounts {
            internal readonly ValleyCharacterDemo.RideMeters drive=new();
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
            rideStartLog=null;lostRides=null;rideStarts=rideLosses=0;
            if(!BattleRules.Has("--match-vanguard"))return;
            rideStartLog=new RideStart[64];lostRides=new RideLoss[96];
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
            ReportRideLog(round);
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
                var d=s.drive;
                Debug.Log($"MATCH RIDE CONTROL round={round} side={side.name} driver={(ValleyCharacterDemo.ClassicRide?"180":"181")} ridingS={d.seconds:F2} forwardM={d.metres:F1} peakFixedMps={d.peak:F2} above12p8S={d.fast:F2} pedalS={d.power:F2} softS={d.soft:F2} hardS={d.hard:F2} airborneS={d.free:F2} trimTurnS={d.turnTrim:F2} trimPowerS={d.pedalTrim:F2}");
                Debug.Log($"MATCH RIDE ROAD round={round} side={side.name} pairs={d.paired} alternate={d.otherExit} bothBlocked={d.neither} exits={d.exits} extensions={d.extensions} approachS={d.shortTime:F2} approachM={d.shortMetres:F2} quickS={d.quickTime:F2} yieldS={d.trafficTime:F2} crestBrakeS={d.crestTime:F2} crestCoast={d.crests} pedalJoinS={d.takeUp:F2} rollbacks={d.rollbacks} reverseBrakeS={d.rollbackTime:F2}");
                Debug.Log($"MATCH RIDE RESCUE round={round} side={side.name} lifts={d.raised} remounts={d.refitted} noSpace={d.blocked} unfit={d.damaged} threat={d.danger} timeout={d.timeout} repeat={d.repeat}");
                Debug.Log($"MATCH RIDE DEPOT round={round} side={side.name} departed={s.departed} rolling={s.rolling} parked={s.parked} stalled={s.stalled} unsafeExit={s.unsafeExit} forced={s.forced}");
                Debug.Log($"MATCH RIDE BALANCE round={round} side={side.name} regained={s.regained} rolled={s.rolled} stoppedTilt={s.leanStopped} water={s.submerged} otherForced={s.forced-s.rolled-s.leanStopped-s.submerged}");
                Debug.Log($"MATCH VANGUARD round={round} side={side.name} funds={InitialFunds} peakMps={s.peak:F2} scoutMps={s.peakScout:F2} armorMps={s.peakHull:F2} price={Rules.cyclePrice} paid={s.issued} mounts={s.mounts} sweeps={s.sweeps} firstBike={s.firstPost:F2} at={s.firstId??"-"} firstFoot={s.firstFoot:F2} firstMotor={s.firstMotor:F2} firstAttack={s.firstAttack:F2} gun={s.attacks[0]} wand={s.attacks[1]} club={s.attacks[2]} sword={s.attacks[3]}");
            }
        }
    }
}
