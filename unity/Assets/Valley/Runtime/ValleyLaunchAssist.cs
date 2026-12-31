using UnityEngine;

namespace ValleyCamcorder
{
    // The caller only requests a pedal or throttle setting during Stage.Riding.
    // Travel, suspension, braking and impacts remain in the normal controllers.
    public sealed partial class ValleyStrategicView
    {
        const float RecheckedStrip=8;
        readonly RaycastHit[] departureHits=new RaycastHit[48];
        Transform departing;
        float departureTop,departureGap,departureTravel;
        int departureChecks,departureStops;
        string departureObstacle,departureType;
        internal float DeparturePace(ValleyBicycle bike,ValleyHouseArmor car,
            Vector3 at,Vector3 forward,Vector3 up,float speed,float width,
            float reach,float low,float high)
        {
            var vehicle=bike?bike.transform:car.transform;
            float travel=Mathf.Max(0,Vector3.Dot(at-launch,heading));
            float v=Mathf.Max(0,speed);
            // The final departure survey guarantees the first eight metres
            // only. Keep room to stop the leading wheel or bumper within it.
            float ahead=RecheckedStrip-travel-reach;
            float look=Mathf.Clamp(.8f+.32f*v+v*v/4.8f,1.65f,5.25f);
            var start=at+forward*(reach-.085f)+up*((high+low)*.5f);
            var half=new Vector3(width,(high-low)*.5f,.085f);
            int count=Physics.BoxCastNonAlloc(start,half,forward,departureHits,
                Quaternion.LookRotation(forward,up),look,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            Collider obstacle=null;
            bool full=count>=departureHits.Length;
            if(full)ahead=0;
            for(int i=0;i<count&&!full;i++){
                var hit=departureHits[i];
                var c=hit.collider;
                if(!c||hit.distance>=ahead||hit.normal.y>.69f||c.transform.IsChildOf(vehicle)||
                   c.transform.IsChildOf(player.transform))continue;
                // This forecast never deals damage. A rail which the real
                // bumper or wheel can knock down must reach that solver.
                if(bike?bike.RolloutClear(hit,forward,player.world):car.RolloutClear(c))continue;
                ahead=hit.distance;obstacle=c;
            }
            float request=Mathf.SmoothStep(1.95f,3.35f,Mathf.Clamp01(travel/2.35f));
            // Allow reaction time as well as stopping distance. A stationary
            // vehicle waits for a pedestrian to leave rather than reversing.
            float pace=Mathf.Min(request,Mathf.Sqrt(4.8f*Mathf.Max(0,ahead-.30f-.19f*v)));
            if(ValleyTrafficImpact.Trace){
                if(departing!=vehicle){
                    departing=vehicle;
                    departureChecks=departureStops=0;
                    departureTop=departureTravel=0;departureGap=RecheckedStrip;
                    departureObstacle=null;
                    departureType=bike?"B":car.Scout?"S":car.TrackDrive?"T":"W";
                }
                departureChecks++;
                departureTop=Mathf.Max(departureTop,v);departureTravel=travel;
                if(pace<request-.01f){
                    departureStops++;
                    if(ahead<departureGap){
                        departureGap=ahead;
                        departureObstacle=full?"busy":obstacle?obstacle.name:"limit";
                    }
                }
            }
            return pace;
        }
        void EndDeparturePace()
        {
            if(!ValleyTrafficImpact.Trace||!departing)return;
            bool rider=player.Bicycle&&player.Bicycle.transform==departing;
            bool driver=player.Car&&player.Car.transform==departing;
            float v=rider?player.Bicycle.Speed:driver?player.Car.Speed:0;
            Debug.Log($"DRIVE-HANDOFF kind={departureType} launch={launch:F2} axis={heading:F3} at={departing.position:F2} travel={departureTravel:F2} speed={v:F2} peak={departureTop:F2} samples={departureChecks} limits={departureStops} gap={departureGap:F2} obstacle={departureObstacle??"-"} mounted={rider||driver} fall={(bool)player.BicycleFall} hp={player.Health}");
            departing=null;
        }
    }

    public sealed partial class ValleyBicycle
    {
        internal bool RolloutClear(RaycastHit hit,Vector3 axis,ValleyWorld world)
        {
            var c=hit.collider;
            if(c.TryGetComponent<ValleyFallen>(out var fall))return !fall.settled;
            if(hit.distance>.0001f&&LowStep(c,hit.point,hit.normal,axis))return true;
            if(c.TryGetComponent<ValleyLotPiece>(out _)||!ValleyMapInteractions.Breachable(c,world))return false;
            return c is not MeshCollider tile||world.timberTiles.ContainsKey(tile)||
                   c.GetComponentInParent<ValleyFixture>()||world.GroveTree(c,out _);
        }

        // A full forward input is a sprint. Meter chain load instead and
        // leave the player's actual input untouched when the camera returns.
        float DeparturePedals(float speed,int contacts,out bool brake,out bool hold)
        {
            var q=Body.rotation;
            var forward=q*Vector3.back;
            float slip=Mathf.Abs(Vector3.Dot(Body.linearVelocity,q*Vector3.right));
            float width=Mathf.Max(.35f,.53f*fitScale)+Mathf.Min(.15f,.15f*slip);
            float target=Rider.StrategicView.DeparturePace(this,null,Body.position,forward,q*Vector3.up,
                speed,width,.72f*fitScale,.20f*fitScale,2.16f*fitScale);
            hold=target<.05f||speed<-.15f||speed>target+1.1f;
            brake=hold||speed>target+.16f;
            return brake||contacts==0?0:Mathf.Clamp01((target-speed)*.53f+.045f);
        }
    }

    internal sealed partial class ValleyHouseArmor
    {
        internal bool RolloutClear(Collider c)=>Self(c)||Released(c)||CanOpenLane(c);
        void DriveDeparture(float dt)
        {
            float size=SizeFactor;
            float target=owner.StrategicView.DeparturePace(null,this,transform.position,transform.forward,
                transform.up,Speed,.936f*size+.06f,BumperReach*size,.32f*size,2.53f*size);
            // Type 3/4 fast hulls have a taller gear than the standard hull.
            // Use their own ratio so the requested speed is independent of kit.
            float road=Scout?17:fastHull?(tracks?8:13):tracks?6:10;
            Drive(dt,target/road,0,false,false,false,false,false,serviceBrake:target<.05f);
        }
    }
}
