using System;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // Only created by the explicit --match-review --match-timeline path.
        // Capture world facts after the ordinary objective update. Nothing here feeds back into AI.
        MatchTimeline timeline;
        internal void BeginTimeline(string folder,int run,bool natural,bool watch,float seconds){
            timeline=new MatchTimeline(this,folder,run,natural,watch,seconds);
            timeline.Observe(true);
        }
        internal bool EndTimeline(){
            var current=timeline;timeline=null;
            return current==null||current.Write();
        }

        sealed class MatchTimeline {
            struct Receipts {
                internal int posts,combat,service,objective;
                internal int Total=>posts+combat+service+objective;
                internal void Add(int amount,string kind){
                    switch(kind){
                        case "CAPTURE":case "NEUTRALIZE":case "DEFENSE":case "TERRITORY":case "ISOLATE":posts+=amount;break;
                        case "KILL":case "ASSIST":case "VEHICLE":combat+=amount;break;
                        case "SUPPLY":case "FIRST AID":case "REPAIR":case "RECOVERY":case "TRANSPORT":service+=amount;break;
                        default:objective+=amount;break;
                    }
                }
            }
            struct Approach {
                internal int assigned,bikes,firstIn,firstOwned,scouts,leadBikes;
                internal float direct,foot,road;
            }
            struct Sample {
                internal Receipts income;
                internal int tick,frame,alive,posts,kills,deaths,points,area,remaining,heldTicks,wrecks;
                internal int shots,hits,fired,hit,assists,goals,deliveries,supply,repairs,recoveries,heals;
                internal int deployed,redeployed,foot,bikes,cars,busy,rooms,stairs;
                internal int sent,inFront,within80,within25,enemy80,enemy25,friendly,neutral,hostile;
                internal int affordable,richest,buyers,spent,forward,local,detours,carriers,tagging,push,cover;
                internal int checkpoint,front,roundState,active;
                internal float tickets,ground,cycle,vehicle,frontGap,enemyGap,resource,hulls;
                internal float escort,radius,hold;
                internal bool eliminated;
            }
            enum Change { Site, Cut, Cargo, Tag }
            struct Marker {
                internal Change what;
                internal int tick,frame,slot,oldValue,newValue,side,value;
                internal string label;
            }
            readonly ValleyStrategicView game;
            readonly string folder;
            readonly int run,cadence,numSides;
            readonly bool natural,watch;
            readonly Sample[] samples;
            readonly Approach[] approach;
            readonly Receipts[] bySide,byPerson;
            readonly int[] openingBalance;
            bool surveyed;
            readonly Marker[] changes;
            readonly int[] forward,local,priorTeam,priorOwner,roleTotals,faction;
            readonly string[] roles=Enum.GetNames(typeof(BattleDuty));
            readonly Vector3[] points;
            int count,changed,next,previousCut;
            bool overflow;
            readonly FrontSurvey frontSurvey;

            internal MatchTimeline(ValleyStrategicView world,string folder,int round,bool natural,bool watch,float seconds){
                game=world;this.folder=folder;run=round;this.natural=natural;this.watch=watch;
                numSides=world.sides.Length;
                // 5 s for team play. For large individual matches cap rows per second.
                cadence=50*Math.Max(1,(numSides+7)/8);
                int duration=Mathf.CeilToInt(seconds+180);
                if(BattleRules.Has("--match-frontline")&&world.openingSite>=0&&world.Rules.Posts)
                    frontSurvey=new FrontSurvey(world,duration);
                int rows=numSides*(4+duration*10/cadence);
                samples=new Sample[rows];roleTotals=new int[rows*roles.Length];
                changes=new Marker[128+duration*2];
                forward=new int[numSides];local=new int[numSides];
                bySide=new Receipts[numSides];byPerson=new Receipts[world.members.Length];
                openingBalance=new int[world.members.Length];
                approach=new Approach[world.Rules.Posts?numSides*world.objectives.Count:0];
                for(int i=0;i<approach.Length;i++){
                    // Record the launch state, before calls change lift wait
                    // times and before a barricade or car can be removed.
                    ref var lane=ref approach[i];
                    lane.firstIn=lane.firstOwned=-1;
                    lane.foot=world.BaseApproach(i%numSides,i/numSides,false,out lane.direct);
                    lane.road=world.BaseApproach(i%numSides,i/numSides,true,out _);
                }
                for(int i=0;i<=world.Rules.Players;i++){
                    var m=world.members[i];if(m.removed)continue;
                    var w=world.player.ReviewWallet(i);
                    openingBalance[i]=w==null?-1:w.balance+w.spent;
                    if(i==0||m.openingTask<0)continue;
                    int at=m.openingTask*numSides+m.team;
                    if((uint)at>=(uint)approach.Length)continue;
                    approach[at].scouts++;
                    if(m.openingBike)approach[at].leadBikes++;
                }
                points=new Vector3[world.members.Length];faction=new int[points.Length];
                priorTeam=new int[points.Length];
                priorOwner=new int[world.objectives.Count];
                for(int i=0;i<priorOwner.Length;i++)priorOwner[i]=world.objectives[i].owner;
                for(int i=0;i<world.cargo.Count;i++)
                    if(world.cargo[i].carrier>=0)Transfer(i,-1,world.cargo[i].carrier,"start");
                for(int i=0;i<priorTeam.Length;i++)priorTeam[i]=world.members[i].team;
            }

            void Mark(Change kind,int key,int was,int now,int side,string label=null,int value=0){
                if(changed==changes.Length){overflow=true;return;}
                changes[changed++]=new Marker{what=kind,tick=game.elapsedTicks,frame=Time.frameCount,
                    slot=key,oldValue=was,newValue=now,side=side,label=label,value=value};
            }
            internal void Follow(int cut,int target,string near){
                if(cut==previousCut||target<0)return;
                previousCut=cut;Mark(Change.Cut,target,0,cut,game.members[target].team,near);
            }
            internal void Bought(int team,bool atPost,bool onsite){
                if((uint)team>=(uint)numSides)return;
                if(atPost)forward[team]++;
                if(onsite)local[team]++;
            }
            internal void Paid(BattleMember m,int amount,string kind){
                if(m.removed||(uint)m.team>=(uint)numSides||(uint)m.index>=(uint)byPerson.Length)return;
                bySide[m.team].Add(amount,kind);
                byPerson[m.index].Add(amount,kind);
            }
            void TrackObjectives(){
                // Covers normal captures, eliminations and developer changes.
                if(game.Rules.Posts)for(int k=0;k<priorOwner.Length&&k<game.objectives.Count;k++){
                    var p=game.objectives[k];
                    for(int side=0;side<numSides;side++){
                        ref var lane=ref approach[k*numSides+side];
                        if(lane.firstOwned<0&&p.owner==side)lane.firstOwned=game.elapsedTicks;
                        if(lane.firstIn<0&&p.present[side]>0)lane.firstIn=game.elapsedTicks;
                    }
                    if(p.owner==priorOwner[k])continue;
                    Mark(Change.Site,k,priorOwner[k],p.owner,p.owner<0?p.lead:p.owner,p.id);
                    priorOwner[k]=p.owner;
                }
                // Record live task allocation once. A participant standing
                // inside an unassigned objective still counts toward entry.
                if(approach.Length>0&&!surveyed&&game.elapsedTicks==50){
                    surveyed=true;
                    for(int i=1;i<=game.Rules.Players;i++){
                        var member=game.members[i];
                        if(!game.Alive(i)||(uint)member.task>=(uint)priorOwner.Length)continue;
                        ref var lane=ref approach[member.task*numSides+member.team];
                        lane.assigned++;if(game.Actor(i).patrolBike)lane.bikes++;
                    }
                }
                if(game.Rules.mode==BattleKind.Tag){
                    for(int i=0;i<=game.Rules.Players;i++){
                        int team=game.members[i].team;
                        if(team==priorTeam[i])continue;
                        Mark(Change.Tag,i,priorTeam[i],team,team);priorTeam[i]=team;
                    }
                }
            }
            // A carrier can drop and reclaim an item before the next tick.
            // New treasure caches also appear after the opening roster was sampled.
            internal void Transfer(int item,int from,int to,string action){
                if(from==to)return;
                int slot=to<0?from:to;
                int team=(uint)slot<(uint)game.members.Length?game.members[slot].team:-1;
                Mark(Change.Cargo,item,from,to,team,action,game.cargo[item].value);
            }
            internal void Observe(bool force=false){
                TrackObjectives();
                frontSurvey?.Observe();
                int tick=game.elapsedTicks;
                if(!force&&tick<next)return;
                if(count>0&&samples[count-1].tick==tick){
                    // A command can decide the match without a further simulation tick.
                    count-=numSides;
                    Array.Clear(roleTotals,count*roles.Length,numSides*roles.Length);
                }
                if(count+numSides>samples.Length){overflow=true;return;}
                if(count>0&&tick>=next+cadence)overflow=true;
                next=tick/cadence*cadence+cadence;
                for(int i=0;i<numSides;i++){
                    var s=game.sides[i];
                    samples[count+i]=new Sample{tick=tick,frame=Time.frameCount,points=s.points,remaining=s.remaining,
                        kills=s.kills,deaths=s.deaths,tickets=s.tickets,posts=s.posts,active=game.activePosts,
                        heldTicks=s.heldTicks,wrecks=s.destroyed,eliminated=s.outOfPlay,resource=s.supplies,hulls=s.vehicles,
                        area=s.area,hold=s.dominance,front=game.front,roundState=(int)game.State,
                        checkpoint=game.checkpoint,escort=game.escortDistance,radius=game.boundaryRadius,
                        forward=natural?forward[i]:-1,local=natural?local[i]:-1,income=bySide[i],
                        frontGap=float.PositiveInfinity,enemyGap=float.PositiveInfinity};
                }
                int total=game.Rules.Players;
                for(int k=0;k<=total;k++){
                    faction[k]=-1;
                    var m=game.members[k];
                    if(m.removed||(uint)m.team>=(uint)numSides)continue;
                    ref var v=ref samples[count+m.team];
                    v.shots+=m.shots;v.hits+=m.hits;
                    if(m.shots>0)v.fired++;
                    if(m.hits>0)v.hit++;
                    v.assists+=m.assists;v.goals+=m.goals;v.deliveries+=m.deliveries;v.supply+=m.supply;
                    v.repairs+=m.repairs;v.recoveries+=m.recoveries;v.detours+=m.rackDetours;
                    v.deployed+=m.deployments;v.redeployed+=Math.Max(0,m.deployments-1);
                    v.ground+=m.footDistance;v.cycle+=m.bikeDistance;v.vehicle+=m.carDistance;
                    var wallet=game.player.ReviewWallet(k);
                    if(wallet!=null){
                        v.richest=Math.Max(v.richest,wallet.balance);
                        v.spent+=wallet.spent;v.heals+=wallet.healingAwards;
                        if(wallet.spent>0)v.buyers++;
                        if(wallet.balance>=game.Rules.cyclePrice)v.affordable++;
                    }
                    if(!game.Alive(k))continue;
                    var point=points[k]=game.Where(k);
                    faction[k]=m.team;v.alive++;
                    if(m.item>=0)v.carriers++;
                    var unit=game.Actor(k);
                    if(k==0?game.player.Car:unit.armor)v.cars++;
                    else if(k==0?game.player.Bicycle:unit.patrolBike)v.bikes++;
                    else{
                        v.foot++;
                        if(unit){
                            var action=unit.ApproachPhase;
                            if(action=="stairs")v.stairs++;
                            if(action is "rooms" or "hall" or "call" or "wait" or "enter" or "board" or "ride" or "leave" or "exit")v.rooms++;
                        }
                    }
                    if(!unit)continue;
                    if(unit.BusyContact)v.busy++;
                    int role=(int)m.duty;
                    if((uint)role<(uint)roles.Length)roleTotals[(count+m.team)*roles.Length+role]++;
                    if(game.Rules.mode==BattleKind.Tag&&m.tagPursuit>=0)v.tagging++;
                    if(game.Rules.mode==BattleKind.Escort){
                        if(m.task==0)v.push++;
                        else if(m.task==1)v.cover++;
                    }
                    if(!game.Rules.Posts||(uint)m.task>=(uint)game.objectives.Count)continue;
                    var p=game.objectives[m.task];
                    if(p.owner==m.team)v.friendly++;
                    else if(p.owner<0)v.neutral++;
                    else v.hostile++;
                    if(m.task!=game.openingSite)continue;
                    v.sent++;
                    float d=(point-p.point).sqrMagnitude;
                    v.frontGap=Math.Min(v.frontGap,d);
                    if(d<=80*80)v.within80++;
                    if(d<=25*25)v.within25++;
                    if(game.inPost[k]==m.task)v.inFront++;
                }
                // Diagnostic separation only. Never treat proximity as sight, targeting or a hit.
                for(int i=0;i<=total;i++){
                    int side=faction[i];if(side<0)continue;
                    float gap=float.PositiveInfinity;
                    for(int j=0;j<=total;j++)if(faction[j]>=0&&faction[j]!=side)
                        gap=Math.Min(gap,(points[i]-points[j]).sqrMagnitude);
                    ref var v=ref samples[count+side];
                    v.enemyGap=Math.Min(gap,v.enemyGap);
                    if(gap<=80*80)v.enemy80++;
                    if(gap<=25*25)v.enemy25++;
                }
                count+=numSides;
            }

            static float Range(float squared)=>float.IsPositiveInfinity(squared)?-1:Mathf.Sqrt(squared);
            internal bool Write(){
                if(count==0||samples[count-1].tick!=game.elapsedTicks)Observe(true);
                bool complete=!overflow&&game.MatchEnded&&count>=numSides&&samples[count-1].tick==game.elapsedTicks;
                if(BattleRules.Has("--match-frontline"))complete&=ValleyCharacterDemo.ReviewPostSweep();
                if(frontSurvey?.Full==true)complete=false;
                if(BattleRules.Has("--match-frontline"))complete&=ValleyCharacterDemo.ReviewPostFlank();
                try{
                    string path=Path.Combine(folder,"Tactics-"+run+".log");
                    using var stream=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
                    using var file=new StreamWriter(stream,new System.Text.UTF8Encoding(false));
                    void Part(FormattableString text)=>file.Write(FormattableString.Invariant(text));
                    void Line(FormattableString text)=>file.WriteLine(FormattableString.Invariant(text));
                    var r=game.Rules;
                    string front=game.openingSite>=0?game.objectives[game.openingSite].id:"-";
                    Part($"MATCH TACTIC INPUT round={run} mode={r.mode} natural={natural} watch={watch} sides={numSides} cadence={cadence}");
                    Part($" funds={r.OpeningFunds} cycle={r.cyclePrice} motor={r.vehicleShare:F3} bikes={r.bikeShare:F3} scout={r.scoutShare:F3} tracked={r.trackShare:F3} allowed={r.allowVehicles}");
                    Part($" tickets={r.tickets} bleed={r.bleedMax:R} noBleed={r.noBleed} freeRespawn={r.unlimitedRespawn} respawn={r.respawn:F2} capture={r.capture:F2} front={front}");
                    string flank=game.screenSite<0?"-":game.objectives[game.screenSite].id;
                    Line($" classic={game.classicOrders} screen={flank} roleOrder={string.Join(",",roles)}");
                    for(int j=0;j<approach.Length;j++){
                        int k=j/numSides,side=j%numSides;
                        var lane=approach[j];
                        var post=game.objectives[k];
                        Part($"MATCH TACTIC ROUTE round={run} site={post.id} side={side} directM={lane.direct:F1} footCost={lane.foot:F1} roadCost={lane.road:F1}");
                        Part($" building={post.level?.building??0} floor={post.level?.floor??0}");
                        Part($" scouts={lane.scouts} leadBikes={lane.leadBikes} at5={(surveyed?lane.assigned:-1)} bikes5={(surveyed?lane.bikes:-1)}");
                        Line($" enterTick={lane.firstIn} ownTick={lane.firstOwned}");
                    }
                    var duty=new System.Text.StringBuilder(80);
                    for(int i=0;i<count;i++){
                        ref var s=ref samples[i];duty.Clear();
                        for(int k=0;k<roles.Length;k++){
                            if(k>0)duty.Append(',');
                            duty.Append(roleTotals[i*roles.Length+k]);
                        }
                        Part($"MATCH TACTIC FRAME round={run} tick={s.tick} frame={s.frame} side={i%numSides} state={s.roundState} alive={s.alive} remain={s.remaining} lost={s.eliminated}");
                        Part($" posts={s.posts} active={s.active} tickets={s.tickets:F4} heldTicks={s.heldTicks} points={s.points} kills={s.kills} deaths={s.deaths} wrecks={s.wrecks}");
                        Part($" shots={s.shots} hits={s.hits} fired={s.fired} hit={s.hit} assists={s.assists} goals={s.goals} deliveries={s.deliveries} supply={s.supply} repairs={s.repairs} recovered={s.recoveries} healingAwards={s.heals}");
                        Part($" sorties={s.deployed} respawns={s.redeployed} foot={s.foot} bike={s.bikes} car={s.cars} contact={s.busy} rooms={s.rooms} stairs={s.stairs}");
                        Part($" friendly={s.friendly} neutral={s.neutral} hostile={s.hostile} advancing={s.sent} inside={s.inFront} front80={s.within80} front25={s.within25}");
                        Part($" enemy80={s.enemy80} enemy25={s.enemy25} frontM={Range(s.frontGap):F2} enemyM={Range(s.enemyGap):F2} footM={s.ground:F1} bikeM={s.cycle:F1} carM={s.vehicle:F1}");
                        Part($" peakNow={s.richest} affordable={s.affordable} buyers={s.buyers} spent={s.spent} forward={s.forward} live={s.local} detours={s.detours}");
                        Part($" income={s.income.Total} postPay={s.income.posts} combatPay={s.income.combat} servicePay={s.income.service} objectivePay={s.income.objective}");
                        if(r.Front)Part($" sector={s.front}");
                        if(r.mode==BattleKind.TotalWar)Part($" supplies={s.resource:F2} vehicleReserve={s.hulls:F2}");
                        if(r.mode==BattleKind.Territory)Part($" area={s.area} hold={s.hold:F1}");
                        if(r.mode==BattleKind.Escort)Part($" checkpoint={s.checkpoint} cartM={s.escort:F2} push={s.push} cover={s.cover}");
                        if(r.mode is BattleKind.CaptureTheFlag or BattleKind.TreasureHunt)Part($" carriers={s.carriers}");
                        if(r.mode is BattleKind.Tag or BattleKind.LastStanding)Part($" radius={s.radius:F1}");
                        if(r.mode==BattleKind.Tag)Part($" chasing={s.tagging}");
                        Line($" duties={duty}");
                    }
                    for(int i=0;i<changed;i++){
                        ref var m=ref changes[i];
                        switch(m.what){
                            case Change.Site:Line($"MATCH TACTIC SITE round={run} tick={m.tick} frame={m.frame} site={m.label} old={m.oldValue} owner={m.newValue} side={m.side}");break;
                            case Change.Cut:Line($"MATCH TACTIC CUT round={run} tick={m.tick} frame={m.frame} cut={m.newValue} actor={m.slot} side={m.side} near={m.label??"-"}");break;
                            case Change.Tag:Line($"MATCH TACTIC TAG round={run} tick={m.tick} frame={m.frame} actor={m.slot} from={m.oldValue} side={m.side}");break;
                            case Change.Cargo:Line($"MATCH TACTIC CARGO round={run} tick={m.tick} frame={m.frame} item={m.slot} prior={m.oldValue} carrier={m.newValue} side={m.side} action={m.label} value={m.value}");break;
                        }
                    }
                    int listed=0;
                    for(int k=0;k<=game.Rules.Players;k++){
                        var m=game.members[k];if(m.removed)continue;
                        listed++;
                        Part($"MATCH TACTIC FINAL round={run} slot={k} side={m.team} score={m.points} sorties={m.deployments} kills={m.frags} deaths={m.deaths} assists={m.assists} streak={m.longest}");
                        Part($" shots={m.shots} hits={m.hits} dealt={m.damageOut} taken={m.damageIn} posts={m.captures} neutral={m.neutralized} guards={m.guards} onPoint={m.contribution:F1}");
                        Part($" destroyed={m.vehicles} rideS={m.riding:F1} footM={m.footDistance:F1} carM={m.carDistance:F1} bikeM={m.bikeDistance:F1} repairs={m.repairs} recovered={m.recoveries}");
                        Part($" transportM={m.transport:F1} deliveries={m.deliveries} supply={m.supply} carries={m.carries} goals={m.goals} returned={m.reclaimed} aliveS={m.alive:F1}");
                        var unit=k>0?game.Actor(k):null;
                        Part($" flights={unit?.FloorFlights??0} liftCalls={unit?.FloorCalls??0} boarded={unit?.FloorBoards??0} leftLift={unit?.FloorArrivals??0}");
                        Part($" stairsInstead={unit?.FloorFallbacks??0} newPath={unit?.FloorReplans??0} pathFailed={unit?.FloorAborts??0}");
                        var w=game.player.ReviewWallet(k);var pay=byPerson[k];
                        Part($" openCash={openingBalance[k]} balance={w?.balance??-1} spent={w?.spent??-1} income={pay.Total}");
                        Line($" postPay={pay.posts} combatPay={pay.combat} servicePay={pay.service} objectivePay={pay.objective}");
                    }
                    frontSurvey?.Write(file,run);
                    Line($"MATCH TACTIC END round={run} count={count} markers={changed} listed={listed} winner={game.victor} cause={game.cause} complete={complete}");
                }catch(Exception e){
                    Debug.LogError("MATCH TACTIC report failed "+e.Message);return false;
                }
                Debug.Log($"MATCH TIMELINE round={run} rows={count} markers={changed} complete={complete}");
                return complete;
            }
        }
    }
}
