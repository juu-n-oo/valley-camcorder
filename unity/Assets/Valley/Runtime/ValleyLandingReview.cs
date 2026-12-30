using UnityEngine;

namespace ValleyCamcorder {
    // Opt-in tests run from the normal deployment screen. No actor is
    // moved or charged to simulate the occupied strip.
    public sealed partial class ValleyStrategicView {
        int landingCost,landingAid,landingBalance,landingSpent,landingLife;
        bool landingProbe;
        internal bool ProbeLanding(){
            if(!Managed||selected==null||stage!=Stage.Countdown||members==null)return false;
            landingCost=DeploymentPrice;landingAid=DeploymentAid;
            landingBalance=player.account.balance;landingSpent=player.account.spent;
            landingLife=members[0].deployments;
            var before=player.transform.position;
            int stock=houseSelected?player.AvailableCombat(selected.label):player.AvailableCycles(selected.label);
            var side=sides[PlayerTeam];int subsidy=side.launchSpent;
            // Check that a simultaneous departure makes the exact selected
            // strip fail validation, then find a different usable strip.
            bool swap=false;var site=selected.label;
            if(!LaunchReserved)swap=CheckLanding();
            else{
                var obstruction=launch+heading*3;
                swap=player.ProbeBlockedRack(obstruction,()=>!DepartureStillOpen()&&CheckLanding()&&DepartureStillOpen());
            }
            bool clean=members[0].deployments==landingLife&&player.account.balance==landingBalance&&
                player.account.spent==landingSpent&&side.launchSpent==subsidy&&player.transform.position==before&&
                stock==(houseSelected?player.AvailableCombat(site):player.AvailableCycles(site));
            landingProbe=clean&&swap;
            Debug.Log($"MATCH PAD pass={landingProbe} legal={swap} unchanged={clean} site={site} kind={LaunchKind} cash={landingBalance} cost={landingCost} aid={landingAid}");
            return landingProbe;
        }
        internal bool VerifyLanding(){
            int paid=player.account.spent-landingSpent;
            bool ok=landingProbe&&!Active&&MatchLive&&player.view.enabled&&!strategic.enabled&&
                members[0].deployments==landingLife+1&&paid==landingCost&&
                player.account.balance==landingBalance+landingAid-paid;
            foreach(var team in sides){
                ok&=team.launchBikes<=OpeningBikes&&team.launchCars<=OpeningMotors&&team.launchSpent>=0;
                Debug.Log($"MATCH LAUNCH LIMIT side={team.name} bikes={team.launchBikes} cars={team.launchCars} paid={team.launchSpent}");
            }
            Debug.Log($"MATCH LANDED pass={ok} paid={paid} wallet={player.account.balance} lives={members[0].deployments} hp={player.Health} spawn={player.transform.position:F2}");
            return ok;
        }
    }
}
