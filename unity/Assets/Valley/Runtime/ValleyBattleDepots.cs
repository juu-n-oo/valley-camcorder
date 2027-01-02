using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal bool ReadyAtRack=>!armor&&!patrolBike&&!InTransit&&!InExchange&&!Swimming&&!Fallen&&
            !BusyContact&&!RoomAssault&&!UsingCover&&!shield&&!tow&&!intent&&!usingFixture&&
            disarmed<=0&&hurdleTime<=0&&firstStep<0&&refillPhase<=0&&tagPhase<=0&&
            (!parked||!parked.AvailableTo(this)||parked.NeedsService);
        internal bool CollectCycle(ValleyBicycle bike){
            BeginRide(bike);
            if(patrolBike!=bike)return false;
            bike.HoldForBoarding();
            return true;
        }
    }
    public sealed partial class ValleyPlayer {
        internal bool ReadyAtRack=>CanBoardScout&&!PhoneActive&&!Paused&&!Rewinding&&!lifting&&!waterTow&&
            !Prone&&!Equipment.Aiming&&!Equipment.Busy&&gesture==Gesture.Idle&&body.enabled&&body.isGrounded;
        internal bool CollectCycle(ValleyBicycle bike){
            var last=nearbyBicycle;nearbyBicycle=bike;
            if(BoardCycle()&&Bicycle==bike)return true;
            nearbyBicycle=last;return false;
        }
    }
    public sealed partial class ValleyStrategicView {
        const float holdForOrder=.8f;
        struct LiveOrder {
            internal BattlePost post;
            internal int index,kind,life,price,frame;
            internal float hold,deadline;
            internal Vector3 start,heading;
            internal bool AdvanceHold(int now,float dt,bool held,bool cancel,Vector3 point,Vector3 forward){
                bool interrupted=!held||cancel||frame!=now-1||(point-start).sqrMagnitude>.25f*.25f||
                    Vector3.Dot(heading,forward)<.94f;
                if(interrupted){this=default;return false;}
                frame=now;
                hold+=Mathf.Clamp(dt,0,.1f);
                return hold>=holdForOrder;
            }
        }
        LiveOrder pendingLocal,pendingRival;
        readonly float[] nextCollection=new float[ValleyPlayer.PatrolCapacity+1];
        int rackChoice=1;
        string rackLabel,rackText;
        BattlePost rackTextPost;
        int rackTextItem,rackTextPrice,rackTextStatus;
        void ResetFieldOrders(){
            pendingLocal=pendingRival=default;rackChoice=1;rackLabel=rackText=null;rackTextPost=null;
            System.Array.Clear(nextCollection,0,nextCollection.Length);
        }
        // A flight crew member may pass over a depot without being on foot.
        bool GroundBuyer(int index){
            var r=Rider(index);
            return r==null||!r.Aboard&&!r.Attached;
        }
        BattlePost CurrentRack(int index){
            if(!MatchLive||Independent(index)||!Rules.allowVehicles||(!Rules.Posts&&!IsLand)||!Alive(index)||
                !GroundBuyer(index)||!CanMount(Actor(index))||roundTime<nextCollection[index])return null;
            var m=members[index];
            if(m.item>=0||m.lastDamager>=0&&roundTime-m.damageTime[m.lastDamager]<3)return null;
            if(index==0){
                if(Active||OpenSurvey||debugMatch||!player.ReadyAtRack)return null;
            }else if(!Actor(index).ReadyAtRack||aiStopped)return null;
            var foot=Where(index);
            var k=inPost[index];
            BattlePost p=null;
            if(IsLand){
                if(k<0||CellAt(foot)!=k)return null;
                foreach(var site in objectives)if(site.parking&&site.Contains(foot)&&CellAt(site.point)==k){
                    p=site;break;
                }
            }else if((uint)k<objectives.Count)p=objectives[k];
            return p!=null&&p.supply&&p.parking&&!p.locked&&!p.disabled&&p.owner==m.team&&
                SecuredDepot(p)&&p.Contains(foot)&&MatchCanSpawn(p.id,m.team,index==0)?p:null;
        }
        LiveOrder Quote(BattlePost post,int index,int kind,Vector3 toward){
            return new LiveOrder{post=post,index=index,kind=kind,price=ValleyPlayer.EntryPrice(kind),
                life=members[index].deployments,frame=Time.frameCount,deadline=roundTime+1.8f,
                start=Where(index),heading=Vector3.ProjectOnPlane(toward,Vector3.up).normalized};
        }
        int AllowedPurchase(BattlePost p,int k){
            int flags=player.FieldOffers(k-1,p.id);
            if(k==0||flags==0)return flags;
            // The deployment sliders also govern in-person NPC purchases.
            int bike=0,motor=0,team=members[k].team;
            for(int i=1;i<=Rules.Players;i++){
                if(Independent(i)||members[i].team!=team||!Alive(i))continue;
                var a=Actor(i);
                if(a.patrolBike)bike++;
                if(a.armor&&(a.armor.Scout?a.armor.places[0].actor:a.armor.npc)==a)motor++;
            }
            if(bike>=Mathf.CeilToInt(Rules.bikeShare*Rules.npcs))flags&=~2;
            if(motor>=Mathf.CeilToInt(Rules.vehicleShare*Rules.npcs))flags&=~12;
            return flags;
        }
        // Compare a short walk and boarding stop against continuing on foot.
        // The estimate allows two seconds to board and assumes only twice the
        // walking pace after departure. It never changes actual actor speed.
        static bool WorthRackStop(Vector3 foot,Vector3 post,Vector3 goal,out float cost){
            var walk=post-foot;
            cost=float.PositiveInfinity;
            if(walk.sqrMagnitude>32*32||Mathf.Abs(walk.y)>1.75f)return false;
            float direct=Vector3.Distance(foot,goal);
            if(direct<60)return false;
            float ride=Vector3.Distance(post,goal);
            cost=walk.magnitude+10+ride*.5f;
            return cost+5<=direct&&walk.magnitude+ride-direct<=24;
        }
        BattlePost VisitRack(BattleMember m,ValleyCharacterDemo unit,Vector3 target){
            int k=m.index;
            if(pendingRival.post!=null||unit.armor||unit.patrolBike||!Rules.allowVehicles||!GroundBuyer(k)||
                m.duty is not (BattleDuty.Attack or BattleDuty.Capture or BattleDuty.Reinforce)||
                (unit.Position-target).sqrMagnitude<34*34||unit.wallet==null||
                unit.wallet.balance<Mathf.Min(ValleyPlayer.BicyclePrice,Mathf.Min(ValleyPlayer.EntryPrice(2),ValleyPlayer.EntryPrice(3))))return null;
            var p=CurrentRack(k);
            if(p!=null){
                int flags=AllowedPurchase(p,k);
                if(flags!=0){
                    int kind=(flags&4)!=0?2:(flags&8)!=0?3:1;
                    pendingRival=Quote(p,k,kind,target-unit.Position);
                }
                return null;
            }
            // This is a movement order only. The ordinary quote, contest,
            // balance and clearance checks still run at the counter itself.
            if(Rules.mode is not (BattleKind.Conquest or BattleKind.TotalWar)||
               m.duty==BattleDuty.Reinforce||m.item>=0||m.aidTarget>=0||aiStopped||
               roundTime<nextCollection[k]||roundTime<m.rackRetry&&roundTime>=m.rackUntil||
               m.lastDamager>=0&&roundTime-m.damageTime[m.lastDamager]<3||
               !unit.ReadyAtRack||!CanMount(unit))return null;
            var foot=unit.Position;
            float best=float.PositiveInfinity;
            foreach(var bay in objectives){
                if(bay.home||!bay.parking||!bay.supply||bay.disabled||bay.locked||bay.owner!=m.team||
                    !SecuredDepot(bay)||bay==pendingLocal.post||bay.Contains(foot)||
                    !WorthRackStop(foot,bay.point,target,out var cost)||cost>=best||
                    !MatchCanSpawn(bay.id,m.team,false)||AllowedPurchase(bay,k)==0||
                    ClosedToControl(foot+Vector3.up*.82f,bay.point+Vector3.up*.82f))continue;
                best=cost;p=bay;
            }
            if(p!=null&&roundTime>=m.rackRetry){
                m.rackUntil=roundTime+8;m.rackRetry=roundTime+24;m.rackDetours++;
            }
            return p;
        }
        // Keep the buyer on the original patch of ground. Place the left
        // door beside that point and use the normal entry pose from there.
        bool Dock(LiveOrder order,ValleyCharacterDemo actor,Vector3 foot,out Vector3 at,out Vector3 heading){
            bool motor=order.kind!=1;
            var post=order.post;
            var buyer=actor?actor.transform:player.transform;
            for(int i=0;i<7;i++){
                var axis=Quaternion.AngleAxis((i%2==0?1:-1)*((i+1)/2)*30,Vector3.up)*order.heading;
                var side=Vector3.Cross(Vector3.up,axis);
                var seed=foot+side*(motor?1.48f:.92f)+axis*(order.kind==2?.33f:0);
                if(!Survey(seed,out var pad)||Mathf.Abs(pad.y-foot.y)>.18f||
                    !player.FreeDeparture(pad,axis,actor!=null)||!LaunchClear(post.id,pad,axis,actor)||
                    ClosedToControl(foot+Vector3.up*.79f,pad+Vector3.up*.79f)||
                    !(motor?ValleyHouseArmor.Room(pad,axis,buyer):FitsLaunch(pad,axis,false))||
                    OpenMetres(pad,axis,motor,5)<5)continue;
                at=pad;heading=axis;return true;
            }
            at=heading=default;return false;
        }
        bool Collect(LiveOrder request){
            int k=request.index,kind=request.kind;
            var p=request.post;
            if(p==null||kind<1||kind>3||request.deadline<roundTime||members[k].deployments!=request.life||
                CurrentRack(k)!=p||request.heading.sqrMagnitude<.99f||
                request.price!=ValleyPlayer.EntryPrice(kind)||(AllowedPurchase(p,k)&(1<<kind))==0||
                !EligiblePost(p,Where(k)))return false;
            // A rival can enter between the 10 Hz ownership checks. The
            // point cannot issue a vehicle while that new contest is pending.
            for(int i=0;i<=Rules.Players;i++){
                if(!Foes(members[i],members[k])||!Alive(i))continue;
                var spot=Where(i);
                if(IsLand?CellAt(spot)==CellAt(p.point):EligiblePost(p,spot))return false;
            }
            var actor=Actor(k);
            if(!VehicleBay(p.id,actor,kind)||!Dock(request,actor,Where(k),out var at,out var heading))return false;
            if(kind==1){
                if(!player.IssueCycle(p.id,at,heading,k>0,actor,true))return false;
            }else{
                var kit=new HouseKit();
                if(kind==3){kit.ScoutSet(3);kit.flameScout=false;}
                else{kit.Preset(1,ValleyBlock.TrackOnly);kit.main=ValleyPlayer.EntryWeapon();}
                if(ValleyPlayer.Price(kit)!=request.price)return false;
                var foot=Where(k);
                var car=player.IssueCombat(p.id,at,heading,kit,actor,true);
                if(!car)return false;
                if(car.Scout)car.places[0].outside=foot;else car.Outside=foot;
            }
            nextCollection[k]=roundTime+12;
            members[k].nextOrder=0;
            return true;
        }
        static bool RackInputChanged(){
            // Match the five quick slots and wheel used by GadgetInput. A
            // switch can finish before Equipment.Busy is sampled below.
            if(Input.mouseScrollDelta.y!=0||Input.GetKey(KeyCode.H)||Input.GetKey(KeyCode.T)||
                Input.GetKey(KeyCode.R)||Input.GetKey(KeyCode.B)||Input.GetKey(KeyCode.Q)||
                Input.GetKey(KeyCode.C)||Input.GetKey(ValleyEquipment.InspectionKey))return true;
            for(int i=0;i<5;i++)if(Input.GetKey(KeyCode.Alpha1+i)||Input.GetKey(KeyCode.Keypad1+i))return true;
            return Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.D)||
                Input.GetKey(KeyCode.LeftArrow)||Input.GetKey(KeyCode.RightArrow)||
                Input.GetKey(KeyCode.UpArrow)||Input.GetKey(KeyCode.DownArrow)||Input.GetKey(KeyCode.Space)||
                Input.GetMouseButton(0)||Input.GetMouseButton(1)||Input.GetKey(KeyCode.E)||Input.GetKey(KeyCode.F);
        }
        void LocalRack(BattlePost p,float dt,int direction,bool pressed,bool held,bool cancel){
            rackLabel=null;
            if(p==null){pendingLocal=default;return;}
            cancel|=direction!=0;
            if(direction==0&&!OffersBay(p,rackChoice))direction=1;
            if(direction!=0){
                pendingLocal=default;
                for(int i=0;i<3;i++){
                    rackChoice=(rackChoice-1+direction+3)%3+1;
                    if(OffersBay(p,rackChoice))break;
                }
                if(!OffersBay(p,rackChoice))return;
            }
            int price=ValleyPlayer.EntryPrice(rackChoice);
            bool available=(AllowedPurchase(p,0)&(1<<rackChoice))!=0;
            var forward=Vector3.ProjectOnPlane(player.transform.forward,Vector3.up).normalized;
            if(!available||cancel||pendingLocal.post!=p)pendingLocal=default;
            if(available&&!cancel&&pressed)pendingLocal=Quote(p,0,rackChoice,forward);
            else if(pendingLocal.post!=null&&pendingLocal.AdvanceHold(Time.frameCount,dt,held,cancel,Where(0),forward)){
                var order=pendingLocal;pendingLocal=default;
                bool bought=Collect(order);
                Notice(bought?"ISSUED   "+p.id+"   -"+order.price:"NO CLEAR BAY   /   MOVE AND TRY AGAIN");
                return;
            }
            // A stationary buyer can stay inside the radius for minutes.
            // Only refresh the tape text when the offer or progress changes.
            int status=player.CombatScore<price?-3:!available?-2:pendingLocal.post==null?-1:
                Mathf.Min(95,5*Mathf.FloorToInt(20*pendingLocal.hold/holdForOrder));
            if(rackTextPost!=p||rackTextItem!=rackChoice||rackTextPrice!=price||rackTextStatus!=status){
                rackTextPost=p;rackTextItem=rackChoice;rackTextPrice=price;rackTextStatus=status;
                string item=rackChoice==1?"BIKE":rackChoice==3?"SCOUT":ValleyBlock.TrackOnly?"TRACKS":"ARMOR";
                string action=status==-3?"LOW SCORE":status==-2?"UNAVAILABLE":status==-1?"HOLD P TO BUY":"HOLD P   "+status+"%";
                rackText=p.id+(ValleyBlock.TrackOnly?"   ":"  [ ] SELECT  ")+item+" "+price+"  /  "+action;
            }
            rackLabel=rackText;
        }
        bool scriptedRack;
        void FieldOrders(){
            if(!MatchLive)return;
            if(!scriptedRack){
                var p=Application.isFocused?CurrentRack(0):null;
                if(p==null){pendingLocal=default;rackLabel=null;}
                else{
                    int turn=Input.GetKeyDown(KeyCode.LeftBracket)?-1:Input.GetKeyDown(KeyCode.RightBracket)?1:0;
                    bool pressed=Input.GetKeyDown(KeyCode.P);
                    LocalRack(p,Time.deltaTime,turn,pressed,Input.GetKey(KeyCode.P),(pressed||pendingLocal.post!=null)&&RackInputChanged());
                }
            }
            var requested=pendingRival;pendingRival=default;
            if(requested.post==null||requested.frame!=Time.frameCount)return;
            // A player already holding the buy key gets first choice at
            // that counter. A delayed order is never carried into a new life.
            if(pendingLocal.post==requested.post)return;
            if(!Collect(requested))nextCollection[requested.index]=roundTime+2;
        }
    }
    public sealed partial class ValleyStrategicView {
        // The pilot's safe *foot* position is not necessarily the launch point.
        // Check the actual launch strip again when the aerial descent finishes.
        internal bool LaunchClear(string site,Vector3 origin,Vector3 heading,ValleyCharacterDemo driver=null){
            if(!Managed)return true;
            if(!byLabel.TryGetValue(site,out var rack)||!rack.parking)return false;
            if(!rack.home){
                var offset=origin-rack.point;
                if(Mathf.Abs(offset.y)>3.5f||offset.x*offset.x+offset.z*offset.z>17*17||
                    IsLand&&CellAt(origin)!=CellAt(rack.point))return false;
            }
            var crew=Member(driver);
            if(crew==null||SupplyCut(origin)||!layout.Contains(origin)||!player.world.Map.Walkable(origin)||
                player.world.Map.UnsafeBank(origin)||player.world.Map.RiverAbove(origin+Vector3.up*.12f))return false;
            const float avoid=81;
            Vector3 axis=Vector3.ProjectOnPlane(heading,Vector3.up).normalized;
            if(axis.sqrMagnitude<.99f)return false;
            for(int i=0;i<members.Length;i++){
                if(i==crew.index||!Alive(i))continue;
                var delta=Where(i)-origin;
                float gap=delta.sqrMagnitude;
                if(gap>13*13)continue;
                if(Foes(members[i],crew)&&gap<avoid)return false;
                // Don't drive straight into a squadmate during camera handoff.
                float along=Mathf.Clamp(Vector3.Dot(delta,axis),0,8);
                if((delta-axis*along).sqrMagnitude<1.32f*1.32f)return false;
            }
            return true;
        }
        // Check the rear wheel and handlebar width too. A point ray at the
        // front tyre misses bollards at the side of a rack or under a mudguard.
        bool FitsLaunch(Vector3 origin,Vector3 heading,bool motor){
            if(motor)return ValleyHouseArmor.Room(origin,heading);
            return !Physics.CheckBox(origin+Vector3.up*.98f,new Vector3(.43f,.68f,1.01f),
                Quaternion.LookRotation(heading),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }
        // Validate the strip again just before the automatic roll-out. Changes
        // during the countdown (a convoy, a fallen trunk) can invalidate it.
        int OpenMetres(Vector3 from,Vector3 forward,bool motor,int wanted){
            var last=from;
            var rotation=Quaternion.LookRotation(forward);
            var size=motor?new Vector3(.95f,1.17f,.56f):new Vector3(.43f,.68f,.56f);
            var lift=Vector3.up*(motor?1.49f:.98f);
            for(int i=1;i<=wanted;i++){
                var seed=from+forward*i;
                if(!layout.Contains(seed)||!FindGround(seed,true,out var point)||
                   Mathf.Abs(last.y-point.y)>(motor?.24f:.4f)||
                   player.world.Map.UnsafeBank(point)||!player.world.Map.Walkable(point)||
                   Physics.CheckBox(point+lift,size,rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    return i-1;
                last=point;
            }
            return wanted;
        }
        bool DepartureStillOpen()=>FitsDeparture(launch,heading)&&OpenMetres(launch,heading,houseSelected,8)==8;
        // Aim a mounted scout down the assigned approach before rollout.
        // A blocked lane still yields to the earlier departure checks.
        Vector3 CycleGateHeading(Vector3 pad,ValleyCharacterDemo actor,Vector3 fallback){
            if(!Rules.Posts||!actor)return fallback;
            var m=Member(actor);
            if(m==null)return fallback;
            int site=-1;
            int rank=waveOfRiders[m.team],limit=Mathf.Min(2,Rules.npcs/8);
            if(!classicOrders&&!firstSpawn&&openingSite>=0&&rank<limit)
                site=screenSite>=0&&(rank>0||limit==1)?screenSite:openingSite;
            else if(rank%4!=0&&AdvanceParty(m,actor))site=openingSite;
            else{
                float best=float.PositiveInfinity;
                for(int i=0;i<objectives.Count;i++){
                    var post=objectives[i];
                    if(post.home||post.disabled||post.locked||post.InBuilding||post.owner==m.team&&StableControl(post))continue;
                    float gap=Vector3.Distance(pad,post.point);
                    float cost=streets==null?gap:streets.Cost(layout.Pixel(pad),layout.Pixel(post.point),true,gap);
                    if(cost<best){best=cost;site=i;}
                }
            }
            if(site<0)return fallback;
            var goal=objectives[site].point;
            if(streets!=null&&streets.Aim(layout.Pixel(pad),layout.Pixel(goal),true,true,out var next))
                goal=layout.World(next);
            var dir=Vector3.ProjectOnPlane(goal-pad,Vector3.up);
            return dir.sqrMagnitude>1?dir.normalized:fallback;
        }
        internal bool PatrolDeparture(string site,Vector3 pad,bool motor,ValleyCharacterDemo actor,out Vector3 heading){
            heading=Frontline(pad);
            if(!Managed)return !motor||ValleyHouseArmor.Room(pad,heading);
            if(!byLabel.TryGetValue(site,out var p)||!p.parking)return false;
            // Cyclists need a straight run-up even at the large HQ. Try
            // nearby bearings at junctions, still reserving the whole strip.
            var axis=motor?heading:CycleGateHeading(pad,actor,heading);
            int angles=p.home?(motor?1:5):7;
            for(int i=0;i<angles;i++){
                heading=Quaternion.AngleAxis((i%2==0?1:-1)*((i+1)/2)*30,Vector3.up)*axis;
                if(!player.FreeDeparture(pad,heading,true)||!LaunchClear(site,pad,heading,actor)||
                    !FitsLaunch(pad,heading,motor))continue;
                if(motor&&p.home||OpenMetres(pad,heading,motor,5)==5)return true;
            }
            return false;
        }
        internal bool SelectDeployment(string home,string type,HouseKit repeat=null){
            bool bike=type=="bike",car=type=="car"||type=="scout";
            if(ValleyBlock.TrackOnly&&(bike||type=="scout"||car&&repeat!=null&&!ValleyBlock.Allows(repeat)))return false;
            if(RandomInsertion?!PrepareDrop(bike?1:0):!Choose(home,bike)){
                Debug.LogWarning($"MATCH SELECT denied step=choose site={home} type={type} stage={stage} available={CanSpawn(home)}");
                return false;
            }
            if(type=="airship"&&!ChooseFlight(null))return false;
            if(type=="deck"){
                var deck=Flying(PlayerTeam);
                if(deck==null||!ChooseFlight(deck))return false;
            }
            if(car){
                kit=repeat??(type=="scout"?scoutProfile:ArmorProfile);
                ChooseHouse();
                if((kit.scout>0)!=(type=="scout"))return false;
            }
            bool accepted=Deploy();
            if(!accepted)Debug.LogWarning($"MATCH SELECT denied step=deploy site={home} type={type} stage={stage} restricted={SelectedRestricted} stock={OutOfStock} need={DeploymentPrice} credit={player.CombatScore} runwayBlocked={blocked} available={CanSpawn(home)}");
            return accepted;
        }
        // Restocking is charged to the original faction, even if a forward depot changes hands.
        internal int DepotTeam(string id){
            if(!Managed||string.IsNullOrEmpty(id)||!byLabel.TryGetValue(id,out var p))return -1;
            return Rules.Individual&&p.home?PlayerTeam:p.owner;
        }
        internal int DepotLimit(string id,bool motor){
            if(!motor&&ValleyBlock.TrackOnly)return 0;
            if(string.IsNullOrEmpty(id))return 0;
            if(!Managed)return IsHq(id)?ValleyPlayer.HqCapacity:0;
            if(!byLabel.TryGetValue(id,out var p)||!p.parking||p.owner<0||!Rules.allowVehicles||
               (motor?!Rules.HasVehicles:!Rules.HasBikes)||sides[p.owner].outOfPlay)return 0;
            if(DeploymentAllowed!=null&&(!DeploymentAllowed(id,0)||
               (motor?!DeploymentAllowed(id,2)&&!DeploymentAllowed(id,3):!DeploymentAllowed(id,1))))return 0;
            if(Rules.mode==BattleKind.TotalWar&&!SupportAvailable(p.owner,motor))return 0;
            if(p.home)return LevelStock(p,motor,ValleyPlayer.HqCapacity);
            if(!MatchCanSpawn(id,p.owner,false)||!SecuredDepot(p))return 0;
            return LevelStock(p,motor,motor?p.vehicleLimit:p.bikeLimit);
        }
        bool OffersBay(BattlePost p,int kind){
            if(p!=null&&!ValleyBlock.Allows(p.id,kind))return false;
            if(p==null||!p.parking||kind<1||kind>3||!LevelPermit(p,kind))return false;
            if(DeploymentAllowed!=null&&(!DeploymentAllowed(p.id,0)||!DeploymentAllowed(p.id,kind)))return false;
            return kind==1?Rules.HasBikes&&(p.home||p.bikeLimit>0):
                Rules.HasVehicles&&(p.home||p.vehicleLimit>0);
        }
        static bool StableControl(BattlePost p)=>!p.contested&&p.owner>=0&&p.lead==p.owner&&p.progress>=.99999f;
        static bool SecuredDepot(BattlePost p)=>p.connected&&StableControl(p);
        internal bool TeamReservation(int team,bool motor){
            return Managed&&StagingBattle&&PlayerTeam==team&&!Solo&&selected!=null&&
                (motor?houseSelected:cycleSelected)&&!TooExpensive&&!SelectedRestricted;
        }
        internal bool FitDepartureKit(string site,HouseKit item){
            if(ValleyBlock.TrackOnly&&!ValleyBlock.Allows(item))return false;
            if(!Managed||DeploymentAllowed==null)return true;
            if(DeploymentAllowed(site,item.scout>0?3:2))return true;
            if(item.scout>0&&DeploymentAllowed(site,2)){item.Preset(1,ValleyBlock.TrackOnly);return item.scout==0;}
            if(!ValleyBlock.TrackOnly&&item.scout==0&&DeploymentAllowed(site,3)){item.ScoutSet(3);return item.scout!=0;}
            return false;
        }
        bool BayOpen(string site)=>DepotLimit(site,false)>0||DepotLimit(site,true)>0;
        bool SelectedRestricted=>houseSelected&&!ValleyBlock.Allows(kit)||selected!=null&&Managed&&(!CanSpawn(selected.label)||
            !EquipmentAllowed(selected.label,houseSelected?kit.scout>0?3:2:cycleSelected?1:0));
    }
    public sealed partial class ValleyPlayer {
        // The nominal base charge excludes the minimum chassis and weapon
        // options. Quote a real permitted loadout before promising a motor bay.
        internal static int EntryWeapon(){
            var r=BattleRules.Balance;
            return r.burnerUpgrade<=Mathf.Min(r.cannonUpgrade,r.rocketUpgrade)?2:r.cannonUpgrade<=r.rocketUpgrade?0:1;
        }
        bool BudgetMotor(string site,int funds,HouseKit kit){
            var permit=ValleyStrategicView.DeploymentAllowed;
            if(!ValleyBlock.TrackOnly&&(permit==null||permit(site,3))){
                kit.ScoutSet(3);kit.flameScout=false;
                if(Price(kit)<=funds)return true;
            }
            if(permit==null||permit(site,2)){
                kit.Preset(1,ValleyBlock.TrackOnly);kit.main=EntryWeapon();
                if(Price(kit)<=funds)return true;
            }
            return false;
        }
        // Quote the actual least expensive permitted model, including trim
        // and weapon. Do not allocate a painted kit just to compare offers.
        internal static int EntryPrice(int kind)=>kind==1?BicyclePrice:BattleRules.Balance.BasePrice(kind);
        internal int FieldOffers(int slot,string site){
            var w=slot<0?account:soldiers[slot];
            if(w==null)return 0;
            int flags=0;
            if(!ValleyBlock.TrackOnly&&w.balance>=BicyclePrice&&DepotFree(site,false,slot>=0)>0)flags|=2;
            int scout=EntryPrice(3),armor=EntryPrice(2);
            if(w.balance<Mathf.Min(scout,armor)||DepotFree(site,true,slot>=0)==0)return flags;
            var permit=ValleyStrategicView.DeploymentAllowed;
            if(!ValleyBlock.TrackOnly&&w.balance>=scout&&(permit==null||permit(site,3)))flags|=8;
            if(w.balance>=armor&&(permit==null||permit(site,2)))flags|=4;
            return flags;
        }
        internal int DeploymentRank(int slot,string site){
            int flags=FieldOffers(slot,site);
            return (flags&12)!=0?2:(flags&2)!=0?1:0;
        }
        int DepotFree(string site,bool motor,bool npc=false){
            if(string.IsNullOrEmpty(site))return 0;
            var field=StrategicView;
            int local=field?field.DepotLimit(site,motor):site.EndsWith(" HQ")?HqCapacity:0;
            if(local==0)return 0;
            bool managed=field&&field.Managed;
            int team=managed?field.DepotTeam(site):-1;
            int teamLeft=HqCapacity;
            // A captured garage has new operators. The previous side's cars
            // still count against its own deployment and replacement budget.
            void Account(string issuer,int side){
                if(managed&&side!=team&&!field.Rules.Individual)return;
                if(issuer==site)local--;
                if(managed&&side==team)teamLeft--;
            }
            if(motor){foreach(var item in combatIssued)Account(item.site,item.team);}
            else foreach(var item in issued)Account(item.site,item.team);
            if(npc&&field){
                bool teamHeld=field.TeamReservation(team,motor);
                if(field.Reserved(site,motor)&&(!managed||teamHeld))local--;
                if(teamHeld)teamLeft--;
                // A launch consumes the team pool as well as its local bay.
                // Keep one of the five slots accessible to the local driver
                // between lives, unless they already have one in circulation.
                else if(managed&&!field.Rules.Individual&&team==field.PlayerTeam&&!field.SpectatorOnly){
                    bool activeOrder=false;
                    if(motor){
                        foreach(var x in combatIssued)if(x.team==team&&x.localDriver){activeOrder=true;break;}
                    }else{
                        foreach(var x in issued)if(x.team==team&&x.localDriver){activeOrder=true;break;}
                    }
                    if(!activeOrder)teamLeft--;
                }
            }
            return Mathf.Max(0,Mathf.Min(local,teamLeft));
        }
    }
}
