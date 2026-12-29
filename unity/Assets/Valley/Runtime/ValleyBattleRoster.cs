using UnityEngine;
using System;
using System.Collections.Generic;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        RaycastHit[] matchFloorHits=new RaycastHit[24];
        readonly List<Vector3> skirmishes=new(32);
        readonly List<Vector3> wrecks=new(32);
        internal bool RulesFriendly=>Managed&&Rules.friendlyFire;
        bool MatchCanSpawn(string id,int team,bool local){
            if(resultLocked||team<0||team>=sides.Length||sides[team].outOfPlay||!byLabel.TryGetValue(id,out var p))return false;
            if(DeploymentAllowed!=null&&!DeploymentAllowed(id,0))return false;
            if(Home==null)return local&&p.home&&p.owner>=0&&!sides[p.owner].outOfPlay&&
                (Rules.Individual||Rules.playerTeam<0||Rules.playerTeam==p.owner);
            if(local&&members[0].dead&&!CanDeploy(members[0]))return false;
            if(p.home)return p==basesByTeam[team];
            if(!Rules.Posts&&!IsLand||p.disabled||!firstSpawn||p.owner!=team||!p.connected||p.contested&&!Rules.spawnContested)return false;
            return !p.locked||team==0&&p.sector==front-1;
        }
        internal bool SpectatorOnly=>Managed&&members!=null&&
            (sides[PlayerTeam].outOfPlay||members[0].dead&&!CanDeploy(members[0],false));
        bool CanDeploy(BattleMember m,bool checkClock=true){
            if(resultLocked||m.removed||sides[m.team].outOfPlay||checkClock&&m.respawnAt>roundTime)return false;
            if(m.deployments==0)return true;
            if(!m.dead)return false;
            if(Rules.mode==BattleKind.LastStanding&&m.deaths>=Rules.lives)return false;
            if(Rules.unlimitedRespawn)return true;
            if(State==BattlePhase.Overtime&&!Rules.Front&&Rules.mode!=BattleKind.Escort&&
               (!Rules.overtimeSpawn||Rules.mode==BattleKind.LastStanding))return false;
            return !Rules.Tickets||Rules.Front&&m.team==1||sides[m.team].tickets>0;
        }
        internal bool CanDispatch(int slot)=>ActiveRival(slot)&&CanDeploy(members[slot+1]);
        internal bool VehicleBay(string site,ValleyCharacterDemo driver,int kind){
            if(!Managed)return CanSpawn(site,driver&&driver.Opposition);
            return MatchCanSpawn(site,TeamOf(driver),!driver)&&EquipmentAllowed(site,kind,driver);
        }
        bool SafePad(Vector3 point,int team,bool local,out bool exposed){
            exposed=false;
            if(!layout.Contains(point)||!player.world.Map.Walkable(point)||player.world.Map.UnsafeBank(point)||
                player.world.Map.RiverAbove(point+Vector3.up*.12f))return false;
            // The ankle capsule alone lets packs and elbows start inside
            // flared tree roots. Use wider clearance at shoulder height.
            if(Physics.CheckCapsule(point+Vector3.up*.28f,point+Vector3.up*1.28f,.265f,
               player.interactionMask,QueryTriggerInteraction.Ignore)||
               Physics.CheckSphere(point+Vector3.up*.76f,.51f,player.interactionMask,QueryTriggerInteraction.Ignore))return false;
            if(Rules.mode is BattleKind.CaptureTheFlag or BattleKind.Escort){
                foreach(var item in cargo)if(item.carrier<0&&(point-item.position).sqrMagnitude<2.25f)return false;
            }
            if(!local&&selected!=null&&((point-selected.ground).sqrMagnitude<6||
                LaunchReserved&&(point-launch).sqrMagnitude<16))return false;
            for(int i=0;i<members.Length;i++){
                if(!Alive(i))continue;
                var p=Where(i);float d=(point-p).sqrMagnitude;
                if(d<2.25f)return false;
                if(members[i].team==team)continue;
                // FFA starts share staging grounds. Spread initial arrivals
                // across the HQ perimeter, then enforce the full enemy gap.
                if(d<(Rules.Individual&&!firstSpawn?12:81))return false;
                if(d<45*45&&!exposed&&!Physics.Linecast(point+Vector3.up*1.12f,p+Vector3.up*1.06f,
                    player.interactionMask,QueryTriggerInteraction.Ignore))exposed=true;
            }
            return true;
        }
        bool Survey(Vector3 seed,out Vector3 point){
            point=default;
            var hits=matchFloorHits;
            var origin=seed+Vector3.up*5;
            int count;
            while((count=Physics.RaycastNonAlloc(origin,Vector3.down,hits,11,player.interactionMask,QueryTriggerInteraction.Ignore))==hits.Length){
                if(hits.Length>=96){
                    hits=Physics.RaycastAll(origin,Vector3.down,11,player.interactionMask,QueryTriggerInteraction.Ignore);
                    count=hits.Length;break;
                }
                hits=matchFloorHits=new RaycastHit[hits.Length*2];
            }
            float best=12;
            for(int i=0;i<count;i++){
                var h=hits[i];
                if(h.distance>=best||h.normal.y<.73f||h.rigidbody||!h.collider.TryGetComponent<ValleySurface>(out var s)||
                    s.bank is not ("terrain" or "outdoorStone" or "outdoorPath" or "outdoorGravel" or "asphalt"))continue;
                point=h.point;best=h.distance;
            }
            return best<12;
        }
        bool SampleSpawn(BattleMember m,BattlePost home,out Vector3 at){
            at=default;bool found=false;
            if(m.index==0&&SafePad(home.point,m.team,true,out var seen)){
                at=home.point;if(!seen)return true;found=true;
            }
            int turn=m.index*19+m.deployments*9;
            for(int k=0;k<32;k++){
                float radius=home.home?4+((k+turn)%7)*3.2f:2+k%5*1.8f;
                var d=Quaternion.Euler(0,(k+turn)*137.508f,0)*Vector3.forward;
                if(!Survey(home.point+d*radius,out var point)||IsLand&&!home.home&&CellAt(point)!=CellAt(home.point)||
                    !SafePad(point,m.team,m.index==0,out bool exposed))continue;
                if(!exposed){at=point;return true;}
                if(!found){found=true;at=point;}
                if(k>=9)break;
            }
            return found;
        }
        internal bool RivalSite(int slot,out Vector3 at,out string label){
            var m=members[slot+1];
            var h=basesByTeam[m.team];
            if(m.deployments>0&&(Rules.Posts||IsLand)&&objectives.Count>0)
                for(int i=0;i<objectives.Count;i++){
                    var post=objectives[(slot+m.deployments+i)%objectives.Count];
                    if(MatchCanSpawn(post.id,m.team,false)&&SampleSpawn(m,post,out at)){
                        label=post.id;return true;
                    }
                }
            label=h.id;
            return SampleSpawn(m,h,out at);
        }
        bool ReserveLocalSpawn(){
            if(!CanDeploy(members[0]))return false;
            if(cycleSelected||houseSelected)return EquipmentAllowed(selected.label,houseSelected?kit.scout>0?3:2:1);
            if(!byLabel.TryGetValue(selected.label,out var p))return false;
            if(SampleSpawn(members[0],p,out var position)){selected.ground=position;return true;}
            var fallback=basesByTeam[PlayerTeam];
            if(p!=fallback&&SampleSpawn(members[0],fallback,out position)){
                selected=Array.Find(sites,s=>s.label==fallback.id);
                if(selected!=null){selected.ground=position;return true;}
            }
            blocked=true;Notice("NO SAFE SPAWN");return false;
        }
        internal void DeployMember(int index,Vector3 at){
            var m=members[index];var side=sides[m.team];
            if(index==0){awaitingPlayer=false;playerRounds=player.Equipment?.Shots??0;}
            if(m.deployments>0&&!m.dead)return;
            if(m.deployments>0&&Rules.Tickets&&!Rules.unlimitedRespawn&&(!Rules.Front||m.team==0)){
                side.tickets=Mathf.Max(0,side.tickets-1);lastCost=side.name+" DEPLOY -1";
            }
            m.lastDamager=-1;
            Array.Fill(m.damageTime,-100f);
            m.lookoutUntil=0;m.lookoutChosen=false;
            m.lastPosition=at;m.dead=false;m.lastDeploy=roundTime;m.deployments++;m.nextOrder=0;
            m.searchSite=-1;m.searchUntil=0;m.task=-1;
            m.approachSite=m.bypassSite=-1;m.bypassUntil=0;
            if(index!=0){
                var n=Actor(index);m.name=n.name;
                if(m.deployments==1)n.wallet.balance=InitialFunds;
            }
            if(BattleRules.Developer)Debug.Log($"MATCH SPAWN n={m.index} team={m.team} life={m.deployments} at={at} tickets={side.tickets:F1}");
        }
        void Reward(BattleMember m,int amount,string text,bool cash=true){
            if(m==null||resultLocked)return;
            m.points+=amount;
            if(cash)player.MatchWallet(m.index,amount);
            if(m.index==0)Notice(text+"  "+(amount>0?"+":"")+amount);
        }
        internal void SupplyAward(int index,int points,bool supply){
            if(!MatchLive||index<0||index>=members.Length)return;
            var m=members[index];if(supply)m.supply++;
            Reward(m,points,supply?"SUPPLY":"FIRST AID",false);
        }
        internal void Shot(ValleyCharacterDemo shooter){
            if(!MatchLive)return;
            var m=Member(shooter);if(m==null)return;
            m.shots++;
            if(ReviewMatch&&shooter&&shooter.Sharpshooter&&!shooter.armor&&!shooter.patrolBike){
                m.sniperRounds++;if(shooter.AtLookout)m.watchRounds++;
            }
        }
        internal void Contact(ValleyCharacterDemo source,ValleyCharacterDemo target,int damage){
            if(!MatchLive||damage<=0)return;
            var attacker=Member(source);var victim=Member(target);
            if(victim==null||victim.dead||attacker==null)return;
            victim.damageTime[attacker.index]=roundTime;
            victim.lastDamager=attacker.index;
            attacker.hits++;attacker.damageOut+=damage;
        }
        internal void RecordLoss(ValleyCharacterDemo target,int amount){
            if(!MatchLive||amount<=0)return;
            var victim=Member(target);
            if(victim!=null&&!victim.dead)victim.damageIn+=amount;
            if(riderStats!=null&&target&&target.patrolBike)BeginRecovery(target,4);
        }
        void Death(BattleMember m){
            if(m.dead||resultLocked)return;
            m.dead=true;m.deaths++;m.chain=0;
            var side=sides[m.team];side.deaths++;
            m.respawnAt=roundTime+Rules.respawn;
            if(m.index==0)awaitingPlayer=true;
            var deathPoint=Where(m.index);
            if(skirmishes.Count>=32)skirmishes.RemoveAt(0);
            skirmishes.Add(deathPoint);
            if(m.item>=0)DropCargo(m,deathPoint);
            int causeIndex=m.lastDamager;
            if(causeIndex<0||roundTime-m.damageTime[causeIndex]>7)causeIndex=m.index;
            var source=members[causeIndex];
            bool valid=source.team!=m.team;
            if(valid){
                source.frags++;source.chain++;source.longest=Math.Max(source.longest,source.chain);
                sides[source.team].kills++;
                Reward(source,Rules.killPoints,"KILL");
                if(Rules.mode is BattleKind.TeamDeathmatch or BattleKind.FreeForAll or BattleKind.Sandbox)
                    sides[source.team].points++;
                for(int k=0;k<m.damageTime.Length;k++){
                    if(k==causeIndex||roundTime-m.damageTime[k]>9||members[k].team!=source.team)continue;
                    members[k].assists++;Reward(members[k],Rules.assistPoints,"ASSIST");
                }
            }else if(Rules.penalties&&Rules.mode is BattleKind.TeamDeathmatch or BattleKind.FreeForAll){
                side.points--;Reward(source,-Rules.teamPenalty,"PENALTY",false);
            }
            if(m.index==0||causeIndex==0)actionText=source.name+"  >  "+m.name;
            if(m.index==0||causeIndex==0)actionUntil=roundTime+3;
            if(Rules.mode==BattleKind.Tag&&m.team!=0&&valid)ConvertRunner(m);
        }
        string actionText;
        float actionUntil;
        int playerRounds;
        void ReconcileRoster(){
            int now=player.Equipment?.Shots??0;
            members[0].shots+=Math.Max(0,now-playerRounds);playerRounds=now;
            foreach(var s in sides)s.alive=s.remaining=0;
            for(int i=0;i<members.Length;i++){
                var m=members[i];if(m.removed)continue;
                if(m.deployments>0&&!m.dead){
                    var actor=Actor(i);
                    if(i==0?player.Health<=0:!actor||actor.Health<=0)Death(m);
                }
                var side=sides[m.team];if(side.outOfPlay)continue;
                if(Alive(i))side.alive++;
                // A spare life is not a respawn during sudden death.
                if(Rules.mode!=BattleKind.LastStanding||!m.dead||CanDeploy(m,false))side.remaining++;
            }
        }
        void Eliminate(int team){
            for(int i=1;i<members.Length;i++)if(members[i].team==team){
                var a=Actor(i);if(!a)continue;
                if(a.armor)a.armor.Release();
                a.gameObject.SetActive(false);
            }
            foreach(var p in objectives)if(p.owner==team){p.owner=p.lead=-1;p.progress=0;SyncPost(p);}
            if(PlayerTeam==team&&!Active){player.EndPhone(false);ReturnAfterDeath();}
            Notice(sides[team].name+"  ELIMINATED");
        }
        void UpdateStatistics(){
            float span=roundTime-nearEnd;nearEnd=roundTime;
            for(int i=0;i<members.Length;i++){
                if(!Alive(i))continue;
                var m=members[i];var a=Actor(i);var at=Where(i);
                float delta=(at-m.lastPosition).magnitude;m.lastPosition=at;
                if(delta>span*38+1)delta=0;
                m.alive+=Mathf.Min(span,roundTime-m.lastDeploy);
                var car=i==0?player.Car:a.armor;
                bool bike=i==0?player.Bicycle:a.patrolBike;
                if(car){
                    m.riding+=span;
                    if(car.DrivesMatchVehicle(a)){
                        m.carDistance+=delta;
                        if(car.Scout&&delta>0){
                            bool passenger=false;
                            for(int j=1;j<car.places.Length;j++){
                                var seat=car.places[j];
                                if(!seat.Settled||TeamOf(seat.actor)!=m.team)continue;
                                passenger=true;break;
                            }
                            if(passenger){
                                m.transport+=delta;
                                if(m.transport>=(m.deliveries+1)*125){
                                    m.deliveries++;Reward(m,Rules.transportPoints,"TRANSPORT");
                                }
                            }
                        }
                    }
                }else if(bike)m.bikeDistance+=delta;
                else m.footDistance+=delta;
            }
        }
        internal void Service(ValleyCharacterDemo unit,bool recovered){
            if(!MatchLive)return;
            var m=Member(unit);if(m==null||m.lastRescue>roundTime)return;
            if(recovered)m.recoveries++;else m.repairs++;
            m.lastRescue=roundTime+18;Reward(m,Rules.repairPoints,recovered?"RECOVERY":"REPAIR");
        }
        void Notice(string status){news=status;newsUntil=roundTime+2.7f;}
    }
    public sealed partial class ValleyPlayer {
        internal void MatchWallet(int index,int amount){
            var w=index==0?account:soldiers[index-1];
            if(w!=null)w.balance+=amount;
        }
    }
}
