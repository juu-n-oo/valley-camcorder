using System;
using UnityEngine;

namespace ValleyCamcorder
{
public sealed partial class ValleyStrategicView
{
    // Independent per-side orders. Inputs are public match state, reported
    // capture progress, and this side's own participants and route failures.
    enum Directive { Advance, Counter, Relief, Enclose, Hold, Reroute, Break,
        Search, Interdict, Survive, Chase, Scatter, Escort, Block, Recover, Run, Collect, Raid }

    sealed class FieldPlan
    {
        internal int side,primary=-1,wing=-1,revision,strength,infantry,press,cover,losses,latestLosses;
        internal int orders,assists,contacts,arrivals,blocked,activeArmor,activeBikes,scopes;
        internal float since,improved,bestDistance=float.PositiveInfinity,bestControl=-2;
        internal float lastCart,cartMoved;
        internal int screen=-1;
        internal float screenUntil;
        // Reports expire even when the objective stays the same. Count only
        // a squad's own live contacts, grouped by side of its approach.
        internal readonly int[] bearings=new int[4];
        internal int reports,pressureTicks,splitTicks;
        internal int courier=-1;
        internal int claims,staffed,unfilled,peakWait;
        internal readonly float[] travel;
        internal Directive intent;
        internal bool changed;
        internal readonly float[] avoid;
        internal readonly int[] requests;
        internal readonly int[] lastTask;
        internal readonly int[] diversion;
        internal readonly short[] assigned;
        internal readonly short[] bypass;
        internal FieldPlan(int id,int points,int roster){
            side=id;
            avoid=new float[points];
            travel=new float[roster];
            assigned=new short[points];
            bypass=new short[points];
            requests=new int[roster];lastTask=new int[roster];diversion=new int[roster];
            Array.Fill(requests,-1);Array.Fill(lastTask,-1);
        }
    }
    // In small and well-funded teams, all members used to crew aircraft or
    // drive armour before anyone could collect a token. Keep the last wave
    // on foot when mounted pickup is disabled. Seat zero is always the player.
    readonly bool[] couriers=new bool[ValleyPlayer.PatrolCapacity+1];
    bool FootCourier(int k)=>(uint)k<couriers.Length&&couriers[k];
    void ReserveCouriers(){
        Array.Clear(couriers,0,couriers.Length);
        if(!CargoOperation||Rules.carrierRide)return;
        for(int side=0;side<sides.Length;side++){
            int need=Mathf.Max(1,Rules.npcs/6);
            for(int i=Rules.Players;i>0&&need>0;i--){
                if(members[i].team!=side||members[i].removed)continue;
                couriers[i]=true;
                need--;
            }
        }
    }
    FieldPlan[] command;
    int nextBriefing;
    static readonly bool commandReview=BattleRules.Has("--command-review");
    bool CargoOperation=>Rules.mode is BattleKind.TreasureHunt or BattleKind.CaptureTheFlag;
    bool SweepOperation=>!Rules.Posts&&!IsLand&&!CargoOperation&&Rules.mode!=BattleKind.Escort;
    FieldPlan OrdersFor(int side)=>command!=null&&(uint)side<command.Length?command[side]:null;
    int ObjectiveCount=>IsLand?grid?.Length??0:objectives.Count;
    BattlePost OperationPoint(int k)=>k>=0&&k<ObjectiveCount?(IsLand?grid[k]:objectives[k]):null;
    int CurrentOrder(BattleMember m)=>CargoOperation&&m.item>=0?m.item:SweepOperation&&
        (m.duty is BattleDuty.Search or BattleDuty.Sniper or BattleDuty.Patrol or BattleDuty.Operator or BattleDuty.Transport)?
        m.searchSite:m.task;
    void ClearCommand(){
        command=null;nextBriefing=0;ClearOrderPanel();
        Array.Clear(couriers,0,couriers.Length);
    }
    void UpdateCommand(){
        if(Rules.Individual||aiStopped||sides==null||!MatchLive||elapsedTicks<nextBriefing)return;
        nextBriefing=elapsedTicks+8;
        if(command==null){
            command=new FieldPlan[sides.Length];
            int slots=Mathf.Max(2,Mathf.Max(ObjectiveCount,cargo.Count));
            if(Rules.mode==BattleKind.TreasureHunt)slots=Mathf.Max(slots,CacheCapacity);
            for(int i=0;i<command.Length;i++)command[i]=new FieldPlan(i,slots,members.Length);
        }
        foreach(var plan in command){
            if(sides[plan.side].outOfPlay)continue;
            ObserveCompany(plan);
            if(Rules.Posts||IsLand)PlanFront(plan);
            else if(CargoOperation)PlanCargo(plan);
            else if(Rules.mode==BattleKind.Escort)PlanCart(plan);
            else PlanSweep(plan);
            IssueBriefing(plan);
        }
    }
    bool OnDuty(int i,int side)=>members[i].team==side&&Alive(i)&&Rider(i)==null;
    void ObserveCompany(FieldPlan c){
        Array.Clear(c.assigned,0,c.assigned.Length);
        Array.Clear(c.bypass,0,c.bypass.Length);
        c.strength=c.infantry=c.contacts=c.arrivals=c.blocked=c.activeArmor=c.activeBikes=c.scopes=0;
        c.reports=0;
        Array.Clear(c.bearings,0,c.bearings.Length);
        float nearest=float.PositiveInfinity;
        bool movement=Rules.Posts||IsLand||SweepOperation;
        var target=movement?OperationPoint(c.primary):null;
        for(int i=1;i<=Rules.Players;i++){
            if(!OnDuty(i,c.side))continue;
            var m=members[i];
            var a=Actor(i);
            int job=CurrentOrder(m);
            if((uint)job<c.assigned.Length)c.assigned[job]++;
            if(movement&&(uint)m.bypassSite<c.bypass.Length&&roundTime<m.bypassUntil){
                c.bypass[m.bypassSite]++;
                if(c.diversion[i]!=m.diversions&&m.bypassSite==c.primary)c.blocked++;
            }
            c.diversion[i]=m.diversions;
            c.strength++;
            if(a.MayClimb)c.infantry++;
            if(a.BusyContact)c.contacts++;
            if(job<0||job!=c.primary)continue;
            if(a.armor)c.activeArmor++;
            else if(a.patrolBike)c.activeBikes++;
            if(m.duty==BattleDuty.Sniper)c.scopes++;
            if(target==null)continue;
            float gap=Vector3.Distance(a.Position,target.point);
            if(gap<target.radius+2)c.arrivals++;
            else if(!IsLand&&Rules.Posts&&gap<target.radius+46&&a.BusyContact&&
                (!target.InBuilding||Mathf.Abs(a.Position.y-target.point.y)<3)){
                var d=a.Position-target.point;
                int bearing=Mathf.Abs(d.x)>Mathf.Abs(d.z)?(d.x>0?0:1):(d.z>0?2:3);
                c.reports=Mathf.Max(c.reports,++c.bearings[bearing]);
            }
            nearest=Mathf.Min(nearest,gap);
        }
        c.latestLosses=sides[c.side].deaths;
        UpdateReports(c);
        if(target==null)return;
        float control=target.lead<0?0:target.progress*(target.lead==c.side?1:-1);
        if(nearest+3<c.bestDistance||control>c.bestControl+.045f){
            c.improved=roundTime;
            c.bestControl=Mathf.Max(control,c.bestControl);
            c.bestDistance=Mathf.Min(nearest,c.bestDistance);
        }
    }
    static void UpdateReports(FieldPlan c){
        c.pressureTicks=Mathf.Clamp(c.pressureTicks+(c.reports>=2?1:-1),0,9);
        if(c.splitTicks>0)c.splitTicks--;
    }
    bool OpenFront(BattlePost p,FieldPlan c){
        if(p==null||p.disabled||p.home||p.locked||p.InBuilding&&c.infantry==0&&c.strength>0)return false;
        if(!IsLand)return true;
        return Adjacent(p,c.side)&&(p.owner!=c.side||p.connected&&!StableControl(p));
    }
    bool LinkedFront(BattlePost p,int side){
        if(IsLand)return true;
        foreach(int n in p.neighbours){
            var q=network[n];
            if(q.owner==side&&(Rules.mode!=BattleKind.TotalWar||q.connected))return true;
        }
        return false;
    }
    void PlanFront(FieldPlan c,bool dispatch=true){
        int side=c.side,count=ObjectiveCount;
        var previous=OperationPoint(c.primary);
        bool valid=OpenFront(previous,c);
        bool held=valid&&previous.owner==side&&StableControl(previous);
        float age=roundTime-c.since;
        bool wave=valid&&!held&&age>11&&c.latestLosses-c.losses>=Mathf.Max(3,c.strength/2);
        // When a fight cannot be won frontally, keep a small screen there
        // while ordering the next wave onto an alternate open objective.
        bool approach=valid&&previous.owner!=side&&previous.present[side]==0&&c.pressureTicks>=4;
        bool pinned=valid&&!held&&previous.owner!=side&&(previous.contested||approach)&&
            roundTime-c.improved>(wave?14:approach?18:24)&&State!=BattlePhase.Overtime;
        bool stalled=valid&&!held&&!previous.contested&&previous.present[side]==0&&
            (roundTime-c.improved>29||c.blocked>0&&c.bypass[c.primary]>=2||wave&&roundTime-c.improved>14);
        if(stalled||pinned)c.avoid[c.primary]=roundTime+26;
        if(pinned){c.screen=c.primary;c.screenUntil=roundTime+18;}
        int primary=-1,wing=-1,relief=-1;
        float first=float.MinValue,second=float.MinValue,hot=float.MinValue;
        var start=basesByTeam[side].point;
        var far=basesByTeam[(side+1)%sides.Length].point;
        float span=Mathf.Max(80,Vector3.Distance(start,far));
        int choices=0;
        bool urgent=State==BattlePhase.Overtime||Rules.Tickets&&StrategicPressure(side)>.58f;
        for(int k=0;k<count;k++){
            var p=OperationPoint(k);
            if(!OpenFront(p,c))continue;
            bool ours=p.owner==side,secure=ours&&StableControl(p);
            if(!secure)choices++;
            bool rescue=ours&&!secure;
            bool gaining=p.lead==side&&p.progress>0&&!ours;
            bool link=LinkedFront(p,side);
            // Capture a neighbouring position before trying a remote one.
            // Isolated posts can reconnect a supply chain in Total War.
            float score=secure?-215:rescue?58:p.owner>=0?14:22;
            float march=Vector3.Distance(p.point,start)/span;
            score+=(link?30:0)+Mathf.Clamp(p.value-1,-1,3)*13-Mathf.Min(60,march*31);
            if(!secure){
                if(gaining)score+=20+20*p.progress;
                if(p.contested)score+=rescue?40:19;
                if(urgent&&!ours&&p.owner>=0)score+=21;
                if(Rules.mode==BattleKind.TotalWar){
                    if(link&&!ours)score+=30;
                    if(p.supply&&sides[side].supplies<35)score+=13;
                    if(p.parking&&sides[side].vehicles<4)score+=11;
                }
                score+=Mathf.Min(3,c.assigned[k])*3;
                if(!IsLand&&k==openingSite&&roundTime<openingUntil)score+=42;
            }else{
                score+=Mathf.Clamp(march*52,0,65)-Mathf.Min(4,c.assigned[k])*5;
                if(p.present[side]==0)score+=13;
            }
            if(k==c.primary&&!stalled)score+=age<12?38:secure?5:17;
            if(k==c.wing&&!secure)score+=7;
            if(c.avoid[k]>roundTime&&!rescue)score-=126;
            if(c.bypass[k]>0)score-=Mathf.Min(3,(int)c.bypass[k])*12;
            if(rescue&&score>hot){relief=k;hot=score;}
            if(score>first){wing=primary;second=first;primary=k;first=score;}
            else if(score>second){wing=k;second=score;}
        }
        // Do not use both wings to guard secure flags while an open route exists.
        if(primary>=0&&choices>0&&OperationPoint(primary).owner==side&&StableControl(OperationPoint(primary))){
            for(int k=0;k<count;k++){
                var candidate=OperationPoint(k);
                if(!OpenFront(candidate,c)||candidate.owner==side&&StableControl(candidate))continue;
                wing=primary;primary=k;break;
            }
        }
        var screen=OperationPoint(c.screen);
        bool split=c.screenUntil>roundTime&&c.screen!=primary&&OpenFront(screen,c)&&screen.owner!=side;
        if(split)wing=c.screen;
        if(relief>=0&&relief!=primary)wing=relief;
        var goal=OperationPoint(primary);
        var aux=OperationPoint(wing);
        bool defense=goal!=null&&goal.owner==side;
        bool pin=aux!=null&&aux.owner==side&&!StableControl(aux);
        // A single step across the capture boundary is not a change of plan.
        // Commit both the dispatch and the HUD for five briefings after the
        // last pressure signal, but never hold a stale route or delay relief.
        bool canDivide=goal!=null&&aux!=null&&aux.owner!=side&&choices>=2&&c.strength>=4&&
            !urgent&&!defense&&!split&&!stalled;
        if(!canDivide||primary!=c.primary||wing!=c.wing)c.splitTicks=0;
        if(canDivide&&(goal.contested||approach&&primary==c.primary))c.splitTicks=5;
        bool divide=c.splitTicks>0;
        var intent=defense?StableControl(goal)?Directive.Hold:Directive.Relief:
            urgent?Directive.Break:pin?Directive.Counter:
            stalled||primary==c.primary&&c.intent==Directive.Reroute&&age<12?Directive.Reroute:
            split||divide?Directive.Enclose:Directive.Advance;
        int main=primary<0?0:Mathf.Min(c.strength,Mathf.Max(1,
            Mathf.CeilToInt(c.strength*(IsLand?.2f:wing<0?1:urgent?.54f:defense?.31f:split?.49f:divide?.31f:.40f))));
        if(goal!=null&&goal.InBuilding)main=Mathf.Min(main,c.infantry);
        int support=wing<0?0:Mathf.Clamp(Mathf.CeilToInt(c.strength*(pin?.32f:IsLand?.15f:split?.18f:divide?.34f:.22f)),0,c.strength-main);
        // Reallocate the next wave on contact, without interrupting
        // a firefight, abandoning a capture or overbooking the lift team.
        if(aux!=null&&aux.InBuilding)support=Mathf.Min(support,Mathf.Max(0,c.infantry-
            (goal!=null&&goal.InBuilding?main:0)));
        SetCommand(c,intent,primary,wing,main,support);
        if(dispatch)StaffFront(c);
    }
    void StaffFront(FieldPlan c){
        // Fill a limited number of assignments. Survivors keep the same route
        // when possible. Local initiative still controls the remaining roster.
        Array.Copy(c.requests,c.lastTask,c.requests.Length);
        Array.Fill(c.requests,-1);
        for(int job=0;job<2;job++){
            int site=job==0?c.primary:c.wing,need=job==0?c.press:c.cover;
            var p=OperationPoint(site);
            if(p==null||need==0)continue;
            bool relief=p.owner==c.side&&!StableControl(p);
            // Cache route and lift costs once per candidate, even for the
            // largest company. Staffing the next slot then only scans scores.
            Array.Fill(c.travel,float.PositiveInfinity);
            for(int i=1;i<=Rules.Players;i++){
                if(c.requests[i]!=-1||!OnDuty(i,c.side))continue;
                var m=members[i];var a=Actor(i);
                if(m.item>=0||m.aidTarget>=0||a.armor&&!a.armor.DrivesMatchVehicle(a)||a.Swimming||a.RoomAssault||p.InBuilding&&!a.MayClimb||
                    m.bypassSite==site&&roundTime<m.bypassUntil)continue;
                if(m.task!=site){
                    if(a.BusyContact||a.FloorCritical||a.FloorActive)continue;
                    if(!IsLand&&m.openingTask>=0&&roundTime<openingUntil&&m.deployments==1&&m.openingTask!=site)continue;
                    var current=OperationPoint(m.task);
                    if(current!=null&&OpenFront(current,c)&&
                        (current.owner==c.side&&!StableControl(current)||current.present[c.side]>0&&
                        current.lead==c.side&&current.owner!=c.side&&current.Contains(a.Position)))continue;
                }
                float distance=p.InBuilding?LevelCost(a.Position,p):TravelCost(a,a.Position,p.point);
                float cost=distance/(a.patrolBike?1.8f:a.armor?1.4f:1);
                if(m.task==site)cost-=40;
                if(c.lastTask[i]==site)cost-=20;
                if(a.Health<36)cost+=50;
                if(!IsLand&&!relief&&(a.armor||a.patrolBike))cost-=12;
                if(a.Sharpshooter&&!relief)cost-=6;
                c.travel[i]=cost;
            }
            for(int n=0;n<need;n++){
                float best=float.PositiveInfinity;
                int selected=-1;
                for(int i=1;i<=Rules.Players;i++)if(c.travel[i]<best){
                    selected=i;best=c.travel[i];
                }
                if(selected<0)break;
                c.requests[selected]=site;
                c.travel[selected]=float.PositiveInfinity;
            }
        }
        for(int i=1;i<=Rules.Players;i++){
            int job=c.requests[i];
            var m=members[i];
            if(job<0||job==m.task||c.lastTask[i]==job)continue;
            m.nextOrder=Mathf.Min(m.nextOrder,roundTime+.1f*(FormationWave(i)%6));
        }
    }
    float CommandCost(BattleMember m,int site,int assigned,float span,int previous){
        var c=OrdersFor(m.team);
        if(c==null||c.primary<0||m.bypassSite==site&&roundTime<m.bypassUntil)return 0;
        float unit=IsLand?span:Mathf.Clamp(span*.26f,50,175);
        int target=c.requests[m.index];
        int cap=site==c.primary?c.press:site==c.wing?c.cover:0;
        var p=OperationPoint(site);
        bool quiet=p!=null&&p.owner==m.team&&StableControl(p);
        if(target==site)return -unit*(IsLand?1.65f:quiet?.5f:1.65f);
        if(site!=c.primary&&site!=c.wing)return c.avoid[site]>roundTime?.4f*unit:0;
        if(assigned<cap)return -.28f*unit;
        if(quiet||p==null||!p.contested&&previous!=site)return .39f*unit;
        return 0;
    }
    void PlanCart(FieldPlan c){
        if(Mathf.Abs(c.lastCart-escortDistance)>3){
            c.cartMoved=roundTime;c.lastCart=escortDistance;
        }
        bool pinned=cartContested||roundTime-c.cartMoved>10;
        int near=CloseEscortCount(c.strength);
        if(pinned&&c.side==0&&c.strength>=5)near=Mathf.Min(7,near+1);
        if(!pinned&&c.side!=0&&c.strength>=5)near=Mathf.Max(2,near-1);
        SetCommand(c,c.side==0?Directive.Escort:Directive.Block,0,1,Mathf.Min(near,c.strength),Mathf.Max(0,c.strength-near));
    }
    // A high-value prize is only useful when a free unit can reach it.
    // Use the posted signal for an enemy carrier, never its hidden position.
    int PickupRunner(FieldPlan c,int token,Vector3 mark,out float nearest){
        int best=-1;
        nearest=float.PositiveInfinity;
        bool upper=haveLevels&&ValleyTower.TryLocate(mark,out _,out _,out _);
        for(int k=1;k<=Rules.Players;k++){
            if(!OnDuty(k,c.side))continue;
            var m=members[k];var a=Actor(k);
            if(m.item>=0||m.aidTarget>=0||a.Swimming||a.RoomAssault||
                a.armor&&(!Rules.carrierRide||!a.armor.DrivesMatchVehicle(a))||
                upper&&!a.MayClimb||a.FloorCritical&&m.task!=token)continue;
            if(m.task!=token&&(uint)m.task<cargo.Count&&m.duty==BattleDuty.Capture){
                var current=cargo[m.task];
                if(current.carrier<0&&current.visible&&(current.position-a.Position).sqrMagnitude<100)continue;
            }
            float cost=Vector3.Distance(a.Position,mark);
            if(a.patrolBike&&!Rules.carrierRide)cost+=9;
            if(m.task==token)cost-=m.duty==BattleDuty.Capture?22:7;
            if(c.primary==token&&c.courier==k)cost-=10;
            if(cost>=nearest)continue;
            best=k;nearest=cost;
        }
        return best;
    }
    void PlanCargo(FieldPlan c){
        int top=-1,runner=-1;
        float high=float.MinValue;
        Directive intent=Directive.Search;
        bool flags=Rules.mode==BattleKind.CaptureTheFlag;
        for(int i=0;i<cargo.Count;i++){
            var item=cargo[i];
            if(!CargoMark(item,c.side,out var mark))continue;
            bool carried=item.carrier>=0,ours=item.team==c.side;
            bool ally=carried&&members[item.carrier].team==c.side;
            var action=ours?Directive.Recover:ally?Directive.Run:carried?Directive.Interdict:
                flags?Directive.Raid:Directive.Collect;
            float priority;
            int candidate=-1;
            if(action==Directive.Collect){
                candidate=PickupRunner(c,i,mark,out float distance);
                if(candidate<0)continue;
                // Nearer cargo can beat a lucrative cache across the map.
                priority=30+item.value*8-distance*.36f;
            }else{
                priority=(ours?145:ally?86:carried?67:28)+item.value*11-
                    Mathf.Min(35,Vector3.Distance(basesByTeam[c.side].point,mark)*.045f);
                if(!flags&&!ally&&carried){
                    // Don't pull a whole team across the map for a stale ping.
                    float reach=120*120;
                    for(int j=1;j<=Rules.Players;j++)if(OnDuty(j,c.side)&&members[j].item<0)
                        reach=Mathf.Min(reach,(Actor(j).Position-mark).sqrMagnitude);
                    if(reach>=120*120)continue;
                }
            }
            if(c.primary==i)priority+=11;
            if(priority>high){top=i;high=priority;intent=action;runner=candidate;}
        }
        int need=intent==Directive.Run&&top>=0?EscortLimit(flags,sides[c.side].alive,cargo[top].value):
            Mathf.Max(1,c.strength/(flags?2:3));
        if(runner>0&&(c.courier!=runner||c.primary!=top))
            members[runner].nextOrder=Mathf.Min(members[runner].nextOrder,roundTime+.1f);
        c.courier=runner;
        SetCommand(c,intent,top,-1,top<0?0:Mathf.Min(c.strength,need),0);
    }
    float CargoPriority(BattleMember m,int item,int assigned){
        var c=OrdersFor(m.team);
        if(c==null||item!=c.primary||assigned>=c.press)return 0;
        return c.intent==Directive.Recover?52:c.intent==Directive.Run?26:17;
    }
    void PlanSweep(FieldPlan c){
        bool closing=Rules.mode is BattleKind.LastStanding or BattleKind.Tag;
        bool scatter=Rules.mode==BattleKind.Tag&&c.side!=0;
        var intent=Rules.mode switch{
            BattleKind.Tag=>scatter?Directive.Scatter:Directive.Chase,
            BattleKind.LastStanding=>Directive.Survive,
            BattleKind.VehicleWarfare=>Directive.Interdict,
            _=>Directive.Search
        };
        var home=basesByTeam[c.side].point;
        var away=basesByTeam[(c.side+1)%sides.Length].point;
        var centre=closing?zoneCentre:Vector3.Lerp(home,away,.58f);
        float span=Mathf.Max(100,Vector3.Distance(home,away));
        bool rotate=roundTime-c.since>22&&c.arrivals>0||roundTime-c.improved>39;
        int first=-1,other=-1;
        float high=float.NegativeInfinity,low=float.NegativeInfinity;
        for(int i=0;i<objectives.Count;i++){
            var p=objectives[i];
            if(p.InBuilding||p.home)continue;
            float gap=Vector3.ProjectOnPlane(p.point-centre,Vector3.up).magnitude;
            if(closing&&Rules.shrink&&gap>boundaryRadius*.83f)continue;
            float score=-gap/span+Mathf.Min(2,(int)c.assigned[i])*.07f-.35f*c.bypass[i];
            if(i==c.primary)score+=rotate?-1:.36f;
            if(score>high){low=high;other=first;high=score;first=i;}
            else if(score>low){low=score;other=i;}
        }
        SetCommand(c,intent,first,other,Mathf.Max(1,c.strength/(scatter?5:3)),Mathf.Max(1,c.strength/5));
    }
    int PatrolPreference(BattleMember m,int from){
        var c=OrdersFor(m.team);
        if(c==null||c.primary<0||!SweepOperation)return -1;
        int wave=FormationWave(m.index);
        int pick=(wave+c.revision)%3==0?c.wing:c.primary;
        if(pick<0||pick==from||m.bypassSite==pick&&m.bypassUntil>roundTime)return -1;
        int assigned=0;
        for(int i=1;i<=Rules.Players;i++){
            var other=members[i];
            if(other!=m&&other.team==m.team&&other.searchSite==pick&&!other.dead&&!other.removed)assigned++;
        }
        return assigned<(pick==c.primary?c.press:c.cover)?pick:-1;
    }
    void SetCommand(FieldPlan c,Directive intent,int main,int wing,int strength,int cover){
        bool changed=c.revision==0||main!=c.primary;
        c.changed=changed||c.intent!=intent||c.wing!=wing;
        c.press=strength;c.cover=cover;
        if(changed){
            c.pressureTicks=c.reports=0;
            c.since=c.improved=roundTime;
            c.losses=c.latestLosses;
            c.bestDistance=float.PositiveInfinity;c.bestControl=-2;
            c.arrivals=c.activeArmor=c.activeBikes=c.scopes=0;
        }
        if(c.changed)c.revision++;
        c.primary=main;c.wing=wing;c.intent=intent;
        c.orders=main>=0?c.assigned[main]:0;
        c.assists=wing>=0?c.assigned[wing]:0;
    }
    void ReviewCollectors(FieldPlan c){
        if(c.intent!=Directive.Collect||c.courier<=0){c.unfilled=0;return;}
        // An armoured escort is not a collector. Look for a live unit with
        // the pickup task, even if it got there ahead of the nominated runner.
        c.claims++;
        bool assigned=false;
        for(int k=1;k<=Rules.Players;k++){
            var m=members[k];
            if(m.task!=c.primary||m.duty!=BattleDuty.Capture||m.item>=0||
                !OnDuty(k,c.side)||!Rules.carrierRide&&Actor(k).armor)continue;
            assigned=true;break;
        }
        if(assigned)c.staffed++;
        c.unfilled=c.changed||assigned?0:c.unfilled+1;
        c.peakWait=Mathf.Max(c.peakWait,c.unfilled);
    }
    void IssueBriefing(FieldPlan c){
        if(commandReview&&Rules.mode==BattleKind.TreasureHunt)ReviewCollectors(c);
        if(commandReview&&(c.changed||c.blocked>0||elapsedTicks%80<8))
            Debug.Log($"ORDERS time={roundTime:F1} side={c.side} op={c.revision} intent={c.intent} main={c.primary} aux={c.wing} requested={c.press}/{c.cover} assigned={c.orders}/{c.assists} ready={c.strength} arrived={c.arrivals} contacts={c.contacts} diverted={c.blocked} approach={c.reports} sustained={c.pressureTicks}");
        if(c.side==PlayerTeam&&!NoAllies&&FieldUniform.Role!=FieldRole.Najin)PrepareOrderPanel(c);
    }
}
}
