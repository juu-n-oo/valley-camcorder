using System;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        const float LandingRetry=.38f, LandingGrace=3.8f;
        float landingCheck,landingExpiry;
        string landingReason;
        int landingAttempts;
        int LaunchKind=>houseSelected?(kit.scout>0?3:2):cycleSelected?1:0;
        bool FitsDeparture(Vector3 at,Vector3 axis)=>player.FreeDeparture(at,axis,false)&&
            LaunchClear(selected.label,at,axis)&&FitsLaunch(at,axis,houseSelected)&&
            (!houseSelected||!player.Teams||!ValleyCharacterDemo.ReservedFlight(null,at,Quaternion.LookRotation(axis),ValleyNajin.ChildScale))&&
            (!Managed||LevelDeparture(selected.label,LaunchKind,at,axis));
        bool InReservedLane(Vector3 point){
            if(!LaunchReserved)return false;
            var delta=point-launch;
            var closest=delta-heading*Mathf.Clamp(Vector3.Dot(delta,heading),0,8);
            return closest.sqrMagnitude<(Rules.Individual?81:6.25f);
        }
        void ResetLanding(){
            landingExpiry=landingCheck=0;landingReason=null;landingAttempts=0;
        }
        // A squad can occupy the selected pad while the camera is approaching.
        // Revalidate before descending and at touchdown. Re-route a lost post
        // to the player's own headquarters only if that kit is legal there.
        bool CheckLanding(){
            if(selected==null)return false;
            if(RandomInsertion)return TryDrop();
            if(CanSpawn(selected.label)&&!OutOfStock&&!TooExpensive&&
                (!Managed||ReserveLocalSpawn())&&(!houseSelected&&!cycleSelected||DepartureStillOpen()||Runway()))return true;
            if(!Managed||selected.label==basesByTeam[PlayerTeam].id)return false;
            var hq=basesByTeam[PlayerTeam];
            if(!CanSpawn(hq.id)||!EquipmentAllowed(hq.id,LaunchKind))return false;
            var origin=selected;
            var home=Array.Find(sites,s=>s.label==hq.id&&s.available);
            if(home==null)return false;
            selected=home;
            if(OutOfStock||TooExpensive||!ReserveLocalSpawn()||(houseSelected||cycleSelected)&&!Runway()){
                selected=origin;return false;
            }
            Notice("DEPLOYING AT "+home.label);
            Debug.Log($"MATCH REDIRECT from={origin.label} to={home.label} kind={LaunchKind}");
            return true;
        }
        bool AwaitLanding(){
            if(elapsed<landingCheck)return false;
            if(CheckLanding())return true;
            string reason=selected==null||!CanSpawn(selected.label)?"SITE UNAVAILABLE":
                OutOfStock?"RACK EMPTY":TooExpensive?"LOW SCORE":houseSelected||cycleSelected?"LAUNCH AREA BLOCKED":"NO SAFE SPAWN";
            WaitForLanding(reason);
            return false;
        }
        void WaitForLanding(string reason){
            if(landingAttempts++==0)landingExpiry=elapsed+LandingGrace;
            landingCheck=elapsed+LandingRetry;
            if(elapsed<landingExpiry)return;
            // An actually blocked map must remain playable without charging
            // for a life or silently consuming a different vehicle.
            Debug.LogWarning($"MATCH DEFER site={selected?.label} kind={LaunchKind} tries={landingAttempts} reason={reason}");
            bool equipment=houseSelected||cycleSelected;
            cycleSelected=houseSelected=false;
            ResetLanding();
            if(selected!=null&&!CanSpawn(selected.label))selected=null;
            if(selected==null&&Managed&&!SpectatorOnly){
                var baseId=basesByTeam[PlayerTeam].id;
                selected=Array.Find(sites,s=>s.label==baseId&&s.available&&CanSpawn(s.label));
            }
            blocked=true;
            landingReason=equipment&&selected!=null?reason+"   /   FOOT SELECTED":reason;
            Notice(reason);
            // Expiry cancels only the request. Booking a fresh lane or
            // dropping on foot must work even when the old post was lost.
            PlaceOverview();Enter(Stage.Selecting);
            if(RandomInsertion){PrepareDrop();blocked=true;landingReason=reason;}
        }
        // Only called once the purchase and footprint checks have passed.
        // Warp re-enables the controller. Doing this before the wheel survey
        // makes the driver themselves look like an occupied starting bay.
        void PlaceCrew(){
            var point=houseSelected||cycleSelected?launch:selected.ground;
            float yaw=houseSelected||cycleSelected?Quaternion.LookRotation(heading).eulerAngles.y:eyeRotation.eulerAngles.y;
            if(Solo&&contactSite!=null)yaw=Quaternion.LookRotation((contactSpawns[0]+contactSpawns[1])*.5f-point).eulerAngles.y;
            if(player.Health<=0||player.Rewinding)player.RespawnAt(point,yaw,0);
            else{player.Warp(point,yaw,0);player.IssueLoadout();}
            player.SelectPatrolBase(selected.label);
            player.Mobilize();
            player.CombatBoundary.Reset();
        }
    }
}
