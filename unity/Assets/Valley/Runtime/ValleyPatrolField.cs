using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer {
        internal Vector3 RoadVelocity=>Car?Car.transform.forward*Car.Speed:
            Bicycle?Bicycle.Body.linearVelocity:body&&body.enabled?body.velocity:Vector3.zero;
    }

    internal sealed partial class ValleyCharacterDemo
    {
        // Preview curved lanes from the tyre contact plane. Keep the previous
        // choice briefly so small changes in the target don't cause a slalom.
        static readonly float[] LaneAngles={0,14,-14,30,-30,54,-54,82,-82,115,-115};
        float laneAge,laneLimit,laneClear,laneAngle,crestSpeed2;
        static int scanFrame=-1,scanCount;
        int lastLaneFrame=-1,lastLaneRequest=-3;
        bool ScanTurn(float speed){
            if(fullRatePlanning)return true;
            int frame=Time.frameCount;
            if(scanFrame!=frame){scanFrame=frame;scanCount=0;}
            // Stagger clear-road refreshes across four phases. Bring tight
            // corners forward, but never spend multiple full scans for one
            // rider during the same display frame's physics catch-up ticks.
            if(lastLaneFrame==frame)return false;
            lastLaneRequest=frame;
            bool tight=laneClear<=2.1f+speed*.27f+speed*speed/8;
            if(!tight&&laneAge>-.032f&&((frame+rosterOrder*3)&3)!=0)return false;
            // Preserve a second slot for an urgent or late rider. Oldest
            // requests outrank fresh ones once several riders slow together.
            if(scanCount>=2||scanCount>0&&!tight&&laneAge>-.06f)return false;
            if(scanCount==0){
                foreach(var other in guide.rivals){
                    if(!other||other==this||!other.patrolBike||other.Fallen||
                       other.lastLaneRequest<frame-1||other.lastLaneFrame==frame||other.laneAge>=Mathf.Min(-.06f,laneAge-.015f)||
                       other.patrolBike.Dismounting||!other.patrolBike.Ready||Time.time<other.backUntil)continue;
                    return false;
                }
            }
            scanCount++;lastLaneFrame=frame;return true;
        }
        Vector3 laneHeading;
        internal int LaneScans {get;private set;}
        internal int Avoided {get;private set;}

        readonly RaycastHit[] laneHits=new RaycastHit[64];
        float backUntil,backCooldown,backTurn,backProbe;
        Vector3 reverseStart,reverseAxis;
        bool loggedReverse,shortPush;
        Vector3 shortOrigin;
        void StartBackCheck(ValleyBicycle bike,Vector3 forward){
            backProbe=0;loggedReverse=shortPush=false;
            reverseStart=bike.transform.position;reverseAxis=forward;
        }
        bool CanBackStep(ValleyBicycle bike,Vector3 forward,bool allowShort=false){
            if(!CycleGround(bike.transform.position,out var rear))return false;
            // A .72 m/s foot push travels .065 m per rear probe. Cover the
            // rear wheel, reaction and stopping room on both ground samples.
            // The swept body extends a further .65 m beyond that point.
            float range=bike.Body.linearVelocity.sqrMagnitude>1?1.45f:.94f;
            float clear=LaneDistance(rear.point,-forward,0,1,range,out _);
            if(!shortPush&&clear>=range-.01f)return true;
            // The full second ground interval may be closed but the first
            // capsule still swept .68 m plus the wheel margin. One foot
            // push only, with tighter probes and a quarter-metre travel cap.
            if(!allowShort||clear<.679f||bike.Body.linearVelocity.sqrMagnitude>.64f)return false;
            if(!shortPush){
                if(blockedRide<1||bike.Body.linearVelocity.sqrMagnitude>.16f)return false;
                shortPush=true;
                shortOrigin=bike.transform.position;
                backUntil=Mathf.Min(backUntil,Time.time+1.25f);
                FieldTrace.Note(this,"cycleShortPush");
            }
            backProbe=.04f;
            return (bike.transform.position-shortOrigin).sqrMagnitude<.25f*.25f;
        }
        bool BackStep(float dt,ValleyBicycle bike,Vector3 forward){
            // At 0.72 m/s, a rear scan covers well over one tenth of a
            // second. Recheck earlier if sliding. Skip forward planning
            // during this manoeuvre and replan as soon as it ends.
            laneAge=laneClear=0;
            if((backProbe-=dt)<=0){
                backProbe=bike.Body.linearVelocity.sqrMagnitude>1?0:.09f;
                if(!loggedReverse&&Vector3.Dot(reverseStart-bike.transform.position,reverseAxis)>.5f){
                    loggedReverse=true;
                    FieldTrace.Note(this,"cycleBackMoved");
                }
                if(!CanBackStep(bike,forward,true)){
                    backUntil=backProbe=0;
                    bike.Input(0,0,false,true,false,false);
                    bool moved=shortPush&&(bike.transform.position-shortOrigin).sqrMagnitude>.12f*.12f;
                    // The first emergency stop often precedes eligibility
                    // for a short foot push. Release the long turn cooldown
                    // only when the bicycle never moved and is still stable.
                    // Recheck both ground and rear clearance on the retry.
                    if(!shortPush&&cycleExitRetry<=0&&blockedRide<1.55f&&bike.transform.up.y>.82f&&
                       (bike.transform.position-reverseStart).sqrMagnitude<.08f*.08f&&
                       bike.Body.linearVelocity.sqrMagnitude<.16f)
                        backCooldown=Mathf.Min(backCooldown,Time.time+1.1f);
                    FieldTrace.Note(this,moved?"cycleShortMoved":"cycleRearClosed");
                    return false;
                }
            }
            bike.Input(0,backTurn,true,false,false,false);
            return true;
        }
        internal int CombatScans {get;private set;}
        double groundMs,sweepMs;
        int groundChecks,sweepChecks,laneCursor;
        bool CycleGround(Vector3 pos,out RaycastHit ground){
            if(!MeasurePatrol)return GroundSample(pos,out ground);
            double start=Time.realtimeSinceStartupAsDouble;
            bool ok=GroundSample(pos,out ground);
            groundMs+=Time.realtimeSinceStartupAsDouble-start;
            groundChecks++;
            return ok;
        }
        bool GroundSample(Vector3 pos,out RaycastHit ground){
            ground=default;
            int count=Physics.RaycastNonAlloc(pos+Vector3.up*.78f,Vector3.down,laneHits,1.67f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==laneHits.Length)return false;
            float min=2;
            for(int i=0;i<count;i++){
                var hit=laneHits[i];
                if(hit.distance>=min)continue;
                var c=hit.collider;
                if(c==patrolCollider||c.transform.IsChildOf(patrolBike.transform)||c.GetComponentInParent<ValleyCharacterDemo>()==this)continue;
                min=hit.distance;ground=hit;
            }
            return min<2&&ground.normal.y>.89f;
        }

        bool CycleClear(Vector3 from,Vector3 to,float padding=0){
            if(!MeasurePatrol)return SweepCycle(from,to,padding);
            double start=Time.realtimeSinceStartupAsDouble;
            bool ok=SweepCycle(from,to,padding);
            sweepMs+=Time.realtimeSinceStartupAsDouble-start;
            sweepChecks++;
            return ok;
        }
        BoxCollider laneObstacle,turnObstacle;
        Vector3 turnCorner,turnNormal;
        float turnExpiry;
        // A long clear lane alongside a wall can point back into it on
        // the next scan. Use the nearer end of a crosswise wall as a
        // steering target until the front wheel is past it. This is only
        // a hint: all candidate arcs must still pass ground and body tests.
        bool CornerHeading(Vector3 at,Vector3 forward,float speed,ref float desired){
            if(!turnObstacle||!turnObstacle.enabled||!turnObstacle.gameObject.activeInHierarchy||
               Time.time>=turnExpiry||Vector3.Dot(turnCorner-at,turnNormal)<.23f||
               Vector3.Dot(turnNormal,forward)<.1f)turnObstacle=null;
            if(!turnObstacle&&laneObstacle&&!laneObstacle.attachedRigidbody){
                var box=laneObstacle;
                var size=Vector3.Scale(box.size,box.transform.lossyScale);
                float w=Mathf.Abs(size.x),d=Mathf.Abs(size.z);
                float depth=Mathf.Min(w,d),width=Mathf.Max(w,d);
                if(depth>1.35f||width<1.15f||Mathf.Abs(size.y)<.55f)return false;
                var n=Vector3.ProjectOnPlane(d<w?box.transform.forward:box.transform.right,Vector3.up).normalized;
                if(Vector3.Dot(n,forward)<0)n=-n;
                if(Vector3.Dot(n,forward)<.54f)return false;
                var centre=box.transform.TransformPoint(box.center);
                var right=Vector3.Cross(Vector3.up,n);
                float near=Vector3.Dot(centre-at,n)-depth*.5f;
                float offset=Vector3.Dot(centre-at,right);
                if(near<.18f||near>9||Mathf.Abs(offset)-width*.5f>.55f)return false;
                float sign=offset<0?1:-1;
                var corner=centre+right*(sign*(width*.5f+.98f))-n*(depth*.5f);
                if(Mathf.Abs(Vector3.Dot(corner-at,right))>4.4f)return false;
                turnObstacle=box;turnCorner=corner;turnNormal=n;
                turnExpiry=Time.time+Mathf.Clamp(near/Mathf.Max(1.2f,speed)+1.45f,2.2f,5.5f);
            }
            if(!turnObstacle)return false;
            var delta=Vector3.ProjectOnPlane(turnCorner-at,Vector3.up);
            float gap=Vector3.Dot(delta,turnNormal);
            // Aim the tangent farther through the turn than a direct bearing.
            // At the corner align the wheels with the onward corridor.
            var through=delta+turnNormal*Mathf.Max(0,1.85f-gap);
            desired=Mathf.Clamp(Vector3.SignedAngle(forward,through,Vector3.up)*1.68f,-91,91);
            return true;
        }
        static readonly bool compareLanes=HasLaneFlag("--test-lanes");
        static readonly bool laneBoxes=compareLanes||HasLaneFlag("--lane-boxes");
        static bool HasLaneFlag(string key)=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),key)>=0;
        static int laneTests,laneSkips,laneMismatch,laneOverflow;
        static double boundsCost,emptyLaneCost,fullLaneCost;
        static readonly bool laneInside=compareLanes||HasLaneFlag("--lane-inner");
        static int caughtLane,innerTests,innerErrors,innerBoxes,ownWheel,clutter,gradeBoxes;
        static double innerTime,innerCost;
        // Match the full cast buffer. The tyre hit meshes have independent
        // kinematic bodies. Their hierarchy still belongs to this bicycle.
        readonly Collider[] laneBounds=new Collider[64];
        static readonly bool auditTyres=HasLaneFlag("--tyre-audit");
        static readonly bool filterTyres=auditTyres||HasLaneFlag("--tyre-filter");
        static int tyreTests,tyreMasked,tyreFull,tyreOwn,tyreMismatch,tyreAtLimit,tyreBoxError;
        static double tyreProbe,tyreBefore,tyreAfter,tyreOther;

        internal static void FinishLaneTests(){
            FinishRoadTests();
            if(sampleLanes)Debug.Log($"LANE-SAMPLES count={costlyLanes} totalMs={1000*laneSlowSeconds:F1} sampled={laneReadings}");
            if(filterTyres)Debug.Log($"LANE-TYRES n={tyreTests} skips={tyreMasked} own={tyreOwn} overflow={tyreFull} mismatch={tyreMismatch} limits={tyreAtLimit} target={tyreBoxError} checkMs={tyreProbe*1000:F2} beforeMs={tyreBefore*1000:F2} afterMs={tyreAfter*1000:F2} otherMs={tyreOther*1000:F2}");
            if(!laneBoxes)return;
            Debug.Log($"LANE-INNER tests={innerTests} block={caughtLane} errors={innerErrors} queryMs={innerTime*1000:F2} avoidedMs={innerCost*1000:F2} boxes={innerBoxes} ownWheel={ownWheel} other={clutter} ground={gradeBoxes}");
            Debug.Log($"LANE-TEST n={laneTests} empty={laneSkips} errors={laneMismatch} overflow={laneOverflow} bounds={boundsCost*1000:F2} avoided={emptyLaneCost*1000:F2} full={fullLaneCost*1000:F2}");
        }
        bool LaneIsEmpty(Vector3 from,Vector3 dir,float length,float radius,float scale){
            // Enclose the complete tyre-to-shoulder sweep in a box aligned
            // with the slope. Project the vertical segment onto its two axes.
            // Every ambiguous result still uses the original moving capsule.
            if(Mathf.Abs(dir.y)>.97f||dir.sqrMagnitude<.99f)return false;
            float half=.385f*scale;
            var centre=from+Vector3.up*(.975f*scale)+dir*(length*.5f);
            var extent=new Vector3(0,half*Mathf.Sqrt(Mathf.Max(0,1-dir.y*dir.y)),
                length*.5f+half*Mathf.Abs(dir.y))+Vector3.one*(radius+.002f);
            int count=Physics.OverlapBoxNonAlloc(centre,extent,laneBounds,Quaternion.LookRotation(dir),
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==laneBounds.Length){if(MeasurePatrol)laneOverflow++;return false;}
            for(int i=0;i<count;i++){
                var c=laneBounds[i];
                if(c==patrolCollider||patrolBike&&c.attachedRigidbody==patrolBike.Body)continue;
                if(patrolBike&&c.transform.IsChildOf(patrolBike.transform)){
                    if(MeasurePatrol)ownWheel++;
                    continue;
                }
                if(c.GetComponentInParent<ValleyCharacterDemo>()==this)continue;
                if(MeasurePatrol){
                    if(c is TerrainCollider||c is MeshCollider mesh&&!mesh.convex)gradeBoxes++;
                    else if(c is BoxCollider)innerBoxes++;
                    else clutter++;
                }
                return false;
            }
            return true;
        }
        // Any solid primitive intersecting an interior ball also blocks the
        // exact sweep. Never infer a hit on a one-sided mesh from an overlap.
        bool LaneInside(Vector3 from,Vector3 dir,float length,float radius,float scale,out BoxCollider wall){
            wall=null;
            if(dir.sqrMagnitude<.99f)return false;
            var offset=from+dir*(.5f*length);
            int n=Physics.OverlapCapsuleNonAlloc(offset+Vector3.up*(.59f*scale),
                offset+Vector3.up*(1.36f*scale),radius-.004f,laneBounds,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==laneBounds.Length)return false;
            for(int i=0;i<n;i++){
                var c=laneBounds[i];
                if(c is not (BoxCollider or SphereCollider or CapsuleCollider))continue;
                if(c==patrolCollider||patrolBike&&(c.attachedRigidbody==patrolBike.Body||
                    c.transform.IsChildOf(patrolBike.transform))||c.GetComponentInParent<ValleyCharacterDemo>()==this)continue;
                wall=c as BoxCollider;
                return true;
            }
            return false;
        }

        bool SweepCycle(Vector3 from,Vector3 to,float padding){
            var d=to-from;
            float scale=ValleyBicycle.Fit168?ValleyNajin.ChildScale:1f;
            float length=d.magnitude+.18f;
            var dir=d.normalized;
            float radius=.47f*scale+padding;
            if(!laneBoxes)return SweepCycleFull(from,dir,length,radius,scale);
            double start=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            bool empty=LaneIsEmpty(from,dir,length,radius,scale);
            double stop=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            if(MeasurePatrol){laneTests++;boundsCost+=stop-start;if(empty)laneSkips++;}
            if(empty&&!compareLanes)return true;
            bool blocked=false;
            if(laneInside&&!empty){
                blocked=LaneInside(from,dir,length,radius,scale,out var wall);
                if(MeasurePatrol){
                    innerTests++;
                    double now=Time.realtimeSinceStartupAsDouble;
                    innerTime+=now-stop;stop=now;
                    if(blocked)caughtLane++;
                }
                if(blocked&&!compareLanes){laneObstacle=wall;return false;}
            }
            bool free=SweepCycleFull(from,dir,length,radius,scale);
            if(MeasurePatrol){
                double work=Time.realtimeSinceStartupAsDouble-stop;
                fullLaneCost+=work;if(empty)emptyLaneCost+=work;
                if(blocked)innerCost+=work;
            }
            if(blocked&&free&&innerErrors++<6)FieldTrace.Record($"LANE-EXTRA frame={Time.frameCount} at={from:F2} to={to:F2} pad={padding:F3}");
            if(empty&&!free&&laneMismatch++<6)FieldTrace.Record($"LANE-MISS frame={Time.frameCount} at={from:F2} to={to:F2} pad={padding:F3}");
            return free;
        }
        // Layer 27 is projectile geometry, including the rider's own dense
        // non-convex tyre shells. Its kinematic query bodies are separate
        // from the bicycle frame. Preserve all layers if a foreign proxy
        // could occur anywhere along the sweep or if the list is full.
        bool OnlyOwnProxies(Vector3 start,Vector3 dir,float length,float radius,float scale){
            var h=.385f*scale;
            var centre=start+Vector3.up*(.975f*scale)+dir*(length*.5f);
            var size=new Vector3(Mathf.Abs(dir.x),Mathf.Abs(dir.y),Mathf.Abs(dir.z))*(length*.5f);
            size+=Vector3.up*h+Vector3.one*(radius+.008f);
            int n=Physics.OverlapBoxNonAlloc(centre,size,laneBounds,Quaternion.identity,1<<27,QueryTriggerInteraction.Ignore);
            if(n==laneBounds.Length){if(MeasurePatrol)tyreFull++;return false;}
            if(n==0)return true;
            var frame=patrolBike.transform;
            for(int i=0;i<n;i++)if(!laneBounds[i].transform.IsChildOf(frame))return false;
            if(MeasurePatrol)tyreOwn++;
            return true;
        }

        bool SweepCycleFull(Vector3 from,Vector3 dir,float length,float radius,float scale){
            const int all=Physics.DefaultRaycastLayers;
            if(useRoadSkin&&patrolBike&&!filterTyres&&!sampleLanes){
                if(!CastLane(from,dir,length,radius,scale,RoadSolids,out _))return false;
                return RoadSkinClear(from+Vector3.up*(.59f*scale),from+Vector3.up*(1.36f*scale),radius,dir,length,patrolBike);
            }
            if(!filterTyres||!patrolBike)return CastLane(from,dir,length,radius,scale,all,out _);
            double t=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            bool own=OnlyOwnProxies(from,dir,length,radius,scale);
            double check=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            var saved=laneObstacle;
            bool free=CastLane(from,dir,length,radius,scale,own?all&~(1<<27):all,out var count);
            if(MeasurePatrol){
                tyreTests++;tyreProbe+=check-t;
                if(count==laneHits.Length)tyreAtLimit++;
                if(own){tyreAfter+=Time.realtimeSinceStartupAsDouble-check;tyreMasked++;}
                else tyreOther+=Time.realtimeSinceStartupAsDouble-check;
            }
            if(!own||!auditTyres)return free;
            var masked=laneObstacle;
            laneObstacle=saved;
            double again=Time.realtimeSinceStartupAsDouble;
            bool before=CastLane(from,dir,length,radius,scale,all,out var actual);
            tyreBefore+=Time.realtimeSinceStartupAsDouble-again;
            if(masked!=laneObstacle)tyreBoxError++;
            if(free!=before&&tyreMismatch++<5)
                FieldTrace.Record($"LANE-TYRE-DIFF frame={Time.frameCount} position={from:F2} masked={count} all={actual} old={before}");
            return before;
        }
        // Development trace only. Compare the same sweep on the two
        // disjoint sets of colliders without changing the caller's hit list.
        static readonly bool sampleLanes=HasLaneFlag("--sample-lanes");
        static int laneReadings;
        static double laneSlowSeconds;
        static int costlyLanes;
        static RaycastHit[] traceLaneHits;
        void SampleSweep(Vector3 from,Vector3 dir,float length,float radius,float scale,int mask,int count,double seconds){
            if(seconds<.00055)return;
            laneSlowSeconds+=seconds;
            int serial=++costlyLanes;
            if(laneReadings>192&&serial%32!=0)return;
            if(laneReadings>=448)return;
            laneReadings++;
            traceLaneHits??=new RaycastHit[64];
            double Split(int layers,out int hits){
                double begin=Time.realtimeSinceStartupAsDouble;
                hits=Physics.CapsuleCastNonAlloc(from+Vector3.up*(.59f*scale),from+Vector3.up*(1.36f*scale),radius,
                    dir,traceLaneHits,length,layers,QueryTriggerInteraction.Ignore);
                return (Time.realtimeSinceStartupAsDouble-begin)*1000;
            }
            var detail=Split(mask&(1<<27),out int precise);
            var scene=Split(mask&~(1<<27),out int without);
            var replay=Split(mask,out int repeat);
            var centre=from+Vector3.up*(.975f*scale)+dir*(length*.5f);
            var size=new Vector3(Mathf.Abs(dir.x),Mathf.Abs(dir.y),Mathf.Abs(dir.z))*(length*.5f);
            size+=Vector3.up*(.385f*scale)+Vector3.one*(radius+.008f);
            int n=Physics.OverlapBoxNonAlloc(centre,size,laneBounds,Quaternion.identity,mask,QueryTriggerInteraction.Ignore);
            int own=0,other=0,triangles=0,meshes=0;
            string name="-";
            for(int j=0;j<n;j++){
                var c=laneBounds[j];
                if(patrolBike&&c.transform.IsChildOf(patrolBike.transform))own++;
                else if(c.gameObject.layer==27)other++;
                if(c is not MeshCollider m||!m.sharedMesh||m.sharedMesh.subMeshCount<1)continue;
                meshes++;
                int tris=(int)m.sharedMesh.GetIndexCount(0)/3;
                if(tris<=triangles)continue;
                triangles=tris;
                name=m.sharedMesh.name.Replace(' ','_');
            }
            FieldTrace.Record($"LANE-PROFILE i={serial} frame={Time.frameCount} ms={seconds*1000:F3} count={count} detail={detail:F3} precise={precise} scene={scene:F3} without={without} again={replay:F3} repeat={repeat} candidates={n} own={own} other={other} meshes={meshes} tris={triangles} peak={name} at={from:F1}");
        }
        bool CastLane(Vector3 from,Vector3 dir,float length,float radius,float scale,int mask,out int count){
            double stamp=sampleLanes?Time.realtimeSinceStartupAsDouble:0;
            // Protect the tyre from low stones as well as the handlebars and rider.
            count=Physics.CapsuleCastNonAlloc(from+Vector3.up*(.59f*scale),from+Vector3.up*(1.36f*scale),radius,
                dir,laneHits,length,mask,QueryTriggerInteraction.Ignore);
            if(sampleLanes)SampleSweep(from,dir,length,radius,scale,mask,count,Time.realtimeSinceStartupAsDouble-stamp);
            if(count==laneHits.Length)return false;
            for(int i=0;i<count;i++){
                var c=laneHits[i].collider;
                if(c==patrolCollider||patrolBike&&c.attachedRigidbody==patrolBike.Body)continue;
                if(c.GetComponentInParent<ValleyCharacterDemo>()==this)continue;
                if(c.transform.IsChildOf(patrolBike.transform))continue;
                laneObstacle=c as BoxCollider;
                return false;
            }
            return true;
        }

        struct LaneMark { internal Vector3 point; internal float distance,danger; }
        readonly LaneMark[] laneMarks=new LaneMark[6];

        // Only group distant sweeps. The widened sweep contains each original
        // tyre-to-shoulder capsule including its 18 cm look-ahead. A tight
        // curve or a positive broad test falls back to the individual casts.
        bool LaneSpan(int end){
            var start=laneMarks[0].point;
            var span=laneMarks[end].point-start;
            float length=span.magnitude;
            if(length<.05f)return false;
            var axis=span/length;
            float Error(Vector3 p){
                var d=p-start;
                return (d-axis*Mathf.Clamp(Vector3.Dot(d,axis),0,length+.18f)).sqrMagnitude;
            }
            float pad2=0;
            for(int i=1;i<=end;i++){
                var p=laneMarks[i].point;
                var tip=p+(p-laneMarks[i-1].point).normalized*.18f;
                pad2=Mathf.Max(pad2,Mathf.Max(Error(p),Error(tip)));
                if(pad2>.0025f)return false;
            }
            return CycleClear(start,laneMarks[end].point,Mathf.Sqrt(pad2)+.0001f);
        }
        int SafeEnd(int end){
            if(end>1&&LaneSpan(end))return end;
            for(int i=1;i<=end;i++)if(!CycleClear(laneMarks[i-1].point,laneMarks[i].point))return i-1;
            return end;
        }

        // A completed short scan can be extended on exactly the same
        // heading in this call. Never reuse a previous frame's samples,
        // or continue beyond a failed wheel/handlebar sweep.
        struct LaneSpanState {
            internal Vector3 end;
            internal float distance,danger,grade,spacing,crest2;
        }
        float LaneDistance(Vector3 start,Vector3 forward,float bend,float arc,float horizon,out float risk){
            var span=default(LaneSpanState);
            return ProbeLane(start,forward,bend,arc,horizon,out risk,ref span);
        }
        float ProbeLane(Vector3 start,Vector3 forward,float bend,float arc,float horizon,out float risk,ref LaneSpanState span){
            float run=span.distance;
            var at=run>0?span.end:start;
            risk=span.danger;
            var map=guide.world.Map;
            laneMarks[0]=new LaneMark{point=at,distance=run,danger=risk};
            int mark=0;
            while(run<horizon-.01f){
                float step=Mathf.Min(run<3?.68f:run>17?2.16f:1.12f,horizon-run);
                var dir=Quaternion.AngleAxis(bend*Mathf.Min(1,(run+.5f*step)/arc),Vector3.up)*forward;
                if(!CycleGround(at+dir*step,out var surface))break;
                var p=surface.point;
                // Long probes on an 8% ramp rise by 17 cm. A matching
                // road normal explains that rise, unlike a flat-topped kerb.
                float rise=p.y-at.y;
                float grade=Mathf.Abs(rise)/step;
                float ramp=-Vector3.Dot(surface.normal,dir)*step/Mathf.Max(.6f,surface.normal.y);
                bool ledge=Mathf.Abs(rise)>.16f&&Mathf.Abs(rise-ramp)>.16f;
                if(grade>.38f||ledge||!map.Walkable(p)||map.RiverAbove(p+Vector3.up*(ValleyWeather.Storm?.015f:.09f))||
                    guide.StrategicView&&guide.StrategicView.Restricted(p,Opposition))break;
                float camber=Mathf.Abs(Vector3.Dot(surface.normal,Vector3.Cross(Vector3.up,dir)));
                if(camber>.32f)break;
                var bank=surface.collider.GetComponent<ValleySurface>();
                bool paved=bank&&(bank.bank is "asphalt" or "outdoorPath");
                risk+=step*(grade*.85f+camber*1.6f+(paved?0:.09f));
                if(roadPilot){
                    // A constant hill has no crest. At a sudden decrease
                    // in slope, v²/r must leave weight on the tyres. Allow
                    // for the distance available to brake before that point.
                    float current=rise/step;
                    float previous=run>0?span.grade:patrolBike.Motion.Grade;
                    float change=previous-current;
                    if(change>.105f&&(previous>.05f||current<-.09f)){
                        float radius=Mathf.Max(.68f,(span.spacing+step)*.5f)/change;
                        float bound=7.4f*radius+(ValleyWeather.Storm?5.4f:8.2f)*Mathf.Max(0,run-1.2f);
                        if(span.crest2<=0||bound<span.crest2)span.crest2=bound;
                    }
                    span.grade=current;span.spacing=step;
                }
                at=p;run+=step;
                laneMarks[++mark]=new LaneMark{point=p,distance=run,danger=risk};
                if(mark<5&&run>2.1f&&!fullRatePlanning)continue;
                int safe=SafeEnd(mark);
                if(safe<mark){risk=laneMarks[safe].danger;return laneMarks[safe].distance;}
                laneMarks[0]=laneMarks[mark];mark=0;
            }
            if(mark>0){
                int safe=SafeEnd(mark);
                risk=laneMarks[safe].danger;
                if(safe<mark)return laneMarks[safe].distance;
            }
            span.distance=run;span.end=at;span.danger=risk;
            return run;
        }

        void ScanLanes(Vector3 at,Vector3 forward,Vector3 target,float speed,bool fighting){
            using var sampledCost=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Actor.CyclePlan"):default;
            LaneScans++;
            if(fighting)CombatScans++;
            float horizon=Mathf.Clamp(6+speed*1.14f,7,17);
            float arc=Mathf.Clamp(2.7f+speed*.48f,3,7);
            float desired=Vector3.SignedAngle(forward,target,Vector3.up);
            if(dispatchSite!=null)dispatchBearing=desired;
            float best=float.NegativeInfinity,straight=0,chosen=0,clear=0,difficulty=0;
            // Score the direct lane and the target bend first. Once a lane
            // beats the theoretical score of an untested arc, skip its casts.
            int tested=0;
            double until=Time.realtimeSinceStartupAsDouble+.00165;
            // Always resolve the near straight path. Spread further alternate
            // arcs over successive scans. Re-evaluate from the current pose
            // instead of trusting a saved hit after the bicycle has moved.
            laneObstacle=null;
            bool cornering=false;
            var selected=default(LaneSpanState);
            int begin=fullRatePlanning?0:laneCursor;
            laneCursor=0;
            for(int i=0;i<=LaneAngles.Length;i++){
                int choice=i==0?0:1+(i-1+begin)%LaneAngles.Length;
                if(!fullRatePlanning&&tested>=4&&clear>=horizon-.01f&&straight>arc)break;
                float turn=choice==1?Mathf.Clamp(desired,-100,100):LaneAngles[choice==0?0:choice-1];
                if(choice==1&&Mathf.Abs(turn)<2)continue;
                if(!fullRatePlanning&&i>0){
                    float bound=Mathf.Min(horizon,arc+1)*2.1f+horizon*.56f
                       -Mathf.Abs(Mathf.DeltaAngle(turn,desired))*.075f
                       -Mathf.Abs(turn)*(.012f+speed*.002f)-Mathf.Abs(turn-laneAngle)*.012f;
                    if(bound<=best)continue;
                    if(tested>=2&&Time.realtimeSinceStartupAsDouble>=until){
                        if(clear<arc+1){
                            laneCursor=choice-1;
                            laneAge=Mathf.Min(laneAge,.04f);
                        }
                        break;
                    }
                }
                tested++;
                var span=default(LaneSpanState);
                float length=ProbeLane(at,forward,turn,arc,horizon,out float risk,ref span);
                // The continuous wheel tests still decide clearance. Prefer a
                // lane with a clear view ahead of the rider's eyes when possible.
                if(length>2&&ValleyQuarter.Live){
                    var along=Quaternion.AngleAxis(turn*Mathf.Min(.85f,length/(2*arc)),Vector3.up)*forward;
                    var eye=at+Vector3.up*1.22f;
                    risk+=Mathf.Min(length*.27f,3.2f)*ValleyStrategicView.CanopyLoss(eye,eye+along*length);
                }
                if(i==0){
                    straight=length;
                    if(length>=horizon-.01f)laneObstacle=null;
                    cornering=CornerHeading(at,forward,speed,ref desired);
                    // When the reserved launch strip remains clear, clear
                    // the rack before turning across the other departures.
                    bool roll=cruising&&dispatchSite!=null&&!cornering&&
                        Mathf.Abs(desired)<68&&risk<length*.21f;
                    if(length>=horizon-.01f&&(roll||Mathf.Abs(desired)<3&&risk<length*.12f)){
                        clear=length;difficulty=risk/length;selected=span;break;
                    }
                }
                float error=Mathf.Abs(Mathf.DeltaAngle(turn,desired));
                float score=Mathf.Min(length,arc+1)*2.1f+length*.56f-risk
                    -error*.075f-Mathf.Abs(turn)*(.012f+speed*.002f)
                    -Mathf.Abs(turn-laneAngle)*.012f;
                if(length<2)score-=20;
                if(score<=best)continue;
                best=score;chosen=turn;clear=length;difficulty=risk/Mathf.Max(1,length);selected=span;
                // All wheel and handlebar checks have passed on the intended
                // heading and a straight emergency route. No alternate bend
                // is needed for a gentle, unobstructed corner.
                if(!fullRatePlanning&&choice==1&&clear>=horizon-.01f&&straight>=arc+1&&
                   difficulty<.14f&&Mathf.Abs(turn)<32)break;
            }
            if(Mathf.Abs(chosen)>8&&clear>straight+.5f)Avoided++;
            laneAngle=chosen;
            laneHeading=Quaternion.AngleAxis(chosen,Vector3.up)*forward;
            // Limit speed by stopping distance, lateral acceleration and slope.
            laneClear=clear;
            if(straight<arc*.55f&&clear>straight)
                laneClear=Mathf.Min(clear,straight+Mathf.Clamp(1.9f-speed*.4f,0,1.9f));
            float angle=Mathf.Abs(chosen)*Mathf.Deg2Rad;
            // A requested bend can be tighter than the tyre will follow
            // at the current speed. Keep the straight stopping room then.
            if(cruising&&straight<clear&&speed>3.5f&&speed*speed*angle>4.6f*arc)
                laneClear=Mathf.Min(laneClear,straight);
            // Spend the long probe on one already-verified heading. Corners
            // and crowded lanes retain the normal short, precise sample set.
            bool runway=straight>=horizon-.01f&&clear>=horizon-.01f&&!cornering&&angle<.136f&&
                speed>4.3f&&target.magnitude>13;
            bool wide=runway&&difficulty<(cruising?.235f:.16f);
            // A gently banked gravel road can cross the wide-road score
            // threshold between adjacent samples. Check a short extension
            // there instead of oscillating between two gears. Sharp bends,
            // combat and a shortened straight lane get no extra clearance.
            bool rolling=cruising&&runway&&!wide&&difficulty<.30f&&angle<.1f;
            if(wide||rolling){
                float sight=Mathf.Clamp(14+speed*.75f+speed*speed/14,18,112);
                float end=Mathf.Min(sight,target.magnitude+5);
                if(rolling)end=Mathf.Min(end,horizon+7.5f);
                // Only the chosen lane gets extra casts. Its validated
                // prefix already includes all near tyre and rider samples.
                float gradeRisk,line;
                if(cruising&&selected.distance>=horizon-.01f){
                    line=ProbeLane(at,forward,chosen,arc,end,out gradeRisk,ref selected);
                    if(rideMeters!=null&&rolling)rideMeters.extensions++;
                }else line=LaneDistance(at,forward,chosen,arc,end,out gradeRisk);
                laneClear=Mathf.Max(clear,line);
                difficulty=Mathf.Max(difficulty,gradeRisk/Mathf.Max(1,line));
            }
            crestSpeed2=roadPilot?selected.crest2:0;
            float stopSpace=Mathf.Max(0,laneClear-1.35f-speed*.25f);
            float safe=Mathf.Sqrt(stopSpace*(ValleyWeather.Storm?9:13.4f));
            if(straight<horizon*.65f)safe=Mathf.Min(safe,Mathf.Max(2.2f,straight*.85f));
            float corner=Mathf.Sqrt(5.2f*arc/Mathf.Max(.034f,angle));
            if(cornering)corner=Mathf.Min(corner,Mathf.Lerp(2.1f,3.8f,Mathf.InverseLerp(1,6,straight)));
            float pace=wide?ValleyBicycle.OpenSprint:12.8f;
            if(rolling){
                float reserve=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.235f,.30f,difficulty));
                pace=Mathf.Lerp(12.8f,ValleyBicycle.OpenSprint,reserve);
            }
            if(fighting)pace=Mathf.Min(pace,Mathf.Lerp(VanguardRole>=2?3.6f:5.1f,16,Mathf.InverseLerp(5,33,target.magnitude)));
            laneLimit=Mathf.Min(Mathf.Min(safe,corner),Mathf.Max(2.5f,pace-difficulty*9));
        }

        // Predict crossing traffic over the next second. The trailing rider
        // yields, while head-on approaches still brake on both sides.
        float TrafficLimit(ValleyBicycle bike,Vector3 forward,float limit){
            if(limit<=0)return 0;
            var at=bike.transform.position;
            var moving=bike.Body.linearVelocity;
            // A 1.65 s forecast ends before the braking distance at road
            // speeds. Preserve the short-range yield and look farther ahead
            // when closing quickly. Steering and grip remain independent.
            float pace=moving.magnitude;
            float braking=cruising?Mathf.Max(5,(ValleyWeather.Storm?9:12.6f)+Mathf.Min(0,bike.Motion.Grade)*17):0;
            float horizon=cruising?Mathf.Clamp(.36f+pace/braking,1.65f,2.68f):1.65f;
            float sense=Mathf.Max(14,pace*Mathf.Max(2.4f,horizon+.08f));
            void Yield(Vector3 gap,Vector3 velocity,float width){
                if(Mathf.Abs(gap.y)>1.65f||gap.sqrMagnitude>sense*sense)return;
                gap.y=0;
                float ahead=Vector3.Dot(gap,forward);
                if(ahead<=.2f)return;
                var closing=moving-velocity;closing.y=0;
                float seconds=Vector3.Dot(gap,closing)/Mathf.Max(.01f,closing.sqrMagnitude);
                if(seconds<=0||seconds>horizon||(gap-closing*seconds).sqrMagnitude>=width*width)return;
                float following=Mathf.Max(0,Vector3.Dot(velocity,forward));
                float safe=following+.55f*Mathf.Max(0,ahead-width);
                if(cruising&&pace>13.5f){
                    // At high closing speed a linear following rule alone
                    // can call for braking after the stopping point. Keep
                    // the stricter result, including a crossing on foot.
                    float room=Mathf.Max(0,ahead-width-1.15f-pace*.2f);
                    safe=Mathf.Min(safe,Mathf.Sqrt(following*following+braking*room));
                }
                limit=Mathf.Min(limit,safe);
            }
            foreach(var mate in guide.rivals){
                if(!mate||mate==this||mate.Fallen)continue;
                var gap=mate.Position-at;
                if(gap.sqrMagnitude>sense*sense)continue;
                var velocity=mate.armor?mate.armor.transform.forward*mate.armor.Speed:mate.patrolBike?mate.patrolBike.Body.linearVelocity:mate.patrolVelocity;
                float width=mate.armor?2.4f:mate.patrolBike?1.65f:mate==opponent&&passSawTarget?.59f:1.2f;
                Yield(gap,velocity,width);
            }
            // Include the local rider in crossing traffic. Do not track a
            // hidden hostile player through a building or during deployment.
            if(!guide.Staging&&!guide.Rewinding&&guide.Health>0&&
                (guide.Allied(this)||!opponent&&passSawTarget)){
                var p=guide.Car?guide.Car.transform.position:guide.Bicycle?guide.Bicycle.transform.position:guide.transform.position;
                Yield(p-at,guide.RoadVelocity,guide.Car?2.4f:guide.Bicycle?1.65f:guide.Allied(this)?1.2f:.59f);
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
                routeDue=Time.time+(stormRoute?.2f:.45f)+.013f*(rosterOrder%5);
            }
            return routeBend==routeEnd?target:routeBend;
        }
        void RideLane(float dt,ValleyBicycle bike,Vector3 forward,Vector3 delta,bool fighting){
            using var sampledCost=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Actor.CycleSteer"):default;
            passTurnLoad=0;
            cruising=roadPilot&&!fighting&&Time.time>=rideContactUntil&&passWeapon==0&&
                Time.time>=wandUntil&&Time.time>=backUntil;
            if(Time.time<backUntil){BackStep(dt,bike,forward);return;}
            float speed=Mathf.Max(0,bike.Speed);
            var at=bike.transform.position;
            if((laneAge-=dt)<=0&&ScanTurn(speed)){
                laneAge=Mathf.Lerp(.19f,.078f,Mathf.Clamp01(speed/8))*(laneClear<4?.75f:1);
                if(!fullRatePlanning&&laneClear>5)laneAge+=.05f+.006f*(rosterOrder%5);
                double stamp=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
                double route=0;
                groundMs=sweepMs=0;groundChecks=sweepChecks=0;
                if(CycleGround(at,out var floor)){
                    double start=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
                    var aim=Vector3.ProjectOnPlane(RouteBend(at,at+delta)-at,Vector3.up);
                    if(MeasurePatrol)route=Time.realtimeSinceStartupAsDouble-start;
                    ScanLanes(floor.point,forward,aim,speed,fighting);
                }else{laneClear=laneLimit=0;laneHeading=forward;}
                if(MeasurePatrol){
                    double total=Time.realtimeSinceStartupAsDouble-stamp;
                    if(total>.0025)FieldTrace.Record($"BIKEPLAN frame={Time.frameCount} slot={rosterOrder} role={squadSlot} ms={total*1000:F2} route={route*1000:F2} floor={groundMs*1000:F2}/{groundChecks} sweep={sweepMs*1000:F2}/{sweepChecks} other={(total-route-groundMs-sweepMs)*1000:F2} clear={laneClear:F1} bend={laneAngle:F0}");
                }
            }else{
                laneClear-=speed*dt;
                if(crestSpeed2>0)crestSpeed2=Mathf.Max(4,crestSpeed2-(ValleyWeather.Storm?5.4f:8.2f)*speed*dt);
                // Traffic and braking still run every tick. If room is
                // exhausted or the cached arc is stale, hold instead of
                // committing to it while another rider scans.
                if(laneAge<=0&&(laneClear<.32f||laneAge<-.105f)){
                    bool canCoast=cruising&&laneAge>-.24f&&laneClear>3+speed*.23f+
                        speed*speed/(ValleyWeather.Storm?8.5f:11.5f);
                    bike.Input(0,0,true,!canCoast,false,false);
                    return;
                }
            }
            float turn=Vector3.SignedAngle(forward,laneHeading,Vector3.up);
            // Match the steering lock used by ValleyBicycle and the sampled arc.
            float steerLock=ValleyBicycle.LockAt(speed);
            float wheelbase=.87f*(ValleyBicycle.Fit168?ValleyNajin.ChildScale:1f);
            float correction=turn;
            if(cruising&&speed>1.6f){
                // Unwind the bars before crossing the chosen heading. On
                // a straight allow the normal two-wheel trail to settle.
                float yaw=bike.Body.angularVelocity.y*Mathf.Rad2Deg;
                correction-=Mathf.Clamp(yaw*.096f,-12,12);
                if(laneClear>5&&Mathf.Abs(turn)<1.2f&&Mathf.Abs(yaw)<7)correction=0;
            }
            float wheelAngle=Mathf.Atan(wheelbase*correction*Mathf.Deg2Rad/
                Mathf.Clamp(2.7f+speed*.48f,3,7))*Mathf.Rad2Deg*1.28f;
            float cornerLimit=float.PositiveInfinity;
            // Carry a gentle steering demand across momentary sight loss.
            // The throwing arm is unavailable for a hard correction here.
            bool casting=guide.Teams&&guide.StrategicView.Managed&&(passWeapon==1||Time.time<wandUntil||
                VanguardRole==1&&(fighting||Time.time<rideContactUntil)&&delta.sqrMagnitude<24*24);
            bool firing=guide.Teams&&guide.StrategicView.Managed&&VanguardRole==0&&
                (fighting||Time.time<rideContactUntil)&&delta.sqrMagnitude<22*22;
            bool balancing=casting||firing;
            bool openTurn=!fighting&&speed>8&&laneClear>2.5f;
            if(cruising)passTurnLoad=wheelbase*(ValleyWeather.Storm?3.4f:
                Mathf.Lerp(4.6f,3.6f,Mathf.InverseLerp(.08f,.23f,Mathf.Abs(bike.Motion.Grade))));
            else if(balancing)passTurnLoad=wheelbase*(ValleyWeather.Storm?2.75f:3.3f);
            if(guide.Teams&&guide.StrategicView.Managed&&(cruising||balancing||fighting||openTurn)&&
               speed>(cruising?1.6f:balancing?3.2f:4.5f)){
                // Braking takes time. While lining up a moving pass, cap the
                // steering angle using the *current* speed and wheelbase too.
                // Leave the normal full lock for low-speed and escape turns.
                float lateral=cruising||balancing?passTurnLoad/wheelbase:
                    fighting?(ValleyWeather.Storm?3.9f:5.2f):(ValleyWeather.Storm?4.5f:6f);
                float demand=Mathf.Tan(Mathf.Min(steerLock,Mathf.Abs(wheelAngle))*Mathf.Deg2Rad)/wheelbase;
                float safeAngle=Mathf.Atan(lateral*wheelbase/(speed*speed))*Mathf.Rad2Deg;
                cornerLimit=Mathf.Sqrt(lateral/Mathf.Max(.001f,demand));
                wheelAngle=Mathf.Clamp(wheelAngle,-safeAngle,safeAngle);
            }
            float steer=Mathf.Clamp(wheelAngle/steerLock,-1,1);
            if(speed<.25f&&blockedRide>.32f&&(laneLimit<.3f||blockedRide>1.55f)&&Time.time>=backCooldown){
                // A tight corner needs roughly two metres of run-up. Leave
                // room to pedal out, or try the opposite lock after a failed turn.
                bool retry=backCooldown>0&&Time.time-backCooldown<2;
                backTurn=retry?-backTurn:Mathf.Abs(steer)>.15f?-Mathf.Sign(steer)*.72f:(squadSlot%2==0?.72f:-.72f);
                StartBackCheck(bike,forward);
                backUntil=Time.time+2.95f;backCooldown=Time.time+4.6f;
                if(BackStep(dt,bike,forward))FieldTrace.Note(this,"cycleBackStep");
                return;
            }
            float approach=Mathf.Sqrt(Mathf.Max(0,delta.magnitude-(fighting?.6f:1.7f))*11.4f);
            float limit=Mathf.Min(laneLimit,Mathf.Max(fighting?2.45f:1.6f,approach));
            if(balancing){
                float gap=delta.magnitude;
                float pace=Mathf.Lerp(4.15f,6.35f,Mathf.InverseLerp(7,23,gap));
                if(casting)limit=WandPace(at,forward,Mathf.Min(limit,pace));
                else limit=Mathf.Lerp(Mathf.Min(limit,pace),limit,Mathf.InverseLerp(17,22,gap));
            }
            // Recompute the remaining brake distance between scans.
            // Slow early on a descent. A new distant waypoint alone isn't
            // a reason to lock the front wheel on a clear road.
            float planned=Mathf.Min(limit,cornerLimit);
            if(cruising){
                float brake=Mathf.Max(5,(ValleyWeather.Storm?9:12.6f)+
                    Mathf.Min(0,bike.Motion.Grade)*17);
                planned=Mathf.Min(planned,Mathf.Sqrt(Mathf.Max(0,laneClear-1.15f-speed*.2f)*brake));
            }
            if(crestSpeed2>0&&planned*planned>crestSpeed2){
                planned=Mathf.Sqrt(crestSpeed2);
                if(rideMeters!=null)rideMeters.crestTime+=dt;
            }
            limit=TrafficLimit(bike,forward,planned);
            if(rideMeters!=null&&limit<planned)rideMeters.trafficTime+=dt;
            if(balancing||cruising)passSpeed=limit;
            float stop=1.04f+speed*.16f+speed*speed/(ValleyWeather.Storm?10:15.6f);
            bool urgent=!cruising||limit<planned||delta.sqrMagnitude<stop*stop;
            bool emergency=laneClear<stop||bike.transform.up.y<.79f||urgent&&speed>limit+3.5f;
            bool slow=speed>limit+.35f;
            if(dispatchSite!=null)LeaveGate(bike,forward,emergency,fighting,turn,limit);
            bool push=!emergency&&speed<limit;
            bool sprint=limit>7&&speed<limit-.41f;
            if(cruising){
                if(speed>3&&speed>limit-.19f)push=false;
                sprint&=speed>1.45f&&Mathf.Abs(turn)<21&&bike.transform.up.y>.96f;
                // Engage the existing higher gear sooner out of a low
                // speed turn, but only once the fork is straight and both
                // main wheels are supporting the rider. Never exceed the
                // current lane, crest, stop, turn or pedestrian limits.
                bool shortLeg=delta.sqrMagnitude<=35*35;
                if(shortLeg&&rideMeters!=null){
                    rideMeters.shortTime+=dt;rideMeters.shortMetres+=speed*dt;
                }
                if(!sprint&&push&&shortLeg&&speed>.68f&&limit>4.2f&&speed<limit-.91f&&limit==planned&&
                   laneAge>=0&&laneClear>Mathf.Max(5,stop+1.5f)&&Mathf.Abs(turn)<7&&Mathf.Abs(bike.Steer)<3&&
                   bike.transform.up.y>.96f&&Mathf.Abs(bike.Motion.Grade)<.13f&&
                   bike.wheels[0].isGrounded&&bike.wheels[1].isGrounded){
                    sprint=true;
                    if(rideMeters!=null)rideMeters.quickTime+=dt;
                }
            }
            bike.Input(push?1:0,steer,slow,emergency,
                remaining>0&&refillPhase<=0&&PatrolSiren(dt,bike),false,sprint);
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
        internal enum BikeBalance { Free,Braking,Recovered,Down,Stuck,Water }
        struct TiltClock {
            bool correcting;
            float down,still;
            internal BikeBalance Sample(float dt,float up,float speedSquared){
                if(up>=.76f){
                    bool regained=correcting;
                    this=default;
                    return regained?BikeBalance.Recovered:BikeBalance.Free;
                }
                correcting=true;
                // Match the player's sustained rollover threshold. Brake through
                // a brief lean so both wheels have time to recover traction.
                down=up<=.34f?down+dt:0;
                if(down>=(up<-.2f?.06f:.38f))return BikeBalance.Down;
                // A bicycle leaning against a wall may stop short of horizontal.
                still=speedSquared<.45f*.45f?still+dt:0;
                return still>=.85f?BikeBalance.Stuck:BikeBalance.Braking;
            }
        }
        TiltClock cycleLean;
        // On a dry fall the bank and the rider are at the same point.
        // The last riding pose contains the bicycle's roll, so using it
        // as the end of the lift would put the bike back on its side.
        bool levelLift;
        Vector3 liftAxis,lastLiftAt;
        ValleyBicycle lastLift;
        float repeatUntil;
        int repeatedLifts;
        RideMeters liftMeter;
        internal bool RecoveringScout=>levelLift&&tow&&towAge<4&&tow.CanRide&&
            !tow.NeedsService&&tow.Claim==this&&repeatedLifts<2;

        // Leave room for the child, bars and the first pedal stroke. The
        // next lane scan still decides whether it is safe to ride away.
        bool RecoverySpace(ValleyBicycle b,Vector3 pad,Vector3 along){
            if(!BankFloor(pad,out float ground)||Mathf.Abs(ground-pad.y)>.88f)return false;
            pad.y=ground;
            var exit=pad+along;
            if(!BankFloor(exit,out float ahead)||Mathf.Abs(ground-ahead)>.28f)return false;
            exit.y=ahead;
            var map=guide.world.Map;
            if(!map.Walkable(pad)||!map.Walkable(exit)||map.RiverAbove(pad+Vector3.up*.09f)||
                map.RiverAbove(exit+Vector3.up*.09f)||guide.StrategicView.Restricted(exit,Opposition))return false;
            float scale=ValleyBicycle.Fit168?ValleyNajin.ChildScale:1;
            var centre=(pad+exit)*.5f+Vector3.up*(.98f*scale);
            int n=Physics.OverlapBoxNonAlloc(centre,new Vector3(.47f*scale,.68f*scale,1.03f*scale+.5f),
                laneBounds,Quaternion.LookRotation(exit-pad),Physics.DefaultRaycastLayers&~(1<<27),
                QueryTriggerInteraction.Ignore);
            if(n==laneBounds.Length)return false;
            for(int i=0;i<n;i++){
                var c=laneBounds[i];
                if(c==patrolCollider||c.attachedRigidbody==b.Body||c.transform.IsChildOf(b.transform)||
                   c.GetComponentInParent<ValleyCharacterDemo>()==this)continue;
                return false;
            }
            return true;
        }
        bool FindRecoveryLine(ValleyBicycle bike,Vector3 at){
            var axis=Vector3.ProjectOnPlane(bike.Body.rotation*Vector3.back,Vector3.up);
            if(bike==patrolBike&&laneHeading.sqrMagnitude>.7f)axis=laneHeading;
            if(axis.sqrMagnitude<.16f&&raidGoal.HasValue)
                axis=Vector3.ProjectOnPlane(raidGoal.Value-at,Vector3.up);
            if(axis.sqrMagnitude<.16f)axis=Vector3.Cross(bike.Body.rotation*Vector3.left,Vector3.up);
            if(axis.sqrMagnitude<.01f)return false;
            axis.Normalize();
            // If the same short approach failed again, try a different
            // heading before yielding to foot travel and delayed pickup.
            repeatedLifts=lastLift==bike&&Time.time<repeatUntil&&
                (at-lastLiftAt).sqrMagnitude<16?repeatedLifts+1:0;
            lastLift=bike;lastLiftAt=at;repeatUntil=Time.time+12;
            for(int i=0;i<5;i++){
                int k=repeatedLifts>0?(i+1)%5:i;
                float angle=(k%2==1?1:-1)*((k+1)/2)*43;
                liftAxis=Quaternion.AngleAxis(angle,Vector3.up)*axis;
                var pad=at+Vector3.Cross(Vector3.up,liftAxis)*.51f-liftAxis*.25f;
                if(RecoverySpace(bike,pad,liftAxis))return true;
            }
            return false;
        }
        bool RemountAfterLift(ValleyBicycle bike,Vector3 at,Vector3 dock){
            if(!bike.CanRide||bike.NeedsService||Swimming||!guide.StrategicView.CanMount(this)||
                !bike.AvailableTo(this)||(bike.Body.rotation*Vector3.up).y<.8f){
                if(liftMeter!=null)liftMeter.damaged++;
                return false;
            }
            if(repeatedLifts>=2){
                if(liftMeter!=null)liftMeter.repeat++;
                return false;
            }
            // EnemyFeet defaults to the visitor even when that player is
            // observing or allied. Only an acquired, visible threat counts.
            if(Acquire(at)&&(EnemyFeet-at).sqrMagnitude<=15*15&&InField(EnemyFeet-at)&&CanSee(EnemyCentre)){
                if(liftMeter!=null)liftMeter.danger++;
                return false;
            }
            if(!RecoverySpace(bike,dock,liftAxis)){
                if(liftMeter!=null)liftMeter.blocked++;
                return false;
            }
            return true;
        }
        internal bool RecoverCycle(float dt,Vector3 at){
            if(!tow){
                var lost=patrolBike;
                if(!lost&&intent&&intent.Claim==this&&!intent.Occupied&&
                   Vector3.Distance(at,intent.Body.position)<1.45f)lost=intent;
                if(!lost)return false;
                bool wet=guide.world.Map.RiverAbove(lost.Body.position+Vector3.up*.58f);
                if(wet&&ValleyWeather.Storm){ReleaseBike(BikeBalance.Water);return false;}
                var reason=wet?BikeBalance.Water:BikeBalance.Stuck;
                if(!wet){
                    float up=(lost.Body.rotation*Vector3.up).y;
                    if(lost==patrolBike){
                        if(lost.Dismounting)return false;
                        reason=cycleLean.Sample(dt,up,up<.76f?lost.Body.linearVelocity.sqrMagnitude:0);
                        if(reason==BikeBalance.Free)return false;
                        if(reason==BikeBalance.Recovered){
                            if(guide.Teams&&guide.StrategicView)guide.StrategicView.RideRecovered(this);
                            return false;
                        }
                        if(reason==BikeBalance.Braking){
                            mountedAim=false;
                            lost.Input(0,0,true,up<.55f||lost.Speed<1,false,false);
                            return true;
                        }
                    }else if(up>=.76f)return false;
                }
                bank=at;
                if(wet&&!FindBank(at,out bank))return false;
                levelLift=!wet&&!ClassicRide&&guide.Teams&&guide.StrategicView&&guide.StrategicView.Managed;
                liftMeter=guide.Teams&&guide.StrategicView?guide.StrategicView.LiftMeter(this):null;
                if(liftMeter!=null)liftMeter.raised++;
                if(levelLift&&!FindRecoveryLine(lost,at)){
                    if(liftMeter!=null)liftMeter.blocked++;
                    ReleaseBike(reason);
                    DelayRecovery(lost);
                    return false;
                }
                ReleaseBike(reason);
                tow=lost;tow.Claim=this;tow.Body.isKinematic=true;towAge=0;
                if(matchProp)matchProp.gameObject.SetActive(false);
                if(patrolCase)patrolCase.HideImmediately();
            }
            State=MatchState.Search;
            patrolVelocity=Vector3.zero;
            var delta=Vector3.ProjectOnPlane(bank-at,Vector3.up);
            towAge+=dt;
            var face=levelLift?Quaternion.LookRotation(liftAxis):
                delta.sqrMagnitude>.001f?Quaternion.LookRotation(delta):body.rotation;
            var goal=face*Quaternion.Euler(0,180,0);
            var offset=face*new Vector3(.51f,0,-.25f);
            var dock=levelLift?at+offset:at+body.right*.51f-body.forward*.25f;
            bool aligned=delta.sqrMagnitude<.0256f&&Quaternion.Angle(tow.Body.rotation,goal)<2;
            // Only run the second tyre projection when close to lowering.
            dock.y=aligned?TowFloor(tow,dock,goal):float.NegativeInfinity;
            bool expired=towAge>(levelLift?4:60);
            if(expired||aligned&&Vector3.Distance(tow.Body.position,dock)<.075f){
                var cycle=tow;
                bool ride;
                if(expired){
                    ride=false;
                    if(liftMeter!=null)liftMeter.timeout++;
                }else{
                    ride=levelLift?RemountAfterLift(cycle,at,dock):ChooseRide(cycle,at);
                    if(!levelLift&&liftMeter!=null&&!ride)liftMeter.blocked++;
                    cycle.Body.rotation=goal;cycle.Body.position=dock;
                }
                DropTow();
                if(ride)BeginRide(cycle);
                if(patrolBike==cycle){
                    cycle.HoldForBoarding();
                    if(liftMeter!=null)liftMeter.refitted++;
                }else if(levelLift)DelayRecovery(cycle);
                else BeginRegrip();
                return true;
            }
            var next=at+delta.normalized*Mathf.Min(dt*1.32f,delta.magnitude);
            if(BankFloor(next,out float ground))
                next.y=Mathf.MoveTowards(at.y,Mathf.Max(ground,guide.world.Map.WaterLevel(next)-1.02f),dt*2.3f);
            body.SetPositionAndRotation(next,Quaternion.RotateTowards(body.rotation,face,dt*210));
            gait=Mathf.Repeat(gait+dt*19,25);
            var dragged=levelLift?next+offset:next+body.right*.51f-body.forward*.25f;
            var rotation=Quaternion.RotateTowards(tow.Body.rotation,goal,dt*220);
            dragged.y=levelLift?tow.Body.position.y:next.y+.04f;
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
