using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // Wait only for a genuinely stalled approach. A moving pickup, a detour
        // on foot, stairs in use, fighting or an ongoing mount all reset the watch.
        ValleyBicycle watchedPickup,delayedPickup;
        Vector3 pickupOrigin,cycleOrigin,delayedOrigin;
        float pickupWait,pickupDistance,retryPickupAt;
        bool PickupBlocked(ValleyBicycle bike,Vector3 at)=>bike==delayedPickup&&
            Time.time<retryPickupAt&&(bike.transform.position-delayedOrigin).sqrMagnitude<2.25f&&
            (bike.transform.position-at).sqrMagnitude>1.45f*1.45f;

        void WatchPickup(Vector3 at,float dt,bool busy){
            if(!intent||busy||!guide.StrategicView.Managed||!raidGoal.HasValue||BusyContact||
                intent.Claim!=this||intent.Occupied||intent.Rolling||FloorActive||OnFlightOrLanding(at)||
                attackEntry.Active||lowAim>.1f||Retracing){
                watchedPickup=null;pickupWait=0;return;
            }
            var pos=intent.transform.position;
            float gap=Vector3.Distance(pos,at);
            if(watchedPickup!=intent||gap<=1.45f||(pickupOrigin-at).sqrMagnitude>.65f*.65f||
                (cycleOrigin-pos).sqrMagnitude>.55f*.55f||gap<pickupDistance-.40f){
                watchedPickup=intent;pickupOrigin=at;cycleOrigin=pos;
                pickupDistance=gap;pickupWait=0;return;
            }
            pickupWait+=dt;
            if(pickupWait<4||stillAge<4)return;
            if(ledger!=null&&++ledger.pickupReleases<=8)
                FieldFrameReport.Trace($"MATCH PICKUP RELEASE id={MatchSlot+1} t={guide.StrategicView.MatchTime:F1} at={at:F2} bike={pos:F2} gap={gap:F2} age={pickupWait:F2} budget={rideDelay:F2} owned={intent==parked} goal={raidGoal.Value:F2}");
            delayedPickup=intent;delayedOrigin=pos;retryPickupAt=Time.time+12;
            // Only give up this claim. Ownership and the actual bike stay intact.
            ReleaseBike();rideDelay=1.5f;
            watchedPickup=null;pickupWait=0;
            if(firstStep>=0&&EntryDistance(at)>2.4f){firstStep=-1;landingCount=landingIndex=0;}
            path.Clear();remainingNodes=0;retry=stationary=retreatTime=footScan=0;
        }
    }
}
