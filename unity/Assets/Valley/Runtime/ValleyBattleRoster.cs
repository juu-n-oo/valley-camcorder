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
            if(resultLocked||team<0||team>=sides.Length||sides[team].outOfPlay&&!(local&&SoloMission)||!byLabel.TryGetValue(id,out var p))return false;
            if(DeploymentAllowed!=null&&!DeploymentAllowed(id,0))return false;
            if(Home==null)return local&&p.home&&p.owner>=0&&!sides[p.owner].outOfPlay&&
                (Rules.Individual||Rules.playerTeam<0||Rules.playerTeam==p.owner);
            if(local&&members[0].dead&&!CanDeploy(members[0]))return false;
            if(p.home)return p==basesByTeam[team];
            if(p.level!=null&&!p.level.redeploy)return false;
            if(!Rules.Posts&&!IsLand||p.disabled||!firstSpawn||p.owner!=team||!p.connected||p.contested&&!Rules.spawnContested)return false;
            return !p.locked||team==0&&p.sector==front-1;
        }
        internal bool SpectatorOnly=>Managed&&members!=null&&
            (!SoloMission&&sides[PlayerTeam].outOfPlay||members[0].dead&&!CanDeploy(members[0],false));
        bool CanDeploy(BattleMember m,bool checkClock=true){
            if(resultLocked||m.removed||!Independent(m.index)&&sides[m.team].outOfPlay||checkClock&&m.respawnAt>roundTime)return false;
            if(m.deployments==0)return true;
            if(!m.dead)return false;
            if(Rules.mode==BattleKind.LastStanding&&m.deaths>=Rules.lives)return false;
            if(Rules.unlimitedRespawn)return true;
            if(State==BattlePhase.Overtime&&!Rules.Front&&Rules.mode!=BattleKind.Escort&&
               (!Rules.overtimeSpawn||Rules.mode==BattleKind.LastStanding))return false;
            return Independent(m.index)||!Rules.Tickets||Rules.Front&&m.team==1||sides[m.team].tickets>0;
        }
        internal bool CanDispatch(int slot){
            if(!ActiveRival(slot)||!CanDeploy(members[slot+1]))return false;
            // The player's hull is committed at the end of the countdown.
            // Keep the first deck detail in reserve until it actually exists.
            return ticket!=AirTicket.Buy||members[slot+1].team!=PlayerTeam||
                Rules.Formation(slot)>=Airship.Complement(Rules.npcs);
        }
        internal bool VehicleBay(string site,ValleyCharacterDemo driver,int kind){
            if(!Managed)return CanSpawn(site,driver&&driver.Opposition);
            return MatchCanSpawn(site,TeamOf(driver),!driver)&&EquipmentAllowed(site,kind,driver);
        }
        bool SafePad(Vector3 point,int team,bool local,out bool exposed,bool indoor=false,bool preferCover=false){
            exposed=false;
            if(ValleyCitadel.Live&&!ValleyCitadel.Spawnable(point))return false;
            if(!layout.Contains(point)||!indoor&&(!player.world.Map.Walkable(point)||player.world.Map.UnsafeBank(point)||
                player.world.Map.RiverAbove(point+Vector3.up*.12f)))return false;
            if(!indoor&&(!ValleyQuarter.StreetSurface(point)||haveLevels&&ValleyTower.TryLocate(point,out _,out _,out _)))return false;
            // The ankle capsule alone lets packs and elbows start inside
            // flared tree roots. Use wider clearance at shoulder height.
            if(Physics.CheckCapsule(point+Vector3.up*.28f,point+Vector3.up*1.28f,.265f,
               player.interactionMask,QueryTriggerInteraction.Ignore)||
               Physics.CheckSphere(point+Vector3.up*.76f,.51f,player.interactionMask,QueryTriggerInteraction.Ignore))return false;
            if(Rules.mode is BattleKind.CaptureTheFlag or BattleKind.Escort){
                foreach(var item in cargo)if(item.carrier<0&&(point-item.position).sqrMagnitude<2.25f)return false;
            }
            if(!local&&StagingBattle&&selected!=null&&((point-selected.ground).sqrMagnitude<(Rules.Individual||SoloMission?81:6)||
                InReservedLane(point)))return false;
            for(int i=0;i<members.Length;i++){
                if(!Alive(i))continue;
                var p=Where(i);float d=(point-p).sqrMagnitude;
                if(d<2.25f)return false;
                if(members[i].team==team&&!(SoloMission&&local!=(i==0)))continue;
                if(d<81)return false;
                if(!exposed&&d<(preferCover?96*96:45*45)){
                    var eye=p+Vector3.up*1.06f;
                    var chest=point+Vector3.up*.81f;
                    if(!ClosedToControl(eye,chest)&&CanopyLoss(eye,chest)<.72f)exposed=true;
                }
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
        // Independent players still join at their selected HQ. Use the
        // approach yard to spread hostile first deployments around cover.
        bool OpeningPad(BattleMember member,BattlePost home,out Vector3 at){
            float best=float.NegativeInfinity;
            at=default;
            for(int k=0;k<56;k++){
                int turn=k+member.index*19;
                float radius=9+(turn%8)*3.4f;
                var dir=Quaternion.Euler(0,turn*137.508f,0)*layout.North;
                if(!Survey(home.point+dir*radius,out var point)||Mathf.Abs(point.y-home.point.y)>4||
                    !SafePad(point,member.team,false,out var exposed))continue;
                float nearest=(home.point-point).sqrMagnitude;
                for(int n=0;n<=Rules.Players;n++)if(Alive(n)&&Foes(members[n],member))
                    nearest=Mathf.Min(nearest,(Where(n)-point).sqrMagnitude);
                float score=Mathf.Sqrt(nearest)+(exposed?0:9);
                if(score<=best)continue;
                best=score;at=point;
                if(best>36)break;
            }
            return !float.IsNegativeInfinity(best);
        }
        // Deployment and the developer overlay must test the same ground,
        // including the tile check at the edge of a Territory spawn.
        bool SpawnPad(BattleMember m,BattlePost home,int turn,int k,out Vector3 point,out bool exposed){
            exposed=false;
            if(home.InBuilding)return StoryPad(m,home,turn,k,out point,out exposed);
            if(k<0){point=home.point;return m.index==0&&SafePad(point,m.team,true,out exposed);}
            float radius=home.home?4+((k+turn)%7)*3.2f:2+k%5*1.8f;
            var d=Quaternion.Euler(0,(k+turn)*137.508f,0)*Vector3.forward;
            return Survey(home.point+d*radius,out point)&&(!IsLand||home.home||CellAt(point)==CellAt(home.point))&&
                SafePad(point,m.team,m.index==0,out exposed);
        }
        bool SampleSpawn(BattleMember m,BattlePost home,out Vector3 at){
            if(Rules.Individual&&m.index!=0&&m.deployments==0&&OpeningPad(m,home,out at))return true;
            at=default;bool found=false;
            int turn=m.index*19+m.deployments*9;
            for(int k=m.index==0?-1:0;k<32;k++){
                if(!SpawnPad(m,home,turn,k,out var point,out bool exposed))continue;
                if(!exposed){at=point;return true;}
                if(!found){found=true;at=point;}
                if(k>=9)break;
            }
            return found;
        }
        // Do not stop searching when a surveyed pad has no corresponding
        // entry in the active map. Only a usable origin commits the choice.
        bool RivalPad(BattleMember m,BattlePost post,out Vector3 at,out int origin){
            at=default;
            origin=player.MatchOrigin(post.id);
            return origin>=0&&SampleSpawn(m,post,out at);
        }
        internal bool RivalSite(int slot,out Vector3 at,out int origin){
            var m=members[slot+1];
            var h=basesByTeam[m.team];
            if(m.deployments>0&&(Rules.Posts||IsLand)&&objectives.Count>0){
                // Price first, then the shortest route to an active public
                // objective. Keep the rotated order for ties and blocked pads.
                BattlePost preferred=null;
                int bestRank=-1;float shortest=float.PositiveInfinity;
                for(int i=0;i<objectives.Count;i++){
                    var post=objectives[(slot+m.deployments+i)%objectives.Count];
                    if(!MatchCanSpawn(post.id,m.team,false))continue;
                    int rank=post.parking?player.DeploymentRank(slot,post.id):0;
                    if(rank<bestRank)continue;
                    float cost=float.PositiveInfinity;
                    if(Rules.mode is BattleKind.Conquest or BattleKind.TotalWar)
                        foreach(var target in objectives){
                            if(target.locked||target.disabled||target.owner==m.team&&!target.contested)continue;
                            if(rank>0&&target.InBuilding)continue;
                            float gap=target.InBuilding?LevelCost(post.point,target):Vector3.Distance(post.point,target.point);
                            if(streets!=null&&!target.InBuilding)gap=streets.Cost(layout.Pixel(post.point),layout.Pixel(target.point),rank>0,gap);
                            cost=Mathf.Min(cost,gap);
                        }
                    if(rank==bestRank&&cost>=shortest)continue;
                    preferred=post;bestRank=rank;shortest=cost;
                }
                if(preferred!=null&&RivalPad(m,preferred,out at,out origin))return true;
                for(int i=0;i<objectives.Count;i++){
                    var post=objectives[(slot+m.deployments+i)%objectives.Count];
                    if(post==preferred||!MatchCanSpawn(post.id,m.team,false))continue;
                    if(RivalPad(m,post,out at,out origin))return true;
                }
            }
            return RivalPad(m,h,out at,out origin);
        }
        bool ReserveLocalSpawn(){
            if(!CanDeploy(members[0]))return false;
            if(cycleSelected||houseSelected)return EquipmentAllowed(selected.label,houseSelected?kit.scout>0?3:2:1);
            if(!byLabel.TryGetValue(selected.label,out var p))return false;
            if(SampleSpawn(members[0],p,out var position)){selected.ground=position;return true;}
            return false;
        }
        internal void DeployMember(int index,Vector3 at){
            var m=members[index];var side=sides[m.team];
            if(index==0){awaitingPlayer=false;playerRounds=player.Equipment?.Shots??0;}
            if(m.deployments>0&&!m.dead)return;
            if(!Independent(index)&&m.deployments>0&&Rules.Tickets&&!Rules.unlimitedRespawn&&(!Rules.Front||m.team==0)){
                side.ShiftTickets(-1);lastCost=side.name+" DEPLOY -1";
            }
            m.lastDamager=-1;
            Array.Fill(m.damageTime,-100f);
            m.lookoutUntil=0;m.lookoutChosen=false;m.tagPursuit=-1;m.tagRecallUntil=0;
            m.lastPosition=at;m.dead=false;m.lastDeploy=roundTime;m.deployments++;m.nextOrder=0;
            if(m.deployments==1)m.openingPosition=at;
            m.searchSite=-1;m.searchUntil=0;m.task=m.aidTarget=-1;m.aidUntil=m.nextAidRun=0;
            m.approachSite=m.bypassSite=-1;m.bypassUntil=0;m.mobilePatrol=false;
            m.rackUntil=m.rackRetry=0;
            if(index!=0){
                var n=Actor(index);m.name=n.name;n.ResetFloorTrip();
                if(m.deployments==1){
                    n.ResetFloorStats();
                    n.wallet.balance=InitialFunds;
                }
                EconomyReview?.Funded(m);
            }
            if(BattleRules.Developer)Debug.Log($"MATCH SPAWN n={m.index} team={m.team} life={m.deployments} at={at} tickets={side.tickets:F1}");
        }
        void Reward(BattleMember m,int amount,string text,bool cash=true){
            if(m==null||resultLocked)return;
            m.points+=amount;
            if(cash){player.MatchWallet(m.index,amount);EconomyReview?.Funded(m);timeline?.Paid(m,amount,text);}
            if(m.index==0)Notice(text+"  "+(amount>0?"+":"")+amount);
        }
        internal void SupplyAward(int index,int points,bool supply){
            if(!MatchLive||index<0||index>=members.Length)return;
            var m=members[index];if(supply)m.supply++;
            Reward(m,points,supply?"SUPPLY":"FIRST AID",false);
            // Supply credits are posted by the pack owner, outside MatchWallet.
            timeline?.Paid(m,points,supply?"SUPPLY":"FIRST AID");
        }
        internal void Shot(ValleyCharacterDemo shooter){
            if(!MatchLive)return;
            var m=Member(shooter);if(m==null)return;
            m.shots++;
            EconomyReview?.Combat(m,0);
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
            if(Foes(attacker,victim))EconomyReview?.Combat(attacker,1);
        }
        internal void RecordLoss(ValleyCharacterDemo target,int amount){
            if(!MatchLive||amount<=0)return;
            var victim=Member(target);
            if(victim!=null&&!victim.dead)victim.damageIn+=amount;
            if(riderStats!=null&&target&&target.patrolBike)BeginRecovery(target,4);
        }
        // Life time uses the same ticks as deployment and death. Movement
        // samples may be half a second apart and miss an entire short life.
        void CloseLife(BattleMember m){
            if(!m.dead&&!m.removed&&m.deployments>0)m.alive+=Mathf.Max(0,roundTime-m.lastDeploy);
        }
        void Death(BattleMember m){
            if(m.dead||resultLocked)return;
            LeaveAir(m.index);CloseLife(m);m.dead=true;m.deaths++;m.chain=0;
            if(m.deaths==1)m.firstLoss=roundTime;
            var side=sides[m.team];if(!Independent(m.index))side.deaths++;
            m.respawnAt=roundTime+Rules.respawn;
            if(m.index==0)awaitingPlayer=true;
            var deathPoint=Where(m.index);
            if(skirmishes.Count>=32)skirmishes.RemoveAt(0);
            skirmishes.Add(deathPoint);
            if(m.item>=0)DropCargo(m,deathPoint);
            int causeIndex=m.lastDamager;
            if(causeIndex<0||roundTime-m.damageTime[causeIndex]>7)causeIndex=m.index;
            var source=members[causeIndex];
            bool valid=Foes(source,m);
            if(valid){
                source.frags++;source.chain++;source.longest=Math.Max(source.longest,source.chain);
                if(causeIndex==0&&RandomInsertion)CountNajinKill(m.index);
                if(!Independent(causeIndex))sides[source.team].kills++;
                EconomyReview?.Combat(source,2);
                Reward(source,Rules.killPoints,"KILL");
                if(!Independent(causeIndex)&&Rules.mode is BattleKind.TeamDeathmatch or BattleKind.FreeForAll or BattleKind.Sandbox)
                    sides[source.team].points++;
                for(int k=0;k<m.damageTime.Length;k++){
                    if(k==causeIndex||roundTime-m.damageTime[k]>9||Foes(members[k],source))continue;
                    members[k].assists++;Reward(members[k],Rules.assistPoints,"ASSIST");
                }
            }else if(!Independent(m.index)&&Rules.penalties&&Rules.mode is BattleKind.TeamDeathmatch or BattleKind.FreeForAll){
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
                var side=sides[m.team];if(Independent(i)||side.outOfPlay)continue;
                if(Alive(i))side.alive++;
                // A spare life is not a respawn during sudden death.
                if(Rules.mode!=BattleKind.LastStanding||!m.dead||CanDeploy(m,false))side.remaining++;
            }
        }
        void Eliminate(int team){
            // Keep the roster for the final ledger. Retire the scene actors
            // from target searches and vehicle seats without awarding a kill.
            for(int i=0;i<members.Length;i++){
                var m=members[i];if(Independent(i)||m.team!=team||m.removed)continue;
                CloseLife(m);m.dead=true;inPost[i]=-1;
                if(i==0){
                    player.EndPhone(false);player.RetireFromMatch();
                    if(!Active)ReturnAfterDeath();
                    continue;
                }
                var a=Actor(i);if(!a)continue;
                a.RetireFromMatch();a.gameObject.SetActive(false);
                Destroy(a.gameObject);player.rivals[i-1]=null;
            }
            sides[team].alive=sides[team].remaining=sides[team].posts=0;
            foreach(var p in objectives){
                p.present[team]=0;
                if(p.owner==team||p.lead==team){p.owner=p.lead=-1;p.progress=0;}
                int present=0;foreach(int n in p.present)if(n>0)present++;
                p.contested=present>1;SyncPost(p);
            }
            Notice(sides[team].name+"  ELIMINATED");
        }
        void UpdateStatistics(){
            float span=roundTime-nearEnd;nearEnd=roundTime;
            for(int i=0;i<members.Length;i++){
                if(!Alive(i))continue;
                var m=members[i];var a=Actor(i);var at=Where(i);
                float delta=(at-m.lastPosition).magnitude;m.lastPosition=at;
                if(delta>span*38+1)delta=0;
                var car=i==0?player.Car:a.armor;
                bool bike=i==0?player.Bicycle:a.patrolBike;
                var berth=Rider(i);
                if(berth!=null){
                    if(!berth.Aboard)continue;
                    m.riding+=Mathf.Min(span,roundTime-m.lastDeploy);
                    if(berth.AtHelm){
                        m.carDistance+=delta;
                        if(berth.ship.Occupants>0){
                            m.transport+=delta;
                            int earned=Mathf.FloorToInt(m.transport/Rules.transportMeters)-m.deliveries;
                            if(earned>0){m.deliveries+=earned;Reward(m,Rules.transportPoints*earned,"TRANSPORT");}
                        }
                    }
                    continue;
                }
                if(car){
                    m.riding+=Mathf.Min(span,roundTime-m.lastDeploy);
                    if(car.DrivesMatchVehicle(a)){
                        m.carDistance+=delta;
                        if(car.Scout&&delta>0){
                            bool passenger=false;
                            for(int j=1;j<car.places.Length;j++){
                                var seat=car.places[j];
                                if(!seat.Settled||Enemies(a,seat.actor))continue;
                                passenger=true;break;
                            }
                            if(passenger){
                                m.transport+=delta;
                                int earned=Mathf.FloorToInt(m.transport/Rules.transportMeters)-m.deliveries;
                                if(earned>0){
                                    m.deliveries+=earned;Reward(m,Rules.transportPoints*earned,"TRANSPORT");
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
            m.lastRescue=roundTime+Rules.serviceCooldown;Reward(m,Rules.repairPoints,recovered?"RECOVERY":"REPAIR");
        }
        void Notice(string status){news=status;newsUntil=roundTime+2.7f;}
    }
    internal sealed partial class ValleyCharacterDemo {
        internal void RetireFromMatch(){
            ReleaseBike();
            if(armor)armor.RetireCrew(this);
        }
    }
    public sealed partial class ValleyPlayer {
        internal void RetireFromMatch(){
            StopLift();DropTow();
            if(Car)Car.RetireCrew(null);
            if(!Bicycle)return;
            melee?.Hide();RestoreRidingLens();Equipment.StowImmediately();
            var bike=Bicycle;Bicycle=null;bike.Dismount();
        }
        internal void MatchWallet(int index,int amount){
            var w=index==0?account:soldiers[index-1];
            if(w!=null)w.balance+=amount;
        }
    }
}
