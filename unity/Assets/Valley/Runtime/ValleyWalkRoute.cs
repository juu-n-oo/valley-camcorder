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
        readonly Collider[] walkBox=new Collider[16];
        static int nextSlowCast;
        static readonly bool routeBoxes=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--route-box")>=0;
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

        // The field rigs are 60 percent of the authoring height. Keep
        // profile sweeps in world metres, with clearance for helmets and
        // carried gear. Search spacing, terrain and all goal radii stay put.
        static readonly bool tallChecks=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--tall-clearance")>=0;
        bool demoClearance;
        float ClearanceScale=>!armed||arena||demoClearance||tallChecks?1f:
            Retracing?Mathf.Max(.50f,ActorScale*1.05f):ValleyNajin.ChildScale;

        internal void CheckRouteSamples(){
            demoClearance=true;
            MeasureSamples();
            demoClearance=false;
            MeasureSamples();
        }
        void MeasureSamples(){
            int n=0;
            float scale=ClearanceScale;
            foreach(var at in new Vector3[]{
                new Vector3(-279.3f,2.05f,-349.04f),
                new Vector3(-106.98f,0.32f,-309.29f),
                new Vector3(-39.31f,3.96f,-37.65f),
                new Vector3(-78.46f,6.56f,-46.97f),
                new Vector3(-64.02f,3.06f,-175.31f),
                new Vector3(-66.06f,0.42f,-293.42f),
                new Vector3(-75.65f,2.67f,-253.96f),
                new Vector3(-41.69f,2.19f,-36.67f),
                new Vector3(-113.9f,3f,-267.1f),
                new Vector3(-5.28f,0.69f,-45.99f),
                new Vector3(-129.3f,2.9f,-286f),
                new Vector3(-78.61f,4.94f,-477.63f),
                new Vector3(-164.26f,.58f,-341.53f),
                new Vector3(-163.86f,.44f,-340.24f),
                new Vector3(-114.9f,3f,-266.9f),
                new Vector3(-226.3f,.64f,-388.34f),new Vector3(-205.83f,.25f,-352.06f),
                new Vector3(-211.24f,.52f,-388.55f),new Vector3(-103.78f,.57f,-328.33f),
                new Vector3(-226.20f,.92f,-414.81f),new Vector3(-97.03f,4.96f,-461.55f),
            }){
                var start=at;
                var collisions=Physics.OverlapCapsule(start+Vector3.up*(.58f*scale),start+Vector3.up*(1.74f*scale),.255f*scale,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                var obstacles=string.Join("/",System.Array.ConvertAll(collisions,
                    c=>(c.transform.parent?c.transform.parent.name+".":"")+c.name));
                bool ground=GroundBelow(start+Vector3.up*.58f,3f,out var bed);
                float y=ground?bed.point.y:float.MinValue;
                int shortStep=0,midStep=0,longStep=0,rotate=0,line=0;
                float low=1,high=-1;
                for(int turn=0;turn<36;turn++){
                    var axis=Quaternion.Euler(0,turn*10,0)*Vector3.forward;
                    if(GroundBelow(start+axis*.5f+Vector3.up*.6f,3.5f,out var end)){
                        low=Mathf.Min(low,end.point.y-start.y);high=Mathf.Max(high,end.point.y-start.y);
                    }
                    bool landed=ClearStep(start,axis,.06f,out _);
                    if(landed)rotate++;
                    bool clear=Passage(start,axis,.095f);
                    if(clear)line++;
                    if(!landed||!clear)continue;
                    if(Landing(start,start+axis*.15f,out _))shortStep++;
                    if(Landing(start,start+axis*.31f,out _))midStep++;
                    if(Landing(start,start+axis*.65f,out _))longStep++;
                }
                Debug.Log($"WALK-SAMPLE {n++} at={at:F2} ground={y:F3} hit={(ground?bed.collider.name:"none")} norm={bed.normal.y:F2} span={low:F2}/{high:F2} valid={guide.world.Map.Walkable(at)} turn={rotate} line={line} reach={shortStep}/{midStep}/{longStep} scale={scale:F2} contacts={obstacles}");
            }
        }
        internal void ReviewFootTrace(float t)
        {
            FieldTrace.Record($"FOOTPOS t={t:F1} slot={rosterOrder} guard={GuardSlot} state={State} pos={Position:F2} aim={lastSeen:F1} route={routeGoal:F1} plan={remainingNodes} path={path.Count} stuck={stationary:F2} speed={patrolVelocity.magnitude:F2} room={RoomAssault} step={firstStep} stairs={stairsUsed} swimming={Swimming} fail={failedFoot} hold={DistanceXZ(lastSeen,Position)<guide.StrategicView.ControlRadius*.78f}");
        }
        // A centre line and two narrow flank probes are strictly inside the
        // swept capsule. A static panel on one of these lines already blocks
        // that candidate. A miss must still pay for the full volume sweep.
        static readonly bool compareProbes=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--compare-panel-rays")>=0;
        static readonly bool panelProbes=compareProbes||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--panel-rays")>=0;
        static int panelTests,panelSkips,panelErrors;
        static double panelTime,repeatTime;
        internal static void FinishPanelTests(){
            if(panelProbes)Debug.Log($"PANEL-RAYS tests={panelTests} blocked={panelSkips} errors={panelErrors} probes={panelTime*1000:F2} repeat={repeatTime*1000:F2}");
        }
        static bool PanelAt(Vector3 from,Vector3 dir,float length){
            if(!Physics.Raycast(from,dir,out var hit,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            if(hit.distance<.002f||hit.rigidbody||hit.collider is not MeshCollider mesh||mesh.convex)return false;
            return !mesh.GetComponentInParent<ValleyCharacterDemo>()&&!mesh.GetComponentInParent<ValleyPlayer>();
        }
        bool Passage(Vector3 p,Vector3 dir,float length,float radius=.255f)
        {
            double mark=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            // The axis-aligned box encloses the *entire* swept capsule. An
            // empty box lets us skip a convex sweep. Ambiguous or full
            // buffers always go back to the original detailed cast.
            float scale=ClearanceScale;
            radius*=scale;
            if(routeBoxes&&armed&&!arena){
                var delta=dir*length;
                var size=new Vector3(Mathf.Abs(delta.x),Mathf.Abs(delta.y),Mathf.Abs(delta.z))*.5f;
                var half=size+new Vector3(radius,.58f*scale+radius,radius)+Vector3.one*.001f;
                var centre=p+Vector3.up*(1.16f*scale)+delta*.5f;
                int hits=Physics.OverlapBoxNonAlloc(centre,half,walkBox,Quaternion.identity,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                bool open=hits<walkBox.Length;
                for(int i=0;open&&i<hits;i++){
                    var c=walkBox[i];
                    open=c==patrolCollider||c.GetComponentInParent<ValleyCharacterDemo>()||c.GetComponentInParent<ValleyPlayer>();
                }
                if(open){
                    if(MeasurePatrol){footSweeps++;footSweepCost+=Time.realtimeSinceStartupAsDouble-mark;}
                    return true;
                }
            }
            bool reject=false;double sampled=0;
            if(panelProbes&&armed&&!arena&&length>=.35f){
                double start=Time.realtimeSinceStartupAsDouble;
                var origin=p+Vector3.up*(1.08f*scale);
                var tangent=new Vector3(dir.z,0,-dir.x)*(.73f*radius);
                reject=PanelAt(origin,dir,length)||PanelAt(origin+tangent,dir,length)||PanelAt(origin-tangent,dir,length);
                sampled=Time.realtimeSinceStartupAsDouble;
                panelTime+=sampled-start;
                panelTests++;
                if(reject){
                    panelSkips++;
                    if(!compareProbes){
                        if(MeasurePatrol){footSweeps++;footSweepCost+=sampled-mark;}
                        return false;
                    }
                }
            }
            bool separate=useRoadSkin&&armed&&!arena;
            var lower=p+Vector3.up*(.58f*scale);
            var upper=p+Vector3.up*(1.74f*scale);
            int n=Physics.CapsuleCastNonAlloc(lower,upper,radius,dir,sweep,length,
                separate?RoadSolids:Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(MeasurePatrol){
                double ms=Time.realtimeSinceStartupAsDouble-mark;
                footSweeps++;footSweepCost+=ms;
                if(ms>.001&&FieldTrace.Timing&&Time.frameCount>=nextSlowCast){
                    nextSlowCast=Time.frameCount+48;
                    string first=n>0?sweep[0].collider.name+"@"+sweep[0].collider.transform.parent?.name:"none";
                    string other=n>1?sweep[n-1].collider.name:"none";
                    FieldTrace.Record($"CAST frame={Time.frameCount} ms={1000*ms:F2} at={p:F1} distance={length:F2} n={n} first={first} last={other}");
                }
            }
            if(reject)repeatTime+=Time.realtimeSinceStartupAsDouble-sampled;
            if(n==sweep.Length)return DenyFoot(FootStop.Full);
            for(int i=0;i<n;i++){
                var c=sweep[i].collider;
                if(sweep[i].distance<.001f&&Vector3.Dot(sweep[i].normal,dir)>=-.01f)continue;
                if(sweep[i].distance==0&&(LeavingBox(c,p,dir)||LeavingMesh(c,p,lower,upper,radius,dir,length)))continue;
                if(!c.GetComponentInParent<ValleyCharacterDemo>()&&!c.GetComponentInParent<ValleyPlayer>())return DenyFoot(FootStop.Body,c,sweep[i].distance);
            }
            if(separate&&!RoadSkinClear(lower,upper,radius,dir,length))return DenyFoot(FootStop.Surface);
            if(reject&&panelErrors++<6)FieldTrace.Record($"PANEL-MISS frame={Time.frameCount} at={p:F2} dir={dir:F2} reach={length:F2}");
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
            shortcutDelay=0;pendingEdge=shortcutCursor=footProbe=0;
            remainingNodes=stale>1?320:180;
        }

        // Retain the in-progress node as well as its frontier. Testing all
        // eight edges before yielding caused stalls in dense triangle meshes.
        Vector2Int pendingCell;
        int pendingEdge,shortcutCursor,footProbe;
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
            while(remainingNodes>0&&(pendingEdge!=0||frontier.Count>0)){
                if(pendingEdge==0){
                    int pick=0;
                    float min=float.PositiveInfinity;
                    for(int i=0;i<frontier.Count;i++){
                        float score=nodes[frontier[i]].estimate;
                        if(score<min){pick=i;min=score;}
                    }
                    pendingCell=frontier[pick];frontier.RemoveAt(pick);
                    var node=nodes[pendingCell];node.closed=true;nodes[pendingCell]=node;
                    float h=DistanceXZ(node.point,goal);
                    if(h<nearest){best=pendingCell;nearest=h;}
                    if(h<.68f)break;
                }
                var key=pendingCell;
                var cur=nodes[key];
                int resume=pendingEdge;
                for(int edge=resume;edge<9;edge++){
                    if(edge==4)continue;
                    if(edge>resume&&Time.realtimeSinceStartupAsDouble>=deadline){
                        pendingEdge=edge;closestNode=best;return;
                    }
                    int x=edge/3-1,z=edge%3-1;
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
                pendingEdge=0;
                remainingNodes--;
                if(Time.realtimeSinceStartupAsDouble>=deadline&&remainingNodes>0&&frontier.Count>0){
                    closestNode=best;
                    return;
                }
            }
            FinishPlan(start,goal,best);
        }

        void FinishPlan(Vector3 start,Vector3 goal,Vector2Int best)
        {
            remainingNodes=pendingEdge=0;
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

        // When one cast already exhausts the frame slice, a full search can
        // outlive the retry clock. Do not throw away every checked edge when
        // the stationary clock fires. Close the current frontier and follow
        // the safe prefix, with the normal per-step collision/floor checks.
        bool FollowPrefix(Vector3 at,Vector3 goal)
        {
            if(arena||!armed||remainingNodes<=0||path.Count!=0||nodes.Count<3||
                DistanceXZ(at,planOrigin)>.47f||Mathf.Abs(at.y-planOrigin.y)>.36f||
                DistanceXZ(goal,routeGoal)>3)return false;
            var best=closestNode;
            float near=nearest;
            // Include reached, unexpanded cells. Each has passed the same
            // landing, clearance, bank and restriction tests as a closed cell.
            foreach(var key in frontier){
                float d=DistanceXZ(nodes[key].point,routeGoal);
                if(d<near){best=key;near=d;}
            }
            FinishPlan(planOrigin,routeGoal,best);
            if(path.Count==0)return false;
            if(FieldTrace.Timing)FieldTrace.Record($"PREFIX frame={Time.frameCount} actor={rosterOrder} count={path.Count} reach={DistanceXZ(at,path[0]):F2} explored={nodes.Count}");
            retry=.58f;stationary=0;footScan=0;shortcutDelay=.09f;
            return true;
        }

        // Cut corners only after sweeping the entire shortcut on the actual ground.
        // Do not skip a dry detour if the straight line would require swimming.
        bool RunLine(Vector3 from,Vector3 to,double deadline){
            float length=DistanceXZ(from,to);
            int steps=Mathf.CeilToInt(length/.8f);
            var foot=from;
            for(int i=1;i<=steps;i++){
                if(Time.realtimeSinceStartupAsDouble>=deadline||
                    !Landing(foot,Vector3.Lerp(from,to,i/(float)steps),out var next)||
                    guide.world.Map.RiverAbove(next+Vector3.up*.24f)||
                    guide.StrategicView&&guide.StrategicView.Restricted(next,Opposition))return false;
                foot=next;
            }
            return Mathf.Abs(foot.y-to.y)<.52f;
        }

        internal int Shortcuts {get;private set;}
        void TrimWalk(Vector3 at){
            double deadline=Time.realtimeSinceStartupAsDouble+.00065;
            int count=Mathf.Min(6,path.Count-1);
            for(int step=0;step<count;step++){
                // Only accept a shortcut after the complete sweep. When time
                // runs out keep the old route and try a shorter leg next.
                int i=path.Count-1-count+shortcutCursor%count;
                shortcutCursor=(shortcutCursor+1)%count;
                if(RunLine(at,path[i],deadline)){
                    path.RemoveRange(i+1,path.Count-i-1);
                    Shortcuts++;shortcutCursor=0;break;
                }
                if(Time.realtimeSinceStartupAsDouble>=deadline)break;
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
            double until=Time.realtimeSinceStartupAsDouble+.00085;
            int first=footProbe;
            footProbe=0;
            for(int step=0;step<FootAngles.Length;step++){
                int slot=step==0?0:1+(step-1+first)%(FootAngles.Length-1);
                // Always keep the straight-ahead safety check and at least
                // one avoidance candidate. Resume with the next bend if busy.
                if(step>1&&Time.realtimeSinceStartupAsDouble>=until){
                    footProbe=slot-1;footScan=.045f;break;
                }
                int turn=FootAngles[slot];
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
        int footSweeps;
        double footSweepCost;
        Vector3 Route(Vector3 at,Vector3 goal,float dt){
            if(!MeasurePatrol)return WalkRoute(at,goal,dt);
            footSweeps=0;footSweepCost=0;
            double start=Time.realtimeSinceStartupAsDouble;
            int plans=PlanSlices;
            var heading=WalkRoute(at,goal,dt);
            double elapsed=Time.realtimeSinceStartupAsDouble-start;
            if(elapsed>.002)FieldTrace.Record($"WALKPLAN frame={Time.frameCount} slot={rosterOrder} ms={elapsed*1000:F2} sweep={footSweepCost*1000:F2}/{footSweeps} plan={plans!=PlanSlices} remaining={remainingNodes} path={path.Count} stuck={stationary:F2} position={at}");
            return heading;
        }
        Vector3 WalkRoute(Vector3 at,Vector3 goal,float dt)
        {
            retry-=dt;
            float distance=DistanceXZ(at,goal);
            if(distance>16&&distance>lastDistance-.01f)stale=Mathf.Min(3,stale+dt);
            else stale=Mathf.Max(0,stale-dt*.6f);
            lastDistance=distance;
            if(DistanceXZ(at,progress)>.22f){progress=at;stationary=0;blocked=Vector3.zero;}
            else stationary+=dt;
            bool stuck=stationary>.55f;
            if((stuck||retry<0)&&FollowPrefix(at,goal))stuck=false;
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
