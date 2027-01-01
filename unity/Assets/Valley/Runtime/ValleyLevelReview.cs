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

        // Keep the old continuous horizontal clearance test, but clip the
        // frame interval to when the two standing bodies can actually touch.
        // The two runs above the car park overlap in plan for several metres.
        static float PassingSweep(Vector3 start,Vector3 end,float heightA,float heightB,
                                  out float planar,out float rise){
            var delta=end-start;
            var flat=new Vector2(start.x,start.z);
            var travel=new Vector2(delta.x,delta.z);
            float u=travel.sqrMagnitude>1e-9f?Mathf.Clamp01(-Vector2.Dot(flat,travel)/travel.sqrMagnitude):0;
            planar=(flat+u*travel).magnitude;rise=Mathf.Abs(start.y+u*delta.y);
            // Foot A minus foot B must be in [-heightA, heightB]. Clamp
            // the closest instant to this interval, including its edges.
            if(Mathf.Abs(delta.y)<1e-6f)
                return start.y< -heightA||start.y>heightB?float.PositiveInfinity:planar;
            float a=(-heightA-start.y)/delta.y,b=(heightB-start.y)/delta.y;
            float lo=Mathf.Max(0,Mathf.Min(a,b)),hi=Mathf.Min(1,Mathf.Max(a,b));
            return lo>hi?float.PositiveInfinity:(flat+Mathf.Clamp(u,lo,hi)*travel).magnitude;
        }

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
            var capA=first.Figure.GetComponent<CapsuleCollider>();
            var capB=second.Figure.GetComponent<CapsuleCollider>();
            if(!capA||!capB){LevelReviewOK=false;Debug.LogError("MATCH PASSING missing foot colliders");yield break;}
            float heightA=Mathf.Max(2.04f,capA.height)*first.ActorScale;
            float heightB=Mathf.Max(2.04f,capB.height)*second.ActorScale;
            float width=Mathf.Max(.25f,capA.radius)*first.ActorScale+Mathf.Max(.25f,capB.radius)*second.ActorScale;
            // Progress follows the same 3-D pins as AddStairs, including
            // switchbacks. A single entrance/exit axis reverses on the return run.
            var arc=new float[flight.Count];
            for(int i=1;i<flight.Count;i++)arc[i]=arc[i-1]+Vector3.Distance(flight[i-1],flight[i]);
            float length=arc[arc.Length-1];
            float Station(Vector3 feet,out Vector3 heading){
                float best=float.PositiveInfinity,s=0;heading=Vector3.zero;
                for(int i=1;i<flight.Count;i++){
                    var leg=flight[i]-flight[i-1];
                    if(leg.sqrMagnitude<1e-6f)continue;
                    var rel=feet-flight[i-1];
                    float u=Mathf.Clamp01(Vector3.Dot(rel,leg)/leg.sqrMagnitude);
                    float d=(rel-u*leg).sqrMagnitude;
                    if(d>=best)continue;
                    best=d;s=Mathf.Lerp(arc[i-1],arc[i],u);
                    heading=leg;
                }
                return s;
            }
            // Each walker gets the same travel budget starting at release.
            // Never extend the downhill deadline on behalf of a held partner.
            float budget=9+Mathf.Max(span*1.3f,length/1.85f);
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
                    float start=Time.time,release=late?-1:0,upTime=-1,downTime=-1;
                    float tightest=float.PositiveInfinity,side=0,station=-1,maxStep=0;
                    float planar=float.PositiveInfinity,rise=0,crossRise=0;
                    float previous=Station(a,out _)-Station(b,out _);
                    bool continuous=true,met=false;
                    while(planned&&MatchLive&&first&&second&&first.Health>0&&second.Health>0&&
                          (first.FloorActive||second.FloorActive)&&
                          (!second.FloorActive||Time.time-start<budget)&&
                          (!first.FloorActive||release>=0&&Time.time-start-release<budget)){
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
                        var from=a-b;var to=x-y;
                        float clearance=PassingSweep(from,to,heightA,heightB,out float flat,out float dy);
                        if(flat<planar){planar=flat;rise=dy;}
                        tightest=Mathf.Min(tightest,clearance);
                        if(!met){
                            float next=Station(x,out _)-Station(y,out _);
                            if(previous<0&&next>=0){
                                float u=-previous/(next-previous);
                                var contact=Vector3.Lerp(from,to,u);
                                var centre=Vector3.Lerp(a+b,x+y,u)*.5f;
                                station=Station(centre,out var heading);
                                var right=Vector3.Cross(Vector3.up,heading).normalized;
                                side=Vector3.Dot(contact,right);
                                crossRise=Mathf.Abs(contact.y);
                                met=crossRise<=.59f&&contact.sqrMagnitude<1.8f*1.8f;
                            }
                            previous=next;
                        }
                        if(release>=0&&upTime<0&&!first.FloorActive)upTime=Time.time-start-release;
                        if(downTime<0&&!second.FloorActive)downTime=Time.time-start;
                        if(!first.FloorActive)crossingPartner=null;
                        if(!second.FloorActive)inspectingActor=null;
                        a=x;b=y;
                    }
                    if(!first||!second)break;
                    int yields=first.StairPasses+second.StairPasses-before;
                    float gapA=Vector3.Distance(a,upper),gapB=Vector3.Distance(b,lower);
                    int delta=first.FloorAborts+second.FloorAborts-aborts;
                    bool finish=MatchLive&&planned&&first.Health>0&&second.Health>0&&
                        !first.FloorActive&&!second.FloorActive&&gapA<.65f&&gapB<.65f&&
                        first.FloorFlights==f1+1&&second.FloorFlights==f2+1;
                    bool area=late?station>=0&&station<=threshold:station>threshold&&station<length-threshold;
                    bool success=finish&&continuous&&release>=0&&met&&area&&side>.05f&&
                        tightest<float.PositiveInfinity&&tightest+.002f>=width&&yields>0&&delta==0;
                    if(success)passed++;
                    Debug.Log($"MATCH PASSING WALK pass={success} deck={deck.number} lobby={late} released={release:F2} planned={planned} crossed={met} station={station:F2}/{length:F2} right={side:F3} separation={tightest:F4} needed={width:F4} yields={yields} finish={finish} gap={gapA:F3}/{gapB:F3} aborts={delta} continuous={continuous} maxStep={maxStep:F3} seconds={Time.time-start:F2} upSec={upTime:F2} downSec={downTime:F2} budget={budget:F2} planar={planar:F4} rise={rise:F3} crossRise={crossRise:F3} span={span:F2}");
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

        ValleyCharacterDemo hallRelief;
        // Place a short file of allies on the same upper landing. The lift
        // starts wherever live dispatch left it. The inspectors never request a
        // car, pick a seat, press a button or push a walker through a doorway.
        IEnumerator ReviewLiftParty(){
            const int size=3;
            var team=new ValleyCharacterDemo[size];int chosen=0;
            for(int i=1;i<=Rules.Players&&chosen<size;i++){
                var a=Actor(i);
                if(Alive(i)&&a&&a.ReviewObserver&&a.MayClimb&&a.GuardSlot<0&&!a.FloorActive&&members[i].team==PlayerTeam)
                    team[chosen++]=a;
            }
            string spec=BattleRules.Param("--match-lift-site")??"301:4";
            if(chosen<size||!ReviewAddress(spec,out var site,out _,out int from,out _)||
               !ValleyLift.Find(site.number)||site.first<1||from-site.first<3){
                LevelReviewOK=false;
                Debug.LogError("MATCH LIFT PARTY needs three allied foot soldiers and an upper landing");
                yield break;
            }
            var top=site.Node(site.hall,from);
            var row=site.Node(site.post,from);
            var direction=Vector3.ProjectOnPlane(row-top,Vector3.up).normalized;
            var starts=new[]{top,row,row+direction*.86f};
            var goals=new[]{site.Node(site.post,site.first)+direction*.86f,site.Node(site.post,site.first),
                site.Node(site.gate,site.first)};
            var poses=new Pose[size];var roles=new BattleDuty[size];var orders=new Vector3?[size];
            var ranges=new float[size];var prior=new Vector3[size];var current=new Vector3[size];
            var calls=new int[size];var boards=new int[size];var trips=new int[size];
            var stairs=new int[size];var aborts=new int[size];var diverted=new int[size];
            var anchors=new Vector3[size];var progress=new float[size];
            for(int k=0;k<size;k++){
                var a=team[k];var m=Member(a);
                if(!LevelSurface(starts[k],out var start)||!LevelSurface(goals[k],out var goal)||
                   !ValleyTower.TryLocate(start,out int house,out int landing,out _)||house!=site.number||landing!=from){
                    LevelReviewOK=false;Debug.LogError($"MATCH LIFT PARTY invalid pad k={k} enter={starts[k]:F2} exit={goals[k]:F2}");
                    yield break;
                }
                starts[k]=start;goals[k]=goal;
                poses[k]=new Pose(a.Position,a.Figure.rotation);roles[k]=m.duty;orders[k]=a.raidGoal;ranges[k]=a.taskRange;
                calls[k]=a.FloorCalls;boards[k]=a.FloorBoards;trips[k]=a.FloorArrivals;stairs[k]=a.FloorFlights;
                aborts[k]=a.FloorAborts;diverted[k]=a.QueueDiversions;
            }
            bool stopped=aiStopped,freeze=skipCapture;
            var inspector=inspectingActor;var partner=crossingPartner;var relief=hallRelief;
            try{
                aiStopped=true;skipCapture=true;
                inspectingActor=team[0];crossingPartner=team[1];hallRelief=team[2];
                bool planned=true,continuous=true;
                float initial=Time.time,peakStep=0,spacing=99,hold=0;
                for(int k=0;k<size;k++){
                    var a=team[k];
                    a.TrialPose(new Pose(starts[k],site.turn),goals[k],BattleDuty.Capture,.32f,null);
                    Member(a).lastPosition=prior[k]=anchors[k]=starts[k];progress[k]=initial;
                    // The third walker continues to the street via the same lobby.
                    planned&=a.PlanFloorTrip(k==2?0:site.number,k==2?0:site.first,goals[k],true);
                }
                float until=initial+26+11*(from-site.first);
                int frames=0;
                while(planned&&MatchLive&&Time.time<until&&
                      (team[0].FloorActive||team[1].FloorActive||team[2].FloorActive)){
                    yield return null;frames++;
                    for(int k=0;k<size;k++){
                        var a=team[k];
                        if(!a||a.Fallen||a.Health<=0){planned=false;break;}
                        current[k]=a.Position;
                        float step=Vector3.Distance(prior[k],current[k]);
                        peakStep=Mathf.Max(peakStep,step);
                        if(step>.08f+Mathf.Max(.016f,Time.deltaTime)*5)continuous=false;
                        if(!a.FloorActive){
                            if(k==0)inspectingActor=null;
                            else if(k==1)crossingPartner=null;
                            else hallRelief=null;
                        }else if((current[k]-anchors[k]).sqrMagnitude>.22f*.22f){
                            anchors[k]=current[k];progress[k]=Time.time;
                        }else hold=Mathf.Max(hold,Time.time-progress[k]);
                        for(int j=0;j<k;j++){
                            var start=prior[j]-prior[k];var delta=current[j]-current[k]-start;
                            float u=delta.sqrMagnitude<.0000001f?0:Mathf.Clamp01(-Vector3.Dot(start,delta)/delta.sqrMagnitude);
                            spacing=Mathf.Min(spacing,(start+delta*u).magnitude-.25f*(team[j].ActorScale+a.ActorScale));
                        }
                    }
                    System.Array.Copy(current,prior,size);
                }
                int rides=0,walks=0,requests=0,yields=0;
                bool done=planned&&MatchLive&&continuous&&frames>1&&spacing>=-.002f&&hold<16.6f;
                for(int k=0;k<size;k++){
                    var a=team[k];if(!a){done=false;continue;}
                    int arrived=a.FloorArrivals-trips[k],climbed=a.FloorFlights-stairs[k];
                    requests+=a.FloorCalls-calls[k];yields+=a.QueueDiversions-diverted[k];
                    bool carried=arrived==1&&a.FloorBoards==boards[k]+1&&a.FloorCalls==calls[k]+1&&climbed==0;
                    bool walked=arrived==0&&climbed==from-site.first&&a.FloorBoards==boards[k];
                    if(carried)rides++;if(walked)walks++;
                    float gap=Vector3.Distance(a.Position,goals[k]);
                    bool landed=k==2||ValleyTower.TryLocate(a.Position,out int id,out int floor,out string room)&&
                        id==site.number&&floor==site.first&&room!="Lift";
                    done&=a.Health>0&&!a.FloorActive&&landed&&gap<.65f&&(carried||walked)&&a.FloorAborts==aborts[k];
                    Debug.Log($"MATCH LIFT WALKER k={k} slot={Member(a).index} carry={carried} stairs={climbed} phase={a.FloorPhase} gap={gap:F2} xyz={a.Position:F2} to={goals[k]:F2} aborts={a.FloorAborts-aborts[k]}");
                }
                done&=rides==2&&walks==1&&requests==2&&yields==1;
                LevelReviewOK&=done;
                Debug.Log($"MATCH LIFT PARTY pass={done} address={spec} calls={requests} arrived={rides} walking={walks} overflow={yields} spacingMargin={spacing:F3} peakStep={peakStep:F3} maxStill={hold:F2} sec={Time.time-initial:F2}");
            }finally{
                for(int k=0;k<size;k++){
                    var a=team[k];if(!a||a.Health<=0)continue;
                    a.TrialPose(poses[k],orders[k],roles[k],ranges[k],null);
                    var m=Member(a);m.lastPosition=a.Position;m.nextOrder=0;
                }
                inspectingActor=inspector;crossingPartner=partner;hallRelief=relief;
                aiStopped=stopped;skipCapture=freeze;
            }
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
            if(BattleRules.Param("--match-levels")=="lift-pair")yield return ReviewLiftParty();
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
            if(parts[0] is "highest" or "gallery"){
                foreach(var entry in objectives)if(entry.InBuilding&&!entry.locked&&entry.level.floor>1&&
                    (parts[0]!="gallery"||entry.level.room=="Gallery")&&
                    (post==null||entry.level.floor>post.level.floor))post=entry;
                if(post==null)return false;
                parts[0]=post.id;
            }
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
            bool stand=BattleRules.Has("--match-gallery-trip")&&a.layout=="gallery"&&to>1;
            if(stand)goal=ValleyGallery.Stand(a,to,-1);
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
                if(leg==0&&stand){
                    arrived&=ValleyGallery.Braced(actor.Position,a.turn*Vector3.forward);
                    if(save!=null&&TripLens(actor)){
                        yield return new WaitForEndOfFrame();save("Gallery-Arrival");
                    }
                }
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
            int flights=0,calls=0,boards=0,trips=0,fallback=0,reroute=0,aborts=0,seams=0,crowded=0;
            float hall=0;
            for(int i=1;i<=Rules.Players;i++){
                var unit=Actor(i);if(!unit)continue;
                flights+=unit.FloorFlights;calls+=unit.FloorCalls;boards+=unit.FloorBoards;
                seams+=unit.StairSupports;crowded+=unit.QueueDiversions;hall=Mathf.Max(hall,unit.PeakHallWait);
                trips+=unit.FloorArrivals;fallback+=unit.FloorFallbacks;reroute+=unit.FloorReplans;aborts+=unit.FloorAborts;
            }
            Debug.Log($"MATCH VERTICAL floors={flights} calls={calls} boards={boards} trips={trips} fallback={fallback} replans={reroute} aborts={aborts} posts={levelPosts.Count} gaps={LocalGaps} checks={GapChecks} joints={seams} queueFallback={crowded} peakHall={hall:F2}");
        }
    }
}
