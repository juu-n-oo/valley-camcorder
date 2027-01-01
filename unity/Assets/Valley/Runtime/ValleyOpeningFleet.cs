using UnityEngine;

namespace ValleyCamcorder {
    // Reserve a small supplement at each team's home depot. A credit is
    // committed only when the vehicle exists, never on a quote or on descent.
    public sealed partial class ValleyStrategicView {
        internal const int OpeningBikes=2,OpeningMotors=1;
        internal bool GrantsActive=>Managed&&Rules!=null&&Rules.allowVehicles&&!Rules.Individual&&
            Rules.openingCredit<0&&!resultLocked&&roundTime<=30;
        internal int LaunchSupplement(ValleyCharacterDemo rider,string site,bool motor){
            if(!GrantsActive||string.IsNullOrEmpty(site)||!IsHq(site)||
                (motor?!Rules.HasVehicles:!Rules.HasBikes))return 0;
            var m=Member(rider);
            if(m==null||m.removed||m.deployments!=(rider?1:0)||m.team<0||m.team>=sides.Length)return 0;
            var side=sides[m.team];
            if(side.outOfPlay&&!Independent(m.index)||basesByTeam[m.team].id!=site)return 0;
            int left=motor?OpeningMotors-side.launchCars:OpeningBikes-side.launchBikes;
            // A local player can still change the selected vehicle while in
            // setup. The actual countdown reserves just the chosen category.
            if(!SoloMission&&rider&&m.team==PlayerTeam&&!firstSpawn&&
                (motor?houseSelected:cycleSelected))left--;
            if(!Independent(m.index)&&left<=0)return 0;
            int maximum=motor?Mathf.Max(Rules.scoutPrice+7*Rules.scoutTrim+Rules.scoutBurner,
                Rules.armorPrice+5*Rules.hullTrim+Rules.trackUpgrade+
                Mathf.Max(Rules.cannonUpgrade,Mathf.Max(Rules.rocketUpgrade,Rules.burnerUpgrade))):Rules.cyclePrice;
            return Mathf.Max(0,maximum-InitialFunds);
        }
        internal void GrantLaunch(ValleyCharacterDemo actor,string site,bool motor,int value,ValleyPlayer.Wallet buyer){
            if(value<=0)return;
            if(!actor&&SoloMission){buyer.balance+=value;return;}
            var side=sides[TeamOf(actor)];
            if(motor)side.launchCars++;else side.launchBikes++;
            side.launchSpent+=value;buyer.balance+=value;
            Debug.Log($"MATCH LAUNCH side={side.name} item={(motor?"car":"bike")} buyer={Member(actor).index} site={site} aid={value} total={side.launchSpent} motors={side.launchCars} bikes={side.launchBikes}");
        }
        internal int DeploymentAid=>selected==null||DeploymentPrice<=0?0:
            Mathf.Min(Mathf.Max(0,DeploymentPrice-BalanceAtDeploy),LaunchSupplement(null,selected.label,houseSelected));
    }
    public sealed partial class ValleyPlayer {
        int LaunchAid(ValleyCharacterDemo actor,string site,bool motor)=>Teams&&StrategicView.Managed?
            StrategicView.LaunchSupplement(actor,site,motor):0;
    }
}
