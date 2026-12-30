using UnityEngine;

namespace ValleyCamcorder
{
    // Direction is the incoming projectile velocity in world space. Preserve a portion
    // of the original stride. The upper body travels farther than the planted feet.
    internal static class ValleyHitMotion
    {
        internal static Vector3 Speed(Vector3 travel,Vector3 incoming,float power){
            var axis=Vector3.ProjectOnPlane(incoming,Vector3.up).normalized;
            if(axis.sqrMagnitude<.1f)axis=incoming.normalized;
            return Vector3.ClampMagnitude(travel*.52f,2.3f)+axis*Mathf.Lerp(1.65f,3.35f,power)
                +Vector3.up*Mathf.Clamp(incoming.y*.9f+.32f,-.4f,.62f);
        }
        internal static Vector3 Spin(Vector3 hip,Vector3 point,Vector3 incoming,float power){
            var axis=Vector3.ProjectOnPlane(incoming,Vector3.up).normalized;
            var offset=Vector3.ClampMagnitude(point-hip,.74f);
            return Vector3.ClampMagnitude(Vector3.Cross(Vector3.up,axis)*(2.7f+power)+
                Vector3.Cross(offset,incoming.normalized)*3.3f,6);
        }
    }
    public sealed partial class ValleyPlayer
    {
        internal void ProjectileWound(int points,ValleyCharacterDemo source,Vector3 point,Vector3 incoming,int weapon=0,float travelled=0,ValleyToyCar projectile=null){
            if(!BattleLive||Health<=0||Allied(source)&&!StrategicView.RulesFriendly)return;
            if(ValleyEquipment.IsSniper(weapon)){
                if(!earRig)earRig=GetComponent<ValleyNajin>();
                var joints=earRig?earRig.Joints:null;
                bool head=joints!=null&&joints.Length>2&&joints[2]?
                    Vector3.Distance(point,joints[2].position)<.27f*ValleyNajin.ChildScale:
                    body&&body.bounds.max.y-point.y<.22f*ValleyNajin.ChildScale;
                int before=Health;
                TakeToyHit(head?100:50,source,-incoming);
                if(source)source.ReviewDistanceHit(null,before,Health,weapon,travelled,projectile);
            }else TakeToyHit(IndexFit.ArmoredHit(points),source,-incoming);
            var dir=incoming.normalized;
            if(BicycleFall){
                BicycleFall.Hips.AddForce(dir*1.25f,ForceMode.VelocityChange);return;
            }
            if(Health>0)return;
            if(held)ReleaseHeld(.49f);
            if(seated){seated.Occupy(false);seated=null;}
            var bike=Bicycle;
            var speed=ValleyHitMotion.Speed(bike?bike.Body.linearVelocity:moveVelocity,dir,Mathf.Clamp01(points/30f));
            BeginPhysicalFall(bike,speed,"projectile");
            if(bike)bike.Dismount();
            BicycleFall.ProjectileSpin(point,dir,speed);
        }
        float strikeAge,pressure,travel,window,hitClock;
        int scoreMark;
        Vector3 pursuitSample;

        internal float StrikePhase=>strikeAge>0?Mathf.Clamp01(1-strikeAge/.54f):0;
        internal float StrikeWeight=>strikeAge>0?Mathf.Sin(Mathf.PI*strikeAge/.54f):0;
        void StepStrike(float dt,bool start){
            if(held||Swimming||seated||Incapacitated||Equipment.Busy||gesture!=Gesture.Idle){strikeAge=0;return;}
            if(start&&strikeAge<=0)strikeAge=.54f;
            var prior=strikeAge;
            strikeAge=Mathf.Max(0,strikeAge-dt);
            if(prior>.46f&&strikeAge<=.46f)sound.FootStrike();
            if(prior<=.31f||strikeAge>.31f)return;
            var ray=view.transform;
            var from=ray.position-Vector3.up*.57f;
            if(!Physics.SphereCast(from,.18f,ray.forward,out var hit,1.55f,
                Physics.DefaultRaycastLayers&~(1<<gameObject.layer),QueryTriggerInteraction.Ignore))return;
            var actor=hit.collider.GetComponentInParent<ValleyCharacterDemo>();
            sound.FootStrike(true,!actor);
            if(!actor)return;
            int before=actor.Health;
            actor.Struck(from,ray.forward,24,true);
            RecordHit(actor,before);
        }
        void AssessPursuit(float dt){
            if(window>0){
                float moved=Vector3.Distance(transform.position,pursuitSample);
                if(moved<8)travel+=moved;
            }
            pursuitSample=transform.position;window+=dt;
            if(window<15)return;
            var kills=account.kills-scoreMark;
            float evasion=Mathf.Clamp01(travel/55)*Mathf.Clamp01((Time.time-hitClock)/12);
            pressure=Mathf.Clamp01(pressure*.62f+evasion*Mathf.Clamp01(kills*.5f));
            scoreMark=account.kills;travel=window=0;
        }
        internal float RiderChance{
            get{
                if(cycleShare<=0)return 0;
                float share=Mathf.Max(cycleShare,.65f);
                int active=0;
                foreach(var b in fleet)if(b&&b.Pilot)active++;
                if(StrategicView&&StrategicView.RunningSession&&(active<2||StrategicView.Retaking))return 1;
                return active>=Mathf.CeilToInt(valleyPopulation*Mathf.Lerp(share,.85f,pressure))?
                    0:Mathf.Lerp(share,.95f,pressure);
            }
        }
        int InterceptBase(int fallback){
            if(pressure<.15f||Random.value>pressure)return fallback;
            float best=float.PositiveInfinity;
            var ahead=transform.position+Vector3.ClampMagnitude(moveVelocity,6)*6;
            foreach(var bay in bays){
                if(bay.site==excluded||AvailableCycles(baseLabels[bay.site])==0||
                    StrategicView&&StrategicView.RunningSession&&!StrategicView.CanSpawn(baseLabels[bay.site],true)||
                    (bay.point-transform.position).sqrMagnitude<1024)continue;
                float d=(bay.point-ahead).sqrMagnitude;
                if(d<best){best=d;fallback=bay.site;}
            }
            return fallback;
        }
    }

    internal sealed partial class ValleyCharacterDemo
    {
        internal bool mountedAim;
        float drawRide,legTrauma,armTrauma,disarmed,aimShock,groundShot;
        Vector3 dropped,deflection;
        internal void Struck(Vector3 at,Vector3 dir,int points,bool trip){
            ReactToImpact(at,dir,points/8f);
            if(!Fallen&&trip&&Health>0)Knock(dir,4);
        }
        void Knock(Vector3 dir,float speed){
            patrolVelocity=dir.normalized*speed+Vector3.up*1.5f;
            Fall(body.position+Vector3.up,patrolVelocity);
        }
        void Wound(Vector3 at,Vector3 dir,float damage,bool leg,bool arm){
            if(Fallen||Health<=0||damage<=0)return;

            deflection=body.right*(Vector3.Dot(body.right,dir)>.05f?1:-1)+body.up*.55f;
            aimShock=Mathf.Clamp01(damage/30)*(.6f+.4f*Mathf.Abs(Vector3.Dot(dir,body.right)));
            flinch=Mathf.Max(flinch,aimShock);
            if(leg)legTrauma+=damage;
            if(arm)armTrauma+=damage;
            if(legTrauma>=37){
                legTrauma=0;Knock(dir,3.7f);return;
            }
            if(armTrauma>=28&&matchProp&&disarmed<=0){
                armTrauma=0;
                if(patrolBike||remaining==0){EquipToy((item+1)%3);cooldown=1;return;}
                dropped=body.position+body.forward*.45f;
                if(GroundBelow(dropped+Vector3.up,2,out var floor))dropped=floor.point;
                disarmed=1.45f;cooldown=1.7f;
                matchProp.SetParent(transform,true);
            }
        }
        void PickupPose(float dt){
            disarmed=Mathf.Max(0,disarmed-dt);
            float bend=Mathf.Sin(Mathf.PI*disarmed/1.45f);
            var left=joints[11].position;var right=joints[17].position;
            joints[1].position-=body.up*.49f*bend;
            joints[2].rotation=Quaternion.AngleAxis(66*bend,body.right)*joints[2].rotation;
            ReachMatch(9,left,body.forward);ReachMatch(15,right,body.forward);
            var at=dropped+Vector3.up*.095f;
            var offset=matchProp.TransformVector(ValleyGearAssets.Point(guide.Equipment.Assets.Data.gears[item].grip));
            if(disarmed>.7f){
                matchProp.position=Vector3.MoveTowards(matchProp.position,at-offset,dt*4);
                ReachMatch(12,Vector3.Lerp(joints[14].position,at,bend),body.right);
            }else{
                ReachMatch(12,Vector3.Lerp(joints[14].position+body.forward*.25f,at,bend),body.right);
                matchProp.position=joints[14].TransformPoint(palmOffset)-offset;
            }
            if(disarmed<=0){matchProp.SetParent(joints[14],true);BeginRegrip();}
        }
        void RideCombat(float dt){
            var bike=patrolBike;
            bool service=State==MatchState.Refill||refillPhase>0;
            drawRide=Mathf.MoveTowards(drawRide,bike.Ready&&!bike.Dismounting&&(mountedAim||service)?1:0,dt*3.6f);
            if(drawRide<=0||!matchProp)return;
            matchProp.gameObject.SetActive(true);
            var target=VisibleTarget;
            var ray=Vector3.RotateTowards(bike.Forward,(target-joints[6].position).normalized,Mathf.PI*.5f,0);
            var up=body.up;
            var forward=Vector3.Slerp(body.forward,ray,service?.22f:drawRide);
            var turn=Quaternion.LookRotation(forward,up);
            var absorb=CarryToy(dt,service?0:drawRide,out var toyTravel);
            var wrist=joints[6].position+turn*toyTravel+forward*(service?.31f:.52f)-up*(service?.26f:.075f);
            turn*=absorb;
            if(service)wrist+=body.right*.16f;
            ReachMatch(6,Vector3.Lerp(joints[8].position,wrist,drawRide),-up-body.right);
            joints[8].rotation=Quaternion.Slerp(joints[8].rotation,turn*Quaternion.Euler(-72,0,0),drawRide);
            var model=guide.Equipment.Assets.Data.gears[item];
            matchProp.rotation=turn*Quaternion.Euler(62*(1-drawRide)+(service?24:0),0,service?18:0);
            var mag=magazines[item];
            mag.localPosition=sockets[item];
            // The prop is parented to the right wrist, so place it again after the service IK.
            void Grip()=>matchProp.position=joints[8].TransformPoint(palmOffset)-matchProp.TransformVector(ValleyGearAssets.Point(model.grip));
            Grip();
            if(service){
                float t=refillPhase;
                float contact=Mathf.SmoothStep(0,1,Mathf.Min(t,1-t)*5);
                var pull=PackTravel(item)*(Mathf.Sin(Mathf.PI*t)*contact);
                var hand=mag.TransformPoint(holds[item])+matchProp.TransformVector(pull);
                var orientation=turn*Quaternion.Euler(-64,-15,0);
                ReachMatch(12,Vector3.Lerp(joints[14].position,hand-orientation*palmOffset,contact),body.right-up);
                joints[14].rotation=Quaternion.Slerp(joints[14].rotation,orientation,contact);
                matchProp.rotation=turn*Quaternion.Euler(24,0,18);Grip();
                mag.localPosition=sockets[item]+pull;
                return;
            }
            if(mountedAim&&drawRide>=.99f&&cooldown<=0&&remaining>0&&flinch<.55f&&dt>0){
                var muzzle=matchProp.TransformPoint(ValleyGearAssets.Point(model.muzzle));
                if(!Physics.Linecast(joints[6].position,muzzle,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    ShootAt(muzzle,target,.042f);
            }
        }
        void GroundDefence(){
            if(!armed||!guide||!guide.BattleLive||Health<=0||!matchProp||!physicalBones[1])return;
            var hip=physicalBones[1];
            var target=EnemyCentre;
            bool grounded=Mathf.Abs(hip.linearVelocity.y)<1.6f&&GroundBelow(hip.position+Vector3.up*.12f,.62f,out _);
            bool attack=grounded&&disarmed<=0&&remaining>0&&(target-hip.position).sqrMagnitude<100;
            if(attack&&guide.Teams&&guide.StrategicView.Managed)
                attack=guide.StrategicView.MayAttack(this)&&Acquire(hip.position)&&InField(EnemyCentre-hip.position)&&CanSee(EnemyCentre);
            if(attack)target=EnemyCentre;
            matchProp.gameObject.SetActive(attack);
            if(!attack)return;
            if(Physics.Linecast(hip.position+Vector3.up*.32f,target,out var cover,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                &&cover.collider.GetComponentInParent<ValleyCharacterDemo>()!=this&&
                !cover.collider.GetComponentInParent<ValleyPlayer>()&&!cover.collider.GetComponentInParent<ValleyRiderRagdoll>())return;
            var hand=joints[14];
            var aim=target-hand.position;
            if(aim.sqrMagnitude<.01f)return;
            var model=guide.Equipment.Assets.Data.gears[item];
            var facing=Quaternion.LookRotation(aim);
            hand.rotation=facing*Quaternion.Euler(-72,0,0);
            matchProp.rotation=facing;
            matchProp.position=hand.TransformPoint(palmOffset)-matchProp.TransformVector(ValleyGearAssets.Point(model.grip));
            var muzzle=matchProp.TransformPoint(ValleyGearAssets.Point(model.muzzle));
            if(Time.time>groundShot&&Vector3.Dot(muzzle-hand.position,aim)>0){
                groundShot=Time.time+.85f;
                ShootAt(muzzle,target,.19f);
            }
        }

        int strikeStyle;
        ValleyFixture shield;
        float throwAt,postUntil;
        bool overwatch;
        Vector3 perch;
        void ChoosePosition(Vector3 at,float range){
            if(shield||intent||memory<=0||range<4){overwatch=false;return;}
            if(overwatch&&Time.time<postUntil)return;
            overwatch=false;
            if(squadSlot%4==2&&range>10&&guide.field!=null){
                float best=0;
                void Consider(Vector3 p){
                    if(p.y<EnemyFeet.y+1.65f||DistanceXZ(p,at)>38||DistanceXZ(p,EnemyFeet)>42)return;
                    float score=p.y-EnemyFeet.y-.06f*DistanceXZ(p,at);
                    if(score<=best)return;
                    if(Physics.Linecast(p+Vector3.up*1.28f,EnemyCentre,out var h,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                        &&!h.collider.GetComponentInParent<ValleyPlayer>()&&h.collider.GetComponentInParent<ValleyFixture>()?.kind!="glass")return;
                    best=score;perch=p;
                }
                foreach(var p in guide.stations)Consider(p);
                var f=guide.field;
                for(int i=17;i<f.steps.Length/3;i+=18){
                    var exit=f.Tread(i);
                    if(DistanceXZ(exit,at)>35)continue;
                    var toward=Vector3.ProjectOnPlane(EnemyFeet-exit,Vector3.up).normalized;
                    for(int k=1;k<=6;k++){
                        var p=exit+toward*k;
                        if(!GroundBelow(p+Vector3.up*.6f,1,out var floor)||floor.normal.y<.8f)break;
                        Consider(floor.point);
                    }
                }
                if(best>0){overwatch=true;postUntil=Time.time+14;return;}
            }
            if(squadSlot%3==0||range>24)return;
            int count=Physics.OverlapSphereNonAlloc(at+Vector3.up,4,localFixtures,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                var c=localFixtures[i];
                var obj=c.GetComponentInParent<ValleyFixture>();
                if(!obj||obj.Broken||obj.IsCarried)continue;
                var mid=c.bounds.center;
                if(obj.CanShield&&range<15&&Time.time>throwAt+2&&Vector3.Distance(mid,at+Vector3.up)<1.35f){
                    if(Physics.Linecast(at+Vector3.up,mid,out var first)&&first.collider.GetComponentInParent<ValleyFixture>()!=obj)continue;
                    shield=obj;obj.Pickup();throwAt=Time.time+1.6f;
                    return;
                }
                if(obj.portable||obj.kind=="carDoor"||c.bounds.size.y<.85f||c.bounds.size.magnitude>6||coverUntil>Time.time)continue;
                var away=Vector3.ProjectOnPlane(mid-EnemyFeet,Vector3.up).normalized;
                var side=Vector3.Cross(Vector3.up,away);
                var spot=mid+away*(c.bounds.extents.magnitude+.35f)+side*.35f;
                if(GroundBelow(spot+Vector3.up,3,out var ground)&&ground.normal.y>.8f&&
                    !guide.world.Map.RiverAbove(ground.point)&&Physics.Linecast(ground.point+Vector3.up*.8f,EnemyCentre,out var wall)&&wall.collider==c){
                    coverPoint=ground.point;coverDoor=obj;coverUntil=Time.time+3.2f;
                }
            }
        }
        void ClearPane(){
            if(!Physics.Linecast(body.position+Vector3.up*1.25f,EnemyCentre,out var hit))return;
            var pane=hit.collider.GetComponentInParent<ValleyFixture>();
            if(!pane||pane.kind!="glass"||hit.distance>=4)return;
            pane.Break(hit.point);
            // A low target can disappear behind the sill after the glass goes.
            // Reposition on the same floor, never blindly advance out of the opening.
            if(CanSee(EnemyCentre))return;
            var at=body.position;
            var toward=Vector3.ProjectOnPlane(EnemyFeet-at,Vector3.up).normalized;
            var across=Vector3.Cross(Vector3.up,toward);
            for(int i=1;i<=3;i++)
            for(int j=-1;j<=1;j++){
                var step=toward*(i*.21f)+across*(j*.36f);
                if(!GroundBelow(at+step+Vector3.up*.25f,.45f,out var floor)||floor.normal.y<.85f||
                    !Passage(at,step.normalized,step.magnitude))continue;
                if(Physics.Linecast(floor.point+Vector3.up*1.24f,EnemyCentre,out var other,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    &&other.collider.GetComponentInParent<ValleyPlayer>()!=guide)continue;
                perch=floor.point;path.Clear();return;
            }
            // Seek a clearer position if this window faces another obstacle.
            postUntil=Time.time;
        }
        void ShieldPose(){
            matchProp.gameObject.SetActive(false);
            shield.transform.rotation=body.rotation;
            var center=body.position+body.up*1.14f+body.forward*.5f;
            shield.transform.position=center-shield.transform.TransformVector(shield.LocalContact);
            ReachMatch(6,center-body.right*.16f,-body.up-body.right);
            ReachMatch(12,center+body.right*.16f,-body.up+body.right);
        }
        void ThrowShield(){
            var delta=EnemyCentre-shield.transform.position;
            float t=Mathf.Clamp(delta.magnitude/10,.28f,.95f);
            shield.CastBy(guide,this,delta/t-Physics.gravity*t*.5f);
            shield=null;throwAt=Time.time+3;BeginRegrip();
        }
        void DropShield(){
            if(shield&&!shield.Broken)shield.Toss(Vector3.down);
            shield=null;
        }
    }
    public sealed partial class ValleyFixture
    {
        internal float GuardCooldown;
        internal bool CanThrowFromGuard=>mass<=9;
        internal bool CanBarricade=>CanPickup&&!installed&&!IsCarried&&!Burning&&mass<=35&&kind!="tank"&&Time.time>=GuardCooldown;
        internal bool CanShield=>portable&&!installed&&!occupied&&!IsCarried&&!Broken&&mass<=9&&kind!="tank";
        ValleyPlayer caster;
        ValleyCharacterDemo thrower;
        float flyingUntil;
        int shieldHits;
        BoxCollider guard;
        internal void CastBy(ValleyPlayer player,ValleyCharacterDemo npc,Vector3 velocity){
            caster=player;thrower=npc;flyingUntil=Time.time+2;
            Toss(velocity);
        }
        void ThrownContact(Collision collision){
            if(!caster||Time.time>flyingUntil)return;
            float power=collision.relativeVelocity.magnitude*Mathf.Sqrt(Mathf.Clamp(mass,.4f,9));
            if(power<2)return;
            var npc=collision.collider.GetComponentInParent<ValleyCharacterDemo>();
            var player=collision.collider.GetComponentInParent<ValleyPlayer>();
            int points=Mathf.Clamp(Mathf.RoundToInt(power*2),3,60);
            if(npc&&npc!=thrower){
                int before=npc.Health;
                npc.Struck(transform.position,(npc.Position+Vector3.up-transform.position).normalized,points,power>10);
                if(!thrower)caster.RecordHit(npc,before);else caster.NpcKill(thrower,npc,before);
            }else if(player&&thrower){
                if(power>10)player.RunOver(thrower,transform.position,Mathf.Sqrt(points/1.9f));
                else player.TakeToyHit(points,thrower);
            }else return;
            caster=null;
        }
        void RaiseGuard(){
            caster=null;
            if(!guard){
                var node=new GameObject("Carried projectile blocker"){layer=2};
                node.transform.SetParent(transform,false);
                guard=node.AddComponent<BoxCollider>();guard.isTrigger=true;
                var bounds=new Bounds();bool init=false;
                foreach(var c in hitboxes){
                    if(!c||!c.enabled)continue;
                    var box=c.bounds;
                    for(int k=0;k<8;k++){
                        var v=transform.InverseTransformPoint(box.center+Vector3.Scale(box.extents,
                            new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)));
                        if(!init){bounds=new Bounds(v,Vector3.zero);init=true;}else bounds.Encapsulate(v);
                    }
                }
                guard.center=bounds.center;guard.size=Vector3.Max(bounds.size,Vector3.one*.035f);
            }
            guard.enabled=true;
        }
        internal Vector3 CarryExtents=>Vector3.Scale(guard.size*.5f,transform.lossyScale);
        internal Vector3 CarryCentre=>guard.center;
        internal bool GuardHit(Collider c)=>guard&&c==guard&&IsCarried&&!Broken;
        internal void BlockShot(Vector3 point){
            if(++shieldHits>=Mathf.Clamp(Mathf.CeilToInt(mass)+2,3,9)){IsCarried=false;Break(point);}
        }
    }
}
