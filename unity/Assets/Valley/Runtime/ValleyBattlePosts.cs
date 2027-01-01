using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // A member visits one spatial bucket per tick. A post is placed in
        // every bucket intersecting its footprint at registration time.
        readonly Dictionary<Vector2Int,List<int>> coverage=new();
        readonly int[] inPost=new int[ValleyPlayer.PatrolCapacity+1];
        readonly Queue<int> flood=new();
        readonly List<BattlePost> network=new();
        static Vector2Int Bucket(Vector3 p)=>new(Mathf.FloorToInt(p.x/24),Mathf.FloorToInt(p.z/24));
        void SetupObjectives(){
            player.field?.ResetFlightHistory();
            var r=Rules;
            var h=basesByTeam;
            var line=h[1].point-h[0].point;
            objectives.Sort((a,b)=>Vector3.Dot(a.point-b.point,line).CompareTo(0f));
            coverage.Clear();network.Clear();network.AddRange(objectives);
            for(int k=0;k<h.Length;k++)if(!network.Contains(h[k]))network.Add(h[k]);
            // A map can use zero-based or one-based sector numbers. Exclude
            // HQ markers when detecting the first authored combat sector.
            int first=int.MaxValue,last=-1;
            foreach(var known in objectives){
                var label=known.level?.marker??Array.Find(layout.points,f=>f.id==known.id);
                if(label==null)continue;
                first=Math.Min(first,label.sector);last=Math.Max(last,label.sector);
            }
            for(int i=0;i<objectives.Count;i++){
                var p=objectives[i];
                var point=p.level?.marker??Array.Find(layout.points,f=>f.id==p.id);
                p.sector=point!=null&&last>0?Math.Max(0,point.sector-first):
                    r.mode==BattleKind.Siege?i:i/2;
                finalSector=Math.Max(finalSector,p.sector);
                p.locked=r.Front&&p.sector>0;
                if(r.Front){p.owner=p.lead=1;p.progress=1;}
                p.disabled=!r.Posts;
                if(!p.disabled){
                    var lo=Bucket(p.point-Vector3.one*p.radius);
                    var hi=Bucket(p.point+Vector3.one*p.radius);
                    for(int x=lo.x;x<=hi.x;x++)for(int y=lo.y;y<=hi.y;y++){
                        var key=new Vector2Int(x,y);
                        if(!coverage.TryGetValue(key,out var list))coverage[key]=list=new List<int>();
                        list.Add(i);
                    }
                }
                SyncPost(p);
            }
            // Use explicit links where present. Otherwise build an undirected
            // supply graph from nearby objectives, not a hard-coded alphabet.
            for(int i=0;i<network.Count;i++){
                var p=network[i];var record=p.level?.marker??Array.Find(layout.points,f=>f.id==p.id);
                void Link(int other){
                    if(other<0||other==i||p.neighbours.Contains(other))return;
                    p.neighbours.Add(other);network[other].neighbours.Add(i);
                }
                if(record?.links!=null&&record.links.Length>0){
                    foreach(var label in record.links)if(byLabel.TryGetValue(label,out var linked))Link(network.IndexOf(linked));
                    continue;
                }
                for(int n=0;n<(p.home?1:2);n++){
                    float best=float.MaxValue;int choice=-1;
                    for(int j=0;j<objectives.Count;j++){
                        if(i==j||p.neighbours.Contains(j))continue;
                        float gap=(network[j].point-p.point).sqrMagnitude;
                        if(gap<best){best=gap;choice=j;}
                    }
                    Link(choice);
                }
            }
            UpdateNetwork();
            CreateObjectives();
        }
        void SyncPost(BattlePost p){
            if(!scores.TryGetValue(p.id,out var score))return;
            score.owner=p.owner<0?0:p.owner==PlayerTeam?1:-1;
            score.balance=p.lead<0?0:p.progress*(p.lead==PlayerTeam?1:-1);
            score.contested=p.contested;
        }
        void UpdateNetwork(){
            foreach(var p in objectives)p.connected=Rules.mode!=BattleKind.TotalWar;
            if(Rules.mode!=BattleKind.TotalWar)return;
            flood.Clear();
            for(int i=objectives.Count;i<network.Count;i++)flood.Enqueue(i);
            while(flood.Count>0){
                var p=network[flood.Dequeue()];
                foreach(int k in p.neighbours){
                    var other=network[k];
                    if(other.connected||other.owner!=p.owner||!StableControl(other))continue;
                    other.connected=true;flood.Enqueue(k);
                }
            }
        }
        internal void ConsumeSupplies(int team,float amount){
            if(MatchLive&&Rules.mode==BattleKind.TotalWar)sides[team].supplies=Mathf.Max(0,sides[team].supplies-amount);
        }
        internal bool SupportAvailable(int team,bool motor){
            var side=sides[team];
            if(motor?side.vehicles<1:side.supplies<1)return false;
            foreach(var p in objectives)if(p.owner==team&&SecuredDepot(p)&&(motor?p.parking:p.supply))return true;
            // Reserve one HQ sortie until a supply line has been secured.
            return motor?side.vehicles>=9:side.supplies>=25;
        }
        RaycastHit[] controlHits=new RaycastHit[12];
        bool ClosedToControl(Vector3 from,Vector3 to){
            var segment=to-from;
            if(segment.sqrMagnitude<.0025f)return false;
            float length=segment.magnitude;
            var direction=segment/length;
            var hits=controlHits;
            int n;
            while((n=Physics.RaycastNonAlloc(from,direction,hits,length,player.interactionMask,QueryTriggerInteraction.Ignore))==hits.Length){
                if(hits.Length>=96){
                    hits=Physics.RaycastAll(from,direction,length,player.interactionMask,QueryTriggerInteraction.Ignore);
                    n=hits.Length;break;
                }
                hits=controlHits=new RaycastHit[2*hits.Length];
            }
            for(int i=0;i<n;i++){
                var c=hits[i].collider;
                // A passing squadmate or the rider's own shell cannot block a capture.
                if(c.transform.IsChildOf(player.transform)||c.GetComponentInParent<ValleyCharacterDemo>()||
                   c.GetComponentInParent<ValleyHouseArmor>()||c.GetComponentInParent<ValleyBicycle>())continue;
                return true;
            }
            return false;
        }
        bool EligiblePost(BattlePost post,Vector3 pos){
            if(post.disabled||post.locked||!post.Contains(pos))return false;
            // Test the slab below a player on a landing and the ceiling above a basement.
            // Low hills use the diagonal sightline, not a ray through the hillside.
            float h=pos.y-post.point.y;
            if(Mathf.Abs(h)>.58f){
                var top=h>0?pos:post.point;
                var low=h>0?post.point:pos;
                if(ClosedToControl(low+Vector3.up*.24f,low+Vector3.up*(Mathf.Abs(h)+.05f)))return false;
                if(ClosedToControl(top+Vector3.down*(Mathf.Abs(h)-.21f),top+Vector3.up*.08f))return false;
            }
            return !ClosedToControl(post.point+Vector3.up*1.04f,pos+Vector3.up*.94f);
        }
        void PostContribution(int i,Vector3 at){
            inPost[i]=-1;
            if(!coverage.TryGetValue(Bucket(at),out var nearby))return;
            float best=float.MaxValue;
            foreach(int k in nearby){
                var p=objectives[k];
                float d=(p.point-at).sqrMagnitude;
                if(d>=best||!EligiblePost(p,at))continue;
                inPost[i]=k;best=d;
            }
            if(inPost[i]>=0){objectives[inPost[i]].present[members[i].team]++;RiderEntered(i,inPost[i]);}
        }
        void CreditPost(BattleMember m,int action,bool land,bool contested,float dt){
            // The final tick is already fully owned when the ordinary
            // contribution loop runs. A contest and a neutralization are
            // still counted by that loop.
            if(!contested&&action!=1)m.contribution+=dt;
            if(action==2){
                if(roundTime<m.nextDefense)return;
                m.nextDefense=roundTime+Rules.defenseCooldown;m.guards++;
                Reward(m,Rules.defensePoints,"DEFENSE");return;
            }
            if(action==0){
                m.captures++;m.nextOrder=0;
                Reward(m,Rules.capturePoints,land?"TERRITORY":"CAPTURE");
            }else{
                m.neutralized++;
                Reward(m,Rules.neutralPoints,land?"ISOLATE":"NEUTRALIZE");
            }
        }
        void UpdatePosts(float dt){
            if(!Rules.Posts||skipCapture)return;
            foreach(var s in sides)s.posts=0;
            foreach(var p in objectives)Array.Clear(p.present,0,p.present.Length);
            for(int i=0;i<members.Length;i++){
                if(!Independent(i)&&Alive(i)&&Rider(i)==null)PostContribution(i,Where(i));else inPost[i]=-1;
            }
            foreach(var entry in participants){
                if(!entry.Key||!entry.Key.gameObject.activeInHierarchy||entry.Key.GetComponentInParent<ValleyCharacterDemo>())continue;
                var at=entry.Key.position;
                if(!coverage.TryGetValue(Bucket(at),out var nearby))continue;
                foreach(int k in nearby)if(EligiblePost(objectives[k],at)){
                    objectives[k].present[entry.Value?(PlayerTeam+1)%sides.Length:PlayerTeam]++;break;
                }
            }
            bool changed=false;activePosts=0;
            for(int k=0;k<objectives.Count;k++){
                var p=objectives[k];if(p.disabled)continue;
                int old=p.owner;
                bool linked=StableControl(p);
                int evt=p.Step(dt,Rules);
                if(Rules.mode==BattleKind.TotalWar&&linked!=StableControl(p))changed=true;
                if(p==cadenceSite&&evt>=0&&evt%3<2)RecordCadence(evt);
                SyncPost(p);
                if(player.rideTest&&p.id.Length==1&&sides.Length==2)
                    FieldTrace.AtPost(p.id[0],HomeRabbit,p.present[PlayerTeam],p.present[PlayerTeam^1],dt);
                if(!p.locked){
                    activePosts++;
                    if(p.owner>=0){sides[p.owner].posts++;sides[p.owner].heldTicks++;}
                }
                if(evt<0)continue;
                int team=evt/3,action=evt%3;
                if(action!=2){
                    changed=true;nextStrategy=0;
                    message=p.id+(action==1?" NEUTRAL":SoloMission?"   /   "+sides[team].name:team==PlayerTeam?" SECURED":" LOST");
                    announcement=3;
                    FieldTrace.Record($"FRONT capture {p.id} team={team} old={old} new={p.owner} time={roundTime:F1}");
                }
                for(int i=0;i<members.Length;i++){
                    var m=members[i];if(inPost[i]!=k||m.team!=team)continue;
                    CreditPost(m,action,false,p.contested,dt);
                }
            }
            for(int i=0;i<members.Length;i++)if(inPost[i]>=0){
                var p=objectives[inPost[i]];
                if(p.owner!=members[i].team||p.contested||p.progress<1)members[i].contribution+=dt;
            }
            if(changed)UpdateNetwork();
            if(!Rules.Tickets||Rules.Front||activePosts==0)return;
            int most=0;
            foreach(var side in sides)most=Math.Max(most,side.posts);
            foreach(var side in sides){
                if(side.outOfPlay)continue;
                if(!Rules.noBleed&&most>side.posts){
                    side.ChargeControl(most-side.posts,activePosts,Rules.bleedMax);
                    lastCost="CONTROL GAP";
                }
                if(Rules.mode==BattleKind.TotalWar){
                    int supplies=0,garages=0;
                    foreach(var p in objectives)if(p.owner==side.id&&SecuredDepot(p)){
                        if(p.supply)supplies++;
                        if(p.parking)garages++;
                    }
                    side.supplies=Mathf.Min(100,side.supplies+supplies*dt*.6f);
                    side.vehicles=Mathf.Min(10,side.vehicles+garages*dt*.025f);
                }
            }
        }
        void CountFront(){
            activePosts=0;
            foreach(var s in sides)s.posts=0;
            foreach(var p in objectives)if(!p.locked&&!p.disabled){
                activePosts++;
                if(p.owner>=0)sides[p.owner].posts++;
            }
        }
        void AdvanceFront(){
            front++;holdTicks=0;abandoned=0;
            while(front<finalSector&&!objectives.Exists(p=>p.sector==front))front++;
            foreach(var p in objectives){
                p.locked=p.sector!=front;p.contested=false;
                Array.Clear(p.present,0,p.present.Length);SyncPost(p);
            }
            CountFront();
            sides[0].ShiftTickets(Rules.sectorTickets);
            if(Rules.minutes>0)remainingTicks+=Rules.sectorSeconds*10;
            if(State==BattlePhase.Overtime&&(Rules.minutes==0||remainingTicks>0)&&sides[0].tickets>0){
                State=BattlePhase.Playing;overtime=0;
            }
            nextStrategy=0;foreach(var m in members)m.nextOrder=0;
            Notice("NEXT SECTOR  "+(front+1));
        }
        int CompareSides(BattleSide a,BattleSide b){
            if(a.outOfPlay!=b.outOfPlay)return a.outOfPlay?-1:1;
            if(Rules.Tickets){
                int paid=Mathf.RoundToInt(a.tickets*100).CompareTo(Mathf.RoundToInt(b.tickets*100));
                if(paid!=0)return paid;
                if(a.posts!=b.posts)return a.posts.CompareTo(b.posts);
                return a.heldTicks.CompareTo(b.heldTicks);
            }
            if(Rules.mode==BattleKind.Territory)return a.area.CompareTo(b.area);
            if(Rules.mode==BattleKind.LastStanding){
                if(a.remaining!=b.remaining)return a.remaining.CompareTo(b.remaining);
                if(a.alive!=b.alive)return a.alive.CompareTo(b.alive);
            }
            return a.points.CompareTo(b.points);
        }
        int Leader(){
            int top=-1;bool tie=false;
            for(int k=0;k<sides.Length;k++){
                if(Rules.Individual&&members[k].removed)continue;
                if(top<0){top=k;continue;}
                int order=CompareSides(sides[k],sides[top]);
                if(order>0){top=k;tie=false;}
                else if(order==0)tie=true;
            }
            return tie?-1:top;
        }
        void Extend(){
            if(State==BattlePhase.Overtime)return;
            State=BattlePhase.Overtime;abandoned=overtime=0;Notice("OVERTIME");
        }
        void CheckWinner(float dt){
            if(resultLocked)return;
            bool optional=Rules.mode==BattleKind.Sandbox;
            bool timeout=Rules.minutes>0&&timeLeft<=.0001f;
            bool ot=State==BattlePhase.Overtime;
            bool hard=ot&&overtime>=Rules.overtimeLimit;
            // Sandbox and Tag enter overtime only from the developer desk.
            if(optional){if(ot?hard:timeout)Finish(Leader(),ot?BattleCause.Overtime:BattleCause.TimeLimit);return;}
            bool contested=IsLand&&gridContested;
            foreach(var p in objectives)if(!p.locked&&!p.disabled&&
                (p.contested||p.idle==0&&p.progress>0&&p.progress<1)){contested=true;break;}
            if(Rules.Front||Rules.mode==BattleKind.Escort){
                bool escort=Rules.mode==BattleKind.Escort;
                bool complete=escort?escortComplete:true;
                bool pushing=escort&&escortActive;
                if(!escort){
                    foreach(var p in objectives)if(!p.locked&&!p.disabled){
                        if(p.owner!=0||p.progress<1||p.contested)complete=false;
                        if(p.present[0]>0)pushing=true;
                    }
                    if(complete&&front<finalSector){AdvanceFront();return;}
                    if(Rules.mode==BattleKind.Siege&&front==finalSector){
                        holdTicks=complete&&!contested?holdTicks+1:0;
                        pushing|=holdTicks>0;
                        complete=holdTicks>=Mathf.CeilToInt(Rules.hold*10);
                    }
                }
                if(complete){Finish(0,escort?BattleCause.FinalObjective:BattleCause.Sector);return;}
                bool outOfTickets=!escort&&sides[0].tickets<=0;
                if(timeout||outOfTickets||ot){
                    if(!Rules.overtime||hard||!ot&&!pushing){Finish(1,outOfTickets?BattleCause.Tickets:BattleCause.TimeLimit);return;}
                    Extend();abandoned=pushing?0:abandoned+dt;
                    if(!pushing&&abandoned>=Rules.grace)Finish(1,BattleCause.Overtime);
                }
                return;
            }
            if(Rules.mode==BattleKind.Tag){
                int runners=0;
                foreach(var m in members)if(!m.removed&&m.team==1)runners++;
                if(runners==0)Finish(0,BattleCause.FinalObjective);
                else if(ot?hard:timeout)Finish(1,ot?BattleCause.Overtime:BattleCause.TimeLimit);
                return;
            }
            if(Rules.mode==BattleKind.LastStanding||Rules.Tickets){
                int eligible=0,last=-1;
                foreach(var side in sides){
                    bool outNow=Rules.Tickets?side.tickets<=0:side.remaining==0;
                    if(!outNow){eligible++;last=side.id;}
                    else if(!side.outOfPlay){
                        side.outOfPlay=true;
                        if(Rules.mode==BattleKind.MultiFaction)Eliminate(side.id);
                    }
                }
                if(eligible<=1){
                    Finish(eligible==0?-1:last,Rules.Tickets?BattleCause.Tickets:BattleCause.LastSurvivor);return;
                }
            }
            if(Rules.mode==BattleKind.Territory){
                int qualified=-1,best=-1;
                foreach(var side in sides)if(side.dominance>=Rules.hold){
                    if(side.area>best){qualified=side.id;best=side.area;}
                    else if(side.area==best)qualified=-1;
                }
                if(best>=0){
                    if(qualified<0&&Rules.overtime&&!hard){Extend();return;}
                    Finish(qualified,BattleCause.TerritoryHeld);return;
                }
            }
            bool inFlight=false;
            if(Rules.mode==BattleKind.CaptureTheFlag)foreach(var item in cargo)if(item.carrier>=0)inFlight=true;
            int top=Leader();
            if(!Rules.Tickets&&Rules.mode is not (BattleKind.LastStanding or BattleKind.Territory)){
                int high=int.MinValue;foreach(var side in sides)high=Math.Max(high,side.points);
                if(high>=Rules.target){
                    if(top>=0||!Rules.overtime||hard){Finish(top,BattleCause.TargetScore);return;}
                    Extend();return;
                }
            }
            if(!timeout&&!ot)return;
            // A tie without a live objective is sudden death by default. A
            // contested flag/site must still be resolved, even after a lead change.
            if(Rules.overtime&&!hard&&(top<0||inFlight||contested||ot&&!Rules.suddenDeath)){Extend();return;}
            Finish(top,ot?BattleCause.Overtime:BattleCause.TimeLimit);
        }
    }
}
