using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        internal ValleyPlayer TrafficGame=>guide;
        internal bool WalkerHull(Collider c)=>c==patrolCollider&&!armor&&!patrolBike;
        internal bool FallingSegment(Rigidbody body)=>Fallen&&System.Array.IndexOf(physicalBones,body)>=0;
        internal Vector3 TrafficVelocity=>patrolBike&&patrolBike.Body?patrolBike.Body.linearVelocity:patrolVelocity;
    }
    public sealed partial class ValleyPlayer
    {
        internal Vector3 TrafficVelocity=>Bicycle&&Bicycle.Body?Bicycle.Body.linearVelocity:moveVelocity;
    }

    // The same contact, downed state and credit rules for a driven chassis,
    // scout and bicycle. Only actual bumper casts or collision callbacks call it.
    internal static class ValleyTrafficImpact
    {
        internal static readonly bool Trace=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--fleet-trace")>=0||
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--traffic-trace")>=0;
        // Only the character's own walking shape is a soft bicycle
        // contact. A different bicycle, shield or vehicle is still solid.
        internal static bool Walker(Collider c){
            if(c is CharacterController)return c.GetComponentInParent<ValleyPlayer>() is ValleyPlayer p&&!p.Car&&!p.Bicycle;
            return c is CapsuleCollider&&c.GetComponentInParent<ValleyCharacterDemo>() is ValleyCharacterDemo a&&a.WalkerHull(c);
        }
        // Fall() replaces the walking capsule immediately. Its loose
        // rigidbodies continue to collide and tumble in PhysX, but must
        // not be treated as fixed scenery by the chassis clearance test.
        internal static bool LooseWalker(Collider c){
            if(c is not CapsuleCollider&&c is not BoxCollider||
               c.attachedRigidbody is not Rigidbody body||body.isKinematic)return false;
            return body.TryGetComponent<ValleyRiderImpact>(out _)||
                body.GetComponentInParent<ValleyCharacterDemo>() is ValleyCharacterDemo a&&a.FallingSegment(body);
        }
        // Each person in a pile-up can add thirteen body contacts in a
        // single frame. A saturated non-alloc query has no guaranteed hit
        // order, so retry before selecting a walker or a wall. Reuse the
        // larger array only on the vehicle that actually needed it.
        internal static int CastLane(Vector3 centre,Vector3 half,Vector3 axis,Quaternion pose,
            float distance,ref RaycastHit[] results){
            for(;;){
                int count=Physics.BoxCastNonAlloc(centre,half,axis,results,pose,distance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(count<results.Length||results.Length>=128)return count;
                results=new RaycastHit[Mathf.Min(128,results.Length*2)];
            }
        }
        internal static bool Hit(ValleyPlayer game,ValleyCharacterDemo driver,bool local,
            Collider contact,Vector3 from,Vector3 axis,float speed,string kind)
        {
            if(!game||!contact||!local&&!driver||speed<2.55f||
               game.StrategicView&&game.StrategicView.CombatBlocked)return false;
            if(contact is not CapsuleCollider&&contact is not CharacterController&&!contact.attachedRigidbody)return false;
            var actor=contact.GetComponentInParent<ValleyCharacterDemo>();
            var person=actor?null:contact.GetComponentInParent<ValleyPlayer>();
            if(!actor&&!person){
                var ridden=contact.GetComponentInParent<ValleyBicycle>();
                if(!ridden)return false;
                actor=ridden.Pilot;person=ridden.Rider;
            }
            if(actor){
                if(actor==driver||actor.Health<=0||actor.Fallen||actor.armor||
                   game.Teams&&!game.CanHit(driver,actor))return false;
            }else if(!person||person!=game||local||person.Health<=0||person.Incapacitated||
               person.BicycleFall||person.Car||person.Staging||
               game.Teams&&game.Allied(driver)&&!game.StrategicView.RulesFriendly)return false;

            // A matching-speed rider is not a stationary target. Running into
            // a parked car cannot convert the runner's own speed into damage.
            var victimSpeed=actor?actor.TrafficVelocity:person.TrafficVelocity;
            speed-=Mathf.Max(0,Vector3.Dot(axis,victimSpeed));
            if(speed<2.55f)return false;
            int before=actor?actor.Health:person.Health;
            if(actor){
                var launch=axis*Mathf.Min(10,speed)+Vector3.up*Mathf.Clamp(speed*.36f,1.45f,3.5f);
                actor.BikeCrash(launch,speed);
                if(local)game.RecordHit(actor,before);
                else game.NpcKill(driver,actor,before);
            }else{
                person.RunOver(driver,from,speed,traffic:true);
                int lost=before-person.Health;
                if(lost>0)game.StrategicView?.Contact(driver,null,lost);
                if(person.Health<=0&&!game.Allied(driver))game.Award(driver.wallet,driver.Rabbit,ValleyPlayer.Credit.Kill);
            }
            int hp=actor?actor.Health:person.Health;
            if(Trace&&hp<before)
                FieldFrameReport.Trace($"DRIVE-CONTACT t={Time.time:F2} kind={kind} driver={(driver?driver.MatchSlot+1:0)} target={(actor?actor.MatchSlot+1:0)} speed={speed:F2} before={before} after={hp} kill={hp<=0} at={from:F2}");
            return hp<before;
        }
    }

    internal sealed partial class ValleyHouseArmor
    {
        bool TrafficStrike(RaycastHit strike,Vector3 axis)
        {
            if(!MatchDriverReady||Leaving||Flooded||Hull<=0)return false;
            var driver=Scout?places[0].actor:npc;
            float closing=Mathf.Abs(Speed)*Mathf.Clamp01(-Vector3.Dot(axis,strike.normal));
            return ValleyTrafficImpact.Hit(owner,driver,HumanDriver,strike.collider,
                transform.position,axis,closing,Scout?"S":tracks?"T":"W");
        }
    }

    public sealed partial class ValleyBicycle
    {
        RaycastHit[] rollingLane=new RaycastHit[24];
        Collider lastCycleStrike;
        float nextCycleStrike,nextKerbSound;
        internal int SmallSteps {get;private set;}
        internal int ClearedFittings {get;private set;}
        internal int RetainedFittings {get;private set;}
        float checkExit;
        Vector3 exitAxis;

        // A step must have a rideable top immediately beyond the lip. Hitting
        // the bottom of a tall wall or landing hard still counts.
        bool LowStep(Collider surface,Vector3 point,Vector3 normal,Vector3 axis)
        {
            if(!surface||surface.attachedRigidbody||surface is CharacterController||surface is CapsuleCollider||
               surface.GetComponentInParent<ValleyHouseArmor>()||surface.GetComponentInParent<ValleyFixture>()||
               surface.TryGetComponent<ValleyYardContact>(out _)||surface.TryGetComponent<ValleyLotPiece>(out _))return false;
            var up=transform.up;
            float lip=.31f*fitScale;
            float height=Vector3.Dot(point-transform.position,up);
            if(height>lip+.025f||height<-.105f||up.y<.79f)return false;
            if(normal.y>.77f&&Vector3.Dot(normal,up)>.72f)return true;
            var probe=point+Vector3.ProjectOnPlane(axis,up).normalized*(.094f*fitScale)+up*(lip+.08f-height);
            if(!Physics.Raycast(probe,-up,out var top,lip+.145f,Physics.DefaultRaycastLayers,
                                QueryTriggerInteraction.Ignore)||top.collider!=surface||top.normal.y<.75f)return false;
            return Vector3.Dot(top.point-transform.position,up)<=lip+.012f;
        }
        bool WheelStep(Collision collision,int peak,float closing)
        {
            // Short, upward-facing road surfaces support the tyres and training
            // wheels. Leave real drops, overturned frames and walls to impact damage.
            if(Occupied&&CanRide&&ValleySurface.SpeedTable(collision.collider)&&
               rollingBeforeContact.y>=-4.2f&&transform.up.y>.75f)return true;
            if(!Occupied||!CanRide||Mathf.Abs(rollingBeforeContact.y)>4.2f||
               Vector3.ProjectOnPlane(rollingBeforeContact,Vector3.up).sqrMagnitude<1f)return false;
            for(int i=0;i<collision.contactCount;i++){
                var p=collision.GetContact(i).point;
                if(Vector3.Dot(p-transform.position,transform.up)>.36f*fitScale)return false;
            }
            var hit=collision.GetContact(peak);
            if(!LowStep(collision.collider,hit.point,hit.normal,rollingBeforeContact))return false;
            if(Time.time>=nextKerbSound){
                nextKerbSound=Time.time+.16f;
                SmallSteps++;
                effects.PlayOneShot(roll,Mathf.Min(.22f,.045f*closing));
                if(ValleyTrafficImpact.Trace)
                    FieldFrameReport.Trace($"DRIVE-KERB t={Time.time:F2} v={Speed:F2} closing={closing:F2} lip={Vector3.Dot(hit.point-transform.position,transform.up):F3} front={Part("front_rim").Health:F1} rear={Part("rear_rim").Health:F1}");
            }
            return true;
        }
        bool CycleBreach(Collider solid,Vector3 point,Vector3 axis,float closing)
        {
            if(!solid||closing<1.55f||!Occupied||!CanRide||Dismounting||ResultLocked)return false;
            var game=Rider?Rider:Pilot?Pilot.TrafficGame:null;
            if(!game||!game.Facilities||!game.world||game.StrategicView&&game.StrategicView.CombatBlocked)return false;
            if(solid.TryGetComponent<ValleyFallen>(out var falling)){
                // Push a loose mast while it is tipping. A settled trunk has
                // real ground contact and cannot be removed by this path.
                if(falling.settled)return false;
                falling.Press(axis*Mathf.Min(.28f,closing*Time.fixedDeltaTime));
                return true;
            }
            if(solid==lastCycleStrike&&Time.time<nextCycleStrike)return false;
            if(solid.TryGetComponent<ValleyLotPiece>(out _)||
               !ValleyMapInteractions.Breachable(solid,game.world))return false;
            // Never use tyre contact to excavate the terrain or a rock face.
            if(solid is MeshCollider tile&&!game.world.timberTiles.ContainsKey(tile)&&
               !solid.GetComponentInParent<ValleyFixture>()&&!game.world.GroveTree(solid,out _))return false;
            lastCycleStrike=solid;nextCycleStrike=Time.time+.13f;
            float amount=Mathf.Clamp(.55f+closing*.28f,.6f,4.7f);
            game.Facilities.BreachImpact(solid,point,axis,amount,ram:true);
            if(solid&&solid.enabled&&solid.gameObject.activeInHierarchy){
                if(!solid.TryGetComponent<ValleyFallen>(out var loose)||loose.settled)return false;
                loose.Press(axis*Mathf.Min(.28f,closing*Time.fixedDeltaTime));
            }
            ClearedFittings++;
            exitAxis=axis;checkExit=Time.time+.22f;
            if(ValleyTrafficImpact.Trace)
                FieldFrameReport.Trace($"DRIVE-THROUGH t={Time.time:F2} kind=B phase=hit v={closing:F2} at={point:F2} count={ClearedFittings}");
            return true;
        }
        // Sweep only the distance the actual tyre and basket will cover in
        // this physics step. Keep sorted contact order and stop at the first
        // surviving obstruction. No transform or velocity is ever replaced.
        void CycleSweep(float dt,float speed)
        {
            if(checkExit>0&&Time.time>=checkExit){
                checkExit=0;
                float through=Vector3.Dot(exitAxis,Body.linearVelocity);
                if(through>.25f)RetainedFittings++;
                if(ValleyTrafficImpact.Trace)
                    FieldFrameReport.Trace($"DRIVE-THROUGH t={Time.time:F2} kind=B phase=exit v={through:F2} continued={through>.25f} at={transform.position:F2}");
            }
            if(!Ready||(!Rider&&!Pilot)||Dismounting||!CanRide||ResultLocked||Mathf.Abs(speed)<1.55f)return;
            var axis=speed>0?Forward:-Forward;
            var centre=transform.position+(axis*.49f+transform.up*.535f)*fitScale;
            var extent=new Vector3(.215f,.335f,.025f)*fitScale;
            float distance=(speed>0?.20f:.17f)*fitScale+Mathf.Abs(speed)*dt;
            int count=ValleyTrafficImpact.CastLane(centre,extent,axis,
                Quaternion.LookRotation(axis,transform.up),distance,ref rollingLane);
            if(count==rollingLane.Length)return;
            for(int k=0;k<4&&count>0;k++){
                int chosen=-1;
                float first=float.PositiveInfinity;
                for(int i=0;i<count;i++){
                    var hit=rollingLane[i];var c=hit.collider;
                    if(!c||!c.enabled||!c.gameObject.activeInHierarchy||hit.distance>=first||
                       c.transform.IsChildOf(transform)||hit.normal.y>.68f||ValleySurface.SpeedTable(c)||ValleyTrafficImpact.LooseWalker(c))continue;
                    if(Pilot&&c.transform.IsChildOf(Pilot.transform)||Rider&&c.transform.IsChildOf(Rider.transform))continue;
                    first=hit.distance;chosen=i;
                }
                if(chosen<0)return;
                var strike=rollingLane[chosen];rollingLane[chosen]=rollingLane[--count];
                if(strike.distance<.0001f||LowStep(strike.collider,strike.point,strike.normal,axis))return;
                float closing=Mathf.Abs(speed)*Mathf.Clamp01(-Vector3.Dot(axis,strike.normal));
                // Resolve a front-wheel contact before the rigidbody solver
                // brakes against the standing capsule. Keep the same damage,
                // team and approach-speed rules as the collision fallback.
                if(ValleyTrafficImpact.Walker(strike.collider)){
                    var game=Rider?Rider:Pilot.TrafficGame;
                    if(!ValleyTrafficImpact.Hit(game,Pilot,Rider,strike.collider,transform.position,
                        axis,closing,"B")||strike.collider&&strike.collider.enabled)return;
                    continue;
                }
                if(!CycleBreach(strike.collider,strike.point,axis,closing))return;
            }
        }
    }
}
