using System;
using System.Collections.Generic;
using System.Text.Json;
using UnityEngine;

namespace ValleyCamcorder {
    internal enum BattleKind {
        Conquest, Breakthrough, TotalWar, TeamDeathmatch, FreeForAll, CaptureTheFlag,
        Territory, TreasureHunt, Tag, Escort, Siege, VehicleWarfare, LastStanding, MultiFaction, Sandbox
    }
    internal enum BattlePhase {
        Loading, Deployment, Countdown, Playing, Overtime, MatchEnd, EndCinematic, Scoreboard, Intermission, Paused
    }
    internal enum BattleCause {
        None, Tickets, TargetScore, Sector, FinalObjective, TimeLimit, Elimination,
        LastSurvivor, TerritoryHeld, Overtime, Manual, Withdrawn
    }
    internal enum BattleDuty {
        Attack, Defend, Capture, Reinforce, Patrol, Escort, Transport, Operator, Recovery,
        Resupply, Retreat, Carrier, Sniper, Intercept, Search, Evade
    }
    [Serializable] internal sealed class BattleRules {
        public BattleKind mode;
        public int npcs=16,teams=2,playerTeam=-1,tickets=240,minutes=20,target=50,difficulty=1;
        public float capture=15,neutral=10,respawn=6,vehicleCooldown=65,vehicleShare=.3f,bikeShare=.2f;
        // Operator mix: fraction of motor vehicles that are scouts, then
        // fraction of the remaining armoured cars issued with tracks.
        public float scoutShare=.25f,trackShare=.5f;
        internal bool PreferScout(int cars,int scouts)=>!ValleyBlock.TrackOnly&&(cars+1)*scoutShare>=scouts+.5f;
        internal bool PreferTracks(int armor,int tracked)=>ValleyBlock.TrackOnly||(armor+1)*trackShare>=tracked+.5f;
        public bool friendlyFire,unlimitedAmmo,unlimitedRespawn,noBleed,spawnContested,individual;
        public bool overtime=true,balance=true,cinema=true,certificates=true,penalties=true;
        public bool allowVehicles=true,shrink=true,carrierFire=true,carrierRide,carrierPing=true;
        public bool suddenDeath=true,overtimeSpawn,customClocks;
        public float overtimeLimit=120,grace=6,hold=25,share=.66f,movieSeconds=10,flagReturn=30,carrierSpeed=.83f;
        public int sectorTickets=60,sectorSeconds=180,lives=1,weather=-1,hour=-1;
        public float bleedMax=3,restoreAfter,sectorBackoff=8,gridSize=42,isolatedSeconds=45;
        public int capturePoints=65,neutralPoints=40,assistPoints=40,defensePoints=30,
            killPoints=100,supplyPoints=20,repairPoints=30,transportPoints=25,objectivePoints=150;
        public int medicalPoints=10,vehiclePoints=50,teamPenalty=50,startingCredit=350,vehicleCredit=2500;
        public int bikeWreckValue=1,scoutWreckValue=2,wheelWreckValue=3,amphibiousWreckValue=4,trackWreckValue=5;
        public float driverCreditSeconds=15,damageCreditSeconds=5,transportMeters=125,defenseCooldown=20,serviceCooldown=18;
        public bool hasBalanceDefaults,customReturn;
        // A negative override follows the current mode's balance file. A custom
        // amount applies to every first deployment, including NPC wallets.
        public int openingCredit=-1;
        internal int DefaultCredit=>mode is BattleKind.VehicleWarfare or BattleKind.Sandbox?vehicleCredit:startingCredit;
        internal int OpeningFunds=>openingCredit>=0?openingCredit:DefaultCredit;
        internal void SetOpeningFunds(int amount)=>openingCredit=amount==DefaultCredit?-1:Mathf.Clamp(amount,0,10000);
        internal int BasePrice(int kind)=>kind==1?cyclePrice:kind==3?scoutPrice+3*scoutTrim:
            armorPrice+hullTrim+(ValleyBlock.TrackOnly?trackUpgrade:0)+Mathf.Min(burnerUpgrade,Mathf.Min(cannonUpgrade,rocketUpgrade));
        internal int MotorPrice(HouseKit kit)=>kit.scout>0?
            scoutPrice+kit.scout*scoutTrim+(kit.flameScout?scoutBurner:0):
            armorPrice+kit.hull*hullTrim+(kit.main==0?cannonUpgrade:kit.main==1?rocketUpgrade:burnerUpgrade)+
            (kit.tracks?trackUpgrade:0);
        public int cyclePrice=600,scoutPrice=710,scoutTrim=30,scoutBurner=70,armorPrice=820,hullTrim=35,
            cannonUpgrade=130,rocketUpgrade=105,burnerUpgrade=45,trackUpgrade=140;
        public int airshipFactor=5;
        public int airReplacementSeconds=180;
        public float airPhotoSeconds=180,airIntelSeconds=120,airSupplySeconds=150,airRoundSeconds=8,airLiftThreshold=.25f;
        internal int HighestMotor=>Mathf.Max(scoutPrice+7*scoutTrim+scoutBurner,
            armorPrice+5*hullTrim+trackUpgrade+Mathf.Max(cannonUpgrade,Mathf.Max(rocketUpgrade,burnerUpgrade)));
        internal int AirPrice=>Mathf.Max(cyclePrice,HighestMotor)*airshipFactor;
        internal static BattleRules Balance{get;private set;}=new BattleRules();
        public bool Individual=>mode==BattleKind.FreeForAll||mode==BattleKind.LastStanding&&individual;
        public bool Front=>mode is BattleKind.Breakthrough or BattleKind.Siege;
        public bool Tickets=>mode is BattleKind.Conquest or BattleKind.TotalWar or BattleKind.MultiFaction||Front;
        public bool Posts=>Tickets||mode==BattleKind.Sandbox;
        public bool HasVehicles=>allowVehicles&&vehicleShare>0;
        public bool HasBikes=>!ValleyBlock.TrackOnly&&allowVehicles&&bikeShare>0;
        internal static string Title(BattleKind kind)=>kind switch {
            BattleKind.TotalWar=>"TOTAL WAR", BattleKind.TeamDeathmatch=>"TEAM DEATHMATCH",
            BattleKind.FreeForAll=>"FREE FOR ALL", BattleKind.CaptureTheFlag=>"CAPTURE THE FLAG",
            BattleKind.TreasureHunt=>"TREASURE HUNT", BattleKind.VehicleWarfare=>"VEHICLE WARFARE",
            BattleKind.LastStanding=>"LAST STANDING", BattleKind.MultiFaction=>"MULTI-FACTION WAR",
            _=>kind.ToString().ToUpperInvariant()
        };
        // Revision zero was written without a duration marker. Keep its
        // presets here solely to recognise untouched clocks and win limits.
        [SerializeField] int durationRevision;
        static BattleRules OriginalPreset(BattleKind kind){
            var r=new BattleRules{mode=kind};
            switch(kind){
                case BattleKind.Breakthrough: case BattleKind.Siege:r.minutes=12;r.tickets=160;break;
                case BattleKind.TotalWar:r.minutes=30;r.tickets=350;break;
                case BattleKind.FreeForAll:r.minutes=10;r.target=25;r.npcs=8;break;
                case BattleKind.CaptureTheFlag:r.target=3;break;
                case BattleKind.TreasureHunt:r.target=20;break;
                case BattleKind.Tag:r.allowVehicles=false;r.minutes=8;r.balance=false;break;
                case BattleKind.Escort:r.minutes=12;break;
                case BattleKind.VehicleWarfare:r.vehicleShare=.8f;r.bikeShare=.2f;r.vehicleCooldown=12;break;
                case BattleKind.LastStanding:r.minutes=12;r.allowVehicles=false;break;
                case BattleKind.MultiFaction:r.teams=3;r.npcs=10;break;
                case BattleKind.Sandbox:r.minutes=0;r.unlimitedRespawn=r.noBleed=true;r.npcs=18;break;
            }
            return r;
        }
        internal static BattleRules Preset(BattleKind kind){
            var r=OriginalPreset(kind);
            r.durationRevision=1;
            // Winning objectives still ends the match. Extend the actual
            // deciding counters too, including elimination and vehicle loss.
            switch(kind){
                case BattleKind.Conquest:
                case BattleKind.MultiFaction:r.minutes=45;r.tickets=3000;break;
                case BattleKind.TotalWar:r.minutes=60;r.tickets=3800;break;
                case BattleKind.Breakthrough:
                case BattleKind.Siege:
                    r.minutes=35;r.tickets=950;r.capture=32;r.neutral=18;
                    r.sectorTickets=125;
                    if(kind==BattleKind.Siege)r.hold=75;
                    break;
                case BattleKind.TeamDeathmatch:r.minutes=40;r.target=350;break;
                case BattleKind.FreeForAll:r.minutes=30;r.target=90;break;
                case BattleKind.CaptureTheFlag:r.minutes=40;r.target=12;break;
                case BattleKind.Territory:r.minutes=45;r.hold=100;r.share=.78f;break;
                case BattleKind.TreasureHunt:r.minutes=40;r.target=100;break;
                case BattleKind.Tag:r.minutes=25;break;
                case BattleKind.Escort:r.minutes=35;break;
                case BattleKind.VehicleWarfare:r.minutes=45;r.target=400;break;
                case BattleKind.LastStanding:r.minutes=30;r.lives=5;break;
                // Sandbox retains unlimited play and the player's own exit.
            }
            return r;
        }
        internal void MigrateDuration(){
            if(durationRevision!=0)return;
            durationRevision=1;
            if(mode==BattleKind.Sandbox)return;
            var old=OriginalPreset(mode);
            var updated=Preset(mode);
            // Do not reinterpret a deliberately tuned short round. Unrelated
            // settings (such as map time or loadout) do not block migration.
            if(minutes!=old.minutes||tickets!=old.tickets||target!=old.target||
               lives!=old.lives||capture!=old.capture||neutral!=old.neutral||
               hold!=old.hold||Mathf.Abs(share-old.share)>.0001f||sectorTickets!=old.sectorTickets)return;
            minutes=updated.minutes;tickets=updated.tickets;target=updated.target;
            lives=updated.lives;hold=updated.hold;share=updated.share;
            capture=updated.capture;neutral=updated.neutral;sectorTickets=updated.sectorTickets;
        }
        internal BattleRules Copy()=> (BattleRules)MemberwiseClone();
        internal int Formation(int slot)=>Mathf.Max(0,slot)/Mathf.Max(1,teams);
        [NonSerialized] internal bool independentSeat;
        internal bool LocalSeat=>balance&&npcs>0&&!Individual&&!independentSeat&&mode!=BattleKind.Tag;
        // F10 seats belong to this live match and are not part of a saved preset.
        [NonSerialized] internal int extraNpcSlots;
        internal int Players=>Mathf.Clamp(npcs*teams-(LocalSeat?1:0)+extraNpcSlots,0,ValleyPlayer.PatrolCapacity);
        internal void Normalize(){
            teams=mode==BattleKind.MultiFaction?Mathf.Clamp(teams,3,8):2;
            npcs=Mathf.Clamp(npcs,mode==BattleKind.Sandbox?0:1,ValleyPlayer.PatrolCapacity/teams);
            playerTeam=Mathf.Clamp(playerTeam,-1,teams-1);
            difficulty=Mathf.Clamp(difficulty,0,2);
            respawn=Mathf.Clamp(respawn,0,60);carrierSpeed=Mathf.Clamp(carrierSpeed,.35f,1.25f);
            vehicleShare=Mathf.Clamp01(vehicleShare);bikeShare=Mathf.Clamp01(bikeShare);
            vehicleCooldown=Mathf.Clamp(vehicleCooldown,0,300);
            openingCredit=Mathf.Clamp(openingCredit,-1,10000);
            scoutShare=Mathf.Clamp01(scoutShare);trackShare=Mathf.Clamp01(trackShare);
            bleedMax=Mathf.Clamp(bleedMax,0,99);share=Mathf.Clamp(share,.1f,1);
            lives=Mathf.Max(1,lives);hold=Mathf.Max(1,hold);hour=Mathf.Clamp(hour,-1,23);
            minutes=Mathf.Clamp(minutes,0,180);target=Mathf.Max(1,target);tickets=Mathf.Max(1,tickets);
            capture=Mathf.Max(1,capture);neutral=Mathf.Max(1,neutral);movieSeconds=Mathf.Clamp(movieSeconds,4,24);
            gridSize=Mathf.Max(20,gridSize);overtimeLimit=Mathf.Clamp(overtimeLimit,5,900);
            grace=Mathf.Clamp(grace,0,60);restoreAfter=Mathf.Clamp(restoreAfter,0,300);
            sectorTickets=Mathf.Clamp(sectorTickets,0,240);
            sectorSeconds=Mathf.Clamp(sectorSeconds,0,1800);sectorBackoff=Mathf.Clamp(sectorBackoff,0,120);
            if(mode==BattleKind.LastStanding)unlimitedRespawn=false;
        }
        internal static BattleRules Selection=Preset(BattleKind.Conquest);
        internal static readonly string[] Args=Environment.GetCommandLineArgs();
        internal static bool Has(string flag)=>Array.IndexOf(Args,flag)>=0;
        internal static string Param(string flag){
            int i=Array.IndexOf(Args,flag);return i>=0&&i+1<Args.Length?Args[i+1]:null;
        }
        internal static bool Audit=>Has("--match-review")||Has("--mode");
        internal static bool Developer=>Has("--match-debug")||Has("--match-review")&&!Has("--match-natural");
        // Load into known tuning fields only. Old preferences may include the previous
        // resource's values, so a missing field must always use a clean rule default.
        static string previousBalanceIssue;
        internal void RefreshBalance(){
            var file=Resources.Load<TextAsset>("ZulyMatchBalance");
            string issue=ApplyBalance(file?file.text:null);
            if(issue!=null&&issue!=previousBalanceIssue)
                Debug.LogWarning("MATCH balance using defaults for "+issue);
            previousBalanceIssue=issue;
        }
        internal static BattleRules MenuPreset(BattleKind kind){
            var preset=Preset(kind);
            preset.RefreshBalance();
            return preset;
        }
        internal int WreckValue(int variant)=>variant switch {
            1=>bikeWreckValue,2=>scoutWreckValue,3=>wheelWreckValue,
            4=>amphibiousWreckValue,5=>trackWreckValue,_=>0
        };
        internal string ApplyBalance(string json){
            var d=new BattleRules();
            var values=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
            var problems=new List<string>();
            JsonDocument document=null;
            if(json!=null){
                try{
                    document=JsonDocument.Parse(json);
                    if(document.RootElement.ValueKind!=JsonValueKind.Object)problems.Add("root");
                    else foreach(var pair in document.RootElement.EnumerateObject()){
                        // Duplicate keys have no unambiguous setting.
                        string key=pair.Name;
                        values[key]=values.ContainsKey(key)?default:pair.Value;
                    }
                }catch(JsonException){problems.Add("malformed JSON");}
            }
            using(document){
                int Whole(string key,int fallback,int min=0,int max=10000){
                    if(!values.TryGetValue(key,out var item))return fallback;
                    if(item.ValueKind==JsonValueKind.Number&&item.TryGetInt32(out int v)&&v>=min&&v<=max)return v;
                    problems.Add(key);return fallback;
                }
                float Real(string key,float fallback,float min,float max){
                    if(!values.TryGetValue(key,out var item))return fallback;
                    if(item.ValueKind==JsonValueKind.Number&&item.TryGetSingle(out float v)&&v>=min&&v<=max)return v;
                    problems.Add(key);return fallback;
                }
                capturePoints=Whole(nameof(capturePoints),d.capturePoints);
                neutralPoints=Whole(nameof(neutralPoints),d.neutralPoints);
                assistPoints=Whole(nameof(assistPoints),d.assistPoints);
                defensePoints=Whole(nameof(defensePoints),d.defensePoints);
                killPoints=Whole(nameof(killPoints),d.killPoints);
                supplyPoints=Whole(nameof(supplyPoints),d.supplyPoints);
                medicalPoints=Whole(nameof(medicalPoints),d.medicalPoints);
                repairPoints=Whole(nameof(repairPoints),d.repairPoints);
                transportPoints=Whole(nameof(transportPoints),d.transportPoints);
                objectivePoints=Whole(nameof(objectivePoints),d.objectivePoints);
                vehiclePoints=Whole(nameof(vehiclePoints),d.vehiclePoints);
                teamPenalty=Whole(nameof(teamPenalty),d.teamPenalty);
                bleedMax=Real(nameof(bleedMax),d.bleedMax,0f,99f);
                startingCredit=Whole(nameof(startingCredit),d.startingCredit);
                vehicleCredit=Whole(nameof(vehicleCredit),d.vehicleCredit);
                cyclePrice=Whole(nameof(cyclePrice),d.cyclePrice,1,10000);
                scoutPrice=Whole(nameof(scoutPrice),d.scoutPrice,1,10000);
                scoutTrim=Whole(nameof(scoutTrim),d.scoutTrim);
                scoutBurner=Whole(nameof(scoutBurner),d.scoutBurner);
                armorPrice=Whole(nameof(armorPrice),d.armorPrice,1,10000);
                hullTrim=Whole(nameof(hullTrim),d.hullTrim);
                cannonUpgrade=Whole(nameof(cannonUpgrade),d.cannonUpgrade);
                rocketUpgrade=Whole(nameof(rocketUpgrade),d.rocketUpgrade);
                burnerUpgrade=Whole(nameof(burnerUpgrade),d.burnerUpgrade);
                trackUpgrade=Whole(nameof(trackUpgrade),d.trackUpgrade);
                airshipFactor=Whole(nameof(airshipFactor),d.airshipFactor,2,50);
                airReplacementSeconds=Whole(nameof(airReplacementSeconds),d.airReplacementSeconds,10,1200);
                airPhotoSeconds=Real(nameof(airPhotoSeconds),d.airPhotoSeconds,1,1200);
                airIntelSeconds=Real(nameof(airIntelSeconds),d.airIntelSeconds,1,1200);
                airSupplySeconds=Real(nameof(airSupplySeconds),d.airSupplySeconds,1,1200);
                airRoundSeconds=Real(nameof(airRoundSeconds),d.airRoundSeconds,1,120);
                airLiftThreshold=Real(nameof(airLiftThreshold),d.airLiftThreshold,.05f,.75f);
                bikeWreckValue=Whole(nameof(bikeWreckValue),d.bikeWreckValue,1,100);
                scoutWreckValue=Whole(nameof(scoutWreckValue),d.scoutWreckValue,1,100);
                wheelWreckValue=Whole(nameof(wheelWreckValue),d.wheelWreckValue,1,100);
                amphibiousWreckValue=Whole(nameof(amphibiousWreckValue),d.amphibiousWreckValue,1,100);
                trackWreckValue=Whole(nameof(trackWreckValue),d.trackWreckValue,1,100);
                driverCreditSeconds=Real(nameof(driverCreditSeconds),d.driverCreditSeconds,1f,300f);
                damageCreditSeconds=Real(nameof(damageCreditSeconds),d.damageCreditSeconds,1f,300f);
                transportMeters=Real(nameof(transportMeters),d.transportMeters,1f,10000f);
                defenseCooldown=Real(nameof(defenseCooldown),d.defenseCooldown,1f,600f);
                serviceCooldown=Real(nameof(serviceCooldown),d.serviceCooldown,1f,600f);
                if(!customClocks){
                    grace=Real(nameof(grace),d.grace,0f,60f);
                    overtimeLimit=Real(nameof(overtimeLimit),d.overtimeLimit,5f,900f);
                    restoreAfter=Real(nameof(restoreAfter),d.restoreAfter,0f,300f);
                    sectorSeconds=Whole(nameof(sectorSeconds),d.sectorSeconds,0,1800);
                    isolatedSeconds=Real(nameof(isolatedSeconds),d.isolatedSeconds,5f,300f);
                    carrierSpeed=Real(nameof(carrierSpeed),d.carrierSpeed,0.35f,1.25f);
                }
                // Preserve return times chosen in old menus before the override flag existed.
                if(!hasBalanceDefaults&&flagReturn!=d.flagReturn)customReturn=true;
                hasBalanceDefaults=true;
                if(!customReturn&&!customClocks)flagReturn=Real(nameof(flagReturn),d.flagReturn,5f,180f);
            }
            return problems.Count==0?null:string.Join("/",problems);
        }
        internal static BattleRules Settings(){
            var r=Selection.Copy();
            string mode=Param("--mode");
            if(mode!=null&&Enum.TryParse(mode.Replace("-","").Replace("_",""),true,out BattleKind kind)&&Enum.IsDefined(typeof(BattleKind),kind))
                r=Preset(kind);
            if(int.TryParse(Param("--match-npcs"),out var n))r.npcs=n;
            if(int.TryParse(Param("--match-level"),out var level))r.difficulty=level;
            if(int.TryParse(Param("--match-teams"),out var teams))r.teams=teams;
            r.RefreshBalance();
            if(Audit){
                if(int.TryParse(Param("--match-minutes"),out int minutes))r.minutes=Mathf.Clamp(minutes,1,180);
                if(int.TryParse(Param("--match-tickets"),out int pool)&&r.Tickets)r.tickets=Mathf.Clamp(pool,10,5000);
                if(int.TryParse(Param("--match-target"),out int goal)&&!r.Tickets)r.target=Mathf.Clamp(goal,1,999);
                if(Has("--match-natural")&&Has("--match-watch"))r.balance=false;
                if(int.TryParse(Param("--match-funds"),out int funds))r.openingCredit=Mathf.Clamp(funds,0,10000);
                if(Has("--match-vanguard")){
                    if(int.TryParse(Param("--match-bicycle-pct"),out int bikes))r.bikeShare=Mathf.Clamp(bikes,0,100)*.01f;
                }
                if(int.TryParse(Param("--match-scout-pct"),out int light))r.scoutShare=light*.01f;
                if(int.TryParse(Param("--match-track-pct"),out int tracked))r.trackShare=tracked*.01f;
            }
            r.Normalize();Balance=r;return r;
        }
    }

    internal sealed class BattleSide {
        internal readonly int id;
        internal readonly Color tint;
        internal readonly string name;
        internal int points,kills,deaths,destroyed,alive,posts,remaining,area;
        internal int launchBikes,launchCars,launchSpent;
        internal float vehicles=10,supplies=100,dominance;
        // The battle clock advances in deciseconds. Accumulate the post deficit
        // before division to avoid per-tick drift. Settle it when the rate or map changes.
        internal int heldTicks;
        double granted;
        int deficitTicks,activeCount;
        float costPerSecond;
        double ControlDebt=>activeCount>0?deficitTicks*(double)costPerSecond/(10*activeCount):0d;
        internal float tickets {
            get=>(float)Math.Max(0d,granted-ControlDebt);
            set{granted=value;deficitTicks=0;}
        }
        internal void ShiftTickets(int change){
            granted+=change;
            if(granted-ControlDebt<=1e-9d)tickets=0;
        }
        internal void ChargeControl(int missing,int count,float rate){
            if(missing<=0||count<=0||rate<=0)return;
            if(count!=activeCount||costPerSecond!=rate){
                granted=Math.Max(0d,granted-ControlDebt);deficitTicks=0;
                activeCount=count;costPerSecond=rate;
            }
            deficitTicks+=missing;
            if(granted-ControlDebt<=1e-9d)tickets=0;
        }
        internal bool outOfPlay;
        internal BattleSide(int index,int initial){
            id=index;tickets=initial;
            tint=index==0?new Color(.28f,.85f,1):index==1?new Color(1,.35f,.23f):
                Color.HSVToRGB(Mathf.Repeat(.265f+(index-2)*.381966f,1),.66f,1);
            name=index==0?"SW":index==1?"NE":"T"+(index+1);
        }
    }
    internal sealed class BattleMember {
        internal readonly int index;
        internal int team,deployments,frags,deaths,assists,chain,longest,hits,shots,damageIn,damageOut,
            captures,neutralized,guards,vehicles,repairs,recoveries,deliveries,supply,carries,reclaimed,goals,points;
        internal float footDistance,bikeDistance,carDistance,transport,riding,alive,contribution,lastDeploy,respawnAt;
        internal string name;
        internal bool dead,removed;
        internal int item=-1,task=-1,openingTask=-1;
        internal bool openingBike;
        internal int aidTarget=-1;
        internal float aidUntil,nextAidRun;
        internal int dashes=2,pulses=2;
        internal float tagCooldown,dashUntil,slowUntil;
        internal int tagPursuit=-1;
        internal float tagRecallUntil;
        internal Vector3 tagSighting;
        internal BattleDuty duty;
        internal Vector3 lastPosition,openingPosition;
        internal float firstLoss=-1;
        internal float nextOrder,nextDefense,nextPing,lastRescue;
        internal int guardSite=-1,relievedSite=-1,guardRotations;
        internal float guardSince,relievedAt;
        internal int searchSite=-1,approachSite=-1,bypassSite=-1;
        internal bool mobilePatrol;
        internal float bestGap,progressAt,bypassUntil;
        internal int diversions,rackDetours;
        internal float rackUntil,rackRetry;
        internal Vector3 watched,lookout;
        internal bool lookoutChosen;
        internal int sniperRounds,watchRounds;
        internal float lookoutUntil;
        internal float searchUntil;
        internal int lastDamager=-1;
        internal readonly float[] damageTime;
        internal BattleMember(int slot,int side){
            index=slot;team=side;name=slot==0?"PLAYER":"NPC "+slot;
            damageTime=new float[ValleyPlayer.PatrolCapacity+1];
            for(int k=0;k<damageTime.Length;k++)damageTime[k]=-100;
        }
    }
    internal sealed class BattlePost {
        internal readonly string id;
        internal readonly Vector3 point;
        internal MatchLevelSite level;
        internal bool InBuilding=>level!=null&&level.Indoor;
        internal readonly int[] present;
        internal readonly List<int> neighbours=new();
        internal int owner=-1,lead=-1,sector,assigned;
        internal bool locked,disabled,contested,supply=true,parking=true,connected,home;
        internal float progress,radius,height=1.55f,idle,value=1;
        internal BattlePost(string label,Vector3 spot,float width,int count){
            id=label;point=spot;radius=width;present=new int[count];
        }
        internal int bikeLimit,vehicleLimit;
        internal bool ellipse;
        internal float interiorRadius;
        Vector3 eastScale,southScale;
        internal float EastExtent=>ellipse?1/eastScale.magnitude:radius;
        internal float SouthExtent=>ellipse?1/southScale.magnitude:radius;
        internal void Configure(ValleyStrategicLayout.Point marker,Vector3 north){
            if(marker==null)return;
            if(marker.radius>0)radius=marker.radius;
            if(marker.height>0)height=marker.height;
            if(marker.value>0)value=marker.value;
            supply=!marker.noSupply;
            // No implicit vehicle racks on maps with only infantry markers.
            // A zero in one column must not grant a slot in the other.
            bikeLimit=marker.noParking?0:Mathf.Clamp(marker.bikeLimit,0,2);
            vehicleLimit=marker.noParking?0:Mathf.Clamp(marker.vehicleLimit,0,2);
            parking=!marker.noParking&&(home||bikeLimit>0||vehicleLimit>0);
            float x=marker.radiusEast>0?marker.radiusEast:radius;
            float z=marker.radiusSouth>0?marker.radiusSouth:radius;
            radius=Mathf.Max(x,z);interiorRadius=Mathf.Min(x,z);
            ellipse=!Mathf.Approximately(x,z);
            if(ellipse){
                eastScale=Vector3.Cross(Vector3.up,north)/x;southScale=-north/z;
            }
        }
        internal bool Contains(Vector3 p){
            var delta=p-point;
            if(Mathf.Abs(delta.y)>height)return false;
            if(!ellipse){
                if(delta.x*delta.x+delta.z*delta.z>radius*radius)return false;
            }else{
                float e=Vector3.Dot(delta,eastScale),s=Vector3.Dot(delta,southScale);
                if(e*e+s*s>1.000001f)return false;
            }
            return level==null||level.Accepts(p);
        }
        // Positive progress always belongs to one faction. An ownership
        // change must cross neutral before a different faction can score.
        internal int Step(float dt,BattleRules rules){
            if(locked||disabled||home)return -1;
            int top=-1,best=0,second=0,total=0;
            for(int i=0;i<present.Length;i++){
                int n=present[i];total+=n;
                if(n>best){second=best;best=n;top=i;}else if(n>second)second=n;
            }
            contested=total>best;
            if(best==0){
                idle+=dt;
                if(rules.restoreAfter>0&&idle>rules.restoreAfter){
                    progress=Mathf.MoveTowards(progress,owner<0?0:1,dt/rules.capture);
                    if(progress==0)lead=-1;
                }
                return -1;
            }
            idle=0;if(best==second)return -1;
            float force=Mathf.Clamp(1+.32f*(best-second-1)-.16f*(total-best-second),.36f,2.5f);
            if(lead>=0&&lead!=top){
                progress=Mathf.Max(0,progress-force*dt/rules.neutral);
                if(progress>.00001f)return -1;
                bool changed=owner>=0;
                owner=lead=-1;progress=0;return changed?top*3+1:-1;
            }
            lead=top;
            bool defending=owner==top&&progress<.99999f;
            progress=Mathf.Min(1,progress+force*dt/rules.capture);
            if(progress<.99999f)return -1;
            progress=1;
            if(owner==top)return defending?top*3+2:-1;
            owner=top;return top*3;
        }
    }
}
