using UnityEngine;
using System;
using System.Collections.Generic;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal int MatchSlot=-1;
        internal void RefillMatchReserves(){
            // Patrol magazines already draw from an endless reserve on reload.
            // Refill only consumable items. Never skip a magazine change or
            // credit a supply bag for the infinite-ammunition option.
            if(patrolCase)patrolCase.Replenish();
            explosives?.Supply();
            saddleKit?.Supply();
        }
    }
    public sealed partial class ValleyStrategicView {
        internal static Func<string,int,bool> DeploymentAllowed;
        internal BattleRules Rules {get;private set;}
        internal bool Managed=>RunningSession&&Rules!=null;
        internal BattlePhase State {get;private set;}
        internal bool MatchLive=>Managed&&State is BattlePhase.Playing or BattlePhase.Overtime;
        internal bool MatchEnded=>Managed&&resultLocked;
        internal bool CombatBlocked=>Managed&&!MatchLive;
        internal int PlayerTeam=>Managed&&members!=null?members[0].team:Home=="NE HQ"?1:0;
        internal int TeamOf(ValleyCharacterDemo actor){
            if(!actor)return PlayerTeam;
            int key=actor.MatchSlot;
            if(Managed&&members!=null&&key>=0&&key+1<members.Length)return members[key+1].team;
            return actor.Rabbit==HomeRabbit?PlayerTeam:1-(PlayerTeam&1);
        }
        internal Color TeamTint(int side)=>side<0?Color.white:Managed&&sides!=null&&side<sides.Length?
            sides[side].tint:side==0?ValleyOsd.Cyan:new Color(1,.35f,.23f);
        // Live maps use the observer's friendly/hostile colours. Keep
        // faction colours stable on flags, in the film and in the report.
        Color TacticalTint(int side)=>side>=0&&Managed&&!MatchEnded&&Home!=null&&sides.Length==2?
            TeamTint(side==PlayerTeam?0:1):TeamTint(side);
        bool MapUnit(ValleyCharacterDemo unit){
            if(!Managed)return true;
            int i=unit.MatchSlot+1;
            if(i<1||i>Rules.Players||!Alive(i))return false;
            // Najin sees every live soldier. Never expose what they carry.
            if(NoAllies)return true;
            // A hidden flag must not remain trackable via its carrier's dot.
            int item=members[i].item;
            return item<0||members[i].team==PlayerTeam||item<cargo.Count&&cargo[item].visible;
        }
        bool MapSite(Site site,out BattlePost post){
            post=null;
            if(!Managed)return true;
            if(!site.available||!byLabel.TryGetValue(site.label,out post))return false;
            return post.home||(Home==null?Rules.Posts||Rules.mode==BattleKind.Territory:!post.disabled);
        }
        // A null actor is the local player. Never change NPC-to-NPC allegiance
        // or the side used for their own HQ navigation.
        internal bool Enemies(ValleyCharacterDemo a,ValleyCharacterDemo b)=>a!=b&&
            (TeamOf(a)!=TeamOf(b)||(!a||!b)&&NoAllies);
        internal bool MatchCanHit(ValleyCharacterDemo a,ValleyCharacterDemo b)=>MatchLive&&a!=b&&
            (Rules.friendlyFire||Enemies(a,b));
        internal int Ownership(string id)=>Managed&&byLabel.TryGetValue(id,out var p)?p.owner:
            scores.TryGetValue(id,out var s)&&s.owner!=0?s.owner>0?PlayerTeam:1-(PlayerTeam&1):-1;
        internal void MatchDrawMap(Rect rect,Func<Vector3,Vector2> project){
            if(!Managed||members==null||project==null)return;
            var old=GUI.color;
            if((Rules.mode is BattleKind.Tag or BattleKind.LastStanding)&&Rules.shrink&&Event.current.type==EventType.Repaint){
                var c=project(zoneCentre);
                var right=project(zoneCentre+Vector3.right*boundaryRadius)-c;
                var up=project(zoneCentre+Vector3.forward*boundaryRadius)-c;
                // Draw short marks clipped to both the inset map and expanded
                // chart, even if the circle's centre is outside the crop.
                GUI.color=new Color(1,.79f,.17f,.9f);
                int marks=rect.width>300?112:56;
                for(int step=0;step<marks;step++){
                    float a=step*2*Mathf.PI/marks;
                    var p=c+right*Mathf.Cos(a)+up*Mathf.Sin(a);
                    if(p.x<rect.x+1||p.x>rect.xMax-1||p.y<rect.y+1||p.y>rect.yMax-1)continue;
                    GUI.DrawTexture(new Rect(p.x-1,p.y-1,2,2),Texture2D.whiteTexture);
                }
                GUI.color=old;
            }
            if(Rules.Posts&&Event.current.type==EventType.Repaint){
                // Paint only the actual control ellipses. Capturing a marker
                // doesn't imply ownership of every building nearest to it.
                var saved=GUI.matrix;
                var east=Vector3.Cross(Vector3.up,layout.North);
                foreach(var p in objectives){
                    if(p.disabled||p.locked||p.owner<0||project==projectSurvey&&!ScopePost(p))continue;
                    var centre=project(p.point);
                    if(!rect.Contains(centre))continue;
                    float x=Vector2.Distance(centre,project(p.point+east*p.EastExtent));
                    float y=Vector2.Distance(centre,project(p.point-layout.North*p.SouthExtent));
                    if(x<3||y<3||centre.x-x<rect.x||centre.y-y<rect.y||centre.x+x>rect.xMax||centre.y+y>rect.yMax)continue;
                    var tint=TacticalTint(p.owner);
                    tint.a=p.contested?.14f:p.connected?.24f:.09f;
                    GUI.color=Color.white;
                    GUI.matrix=saved*Matrix4x4.TRS(centre,Quaternion.identity,new Vector3(x/y,1,1));
                    GUI.DrawTexture(new Rect(-y,-y,2*y,2*y),Texture2D.whiteTexture,ScaleMode.StretchToFill,
                        true,1,tint,0,y);
                    GUI.matrix=saved;
                }
            }
            if(Rules.mode==BattleKind.Territory&&grid!=null){
                for(int k=0;k<grid.Length;k++){
                    var cell=grid[k];
                    if(cell==null||cell.owner<0)continue;
                    var nw=layout.northWest+new Vector2(tilePixels.x*(k%tilesX),tilePixels.y*(k/tilesX));
                    var a=layout.World(nw);var b=layout.World(nw+tilePixels);
                    a.y=b.y=cell.point.y;
                    var left=project(a);var right=project(b);
                    var min=Vector2.Max(rect.min,Vector2.Min(left,right));
                    var max=Vector2.Min(rect.max,Vector2.Max(left,right));
                    if(max.x<=min.x||max.y<=min.y)continue;
                    var c=TacticalTint(cell.owner);c.a=cell.connected?.24f:.09f;
                    GUI.color=c;
                    GUI.DrawTexture(Rect.MinMaxRect(min.x,min.y,max.x,max.y),Texture2D.whiteTexture);
                }
            }
            foreach(var token in cargo){
                if(!token.visible)continue;
                var xy=project(token.position);
                if(!rect.Contains(xy))continue;
                GUI.color=token.team>=0?TacticalTint(token.team):ValleyOsd.Yellow;
                if(Rules.mode==BattleKind.TreasureHunt&&token.value>=3){
                    GUI.DrawTexture(new Rect(xy.x-6,xy.y-6,12,12),Texture2D.whiteTexture);
                    GUI.color=ValleyOsd.Blue;
                    GUI.DrawTexture(new Rect(xy.x-4,xy.y-4,8,8),Texture2D.whiteTexture);
                    GUI.color=ValleyOsd.Yellow;
                    GUI.DrawTexture(new Rect(xy.x-2,xy.y-2,4,4),Texture2D.whiteTexture);
                }else GUI.DrawTexture(new Rect(xy.x-4,xy.y-4,8,8),Texture2D.whiteTexture);
            }
            GUI.color=old;
            PlotAir(rect,project);
        }
        BattleSide[] sides;
        BattleMember[] members;
        readonly List<BattlePost> objectives=new();
        readonly Dictionary<string,BattlePost> byLabel=new();
        BattlePost[] basesByTeam;
        BattlePost[] grid;
        readonly List<BattleObject> cargo=new();
        internal sealed class BattleObject {
            internal Vector3 home,position;
            internal int team=-1,carrier=-1,value=1;
            internal bool visible=true,fromDrop;
            internal float timer;
            internal int signalTick=-1;
            internal Vector3 signal;
            internal Transform model,socket;
            internal ValleyCargoMount mount;
            internal Quaternion heading;
        }
        BattlePhase beforePause;
        BattleCause cause;
        int victor=-1,front,finalSector,orderCursor;
        bool resultLocked,firstSpawn,awaitingPlayer,skipCapture,aiStopped;
        float roundTime,abandoned,nextStrategy,nextRoster,nearEnd;
        double debt;
        // Count deciseconds instead of repeatedly adding a float to a 30+ min timer.
        int elapsedTicks,remainingTicks,extraTicks,holdTicks;
        float timeLeft {get=>remainingTicks*.1f;set=>remainingTicks=value>0?Mathf.Max(1,Mathf.RoundToInt(value*10)):0;}
        float overtime {get=>extraTicks*.1f;set=>extraTicks=Mathf.Max(0,Mathf.RoundToInt(value*10));}
        const double BattleInterval=.1;
        const float BattleStep=(float)BattleInterval;
        string matchWarning,news,lastCost;
        float newsUntil;
        int activePosts;
        internal float MatchTime=>roundTime;
        internal BattleMember Member(ValleyCharacterDemo a)=>members==null?null:!a?members[0]:
            a.MatchSlot>=0&&a.MatchSlot+1<members.Length?members[a.MatchSlot+1]:null;
        ValleyCharacterDemo Actor(int index)=>index>0&&index<=player.rivals.Length?player.rivals[index-1]:null;
        Vector3 Where(int index)=>index==0?player.transform.position:Actor(index)?Actor(index).Position:members[index].lastPosition;
        bool Alive(int index){
            var person=members[index];
            if(person.dead||person.removed||person.deployments==0||!Independent(index)&&sides[person.team].outOfPlay)return false;
            if(index==0)return player.Health>0&&!player.Rewinding&&!player.Staging&&!player.InRange;
            var n=Actor(index);
            return n&&n.isActiveAndEnabled&&!n.Fallen&&n.Health>0;
        }
        internal int InitialFunds=>Rules.OpeningFunds;
        internal int MatchStrength=>Rules.Players;
        internal int SlotTeam(int slot)=>members[slot+1].team;
        internal bool IsAway(int slot)=>SlotTeam(slot)!=PlayerTeam;
        internal bool IsRabbit(int slot)=>Rules.mode==BattleKind.Tag?SlotTeam(slot)==1:Rules.Individual?slot%2==1:SlotTeam(slot)==PlayerTeam?HomeRabbit:
            SlotTeam(slot)==(PlayerTeam^1)?!HomeRabbit:SlotTeam(slot)%2==1;
        internal bool EquipmentAllowed(string label,int kind,ValleyCharacterDemo driver=null){
            if(!ValleyBlock.Allows(label,kind))return false;
            if(DeploymentAllowed!=null&&!DeploymentAllowed(label,kind))return false;
            if(!Managed||kind==0)return true;
            if(resultLocked||!Rules.allowVehicles||(kind==1?!Rules.HasBikes:!Rules.HasVehicles))return false;
            var p=Member(driver);
            if(p==null||FootCourier(p.index)||p.item>=0&&!Rules.carrierRide)return false;
            if(Rules.mode==BattleKind.TotalWar&&!SupportAvailable(p.team,kind!=1))return false;
            return byLabel.TryGetValue(label,out var post)&&OffersBay(post,kind)&&
                (post.home?Home==null||basesByTeam[p.team]==post:post.owner==p.team&&SecuredDepot(post));
        }
        internal bool ActiveRival(int slot)=>Managed&&slot<Rules.Players&&!members[slot+1].removed;
        static bool IsHq(string id)=>id!=null&&id.EndsWith(" HQ",StringComparison.Ordinal);
        internal bool ReviewMatch=>BattleRules.Audit;
        internal string Unavailable=>matchWarning;
        void AppendMatchSites(){
            AppendLevelSites();
            if(!Managed||basesByTeam==null||Rules.Individual)return;
            foreach(var p in basesByTeam){
                if(p==null||Array.Exists(sites,s=>s.label==p.id))continue;
                Array.Resize(ref sites,sites.Length+1);
                sites[sites.Length-1]=new Site{label=p.id,ground=p.point,marker=p.point+Vector3.up*.3f,available=true};
            }
        }
        void ResetBattle(){
            ClearCommand();
            if(ValleyCitadel.Live)ValleyCitadel.Site.Horizon?.Stop();
            ClearAir();
            RestoreDeskPreview();
            foreach(var mat in objectiveMats)if(mat)Destroy(mat);
            objectiveMats.Clear();
            foreach(var item in cargo)if(item.model)Destroy(item.model.gameObject);
            cargo.Clear();objectives.Clear();byLabel.Clear();grid=null;
            ResetLevels();
            sides=null;members=null;basesByTeam=null;
            motorPool.Clear();wheelPool.Clear();expiredBikes.Clear();ResetCycleCounts();
            skirmishes.Clear();wrecks.Clear();actionText=null;actionUntil=0;
            Rules=null;resultLocked=false;firstSpawn=false;awaitingPlayer=false;
            bearKills=rabbitKills=0;
            EconomyReview=null;ResetFieldOrders();
            State=BattlePhase.Loading;
            matchWarning=null;skipCapture=false;aiStopped=false;
            if(deskSpeed!=1)Time.timeScale=1;
            deskSpeed=1;deskLens=0;debugMatch=debugSites=debugRoute=debugOrders=false;
            debugTeam=debugPost=0;debugStatus=null;deskZoneEnd=-1;StartHome=null;
            deskPads.Clear();deskPins=null;deskReleased=-1;deskLayersOnly=false;
            Array.Fill(inPost,-1);
            cause=BattleCause.None;victor=-1;
            news=lastCost=null;roundTime=timeLeft=overtime=abandoned=nextStrategy=nextRoster=nearEnd=newsUntil=0;
            elapsedTicks=holdTicks=0;debt=0;front=finalSector=orderCursor=activePosts=0;
            ResetPresentation();
        }
        bool PrepareBattle(){
            ResetBattle();
            // Legacy equipment and stress tests explicitly drive the existing
            // session clock. Only --match-review/--mode opts them into scoring.
            if((player.rideTest||BattleRules.Has("--index-review")||ManualClock)&&!BattleRules.Audit&&!BattleRules.Has("--opening-review"))return true;
            Rules=BattleRules.Settings();
            PrepareLedger();
            InstallLevels();
            int count=Rules.Individual?Rules.Players+1:Rules.teams;
            sides=new BattleSide[count];
            for(int i=0;i<count;i++)sides[i]=new BattleSide(i,Rules.tickets);
            members=new BattleMember[ValleyPlayer.PatrolCapacity+1];
            for(int i=0;i<members.Length;i++)members[i]=new BattleMember(i,0);
            var homes=new List<BattlePost>();
            foreach(var site in sites){
                if(!site.available)continue;
                var post=new BattlePost(site.label,site.ground,ControlRadius,count);
                post.home=IsHq(site.label);
                levelSites.TryGetValue(site.label,out post.level);
                post.Configure(post.level?.marker??Array.Find(layout.points,x=>x.id==site.label),layout.North);
                if(post.home)homes.Add(post);
                else{
                    objectives.Add(post);
                    // A floor is a valid infantry origin even though it can
                    // never issue a vehicle. It is absent from the street chart.
                    if(post.InBuilding){
                        if(post.level.redeploy)player.RegisterStoryOrigin(post.id,post.point);
                    }else if(post.parking)player.RegisterMatchBase(post.id,post.point,true);
                }
                byLabel[post.id]=post;
            }
            if(homes.Count<2)return Reject("TWO SAFE HEADQUARTERS REQUIRED");
            homes.Sort((a,b)=>a.id=="SW HQ"?-1:b.id=="SW HQ"?1:a.id=="NE HQ"?-1:b.id=="NE HQ"?1:string.CompareOrdinal(a.id,b.id));
            if((Rules.Posts||Rules.mode is BattleKind.TreasureHunt or BattleKind.Escort)&&
                objectives.Count==0&&Rules.mode!=BattleKind.Sandbox)return Reject("NO AVAILABLE OBJECTIVES");
            basesByTeam=new BattlePost[count];
            for(int i=0;i<count;i++){
                if(i<homes.Count||Rules.Individual){
                    basesByTeam[i]=homes[i%homes.Count];
                    if(i<homes.Count)homes[i].owner=homes[i].lead=i;
                }else{
                    // Additional headquarters use already surveyed open pads,
                    // never a capture point. Maximise distance to previous HQs.
                    float best=0;Vector3 pad=default;
                    foreach(var candidate in player.stations){
                        if(!layout.Contains(candidate)||!player.world.Map.Walkable(candidate))continue;
                        float min=float.PositiveInfinity;
                        for(int j=0;j<i;j++)min=Math.Min(min,(candidate-basesByTeam[j].point).sqrMagnitude);
                        foreach(var p in objectives)min=Math.Min(min,(candidate-p.point).sqrMagnitude);
                        if(min>best&&FindGround(candidate,true,out var safe)){best=min;pad=safe;}
                    }
                    // Not every map has surveyed stations away from its control sites.
                    // Sample the playable interior, then reject narrow or isolated high points.
                    for(int y=1;y<=7;y++)for(int x=1;x<=10;x++){
                        var seed=layout.World(Vector2.Lerp(layout.northWest,layout.southEast,0)+
                            Vector2.Scale(layout.southEast-layout.northWest,new Vector2(x/11f,y/8f)));
                        float distance=float.PositiveInfinity;
                        for(int j=0;j<i;j++)distance=Mathf.Min(distance,Vector3.ProjectOnPlane(seed-basesByTeam[j].point,Vector3.up).sqrMagnitude);
                        foreach(var p in objectives)distance=Mathf.Min(distance,Vector3.ProjectOnPlane(seed-p.point,Vector3.up).sqrMagnitude*1.7f);
                        if(distance<=Mathf.Max(best,1600)||!FindGround(seed,true,out var spot))continue;
                        int exits=0;
                        for(int k=0;k<8;k++){
                            if(Survey(spot+Quaternion.Euler(0,k*45,0)*Vector3.forward*7,out var test)&&
                                Mathf.Abs(test.y-spot.y)<1.6f&&player.world.Map.Walkable(test)&&
                                !player.world.Map.UnsafeBank(test)&&!player.world.Map.RiverAbove(test+Vector3.up*.14f))exits++;
                        }
                        if(exits>=5){best=distance;pad=spot;}
                    }
                    if(best<900)return Reject("NOT ENOUGH SEPARATED BASES");
                    var added=new BattlePost("T"+(i+1)+" HQ",pad,ControlRadius,count){home=true,owner=i,lead=i};
                    basesByTeam[i]=added;byLabel[added.id]=added;
                    player.RegisterMatchBase(added.id,pad);
                    Array.Resize(ref sites,sites.Length+1);
                    sites[sites.Length-1]=new Site{label=added.id,ground=pad,marker=pad+Vector3.up*.3f,available=true};
                }
                basesByTeam[i].progress=1;basesByTeam[i].connected=true;
            }
            PrepareStreets();
            SetSides(Mathf.Max(0,Rules.playerTeam));
            timeLeft=Rules.minutes*60;
            State=BattlePhase.Deployment;
            return true;
        }
        bool Reject(string reason){
            matchWarning=reason;Rules=null;Debug.LogWarning("MATCH unavailable "+reason);return false;
        }
        void SetSides(int local){
            if(Rules.Individual)local=0;
            members[0].team=local;
            for(int i=1;i<members.Length;i++){
                // Keep squad pairs intact. Reserve the local seat in the last wave only.
                int offset=Rules.LocalSeat&&i>Rules.Players-Rules.teams+1?1:0;
                members[i].team=Rules.Individual?i%sides.Length:(local+i-1+offset)%sides.Length;
                members[i].removed=i>Rules.Players;
            }
            ReserveCouriers();
        }
        void SelectHeadquarters(){
            if(!Managed)return;
            int local=Rules.playerTeam>=0?Rules.playerTeam:
                byLabel.TryGetValue(Home,out var basePost)&&basePost.owner>=0?basePost.owner:0;
            if(Rules.Individual&&Home!=basesByTeam[0].id){
                for(int i=0;i<basesByTeam.Length;i++)basesByTeam[i]=byLabel[i%2==0?Home:EnemyHome];
            }
            // No soldier yields a seat to Najin. Restore the full last wave
            // before mobilization without changing the saved rules preset.
            Rules.independentSeat=SoloMission;
            if(RandomInsertion)members[0].name="NAJIN";
            SetSides(local);
            if(Rules.mode==BattleKind.Tag){
                FieldUniform.Wear(local==0?FieldRole.Bear:FieldRole.Rabbit,player);
                for(int i=0;i<members.Length;i++)members[i].team=i==0?local:i==1?0:1;
            }
            SetupObjectives();
            if(ReviewMatch&&BattleRules.Has("--district-audit")&&!CheckDistrict())Debug.LogError("DISTRICT CHECK FAILED");
            PlanOpening();
            BeginApproachReview();
            player.opponentTempo=Rules.difficulty==0?.65f:Rules.difficulty==2?1.48f:1;
            player.pointsPerKill=Rules.killPoints;
            player.account.balance=InitialFunds;
            if(Rules.hour>=0)ValleyRoundClock.Synchronize(ValleyRoundClock.Start.Date.AddHours(Rules.hour),()=>roundTime);
        }
        // In Tag the live headquarters changes when a runner is caught.
        internal string StartHome{get;private set;}
        internal FieldRole StartRole{get;private set;}
        internal string StartKit{get;private set;}
        internal HouseKit StartVehicle{get;private set;}
        void BeginFighting(){
            if(!Managed)return;
            if(!firstSpawn){
                StartHome=Home;
                StartRole=FieldUniform.Role;
                StartKit=ticket==AirTicket.Buy?"airship":houseSelected?(kit.scout>0?"scout":"car"):cycleSelected?"bike":"foot";
                // Preserve the first vehicle for Restart without overwriting
                // later garage edits or changing the next unscripted rematch.
                StartVehicle=null;
                if(houseSelected){
                    var copy=new HouseKit();
                    if(kit.scout!=0)copy.ScoutSet(kit.scout);else copy.Preset(kit.hull,kit.tracks);
                    copy.main=kit.main;copy.flameScout=kit.flameScout;
                    copy.paint.Clear();
                    foreach(var color in kit.paint)copy.paint[color.Key]=color.Value;
                    StartVehicle=copy;
                }
                CheckStartPositions();
                AssignOpeningScouts();
                firstSpawn=true;State=BattlePhase.Playing;
                if(ValleyCitadel.Live)ValleyCitadel.Site.Horizon?.Begin(player.sound,
                    int.TryParse(BattleRules.Param("--campaign"),out int campaign)?campaign^17703:Environment.TickCount);
                var date=ValleyRoundClock.Now;
                ValleyRoundClock.Synchronize(date,()=>roundTime);
                Debug.Log($"MATCH started mode={Rules.mode} teams={sides.Length} npc={Rules.Players} posts={objectives.Count} base={Home}");
            }
            DeployMember(0,player.transform.position);
            // Foot deployment can finish after this frame's strategic update.
            // Publish both opening orders before the first on-foot repaint.
            if(command==null)UpdateCommand();
        }
        void MatchUpdate(){
            if(!Managed)return;
            DevInput();
            if(resultLocked){
                // A skipped film can finish before a fast rider has stopped.
                if(State==BattlePhase.Scoreboard)StopFleet(Mathf.Min(.075f,Time.unscaledDeltaTime));
                AdvanceFilm(Time.unscaledDeltaTime);return;
            }
            bool paused=MapPaused||!Active&&player.Paused;
            if(paused&&State!=BattlePhase.Paused){beforePause=State;State=BattlePhase.Paused;}
            if(!paused&&State==BattlePhase.Paused)State=beforePause;
            if(!MatchLive)return;
            Fly(Time.deltaTime);
            debt+=Time.deltaTime;
            UpdateCommand();
            AdvanceOrders();
        }
        void LateUpdate(){
            if(!MatchLive||MapPaused||player.Paused&&!Active)return;
            // Gather every death/damage event for this frame before deciding.
            bool trace=!ReferenceEquals(EntryTrace,null)&&EntryTrace&&EntryTrace.enabled;
            double begun=trace?Time.realtimeSinceStartupAsDouble:0;
            ReconcileRoster();
            AttendDeck();
            double reconciled=trace?Time.realtimeSinceStartupAsDouble:0;
            while(debt+1e-8>=BattleInterval&&MatchLive){
                debt-=BattleInterval;
                TickRound(BattleStep,trace);
            }
            FieldOrders();
            PresentConvoy();
            if(MatchLive&&ValleyCitadel.Live)ValleyCitadel.Site.Horizon?.Advance(roundTime+(float)debt);
            if(trace)EntryTrace.FinishFrame(begun,reconciled);
        }
        void TickRound(float dt,bool trace){
            roundTime=(float)(++elapsedTicks*BattleInterval);
            if(State==BattlePhase.Overtime)extraTicks++;
            else if(Rules.minutes>0&&remainingTicks>0)remainingTicks--;
            double begun=trace?Time.realtimeSinceStartupAsDouble:0;
            UpdateObjects(dt);
            double props=trace?Time.realtimeSinceStartupAsDouble:0;
            UpdatePosts(dt);
            double flags=trace?Time.realtimeSinceStartupAsDouble:0;
            if(roundTime>=nextRoster){
                nextRoster=roundTime+.5f;UpdateStatistics();FleetStatistics();
                if(Rules.unlimitedAmmo){
                    if(Alive(0))player.Equipment.SupplyLoadout();
                    for(int i=1;i<=Rules.Players;i++)if(Alive(i))Actor(i).RefillMatchReserves();
                }
            }
            double records=trace?Time.realtimeSinceStartupAsDouble:0;
            CheckWinner(dt);
            if(!MatchEnded)timeline?.Observe();
            if(trace)EntryTrace.TickCosts(begun,props,flags,records);
        }
    }
    public sealed partial class ValleyPlayer {
        internal int MatchOrigin(string id)=>baseLabels.IndexOf(id);
        internal void RegisterStoryOrigin(string id,Vector3 pad){
            int origin=RegisterMatchOrigin(id,pad);
            // A letter that moved upstairs must not keep the bike and
            // vehicle pads surveyed under the same label on the street.
            bays.RemoveAll(b=>b.site==origin);
            for(int k=postBase.Count-1;k>=0;k--)if(postBase[k]==origin){
                postBase.RemoveAt(k);stations.RemoveAt(k);
            }
        }
        internal int RegisterMatchOrigin(string id,Vector3 pad){
            int i=MatchOrigin(id);
            if(i<0){i=bases.Count;baseLabels.Add(id);bases.Add(pad);}
            else bases[i]=pad;
            return i;
        }
        internal void RegisterMatchBase(string id,Vector3 pad,bool forward=false){
            int i=RegisterMatchOrigin(id,pad);
            if(!forward&&bays.Exists(b=>b.site==i))return;
            // Forward posts reuse surveyed pads; an NPC must be able to leave
            // from the same depot that is offered to a human on the map.
            if(forward){
                for(int j=0;j<postBase.Count&&j<stations.Count;j++){
                    if(postBase[j]!=i)continue;
                    var p=stations[j];
                    if((p-pad).sqrMagnitude>15*15||Mathf.Abs(p.y-pad.y)>3.5f||
                        bays.Exists(b=>b.site==i&&(b.point-p).sqrMagnitude<9))continue;
                    bays.Add(new Bay{point=p,site=i});
                }
            }
            for(int k=0;k<12;k++){
                var lane=Quaternion.Euler(0,k*30,0)*Vector3.forward;
                if(!StrategicView.FindSpawn(pad+lane*9,out var slot)||(slot-pad).sqrMagnitude>225||
                    bays.Exists(b=>b.site==i&&(slot-b.point).sqrMagnitude<16)||!forward&&!ValleyHouseArmor.Room(slot,lane))continue;
                bays.Add(new Bay{point=slot,site=i});
            }
        }
    }
}
