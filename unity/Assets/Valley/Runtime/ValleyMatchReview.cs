using System;
using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        internal float ExtendedClockBudget=>(Rules.Front?finalSector:
            Rules.mode==BattleKind.Escort&&escortRoute!=null?escortRoute.Length:0)*
            (Mathf.Max(0,Rules.sectorSeconds)+Rules.overtimeLimit);
        internal bool FreshMatch=>MatchLive&&!resultLocked&&firstSpawn&&members[0].deployments==1&&
            !members[0].dead&&members[0].deaths==0&&filmTime==0&&!filmOpen&&boardRanks.Count==0&&
            player.view.enabled&&!strategic.enabled&&Time.timeScale>0&&!player.Paused&&!AudioListener.pause;
        internal bool ReviewReady(out int active){
            active=0;
            if(!Managed||members==null||!firstSpawn)return false;
            for(int i=1;i<=Rules.Players;i++)if(members[i].deployments>0)active++;
            return active>=Rules.Players;
        }
        internal void ReviewStats(){
            foreach(var side in sides)Debug.Log($"MATCH TEAM side={side.id} points={side.points} alive={side.alive} remain={side.remaining} tickets={side.tickets:F1} kills={side.kills} deaths={side.deaths} posts={side.posts} area={side.area} lost={side.outOfPlay}");
            foreach(var p in objectives)Debug.Log($"MATCH POST {p.id} owner={p.owner} lead={p.lead} progress={p.progress:F2} sector={p.sector} locked={p.locked} contested={p.contested} linked={p.connected}");
            int checkedPaths=0,blocked=0,detours=0;
            for(int i=1;i<=Rules.Players;i++){
                var actor=Actor(i);
                detours+=members[i].diversions;
                if(!actor)continue;
                checkedPaths+=actor.directChecks;blocked+=actor.blockedTriggers;
            }
            Debug.Log($"MATCH ORDERS triggerChecks={checkedPaths} rejected={blocked} diversions={detours}");
            int snipers=0,sentinels=0;
            for(int i=1;i<=Rules.Players;i++){
                var a=Actor(i);if(!a||!a.Sharpshooter)continue;
                snipers++;if(members[i].duty==BattleDuty.Sniper)sentinels++;
                Debug.Log($"MATCH SNIPER {i} gun={a.patrolEagle.field} role={members[i].duty} pos={a.Position} goal={a.raidGoal} hits={members[i].hits} shots={members[i].shots}");
            }
            if(Rules.mode==BattleKind.VehicleWarfare){
                for(int side=0;side<sides.Length;side++){
                    int scout=0,tracked=0,wheel=0,bike=0;
                    for(int i=1;i<=Rules.Players;i++){
                        if(members[i].team!=side||!Alive(i))continue;
                        var unit=Actor(i);if(!unit)continue;
                        if(unit.patrolBike&&unit.patrolBike.Pilot==unit)bike++;
                        var hull=unit.armor;
                        if(!hull)continue;
                        if(hull.Scout){if(hull.places[0].actor==unit)scout++;}
                        else if(hull.npc==unit){if(hull.TrackDrive)tracked++;else wheel++;}
                    }
                    Debug.Log($"MATCH POOL side={side} bike={bike} scout={scout} tracked={tracked} wheel={wheel} scoutPct={100*Rules.scoutShare:F0} trackPct={100*Rules.trackShare:F0}");
                }
            }
            Debug.Log($"MATCH SESSION t={roundTime:F1} fleet={motorPool.Count} bicycles={wheelPool.Count} tokens={cargo.Count} cells={playableArea} sniper={snipers} perch={sentinels} difficulty={Rules.difficulty} tempo={player.opponentTempo:F2}");
        }
        internal bool ReviewDiscipline(){
            bool spectator=BattleRules.Has("--match-watch")&&BattleRules.Has("--match-natural");
            int requested=Rules.Players;
            bool fits=player.HasPatrolSlots(requested)&&roster.Length>=requested&&members.Length>requested&&inPost.Length>requested;
            for(int i=0;fits&&i<=requested;i++)fits=members[i]!=null&&members[i].damageTime.Length>requested&&members[i].team>=0&&members[i].team<sides.Length;
            Debug.Log($"MATCH CAPACITY ok={fits} max={ValleyPlayer.PatrolCapacity} npc={requested} total={requested+(spectator?0:1)} sides={sides.Length} perSide={Rules.npcs} localSeat={Rules.LocalSeat}");
            if(!fits)return false;
            if(ValleyBlock.Active){
                bool connected=streets!=null&&streets.Connected();
                Debug.Log($"MATCH STREETS loaded={streets!=null} connected={connected}");
                if(!connected)return false;
            }
            if(Rules.LocalSeat||spectator)foreach(var s in sides){
                int slots=0;
                for(int i=spectator?1:0;i<=Rules.Players;i++)if(members[i].team==s.id&&!members[i].removed)slots++;
                if(slots!=Rules.npcs){Debug.LogError($"MATCH unbalanced side={s.id} slots={slots} expected={Rules.npcs}");return false;}
            }
            var probe=new BattlePost("UNIT",Vector3.zero,8,3);
            var rules=new BattleRules{capture=1,neutral=1};
            probe.present[0]=1;probe.present[1]=1;
            if(probe.Step(1,rules)!=-1||!probe.contested||probe.owner!=-1||probe.progress!=0)return false;
            probe.present[1]=0;
            if(probe.Step(1,rules)!=0||probe.owner!=0||probe.Step(1,rules)!=-1)return false;
            probe.present[0]=0;probe.present[2]=2;
            if(probe.Step(1,rules)!=7||probe.owner!=-1||probe.progress!=0)return false;
            if(probe.Step(1,rules)!=6||probe.owner!=2||probe.Step(1,rules)!=-1)return false;
            if(probe.Contains(new Vector3(1,6,0)))return false;
            if(Rules.mode==BattleKind.Territory&&(grid==null||playableArea<=0))return false;
            if(BattleRules.Has("--match-land")&&(!IsLand||!ReviewLand()))return false;
            if(BattleRules.Has("--match-stairs")&&!ReviewStairs())return false;
            if(Rules.mode==BattleKind.Escort&&(cargo.Count!=1||routeLength<=0))return false;
            if(Rules.mode==BattleKind.CaptureTheFlag&&cargo.Count!=sides.Length)return false;
            if(Rules.mode==BattleKind.TreasureHunt&&cargo.Count==0)return false;
            if(Rules.mode==BattleKind.MultiFaction&&sides.Length<3)return false;
            return true;
        }
        // Exercise capture, cut, relink, and expiry on this map's true adjacency
        // graph. Swap in scratch cells, never write player stats or score.
        bool ReviewLand(){
            var original=grid;var visits=touching;var first=firstSpawn;
            var links=new int[grid.Length];
            Array.Fill(links,-1);
            var pending=new System.Collections.Generic.Queue<int>();
            int root=tileHome[PlayerTeam];
            if(root<0)return false;
            pending.Enqueue(root);links[root]=root;
            while(pending.Count>0){
                int k=pending.Dequeue();
                foreach(int j in grid[k].neighbours){
                    if(grid[j].home||links[j]>=0)continue;
                    links[j]=k;pending.Enqueue(j);
                }
            }
            foreach(var p in objectives){
                int target=CellAt(p.point);
                if(target<0||links[target]<0||links[target]==root||DeploymentAllowed!=null&&!DeploymentAllowed(p.id,0))continue;
                try{
                    firstSpawn=true;
                    grid=new BattlePost[original.Length];touching=new bool[grid.Length];
                    for(int i=0;i<grid.Length;i++){
                        var old=original[i];if(old==null)continue;
                        var copy=grid[i]=new BattlePost(old.id,old.point,old.radius,sides.Length){home=old.home,owner=old.home?old.owner:-1};
                        copy.neighbours.AddRange(old.neighbours);copy.value=0;
                    }
                    for(int i=target;i!=root;i=links[i]){
                        var tile=grid[i];tile.present[PlayerTeam]=1;
                        if(tile.Step(Rules.capture,Rules)!=PlayerTeam*3)return false;
                        tile.present[PlayerTeam]=0;
                    }
                    RefreshGrid();
                    int cut=links[target];
                    var bridge=grid[cut];var outpost=grid[target];
                    bool Open()=>MatchCanSpawn(p.id,PlayerTeam,false)&&!SupplyCut(p.point);
                    bool active=Open();
                    bridge.owner=bridge.lead=-1;bridge.progress=0;RefreshGrid();
                    bool blocked=!MatchCanSpawn(p.id,PlayerTeam,false)&&SupplyCut(p.point)&&!outpost.connected;
                    AgeLand(Rules.isolatedSeconds*.6f);
                    bridge.owner=bridge.lead=PlayerTeam;bridge.progress=1;RefreshGrid();
                    bool restored=Open()&&outpost.value==0;
                    bridge.owner=bridge.lead=-1;bridge.progress=0;RefreshGrid();
                    outpost.contested=true;
                    AgeLand(Rules.isolatedSeconds-.2f);
                    bool retained=outpost.owner==PlayerTeam&&!outpost.contested;
                    AgeLand(.21f);
                    bool expired=outpost.owner<0&&!MatchCanSpawn(p.id,PlayerTeam,false);
                    Debug.Log($"MATCH LAND site={p.id} home={root} cut={cut} tile={target} active={active} blocked={blocked} restored={restored} retained={retained} expired={expired}");
                    return active&&blocked&&restored&&retained&&expired;
                }finally{
                    grid=original;touching=visits;firstSpawn=first;RefreshGrid();
                }
            }
            Debug.LogError("MATCH LAND no reachable forward site for isolation drill");
            return false;
        }
        internal void ReviewEnd(string method){
            if(MatchEnded)return;
            Debug.Log($"MATCH INJECT method={method} mode={Rules.mode} t={roundTime:F1}");
            switch(method){
                case "clock":Rules.overtime=false;Rules.minutes=1;timeLeft=.04f;break;
                case "depletion":
                    if(!Rules.Tickets||Rules.Front){Debug.LogError("MATCH simultaneous ticket review needs symmetric ticket mode");return;}
                    foreach(var s in sides)s.tickets=0;
                    break;
                case "buzzer":
                    if(Rules.mode!=BattleKind.Breakthrough){Debug.LogError("MATCH final capture review needs Breakthrough");return;}
                    front=finalSector;
                    foreach(var post in objectives){
                        post.locked=post.sector!=front;
                        post.contested=false;post.owner=post.lead=0;post.progress=1;
                        SyncPost(post);
                    }
                    Rules.minutes=1;timeLeft=.04f;
                    break;
                case "lastpair":{
                    if(Rules.mode!=BattleKind.LastStanding||!Alive(0)){Debug.LogError("MATCH lastpair requires survivors");return;}
                    Rules.lives=2;Rules.overtimeSpawn=false;Extend();
                    int active=0;
                    for(int k=1;k<members.Length;k++){
                        if(!Alive(k))continue;
                        active++;var unit=Actor(k);
                        for(int pulse=0;pulse<10&&unit.Health>0;pulse++)unit.ZoneLoss();
                    }
                    player.FireDamage(10000);
                    Debug.Log($"MATCH LASTPAIR tick={elapsedTicks} players={1+active} lives={Rules.lives} ot={State}");
                    break;
                }
                case "down":
                    player.FireDamage(10000);Rules.overtime=false;Rules.minutes=1;timeLeft=.04f;
                    break;
                case "tickets":
                    if(!Rules.Tickets){Debug.LogError("MATCH not a ticket mode");return;}
                    foreach(var s in sides)if(s.id!=(Rules.Front?1:PlayerTeam))s.tickets=0;
                    break;
                case "score":sides[PlayerTeam].points=Rules.target+100;break;
                case "overtime":
                    Rules.minutes=1;timeLeft=.04f;Rules.overtime=true;Rules.overtimeLimit=3;
                    foreach(var s in sides)s.points=0;
                    break;
                case "sector":
                    if(!Rules.Front){Debug.LogError("MATCH not a sector mode");return;}
                    foreach(var p in objectives)if(!p.locked){p.owner=p.lead=0;p.progress=1;}
                    break;
                case "win":Finish(PlayerTeam,BattleCause.Manual);break;
                case "loss":Finish((PlayerTeam+1)%sides.Length,BattleCause.Manual);break;
                case "draw":Finish(-1,BattleCause.Manual);break;
                default:Finish(Leader(),BattleCause.Manual);break;
            }
        }
        internal bool ValidateEnding(string method,bool overtimeSeen){
            if(!MatchEnded||State!=BattlePhase.Scoreboard||ResultSummary==null||boardRanks.Count!=Rules.Players+(stage==Stage.Observing?0:1))return false;
            var local=members[0];
            int hp=player.Health,points=local.points,shots=local.shots,hits=local.hits,oldWinner=victor;
            string lockedReport=ResultSummary;
            player.FireDamage(1);Reward(local,1,"LOCK TEST");Shot(null);Contact(null,null,1);
            Finish((PlayerTeam+1)%sides.Length,BattleCause.Manual);
            bool locked=hp==player.Health&&points==local.points&&shots==local.shots&&hits==local.hits&&
                oldWinner==victor&&lockedReport==ResultSummary;
            Debug.Log($"MATCH LOCK protected={locked} hp={hp} score={points} team={oldWinner} cause={cause}");
            if(!locked)return false;
            if(Rules.Individual&&victor>=0){
                Debug.Log($"MATCH RANK winner={victor} rank={ranks[victor]} side={sideRanks[0].id} points={sides[victor].points}");
                if(ranks[victor]!=1||sideRanks[0].id!=victor)return false;
            }
            if(!Rules.cinema)return true;
            int outside=0;
            foreach(var p in byLabel.Values){
                var view=strategic.WorldToViewportPoint(p.point);
                if(view.x<0||view.y<0||view.x>1||view.y>1||view.z<strategic.nearClipPlane||view.z>strategic.farClipPlane)outside++;
            }
            Debug.Log($"MATCH FRAME outside={outside} height={strategic.transform.position.y:F1} fov={strategic.fieldOfView:F1} aspect={strategic.aspect:F2} far={strategic.farClipPlane:F0} cut={filmCut} overhead={filmOverhead} awards={honors.Count} snap={ResultSummary}");
            if(outside>0||!strategic.enabled||player.view.enabled||!filmSignal||!filmOpen)return false;
            return method switch{
                "win"=>victor==PlayerTeam,"loss"=>victor>=0&&victor!=PlayerTeam,"draw"=>victor<0,
                "overtime"=>overtimeSeen,"tickets"=>cause==BattleCause.Tickets,
                "depletion"=>cause==BattleCause.Tickets&&victor<0,
                "buzzer"=>cause==BattleCause.Sector&&victor==0&&timeLeft<=.0001f,
                "lastpair"=>player.Health<=0&&local.dead&&victor<0&&cause==BattleCause.LastSurvivor&&
                    Array.TrueForAll(sides,s=>s.remaining==0)&&Array.Exists(members,m=>m.index>0&&m.dead),
                "down"=>player.Health<=0&&local.dead&&cause==BattleCause.TimeLimit,
                "score"=>cause==BattleCause.TargetScore,"clock"=>cause==BattleCause.TimeLimit,_=>true
            };
        }
        internal bool ReviewTab(int page){boardPage=page;return page<3||honors.Count>0;}
    }

    public sealed partial class ValleyTape {
        IEnumerator ReviewBattle(string folder){
            Application.runInBackground=true;
            player.rideTest=true;
            bool full=BattleRules.Has("--match-natural"),watch=full&&BattleRules.Has("--match-watch");
            bool seeded=int.TryParse(BattleRules.Param("--campaign"),out var seed);
            if(full&&int.TryParse(BattleRules.Param("--match-seed-step"),out var step)){
                seed=unchecked(seed+step*auditRound);seeded=true;
            }
            if(seeded)UnityEngine.Random.InitState(seed);
            float play=int.TryParse(BattleRules.Param("--match-seconds"),out var seconds)?Mathf.Clamp(seconds,1,7200):12;
            string how=BattleRules.Param("--match-end")??"manual";
            var snapshot=new WaitForEndOfFrame();
            bool screens=!BattleRules.Has("--match-no-images");
            int pending=0;
            IEnumerator AfterImage(string label,int frame,double clock,double startWall,double done,double grab,double encode,double write){
                yield return null;
                double postMs=(Time.realtimeSinceStartupAsDouble-done)*1000;
                double interval=(Time.unscaledTimeAsDouble-clock)*1000;
                double wall=(Time.realtimeSinceStartupAsDouble-startWall)*1000;
                Debug.Log(FormattableString.Invariant($"MATCH CAPTURE image={label} frame={frame} next={Time.frameCount} intervalMs={interval:F2} captureToNextMs={wall:F2} readMs={grab:F2} pngMs={encode:F2} diskMs={write:F2} totalMs={grab+encode+write:F2} afterMs={postMs:F2}"));
                --pending;
            }
            void Save(string name){
                if(!screens)return;
                string label=(auditRound>0?"Replay-"+auditRound+"-":"")+"Match-"+name;
                int f=Time.frameCount;
                double clock=Time.unscaledTimeAsDouble,startWall=Time.realtimeSinceStartupAsDouble,grab=0,encode=0,write=0;
                SaveIndexFrame(folder,label,null,(key,t)=>{
                    double ms=(Time.realtimeSinceStartupAsDouble-t)*1000;
                    if(key.EndsWith("Capture",StringComparison.Ordinal))grab=ms;
                    else if(key.EndsWith("Encode",StringComparison.Ordinal))encode=ms;
                    else write=ms;
                });
                ++pending;
                StartCoroutine(AfterImage(label,f,clock,startWall,Time.realtimeSinceStartupAsDouble,grab,encode,write));
            }
            void Fail(string stage){Debug.LogError("MATCH FAIL "+stage);Application.Quit(1);}
            BattleRules.Selection=BattleRules.Settings();
            var rules=BattleRules.Selection;
            if(full){
                foreach(var flag in new[]{"--match-depot","--match-sight","--match-occupy","--match-rate","--match-pass-drill","--match-token","--match-remote","--match-desk","--match-end","--match-start","--match-team3","--match-interior","--match-scope","--match-redeploy","--match-board-flow","--match-tag","--match-land"}){
                    if(BattleRules.Has(flag)){Fail("incompatible natural match argument "+flag);yield break;}
                }
                if(rules.mode==BattleKind.Sandbox||rules.minutes<=0||watch&&(rules.Individual||rules.mode==BattleKind.Tag)){
                    Fail("no clock or asymmetric spectator mode");yield break;
                }
                if(seconds<=0)play=rules.minutes*60+rules.overtimeLimit+60;
                Debug.Log($"MATCH NATURAL CONFIG run={auditRound} seed={seed} seeded={seeded} cutoff={play} watch={watch}");
            }
            bool resumed=boardCommand is >=0 and <=2;
            if(boardCommand>=0){
                if(ValleyBlock.Active!=nextUpper){Fail("next map choice");yield break;}
                if(!resumed){
                    var expected=boardCommand==3?Page.Match:boardCommand==4?Page.Battle:Page.Title;
                    if(page!=expected){Fail("menu choice "+page+" expected "+expected);yield break;}
                    if(screens){yield return snapshot;Save("00-Menu-"+boardCommand);}
                }
            }
            if(!resumed){
                Open(Page.Match);
                if(screens){yield return snapshot;Save("00-Rules");}
                Open(Page.Battle);player.StartValley(false);
            }
            yield return null;
            var field=player.StrategicView;
            if(!field||!field.Managed){Fail("not managed");yield break;}
            var role=BattleRules.Has("--bear")?FieldRole.Bear:BattleRules.Has("--najin")?FieldRole.Najin:FieldRole.Rabbit;
            if(boardCommand!=0)field.PickRole(role);
            bool north=BattleRules.Has("--north-east");
            if(full&&BattleRules.Has("--match-flip")&&auditRound%2==1)north=!north;
            string home=north?"NE HQ":"SW HQ";
            if(BattleRules.Has("--match-team3"))home="T3 HQ";
            bool layoutOK=true;
            if(screens){
                yield return snapshot;Save("01-Select");
                if(boardCommand!=0)layoutOK=field.CheckBayMap();
            }
            if(BattleRules.Has("--match-entry")&&!full)
                field.EntryTrace=field.gameObject.AddComponent<ValleyEntryReview>();
            string initial=BattleRules.Param("--match-start");
            if(boardCommand!=0&&!field.SelectDeployment(home,initial)){Fail("select "+home+" "+initial);yield break;}
            float timeout=Time.realtimeSinceStartup+75;
            while(field.Active&&Time.realtimeSinceStartup<timeout)yield return null;
            if(field.Active||!player.view.enabled||!field.MatchLive){Fail("deploy "+field.State);yield break;}
            double workStart=Time.realtimeSinceStartupAsDouble;
            if(field.EntryTrace)field.EntryTrace.Ground();
            player.EndPhone(false);
            bool ok=field.ReviewDiscipline()&&field.ReviewIssued(initial)&&field.ReviewGeometry()&&layoutOK;
            if(BattleRules.Has("--match-tag"))ok&=field.ReviewTagTools();
            if(boardCommand>=0){
                bool reset=field.FreshMatch&&field.Home==(boardCommand==0?expectedBase:home)&&
                    (boardCommand!=0||field.StartRole==expectedRole&&field.StartKit==expectedKit);
                Debug.Log($"MATCH RESET pass={reset} cmd={boardCommand} map={MatchMapName} home={field.Home} role={field.StartRole} kit={field.StartKit} t={field.MatchTime:F1}");
                ok&=reset;
            }
            if(BattleRules.Has("--match-team3"))ok&=field.PlayerTeam==2;
            if(BattleRules.Has("--match-desk")){
                foreach(int mode in new[]{1,2,0}){
                    ok&=field.ReviewDesk(mode);
                    yield return null;
                    if(screens){yield return snapshot;Save("02-Desk-"+mode);}
                }
            }
            if(field.EntryTrace)field.EntryTrace.Training(Time.realtimeSinceStartupAsDouble-workStart);
            if(screens){yield return snapshot;Save("02-Ground");}
            if(screens&&BattleRules.Has("--survey-review")){
                field.OpenSurvey=true;yield return null;yield return snapshot;Save("02-Tactical");field.OpenSurvey=false;
            }
            int active=0;
            bool overtimeSeen=false;
            float nextLog=30;
            if(full&&seconds<=0)play+=field.ExtendedClockBudget;
            timeout=Time.realtimeSinceStartup+Mathf.Max(60,play*4);
            float lastAdvance=Time.realtimeSinceStartup,lastTime=field.MatchTime;
            var monitor=full?new ValleyStrategicView.NaturalAudit(field,auditRound,watch):null;
            while(!field.MatchEnded&&Time.realtimeSinceStartup<timeout){
                monitor?.Frame();
                if(full){
                    if(field.MatchTime>lastTime){lastAdvance=Time.realtimeSinceStartup;lastTime=field.MatchTime;}
                    else if(Time.realtimeSinceStartup-lastAdvance>40)break;
                }
                if(!full&&field.MatchTime>=nextLog){field.ReviewStats();nextLog+=30;}
                if(field.MatchTime>=play&&(field.ReviewReady(out active)||field.MatchTime>=play+15))break;
                if(field.State==BattlePhase.Overtime)overtimeSeen=true;
                yield return null;
            }
            monitor?.Report();
            bool deployed=field.ReviewReady(out active);
            if(full&&!field.MatchEnded){
                field.ReviewStats();Fail("natural timeout t="+field.MatchTime);yield break;
            }
            Debug.Log($"MATCH QA mode={field.Rules.mode} map={MatchMapName} active={active}/{field.Rules.Players} t={field.MatchTime:F2} rules={ok}");
            ok&=deployed&&(field.MatchEnded||field.MatchTime>=play);
            field.ReviewStats();
            if(screens&&!full){yield return snapshot;Save("03-Live");}
            if(int.TryParse(BattleRules.Param("--match-climb"),out int climb)){
                if(full){Fail("use a separate climb review");yield break;}
                yield return field.ReviewClimb(climb,screens?Save:null);
                ok&=field.ClimbPassed;
            }
            if(BattleRules.Has("--match-pass-drill")){
                yield return field.PassDrill(screens?Save:null);
                ok&=field.PassReviewOK;
            }
            if(BattleRules.Has("--match-occupy")){
                yield return field.ReviewOccupancy(Save);
                ok&=field.OccupancyPass;
            }
            if(BattleRules.Has("--match-token")){
                yield return field.ReviewToken(Save);
                ok&=field.TokenPass;
            }
            if(BattleRules.Has("--match-sight")){
                yield return field.ReviewSight(Save);
                ok&=field.ReviewSightOK;
            }
            if(BattleRules.Has("--match-remote")){
                yield return field.ReviewRemote();
                ok&=field.ReviewRemotePass;
            }
            var depot=BattleRules.Param("--match-depot");
            if(depot!=null){
                yield return field.ReviewDepot(depot,screens?Save:null);
                ok&=field.ReviewDepotOK;
                if(screens){yield return snapshot;Save("03-Depot");}
                if(BattleRules.Has("--match-passenger")){
                    yield return field.ReviewPassenger(screens?Save:null);
                    ok&=field.ReviewDepotOK;
                }
            }
            if(initial=="phone"){
                player.BeginPhone(false,1);
                yield return new WaitForSecondsRealtime(1.6f);
                ok&=player.PhoneActive;
                if(screens){yield return snapshot;Save("03-Phone");}
            }
            if(BattleRules.Has("--match-redeploy")){
                yield return field.ReviewDepot("observer");
                if(!field.ReviewDepotOK||field.MatchEnded){Fail("redeploy view");yield break;}
                timeout=Time.realtimeSinceStartup+45;
                while(!field.ReadyToRedeploy&&!field.MatchEnded&&Time.realtimeSinceStartup<timeout)yield return null;
                ok&=field.ReadyToRedeploy;
                Debug.Log($"MATCH REDEPLOY ready={field.ReadyToRedeploy} t={field.MatchTime:F2}");
                if(screens){yield return snapshot;Save("03-Redeploy");}
            }
            bool indoors=BattleRules.Has("--match-interior"),scope=BattleRules.Has("--match-scope");
            if(indoors||scope){
                if(field.MatchEnded||field.Active||player.Car||player.Bicycle){Fail("expected live foot soldier");yield break;}
                if(indoors)ok&=field.ReviewShelter();
                if(scope)ok&=field.ReviewScope();
                if(screens){yield return snapshot;Save("03-Origin");}
                if(scope)ok&=player.Equipment.UsingScope;
            }
            bool natural=field.MatchEnded;
            if(!natural)field.ReviewEnd(how);
            if(how=="sector"){
                yield return new WaitForSecondsRealtime(.5f);
                field.ReviewStats();
                if(!field.MatchEnded)field.ReviewEnd("manual");
            }
            timeout=Time.realtimeSinceStartup+12;
            while(!field.MatchEnded&&Time.realtimeSinceStartup<timeout){
                if(field.State==BattlePhase.Overtime)overtimeSeen=true;
                yield return null;
            }
            if(!field.MatchEnded){Fail("no result "+field.State);yield break;}
            float locked=field.MatchTime;
            var summary=field.ResultSummary;
            float duration=field.Rules.movieSeconds;
            float[] captures={.93f,duration*.29f,duration*.46f,duration*.73f,duration+1,duration+2.63f,duration+3.58f};
            int frame=0;
            timeout=Time.realtimeSinceStartup+duration*5+30;
            while(field.State!=BattlePhase.Scoreboard&&Time.realtimeSinceStartup<timeout){
                if(screens&&frame<captures.Length&&field.FilmTime>=captures[frame]){
                    yield return snapshot;Save("04-Film-"+frame);frame++;
                }
                yield return null;
            }
            ok&=field.ValidateEnding(natural?"natural":how,overtimeSeen);
            ok&=field.LensReviewOK();
            ok&=Mathf.Approximately(locked,field.MatchTime)&&summary==field.ResultSummary;
            if(screens)for(int i=0;i<4;i++)if(field.ReviewTab(i)){
                yield return null;yield return snapshot;Save("05-Board-"+i);
            }
            Debug.Log($"MATCH QA {(ok?"PASS":"FAIL")} mode={field.Rules.mode} result={field.Outcome} reason={field.MatchReason} overtime={overtimeSeen} natural={natural} locked={locked:F1}");
            if(pending!=0)yield return null;
            ContinueReview(ok);
        }
    }
}
