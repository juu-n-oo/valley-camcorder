using System;
using UnityEngine;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal ValleyStrategicView.NaturalAudit MatchObserver;
        // Only --match-natural --match-patrol installs an observer. Keep a
        // single winning interval and log it with the normal end-of-run data.
        string movePart;
        double moveStamp;
        internal string SlowMovePart;
        internal double SlowMoveMs;
        void BeginMoveWatch(double at){
            movePart="supply";moveStamp=at;
            SlowMovePart=null;SlowMoveMs=0;
        }
        void MoveStage(double now,string next){
            double cost=(now-moveStamp)*1000;
            if(cost>SlowMoveMs){SlowMoveMs=cost;SlowMovePart=movePart;}
            movePart=next;moveStamp=now;
        }
        internal void MoveStage(string next){
            if(movePart!=null)MoveStage(Time.realtimeSinceStartupAsDouble,next);
        }
    }
    public sealed partial class ValleyPlayer {
        internal Wallet ReviewWallet(int member)=>member>0&&member<=soldiers.Length?soldiers[member-1]:account;
    }
    public sealed partial class ValleyStrategicView {
        internal NaturalAudit EconomyReview;
        // Only allocated by --match-review --match-natural. One wall-clock sample
        // per rendered frame, regardless of time scaling or fixed-step catchup.
        internal sealed class NaturalAudit {
            readonly bool tracePatrol=BattleRules.Has("--match-patrol");
            // Fixed-size diagnostic storage. The callback is bound only for
            // --match-natural --match-patrol. No logging inside the timed span.
            struct SlowPatrol {
                internal int frame,member,mount,focus,cut,intervalEnd;
                internal float at;
                internal Vector3 point;
                internal ValleyCharacterDemo.MatchState action;
                internal double cost,move,stride,pose,frameMs,stepMs;
                internal string step;
            }
            SlowPatrol[] slow;
            int nSlow,nextCut=-1;
            int timedAgents,spikes,agentFrame,heavyFrame;
            double agentMs,heaviestMs;
            internal void SamplePatrol(ValleyCharacterDemo unit){
                if(slow==null)return;
                int frame=Time.frameCount;
                if(agentFrame!=frame){agentMs=0;agentFrame=frame;}
                agentMs+=unit.PatrolMs;
                if(agentMs>heaviestMs){heaviestMs=agentMs;heavyFrame=frame;}
                ++timedAgents;
                if(unit.PatrolMs>5)spikes++;
                if(nSlow==slow.Length&&unit.PatrolMs<=slow[nSlow-1].cost)return;
                int j=Math.Min(nSlow++,slow.Length-1);
                if(nSlow>slow.Length)nSlow=slow.Length;
                while(j>0&&slow[j-1].cost<unit.PatrolMs){slow[j]=slow[j-1];j--;}
                slow[j]=new SlowPatrol{
                    frame=frame,member=unit.MatchSlot+1,mount=unit.armor?2:unit.patrolBike?1:0,
                    focus=tracked,cut=nextCut,at=game.roundTime,point=unit.Position,action=unit.State,
                    cost=unit.PatrolMs,move=unit.MoveMs,stride=unit.StrideMs,pose=unit.PoseMs,
                    step=unit.MoveMs>0?unit.SlowMovePart:null,stepMs=unit.MoveMs>0?unit.SlowMoveMs:0
                };
            }
            void ReportPatrol(){
                ValleyEntryReview.EndListen();
                ValleyCharacterDemo.FinishLaneTests();
                ValleyCharacterDemo.FinishPanelTests();
                if(slow==null)return;
                for(int i=1;i<=game.Rules.Players;i++){
                    var unit=game.Actor(i);
                    if(!unit||unit.MatchObserver!=this)continue;
                    unit.MatchObserver=null;unit.MeasurePatrol=false;
                }
                Debug.Log($"MATCH PATROL round={round} samples={timedAgents} over5={spikes} busiest={heavyFrame} aggregate={heaviestMs:F2}");
                for(int i=0;i<nSlow;i++){
                    var p=slow[i];
                    Debug.Log($"MATCH AGENT round={round} frame={p.frame} intervalEnd={p.intervalEnd} ms={p.cost:F2} move={p.move:F2} stride={p.stride:F2} pose={p.pose:F2} interval={p.frameMs:F2} id={p.member} mount={p.mount} state={p.action} xyz={p.point:F2} t={p.at:F2} focus={p.focus} lastCut={p.cut} step={p.step??"-"} stepMs={p.stepMs:F3}");
                }
                slow=null;
            }
            sealed class Distribution {
                // 1/16 ms precision up to 512 ms, 1 ms bins to 8191 ms.
                readonly int[] histogram=new int[15873];
                int count,slow,hitch,peakFrame,peakEnd;
                float peakTime;
                double elapsed,max;
                Vector3 peakCamera;
                string peakZone;
                internal void Add(double ms,int frame,float at,Vector3 camera,string zone){
                    int bin=ms<=512?(int)Math.Ceiling(ms*16):7680+(int)Math.Ceiling(Math.Min(ms,8192));
                    histogram[bin]++;count++;elapsed+=ms;
                    if(ms>100)slow++;
                    if(ms>200)hitch++;
                    if(ms<=max)return;
                    max=ms;peakFrame=frame;peakEnd=Time.frameCount;peakTime=at;peakCamera=camera;peakZone=zone;
                }
                double P(int percent){
                    if(count==0)return 0;
                    int left=(int)Math.Ceiling(count*(percent*.01));
                    for(int i=0;i<histogram.Length;i++){
                        left-=histogram[i];
                        if(left<=0)return Math.Min(max,i<=8192?i/16d:i-7680);
                    }
                    return max;
                }
                internal void Log(int round,string scope,string label){
                    Debug.Log(FormattableString.Invariant($"MATCH PERF round={round} scope={scope} site={label} frames={count} wall={elapsed*.001:F3} fps={count*1000/Math.Max(.001,elapsed):F2} p50={P(50):F3} p95={P(95):F3} p99={P(99):F3} over100={slow} over200={hitch} max={max:F3} frame={peakFrame} next={peakEnd} t={peakTime:F2} nearest={peakZone} xyz={peakCamera.x:F2},{peakCamera.y:F2},{peakCamera.z:F2}"));
                }
            }
            sealed class Sector {
                internal readonly Distribution view=new(),occupied=new();
                internal readonly BattlePost post;
                internal readonly string label;
                internal bool held;
                internal int captures,losses;
                internal float contestedSeconds;
                int owner;
                internal Sector(BattlePost p){
                    post=p;label=p.id.Replace(" ","_");owner=p.owner;
                }
                internal void Observe(float dt){
                    if(post.owner!=owner){
                        if(post.owner>=0)captures++;
                        if(owner>=0)losses++;
                        owner=post.owner;
                    }
                    if(post.contested)contestedSeconds+=dt;
                    held=false;
                    foreach(var n in post.present)if(n>0){held=true;break;}
                }
            }
            // Sample the live rig at 5 Hz. A drop records displacement, not a
            // diagnosis: jumps, collisions and changes of seat need separate review.
            struct RouteSample {
                internal int life,kind,deaths;
                internal float at,time;
                internal bool live,dropping;
                internal Vector3 pos,vehiclePoint;
                internal Component vehicle;
            }
            // Review-only. Do not confuse a dismount, a dead driver or a
            // change of crew with walking away from a driveable empty vehicle.
            struct Retained {
                internal Component vehicle;
                internal bool driving,parked,reported;
                internal float exit;
                internal void Sample(ValleyCharacterDemo a,Mobility v,float now,int member){
                    if(!a){
                        if(driving)v.driverLoss++;
                        else if(parked)v.cutShort++;
                        this=default;return;
                    }
                    Component current=a.armor&&a.armor.DrivesMatchVehicle(a)?a.armor:
                        a.patrolBike&&a.patrolBike.Pilot==a&&a.patrolBike.Ready&&!a.patrolBike.Dismounting?a.patrolBike:null;
                    if(current){
                        if(driving&&vehicle==current)return;
                        if(parked&&vehicle==current)v.returned++;
                        else if(parked||driving)v.swaps++;
                        v.trips++;vehicle=current;driving=true;parked=reported=false;return;
                    }
                    if(driving){
                        driving=false;parked=true;exit=now;v.exits++;
                    }
                    if(!parked)return;
                    if(!vehicle||vehicle is ValleyHouseArmor car&&(car.Hull<=0||car.Flooded)||
                       vehicle is ValleyBicycle cycle&&!cycle.CanRide){
                        v.broken++;this=default;return;
                    }
                    if(a.armor==vehicle||a.patrolBike==vehicle)return;
                    if(vehicle is ValleyHouseArmor car2&&car2.MatchDriverReady||
                       vehicle is ValleyBicycle cycle2&&cycle2.Occupied){
                        v.reused++;this=default;return;
                    }
                    if(!reported&&now-exit>=15&&(a.Position-vehicle.transform.position).sqrMagnitude>=144){
                        reported=true;
                        if(vehicle is ValleyBicycle cycle3&&cycle3.NeedsService){v.serviceExit++;return;}
                        v.distant++;v.lastRemote=member;v.lastRemoteAt=now;v.lastPark=vehicle.transform.position;
                    }
                }
            }
            readonly int[] aborts=new int[ValleyPlayer.PatrolCapacity+1];
            readonly Retained[] watches=new Retained[ValleyPlayer.PatrolCapacity+1];
            readonly RouteSample[] traces=new RouteSample[ValleyPlayer.PatrolCapacity+1];
            float nextRoute;
            void TraceRoutes(){
                game.CheckRiders();
                var now=game.roundTime;
                nextRoute=now+.2f;
                for(int i=1;i<=game.Rules.Players;i++){
                    var m=game.members[i];
                    ref var r=ref traces[i];
                    var v=mobility[m.team];
                    if(m.deaths>r.deaths){
                        if(r.dropping&&now-r.time<=1.25f&&r.life==m.deployments)v.nearDrops++;
                        r.deaths=m.deaths;
                    }
                    var a=game.Actor(i);
                    if(!game.Alive(i)||!a){watches[i].Sample(null,v,now,i);r.live=r.dropping=false;continue;}
                    if(tracePatrol){
                        if(slow==null){slow=new SlowPatrol[12];ValleyEntryReview.Listen();}
                        a.MeasurePatrol=true;a.MatchObserver=this;
                    }
                    watches[i].Sample(a,v,now,i);
                    Vector3 pos=a.Position;
                    int kind=a.armor?2:a.patrolBike?1:0;
                    Component mount=a.armor?(Component)a.armor:a.patrolBike;
                    var centre=mount?mount.transform.position:pos;
                    if(mount){
                        float separation=(centre-pos).sqrMagnitude;
                        if(separation>v.seatGap*v.seatGap){
                            v.seatGap=Mathf.Sqrt(separation);v.seatSlot=i;v.seatAt=now;v.seatKind=kind;
                        }
                        if(kind==2&&!a.armor.MatchDriverReady)v.departures++;
                        v.SampleSeat(a,pos,i,now);
                    }
                    if(r.live&&r.life==m.deployments&&r.kind==kind&&now>r.at&&now-r.at<=.45f){
                        var delta=pos-r.pos;
                        bool same=ReferenceEquals(r.vehicle,mount);
                        float shift=mount&&same?(centre-r.vehiclePoint).magnitude:0;
                        if(mount&&same){
                            float relative=(delta-(centre-r.vehiclePoint)).magnitude;
                            if(relative>v.rigJump){
                                v.rigJump=relative;v.rigSlot=i;v.rigAt=now;v.rigSpan=now-r.at;
                                v.rigKind=kind;v.rigFrame=Time.frameCount;
                            }
                            if(shift>v.vehicleJump){
                                v.vehicleJump=shift;v.vehicleSlot=i;v.vehicleAt=now;v.vehicleSpan=now-r.at;
                                v.vehicleKind=kind;v.vehicleFrame=Time.frameCount;
                            }
                        }
                        if(delta.sqrMagnitude>v.jump*v.jump){
                            v.sameVehicle=same;v.shift=shift;v.jumpFrame=Time.frameCount;
                            v.jump=delta.magnitude;v.jumpTime=now;v.jumpSpan=now-r.at;
                            v.jumpSlot=i;v.before=r.pos;v.after=pos;v.jumpKind=kind;
                        }
                        float down=-delta.y;
                        if(down>=1.5f&&!r.dropping){
                            v.drops++;r.dropping=true;r.time=now;
                        }else if(r.dropping&&now-r.time>1.25f)r.dropping=false;
                        if(down>v.drop){
                            v.drop=down;v.dropFrame=Time.frameCount;v.dropTime=now;v.dropSpan=now-r.at;
                            v.dropSlot=i;v.dropFrom=r.pos;v.dropTo=pos;v.dropKind=kind;
                        }
                    }else r.dropping=false;
                    r.live=true;r.pos=pos;r.life=m.deployments;r.at=now;r.kind=kind;
                    r.vehicle=mount;r.vehiclePoint=centre;
                }
            }
            sealed class Mobility {
                internal float firstShot=-1,firstContact=-1,firstKill=-1,firstBikeCash=-1,firstMotorCash=-1,firstPurchase=-1;
                internal int buyers,richest,spent,atBike,atMotor,queueBike,queueMotor,local,forward,purchases,boughtCars,boughtBikes;
                internal int firstFrontOrders,frontSamples,firingMembers,hittingMembers;
                internal float front80=-1,front25=-1,frontIn=-1;
                internal int aidSamples,aidClose,aidCredits,allyHealing;
                internal int couriers,escorting,closeToCargo,intercepts,covering,recovery,collecting,pushOrders,atCart;
                internal int motorPatrol,cyclePatrol,atLandmark;
                internal bool sameVehicle;
                internal int seatSlot,seatKind,departures,vehicleSlot,vehicleKind,vehicleFrame,rigSlot,rigKind,rigFrame,jumpFrame;
                internal float seatGap,seatAt,vehicleJump,vehicleAt,vehicleSpan,rigJump,rigAt,rigSpan,shift;
                // A scout can reserve a passenger while they walk to the door.
                // Retain the old mount-centre metric for continuity, and compare
                // the skeleton origin to the actual seat only after boarding.
                internal int seats,seatBikes,boardingSamples,seatWorst;
                internal float bikeError,carError,seatWorstAt;
                internal readonly int[] seatCount=new int[5];
                internal readonly float[] originGap=new float[5];
                internal void SampleSeat(ValleyCharacterDemo a,Vector3 pos,int slot,float now){
                    Vector3 target;
                    var car=a.armor;
                    int place=4;
                    if(!car){
                        var bike=a.patrolBike;
                        if(!bike||bike.Pilot!=a||!bike.Ready||bike.Dismounting){boardingSamples++;return;}
                        target=bike.transform.position;seatBikes++;
                    }else if(car.Scout){
                        var seat=car.FindSeat(a);
                        if(seat==null||!seat.Settled){boardingSamples++;return;}
                        place=seat.index;
                        target=car.PositionInCar(seat);
                    }else{
                        if(!car.DrivesMatchVehicle(a)){boardingSamples++;return;}
                        target=car.Rider;
                    }
                    seats++;
                    float gap=Vector3.Distance(target,pos);
                    if(car){
                        seatCount[place]++;
                        originGap[place]=Mathf.Max(gap,originGap[place]);
                    }
                    if(gap>Mathf.Max(bikeError,carError)){seatWorst=slot;seatWorstAt=now;}
                    if(car)carError=Mathf.Max(carError,gap);else bikeError=Mathf.Max(bikeError,gap);
                }
                internal int trips,exits,returned,swaps,reused,driverLoss,broken,distant,lastRemote,serviceExit,cutShort;
                internal float lastRemoteAt;
                internal Vector3 lastPark;
                internal int assigned,posted,above,snipers,guardOrders,attackOrders,neutralOrders,rescueOrders,guardSurplus;
                internal int guardRotations,onWatch,crowdSamples,stillCrowd,crowdPeak,crowdSlot;
                internal float watchLongest,crowdLongest;
                internal string crowdPost;
                internal int pilots,passengers,service,boarding,holding,reversing,combat,blocked,driving,idle,moveSlow;
                internal string worstAction;
                internal int roomSamples,stairSamples,approachAborts;
                internal string ObserveRide(ValleyCharacterDemo actor){
                    var vehicle=actor.armor;
                    if(!vehicle&&!actor.patrolBike)return "foot";
                    if(vehicle?(vehicle.Scout?vehicle.places[0].actor:vehicle.npc)!=actor:actor.patrolBike.Pilot!=actor){
                        passengers++;return "rider";
                    }
                    pilots++;
                    string state=vehicle?vehicle.ReviewMotion(Time.time):actor.patrolBike.ReviewMotion();
                    switch(state){
                        case "boarding":boarding++;break;
                        case "service":case "repair":service++;break;
                        case "hold":holding++;break;
                        case "combat":combat++;break;
                        case "reverse":reversing++;break;
                        case "blocked":blocked++;break;
                        case "drive":case "withdraw":case "escape":driving++;break;
                        default:idle++;break;
                    }
                    return state;
                }
                internal int drops,nearDrops,dropSlot,dropFrame,dropKind,jumpSlot,jumpKind;
                internal float drop,dropTime,dropSpan,jump,jumpTime,jumpSpan;
                internal Vector3 before,after,dropFrom,dropTo,goal;
                internal BattleDuty worstDuty;
                internal int worstSite,worstKind;
                internal float worstTime;
                internal int checks,delayed,infantry,bikes,armor,worst,worstAgent;
                internal Vector3 spot;
            }
            readonly ValleyStrategicView game;
            readonly Sector[] sectors;
            readonly bool[] reachedBike,reachedVehicle;
            internal void Funded(BattleMember m){
                if(m==null||m.index<=0||m.removed)return;
                var w=game.player.ReviewWallet(m.index);
                if(w==null)return;
                var v=mobility[m.team];
                v.richest=Math.Max(v.richest,w.balance);
                if(!reachedBike[m.index]&&w.balance>=ValleyPlayer.BicyclePrice){
                    reachedBike[m.index]=true;v.atBike++;
                    if(v.firstBikeCash<0)v.firstBikeCash=game.roundTime;
                }
                if(!reachedVehicle[m.index]&&w.balance>=Math.Min(ValleyPlayer.EntryPrice(3),ValleyPlayer.EntryPrice(2))){
                    reachedVehicle[m.index]=true;v.atMotor++;
                    if(v.firstMotorCash<0)v.firstMotorCash=game.roundTime;
                }
            }
            internal void Bought(ValleyCharacterDemo unit,string site,bool motor,bool field){
                if(!unit)return;
                var m=game.Member(unit);if(m==null)return;
                var v=mobility[m.team];v.purchases++;
                if(v.firstPurchase<0)v.firstPurchase=game.roundTime;
                game.timeline?.Bought(m.team,!IsHq(site),field);
                if(field)v.local++;
                if(!IsHq(site))v.forward++;
                if(motor)v.boughtCars++;else v.boughtBikes++;
            }
            internal void Combat(BattleMember m,int kind){
                if(m==null||m.index<=0||m.removed)return;
                var v=mobility[m.team];
                if(kind==0&&v.firstShot<0)v.firstShot=game.roundTime;
                if(kind==1&&v.firstContact<0)v.firstContact=game.roundTime;
                if(kind==1&&firstHostile<0)firstHostile=game.roundTime;
                if(kind==2&&v.firstKill<0)v.firstKill=game.roundTime;
                if(kind==1)Remember(ref firstStrike,"FirstHit",m.index);
                if(kind==2)Remember(ref firstFrag,"FirstKill",m.index);
            }
            readonly Mobility[] mobility;
            readonly Vector3[] previous;
            readonly int[] still,sortie;
            // Sample the physical occupants as well as the issued orders.
            // Passengers in a single vehicle do not constitute a foot crowd.
            struct WatchSample {
                internal int post,life,shots;
                internal Vector3 anchor;
                internal float since,groupSince;
            }
            readonly WatchSample[] watchesAtPost;
            readonly int[] quietFeet;
            void CountWatches(){
                System.Array.Clear(quietFeet,0,quietFeet.Length);
                for(int i=1;i<=game.Rules.Players;i++){
                    int site=game.inPost[i];
                    if((uint)site>=quietFeet.Length||!game.Alive(i))continue;
                    var p=game.objectives[site];
                    if(p.owner!=game.members[i].team||!StableControl(p))continue;
                    var a=game.Actor(i);
                    if(a&&!a.armor&&!a.patrolBike)quietFeet[site]++;
                }
            }
            void MeasureWatch(BattleMember m,ValleyCharacterDemo unit,Mobility stats){
                int site=game.inPost[m.index];
                ref var state=ref watchesAtPost[m.index];
                if((uint)site>=quietFeet.Length||quietFeet[site]==0||unit.armor||unit.patrolBike||
                   unit.BusyContact||game.objectives[site].owner!=m.team){
                    state=default;return;
                }
                stats.onWatch++;
                float now=game.roundTime;
                if(state.post!=site||state.life!=m.deployments||state.shots!=m.shots||
                   (unit.Position-state.anchor).sqrMagnitude>1){
                    state=new WatchSample{post=site,life=m.deployments,shots=m.shots,anchor=unit.Position,
                        since=now,groupSince=now};
                }
                stats.watchLongest=Mathf.Max(stats.watchLongest,now-state.since);
                stats.crowdPeak=Mathf.Max(stats.crowdPeak,quietFeet[site]);
                if(quietFeet[site]<3){state.groupSince=-1;return;}
                if(state.groupSince<0)state.groupSince=now;
                stats.crowdSamples++;
                float idle=now-state.groupSince;
                if(idle>=8)stats.stillCrowd++;
                if(idle<=stats.crowdLongest)return;
                stats.crowdLongest=idle;stats.crowdSlot=m.index;stats.crowdPost=game.objectives[site].id;
            }
            // Fixed-size checkpoints; serialize only after the measured game.
            struct Pulse {
                internal float at,tickets;
                internal int points,frags,deaths,posts,alive,frame;
            }
            readonly Pulse[] pulse;
            int pulseCount;
            float pulseAt;
            void Snapshot(){
                if(pulseCount+game.sides.Length>pulse.Length)return;
                foreach(var team in game.sides){
                    pulse[pulseCount++]=new Pulse{at=game.roundTime,tickets=team.tickets,
                        points=team.points,frags=team.kills,deaths=team.deaths,posts=team.posts,
                        alive=team.alive,frame=Time.frameCount};
                }
                pulseAt+=60;
            }
            readonly int round;
            readonly Distribution whole=new();
            readonly FieldFrameReport rendering;
            readonly bool watch;
            readonly Vector3? fixedLens;
            long lastWall;
            int lastFrame=-1,cuts,tracked=-1,priorLeader=-1,switches;
            int priorPosts=-1,postSwitches,probes;
            float firstHostile=-1;
            float lastGame,swapAt,nextProbe,firstHit=-1;
            Sector nearest;
            Vector3 lens;
            readonly PatrolLedger[] infantry;
            internal PatrolLedger Infantry(ValleyCharacterDemo actor){
                if(infantry==null||game.Member(actor) is not BattleMember m||(uint)m.team>=(uint)infantry.Length)return null;
                return infantry[m.team];
            }
            internal NaturalAudit(ValleyStrategicView field,int run,bool observe){
                game=field;round=run;watch=observe;
                if(BattleRules.Has("--match-idle")){
                    infantry=new PatrolLedger[game.sides.Length];
                    for(int i=0;i<infantry.Length;i++)infantry[i]=new PatrolLedger();
                }
                if(BattleRules.Has("--frame-report"))rendering=new FieldFrameReport(run,game.player.view,Mathf.CeilToInt(game.Rules.minutes));
                sectors=new Sector[game.byLabel.Count];
                int s=0;
                foreach(var p in game.byLabel.Values)sectors[s++]=new Sector(p);
                pulse=new Pulse[game.sides.Length*(3+Mathf.CeilToInt((game.Rules.minutes*60f+game.ExtendedClockBudget+game.Rules.overtimeLimit)/60))];
                mobility=new Mobility[game.sides.Length];
                for(int j=0;j<mobility.Length;j++)mobility[j]=new Mobility();
                reachedBike=new bool[game.members.Length];reachedVehicle=new bool[game.members.Length];
                field.EconomyReview=this;
                for(int i=1;i<=game.Rules.Players;i++)Funded(game.members[i]);
                previous=new Vector3[game.members.Length];
                still=new int[previous.Length];sortie=new int[previous.Length];
                watchesAtPost=new WatchSample[previous.Length];quietFeet=new int[game.objectives.Count];
                if(watch){
                    // Use the normal post-death spectator path. No respawn, collision
                    // capsule, ticket charge or local player in the active roster.
                    game.members[0].removed=true;
                    game.members[0].dead=true;
                    game.ReturnAfterDeath();
                    game.Enter(Stage.Observing);
                    if(rendering!=null&&BattleRules.Param("--frame-post") is string id){
                        foreach(var sector in sectors){
                            if(!string.Equals(sector.label,id,StringComparison.OrdinalIgnoreCase))continue;
                            // Stand just off the post itself, away from its flag/support.
                            // Check once so that people passing by cannot move the camera.
                            for(int j=0;j<8&&!fixedLens.HasValue;j++){
                                var at=sector.post.point+Vector3.up*(sector.post.InBuilding?1.6f:2.25f)
                                    +Quaternion.Euler(0,45*j,0)*Vector3.right*1.25f;
                                if(!game.LensInside(at))fixedLens=at;
                            }
                            break;
                        }
                        if(!fixedLens.HasValue)Debug.LogError("DISPLAY unknown or obstructed post "+id);
                        else Debug.Log($"DISPLAY POST id={id} eye={fixedLens.Value:F2} cycle=20");
                    }
                }
                Debug.Log($"MATCH NATURAL round={run} mode={game.Rules.mode} minutes={game.Rules.minutes} tickets={game.Rules.tickets} target={game.Rules.target} npc={game.Rules.Players} watch={watch} home={game.Home} sites={sectors.Length} frame={Time.frameCount}");
            }
            // Keep scoring and map control distinct. A team can take the
            // majority of posts without overcoming the earlier ticket drain.
            int PostLeader(){
                if(!game.Rules.Posts||game.Rules.Front)return -1;
                int best=0,leader=-1;
                foreach(var side in game.sides){
                    if(side.outOfPlay)continue;
                    if(side.posts>best){best=side.posts;leader=side.id;}
                    else if(side.posts==best)leader=-1;
                }
                return leader;
            }
            void Probe(){
                nextProbe=game.roundTime+1;
                probes++;
                if(game.Rules.Posts)CountWatches();
                int held=PostLeader();
                if(held>=0){
                    if(priorPosts>=0&&priorPosts!=held)postSwitches++;
                    priorPosts=held;
                }
                // Attack and defence have different victory conditions, so there is no symmetric lead.
                int leader=game.Rules.Front||game.Rules.mode==BattleKind.Escort?-1:game.Leader();
                if(leader>=0){
                    if(priorLeader>=0&&priorLeader!=leader)switches++;
                    priorLeader=leader;
                }
                for(int i=1;i<=game.Rules.Players;i++){
                    var m=game.members[i];
                    if(firstHit<0&&m.hits>0)firstHit=game.roundTime;
                    if(!game.Alive(i)){still[i]=0;continue;}
                    var a=game.Actor(i);
                    var stats=mobility[m.team];
                    var point=a.Position;
                    if(game.Rules.Posts)MeasureWatch(m,a,stats);
                    if(m.aidTarget>=0&&game.Alive(m.aidTarget)){
                        stats.aidSamples++;
                        if((game.Where(m.aidTarget)-point).sqrMagnitude<9)stats.aidClose++;
                    }
                    var action=stats.ObserveRide(a);
                    if(game.Rules.mode==BattleKind.Escort){
                        if(m.task==0)stats.pushOrders++;
                        if(m.task==1)stats.covering++;
                        if(game.EscortReach(game.cargo[0].position,point))stats.atCart++;
                    }else if(game.Rules.mode is BattleKind.CaptureTheFlag or BattleKind.TreasureHunt){
                        if(m.item>=0)stats.couriers++;
                        else if(m.duty==BattleDuty.Reinforce)stats.covering++;
                        else if(m.duty==BattleDuty.Capture)stats.collecting++;
                        else if(m.duty==BattleDuty.Intercept)stats.intercepts++;
                        else if(m.duty==BattleDuty.Recovery&&!a.armor)stats.recovery++;
                        else if(m.duty==BattleDuty.Escort&&(uint)m.task<game.cargo.Count){
                            var item=game.cargo[m.task];
                            stats.escorting++;
                            if(item.carrier>=0&&game.members[item.carrier].team==m.team&&
                                (point-item.position).sqrMagnitude<=100)stats.closeToCargo++;
                        }
                    }
                    if(action=="foot"){
                        action=a.ApproachPhase;
                        if(action=="stairs")stats.stairSamples++;
                        if(action=="rooms")stats.roomSamples++;
                    }
                    stats.approachAborts+=Mathf.Max(0,a.ApproachAborts-aborts[i]);
                    aborts[i]=a.ApproachAborts;
                    if(m.mobilePatrol&&(uint)m.searchSite<game.objectives.Count){
                        if(a.armor&&a.armor.DrivesMatchVehicle(a))stats.motorPatrol++;
                        else if(a.patrolBike&&a.patrolBike.Pilot==a)stats.cyclePatrol++;
                        if((game.objectives[m.searchSite].point-point).sqrMagnitude<15*15)stats.atLandmark++;
                    }
                    if(game.Rules.Posts&&m.task>=0&&m.task<game.objectives.Count){
                        var post=game.objectives[m.task];
                        if(m.task==game.openingSite){
                            stats.frontSamples++;
                            float gap=(post.point-point).sqrMagnitude;
                            if(gap<=80*80&&stats.front80<0)stats.front80=game.roundTime;
                            if(gap<=25*25&&stats.front25<0)stats.front25=game.roundTime;
                            if(game.inPost[i]==game.openingSite&&stats.frontIn<0)stats.frontIn=game.roundTime;
                            if(game.roundTime>=5&&game.roundTime<6)stats.firstFrontOrders++;
                        }
                        if(post.owner<0)stats.neutralOrders++;
                        else if(post.owner!=m.team)stats.attackOrders++;
                        else if(post.contested||post.progress<.995f)stats.rescueOrders++;
                        else{
                            stats.guardOrders++;
                            if(post.present[m.team]>2&&game.inPost[i]==m.task)stats.guardSurplus++;
                        }
                    }
                    if(a.Sharpshooter&&!a.armor&&!a.patrolBike){
                        stats.snipers++;
                        if(m.duty==BattleDuty.Sniper)stats.assigned++;
                        if(a.AtLookout){
                            stats.posted++;
                            if(point.y-m.watched.y>1.4f)stats.above++;
                        }
                    }
                    if(a.armor)stats.armor++;else if(a.patrolBike)stats.bikes++;else stats.infantry++;
                    var target=a.raidGoal??point;
                    bool travel=!a.BusyContact&&(target-point).sqrMagnitude>100;
                    if(travel)stats.checks++;
                    if(!travel||sortie[i]!=m.deployments||(point-previous[i]).sqrMagnitude>1){
                        previous[i]=point;sortie[i]=m.deployments;still[i]=0;
                    }else{
                        if(++still[i]>=10){
                            stats.delayed++;
                            if(action is "drive" or "withdraw" or "escape" or "blocked" or "reverse")stats.moveSlow++;
                        }
                        if(still[i]>stats.worst){stats.worst=still[i];stats.worstAction=action;stats.worstAgent=i;stats.spot=point;
                            stats.goal=target;stats.worstDuty=m.duty;stats.worstSite=m.task;
                            stats.worstKind=a.armor?2:a.patrolBike?1:0;stats.worstTime=game.roundTime;}
                    }
                }
            }
            // Camera evidence only. Actual event time and render time are kept distinct.
            struct Moment {
                internal string label;
                internal int actor,tick;
                internal bool delivered;
            }
            readonly bool pictures=BattleRules.Has("--match-moments");
            Moment firstPost,firstStrike,firstFrag,picture;
            void Remember(ref Moment point,string kind,int actor){
                if(!pictures||point.label!=null)return;
                point=new Moment{label=kind,actor=actor,tick=game.elapsedTicks};
            }
            void AimMoment(){
                if(!pictures||picture.label!=null)return;
                if(firstPost.label==null){
                    for(int k=1;k<=game.Rules.Players;k++){
                        var m=game.members[k];
                        if(m.removed||m.captures+m.goals==0&&m.item<0)continue;
                        Remember(ref firstPost,"Objective",k);break;
                    }
                }
                void Pick(ref Moment next){
                    if(picture.label!=null||next.label==null||next.delivered)return;
                    picture=next;next.delivered=true;
                }
                Pick(ref firstStrike);Pick(ref firstFrag);Pick(ref firstPost);
            }
            internal bool HasMoment=>picture.label!=null;
            internal string TakeMoment(){
                var p=picture;picture=default;
                Debug.Log($"MATCH MOMENT round={round} label={p.label} tick={p.tick} observedTick={game.elapsedTicks} actor={p.actor} focus={tracked} frame={Time.frameCount} aligned={p.actor==tracked} ended={game.MatchEnded}");
                return "03-"+p.label;
            }
            void Track(){
                AimMoment();
                bool selected=picture.label!=null&&game.Alive(picture.actor);
                bool change=game.roundTime>=swapAt||tracked<1||!game.Alive(tracked);
                if(selected){
                    change=picture.actor!=tracked;
                    if(change){
                        tracked=picture.actor;swapAt=game.roundTime+15;
                        cuts++;nextCut=Time.frameCount;
                    }
                }else if(change){
                    int side=cuts%mobility.Length,choice=-1,rank=-1;
                    for(int j=1;j<=game.Rules.Players;j++){
                        int i=1+(j+Math.Max(tracked,0)-1)%game.Rules.Players;
                        if(!game.Alive(i))continue;
                        int score=(game.members[i].team==side?8:0)+(game.Actor(i).BusyContact?4:0)+(i!=tracked?1:0);
                        if(score>rank){choice=i;rank=score;}
                    }
                    if(choice<0){game.PlaceOverview();tracked=-1;return;}
                    tracked=choice;swapAt=game.roundTime+15;cuts++;nextCut=Time.frameCount;
                }
                var actor=game.Actor(tracked);
                var focus=actor.Position+Vector3.up*(actor.armor?1.75f:.95f);
                var forward=actor.Figure?Vector3.ProjectOnPlane(actor.Figure.forward,Vector3.up).normalized:Vector3.forward;
                if(forward.sqrMagnitude<.5f)forward=Vector3.forward;
                var camera=game.strategic.transform;
                var offset=(Vector3.up*3-forward*5)*(actor.armor?1.7f:1);
                var desired=focus+offset;
                if(!change)desired=Vector3.Lerp(camera.position,desired,1-Mathf.Exp(-5*Time.unscaledDeltaTime));
                var start=focus+Vector3.up*(actor.armor?1.7f:.6f);
                if(game.BlockedLens(start,desired)){
                    desired=start+Vector3.up*3-forward;
                    if(game.BlockedLens(start,desired))desired=start;
                }
                Vector3 aim=focus-desired;
                if(aim.sqrMagnitude>.001f)camera.SetPositionAndRotation(desired,Quaternion.LookRotation(aim,Mathf.Abs(aim.normalized.y)>.995f?forward:Vector3.up));
            }
            internal void Frame(bool finish=false){
                long now=Stopwatch.GetTimestamp();
                if(lastFrame>=0&&Time.frameCount>lastFrame){
                    double ms=(now-lastWall)*(1000.0/Stopwatch.Frequency);
                    if(slow!=null)for(int j=0;j<nSlow;j++)
                        if(slow[j].frame==Time.frameCount&&slow[j].intervalEnd==0){
                            slow[j].frameMs=ms;slow[j].intervalEnd=Time.frameCount;
                        }
                    rendering?.Sample(ms,lastFrame,lastGame,lens,nearest?.label);
                    whole.Add(ms,lastFrame,lastGame,lens,nearest?.label);
                    nearest?.view.Add(ms,lastFrame,lastGame,lens,nearest.label);
                    foreach(var group in sectors)if(group.held)group.occupied.Add(ms,lastFrame,lastGame,lens,nearest?.label);
                }
                // A capture can end the round between two rendered frames.
                // Close the ownership sample without adding a partial second
                // to the fixed-cadence movement and lead counters.
                if(finish){
                    foreach(var group in sectors)group.Observe(lastFrame<0?0:Mathf.Max(0,game.roundTime-lastGame));
                    return;
                }
                // Same 20 s pan at the same objective independent of the selected NPC,
                // only in a diagnostic spectator round. AI and match time still run.
                if(fixedLens.HasValue){
                    game.strategic.transform.SetPositionAndRotation(fixedLens.Value,
                        Quaternion.Euler(6,(game.roundTime%20)*18,0));
                }else if(watch)Track();
                lens=(game.strategic.enabled?game.strategic:game.player.view).transform.position;
                float best=float.PositiveInfinity;
                foreach(var group in sectors){
                    group.Observe(lastFrame<0?0:game.roundTime-lastGame);
                    Vector3 delta=lens-group.post.point;delta.y=0;
                    float d=delta.sqrMagnitude;
                    if(d>=best)continue;
                    best=d;nearest=group;
                }
                if(watch)game.timeline?.Follow(cuts,tracked,nearest?.label);
                if(game.roundTime>=pulseAt)Snapshot();
                if(game.roundTime>=nextRoute)TraceRoutes();
                if(game.roundTime>=nextProbe)Probe();
                lastFrame=Time.frameCount;lastWall=now;lastGame=game.roundTime;
                rendering?.DrawSurface(game.strategic.enabled?game.strategic:game.player.view);
            }
            internal void Report(){
                game.EconomyReview=null;
                Frame(true);rendering?.Dispose();TraceRoutes();ReportPatrol();game.ReportCycles(round);
                if(infantry!=null)for(int i=0;i<infantry.Length;i++)infantry[i].Report(round,i);
                if(pulseCount==0||pulse[pulseCount-1].at!=game.roundTime)Snapshot();
                for(int n=0;n<pulseCount;n++){
                    var p=pulse[n];
                    Debug.Log($"MATCH PULSE round={round} t={p.at:F1} frame={p.frame} side={n%game.sides.Length} tickets={p.tickets:F1} points={p.points} kills={p.frags} deaths={p.deaths} posts={p.posts} alive={p.alive}");
                }
                whole.Log(round,"whole","ALL");
                game.player.field?.LogFlights(round);
                var grid=game.streets;
                if(grid!=null)Debug.Log($"MATCH STREETS round={round} routed={grid.guided} blockedCell={grid.miss} rejectedPad={grid.ignored} opened={game.LocalGaps}/{game.GapChecks} closeTurn={grid.closeTurn} closeAim={grid.closeAim} closeInside={grid.closeInside}");
                foreach(var group in sectors){
                    group.view.Log(round,"nearest",group.label);
                    if(!group.post.home)group.occupied.Log(round,"occupied",group.label);
                    Debug.Log($"MATCH MOVEMENT round={round} site={group.label} gains={group.captures} losses={group.losses} contested={group.contestedSeconds:F1}");
                }
                for(int i=0;i<mobility.Length;i++){
                    var v=mobility[i];
                    int sorties=0,shots=0,hits=0,delivered=0,survivors=0,diversions=0,sniperShots=0,postShots=0,rackTurns=0;
                    float foot=0,bike=0,car=0;
                    for(int k=1;k<=game.Rules.Players;k++){
                        var m=game.members[k];if(m.team!=i)continue;
                        Funded(m);
                        var wallet=game.player.ReviewWallet(k);
                        if(wallet!=null){
                            v.spent+=wallet.spent;
                            v.aidCredits+=wallet.healingAwards;
                            v.allyHealing+=wallet.healingAwards*20+wallet.healed;
                            if(wallet.spent>0)v.buyers++;
                            if(wallet.balance>=ValleyPlayer.BicyclePrice)v.queueBike++;
                            if(wallet.balance>=Math.Min(ValleyPlayer.EntryPrice(3),ValleyPlayer.EntryPrice(2)))v.queueMotor++;
                        }
                        if(m.shots>0)v.firingMembers++;
                        if(m.hits>0)v.hittingMembers++;
                        sniperShots+=m.sniperRounds;postShots+=m.watchRounds;
                        rackTurns+=m.rackDetours;
                        v.guardRotations+=m.guardRotations;
                        sorties+=m.deployments;diversions+=m.diversions;shots+=m.shots;hits+=m.hits;delivered+=m.deliveries;
                        if(game.Alive(k))survivors++;
                        foot+=m.footDistance;bike+=m.bikeDistance;car+=m.carDistance;
                    }
                    if(game.Rules.mode==BattleKind.Escort)
                        Debug.Log($"MATCH CART DUTY side={i} pushSamples={v.pushOrders} wingSamples={v.covering} withinReach={v.atCart} lastSecuredCorner={game.securedCorner} distance={game.escortDistance:F1}/{game.routeLength:F1}");
                    if(game.Rules.mode is BattleKind.CaptureTheFlag or BattleKind.TreasureHunt)
                        Debug.Log($"MATCH CARGO DUTY side={i} gather={v.collecting} support={v.covering} carrier={v.couriers} escort={v.escorting} within10m={v.closeToCargo} recover={v.recovery} intercept={v.intercepts} points={game.sides[i].points}");
                    string advance=game.openingSite<0?"-":game.objectives[game.openingSite].id;
                    if(game.Rules.mode is BattleKind.TeamDeathmatch or BattleKind.VehicleWarfare)
                        Debug.Log($"MATCH SWEEP side={i} driverSamples={v.motorPatrol} cycleSamples={v.cyclePatrol} within15m={v.atLandmark} wrecks={game.sides[i].destroyed}");
                    if(v.aidSamples>0||v.allyHealing>0)
                        Debug.Log($"MATCH AID DUTY side={i} approachSamples={v.aidSamples} within3m={v.aidClose} restoredHP={v.allyHealing} paid={v.aidCredits}");
                    Debug.Log($"MATCH CONTACTS round={round} side={i} firstShot={v.firstShot:F1} firstHostileHit={v.firstContact:F1} firstKill={v.firstKill:F1} fired={v.firingMembers} hit={v.hittingMembers} advance={advance} assignedAt5s={v.firstFrontOrders} advanceSamples={v.frontSamples} at80m={v.front80:F1} at25m={v.front25:F1} arrived={v.frontIn:F1}");
                    Debug.Log($"MATCH FUNDS round={round} side={i} firstBikeFunds={v.firstBikeCash:F1} firstMotorFunds={v.firstMotorCash:F1} reachedBike={v.atBike} reachedMotor={v.atMotor} peak={v.richest} readyBike={v.queueBike} readyMotor={v.queueMotor} buyers={v.buyers} spent={v.spent} teamAid={game.sides[i].launchSpent} teamBikes={game.sides[i].launchBikes} teamMotors={game.sides[i].launchCars} postStartSales={v.purchases} firstSale={v.firstPurchase:F1} bikes={v.boughtBikes} cars={v.boughtCars} atPost={v.forward} aliveBuy={v.local} detoursToBay={rackTurns}");
                    Debug.Log($"MATCH MOBILITY round={round} side={i} sorties={sorties} alive={survivors} shots={shots} hits={hits} deliveries={delivered} foot={foot:F1} bike={bike:F1} car={car:F1} samples={v.infantry},{v.bikes},{v.armor} travel={v.checks} slowSamples={v.delayed} longest={v.worst} slot={v.worstAgent} spot={v.spot} diversions={diversions} t={v.worstTime:F1} goal={v.goal} kind={v.worstKind} role={v.worstDuty} task={v.worstSite}");
                    Debug.Log($"MATCH VERTICAL round={round} side={i} drops={v.drops} deathsAfterDrop={v.nearDrops} peak={v.drop:F2} dt={v.dropSpan:F3} t={v.dropTime:F2} frame={v.dropFrame} slot={v.dropSlot} kind={v.dropKind} from={v.dropFrom} to={v.dropTo}");
                    if(game.Rules.Posts)Debug.Log($"MATCH ORDERS round={round} side={i} secure={v.guardOrders} overTwo={v.guardSurplus} reinforce={v.rescueOrders} neutral={v.neutralOrders} hostile={v.attackOrders}");
                    if(game.Rules.Posts)Debug.Log($"MATCH WATCH round={round} side={i} rotations={v.guardRotations} quietFoot={v.onWatch} peakFoot={v.crowdPeak} groupFoot={v.crowdSamples} groupStill8={v.stillCrowd} longestGroupS={v.crowdLongest:F1} slot={v.crowdSlot} post={v.crowdPost??"-"} longestSingleS={v.watchLongest:F1}");
                    Debug.Log($"MATCH OVERWATCH round={round} side={i} sniperSamples={v.snipers} watchOrders={v.assigned} atPost={v.posted} elevated={v.above} rounds={sniperShots} fromPost={postShots}");
                    Debug.Log($"MATCH APPROACH round={round} side={i} roomSamples={v.roomSamples} stairSamples={v.stairSamples} aborted={v.approachAborts}");
                    Debug.Log($"MATCH RETENTION round={round} side={i} trips={v.trips} exits={v.exits} returned={v.returned} swap={v.swaps} reused={v.reused} driverLoss={v.driverLoss} outOfService={v.broken} serviceExit={v.serviceExit} cutShort={v.cutShort} distant={v.distant} lastSlot={v.lastRemote} t={v.lastRemoteAt:F1} park={v.lastPark}");
                    Debug.Log($"MATCH TRANSIT round={round} side={i} pilotSamples={v.pilots} passengerSamples={v.passengers} driving={v.driving} boarding={v.boarding} service={v.service} idle={v.idle} hold={v.holding} combat={v.combat} reverse={v.reversing} blocked={v.blocked} slowDriven={v.moveSlow} longestAction={v.worstAction??"none"}");
                    Debug.Log($"MATCH RIDER round={round} side={i} openingSamples={v.departures} gap={v.seatGap:F3} gapKind={v.seatKind} gapSlot={v.seatSlot} gapAt={v.seatAt:F2} relative={v.rigJump:F3} actor={v.rigSlot} kind={v.rigKind} dt={v.rigSpan:F3} t={v.rigAt:F2} frame={v.rigFrame}");
                    for(int seat=0;seat<v.seatCount.Length;seat++)
                        if(v.seatCount[seat]>0)Debug.Log($"MATCH SEAT ORIGIN side={i} seat={(seat==4?-1:seat)} samples={v.seatCount[seat]} maxMM={v.originGap[seat]*1000:F3}");
                    Debug.Log($"MATCH SEATED round={round} side={i} settled={v.seats} bikes={v.seatBikes} cars={v.seats-v.seatBikes} transitioning={v.boardingSamples} bikeErrorM={v.bikeError:F3} carErrorM={v.carError:F3} worstSlot={v.seatWorst} at={v.seatWorstAt:F2}");
                    Debug.Log($"MATCH CHASSIS round={round} side={i} travel={v.vehicleJump:F3} slot={v.vehicleSlot} kind={v.vehicleKind} dt={v.vehicleSpan:F3} t={v.vehicleAt:F2} frame={v.vehicleFrame}");
                    Debug.Log($"MATCH TRAVEL round={round} side={i} peak={v.jump:F2} dt={v.jumpSpan:F3} t={v.jumpTime:F2} slot={v.jumpSlot} kind={v.jumpKind} from={v.before} to={v.after} frame={v.jumpFrame} sameMount={v.sameVehicle} mountTravel={v.shift:F3}");
                }
                Debug.Log($"MATCH NATURAL SAMPLE round={round} probes={probes} intervalS=1 firstHostileHit={firstHostile:F1} firstHitProbe={firstHit:F1} leadChanges={switches} postLeadChanges={postSwitches} finalPostLeader={PostLeader()}");
                Debug.Log($"MATCH NATURAL RESULT round={round} locked={game.MatchEnded} winner={game.victor} cause={game.cause} cuts={cuts} firstHit={firstHit:F1} leadChanges={switches} t={game.MatchTime:F2}");
            }
        }
    }
}
