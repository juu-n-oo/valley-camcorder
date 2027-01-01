using UnityEngine;
using System.Collections.Generic;
using Object=UnityEngine.Object;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        const float RadiusBall=.141f;
        const float BallSpeed=97f;
        readonly List<BowlingBall> roundsInAir=new();
        sealed class BowlingBall
        {
            internal Airship parent;
            internal Vector3 v;
            internal Transform model;
            internal int issuer,bounces,contacts;
            internal float seconds,rest;
            internal readonly HashSet<int> struck=new();
        }
        int airHits,airRicochets,airPanes;
        readonly RaycastHit[] roundSweep=new RaycastHit[52];
        internal sealed partial class Airship
        {
            Vector3 pipeSpeed=>SurfaceSpeed(Local(Muzzle));
            internal void Traverse(float dt){
                if(turret<=0){hold="TURRET OFFLINE";return;}
                if(!Sight){hold="NO SIGNAL";return;}
                var ray=new Ray(Eye,camera.forward);
                int count=Physics.RaycastNonAlloc(ray,opticHits,615,Physics.AllLayers,QueryTriggerInteraction.Ignore);
                RaycastHit h=default;
                float best=616;
                for(int j=0;j<count;j++){
                    var hit=opticHits[j];
                    if(hit.distance>=best||!ValleyAirRim.FlightObstacle(hit.collider))continue;
                    best=hit.distance;h=hit;
                }
                bool contact=h.collider;
                reticle=contact?h.point:ray.GetPoint(470);
                // Iterate flight time from the rotating pivot. Elevation and
                // parallax belong to the physical barrel, not a steered ball.
                Vector3 offset=reticle-barrel.position;
                float time=Mathf.Max(.02f,(offset.magnitude-3.16f)/BallSpeed);
                Vector3 axis=offset;
                for(int j=0;j<6;j++){
                    axis=offset-pipeSpeed*time-Physics.gravity*(.5f*time*time);
                    time=Mathf.Max(.02f,(axis.magnitude-3.16f)/BallSpeed);
                }
                Vector3 into=Quaternion.Inverse(root.rotation)*axis.normalized;
                float bearing=Mathf.Atan2(into.x,into.z)*Mathf.Rad2Deg;
                float depression=-Mathf.Asin(Mathf.Clamp(into.y,-1,1))*Mathf.Rad2Deg;
                var aim=Quaternion.Euler(Mathf.Clamp(depression,-2,88),bearing,0);
                // Do not rotate through a roof, a wall or a nearby vehicle.
                var turn=Quaternion.RotateTowards(barrel.localRotation,aim,dt*96);
                Vector3 forward=root.rotation*turn*Vector3.forward;
                if(GunBlocked(forward)){hold="BARREL BLOCKED";return;}
                ball.localRotation=Quaternion.Euler(0,turn.eulerAngles.y,0);
                barrel.localRotation=turn;
                hold=contact&&Self(h.collider)?"MASKED BY HULL":
                    depression< -2||depression>88||offset.magnitude<4.1f?"OUT OF ARC":
                    Quaternion.Angle(turn,aim)>.93f?"TRAVERSING":
                    GunBlocked(barrel.forward,true)?"MUZZLE BLOCKED":null;
            }
            bool GunBlocked(Vector3 heading,bool firing=false){
                int n=Physics.SphereCastNonAlloc(barrel.position,.414f,heading,opticHits,3.03f,
                    Physics.AllLayers,QueryTriggerInteraction.Ignore);
                for(int j=0;j<n;j++){
                    var h=opticHits[j];
                    if(!ValleyAirRim.FlightObstacle(h.collider))continue;
                    if(Self(h.collider)&&ValleyAirSurface.Find(h.collider,out var piece)&&piece.part==AirPart.Turret)continue;
                    if(h.distance>.02f)return true;
                }
                if(firing&&Physics.SphereCast(Muzzle,RadiusBall,heading,out var ahead,.44f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!ahead.collider.transform.IsChildOf(barrel))return true;
                return n==opticHits.Length;
            }
            void FireBall(){
                if(!Sight||turret<=0||field.roundTime<cannonAt||!Aligned)return;
                Vector3 muzzle=Muzzle;
                var body=ValleyAirKit.Show(null,"Bowling ball",50).transform;
                body.SetPositionAndRotation(muzzle+barrel.forward*.224f,barrel.rotation);
                var b=new BowlingBall{parent=this,v=pipeSpeed+barrel.forward*BallSpeed,model=body,issuer=pilot};
                field.roundsInAir.Add(b);
                field.Shot(field.Actor(pilot));
                field.player.sound.HunterReport(muzzle);
                LocalCue("recoil");
                action=1;rounds++;cannonAt=field.roundTime+field.Rules.airRoundSeconds;
                firedPitch=-.831f;shake=Mathf.Max(.77f,shake);speed-=.46f*Vector3.Dot(barrel.forward,Bow);
                field.Mist(muzzle,barrel.forward,"Muzzle gas",false,17);
                if(BattleRules.Developer)Debug.Log($"AIR BOWLING {Code} bore={muzzle:F2} dir={barrel.forward:F3} v={b.v:F2} at={reticle:F2} next={cannonAt:F2}");
            }
        }

        bool RoundContact(BowlingBall b,RaycastHit hit,float speed){
            var c=hit.collider;
            var at=hit.point;
            var dir=b.v.normalized;
            var field=player.Facilities;
            var actor=Actor(b.issuer);
            float gain=Mathf.Clamp01(speed/BallSpeed);
            bool active=speed>12;
            bool dangerous=speed>18;
            bool slip=false;
            float keep=.68f,elastic=.61f;
            var fixture=c.GetComponentInParent<ValleyFixture>();
            string surface=field.ShotSurface(hit,fixture);
            var soldier=c.GetComponentInParent<ValleyCharacterDemo>();
            var bike=c.GetComponentInParent<ValleyBicycle>();
            var car=c.GetComponentInParent<ValleyHouseArmor>();
            bool local=c.GetComponentInParent<ValleyPlayer>()==player||
                c.TryGetComponent<ValleyBicycleRiderHit>(out var seat)&&seat.bicycle&&seat.bicycle.Rider==player;
            if(ValleyAirSurface.Find(c,out var skin)){
                if(active&&skin.ship!=b.parent)skin.ship.Hit(skin.part,at,hit.normal,dir,2.35f*gain,true,b.issuer);
                elastic=.37f;
            }else if(car){
                surface="metal";
                if(active&&b.struck.Add(car.GetEntityId().GetHashCode()))
                    car.HullHit(143*gain,b.issuer==0,actor,true,at,hit.normal,dir,heavy:true);
                elastic=.43f;
            }else if(bike){
                surface="metal";
                if(active&&b.struck.Add(bike.GetEntityId().GetHashCode()))ValleyHouseArmor.HunterCycle(player,actor,bike,at,dir);
                slip=true;keep=.57f;
            }else if(soldier||local){
                int victim=soldier?soldier.MatchSlot+1:0;
                if(dangerous&&victim!=b.issuer&&b.struck.Add(-1000000-victim)&&
                    (Rules.friendlyFire||Foes(members[b.issuer],members[victim]))){
                    if(soldier){
                        int before=soldier.Health;
                        soldier.BilliardHit(at,dir);
                        if(b.issuer==0)player.RecordHit(soldier,before);
                        else if(actor)player.NpcKill(actor,soldier,before);
                    }else if(actor)player.TakeToyHit(player.Health,actor,-dir);
                    else player.FireDamage(player.Health);
                }
                slip=true;keep=.73f;
            }else if(active){
                bool pane=surface=="glass";
                if(fixture){fixture.playerImpact=b.issuer==0;fixture.lastShooter=actor;
                    fixture.ToyImpact(18.2f*gain,at,dir);}
                field.BreachImpact(c,at,dir,11.8f*gain);
                slip=!c||!c.enabled||!c.gameObject.activeInHierarchy||fixture&&fixture.Broken;
                keep=pane?.89f:.63f;
                if(pane&&slip)airPanes++;
                if(!slip&&(surface is "rock" or "mortar" or "concrete" or "stone"))ChipMark(at,hit.normal,gain,c);
                if(surface is "soil" or "sand")elastic=.18f;
                else if(surface=="metal")elastic=.69f;
                else if(surface is "wood" or "plastic")elastic=.39f;
                if(!slip)Mist(at,hit.normal,"Deck impact",false,7);
            }
            if(active){
                field.Contact(at,hit.normal,dir,surface,Mathf.Min(2.18f,speed*.082f));
                b.contacts++;airHits++;
                if(BattleRules.Developer)Debug.Log($"AIR HIT n={b.contacts} mat={surface} c={(c?c.name:"released")} speed={speed:F2} through={slip} at={at:F2}");
            }
            if(slip){b.v*=keep;return true;}
            Vector3 normal=hit.normal.sqrMagnitude<.16f?-dir:hit.normal;
            if(active){
                float salt=b.issuer*2.34f+b.bounces*5.7f;
                Vector3 reflected=Vector3.Reflect(dir,normal);
                reflected+=Vector3.ProjectOnPlane(new Vector3(Mathf.Cos(salt),.14f,Mathf.Sin(salt)),normal)*.028f;
                b.v=reflected.normalized*(speed*elastic);b.bounces++;airRicochets++;
            }else{
                var tangent=Vector3.ProjectOnPlane(b.v,normal);
                b.v=tangent*.971f+normal*Mathf.Max(0,-Vector3.Dot(b.v,normal)*.275f-.13f);
                if(normal.y>.64f)b.rest+=.024f;
            }
            return false;
        }
        void Roll(BowlingBall b,float step){
            b.seconds+=step;
            b.v+=Physics.gravity*step;
            var p=b.model.position;
            for(int count=0;count<6&&step>.00001f;count++){
                float speed=b.v.magnitude;
                if(speed<.001f)break;
                var dir=b.v/speed;
                float span=speed*step;
                int n=Physics.SphereCastNonAlloc(p,RadiusBall,dir,roundSweep,span,~0,QueryTriggerInteraction.Ignore);
                float best=float.PositiveInfinity;
                RaycastHit hit=default;
                for(int k=0;k<n;k++){
                    var h=roundSweep[k];
                    // Detached trim and glass keep their physics, but their
                    // ignore-raycast boxes must never shield the next shot.
                    if(h.distance>=best||!ValleyAirRim.FlightObstacle(h.collider)||
                        b.seconds<.175f&&b.parent.root&&h.collider.transform.IsChildOf(b.parent.root))continue;
                    if(h.distance==0&&h.point==Vector3.zero)continue;
                    best=h.distance;hit=h;
                }
                if(!hit.collider){p+=dir*span;break;}
                p+=dir*best;
                step-=best/speed;
                bool through=RoundContact(b,hit,speed);
                if(through){
                    // Start the next sweep just inside the opened pane or
                    // pierced target. Do not skip adjacent walls or a second victim.
                    float advance=Mathf.Min(.004f,step*speed);
                    p+=dir*advance;step-=advance/speed;
                }else p+=hit.normal*.004f;
            }
            b.model.position=p;
            b.model.Rotate(Vector3.Cross(Vector3.up,b.v).normalized,b.v.magnitude*Time.deltaTime*81f,Space.World);
        }
    }
}
