using System;
using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        internal bool InfantryOriginOnly(int origin,Vector3 point){
            return origin>=0&&origin<bases.Count&&(bases[origin]-point).sqrMagnitude<.0001f
                &&!bays.Exists(b=>b.site==origin);
        }
    }
    public sealed partial class ValleyStrategicView
    {
        // Invoked only by an explicit review player. All presence tests use
        // the same address resolver and the same Post.Contains as a live match.
        internal bool LevelReviewOK{get;private set;}
        internal bool TripReviewOK{get;private set;}
        internal bool EndLevelOK{get;private set;}
        internal bool EndLevelMask=>filmCut&&Rules.cinema;
        bool LevelSurface(Vector3 seed,out Vector3 floor){
            floor=default;
            if(!Physics.Raycast(seed+Vector3.up*.55f,Vector3.down,out var hit,1.12f,
                player.interactionMask,QueryTriggerInteraction.Ignore)||hit.normal.y<.62f)return false;
            floor=hit.point;
            return Mathf.Abs(floor.y-seed.y)<.35f;
        }
        bool ReviewPostSample(BattlePost post,Vector3 seed,out Vector3 p){
            return post.InBuilding?LevelSurface(seed,out p):Survey(seed,out p);
        }
        bool ReviewLevelArea(BattlePost post){
            var p=post.level;var a=ValleyTower.Find(p.building);
            bool accepted=LevelSurface(post.point,out var pad)&&post.Contains(pad)&&p.Accepts(pad);
            int rejects=0,tests=0;
            void Reject(Vector3 x){
                tests++;if(!post.Contains(x)&&!p.Accepts(x))rejects++;
            }
            if(a.first<0)Reject(post.point+Vector3.up*a.rise);
            else{
                for(int f=a.first;f<=a.top;f++)if(f!=p.floor)Reject(post.point+Vector3.up*((f-p.floor)*a.rise));
                if(ValleyTower.TryNode(a.number,p.floor,"Threshold",out var door))
                    Reject(door-a.turn*Vector3.forward);
                Reject(post.point+Vector3.up*(a.top+1-p.floor)*a.rise);
            }
            bool open=!post.disabled&&!post.locked;
            bool zone=!open||EligiblePost(post,pad);
            bool spawn=!p.redeploy;
            for(int k=0;!spawn&&k<24;k++)
                spawn=StoryPad(members[0],post,0,k,out var sample,out _)&&post.Contains(sample);
            int origin=player.MatchOrigin(post.id);
            bool dispatch=!p.redeploy||(origin>=0&&player.InfantryOriginOnly(origin,post.point));
            bool safe=!LevelPermit(post,1)&&!LevelPermit(post,2)&&!LevelPermit(post,3);
            bool pass=accepted&&tests==rejects&&zone&&safe&&spawn&&dispatch;
            Debug.Log($"MATCH LEVEL ZONE {p.id} pass={pass} addr={p.building}/{p.floor} area={p.room} centre={accepted} direct={zone} rejects={rejects}/{tests} pad={spawn} npcOrigin={origin} dispatch={dispatch} noBay={safe} at={pad:F2}");
            return pass;
        }
        ValleyCharacterDemo crossingPartner;

        // Exercise real orders on one measured flight. Delaying the uphill
        // start reproduces the head-on jam beside the bottom lobby; a second
        // run releases both walkers immediately to meet on the incline.
        IEnumerator ReviewPassing(){
            ValleyCharacterDemo first=null,second=null;
            for(int i=1;i<=Rules.Players;i++){
                var unit=Actor(i);
                if(!Alive(i)||!unit||!unit.ReviewObserver||!unit.MayClimb||unit.GuardSlot>=0||
                   unit.FloorActive||members[i].team!=PlayerTeam)continue;
                if(!first)first=unit;
                else{second=unit;break;}
            }
            var deck=Array.Find(ValleyTower.All,a=>a.first<0);
            if(!first||!second||deck==null){
                LevelReviewOK=false;Debug.LogError("MATCH PASSING needs a deck and two allied foot soldiers");yield break;
            }
            var flight=ValleyTower.Stairs(deck.number,deck.first);
            if(flight.Count<3||!LevelSurface(flight[0],out var lower)||
               !LevelSurface(flight[flight.Count-1],out var upper)){
                LevelReviewOK=false;Debug.LogError("MATCH PASSING missing landings");yield break;
            }
            var up=Vector3.ProjectOnPlane(upper-lower,Vector3.up);
            float span=up.magnitude;
            if(span<4){LevelReviewOK=false;Debug.LogError("MATCH PASSING short flight");yield break;}
            up/=span;
            float threshold=Mathf.Clamp(Vector3.Distance(flight[1],flight[0])-.1f,1.35f,3.2f);
            var right=Vector3.Cross(Vector3.up,up);
            var m=Member(first);var n=Member(second);
            var homeA=new Pose(first.Position,first.Figure.rotation);
            var homeB=new Pose(second.Position,second.Figure.rotation);
            var orderA=first.raidGoal;var orderB=second.raidGoal;
            float rangeA=first.taskRange,rangeB=second.taskRange;
            var roleA=m.duty;var roleB=n.duty;
            bool stopped=aiStopped,freeze=skipCapture;
            var inspector=inspectingActor;var other=crossingPartner;
            int passed=0;
            try{
                aiStopped=true;skipCapture=true;
                for(int pass=0;pass<2&&MatchLive&&first&&second&&first.Health>0&&second.Health>0;pass++){
                    bool late=pass==0;
                    // Keep the lower walker at its starting pad until the
                    // returning walker actually reaches the bottom segment.
                    inspectingActor=second;crossingPartner=late?null:first;
                    first.TrialPose(new Pose(lower,Quaternion.LookRotation(up)),late?lower:upper,BattleDuty.Capture,.35f,null);
                    second.TrialPose(new Pose(upper,Quaternion.LookRotation(-up)),lower,BattleDuty.Capture,.35f,null);
                    m.lastPosition=lower;n.lastPosition=upper;
                    int before=first.StairPasses+second.StairPasses;
                    int aborts=first.FloorAborts+second.FloorAborts;
                    int f1=first.FloorFlights,f2=second.FloorFlights;
                    bool planned=(late||first.PlanFloorTrip(0,0,upper,false))&&second.PlanFloorTrip(deck.number,deck.first,lower,false);
                    var a=first.Position;var b=second.Position;
                    float start=Time.time,stop=start+9+span*1.3f,release=late?-1:0;
                    float tightest=span,side=0,station=-1,maxStep=0;
                    bool continuous=true,met=false;
                    while(planned&&MatchLive&&first&&second&&first.Health>0&&second.Health>0&&
                          (first.FloorActive||second.FloorActive)&&Time.time<stop){
                        yield return null;
                        if(!first||!second)break;
                        var x=first.Position;var y=second.Position;
                        if(late&&release<0&&Vector3.Distance(y,lower)<threshold){
                            release=Time.time-start;first.Order(upper,BattleDuty.Capture,.35f);
                            planned=first.PlanFloorTrip(0,0,upper,false);crossingPartner=first;
                        }
                        float step=Mathf.Max(Vector3.Distance(a,x),Vector3.Distance(b,y));
                        if(step>.08f+Mathf.Max(.016f,Time.deltaTime)*5)continuous=false;
                        maxStep=Mathf.Max(maxStep,step);
                        // Minimum separation along each pair of frame segments.
                        // Comparing endpoints alone could miss a position swap.
                        var from=Vector3.ProjectOnPlane(a-b,Vector3.up);
                        var to=Vector3.ProjectOnPlane(x-y,Vector3.up);
                        var move=to-from;
                        float u=move.sqrMagnitude>.0000001f?Mathf.Clamp01(-Vector3.Dot(from,move)/move.sqrMagnitude):0;
                        tightest=Mathf.Min(tightest,(from+u*move).magnitude);
                        if(!met&&Vector3.Dot(to,up)>=0){
                            met=true;side=Vector3.Dot(to,right);
                            station=Vector3.Dot((x+y)*.5f-lower,up);
                        }
                        if(!first.FloorActive)crossingPartner=null;
                        if(!second.FloorActive)inspectingActor=null;
                        a=x;b=y;
                    }
                    if(!first||!second)break;
                    float width=.25f*(first.ActorScale+second.ActorScale);
                    int yields=first.StairPasses+second.StairPasses-before;
                    float gapA=Vector3.Distance(a,upper),gapB=Vector3.Distance(b,lower);
                    int delta=first.FloorAborts+second.FloorAborts-aborts;
                    bool finish=MatchLive&&planned&&first.Health>0&&second.Health>0&&
                        !first.FloorActive&&!second.FloorActive&&gapA<.65f&&gapB<.65f&&
                        first.FloorFlights==f1+1&&second.FloorFlights==f2+1;
                    bool area=late?station>=0&&station<=threshold:station>threshold&&station<span-threshold;
                    bool success=finish&&continuous&&release>=0&&met&&area&&side>.05f&&
                        tightest+.002f>=width&&yields>0&&delta==0;
                    if(success)passed++;
                    Debug.Log($"MATCH PASSING WALK pass={success} deck={deck.number} lobby={late} released={release:F2} planned={planned} crossed={met} station={station:F2}/{span:F2} right={side:F3} separation={tightest:F4} needed={width:F4} yields={yields} finish={finish} gap={gapA:F3}/{gapB:F3} aborts={delta} continuous={continuous} maxStep={maxStep:F3} seconds={Time.time-start:F2}");
                }
            }finally{
                if(first&&first.Health>0){
                    first.TrialPose(homeA,orderA,roleA,rangeA,null);
                    m.lastPosition=first.Position;m.nextOrder=0;
                }
                if(second&&second.Health>0){
                    second.TrialPose(homeB,orderB,roleB,rangeB,null);
                    n.lastPosition=second.Position;n.nextOrder=0;
                }
                inspectingActor=inspector;crossingPartner=other;
                aiStopped=stopped;skipCapture=freeze;
            }
            LevelReviewOK&=passed==2;
            Debug.Log($"MATCH PASSING SUMMARY pass={passed==2} success={passed}/2");
        }

        internal IEnumerator ReviewLevels(){
            LevelReviewOK=false;
            if(!haveLevels||streets==null||!ValleyBlock.Active||!MatchLive){Debug.LogError("MATCH LEVEL missing upper block or level configuration");yield break;}
            int homes=0,floors=0,shops=0,decks=0,stops=0,samples=0,stairs=0,bad=0,checkedSites=0;
            bool links=streets.DoorCount==ValleyTower.All.Length&&streets.Connected();
            bool registry=levelSet.buildings.Length==ValleyTower.All.Length;
            void Fault(ValleyTower.Address a,int f,string kind,Vector3 point){
                if(++bad<=12)Debug.LogWarning($"MATCH LEVEL problem building={a.number} floor={f} kind={kind} at={point:F3}");
            }
            foreach(var a in ValleyTower.All){
                int before=bad;
                if(Array.IndexOf(levelSet.buildings,a.number)<0){registry=false;Fault(a,a.first,"registry",a.zero);}
                if(a.first<0)decks++;else if(a.layout=="shop")shops++;else homes++;
                var car=ValleyLift.Find(a.number);
                if(!ValleyTower.TryNode(a.number,a.first,"Entrance",out var gate)||!LevelSurface(gate,out _))
                    Fault(a,a.first,"entrance",gate);
                for(int f=a.first;f<=a.top;f++){
                    floors++;
                    if(!ValleyTower.TryNode(a.number,f,"Post",out var p)||!LevelSurface(p,out var floor)||
                        !ValleyTower.TryLocate(floor,out int house,out int storey,out var area)||
                        house!=a.number||storey!=f||area is "Lift" or "Stairs")
                        Fault(a,f,"post",p);
                    if(!ValleyTower.TryNode(a.number,f,"Lobby",out var hub)||!LevelSurface(hub,out _))Fault(a,f,"hall",hub);
                    if(a.lift?.Length==3){
                        stops++;
                        var door=a.Node(a.threshold,f);
                        if(!car||!car.Usable||f>car.Floors||Vector3.Distance(car.Landing(f),door)>.12f||
                            Vector3.Distance(car.Lobby(f),a.Node(a.lift,f))>.22f||!LevelSurface(car.Lobby(f),out _))
                            Fault(a,f,"lift",door);
                    }
                    if(f==a.top&&a.first>0)continue;
                    var path=ValleyTower.Stairs(a.number,f);
                    if(path.Count<3){Fault(a,f,"flight",hub);continue;}
                    var top=a.first<0?gate:a.Node(a.hall,f+1);
                    if(Vector3.Distance(path[0],hub)>.08f||Vector3.Distance(path[^1],top)>.08f)
                        Fault(a,f,"end",top);
                    stairs++;
                    bool blocked=false;
                    for(int k=1;k<path.Count&&!blocked;k++){
                        var source=path[k-1];var target=path[k];
                        int n=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(source,target)/.32f));
                        for(int i=1;i<=n;i++){
                            samples++;
                            var seed=Vector3.Lerp(source,target,(float)i/n);
                            if(!LevelSurface(seed,out _)){Fault(a,f,"tread",seed);blocked=true;break;}
                        }
                    }
                    if((f-a.first)%4==3)yield return null;
                }
                Debug.Log($"MATCH LEVEL HOUSE {a.number} kind={a.layout} floors={a.first}..{a.top} errors={bad-before} gate={gate:F2}");
            }
            bool zones=true;
            foreach(var p in levelPosts){
                if(!byLabel.TryGetValue(p.id,out var site)||!site.InBuilding){zones=false;continue;}
                checkedSites++;zones&=ReviewLevelArea(site);
            }
            bool shape=homes>0&&floors>homes&&shops>0&&decks>0&&stops>0&&stairs>0;
            if(!BattleRules.Has("--match-ground-only")&&levelMode.extra!=null)
                foreach(var name in levelMode.extra){
                    var p=Array.Find(levelSet.posts,r=>r!=null&&r.id==name);
                    if(p==null||BuildingOpen(p.building)&&!levelSites.ContainsKey(name))zones=false;
                }
            LevelReviewOK=shape&&registry&&links&&bad==0&&zones;
            if(BattleRules.Param("--match-levels")=="ramp")yield return ReviewRampAccess();
            if(BattleRules.Param("--match-levels")=="stairs-meet")yield return ReviewPassing();
            Debug.Log($"MATCH LEVEL SUMMARY pass={LevelReviewOK} links={links} doors={streets.DoorCount} apartments={homes} shops={shops} deck={decks} floors={floors} liftStops={stops} paths={stairs} samples={samples} faults={bad} posts={checkedSites} registry={registry} listed={levelSet.buildings.Length} mode={Rules.mode}");
        }

        // Real pedestrian controller from the edge of each exported driveway.
        // Only the initial placement and finally restoration are scripted.
        IEnumerator ReviewRampAccess(){
            ValleyCharacterDemo actor=null;
            for(int i=1;i<=Rules.Players;i++){
                var unit=Actor(i);
                if(Alive(i)&&unit&&unit.ReviewObserver&&unit.MayClimb&&members[i].team==PlayerTeam){
                    actor=unit;break;
                }
            }
            if(!actor){LevelReviewOK=false;Debug.LogError("MATCH RAMP no foot soldier");yield break;}
            var m=Member(actor);
            var prior=new Pose(actor.Figure.position,actor.Figure.rotation);
            var priorGoal=actor.raidGoal;
            bool stopped=aiStopped,freeze=skipCapture;
            var inspector=inspectingActor;
            int attempted=0,passed=0,roads=0;
            try{
                aiStopped=true;skipCapture=true;inspectingActor=actor;
                foreach(var road in ValleyQuarter.Site.Sheet.roads){
                    if(!road.slope)continue;
                    roads++;
                    if(!PedestrianRamp.Read(road,out var ramp)){
                        Debug.LogWarning($"MATCH RAMP invalid endpoints lane={roads}");
                        continue;
                    }
                    for(int way=0;way<2;way++){
                        bool down=way==1;
                        float edge=(down?1:-1)*Mathf.Max(.14f,ramp.halfWidth-.17f);
                        float lane=Mathf.Clamp(edge,-ramp.halfWidth*.45f,ramp.halfWidth*.45f);
                        var origin=ramp.Sample(ramp.length*.5f,edge);
                        var goal=ramp.Sample(down?ramp.length+1.24f:-1.24f,lane);
                        attempted++;
                        if(!LevelSurface(origin,out var start)||!LevelSurface(goal,out var pin)){
                            Debug.LogWarning($"MATCH RAMP no support lane={roads} down={down} from={origin:F3} to={goal:F3}");
                            continue;
                        }
                        actor.ResetFloorTrip();actor.ClearContact();
                        actor.Figure.SetPositionAndRotation(start,Quaternion.LookRotation(ramp.across*Mathf.Sign(edge)));
                        Physics.SyncTransforms();m.lastPosition=actor.Position;
                        actor.Order(pin,BattleDuty.Capture,.32f);
                        int aborts=actor.FloorAborts;
                        bool route=actor.PlanFloorTrip(down?ramp.building:0,down?ValleyTower.Find(ramp.building).first:0,pin,false)&&actor.FloorPhase=="ramp";
                        float begin=Time.time,limit=begin+8+ramp.length*.9f;
                        float far=0,travel=0,maxStep=0;
                        bool continuous=true;
                        Vector3 prev=actor.Position;
                        while(route&&actor.FloorActive&&Time.time<limit&&MatchLive&&actor.Health>0){
                            yield return null;
                            var pos=actor.Position;var jump=Vector3.Distance(prev,pos);
                            maxStep=Mathf.Max(maxStep,jump);travel+=jump;prev=pos;
                            far=Mathf.Max(far,Mathf.Abs(ramp.Lane(pos)));
                            if(jump>.18f+Mathf.Max(.016f,Time.deltaTime)*6)continuous=false;
                        }
                        var finish=actor.Position;
                        bool inside=ValleyTower.TryLocate(finish,out int number,out int floor,out _);
                        bool layer=down?inside&&number==ramp.building&&floor<0:!inside;
                        float gap=Vector3.Distance(finish,pin);
                        bool pass=route&&continuous&&layer&&far<ramp.halfWidth+.04f&&
                            !actor.FloorActive&&gap<.65f&&travel>ramp.length*.45f&&actor.Health>0&&
                            MatchLive&&actor.FloorAborts==aborts;
                        if(pass)passed++;
                        Debug.Log($"MATCH RAMP WALK pass={pass} lane={roads} down={down} start={start:F2} pos={finish:F2} goal={pin:F2} floor={floor} route={route} active={actor.FloorActive} time={Time.time-begin:F2} travel={travel:F2} gap={gap:F2} edge={ramp.halfWidth-far:F3} maxStep={maxStep:F3} continuous={continuous}");
                    }
                }
            }finally{
                actor.ResetFloorTrip();actor.raidGoal=priorGoal;
                actor.Figure.SetPositionAndRotation(prior.position,prior.rotation);
                Physics.SyncTransforms();actor.ClearContact();m.lastPosition=actor.Position;m.nextOrder=0;
                inspectingActor=inspector;aiStopped=stopped;skipCapture=freeze;
            }
            bool all=roads>0&&attempted==2*roads&&passed==attempted;
            LevelReviewOK&=all;
            Debug.Log($"MATCH RAMP SUMMARY pass={all} lanes={roads} attempts={attempted} success={passed}");
        }

        // An address can be a mission ID, e.g. H, or an actual house number.
        // Numeric floors and 'top' are also valid for houses without objectives.
        bool ReviewAddress(string spec,out ValleyTower.Address a,out BattlePost post,out int floor,out string kind){
            a=null;post=null;floor=0;kind="";
            if(!haveLevels||string.IsNullOrEmpty(spec)||Active||!MatchLive||player.Car||player.Bicycle)return false;
            var parts=spec.Split(':');
            int n;
            if(byLabel.TryGetValue(parts[0],out post)){
                if(!post.InBuilding)return false;
                n=post.level.building;floor=post.level.floor;
            }else if(!int.TryParse(parts[0],out n))return false;
            a=ValleyTower.Find(n);
            if(a==null||!BuildingOpen(n))return false;
            if(floor==0)floor=a.first;
            if(parts.Length>=2){
                kind=parts[1];
                if(kind=="top")floor=a.top;
                else if(kind is not ("stairs" or "lift" or "ride")&&!int.TryParse(kind,out floor))return false;
            }
            if(floor<a.first||floor>a.top)return false;
            if(post!=null&&post.level.floor!=floor)post=null;
            return true;
        }
        bool TripLens(ValleyCharacterDemo actor){
            if(!ViewingFromDesk)return false;
            var at=actor.Position+Vector3.up*.98f;
            // The diagonal can be blocked on both sides of a stair.
            // Test a view along the flight before trying a closer view.
            for(int i=0;i<24;i++){
                float yaw=i%4*90+(i%8<4?26:0);
                var axis=Quaternion.Euler(0,yaw,0)*actor.Figure.forward;
                var eye=at+axis*(i<8?2.2f:i<16?1.55f:1.06f)+Vector3.up*.32f;
                if(LensInside(eye)||!ClearReviewSight(eye,at,actor.Figure,null))continue;
                var aim=Quaternion.LookRotation(at-eye);
                deskPitch=aim.eulerAngles.x;deskYaw=aim.eulerAngles.y;
                strategic.transform.SetPositionAndRotation(eye,aim);
                return true;
            }
            return false;
        }
        internal IEnumerator ReviewLevelTrip(string spec,Action<string> save){
            TripReviewOK=false;
            if(!ReviewAddress(spec,out var a,out var target,out int to,out var kind)||
                kind is "lift" or "ride" or "stairs"){Debug.LogError("MATCH LEVEL invalid trip "+spec);yield break;}
            bool walk=BattleRules.Has("--match-floor-stairs"),ride=BattleRules.Has("--match-floor-lift");
            bool back=BattleRules.Has("--match-floor-return"),hold=BattleRules.Has("--match-floor-capture");
            if(walk&&ride||ride&&(to==a.first||!ValleyLift.Find(a.number))||
                hold&&(target==null||target.disabled||target.locked||!Rules.Posts)){Debug.LogError("MATCH LEVEL invalid trip options");yield break;}
            ValleyCharacterDemo actor=null;
            for(int i=1;i<=Rules.Players;i++){
                var unit=Actor(i);
                if(!Alive(i)||!unit||!unit.ReviewObserver||!unit.MayClimb||members[i].team!=PlayerTeam)continue;
                actor=unit;break;
            }
            if(!actor){Debug.LogError("MATCH LEVEL no foot soldier");yield break;}
            var m=Member(actor);
            bool stopped=aiStopped,freeze=skipCapture;
            var prior=new Pose(actor.Figure.position,actor.Figure.rotation);
            int trips=actor.FloorArrivals,flights=actor.FloorFlights,calls=actor.FloorCalls;
            int boards=actor.FloorBoards,failed=actor.FloorAborts,changed=actor.FloorReplans;
            int diverted=actor.FloorFallbacks;
            var gate=a.Node(a.gate,a.first);
            var goal=a.Node(a.post,to);
            if(!LevelSurface(gate,out var start)){Debug.LogError("MATCH LEVEL no step at gate");yield break;}
            bool moving=true,arrived=false,captured=!hold;
            float maxJump=0,travel=0,begin=Time.time;
            int frames=0,preference=walk?1:ride?2:0;
            try{
                aiStopped=true;skipCapture=!hold;inspectingActor=actor;
                if(save!=null)DeskCamera(2);
                // This is the only setup move. Between gate, lobby, hall,
                // cabin, post and exit the real actor controller owns position.
                actor.ResetFloorTrip();actor.ClearContact();
                actor.Figure.SetPositionAndRotation(start,a.turn*Quaternion.Euler(0,180,0));
                Physics.SyncTransforms();m.lastPosition=actor.Position;
                var prev=actor.Position;
                string last="";
                int pictures=0;
                for(int leg=0;leg<(back?2:1);leg++){
                    var pin=leg==0?goal:gate;
                    actor.Order(pin,BattleDuty.Capture,.32f);
                    if(!actor.PlanFloorTrip(leg==0?a.number:0,leg==0?to:0,pin,true,preference)){
                        Debug.LogError("MATCH LEVEL no plan leg="+leg);yield break;
                    }
                    float until=Time.time+Mathf.Max(45,25+Mathf.Abs(to)*14);
                    float wall=Time.realtimeSinceStartup+Mathf.Max(120,60+Mathf.Abs(to)*30);
                    bool treadSeen=false;
                    float stairsY=prev.y;
                    while(actor.FloorActive&&MatchLive&&Time.time<until&&Time.realtimeSinceStartup<wall&&actor.Health>0){
                        yield return null;
                        var pos=actor.Position;var delta=pos-prev;float distance=delta.magnitude;
                        maxJump=Mathf.Max(maxJump,distance);travel+=distance;frames++;
                        if(distance>.18f+Mathf.Max(.016f,Time.deltaTime)*6)moving=false;
                        prev=pos;
                        if(!actor.FloorActive)break;
                        string now=actor.FloorPhase;
                        if(now!=last){
                            last=now;
                            if(now=="stairs")stairsY=pos.y;
                            Debug.Log($"MATCH LEVEL STEP slot={m.index} leg={leg} phase={now} t={Time.time-begin:F2} at={pos:F3}");
                        }else if(now=="stairs"&&!treadSeen&&Mathf.Abs(pos.y-stairsY)>.94f){
                            treadSeen=true;
                            now=pos.y>stairsY?"up":"down";
                            Debug.Log($"MATCH LEVEL FLIGHT slot={m.index} leg={leg} direction={now} t={Time.time-begin:F2} at={pos:F3}");
                        }else continue;
                        if(save!=null&&pictures<12&&now is "hall" or "stairs" or "wait" or "board" or "ride" or "leave" or "up" or "down"){
                            if(!TripLens(actor)){
                                Debug.LogWarning($"MATCH LEVEL camera blocked phase={now} at={pos:F3}");
                                continue;
                            }
                            yield return new WaitForEndOfFrame();
                            float beforeSave=Time.realtimeSinceStartup;
                            save("03-Trip-"+(++pictures)+"-"+now);
                            // Image I/O never consumes the wall watchdog budget.
                            // The match, movement and simulated timeout run as usual.
                            wall+=Time.realtimeSinceStartup-beforeSave;
                        }
                    }
                    float gap=Vector3.Distance(actor.Position,pin);
                    bool place=ValleyTower.TryLocate(actor.Position,out int building,out int f,out string room);
                    bool match=leg==0?place&&building==a.number&&f==to&&
                        (target==null||target.Contains(actor.Position)):!place;
                    arrived=!actor.FloorActive&&gap<.73f&&match&&actor.Health>0&&MatchLive;
                    Debug.Log($"MATCH LEVEL ARRIVE leg={leg} ok={arrived} gap={gap:F2} room={room} at={actor.Position:F3} goal={pin:F3} last={last}");
                    if(!arrived)break;
                    if(leg==0&&hold){
                        inspectingActor=null;
                        float expiry=Time.time+Rules.capture+Rules.neutral+4;
                        while(MatchLive&&Time.time<expiry&&target.owner!=m.team)yield return null;
                        captured=target.owner==m.team;
                        inspectingActor=actor;
                        Debug.Log($"MATCH LEVEL HOLD pass={captured} id={target.id} owner={target.owner} occupant={m.team} control={target.progress:F3}");
                    }
                }
                int rides=actor.FloorArrivals-trips,legs=back?2:1;
                int climbs=actor.FloorFlights-flights,minimum=legs*(to<0?1:Mathf.Abs(to-a.first));
                bool vehicle=!ride||rides==legs&&actor.FloorCalls-calls>=legs&&actor.FloorBoards-boards>=legs;
                bool climbed=!walk||rides==0&&climbs>=minimum;
                TripReviewOK=moving&&arrived&&captured&&vehicle&&climbed&&frames>1&&actor.FloorAborts==failed;
                Debug.Log($"MATCH LEVEL TRIP pass={TripReviewOK} address={a.number}/{to} trips={rides} stairs={climbs} calls={actor.FloorCalls-calls} boards={actor.FloorBoards-boards} fallback={actor.FloorFallbacks-diverted} replans={actor.FloorReplans-changed} aborts={actor.FloorAborts-failed} maxStep={maxJump:F3} m={travel:F2} sec={Time.time-begin:F2} frames={frames} continuous={moving} captured={captured}");
            }finally{
                inspectingActor=null;actor.ResetFloorTrip();
                actor.Figure.SetPositionAndRotation(prior.position,prior.rotation);Physics.SyncTransforms();
                m.lastPosition=actor.Position;m.nextOrder=0;actor.ClearContact();
                if(save!=null)DeskCamera(0);
                aiStopped=stopped;skipCapture=freeze;
            }
        }
        internal IEnumerator ReviewLevelEnd(string spec,Action<string> save){
            EndLevelOK=false;
            if(!ReviewAddress(spec,out var a,out _,out int floor,out var kind)){
                Debug.LogError("MATCH LEVEL invalid final address "+spec);yield break;
            }
            Vector3 at=a.Node(a.post,floor);bool cabin=kind is "lift" or "ride";
            var lift=ValleyLift.Find(a.number);
            int destination=floor==a.first?a.top:a.first;
            if(cabin){
                if(!lift||!lift.Usable){Debug.LogError("MATCH LEVEL missing lift "+spec);yield break;}
                int f=lift.Floor;
                if(!lift.IsOpen(f))lift.Call(f,f==a.top?-1:1);
                float expiry=Time.time+45;
                while(MatchLive&&!lift.IsOpen(f)&&Time.time<expiry)yield return null;
                if(!lift.IsOpen(f)){Debug.LogError("MATCH LEVEL failed to open "+spec);yield break;}
                floor=f;destination=f==a.first?a.top:a.first;
                at=lift.Landing(f)-a.turn*Vector3.forward*1.26f;
                lift.HoldOpen();
            }else if(kind=="stairs"){
                int low=a.first<0?a.first:Mathf.Min(floor,a.top-1);
                var leg=ValleyTower.Stairs(a.number,low);
                if(leg.Count<4){Debug.LogError("MATCH LEVEL missing stairs "+spec);yield break;}
                at=leg[leg.Count/2];floor=low;
            }
            if(!LevelSurface(at,out var pad)){Debug.LogError("MATCH LEVEL unsupported lens "+at);yield break;}
            // Isolate the end shot from ordinary deployment. The cabin, when
            // requested, moves only via its own dispatcher and platform.
            player.Warp(pad,a.yaw);
            Physics.SyncTransforms();
            player.Step(1/60f,default);yield return null;
            if(!MatchLive){Debug.LogError("MATCH LEVEL ended before camera setup");yield break;}
            if(save!=null){
                yield return new WaitForEndOfFrame();save("03-Storey");
                OpenSurvey=true;yield return null;yield return new WaitForEndOfFrame();save("03-Storey-Map");OpenSurvey=false;
            }
            bool carOK=!cabin||lift.Contains(player.transform.position);
            if(cabin&&carOK&&kind=="ride"){
                float begin=lift.Height;
                carOK=lift.Select(destination);
                float until=Time.time+18;
                while(MatchLive&&Time.time<until&&(!lift.Moving||Mathf.Abs(lift.Height-begin)<.65f))yield return null;
                carOK&=lift.Moving&&lift.Contains(player.transform.position)&&Mathf.Abs(lift.Height-begin)>=.65f;
            }
            bool room=ValleyTower.TryLocate(player.transform.position,out int building,out int actual,out var area);
            bool level=kind=="ride"||actual==floor;
            if(kind=="stairs")level=actual==floor||actual==floor+1;
            EndLevelOK=MatchLive&&room&&building==a.number&&level&&carOK&&(!cabin||area=="Lift")&&
                (kind!="stairs"||area=="Stairs")&&player.Health>0&&!LensInside(player.view.transform.position);
            Debug.Log($"MATCH LEVEL END pass={EndLevelOK} address={spec} building={building} floor={actual} room={area} moving={cabin&&lift.Moving} feet={player.transform.position:F3} eye={player.view.transform.position:F3}");
        }
        internal void CountFloorEntry(string id,Vector3 at){
            if(!levelSites.TryGetValue(id,out var level)||!level.Indoor)return;
            level.arrivals++;
            if(!level.Accepts(at))level.wrongFloor++;
        }
        internal void LevelSummary(){
            if(!haveLevels||members==null)return;
            foreach(var site in levelPosts)
                Debug.Log($"MATCH FLOOR ENTRY site={site.id} building={site.building} floor={site.floor} origin={player.MatchOrigin(site.id)} npc={site.arrivals} outside={site.wrongFloor}");
            int flights=0,calls=0,boards=0,trips=0,fallback=0,reroute=0,aborts=0;
            for(int i=1;i<=Rules.Players;i++){
                var unit=Actor(i);if(!unit)continue;
                flights+=unit.FloorFlights;calls+=unit.FloorCalls;boards+=unit.FloorBoards;
                trips+=unit.FloorArrivals;fallback+=unit.FloorFallbacks;reroute+=unit.FloorReplans;aborts+=unit.FloorAborts;
            }
            Debug.Log($"MATCH VERTICAL floors={flights} calls={calls} boards={boards} trips={trips} fallback={fallback} replans={reroute} aborts={aborts} posts={levelPosts.Count} gaps={LocalGaps} checks={GapChecks}");
        }
    }
}
