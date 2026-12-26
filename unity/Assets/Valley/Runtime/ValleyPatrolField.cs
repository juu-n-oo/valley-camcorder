using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // Preview curved lanes from the tyre contact plane. Keep the previous
        // choice briefly so small changes in the target don't cause a slalom.
        static readonly float[] LaneAngles={0,14,-14,30,-30,54,-54,82,-82,115,-115};
        float laneAge,laneLimit,laneClear,laneAngle;
        Vector3 laneHeading;
        internal int LaneScans {get;private set;}
        internal int Avoided {get;private set;}

        readonly RaycastHit[] laneHits=new RaycastHit[64];
        float backUntil,backCooldown,backTurn;
        internal int CombatScans {get;private set;}
        bool CycleGround(Vector3 pos,out RaycastHit ground){
            ground=default;
            int count=Physics.RaycastNonAlloc(pos+Vector3.up*.78f,Vector3.down,laneHits,1.67f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==laneHits.Length)return false;
            float min=2;
            for(int i=0;i<count;i++){
                var hit=laneHits[i];
                if(hit.distance>=min||hit.collider==patrolCollider||
                   hit.collider.transform.IsChildOf(patrolBike.transform)||hit.collider.GetComponentInParent<ValleyCharacterDemo>()==this)continue;
                min=hit.distance;ground=hit;
            }
            return min<2&&ground.normal.y>.89f;
        }

        bool CycleClear(Vector3 from,Vector3 to){
            var d=to-from;
            // Protect the tyre from low stones as well as the handlebars and rider.
            int count=Physics.CapsuleCastNonAlloc(from+Vector3.up*.59f,from+Vector3.up*1.36f,.47f,
                d.normalized,laneHits,d.magnitude+.18f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==laneHits.Length)return false;
            for(int i=0;i<count;i++){
                var c=laneHits[i].collider;
                if(c==patrolCollider||patrolBike&&c.attachedRigidbody==patrolBike.Body)continue;
                if(c.GetComponentInParent<ValleyCharacterDemo>()==this)continue;
                if(c.transform.IsChildOf(patrolBike.transform))continue;
                return false;
            }
            return true;
        }

        float LaneDistance(Vector3 start,Vector3 forward,float bend,float arc,float horizon,out float risk){
            var at=start;
            risk=0;
            var map=guide.world.Map;
            float run=0;
            while(run<horizon-.01f){
                float step=Mathf.Min(run<3?.68f:1.12f,horizon-run);
                var dir=Quaternion.AngleAxis(bend*Mathf.Min(1,(run+.5f*step)/arc),Vector3.up)*forward;
                if(!CycleGround(at+dir*step,out var surface))break;
                var p=surface.point;
                float grade=Mathf.Abs(p.y-at.y)/step;
                bool ledge=Mathf.Abs(p.y-at.y)>.16f&&Mathf.Abs(Vector3.Dot(surface.normal,dir))<.09f;
                if(grade>.38f||ledge||!map.Walkable(p)||map.RiverAbove(p+Vector3.up*(ValleyWeather.Storm?.015f:.09f))||
                    guide.StrategicView&&guide.StrategicView.Restricted(p,Opposition)||!CycleClear(at,p))break;
                float camber=Mathf.Abs(Vector3.Dot(surface.normal,Vector3.Cross(Vector3.up,dir)));
                if(camber>.32f)break;
                var bank=surface.collider.GetComponent<ValleySurface>();
                bool paved=bank&&(bank.bank is "asphalt" or "outdoorPath");
                risk+=step*(grade*.85f+camber*1.6f+(paved?0:.09f));
                at=p;run+=step;
            }
            return run;
        }

        void ScanLanes(Vector3 at,Vector3 forward,Vector3 target,float speed,bool fighting){
            LaneScans++;
            if(fighting)CombatScans++;
            float horizon=Mathf.Clamp(6+speed*1.14f,7,17);
            float arc=Mathf.Clamp(2.7f+speed*.48f,3,7);
            float desired=Vector3.SignedAngle(forward,target,Vector3.up);
            float best=float.NegativeInfinity,straight=0,chosen=0,clear=0,difficulty=0;
            // Score the direct lane and the target bend first. Once a lane
            // beats the theoretical score of an untested arc, skip its casts.
            int tested=0;
            for(int i=0;i<=LaneAngles.Length;i++){
                // Preserve full evasive search when no safe path exists.
                // On a clear route sample the other bends on later updates.
                if(!fullRatePlanning&&tested>=4&&clear>=horizon-.01f&&straight>arc)break;
                float turn=i==1?Mathf.Clamp(desired,-100,100):LaneAngles[i==0?0:i-1];
                if(i==1&&Mathf.Abs(turn)<2)continue;
                if(!fullRatePlanning&&i>1){
                    float bound=Mathf.Min(horizon,arc+1)*2.1f+horizon*.56f
                       -Mathf.Abs(Mathf.DeltaAngle(turn,desired))*.075f
                       -Mathf.Abs(turn)*(.012f+speed*.002f)-Mathf.Abs(turn-laneAngle)*.012f;
                    if(bound<=best)continue;
                }
                tested++;
                float length=LaneDistance(at,forward,turn,arc,horizon,out float risk);
                if(i==0){
                    straight=length;
                    // A full, flat, unobstructed lane needs no side probes.
                    if(length>=horizon-.01f&&Mathf.Abs(desired)<3&&risk<length*.12f){
                        clear=length;difficulty=risk/length;break;
                    }
                }
                float error=Mathf.Abs(Mathf.DeltaAngle(turn,desired));
                float score=Mathf.Min(length,arc+1)*2.1f+length*.56f-risk
                    -error*.075f-Mathf.Abs(turn)*(.012f+speed*.002f)
                    -Mathf.Abs(turn-laneAngle)*.012f;
                if(length<2)score-=20;
                if(score<=best)continue;
                best=score;chosen=turn;clear=length;difficulty=risk/Mathf.Max(1,length);
            }
            if(Mathf.Abs(chosen)>8&&clear>straight+.5f)Avoided++;
            laneAngle=chosen;
            laneHeading=Quaternion.AngleAxis(chosen,Vector3.up)*forward;
            // Limit speed by stopping distance, lateral acceleration and slope.
            laneClear=clear;
            if(straight<arc*.55f&&clear>straight)
                laneClear=Mathf.Min(clear,straight+Mathf.Clamp(1.9f-speed*.4f,0,1.9f));
            float safe=Mathf.Sqrt(2*2.6f*Mathf.Max(0,laneClear-1.35f));
            if(straight<horizon*.65f)safe=Mathf.Min(safe,Mathf.Max(2.2f,straight*.85f));
            float corner=Mathf.Sqrt(4.2f*arc/Mathf.Max(.05f,Mathf.Abs(chosen)*Mathf.Deg2Rad));
            laneLimit=Mathf.Min(Mathf.Min(safe,corner),Mathf.Max(2.5f,(fighting?6.3f:8.8f)-difficulty*5));
        }

        // Predict crossing traffic over the next second. The trailing rider
        // yields, while head-on approaches still brake on both sides.
        float TrafficLimit(ValleyBicycle bike,Vector3 forward,float limit){
            foreach(var mate in guide.rivals){
                if(!mate||mate==this||mate.Fallen)continue;
                var gap=mate.Position-bike.transform.position;
                if(Mathf.Abs(gap.y)>1.65f||gap.sqrMagnitude>14*14)continue;
                gap.y=0;
                float ahead=Vector3.Dot(gap,forward);
                if(ahead<=.2f)continue;
                var velocity=mate.armor?mate.armor.transform.forward*mate.armor.Speed:mate.patrolBike?mate.patrolBike.Body.linearVelocity:mate.patrolVelocity;
                var closing=bike.Body.linearVelocity-velocity;closing.y=0;
                float seconds=Vector3.Dot(gap,closing)/Mathf.Max(.01f,closing.sqrMagnitude);
                if(seconds<=0||seconds>1.65f)continue;
                float width=mate.armor?2.4f:mate.patrolBike?1.65f:1.2f;
                if((gap-closing*seconds).sqrMagnitude>=width*width)continue;
                float safe=Mathf.Max(0,Vector3.Dot(velocity,forward))+.55f*Mathf.Max(0,ahead-width);
                limit=Mathf.Min(limit,safe);
            }
            return limit;
        }

        internal bool DeepCycle(Vector3 position)=>guide&&guide.world.Map.RiverAbove(position+Vector3.up*.65f);
        Vector3 routeOrigin,routeEnd,routeBend;
        bool stormRoute;
        float routeDue;
        Vector3 RouteBend(Vector3 at,Vector3 target){
            // Cache only the distant bridge decision. Near obstacles and
            // traffic remain live. Avoid a stale endpoint for direct routes.
            if(Time.time>=routeDue||stormRoute!=ValleyWeather.Storm||
                (routeOrigin-at).sqrMagnitude>6.25f||(routeEnd-target).sqrMagnitude>9){
                routeOrigin=at;routeEnd=target;stormRoute=ValleyWeather.Storm;
                routeBend=guide.Facilities.RoadGoal(at,target);
                routeDue=Time.time+(stormRoute?.2f:.45f);
            }
            return routeBend==routeEnd?target:routeBend;
        }
        void RideLane(float dt,ValleyBicycle bike,Vector3 forward,Vector3 delta,bool fighting){
            float speed=Mathf.Max(0,bike.Speed);
            var at=bike.transform.position;
            if((laneAge-=dt)<=0){
                laneAge=Mathf.Lerp(.19f,.078f,Mathf.Clamp01(speed/8))*(laneClear<4?.75f:1);
                if(!fullRatePlanning&&laneClear>5)laneAge+=.065f+.009f*(squadSlot%5);
                if(CycleGround(at,out var floor))
                    ScanLanes(floor.point,forward,Vector3.ProjectOnPlane(RouteBend(at,at+delta)-at,Vector3.up),speed,fighting);
                else{laneClear=laneLimit=0;laneHeading=forward;}
            }else laneClear-=speed*dt;
            float turn=Vector3.SignedAngle(forward,laneHeading,Vector3.up);
            // Match the steering lock used by ValleyBicycle and the sampled arc.
            float steerLock=Mathf.Lerp(35,15,Mathf.InverseLerp(2.4f,8,speed));
            float wheelAngle=Mathf.Atan(.87f*turn*Mathf.Deg2Rad/Mathf.Clamp(2.7f+speed*.48f,3,7))*Mathf.Rad2Deg;
            float steer=Mathf.Clamp(wheelAngle*1.28f/steerLock,-1,1);
            if(speed<.25f&&laneLimit<.3f&&blockedRide>.32f&&Time.time>=backCooldown){
                backUntil=Time.time+1.7f;backCooldown=Time.time+5;
                backTurn=Mathf.Abs(steer)>.15f?-steer:(squadSlot%2==0?.7f:-.7f);
            }
            if(Time.time<backUntil){
                if(CycleGround(at,out var rear)&&LaneDistance(rear.point,-forward,0,1,1.45f,out _)>=1.4f){
                    // Holding the soft brake below walking pace starts reverse stepping.
                    bike.Input(0,backTurn,true,false,false,false);
                    return;
                }
                backUntil=0;
                bike.Input(0,0,false,true,false,false);return;
            }
            float limit=Mathf.Min(laneLimit,Mathf.Max(1.6f,(delta.magnitude-5)*.72f));
            limit=TrafficLimit(bike,forward,limit);
            bool emergency=ValleyWeather.Storm&&laneClear<1.8f+speed*.26f+speed*speed/8||speed>limit+3.5f||laneClear<1.04f+speed*.14f+speed*speed/10||bike.transform.up.y<.79f;
            bool slow=speed>limit+.35f;
            bike.Input(!emergency&&speed<limit?1:0,steer,slow,emergency,
                remaining>0&&refillPhase<=0&&PatrolSiren(dt,bike),false,limit>7&&speed<5);
        }
        float reportIn,searchAge,towAge;
        internal ValleyBicycle tow;
        Vector3 bank;
        bool WetRoad(Vector3 at){
            if(!Physics.Raycast(at+Vector3.up*2,Vector3.down,out var hit,7,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))return true;
            return guide.world.Map.RiverAbove(hit.point+Vector3.up*.13f)||hit.normal.y<.68f;
        }

        internal bool FindBank(Vector3 at,out Vector3 goal){
            goal=at;
            for(int radius=2;radius<=50;radius+=2)
                for(int k=0;k<24;k++){
                    var dir=Quaternion.Euler(0,15*k,0)*Vector3.forward;
                    var p=at+dir*radius;
                    if(!Physics.Raycast(p+Vector3.up*9,Vector3.down,out var hit,16,Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)||hit.normal.y<.82f||!ValleyPlayer.StableFooting(hit.point)||
                        guide.world.Map.RiverAbove(hit.point)||WetRoad(hit.point-dir*1.1f)||
                        !guide.world.Map.Walkable(hit.point)||Physics.CheckCapsule(hit.point+Vector3.up*.45f,
                        hit.point+Vector3.up*1.65f,.36f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    // Leave room for both wheels and the rider behind the landing point.
                    var rear=hit.point-dir*1.7f;
                    rear.y=guide.world.Map.WaterLevel(rear)-.1f;
                    if(guide.world.Map.RiverAbove(rear)||hit.point.y<guide.world.Map.WaterLevel(hit.point)+.15f||
                        hit.normal.y<.94f||WetRoad(hit.point+Vector3.Cross(dir,Vector3.up)*.7f))continue;
                    goal=hit.point;return true;
                }
            return false;
        }

        void DropTow(){
            if(!tow)return;
            tow.Claim=null;
            if(tow.Body)tow.Body.isKinematic=false;
            tow=null;
        }
        // Project tire arcs and side contacts at the proposed rotation, before moving the kinematic body.
        static readonly RaycastHit[] bankHits=new RaycastHit[32];
        static bool BankFloor(Vector3 at,out float y){
            y=float.NegativeInfinity;
            int count=Physics.RaycastNonAlloc(at+Vector3.up*2,Vector3.down,bankHits,9,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                var hit=bankHits[i];
                if(hit.normal.y<.25f||hit.point.y<=y||hit.collider.GetComponentInParent<ValleyBicycle>()||
                    hit.collider.GetComponentInParent<ValleyCharacterDemo>()||hit.collider.GetComponentInParent<ValleyPlayer>())continue;
                y=hit.point.y;
            }
            return !float.IsNegativeInfinity(y);
        }
        internal static float TowFloor(ValleyBicycle bike,Vector3 at,Quaternion rotation){
            float floor=float.NegativeInfinity;
            void Support(Vector3 local,float radius){
                var offset=rotation*local;
                var sample=at+offset;sample.y=at.y;
                if(BankFloor(sample,out float y))floor=Mathf.Max(floor,y+radius+.025f-offset.y);
            }
            for(int i=0;i<2;i++){
                var hub=bike.LiftHub(i);
                for(int k=-2;k<=2;k++){
                    float angle=k*.49f;
                    Support(hub+new Vector3(0,-.25f*Mathf.Cos(angle),.25f*Mathf.Sin(angle)),.024f);
                }
                float side=i==0?-1:1;
                Support(new Vector3(.29f*side,.98f,-.32f),.065f);
                Support(bike.LiftHub(i+2),bike.wheels[i+2].radius);
                Support(new Vector3(.17f*side,.32f,0),.17f);
            }
            Support(new Vector3(0,.13f,0),.08f);
            return floor;
        }
        internal bool RecoverCycle(float dt,Vector3 at){
            if(!tow){
                var lost=patrolBike;
                if(!lost&&intent&&intent.Claim==this&&!intent.Occupied&&
                   Vector3.Distance(at,intent.Body.position)<1.45f)lost=intent;
                if(!lost)return false;
                bool wet=guide.world.Map.RiverAbove(lost.Body.position+Vector3.up*.58f);
                if(wet&&ValleyWeather.Storm){ReleaseBike();return false;}
                if(!wet&&(lost.Body.rotation*Vector3.up).y>=.76f)return false;
                bank=at;
                if(wet&&!FindBank(at,out bank))return false;
                ReleaseBike();
                tow=lost;tow.Claim=this;tow.Body.isKinematic=true;towAge=0;
                if(matchProp)matchProp.gameObject.SetActive(false);
                if(patrolCase)patrolCase.HideImmediately();
            }
            State=MatchState.Search;
            patrolVelocity=Vector3.zero;
            var delta=Vector3.ProjectOnPlane(bank-at,Vector3.up);
            towAge+=dt;
            var face=delta.sqrMagnitude>.001f?Quaternion.LookRotation(delta):body.rotation;
            var goal=face*Quaternion.Euler(0,180,0);
            var dock=at+body.right*.51f-body.forward*.25f;
            float support=delta.magnitude<.16f?TowFloor(tow,dock,goal):float.NegativeInfinity;
            dock.y=support;
            if((delta.magnitude<.16f&&Quaternion.Angle(tow.Body.rotation,goal)<2&&
                Vector3.Distance(tow.Body.position,dock)<.075f)||towAge>60){
                var cycle=tow;
                bool ride=ChooseRide(cycle,at);
                if(towAge<=60){cycle.Body.rotation=goal;cycle.Body.position=dock;}
                DropTow();
                if(ride){
                    BeginRide(cycle);
                    cycle.HoldForBoarding();
                }else BeginRegrip();
                return true;
            }
            var next=at+delta.normalized*Mathf.Min(dt*1.32f,delta.magnitude);
            if(BankFloor(next,out float ground))
                next.y=Mathf.MoveTowards(at.y,Mathf.Max(ground,guide.world.Map.WaterLevel(next)-1.02f),dt*2.3f);
            body.SetPositionAndRotation(next,Quaternion.RotateTowards(body.rotation,face,dt*210));
            gait=Mathf.Repeat(gait+dt*19,25);
            var dragged=next+body.right*.51f-body.forward*.25f;
            var rotation=Quaternion.RotateTowards(tow.Body.rotation,goal,dt*220);
            dragged.y=next.y+.04f;
            var pos=Vector3.MoveTowards(tow.Body.position,dragged,dt*2.8f);
            var minY=TowFloor(tow,pos,rotation);
            var target=minY;
            if(guide.world.Map.RiverAbove(next))target=Mathf.Max(target,guide.world.Map.WaterLevel(next)-.45f);
            if(!float.IsInfinity(target))pos.y=Mathf.Max(target,Mathf.MoveTowards(tow.Body.position.y,target,dt*3));
            tow.Body.MovePosition(pos);
            tow.Body.MoveRotation(rotation);
            return true;
        }
        internal bool ChooseRide(ValleyBicycle cycle,Vector3 at){
            if(towAge>60||!cycle.CanRide||cycle.NeedsService||Swimming||cycle.transform.up.y<.8f||
               (EnemyFeet-at).sqrMagnitude<=15*15)return false;
            // Allow a turn along the bank if the direct way ahead is obstructed.
            for(int i=-1;i<=1;i++){
                var dir=Quaternion.AngleAxis(i*45,Vector3.up)*body.forward;
                if(!WetRoad(at+dir*2)&&!WetRoad(at+dir*3.5f))return true;
            }
            return false;
        }
        void TowHands(){
            if(matchProp)matchProp.gameObject.SetActive(false);
            var grip=tow.Steered(new Vector3(.245f,.97f,.304f));
            var turn=body.rotation*Quaternion.Euler(-67,0,0);
            ReachMatch(12,grip-turn*palmOffset,body.right-body.up);
            joints[14].rotation=turn;
        }
    }
}
