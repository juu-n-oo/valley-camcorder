using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // Bounded local A*. Keep the sampled height of each reached cell.
        struct StepNode {
            public Vector3 point;
            public Vector2Int parent;
            public float cost,estimate;
            public bool closed;
        }
        readonly Dictionary<Vector2Int,StepNode> nodes=new();
        readonly List<Vector2Int> frontier=new();
        readonly List<Vector3> path=new();
        readonly RaycastHit[] sweep=new RaycastHit[16];
        static int lastPlan=-1;
        float retry,stationary,stale,shortcutDelay;
        float lastDistance;
        Vector3 bypass;
        Vector3 progress,blocked,previousHeading;
        float retreatTime;
        Vector3 retreatDirection;
        Vector3 routeGoal;
        internal int CornersPassed {get;private set;}
        internal int Plans {get;private set;}

        bool Passage(Vector3 p,Vector3 dir,float length,float radius=.255f)
        {
            int n=Physics.CapsuleCastNonAlloc(p+Vector3.up*.58f,p+Vector3.up*1.74f,radius,
                dir,sweep,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==sweep.Length)return false;
            for(int i=0;i<n;i++){
                var c=sweep[i].collider;
                if(sweep[i].distance<.001f&&Vector3.Dot(sweep[i].normal,dir)>=-.01f)continue;
                if(!c.GetComponentInParent<ValleyCharacterDemo>()&&!c.GetComponentInParent<ValleyPlayer>())return false;
            }
            return true;
        }

        // The swimming capsule lies across the water surface. The first
        // downward hit can be our own back instead of the stream bed.
        internal bool GroundBelow(Vector3 origin,float length,out RaycastHit ground){
            ground=default;
            int n=Physics.RaycastNonAlloc(origin,Vector3.down,sweep,length,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==sweep.Length)return false;
            float nearest=float.PositiveInfinity;
            for(int i=0;i<n;i++){
                if(sweep[i].distance>=nearest)continue;
                var c=sweep[i].collider;
                if(c==patrolCollider||c.GetComponentInParent<ValleyCharacterDemo>()||
                    c.GetComponentInParent<ValleyPlayer>())continue;
                ground=sweep[i];nearest=ground.distance;
            }
            return nearest<float.PositiveInfinity;
        }

        // Follow the bed in the shallows and the surface in deep water.
        // Returns false at a wall or steep bank. The regular sweep still tests obstacles.
        bool SwimFloor(Vector3 from,Vector3 target,out float floor){
            floor=from.y;
            if(!armed||arena||!guide)return false;
            var map=guide.world.Map;
            if(ValleyWeather.Storm&&!map.UnsafeBank(from))return false;
            float level=map.WaterLevel(target);
            if(!map.RiverAbove(new Vector3(target.x,level-.05f,target.z)))return false;
            if(!GroundBelow(new Vector3(target.x,level+.5f,target.z),12,out var bed)||bed.point.y>level-.5f)return false;
            floor=Mathf.Max(level-1.05f,bed.point.y);
            return Mathf.Abs(floor-from.y)<.35f&&(bed.normal.y>.62f||bed.point.y<level-1.05f);
        }

        bool Landing(Vector3 from,Vector3 target,out Vector3 foot)
        {
            foot=default;
            var dir=target-from;dir.y=0;
            bool field=armed&&!arena;
            if(!field&&!Passage(from,dir.normalized,dir.magnitude))return false;
            int count=Mathf.CeilToInt(dir.magnitude/.19f);
            foot=from;
            for(int j=1;j<=count;j++){
                var sample=from+dir*(j/(float)count);
                sample.y=foot.y;
                if(SwimFloor(foot,sample,out var level)){
                    sample.y=level;foot=sample;continue;
                }
                if(!GroundBelow(sample+Vector3.up*.55f,1.1f,out var hit)||hit.normal.y<.68f||
                Mathf.Abs(hit.point.y-foot.y)>.255f||Mathf.Abs(hit.point.y-from.y)>(field?.85f:.34f))return false;
                if(field&&guide.world.Map.UnsafeBank(hit.point))return false;
                foot=hit.point;
            }
            // Sweep along the grade so the bank itself does not block the chest.
            // Actual motion also checks the body and floor on every frame.
            var grade=foot-from;
            if(field&&!Passage(from,grade.normalized,grade.magnitude))return false;
            var map=guide.world.Map;
            return map.InRange(foot)==arena&&map.Walkable(foot);
        }

        static float DistanceXZ(Vector3 a,Vector3 b){
            var d=a-b;d.y=0;return d.magnitude;
        }

        Vector3 planOrigin,planBlocked;
        Vector2Int closestNode;
        float nearest;
        int remainingNodes;
        internal int PlanSlices {get;private set;}
        internal double PeakSliceMs {get;private set;}

        void Plan(Vector3 start,Vector3 goal)
        {
            lastPlan=Time.frameCount;Plans++;retry=.75f;
            nodes.Clear();frontier.Clear();path.Clear();routeGoal=goal;
            planOrigin=start;
            planBlocked=blocked;
            closestNode=Vector2Int.zero;
            nodes[closestNode]=new StepNode{point=start};
            frontier.Add(closestNode);
            nearest=DistanceXZ(start,goal);
            shortcutDelay=0;
            remainingNodes=stale>1?320:180;
        }

        // Keep the frontier across frames. Finish a node before yielding so
        // all eight neighbours are considered, even on steep river banks.
        // Share the search budget across squads. A waiting actor moves to the
        // front on the next frame, even with a fixed MonoBehaviour update order.
        static int planFrame=-1;
        static double spentPlanning;
        static readonly System.Collections.Generic.Queue<ValleyCharacterDemo> waitingPlans=new();
        bool queuedPlan;
        int lastRequest;
        void AdvancePlan(){
            lastRequest=Time.frameCount;
            if(!queuedPlan){waitingPlans.Enqueue(this);queuedPlan=true;}
            if(planFrame!=Time.frameCount){planFrame=Time.frameCount;spentPlanning=0;}
            while(waitingPlans.Count>0){
                var head=waitingPlans.Peek();
                if(head&&head.isActiveAndEnabled&&head.remainingNodes>0&&!head.Fallen&&
                    !head.armor&&!head.patrolBike&&!head.InTransit&&head.lastRequest>=Time.frameCount-1)break;
                waitingPlans.Dequeue();if(head)head.queuedPlan=false;
            }
            if(!queuedPlan||waitingPlans.Count==0||waitingPlans.Peek()!=this||spentPlanning>=.0024)return;
            waitingPlans.Dequeue();queuedPlan=false;
            double begin=Time.realtimeSinceStartupAsDouble;
            AdvancePlanUntil(begin+System.Math.Min(.00065,.0024-spentPlanning));
            spentPlanning+=Time.realtimeSinceStartupAsDouble-begin;
            if(MeasurePatrol){
                PlanSlices++;
                PeakSliceMs=System.Math.Max(PeakSliceMs,(Time.realtimeSinceStartupAsDouble-begin)*1000);
            }
        }
        void AdvancePlanUntil(double deadline){
            var start=planOrigin;
            var goal=routeGoal;
            var best=closestNode;
            while(remainingNodes>0&&frontier.Count>0){
                remainingNodes--;
                int pick=0;
                float min=float.PositiveInfinity;
                for(int i=0;i<frontier.Count;i++){
                    float score=nodes[frontier[i]].estimate;
                    if(score<min){pick=i;min=score;}
                }
                var key=frontier[pick];frontier.RemoveAt(pick);
                var cur=nodes[key];cur.closed=true;nodes[key]=cur;
                float h=DistanceXZ(cur.point,goal);
                if(h<nearest){best=key;nearest=h;}
                if(h<.68f)break;
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){
                    var k=key+new Vector2Int(x,z);
                    bool known=nodes.TryGetValue(k,out var prior);
                    float cost=cur.cost+(x*z==0?.8f:1.13137f);
                    if(known&&(prior.closed||prior.cost<=cost))continue;
                    if(!Landing(cur.point,start+new Vector3(k.x*.8f,0,k.y*.8f),out var point))continue;
                    if(armed&&!arena&&guide.StrategicView&&guide.StrategicView.Restricted(point,Opposition))continue;
                    cost+=1.6f*Mathf.Abs(point.y-cur.point.y);
                    if(!arena&&armed){
                        // Wading/swimming is slower than running even over a shorter line.
                        if(guide.world.Map.RiverAbove(point+Vector3.up*.24f))
                            cost+=x*z==0?.8f:1.13f;
                        if(key!=Vector2Int.zero){
                            var incoming=cur.point-nodes[cur.parent].point;
                            cost+=.24f*(1-Vector3.Dot(incoming.normalized,(point-cur.point).normalized));
                        }
                    }
                    if(key==Vector2Int.zero&&Vector3.Dot(planBlocked,(point-start).normalized)>.45f)cost+=8;
                    if(known&&prior.cost<=cost)continue;
                    nodes[k]=new StepNode{point=point,parent=key,cost=cost,estimate=cost+DistanceXZ(point,goal)*(armed&&!arena?1.32f:1)};
                    if(!known)frontier.Add(k);
                }
                if(Time.realtimeSinceStartupAsDouble>=deadline&&remainingNodes>0&&frontier.Count>0){
                    closestNode=best;
                    return;
                }
            }
            remainingNodes=0;
            // A partial search at a long wall can end with the start as its best cell.
            // Preserve the chosen side until the direct passage opens again.
            if(best==Vector2Int.zero&&nodes.Count>1){
                if(bypass.sqrMagnitude<.5f)bypass=Vector3.Cross(Vector3.up,(goal-start).normalized).normalized;
                float high=float.NegativeInfinity;
                foreach(var pair in nodes){
                    if(pair.Key==Vector2Int.zero)continue;
                    var diff=pair.Value.point-start;
                    float score=Vector3.Dot(diff,bypass)-.25f*diff.magnitude;
                    if(score>high){high=score;best=pair.Key;}
                }
            }else bypass=Vector3.zero;
            for(var k=best;k!=Vector2Int.zero;k=nodes[k].parent)path.Add(nodes[k].point);
        }

        // Cut corners only after sweeping the entire shortcut on the actual ground.
        // Do not skip a dry detour if the straight line would require swimming.
        bool RunLine(Vector3 from,Vector3 to){
            float length=DistanceXZ(from,to);
            int steps=Mathf.CeilToInt(length/.8f);
            var foot=from;
            for(int i=1;i<=steps;i++){
                if(!Landing(foot,Vector3.Lerp(from,to,i/(float)steps),out var next)||
                    guide.world.Map.RiverAbove(next+Vector3.up*.24f)||
                    guide.StrategicView&&guide.StrategicView.Restricted(next,Opposition))return false;
                foot=next;
            }
            return Mathf.Abs(foot.y-to.y)<.52f;
        }

        internal int Shortcuts {get;private set;}
        void TrimWalk(Vector3 at){
            for(int i=Mathf.Max(0,path.Count-7);i<path.Count-1;i++){
                if(!RunLine(at,path[i]))continue;
                path.RemoveRange(i+1,path.Count-i-1);
                Shortcuts++;break;
            }
        }

        // Compare short runs while the longer search is pending. A narrow
        // passage is still usable if the wider shoulder sweep finds no route.
        static readonly int[] FootAngles={0,22,-22,43,-43,68,-68,92,-92};
        Vector3 footHeading;
        float footScan;
        internal int FootDetours {get;private set;}
        Vector3 SteerOnFoot(Vector3 at,Vector3 heading,float distance,float dt){
            if(distance<1.8f||Swimming||firstStep>=0||stationary>.18f||heading.sqrMagnitude<.1f){
                footScan=0;return heading;
            }
            if((footScan-=dt)>0&&Vector3.Dot(footHeading,heading)>.25f)return footHeading;
            footScan=.13f;
            float high=float.NegativeInfinity;
            var best=heading;
            float reach=Mathf.Min(3.6f,distance);
            foreach(int turn in FootAngles){
                var dir=Quaternion.AngleAxis(turn,Vector3.up)*heading;
                var prev=at;
                float run=0;
                while(run<reach-.01f){
                    float length=Mathf.Min(.85f,reach-run);
                    if(!GroundBelow(prev+dir*length+Vector3.up*.62f,1.25f,out var hit)||hit.normal.y<.7f||
                        Mathf.Abs(hit.point.y-prev.y)>.45f||!guide.world.Map.Walkable(hit.point)||
                        guide.StrategicView&&guide.StrategicView.Restricted(hit.point,Opposition))break;
                    var segment=hit.point-prev;
                    if(!Passage(prev,segment.normalized,segment.magnitude,.35f))break;
                    run+=length;prev=hit.point;
                }
                if(turn==0&&run>=reach-.01f)break;
                float score=run*(.58f+.42f*Vector3.Dot(dir,heading))+
                    .42f*Vector3.Dot(dir,footHeading)-Mathf.Abs(turn)*.004f;
                if(run<.7f||score<=high)continue;
                high=score;best=dir;
            }
            if(best!=heading)FootDetours++;
            return footHeading=best;
        }

        static readonly float[] BankTurns={90,-90,130,-130,180};
        Vector3 Route(Vector3 at,Vector3 goal,float dt)
        {
            retry-=dt;
            float distance=DistanceXZ(at,goal);
            if(distance>16&&distance>lastDistance-.01f)stale=Mathf.Min(3,stale+dt);
            else stale=Mathf.Max(0,stale-dt*.6f);
            lastDistance=distance;
            if(DistanceXZ(at,progress)>.22f){progress=at;stationary=0;blocked=Vector3.zero;}
            else stationary+=dt;
            bool stuck=stationary>.55f;
            if(stuck){
                blocked=previousHeading;path.Clear();remainingNodes=0;retry=0;
                // At a concave bank the previous best node can keep attracting
                // us into the same corner. Take one checked sidestep before replanning.
                if(!arena&&armed&&distance>2){
                    var toward=Vector3.ProjectOnPlane(goal-at,Vector3.up).normalized;
                    stationary=0;
                    foreach(float angle in BankTurns){
                        var dir=Quaternion.AngleAxis(angle,Vector3.up)*toward;
                        if(!ClearStep(at,dir,.12f,out _)||!Landing(at,at+dir*.55f,out _))continue;
                        retreatDirection=dir;retreatTime=.32f;stationary=0;
                        break;
                    }
                }
            }
            if(retreatTime>0){
                retreatTime-=dt;
                if(distance>2&&Landing(at,at+retreatDirection*.22f,out _))return retreatDirection;
                retreatTime=0;
            }
            var offset=goal-at;offset.y=0;
            if(stale<=1&&DistanceXZ(routeGoal,goal)>2&&
                (path.Count<3||Passage(at,offset.normalized,Mathf.Min(5,offset.magnitude))))path.Clear();
            while(path.Count>0&&DistanceXZ(at,path[^1])<.47f){
                path.RemoveAt(path.Count-1);CornersPassed++;
            }
            if(remainingNodes>0&&(DistanceXZ(at,planOrigin)>1.2f||
                DistanceXZ(routeGoal,goal)>3||retry<0)){
                remainingNodes=0;retry=0;
            }
            // Detect an upcoming water crossing before entering it. Let the same
            // search compare dry shoulders against a slower crossing.
            bool shallowDetour=armed&&!arena&&!Swimming&&distance>4&&retry<=0&&
                path.Count==0&&remainingNodes==0&&guide.world.Map.RiverAbove(at+offset.normalized*3-Vector3.up*.25f);
            if(remainingNodes==0&&path.Count==0&&retry<=0&&lastPlan!=Time.frameCount&&
                (stuck||shallowDetour||!Passage(at,offset.normalized,Mathf.Min(5,offset.magnitude))||
                 !Landing(at,at+offset.normalized*.65f,out _))){Plan(at,goal);stationary=0;}
            if(remainingNodes>0)AdvancePlan();
            if(armed&&!arena&&path.Count>1&&(shortcutDelay-=dt)<=0){
                TrimWalk(at);shortcutDelay=.25f;
            }
            if(path.Count>0){
                offset=path[^1]-at;offset.y=0;
                if(offset.magnitude>(armed&&!arena?8.8f:1.85f)||retry< (stale>1?-5f:-1.8f))path.Clear();
            }
            var heading=previousHeading=offset.normalized;
            foreach(var other in guide.rivals){
                if(!other||other==this||other.Fallen)continue;
                var away=at-other.Position;away.y=0;
                if(away.sqrMagnitude<1.44f){
                    float strength=1-away.magnitude/1.2f;
                    heading+=strength*(away.normalized+Vector3.Cross(Vector3.up,away.normalized));
                }
            }
            if(armed&&!arena&&retreatTime<=0)
                return SteerOnFoot(at,heading.normalized,offset.magnitude,dt);
            return heading.normalized;
        }
    }
}
