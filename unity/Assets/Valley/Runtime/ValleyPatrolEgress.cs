using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // A first tread can be very close in plan view and still be on the
        // other side of a stair stringer. Only interrupt a stalled, optional
        // room search on a real ground floor. Never interrupt a flight, a
        // landing, a sentry, an exchange of fire or an assigned indoor leg.
        sealed class DoorTrail {
            internal struct Stop {
                internal Vector3 feet;
                internal float cost,penalty;
                internal int previous;
                internal bool scanned,outside;
            }
            internal readonly Stop[] stops=new Stop[25];
            internal readonly int[] through=new int[25];
            internal int count,head,edge,best,left;
            internal float rank,deadline,lastProgress,closest;
            internal Vector3 order;
            internal bool active;
            internal int plans,accepted,exits;
            internal float travel;
            internal Vector3 exit;
            internal int nodesPassed,checks;
        }
        DoorTrail doorsBack;
        float doorRetry;
        bool TracingDoors=>doorsBack!=null&&doorsBack.active;

        static bool HallFloor(RaycastHit support)=>
            support.collider&&support.collider.TryGetComponent<ValleySurface>(out var tile)&&
            !tile.stair&&tile.bank is ("indoorWood" or "indoorStone");

        internal void DoorWitness(){
            var t=doorsBack;
            if(t==null)return;
            Debug.Log($"MATCH FOOT DOORS attempts={t.plans} routed={t.accepted} exits={t.exits} passed={t.nodesPassed} remaining={t.left} points={t.count} checks={t.checks} length={t.travel:F2} stop={t.exit:F3}");
        }

        bool WantsDoorExit(Vector3 at){
            if(!assignedGroundAdvance||!raidGoal.HasValue||FloorActive||!guide.Teams||
               !guide.StrategicView.MatchLive||arena||holdSector||GuardSlot>=0||shield||
               usingFixture||scoutWalk||TakingLane||EngagingCar||tow||intent||
               hurdleTime>0||Time.time<clearOfCharge||Time.time<workingLatchUntil||
               lowCollider||(!TracingDoors&&groundGrade.OnTread)||attackEntry.Active||lowAim>.1f)return false;
            if(firstStep>=0&&(!RoomAssault||stepDirection<1||EntryDistance(at)<.42f))return false;
            return true;
        }

        bool PlanDoorExit(Vector3 at){
            float now=Time.time;
            if(now<doorRetry||now<nextUnpin||!WantsDoorExit(at))return false;
            doorRetry=now+2.8f;
            var target=raidGoal.Value;
            if(DistanceXZ(at,target)<24||!GroundBelow(at+Vector3.up*.16f,.29f,out var floor)||
               Mathf.Abs(floor.point.y-at.y)>.11f||!HallFloor(floor))return false;
            if(ValleyTower.TryLocate(target,out _,out _,out _)||
               GroundBelow(target+Vector3.up*.54f,1.12f,out var destination)&&HallFloor(destination))return false;
            var objects=guide.world.Map.objects;
            if(objects==null)return false;
            var trail=doorsBack??=new DoorTrail();
            trail.count=1;trail.stops[0]=new DoorTrail.Stop {feet=at,previous=-1};
            bool exterior=false;
            // Door leaves move. The closed transform defines the threshold,
            // never the current leaf position or an assumed open doorway.
            foreach(var item in objects){
                if(item==null||item.kind!="door"||item.parent>=0||item.car>=0||
                   item.useSize==null||item.useSize.Length<2||item.useSize[0]<.70f||
                   item.useSize[1]<1.5f)continue;
                var m=item.closed??item.matrix;
                if(m==null||m.Length<16)continue;
                var hinge=new Vector3(m[12],m[13],-m[14]);
                if(Mathf.Abs(hinge.y-at.y)>.56f||(hinge-at).sqrMagnitude>24*24)continue;
                var across=new Vector3(m[0],0,-m[2]);
                if(across.sqrMagnitude<.01f)continue;
                var centre=hinge+across*(.5f*item.useSize[0]);
                var normal=Vector3.Cross(Vector3.up,across.normalized);
                for(int sign=-1;sign<=1;sign+=2){
                    var probe=centre+normal*(sign*1.26f);
                    if(!GroundBelow(probe+Vector3.up*.45f,.97f,out var ground)||
                       ground.normal.y<.72f||!guide.world.Map.Walkable(ground.point)||
                       guide.world.Map.UnsafeBank(ground.point)||
                       guide.StrategicView.Restricted(ground.point,Opposition))continue;
                    var feet=ground.point;
                    var bank=ground.collider.GetComponent<ValleySurface>();
                    if(ground.collider.attachedRigidbody||ground.collider.GetComponentInParent<ValleyHouseArmor>())continue;
                    var fixture=ground.collider.GetComponentInParent<ValleyFixture>();
                    if(fixture&&fixture.kind is not ("woodFloor" or "woodStair"))continue;
                    bool outside=!fixture&&(!bank||bank.bank is not ("indoorWood" or "indoorStone"));
                    exterior|=outside;
                    // A sheltered wooden porch may still have a second glass
                    // door. Prefer a reachable exit on the far side of both.
                    trail.stops[trail.count++]=new DoorTrail.Stop{
                        feet=feet,previous=-1,cost=float.PositiveInfinity,outside=outside,
                        penalty=bank&&bank.bank=="outdoorWood"?4:0
                    };
                    if(trail.count==trail.stops.Length)break;
                }
                if(trail.count==trail.stops.Length)break;
            }
            if(!exterior)return false;
            trail.active=true;trail.order=target;trail.plans++;
            trail.head=trail.best=-1;trail.edge=trail.left=0;
            trail.rank=float.PositiveInfinity;
            trail.deadline=now+2.3f;
            unpinUntil=trail.deadline;
            retreatTime=0;remainingNodes=0;path.Clear();
            return true;
        }

        // A graph edge is a real supported walk with full passage checks.
        // Split it at small intervals to follow actual sill and step heights.
        bool DoorWalk(Vector3 from,Vector3 to){
            int pieces=Mathf.Max(1,Mathf.CeilToInt(DistanceXZ(from,to)/.72f));
            var feet=from;
            for(int i=1;i<=pieces;i++){
                var p=Vector3.Lerp(from,to,i/(float)pieces);
                if(!Landing(feet,p,out var next)||Mathf.Abs(next.y-p.y)>.36f||
                   guide.StrategicView.Restricted(next,Opposition))return false;
                feet=next;
            }
            return Mathf.Abs(feet.y-to.y)<.10f;
        }

        // Search only while stuck, in short slices. Retain the current stair
        // assignment until a continuous route to an exterior point is proven.
        bool FindDoorPath(DoorTrail t){
            int checks=0;
            double end=Time.realtimeSinceStartupAsDouble+.00038;
            while(true){
                if(t.head<0){
                    float min=t.rank;
                    for(int i=0;i<t.count;i++){
                        var option=t.stops[i];
                        if(option.scanned||option.cost>=min)continue;
                        t.head=i;min=option.cost;
                    }
                    if(t.head<0)break;
                    t.stops[t.head].scanned=true;t.edge=1;
                    var pick=t.stops[t.head];
                    if(pick.outside){
                        float rank=min+pick.penalty+.14f*DistanceXZ(pick.feet,t.order);
                        if(rank<t.rank){t.best=t.head;t.rank=rank;}
                    }
                }
                var from=t.stops[t.head];
                while(t.edge<t.count){
                    int k=t.edge++;
                    var next=t.stops[k];
                    if(next.scanned)continue;
                    float gap=DistanceXZ(from.feet,next.feet);
                    float cost=from.cost+gap;
                    if(gap>12||gap<.02f||cost>=next.cost||cost>=t.rank)continue;
                    t.checks++;
                    if(DoorWalk(from.feet,next.feet)){
                        t.stops[k].previous=t.head;t.stops[k].cost=cost;
                    }
                    if(++checks>=4||Time.realtimeSinceStartupAsDouble>=end)return true;
                }
                t.head=-1;
            }
            if(t.best<0)return false;
            for(int i=t.best;i>0;i=t.stops[i].previous)t.through[t.left++]=i;
            t.accepted++;t.exit=t.stops[t.best].feet;
            t.travel=t.stops[t.best].cost;
            t.deadline=Time.time+Mathf.Clamp(t.travel/2+2,3,14);
            t.closest=float.PositiveInfinity;t.lastProgress=Time.time;
            unpinUntil=t.deadline;
            if(firstStep>=0){
                if(ledger!=null)ledger.farEntry=Mathf.Max(ledger.farEntry,EntryDistance(Position));
                guide.field.SawFlight(firstStep,0);
                firstStep=-1;landingCount=landingIndex=0;
                nextFlightSearch=Time.time+1.2f;
                if(ledger!=null)ledger.approachReleases++;
            }
            roomUntil=0;roomRest=Time.time+18;turnUntil=0;
            if(ledger!=null)ledger.unpins++;
            return true;
        }

        bool FollowDoors(Vector3 at,float dt,bool visible,out Vector3 velocity){
            velocity=Vector3.zero;
            var t=doorsBack;
            if(visible||InTransit||Swimming||patrolBike||armor||remaining<=0||
               !WantsDoorExit(at)||DistanceXZ(t.order,raidGoal.Value)>4||Time.time>t.deadline)return false;
            if(t.left==0){
                if(!FindDoorPath(t))return false;
            }else{
                var next=t.stops[t.through[t.left-1]].feet;
                var diff=Vector3.ProjectOnPlane(next-at,Vector3.up);
                float gap=diff.magnitude;
                if(gap<.22f&&Mathf.Abs(next.y-at.y)<.24f){
                    t.nodesPassed++;
                    if(--t.left==0){
                        t.exits++;
                        return false;
                    }
                    t.closest=float.PositiveInfinity;t.lastProgress=Time.time;
                }else{
                    if(gap<t.closest-.16f){t.closest=gap;t.lastProgress=Time.time;}
                    if(Time.time-t.lastProgress>.82f)return false;
                    var heading=diff.normalized;
                    float pace=Mathf.Lerp(3.25f,4.95f,Mathf.InverseLerp(6,17,gap));
                    float speed=Mathf.Min(pace,gap*6)*paceScale*(1-.7f*flinch);
                    // Leave braking room for a right-angle turn through a
                    // narrow door at the ordinary walking acceleration.
                    speed=Mathf.Min(speed,Mathf.Sqrt(6f*gap));
                    if(RecoveryStride(at,heading,Mathf.Max(.065f,speed*dt)))
                        velocity=heading*speed;
                }
            }
            State=MatchState.Chase;cooldown-=dt*guide.opponentTempo;
            return true;
        }
    }
}
