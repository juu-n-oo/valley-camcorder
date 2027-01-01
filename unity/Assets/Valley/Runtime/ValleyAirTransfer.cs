using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal sealed partial class AirRider
        {
            internal Vector3 freePoint,launchRail,freeVelocity;
            internal Vector3 launchAt,velocityAtEdge,edgeNormal;
            Vector3 originLocal,gripLocal,carriedOrigin;
            internal int house,level;
            internal Collider window;
            internal string crossing;
            internal int attempts,boardings,disembarks;
            internal float resultTo;
            readonly RaycastHit[] probes=new RaycastHit[32];
            readonly Collider[] overlaps=new Collider[32];
            Airship source;
            float duration,relativeTime;
            bool guided,detached;
            bool steppedOff;
            internal float HandPlant=>mode==Move.Vault?Mathf.InverseLerp(.178f,.093f,relativeTime):0;
            const float radius=.145f;
            const float GuardHeight=.865f;
            bool Own(Collider c){
                if(!c)return false;
                if(index==0)return c.transform.IsChildOf(field.player.transform);
                var actor=field.Actor(index);
                return actor&&(c.transform.IsChildOf(actor.transform)||c.transform.IsChildOf(actor.Figure));
            }
            bool Supported(Vector3 target,Airship boat,out Vector3 foot){
                foot=target;
                int n=Physics.RaycastNonAlloc(target+Vector3.up*.22f,Vector3.down,probes,.45f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                float best=1;bool ok=false;
                for(int i=0;i<n;i++){
                    var h=probes[i];
                    if(h.normal.y<.75f||h.distance>=best||Own(h.collider))continue;
                    if(boat!=null? !ValleyAirSurface.Find(h.collider,out var part)||part.ship!=boat:
                        h.collider.GetComponentInParent<ValleyCharacterDemo>()||h.collider is CharacterController)continue;
                    ok=true;best=h.distance;foot=h.point;
                }
                if(!ok)return false;
                n=Physics.OverlapCapsuleNonAlloc(foot+Vector3.up*.21f,foot+Vector3.up*.915f,.166f,
                    overlaps,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)if(!Own(overlaps[i]))return false;
                return n<overlaps.Length;
            }
            bool ClearSpan(Vector3 start,Vector3 end,out RaycastHit hit,float high=.64f){
                hit=default;
                float span=(end-start).magnitude;
                if(span<.00001f)return true;
                int n=Physics.CapsuleCastNonAlloc(start+Vector3.up*.18f,start+Vector3.up*(high-radius),
                    radius,end-start,probes,span,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                float best=float.PositiveInfinity;
                for(int i=0;i<n;i++){
                    var h=probes[i];
                    if(!h.collider||Own(h.collider)||h.distance>=best)continue;
                    if(h.normal.y>.67f&&h.point.y<Mathf.Min(end.y,start.y)+.051f)continue;
                    hit=h;best=h.distance;
                }
                return hit.collider==null&&n<probes.Length;
            }
            // First rise with hands on the rail. Keep the feet tucked during
            // the gap and extend after clearing the destination's guard.
            Vector3 Path(float t,Vector3 endpoint,Vector3 origin){
                float apex=Mathf.Max(origin.y,endpoint.y)+1.164f;
                float along=Smooth(t,.13f,.87f);
                var p=Vector3.Lerp(origin,endpoint,along);
                p.y=t<.245f?Mathf.Lerp(origin.y,apex,Smooth(t,0,.245f)):
                    t>.755f?Mathf.Lerp(apex,endpoint.y,Smooth(t,.755f,1)):
                    apex+.245f*Mathf.Sin((t-.245f)/.51f*Mathf.PI);
                return p;
            }
            bool CheckArc(Vector3 endpoint){
                Vector3 previous=launchAt;
                for(int i=1;i<=24;i++){
                    var p=Path(i/24f,endpoint,launchAt);
                    if(!ClearSpan(previous,p,out var h)){
                        if(h.collider&&field.player.Facilities.ShotSurface(h,h.collider.GetComponentInParent<ValleyFixture>())=="glass")
                            window=h.collider;
                        crossing=window?"BREAK WINDOW":"OBSTRUCTED";
                        if(index==0&&!ship.LocalPilot&&BattleRules.Has("--air-review"))
                            Debug.Log($"AIR OBSTACLE {h.collider?.name} point={h.point:F2} stage={i}/24 local={ship.Local(h.point):F2}");
                        return false;
                    }
                    previous=p;
                }
                return true;
            }
            internal static bool BetweenRopes(float z){
                z=Mathf.Abs(z);
                return z>=1.77f&&z<=4.02f||z>=5.07f&&z<=6.35f;
            }
            bool ToDeck(float side){
                foreach(var other in field.ships){
                    if(other==ship||other.gone)continue;
                    var relative=other.Local(launchRail);
                    float edge=Mathf.Sign(relative.x);
                    if(Mathf.Abs(relative.z)>7.3f||Mathf.Abs(relative.x)>Width(relative.z)+5.96f||
                        Vector3.Dot(other.Starboard*edge,edgeNormal)>-.77f)continue;
                    // Express both rails in the same local frame. The rail
                    // is above the sole, even with perfectly level decks.
                    float mismatch=Mathf.Abs(relative.y-GuardHeight);
                    if(mismatch>3.1f)continue;
                    if(mismatch>.67f||Mathf.Abs(Vector3.Dot(ship.Bow,other.Bow))<.93f){
                        crossing="ALIGN DECKS";return false;
                    }
                    if(!BetweenRopes(relative.z)){crossing="CLEAR FAN AND ROPES";return false;}
                    if(!other.DeckSpace(index)){crossing=other.Platform?"DECK FULL":"DECK CLOSED";return false;}
                    var pad=new Vector3((Width(relative.z)-.72f)*edge,0,relative.z);
                    var p=other.Point(pad);
                    var approach=other.SurfaceSpeed(pad)-velocityAtEdge;
                    if(approach.magnitude>1.82f||!other.Ready(pad,index,.57f)||!Supported(p,other,out var foot)){
                        crossing="DECK NOT CLEAR";return false;
                    }
                    if(!CheckArc(foot))return false;
                    seeking=other;landing=other.Local(foot);
                    crossing="BOARD "+other.Code;return true;
                }
                return false;
            }
            bool ToGallery(float side){
                if(!ValleyBlock.Active)return false;
                foreach(var a in ValleyTower.All){
                    if(a.layout!="gallery")continue;
                    var o=a.turn*Vector3.forward;
                    if(Vector3.Dot(o,edgeNormal)>-.94f)continue;
                    var p=a.inv*(launchRail-a.zero);
                    float gap=p.z-a.depth*.5f;
                    if(gap<.05f||gap>4.61f||Mathf.Abs(p.x)<3.67f||Mathf.Abs(p.x)>a.width*.5f-.34f)continue;
                    int f=a.first+Mathf.RoundToInt((p.y-GuardHeight)/a.rise);
                    if(f<2||f>a.top||Mathf.Abs(p.y-GuardHeight-(f-a.first)*a.rise)>.52f||velocityAtEdge.magnitude>1.42f){
                        crossing="ALIGN WITH FLOOR";return false;
                    }
                    float inner=a.depth*.5f-.65f;
                    Vector3 pad=a.World(new Vector3(p.x,0,inner),f);
                    if(Mathf.Abs(Mathf.Abs(p.x)-ValleyGallery.Span)<.78f)pad.y+=ValleyGallery.Height;
                    if(!Supported(pad,null,out var foot)||!a.Room(foot,out int actual,out string room)||actual!=f||room!="Gallery"){
                        crossing="LANDING BLOCKED";return false;
                    }
                    if(!CheckArc(foot))return false;
                    house=a.number;level=f;landing=foot;
                    crossing=$"{house}  /  {level}F";return true;
                }
                return false;
            }
            internal bool ScanRail(float side){
                house=level=0;seeking=null;crossing=null;window=null;
                if(!BetweenRopes(local.z)){crossing="CLEAR FAN AND ROPES";return false;}
                launchAt=World;
                launchRail=ship.Point(new Vector3(side*Railing(local.z),GuardHeight,local.z));
                edgeNormal=ship.Starboard*side;
                velocityAtEdge=ship.SurfaceSpeed(local);
                return ToDeck(side)||crossing==null&&ToGallery(side);
            }
            internal bool AttemptVault(float side,bool cautious){
                if(!Free||!Aboard||!Grounded)return false;
                attempts++;resultTo=since+1.7f;
                guided=ScanRail(side);
                if(!guided){
                    if(crossing!=null)return false;
                    landing=launchAt+edgeNormal*2.66f;
                    if(!CheckArc(landing))return false;
                    if(cautious&&(velocityAtEdge.y< -10.6f||Vector3.ProjectOnPlane(velocityAtEdge,Vector3.up).sqrMagnitude>8))return false;
                    if(cautious&&(!Physics.Raycast(landing+Vector3.up*.52f,Vector3.down,out var hit,7.18f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.67f||
                        ValleyAirSurface.Find(hit.collider,out _)||!field.layout.Contains(hit.point)||!Supported(hit.point,null,out _)))return false;
                    crossing="DISEMBARK";
                }
                duration=guided?Mathf.Clamp(.64f+Vector3.Distance(launchAt,seeking!=null?seeking.Point(landing):landing)*.085f,.8f,1.29f):.94f;
                source=ship;detached=false;mode=Move.Vault;since=brace=0;relativeTime=0;
                originLocal=local;gripLocal=source.Local(launchRail);
                freePoint=carriedOrigin=launchAt;freeVelocity=velocityAtEdge;
                ship.LocalCue("seat");
                if(BattleRules.Developer)Debug.Log($"AIR VAULT k={index} from={source.Code} rail={launchRail:F2} to={crossing} speed={velocityAtEdge:F2}");
                return true;
            }
            void Detach(){
                if(detached)return;
                detached=true;
                if(Assigned)ship.pilot=-1;
                heading=Course;station=-1;ship=null;disembarks++;
            }
            internal void FallFree(Vector3 impulse,bool fromRail=false){
                steppedOff=fromRail&&source!=null&&source.Platform&&Mathf.Abs(velocityAtEdge.y)<1.5f;
                freePoint=World;
                Detach();
                if(!steppedOff)source=null;
                seeking=null;mode=Move.Drift;breach=since=brace=0;
                freeVelocity=impulse;
            }
            void BackOn(Airship deck,Vector3 point){
                if(source!=null&&source!=deck)source.Released(index,true,0,0);
                steppedOff=false;ship=deck;seeking=source=null;
                mode=Move.Deck;station=-1;boardings++;
                local=deck.Local(point);local.y=0;
                heading=Mathf.DeltaAngle(deck.Yaw,heading);
                height=breach=since=vertical=0;travel=default;
                if(index==0)field.player.CombatBoundary.Reset();else field.Actor(index).HQWarning.Reset();
                if(BattleRules.Developer)Debug.Log($"AIR BOARDED k={index} to={deck.Code} at={point:F2} crew={deck.Occupants}");
            }
            void Land(Vector3 feet,float impact,bool assisted){
                freePoint=feet;breach=0;
                // The gondola and its lower turret require five metres
                // of clearance even at idle. Give a controlled step from
                // the 6.12 m transport height a landing roll. No grace on
                // a missed transfer, high drop or falling wreck.
                bool low=steppedOff&&launchAt.y-feet.y<=6.61f&&impact<=13.91f;
                assisted|=low;
                if(source!=null&&!source.gone)source.Released(index,assisted||impact<12,house,level);
                var actor=field.Actor(index);
                if(index==0){
                    field.player.transform.position=feet;
                    field.player.TouchDown(impact,assisted);
                }else if(actor)actor.AirLanding(feet,impact,assisted,house,level);
                if(BattleRules.Developer)Debug.Log($"AIR LANDED k={index} at={feet:F2} floor={house}/{level} fall={impact:F2} assisted={assisted}");
                field.members[index].nextOrder=0;
                field.LeaveAir(index);
            }
            bool TouchSurface(RaycastHit h){
                return ValleyAirRim.FlightObstacle(h.collider)&&!Own(h.collider)&&
                    !h.collider.GetComponentInParent<ValleyCharacterDemo>()&&h.collider is not CharacterController;
            }
            void FreeStep(float dt){
                freeVelocity.y=Mathf.Max(-49,freeVelocity.y-10.98f*dt);
                Vector3 step=freeVelocity*dt;
                float span=step.magnitude;
                if(span<.00001f)return;
                int n=Physics.SphereCastNonAlloc(freePoint+Vector3.up*.173f,radius,step,probes,span+.038f,
                    Physics.AllLayers,QueryTriggerInteraction.Ignore);
                float nearest=float.PositiveInfinity;
                RaycastHit hit=default;
                for(int i=0;i<n;i++){
                    var h=probes[i];
                    if(h.distance>=nearest||!TouchSurface(h))continue;
                    // PhysX reports (0,0,0) for overlaps at the start of
                    // a sweep. Never place a falling soldier at that point.
                    if(h.distance<=.00001f&&(h.point-freePoint).sqrMagnitude>.36f)continue;
                    hit=h;nearest=h.distance;
                }
                // A foot may already graze a thin roof or a slope on
                // the first falling frame. Confirm the landing vertically
                // when the moving volume failed to find a closer face.
                if(!hit.collider&&step.y<0){
                    var toe=freePoint+new Vector3(step.x,.255f,step.z);
                    n=Physics.RaycastNonAlloc(toe,Vector3.down,probes,.288f-step.y,
                        Physics.AllLayers,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<n;i++){
                        var h=probes[i];
                        if(h.distance<.071f||h.distance>=nearest||h.normal.y<=.53f||!TouchSurface(h))continue;
                        hit=h;nearest=h.distance;
                    }
                }
                if(hit.collider){
                    if(hit.normal.y>.53f&&freeVelocity.y<=0){
                        if(ValleyAirSurface.Find(hit.collider,out var part)){
                            var p=part.ship.Local(hit.point);
                            if(Mathf.Abs(p.y)<.081f&&Mathf.Abs(p.x)<Width(p.z)-.23f&&
                                part.ship.DeckSpace(index)&&part.ship.Ready(p,index,.42f)){
                                BackOn(part.ship,hit.point);return;
                            }
                        }
                        Land(hit.point,-freeVelocity.y,false);return;
                    }
                    freeVelocity=Vector3.ProjectOnPlane(freeVelocity,hit.normal);
                    freePoint+=hit.normal*.012f;
                    step=freeVelocity*dt;
                }
                freePoint+=step;
                if(freePoint.y< -110&&field.layout.Contains(freePoint))Land(freePoint,49,false);
            }
            internal void Transfer(float dt){
                since+=dt;
                if(mode==Move.Drift){FreeStep(dt);return;}
                if(mode!=Move.Vault)return;
                float t=Mathf.Clamp01(since/duration);
                Vector3 previous=World;
                var end=seeking!=null&&!seeking.gone?seeking.Point(landing):landing;
                breach=Mathf.Sin(Mathf.PI*t);
                // Keep the hands on the moving rail through push-off.
                // After that, carry the launch tangent independently,
                // including angular velocity, even if the ship brakes.
                if(!detached&&Aboard){
                    carriedOrigin=source.Point(originLocal);
                    launchRail=source.Point(gripLocal);
                    edgeNormal=source.Starboard*Mathf.Sign(gripLocal.x);
                    velocityAtEdge=source.SurfaceSpeed(originLocal);
                }else carriedOrigin+=velocityAtEdge*dt;
                if(!guided)end+=carriedOrigin-launchAt;
                var p=Path(t,end,carriedOrigin);
                var v=dt>.00001f?(p-freePoint)/dt:freeVelocity;
                bool missed=seeking!=null&&(seeking.gone||!seeking.Platform||
                    (seeking.SurfaceSpeed(landing)-velocityAtEdge).magnitude>2.37f||
                    (end-carriedOrigin).magnitude>7.68f);
                if(missed||!ClearSpan(previous,p,out _)){
                    FallFree(velocityAtEdge+Vector3.ClampMagnitude(freeVelocity-velocityAtEdge,6));return;
                }
                freeVelocity=v;freePoint=p;relativeTime=t;
                if(!detached&&Vector3.Dot(p-launchRail,edgeNormal)>.06f)Detach();
                if(!detached&&Aboard)local=ship.Local(p);
                if(!guided&&t>=.63f){
                    // Preserve the hull tangent. After a supported push,
                    // descend near the point already checked by the pilot.
                    FallFree(velocityAtEdge+edgeNormal*1.13f-Vector3.up*.62f,true);return;
                }
                if(t<1)return;
                if(!Supported(end,seeking,out var foot)){FallFree(v);return;}
                if(seeking!=null){BackOn(seeking,foot);return;}
                Land(foot,0,true);
            }
        }
    }
}
