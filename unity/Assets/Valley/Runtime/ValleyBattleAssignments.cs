using UnityEngine;
namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal bool CrewRecognises(){
            if(!guide.Teams||!guide.StrategicView.Managed||arena)return true;
            if(!RecognisedContact||!guide.StrategicView.MayAttack(this))return false;
            return opponent?opponent.Health>0&&!opponent.Fallen&&guide.StrategicView.Enemies(this,opponent):
                selectedPlayer&&!guide.Staging&&guide.Health>0&&!guide.Allied(this);
        }
        internal bool BusyContact=>Time.time-observedAt<3.5f||State==MatchState.Attack||State==MatchState.Tag;
        internal bool Rally(int side,out Vector3 goal,out BattleDuty need){
            goal=default;need=BattleDuty.Resupply;
            if(armor||patrolBike||Swimming||RoomAssault||BusyContact||guide.Resupply==null)return false;
            bool hurt=Health<48;
            bool low=patrolEagle!=null&&remaining<=patrolEagle.Capacity/3||patrolCase&&patrolCase.Reserve==0;
            if(!hurt&&!low)return false;
            var pack=guide.Resupply.Find(Position,hurt?22:14,hurt);
            if(pack==null||pack.solo||pack.team!=side)return false;
            goal=pack.point;
            if(hurt)need=BattleDuty.Retreat;
            return true;
        }
    }
    internal sealed partial class ValleyHouseArmor {
        internal bool SightFromCrew(ValleyCharacterDemo observer,Vector3 origin,Vector3 point){
            Vector3 delta=point-origin;
            if(!observer||!observer.InField(delta)||Obscured(origin,point))return false;
            int n=Physics.RaycastNonAlloc(origin,delta,samples,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==samples.Length)return false;
            float first=delta.magnitude;
            Collider front=null;
            for(int i=0;i<n;i++){
                var hit=samples[i];
                if(hit.distance>=first||Self(hit.collider))continue;
                first=hit.distance;front=hit.collider;
            }
            return (!front||observer.IsPlayer(front))&&!observer.CanopyBlocked(origin,point)&&observer.ConfirmContact();
        }
    }
    public sealed partial class ValleyStrategicView {
        // Route a free medic to one nearby teammate. FieldSupply still owns
        // the actual bag, terrain checks, cost, recovery time and treatment.
        bool AidRun(BattleMember m,ValleyCharacterDemo unit,int previous,out Vector3 goal){
            goal=default;
            if(Rules.Individual||Rules.mode==BattleKind.Tag||unit.armor||unit.patrolBike||unit.Swimming||
                unit.RoomAssault||unit.BusyContact||unit.Health<90||unit.wallet==null||!unit.carriesAid||
                Time.time<unit.wallet.nextAid||roundTime<m.nextAidRun||player.Resupply==null||
                Rules.mode==BattleKind.TotalWar&&!SupportAvailable(m.team,false))return false;
            if(previous>=0&&roundTime>=m.aidUntil){
                m.nextAidRun=roundTime+7;
                return false;
            }
            if(player.Resupply.Seconds(unit.wallet,true)>0)return false;
            var from=unit.Position;
            float best=float.PositiveInfinity;
            for(int i=0;i<=Rules.Players;i++){
                var friend=members[i];
                if(i==m.index||Foes(friend,m)||friend.item>=0||!Alive(i))continue;
                var actor=Actor(i);
                int hp=i==0?player.Health:actor.Health;
                if(hp>(i==previous?80:62))continue;
                if(i==0?player.Car||player.Bicycle||player.Swimming:
                    actor.armor||actor.patrolBike||actor.Swimming||actor.carriesAid&&actor.wallet!=null&&Time.time>=actor.wallet.nextAid)continue;
                var at=Where(i);
                float gap=(at-from).sqrMagnitude;
                if(gap>16*16||Mathf.Abs(from.y-at.y)>1.1f)continue;
                float cost=gap+hp*1.6f-(i==previous?105:0);
                if(cost>=best)continue;
                bool claimed=false;
                foreach(var other in members)if(other!=m&&other.team==m.team&&other.aidTarget==i&&
                    !other.dead&&!other.removed&&other.aidUntil>roundTime){claimed=true;break;}
                if(claimed||SupplyCut(at)||player.Resupply.Find(at,3,true)!=null||
                    ClosedToControl(from+Vector3.up*.81f,at+Vector3.up*.75f))continue;
                m.aidTarget=i;best=cost;goal=at;
            }
            if(m.aidTarget<0)return false;
            if(previous<0)m.aidUntil=roundTime+6.5f;
            return true;
        }
        // A team can learn that a route is unproductive from one unit's own
        // progress. Do not demote an objective while holding it or fighting there.
        void ObserveApproach(BattleMember m,ValleyCharacterDemo unit){
            bool land=IsLand;
            int k=Rules.Posts||land?m.task:m.searchSite;
            if(k<0||(land?k>=grid.Length||grid[k]==null:k>=objectives.Count)||unit.BusyContact||m.item>=0||
               m.duty is BattleDuty.Sniper or BattleDuty.Retreat or BattleDuty.Resupply){
                m.approachSite=-1;return;
            }
            var post=land?grid[k]:objectives[k];
            if(unit.LocalFloorStep||m.duty==BattleDuty.Defend&&(post.point-unit.Position).sqrMagnitude<225){m.approachSite=-1;return;}
            float gap=post.InBuilding?LevelCost(unit.Position,post):TravelCost(unit,unit.Position,post.point);
            if(m.approachSite!=k||gap+1.8f<m.bestGap||
                (land?CellAt(unit.Position)==k:gap<=Mathf.Max(2,post.interiorRadius)&&EligiblePost(post,unit.Position))){
                m.approachSite=k;m.bestGap=gap;m.progressAt=roundTime;return;
            }
            if(roundTime-m.progressAt<(unit.armor?25:unit.patrolBike?16:31))return;
            m.bypassSite=k;m.bypassUntil=roundTime+32+m.index%9;
            if(!Rules.Posts&&!land&&objectives.Count>1)m.searchUntil=roundTime;
            m.approachSite=-1;m.diversions++;
        }
        static int EscortLimit(bool flags,int alive,int value)=>
            flags?Mathf.Clamp((alive+3)/4,1,3):value>=3?2:1;
        bool CargoMark(BattleObject item,int side,out Vector3 point){
            if(item.carrier>=0&&members[item.carrier].team!=side)
                return LastSignal(item,Rules.carrierPing,elapsedTicks,out point);
            point=item.position;
            return item.carrier>=0||item.visible&&(item.team!=side||item.timer>0);
        }
        // Alternate left/right cover and keep the path to the object clear.
        // Each flank must be reachable on the same storey as its reference.
        Vector3 CargoWing(ValleyCharacterDemo unit,Vector3 centre,Vector3 toward,int slot,bool close){
            var axis=Vector3.ProjectOnPlane(toward-centre,Vector3.up).normalized;
            if(axis.sqrMagnitude<.1f)axis=layout.North;
            if(haveLevels&&ValleyTower.TryLocate(centre,out int house,out int level,out _)){
                // Escort on this storey or cover its lobby, never a roof.
                if(ValleyTower.TryNode(house,level,"Lobby",out var landing)&&
                    (centre-landing).sqrMagnitude>2)return landing;
                return centre;
            }
            var lateral=Vector3.Cross(Vector3.up,axis)*(slot%2==0?1:-1);
            float width=(unit.armor?6:unit.patrolBike?4:2.75f)+(close?0:2+slot/2%3*2.1f);
            float shift=close?(slot<2?1.9f:-3):2+slot/2%4*2;
            for(int k=0;k<3;k++){
                var sample=centre+lateral*(k==1?-width:width)+axis*(k==2?-shift:shift);
                if(!layout.Contains(sample)||!Survey(sample,out var pad)||Mathf.Abs(pad.y-centre.y)>1.65f||
                    !player.world.Map.Walkable(pad)||player.world.Map.UnsafeBank(pad)||player.world.Map.RiverAbove(pad+Vector3.up*.17f)||
                    ClosedToControl(centre+Vector3.up*.72f,pad+Vector3.up*.79f))continue;
                return pad;
            }
            return centre;
        }
        bool CargoOrder(BattleMember m,ValleyCharacterDemo unit,int previous,out Vector3 goal,out float range){
            goal=default;range=.56f;
            bool flags=Rules.mode==BattleKind.CaptureTheFlag;
            int side=m.team,wave=FormationWave(m.index);
            var home=basesByTeam[side].point;
            if(flags&&Rules.npcs>=4&&wave%5==2&&!FootCourier(m.index)){
                var own=cargo[side];
                if(!FlagAway(side)){
                    unit.watchArea=basesByTeam[side^1].point;
                    m.duty=BattleDuty.Defend;range=2.6f;
                    goal=CargoWing(unit,own.home,unit.watchArea,wave/5,false);
                    return true;
                }
                if(own.carrier<0){m.task=side;m.duty=BattleDuty.Recovery;goal=own.position;return true;}
            }
            var plan=OrdersFor(side);
            int chosen=-1,place=0,runners=0;
            float best=float.PositiveInfinity;
            var at=unit.Position;
            for(int i=0;i<cargo.Count;i++){
                var item=cargo[i];
                if(!CargoMark(item,side,out var mark))continue;
                bool ally=item.carrier>=0&&members[item.carrier].team==side;
                bool upstairs=haveLevels&&ValleyTower.TryLocate(mark,out _,out _,out _);
                if(upstairs&&!unit.MayClimb)continue;
                float gap=TravelCost(unit,at,mark);
                if(upstairs)foreach(var p in objectives){
                    if(!p.InBuilding||!p.Contains(mark))continue;
                    gap=LevelCost(at,p);break;
                }
                if(ally&&!flags&&gap>(item.value>=3?62:35))continue;
                int assigned=0,before=0,direct=0;
                foreach(var other in members){
                    if(other==m||other.team!=side||other.item>=0||other.task!=i||other.dead||other.removed)continue;
                    assigned++;
                    if(other.index<m.index)before++;
                    if(other.duty is BattleDuty.Capture or BattleDuty.Recovery)direct++;
                }
                if(ally&&assigned>=EscortLimit(flags,sides[side].alive,item.value))continue;
                float cost=gap/Mathf.Sqrt(Mathf.Max(1,item.value));
                if(!flags)cost*=1+assigned*.6f;
                if(item.team==side)cost*=wave%3==0?.76f:.3f;
                else if(item.carrier>=0)cost*=ally?.82f:.7f;
                cost+=assigned*(flags?7:11);
                if(i==previous)cost-=9;
                cost-=CargoPriority(m,i,assigned);
                // Only the nominated collector commits. All normal eligibility
                // checks above and the local aid and delivery orders still win.
                if(!flags&&direct==0&&item.carrier<0&&plan!=null&&plan.primary==i&&
                    plan.courier==m.index&&plan.intent==Directive.Collect)
                    cost=float.NegativeInfinity;
                if(cost>=best)continue;
                best=cost;chosen=i;goal=mark;place=before;runners=direct;
            }
            if(chosen<0)return false;
            var target=cargo[chosen];
            m.task=chosen;
            if(target.carrier>=0){
                if(members[target.carrier].team!=side){
                    m.duty=BattleDuty.Intercept;range=1.35f;
                    return true;
                }
                m.duty=BattleDuty.Escort;range=1.45f;
                var wing=CargoWing(unit,goal,home,place,true);
                if(wing==goal)range=unit.armor?5:2.8f;
                goal=wing;
                return true;
            }
            bool ownDrop=target.team==side;
            // A mounted courier without transport permission cannot pick up the
            // object. Bicycles can park and continue on foot. Hulls guard the lane.
            if((!ownDrop&&!Rules.carrierRide&&unit.armor)||runners>=(flags&&sides[side].alive>=8?2:1)){
                m.duty=BattleDuty.Reinforce;range=1.5f;
                var wing=CargoWing(unit,goal,home,place,false);
                if(wing==goal)range=unit.armor?5:3;
                goal=wing;
                return true;
            }
            m.duty=ownDrop?BattleDuty.Recovery:BattleDuty.Capture;
            if(unit.patrolBike&&!Rules.carrierRide)range=2.1f;
            return true;
        }
        // Couriers still notice and report opponents. Leave brief defensive
        // windows at close range without following every target off route.
        internal bool StayOnTask(ValleyCharacterDemo unit,float threatSq){
            if(!MatchLive||threatSq<3.2f*3.2f||unit.patrolBike||unit.armor||!unit.raidGoal.HasValue||
                Rules.mode is not (BattleKind.CaptureTheFlag or BattleKind.TreasureHunt or BattleKind.Escort))return false;
            var m=Member(unit);
            if(m==null)return false;
            if(m.item<0){
                if((uint)m.task>=cargo.Count||m.duty is not (BattleDuty.Capture or BattleDuty.Recovery or BattleDuty.Escort))return false;
                var item=cargo[m.task];
                if(item.carrier>=0)return false;
                float gap=(item.position-unit.Position).sqrMagnitude;
                if(Rules.mode==BattleKind.Escort){
                    if(m.team!=0||gap<5*5||gap>18*18)return false;
                }else if(!item.visible||gap>14*14)return false;
            }
            return threatSq>18*18||(roundTime+m.index*.71f)%4.5f>1;
        }
        BattleDuty DrivingDuty(ValleyCharacterDemo unit,BattleDuty foot){
            var car=unit.armor;
            if(!car)return foot;
            if(car.Repairing||car.ReviewMotion(Time.time)=="reverse")return BattleDuty.Recovery;
            if(car.Scout&&car.places[0].actor==unit){
                for(int i=1;i<car.places.Length;i++)if(car.places[i].Taken)return BattleDuty.Transport;
            }
            return BattleDuty.Operator;
        }
        // Assign the closer half to the cart and let the others cover the
        // next bends. A little hysteresis prevents constant role swaps.
        static int CloseEscortCount(int count)=>Mathf.Clamp((count+1)/2,1,6);
        int ConvoyRank(BattleMember m,ValleyCharacterDemo unit,int previous,Vector3 pos,out int count){
            float Cost(ValleyCharacterDemo a,int task)=>Vector3.Distance(a.Position,pos)+(a.armor?5:0)-(task==0?4:0);
            float own=Cost(unit,previous);
            int rank=0;
            count=1;
            for(int i=1;i<=Rules.Players;i++){
                if(i==m.index||members[i].team!=m.team||!Alive(i))continue;
                var other=Actor(i);
                if(other.armor&&!other.armor.DrivesMatchVehicle(other))continue;
                count++;
                float d=Cost(other,members[i].task);
                if(d<own||d==own&&i<m.index)rank++;
            }
            return rank;
        }
        Vector3 AlongConvoy(Vector3 at,float distance){
            for(int i=escortGoal;i<escortRoute.Length&&distance>0;i++){
                float segment=Vector3.Distance(at,escortRoute[i]);
                if(segment>distance)return Vector3.Lerp(at,escortRoute[i],distance/segment);
                at=escortRoute[i];distance-=segment;
            }
            return at;
        }
        Vector3 ConvoyOrder(BattleMember m,ValleyCharacterDemo unit,int previous,out float range){
            var cart=cargo[0].position;
            int rank=ConvoyRank(m,unit,previous,cart,out int count);
            int needed=CloseEscortCount(count);
            var plan=OrdersFor(m.team);
            if(plan!=null&&plan.press>0)needed=Mathf.Clamp(plan.press,1,count);
            bool push=rank<needed,attack=m.team==0;
            m.task=push?0:1;
            m.duty=push?(attack?BattleDuty.Escort:BattleDuty.Intercept):
                (attack?BattleDuty.Reinforce:BattleDuty.Defend);
            int slot=push?rank:rank-needed;
            float ahead=push?0:(attack?13:17)+slot/2*2.3f;
            var goal=AlongConvoy(cart,ahead);
            var axis=Vector3.ProjectOnPlane(AlongConvoy(cart,ahead+3)-goal,Vector3.up).normalized;
            if(axis.sqrMagnitude<.1f)axis=Vector3.ProjectOnPlane(goal-cart,Vector3.up).normalized;
            if(axis.sqrMagnitude<.1f)axis=layout.North;
            unit.watchArea=attack?goal+axis*18:cart;
            var across=Vector3.Cross(Vector3.up,axis)*(slot%2==0?1:-1);
            float width=unit.armor?5.6f:unit.patrolBike?4.4f:2.4f;
            if(!push)width+=slot/4%2*1.7f;
            float offset=push?(attack?-1:1)*(1.25f+slot/2*1.12f):1;
            range=unit.armor?1.55f:1.04f;
            for(int i=0;i<3;i++){
                var candidate=goal+across*width*(i==1?-1:1)+axis*offset*(i==2?-.5f:1);
                if(!layout.Contains(candidate)||!Survey(candidate,out var pad)||Mathf.Abs(pad.y-goal.y)>1.7f||
                    !player.world.Map.Walkable(pad)||player.world.Map.UnsafeBank(pad)||
                    player.world.Map.RiverAbove(pad+Vector3.up*.12f)||
                    ClosedToControl(goal+Vector3.up*.72f,pad+Vector3.up*.8f))continue;
                return pad;
            }
            range=unit.armor?5:2.8f;
            return goal;
        }
        int openingSite=-1,screenSite=-1;
        bool classicOrders;
        float openingBias,openingUntil;
        // Score shared landmarks once. Distances come from the public layout
        // and the infantry route field, never an unobserved hostile position.
        float BaseApproach(int team,int site,bool wide,out float direct){
            var start=basesByTeam[team].point;
            var dest=objectives[site].point;
            direct=Vector3.Distance(start,dest);
            if(objectives[site].InBuilding)return wide?-1:LevelCost(start,objectives[site]);
            return streets==null?direct:streets.Cost(layout.Pixel(start),layout.Pixel(dest),wide,direct);
        }
        void PlanOpening(){
            openingSite=screenSite=-1;openingUntil=openingBias=0;
            classicOrders=BattleRules.Has("--match-classic-orders");
            if(sides.Length!=2||Rules.npcs<4||objectives.Count<2||
                Rules.mode is not (BattleKind.Conquest or BattleKind.TotalWar))return;
            var a=basesByTeam[0].point;var b=basesByTeam[1].point;
            var centre=(a+b)*.5f;
            float span=Vector3.Distance(a,b);
            float best=float.PositiveInfinity,second=float.PositiveInfinity;
            bool sharedBest=false;
            for(int i=0;i<objectives.Count;i++){
                var p=objectives[i];
                if(p.home||p.locked||p.disabled||p.InBuilding)continue;
                float left=BaseApproach(0,i,false,out _),right=BaseApproach(1,i,false,out _);
                float longest=Mathf.Max(left,right);
                float cost=longest+.12f*Mathf.Abs(left-right)+.2f*Vector3.Distance(centre,p.point);
                bool shared=Mathf.Abs(left-right)<=longest*.25f;
                if(cost>=best){
                    if(shared&&cost<second){second=cost;screenSite=i;}
                    continue;
                }
                if(sharedBest){second=best;screenSite=openingSite;}
                best=cost;openingSite=i;sharedBest=shared;
                openingUntil=Mathf.Clamp(longest/4+Rules.capture,24,145);
            }
            // A second approach must be reachable from both bases within
            // roughly the same march. Otherwise support the common objective.
            if(classicOrders||second>best+span*.12f)screenSite=-1;
            openingBias=Mathf.Min(span*.37f,360);
        }
        void AssignOpeningScouts(){
            if(classicOrders||openingSite<0)return;
            // Choose after deployment, so an actually mounted rider leads.
            // No new equipment is issued and the two sides have the same limit.
            int limit=Mathf.Min(2,Rules.npcs/8);
            for(int side=0;side<2;side++){
                int sent=0,mounted=0;
                for(int slot=0;slot<limit;slot++){
                    BattleMember pick=null;
                    int best=int.MaxValue;
                    for(int i=1;i<=Rules.Players;i++){
                        var m=members[i];
                        if(m.team!=side||m.removed||m.deployments!=1||m.openingTask>=0||!Alive(i))continue;
                        var a=Actor(i);
                        if(a.armor||a.RoomAssault||a.Swimming)continue;
                        int wave=FormationWave(i);
                        // Keep the regular advance party and its medics intact.
                        // The first bicycle is normally the mobile gunner.
                        if(!a.patrolBike&&(wave%4==wave/4%4||a.Sharpshooter||a.carriesAid))continue;
                        int rank=a.patrolBike?a.VanguardRole:4;
                        if(rank>=best)continue;
                        best=rank;pick=m;
                    }
                    if(pick==null)break;
                    pick.openingBike=Actor(pick.index).patrolBike;
                    if(pick.openingBike)mounted++;
                    pick.openingTask=screenSite>=0&&(!pick.openingBike||slot>0||limit==1)?screenSite:openingSite;
                    sent++;
                }
                if(ReviewMatch)Debug.Log($"MATCH OPENING side={side} front={objectives[openingSite].id} screen={(screenSite>=0?objectives[screenSite].id:"-")} scouts={sent} bikes={mounted} until={openingUntil:F1}");
            }
        }
        int ScoutTask(BattleMember m,ValleyCharacterDemo unit){
            if((uint)m.openingTask>=(uint)objectives.Count)return -1;
            var p=objectives[m.openingTask];
            // Never override a blocked approach, a field emergency or contact.
            if(m.deployments!=1||roundTime>openingUntil||p.disabled||p.locked||
               p.owner==m.team&&StableControl(p)||m.bypassSite==m.openingTask&&m.bypassUntil>roundTime||
               unit.armor||m.openingBike&&!unit.patrolBike&&!unit.RecoveringScout)return m.openingTask=-1;
            if(unit.BusyContact||unit.RoomAssault||unit.Swimming||m.item>=0)return -1;
            return m.openingTask;
        }
        bool AdvanceParty(BattleMember m,ValleyCharacterDemo unit){
            if(openingSite<0||roundTime>openingUntil||m.deployments!=1||m.item>=0||
                unit.BusyContact||unit.RoomAssault||unit.Swimming||unit.armor||
                unit.patrolBike&&unit.VanguardRole==0||m.bypassSite==openingSite&&m.bypassUntil>roundTime)return false;
            var p=objectives[openingSite];
            if(p.disabled||p.locked||p.owner==m.team&&StableControl(p))return false;
            int wave=FormationWave(m.index);
            // Rotate the selection in each group of four to mix weapon kits,
            // medics and supply packs. Both factions use the same waves.
            return wave%4==wave/4%4;
        }
        // A quiet position can be covered from several angles. Keep each
        // defender on watch long enough to be useful, then send surplus
        // responders ahead. Only counted presence, never a hidden opponent,
        // influences the length of the watch.
        bool ChangeWatch(BattleMember m,ValleyCharacterDemo unit,int reserve){
            int site=inPost[m.index];
            if((uint)site>=objectives.Count||objectives[site].owner!=m.team||
               !StableControl(objectives[site])||unit.BusyContact||m.item>=0||
               unit.FloorCritical||unit.armor&&unit.armor.Scout&&!unit.armor.DrivesMatchVehicle(unit)){
                m.guardSite=-1;
                return false;
            }
            if(m.guardSite!=site||m.guardSince<m.lastDeploy){
                m.guardSite=site;m.guardSince=roundTime;
                return false;
            }
            bool surplus=objectives[site].present[m.team]>reserve;
            float shift=surplus?3.5f+.65f*(m.index%5):23+2*(FormationWave(m.index)%6);
            return roundTime-m.guardSince>=shift;
        }
        float StrategicPressure(int team){
            float strongest=0;
            foreach(var other in sides)if(other.id!=team&&!other.outOfPlay)
                strongest=Mathf.Max(strongest,other.tickets);
            float gap=Mathf.Max(0,strongest-sides[team].tickets)/Mathf.Max(1,Rules.tickets);
            float clock=Rules.minutes<=0?0:Mathf.Clamp01(1-timeLeft/110);
            float share=sides[team].posts/(float)Mathf.Max(1,activePosts);
            return Mathf.Clamp01(gap*1.5f+clock*Mathf.Clamp01(1-share*sides.Length));
        }
    }
}
