using UnityEngine;
using System.Collections.Generic;
using Object=UnityEngine.Object;

namespace ValleyCamcorder
{
    public sealed partial class ValleyResupply
    {
        internal Drop PackAir(int team,bool rabbit,bool aid,ValleyPlayer.Wallet owner,Vector3 at,Quaternion bearing){
            if(!aid&&!template||owner==null)return null;
            GameObject model;
            if(aid)model=AidModel(at,bearing);
            else{
                var copy=Object.Instantiate(template,at,bearing,root);
                copy.name="Airborne supply duffel";
                foreach(var c in copy.GetComponentsInChildren<Collider>(true))c.enabled=false;
                copy.enabled=false;model=copy.gameObject;model.SetActive(true);
            }
            return new Drop{model=model,account=owner,point=at,aid=aid,inFlight=true,team=team,rabbit=rabbit};
        }
        internal void ReceiveAir(Drop d,Vector3 where,Quaternion bearing){
            if(!d.model||!d.inFlight)return;
            d.point=where;d.until=Time.time+Lifetime;d.inFlight=false;
            d.model.transform.SetPositionAndRotation(where,bearing);
            deployed.Add(d);
            sound.DuffelDrop(where);Object.Destroy(d.model,Lifetime);
        }
    }

    public sealed partial class ValleyStrategicView
    {
        sealed class Parcel
        {
            internal ValleyResupply.Drop drop;
            internal Vector3 p,v;
            internal float elapsed,since;
            internal Vector3 forecast;
            internal float carry;
            internal Transform silk;
            internal Quaternion bearing;
            internal int index;
            internal void Discard(){
                if(silk)Object.Destroy(silk.gameObject);
                if(drop.inFlight&&drop.model)Object.Destroy(drop.model);
            }
        }
        readonly List<Parcel> drops=new(4);
        readonly RaycastHit[] cargoTest=new RaycastHit[16];
        int airDeliveries;
        // Use the same integrator even if a rendered frame straddles a ledge.
        const float ParcelStep=.05f;
        Vector3 lastDelivery;
        float parcelError;
        static Vector3 SkyWind(float time,float y){
            float weather=ValleyWeather.Storm?1.9f:ValleyWeather.ClearSky?.68f:1.08f;
            float gain=weather*Mathf.Lerp(.57f,1.28f,Mathf.InverseLerp(-5,110,y));
            return new Vector3(2.07f+.85f*Mathf.Sin(time*.31f),0,.87f+Mathf.Cos(.41f*time))*gain;
        }
        // The same forces and sweeps drive prediction and delivery. Resolve
        // the first upward-facing surface; never seek terrain beneath a roof.
        bool CargoStep(float start,ref Vector3 p,ref Vector3 v,float t,float dt,out Vector3 stop){
            float open=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,1.24f,t));
            var wind=SkyWind(start+t,p.y);
            float vy=Mathf.Lerp(v.y-9.81f*dt,-3.42f,1-Mathf.Exp(-dt*open*4.4f));
            v=Vector3.Lerp(v,wind,1-Mathf.Exp(-dt*(.12f+open*1.79f)));
            v.y=vy;
            var before=p;
            var step=v*dt;
            int n=Physics.SphereCastNonAlloc(p+Vector3.up*.146f,.132f,step,cargoTest,step.magnitude+.018f,
                Physics.AllLayers,QueryTriggerInteraction.Ignore);
            float closest=float.PositiveInfinity;RaycastHit hit=default;
            for(int j=0;j<n;j++){
                var h=cargoTest[j];
                // A sphere starting in a wall returns an overlap at distance
                // zero and an undefined contact at the origin. Never use it
                // as a rooftop or ground coordinate.
                if(h.distance<=.00001f&&h.point==Vector3.zero)continue;
                if(h.distance>=closest||!ValleyAirRim.FlightObstacle(h.collider)||h.collider is CharacterController||
                    h.collider.GetComponentInParent<ValleyCharacterDemo>()||ValleyAirSurface.Find(h.collider,out _))continue;
                closest=h.distance;hit=h;
            }
            if(!hit.collider)p+=step;
            else if(hit.normal.y>.61f){
                p=stop=hit.point;
                return true;
            }else{
                float travelled=Mathf.Min(hit.distance,step.magnitude);
                p+=step.normalized*travelled;
                v=Vector3.ProjectOnPlane(v,hit.normal);
                // Slide down the facade along its tangent, but never
                // tunnel through the sill at its lower edge.
                p+=hit.normal*.026f;
            }
            if(ValleyBlock.Citadel&&ValleyCitadel.GroundCrossing(before,p,out stop)){
                p=stop;
                return true;
            }
            stop=p;
            return false;
        }
        void TickCargo(float dt){
            for(int i=drops.Count-1;i>=0;i--){
                var d=drops[i];
                if(!d.drop.model||d.elapsed>84||d.p.y< -69){
                    if(BattleRules.Developer)Debug.Log($"AIR LOST cargo model={d.drop.model!=null} at={d.p:F2} t={d.elapsed:F2}");
                    d.Discard();drops.RemoveAt(i);continue;
                }
                d.carry+=dt;
                while(d.carry>=ParcelStep){
                    float step=ParcelStep;
                    d.carry-=ParcelStep;
                    bool landed=CargoStep(d.since,ref d.p,ref d.v,d.elapsed,step,out var target);
                    d.elapsed+=step;
                    if(!landed)continue;
                    if(ValleyBlock.HasRoutes||!player.world.Map.RiverAbove(target+Vector3.up*.08f)){
                        player.Resupply.ReceiveAir(d.drop,target,d.bearing);airDeliveries++;
                        lastDelivery=target;parcelError=Vector3.Distance(target,d.forecast);
                        if(BattleRules.Developer)Debug.Log($"AIR PARCEL k={d.index} team={d.drop.team} aid={d.drop.aid} hit={target:F2} t={d.elapsed:F2} predicted={d.forecast:F2} gap={parcelError:F2}");
                    }else if(BattleRules.Developer)Debug.Log($"AIR WATER cargo={target:F2}");
                    d.Discard();d.silk=null;drops.RemoveAt(i);break;
                }
                if(!d.drop.inFlight||!d.silk)continue;
                float t=d.elapsed;
                float open=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,1.24f,t));
                float bob=Mathf.Sin(t*3.87f)*open;
                Quaternion angle=d.bearing*Quaternion.Euler(bob*9,t*3.11f,Mathf.Cos(t*2.18f)*open*9.5f);
                d.drop.model.transform.SetPositionAndRotation(d.p+d.v*d.carry,angle);
                if(t<.61f)continue;
                d.silk.gameObject.SetActive(true);
                d.silk.SetPositionAndRotation(d.p+d.v*d.carry,angle);
                d.silk.localScale=new Vector3(open,Mathf.Sqrt(open),open);
            }
        }
        internal sealed partial class Airship
        {
            static readonly Vector3 Haul=new(0,-3.78f,-5.74f);
            internal Vector3 CargoPoint=>Point(Haul);
            internal Vector3 CargoVelocity=>SurfaceSpeed(Haul)-Vector3.up*1.62f;
            internal bool PredictCargo(out Vector3 pad){
                Vector3 p=CargoPoint,v=CargoVelocity;
                pad=p;
                for(float t=0;t<78;t+=ParcelStep){
                    if(p.y< -64)return false;
                    if(field.CargoStep(field.roundTime,ref p,ref v,t,ParcelStep,out pad))
                        return ValleyBlock.Citadel?field.layout.Contains(pad):
                            ValleyBlock.Active||!field.player.world.Map.RiverAbove(pad+Vector3.up*.08f);
                }
                return false;
            }
            void DispatchCargo(){
                // Use the prediction just recomputed for this same input.
                // No landing means no cost, flight or supply timer.
                if(ValleyBlock.Citadel&&!forecastReady){Warn("NO LANDING");return;}
                if(field.Rules.mode==BattleKind.TotalWar&&!field.SupportAvailable(team,false)){Warn("NO STOCK");return;}
                var wallet=pilot==0?field.player.account:field.Actor(pilot).wallet;
                var d=field.player.Resupply.PackAir(team,toto,medical,wallet,CargoPoint,Level);
                if(d==null){Warn("NO STOCK");return;}
                field.ConsumeSupplies(team,medical?3:5);
                var canopy=ValleyAirKit.Show(null,"Silk / lines",51).transform;
                canopy.gameObject.SetActive(false);
                field.drops.Add(new Parcel{drop=d,silk=canopy,p=CargoPoint,bearing=Level,v=CargoVelocity,
                    forecast=forecast,elapsed=0,since=field.roundTime,index=pilot});
                supplyAt=field.roundTime+field.Rules.airSupplySeconds;
                parcels++;
                LocalCue("dispatch");Warn(medical?"MEDICAL KIT AWAY":"DUFFEL AWAY");
                if(BattleRules.Developer)Debug.Log($"AIR DROP {Code} aid={medical} forecast={forecast:F2} next={supplyAt:F1}");
            }
        }
    }
}
