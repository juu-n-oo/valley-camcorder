using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // On a vehicle ramp the point under a pedestrian is neither the surface
    // road nor the flat car park. Surveyed slope roads run street to deck.
    // Both layers share a footprint near the lower end: test grade as well.
    internal readonly struct PedestrianRamp {
        internal readonly Vector3 origin,top,along,across;
        internal readonly float length,halfWidth,depth;
        internal readonly int building;
        PedestrianRamp(Vector3 offset,Vector3 a,Vector3 axis,float width,ValleyTower.Address garage){
            origin=offset;top=a;along=axis.normalized;
            across=Vector3.Cross(Vector3.up,along);
            length=axis.magnitude;halfWidth=width*.5f;
            building=garage.number;depth=garage.rise;
        }
        internal Vector3 Sample(float station,float lane){
            var local=top+along*station+across*lane;
            local.y=ValleyTower.StreetHeight(local.x,local.z)-depth*Mathf.Clamp01(station/length);
            return origin+local;
        }
        internal float Station(Vector3 point)=>Vector3.Dot(point-origin-top,along);
        internal float Lane(Vector3 point)=>Vector3.Dot(point-origin-top,across);
        internal static bool Read(ValleyQuarter.Road road,out PedestrianRamp ramp){
            ramp=default;
            if(!ValleyQuarter.Live||road==null||!road.slope||road.width<1.1f||
               road.a?.Length!=2||road.b?.Length!=2)return false;
            var a=new Vector3(road.a[0],0,road.a[1]);
            var axis=new Vector3(road.b[0],0,road.b[1])-a;
            if(axis.sqrMagnitude<3*3)return false;
            foreach(var garage in ValleyTower.All){
                if(garage.first>=0)continue;
                var test=new PedestrianRamp(ValleyQuarter.Site.transform.position,a,axis,road.width,garage);
                if(!garage.Room(test.Sample(test.length,0),out _,out _))continue;
                ramp=test;return true;
            }
            return false;
        }
        internal static bool Locate(Vector3 point,out PedestrianRamp ramp){
            ramp=default;
            if(!ValleyQuarter.Live||ValleyQuarter.Site.Sheet?.roads==null)return false;
            foreach(var road in ValleyQuarter.Site.Sheet.roads){
                if(!Read(road,out var candidate))continue;
                float d=candidate.Station(point),lane=candidate.Lane(point);
                if(d<=.28f||d>=candidate.length-.28f||Mathf.Abs(lane)>candidate.halfWidth+.13f)continue;
                if(Mathf.Abs(point.y-candidate.Sample(d,lane).y)>.38f)continue;
                ramp=candidate;return true;
            }
            return false;
        }
    }

    internal sealed partial class ValleyCharacterDemo
    {
        // A trip is a sequence of physical waypoints, never a change of transform.
        // The existing patrol gait, clearances, ground probe and body integration
        // execute every requested stride, including the two door thresholds.
        enum FloorStep { Street, Walk, Stair, Call, Destination, Ramp, Deck, Transfer, Platform }
        enum CabStep { Approach, Wait, Enter, Board, Ride, Leave, Clear, Retreat }
        struct FloorLeg {
            internal Vector3 pin;
            internal FloorStep kind;
            internal int number,from,to;
            internal bool endFlight,endRamp;
        }
        sealed class FloorJourney {
            internal readonly List<FloorLeg> legs=new(64);
            internal int at,building,floor,revision;
            internal float lastMove,wait,deadline,nextCall,arrivedAt;
            internal int bay,avoidLift;
            internal float checkAhead,keepRight;
            internal Vector3 rightAxis;
            internal bool passCounted;
            internal Vector3 mark,seat,target;
            internal ValleyLift car;
            internal CabStep cab;
            internal bool liftOption;
            internal int preference;
            internal bool Active=>at<legs.Count;
            internal FloorLeg Leg=>legs[at];
            internal bool Street=>Active&&Leg.kind==FloorStep.Street;
            internal bool InDoor=>Active&&Leg.kind==FloorStep.Call&&cab>=CabStep.Enter;
            internal bool Critical=>InDoor||Active&&Leg.kind==FloorStep.Stair;
            internal void Add(Vector3 p,FloorStep kind=FloorStep.Walk){
                legs.Add(new FloorLeg{pin=p,kind=kind});
            }
            internal void AddStairs(int number,int from,int to,int insert=-1,Vector3[] route=null){
                int step=to>from?1:-1;
                int index=insert<0?legs.Count:insert;
                for(int f=from;f!=to;f+=step){
                    var path=route??ValleyTower.Stairs(number,step>0?f:f-1);
                    for(int j=0;j<path.Count;j++){
                        int k=step>0?j:path.Count-1-j;
                        legs.Insert(index++,new FloorLeg{number=number,from=f,to=f+step,
                            kind=FloorStep.Stair,pin=path[k],endFlight=j==path.Count-1});
                    }
                }
            }
            internal void Between(int number,int from,int to,bool useCab,int preference){
                if(from==to)return;
                // A route may have a long approach or even start in a
                // different building. Price the elevator at its own lobby.
                if(useCab&&preference!=1&&(number!=avoidLift||preference==2)&&
                    ValleyTower.TryNode(number,from,"Lobby",out var approach)){
                    legs.Add(new FloorLeg{kind=FloorStep.Transfer,number=number,from=from,to=to,pin=approach});
                }else AddStairs(number,from,to);
            }
            internal void ResolveTransfer(){
                var leg=Leg;
                var elevator=ValleyLift.Find(leg.number);
                if(elevator&&elevator.Usable){
                    float climb=0;
                    for(int k=Mathf.Min(leg.from,leg.to);k<Mathf.Max(leg.from,leg.to);k++)
                        climb+=MatchLevelSite.LegLength(leg.number,k);
                    float eta=elevator.Estimate(leg.from,leg.to);
                    if((preference==2||elevator.Queue<4&&eta>=0&&eta+2<climb/1.85f)&&
                        ValleyTower.TryNode(leg.number,leg.to,"Lobby",out var upper)){
                        leg.kind=FloorStep.Call;leg.pin=elevator.Lobby(leg.from);
                        legs[at]=leg;
                        legs.Insert(at+1,new FloorLeg{kind=FloorStep.Walk,pin=upper});
                        return;
                    }
                }
                legs.RemoveAt(at);
                AddStairs(leg.number,leg.from,leg.to,at);
            }
            void ExitRamp(Vector3 start,PedestrianRamp ramp,bool down){
                float here=ramp.Station(start);
                float limit=down?ramp.length:0;
                float sign=down?1:-1;
                float lane=Mathf.Clamp(ramp.Lane(start),-ramp.halfWidth*.45f,ramp.halfWidth*.45f);
                int n=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(limit-here)/2.8f));
                for(int i=1;i<=n;i++)Add(ramp.Sample(Mathf.Lerp(here,limit,i/(float)n),lane),FloorStep.Ramp);
                // Clear the end of the curb before turning towards the hall.
                legs.Add(new FloorLeg{pin=ramp.Sample(limit+sign*1.24f,lane),kind=FloorStep.Ramp,endRamp=true});
            }
            internal bool Build(Vector3 start,int nextBuilding,int nextFloor,Vector3 goal,bool useCab,int preference,PedestrianRamp ramp){
                liftOption=useCab;this.preference=preference;
                legs.Clear();at=0;cab=CabStep.Approach;
                building=nextBuilding;floor=nextFloor;target=goal;
                mark=start;lastMove=Time.time;arrivedAt=-1;bay=0;
                checkAhead=keepRight=0;
                revision=ValleyQuarter.Site?ValleyQuarter.Site.AccessRevision:0;
                int level=0;
                if(ramp.building!=0){
                    bool down=building==ramp.building&&floor<0;
                    ExitRamp(start,ramp,down);
                    if(down)level=floor;
                }else if(ValleyTower.TryLocate(start,out int current,out int story,out _)){
                    if(ValleyGallery.Locate(start,out var stand,out int storey,out int side)&&
                        (start-goal).sqrMagnitude>1.70f)
                        Add(ValleyGallery.RunIn(stand,storey,side),FloorStep.Platform);
                    var source=ValleyTower.Find(current);
                    level=story;
                    var exit=story<0&&current!=building?source.DeckRoute(goal,start):null;
                    if(current!=building||story!=floor){
                        if(!ValleyTower.TryNode(current,story,"Lobby",out var hub))return false;
                        Add(exit!=null?exit[0]:hub,story<0?FloorStep.Deck:FloorStep.Walk);
                    }
                    if(current!=building){
                        if(source.first<0)AddStairs(current,source.first,0,route:exit);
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
                        var entry=level<0?address.DeckRoute(start,goal):null;
                        Add(entry!=null?entry[^1]:gate,FloorStep.Street);
                        if(level<0)AddStairs(building,0,level,route:entry);
                        else{
                            if(!ValleyTower.TryNode(building,level,"Inside",out var inside)||
                                !ValleyTower.TryNode(building,level,"Lobby",out var hall))return false;
                            Add(inside);Add(hall);
                        }
                    }
                    if(level>0)Between(building,level,floor,useCab,preference);
                    if(ValleyGallery.Locate(goal,out var rail,out int floorNumber,out int direction)){
                        if((goal-start).sqrMagnitude>1.70f)Add(ValleyGallery.RunIn(rail,floorNumber,direction));
                        Add(goal,FloorStep.Platform);
                    }else Add(goal,floor<0?FloorStep.Deck:FloorStep.Destination);
                }
                return legs.Count>0;
            }
        }
        FloorJourney floorTrip;
        internal int FloorFlights,FloorCalls,FloorBoards,FloorArrivals,FloorFallbacks,FloorReplans,FloorAborts;
        internal int StairPasses,StairSupports,QueueDiversions;
        internal float PeakHallWait;
        float liftRetryAfter;
        int crowdedLift;
        internal void ResetFloorStats(){
            FloorFlights=FloorCalls=FloorBoards=FloorArrivals=FloorFallbacks=FloorReplans=FloorAborts=0;
            StairSupports=QueueDiversions=0;PeakHallWait=liftRetryAfter=0;crowdedLift=0;
        }
        internal bool FloorActive=>floorTrip!=null&&floorTrip.Active;
        internal bool FloorCritical=>FloorActive&&floorTrip.Critical;
        internal bool LocalFloorStep=>FloorActive&&(!floorTrip.Street||(Position-floorTrip.Leg.pin).sqrMagnitude<16);
        internal bool MayClimb=>airPassenger==null&&!armor&&!patrolBike&&!InTransit&&!Swimming;
        internal string FloorPhase=>!FloorActive?"street":floorTrip.Leg.kind==FloorStep.Call?
            floorTrip.cab switch{CabStep.Approach=>"call",CabStep.Wait=>"wait",CabStep.Enter=>"enter",
                CabStep.Board=>"board",CabStep.Ride=>"ride",CabStep.Leave=>"leave",_=>"exit"}:
            floorTrip.Leg.kind==FloorStep.Ramp?"ramp":floorTrip.Leg.kind==FloorStep.Deck?"deck":
            floorTrip.Leg.kind==FloorStep.Stair?"stairs":floorTrip.Street?"gate":"hall";

        internal void ResetFloorTrip(){
            if(floorTrip==null)return;
            if(floorTrip.car)floorTrip.car.Release(this);
            floorTrip.car=null;floorTrip.legs.Clear();floorTrip.at=0;
        }
        internal bool PlanFloorTrip(int building,int floor,Vector3 goal,bool useCab,int preference=0){
            if(!MayClimb)return false;
            if(FloorActive&&(FloorCritical||floorTrip.Leg.kind==FloorStep.Ramp))return true;
            bool onRamp=PedestrianRamp.Locate(Position,out var slope);
            if(FloorActive){
                if(!onRamp&&building==floorTrip.building&&floor==floorTrip.floor&&
                    (building==0||(goal-floorTrip.target).sqrMagnitude<.7f))return true;
                ResetFloorTrip();
            }
            if(!onRamp&&building==0&&!ValleyTower.TryLocate(Position,out _,out _,out _))return false;
            if(!onRamp&&building!=0&&(Position-goal).sqrMagnitude<(ValleyGallery.Locate(goal,out _,out _,out _)?.02f:.38f))return false;
            floorTrip??=new FloorJourney();
            floorTrip.avoidLift=Time.time<liftRetryAfter?crowdedLift:0;
            if(!floorTrip.Build(Position,building,floor,goal,useCab,preference,slope)){ResetFloorTrip();return false;}
            if(onRamp&&ledger!=null)ledger.ramps++;
            roomUntil=0;firstStep=-1;path.Clear();lastPlan=-1;remainingNodes=0;
            return true;
        }
        internal bool FloorWaypoint(out Vector3 p){
            p=FloorActive?floorTrip.Leg.pin:Position;
            return FloorActive&&floorTrip.Street;
        }
        void NextFloorLeg(Vector3 at){
            var t=floorTrip;
            if(t.Leg.endFlight)FloorFlights++;
            if(t.Leg.endRamp&&ledger!=null)ledger.rampClear++;
            if(t.car)t.car.Release(this);
            t.car=null;t.cab=CabStep.Approach;t.at++;t.arrivedAt=-1;t.bay=0;
            t.mark=at;t.lastMove=Time.time;
            // A completed journey must not leave the previous floor's
            // lobby as the next horizontal chase target.
            if(!t.Active){
                path.Clear();lastPlan=-1;plannedVelocity=Vector3.zero;remainingNodes=0;
                if(raidGoal.HasValue)raidGoal=at;
                var m=guide.StrategicView.Member(this);
                if(m!=null)m.nextOrder=0;
            }
        }
        void UseStairs(Vector3 at){
            var t=floorTrip;var leg=t.Leg;
            crowdedLift=leg.number;liftRetryAfter=Time.time+21;
            t.legs.RemoveAt(t.at);t.AddStairs(leg.number,leg.from,leg.to,t.at);
            t.bay=0;t.arrivedAt=-1;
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
            bool doorway=t.Leg.kind==FloorStep.Call;
            int end=narrow?(waiting<.45f?1:doorway&&waiting>1.1f?floorAngles.Length:5):waiting<.35f?3:floorAngles.Length;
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
        bool SillInUse(ValleyLift lift,int floor,Vector3 door){
            // Reservation capacity is separate from the one-person doorway.
            // Let a passenger step out first, then admit one entrant at a time.
            foreach(var other in guide.rivals){
                if(!other||other==this||other.Fallen||other.Health<=0||!other.FloorActive)continue;
                var trip=other.floorTrip;
                if(trip.car!=lift||trip.Leg.kind!=FloorStep.Call||
                   (other.Position-door).sqrMagnitude>3*3)continue;
                if(trip.Leg.to==floor&&trip.cab is CabStep.Ride or CabStep.Leave or CabStep.Clear)return true;
                if(trip.Leg.from==floor&&trip.cab is CabStep.Enter or CabStep.Board or CabStep.Retreat)return true;
            }
            return false;
        }
        // Two distinct waiting pads on one side of the landing. The opposite
        // side and the centreline are for people leaving the cabin. Do not
        // reserve a pad on another floor or count a dead passenger.
        int SelectLiftBay(ValleyLift lift,int floor,Vector3 lobby){
            int taken=0;
            foreach(var other in guide.rivals){
                if(!other||other==this||other.Fallen||other.Health<=0||!other.FloorActive)continue;
                var trip=other.floorTrip;
                if(trip.car!=lift||trip.Leg.kind!=FloorStep.Call||trip.Leg.from!=floor||
                   trip.cab>CabStep.Wait||(other.Position-lobby).sqrMagnitude>9)continue;
                taken|=trip.bay;
            }
            return (taken&1)==0?1:(taken&2)==0?2:0;
        }
        bool PassengerFirst(ValleyLift lift,int floor,Vector3 door,Vector3 at){
            float own=(door-at).sqrMagnitude;
            foreach(var other in guide.rivals){
                if(!other||other==this||other.Fallen||other.Health<=0||!other.FloorActive)continue;
                var trip=other.floorTrip;
                if(trip.car!=lift||trip.Leg.kind!=FloorStep.Call||trip.Leg.to!=floor)continue;
                if(trip.cab is CabStep.Leave or CabStep.Clear)return true;
                if(trip.cab!=CabStep.Ride||!lift.Contains(other.Position))continue;
                float gap=(door-other.Position).sqrMagnitude;
                if(gap<own-.015f||Mathf.Abs(gap-own)<=.015f&&other.rosterOrder<rosterOrder)return true;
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
            if(t.cab<=CabStep.Wait){
                if(t.arrivedAt<0){
                    t.arrivedAt=Time.time;
                    t.bay=SelectLiftBay(lift,level,lobby);
                    if(t.bay==0){QueueDiversions++;UseStairs(at);return;}
                }
                float elapsed=Time.time-t.arrivedAt;
                PeakHallWait=Mathf.Max(PeakHallWait,elapsed);
                // Approach includes a short walk past the hall. Time spent
                // shuffling or a remote prop breaking never resets this clock.
                if(t.cab==CabStep.Approach&&elapsed>4.5f){QueueDiversions++;UseStairs(at);return;}
            }
            var waiting=lobby+aside*.65f+outwards*(t.bay==1?-.10f:.63f);
            float depth=Vector3.Dot(door-at,outwards);
            switch(t.cab){
                case CabStep.Approach:
                    if(!FootTo(at,waiting,.18f,1.72f,false,out velocity))break;
                    if((at-lobby).sqrMagnitude>1.25f||Vector3.Dot(at-door,aside)<.43f)break;
                    if(!lift.Call(leg.from,leg.to>leg.from?1:-1)){UseStairs(at);break;}
                    FloorCalls++;
                    t.cab=CabStep.Wait;t.wait=Time.time;
                    float eta=lift.Estimate(leg.from,leg.to);
                    // A car returning from the top may need more than 12 s.
                    // Bound the wait by its trip estimate and a hard cap.
                    float pickup=lift.Estimate(leg.from,Mathf.Clamp(leg.from+(leg.to>leg.from?1:-1),1,lift.Floors));
                    t.deadline=Time.time+(t.preference==2?Mathf.Clamp(eta+7,9,38):Mathf.Clamp(pickup+1,6,19));
                    t.nextCall=Time.time+3;
                    break;
                case CabStep.Wait:
                    if(Time.time>t.deadline||Time.time-t.wait>4&&lift.Queue>=4||
                        (at-lobby).sqrMagnitude>1.25f){
                        QueueDiversions++;UseStairs(at);break;
                    }
                    if(lift.IsOpen(leg.from)){
                        if(SillInUse(lift,leg.from,door))break;
                        if(t.bay==2&&Time.time-t.wait<3&&SelectLiftBay(lift,level,lobby)!=1)break;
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
                       Time.time-t.wait>5&&(!lift.Contains(at)||depth<.64f)){
                        t.cab=CabStep.Retreat;break;
                    }
                    if(t.cab==CabStep.Enter){
                        if(lift.Contains(at)||FootTo(at,door-outwards*.17f,.15f,1.15f,true,out velocity))t.cab=CabStep.Board;
                        break;
                    }
                    if(!FootTo(at,t.seat,.2f,1.1f,true,out velocity)&&Time.time-t.wait<5)break;
                    // Clear the safety beam before selecting a floor. If
                    // another passenger occupies the seat, leave room to exit.
                    if(!lift.Contains(at)||depth<.64f)break;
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
                    if(!lift.Contains(at)&&depth<-.58f){UseStairs(at);break;}
                    FootTo(at,lobby,.19f,1.23f,true,out velocity);
                    break;
                case CabStep.Ride:
                    // The cabin controller carries this body. Only the normal
                    // physical stride is requested, and only after doors open.
                    if(!lift.Contains(at)&&Time.time-t.lastMove>1.5f){
                        // A knockback can put the rider back on the landing.
                        // Replan from real feet. Never advance to a fictitious floor.
                        FloorAborts++;ResetFloorTrip();path.Clear();lastPlan=-1;
                        guide.StrategicView.BlockedFloor(this);
                    }else if(lift.IsOpen(leg.to)){
                        if(PassengerFirst(lift,leg.to,door,at))break;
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
                        if(depth<-.29f||FootTo(at,door+outwards*.34f,.14f,1.26f,true,out velocity))t.cab=CabStep.Clear;
                    }else if(lift.Contains(at)){
                        t.cab=CabStep.Leave;
                    }else if(depth<-.74f||FootTo(at,lobby-aside*.39f,.22f,1.42f,false,out velocity)){
                        FloorArrivals++;NextFloorLeg(at);
                    }
                    break;
            }
        }
        float floorRetryAfter;
        bool CrossedStorey(Vector3 at,Vector3 point){
            if(Time.time<floorRetryAfter||Mathf.Abs(at.y-point.y)<1f||DistanceXZ(at,point)>.8f||
               !ValleyTower.TryLocate(at,out var source,out var level,out var room)||
               room is "Lift" or "Stairs")return false;
            if(ValleyTower.TryLocate(point,out var target,out var floor,out _)&&
               source==target&&level==floor)return false;
            floorRetryAfter=Time.time+2;
            return true;
        }
        // Local street and supply orders can outlive a flight or a close fight.
        // If only the height differs, another lateral dodge can never reach it.
        bool RecoverStorey(Vector3 at,Vector3 point){
            if(FloorActive||!MayClimb||!ValleyQuarter.Live||!CrossedStorey(at,point))return false;
            int house=0,floor=0;
            if(ValleyTower.TryLocate(point,out int area,out int story,out string room)&&
               room is not ("Lift" or "Stairs")&&guide.StrategicView.ReachableBuilding(area)){
                house=area;floor=story;
            }
            if(!PlanFloorTrip(house,floor,point,true))return false;
            FloorReplans++;
            if(ledger!=null)ledger.rejoined++;
            return true;
        }
        // A shared stair pin forces opposing walkers into the same line. Keep
        // to the right only on an actual encounter. Never relax step height,
        // capsule clearance or the flight's ordered landing checks.
        // A sloping stair collider and its landing can meet under one
        // foot yet leave a few millimetres between the two top edges.
        // Require real support under both sides, a shared stairwell and a
        // continuous grade. Never infer a floor over an open shaft.
        bool StairSole(Vector3 next,Vector3 axis,Collider edge,out RaycastHit support){
            support=default;
            var side=Vector3.ProjectOnPlane(axis,Vector3.up);
            if(side.sqrMagnitude<.001f)return false;
            var offset=side.normalized*.026f;
            var high=next+Vector3.up*.16f;
            if(!GroundBelow(high-offset,.32f,out var back)||
               !GroundBelow(high+offset,.32f,out var front)||
               edge&&edge!=front.collider&&edge!=back.collider||
               back.collider==front.collider||back.collider.transform.parent!=front.collider.transform.parent||
               back.normal.y<.80f||front.normal.y<.80f||Mathf.Abs(back.point.y-front.point.y)>.037f||
               !back.collider.TryGetComponent<ValleySurface>(out var a)||!a.stair||
               !front.collider.TryGetComponent<ValleySurface>(out var b)||!b.stair)return false;
            // Extrapolate both contact planes independently to the seam.
            float y0=back.point.y-Vector3.Dot(back.normal,offset)/back.normal.y;
            float y1=front.point.y+Vector3.Dot(front.normal,offset)/front.normal.y;
            if(Mathf.Abs(y0-y1)>.024f)return false;
            support=front;
            return true;
        }
        bool StairJointSupport(Vector3 next,Vector3 direction,Collider edge,out RaycastHit support){
            support=default;
            if(!FloorActive||floorTrip.Leg.kind!=FloorStep.Stair||!StairSole(next,direction,edge,out support))return false;
            StairSupports++;
            return true;
        }
        static Vector3 StairAxis(FloorJourney trip){
            int i=trip.at;
            var axis=i>0?trip.Leg.pin-trip.legs[i-1].pin:Vector3.zero;
            axis.y=0;
            if(axis.sqrMagnitude<.04f&&i+1<trip.legs.Count){
                axis=trip.legs[i+1].pin-trip.Leg.pin;axis.y=0;
            }
            return axis.normalized;
        }
        bool MeetingOnStairs(Vector3 at,Vector3 forward,Vector3 side){
            foreach(var other in guide.rivals){
                if(!other||other==this||other.Fallen||other.Health<=0||!other.FloorActive||
                   other.floorTrip.Leg.kind!=FloorStep.Stair||other.floorTrip.Leg.number!=floorTrip.Leg.number)
                    continue;
                var delta=other.Position-at;
                float ahead=Vector3.Dot(delta,forward);
                if(ahead<.04f||ahead>1.25f||Mathf.Abs(delta.y)>.59f||
                   Mathf.Abs(Vector3.Dot(side,delta))>.45f||
                   Vector3.Dot(forward,StairAxis(other.floorTrip))>-.6f)continue;
                var eye=Vector3.up*(ActorScale*1.27f);
                if(Physics.Linecast(at+eye,at+eye+delta,out var hit,Physics.DefaultRaycastLayers,
                   QueryTriggerInteraction.Ignore)&&hit.collider!=other.patrolCollider)continue;
                return true;
            }
            return false;
        }
        bool PassOnRight(Vector3 at,ref Vector3 pin,out Vector3 velocity){
            velocity=Vector3.zero;
            var t=floorTrip;
            float now=Time.time;
            if(t.keepRight<=now&&t.checkAhead>now)return false;
            var forward=StairAxis(t);
            if(forward.sqrMagnitude<.9f)return false;
            var right=Vector3.Cross(Vector3.up,forward);
            if(t.keepRight<=now||Vector3.Dot(t.rightAxis,forward)<.8f){
                t.keepRight=0;
                t.checkAhead=now+.11f;
                if(!MeetingOnStairs(at,forward,right))return false;
                t.rightAxis=forward;t.keepRight=now+1.35f;t.passCounted=false;
            }
            var shoulder=right*Mathf.Clamp(ActorScale*.69f,.275f,.35f);
            var offset=Vector3.Dot(pin+shoulder-at,right);
            if(offset>.06f){
                // A blocked walker can need a purely lateral first step.
                // A wall on this side means the opposite walker must pass.
                for(int j=0;j<2;j++){
                    var direction=j==0?right:(right-forward*.38f).normalized;
                    float length=Mathf.Min(.38f,offset);
                    if(!ClearStep(at,direction,length,out float y)||Mathf.Abs(y-at.y)>.20f||
                       !Passage(at,direction,length+.015f))continue;
                    velocity=direction*Mathf.Min(1.28f,Mathf.Sqrt(offset*3.6f));
                    return true;
                }
                t.keepRight=0;t.checkAhead=now+.16f;return false;
            }
            if(!t.passCounted){
                StairPasses++;if(ledger!=null)ledger.stairPasses++;
                t.passCounted=true;
            }
            pin+=shoulder;
            return false;
        }
        bool StepFloor(Vector3 at,bool visible,out Vector3 velocity){
            velocity=Vector3.zero;
            if(!FloorActive||!MayClimb||!guide||!guide.Teams||!guide.StrategicView.MatchLive)return false;
            var t=floorTrip;var leg=t.Leg;
            if(leg.kind==FloorStep.Transfer){
                t.ResolveTransfer();t.lastMove=Time.time;t.mark=at;return true;
            }
            if(t.Street&&(at-leg.pin).sqrMagnitude>=16)return false;
            if(visible&&!t.Critical){
                // Combat legitimately interrupts a walk. Resume the route
                // timeout from the last frame on which that was the case.
                t.lastMove=Time.time;t.mark=at;return false;
            }
            var site=ValleyQuarter.Site;
            if(site&&t.revision!=site.AccessRevision){
                // Invalidate navigation only. An unrelated broken object
                // across the estate is not progress at this threshold.
                t.revision=site.AccessRevision;
                path.Clear();lastPlan=-1;FloorReplans++;
            }
            if((at-t.mark).sqrMagnitude>.04f){t.mark=at;t.lastMove=Time.time;}
            if(leg.kind==FloorStep.Call){
                if(t.cab==CabStep.Approach&&Time.time-t.lastMove>4.5f){QueueDiversions++;UseStairs(at);return true;}
                RideStoreys(at,out velocity);return true;
            }
            if(!t.Critical&&leg.kind!=FloorStep.Ramp&&Time.time-t.lastMove>.78f&&
               CrossedStorey(at,leg.pin)){
                int building=t.building,floor=t.floor,preference=t.preference;
                var goal=t.target;bool useCab=t.liftOption;
                ResetFloorTrip();plannedVelocity=Vector3.zero;
                if(PlanFloorTrip(building,floor,goal,useCab,preference)){
                    FloorReplans++;if(ledger!=null)ledger.rejoined++;return true;
                }
                guide.StrategicView.BlockedFloor(this);
                return false;
            }
            if(Time.time-t.lastMove>9){
                FloorAborts++;
                ResetFloorTrip();path.Clear();lastPlan=-1;
                guide.StrategicView.BlockedFloor(this);
                return false;
            }
            if(leg.kind==FloorStep.Deck&&DistanceXZ(at,leg.pin)>2.6f){
                // A car park is a room with pillars, parked cars and vehicle
                // ramp walls. Use the same budgeted route planner as outdoors.
                var dir=Route(at,leg.pin,Mathf.Min(.10f,Time.deltaTime));
                if(dir.sqrMagnitude>.12f){
                    FootTo(at,at+dir.normalized*1.45f,.12f,2.25f,false,out velocity);
                    return true;
                }
            }
            bool steps=leg.kind==FloorStep.Stair;
            bool platform=leg.kind==FloorStep.Platform;
            float reach=platform?.092f:steps?.14f:leg.kind==FloorStep.Street?.25f:.24f;
            var pin=leg.pin;
            if(steps&&PassOnRight(at,ref pin,out velocity))return true;
            if(FootTo(at,pin,reach,platform?1.46f:steps?1.85f:2.25f,steps||platform,out velocity))NextFloorLeg(at);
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
        internal bool ReachableBuilding(int id)=>BuildingOpen(id);
        internal void BlockedFloor(ValleyCharacterDemo unit){
            var m=Member(unit);if(m==null)return;
            m.bypassSite=Rules.Posts?m.task:m.searchSite;
            m.bypassUntil=roundTime+25;m.diversions++;m.nextOrder=0;
            if(!Rules.Posts)m.searchUntil=roundTime;
        }
    }
}
