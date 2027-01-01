using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Shared world-space flight model for the game's toy ammunition. Distances in metres.
    internal static class ValleyFlight
    {
        internal const float MaxStep=1f/120;
        internal static Vector3 Wind {
            get {
                float t=Time.fixedTime;
                float strength=ValleyWeather.Storm?4:ValleyWeather.ClearSky?1.25f:2.1f;
                return new Vector3(strength*(1+.38f*Mathf.Sin(1.56f*t)),0,
                    strength*(.5f+.21f*Mathf.Sin(.71f*t)));
            }
        }
        static Vector3 Force(Vector3 v,Vector3 wind,float k,float g,float linear,float thrust){
            var relative=v-wind;
            var acceleration=Vector3.down*g-relative*(linear+k*relative.magnitude);
            return thrust>0?acceleration+v.normalized*thrust:acceleration;
        }
        // A flatter arc for the local player's airborne BBs. Keep the
        // original speeds, drag, swept collisions and post-impact physics.
        internal static Vector3 PlayerPellet(ref Vector3 v,float dt,float k,Vector3 wind)=>
            Step(ref v,dt,k,wind*.35f,ValleyToyCar.AirGravity*.22f);
        // Integrate displacement and velocity together. Each chord is swept by its caller.
        internal static Vector3 Step(ref Vector3 v,float dt,float k,Vector3 wind,
            float gravity=ValleyToyCar.AirGravity,float linear=0,float thrust=0){
            var a=Force(v,wind,k,gravity,linear,thrust);
            var mid1=v+a*(dt*.5f);
            var b=Force(mid1,wind,k,gravity,linear,thrust);
            var mid2=v+b*(dt*.5f);
            var c=Force(mid2,wind,k,gravity,linear,thrust);
            var end=v+c*dt;
            var d=Force(end,wind,k,gravity,linear,thrust);
            var delta=(v+2*(mid1+mid2)+end)*(dt/6);
            v+=(a+2*(b+c)+d)*(dt/6);
            return delta;
        }
    }

    public sealed class ValleyToyCar : MonoBehaviour
    {
        enum Motion { Flight, Sink, Rest }
        const int Mask=Physics.DefaultRaycastLayers;
        const float MaximumStep=ValleyFlight.MaxStep, RestLifetime=30;
        internal const float AirGravity=9.81f;
        float drag,startSpeed,age,distance,soundAt;
        Vector3 at,previous,velocity,spin,restOffset;
        Transform support;
        ValleyFixture supportProp;
        TrailRenderer wake;
        ValleyPlayer player;
        Motion motion;
        bool incoming,whistled;
        internal ValleyCharacterDemo MatchOwner;
        internal int SourceWeapon;
        bool deflected;
        internal bool DirectPellet=>IsMarble&&!incoming&&!MatchOwner&&!deflected&&
            (SourceWeapon is >=6 and <=15 or >=18 and <=29 or 35 or 36);
        HashSet<ValleyFixture> struckTanks;
        internal bool Sinking => motion==Motion.Sink;
        internal bool AtRest => motion==Motion.Rest;
        public bool IsMarble {get;private set;}
        internal float CollisionRadius {get;private set;}
        internal Vector3 Velocity=>velocity;

        internal void PrepareTrail(){
            if(!wake)wake=gameObject.AddComponent<TrailRenderer>();
        }

        internal void Begin(ValleyPlayer owner,Vector3 movement,float airDrag,bool opponent=false,float marbleRadius=0)
        {
            player=owner;
            SourceWeapon=0;deflected=false;incoming=opponent;IsMarble=marbleRadius>0;CollisionRadius=marbleRadius;
            if(IsMarble){
                spin=new Vector3(210,-160,130);
                glass=transform.Find("Marble glass shell")?.GetComponent<Renderer>();
                if(glass){
                    glassProperties=new MaterialPropertyBlock();
                    UpdateGlass(owner,glass,glassProperties);
                }
            }
            at=previous=transform.position;
            velocity=movement;
            startSpeed=movement.magnitude;
            drag=airDrag;
            PrepareTrail();
            wake.sharedMaterial=player.Facilities.ParticleMaterial;
            wake.Clear();
            wake.startWidth=IsMarble?Mathf.Max(.016f,marbleRadius*1.55f):.031f;
            wake.endWidth=.009f;
            wake.time=Mathf.Clamp(5.8f/Mathf.Max(1,startSpeed),.046f,.105f);
            wake.minVertexDistance=.04f;
            wake.startColor=new Color(1,.88f,.58f,.59f);
            wake.endColor=new Color(.81f,.83f,.74f,0);
            wake.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        internal bool SeatAtExit(Vector3 origin,Quaternion turn){
            if(age!=0||motion!=Motion.Flight)return false;
            velocity=turn*velocity;
            transform.SetPositionAndRotation(origin,turn*transform.rotation);
            previous=at=origin;
            wake.Clear();
            wake.AddPosition(origin);
            return true;
        }

        internal void Obstructed(RaycastHit hit)
        {
            Resolve(hit);
            transform.position=previous=at;
        }

        void FixedUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("ToyCar.FixedUpdate");
            StepMotion(Time.fixedDeltaTime);
        }

        internal bool AdvanceShot(float dt){
            if(motion!=Motion.Flight || age>=5.5f)return false;
            StepMotion(dt);
            return motion==Motion.Flight && age<5.5f;
        }

        void StepMotion(float dt)
        {
            if(!player) return;
            previous=at;
            if(motion==Motion.Rest)
            {
                if(support && (!supportProp || supportProp.IsCarried || supportProp.Broken))
                {
                    support=null;
                    motion=Motion.Flight;
                    velocity=Vector3.down*.25f;
                    age=0;
                }
                else if(support) at=support.TransformPoint(restOffset);
                if((age+=dt)>RestLifetime) Destroy(gameObject);
                return;
            }
            if(motion==Motion.Sink)
            {
                age+=dt;
                // A metal ball retains its entry angle as the water arrests it.
                // Integrate the decaying entry velocity separately from settling.
                float dragRate=IsMarble?5.35f:6.5f;
                float damping=Mathf.Exp(-dt*dragRate);
                var path=IsMarble?velocity*((1-damping)/dragRate):new Vector3(velocity.x,0,velocity.z)*dt;
                path.y-=(.22f+age*.21f)*dt;
                velocity*=damping;
                bool grounded=CastPath(path,out var bed,.008f);
                if(IsMarble&&age<.9f&&path.sqrMagnitude>1e-6f)
                    player.Water.Wake(at,at+path.normalized*(grounded?Mathf.Min(path.magnitude,bed.distance):path.magnitude),false);
                if(grounded)
                {
                    Rest(bed.point,bed.normal,bed.collider);
                    player.Water.Bubbles(bed.point+Vector3.up*.048f,4);
                }
                else at+=path;
                transform.Rotate(28*dt,0,44*dt,Space.Self);
                if(age>8) Destroy(gameObject);
                return;
            }
            age+=dt;
            var count=Mathf.CeilToInt(dt/MaximumStep);
            var step=dt/count;
            for(int i=0;i<count && motion==Motion.Flight;i++) Fly(step);
            if(age>5.5f && motion==Motion.Flight) Destroy(gameObject);
        }

        static readonly RaycastHit[] armorHits=new RaycastHit[24];
        ValleyCharacterDemo lastAttendant;
        bool CastPath(Vector3 path,out RaycastHit hit,float extra=0)
        {
            using var castTime=new FieldTrace.Measurement("Car.Cast");
            int layers=MatchOwner?Mask|(1<<player.gameObject.layer):Mask;
            float distance=path.magnitude+extra;
            bool found=IsMarble?Physics.SphereCast(at,CollisionRadius,path.normalized,out hit,distance,layers,QueryTriggerInteraction.Ignore)
                :Physics.Raycast(at,path,out hit,distance,layers,QueryTriggerInteraction.Ignore);

            if(found)distance=hit.distance;
            int count=IsMarble?Physics.SphereCastNonAlloc(at,CollisionRadius,path.normalized,armorHits,distance,4,QueryTriggerInteraction.Collide)
                :Physics.RaycastNonAlloc(at,path,armorHits,distance,4,QueryTriggerInteraction.Collide);
            for(int i=0;i<count;i++){
                var h=armorHits[i];
                if(h.distance>=distance||!h.collider.isTrigger)continue;
                var blocker=h.collider.GetComponentInParent<ValleyFixture>();
                if(blocker&&blocker.GuardHit(h.collider)){
                    hit=h;found=true;distance=h.distance;continue;
                }
                if(incoming&&(!MatchOwner||!player.Teams))continue;
                var owner=h.collider.GetComponentInParent<ValleyCharacterDemo>();
                if(!owner||!player.CanHit(MatchOwner,owner)||owner.Fallen||owner.SlotOf(h.collider)<0)continue;
                hit=h;found=true;distance=h.distance;
            }
            return found;
        }

        void Fly(float dt)
        {
            var speed=velocity.magnitude;
            var below=player.world.Map.RiverAbove(at);
            var nextVelocity=velocity;
            var delta=!below&&DirectPellet?
                ValleyFlight.PlayerPellet(ref nextVelocity,dt,drag,ValleyFlight.Wind):
                ValleyFlight.Step(ref nextVelocity,dt,below?.036f:drag,
                below?Vector3.zero:ValleyFlight.Wind,below?3.9f:AirGravity,below?3.95f:0);
            if(delta.sqrMagnitude<1e-14f){velocity=nextVelocity;return;}
            var span=delta.magnitude;
            var contact=CastPath(delta,out var hit);
            if(contact&&hit.collider.GetComponentInParent<ValleyHouseArmor>() is ValleyHouseArmor scout&&scout.Scout&&
                !player.Water.Crossing(at,hit.point,out _,out _)&&scout.OpenShot(hit.collider,hit.point,delta.normalized)){
                // Re-sweep the same chord after removing the pane. Even a fast
                // round cannot skip a passenger immediately behind the glass.
                nextVelocity*=.84f;
                contact=CastPath(delta,out hit);
            }
            var intoWater=player.Water.Crossing(at,at+delta,out var wet,out var fraction);
            if(ValleyThrown.StrikeCharge(at,at+delta*Mathf.Min(contact?Mathf.Clamp01(hit.distance/span):1,intoWater?fraction:1),out var charge)){
                at=charge;motion=Motion.Rest;Destroy(gameObject);return;
            }
            var limit=contact ? hit.distance/span : 1;
            if(intoWater && fraction<limit) limit=fraction;
            if(below)player.Water.Wake(at,at+delta*limit,false);
            distance+=span*limit;
            if(incoming && !whistled && speed>10 && span>.003f) Flyby(delta,limit);
            velocity=Vector3.Lerp(velocity,nextVelocity,limit);
            if(intoWater && (!contact || fraction<hit.distance/span))
            {
                player.Water.Splash(wet,velocity,Mathf.Clamp(speed/startSpeed,.44f,1.26f),"impact");
                at=wet-Vector3.up*.009f;
                motion=Motion.Sink;
                age=0;
                wake.Clear();
                wake.emitting=false;
                velocity*=IsMarble?.32f:.105f;
                return;
            }
            if(contact&&hit.collider.GetComponentInParent<ValleyFixture>() is ValleyFixture guard&&guard.GuardHit(hit.collider)){
                guard.BlockShot(hit.point);motion=Motion.Rest;Destroy(gameObject);return;
            }
            if(contact&&MatchOwner&&(hit.collider.GetComponentInParent<ValleyPlayer>()==player||
                player.BicycleFall&&hit.collider.GetComponentInParent<ValleyRiderRagdoll>()==player.BicycleFall)){
                player.ProjectileWound(IsMarble?13:16,MatchOwner,hit.point,velocity,SourceWeapon,distance,this);
                at=hit.point;motion=Motion.Rest;Destroy(gameObject);
                return;
            }
            if(contact) Resolve(hit);
            else at+=delta;
            if(spin.sqrMagnitude>.01f) transform.Rotate(spin*dt,Space.Self);
            else if(velocity.sqrMagnitude>.015f)
                transform.rotation=Quaternion.LookRotation(velocity.normalized)*Quaternion.Euler(0,0,Mathf.Sin(age*6.2f)*5.2f);
        }

        void Resolve(RaycastHit hit)
        {
            using var hitTime=new FieldTrace.Measurement("Car.Hit");
            wake.Clear();

            var speed=velocity.magnitude;
            var aim=velocity.normalized;
            var incidence=Mathf.Clamp01(-Vector3.Dot(aim,hit.normal));
            var energy=Mathf.Lerp(.49f,1.64f,Mathf.Exp(-distance*.17f))*
                Mathf.Lerp(.63f,1,Mathf.Clamp01(speed/Mathf.Max(startSpeed,1)))*Mathf.Lerp(.83f,1.11f,incidence);
            var fixture=hit.collider.GetComponentInParent<ValleyFixture>();
            var target=hit.collider.GetComponentInParent<ValleyTarget>();
            bool through=false;
            float retention=.65f;
            var surface=player.Facilities.ShotSurface(hit,fixture);
            var armor=hit.collider.GetComponentInParent<ValleyHouseArmor>();
            if(armor&&armor!=player.Car&&!MatchOwner&&!incoming)player.ArmorContact(armor,1);
            if(ValleyAirSurface.Find(hit.collider,out var air)){
                    if(speed>3)air.ship.Hit(air.part,hit.point,hit.normal,aim,energy*(SourceWeapon==27?1.05f:.75f),
                        SourceWeapon==27,MatchOwner?MatchOwner.MatchSlot+1:incoming?-1:0);
                    retention=.18f;soundAt=Time.time+.08f;
                }else if(armor){
                bool shield=hit.transform.name is "Bonnet" or "Vent" or "Shield";
                bool local=!incoming&&!MatchOwner;
                if(speed>3&&(local&&armor!=player.Car||MatchOwner&&armor!=MatchOwner.armor))
                    using(new FieldTrace.Measurement("Car.HullHit"))armor.HullHit(energy*(shield?.36f:1.2f),local,MatchOwner,false,hit.point,hit.normal,aim,shield,heavy:SourceWeapon==27);
                retention=shield?.59f:.33f;
            }
            else if(target)
            {
                if(!incoming&&!target.Marked)
                {
                    target.Mark();
                    player.ScoreTarget();
                }
                retention=.30f;
            }
            else if(hit.collider.GetComponentInParent<ValleyCharacterDemo>() is ValleyCharacterDemo attendant)
            {
                if((!incoming||MatchOwner)&&player.CanHit(MatchOwner,attendant)&&lastAttendant!=attendant){
                    using(new FieldTrace.Measurement("Car.ProjectileContact"))player.ProjectileContact(attendant,hit.point,aim,speed*energy,hit.collider,!MatchOwner,MatchOwner,SourceWeapon,distance,this);
                    lastAttendant=attendant;
                }
                retention=.28f;
            }
            else if(hit.collider.GetComponentInParent<ValleyBicyclePart>() is ValleyBicyclePart bicyclePart)
            {
                if(!incoming||MatchOwner)player.StrategicView?.BikeContact(bicyclePart.Bicycle,MatchOwner);
                bicyclePart.Hit(energy*Mathf.Clamp(speed/14,.3f,2)*24,hit.point,velocity*.17f);
                retention=.31f;
            }
            else if(hit.collider.GetComponentInParent<ValleyBicycleRiderHit>() is ValleyBicycleRiderHit riderHit)
            {
                if(MatchOwner&&riderHit.bicycle&&riderHit.bicycle.Rider)
                    player.ProjectileWound(IsMarble?13:16,MatchOwner,hit.point,velocity,SourceWeapon,distance,this);
                else riderHit.Hit(energy,velocity.normalized);retention=.26f;
            }
            else if(hit.collider.TryGetComponent<ValleyFabric>(out var canvas))
            {
                through=canvas.Hit(hit.point,aim,speed);
                retention=through ? .47f : .38f;
            }
            else if(fixture)
            {
                if(fixture.kind=="tank")
                {
                    struckTanks??=new HashSet<ValleyFixture>();
                    if(speed>2 && struckTanks.Add(fixture)){fixture.lastShooter=MatchOwner;fixture.playerImpact=!incoming&&!MatchOwner;fixture.ToyImpact(energy,hit.point,aim);}
                    retention=.52f;
                }
                else
                {
                    var brittle=fixture.kind is "glass" or "ceramic";
                    var force=energy*Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,29,speed))*Mathf.Lerp(.23f,1,incidence);
                    double stamp=FieldTrace.Timing?Time.realtimeSinceStartupAsDouble:0;
                    using(new FieldTrace.Measurement("Car.Fixture"))fixture.ToyImpact(brittle ? force : energy*Mathf.Min(1.3f,speed/14),hit.point,aim);
                    if(stamp>0){
                        double impactMs=1000*(Time.realtimeSinceStartupAsDouble-stamp);
                        if(impactMs>=1)FieldTrace.Record($"HITKIND frame={Time.frameCount} ms={impactMs:F2} kind={fixture.kind} pos={hit.point:F1} broke={fixture.Broken}");
                    }
                    through=brittle && fixture.Broken;
                    retention=through ? fixture.kind=="glass" ? .77f : .39f :
                        fixture.kind is "tube" or "carTire" ? .24f : .42f;
                }
            }
            else if(speed>3&&player.Facilities.ChipFitting(hit,aim,energy*Mathf.Lerp(.054f,SourceWeapon==27?.49f:.192f,incidence)))
            {
                // DamageBay already played this contact. The released piece
                // no longer stops a shot at its old location.
                through=!hit.collider.enabled||!hit.collider.gameObject.activeInHierarchy;
                retention=through?.41f:.313f;
                soundAt=Time.time+.067f;
            }
            else if(surface is "sand" or "soil" || speed<2.15f && hit.normal.y>.56f)
            {
                player.Facilities.Contact(hit.point,hit.normal,aim,surface,energy);
                Rest(hit.point,hit.normal,hit.collider);
                return;
            }
            if(!armor&&!target && Time.time>=soundAt && surface!="glass" && surface!="ceramic")
            {
                player.Facilities.Contact(hit.point,hit.normal,aim,surface,energy);
                soundAt=Time.time+.067f;
            }
            if(!through && speed*retention<1.86f && hit.normal.y>.54f)
            {
                Rest(hit.point,hit.normal,hit.collider);
                return;
            }
            if(through)
            {
                at=hit.point+aim*.046f;
                velocity*=retention;
            }
            else
            {
                at=hit.point+hit.normal*(IsMarble?CollisionRadius+.001f:.028f);
                deflected=true;
                var reflected=Vector3.Reflect(aim,hit.normal)+Random.insideUnitSphere*(fixture ? .17f : .42f);
                reflected+=hit.normal*Mathf.Max(0,.12f-Vector3.Dot(reflected,hit.normal));
                velocity=reflected.normalized*(speed*retention);
            }
            spin=new Vector3(Random.Range(-470,470),Random.Range(-390,390),Random.Range(-530,530));
        }

        void Flyby(Vector3 delta,float limit)
        {
            whistled=player.NearPass(at,delta,limit,false);
        }

        void Rest(Vector3 point,Vector3 normal,Collider surface)
        {
            deflected=true;
            at=point+normal*(IsMarble?CollisionRadius+.001f:.014f);
            motion=Motion.Rest;
            age=0;
            wake.emitting=false;
            var forward=Vector3.ProjectOnPlane(transform.forward,normal).normalized;
            if(!IsMarble)transform.rotation=Quaternion.LookRotation(forward.sqrMagnitude>.01f ? forward : Vector3.Cross(normal,Vector3.right),normal);
            supportProp=surface.GetComponentInParent<ValleyFixture>();
            if(supportProp && !supportProp.Broken)
            {
                support=supportProp.transform;
                restOffset=support.InverseTransformPoint(at);
            }
        }

        Renderer glass;
        MaterialPropertyBlock glassProperties;
        internal static void UpdateGlass(ValleyPlayer owner, Renderer shell, MaterialPropertyBlock properties)
        {
            float radius=owner.Equipment.Assets.Data.marbleRadius;
            var map=owner.world.Map;
            var point=shell.transform.position;
            // Test the bottom, so the surface can bisect the glass before its centre enters.
            var wet=map.RiverAbove(point-Vector3.up*(radius+.002f));
            shell.GetPropertyBlock(properties);
            properties.SetVector("_GlassWater",new Vector4(wet?map.WaterLevel(point):0,wet?1:0,1,radius));
            shell.SetPropertyBlock(properties);
        }

        void LateUpdate()
        {
            var alpha=Mathf.Clamp01((Time.time-Time.fixedTime)/Time.fixedDeltaTime);
            transform.position=Vector3.Lerp(previous,at,alpha);
            if(glass&&player)UpdateGlass(player,glass,glassProperties);
        }
    }
}
