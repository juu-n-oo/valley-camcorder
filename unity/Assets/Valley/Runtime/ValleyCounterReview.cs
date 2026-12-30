using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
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
        internal ValleyThrown TrialCharge=>explosives!=null&&explosives.Active>0?explosives.Charge(0):null;
    }

    // Only --match-review --match-start car --match-counter case|remote|timer|yield.
    // The car, the crew and their equipment come from the match. Change the
    // starting poses, not perception, ammo, firing decisions, fuses or damage.
    public sealed partial class ValleyStrategicView {
        internal bool CounterCheckOK {get;private set;}

        bool CounterLane(ValleyCharacterDemo soldier,ValleyHouseArmor car,float range,int attempt,
                         out Vector3 centre,out Vector3 origin,out Vector3 facing){
            centre=origin=facing=default;
            var post=objectives[attempt%objectives.Count];
            if(post.home||post.disabled||post.InBuilding)return false;
            int test=attempt/objectives.Count;
            facing=Quaternion.AngleAxis((test%16)*22.5f,Vector3.up)*layout.North;
            var right=Vector3.Cross(Vector3.up,facing);
            var seed=post.point+right*(test<16?0:test<32?4:-4);
            if(!Survey(seed,out centre)||!layout.Contains(centre)||!player.world.Map.Walkable(centre)||
               player.world.Map.RiverAbove(centre+Vector3.up*.08f)||Restricted(centre,false)||
               !ValleyHouseArmor.Room(centre,facing))return false;
            float scale=car.SizeFactor;
            for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
                var spot=centre+(facing*(1.38f*a)+right*(.806f*b))*scale;
                if(!car.Floor(spot,out var road)||Mathf.Abs(road.y-centre.y)>.13f)return false;
            }
            if(!Survey(centre+right*range,out origin)||!layout.Contains(origin)||
               Restricted(origin,soldier.Opposition)||!player.world.Map.Walkable(origin)||
               player.world.Map.RiverAbove(origin+Vector3.up*.08f)||!ValleyPlayer.StableFooting(origin)||
               Mathf.Abs(origin.y-centre.y)>.48f||
               Physics.CheckCapsule(origin+Vector3.up*.24f,origin+Vector3.up*1.08f,.21f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            var eye=origin+Vector3.up*.9f;
            var hull=centre+Vector3.up*(1.03f*scale);
            if(ClosedToControl(eye,hull)||soldier.CanopyBlocked(eye,hull)||
               Physics.SphereCast(eye,.09f,(hull-eye).normalized,out _,range,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            // Leave an actual withdrawal path for a timed charge.
            if(range<7){
                for(int i=1;i<=10;i++){
                    if(!Survey(origin+right*i,out var step)||Mathf.Abs(step.y-origin.y)>.56f||
                       !layout.Contains(step)||Restricted(step,soldier.Opposition)||
                       !player.world.Map.Walkable(step)||player.world.Map.RiverAbove(step+.1f*Vector3.up))return false;
                }
                if(Physics.CapsuleCast(origin+Vector3.up*.31f,origin+Vector3.up*1.02f,.21f,right,
                   10,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            }
            foreach(var unit in player.rivals){
                if(!unit||unit==soldier||unit.Fallen)continue;
                if((unit.Position-centre).sqrMagnitude<28*28||(unit.Position-origin).sqrMagnitude<25*25)return false;
            }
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
            local.y=0;
            if(!car.Floor(car.transform.TransformPoint(local),out var foot)||
               !player.world.Map.Walkable(foot)||player.world.Map.RiverAbove(foot+Vector3.up*.08f)){
                Debug.LogError("MATCH COUNTER CHECK yield missing ground");yield break;
            }
            actor.TrialPose(new Pose(foot,Quaternion.LookRotation(car.transform.forward)),goal,BattleDuty.Capture,.40f,report);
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
                if(outside&&Vector3.Distance(next,goal)<.74f)break;
            }
            float gap=Vector3.Distance(previous,goal);
            CounterCheckOK=MatchLive&&actor&&car&&actor.Health>0&&initial>.003f&&
                worst<=initial+.004f&&apart&&continuous&&outside&&clear>=0&&carMove<.08f&&gap<.74f&&
                report.trafficCalls>0&&report.trafficApart>0;
            Debug.Log($"MATCH COUNTER CHECK kind=yield pass={CounterCheckOK} from={foot:F3} to={previous:F3} goal={goal:F2} overlapM={initial:F4} peakM={worst:F4} apart={apart} clear={clear:F2} outside={outside} continuous={continuous} maxStep={maximum:F3} carMove={carMove:F3} gap={gap:F3} traffic={report.trafficCalls} releases={report.trafficApart} seconds={Time.time-start:F2}");
        }

        internal IEnumerator ReviewCounter(string kind){
            CounterCheckOK=false;
            var car=player.Car;
            bool remote=kind=="remote",timer=kind=="timer",bumper=kind=="yield";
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
            for(int i=0;i<48*objectives.Count&&!found;i++){
                found=CounterLane(actor,car,range,i,out centre,out origin,out facing);
                if(!found&&(i&15)==15)yield return null;
            }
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
                actor.TrialPose(new Pose(origin,Quaternion.LookRotation(Vector3.ProjectOnPlane(centre-origin,Vector3.up))),
                    origin,BattleDuty.Capture,.48f,report);
                m.lastPosition=origin;
                int priorShots=actor.Throws,priorHits=0;
                float began=Time.time,initial=car.Hull,previous=initial;
                float seen=-1,used=-1,hit=-1,retreat=0;
                Vector3 placed=default;
                ValleyThrown charge=null;
                bool observed=false,armed=false,detonated=false;
                float burst=-1,atBurst=-1;
                while(actor&&actor.Health>0&&car&&MatchLive&&Time.time-began<19){
                    yield return null;
                    if(!actor||!car)break;
                    float now=Time.time-began;
                    if(seen<0&&actor.SpottedTestCar)seen=now;
                    int actions=timer?report.planted:remote?report.thrown:report.cases;
                    if(actions>0&&used<0)used=now;
                    if((timer||remote)&&!observed&&actor.TrialCharge){
                        charge=actor.TrialCharge;placed=charge.transform.position;
                        observed=true;
                    }
                    if(timer&&observed){
                        retreat=Mathf.Max(retreat,Vector3.Distance(actor.Position,placed));
                        if(charge&&!charge.ShotFuse&&charge.TimeLeft<.25f&&now-used>=7.5f)armed=true;
                    }
                    // Read the same managed fuse as ValleyThrown.Advance. Expiry, the
                    // six beeps and the blast can occur on different frames. Accept
                    // hull damage only on the requested blast, never a later rocket.
                    bool firedHere=observed&&!detonated&&!charge.ShotFuse&&
                        charge.TimeLeft<=(timer?-.62f:0)&&!ValleyThrown.Live.Contains(charge);
                    if(firedHere){
                        detonated=true;burst=now;
                        if(timer)atBurst=Vector3.Distance(actor.Position,placed);
                    }
                    bool source=timer?firedHere&&armed&&now-used>=8:
                        remote?firedHere&&report.remoteSignals>0:report.cases>0;
                    if(source&&report.vehicleHits>priorHits&&car.Hull<previous){hit=now;break;}
                    previous=car.Hull;priorHits=report.vehicleHits;
                }
                float after=car?car.Hull:0;
                int other=actor?actor.Throws-priorShots-report.planted-report.thrown-report.cases:-1;
                CounterCheckOK=MatchLive&&actor&&actor.Health>0&&seen>=0&&used>=seen&&hit>=used&&
                    other==0&&after<initial&&(!timer||atBurst>=9.6f);
                Debug.Log($"MATCH COUNTER CHECK kind={kind} pass={CounterCheckOK} from={origin:F2} car={centre:F2} distance={range:F1} seen={seen:F2} fired={used:F2} hit={hit:F2} hp={initial:F1}/{after:F1} case={report.cases} thrown={report.thrown} signals={report.remoteSignals} placed={report.planted} other={other} armed={armed} burst={burst:F2} atBurst={atBurst:F2} retreat={retreat:F2} hullContacts={report.vehicleHits} role={(actor?actor.CounterActivity:"lost")} muzzle={report.bore} line={report.line} blocked={report.invalid} idle={report.delayed:F2}");
            }finally{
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
