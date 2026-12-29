using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // The pilot's safe *foot* position is not necessarily the launch point.
        // Check the actual launch strip again when the aerial descent finishes.
        internal bool LaunchClear(Vector3 origin,Vector3 heading,ValleyCharacterDemo driver=null){
            if(!Managed)return true;
            var crew=Member(driver);
            if(crew==null||SupplyCut(origin))return false;
            float avoid=Rules.Individual&&crew.deployments==0?12:81;
            Vector3 axis=Vector3.ProjectOnPlane(heading,Vector3.up).normalized;
            for(int i=0;i<members.Length;i++){
                if(i==crew.index||!Alive(i))continue;
                var delta=Where(i)-origin;
                float gap=delta.sqrMagnitude;
                if(gap>13*13)continue;
                if(members[i].team!=crew.team&&gap<avoid)return false;
                // Don't drive straight into a squadmate during camera handoff.
                float along=Mathf.Clamp(Vector3.Dot(delta,axis),0,8);
                if((delta-axis*along).sqrMagnitude<1.32f*1.32f)return false;
            }
            return true;
        }
        internal bool SelectDeployment(string home,string type){
            bool bike=type=="bike",car=type=="car"||type=="scout";
            if(!Choose(home,bike)){
                Debug.LogWarning($"MATCH SELECT denied step=choose site={home} type={type} stage={stage} available={CanSpawn(home)}");
                return false;
            }
            if(car){
                kit=type=="scout"?scoutProfile:houseProfile;
                ChooseHouse();
                if((kit.scout>0)!=(type=="scout"))return false;
            }
            bool accepted=Deploy();
            if(!accepted)Debug.LogWarning($"MATCH SELECT denied step=deploy site={home} type={type} stage={stage} restricted={SelectedRestricted} stock={OutOfStock} need={DeploymentPrice} credit={player.CombatScore} runwayBlocked={blocked} available={CanSpawn(home)}");
            return accepted;
        }
        // Restocking is charged to the original faction, even if a forward depot changes hands.
        internal int DepotTeam(string id){
            if(!Managed||string.IsNullOrEmpty(id)||!byLabel.TryGetValue(id,out var p))return -1;
            return Rules.Individual&&p.home?PlayerTeam:p.owner;
        }
        internal int DepotLimit(string id,bool motor){
            if(string.IsNullOrEmpty(id))return 0;
            if(!Managed)return IsHq(id)?ValleyPlayer.HqCapacity:0;
            if(!byLabel.TryGetValue(id,out var p)||!p.parking||p.owner<0||!Rules.allowVehicles||
               (motor?!Rules.HasVehicles:!Rules.HasBikes)||sides[p.owner].outOfPlay)return 0;
            if(DeploymentAllowed!=null&&(!DeploymentAllowed(id,0)||
               (motor?!DeploymentAllowed(id,2)&&!DeploymentAllowed(id,3):!DeploymentAllowed(id,1))))return 0;
            if(Rules.mode==BattleKind.TotalWar&&!SupportAvailable(p.owner,motor))return 0;
            if(p.home)return ValleyPlayer.HqCapacity;
            if(!MatchCanSpawn(id,p.owner,false)||p.contested||!p.connected)return 0;
            return motor?p.vehicleLimit:p.bikeLimit;
        }
        internal bool TeamReservation(int team,bool motor){
            return Managed&&StagingBattle&&PlayerTeam==team&&!Solo&&selected!=null&&
                (motor?houseSelected:cycleSelected);
        }
        internal bool FitDepartureKit(string site,HouseKit item){
            if(!Managed||DeploymentAllowed==null)return true;
            if(DeploymentAllowed(site,item.scout>0?3:2))return true;
            if(item.scout>0&&DeploymentAllowed(site,2)){item.Preset(1);return item.scout==0;}
            if(item.scout==0&&DeploymentAllowed(site,3)){item.ScoutSet(3);return item.scout!=0;}
            return false;
        }
        bool BayOpen(string site)=>DepotLimit(site,false)>0||DepotLimit(site,true)>0;
        bool SelectedRestricted=>selected!=null&&Managed&&!EquipmentAllowed(selected.label,houseSelected?kit.scout>0?3:2:cycleSelected?1:0);
    }
    public sealed partial class ValleyPlayer {
        int DepotFree(string site,bool motor,bool npc=false){
            if(string.IsNullOrEmpty(site))return 0;
            var field=StrategicView;
            int local=field?field.DepotLimit(site,motor):site.EndsWith(" HQ")?HqCapacity:0;
            if(local==0)return 0;
            bool managed=field&&field.Managed;
            int team=managed?field.DepotTeam(site):-1;
            int teamLeft=HqCapacity;
            if(motor){
                foreach(var issue in combatIssued){
                    if(issue.site==site)local--;
                    if(managed&&issue.team==team)teamLeft--;
                }
            }else{
                foreach(var issue in issued){
                    if(issue.site==site)local--;
                    if(managed&&issue.team==team)teamLeft--;
                }
            }
            if(npc&&field){
                if(field.Reserved(site,motor))local--;
                if(field.TeamReservation(team,motor))teamLeft--;
            }
            return Mathf.Max(0,Mathf.Min(local,teamLeft));
        }
    }
}
