using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        internal bool ReviewDepotOK{get;private set;}
        internal IEnumerator ReviewPassenger(System.Action<string> save){
            ReviewDepotOK=false;
            var car=player.Car;
            if(!car||!car.Scout||!car.DrivesMatchVehicle(null)){Debug.LogError("MATCH CREW missing player scout driver");yield break;}
            var input=player.rideControls;
            float until=Time.realtimeSinceStartup+8;
            try{
                while(car&&player.Car==car&&Mathf.Abs(car.Speed)>.3f&&Time.realtimeSinceStartup<until){
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.down*Mathf.Sign(car.Speed)};
                    yield return null;
                }
            }finally{player.rideControls=input;}
            int target=1;
            if(!car||player.Car!=car)yield break;
            while(target<car.places.Length&&car.places[target].Taken)target++;
            if(target==car.places.Length||!car.Transfer(car.localSeat,target)){Debug.LogError("MATCH CREW no free passenger seat or driving");yield break;}
            var local=members[0];
            float meters=local.carDistance,transport=local.transport;
            int awards=local.deliveries;
            until=Time.realtimeSinceStartup+8;
            float start=roundTime;
            while(car&&player.Car==car&&Time.realtimeSinceStartup<until&&
                  (!car.localSeat.Settled||roundTime-start<1.6f))yield return null;
            if(!car||player.Car!=car||!car.localSeat.Settled)yield break;
            ReviewDepotOK=car.localSeat.index==target&&!car.DrivesMatchVehicle(null)&&
                meters==local.carDistance&&transport==local.transport&&awards==local.deliveries;
            Debug.Log($"MATCH CREW pass={ReviewDepotOK} seat={car.localSeat.index} driver={car.places[0].Taken} distanceCredit={local.carDistance-meters:F3} transportCredit={local.transport-transport:F3} duration={roundTime-start:F1}");
            if(save!=null){yield return new WaitForEndOfFrame();save("03-Passenger");}
        }
        internal bool ReviewGeometry(){
            var probe=new BattlePost("OVAL",Vector3.zero,6,2);
            probe.Configure(new ValleyStrategicLayout.Point{radiusEast=9,radiusSouth=4,height=1.6f},
                layout.North,true);
            var east=Vector3.Cross(Vector3.up,layout.North);
            if(!probe.Contains(east*8.95f)||probe.Contains(east*9.1f)||probe.Contains(layout.North*4.01f)||
               probe.Contains(east*7+layout.North*3)||!probe.Contains(layout.North*3.99f)||probe.Contains(Vector3.up*1.61f))return false;
            int centres=0,blocked=0,clear=0;
            foreach(var p in objectives){
                if(p.disabled||p.locked)continue;
                bool accepted=EligiblePost(p,p.point);
                if(accepted)centres++;
                else Debug.LogWarning($"MATCH ZONE centre obstructed site={p.id} at={p.point}");
                int inZone=0,hidden=0;
                for(int k=0;k<16;k++){
                    var direction=Quaternion.Euler(0,k*22.5f,0)*layout.North;
                    if(!Survey(p.point+direction*p.radius*.7f,out var sample)||!p.Contains(sample))continue;
                    if(EligiblePost(p,sample))inZone++;else hidden++;
                }
                blocked+=hidden;clear+=inZone;
                Debug.Log($"MATCH ZONE site={p.id} centre={accepted} ellipse={p.ellipse} r={p.radius:F1} h={p.height:F1} pass={inZone} hidden={hidden} bay={p.bikeLimit}/{p.vehicleLimit}");
            }
            Debug.Log($"MATCH ZONE oval=True centres={centres} clear={clear} blocked={blocked}");
            return !Rules.Posts||objectives.Count==0||centres>0;
        }
        internal bool ReviewIssued(string type)=>type switch{
            "bike"=>player.Bicycle!=null,
            "car"=>player.Car&&!player.Car.Scout,
            "scout"=>player.Car&&player.Car.Scout,
            _=>true
        };
        internal bool CheckBayMap(string needed=null,bool bike=false){
            int clipped=0,overlap=0;
            bool visible=needed==null;
            for(int i=0;i<bayObstacleCount;i++){
                Rect r=bayObstacles[i];
                if(r.xMin<0||r.xMax>Screen.width||r.yMin<0||r.yMax>Screen.height)clipped++;
                for(int j=0;j<i;j++)if(r.Overlaps(bayObstacles[j])){
                    overlap++;
                    Debug.LogWarning($"MATCH BAYS overlap rect={r} obstructed={bayObstacles[j]}");
                }
            }
            foreach(var spot in sites)if(spot.label==needed){
                Rect hit=bike?spot.cycleRect:spot.combatRect;
                visible=hit.width>0&&hit.height>0;
            }
            Debug.Log($"MATCH BAYS entries={bayObstacleCount} overlap={overlap} clipped={clipped} need={needed} visible={visible}");
            return visible&&overlap==0&&clipped==0;
        }
        internal IEnumerator ReviewDepot(string type,System.Action<string> save=null){
            ReviewDepotOK=false;
            bool observer=type=="observer",bike=type=="bike";
            if(!observer&&Rules.mode!=BattleKind.Conquest){
                Debug.LogError("MATCH DEPOT requires Conquest");yield break;
            }
            int life=members[0].deployments;
            player.EndPhone(false);
            Debug.Log($"MATCH DEPOT trigger={type} life={life} hp={player.Health} team={PlayerTeam}");
            player.FireDamage(10000);
            float timeout=Time.realtimeSinceStartup+45;
            // Exercise the normal Space shortcut or wait for the
            // entire death replay to finish with no simulated input.
            var original=player.rideControls;
            bool automatic=BattleRules.Has("--match-autodeploy");
            int held=0;
            float peak=0;
            try{
                while((stage!=Stage.Selecting||!observer&&!CanDeploy(members[0]))&&!MatchEnded&&Time.realtimeSinceStartup<timeout){
                    bool press=!automatic&&player.Rewinding&&!Active;
                    player.rideControls=new ValleyPlayer.Controls{jump=press};
                    if(press){held++;peak=Mathf.Max(peak,player.holdRespawn);}
                    yield return null;
                }
            }finally{player.rideControls=original;}
            Debug.Log($"MATCH RESPAWN input={held} peakHold={peak:F3} stage={stage} canSpawn={CanDeploy(members[0])} death={members[0].dead} t={roundTime:F1}");
            bool userPath=held>0&&peak>=.8f&&!player.AutoMapOpened;
            bool autoPath=held==0&&player.AutoMapOpened&&player.MapCountdown==0;
            Debug.Log($"MATCH RETURN automatic={automatic} observed={autoPath} shortcut={userPath}");
            if(!(automatic?autoPath:userPath)||!members[0].dead||stage!=Stage.Selecting||MatchEnded){
                Debug.LogError($"MATCH DEPOT death did not reach selection state={stage} phase={State}");yield break;
            }
            if(observer){
                ReviewDepotOK=Active&&strategic.enabled&&!player.view.enabled;
                if(Rules.mode==BattleKind.LastStanding&&Rules.lives==1)ReviewDepotOK&=!CanDeploy(members[0]);
                Debug.Log($"MATCH OBSERVER joined={ReviewDepotOK} deployable={CanDeploy(members[0])}");yield break;
            }
            int kind=bike?1:type=="scout"?3:2;
            string wanted=BattleRules.Param("--match-site");
            BattlePost chosen=null;
            foreach(var p in objectives){
                if(p.disabled||p.locked||wanted!=null&&wanted!=p.id||
                   !EquipmentAllowed(p.id,kind)||p.contested)continue;
                chosen=p;break;
            }
            if(chosen==null){Debug.LogError("MATCH DEPOT no compatible objective "+wanted);yield break;}
            int Stock(string label)=>bike?player.AvailableCycles(label):player.AvailableCombat(label);
            string id=chosen.id;string h=basesByTeam[PlayerTeam].id;
            int foe=(PlayerTeam+1)%sides.Length;
            chosen.owner=chosen.lead=foe;chosen.progress=1;SyncPost(chosen);
            bool deny=!VehicleBay(id,null,kind);
            chosen.owner=chosen.lead=PlayerTeam;chosen.contested=true;SyncPost(chosen);
            deny&=Stock(id)==0;
            chosen.contested=false;SyncPost(chosen);
            if(!deny||!VehicleBay(id,null,kind)){
                Debug.LogError("MATCH DEPOT ownership or contest bypass "+id);yield break;
            }
            int local=Stock(id),pool=Stock(h);
            Debug.Log($"MATCH DEPOT inject side={PlayerTeam} site={id} deny={deny} local={local} team={pool} rules={Rules.mode}");
            if(local<1||local>2||pool<1){Debug.LogError("MATCH DEPOT stock bounds "+id);yield break;}
            // Grant purchasing credit only here. Issue, spawn clearance and charging go
            // through the same delayed map deployment as a live player.
            bool shop=BattleRules.Has("--match-shop");
            if(shop){
                int cost=bike?ValleyPlayer.BicyclePrice:ValleyPlayer.Price(type=="scout"?scoutProfile:houseProfile);
                int shortByOne=cost-1;
                player.account.balance=shortByOne;
                int spent=player.account.spent;
                bool accepted=SelectDeployment(id,type);
                int gap=cost-Rules.startingCredit;
                bool blockedPurchase=!accepted&&TooExpensive&&DeploymentPrice==cost&&stage==Stage.Selecting&&
                    Stock(id)==local&&Stock(h)==pool&&player.account.balance==shortByOne&&player.account.spent==spent;
                Debug.Log($"MATCH SHOP item={type} base={Rules.startingCredit} price={cost} gap={gap} killsOnly={Mathf.CeilToInt(gap/(float)Mathf.Max(1,Rules.killPoints))} blocked={blockedPurchase}");
                if(!blockedPurchase||gap<=0){Debug.LogError("MATCH SHOP underfunded order "+id);yield break;}
                player.account.balance=cost;
            }else player.account.balance+=2000;
            if(save!=null){
                yield return null;yield return new WaitForEndOfFrame();
                save("03-ForwardBays");
                if(!CheckBayMap(id,bike)){Debug.LogError("MATCH DEPOT blocked selection "+id);yield break;}
            }
            int cash=player.account.balance;
            if(!SelectDeployment(id,type)){Debug.LogError("MATCH DEPOT selection or runway "+id);yield break;}
            int price=DeploymentPrice;
            timeout=Time.realtimeSinceStartup+65;
            while(Active&&!MatchEnded&&Time.realtimeSinceStartup<timeout)yield return null;
            ReviewDepotOK=ReviewIssued(type)&&!Active&&!MatchEnded&&members[0].deployments==life+1&&
                player.account.balance==cash-price&&(!shop||cash==price&&player.account.balance==0)&&local-1==Stock(id)&&pool-1==Stock(h);
            Debug.Log($"MATCH DEPOT pass={ReviewDepotOK} site={id} type={type} life={members[0].deployments} local={Stock(id)} team={Stock(h)} bill={cash-player.account.balance}/{price}");
        }
        internal bool ReviewDesk(int mode){
            if(Rules.mode!=BattleKind.Sandbox||!MatchLive)return false;
            debugMatch=mode!=0;
            DeskCamera(mode);
            bool good=deskLens==mode&&strategic.enabled==(mode!=0)&&player.view.enabled==(mode==0);
            Debug.Log($"MATCH DESK pass={good} lens={deskLens} scene={MatchTime:F1}");
            return good;
        }
    }
}
