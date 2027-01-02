using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        [Header("Valley encounters")]
        internal const int PatrolCapacity=40;
        const int LegacyCampaignStrength=36;
        [Range(0,PatrolCapacity)] public int valleyPopulation=10;
        int FieldStrength=>StrategicView&&StrategicView.Managed?StrategicView.MatchStrength:Teams&&valleyPopulation==10?LegacyCampaignStrength:Mathf.Clamp(valleyPopulation,0,PatrolCapacity);
        [Range(.6f,1.6f)] public float opponentTempo=1;
        internal readonly ValleyCharacterDemo[] rivals=new ValleyCharacterDemo[PatrolCapacity];
        readonly float[] nextRival={2,4,6,8,10,12,15,18,21,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54};
        internal bool HasPatrolSlots(int count)=>count<=nextRival.Length&&count<=rivals.Length&&count<=openingAxes.Length;
        internal void StartPairReview()=>nextRival[1]=nextRival[0];
        [System.Serializable] internal partial class FieldRoute {
            public float[] steps,bags,posts;
            internal static Vector3 Point(float[] a,int i)=>new(a[i],a[i+1],-a[i+2]);
            internal Vector3 Tread(int index)=>Point(steps,index*3);
        }
        internal FieldRoute field;
        internal readonly System.Collections.Generic.List<Vector3> stations=new();
        internal readonly System.Collections.Generic.List<ValleyBicycle> fleet=new();
        internal void PrepareField(){
            originalCycle=FindAnyObjectByType<ValleyBicycle>();
            // Load the shared motion tracks before the first rider or swimmer reaches them.
            if(originalCycle){
                _=ValleyCycleReference.MountDuration;
                // Fleet copies share the clip. First play is otherwise on the
                // frame the first rider finishes mounting.
                var clips=originalCycle.sirens;
                if(clips!=null)foreach(var sample in clips)
                    if(sample&&sample.loadState==AudioDataLoadState.Unloaded)sample.LoadAudioData();
            }
            ValleyGait.PrepareSwimming();
            field=JsonUtility.FromJson<FieldRoute>(Resources.Load<TextAsset>("FieldRoute").text);
            var layout=JsonUtility.FromJson<ValleyStrategicLayout>(Resources.Load<TextAsset>("HwayangStrategic").text);
            layout.Register(world.Map);
            foreach(var point in layout.points)if(point.available){
                bases.Add(layout.World(point.pixel));
                baseLabels.Add(point.id);
            }
            var points=field.posts;
            for(int i=0;i<bases.Count*72;i+=3){
                int index=i/72;
                var p=i<points.Length?FieldRoute.Point(points,i):bases[index]+Quaternion.Euler(0,10*(i%36),0)*Vector3.forward*(i%72<36?5:10);
                if(!Physics.Raycast(p+Vector3.up*75,Vector3.down,out var h,100,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    h.normal.y<.84f||!StableFooting(h.point)||
                    !world.Map.Walkable(h.point)||world.Map.RiverAbove(h.point))continue;
                if(Physics.CheckCapsule(h.point+Vector3.up*.42f,h.point+Vector3.up*1.7f,.39f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                stations.Add(h.point);
                postBase.Add(index);
                if(baseLabels[index].EndsWith(" HQ")&&!bays.Exists(b=>b.site==index&&(b.point-h.point).sqrMagnitude<10))
                    bays.Add(new Bay{point=h.point,site=index});
            }
            SelectPatrolBase(null);
            Debug.Log($"FIELD posts {stations.Count} bicycle slots {bays.Count}");
            Resupply.Distribute(field,world.transform);
        }
        sealed class Bay{internal Vector3 point;internal int site;}
        readonly System.Collections.Generic.List<Bay> bays=new();
        readonly Vector3[] trail=new Vector3[1024];
        int trailCount;
        void RememberTrack(){
            if(trailCount>0){
                float gap=(trail[(trailCount-1)%trail.Length]-transform.position).sqrMagnitude;
                if(gap<.64f)return;
                if(gap>15*15)trailCount=0;
            }
            trail[trailCount++%trail.Length]=transform.position;
        }
        internal Vector3 FollowTrack(Vector3 at,Vector3 fallback){
            // Pick up the runner's trail locally rather than cutting through a bend.
            if(trailCount<4)return fallback;
            int end=Mathf.Max(0,trailCount-trail.Length);
            float nearest=12*12;
            int closest=-1;
            for(int k=trailCount-1;k>=end;k--){
                var sample=trail[k%trail.Length];
                float distance=(sample-at).sqrMagnitude;
                if(distance>nearest||Mathf.Abs(sample.y-at.y)>2.4f)continue;
                nearest=distance;closest=k;
                if(distance>4.5f*4.5f)continue;
                return trail[Mathf.Min(k+2,trailCount-1)%trail.Length];
            }
            return closest<0?fallback:trail[Mathf.Min(closest+3,trailCount-1)%trail.Length];
        }
        internal ValleyBicycle Showroom=>originalCycle;
        internal void StageBicycles(){
            if(originalCycle)originalCycle.gameObject.SetActive(false);
        }
        internal const int HqCapacity=5;
        internal const float ReplacementDelay=60;
        sealed class CombatIssue{
            internal int team=-1;
            internal string site;
            internal ValleyHouseArmor vehicle;
            internal bool trial, localDriver;
            internal float countdown=ReplacementDelay;
        }
        readonly System.Collections.Generic.List<CombatIssue> combatIssued=new();
        internal int AvailableCombat(string site)=>DepotFree(site,true);
        // Reserve a strip for the first few seconds, including the camera handoff.
        readonly System.Collections.Generic.List<(Vector3 p,Vector3 dir,float until)> departures=new();
        internal bool FreeDeparture(Vector3 at,Vector3 heading,bool npc){
            bool Intersects(Vector3 p,Vector3 dir){
                if((p-at).sqrMagnitude>21*21)return false;
                for(int i=0;i<=8;i++){
                    var delta=at+heading*i-p;
                    if((delta-dir*Mathf.Clamp(Vector3.Dot(delta,dir),0,8)).sqrMagnitude<2.6f*2.6f)return true;
                }
                return false;
            }
            if(npc&&StrategicView&&StrategicView.LaunchReserved&&Intersects(StrategicView.LaunchPoint,StrategicView.LaunchAxis))return false;
            for(int i=departures.Count-1;i>=0;i--){
                var lane=departures[i];
                if(Time.time>lane.until){departures.RemoveAt(i);continue;}
                if(Intersects(lane.p,lane.dir))return false;
            }
            foreach(var issue in issued)if(issue.bike&&Intersects(issue.bike.transform.position,Vector3.zero))return false;
            foreach(var issue in combatIssued)if(issue.vehicle&&Intersects(issue.vehicle.transform.position,Vector3.zero))return false;
            return true;
        }
        internal ValleyHouseArmor IssueCombat(string site,Vector3 at,Vector3 heading,HouseKit kit,ValleyCharacterDemo driver=null,bool localOrder=false,bool parkedTrial=false,System.Action prepareDriver=null){
            if(!ValleyBlock.Allows(kit))return null;
            if(parkedTrial&&(!Teams||driver||localOrder||kit.scout!=0||!StrategicView||!StrategicView.CanEditRoster||
                site!=StrategicView.Home))return null;
            if(DepotFree(site,true,driver!=null)==0||StrategicView&&StrategicView.RunningSession&&
               !StrategicView.VehicleBay(site,driver,kit.scout>0?3:2))return null;
            var buyer=driver?driver.wallet:account;
            int price=Price(kit);
            int aid=buyer==null||parkedTrial||localOrder?0:Mathf.Min(Mathf.Max(0,price-buyer.balance),LaunchAid(driver,site,true));
            if(Teams&&(!parkedTrial&&(buyer==null||buyer.balance+aid<price)||
               ValleyCharacterDemo.ReservedFlight(null,at,Quaternion.LookRotation(heading),ValleyNajin.ChildScale)||
               !FreeDeparture(at,heading,driver!=null)||
               !StrategicView.LaunchClear(site,at,heading,driver)||
               !StrategicView.LevelDeparture(site,kit.scout>0?3:2,at,heading)))return null;
            prepareDriver?.Invoke();
            using var stage=new FieldTrace.Measurement("House.Issue");
            var vehicle=ValleyHouseArmor.Spawn(this,at,heading,kit,driver,parkEmpty:parkedTrial);
            if(vehicle&&Teams&&!parkedTrial){
                if(aid>0)StrategicView.GrantLaunch(driver,site,true,aid,buyer);
                buyer.Spend(price);
                departures.Add((at,heading,Time.time+4));
            }
            if(vehicle&&driver)FieldTrace.Note(driver,kit.scout>0?"scout"+kit.scout:(kit.main==0?"cannon":kit.main==1?"rocket":"flame")+(kit.tracks?"Track":"Wheel")+"_"+kit.hull+"_"+kit.cabin,at);
            if(vehicle){
                combatIssued.Add(new CombatIssue{trial=parkedTrial,localDriver=!driver&&!parkedTrial,site=site,team=StrategicView&&StrategicView.Managed?StrategicView.TeamOf(driver):-1,vehicle=vehicle,countdown=Teams&&StrategicView.Managed?StrategicView.RestockAt(site):ReplacementDelay});
                StrategicView?.TrackVehicle(vehicle,driver);
                if(!parkedTrial)StrategicView?.EconomyReview?.Bought(driver,site,true,localOrder);
            }
            return vehicle;
        }
        sealed class Issue{
            internal int team=-1;
            internal string site;
            internal ValleyBicycle bike;
            internal bool localDriver;
            internal float countdown=-1, unattended;
        }
        readonly System.Collections.Generic.List<Issue> issued=new();
        internal Vector3 ReservePoint(string site)=>bays.Find(b=>baseLabels[b.site]==site).point;
        internal int AvailableCycles(string site)=>DepotFree(site,false);
        internal void FleetTick(float dt){
            for(int i=combatIssued.Count-1;i>=0;i--){
                var issue=combatIssued[i];
                // Dismounting leaves a usable vehicle in the field, so retain its slot.
                if(issue.vehicle&&issue.vehicle.Hull>0){
                    if(!issue.vehicle.Flooded||!StrategicView||!StrategicView.Managed)continue;
                    // A flooded chassis can no longer be boarded or recovered.
                    // Free its original rack only after the replacement delay.
                    StrategicView.VehicleLost(issue.vehicle);
                }
                if((issue.countdown-=dt)<=0)combatIssued.RemoveAt(i);
            }
            for(int i=issued.Count-1;i>=0;i--){
                var issue=issued[i];
                if(issue.countdown<0){
                    var bike=issue.bike;
                    if(bike&&bike.CanRide){
                        if(bike.Occupied||bike.Owner||bike.Body.isKinematic){issue.unattended=0;continue;}
                        if(Paused&&!Staging||(issue.unattended+=dt)<120)continue;
                        var at=bike.Part("frame").transform.position;
                        bike.Part("frame").Hit(9999,at,Vector3.up*4);
                    }
                    issue.countdown=Teams&&StrategicView.Managed?StrategicView.RestockAt(issue.site):ReplacementDelay;
                    continue;
                }
                issue.countdown-=dt;
                if(issue.countdown>0)continue;
                fleet.Remove(issue.bike);
                if(issue.bike&&!issue.bike.Occupied)Destroy(issue.bike.gameObject);
                issued.RemoveAt(i);
            }
        }
        internal ValleyBicycle IssueCycle(string site,Vector3 point,Vector3 direction,bool npc,ValleyCharacterDemo rider=null,bool localOrder=false){
            if(ValleyBlock.TrackOnly)return null;
            if(!ValleyBicycle.Template||DepotFree(site,false,npc)==0||
               StrategicView&&StrategicView.RunningSession&&!(StrategicView.Managed?StrategicView.VehicleBay(site,rider,1):StrategicView.CanSpawn(site,rider?rider.Opposition:npc)))return null;
            var buyer=rider?rider.wallet:account;
            int aid=buyer==null||localOrder?0:Mathf.Min(Mathf.Max(0,BicyclePrice-buyer.balance),LaunchAid(rider,site,false));
            if(Teams&&(buyer==null||buyer.balance+aid<BicyclePrice||!FreeDeparture(point,direction,npc)||
               !StrategicView.LaunchClear(site,point,direction,rider)||
               !StrategicView.LevelDeparture(site,1,point,direction)))return null;
            var bike=Instantiate(ValleyBicycle.Template,point+Vector3.up*.025f,Quaternion.LookRotation(-direction));
            bike.name=site+(npc?" patrol":" player")+" bicycle";
            bike.gameObject.SetActive(true);
            if(npc)bike.RandomFinish();else bike.KeepFinish();
            if(localOrder&&!(rider?rider.CollectCycle(bike):CollectCycle(bike))){
                bike.gameObject.SetActive(false);Destroy(bike.gameObject);return null;
            }
            if(Teams)departures.Add((point,direction,Time.time+4));
            fleet.Add(bike);
            ValleyExposure.Bind(this,bike);
            if(aid>0)StrategicView.GrantLaunch(rider,site,false,aid,buyer);
            if(Teams)buyer.Spend(BicyclePrice);
            if(rider)FieldTrace.Note(rider,"cycle",point);
            issued.Add(new Issue{localDriver=!rider,site=site,team=StrategicView&&StrategicView.Managed?StrategicView.TeamOf(rider):-1,bike=bike});
            StrategicView?.TrackBike(bike,rider);
            StrategicView?.EconomyReview?.Bought(rider,site,false,localOrder);
            if(rider&&Teams&&StrategicView.Managed)StrategicView.CountCycleBuy(rider);
            return bike;
        }
        internal void RideOut(ValleyBicycle bike){
            GetComponent<ValleyYunmi>().ThirdPerson=true;
            bicycleMountFrom=bike.transform.position;
            bicycleViewFrom=view.transform.position;
            bicycleWasDrawn=false;orbitActive=false;
            InterruptInteraction();SetDrawn(false,false);Equipment.StowImmediately();
            body.enabled=false;Prone=Swimming=Diving=false;seated=null;moveVelocity=Vector3.zero;vertical=0;
            pitch=0;bicycleHeadYaw=0;bicycleHornGate=false;
            bike.Mount(this);
            Bicycle=bike;
            bike.LaunchFromHQ(guided:true);
        }
        // Pose and lens stay on the render clock. Meter the drive at the wheels.
        internal void RollOut(float dt)=>StepBicycle(dt,default);

        internal bool Staging=>StrategicView&&StrategicView.StagingBattle;
        internal void StageCombat(bool active){
            // Keep menu input and the local controller paused while NPC physics advances.
            if(body)body.enabled=!active;
            if(active)Time.timeScale=1;
        }
        internal void CancelField(){
            foreach(var issue in combatIssued)if(issue.vehicle)Destroy(issue.vehicle.gameObject);
            combatIssued.Clear();departures.Clear();Resupply?.ClearField();
            foreach(var issue in issued){
                fleet.Remove(issue.bike);
                if(issue.bike)Destroy(issue.bike.gameObject);
            }
            issued.Clear();
            ClearRivals();
            StageCombat(false);
            Time.timeScale=0;
        }

        internal bool BattleLive=>Teams&&StrategicView.Managed?StrategicView.MatchLive||StrategicView.State==BattlePhase.Countdown:Staging||PlaybackStarted&&!Paused&&Health>0&&!Rewinding&&
            (!StrategicView||!StrategicView.Active)&&!animationTest;
        internal bool TalkingToRival=>playingFreeze;
        internal Vector3 GameCentre=>Bicycle&&Bicycle.visualRider.HitTarget&&Bicycle.visualRider.HitTarget.enabled
            ?Bicycle.visualRider.HitTarget.bounds.center:transform.TransformPoint(body.center);
        internal void TakeToyHit(int points,ValleyCharacterDemo source=null,Vector3 toward=default){
            if(Car&&!Car.Scout&&Car.Hull>0)return;
            if(Allied(source)&&!StrategicView.RulesFriendly)return;
            if(BattleLive&&Health>0&&!Rewinding){hitClock=Time.time;int previous=Health;Damage(points,source&&toward==Vector3.zero?source.Position-transform.position:toward);if(Health<previous&&sound)sound.Reaction(GameCentre,null,previous-Health);if(source)StrategicView?.Contact(source,null,previous-Health);if(Health==0){killer=source;if(source)Award(source.wallet,source.Rabbit,Credit.Kill);}}
        }

        internal static bool StableFooting(Vector3 at){
            // A single vertical ray can land on a fence cap or a small branch.
            for(int k=0;k<4;k++){
                var dir=Quaternion.Euler(0,90*k,0)*Vector3.forward;
                if(!Physics.Raycast(at+dir*.29f+Vector3.up*.4f,Vector3.down,out var floor,.8f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    floor.normal.y<.62f||Mathf.Abs(floor.point.y-at.y)>.23f)return false;
            }
            return true;
        }

        [Range(0,1)] public float cycleShare=.30f;
        internal readonly System.Collections.Generic.List<Vector3> bases=new();
        readonly System.Collections.Generic.List<string> baseLabels=new();
        readonly System.Collections.Generic.List<int> postBase=new();
        internal int excluded=-1;
        internal void SelectPatrolBase(string id){
            excluded=baseLabels.IndexOf(id);
            if(excluded<0){
                float best=float.MaxValue;
                for(int i=0;i<bases.Count;i++){
                    float d=Vector3.ProjectOnPlane(transform.position-bases[i],Vector3.up).sqrMagnitude;
                    if(d<best){best=d;excluded=i;}
                }
            }
            trailCount=0;
        }
        internal void Mobilize(){
            int waiting=0;
            for(int i=0;i<nextRival.Length&&i<FieldStrength;i++)
                if(!rivals[i])nextRival[i]=Mathf.Min(nextRival[i],.12f*waiting++);
        }
        readonly Vector3[] openingAxes=new Vector3[PatrolCapacity];
        internal bool FindRival(int slot,out Vector3 at,out int origin){
            at=default;origin=-1;
            bool teams=StrategicView&&StrategicView.RunningSession;
            openingAxes[slot]=default;
            if(teams&&StrategicView.Managed){
                return StrategicView.RivalSite(slot,out at,out origin);
            }
            if(Teams&&LodgeStart(slot,out at,out openingAxes[slot])){
                origin=baseLabels.IndexOf(slot%2==1?StrategicView.EnemyHome:StrategicView.Home);
                if(origin>=0&&!world.Map.UnsafeBank(at))return true;
            }
            if(Teams&&StrategicView.ForwardArmor(slot,out at,out openingAxes[slot])){
                origin=baseLabels.IndexOf(slot%2==1?StrategicView.EnemyHome:StrategicView.Home);
                if(origin>=0&&!world.Map.UnsafeBank(at))return true;
            }
            if(Teams&&StrategicView.TakeContact(slot,out at,out var id)){
                origin=baseLabels.IndexOf(id);
                if(origin>=0&&!world.Map.UnsafeBank(at))return true;
            }
            bool away=!Teams||slot%2==1;
            if(Teams&&(StrategicView.AdvanceParty(slot,out at,out var flag)||StrategicView.Reinforce(slot,out at,out flag))){
                origin=baseLabels.IndexOf(flag);
                if(origin>=0&&!world.Map.UnsafeBank(at))return true;
            }
            origin=-1;openingAxes[slot]=default;
            int best=teams?rivals.Length+1:3;slot=InterceptBase(slot);
            bool lead=away&&teams&&StrategicView.EnemyHome!=null&&AvailableCycles(StrategicView.EnemyHome)>0&&RiderChance>=1;
            if(lead)slot=Mathf.Max(0,baseLabels.IndexOf(StrategicView.EnemyHome));
            for(int k=0;k<bases.Count;k++){
                int candidate=(slot+k)%bases.Count;
                if(teams ? !StrategicView.CanSpawn(baseLabels[candidate],away) : candidate==excluded)continue;
                int count=0;
                foreach(var n in rivals)if(n&&!n.Fallen&&n.originBase==candidate)count++;
                if(count>=best||!teams&&count>=2)continue;
                int start=Random.Range(0,stations.Count);
                for(int j=0;j<stations.Count;j++){
                    int t=(start+j)%stations.Count;
                    if(postBase[t]!=candidate)continue;
                    var p=stations[t];
                    if(world.Map.UnsafeBank(p))continue;
                    if(teams&&StrategicView.Restricted(p,away)||!Staging&&(p-transform.position).sqrMagnitude<(away||!teams||StrategicView.Solo?32*32:9))continue;
                    bool near=false;
                    foreach(var n in rivals)if(n&&!n.Fallen&&(n.Position-p).sqrMagnitude<9){near=true;break;}
                    if(near||Physics.CheckCapsule(p+Vector3.up*.43f,p+Vector3.up*1.7f,.38f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    at=p;origin=candidate;best=count;break;
                }
                if(best==0||lead&&origin>=0)break;
            }
            return origin>=0;
        }
        internal void AssignPatrol(ValleyCharacterDemo n,int origin,int slot=-1){
            n.originBase=origin;
            if(Teams&&slot>=0&&openingAxes[slot]!=Vector3.zero){
                var forwardKit=HouseKit.Patrol();
                forwardKit.main=slot<4?0:slot<6?2:1;
                forwardKit.Preset(forwardKit.hull,ValleyBlock.TrackOnly||slot<6);
                if(IssueCombat(baseLabels[origin],n.Position,openingAxes[slot],forwardKit,n))return;
            }
            int cash=n.wallet?.balance??0;
            int bikeFunds=cash+(Teams?LaunchAid(n,baseLabels[origin],false):0);
            int carFunds=cash+(Teams?LaunchAid(n,baseLabels[origin],true):0);
            if(Teams&&StrategicView.Managed){
                var policy=StrategicView.Rules;
                if(!policy.allowVehicles||(!policy.HasBikes||bikeFunds<BicyclePrice)&&
                   (!policy.HasVehicles||carFunds<Mathf.Min(policy.scoutPrice,policy.armorPrice)))return;
            }
            int cars=0,bikes=0,scouts=0,hostileCars=0,tracked=0;
            BattleRules mix=Teams&&StrategicView.Managed&&StrategicView.Rules.mode==BattleKind.VehicleWarfare?StrategicView.Rules:null;
            var battery=new int[3];
            foreach(var member in rivals){
                if(!member||member.Fallen||member.Health<=0)continue;
                if(Teams?StrategicView.Enemies(n,member):member.Rabbit!=n.Rabbit){if(member.armor)hostileCars++;continue;}
                if(member.patrolBike)bikes++;
                var vehicle=member.armor;
                if(!vehicle||vehicle.Scout&&vehicle.places[0].actor!=member)continue;
                cars++;
                if(vehicle.TrackDrive)tracked++;
                if(vehicle.Scout)scouts++;else battery[vehicle.MainIndex]++;
            }
            int pressure=Teams?StrategicView.Pressure(n.Opposition):0;
            int carBudget=pressure>=3||hostileCars>=3?5:4;
            int bikeBudget=pressure>=3?3:2;
            if(Teams&&StrategicView.Managed){
                var r=StrategicView.Rules;
                carBudget=Mathf.CeilToInt(r.vehicleShare*r.npcs);
                bikeBudget=Mathf.CeilToInt(r.bikeShare*r.npcs);
                if(!r.allowVehicles)return;
            }
            if(ValleyBlock.TrackOnly)bikeBudget=0;
            // Open a fast lane before the first motor column. Then alternate
            // available bays; neither pool may bypass wallet, cooldown or site caps.
            bool managed=Teams&&StrategicView.Managed;
            // A soldier who has already saved for the team's first car
            // should not spend those credits on a bicycle by default.
            // Preserve the fast opening and mix in vehicle-heavy presets.
            bool firstCar=managed&&cars==0&&carBudget>0&&StrategicView.Member(n)?.deployments>1&&
                (StrategicView.Rules.mode is BattleKind.Conquest or BattleKind.TotalWar)&&
                DeploymentRank(n.MatchSlot,baseLabels[origin])==2;
            bool tryCycle=managed&&!firstCar&&bikes<bikeBudget&&
                bikeFunds>=BicyclePrice&&(bikes==0||bikes<=cars||carFunds<Mathf.Min(StrategicView.Rules.scoutPrice,StrategicView.Rules.armorPrice));
            if(tryCycle&&TryPatrolCycle(n,origin))return;
            if(Teams&&cars<carBudget){
                if(AvailableCombat(baseLabels[origin])>0)foreach(var pad in bays){
                    if(pad.site!=origin)continue;
                    if(!StrategicView.PatrolDeparture(baseLabels[origin],pad.point,true,n,out var forward))continue;
                    var kit=HouseKit.Patrol();
                    if(!ValleyBlock.TrackOnly&&(mix!=null?mix.PreferScout(cars,scouts):scouts==0&&cars>=1)){kit.ScoutSet(HouseKit.Scouts[Random.Range(0,4)]);kit.flameScout=Random.value<.5f;}
                    else{
                        // Break ties with a hunter against armour or a salvo against infantry.
                        // The first car used to be chosen before the enemy
                        // existed. Do not turn birth order into a permanent
                        // launcher-versus-cannon difference between teams.
                        int main=cars==0&&equipmentWing>=0?equipmentWing:hostileCars>0?0:1;
                        foreach(int option in new[]{0,2,1})if(battery[option]<battery[main])main=option;
                        kit.main=main;
                        kit.Preset(kit.hull,ValleyBlock.TrackOnly||(mix!=null?mix.PreferTracks(cars-scouts,tracked):cars%2==0&&pressure<4));
                    }
                    if(!StrategicView.FitDepartureKit(baseLabels[origin],kit))break;
                    if(!ValleyBlock.TrackOnly&&carFunds<Price(kit)&&kit.tracks)kit.Preset(kit.hull);
                    if(carFunds<Price(kit)&&!BudgetMotor(baseLabels[origin],carFunds,kit))break;
                    if(IssueCombat(baseLabels[origin],pad.point,forward,kit,n))return;
                }
            }
            if(tryCycle||(Teams?bikes>=bikeBudget:Random.value>=RiderChance))return;
            TryPatrolCycle(n,origin);
        }
        bool TryPatrolCycle(ValleyCharacterDemo n,int origin){
            if(ValleyBlock.TrackOnly)return false;
            if(!ValleyBicycle.Template||Teams&&(n.wallet.balance+LaunchAid(n,baseLabels[origin],false)<BicyclePrice||
                DepotFree(baseLabels[origin],false,true)==0))return false;
            foreach(var bay in bays){
                if(bay.site!=origin)continue;
                string site=baseLabels[origin];
                if(Physics.CheckSphere(bay.point+Vector3.up*.68f,.57f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                var dir=Vector3.back;
                if(StrategicView&&StrategicView.RunningSession&&!StrategicView.PatrolDeparture(site,bay.point,false,n,out dir))continue;
                for(int sign=1;sign>=-1;sign-=2){
                    var side=bay.point+Vector3.Cross(Vector3.up,dir)*sign*.92f;
                    if(!Physics.Raycast(side+Vector3.up,Vector3.down,out var h,2,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                        ||!StableFooting(h.point)||world.Map.RiverAbove(h.point)||!Staging&&(h.point-transform.position).sqrMagnitude<(Allied(n)?10:32*32)||
                        Physics.CheckCapsule(h.point+Vector3.up*.35f,h.point+Vector3.up*1.7f,.27f))continue;
                    var bike=IssueCycle(site,bay.point,dir,true,n);
                    if(!bike)continue;
                    n.StartCycling(bike,h.point);
                    if(StrategicView&&StrategicView.Managed)n.QueuePatrolDeparture(site);
                    else if(StrategicView&&StrategicView.RunningSession)bike.LaunchFromHQ();
                    return true;
                }
            }
            return false;
        }

        int spawnFrame=-1;
        static void CheckJoinCost(int slot,ref double stamp,string phase){
            double now=Time.realtimeSinceStartupAsDouble;
            if(now-stamp>.035)Debug.LogWarning($"JOIN spike slot={slot} stage={phase} ms={(now-stamp)*1000:F1}");
            stamp=now;
        }
        internal void Encounters(float dt,bool stagger=false)
        {
            if(!BattleLive||StrategicView&&StrategicView.MatchEnded)return;
            bool managed=Teams&&StrategicView.Managed;
            bool range=InRange;
            if(!range&&!Staging){AssessPursuit(dt);RememberTrack();}
            if(range&&managingPractice)
                foreach(var npc in attendants)if(npc&&!npc.Fallen)npc.ArmForMatch();
            for(int i=0;i<rivals.Length;i++){
                var enemy=rivals[i];
                if(enemy){
                    if(!enemy.Fallen){
                        nextRival[i]=0;
                        if(Teams&&(!managed||StrategicView.MatchLive))enemy.CheckAdvance(dt);
                    }
                    if(!range&&i<FieldStrength&&
                        (enemy.Health>0||!enemy.Fallen||(nextRival[i]+=dt)<practiceRagdollSeconds))continue;
                    enemy.gameObject.SetActive(false);Destroy(enemy.gameObject);
                    rivals[i]=null;nextRival[i]=managed?0:Teams?3.5f+Random.value*2:practiceRespawnSeconds+1.5f*i;
                }
                if(range||i>=FieldStrength||!Teams&&!Staging&&Swimming||(nextRival[i]-=dt)>0)continue;
                if(managed&&!StrategicView.CanDispatch(i))continue;
                if(stagger&&spawnFrame==Time.frameCount)continue;
                double stamp=Time.realtimeSinceStartupAsDouble;
                bool found=FindRival(i,out var site,out var origin);
                CheckJoinCost(i,ref stamp,"site");
                if(!found){nextRival[i]=1;continue;}
                spawnFrame=Time.frameCount;
                enemy=rivals[i]=Facilities.CreateAnimationDemo();
                var rules=SchoolRules.Current;
                var style=UnityEngine.Random.value<rules.newShare?rules.Draw(ValleyCharacterDemo.NextKitSeed(),rules.storiesThrough):null;
                enemy.MatchSlot=i;
                bool rabbit=managed?StrategicView.IsRabbit(i):Teams?StrategicView.HomeRabbit!=(i%2==1):i%2==1;
                if(Teams&&style!=null)style.rabbit=rabbit;
                enemy.name=(rabbit?"RABBIT":"BEAR")+" "+(i+1);
                enemy.BeginPatrol(site,rabbit,transform,practicePace,style);
                if(!Teams&&style!=null)enemy.name=(style.rabbit?"RABBIT":"BEAR")+" "+(i+1);
                enemy.ArmForMatch();
                enemy.exposure=ValleyExposure.Bind(this,enemy,true);
                CheckJoinCost(i,ref stamp,"actor");
                enemy.wallet=soldiers[i]??=new Wallet();
                int wave=managed?StrategicView.Rules.Formation(i):i/2;
                enemy.carriesBag=Teams&&wave%4==1;
                enemy.carriesAid=Teams&&wave%4==2;
                enemy.Dispatch(site,i);
                if(managed){
                    StrategicView.DeployMember(i+1,site);
                    if(StrategicView.ReviewMatch)StrategicView.CountFloorEntry(baseLabels[origin],site);
                }
                CheckJoinCost(i,ref stamp,"equipment");
                if(Teams&&!managed&&breachFlight[i]>0){
                    enemy.Breach(breachFlight[i]-1,i<6);
                    breachFlight[i]=0;
                }
                bool support=managed&&!baseLabels[origin].EndsWith(" HQ")&&
                    (AvailableCombat(baseLabels[origin])>0||AvailableCycles(baseLabels[origin])>0);
                if(managed&&StrategicView.DispatchAir(i+1,enemy,origin))nextRival[i]=0;
                else if(!Teams||support||baseLabels[origin].EndsWith(" HQ")&&(i<10||i>=18&&i<24||Vector3.Distance(site,StrategicView.MarkerFor(baseLabels[origin]))<45))AssignPatrol(enemy,origin,i);else {
                    enemy.originBase=origin;
                    if(baseLabels[origin].EndsWith(" HQ"))FieldTrace.Note(enemy,"relief",site);
                }
                // A newly issued vehicle leaves from its bay. Place the new
                // occupant at the zero-progress door pose before the first
                // rendered frame and before the first distance/LOS sample.
                if(managed&&(enemy.armor||enemy.patrolBike)){
                    enemy.PlaceAtDeparture();
                    var deployed=StrategicView.Member(enemy);
                    deployed.lastPosition=enemy.Position;
                    if(deployed.deployments==1)deployed.openingPosition=enemy.Position;
                }
                if(Teams&&rideTest){
                    int cars=0,bikes=0;
                    foreach(var unit in rivals){
                        if(!unit||unit.Fallen||unit.Health<=0||unit.Rabbit!=enemy.Rabbit)continue;
                        if(unit.armor&&(!unit.armor.Scout||unit.armor.places[0].actor==unit))cars++;
                        if(unit.patrolBike)bikes++;
                    }
                    enemy.ReportDeployment(i,cars,bikes,baseLabels[origin]);
                }
                CheckJoinCost(i,ref stamp,"transport");
                if(StrategicView&&StrategicView.RunningSession)StrategicView.OrderRaids();
                CheckJoinCost(i,ref stamp,"orders");
                nextRival[i]=0;
            }
        }

        // Slot pairs take comparable classes on each approach. Every original
        // field model still appears exactly once per full opening roster.
        // Draw once from the match seed and keep it fixed through respawns.
        static readonly int[] pairedFieldGuns={
            18,21, 24,23, 20,25, 22,28, 19,26, 27,29
        };
        int equipmentWing=-1;
        internal int OpeningWeapon(int slot){
            if(equipmentWing<0)equipmentWing=Random.Range(0,2);
            int pair=slot^equipmentWing;
            if(slot>=10&&slot<=21)return pairedFieldGuns[pair-10]-8;
            return pair;
        }
        void ClearRivals(){
            equipmentWing=-1;
            breachDeployed=0;
            System.Array.Clear(breachFlight,0,breachFlight.Length);
            trailCount=0;
            for(int i=0;i<rivals.Length;i++){
                if(rivals[i]){rivals[i].gameObject.SetActive(false);Destroy(rivals[i].gameObject);}
                rivals[i]=null;nextRival[i]=3+5*i;
            }
        }
    }

    internal sealed partial class ValleyCharacterDemo
    {
        internal enum MatchState { Search, Chase, Attack, Tag, Refill, Interrupted }
        internal MatchState State { get;private set; }
        internal int Throws {get;private set;}
        internal int Swaps {get;private set;}
        internal Transform MatchProp=>matchProp;
        Transform matchProp;
        // The three toy assemblies share this actor's wrist and lifetime.
        readonly Transform[] carriedToys=new Transform[3];
        internal Vector3? raidGoal;
        internal bool retake;
        bool engaged;
        internal ValleyPlayer.Wallet wallet;
        internal bool carriesBag,carriesAid;
        int item,remaining;
        Vector3 lastSeen;
        float memory,cooldown,alert,tagPhase,recoverProp;
        float searchClock;
        Vector3 wander;
        bool tagged;
        internal void ToyContact(Vector3 point,Vector3 direction,float score,Collider direct=null,int weapon=0){
            if(armor&&!armor.Scout&&armor.Hull>0)return;
            if(Health<=0)return;
            if(score<=0)return;
            // The blue book is a bonus armour zone on the cartoon costume.
            var local=body.InverseTransformPoint(point);
            bool book=look==null&&local.z>0&&local.y>.97f&&local.y<1.57f;
            float points=book?12:local.y<.97f?14:18;
            bool head=direct&&(Vector3.Distance(joints[5].position,point)<.215f||!Fallen&&local.y>1.58f);
            bool arm=direct&&(Vector3.Distance(point,joints[7].position)<.17f||Vector3.Distance(point,joints[13].position)<.17f||
                Mathf.Abs(local.x)>.185f&&local.y>.84f&&local.y<1.51f);
            float raw=Mathf.Min(head?38:points,score*(head?10:4.5f));
            if(look!=null)raw=Protect(HitSlot(point,direction,direct),raw,point);
            if(ValleyEquipment.IsSniper(weapon))raw=head?100:50;
            if(guide&&guide.sound)guide.sound.Reaction(point,this,raw);
            ReactToImpact(point,direction,raw/8);
            if(direct)Wound(point,direction.normalized,raw,!arm&&!head&&local.y<.87f,arm&&!head);
        }
        bool armed,arena;

        internal void ArmForMatch()
        {
            if(armed)return;
            armed=true;
            arena=guide.InRange;
            cooldown=guide.Teams?1.375f:Rabbit?1.6f:1.15f;
            EquipToy(Rabbit?1:2);
        }

        void EquipToy(int id)
        {
            if(patrolBike&&id==0)id=1;
            if(matchProp){
                matchProp.gameObject.SetActive(false);
                Swaps++;
            }
            item=id;remaining=4;
            toyResponse=default;
            if(carriedToys[id]){
                matchProp=carriedToys[id];
                matchProp.gameObject.SetActive(true);
                return;
            }
            var assets=guide.Equipment.Assets;
            var model=assets.Data.gears[id];
            var pose=model.Motion("hip");
            matchProp=carriedToys[id]=Node(joints[14],"Valley match toy");
            matchProp.localScale=Vector3.one*(id==1?.56f:.425f);
            for(int k=0;k<model.shell.Length;k++)
                pose.At(0,5+k).Apply(assets.NewPart(model.shell[k],matchProp,"Toy shell",true));
            var pack=Node(matchProp,"Toy pack");
            pose.At(0,2).Apply(pack);
            foreach(var part in model.magazine)
                new ValleyGearAssets.Pose(part.at).Apply(assets.NewPart(part.mesh,pack,"Toy colour",true));
            magazines[id]=pack;
            sockets[id]=pack.localPosition;
            var bounds=new Bounds();
            bool first=true;
            foreach(var r in pack.GetComponentsInChildren<Renderer>(true)){
                if(first)bounds=r.bounds;else bounds.Encapsulate(r.bounds);
                first=false;
            }
            holds[id]=first?Vector3.zero:pack.InverseTransformPoint(bounds.center);
        }

        // Match the player's local extraction axis on foot and while riding.
        // The blue tube drops, while the green cassette slides out to the side.
        static Vector3 PackTravel(int index)=>index==1?Vector3.left*.18f:Vector3.down*.218f;
        readonly Transform[] magazines=new Transform[3];
        readonly Vector3[] sockets=new Vector3[3],holds=new Vector3[3];
        static readonly Vector3 palmOffset=new(0,-.058f,.025f);
        internal ValleyBicycle patrolBike;
        ValleyBicycle intent;
        float dispatchClock,rideDelay,blockedRide,cycleExitRetry;
        int squadSlot,rosterOrder;
        internal void ReportDeployment(int slot,int cars,int bikes,string origin){
            var e=patrolEagle;
            string gun=e==null?"toy"+item:e.field!=0?ValleyEagle.FieldName(e.field):
                e.M30?"M30":e.M1897?"M1897":e.M1887?"M1887":e.Spas?"SPAS12":
                e.Uzi?"UZI":e.Mac?"Mac10":e.M9?"M9":e.Revolver?"Revolver":e.Glock?"Glock":"Eagle";
            string ride=armor?armor.Scout?"scout":(armor.Tracked?"track":"wheel")+armor.MainIndex:patrolBike?"bike":"foot";
            FieldTrace.Record($"DEPLOY t={Time.time:F2} team={(Rabbit?"R":"B")} slot={slot} role={squadSlot} origin={origin} pos={Position} ride={ride} cars={cars} bikes={bikes} gun={gun} flagCase={squadSlot%6==2} ordnance={(squadSlot%6<=2?squadSlot%6:-1)}");
        }
        float think,doorDelay,coverUntil,workingLatchUntil;
        Vector3 flank,coverPoint,aimPoint;
        Vector3 observedVelocity,previousContact;
        float observedAt=-10,personalSightAt=-10;
        bool lastContactRode;
        void ObserveContact(Vector3 position){
            float dt=Time.time-personalSightAt;
            // A report can point to a search area but cannot seed a velocity
            // estimate for a newly sighted unit. Lead only from direct samples.
            bool fresh=dt>.45f||observedAt!=personalSightAt;
            MeasureLead(position,fresh);
            if(fresh)observedVelocity=Vector3.zero;
            else if(dt>.0001f){
                var sample=Vector3.ProjectOnPlane(position-previousContact,Vector3.up)/dt;
                observedVelocity=Vector3.Lerp(observedVelocity,Vector3.ClampMagnitude(sample,12),1-Mathf.Exp(-6*dt));
            }
            previousContact=position;observedAt=personalSightAt=Time.time;
        }

        // The lead pursuer checks the sighting. Wing members search separate exits.
        Vector3 SearchOffset(Vector3 at,float range){
            if(memory<=0||squadSlot%3==0||range<3||Time.time-observedAt>4)return Vector3.zero;
            var line=observedVelocity.sqrMagnitude>1?observedVelocity.normalized:
                Vector3.ProjectOnPlane(lastSeen-at,Vector3.up).normalized;
            var side=Vector3.Cross(Vector3.up,line)*(squadSlot%3==1?1:-1);
            var lead=Vector3.ClampMagnitude(observedVelocity*.85f,6);
            for(int i=0;i<3;i++){
                var candidate=lastSeen+lead+side*(5-i*2);
                if(!GroundBelow(candidate+Vector3.up*2,4,out var h)||h.normal.y<.72f||
                    !guide.world.Map.Walkable(h.point)||guide.world.Map.RiverAbove(h.point+Vector3.up*.35f))continue;
                if(Passage(at,(h.point-at).normalized,Mathf.Min(2,DistanceXZ(h.point,at))))return h.point-lastSeen;
            }
            return Vector3.zero;
        }
        ValleyFixture tankTarget,coverDoor;
        readonly Collider[] localFixtures=new Collider[96];

        void Think(Vector3 at,bool visible,float distance){
            think=(memory>0?.23f:.38f)+.032f*(squadSlot%6);
            flank=Vector3.zero;tankTarget=null;
            if(arena||Swimming||patrolBike||distance>55)return;
            if(!visible){
                if(overwatch&&Time.time>postUntil)overwatch=false;
                flank=SearchOffset(at,DistanceXZ(at,lastSeen));
            }else ChoosePosition(at,distance);
            if(distance>30)return;
            MoveStage("flank");
            var eye=at+Vector3.up*.91f;
            if(visible&&distance<16&&remaining>0&&!overwatch){
                tankTarget=guide.Facilities.Opportunity(eye,EnemyCentre);
                if(tankTarget)aimPoint=tankTarget.GetComponentInChildren<Collider>().bounds.center;
            }
            if(!overwatch&&visible&&distance>5&&distance<26&&squadSlot%3!=0){
                bool duel=!oldFlankHeading&&opponent&&guide.Teams&&guide.StrategicView.Managed;
                var drive=FlankHeading(duel,lastSeen-at,duel?body.forward:Vector3.zero,duel?Vector3.zero:guide.transform.forward);
                var wing=Vector3.Cross(Vector3.up,drive)*(squadSlot%3==1?1:-1);
                // Two wings and a centre pursuer. Check the ground at each
                // destination and drop the offset if the side is obstructed.
                var goal=lastSeen+wing*Mathf.Clamp(distance*.39f,3.5f,8f)+drive*(squadSlot<3?2.8f:-2)
                    +Vector3.ClampMagnitude(observedVelocity*.58f,4);
                if(GroundBelow(goal+Vector3.up,2,out var floor)&&floor.normal.y>.7f&&
                    guide.world.Map.Walkable(floor.point)&&Passage(EnemyFeet,(goal-EnemyFeet).normalized,DistanceXZ(goal,EnemyFeet)))
                    flank=floor.point-EnemyFeet;
            }
            MoveStage("fixtures");
            int count=Physics.OverlapSphereNonAlloc(at+Vector3.up,2.3f,localFixtures,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                var door=localFixtures[i].GetComponentInParent<ValleyFixture>();
                if(door&&(door.kind is "carLock" or "carHandle" or "glass") &&door.transform.parent)
                    door=door.transform.parent.GetComponentInParent<ValleyFixture>();
                if(!door||door.Broken)continue;
                if(door.EntryClear&&!visible&&squadSlot%4==1&&!shield&&Time.time>doorDelay){
                    for(int k=0;k<count;k++){
                        var car=localFixtures[k].GetComponentInParent<ValleyFixture>();
                        if(car&&car.kind=="carBody"&&BoardPassenger(car,door)){doorDelay=Time.time+16;return;}
                    }
                }
                if(door.opened||doorDelay>Time.time)continue;
                if(door.kind!="door"&&door.kind!="carDoor")continue;
                var shape=localFixtures[i];
                Vector3 edge;
                if(shape is MeshCollider mesh&&!mesh.convex){
                    if(!shape.Raycast(new Ray(eye,shape.bounds.center-eye),out var impact,1.55f))continue;
                    edge=impact.point;
                }else edge=shape.ClosestPoint(eye);
                if((edge-eye).sqrMagnitude>1.55f*1.55f)continue;
                if(Physics.Linecast(eye,edge,out var block,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    &&!block.collider.transform.IsChildOf(door.transform))continue;
                if(door.kind=="door"){
                    if(!visible&&Vector3.Dot(edge-eye,lastSeen-at)>0&&door.Use()){doorDelay=Time.time+1;return;}
                    continue;
                }
                if(distance<4||squadSlot%2==0||coverUntil>Time.time)continue;
                // An open slider or a hinge behind the actor leaves the shooter exposed.
                if(Mathf.Abs(door.swing)<1||Vector3.Dot(door.transform.position-at,Vector3.ProjectOnPlane(EnemyFeet-at,Vector3.up).normalized)<-.2f)continue;
                if(!door.IsLocked){
                    foreach(var panel in door.GetComponentsInChildren<ValleyFixture>())
                        if(panel.kind=="carLock"&&panel.window&&!panel.window.Broken)panel.window.Break(panel.window.Contact);
                }
                if(door.IsLocked){
                    var latch=door.GetComponentInChildren<ValleyFixture>();
                    foreach(var part in door.GetComponentsInChildren<ValleyFixture>())
                        if(part.kind=="carLock"){latch=part;break;}
                    if(latch.kind!="carLock")continue;
                    if(latch.window&&!latch.window.Broken){
                        var pane=latch.window.GetComponentInChildren<Collider>();
                        var contact=pane?pane.bounds.center:latch.window.Contact;
                        if(Vector3.Distance(eye,contact)>1.8f)continue;
                        if(Physics.Linecast(eye,contact,out var occluder,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                            &&!occluder.transform.IsChildOf(door.transform))continue;
                        latch.window.ToyImpact(2,contact,body.forward);
                        doorDelay=Time.time+.45f;workingLatchUntil=Time.time+1.15f;return;
                    }
                    if(!latch.Use())continue;
                }
                // Stand outside the sill. The surface point on the closed panel can be inside the body once it opens.
                var outward=Vector3.ProjectOnPlane(at-edge,Vector3.up).normalized;
                var away=Vector3.ProjectOnPlane(edge-EnemyFeet,Vector3.up).normalized;
                var behind=edge+outward*.54f+Vector3.ProjectOnPlane(away,outward)*.62f;
                behind.y=at.y;
                if(!GroundBelow(behind+Vector3.up*.4f,1,out var ground)||ground.normal.y<.72f||!door.Use())continue;
                workingLatchUntil=exposedSince=checkPanel=0;coverPoint=ground.point;coverDoor=door;coverUntil=Time.time+3.4f;doorDelay=Time.time+9;return;
            }
        }
        float checkPanel,exposedSince;
        void FollowPanel(Vector3 at){
            if(!coverDoor.EntryClear||Time.time<checkPanel)return;
            checkPanel=Time.time+.42f;
            var target=EnemyCentre;
            if(coverDoor.Intercepts(at,target)){coverPoint=at;exposedSince=0;return;}
            if(exposedSince<=0)exposedSince=Time.time;
            else if(Time.time-exposedSince>1.3f){coverUntil=0;exposedSince=0;return;}
            var away=Vector3.ProjectOnPlane(at-target,Vector3.up).normalized;
            var across=Vector3.Cross(Vector3.up,away);
            float best=float.PositiveInfinity;
            // Sample both edges after the hinge finishes moving. Stay on dry, walkable ground.
            for(int k=-5;k<=5;k++)
            for(int j=0;j<=3;j++){
                var offset=across*(k*.16f)+away*(j*.23f);
                var p=at+offset;
                if(offset.sqrMagnitude>=best)continue;
                if(!GroundBelow(p+Vector3.up*.42f,.85f,out var h)||h.normal.y<.8f||guide.world.Map.RiverAbove(h.point))continue;
                p=h.point;
                if(!coverDoor.Intercepts(p,target))continue;
                // Prefer a little clearance inside the silhouette over grazing its outside edge.
                float cost=offset.sqrMagnitude;
                if(!coverDoor.Intercepts(p+across*.10f,target)||!coverDoor.Intercepts(p-across*.10f,target))cost+=1;
                if(cost>=best)continue;
                if(Physics.CheckCapsule(h.point+Vector3.up*.32f,h.point+Vector3.up*1.29f,.21f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                best=cost;coverPoint=h.point;
            }
        }
        internal ValleyFixture ActiveCover=>coverDoor;
        internal bool UsingCover=>coverDoor&&coverDoor.opened&&Time.time<coverUntil&&DistanceXZ(body.position,coverPoint)<.8f
            &&(coverDoor.kind!="carDoor"||coverDoor.EntryClear&&coverDoor.Intercepts(body.position,EnemyCentre));
        internal int mounts,dismounts,stairsUsed;
        internal void Dispatch(Vector3 site,int index){
            // Global slot parity encodes affiliation. Using it for jobs used
            // to assign all flag cases and all mine carriers to just one team.
            // Keep the global order for CPU staggering and the local ordinal
            // for tactical jobs (including cover, diving and melee selection).
            rosterOrder=index;
            squadSlot=!guide.Teams?index:guide.StrategicView.Managed?guide.StrategicView.Rules.Formation(index):index/2;
            if(guide.Teams&&guide.StrategicView.Managed&&squadSlot%6==1)
                foreach(var shot in ValleyThrown.Live)if(shot&&shot.Waiting&&shot.OwnedCharge(guide,this)){
                    signalAt=Time.time+1.2f;
                    if(BattleRules.Developer)Debug.Log($"MATCH REMOTE restored slot={MatchSlot}");
                    break;
                }
            think=.07f*squadSlot;
            // Small rosters used to end before the first marksman pair. Swap an
            // existing pair into that wave without duplicating it on larger teams.
            if(guide.Teams&&guide.StrategicView.Managed&&guide.StrategicView.Rules.npcs is >=5 and <=10&&
               guide.StrategicView.Rules.teams==2&&!guide.StrategicView.Rules.Individual){
                if(squadSlot==3)index+=12;
                else if(squadSlot==9)index-=12;
            }
            if(guide.Teams&&index<22)index=guide.OpeningWeapon(index);
            else if(guide.Teams&&index>=22){
                // The reserve infantry on each front carry corresponding
                // equipment. Avoid assigning both unarmed reserve slots to the
                // same side simply because they spawn at multiples of eight.
                index&=~1;
                if(index==24)index++;
                else if(index==34)index=35;
            }
            // Keep the original opening and marksman pairs. Mirror the
            // additional equipment types across the reserve waves.
            int reserveModel=guide.Teams?index switch{
                22=>ValleyEagle.FN2000,25=>ValleyEagle.MP7,
                26=>ValleyEagle.SCAR,28=>ValleyEagle.TEC9,
                30=>ValleyEagle.G11,35=>ValleyEagle.FFAR,36=>ValleyEagle.Model700,_=>0}:0;
            if(!arena&&(index%4==1||index%4==3||index%8==4||index%8==2||index%8==6||index==0||index==8||index==16)&&patrolEagle==null){
                patrolEagle=reserveModel!=0?new ValleyEagle(guide,transform,true,model:reserveModel):
                    index>=10&&index<=21?new ValleyEagle(guide,transform,true,model:index+8):new ValleyEagle(guide,transform,true,index%4==3&&index!=7,index%8==4,index%8==2,index%8==6,index==0,index==8,index==9,index==5,index==7);
                remaining=patrolEagle.Capacity;
            }
            memory=0;lastSeen=site;dispatchClock=0;
        }
        internal readonly ValleyCombatBoundary HQWarning=new();
        internal void CheckHQ(ValleyStrategicView map,float dt){
            if(!HQWarning.Step(dt,map.InBoardingZone(this)||(!map.HasFallenOverboard(this)&&!map.Restricted(Position,Opposition)),Health>0))return;
            healthExact=0;
            passengerCar=null;entryDoor=null;
            if(!Fallen)Fall(Position+Vector3.up,Vector3.down);
        }
        internal int originBase=-1;
        internal void PlaceAtDeparture(){
            if(!armor)return; // StartCycling already starts at the checked pad.
            if(armor.Scout){
                var seat=armor.FindSeat(this);
                if(seat!=null)body.SetPositionAndRotation(armor.PositionInCar(seat),armor.RotationInCar(seat));
            }else body.SetPositionAndRotation(armor.Rider,armor.Facing);
            checkPoint=body.position;
        }
        internal void StartCycling(ValleyBicycle bike,Vector3 at){
            body.SetPositionAndRotation(at,Quaternion.LookRotation(bike.Forward));
            BeginRide(bike);
            bike.HoldForBoarding();
        }
        readonly System.Collections.Generic.List<Collider> rideColliders=new(16);
        void IgnoreCycleContact(ValleyBicycle bike,bool ignore){
            if(!patrolCollider)return;
            bike.GetComponentsInChildren(false,rideColliders);
            foreach(var c in rideColliders)if(c&&c.enabled)Physics.IgnoreCollision(patrolCollider,c,ignore);
            rideColliders.Clear();
        }
        void ReleaseBike(BikeBalance reason=BikeBalance.Free){
            cycleLean=default;
            EndPass();mountedAim=false;drawRide=0;
            DropTow();
            if(intent&&intent.Claim==this)intent.Claim=null;
            intent=null;
            if(!patrolBike)return;
            if(guide&&guide.Teams&&guide.StrategicView&&!patrolBike.Dismounting)
                guide.StrategicView.RideExit(this,false,false,true,reason);
            dispatchSite=null;
            var bike=patrolBike;patrolBike=null;
            RestoreCycleGear();
            bike.SetPilot(null);
            IgnoreCycleContact(bike,false);
            rideDelay=6;dismounts++;
            if(matchProp)matchProp.gameObject.SetActive(true);
        }
        ValleyBicycle parked;
        // Let an owner recover a cycle before another NPC takes it. A trapped
        // bicycle must not pull the same soldier back to the same spot forever.
        bool DelayedPickup(ValleyBicycle bike){
            return parked==bike&&Time.time<parkUntil&&(parkAt-bike.transform.position).sqrMagnitude<2.25f;
        }
        float parkUntil;
        Vector3 parkAt;
        bool exitObstructed;
        // Keep an intact bicycle available for a later attempt. Do not
        // board an occupied bike, replace the owner or issue a second one.
        void DelayRecovery(ValleyBicycle cycle){
            if(cycle&&!Swimming&&!cycle.NeedsService&&cycle.AvailableTo(this)&&
                (!cycle.Owner||cycle.Owner==this)){
                cycle.Register(this);
                parked=cycle;parkAt=cycle.transform.position;
                parkUntil=Time.time+(repeatedLifts>=2?35:9);
            }
            rideDelay=Mathf.Max(rideDelay,3);
            BeginRegrip();blockedRide=0;
        }
        void ParkCycle(ValleyBicycle bike){
            ReleaseBike();
            if(!Swimming&&bike.CanRide&&!bike.NeedsService){
                bike.Register(this);
                parked=bike;parkAt=bike.transform.position;
                parkUntil=Time.time+(exitObstructed?35:6);
                if(exitObstructed)FieldTrace.Note(this,"cycleWaitRoute");
            }
            BeginRegrip();blockedRide=0;
        }
        bool CycleMove(float dt,Vector3 at,Vector3 delta,bool visible,out Vector3 speed){
            speed=Vector3.zero;
            if(!patrolBike&&guide.Teams&&!guide.StrategicView.CanMount(this)){
                if(intent)ReleaseBike();return false;
            }
            rideDelay-=dt;
            if(patrolBike){
                var bike=patrolBike;
                var forward=Vector3.ProjectOnPlane(bike.Forward,Vector3.up).normalized;
                float gap=delta.magnitude;
                if(bike.Dismounting){
                    bike.Input(0,0,true,true,false,false);
                    if(bike.DismountAge>=ValleyCycleReference.DismountDuration){
                        body.position=landingPoint;
                        ParkCycle(bike);
                    }
                    return true;
                }
                if(!bike.Ready){bike.Input(0,0,!bike.Rolling,!bike.Rolling,false,false);return true;}
                // Give the soft brake enough uninterrupted time to step backwards.
                // Always stop before retrying a landing beside the bicycle.
                // Use the same physics step as RecoverCycle. The displayed
                // frame can still be interpolating from the preceding lean.
                bool level=(bike.Body.rotation*Vector3.up).y>=.55f;
                bool safeRide=bike.CanRide&&!bike.NeedsService&&level&&!Swimming;
                if(cycleExitRetry>0){
                    if(safeRide&&(Time.time<cycleExitRetry||bike.Rolling&&Time.time<cycleExitRetry+1)){
                        if(Time.time<backUntil)RideLane(dt,bike,forward,delta,visible);
                        else bike.Input(0,0,true,true,false,false);
                        return true;
                    }
                    cycleExitRetry=backUntil=0;blockedRide=0;laneAge=0;
                    FieldTrace.Note(this,"cycleExitRetry");
                }
                blockedRide=bike.Body.linearVelocity.sqrMagnitude<.35f?blockedRide+dt:0;
                // A safe lane change needs a full reverse step, steering and
                // push-off. Reserve a little longer if the first arc was blind.
                bool arrival=guide.Teams&&guide.StrategicView.Managed?
                    RideDestination(visible,gap,delta.y):
                    (visible&&gap<(mountedAim?6:10))||gap<6||Mathf.Abs(delta.y)>3&&gap<18;
                bool noExit=safeRide&&guide.Teams&&guide.StrategicView.Managed&&
                    ExitArc(forward,arrival,visible||Time.time<rideContactUntil,ref delta);
                bool leave=!safeRide||arrival||noExit||(blockedRide>6.4f&&Time.time>=backUntil);
                if(leave){
                    // Reaching an objective is not a collision. Ease into the
                    // stop before stepping off. Actual crashes and water
                    // ejections are still handled by the bicycle simulation.
                    float planarSq=Vector3.ProjectOnPlane(bike.Body.linearVelocity,Vector3.up).sqrMagnitude;
                    bool hard=!safeRide||bike.Speed<1.2f||planarSq>4*Mathf.Max(0,gap-1.2f);
                    bike.Input(0,0,true,hard,false,false);
                    if(safeRide?planarSq>.49f:bike.Rolling&&bike.CanRide&&level)return true;
                    for(int k=0;k<2;k++){
                        var dir=k==0?bike.Right:-bike.Right;
                        if(!GroundBelow(bike.transform.position+dir*.96f+Vector3.up,2,out var h)||
                            Physics.CheckCapsule(h.point+Vector3.up*.4f,h.point+Vector3.up*1.72f,.28f,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                        landingPoint=h.point;
                        exitObstructed=safeRide&&!arrival;
                        if(guide.Teams&&guide.StrategicView)guide.StrategicView.RideExit(this,safeRide,arrival,false);
                        FieldTrace.Note(this,!safeRide?"cycleSafety":exitObstructed?"cycleStalled":visible?"cycleContact":gap<6?"cycleArrived":"cycleElevation");
                        bike.BeginDismount(k==0?-1:1);
                        FieldTrace.Note(this,"cycleExitClear");return true;
                    }
                    if(safeRide){
                        // A previous short push must not veto a fresh full-length probe.
                        StartBackCheck(bike,forward);
                        backUntil=Time.time+1.7f;
                        bool canBack=CanBackStep(bike,forward,!arrival&&blockedRide>6.4f);
                        if(canBack){
                            backCooldown=Time.time+3;
                            backTurn=backTurn==0?(squadSlot%2==0?.7f:-.7f):-backTurn;
                        }else backUntil=0;
                        cycleExitRetry=Time.time+(canBack?2.15f:.65f);
                        FieldTrace.Note(this,canBack?"cycleExitReverse":"cycleExitBlocked");
                    }
                    return true;
                }
                var line=visible&&guide.Teams&&guide.StrategicView.Managed?RideApproach(forward,delta):delta;
                RideLane(dt,bike,forward,line,visible);
                return true;
            }
            if(parked&&!parked.CanRide)parked=null;
            bool collect=parked&&!visible&&guide.Teams&&guide.StrategicView.Managed&&
                (parked.transform.position-at).sqrMagnitude<15*15&&parked.Owner==this;
            if(intent&&(!intent.AvailableTo(this)||intent.Claim!=this||delta.magnitude<(collect&&intent==parked?10:16)||Swimming))ReleaseBike();
            if(!intent&&!shield&&!overwatch&&rideDelay<=0&&!Swimming&&delta.magnitude>(collect?16:24)){
                rideDelay=1;
                float best=14*14;
                if(parked){
                    // Return after a local search, but avoid crossing the map for a bike.
                    if(!PickupBlocked(parked,at)&&!DelayedPickup(parked)&&parked.AvailableTo(this)&&!parked.NeedsService&&
                       DistanceXZ(at,parked.transform.position)<65)intent=parked;
                }
                if(!intent&&delta.sqrMagnitude>24*24)foreach(var candidate in guide.fleet){
                    if(!candidate||PickupBlocked(candidate,at)||!candidate.AvailableTo(this)||candidate.NeedsService)continue;
                    float d=(candidate.transform.position-at).sqrMagnitude;
                    if(d>=best)continue;
                    if(candidate.Owner is ValleyCharacterDemo owner&&owner.DelayedPickup(candidate))continue;
                    best=d;intent=candidate;
                }
                if(intent){
                    intent.Claim=this;
                    rideDelay=intent==parked?12+DistanceXZ(at,intent.transform.position)*.7f:5;
                }
            }
            if(!intent)return false;
            var to=intent.transform.position-at;
            if(rideDelay<=0){ReleaseBike();rideDelay=3;return false;}
            if(intent==parked&&FloorMove(at,intent.transform.position,out speed))return true;
            if(to.magnitude>1.45f){
                var target=intent.transform.position;
                if(intent.Rolling){
                    var v=Vector3.ProjectOnPlane(intent.Body.linearVelocity,Vector3.up);
                    float seconds=Mathf.Clamp(-Vector3.Dot(to,v)/Mathf.Max(.01f,v.sqrMagnitude),0,.75f);
                    target+=v*seconds;
                    if(seconds==0&&v.sqrMagnitude>16&&to.sqrMagnitude>16){
                        ReleaseBike();rideDelay=1;return false;
                    }
                }
                speed=Route(at,target,dt)*3.4f;return true;
            }
            if(Physics.Linecast(at+Vector3.up*1.24f,intent.transform.position+Vector3.up*1.24f,out var wall)
                &&!wall.collider.GetComponentInParent<ValleyBicycle>()){ReleaseBike();return false;}
            if(intent.transform.up.y<.76f){RecoverCycle(dt,at);return true;}
            BeginRide(intent);
            return true;
        }
        float sirenTimer;
        bool pressing;
        internal bool PatrolSiren(float dt,ValleyBicycle bike){
            if((sirenTimer-=dt)<=0){
                if(pressing){
                    pressing=false;
                    sirenTimer=UnityEngine.Random.Range(1.2f,5.2f);
                }else if(!bike.SirenPlaying){
                    pressing=true;
                    sirenTimer=UnityEngine.Random.value<.5f?UnityEngine.Random.Range(.16f,.48f):UnityEngine.Random.Range(2.1f,6.4f);
                }
            }
            return pressing;
        }
        void BeginRide(ValleyBicycle bike){
            if(!bike.AvailableTo(this))return;
            pressing=false;sirenTimer=UnityEngine.Random.Range(.4f,3.6f);
            boardingRotation=body.rotation;
            var boardingStart=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            patrolBike=bike;
            StartVanguard();
            PrepareCycleGear();
            var handReady=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            intent=null;patrolBike.SetPilot(this);
            var seatReady=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            mounts++;blockedRide=cycleExitRetry=backUntil=backCooldown=0;
            exitObstructed=false;laneAge=laneClear=laneLimit=laneAngle=backProbe=routeDue=0;
            laneCursor=0;lastLaneRequest=-3;path.Clear();remainingNodes=0;retry=0;
            IgnoreCycleContact(patrolBike,true);
            patrolVelocity=Vector3.zero;
            if(MeasurePatrol)FieldTrace.Record($"PATROL BOARD {name} frame={Time.frameCount} gear={(handReady-boardingStart)*1000:F2} pilot={(seatReady-handReady)*1000:F2} filters={(Time.realtimeSinceStartupAsDouble-seatReady)*1000:F2}");
        }
        Quaternion boardingRotation;
        Vector3 landingPoint;
        void RidePose(){
            matchProp.gameObject.SetActive(false);
            var b=patrolBike;
            var pose=ValleyCycleReference.Evaluate(b);
            float enter=Mathf.SmoothStep(0,1,b.MountAge/ValleyCycleReference.MountDuration);
            float exit=b.Dismounting?Mathf.SmoothStep(0,1,b.DismountAge/ValleyCycleReference.DismountDuration):0;
            var origin=Vector3.Lerp(b.At(b.MountOrigin),b.transform.position,enter);
            var rot=Quaternion.Slerp(boardingRotation,Quaternion.LookRotation(b.Forward,b.transform.up),Mathf.Clamp01(enter*2));
            body.SetPositionAndRotation(Vector3.Lerp(origin,landingPoint,exit),rot);
            var hips=joints[1];
            float settle=Mathf.SmoothStep(0,1,(exit-.53f)/.47f);
            float blend=Mathf.SmoothStep(0,1,enter*3)*(1-settle);
            hips.position=Vector3.Lerp(hips.position,b.At(pose.Hip),blend);
            var barsTurn=ValleyBicycle.Fit168?Quaternion.AngleAxis(b.Steer,b.transform.up):Quaternion.identity;
            Quaternion HandTurn(int k)=>barsTurn*body.rotation*Quaternion.Euler(-67,0,0)*
                (k==0?Quaternion.identity:Quaternion.Euler(0,-9*b.SirenPressure,14*b.SirenPressure));
            // The palm offset belongs to the scaled hand, not the bicycle.
            Vector3 Handle(int k)=>(ValleyBicycle.Fit168?b.RiderGrip(k==0?1:-1):b.Steered(new Vector3(k==0?.245f:-.245f,.97f,.304f)))
                -HandTurn(k)*Vector3.Scale(joints[k==0?8:14].lossyScale,palmOffset);
            var leftGoal=Handle(0);var rightGoal=Handle(1);
            var footL=joints[11].rotation;var footR=joints[17].rotation;
            float ride=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.63f,.98f,enter))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.40f,exit)));
            float pitch=(Mathf.Clamp(pose.Lean*Mathf.Rad2Deg,0,52)+6)*blend;
            var up=body.up;var rightAxis=body.right;
            var turnBar=Quaternion.identity;
            if(ride>0){
                // Intersect the shoulder's sagittal arc around the saddle
                // with each arm's reach sphere. Never translate the spine
                // independently of the pelvis to make up a shortfall.
                var bars=Vector3.ProjectOnPlane(rightGoal-leftGoal,up);
                float yaw=Mathf.Clamp(Vector3.SignedAngle(rightAxis,bars,up),-35,35)*ride;
                turnBar=Quaternion.AngleAxis(yaw,up);
                float size=Mathf.InverseLerp(.60f,1,b.transform.lossyScale.y);
                hips.position+=body.forward*(.035f*size*ride);
                float Bend(int shoulder,Vector3 goal){
                    var a=joints[shoulder].position;
                    float reach=Vector3.Distance(a,joints[shoulder+1].position)+
                        Vector3.Distance(joints[shoulder+1].position,joints[shoulder+2].position)-.004f;
                    var radius=joints[3].position-hips.position;
                    var to=goal-hips.position-turnBar*(a-joints[3].position);
                    float sq=(radius-to).sqrMagnitude;
                    var r=Vector3.ProjectOnPlane(radius,rightAxis);
                    var t=Vector3.ProjectOnPlane(to,rightAxis);
                    float denom=2*r.magnitude*t.magnitude;
                    if(denom<1e-6f)return 0;
                    float c=(sq+2*Vector3.Dot(r,t)-reach*reach)/denom;
                    return Vector3.SignedAngle(r,t,rightAxis)-Mathf.Acos(Mathf.Clamp(c,-1,1))*Mathf.Rad2Deg;
                }
                float required=Mathf.Max(Bend(6,leftGoal),Bend(12,rightGoal));
                pitch=Mathf.Lerp(pitch,Mathf.Clamp(required,pitch,62),ride);
            }
            hips.rotation=Quaternion.AngleAxis(pitch,rightAxis)*hips.rotation;
            if(ValleyBicycle.Fit168){
                // Spread steering and cadence across the lumbar/trunk chain;
                // rotate around the original pivots, never stretch the spine.
                var neck=joints[4].rotation;
                var roll=Quaternion.AngleAxis(-pose.Roll*Mathf.Rad2Deg*ride,body.forward);
                var twist=roll*turnBar;
                var lumbar=Quaternion.Slerp(Quaternion.identity,twist,.34f);
                joints[2].rotation=lumbar*joints[2].rotation;
                joints[3].rotation=twist*Quaternion.Inverse(lumbar)*joints[3].rotation;
                joints[4].rotation=Quaternion.Slerp(Quaternion.identity,twist,.14f)*neck;
            }else{
                joints[3].rotation=turnBar*joints[3].rotation;
                joints[4].rotation=Quaternion.Inverse(turnBar)*joints[4].rotation;
            }
            joints[4].rotation=Quaternion.AngleAxis(-.82f*pitch,rightAxis)*joints[4].rotation;
            if(ride>0){
                // Shift the whole rider a few centimetres along the saddle
                // for the outside grip on a sharp turn. Preserve bone lengths.
                var left=ReachError(6,leftGoal);var right=ReachError(12,rightGoal);
                var adjustment=left.sqrMagnitude>right.sqrMagnitude?left:right;
                hips.position-=Vector3.ClampMagnitude(adjustment,.043f)*ride;
            }
            for(int k=0;k<2;k++){
                float side=k==0?1:-1;
                int leg=k==0?9:15,arm=leg-3;
                var foot=joints[leg+2];
                var rest=k==0?footL:footR;
                float tilt=(k==0?pose.LeftPitch:pose.RightPitch)*(ValleyBicycle.Fit168?-Mathf.Rad2Deg:1);
                var soleUp=ValleyBicycle.Fit168?Quaternion.AngleAxis(tilt,body.right)*body.up:body.up;
                var ankle=b.At(k==0?pose.Left:pose.Right)+soleUp*(.086f*ActorScale);
                ReachMatch(leg,Vector3.Lerp(foot.position,ankle,blend),body.forward-side*body.right*.35f);
                foot.rotation=Quaternion.AngleAxis(tilt*blend,body.right)*rest;
                float hold=b.Ready&&!b.Dismounting?1:k==0?pose.LeftGrip:pose.RightGrip;
                var turn=HandTurn(k);
                var wrist=joints[arm+2];
                var goal=Vector3.Lerp(b.At(k==0?pose.LeftWrist:pose.RightWrist),k==0?leftGoal:rightGoal,hold);
                var handRotation=Quaternion.Slerp(wrist.rotation,turn,blend);
                ReachMatch(arm,Vector3.Lerp(wrist.position,goal,blend),-body.up-side*body.right);
                wrist.rotation=handRotation;
            }
        }
        Vector3 hurdleFrom,hurdleTo;
        float hurdleTime,hurdlePeak,hurdleRetry,hurdleSpan,hurdleSettle,hurdleApproach;
        float plantTime;
        // Ease through the takeoff and braking contacts without hovering
        // straight up at the ends of the arc.
        float HurdleForward(float t){
            float ease=Mathf.Lerp(t,Mathf.SmoothStep(0,1,t),.42f);
            return ease*(1-hurdleApproach*(1-ease));
        }
        internal int hops;
        // A short jump over a low obstacle, only with a clear arc and a stable landing.
        Vector3 HurdlePoint(float t){
            float forward=liftFraction>0?Mathf.SmoothStep(0,1,Mathf.InverseLerp(liftFraction,1,t)):HurdleForward(t);
            var point=Vector3.Lerp(hurdleFrom,hurdleTo,forward);
            point.y=Mathf.Lerp(hurdleFrom.y,hurdleTo.y,t)+4*t*(1-t)*hurdlePeak;
            return point;
        }
        Vector3 bankGoal,bridgeGoal,bridgeTarget;
        float bankRetry,bridgeRetry;
        Vector3 LeaveFlood(Vector3 at,float dt)
        {
            if((bankRetry-=dt)<=0){
                bankRetry=.75f;
                if(!FindBank(at,out bankGoal))bankGoal=at+Vector3.ProjectOnPlane(home-at,Vector3.up);
                path.Clear();remainingNodes=0;
            }
            var toward=Vector3.ProjectOnPlane(bankGoal-at,Vector3.up).normalized;
            foreach(float turn in EscapeAngles){
                var dir=Quaternion.Euler(0,turn,0)*toward;
                if(ClearStep(at,dir,.2f,out _))return dir*2.7f;
            }
            return Vector3.zero;
        }

        Vector3 DryGoal(Vector3 at,Vector3 goal,float dt)
        {
            if((bridgeRetry-=dt)<=0||DistanceXZ(goal,bridgeTarget)>5||DistanceXZ(at,bridgeGoal)<1){
                bridgeRetry=.48f;bridgeTarget=goal;
                bridgeGoal=guide.Facilities.RoadGoal(at,goal);
            }
            return bridgeGoal==bridgeTarget?goal:bridgeGoal;
        }

        bool TryHurdle(Vector3 at,Vector3 target,float dt){
            hurdleRetry-=dt;
            if(hurdleRetry>0||arena||Swimming||patrolBike||firstStep>=0)return false;
            var dir=Vector3.ProjectOnPlane(target-at,Vector3.up);
            if(dir.magnitude<2.1f)return false;
            dir.Normalize();
            hurdleRetry=.115f;
            bool gap=ValleyWeather.Storm&&GroundBelow(at+dir*.92f+Vector3.up*.42f,6,out var gapFloor)&&guide.world.Map.UnsafeBank(gapFloor.point);
            if(!Physics.SphereCast(at+Vector3.up*.47f,.19f,dir,out var block,1.65f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                if(!gap)return false;
            }else if(block.collider.GetComponentInParent<ValleyCharacterDemo>()||
               block.collider.GetComponentInParent<ValleyPlayer>()||RoadHurdle(block.collider,false))return false;
            bool obstacle=block.collider!=null;
            float scale=ActorScale;
            // A full-height wall is a routing problem. Sample the top of the
            // actual blocking collider and leave headroom for the actor.
            var crest=at;
            if(obstacle){
                float clearance=scale*1.72f;
                var start=block.point+dir*.055f;
                start.y=at.y+clearance;
                if(!block.collider.Raycast(new Ray(start,Vector3.down),out var high,clearance+.32f)){
                    start-=dir*.05f;
                    if(!block.collider.Raycast(new Ray(start,Vector3.down),out high,clearance+.32f))return false;
                }
                crest=high.point;
                if(crest.y>at.y+scale*1.48f)return false;
            }
            liftFraction=0;hurdleFrom=at;
            hurdleApproach=obstacle?.64f*(1-Mathf.InverseLerp(.04f,.61f,block.distance)):0;
            for(int attempt=0;attempt<3;attempt++){
                var tip=at+dir*((obstacle?block.distance:.78f)+1.04f+attempt*.32f);
                if(!GroundBelow(tip+Vector3.up*1.25f,2,out var floor)||floor.normal.y<.74f||
                    Mathf.Abs(floor.point.y-at.y)>.56f||!guide.world.Map.Walkable(floor.point)||
                    guide.world.Map.InRange(floor.point)||!ValleyPlayer.StableFooting(floor.point)||
                    RoadHurdle(floor.collider,true))continue;
                if(ValleyWeather.Storm&&(guide.world.Map.RiverAbove(floor.point-Vector3.up*.1f)||
                    !GroundBelow(floor.point+dir*.32f+Vector3.up*.35f,.58f,out var edge)||guide.world.Map.UnsafeBank(edge.point)))continue;
                hurdleTo=floor.point;
                float travel=Vector3.Dot(hurdleTo-at,dir);
                float drop=hurdleTo.y-at.y;
                float top=obstacle?crest.y-at.y:0;
                float fraction=obstacle?Mathf.Clamp(Vector3.Dot(crest-at,dir)/travel,.19f,.82f):.5f;
                float adjusted=Mathf.Lerp(fraction,.5f,.35f);
                float required=(top+.09f-adjusted*drop)/(4*adjusted*(1-adjusted));
                float maxRise=scale*1.61f;
                if(required>maxRise)continue;
                float coast=Mathf.Clamp(travel/4.6f,.40f,.68f);
                hurdlePeak=Mathf.Min(maxRise,Mathf.Max((coast*coast*1.22625f)+.12f*Mathf.Abs(drop),required)+.025f*attempt);
                hurdleSpan=Mathf.Clamp(Mathf.Sqrt(8*hurdlePeak/9.81f),.412f,.79f);
                bool clear=true;
                for(int j=1;j<=16;j++){
                    var pos=HurdlePoint(j/16f);
                    int count=Physics.OverlapCapsuleNonAlloc(pos+Vector3.up*(scale*.38f),pos+Vector3.up*(scale*1.79f),scale*.285f,localFixtures,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    if(count==localFixtures.Length)clear=false;
                    for(int k=0;k<count;k++)if(localFixtures[k]!=patrolCollider)clear=false;
                    if(!clear)break;
                }
                if(!clear||!BookFlight())continue;
                hurdleTime=.001f;hurdleSettle=plantTime=0;hops++;path.Clear();remainingNodes=0;retry=0;
                return true;
            }
            return false;
        }
        int firstStep=-1,stepDirection;
        // Traverse both ends of the landing. The next flight is directly above
        // the previous one, so a straight line to its foot goes under the steps.
        readonly Vector3[] landingTurns=new Vector3[4];
        int landingIndex,landingCount;
        internal int turnsPassed;
        void LinkFlights(ValleyPlayer.FieldRoute f,int last,Vector3 goal){
            var exit=f.Tread(last);
            var start=f.Tread(last-stepDirection*17);
            var along=Vector3.ProjectOnPlane(exit-start,Vector3.up).normalized;
            var inward=Vector3.Cross(Vector3.up,along);
            if((goal.y-exit.y)*stepDirection<1.35f)return;
            int next=f.Landing(last,stepDirection);
            if(next<0)return;
            var entry=f.Tread(next);
            if(DistanceXZ(entry,start)>.4f){
                // Return flights share a short landing beyond the top step.
                var heading=Vector3.ProjectOnPlane(f.Tread(next+stepDirection*17)-entry,Vector3.up).normalized;
                landingTurns[0]=exit+along*.66f;
                landingTurns[1]=entry-heading*.66f;
                landingIndex=0;landingCount=2;firstStep=next;stairsTimeout=Time.time+18;
                return;
            }
            float nearest=float.MaxValue;
            for(int i=0;i<f.Flights;i++){
                var other=f.Tread(i*18+(stepDirection>0?0:17));
                if(Mathf.Abs(other.y-exit.y)>.35f)continue;
                float gap=DistanceXZ(other,exit);
                if(gap<nearest&&gap>7){nearest=gap;if(Vector3.Dot(other-exit,inward)<0)inward=-inward;}
            }
            landingTurns[0]=exit+along*.76f;
            landingTurns[1]=landingTurns[0]+inward*1.95f;
            landingTurns[3]=f.Tread(next)-along*.76f;
            landingTurns[2]=landingTurns[3]+inward*1.95f;
            landingIndex=0;landingCount=4;firstStep=next;stairsTimeout=Time.time+18;
        }
        float stairsTimeout,nextFlightSearch;
        bool FloorMove(Vector3 at,Vector3 goal,out Vector3 speed){
            speed=Vector3.zero;
            if(Swimming||guide.field==null)return false;
            var f=guide.field;
            if(f.Flights==0||firstStep>=f.Flights*18){firstStep=-1;landingCount=0;return false;}
            if(firstStep<0&&Mathf.Abs(goal.y-at.y)>1.35f){
                if(Time.time<nextFlightSearch)return false;
                nextFlightSearch=Time.time+.20f+.037f*(squadSlot%5);
                float best=55;
                int sign=goal.y>at.y?1:-1;
                // Distant orders still require a descent from the top floor.
                bool leaving=sign<0&&guide.Teams&&guide.StrategicView.Managed&&
                    GroundBelow(at+Vector3.up*.28f,.69f,out var floor)&&
                    floor.collider.TryGetComponent<ValleySurface>(out var surface)&&
                    surface.bank is "indoorStone" or "indoorWood" or "outdoorWood";
                for(int j=0;j<f.Flights*18;j+=18){
                    int k=sign==1?j:j+17;
                    var entry=f.Tread(k);var exit=f.Tread(k+17*sign);
                    if(Mathf.Abs(entry.y-at.y)>.65f)continue;
                    float approach=DistanceXZ(entry,at),exitGap=DistanceXZ(exit,goal);
                    if(exitGap>24&&(!leaving||approach>24))continue;
                    float score=approach+(leaving?Mathf.Min(24,exitGap*.07f):exitGap);
                    if(score<best){
                        best=score;firstStep=k;stepDirection=sign;
                        stairsTimeout=Time.time+Mathf.Clamp(8+approach*.65f,14,32);
                    }
                }
            }
            if(firstStep<0)return false;
            if(Time.time>stairsTimeout){
                f.SawFlight(firstStep,0);
                firstStep=-1;landingCount=0;path.Clear();
                nextFlightSearch=Time.time+1.2f;
                if(RoomAssault){roomUntil=0;roomRest=Time.time+11;}
                return false;
            }
            if(landingIndex<landingCount){
                var corner=landingTurns[landingIndex];
                float gap=DistanceXZ(corner,at);
                // Stay clear of the banister until the final turn. If the outer wall
                // blocks the corner, take the short diagonal onto the tread only
                // when the capsule can travel there.
                var toStep=Vector3.ProjectOnPlane(f.Tread(firstStep)-at,Vector3.up);
                bool enter=stepDirection<0&&landingIndex==landingCount-1&&gap<.7f&&toStep.sqrMagnitude<1&&
                    Passage(at,toStep.normalized,toStep.magnitude);
                if(enter||gap<.45f){landingIndex++;turnsPassed++;patrolVelocity=Vector3.zero;return true;}
                speed=Vector3.ProjectOnPlane(corner-at,Vector3.up).normalized*Mathf.Clamp(gap*4,.5f,2);
                return true;
            }
            var target=f.Tread(firstStep);
            if(DistanceXZ(at,target)<.27f&&Mathf.Abs(at.y-target.y)<.32f){
                if(firstStep%18==(stepDirection>0?17:0)){
                    int last=firstStep;firstStep=-1;stairsUsed++;f.SawFlight(last,stepDirection);path.Clear();
                    LinkFlights(f,last,goal);
                    return firstStep>=0;
                }
                firstStep+=stepDirection;target=f.Tread(firstStep);
                stairsTimeout=Mathf.Max(stairsTimeout,Time.time+6);
            }
            float distance=DistanceXZ(at,target);
            speed=distance>1.3f?Route(at,target,Time.deltaTime)*2.75f:
                Vector3.ProjectOnPlane(target-at,Vector3.up).normalized*1.75f;
            return true;
        }
        RaycastHit[] sightHits=new RaycastHit[24];
        int FullSight(Vector3 from,Vector3 vector,int mask,out RaycastHit[] hits){
            float length=vector.magnitude;
            hits=sightHits;
            if(length<.0001f)return 0;
            var dir=vector/length;
            int count;
            while((count=Physics.RaycastNonAlloc(from,dir,hits,length,mask,QueryTriggerInteraction.Ignore))==hits.Length){
                if(hits.Length>=96){
                    hits=Physics.RaycastAll(from,dir,length,mask,QueryTriggerInteraction.Ignore);
                    return hits.Length;
                }
                hits=sightHits=new RaycastHit[2*hits.Length];
            }
            return count;
        }
        bool windowBetween;
        float exposedHeight;
        Vector3 VisibleTarget=>EnemyCentre+Vector3.up*exposedHeight;

        // Keep the fast single-hit path for open terrain. Only vision can
        // cross a pane. The projectile still has to strike and break it.
        bool SightLine(Vector3 origin,Vector3 target,out bool glass)
        {
            glass=false;
            if(!Physics.Linecast(origin,target,out var first,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                return true;
            if(IsPlayer(first.collider))return true;
            if(first.collider!=patrolCollider&&!IsPane(first.collider))return false;

            Vector3 ray=target-origin;
            int n=FullSight(origin,ray,Physics.DefaultRaycastLayers,out var hits);
            float obstacle=float.PositiveInfinity,playerDistance=ray.magnitude;
            for(int i=0;i<n;i++)
            {
                var hit=hits[i];
                if(hit.collider==patrolCollider)continue;
                if(IsPlayer(hit.collider))playerDistance=Mathf.Min(playerDistance,hit.distance);
                else if(IsPane(hit.collider))glass=true;
                else obstacle=Mathf.Min(obstacle,hit.distance);
            }
            return obstacle>playerDistance;
        }

        internal bool IsPlayer(Collider c)=>opponent?c.GetComponentInParent<ValleyCharacterDemo>()==opponent||
            opponent.armor&&c.GetComponentInParent<ValleyHouseArmor>()==opponent.armor||
            opponent.patrolBike&&c.GetComponentInParent<ValleyBicycle>()==opponent.patrolBike:
            c.GetComponentInParent<ValleyPlayer>()==guide||
            guide.Car&&c.GetComponentInParent<ValleyHouseArmor>()==guide.Car||
            guide.Bicycle&&c.GetComponentInParent<ValleyBicycle>()==guide.Bicycle;

        static bool IsPane(Collider c)
        {
            var pane=c.GetComponentInParent<ValleyFixture>();
            return pane&&pane.kind=="glass"&&!pane.Broken;
        }

        bool CanSee(Vector3 target)
        {
            var eye=SightOrigin(body.position);
            if(ValleyHouseArmor.Obscured(eye,target))return false;
            exposedHeight=0;
            if(SightLine(eye,target,out windowBetween)&&!CanopyBlocked(eye,target))return ConfirmContact();
            // A sill can conceal the waist but leave the chest in view.
            bool ridingTarget=opponent?opponent.patrolBike:guide.Bicycle;
            float rise=ridingTarget ? .24f : VisibleRise(target);
            if(rise<.005f)return false;
            var chest=target+Vector3.up*rise;
            if(!SightLine(eye,chest,out windowBetween)||CanopyBlocked(eye,chest))return false;
            exposedHeight=rise;
            return ConfirmContact();
        }

        static readonly int[] replanAngles={68,-68,110,-110,148,-148,180};
        Vector3 checkPoint;
        float idleMarch,escapeUntil;
        Vector3 escapeGoal;
        internal int ApproachAborts{get;private set;}
        internal string ApproachPhase=>Retracing?"backtrack":FloorActive?FloorPhase:firstStep>=0?"stairs":RoomAssault?"rooms":Swimming?"swim":
            State==MatchState.Refill?"refill":InTransit?"transfer":Time.time<workingLatchUntil?"latch":
            Time.time<escapeUntil?"sidestep":holdSector?"watch":"march";
        internal void CheckAdvance(float dt){
            if(airPassenger!=null)return;
            bool managed=guide.StrategicView.Managed;
            if(managed){WatchFoot(dt);if(Retracing)return;}
            float arrival=managed?Mathf.Max(.75f,taskRange):guide.StrategicView.ControlRadius*.775f;
            bool sweepRoom=managed&&RoomAssault&&!holdSector;
            if(!raidGoal.HasValue||armor||patrolBike||Swimming||State==MatchState.Attack||
                managed&&(firstStep>=0||Time.time-observedAt<3&&!TakingLane||State==MatchState.Refill||InTransit||Time.time<workingLatchUntil)||
                (sweepRoom?(Position-roomMarker).sqrMagnitude<2.25f:(Position-raidGoal.Value).sqrMagnitude<arrival*arrival)||
                DistanceXZ(Position,checkPoint)>2.4f){
                idleMarch=0;checkPoint=Position;return;
            }
            if((idleMarch+=dt)<(managed?(sweepRoom?8:4)+.09f*(rosterOrder%7):4))return;
            if(sweepRoom){
                // Give up a blocked approach, never an occupied flight of stairs.
                // Normal collision-checked routing resumes on the next tick.
                roomUntil=0;roomRest=Time.time+18+rosterOrder%5;ApproachAborts++;
                checkPoint=Position;idleMarch=0;path.Clear();lastPlan=-1;retry=stationary=0;
                return;
            }
            FieldTrace.Note(this,"replan");idleMarch=0;path.Clear();lastPlan=-1;retry=stationary=0;
            var direction=Vector3.ProjectOnPlane(raidGoal.Value-Position,Vector3.up).normalized;
            int side=UnityEngine.Random.value<.5f?1:-1;
            foreach(var angle in replanAngles){
                var d=Quaternion.Euler(0,side*angle,0)*direction;
                if(!Landing(Position,Position+d*.65f,out _))continue;
                if(managed&&(!ClearStep(Position,d,1.15f,out _)||!Landing(Position,Position+d*2.5f,out _)))continue;
                escapeGoal=Position+d*(managed?3.2f:6);escapeUntil=Time.time+2;break;
            }
        }

        static readonly float[] EscapeAngles={0,38,-38,75,-75,112,-112,150,-150,180};
        internal int GuardSlot {get;private set;}=-1;
        internal Vector3 GuardGoal {get;private set;}
        Vector3 watchDirection,barrierSize,barrierOffset;
        int circuit,placed;
        float nextPost,scanAt,holdUntil,carryUntil;
        ValleyFixture usingFixture,openedValve;
        bool restoreSwitch;

        internal void StandDown(){
            if(GuardSlot<0)return;
            GuardSlot=-1;
            FinishUse();
            if(shield&&carryUntil>0)DropShield();
            carryUntil=0;
            if(Time.time-observedAt>3)memory=0;
        }

        internal void AssignGuard(int slot,Vector3[] sites){
            raidGoal=null;retake=false;
            if(GuardSlot==slot)return;
            StandDown();
            GuardSlot=slot;circuit=slot%5;
            if(intent&&!patrolBike)ReleaseBike();
            ChoosePost(sites);
        }

        void ChoosePost(Vector3[] sites){
            var post=sites[circuit%5];
            GuardGoal=post;placed=0;
            watchDirection=Quaternion.Euler(0,72*circuit,0)*Vector3.forward;
            nextPost=Time.time+90;
            if(GuardSlot>=7)return;
            if(GuardSlot>=5&&IndoorPost(circuit))return;
            float best=float.NegativeInfinity;
            foreach(var p in guide.stations){
                float r=DistanceXZ(post,p);
                if(r>32||r<3)continue;
                float rank=(p.y-post.y)*(circuit%2==0?1:-1)-r*.08f;
                if(rank<=best)continue;
                best=rank;GuardGoal=p;
                watchDirection=Vector3.ProjectOnPlane(p-post,Vector3.up).normalized;
            }
        }

        bool IndoorPost(int index){
            var field=guide.field;
            if(field?.steps==null||field.steps.Length<54)return false;
            // Walk each stair flight from its foot to its upper landing and back.
            int flights=field.steps.Length/54;
            int phase=index%(flights*2);
            int flight=phase<flights?phase:2*flights-1-phase;
            var landing=field.Tread(18*flight+(phase<flights?17:0));
            GuardGoal=landing;
            float best=22;
            foreach(var f in guide.Facilities.WatchPoints){
                if(!f||f.Broken||!f.isActiveAndEnabled||f.GetComponentInParent<ValleyVehicleDamage>())continue;
                var offset=f.Contact-landing;
                if(offset.y<.25f||offset.y>2.4f)continue;
                var dir=Vector3.ProjectOnPlane(offset,Vector3.up);
                bool windowShift=(index/2)%2==0;
                float rank=dir.magnitude+((f.kind=="glass")==windowShift?0:10);
                if(rank>=best||dir.magnitude<1)continue;
                var point=landing+dir-dir.normalized*.95f;
                if(!GroundBelow(point+Vector3.up*.48f,.85f,out var floor)||floor.normal.y<.8f||
                   Physics.CheckCapsule(floor.point+Vector3.up*.35f,floor.point+Vector3.up*1.48f,.27f,
                       Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                best=rank;GuardGoal=floor.point;watchDirection=dir.normalized;
            }
            return true;
        }

        void FinishUse(){
            if(usingFixture){
                if(usingFixture.Igniting)usingFixture.Release();
                if(restoreSwitch&&(usingFixture.opened||usingFixture.enabledState))usingFixture.Use();
            }
            if(openedValve&&openedValve.enabledState)openedValve.Use();
            usingFixture=openedValve=null;restoreSwitch=false;
        }

        bool StartService(ValleyFixture f,Vector3 eye){
            if(f.kind=="burner"&&!f.enabledState){
                var valve=f.gasValve;
                if(!valve||f.Igniting||valve.GuardCooldown>Time.time)return false;
                if(!valve.enabledState){
                    if(Vector3.Distance(valve.Contact,eye)>2||!valve.Use())return false;
                    openedValve=valve;
                }
                valve.GuardCooldown=Time.time+12;
            }
            restoreSwitch=!f.opened&&!f.enabledState;
            if(!f.Use()){FinishUse();return false;}
            usingFixture=f;holdUntil=Time.time+(f.Igniting?3.5f:1.4f);
            f.GuardCooldown=Time.time+50;
            return true;
        }

        bool WorkAtPost(Vector3 at){
            if(usingFixture){
                if(Time.time<holdUntil)return true;
                FinishUse();
            }
            if(Time.time<scanAt)return false;
            scanAt=Time.time+.42f;
            var eye=at+Vector3.up*.85f;
            int count=Physics.OverlapSphereNonAlloc(eye,1.8f,localFixtures,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            ValleyFixture cargo=null;
            Bounds bounds=default;
            for(int i=0;i<count;i++){
                var c=localFixtures[i];
                var f=c.GetComponentInParent<ValleyFixture>();
                if(!f||f.Broken||f.IsCarried||f.GuardCooldown>Time.time||f.IsLocked)continue;
                var point=c is MeshCollider mesh&&!mesh.convex?c.bounds.ClosestPoint(eye):c.ClosestPoint(eye);
                if(Physics.Linecast(eye,point,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    &&hit.collider.GetComponentInParent<ValleyFixture>()!=f)continue;
                if(f.kind=="door"){
                    bool ahead=Vector3.Dot(point-eye,GuardGoal-at)>0;
                    if(ahead==f.opened||f.opened&&DistanceXZ(point,eye)<.95f)continue;
                    if(!f.Use())continue;
                    f.GuardCooldown=Time.time+1.6f;
                    usingFixture=f;holdUntil=Time.time+.52f;return true;
                }
                if(shield||firstStep>=0)continue;
                if(f.CanUse&&(f.kind is "valve" or "burner" or "light" or "faucet" or "fridge")){
                    if(StartService(f,eye))return true;
                    continue;
                }
                if(placed<3&&GuardSlot<7&&f.CanBarricade&&c.bounds.size.sqrMagnitude>bounds.size.sqrMagnitude&&
                   DistanceXZ(at,GuardGoal)<12&&Mathf.Abs(at.y-GuardGoal.y)<.8f){
                    cargo=f;bounds=c.bounds;
                }
            }
            if(cargo)CarryBarrier(cargo);
            return false;
        }

        void CarryBarrier(ValleyFixture cargo){
            shield=cargo;shield.Pickup();throwAt=Time.time+.65f;carryUntil=Time.time+15;
            barrierSize=cargo.CarryExtents;
            barrierOffset=cargo.CarryCentre;
        }

        void PlaceBarrier(Vector3 at){
            if(!shield||carryUntil<=0)return;
            if(Time.time>carryUntil){shield.GuardCooldown=Time.time+12;DropShield();carryUntil=0;return;}
            var right=Vector3.Cross(Vector3.up,watchDirection);
            float width=Mathf.Max(.25f,barrierSize.x,barrierSize.z);
            var spot=GuardGoal+watchDirection*(1+width)+right*((placed-1)*(2*width+.12f));
            if(DistanceXZ(at,spot)>2.6f||!GroundBelow(spot+Vector3.up*.45f,.8f,out var floor)||floor.normal.y<.85f)return;
            var centre=floor.point+Vector3.up*(barrierSize.y+.04f);
            if(Physics.CheckBox(centre,new Vector3(width,barrierSize.y,width),Quaternion.identity,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return;
            shield.transform.rotation=Quaternion.LookRotation(watchDirection);
            shield.SetDown(centre-shield.transform.TransformVector(barrierOffset));
            shield.GuardCooldown=Time.time+180;
            shield=null;placed++;carryUntil=0;BeginRegrip();
        }

        bool GuardMove(Vector3 at,float dt){
            if(!shield)carryUntil=0;
            if(shield&&carryUntil>0&&Time.time>carryUntil)PlaceBarrier(at);
            float gap=Vector3.Distance(at,GuardGoal);
            bool mobile=GuardSlot>=7;
            if(firstStep<0&&!usingFixture&&(Time.time>=nextPost||mobile&&gap<(patrolBike?10:2))){
                circuit+=(GuardSlot<5&&!mobile?5:1);
                ChoosePost(guide.StrategicView.guardSites);
                gap=Vector3.Distance(at,GuardGoal);
            }
            lastSeen=GuardGoal;memory=1;overwatch=false;flank=Vector3.zero;coverUntil=0;tankTarget=null;
            if(patrolBike||Swimming||InTransit)return false;
            if(!WorkAtPost(at)){
                if(firstStep>=0||gap>1.3f)return false;
                PlaceBarrier(at);
                if(GuardSlot>=5)nextPost=Mathf.Min(nextPost,Time.time+14);
            }
            var look=usingFixture?Vector3.ProjectOnPlane(usingFixture.Contact-at,Vector3.up):
                Quaternion.Euler(0,32*Mathf.Sin(Time.time*.75f+squadSlot),0)*watchDirection;
            if(look.sqrMagnitude>.001f)body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(look),dt*185);
            State=MatchState.Search;patrolVelocity=Vector3.zero;
            return true;
        }

        Vector3 MatchMove(float dt,Vector3 at)
        {
            if(reviewLanding.HasValue)return FlightDecision(at);
            aimShock=Mathf.MoveTowards(aimShock,0,dt*1.35f);
            if(disarmed>0){State=MatchState.Interrupted;return Vector3.zero;}
            if(guide.BattleLive&&!arena&&!FloorActive&&RecoverCycle(dt,at))return Vector3.zero;
            if(!guide.Staging&&guide.Rewinding&&guide.killer==this){
                if(patrolBike){patrolBike.Input(0,0,true,true,false,false);return Vector3.zero;}
                State=MatchState.Search;
                var walk=Route(at,home,dt);
                return DistanceXZ(at,home)>1?walk*1.6f:Vector3.zero;
            }
            if(!guide.BattleLive||guide.TalkingToRival||InExchange||arena!=guide.InRange){
                if(patrolBike)patrolBike.Input(0,0,true,true,false,false);
                tagged=false;tagPhase=0;State=MatchState.Interrupted;cooldown=Mathf.Max(.8f,cooldown);
                return Vector3.zero;
            }
            bool hasEnemy;
            MoveStage("acquire");
            using(new FieldTrace.Measurement("Foot.Acquire"))hasEnemy=Acquire(at);
            counter=ResponseToCar.None;
            MoveStage("sight");
            var delta=EnemyFeet-at;
            bool tracking=memory>0||overwatch;
            float sight=arena?(tracking?60:30):ScopedPatrol?SightLimit:(tracking?115:85);
            exposedHeight=0;windowBetween=false;
            bool visible=hasEnemy&&(!guide.Teams||guide.StrategicView.MayAttack(this))&&InField(delta)&&delta.sqrMagnitude<sight*sight&&
                (!patrolBike||Vector3.Dot(Vector3.ProjectOnPlane(patrolBike.Forward,Vector3.up),delta)>=0)&&CanSee(EnemyCentre);
            if(overwatch&&DistanceXZ(at,perch)<1.6f&&!visible){MoveStage("pane");ClearPane();}
            MoveStage("contact");
            if(shield&&(!shield.IsCarried||shield.Broken))shield=null;
            if(shield&&(Swimming||memory<=0))DropShield();
            if(shield&&visible&&shield.CanThrowFromGuard&&delta.magnitude<9&&Time.time>throwAt)ThrowShield();
            mountedAim=patrolBike&&patrolBike.Ready&&!patrolBike.Dismounting&&visible&&delta.magnitude>6&&
                Vector3.Dot(patrolBike.Forward,delta.normalized)>.36f&&Mathf.Abs(patrolBike.Steer)<21;
            if(patrolBike&&guide.Teams&&guide.StrategicView.Managed)SeePass(visible,delta);
            if(visible){
                if(!arena&&!engaged){engaged=true;cooldown=0;}
                ObserveContact(EnemyFeet);
                lastContactRode=!opponent&&guide.Bicycle;
                memory=7;lastSeen=EnemyFeet;
                if(!arena&&originBase>=0&&!VehicleOnly&&(reportIn-=dt)<=0){
                    reportIn=.65f;
                    foreach(var other in guide.rivals)
                        if(other&&other!=this&&(!guide.Teams||!guide.StrategicView.Enemies(this,other))&&!other.Fallen&&(other.Position-at).sqrMagnitude<55*55&&other.memory<6&&other.ReceiveReport()){
                            other.observedVelocity=observedVelocity;other.observedAt=observedAt;
                            other.previousContact=lastSeen;
                            other.lastSeen=lastSeen;other.memory=5;other.dispatchClock=5;
                        }
                }
            }
            else memory=Mathf.Max(0,memory-dt);
            if(!arena&&FloorActive&&StepFloor(at,visible,out var floorVelocity)){
                cooldown-=dt*guide.opponentTempo;
                State=MatchState.Chase;
                return floorVelocity;
            }
            if(scoutWalk&&ApproachScout(at,dt,visible,out var rideWalk))return rideWalk;
            if(RetraceStep(at,dt,visible,out var backtrack))return backtrack;
            if(LeaveBlockedLane(at,dt,visible&&delta.sqrMagnitude<2.25f,out var lane))return lane;
            VehicleDecision(visible,at);
            if(EngagingCar){tankTarget=null;coverUntil=0;}
            if(TakingLane)visible=false;
            bool pushObjective=visible&&!EngagingCar&&!arena&&guide.Teams&&(ReturningToOrder&&delta.sqrMagnitude>4||
                guide.StrategicView.StayOnTask(this,delta.sqrMagnitude));
            if(pushObjective)visible=false;
            bool guarding=!arena&&!visible&&GuardSlot>=0&&Time.time-observedAt>3;
            if(!guarding&&usingFixture)FinishUse();
            if(!guarding&&shield&&carryUntil>0&&!shield.CanThrowFromGuard){DropShield();carryUntil=0;}
            if(guarding&&GuardMove(at,dt))return Vector3.zero;
            bool raiding=!arena&&!visible&&(TakingLane||raidGoal.HasValue&&(pushObjective||ReturningToOrder||RoomAssault||retake||Time.time-observedAt>3));
            if(raiding){
                lastSeen=Time.time<escapeUntil?escapeGoal:TakingLane?counterGoal:RoomOrder(raidGoal.Value);memory=1;overwatch=!TakingLane&&guide.Teams&&guide.StrategicView.Managed&&Time.time>=escapeUntil&&directedScope&&Sharpshooter;flank=Vector3.zero;
                coverUntil=0;tankTarget=null;
            }
            if(!arena&&!visible&&memory<=0&&(dispatchClock-=dt)<=0){
                // Walk independent search routes until a local sighting is reported.
                var posts=guide.stations;
                if(posts.Count>0){
                    if((lastSeen-at).sqrMagnitude<9||searchAge>42||searchAge==0){
                        lastSeen=posts[UnityEngine.Random.Range(0,posts.Count)];
                        searchAge=0;
                    }
                    searchAge+=3;
                }else lastSeen=home;
                if(originBase>=0&&!patrolBike&&!guide.Allied(this))lastSeen=guide.FollowTrack(at,lastSeen);
                dispatchClock=3;memory=3.2f;
            }
            if(!arena&&!raiding&&!guarding&&!EngagingCar&&(think-=dt)<=0){
                MoveStage("cover");
                Think(at,visible,delta.magnitude);
            }
            MoveStage("stance");
            if(Time.time<workingLatchUntil&&!Swimming&&!patrolBike&&delta.magnitude>2){
                State=MatchState.Search;patrolVelocity=Vector3.zero;return Vector3.zero;
            }
            if(InTransit)return Vector3.zero;
            bool targetTank=(visible||!guide.Teams||!guide.StrategicView.Managed)&&tankTarget&&tankTarget.gameObject.activeInHierarchy&&remaining>0&&!Swimming;
            bool covering=coverDoor&&Time.time<coverUntil&&!Swimming;
            cooldown-=dt*guide.opponentTempo;
            if(memory<=0&&(searchClock-=dt)<=0){
                searchClock=UnityEngine.Random.Range(2.5f,5f);
                var offset=UnityEngine.Random.insideUnitCircle*5;
                wander=home+new Vector3(offset.x,0,offset.y);
            }
            var seek=Vector3.ProjectOnPlane((memory>0?lastSeen:wander)-at,Vector3.up);
            if(Swimming){
                tagged=false;tagPhase=0;cooldown=Mathf.Max(.65f,cooldown);
                State=memory>0?MatchState.Chase:MatchState.Search;
            }
            else if(!patrolBike&&(tagPhase>0||visible&&!VehicleOnly&&!windowBetween&&delta.magnitude<1.55f&&cooldown<=0)){
                if(tagPhase==0)strikeStyle=UnityEngine.Random.Range(0,squadSlot%3!=2?4:3);
                State=MatchState.Tag;
                tagPhase=Mathf.Min(1,tagPhase+dt*1.45f);
                if(squadSlot%3==2&&tagPhase>=.54f&&!tagged){
                    if(visible&&!windowBetween&&delta.magnitude<1.8f){
                        if(opponent){int hp=opponent.Health;opponent.ToyContact(EnemyCentre,delta.normalized,7,null);guide.NpcKill(this,opponent,hp);}
                        else if(strikeStyle==1)guide.RunOver(this,at,3.4f);
                        else guide.TakeToyHit(strikeStyle==0?14:22,this);
                    }
                    tagged=true;
                }
                if(tagPhase>=1){tagged=false;tagPhase=0;cooldown=1.4f;}
                return Vector3.zero;
            }
            if(!Swimming&&remaining==0){
                State=MatchState.Refill;
                if(!patrolBike&&(memory<=0||seek.magnitude<4.5f))return Vector3.zero;
            }
            else if(!Swimming)State=visible&&(arena?seek.magnitude<(Rabbit?5.5f:7.5f):
                seek.magnitude<4.5f||cooldown<=0||EngagingCar||HoldLongAim(delta))?MatchState.Attack:
                memory>0?MatchState.Chase:MatchState.Search;
            if(overwatch&&visible&&remaining>0&&DistanceXZ(at,perch)<1.6f&&Mathf.Abs(at.y-perch.y)<1.4f)State=MatchState.Attack;
            if(targetTank){State=MatchState.Attack;seek=Vector3.ProjectOnPlane(aimPoint-at,Vector3.up);}
            if(covering&&!targetTank){
                bool panel=coverDoor.kind=="carDoor"&&coverDoor.EntryClear;
                if(panel)FollowPanel(at);
                float gap=DistanceXZ(at,coverPoint);
                if(gap<(panel?.032f:.68f)){
                    patrolVelocity=Vector3.MoveTowards(patrolVelocity,Vector3.zero,dt*18);
                    if(seek.sqrMagnitude>.001f)body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(seek),dt*310);
                    if(State!=MatchState.Refill)State=visible?MatchState.Attack:MatchState.Search;
                    return Vector3.zero;
                }
                if(State!=MatchState.Refill)State=MatchState.Chase;
            }
            if((patrolBike||!targetTank&&!overwatch&&firstStep>=0)&&State==MatchState.Attack)State=MatchState.Chase;
            if(patrolCase&&patrolCase.Servicing&&visible&&!Swimming&&!patrolBike&&seek.sqrMagnitude>49)
                return Vector3.zero;
            if(!patrolBike&&RoomAssault&&visible&&!targetTank&&!covering&&cooldown>.25f&&delta.magnitude>5&&firstStep<0){
                var push=Vector3.ProjectOnPlane(delta,Vector3.up).normalized;
                if(ClearStep(at,push,.58f,out _))return push*1.46f;
            }
            if(State==MatchState.Attack){
                if(seek.sqrMagnitude>.001f)
                    body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(seek),dt*310);
                return Vector3.zero;
            }
            if(raiding&&!RoomAssault&&!patrolBike&&!Swimming&&firstStep<0&&
                (lastSeen-at).sqrMagnitude<(guide.StrategicView.Managed?(Time.time<escapeUntil||TakingLane?.16f:taskRange*taskRange):guide.StrategicView.ControlRadius*guide.StrategicView.ControlRadius*.60f)){
                if(guide.StrategicView.Managed)ScanObjective(dt);
                return Vector3.zero;
            }
            if(patrolBike)MoveStage("cycling");
            if(!arena&&!covering&&(!RoomAssault||patrolBike)&&(!guarding||patrolBike||GuardSlot>=7)&&firstStep<0&&CycleMove(dt,at,visible?delta:seek,visible,out var ride))return ride;
            MoveStage("floor");
            if(!arena&&!covering&&FloorMove(at,overwatch?perch:lastSeen,out var stair))return stair;
            if(seek.magnitude<.45f)return Vector3.zero;
            if(covering&&coverDoor.kind=="carDoor"&&coverDoor.EntryClear){
                var offset=Vector3.ProjectOnPlane(coverPoint-at,Vector3.up);
                if(offset.sqrMagnitude<1.6f&&ClearStep(at,offset.normalized,.06f,out _))
                    return Vector3.ClampMagnitude(offset*9,1.28f);
            }
            var goal=covering?coverPoint:overwatch?perch:memory>0?lastSeen+flank:wander;
            if(!arena&&!covering&&TryHurdle(at,goal,dt))return Vector3.zero;
            if(ValleyWeather.Storm&&!arena&&!covering&&!RoomAssault&&firstStep<0)goal=DryGoal(at,goal,dt);
            // Waypoints describe the next bend. Use the remaining chase distance for pace.
            float range=arena?seek.magnitude:Mathf.Max(seek.magnitude,delta.magnitude);
            float pursuit=arena?Mathf.Lerp(3.25f,4.65f,Mathf.InverseLerp(14,19,range+Mathf.Min(4,stale*2))):
                Mathf.Lerp(3.25f,4.95f,Mathf.InverseLerp(6,17,range));
            MoveStage("route");
            var heading=covering?Vector3.ProjectOnPlane(goal-at,Vector3.up).normalized:Route(at,goal,dt);
            MoveStage("avoid");
            if(!arena){
                Vector3 separation=Vector3.zero;
                foreach(var mate in guide.rivals){
                    if(!mate||mate==this||mate.Fallen)continue;
                    var away=at-mate.Position;
                    if(Mathf.Abs(away.y)>1.25f)continue;
                    away.y=0;
                    float gap2=away.sqrMagnitude;
                    if(gap2>=1.15f*1.15f||gap2<1e-10f)continue;
                    separation+=away*(1.15f/Mathf.Sqrt(gap2)-1);
                }
                if(separation.sqrMagnitude>.001f)heading=(heading+separation*1.85f).normalized;
            }
            foreach(float angle in stationary>.18f?EscapeAngles:AvoidanceAngles){
                var direction=Quaternion.AngleAxis(angle,Vector3.up)*heading;
                float lookahead=stationary>.18f?.31f:.65f;
                // Landing samples the whole slope. A single end-point test rejects
                // a continuous downhill grade as if it were a vertical drop.
                if(!Landing(at,at+direction*lookahead,out _))continue;
                // A long sweep along a rising bank can clear a low rock that
                // still blocks this frame's horizontal body and foot probes.
                if(!arena&&(!ClearStep(at,direction,.06f,out _)||!Passage(at,direction,.095f)))continue;
                return direction*(Swimming?2.48f:State==MatchState.Refill?1.45f:memory>0?pursuit:1.28f)*paceScale*(1-.7f*flinch);
            }
            return Vector3.zero;
        }

        bool brakeLeft,wasBraking;
        float stridePressure;
        internal double SpawnMs;
        internal ValleyFlagCase patrolCase;
        internal Transform ChestFrame=>joints[3];
        void CasePose(float dt, Vector3 target,bool counterShot=false)
        {
            matchProp.gameObject.SetActive(false);
            var shoulder=joints[12].position+body.right*.04f;
            var aimAt=counterShot&&caseSolution?caseFocus:target;
            var facing=Quaternion.LookRotation(Vector3.RotateTowards(body.forward,(aimAt-shoulder).normalized,1.12f,0),body.up);
            bool fire=State==MatchState.Attack&&cooldown<=0&&flinch<.45f&&dt>0&&
                (target-shoulder).sqrMagnitude>49&&Vector3.Dot(body.forward,(target-shoulder).normalized)>.72f&&
                BoreClear(shoulder,shoulder+facing*Vector3.forward*.72f);
            int shots=patrolCase.Shots;
            carrySpace.Step(guide,body,shoulder,shoulder+body.forward*.62f,dt,true);
            shoulder+=body.up*(carrySpace.water*.09f)-body.forward*(carrySpace.wall*.075f);
            facing=Quaternion.AngleAxis(carrySpace.wall*50-carrySpace.water*18,body.right)*facing;
            if(counterShot)AimLauncher(dt,shoulder,facing,target,fire&&carrySpace.wall<.12f);
            else patrolCase.PatrolStep(dt,shoulder,facing,target,fire&&carrySpace.wall<.12f&&ReadyToShoot(shoulder,target));
            PoseCheck("case-motion");
            if(patrolCase.Shots!=shots){if(counterShot&&ledger!=null)ledger.cases++;guide.StrategicView?.Shot(this);FieldTrace.Note(this,"shot");Throws++;cooldown=4.4f;}
            var left=patrolCase.Left;
            var right=patrolCase.Right;
            // MatchPose drives wrist joints, while the case provides palm contacts.
            var rightTurn=right.Rotation*Quaternion.Euler(-77,0,0);
            var leftTurn=left.Rotation*Quaternion.Euler(-74,0,0);
            var palm=new Vector3(0,-.063f,.018f);
            if(patrolCase.Servicing){
                var l=left.Point-joints[6].position;
                var r=right.Point-joints[12].position;
                leftTurn=Quaternion.FromToRotation(leftTurn*palm,l)*leftTurn;
                rightTurn=Quaternion.FromToRotation(rightTurn*palm,r)*rightTurn;
            }
            var correction=ReachError(6,left.Point-leftTurn*palm);
            correction+=ReachError(12,right.Point-rightTurn*palm+correction);
            patrolCase.transform.position+=correction;
            left=patrolCase.Left;right=patrolCase.Right;
            ReachMatch(12,right.Point-rightTurn*palm,body.right-body.up);
            ReachMatch(6,left.Point-leftTurn*palm,-body.right-body.up);
            joints[14].rotation=rightTurn;
            joints[8].rotation=leftTurn;
            for(int i=0;i<patrolDigits.Length;i++){
                if(!patrolDigits[i])continue;
                float curl=i>=4?68:patrolCase.Servicing?47:34;
                patrolDigits[i].localRotation=Quaternion.Euler(-curl-2*(i%4),0,0);
            }
            if(left.IndexPad is Vector3 pad&&patrolDigits[0]){
                var finger=patrolDigits[0];
                finger.rotation=Quaternion.FromToRotation(-finger.up,pad-finger.position)*finger.rotation;
            }
        }

        float regrip;
        void BeginRegrip(){
            regrip=.38f;
            cooldown=Mathf.Max(cooldown,regrip);
            if(matchProp)matchProp.gameObject.SetActive(false);
        }
        internal ValleyEagle patrolEagle;
        ValleyThrowKit explosives;
        Transform throwRig;
        float nextThrow,signalAt;
        bool ThrowPose(float dt,Vector3 chest,Quaternion turn,Vector3 target,bool attack){
            int type=squadSlot%6;
            if(type>2||arena||!guide.BattleLive||dt<=0)return false;
            if(throwCommit>Time.time&&BusyDevice)target=ordnanceAim;
            var delta=target-chest;
            bool signal=type==1&&signalAt>0&&Time.time>=signalAt;
            bool start=attack&&!signal&&Time.time>nextThrow&&(!VehicleOnly||UsingDevice)&&
                delta.magnitude>(type==2?(UsingDevice?2.3f:3):8)&&delta.magnitude<(type==2?7:19)&&
                (explosives==null||explosives.Ready)&&Vector3.Dot(body.forward,delta.normalized)>.65f;
            // Ground patrols sometimes set a timer by their feet.
            // Aboard there is no ten-metre withdrawal lane. Never
            // lay one next to our pilot or arm it in a boarding party.
            if(start&&airPassenger?.Aboard==true&&
                (type==2||!FriendsClear(target,6.4f)))start=false;
            if(!start&&!signal&&!(explosives?.Busy??false))return false;
            if(explosives==null){
                throwRig=new GameObject("Field ordnance").transform;
                throwRig.SetParent(transform,false);throwRig.localScale=Vector3.one/transform.lossyScale.x;
                explosives=new ValleyThrowKit(guide,throwRig,30+type,this);
                explosives.Clear();
            }
            throwRig.gameObject.SetActive(true);
            throwRig.SetPositionAndRotation(chest,turn);
            if(start){
                if(type==2&&(!Physics.Raycast(chest+body.forward*.48f,Vector3.down,out var floor,2,guide.interactionMask,QueryTriggerInteraction.Ignore)||
                    UsingDevice&&!PreparePlacement(floor.point,target)||!explosives.Place(floor))){
                    explosives.Hide();nextThrow=Time.time+.6f;return false;
                }
                if(type==1&&UsingDevice&&!PrepareRemote(target,chest)){
                    if(delta.sqrMagnitude>14*14){closeForRemote=Time.time+1.75f;remoteSubject=IdentifiedCar;}
                    explosives.Hide();nextThrow=Time.time+.68f;return false;
                }
                nextThrow=Time.time+16;
                if(UsingDevice){
                    throwCommit=Time.time+2.4f;
                    if(type!=1)ordnanceAim=target;
                }
            }
            if(signal&&(!explosives.SafeSignal(chest)||!RemoteClear())){
                signal=false;signalAt=explosives.Active>0?Time.time+1.25f:0;
            }
            if(signal)signalAt=0;
            float flight=Mathf.Max(.55f,delta.magnitude/13);
            var velocity=(target-throwRig.TransformPoint(.12f,-.065f,.445f))/flight-Physics.gravity*(flight*.5f);
            if(type==1&&throwCommit>Time.time&&remoteFlight>0){
                velocity=remoteThrow;flight=remoteFlight;
            }
            int priorSignals=RemoteSignals;
            bool released=explosives.Step(dt,start&&type!=2,false,signal,velocity,Time.time*5);
            if(awaitingRemote&&RemoteSignals>priorSignals){
                awaitingRemote=false;
                if(ledger!=null)ledger.remoteSignals++;
            }
            if(released){
                Throws++;ThrowCommitted(type);
                if(type==1){
                    signalAt=Time.time+flight+.17f;
                    if(BattleRules.Developer)Debug.Log($"MATCH REMOTE launched slot={MatchSlot} inventory={explosives.Active}");
                }
            }
            if(!explosives.Busy){explosives.Hide();return false;}
            patrolEagle?.Hide();
            for(int i=0;i<(type==0?1:2);i++){
                var hold=explosives.Grip(i==1);
                var r=turn*Quaternion.Euler(-68,0,0);
                int j=i==0?12:6;
                ReachMatch(j,hold.Point-r*(palmOffset*ActorScale),body.right*(i==0?1:-1)-body.up);
                joints[j+2].rotation=r;
            }
            return true;
        }
        readonly float[] gripCurl=new float[8];
        float lastGripAt=-10;
        // Every firearm uses this pass before the shoulder, palm and
        // contact solve. Bicycle and low poses have dedicated leg targets.
        float CombatFootwork(float dt,out Vector3 drive,out Vector3 guard)
        {
            // Counter-rotate the head while the Blender stride loads the trunk.
            drive=ValleyGait.Drive(gait/25);
            stridePressure=Mathf.MoveTowards(stridePressure,Mathf.InverseLerp(.1f,3.1f,patrolVelocity.magnitude),dt*5);
            var transfer=ValleyGait.Flight(stridePressure,false,true);
            float weight=transfer.x*(1-lowAim);
            var rise=ValleyGait.At(1,gait/25).z;
            // Settle through the spine on arrival, then keep breathing as the arms solve.
            var settle=ValleyGait.LowStep(alert*.25f);
            var breath=ValleyGait.At(3,Time.time/(3.8f+.53f*fit.phase)+fit.phase);
            float brace=alert*(1-weight);
            joints[2].localRotation*=Quaternion.Euler((4-2*settle.z+breath.z)*brace,breath.y*2*brace,0);
            joints[5].localRotation*=Quaternion.Euler(-3*brace,0,0);
            joints[2].position+=body.up*(rise*.014f*weight);
            guard=ValleyGait.Guard(gait/25);
            var effort=ValleyGait.Loaded(gait/25)*weight;
            effort.x+=guard.z*weight;
            // The grade pass has already inclined the whole torso. Preserve
            // recoil and grip motion without stacking a second sprint lean.
            float levelLoad=1-.91f*groundGrade.Weight;
            effort.y*=levelLoad;
            var lf=joints[11].position;
            var rf=joints[17].position;
            // Lengthen reach along the direction of travel before solving each knee.
            float spread=Vector3.Dot(lf-rf,body.forward)*.085f*weight;
            var impulse=momentum.pose;
            lf+=body.forward*spread;
            rf-=body.forward*spread;
            if(!wasBraking&&impulse.z>0)brakeLeft=Vector3.Dot(lf-rf,body.forward)>0;
            wasBraking=impulse.z>0;
            if(impulse.z>.001f){
                var center=(lf+rf)*.5f;
                float t=Mathf.Clamp01(impulse.z*6);
                lf=Vector3.Lerp(lf,center-body.right*.2f+body.forward*(brakeLeft?1:-.68f)*impulse.z,t);
                rf=Vector3.Lerp(rf,center+body.right*.2f+body.forward*(brakeLeft?-.68f:1)*impulse.z,t);
            }
            // Set the lead foot before lowering the hips. Preserve the lateral
            // stance through a slow aim walk, then release it at sprint speed.
            float plantedGoal=(hurdleTime<=0&&lowAim<.1f&&!InExchange&&!attackEntry.Active)
                ?alert*(1-Mathf.InverseLerp(.44f,2.74f,patrolVelocity.magnitude)):0;
            plantTime=Mathf.MoveTowards(plantTime,plantedGoal,dt*5);
            float lead=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.66f,plantTime))*(1-lowAim);
            float trail=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.31f,1,plantTime))*(1-lowAim);
            float planted=(lead+trail)*.5f;
            float scale=ActorScale;
            lf+=scale*((-body.right*.119f+body.forward*.136f)*lead+body.up*(.037f*Mathf.Sin(Mathf.PI*lead)));
            rf+=scale*((body.right*.119f-body.forward*.125f)*trail+body.up*(.035f*Mathf.Sin(Mathf.PI*trail)));

            float flight=Mathf.Sin(Mathf.PI*hurdleTime);
            float landing=Mathf.Sin(Mathf.PI*Mathf.Clamp01(hurdleSettle/.20f));
            var lr=joints[11].rotation;var rr=joints[17].rotation;
            if(hurdleTime>0){
                float leadLift=flight*(1.1f-.48f*hurdleTime);
                float backLift=flight*(.50f+.56f*hurdleTime);
                lf+=scale*(body.up*.40f+body.forward*.33f)*leadLift;
                rf+=scale*(body.up*.30f-body.forward*.28f)*backLift;
                lr=Quaternion.AngleAxis(Mathf.Lerp(-13,8,hurdleTime)*leadLift,body.right)*lr;
                rr=Quaternion.AngleAxis(31*backLift,body.right)*rr;
            }
            if(planted+flight+landing>0){
                joints[1].position+=scale*(body.forward*(.027f*planted+.046f*landing)-body.up*(.075f*planted+.085f*landing));
                joints[1].rotation=Quaternion.AngleAxis(-13*planted-9*flight,body.up)*joints[1].rotation;
                lr=Quaternion.AngleAxis(-5*lead,body.up)*lr;rr=Quaternion.AngleAxis(16*trail,body.up)*rr;
            }
            joints[1].position-=body.up*(effort.x+impulse.y)+body.forward*(weight*.009f+impulse.y*.32f-impulse.x*.004f);
            joints[1].rotation=Quaternion.AngleAxis(effort.y*.65f,body.right)*Quaternion.AngleAxis(-effort.z*.42f,body.up)*joints[1].rotation;
            if(weight>.001f||impulse.z>.001f||flight+landing+planted>.001f){
                ReachMatch(9,lf-body.right*.073f*weight,body.forward-body.right*.39f);
                ReachMatch(15,rf+body.right*.073f*weight,body.forward+body.right*.39f);
                joints[11].rotation=lr;joints[17].rotation=rr;
            }
            var load=body.rotation*Quaternion.Euler(impulse.x-impulse.y*28+ValleyGait.Loaded(gait/25).y*transfer.y*levelLoad-effort.y*.65f,-drive.y*8*weight-effort.z,drive.y*4*weight)*Quaternion.Inverse(body.rotation);
            float lean=5*planted+12*flight+8*landing;
            load=Quaternion.AngleAxis(lean,body.right)*Quaternion.AngleAxis(9*planted+7*flight,body.up)*load;
            joints[2].rotation=load*joints[2].rotation;
            joints[5].rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(load*Quaternion.AngleAxis(effort.y*.65f,body.right)),.8f)*joints[5].rotation;
            joints[5].rotation=Quaternion.AngleAxis(11*planted+8*flight,body.up)*joints[5].rotation;
            return weight;
        }

        bool gunSizeChanged;
        void EaglePose(float dt,bool mounted,bool preview=false)
        {
            matchProp.gameObject.SetActive(false);
            bool service=State==MatchState.Refill;
            bool aiming=mounted?mountedAim:State==MatchState.Attack;
            if(!preview&&guide.Teams&&guide.StrategicView.Managed)aiming&=guide.StrategicView.MayAttack(this)&&InField(EnemyFeet-Position)&&Time.time-observedAt<.33f;
            alert=Mathf.MoveTowards(alert,aiming||service?1:.48f,dt*5);
            if(!mounted){
                CombatFootwork(dt,out _,out _);
                ReachThroughShoulder(alert);
            }
            var target=preview||guide.Teams&&guide.StrategicView.Managed&&!aiming?body.position+Vector3.up*.7f+body.forward*5:tankTarget&&tankTarget.gameObject.activeInHierarchy?aimPoint:VisibleTarget;
            var chest=(joints[6].position+joints[12].position)*.5f;
            var forward=Vector3.RotateTowards(body.forward,(target-chest).normalized,1.2f,0);
            var turn=Quaternion.LookRotation(forward,Vector3.up)*Quaternion.Euler(42*(1-alert),0,0);
            if(!preview&&!mounted&&!service&&ThrowPose(dt,chest,turn,target,aiming))return;
            if(throwRig&&throwRig.gameObject.activeSelf){
                if(squadSlot%6==1&&signalAt<=0&&explosives.SafeSignal(chest))signalAt=Time.time+.45f;
                explosives.Hide();
            }
            float tuck=Mathf.Sin(Mathf.PI*refillPhase)*(patrolEagle.Shotgun?.29f:1);
            var anchor=chest+turn*new Vector3(mounted?.115f:.025f,-.072f+.081f*alert,(patrolEagle.Shotgun||patrolEagle.field!=0?.295f:patrolEagle.Uzi?.35f:patrolEagle.Glock?.46f:.44f)-.16f*tuck);
            patrolEagle.mechanism=exposure;
            carrySpace.Step(guide,body,chest,anchor+forward*(patrolEagle.Shotgun?.39f:.19f),dt,!mounted&&!service);
            anchor+=body.up*(.119f*carrySpace.water-.05f*carrySpace.wall)-body.forward*.111f*carrySpace.wall;
            turn=Quaternion.AngleAxis(58*carrySpace.wall-23*carrySpace.water,body.right)*turn;
            PoseCheck("space");
            if(MatchShoulder||gunSizeChanged){
                float desired=MatchShoulder?StockScale:1;
                if(!Mathf.Approximately(patrolEagle.root.lossyScale.x,desired))
                    patrolEagle.root.localScale=Vector3.one*(desired/transform.lossyScale.x);
                gunSizeChanged=MatchShoulder;
            }
            patrolEagle.Patrol(dt,anchor,turn,refillPhase,remaining);
            PoseCheck("action");
            var right=patrolEagle.Contact(false,false);
            var left=patrolEagle.Contact(true,false);
            var rt=patrolEagle.root.rotation*Quaternion.Euler(-72-(patrolEagle.M1887&&!service?66*patrolEagle.LeverOpen:0),0,0);
            var lt=patrolEagle.root.rotation*Quaternion.Euler(-70,17,0);
            if(patrolEagle.field!=0){
                rt*=Quaternion.Euler(13*patrolEagle.OperatingGrip,0,34*patrolEagle.OperatingGrip);
                lt*=Quaternion.Euler(-10*patrolEagle.LoadGrip,0,24*patrolEagle.LoadGrip);
            }
            if(MatchShoulder)SeatPatrolGun(mounted,tuck,ref rt,ref lt);
            var datum=MatchShoulder?inwardPalm*ActorScale:palmOffset;
            for(int pass=0;pass<3;pass++){
                patrolEagle.root.position+=ReachError(12,patrolEagle.Contact(false,false).Point-rt*datum);
                if(!mounted||service)patrolEagle.root.position+=ReachError(6,patrolEagle.Contact(true,false).Point-lt*datum);
            }
            PoseCheck("reach");
            right=patrolEagle.Contact(false,false);
            left=patrolEagle.Contact(true,false);
            ReachMatch(12,right.Point-rt*datum,body.right-body.up);
            joints[14].rotation=rt;
            if(!mounted||service){
                ReachMatch(6,left.Point-lt*datum,-body.right-body.up);
                joints[8].rotation=lt;
            }
            float gap=Time.time-lastGripAt;
            lastGripAt=Time.time;
            for(int i=0;i<patrolDigits.Length;i++){
                if(!patrolDigits[i])continue;
                int digit=i%4;
                float grasp=i<4?patrolEagle.LoadGrip:patrolEagle.OperatingGrip;
                float targetCurl=Mathf.Lerp(service&&i<4?32:61,41,grasp)+2*digit;
                if(i==4)targetCurl=Mathf.Lerp(service||!aiming?25:53,64,patrolEagle.Press);
                float blend=gap>.25f?1:1-Mathf.Exp(-(37-4*digit)*Mathf.Max(dt,gap));
                gripCurl[i]=Mathf.Lerp(gripCurl[i],targetCurl,blend);
                patrolDigits[i].localRotation=Quaternion.Euler(MatchShoulder?gripCurl[i]:-gripCurl[i],0,0);
            }
            PoseCheck("grip");
            if(preview||!aiming||FilterShot||service||(patrolEagle.Shotgun||patrolEagle.field!=0)&&patrolEagle.kick>0||cooldown>0||flinch>.45f||dt<=0||remaining<=0||!guide.BattleLive)return;
            var muzzle=patrolEagle.Muzzle;
            if(SettleSight((target-muzzle).sqrMagnitude))return;
            if(Vector3.Dot(forward,body.forward)<.68f||!BoreClear(chest,muzzle))return;
            if(!ReadyToShoot(muzzle,target))return;
            bool scoped=LongDirection(muzzle,target,out var heading);
            if(!scoped){
                float flight=Vector3.Distance(muzzle,target)/patrolEagle.PelletProfile.speed;
                heading=(target-muzzle+Vector3.up*(.5f*ValleyToyCar.AirGravity*flight*flight)).normalized;
            }
            bool steady=patrolVelocity.sqrMagnitude<.09f;
            float cone=mounted?.04f:scoped?ScopeSpread(steady):
                ScopedPatrol&&overwatch&&steady?.0055f:.012f;
            if(scoped&&!BoreClear(muzzle,muzzle+heading*1.18f))return;
            if(patrolEagle.ThreeShot&&!patrolEagle.PatrolBurst(remaining))return;
            var shot=patrolEagle.Fire((heading+UnityEngine.Random.insideUnitSphere*DifficultyDrift(cone)).normalized,this);
            if(scoped){
                followUntil=Time.time+.95f;
                if(ledger!=null)TrackScopeShot(shot,(target-muzzle).sqrMagnitude);
            }
            reviewShots?.Add(shot);
            if(mounted)VanguardAttack(0);
            guide.StrategicView?.Shot(this);
            FieldTrace.Note(this,"shot");Throws++;remaining--;cooldown=patrolEagle.ThreeShot?patrolEagle.BurstPause:patrolEagle.field!=0?(patrolEagle.Automatic&&remaining%4!=0?.08f:.41f):patrolEagle.M30?1.12f:patrolEagle.M1897?1.68f:patrolEagle.M1887?1.06f:patrolEagle.Shotgun?.92f:patrolEagle.Uzi?(remaining%5==0?.39f:.10f):patrolEagle.Mac?(remaining%6==0?.38f:.075f):patrolEagle.M9?.38f:patrolEagle.Revolver?.59f:patrolEagle.Glock?(remaining%4==0?.42f:.095f):.52f;
        }

        ValleyEquipment.ObstaclePose carrySpace;
        void MatchPose(float dt)
        {
            SpawnMs=0;
            if(AirDutyPose())return;
            if(guide&&guide.Teams&&guide.StrategicView.Managed&&guide.StrategicView.Rules.mode==BattleKind.Tag&&!arena){
                // Tag is resolved by proximity and the runner's tools, not gun
                // or club contact. Leave the gait and mounted grips in control.
                if(matchProp&&matchProp.gameObject.activeSelf)matchProp.gameObject.SetActive(false);
                if(patrolEagle!=null&&patrolEagle.Visible)patrolEagle.Hide();
                if(patrolCase&&!patrolCase.Holstered)patrolCase.HideImmediately();
                if(melee!=null&&melee.Active)melee.Hide();
                if(throwRig&&throwRig.gameObject.activeSelf)explosives.Hide();
                if(patrolBike)RidePose();
                else if(tow)TowHands();
                else if(usingFixture)ReachMatch(12,usingFixture.Contact,body.right-body.up);
                return;
            }
            RecoilMelee(dt);
            if(CounterPose(dt))return;
            if((patrolBike||passWeapon!=0)&&Skirmish(dt))return;
            if(!patrolBike&&State==MatchState.Tag&&tagPhase>0&&squadSlot%3!=2&&!Swimming&&!armor&&!shield&&!tow&&!usingFixture){
                ClubPose(dt);return;
            }
            if(melee!=null&&melee.Active)melee.Hide();
            if(patrolEagle!=null){
                bool active=!tow&&!Swimming&&!shield&&!usingFixture&&disarmed<=0&&
                    State is not (MatchState.Interrupted or MatchState.Tag)&&(!patrolBike||mountedAim||State==MatchState.Refill);
                if(active){
                    if(patrolBike)RidePose();
                    EaglePose(dt,patrolBike);
                    return;
                }
                if(throwRig&&throwRig.gameObject.activeSelf)explosives.Hide();
                if(patrolEagle.Visible)patrolEagle.Hide();
            }
            if(tow){TowHands();return;}
            bool useCase=!VehicleOnly&&!TakingLane&&!usingFixture&&regrip<=0&&!arena&&!overwatch&&!shield&&squadSlot%6==2&&!patrolBike&&!Swimming&&
                State is not (MatchState.Interrupted or MatchState.Tag or MatchState.Refill)&&
                (patrolCase==null||patrolCase.Ammo+patrolCase.Reserve>0||patrolCase.Busy)&&
                (Vector3.Distance(body.position,EnemyCentre)>7||patrolCase&&(patrolCase.Busy||patrolCase.Servicing));
            if(useCase&&!patrolCase){
                PoseCheck("case-start");
                patrolCase=ValleyFlagCase.Issue(guide,this);
                PoseCheck("case-build");
            }
            if(!useCase&&patrolCase&&!patrolCase.Holstered)patrolCase.HideImmediately();
            if(patrolBike){RidePose();RideCombat(dt);return;}
            if(disarmed>0){PickupPose(dt);return;}
            if(shield&&!shield.Broken){ShieldPose();return;}
            if(usingFixture){
                if(matchProp)matchProp.gameObject.SetActive(false);
                ReachMatch(12,usingFixture.Contact,body.right-body.up);
                return;
            }
            if(cooldown>.25f&&remaining>0)
                guide.Equipment.PrepareShot(Throws%6,item==2);
            bool ready=!Swimming&&State!=MatchState.Interrupted;
            if(matchProp.gameObject.activeSelf!=(ready&&!useCase))matchProp.gameObject.SetActive(ready&&!useCase);
            if(!ready)return;
            alert=Mathf.MoveTowards(alert,State==MatchState.Attack?1:0,dt*4);
            var target=tankTarget&&tankTarget.gameObject.activeInHierarchy?aimPoint:VisibleTarget;
            float weight=CombatFootwork(dt,out var drive,out var guard);
            if(useCase){CasePose(dt,target);return;}
            var root=joints[12];
            var forward=body.forward;
            // Ease through the exchange instead of snapping to rest at the clip boundary.
            recoverProp=Mathf.MoveTowards(recoverProp,0,dt/.35f);
            float lower=ValleyGait.CarryLowering(Mathf.Max(recoverProp,refillPhase));
            var lift=body.up*(.04f-.154f*(1-alert)-.18f*lower);
            if(look?.torso==2)lift+=body.forward*SchoolRules.Current.bookClearance;
            float service=State==MatchState.Refill?Mathf.SmoothStep(0,1,Mathf.Min(refillPhase,1-refillPhase)*5):0;
            lift+=body.up*(.135f*lower)-body.right*(.16f+.063f*service);
            if(item==0)lift+=forward*.133f;
            carrySpace.Step(guide,body,root.position,root.position+forward*(item==1?.44f:.65f),dt,!patrolBike&&service<.01f);
            lift+=body.up*(carrySpace.water*.117f-carrySpace.wall*.041f)-forward*(carrySpace.wall*.104f);
            var absorb=CarryToy(dt,(1-service)*(1-carrySpace.wall),out var toyTravel);
            var wrist=root.position+body.rotation*toyTravel+forward*(.37f-(.126f+guard.y)*weight*(1-service))+lift+
                (body.right*drive.y*.057f+body.up*drive.z*.058f)*weight;
            ReachMatch(12,wrist,body.right-body.up);
            var hand=joints[14];
            var handTurn=body.rotation*absorb*Quaternion.Euler(-72,0,0);
            hand.rotation=handTurn;
            var model=guide.Equipment.Assets.Data.gears[item];
            var sight=target-hand.position;
            float elevation=Mathf.Clamp(Mathf.Atan2(sight.y,Mathf.Max(.4f,Vector3.Dot(forward,sight)))*Mathf.Rad2Deg,-29,29);
            matchProp.rotation=body.rotation*absorb*Quaternion.Euler(57*carrySpace.wall-22*carrySpace.water+18*(1-alert)+12*lower-elevation*alert*(1-lower),12*lower+(item==1?0:guard.x)*weight*(1-alert)*(1-lower),-14*lower);
            matchProp.position=hand.TransformPoint(palmOffset)-matchProp.TransformVector(ValleyGearAssets.Point(model.grip));
            var magazine=magazines[item];
            float pull=service*Mathf.SmoothStep(0,1,Mathf.Min((refillPhase-.22f)*5,(.78f-refillPhase)*5));
            magazine.localPosition=sockets[item]+PackTravel(item)*pull;
            if(State==MatchState.Tag){
                var reach=Mathf.Sin(tagPhase*Mathf.PI);
                if(strikeStyle==1){
                    ReachMatch(15,Vector3.Lerp(joints[17].position,joints[15].position+forward*.79f,reach),forward+body.up);
                    return;
                }
                if(strikeStyle==2){
                    ReachMatch(12,joints[12].position+forward*(.24f+.36f*reach)+body.up*.16f*reach,body.right-body.up);
                    matchProp.rotation*=Quaternion.Euler(0,145*reach,0);
                    matchProp.position=hand.TransformPoint(palmOffset)-matchProp.TransformVector(ValleyGearAssets.Point(model.grip));return;
                }
                ReachMatch(6,joints[6].position+forward*(.22f+.35f*reach)-body.up*(.29f*(1-reach)),-body.right-body.up);
                return;
            }
            {
                var turn=body.rotation*Quaternion.Euler(-70,14,0);
                var support=item==1?hand.TransformPoint(palmOffset)-body.right*.052f:
                    matchProp.TransformPoint(ValleyGearAssets.Point(model.supportGrip))-matchProp.forward*(item==0?.075f:0);
                var pad=magazine.TransformPoint(holds[item])-body.right*.026f;
                var contact=Vector3.Lerp(support,pad,service);
                // Solve the shared prop as a rigid body, never lengthen either forearm.
                var handSpan=palmOffset*ActorScale;
                var deficit=ReachError(6,contact-turn*handSpan);
                if(deficit.sqrMagnitude>1e-8f){
                    var before=hand.position;
                    var orientation=matchProp.rotation;
                    ReachMatch(12,before+deficit,body.right-body.up);
                    hand.rotation=handTurn;
                    matchProp.rotation=orientation;
                    contact+=hand.position-before;
                }
                ReachMatch(6,contact-turn*handSpan,-body.right-body.up);
                joints[8].rotation=turn;
            }
            if(regrip>0){
                // Return from the empty-handed landing pose before presenting equipment.
                regrip=Mathf.Max(0,regrip-dt);
                float blend=Mathf.SmoothStep(0,1,1-regrip/.38f);
                for(int arm=6;arm<=12;arm+=6)
                    for(int i=arm;i<arm+3;i++)
                        joints[i].localRotation=Quaternion.Slerp(Turn(poses,(i+2)*PoseWidth),joints[i].localRotation,blend);
                matchProp.gameObject.SetActive(blend>.96f);
                return;
            }
            if(State!=MatchState.Attack||cooldown>0||flinch>.45f||dt<=0)return;
            var origin=matchProp.TransformPoint(ValleyGearAssets.Point(model.muzzle));
            if(Vector3.Dot(forward,(target-body.position-Vector3.up).normalized)<.68f||
                !BoreClear(SightOrigin(body.position),origin))return;
            ShootAt(origin,target,0);
        }
        void ShootAt(Vector3 origin,Vector3 target,float drift){
            if(FilterShot||remaining<=0||Health<=0||!guide.BattleLive||!ReadyToShoot(origin,target))return;
            if(guide.Teams&&guide.StrategicView.Managed)drift=DifficultyDrift(Mathf.Max(drift,.009f));
            float speed=arena?(item==2?30:28):66;
            float flight=Vector3.Distance(origin,target)/speed;
            var heading=((target-origin+Vector3.up*(arena?0:.5f*ValleyToyCar.AirGravity*flight*flight)).normalized+deflection*aimShock*.32f+
                (drift>0?UnityEngine.Random.insideUnitSphere*drift:Vector3.zero)).normalized;
            if(Throws%4==1&&!overwatch)heading=(heading+body.right*.12f).normalized;
            double beforeSpawn=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            var toy=item==2?guide.Equipment.SpawnMarble(Throws%6,origin,heading*speed,.005f,1,true):
                guide.Equipment.SpawnProjectile(Throws%6,origin,heading*speed,.004f,1,true);
            if(MeasurePatrol)SpawnMs=(Time.realtimeSinceStartupAsDouble-beforeSpawn)*1000;
            toy.MatchOwner=this;
            toyResponse.Pulse(item+1);
            shotMotion.Pulse(ValleyGunFeel.For(item+1));
            guide.sound.Shot(guide.Equipment.Assets.Data.gears[item].kind,origin);
            reviewShots?.Add(toy);
            if(patrolBike)VanguardAttack(0);
            guide.StrategicView?.Shot(this);
            FieldTrace.Note(this,"shot");Throws++;remaining--;
            cooldown=arena?(Rabbit?.95f:1.15f):(Rabbit?.68f:.82f);
        }

        Vector3 ReachError(int i,Vector3 wrist){
            var shoulder=joints[i].position;
            float length=Vector3.Distance(shoulder,joints[i+1].position)+Vector3.Distance(joints[i+1].position,joints[i+2].position)-.002f;
            return Vector3.ClampMagnitude(wrist-shoulder,length)-(wrist-shoulder);
        }
        readonly ValleyNajin.BendPlane[] matchPlanes=new ValleyNajin.BendPlane[4];
        void ReachMatch(int i,Vector3 target,Vector3 pole)
        {
            var upper=joints[i];var lower=joints[i+1];var hand=joints[i+2];
            var a=Vector3.Distance(upper.position,lower.position);
            var b=Vector3.Distance(lower.position,hand.position);
            var line=target-upper.position;
            float d=Mathf.Clamp(line.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            float along=(a*a-b*b+d*d)/(2*d);
            var axis=line.sqrMagnitude<1e-10f?-body.up:line.normalized;
            // Push a tucked elbow out of the rib cage before solving the
            // two bones. Keep wrist targets fixed during grip and reload.
            if(i is 6 or 12){
                var outward=body.right*(i==6?-1:1);
                float inward=Mathf.Clamp01(-Vector3.Dot(axis,outward)*1.8f);
                float low=Mathf.Clamp01(-Vector3.Dot(axis,body.up));
                pole+=outward*(inward*.42f+low*.16f);
            }
            var bend=matchPlanes[(i-6)/3].Resolve(axis,pole,Time.deltaTime);
            var middle=axis*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,middle)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,axis*d-middle)*lower.rotation;
        }
    }
}
