using System;
using System.Collections.Generic;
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
        internal bool PreferScout(int cars,int scouts)=>(cars+1)*scoutShare>=scouts+.5f;
        internal bool PreferTracks(int armor,int tracked)=>(armor+1)*trackShare>=tracked+.5f;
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
        public int cyclePrice=600,scoutPrice=710,scoutTrim=30,scoutBurner=70,armorPrice=820,hullTrim=35,
            cannonUpgrade=130,rocketUpgrade=105,burnerUpgrade=45,trackUpgrade=140;
        internal static BattleRules Balance{get;private set;}=new BattleRules();
        public bool Individual=>mode==BattleKind.FreeForAll||mode==BattleKind.LastStanding&&individual;
        public bool Front=>mode is BattleKind.Breakthrough or BattleKind.Siege;
        public bool Tickets=>mode is BattleKind.Conquest or BattleKind.TotalWar or BattleKind.MultiFaction||Front;
        public bool Posts=>Tickets||mode==BattleKind.Sandbox;
        public bool HasVehicles=>allowVehicles&&vehicleShare>0;
        public bool HasBikes=>allowVehicles&&bikeShare>0;
        internal static string Title(BattleKind kind)=>kind switch {
            BattleKind.TotalWar=>"TOTAL WAR", BattleKind.TeamDeathmatch=>"TEAM DEATHMATCH",
            BattleKind.FreeForAll=>"FREE FOR ALL", BattleKind.CaptureTheFlag=>"CAPTURE THE FLAG",
            BattleKind.TreasureHunt=>"TREASURE HUNT", BattleKind.VehicleWarfare=>"VEHICLE WARFARE",
            BattleKind.LastStanding=>"LAST STANDING", BattleKind.MultiFaction=>"MULTI-FACTION WAR",
            _=>kind.ToString().ToUpperInvariant()
        };
        internal static BattleRules Preset(BattleKind kind){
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
        internal BattleRules Copy()=> (BattleRules)MemberwiseClone();
        internal bool LocalSeat=>balance&&npcs>0&&!Individual&&mode!=BattleKind.Tag;
        internal int Players=>Mathf.Clamp(npcs*teams-(LocalSeat?1:0),0,ValleyPlayer.PatrolCapacity);
        internal void Normalize(){
            teams=mode==BattleKind.MultiFaction?Mathf.Clamp(teams,3,8):2;
            npcs=Mathf.Clamp(npcs,mode==BattleKind.Sandbox?0:1,ValleyPlayer.PatrolCapacity/teams);
            playerTeam=Mathf.Clamp(playerTeam,-1,teams-1);
            difficulty=Mathf.Clamp(difficulty,0,2);
            respawn=Mathf.Clamp(respawn,0,60);carrierSpeed=Mathf.Clamp(carrierSpeed,.35f,1.25f);
            vehicleShare=Mathf.Clamp01(vehicleShare);bikeShare=Mathf.Clamp01(bikeShare);
            vehicleCooldown=Mathf.Clamp(vehicleCooldown,0,300);
            scoutShare=Mathf.Clamp01(scoutShare);trackShare=Mathf.Clamp01(trackShare);
            bleedMax=Mathf.Clamp(bleedMax,0,99);share=Mathf.Clamp(share,.1f,1);
            lives=Mathf.Max(1,lives);hold=Mathf.Max(1,hold);hour=Mathf.Clamp(hour,-1,23);
            minutes=Mathf.Clamp(minutes,0,180);target=Mathf.Max(1,target);tickets=Mathf.Max(1,tickets);
            capture=Mathf.Max(1,capture);neutral=Mathf.Max(1,neutral);movieSeconds=Mathf.Clamp(movieSeconds,4,24);
            gridSize=Mathf.Max(20,gridSize);overtimeLimit=Mathf.Clamp(overtimeLimit,5,900);
            grace=Mathf.Clamp(grace,0,60);restoreAfter=Mathf.Clamp(restoreAfter,0,300);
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
        internal static BattleRules Settings(){
            var r=Selection.Copy();
            string mode=Param("--mode");
            if(mode!=null&&Enum.TryParse(mode.Replace("-","").Replace("_",""),true,out BattleKind kind)&&Enum.IsDefined(typeof(BattleKind),kind))
                r=Preset(kind);
            if(int.TryParse(Param("--match-npcs"),out var n))r.npcs=n;
            if(int.TryParse(Param("--match-level"),out var level))r.difficulty=level;
            if(int.TryParse(Param("--match-teams"),out var teams))r.teams=teams;
            var tuning=Resources.Load<TextAsset>("ZulyMatchBalance");
            if(tuning){
                var local=r.Copy();
                try{JsonUtility.FromJsonOverwrite(tuning.text,r);}
                catch(ArgumentException e){Debug.LogWarning("MATCH balance defaults "+e.Message);}
                if(local.flagReturn!=30||local.customClocks)r.flagReturn=local.flagReturn;
                if(local.customClocks){
                    r.overtimeLimit=local.overtimeLimit;r.grace=local.grace;
                    r.restoreAfter=local.restoreAfter;r.sectorSeconds=local.sectorSeconds;
                    r.carrierSpeed=local.carrierSpeed;r.isolatedSeconds=local.isolatedSeconds;
                }
            }
            if(Audit){
                if(int.TryParse(Param("--match-minutes"),out int minutes))r.minutes=Mathf.Clamp(minutes,1,180);
                if(int.TryParse(Param("--match-tickets"),out int pool)&&r.Tickets)r.tickets=Mathf.Clamp(pool,10,5000);
                if(int.TryParse(Param("--match-target"),out int goal)&&!r.Tickets)r.target=Mathf.Clamp(goal,1,999);
                if(Has("--match-natural")&&Has("--match-watch"))r.balance=false;
                if(Has("--match-vanguard")){
                    if(int.TryParse(Param("--match-funds"),out int funds))r.vehicleCredit=r.startingCredit=Mathf.Clamp(funds,0,10000);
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
        internal float tickets,held,vehicles=10,supplies=100,dominance;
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
            captures,neutralized,guards,vehicles,repairs,recoveries,deliveries,supply,carries,goals,points;
        internal float footDistance,bikeDistance,carDistance,transport,riding,alive,contribution,lastDeploy,respawnAt;
        internal string name;
        internal bool dead,removed;
        internal int item=-1,task=-1;
        internal int dashes=2,pulses=2;
        internal float tagCooldown,dashUntil,slowUntil;
        internal BattleDuty duty;
        internal Vector3 lastPosition;
        internal float nextOrder,nextDefense,nextPing,lastRescue;
        internal int searchSite=-1,approachSite=-1,bypassSite=-1;
        internal float bestGap,progressAt,bypassUntil;
        internal int diversions;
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
        internal void Configure(ValleyStrategicLayout.Point marker,Vector3 north,bool supportBays){
            if(marker==null)return;
            if(marker.radius>0)radius=marker.radius;
            if(marker.height>0)height=marker.height;
            if(marker.value>0)value=marker.value;
            supply=!marker.noSupply;parking=!marker.noParking;
            if(parking&&(supportBays||marker.bikeLimit>0||marker.vehicleLimit>0)){
                bikeLimit=Mathf.Clamp(marker.bikeLimit,1,2);vehicleLimit=Mathf.Clamp(marker.vehicleLimit,1,2);
            }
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
            if(!ellipse)return delta.x*delta.x+delta.z*delta.z<=radius*radius;
            float e=Vector3.Dot(delta,eastScale),s=Vector3.Dot(delta,southScale);
            return e*e+s*s<=1.000001f;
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
