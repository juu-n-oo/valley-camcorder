using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // A trip is a sequence of physical waypoints, never a change of transform.
        // The existing patrol gait, clearances, ground probe and body integration
        // execute every requested stride, including the two door thresholds.
        enum FloorStep { Street, Walk, Stair, Call, Destination }
        enum CabStep { Approach, Wait, Enter, Board, Ride, Leave, Clear, Retreat }
        struct FloorLeg {
            internal Vector3 pin;
            internal FloorStep kind;
            internal int number,from,to;
            internal bool endFlight;
        }
        sealed class FloorJourney {
            internal readonly List<FloorLeg> legs=new(64);
            internal int at,building,floor,revision;
            internal float lastMove,wait,deadline,nextCall;
            internal Vector3 mark,seat,target;
            internal ValleyLift car;
            internal CabStep cab;
            internal bool Active=>at<legs.Count;
            internal FloorLeg Leg=>legs[at];
            internal bool Street=>Active&&Leg.kind==FloorStep.Street;
            internal bool InDoor=>Active&&Leg.kind==FloorStep.Call&&cab>=CabStep.Enter;
            internal bool Critical=>InDoor||Active&&Leg.kind==FloorStep.Stair;
            internal void Add(Vector3 p,FloorStep kind=FloorStep.Walk){
                legs.Add(new FloorLeg{pin=p,kind=kind});
            }
            internal void AddStairs(int number,int from,int to,int insert=-1){
                int step=to>from?1:-1;
                int index=insert<0?legs.Count:insert;
                for(int f=from;f!=to;f+=step){
                    var path=ValleyTower.Stairs(number,step>0?f:f-1);
                    for(int j=0;j<path.Count;j++){
                        int k=step>0?j:path.Count-1-j;
                        legs.Insert(index++,new FloorLeg{number=number,from=f,to=f+step,
                            kind=FloorStep.Stair,pin=path[k],endFlight=j==path.Count-1});
                    }
                }
            }
            internal void Between(int number,int from,int to,bool useCab,int preference){
                if(from==to)return;
                var elevator=useCab?ValleyLift.Find(number):null;
                if(elevator&&elevator.Usable&&preference!=1){
                    float climb=0;
                    for(int k=Mathf.Min(from,to);k<Mathf.Max(from,to);k++)climb+=MatchLevelSite.LegLength(number,k);
                    float delay=elevator.Estimate(from,to);
                    if(preference==2||elevator.Queue<4&&delay>=0&&delay+2<climb/1.85f){
                        legs.Add(new FloorLeg{kind=FloorStep.Call,number=number,from=from,to=to,pin=elevator.Lobby(from)});
                        if(ValleyTower.TryNode(number,to,"Lobby",out var upper))Add(upper);
                        return;
                    }
                }
                AddStairs(number,from,to);
            }
            internal bool Build(Vector3 start,int nextBuilding,int nextFloor,Vector3 goal,bool useCab,int preference){
                legs.Clear();at=0;cab=CabStep.Approach;
                building=nextBuilding;floor=nextFloor;target=goal;
                mark=start;lastMove=Time.time;
                revision=ValleyQuarter.Site?ValleyQuarter.Site.AccessRevision:0;
                int level=0;
                if(ValleyTower.TryLocate(start,out int current,out int story,out _)){
                    var source=ValleyTower.Find(current);
                    level=story;
                    if(current!=building||story!=floor){
                        if(!ValleyTower.TryNode(current,story,"Lobby",out var hub))return false;
                        Add(hub);
                    }
                    if(current!=building){
                        if(source.first<0)AddStairs(current,source.first,0);
                        else{
                            Between(current,story,source.first,true,preference);
                            if(!ValleyTower.TryNode(current,source.first,"Inside",out var inside)||
                                !ValleyTower.TryNode(current,source.first,"Entrance",out var door))return false;
                            Add(inside);Add(door);
                        }
                        level=0;
                    }
                }
                if(building!=0){
                    var address=ValleyTower.Find(building);
                    if(address==null)return false;
                    if(level==0){
                        level=address.first;
                        if(!ValleyTower.TryNode(building,level,"Entrance",out var gate))return false;
                        Add(gate,FloorStep.Street);
                        if(level<0)AddStairs(building,0,level);
                        else{
                            if(!ValleyTower.TryNode(building,level,"Inside",out var inside)||
                                !ValleyTower.TryNode(building,level,"Lobby",out var hall))return false;
                            Add(inside);Add(hall);
                        }
                    }
                    if(level>0)Between(building,level,floor,useCab,preference);
                    Add(goal,FloorStep.Destination);
                }
                return legs.Count>0;
            }
        }
        FloorJourney floorTrip;
        internal int FloorFlights,FloorCalls,FloorBoards,FloorArrivals,FloorFallbacks,FloorReplans,FloorAborts;
        internal void ResetFloorStats(){
            FloorFlights=FloorCalls=FloorBoards=FloorArrivals=FloorFallbacks=FloorReplans=FloorAborts=0;
        }
        internal bool FloorActive=>floorTrip!=null&&floorTrip.Active;
        internal bool FloorCritical=>FloorActive&&floorTrip.Critical;
        internal bool LocalFloorStep=>FloorActive&&(!floorTrip.Street||(Position-floorTrip.Leg.pin).sqrMagnitude<16);
        internal bool MayClimb=>!armor&&!patrolBike&&!InTransit&&!Swimming;
        internal string FloorPhase=>!FloorActive?"street":floorTrip.Leg.kind==FloorStep.Call?
            floorTrip.cab switch{CabStep.Approach=>"call",CabStep.Wait=>"wait",CabStep.Enter=>"enter",
                CabStep.Board=>"board",CabStep.Ride=>"ride",CabStep.Leave=>"leave",_=>"exit"}:
            floorTrip.Leg.kind==FloorStep.Stair?"stairs":floorTrip.Street?"gate":"hall";

        internal void ResetFloorTrip(){
            if(floorTrip==null)return;
            if(floorTrip.car)floorTrip.car.Release(this);
            floorTrip.car=null;floorTrip.legs.Clear();floorTrip.at=0;
        }
        internal bool PlanFloorTrip(int building,int floor,Vector3 goal,bool useCab,int preference=0){
            if(!MayClimb)return false;
            if(FloorActive){
                if(FloorCritical)return true;
                if(building==floorTrip.building&&floor==floorTrip.floor&&
                    (building==0||(goal-floorTrip.target).sqrMagnitude<.7f))return true;
                ResetFloorTrip();
            }
            if(building==0&&!ValleyTower.TryLocate(Position,out _,out _,out _))return false;
            if(building!=0&&(Position-goal).sqrMagnitude<.38f)return false;
            floorTrip??=new FloorJourney();
            if(!floorTrip.Build(Position,building,floor,goal,useCab,preference)){ResetFloorTrip();return false;}
            roomUntil=0;firstStep=-1;path.Clear();lastPlan=-1;
            return true;
        }
        internal bool FloorWaypoint(out Vector3 p){
            p=FloorActive?floorTrip.Leg.pin:Position;
            return FloorActive&&floorTrip.Street;
        }
        void NextFloorLeg(Vector3 at){
            var t=floorTrip;
            if(t.Leg.endFlight)FloorFlights++;
            if(t.car)t.car.Release(this);
            t.car=null;t.cab=CabStep.Approach;t.at++;
            t.mark=at;t.lastMove=Time.time;
            if(!t.Active){path.Clear();lastPlan=-1;plannedVelocity=Vector3.zero;}
        }
        void UseStairs(Vector3 at){
            var t=floorTrip;var leg=t.Leg;
            t.legs.RemoveAt(t.at);t.AddStairs(leg.number,leg.from,leg.to,t.at);
            if(t.car)t.car.Release(this);
            t.car=null;t.cab=CabStep.Approach;t.mark=at;t.lastMove=Time.time;
            FloorFallbacks++;
        }
        static readonly float[] floorAngles={0,19,-19,36,-36,59,-59,82,-82};
        bool FootTo(Vector3 at,Vector3 pin,float reach,float speed,bool narrow,out Vector3 velocity){
            velocity=Vector3.zero;
            var d=pin-at;float dy=Mathf.Abs(d.y);
            d.y=0;float distance=d.magnitude;
            if(distance<=reach&&dy<.33f)return true;
            if(distance<=.015f)return false;
            var t=floorTrip;
            float waiting=Time.time-t.lastMove;
            int side=(rosterOrder&1)==0?1:-1;
            // Wait briefly for a passing body. Do not cut an untested corner
            // near a handrail or blindly continue through a closed door.
            int end=narrow?(waiting<.45f?1:5):waiting<.35f?3:floorAngles.Length;
            float step=Mathf.Min(distance,narrow?.115f:.24f);
            for(int i=0;i<end;i++){
                var dir=Quaternion.AngleAxis(side*floorAngles[i],Vector3.up)*(d/distance);
                if(!ClearStep(at,dir,step,out var support)||!Passage(at,dir,step+.015f))continue;
                if(!narrow&&Mathf.Abs(support-at.y)>.285f)continue;
                float braking=Mathf.Sqrt(5f*Mathf.Max(.01f,distance-reach*.55f));
                velocity=dir*Mathf.Min(speed,braking);
                break;
            }
            return false;
        }
        void RideStoreys(Vector3 at,out Vector3 velocity){
            var t=floorTrip;var leg=t.Leg;
            velocity=Vector3.zero;
            if(!t.car)t.car=ValleyLift.Find(leg.number);
            var lift=t.car;
            if(!lift){UseStairs(at);return;}
            if(t.cab<=CabStep.Wait&&!lift.Usable){UseStairs(at);return;}
            bool departing=t.cab is CabStep.Leave or CabStep.Clear;
            int level=departing?leg.to:leg.from;
            var door=lift.Landing(level);var lobby=lift.Lobby(level);
            var outwards=Vector3.ProjectOnPlane(lobby-door,Vector3.up).normalized;
            var aside=Vector3.Cross(Vector3.up,outwards);
            var waiting=lobby+aside*.59f+outwards*((rosterOrder%3)*.19f);
            switch(t.cab){
                case CabStep.Approach:
                    if(!FootTo(at,waiting,.23f,1.72f,false,out velocity))break;
                    if((at-lobby).sqrMagnitude>1.25f)break;
                    if(!lift.Call(leg.from,leg.to>leg.from?1:-1)){UseStairs(at);break;}
                    FloorCalls++;
                    t.cab=CabStep.Wait;t.wait=Time.time;
                    t.deadline=Time.time+Mathf.Clamp(lift.Estimate(leg.from,leg.to)+7,9,38);
                    t.nextCall=Time.time+3;
                    break;
                case CabStep.Wait:
                    if(Time.time>t.deadline||Time.time-t.wait>4&&lift.Queue>=4){UseStairs(at);break;}
                    if(lift.IsOpen(leg.from)){
                        // Keep a lane free for a passenger leaving the car.
                        if(lift.Reserve(this,leg.from,leg.to,out t.seat)){
                            t.cab=CabStep.Enter;t.lastMove=Time.time;t.wait=Time.time;lift.HoldOpen();
                        }else if(Time.time-t.wait>4)UseStairs(at);
                    }else if(Time.time>=t.nextCall&&(at-lobby).sqrMagnitude<1.25f){
                        lift.Call(leg.from,leg.to>leg.from?1:-1);t.nextCall=Time.time+3;
                    }
                    break;
                case CabStep.Enter:
                case CabStep.Board:
                    if(!lift.IsOpen(leg.from)){
                        if(!lift.Contains(at)){UseStairs(at);break;}
                        if(lift.Select(leg.to))FloorBoards++;
                        t.cab=CabStep.Ride;t.nextCall=Time.time+2;break;
                    }
                    lift.HoldOpen();
                    if(!lift.Contains(at)&&!lift.Reserve(this,leg.from,leg.to,out t.seat)||
                        Time.time-t.wait>6&&Vector3.Dot(door-at,outwards)<.64f){
                        t.cab=CabStep.Retreat;break;
                    }
                    if(t.cab==CabStep.Enter){
                        if(FootTo(at,door-outwards*.17f,.15f,1.15f,true,out velocity))t.cab=CabStep.Board;
                        break;
                    }
                    if(!FootTo(at,t.seat,.2f,1.1f,true,out velocity)&&Time.time-t.wait<5)break;
                    // Clear the safety beam before selecting a floor. If
                    // another passenger occupies the seat, leave room to exit.
                    if(!lift.Contains(at)||Vector3.Dot(door-at,outwards)<.64f)break;
                    if(!lift.Select(leg.to)){t.cab=CabStep.Retreat;break;}
                    t.cab=CabStep.Ride;t.nextCall=Time.time+2;
                    FloorBoards++;
                    break;
                case CabStep.Retreat:
                    if(!lift.IsOpen(leg.from)){
                        if(lift.Contains(at)){lift.Select(leg.to);t.cab=CabStep.Ride;}
                        else UseStairs(at);
                        break;
                    }
                    lift.HoldOpen();
                    if(FootTo(at,lobby,.23f,1.23f,true,out velocity)&&!lift.Contains(at))UseStairs(at);
                    break;
                case CabStep.Ride:
                    // The cabin controller carries this body. Only the normal
                    // physical stride is requested, and only after doors open.
                    if(lift.IsOpen(leg.to)){
                        t.cab=CabStep.Leave;t.lastMove=Time.time;lift.HoldOpen();
                    }else if(!lift.Moving&&Time.time>=t.nextCall&&lift.Contains(at)){
                        lift.Select(leg.to);t.nextCall=Time.time+2;
                    }
                    break;
                case CabStep.Leave:
                case CabStep.Clear:
                    if(!lift.IsOpen(leg.to)&&lift.Contains(at)){t.cab=CabStep.Ride;break;}
                    lift.HoldOpen();
                    if(t.cab==CabStep.Leave){
                        if(FootTo(at,door+outwards*.34f,.14f,1.26f,true,out velocity))t.cab=CabStep.Clear;
                    }else if(!lift.Contains(at)&&(Vector3.Dot(at-door,outwards)>.74f||
                        FootTo(at,lobby-aside*.39f,.22f,1.42f,false,out velocity))){
                        FloorArrivals++;NextFloorLeg(at);
                    }
                    break;
            }
        }
        bool StepFloor(Vector3 at,bool visible,out Vector3 velocity){
            velocity=Vector3.zero;
            if(!FloorActive||!MayClimb||!guide||!guide.Teams||!guide.StrategicView.MatchLive)return false;
            var t=floorTrip;var leg=t.Leg;
            if(t.Street&&(at-leg.pin).sqrMagnitude>=16||visible&&!t.Critical)return false;
            var site=ValleyQuarter.Site;
            if(site&&t.revision!=site.AccessRevision){
                t.revision=site.AccessRevision;t.lastMove=Time.time;t.mark=at;
                path.Clear();lastPlan=-1;FloorReplans++;
            }
            if((at-t.mark).sqrMagnitude>.04f){t.mark=at;t.lastMove=Time.time;}
            if(leg.kind==FloorStep.Call){
                if(t.cab==CabStep.Approach&&Time.time-t.lastMove>6){UseStairs(at);return true;}
                RideStoreys(at,out velocity);return true;
            }
            if(Time.time-t.lastMove>9){
                FloorAborts++;
                ResetFloorTrip();path.Clear();lastPlan=-1;
                guide.StrategicView.BlockedFloor(this);
                return false;
            }
            bool steps=leg.kind==FloorStep.Stair;
            float reach=steps?.14f:leg.kind==FloorStep.Street?.25f:.24f;
            if(FootTo(at,leg.pin,reach,steps?1.85f:2.25f,steps,out velocity))NextFloorLeg(at);
            return true;
        }
    }
    public sealed partial class ValleyStrategicView
    {
        // Street cost fields use metres. Convert estimated vertical travel
        // time to an equivalent march at 4 m/s for order selection only.
        static float InteriorCost(MatchLevelSite site,int floor,bool fromStreet){
            float approach=fromStreet?Vector3.Distance(site.entrance,site.inside)+Vector3.Distance(site.inside,site.landing):0;
            if(site.floor<0)return Vector3.Distance(site.lobby,site.centre)+(fromStreet?site.stairLength*4/1.85f:0);
            float stairs=site.stairLength;
            if(!fromStreet){
                stairs=0;
                for(int f=Mathf.Min(floor,site.floor);f<Mathf.Max(floor,site.floor);f++)
                    stairs+=MatchLevelSite.LegLength(site.building,f);
            }
            float seconds=stairs/1.85f;
            var lift=site.lift&&floor!=site.floor?ValleyLift.Find(site.building):null;
            if(lift&&lift.Usable&&lift.Queue<4){
                float eta=lift.Estimate(floor,site.floor);
                if(eta>=0)seconds=Mathf.Min(seconds,eta+2);
            }
            return approach+seconds*4+Vector3.Distance(site.lobby,site.centre);
        }
        float LeaveBuilding(ref Vector3 from){
            if(!haveLevels||!ValleyTower.TryLocate(from,out int house,out int floor,out _))return 0;
            var a=ValleyTower.Find(house);
            var hub=a.Node(a.hall,floor);var door=a.Node(a.gate,a.first);
            float approach=Vector3.Distance(from,hub);
            from=door;
            if(a.first<0)return approach+MatchLevelSite.LegLength(house,a.first)*4/1.85f;
            float time=MatchLevelSite.LegLength(house,a.first)*(floor-a.first)/1.85f;
            var car=floor>a.first?ValleyLift.Find(house):null;
            if(car&&car.Usable&&car.Queue<4)time=Mathf.Min(time,car.Estimate(floor,a.first)+2);
            var step=a.Node(a.inside,a.first);
            return approach+time*4+Vector3.Distance(a.Node(a.hall,a.first),step)+Vector3.Distance(step,door);
        }
        float LevelCost(Vector3 from,BattlePost target){
            var p=target.level;
            float direct=Vector3.Distance(from,p.centre);
            if(ValleyTower.TryLocate(from,out int house,out int floor,out _)&&house==p.building){
                if(floor==p.floor)return direct;
                if(ValleyTower.TryNode(house,floor,"Lobby",out var lobby))
                    return Mathf.Max(direct,Vector3.Distance(from,lobby)+InteriorCost(p,floor,false));
            }
            float exit=LeaveBuilding(ref from);
            float street=Vector3.Distance(from,p.entrance);
            if(streets!=null)street=streets.Cost(layout.Pixel(from),layout.Pixel(p.entrance),false,street);
            return Mathf.Max(direct,exit+street+InteriorCost(p,p.floor<0?-1:1,true));
        }
        Vector3 HoldStorey(BattlePost p,BattleMember m,Vector3 at){
            if(EligiblePost(p,at))return at;
            // Stagger along the actual corridor, leaving its doorway clear.
            var a=ValleyTower.Find(p.level.building);
            int place=FormationWave(m.index)%5;
            if(a==null||place==0)return p.point;
            int side=(place&1)==0?1:-1;
            float width=.81f*((place+1)/2);
            for(int i=0;i<2;i++){
                var seed=p.point+a.turn*Vector3.right*(width*side);
                if(p.Contains(seed)&&EligiblePost(p,seed)&&
                    !Physics.CheckCapsule(seed+Vector3.up*.4f,seed+Vector3.up*1.41f,.265f,
                        player.interactionMask,QueryTriggerInteraction.Ignore))return seed;
                side=-side;
            }
            return p.point;
        }
        bool FloorOrder(ValleyCharacterDemo unit,BattleMember m,ref Vector3 goal,ref float range,out bool street){
            street=false;
            if(!haveLevels||!unit.MayClimb)return false;
            int house=0,floor=0;bool useCab=true;
            int task=Rules.Posts?m.task:m.searchSite;
            if((uint)task<(uint)objectives.Count&&objectives[task].InBuilding&&
                (objectives[task].point-goal).sqrMagnitude<1){
                var site=objectives[task].level;
                house=site.building;floor=site.floor;useCab=site.lift;
            }else if(ValleyTower.TryLocate(goal,out int area,out int level,out string room)&&
                room is not ("Lift" or "Stairs")&&BuildingOpen(area)){
                house=area;floor=level;
            }
            if(!unit.PlanFloorTrip(house,floor,goal,useCab))return false;
            street=unit.FloorWaypoint(out goal);range=.3f;
            unit.StayOutside();
            return true;
        }
        internal void BlockedFloor(ValleyCharacterDemo unit){
            var m=Member(unit);if(m==null)return;
            m.bypassSite=Rules.Posts?m.task:m.searchSite;
            m.bypassUntil=roundTime+25;m.diversions++;m.nextOrder=0;
            if(!Rules.Posts)m.searchUntil=roundTime;
        }
    }
}
