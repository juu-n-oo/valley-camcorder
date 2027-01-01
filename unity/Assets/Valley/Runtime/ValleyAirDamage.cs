using UnityEngine;
using Object=UnityEngine.Object;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        readonly List<Transform> scorches=new(28);
        readonly List<Transform> torn=new(76);
        int airWrecks;
        void ClearSky(){
            marks.Clear();
            foreach(var b in roundsInAir)if(b.model)Object.Destroy(b.model.gameObject);
            roundsInAir.Clear();
            foreach(var d in drops)d.Discard();
            drops.Clear();
            foreach(var c in scorches)if(c)Object.Destroy(c.gameObject);
            foreach(var c in torn)if(c)Object.Destroy(c.gameObject);
            scorches.Clear();torn.Clear();
            airHits=airRicochets=airPanes=airDeliveries=airWrecks=0;
            StopReceiver();
        }
        void SkyObjects(float dt){
            for(int j=marks.Count-1;j>=0;j--)if(marks[j].until<=roundTime)marks.RemoveAt(j);
            for(int j=roundsInAir.Count-1;j>=0;j--){
                var b=roundsInAir[j];
                if(!b.model||b.seconds>=18||b.rest>1.75f&&b.v.sqrMagnitude<.19f||b.model.position.y<-65){
                    if(b.model)Object.Destroy(b.model.gameObject);roundsInAir.RemoveAt(j);continue;
                }
                float remain=Mathf.Min(.25f,dt);
                while(remain>.000001f){
                    float tick=Mathf.Min(.0125f,remain);Roll(b,tick);remain-=tick;
                }
            }
            if(drops.Count>0)TickCargo(dt);
            if(torn.Count>0)for(int k=torn.Count-1;k>=0;k--)if(!torn[k])torn.RemoveAt(k);
        }
        void ChipMark(Vector3 at,Vector3 n,float size,Collider parent){
            if(!parent||!parent.enabled||!parent.gameObject.activeInHierarchy)return;
            if(scorches.Count>=26){
                if(scorches[0])Object.Destroy(scorches[0].gameObject);
                scorches.RemoveAt(0);
            }
            var line=ValleyAirKit.Show(null,"Spall",55).transform;
            line.SetPositionAndRotation(at+n*.007f,Quaternion.FromToRotation(Vector3.forward,n));
            line.localScale=Vector3.one*(.55f+size*1.71f);
            line.SetParent(parent.transform,true);scorches.Add(line);
            Object.Destroy(line.gameObject,28);
        }
        void Scrap(int id,Vector3 at,Quaternion q,Vector3 impulse,float size=1){
            if(torn.Count>=76)return;
            var bit=ValleyAirKit.Show(null,"Released rigging",id).transform;
            bit.SetPositionAndRotation(at,q);
            bit.localScale=Vector3.one*size;
            if(id==7)ValleyAirKit.Show(bit,"Impeller",28);
            var body=bit.gameObject.AddComponent<Rigidbody>();
            body.mass=id==7?58:id==52?.22f:.85f;
            body.linearDamping=id==52?1.63f:.245f;
            body.linearVelocity=impulse;
            body.angularVelocity=Random.insideUnitSphere*6;
            var col=bit.gameObject.AddComponent<BoxCollider>();
            col.size=id==7?new Vector3(2.16f,2.29f,1.01f):id==52?new Vector3(.75f,.06f,.44f):new Vector3(.86f,.08f,.09f);
            bit.gameObject.layer=2;
            torn.Add(bit);Object.Destroy(bit.gameObject,id==7?16:7);
        }
        void Mist(Vector3 at,Vector3 direction,string name,bool fire,int count){
            if(!player||!player.Facilities)return;
            player.Facilities.GasPlume(at,direction,name,fire,count);
        }
        internal void PressureAir(Vector3 at,float radius,float damage,int k){
            if(!MatchLive||ships.Count==0)return;
            foreach(var ship in ships){
                if(ship.gone||(ship.At-at).sqrMagnitude>(radius+21)*(radius+21))continue;
                ship.Blast(at,radius,damage,k);
            }
        }
        internal sealed partial class AirRider
        {
            // Pressure reaches the wheelhouse through the stairwells,
            // but the planks and outer hull shield a seated operator.
            // Test just this vessel's solid shell, in either direction:
            // its deck is a one-sided mesh, and a device can be flush
            // with the outside surface. Never count the seat or a rope.
            internal float CabinTransmission(Vector3 source){
                if(!Aboard||local.y>-.88f)return 1;
                var chest=ship.Point(local+Vector3.up*.72f);
                var line=chest-source;
                var length=line.magnitude;
                if(length<.34f)return 1;
                var axis=line/length;
                var inward=new Ray(source-axis*.032f,axis);
                var outward=new Ray(chest, -axis);
                foreach(var c in ship.skin){
                    if(!c||!c.enabled||c.transform.parent!=ship.root||
                        !ValleyAirSurface.Find(c,out var skin)||skin.part!=AirPart.Hull)continue;
                    if(c.Raycast(inward,out _,length-.028f)||c.Raycast(outward,out _,length+.032f))return .11f;
                }
                return 1;
            }
        }
        internal sealed partial class Airship
        {
            readonly Queue<(Transform mark,AirPart part)> marksOnHull=new(25);
            readonly Machine record=new();
            internal float repairTime,repairSeconds;
            internal AirPart? repairing;
            float leakAt,smokeAt,warningAt;
            bool exploded;
            internal string PartName(AirPart part)=>part switch{
                AirPart.Envelope=>"ENVELOPE",AirPart.Camera=>"CAMCORDER",AirPart.Turret=>"BALL TURRET",_=>"HULL"};
            internal float Status(AirPart part)=>part switch{
                AirPart.Envelope=>lift,AirPart.Camera=>glass,AirPart.Turret=>turret,_=>hull};
            internal void Hit(AirPart part,Vector3 at,Vector3 normal,Vector3 axis,float power,bool heavy,int k){
                if(gone||exploded||power<=0||!field.MatchLive||k>=0&&!Hostile(k)&&!field.Rules.friendlyFire)return;
                var before=Status(part);
                bool good=!dropping;
                if(before<=0)return;
                // The bag and optics respond even to a light projectile.
                // Non-piercing rounds can scar the gunwale but never sink it.
                switch(part){
                    case AirPart.Envelope:lift=Mathf.Max(0,lift-power*(heavy?.256f:.028f));break;
                    case AirPart.Turret:turret=Mathf.Max(0,turret-power*(heavy?.372f:.043f));break;
                    case AirPart.Camera:
                        glass=0;tapeTime=0;exposureAt=age;snapshotLeft=0;forecastReady=false;
                        LocalCue("break");break;
                    case AirPart.Hull:if(heavy)hull=Mathf.Max(0,hull-power*.228f);break;
                }
                float after=Status(part);
                if(normal.sqrMagnitude<.1f)normal=-axis.normalized;
                if(normal.sqrMagnitude<.1f)normal=Vector3.up;
                bool gas=part==AirPart.Envelope;
                if(gas||part==AirPart.Hull){
                    if(marksOnHull.Count>=24){var old=marksOnHull.Dequeue();if(old.mark)Object.Destroy(old.mark.gameObject);}
                    var contact=ValleyAirKit.Show(null,gas?"Frayed seam":"Shot mark",gas?54:55).transform;
                    contact.SetPositionAndRotation(at+normal*(gas?.027f:.009f),Quaternion.FromToRotation(Vector3.forward,normal));
                    contact.localScale=Vector3.one*(heavy?1.64f:gas?1.25f:.31f);
                    contact.SetParent(gas?head:root,true);
                    marksOnHull.Enqueue((contact,part));
                }
                if(gas){
                    field.Mist(at,normal,"Vent",false,5);leakAt=age+.68f;LocalCue("leak");
                }else{
                    field.player.Facilities.Contact(at,normal,axis,part==AirPart.Hull?"wood":"metal",heavy?1.8f:.72f);
                    if(part==AirPart.Hull&&heavy)field.Scrap(53,at,root.rotation,velocity+normal*3.2f,.43f);
                }
                shake=Mathf.Max(shake,heavy?.84f:.16f);
                if(after>=before)return;
                if(k>=0&&Hostile(k)){
                    record.striker=k;record.contact=field.roundTime;
                    record.driver=pilot>=0&&field.members[pilot].team==team?pilot:buyer;record.issuer=team;
                    if(k==0)field.player.AirFeedback(Code,PartName(part),before,after,after==0||dropping,part==AirPart.Hull&&after<=0);
                }
                if(good&&dropping){
                    LocalCue("alarm");Warn(hull<=0?"HULL LOST   EVACUATE":"LIFT LOST   HOLD X");
                }
                if(BattleRules.Developer&&(heavy||part==AirPart.Camera||dropping))
                    Debug.Log($"AIR DAMAGE {Code} part={part} hp={after:F3} old={before:F3} from={k} drop={dropping}");
            }
            internal void Blast(Vector3 origin,float radius,float damage,int k){
                Vector3 local=Local(origin);
                AirPart kind=local.y>6.18f?AirPart.Envelope:local.y< -3.59f&&Mathf.Abs(local.z)<3.06f?
                    AirPart.Turret:AirPart.Hull;
                Vector3 aim=kind==AirPart.Envelope?Point(Vector3.up*11.62f):kind==AirPart.Turret?barrel.position:Point(Vector3.down*1.58f);
                Vector3 axis=(aim-origin).normalized;
                var ray=new Ray(origin-axis*.12f,axis);
                Vector3 nearest=aim;float gap=Vector3.Distance(origin,aim);
                foreach(var c in skin){
                    if(!c||!c.enabled||!c.Raycast(ray,out var h,radius+.2f))continue;
                    float d=Mathf.Abs(h.distance-.12f);
                    if(gap<=d)continue;
                    gap=d;nearest=h.point;
                    var surface=c.GetComponent<ValleyAirSurface>();
                    if(surface.part!=AirPart.Camera)kind=surface.part;
                }
                if(gap>=radius)return;
                float exposure=1-Mathf.SmoothStep(0,1,gap/radius);
                if(gap>.3f&&Physics.Linecast(origin,nearest,out var occluder,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)&&!Self(occluder.collider))exposure*=.13f;
                float energy=Mathf.Clamp(damage/54f,.63f,3.6f)*exposure;
                Hit(kind,nearest,-axis,axis,energy,true,k);
            }
            AirPart? Priority(){
                if(hull<=0)return null;
                if(lift<=field.Rules.airLiftThreshold)return AirPart.Envelope;
                if(hull<.28f)return AirPart.Hull;
                if(glass<=0)return AirPart.Camera;
                if(turret<=0)return AirPart.Turret;
                if(lift<1)return AirPart.Envelope;
                if(hull<1)return AirPart.Hull;
                if(turret<1)return AirPart.Turret;
                return null;
            }
            void Repair(float dt,bool active){
                var target=Priority();
                if(!active||!target.HasValue){
                    repairing=null;repairTime=0;return;
                }
                if(target!=repairing){
                    repairing=target;repairTime=0;repairSeconds=target switch{
                        AirPart.Camera=>3.64f,AirPart.Turret=>3.1f,AirPart.Envelope=>1.87f,_=>2.61f};
                    LocalCue("ratchet");
                }
                repairTime+=dt;
                if(repairTime<repairSeconds)return;
                var part=target.Value;
                switch(part){
                    case AirPart.Camera:glass=1;tapeTime=-.88f;LocalCue("signal");break;
                    case AirPart.Turret:turret=Mathf.Min(1,turret+.5f);break;
                    case AirPart.Envelope:lift=Mathf.Min(1,lift+.32f);break;
                    default:hull=Mathf.Min(1,hull+.275f);break;
                }
                if(Status(part)>=1)CleanMarks(part);
                repairing=null;repairTime=0;
                if(pilot>=0)field.Service(field.Actor(pilot),true);
                if(BattleRules.Developer)Debug.Log($"AIR REPAIR {Code} part={part} hp={Status(part):F2} lift={lift:F2} hull={hull:F2}");
            }
            void CleanMarks(AirPart? part){
                int n=marksOnHull.Count;
                for(int j=0;j<n;j++){
                    var old=marksOnHull.Dequeue();
                    if(part.HasValue&&old.part!=part){marksOnHull.Enqueue(old);continue;}
                    if(old.mark)Object.Destroy(old.mark.gameObject);
                }
            }
            void ReleaseWounds()=>CleanMarks(null);
            void Wounds(float dt){
                if(lift<.993f&&age>=leakAt){
                    leakAt=age+.18f+.91f*lift;
                    foreach(var mark in marksOnHull){
                        if(mark.part!=AirPart.Envelope||!mark.mark)continue;
                        field.Mist(mark.mark.position,mark.mark.forward,"Vent",false,4);break;
                    }
                }
                if(hull<.62f&&age>=smokeAt){
                    smokeAt=age+.21f+hull*.83f;
                    field.Mist(Point(new(1.2f,.25f,-4.79f)),Vector3.up,"Hull smoke",true,hull<.27f?7:3);
                }
                if(dropping&&age>warningAt){warningAt=age+2.74f;LocalCue("alarm");}
            }
            internal void Detonate(){
                if(gone||exploded)return;
                exploded=true;
                Vector3 at=Point(Vector3.down*1.93f);
                foreach(var r in field.crew){
                    if(r==null)continue;
                    if(r.ship==this)r.FallFree(SurfaceSpeed(r.local)+Vector3.up*2.8f);
                    else if(r.seeking==this)r.FallFree(r.freeVelocity);
                }
                for(int j=0;j<2;j++)field.Scrap(7,fans[j].position,fans[j].rotation,velocity*.4f+
                    Vector3.up*9+Starboard*(j==0?-6:6));
                for(int j=0;j<35;j++){
                    bool cloth=j%3==0;
                    field.Scrap(cloth?52:53,At+Random.insideUnitSphere*3.25f+Vector3.up*(cloth?10:1),
                        Random.rotationUniform,Random.insideUnitSphere*(cloth?18:14)+Vector3.up*7,Random.Range(.31f,cloth?2.7f:1.43f));
                }
                int actor=record.striker;
                if(field.roundTime-record.contact>field.Rules.damageCreditSeconds)actor=-1;
                if(record.driver<0)record.driver=buyer;
                record.issuer=team;
                field.AwardWreck(record,at,6);
                field.RetireShip(this,destroyed:true);
                field.airWrecks++;
                field.player.Facilities.FlagCaseBlast(at,21.5f,174,17.5f,actor==0,field.Actor(actor),wreck:true,armorPower:147,airCrash:true);
                // Damage and audio were already issued by FlagCaseBlast.
                // The visible plume follows the same wind as falling supplies.
                field.player.Facilities.AirBurst(at,SkyWind(field.roundTime,at.y+10));
                if(BattleRules.Developer)Debug.Log($"AIR WRECK {Code} count={field.airWrecks} at={at} striker={actor}");
            }
        }
    }

    public sealed partial class ValleyPlayer
    {
        internal void AirFeedback(string code,string part,float old,float left,bool disabled,bool destroyed){
            float now=Time.unscaledTime;
            int priority=destroyed?3:disabled?2:1;
            if(reportUntil>now&&priority<reportSeverity&&now-reportTime<1.45f)return;
            lastHull=null;reportTime=now;reportSeverity=priority;reportUntil=now+(disabled?2.6f:1.65f);
            hullReport=destroyed?"HULL LOST":disabled?"SYSTEM DISABLED":"AIRSHIP HIT";
            hullParts=code+" / "+part+" / HP "+Mathf.CeilToInt(left*100)+"%";
        }
    }
    internal sealed partial class ValleyMapInteractions
    {
        internal void AirBurst(Vector3 at,Vector3 wind){
            // A vehicle-sized burst at deck bottom disappears under a tree
            // canopy. Seed hot debris at the ruptured burner as well, and
            // carry the soot above the fabric. No second damage impulse.
            if(!player||!player.view)return;
            float distance=(player.view.transform.position-at).sqrMagnitude;
            if(distance>980*980)return;
            float density=distance>415*415?.27f:distance>150*150?.59f:1;
            int pieces=Mathf.CeilToInt(46*Mathf.Clamp(FieldDisplay.Emission,.48f,1)*density);
            var heat=AtmosphereParticles(at,"Burner rupture",ParticleLook.Fireball,false,.61f,1.43f,
                5.6f,10.7f,0,0,-.14f,new Color(1,.96f,.86f,.92f));
            var soot=AtmosphereParticles(at,"Envelope column",ParticleLook.Smoke,false,5.65f,9.31f,
                6.15f,11.62f,0,0,-.039f,new Color(.32f,.292f,.28f,.8f));
            var skirt=AtmosphereParticles(at,"Hull overpressure",ParticleLook.Mist,false,.66f,1.28f,
                3.41f,6.54f,0,0,.092f,new Color(.79f,.71f,.59f,.73f));
            var spatter=distance<175*175?AtmosphereParticles(at,"Hot fittings",ParticleLook.Ember,false,
                .55f,2.21f,.066f,.14f,0,0,.94f,new Color(1,.55f,.085f,1)):null;
            var randomState=Random.state;
            for(int j=0;j<pieces;j++){
                // Alternate a low outward sheet and a rising core.
                float angle=(j+Random.value)*Mathf.PI*2/pieces;
                var axis=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                bool column=j%3!=0;
                float rise=column?Random.Range(3f,10.8f):Random.Range(.14f,2.1f);
                var point=at+axis*Random.Range(.35f,3.14f)+Vector3.up*rise;
                heat.Emit(new ParticleSystem.EmitParams{
                    position=point,velocity=axis*(column?Random.Range(1f,4.9f):Random.Range(3.1f,9.8f))+
                        Vector3.up*Random.Range(3.26f,column?9.81f:5.1f)},1);
                soot.Emit(new ParticleSystem.EmitParams{
                    position=point+Vector3.up*1.38f,
                    velocity=wind*.67f+axis*Random.Range(.29f,column?1.56f:3.1f)+
                        Vector3.up*Random.Range(column?2.07f:.57f,column?4.56f:1.96f)},1);
                skirt.Emit(new ParticleSystem.EmitParams{
                    position=at-Vector3.up*1.34f+axis*2.06f,
                    velocity=axis*Random.Range(14.2f,19.4f)+Vector3.up*Random.Range(.06f,1.54f)},1);
                if(spatter)spatter.Emit(new ParticleSystem.EmitParams{
                    position=point,velocity=axis*Random.Range(4.5f,14.6f)+Vector3.up*Random.Range(3.1f,13.1f)},1);
            }
            Random.state=randomState;
            if(BattleRules.Developer)Debug.Log($"AIR BURST plumes={pieces} wind={wind:F2}");
        }
        internal void GasPlume(Vector3 p,Vector3 axis,string label,bool smoke,int count){
            if(!audio||!audio.listener)return;
            if((audio.listener.position-p).sqrMagnitude>(smoke?290*290:135*135))return;
            Color tone=smoke?new Color(.24f,.193f,.154f,.51f):new Color(.821f,.78f,.69f,.239f);
            var dust=AtmosphereParticles(p,label,ParticleLook.Mist,false,smoke?1.75f:.28f,smoke?3.78f:.82f,
                smoke?.75f:.088f,smoke?2.5f:.32f,0,0,smoke?-.094f:0,tone);
            for(int j=0;j<count;j++)dust.Emit(new ParticleSystem.EmitParams{
                position=p+Random.insideUnitSphere*(smoke?.75f:.09f),
                velocity=axis*(smoke?2.17f:1.3f)+Random.insideUnitSphere*(count>=20?4.81f:1.08f)},1);
        }
        float AirCover(Vector3 p,Vector3 victim,Transform own){
            if((p-victim).sqrMagnitude<.64f)return 1;
            if(!Physics.Linecast(p,victim,out var h,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                own&&h.collider.transform.IsChildOf(own)||h.distance<.18f)return 1;
            return ShotSurface(h,h.collider.GetComponentInParent<ValleyFixture>()) switch{
                "glass"=>.79f,"wood"=>.56f,"rock" or "metal"=>.18f,_=>.41f};
        }
    }
}
