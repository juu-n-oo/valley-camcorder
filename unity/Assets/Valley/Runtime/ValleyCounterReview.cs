using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    // Attached only to the charge installed or thrown by the inspected
    // soldier. Sample the selected hull on either side of its own blast,
    // not on either side of a frame that may also contain a rocket.
    internal sealed class CounterChargeProof {
        readonly ValleyCharacterDemo actor;
        readonly ValleyHouseArmor car;
        readonly PatrolLedger report;
        readonly float start;
        internal ValleyThrown charge;
        internal Vector3 placed,origin,explosion;
        internal string initiated="none";
        internal float startFuse,at=-1,tripAt=-1,tripLeft,tripDelay,tripRange=-1;
        internal float burst=-1,endFuse,distance=-1,hullRange=-1,before,after;
        internal int pulses,contacts,defers,direct;
        internal float firstHold=-1,lastHold=-1,heldGap=-1;
        internal bool snapped,complete;
        internal CounterChargeProof(ValleyCharacterDemo owner,ValleyHouseArmor vehicle,PatrolLedger ledger,float now){
            actor=owner;car=vehicle;report=ledger;start=now;
        }
        internal void Observe(ValleyThrown item){
            if(at>=0)return;
            at=Time.time-start;charge=item;placed=item.transform.position;
            startFuse=item.TimeLeft;item.counterProof=this;
        }
        internal void Deferred(float gap,bool touch){
            if(defers++==0)firstHold=Time.time-start;
            if(touch)direct++;
            lastHold=Time.time-start;heldGap=gap;
        }
        internal void Triggered(float delay,float left,Vector3 point,Vector3 device){
            initiated=delay>0?"wave":"contact";
            tripAt=Time.time-start;tripLeft=left;tripDelay=delay;
            origin=point;tripRange=Vector3.Distance(point,device);
        }
        internal void BeforeBlast(float left,bool tripped,int sounds,Vector3 atPoint){
            burst=Time.time-start;endFuse=left;pulses=sounds;snapped=tripped;
            explosion=atPoint;
            if(actor)distance=Vector3.Distance(actor.Position,atPoint);
            if(car){before=car.Hull;hullRange=Vector3.Distance(car.transform.position,atPoint);}
            contacts=report.vehicleHits;
        }
        internal void AfterBlast(){
            after=car?car.Hull:0;contacts=report.vehicleHits-contacts;complete=true;
        }
        internal bool Hit=>complete&&contacts>0&&after<before;
        internal void Dump(string kind){
            string cause=snapped||tripAt>=0?initiated:complete?kind=="timer"?"timer":"signal":"none";
            Debug.Log($"MATCH COUNTER FUSE kind={kind} born={at:F3} pos={placed:F2} initial={startFuse:F3} trigger={cause} trip={tripAt:F3} left={tripLeft:F3} delay={tripDelay:F3} source={origin:F2} gap={tripRange:F3} burst={burst:F3} end={endFuse:F3} beeps={pulses} blast={explosion:F2} actorM={distance:F2} carM={hullRange:F2} hull={before:F2}/{after:F2} contacts={contacts} held={defers} direct={direct} first={firstHold:F2} last={lastHold:F2} riskM={heldGap:F2}");
        }
    }

    internal sealed partial class ValleyCharacterDemo {
        internal bool CounterCandidate(bool remote)=>ReviewObserver&&MayClimb&&!FloorActive&&
            !BusyDevice&&squadSlot%6==(remote?1:2)&&HasCharge&&(remote||HasCase);
        internal float BumperDepth(BoxCollider box){
            if(!patrolCollider)return 0;
            var t=box.transform;
            return Physics.ComputePenetration(patrolCollider,Position,body.rotation,box,t.position,t.rotation,
                out _,out float depth)?depth:0;
        }
        internal bool SpottedTestCar=>VehicleOnly&&selectedPlayer&&RecognisedContact;
        internal string CounterActivity=>counter.ToString();
        internal CounterChargeProof counterProof;
    }

    // Only --match-review --match-start car --match-counter case|remote|timer|yield.
    // The car, the crew and their equipment come from the match. Change the
    // starting poses, not perception, ammo, firing decisions, fuses or damage.
    public sealed partial class ValleyStrategicView {
        internal bool CounterCheckOK {get;private set;}

        const int CounterBase=48,CounterExtra=16*(4+8*8);
        // The first 48 tests per objective reproduce the original stationary
        // vehicle drill. Only a moving target needs two long, perpendicular
        // paths. If those don't fit at a flag, first centre the L on the flag,
        // then try nearby ground. These are survey seeds, never driving aids.
        bool CounterLane(ValleyCharacterDemo soldier,ValleyHouseArmor car,float range,int attempt,bool away,
                         out Vector3 centre,out Vector3 origin,out Vector3 facing,out string stop){
            centre=origin=facing=default;
            stop="site";
            var post=objectives[attempt%objectives.Count];
            if(post.home||post.disabled||post.InBuilding)return false;
            int test=attempt/objectives.Count;
            bool extra=away&&test>=CounterBase;
            int offset=extra?(test-CounterBase)/16:-1;
            int ring=offset<4?0:(offset-4)/8;
            float turn=(test%16)*22.5f+(ring%2)*11.25f;
            facing=Quaternion.AngleAxis(turn,Vector3.up)*layout.North;
            var right=Vector3.Cross(Vector3.up,facing);
            var seed=post.point+right*(test<16?0:test<32?4:-4);
            if(extra&&offset<4){
                float side=offset switch{0=>-(range+10)*.5f,1=>0,2=>4,_=>-4};
                seed=post.point-facing*7+right*side;
            }else if(extra){
                float bearing=(offset-4)%8*45f+ring*17f;
                var outward=Quaternion.AngleAxis(bearing,Vector3.up)*layout.North;
                seed=post.point+outward*(8f+5f*ring);
            }
            stop="hull";
            if(!Survey(seed,out centre)||!layout.Contains(centre)||!player.world.Map.Walkable(centre)||
               player.world.Map.RiverAbove(centre+Vector3.up*.08f)||Restricted(centre,false)||
               !ValleyHouseArmor.Room(centre,facing))return false;
            float scale=car.SizeFactor;
            stop="tyres";
            for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
                var spot=centre+(facing*(1.38f*a)+right*(.806f*b))*scale;
                if(!car.Floor(spot,out var road)||Mathf.Abs(road.y-centre.y)>.13f)return false;
            }
            stop="soldier";
            if(!Survey(centre+right*range,out origin)||!layout.Contains(origin)||
               Restricted(origin,soldier.Opposition)||!player.world.Map.Walkable(origin)||
               player.world.Map.RiverAbove(origin+Vector3.up*.08f)||!ValleyPlayer.StableFooting(origin)||
               Mathf.Abs(origin.y-centre.y)>.48f||
               Physics.CheckCapsule(origin+Vector3.up*.24f,origin+Vector3.up*1.08f,.21f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            stop="firstSight";
            var eye=origin+Vector3.up*.9f;
            var hull=centre+Vector3.up*(1.03f*scale);
            if(ClosedToControl(eye,hull)||soldier.CanopyBlocked(eye,hull)||
               Physics.SphereCast(eye,.09f,(hull-eye).normalized,out _,range,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            var roadEnd=centre;
            var retreatEnd=origin;
            if(away){
                stop="drive";
                // Only choose the fixture here. Every metre of the trial
                // after arming is driven by the player controller.
                var last=centre;
                for(int i=2;i<=14;i+=2){
                    if(!Survey(centre+facing*i,out var pad)||Mathf.Abs(pad.y-last.y)>.36f||
                       !layout.Contains(pad)||!player.world.Map.Walkable(pad)||Restricted(pad,false)||
                       player.world.Map.RiverAbove(pad+Vector3.up*.08f)||!ValleyHouseArmor.Room(pad,facing))return false;
                    last=pad;
                }
                roadEnd=last;
                stop="returnSight";
                if(ClosedToControl(eye+right*10,last+Vector3.up*.9f))return false;
            }
            if(range<7){
                stop="retreat";
                for(int i=1;i<=10;i++){
                    if(!Survey(origin+right*i,out var step)||Mathf.Abs(step.y-origin.y)>.56f||
                       !layout.Contains(step)||Restricted(step,soldier.Opposition)||
                       !player.world.Map.Walkable(step)||player.world.Map.RiverAbove(step+.1f*Vector3.up))return false;
                    retreatEnd=step;
                }
                stop="retreatSpace";
                if(Physics.CapsuleCast(origin+Vector3.up*.31f,origin+Vector3.up*1.02f,.21f,right,
                   10,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            }
            // On newly surveyed ground also check the real final grade and
            // foliage. The guard still has to spot the moving vehicle himself.
            if(extra){
                stop="endSight";
                var watch=retreatEnd+Vector3.up*.9f;
                var exit=roadEnd+Vector3.up*(1.03f*scale);
                if(ClosedToControl(watch,exit)||soldier.CanopyBlocked(watch,exit))return false;
            }
            stop="nearby";
            foreach(var unit in player.rivals){
                if(!unit||unit==soldier||unit.Fallen)continue;
                if((unit.Position-centre).sqrMagnitude<28*28||(unit.Position-origin).sqrMagnitude<25*25)return false;
            }
            stop=null;
            return true;
        }

        IEnumerator ReviewBumper(ValleyCharacterDemo actor,ValleyHouseArmor car,Vector3 goal,PatrolLedger report){
            // Let the real suspension settle before measuring the contact.
            float limit=Time.time+.35f;
            while(car&&Time.time<limit)yield return null;
            if(!car||!actor||!MatchLive)yield break;
            BoxCollider hull=null;
            foreach(var b in car.GetComponents<BoxCollider>())
                if(b.enabled&&!b.isTrigger&&(!hull||b.size.z>hull.size.z))hull=b;
            if(!hull){Debug.LogError("MATCH COUNTER CHECK yield missing chassis");yield break;}
            var local=hull.center+new Vector3(.28f*hull.size.x,0,-hull.size.z*.5f-.064f);
            bool side=BattleRules.Has("--counter-side");
            if(side){
                float sign=BattleRules.Has("--counter-port")?-1:1;
                local=hull.center+new Vector3(sign*(hull.size.x*.5f+.07f),0,-.71f);
            }
            local.y=0;
            if(!car.Floor(car.transform.TransformPoint(local),out var foot)||
               !player.world.Map.Walkable(foot)||player.world.Map.RiverAbove(foot+Vector3.up*.08f)){
                Debug.LogError("MATCH COUNTER CHECK yield missing ground");yield break;
            }
            // Hold the post at the contact itself. A normal path away from
            // the car must not be what frees a guarding soldier.
            if(side)goal=foot;
            actor.TrialPose(new Pose(foot,Quaternion.LookRotation(car.transform.forward)),goal,
                side?BattleDuty.Defend:BattleDuty.Capture,side?1.1f:.4f,report);
            Member(actor).lastPosition=foot;
            float depth=actor.BumperDepth(hull),initial=depth,worst=depth;
            float start=Time.time,clear=-1,maximum=0,carMove=0;
            bool apart=true,continuous=true,outside=false;
            var previous=foot;var parked=car.transform.position;
            while(actor&&car&&actor.Health>0&&MatchLive&&Time.time-start<15){
                yield return null;
                if(!actor||!car||!hull)break;
                var next=actor.Position;
                carMove=Mathf.Max(carMove,(car.transform.position-parked).magnitude);
                float step=Vector3.Distance(next,previous);
                maximum=Mathf.Max(maximum,step);
                if(step>.06f+Mathf.Max(.016f,Time.deltaTime)*7)continuous=false;
                float now=actor.BumperDepth(hull);
                worst=Mathf.Max(worst,now);
                if(now>depth+.002f||clear>=0&&now>.002f)apart=false;
                if(now<=0&&clear<0)clear=Time.time-start;
                if(clear>=0&&Mathf.Abs(car.transform.InverseTransformPoint(next).x)>1.4f)outside=true;
                previous=next;depth=now;
                if(outside&&(side?report.allyClear>0:Vector3.Distance(next,goal)<.74f))break;
            }
            float gap=Vector3.Distance(previous,goal);
            CounterCheckOK=MatchLive&&actor&&car&&actor.Health>0&&initial>.003f&&
                worst<=initial+.004f&&apart&&continuous&&outside&&clear>=0&&carMove<.08f&&
                (side?report.allyClear>0&&clear<2&&gap<1.1f:gap<.74f)&&
                report.trafficCalls>0&&report.trafficApart>0;
            Debug.Log($"MATCH COUNTER CHECK kind=yield pass={CounterCheckOK} side={side} ally={report.allyCalls}/{report.allyClear} from={foot:F3} to={previous:F3} goal={goal:F2} overlapM={initial:F4} peakM={worst:F4} apart={apart} clear={clear:F2} outside={outside} continuous={continuous} maxStep={maximum:F3} carMove={carMove:F3} gap={gap:F3} traffic={report.trafficCalls} releases={report.trafficApart} seconds={Time.time-start:F2}");
        }

        internal IEnumerator ReviewCounter(string kind){
            CounterCheckOK=false;
            var car=player.Car;
            bool remote=kind=="remote",timer=kind=="timer",bumper=kind=="yield";
            bool away=timer&&BattleRules.Has("--counter-away");
            float range=timer||bumper?4.8f:remote?11.6f:16.5f;
            if(kind is not ("case" or "remote" or "timer" or "yield")||!MatchLive||!car||car.Scout||
               !car.Human||objectives.Count==0||Rules.mode!=BattleKind.Conquest){
                Debug.LogError("MATCH COUNTER CHECK needs Conquest --match-start car --match-counter case|remote|timer|yield");
                yield break;
            }
            float timeout=Time.time+5;
            while(car&&!car.Ready&&Time.time<timeout)yield return null;
            if(!car||!car.Ready){Debug.LogError("MATCH COUNTER CHECK car not ready");yield break;}
            ValleyCharacterDemo actor=null;
            for(int i=1;i<=Rules.Players;i++){
                var candidate=Actor(i);
                if(!Alive(i)||!candidate)continue;
                if(bumper){
                    if(members[i].team!=PlayerTeam||!candidate.ReviewObserver||!candidate.MayClimb||
                       candidate.FloorActive||candidate.GuardSlot>=0)continue;
                }else if(members[i].team==PlayerTeam||!candidate.CounterCandidate(remote))continue;
                actor=candidate;break;
            }
            if(!actor){Debug.LogError("MATCH COUNTER CHECK no deployed specialist, use --match-npcs 12");yield break;}
            Vector3 centre=default,origin=default,facing=default;
            bool found=false;
            int tried=0,baseline=CounterBase*objectives.Count;
            int total=baseline+(away?CounterExtra*objectives.Count:0);
            var rejected=new System.Collections.Generic.Dictionary<string,int>();
            for(int i=0;i<total&&!found;i++){
                tried++;
                found=CounterLane(actor,car,range,i,away,out centre,out origin,out facing,out string stop);
                if(found)break;
                rejected.TryGetValue(stop,out int count);
                rejected[stop]=count+1;
                int mask=i<baseline?15:31;
                if((i&mask)==mask){
                    yield return null;
                    if(!MatchLive||!car||!actor||!actor.ReviewObserver){
                        Debug.LogError($"MATCH COUNTER CHECK lost participant while surveying at {tried}");
                        yield break;
                    }
                }
            }
            var summary=new System.Text.StringBuilder();
            foreach(var item in rejected)summary.Append(' ').Append(item.Key).Append('=').Append(item.Value);
            Debug.Log($"MATCH COUNTER LANES kind={kind} away={away} baseline={baseline} tried={tried} selected={(found?tried-1:-1)} expanded={tried>baseline} centre={centre:F2} facing={facing:F2}{summary}");
            if(!found){Debug.LogError("MATCH COUNTER CHECK no clear lane");yield break;}

            var m=Member(actor);
            var prior=new Pose(actor.Figure.position,actor.Figure.rotation);
            var mount=new Pose(car.transform.position,car.transform.rotation);
            float speed=car.Speed,steer=car.Steer;
            var goal=actor.raidGoal;
            var duty=m.duty;
            float radius=actor.taskRange;
            bool stopped=aiStopped,freeze=skipCapture;
            var inspector=inspectingActor;
            var report=new PatrolLedger();
            var savedControls=player.rideControls;
            var priorProof=actor.counterProof;
            CounterChargeProof proof=null;
            try{
                aiStopped=true;skipCapture=true;inspectingActor=actor;
                car.Speed=car.Steer=0;
                car.transform.SetPositionAndRotation(centre,Quaternion.LookRotation(facing));
                car.RollForward(0);
                members[0].lastPosition=Where(0);
                if(bumper){
                    yield return ReviewBumper(actor,car,origin,report);
                    yield break;
                }
                if(away)player.rideControls=default;
                actor.TrialPose(new Pose(origin,Quaternion.LookRotation(Vector3.ProjectOnPlane(centre-origin,Vector3.up))),
                    origin,BattleDuty.Capture,.48f,report);
                m.lastPosition=origin;
                int priorShots=actor.Throws,priorHits=0;
                float began=Time.time,initial=car.Hull,previous=initial;
                float seen=-1,used=-1,hit=-1,retreat=0;
                if(timer||remote)actor.counterProof=proof=new CounterChargeProof(actor,car,report,began);
                bool armed=false,coast=false;
                float burst=-1,atBurst=-1,firstCase=-1,travel=0,caseGap=-1;
                float priorCaseAt=-1;
                while(actor&&actor.Health>0&&car&&MatchLive&&Time.time-began<19){
                    yield return null;
                    if(!actor||!car)break;
                    float now=Time.time-began;
                    if(seen<0&&actor.SpottedTestCar)seen=now;
                    int actions=timer?report.planted:remote?report.thrown:report.cases;
                    if(actions>0&&used<0)used=now;
                    if(report.cases>0&&firstCase<0){
                        firstCase=now;
                        if(proof!=null&&proof.at>=0)caseGap=Vector3.Distance(car.transform.position,proof.placed);
                    }
                    if(timer&&proof.at>=0){
                        retreat=Mathf.Max(retreat,Vector3.Distance(actor.Position,proof.placed));
                        if(proof.charge&&!proof.charge.ShotFuse&&proof.charge.TimeLeft<.25f&&now-used>=7.5f)armed=true;
                        if(away){
                            travel=Vector3.Dot(car.transform.position-centre,facing);
                            // Normal coasting is 5 m/s². Aim to stop beyond
                            // the whole blast, without snapping to a mark.
                            coast|=travel+Mathf.Max(0,car.Speed)*Mathf.Max(0,car.Speed)*.1f>=12.6f||now-used>6;
                            player.rideControls=coast?default:new ValleyPlayer.Controls{move=Vector2.up*.7f};
                        }
                    }
                    if(proof!=null&&proof.complete&&burst<0){
                        burst=proof.burst;
                        if(timer)atBurst=proof.distance;
                        bool requested=!proof.snapped&&proof.tripAt<0&&
                            (timer?armed&&burst-proof.at>=8&&proof.endFuse<=-ValleyThrown.TimerTail:
                             report.remoteSignals>0&&proof.endFuse<=0);
                        if(!away){
                            if(requested&&proof.Hit)hit=burst;
                            break; // No later projectile can rescue a failed charge.
                        }
                        if(!requested||proof.Hit||proof.hullRange<=9.6f)break;
                    }
                    if(report.cases>0&&report.vehicleHits>priorHits&&car.Hull<previous&&
                       (proof==null||away&&(!proof.complete||!proof.Hit))){
                        if(priorCaseAt<0)priorCaseAt=now;
                        if(proof==null){hit=now;break;}
                    }
                    if(away&&burst>=0&&priorCaseAt>=0){hit=priorCaseAt;break;}
                    previous=car.Hull;priorHits=report.vehicleHits;
                }
                float after=car?car.Hull:0;
                int other=actor?actor.Throws-priorShots-report.planted-report.thrown-report.cases:-1;
                CounterCheckOK=MatchLive&&actor&&actor.Health>0&&seen>=0&&used>=seen&&hit>=used&&
                    other==0&&after<initial&&(!timer||atBurst>=9.6f);
                if(proof!=null)proof.Dump(kind);
                if(away){
                    CounterCheckOK&=travel>11&&firstCase>used&&firstCase<burst&&hit>=firstCase&&
                        caseGap>ValleyThrown.ChainReach(ValleyFlagCase.StandardRadius)&&!proof.Hit&&proof.hullRange>9.6f;
                    Debug.Log($"MATCH COUNTER AWAY travel={travel:F2} firstCase={firstCase:F2} gapM={caseGap:F2} hit={hit:F2} timer={burst:F2} pass={CounterCheckOK}");
                }
                Debug.Log($"MATCH COUNTER CHECK kind={kind} pass={CounterCheckOK} from={origin:F2} car={centre:F2} distance={range:F1} seen={seen:F2} fired={used:F2} hit={hit:F2} hp={initial:F1}/{after:F1} case={report.cases} thrown={report.thrown} signals={report.remoteSignals} placed={report.planted} other={other} armed={armed} burst={burst:F2} atBurst={atBurst:F2} retreat={retreat:F2} hullContacts={report.vehicleHits} firstCase={firstCase:F2} role={(actor?actor.CounterActivity:"lost")} muzzle={report.bore} line={report.line} blocked={report.invalid} idle={report.delayed:F2}");
            }finally{
                if(away)player.rideControls=savedControls;
                if(actor)actor.counterProof=priorProof;
                if(proof!=null&&proof.charge)proof.charge.counterProof=null;
                if(actor&&actor.Health>0){
                    actor.TrialPose(prior,goal,duty,radius,null);
                    m.lastPosition=actor.Position;m.nextOrder=0;
                }
                if(car&&player.Car==car&&car.Ready){
                    car.transform.SetPositionAndRotation(mount.position,mount.rotation);
                    car.Speed=speed;car.Steer=steer;
                    car.RollForward(0);members[0].lastPosition=Where(0);
                }
                Physics.SyncTransforms();
                inspectingActor=inspector;aiStopped=stopped;skipCapture=freeze;
            }
        }
    }
}
