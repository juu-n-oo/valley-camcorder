using System;
using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        internal float ExtendedClockBudget=>(Rules.Front?finalSector:
            Rules.mode==BattleKind.Escort&&escortRoute!=null?checkpointCount:0)*
            (Mathf.Max(0,Rules.sectorSeconds)+Rules.overtimeLimit);
        internal bool FreshMatch=>MatchLive&&!resultLocked&&firstSpawn&&members[0].deployments==1&&
            !members[0].dead&&members[0].deaths==0&&filmTime==0&&!filmOpen&&boardRanks.Count==0&&
            player.view.enabled&&!strategic.enabled&&Time.timeScale>0&&!player.Paused&&!AudioListener.pause;
        internal bool ReviewBalance(){
            var test=new BattleRules();
            bool loaded=test.ApplyBalance("{\"bikeWreckValue\":2,\"trackWreckValue\":9,\"transportMeters\":87.5,\"defenseCooldown\":12,\"serviceCooldown\":11,\"cyclePrice\":700,\"startingCredit\":400}")==null
                &&test.WreckValue(1)==2&&test.WreckValue(5)==9&&test.transportMeters==87.5f
                &&test.defenseCooldown==12&&test.serviceCooldown==11&&test.BasePrice(1)==700&&test.DefaultCredit==400;
            bool invalid=test.ApplyBalance("{\"bikeWreckValue\":0,\"trackWreckValue\":null,\"transportMeters\":-2,\"cyclePrice\":\"4\",\"defenseCooldown\":true,\"scoutWreckValue\":7,\"mode\":12}")!=null
                &&test.WreckValue(1)==1&&test.WreckValue(5)==5&&test.WreckValue(2)==7&&test.transportMeters==125
                &&test.defenseCooldown==20&&test.serviceCooldown==18&&test.cyclePrice==600&&test.mode==BattleKind.Conquest;
            bool duplicate=test.ApplyBalance("{\"cyclePrice\":900,\"cyclePrice\":700}")!=null&&test.cyclePrice==600;
            bool syntax=test.ApplyBalance("{\"cyclePrice\":999,")!=null&&test.cyclePrice==600&&test.WreckValue(2)==2;
            test.SetOpeningFunds(900);
            bool missing=test.ApplyBalance(null)==null&&test.DefaultCredit==350&&test.OpeningFunds==900;
            var menu=BattleRules.MenuPreset(Rules.mode);
            bool consistent=menu.DefaultCredit==Rules.DefaultCredit;
            for(int k=1;k<=3;k++)consistent&=menu.BasePrice(k)==Rules.BasePrice(k);
            for(int k=1;k<=5;k++)consistent&=menu.WreckValue(k)==Rules.WreckValue(k);
            bool pass=loaded&&invalid&&duplicate&&syntax&&missing&&consistent;
            Debug.Log(FormattableString.Invariant($"MATCH BALANCE pass={pass} valid={loaded} invalid={invalid} duplicate={duplicate} malformed={syntax} missing={missing} menu={consistent} start={Rules.DefaultCredit} cycle={Rules.cyclePrice} transportM={Rules.transportMeters:F1}"));
            return pass;
        }
        // Isolated rule checks. Never alter the live teams, wallets, objective timers or result.
        internal bool ReviewLedger(){
            if(!Rules.Tickets){Debug.LogError("MATCH LEDGER requires a ticket mode.");return false;}
            var a=new BattleSide(0,240);
            var b=new BattleSide(1,240);
            for(int i=0;i<876;i++)a.ChargeControl(1,7,3);
            for(int i=0;i<292;i++)b.ChargeControl(3,7,3);
            float equal=(float)(240d-876d*3/70);
            bool tied=a.tickets==equal&&b.tickets==equal&&CompareSides(a,b)==0;
            a.heldTicks=1;
            bool held=CompareSides(a,b)>0&&CompareSides(b,a)<0;
            b.posts=1;held&=CompareSides(a,b)<0;
            a.ShiftTickets(-1);a.ShiftTickets(10);a.ShiftTickets(-10);
            bool manual=a.tickets==(float)(239d-876d*3/70);
            a.tickets=0;a.ShiftTickets(10);
            manual&=a.tickets==10;
            for(int i=0;i<20;i++)a.ChargeControl(2,5,3);
            for(int i=0;i<30;i++)a.ChargeControl(1,7,1.5f);
            bool changed=a.tickets==(float)(10d-120d/50-45d/70);
            var c=new BattleSide(0,240);
            for(int i=1;i<4000;i++)c.ChargeControl(1,5,3);
            float last=c.tickets;
            c.ChargeControl(1,5,3);
            bool emptied=last>0&&c.tickets==0;
            var d=new BattleSide(1,2800);
            for(int i=0;i<18000;i++)d.ChargeControl(1,7,3);
            bool longRun=d.tickets==(float)(2800d-54000d/70);
            bool ok=tied&&held&&manual&&changed&&emptied&&longRun;
            Debug.Log(FormattableString.Invariant($"MATCH LEDGER pass={ok} same={tied} balance={equal:F5} hold={held} shifts={manual} rate={changed} finalTick={emptied} beforeZero={last:F4} long={longRun} remaining={d.tickets:F5}"));
            return ok;
        }
        internal bool ReviewReady(out int active){
            active=0;
            if(!Managed||members==null||!firstSpawn)return false;
            for(int i=1;i<=Rules.Players;i++)if(members[i].deployments>0)active++;
            return active>=Rules.Players;
        }
        internal void ReviewStats(){
            if(Rules.Individual){
                int deployed=0,lost=0,close=0;
                float nearest=float.PositiveInfinity;
                for(int i=0;i<=Rules.Players;i++){
                    var me=members[i];if(me.deployments==0)continue;
                    deployed++;if(me.firstLoss>=0&&me.firstLoss<=3)lost++;
                    for(int j=0;j<i;j++){
                        var rival=members[j];if(rival.deployments==0)continue;
                        float gap=Vector3.Distance(me.openingPosition,rival.openingPosition);
                        nearest=Mathf.Min(nearest,gap);
                        if(gap<8.9f)close++;
                    }
                }
                Debug.Log($"MATCH INDIVIDUAL entries={deployed} nearestM={nearest:F2} closePairs={close} lostIn3s={lost}");
            }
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
            if(streets!=null)Debug.Log($"MATCH STREETS routed={streets.guided} blockedCell={streets.miss} rejectedPad={streets.ignored} opened={LocalGaps}/{GapChecks} closeTurn={streets.closeTurn} closeAim={streets.closeAim} closeInside={streets.closeInside}");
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
            if(sides.Length==2&&(TacticalTint(PlayerTeam)!=TeamTint(0)||TacticalTint(PlayerTeam^1)!=TeamTint(1))){
                Debug.LogError("MATCH MAP inconsistent friendly and hostile colours");return false;
            }
            if(ValleyBlock.HasRoutes){
                bool connected=StreetAccess();
                Debug.Log($"MATCH STREETS loaded={streets!=null} connected={connected}");
                if(!connected)return false;
            }
            if(Rules.LocalSeat||spectator||SoloMission&&Rules.balance)foreach(var s in sides){
                int slots=0;
                for(int i=spectator||SoloMission?1:0;i<=Rules.Players;i++)if(members[i].team==s.id&&!members[i].removed)slots++;
                if(slots!=Rules.npcs){Debug.LogError($"MATCH unbalanced side={s.id} slots={slots} expected={Rules.npcs}");return false;}
            }
            if((Rules.mode==BattleKind.MultiFaction||BattleRules.Has("--match-aid"))&&!SupportKitsBalanced())return false;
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
            if(BattleRules.Has("--match-supply")&&(Rules.mode!=BattleKind.TotalWar||!AuditSupplyRoutes()))return false;
            if(BattleRules.Has("--match-stairs")&&!ReviewStairs())return false;
            if(Rules.mode==BattleKind.Escort){
                if(cargo.Count!=1||routeLength<=0||escortRoute.Length<2)return false;
                for(int i=0;i<escortRoute.Length;i++)if(escortCheckpoint[i]&&
                    (escortMeters[i]<30||basesByTeam[0].Contains(escortRoute[i])||basesByTeam[1].Contains(escortRoute[i])))return false;
            }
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
                    // Exercise the actual dispatch function against scratch
                    // orders on the authored terrain, preserving the live roster.
                    bool plans=true;
                    var trial=new BattleMember[12];
                    for(int j=0;j<trial.Length;j++)trial[j]=new BattleMember(j,PlayerTeam);
                    foreach(var cell in grid)if(cell!=null&&!cell.home){
                        cell.owner=cell.lead=-1;cell.progress=0;cell.connected=cell.contested=false;
                    }
                    int exits=0;
                    foreach(int k in grid[root].neighbours)if(!grid[k].home)exits++;
                    var used=new System.Collections.Generic.HashSet<int>();
                    foreach(var person in trial){
                        int goal=LandOrder(person,-1,root,grid[root].point,trial);
                        plans&=goal>=0&&!grid[goal].home&&grid[root].neighbours.Contains(goal);
                        if(goal>=0)used.Add(goal);
                        person.task=goal;
                    }
                    plans&=exits>0&&used.Count==exits;
                    Debug.Log($"MATCH LAND ORDERS root={root} team={PlayerTeam} reachable={exits} chosen={used.Count} orders={trial.Length} pass={plans}");
                    Debug.Log($"MATCH LAND site={p.id} home={root} cut={cut} tile={target} active={active} blocked={blocked} restored={restored} retained={retained} expired={expired}");
                    return active&&blocked&&restored&&retained&&expired&&plans;
                }finally{
                    grid=original;touching=visits;firstSpawn=first;RefreshGrid();
                }
            }
            Debug.LogError("MATCH LAND no reachable forward site for isolation drill");
            return false;
        }
        // Script the occupants only. The regular 10 Hz winner check advances
        // each sector and must award the final result without a manual finish.
        internal bool ReviewFrontOK{get;private set;}
        internal IEnumerator ReviewFront(){
            ReviewFrontOK=false;
            if(!Rules.Front||front!=0||!MatchLive||objectives.Count==0)yield break;
            bool stopped=aiStopped,paused=skipCapture;
            aiStopped=skipCapture=true;
            IEnumerator Tick(){
                int tick=elapsedTicks;
                float end=Time.realtimeSinceStartup+8;
                while(MatchLive&&elapsedTicks==tick&&Time.realtimeSinceStartup<end)yield return null;
            }
            try{
                while(MatchLive){
                    var gate=objectives.Find(p=>!p.locked&&!p.disabled);
                    if(gate==null)yield break;
                    int old=front,tick=elapsedTicks;
                    bool last=old==finalSector,siege=last&&Rules.mode==BattleKind.Siege;
                    foreach(var p in objectives){
                        if(p.disabled)continue;
                        if(p.locked!=(p.sector!=old)||p.sector<old&&p.owner!=0)yield break;
                        if(p.locked)continue;
                        Array.Clear(p.present,0,p.present.Length);p.present[0]=1;
                        p.owner=p.lead=0;p.progress=1;p.contested=false;SyncPost(p);
                    }
                    CountFront();
                    // Start a partial final hold in Siege, then interrupt it.
                    if(siege){
                        yield return Tick();
                        if(holdTicks<=0||MatchEnded)yield break;
                    }
                    gate.contested=true;gate.present[1]=1;SyncPost(gate);
                    yield return Tick();
                    if(!MatchLive||front!=old||holdTicks!=0||elapsedTicks==tick)yield break;
                    gate.contested=false;gate.present[1]=0;SyncPost(gate);
                    int start=elapsedTicks,left=remainingTicks;
                    float balance=sides[0].tickets;
                    if(last){
                        float end=Time.realtimeSinceStartup+(siege?Rules.hold*4:0)+12;
                        while(MatchLive&&Time.realtimeSinceStartup<end)yield return null;
                        int required=siege?Mathf.CeilToInt(Rules.hold*10):1;
                        ReviewFrontOK=MatchEnded&&victor==0&&cause==BattleCause.Sector&&elapsedTicks-start==required;
                        Debug.Log($"MATCH FRONT FINAL pass={ReviewFrontOK} sector={front} ticks={elapsedTicks-start}/{required} winner={victor} reason={cause}");
                        yield break;
                    }
                    yield return Tick();
                    int paid=Rules.sectorTickets;
                    int bonus=Rules.minutes>0?Rules.sectorSeconds*10:0;
                    bool moved=MatchLive&&front>old&&gate.locked&&gate.owner==0&&
                        activePosts>0&&sides[1].posts==activePosts&&sides[0].posts==0&&
                        Mathf.Approximately(sides[0].tickets,balance+paid)&&
                        (Rules.minutes==0||remainingTicks==left+bonus-(elapsedTicks-start));
                    Debug.Log($"MATCH FRONT pass={moved} from={old} to={front} sites={activePosts} tickets={sides[0].tickets-balance:F1}/{paid} bonusTicks={remainingTicks-left+elapsedTicks-start}/{bonus}");
                    if(!moved)yield break;
                }
            }finally{aiStopped=stopped;skipCapture=paused;}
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
                case "win":Finish(PlayerTeam,BattleCause.Manual);break;
                case "loss":Finish((PlayerTeam+1)%sides.Length,BattleCause.Manual);break;
                case "draw":Finish(-1,BattleCause.Manual);break;
                default:Finish(Leader(),BattleCause.Manual);break;
            }
        }
        bool ValidateFleetAtRest(){
            int mounted=0,cars=0,crew=0,protectedBikes=0;
            float reverse=0,bikeSpeed=0,carSpeed=0,drift=0;
            bool safe=true;
            foreach(var entry in wheelPool){
                var b=entry.Key;if(!b||!b.gameObject.activeInHierarchy)continue;
                // Exercise the real part-damage entry point after recording ends.
                // The owner must still be able to dismount for cleanup.
                var frame=b.Part("frame");
                if(frame&&frame.Health>0){
                    float hp=frame.Health;
                    b.PartHit(frame,1,frame.transform.position,Vector3.zero);
                    safe&=b.MatchField==this&&frame.Health==hp;
                    protectedBikes++;
                }
                if(!b.Pilot&&!b.Rider||!b.Ready||b.Dismounting)continue;
                mounted++;reverse=Mathf.Max(reverse,b.ReverseAge);
                bikeSpeed=Mathf.Max(bikeSpeed,Mathf.Abs(b.Speed));
                var seat=b.Pilot?b.Pilot.Figure:b.Rider.transform;
                if(seat)drift=Mathf.Max(drift,Vector3.Distance(seat.position,b.transform.position));
            }
            foreach(var entry in motorPool){
                var v=entry.Key;if(!v||!v.MatchDriverReady||!v.gameObject.activeInHierarchy)continue;
                cars++;carSpeed=Mathf.Max(carSpeed,Mathf.Abs(v.Speed));
                if(v.Scout){
                    foreach(var s in v.places)if(s.Settled){
                        var seat=s.human?player.transform:s.actor.Figure;
                        if(seat)drift=Mathf.Max(drift,Vector3.Distance(seat.position,v.PositionInCar(s)));
                        crew++;
                    }
                }else{
                    var seat=v.Human?player.transform:v.npc.Figure;
                    if(seat)drift=Mathf.Max(drift,Vector3.Distance(seat.position,v.Rider));
                    crew++;
                }
            }
            // Gravity still acts on a rolling, airborne or damaged bicycle.
            // Test the actual walking command separately from wheel velocity.
            safe&=reverse<.01f&&drift<.5f&&(!Rules.cinema||carSpeed<.05f);
            Debug.Log($"MATCH HALT protectedBikes={protectedBikes} mounted={mounted} reverseS={reverse:F2} bikeMps={bikeSpeed:F2} cars={cars} crew={crew} carMps={carSpeed:F2} driftM={drift:F3} pass={safe}");
            return safe;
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
            if(!locked||!startsStable||!ValidateFleetAtRest())return false;
            bool spans=true;
            foreach(var m in boardRanks){
                spans&=m.alive>=0&&m.alive<=roundTime+.01f;
                if(m.deployments==1&&!m.dead&&!m.removed)spans&=Math.Abs(m.alive-(roundTime-m.lastDeploy))<.01f;
            }
            if(!spans){Debug.LogError("MATCH LEDGER invalid life span");return false;}
            if(Rules.mode is BattleKind.CaptureTheFlag or BattleKind.TreasureHunt){
                int peak=0,awarded=0,count=0;
                foreach(var m in boardRanks)peak=Math.Max(peak,m.reclaimed);
                foreach(var h in honors)if(h.title=="환경미화상"){count++;awarded=h.winner.reclaimed;}
                bool valid=Rules.certificates&&peak>0?count==1&&awarded==peak:count==0;
                Debug.Log($"MATCH RETURNS best={peak} awarded={awarded} certificates={count} pass={valid}");
                if(!valid)return false;
            }
            if(Rules.mode==BattleKind.MultiFaction){
                int retired=0,ghosts=0;
                foreach(var m in boardRanks){
                    if(Independent(m.index)||!sides[m.team].outOfPlay)continue;
                    retired++;
                    if(!m.dead||(m.index==0?player.Car||player.Bicycle:Actor(m.index)))ghosts++;
                }
                foreach(var p in objectives)if(p.lead>=0&&sides[p.lead].outOfPlay||p.owner>=0&&sides[p.owner].outOfPlay)ghosts++;
                Debug.Log($"MATCH RETIRE count={retired} ghosts={ghosts} spans={spans}");
                if(ghosts!=0||method=="tickets"&&retired==0)return false;
            }
            if(SoloMission){
                int place=1;
                foreach(var m in boardRanks)if(m.frags>local.frags)place++;
                bool mission=local.frags==bearKills+rabbitKills&&ranks[0]==place&&
                    ResultSummary.Contains(NajinResult)&&Outcome!="VICTORY"&&Outcome!="DEFEAT";
                Debug.Log($"MATCH HUNT RESULT kills={local.frags} bear={bearKills} rabbit={rabbitKills} rank={ranks[0]} outcome={Outcome} pass={mission}");
                if(!mission)return false;
            }
            if(Rules.Individual&&victor>=0){
                Debug.Log($"MATCH RANK winner={victor} rank={ranks[victor]} side={sideRanks[0].id} points={sides[victor].points}");
                if(ranks[victor]!=1||sideRanks[0].id!=victor)return false;
            }
            bool outcome=method switch{
                "win"=>victor==PlayerTeam,"loss"=>victor>=0&&victor!=PlayerTeam,"draw"=>victor<0,
                "overtime"=>overtimeSeen,"tickets"=>cause==BattleCause.Tickets,
                "depletion"=>cause==BattleCause.Tickets&&victor<0,
                "sector"=>ReviewFrontOK&&cause==BattleCause.Sector&&victor==0,
                "buzzer"=>cause==BattleCause.Sector&&victor==0&&timeLeft<=.0001f,
                "lastpair"=>player.Health<=0&&local.dead&&victor<0&&cause==BattleCause.LastSurvivor&&
                    Array.TrueForAll(sides,s=>s.remaining==0)&&Array.Exists(members,m=>m.index>0&&m.dead),
                "down"=>player.Health<=0&&local.dead&&cause==BattleCause.TimeLimit,
                "score"=>cause==BattleCause.TargetScore,"clock"=>cause==BattleCause.TimeLimit,_=>true
            };
            if(!Rules.cinema)return outcome;
            int outside=0;
            foreach(var p in byLabel.Values){
                var view=strategic.WorldToViewportPoint(p.point);
                if(view.x<0||view.y<0||view.x>1||view.y>1||view.z<strategic.nearClipPlane||view.z>strategic.farClipPlane)outside++;
            }
            Debug.Log($"MATCH FRAME outside={outside} height={strategic.transform.position.y:F1} fov={strategic.fieldOfView:F1} aspect={strategic.aspect:F2} far={strategic.farClipPlane:F0} cut={filmCut} overhead={filmOverhead} awards={honors.Count} snap={ResultSummary}");
            if(outside>0||!strategic.enabled||player.view.enabled||!filmSignal||!filmOpen)return false;
            return outcome;
        }
        internal bool TagTurnOK{get;private set;}
        // The review positions two walkers and a player in a surveyed lane.
        // Actual input filtering, pulse rules, sight, tag distance and the next
        // 10 Hz match ticks handle all pursuer selection and team changes.
        internal IEnumerator ReviewTagTurn(Action<string> save){
            TagTurnOK=false;
            if(!MatchLive||Rules.mode!=BattleKind.Tag||PlayerTeam!=1||!Alive(0)||
                Active||player.Car||player.Bicycle||Rules.npcs<2||members[0].tagCooldown>roundTime){
                Debug.LogError("MATCH TAG TURN needs NE runner on foot, --match-npcs 3 --match-seconds 5");yield break;
            }
            int chase=0,run=0;
            for(int i=1;i<=Rules.Players;i++)if(Alive(i)&&Actor(i).ReviewObserver){
                if(members[i].team==0)chase=i;
                else run=i;
            }
            if(chase==0||run==0){Debug.LogError("MATCH TAG TURN no foot pair");yield break;}
            var a=Actor(chase);var b=Actor(run);
            var pursuer=members[chase];var runner=members[run];
            var savedA=new Pose(a.Figure.position,a.Figure.rotation);
            var savedB=new Pose(b.Figure.position,b.Figure.rotation);
            var savedPlayer=player.transform.position;float yaw=player.transform.eulerAngles.y;
            int points=sides[0].points,goals=pursuer.goals,live=sides[0].alive,free=sides[1].alive;
            int credit=pursuer.points,health=player.Health,stock=members[0].pulses;
            bool stopped=aiStopped,moved=false;
            try{
                aiStopped=true;DeskCamera(2);
                int n=player.stations.Count;
                bool found=false;
                Vector3 origin=default,axis=layout.North,far=default,near=default,contact=default,last=default;
                for(int i=0;i<n+160&&!found;i++){
                    if(i%7==0)yield return null;
                    var seed=i<n?player.stations[i]:zoneCentre+Quaternion.Euler(0,i*137.51f,0)*layout.North*(8+(i-n)*.8f);
                    if(!FindGround(seed,true,out origin)||!IsolatedRoad(origin)||
                        (origin-zoneCentre).sqrMagnitude>boundaryRadius*boundaryRadius*.6f)continue;
                    for(int j=0;j<12;j++){
                        axis=Quaternion.Euler(0,j*30,0)*layout.North;
                        if(!OpenPass(origin,axis,5,out far,out _)||!Survey(origin+axis*2.6f,out near)||
                           !Survey(origin+axis*1.04f,out contact)||!Survey(far-axis*1.04f,out last)||
                           (far-origin).sqrMagnitude>35||(origin-contact).sqrMagnitude>1.44f||(far-last).sqrMagnitude>1.44f||
                           a.CanopyBlocked(origin+Vector3.up*.77f,near+Vector3.up*.7f)||
                           ClosedToControl(origin+Vector3.up*.74f,far+Vector3.up*.74f)||!PassCamera(origin,far,axis,-1))continue;
                        found=true;break;
                    }
                }
                if(!found||deskLens!=2){Debug.LogError("MATCH TAG TURN no clear lane");yield break;}
                var forward=Quaternion.LookRotation(axis);var reverse=Quaternion.LookRotation(-axis);
                a.Figure.SetPositionAndRotation(origin,forward);b.Figure.SetPositionAndRotation(near,reverse);
                player.Warp(far,reverse.eulerAngles.y);moved=true;Physics.SyncTransforms();
                a.ClearContact();b.ClearContact();
                pursuer.lastPosition=a.Position;runner.lastPosition=b.Position;members[0].lastPosition=Where(0);
                var key=new ValleyPlayer.Controls{aim=true};
                FilterBattleKeys(ref key);
                bool pulse=!key.aim&&members[0].pulses==stock-1&&PaceScale(a)<.7f&&
                    !TagTool(members[0],false)&&!MayAttack(null)&&!MayAttack(a);
                var first=ChooseOrder(pursuer,a,out var range);
                a.Order(first,pursuer.duty,range);
                bool seen=pursuer.tagPursuit==run&&pursuer.duty==BattleDuty.Intercept&&
                    (first-near).sqrMagnitude<.01f&&b.Rabbit&&player.Allied(b)&&!player.Allied(a);
                if(save!=null){yield return new WaitForEndOfFrame();save("03-Tag-Runners");}
                // The target moves behind the chaser between observations.
                // The remembered point must not advance through the blind side.
                a.Figure.rotation=reverse;b.Figure.position=contact;Physics.SyncTransforms();
                var recalled=ChooseOrder(pursuer,a,out _);
                bool memory=pursuer.tagPursuit==run&&(recalled-near).sqrMagnitude<.01f;
                float end=Time.realtimeSinceStartup+4;
                while(MatchLive&&runner.team==1&&Time.realtimeSinceStartup<end)yield return null;
                bool npc=runner.team==0&&!b.Rabbit&&runner.duty==BattleDuty.Intercept&&runner.tagPursuit<0&&
                    pursuer.tagPursuit<0&&!Enemies(a,b)&&Enemies(null,b)&&!player.Allied(b)&&
                    MapUnit(b)&&TacticalTint(TeamOf(b))==TeamTint(1)&&sides[0].alive==live+1&&sides[1].alive==free-1&&
                    pursuer.goals==goals+1&&sides[0].points==points+1;
                if(save!=null){yield return new WaitForEndOfFrame();save("03-Tag-Chaser");}
                a.Figure.SetPositionAndRotation(last,forward);Physics.SyncTransforms();
                end=Time.realtimeSinceStartup+4;
                while(MatchLive&&PlayerTeam==1&&Time.realtimeSinceStartup<end)yield return null;
                bool local=PlayerTeam==0&&FieldUniform.Role==FieldRole.Bear&&Home==basesByTeam[0].id&&
                    StartHome==basesByTeam[1].id&&StartRole==FieldRole.Rabbit&&
                    !Enemies(null,b)&&player.Allied(b)&&TacticalTint(TeamOf(b))==TeamTint(0)&&
                    !TagTool(members[0],false)&&TagPrompt().StartsWith("CHASER")&&player.Health==health&&
                    sides[0].alive==live+2&&sides[1].alive==free-2;
                int tick=elapsedTicks;end=Time.realtimeSinceStartup+4;
                while(MatchLive&&elapsedTicks==tick&&Time.realtimeSinceStartup<end)yield return null;
                bool once=MatchLive&&elapsedTicks>tick&&pursuer.goals==goals+2&&sides[0].points==points+2&&
                    pursuer.points==credit+2*Rules.objectivePoints;
                TagTurnOK=pulse&&seen&&memory&&npc&&local&&once;
                Debug.Log($"MATCH TAG TURN pass={TagTurnOK} pulse={pulse} seen={seen} memory={memory} npc={npc} local={local} once={once} goals={pursuer.goals-goals} score={pursuer.points-credit} first={StartHome} current={Home}");
                DeskCamera(0);hudFresh=0;
                if(save!=null){yield return null;yield return new WaitForEndOfFrame();save("03-Tag-Turn");}
            }finally{
                if(moved&&MatchLive){
                    a.Figure.SetPositionAndRotation(savedA.position,savedA.rotation);
                    b.Figure.SetPositionAndRotation(savedB.position,savedB.rotation);
                    player.Warp(savedPlayer-Vector3.up*.025f,yaw);Physics.SyncTransforms();
                    pursuer.lastPosition=a.Position;runner.lastPosition=b.Position;members[0].lastPosition=Where(0);
                    pursuer.nextOrder=runner.nextOrder=0;
                }
                DeskCamera(0);aiStopped=stopped;
            }
        }
        internal bool SnapshotReviewOK{get;private set;}
        internal IEnumerator ReviewSnapshot(System.Action<string> save){
            SnapshotReviewOK=false;
            if(!MatchEnded||State!=BattlePhase.Scoreboard||deskSnapshot)yield break;
            int ticks=elapsedTicks,remaining=remainingTicks,extra=extraTicks,rank=ranks[0],count=boardRanks.Count;
            int points=members[0].points,hp=player.Health,page=boardPage;
            string report=ResultSummary;
            var position=strategic.transform.position;
            bool opened=ToggleSnapshot()&&deskSnapshot&&!debugMatch&&!CanEditRoster;
            // Live controls remain inert after the result is sealed.
            DeskClock(60);
            yield return null;
            if(save!=null&&opened){yield return new WaitForEndOfFrame();save("05-Snapshot");}
            bool closed=!ToggleSnapshot()&&!deskSnapshot;
            SnapshotReviewOK=opened&&closed&&MatchEnded&&State==BattlePhase.Scoreboard&&
                boardPage==page&&elapsedTicks==ticks&&remainingTicks==remaining&&extraTicks==extra&&
                report==ResultSummary&&boardRanks.Count==count&&ranks[0]==rank&&members[0].points==points&&
                player.Health==hp&&Vector3.Distance(position,strategic.transform.position)<.01f;
            Debug.Log($"MATCH SNAPSHOT pass={SnapshotReviewOK} opened={opened} closed={closed} size={count} rank={rank} ticks={ticks}");
        }
        internal bool ReviewTab(int page){boardPage=page;return page<3||honors.Count>0;}
    }

    public sealed partial class ValleyTape {
        // Only the optional battle photographer uses this path. The measured
        // moment must stay on its original frame, but the PNG and disk I/O
        // need not run in the render loop. At most the first objective, hit
        // and elimination can be outstanding in one round.
        sealed class BattlePicture {
            readonly string name,path;
            readonly int frame,width,height;
            readonly bool topFirst;
            RenderTexture surface;
            System.Threading.Tasks.Task job;
            string failure;

            internal BattlePicture(string folder,string label){
                name=label;
                path=System.IO.Path.Combine(folder,label+".png");
                frame=Time.frameCount;width=Screen.width;height=Screen.height;
                topFirst=SystemInfo.graphicsUVStartsAtTop;
                double start=Time.realtimeSinceStartupAsDouble;
                try{
                    surface=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(surface);
                    UnityEngine.Rendering.AsyncGPUReadback.Request(surface,0,TextureFormat.RGBA32,ReadPixels);
                }catch(Exception e){
                    if(surface)RenderTexture.ReleaseTemporary(surface);
                    surface=null;
                    failure=e.Message;
                }
                Debug.Log($"MATCH READBACK image={name} frame={frame} w={width} h={height} submitMs={(Time.realtimeSinceStartupAsDouble-start)*1000:F3}");
            }
            void ReadPixels(UnityEngine.Rendering.AsyncGPUReadbackRequest request){
                double start=Time.realtimeSinceStartupAsDouble;
                try{
                    if(request.hasError)throw new InvalidOperationException("GPU readback failed");
                    // The native data is owned by Unity and is valid for this
                    // callback only. The worker owns its private byte copy.
                    var rgba=request.GetData<byte>().ToArray();
                    if(rgba.Length!=checked(width*height*4))throw new InvalidOperationException("incomplete RGBA surface");
                    job=System.Threading.Tasks.Task.Run(()=>Encode(rgba));
                }catch(Exception e){
                    failure=e.Message;
                }finally{
                    RenderTexture.ReleaseTemporary(surface);surface=null;
                }
                Debug.Log($"MATCH READBACK COPY image={name} frame={frame} resultFrame={Time.frameCount} copyMs={(Time.realtimeSinceStartupAsDouble-start)*1000:F3}");
            }
            void Encode(byte[] rgba){
                // Unity's encoder expects bottom-up rows. The D3D back
                // buffer starts at the top, unlike a ReadPixels texture.
                if(topFirst){
                    int stride=width*4;
                    var row=new byte[stride];
                    for(int y=0;y<height/2;y++){
                        int a=y*stride,b=(height-1-y)*stride;
                        Buffer.BlockCopy(rgba,a,row,0,stride);
                        Buffer.BlockCopy(rgba,b,rgba,a,stride);
                        Buffer.BlockCopy(row,0,rgba,b,stride);
                    }
                }
                // The back buffer's alpha may carry post-process masks.
                for(int i=3;i<rgba.Length;i+=4)rgba[i]=255;
                int lo=765,hi=0;
                for(int i=1;i<24;i++)for(int j=1;j<22;j++){
                    int px=(width*(height*j/22)+width*i/24)*4;
                    int light=rgba[px]+rgba[px+1]+rgba[px+2];
                    lo=Math.Min(light,lo);hi=Math.Max(light,hi);
                }
                if(hi-lo<=15)throw new InvalidOperationException("blank picture");
                var bytes=ImageConversion.EncodeArrayToPNG(rgba,UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,(uint)width,(uint)height);
                if(bytes==null||bytes.Length==0)throw new InvalidOperationException("PNG encoder failed");
                System.IO.File.WriteAllBytes(path,bytes);
            }
            internal bool Done=>failure!=null||job!=null&&job.IsCompleted;
            internal bool Validate(){
                if(job!=null&&job.IsFaulted)failure=job.Exception.GetBaseException().Message;
                bool ok=failure==null&&job?.Status==System.Threading.Tasks.TaskStatus.RanToCompletion;
                Debug.Log($"MATCH PICTURE image={name} frame={frame} saved={ok} error={failure??"-"}");
                return ok;
            }
        }

        IEnumerator ReviewBattle(string folder){
            Application.runInBackground=true;
            player.rideTest=true;
            if(BattleRules.Has("--match-reentry")){yield return ReviewReentry(folder);yield break;}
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
            var pictures=new System.Collections.Generic.List<BattlePicture>(3);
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
            bool moments=BattleRules.Has("--match-moments");
            if(moments&&(!watch||!screens)){
                Fail("moments require --match-natural --match-watch with images");yield break;
            }
            if(moments)Debug.Log("MATCH EVIDENCE liveImages=True timingsComparable=False");
            if(full){
                foreach(var flag in new[]{"--match-field-order","--match-field-npc","--match-depot","--match-depot-audit","--match-supply","--match-marksman","--match-sight","--match-occupy","--match-rate","--match-pass-drill","--match-aid","--match-token","--match-remote","--match-desk","--match-controls","--match-end","--match-start","--match-team3","--match-interior","--match-scope","--match-redeploy","--match-board-flow","--match-tag","--match-tag-turn","--match-land","--match-counter","--match-foot-probe","--match-friendly","--match-hunt","--match-levels","--match-level-trip","--match-level-end","--terrain-review"}){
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
                if(ValleyBlock.Selected!=nextTheatre){Fail("next map choice");yield break;}
                if(!resumed){
                    var expected=boardCommand==3?Page.Match:boardCommand==4?Page.Battle:Page.Title;
                    if(page!=expected){Fail("menu choice "+page+" expected "+expected);yield break;}
                    if(screens){yield return snapshot;Save("00-Menu-"+boardCommand);}
                }
            }
            if(!resumed){
                if(screens&&BattleRules.Has("--summit-pictures")){
                    Open(Page.Maps);yield return snapshot;Save("00-Maps");
                }
                Open(Page.Match);
                if(screens){yield return snapshot;Save("00-Rules");}
                if(screens&&BattleRules.Param("--air-review")=="tour"){
                    int before=matchPage;
                    matchPage=2;
                    yield return null;
                    yield return snapshot;Save("00-Fleet");
                    matchPage=before;
                }
                Open(Page.Battle);
                if(screens){yield return snapshot;Save("00-Battle");}
                if(BattleRules.Has("--phone-play")&&BattleRules.Has("--phone-item")){
                    if(!player.HasReviewLoadout||!int.TryParse(BattleRules.Param("--phone-item"),out int chosen)||
                        !ValleyEagle.IsBeltGun(chosen)){Fail("--phone-item requires --loadout-check remember and a belt gun");yield break;}
                    // Start in slot 2 with slot 1 still equipped in the pack.
                    // A fallback to gadgets[0] cannot accidentally pass.
                    player.gadgets[1]=chosen;
                    player.Loadout.active.held=chosen;
                    ApplyKit("AUTO SAVED");
                }
                player.StartValley(false);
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
            if(screens){yield return snapshot;Save("01-Select");}
            if(boardCommand!=0&&(screens||BattleRules.Has("--match-depot-audit")))layoutOK=field.RandomInsertion?
                !field.Choose(home,false,true)&&!field.Choose(home,true,true):field.CheckBayMap();
            if(!full&&(BattleRules.Has("--match-entry")||BattleRules.Has("--entry-surface"))){
                field.EntryTrace=field.gameObject.AddComponent<ValleyEntryReview>();
                if(BattleRules.Has("--entry-surface")){
                    field.EntryTrace.IncludeView(field,auditRound);
                    // Establish the same overview as a player considering
                    // a spawn. Keep its first draw in the series, too.
                    for(int wait=0;wait<4;wait++)yield return null;
                }
            }
            string initial=BattleRules.Param("--match-start");
            if(BattleRules.Has("--summit-review")){
                layoutOK&=field.CheckSummit(home);
                if(screens&&BattleRules.Has("--summit-pictures"))yield return field.SummitPictures(Save);
            }
            if(!field.CheckChorus(false,"deployment")){Fail("ambience in overview");yield break;}
            if(boardCommand!=0&&BattleRules.Param("--air-review") is string flightCheck){
                yield return field.CheckAir(flightCheck,home,screens?Save:null);
                yield break;
            }
            if(boardCommand!=0&&!field.SelectDeployment(home,initial)){Fail("select "+home+" "+initial);yield break;}
            bool auditLane=BattleRules.Has("--match-lane-check");
            if(auditLane&&!field.ProbeLanding()){Fail("blocked departure");yield break;}
            if(BattleRules.Has("--match-hunt"))field.StageHuntReview();
            float timeout=Time.realtimeSinceStartup+75;
            while(field.Active&&Time.realtimeSinceStartup<timeout)yield return null;
            if(field.Active||!player.view.enabled||!field.MatchLive){Fail("deploy "+field.State);yield break;}
            double workStart=Time.realtimeSinceStartupAsDouble;
            if(field.EntryTrace)field.EntryTrace.Ground();
            if(BattleRules.Has("--phone-play")){
                yield return ReviewMessages(folder,initial,screens?Save:null);
                yield break;
            }
            player.EndPhone(false);
            bool ok=field.ReviewDiscipline()&&field.ReviewIssued(initial)&&field.ReviewGeometry()&&layoutOK;
            ok&=field.ReviewChangesOfPlan();
            if(BattleRules.Has("--summit-review"))ok&=field.CheckSummitLive(initial);
            if(BattleRules.Has("--ridge-take")){
                yield return field.HearRidge(folder);
                ok&=field.ChorusPassed;
            }
            if(auditLane)ok&=field.VerifyLanding();
            if(BattleRules.Has("--summit-crossings")){
                yield return field.CheckSummitDrive(screens?Save:null);
                ok&=field.SummitDriveOK;
            }
            if(BattleRules.Param("--loadout-check")=="remember")ok&=ReviewRememberLoadout(auditRound==0);
            if(BattleRules.Has("--match-turnaround")){
                yield return field.CheckTurnaround(screens?Save:null);
                ok&=field.TurnaroundOk;
            }
            if(BattleRules.Has("--match-balance"))ok&=field.ReviewBalance();
            if(BattleRules.Has("--match-ledger"))ok&=field.ReviewLedger();
            if(BattleRules.Has("--match-counter")){
                yield return field.ReviewCounter(BattleRules.Param("--match-counter"));
                ok&=field.CounterCheckOK;
            }
            if(BattleRules.Has("--match-foot-probe")){
                yield return field.ReviewFootProbe(BattleRules.Param("--match-foot-probe"));
                ok&=field.FootProbePass;
            }
            if(BattleRules.Has("--terrain-review")){
                yield return ReviewRidges(folder);
                ok&=ridgeImagesOK;
            }
            if(BattleRules.Has("--match-levels")){
                yield return field.ReviewLevels();
                ok&=field.LevelReviewOK;
            }
            if(BattleRules.Has("--match-tag"))ok&=field.ReviewTagTools();
            if(boardCommand>=0){
                bool reset=field.FreshMatch&&field.Home==(boardCommand==0?expectedBase:home)&&
                    (boardCommand!=0||field.StartRole==expectedRole&&field.StartKit==expectedKit&&SameVehicle(field.StartVehicle,expectedVehicle));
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
                yield return field.ReviewPreview(screens?Save:null);
                ok&=field.PreviewReviewOK;
            }
            if(field.EntryTrace)field.EntryTrace.Training(Time.realtimeSinceStartupAsDouble-workStart);
            if(screens){yield return snapshot;Save("02-Ground");ok&=field.CheckCommand(true);}
            if(screens&&BattleRules.Has("--survey-review")){
                field.OpenSurvey=true;yield return null;yield return snapshot;Save("02-Tactical");ok&=field.CheckCommand(true);field.OpenSurvey=false;
            }
            int active=0;
            bool overtimeSeen=false;
            float nextLog=30;
            if(full&&seconds<=0)play+=field.ExtendedClockBudget;
            timeout=Time.realtimeSinceStartup+Mathf.Max(60,play*4);
            float lastAdvance=Time.realtimeSinceStartup,lastTime=field.MatchTime;
            var monitor=full?new ValleyStrategicView.NaturalAudit(field,auditRound,watch):null;
            if(BattleRules.Has("--match-timeline"))field.BeginTimeline(folder,auditRound,full,watch,play);
            while(!field.MatchEnded&&Time.realtimeSinceStartup<timeout){
                monitor?.Frame();
                if(moments&&monitor.HasMoment){
                    yield return snapshot;
                    string label=monitor.TakeMoment();
                    if(!field.MatchEnded){
                        if(SystemInfo.supportsAsyncGPUReadback&&!BattleRules.Has("--review-surface")&&!BattleRules.Has("--match-sync-images")){
                            pictures.Add(new BattlePicture(folder,(auditRound>0?"Replay-"+auditRound+"-":"")+"Match-"+label));
                        }else Save(label);
                    }
                }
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
            ok&=field.CheckCommand(false);
            bool deployed=field.ReviewReady(out active);
            if(full&&!field.MatchEnded){
                field.EndTimeline();field.ReviewStats();Fail("natural timeout t="+field.MatchTime);yield break;
            }
            Debug.Log($"MATCH QA mode={field.Rules.mode} map={MatchMapName} active={active}/{field.Rules.Players} t={field.MatchTime:F2} rules={ok}");
            ok&=deployed&&(field.MatchEnded||field.MatchTime>=play);
            if(!field.MatchEnded&&!field.Active)ok&=field.CheckChorus(ValleyCitadel.Live&&!player.OnDeck,initial);
            field.ReviewStats();
            if(screens&&!full){yield return snapshot;Save("03-Live");}
            if(BattleRules.Param("--match-level-trip") is string trip){
                var cases=trip.Split(',');
                for(int j=0;j<cases.Length;j++){
                    string address=cases[j];
                    string prefix=cases.Length==1?"":"Route-"+(j+1)+"-";
                    void Photo(string name)=>Save(prefix+name);
                    yield return field.ReviewLevelTrip(address,screens?Photo:null);
                    ok&=field.TripReviewOK;
                    Debug.Log($"MATCH TOUR checkpoint={j+1}/{cases.Length} address={address} pass={field.TripReviewOK}");
                }
            }
            if(int.TryParse(BattleRules.Param("--match-climb"),out int climb)){
                if(full){Fail("use a separate climb review");yield break;}
                yield return field.ReviewClimb(climb,screens?Save:null);
                ok&=field.ClimbPassed;
            }
            if(BattleRules.Has("--match-hunt")){
                yield return field.ReviewNajinHunt(screens?Save:null);
                ok&=field.HuntReviewOK;
            }
            if(BattleRules.Has("--match-friendly")){
                // A hidden player cannot repaint IMGUI. Capture only the three world
                // camera frames when auditing bay bounds by projection instead.
                Action<string> friendlyShot=null;
                if(screens)friendlyShot=Save;
                else if(BattleRules.Has("--friend-lens")&&BattleRules.Has("--review-surface"))
                    friendlyShot=name=>SaveIndexFrame(folder,(auditRound>0?"Replay-"+auditRound+"-":"")+"Match-"+name,null,null);
                yield return field.ReviewFriendly(friendlyShot);
                ok&=field.FriendlyReviewOK;
            }
            if(BattleRules.Has("--match-controls")){
                yield return field.ReviewControls(screens?Save:null);
                ok&=field.ControlsReviewOK;
            }
            if(BattleRules.Has("--map-studio")){
                yield return field.ReviewBook(screens?Save:null);
                ok&=field.BookChecksPassed;
            }
            if(BattleRules.Has("--match-tag-turn")){
                yield return field.ReviewTagTurn(screens?Save:null);
                ok&=field.TagTurnOK;
            }
            if(BattleRules.Has("--match-aid")){
                yield return field.ReviewAid(screens?Save:null);
                ok&=field.AidReviewOK;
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
            if(BattleRules.Has("--match-marksman")){
                yield return field.ReviewMarksman(BattleRules.Param("--match-marksman"));
                ok&=field.MarksmanOK;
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
            var localOrder=BattleRules.Param("--match-field-order");
            if(localOrder==null&&BattleRules.Has("--match-field-npc")){Fail("--match-field-npc needs --match-field-order");yield break;}
            if(localOrder!=null){
                if(depot!=null||initial!=null||BattleRules.Has("--match-redeploy")){Fail("use a separate field issue review");yield break;}
                yield return field.ReviewFieldOrder(localOrder,screens?Save:null);
                ok&=field.ReviewFieldOrderOK;
            }
            if(BattleRules.Has("--match-depot-audit")&&depot==null){
                Fail("--match-depot-audit requires --match-depot bike, car or scout");yield break;
            }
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
                if(BattleRules.Has("--match-phone-loop")){
                    var handset=player.GetComponent<ValleyNajin>();
                    bool clear=!handset||!handset.ExternalBodyFrame;
                    int frames=0,listeners=0;
                    float deadline=Time.realtimeSinceStartup+45;
                    bool clockSeen=false;
                    while(player.PhoneActive&&Time.realtimeSinceStartup<deadline){
                        yield return snapshot;
                        if(!player.PhoneActive)break;
                        clear&=!handset||!handset.ExternalBodyFrame;
                        if(player.PhoneStage=="Clock"&&!clockSeen){
                            clockSeen=true;Save("03-Cover");
                        }
                        if(++frames==2){
                            foreach(var lens in Camera.allCameras)
                                if(lens.enabled&&!lens.targetTexture)listeners++;
                        }
                    }
                    bool back=clear&&clockSeen&&!player.PhoneActive&&listeners==1;
                    ok&=back;
                    Debug.Log($"MATCH PHONE pass={back} bodyHidden={clear} cameras={listeners} clock={clockSeen} frames={frames} viewport={player.view.pixelRect}");
                    yield return new WaitForSecondsRealtime(1.3f);
                    if(screens){yield return snapshot;Save("03-Ready");}
                }
            }
            if(BattleRules.Has("--match-redeploy")){
                yield return field.ReviewDepot("observer");
                if(!field.ReviewDepotOK||field.MatchEnded){Fail("redeploy view");yield break;}
                timeout=Time.realtimeSinceStartup+45;
                while(!field.ReadyToRedeploy&&!field.MatchEnded&&Time.realtimeSinceStartup<timeout)yield return null;
                ok&=field.ReadyToRedeploy;
                if(BattleRules.Has("--ridge-review")){
                    yield return new WaitForSecondsRealtime(.7f);
                    ok&=field.CheckChorus(false,"redeployment");
                }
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
            string finalPlace=BattleRules.Param("--match-level-end");
            if(finalPlace!=null){
                yield return field.ReviewLevelEnd(finalPlace,screens?Save:null);
                ok&=field.EndLevelOK;
            }
            field.LevelSummary();
            bool natural=field.MatchEnded;
            if(how=="sector"){
                yield return field.ReviewFront();
                field.ReviewStats();
                if(!field.ReviewFrontOK){Fail("sector progression");yield break;}
            }else if(!natural)field.ReviewEnd(how);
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
            ok&=field.EndTimeline();
            ok&=field.ValidateEnding(natural?"natural":how,overtimeSeen);
            if(BattleRules.Has("--summit-review"))ok&=field.SummitFleetResult();
            ok&=field.LensReviewOK();
            ok&=field.ReviewWorldPins();
            if(finalPlace!=null)ok&=field.EndLevelMask;
            ok&=Mathf.Approximately(locked,field.MatchTime)&&summary==field.ResultSummary;
            if(BattleRules.Has("--match-controls")){
                yield return field.ReviewSnapshot(screens?Save:null);
                ok&=field.SnapshotReviewOK;
            }
            if(screens)for(int i=0;i<4;i++)if(field.ReviewTab(i)){
                yield return null;yield return snapshot;Save("05-Board-"+i);
            }
            // Wait only after the battle has stopped and the scoreboard is ready.
            foreach(var shot in pictures){
                float until=Time.realtimeSinceStartup+45f;
                while(!shot.Done&&Time.realtimeSinceStartup<until)yield return null;
                ok&=shot.Validate();
            }
            Debug.Log($"MATCH QA {(ok?"PASS":"FAIL")} mode={field.Rules.mode} result={field.Outcome} reason={field.MatchReason} overtime={overtimeSeen} natural={natural} locked={locked:F1}");
            if(pending!=0)yield return null;
            ContinueReview(ok);
        }
    }
}
