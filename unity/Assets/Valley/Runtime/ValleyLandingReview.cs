using UnityEngine;

namespace ValleyCamcorder {
    // Opt-in tests run from the normal deployment screen. No actor is
    // moved or charged to simulate the occupied strip.
    public sealed partial class ValleyStrategicView {
        int landingCost,landingAid,landingBalance,landingSpent,landingLife;
        bool landingProbe;
        internal bool TurnaroundOk { get; private set; }
        // Start on a real vehicle with sufficient credit. Use a destruction
        // event, the full death replay and a different order on each return.
        internal System.Collections.IEnumerator CheckTurnaround(System.Action<string> save){
            TurnaroundOk=false;
            if(!player.Car||!MatchLive)yield break;
            for(int pass=0;pass<2;pass++){
                int life=members[0].deployments;
                var start=player.transform.position;
                float until=Time.realtimeSinceStartup+62;
                if(!player.Car||player.Health<=0||Active)yield break;
                player.Car.Damage(125,true);
                while(!MatchEnded&&(stage!=Stage.Selecting||!CanDeploy(members[0]))&&Time.realtimeSinceStartup<until)yield return null;
                if(stage!=Stage.Selecting||!CanDeploy(members[0])||!members[0].dead){
                    Debug.LogError($"RETURN blocked stage={stage} clock={roundTime:F1} hp={player.Health} dead={members[0].dead}");yield break;
                }
                yield return new WaitForEndOfFrame();
                save?.Invoke("03-Return"+pass);
                string type=pass==0?"car":"foot";
                if(!SelectDeployment(Home,type)||!ProbeLanding())yield break;
                until=Time.realtimeSinceStartup+60;
                while(Active&&!MatchEnded&&Time.realtimeSinceStartup<until)yield return null;
                if(Active||!VerifyLanding()||members[0].deployments!=life+1||!ReviewIssued(type))yield break;
                player.EndPhone(false);
                float separation=Vector3.Distance(start,player.transform.position);
                bool spread=!RandomInsertion||separation>8;
                Debug.Log($"RETURN checked={pass+1} ride={type} hp={player.Health} spread={separation:F2} pass={spread}");
                if(!spread)yield break;
                yield return new WaitForEndOfFrame();
                save?.Invoke("03-NewLife"+pass);
            }
            TurnaroundOk=true;
        }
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
