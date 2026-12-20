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
        float retry,stationary,stale;
        float lastDistance;
        Vector3 bypass;
        Vector3 progress,blocked,previousHeading;
        Vector3 routeGoal;
        internal int CornersPassed {get;private set;}
        internal int Plans {get;private set;}

        bool Passage(Vector3 p,Vector3 dir,float length)
        {
            int n=Physics.CapsuleCastNonAlloc(p+Vector3.up*.58f,p+Vector3.up*1.74f,.255f,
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

        void Plan(Vector3 start,Vector3 goal)
        {
            lastPlan=Time.frameCount;Plans++;retry=.75f;
            nodes.Clear();frontier.Clear();path.Clear();routeGoal=goal;
            var best=Vector2Int.zero;
            nodes[best]=new StepNode{point=start};
            frontier.Add(best);
            float nearest=DistanceXZ(start,goal);
            for(int budget=0;budget<(stale>1?320:180)&&frontier.Count>0;budget++){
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
                    cost+=1.6f*Mathf.Abs(point.y-cur.point.y);
                    if(key==Vector2Int.zero&&Vector3.Dot(blocked,(point-start).normalized)>.45f)cost+=8;
                    if(known&&prior.cost<=cost)continue;
                    nodes[k]=new StepNode{point=point,parent=key,cost=cost,estimate=cost+DistanceXZ(point,goal)};
                    if(!known)frontier.Add(k);
                }
            }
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
            if(stuck){blocked=previousHeading;path.Clear();retry=0;}
            var offset=goal-at;offset.y=0;
            if(stale<=1&&DistanceXZ(routeGoal,goal)>2&&
                (path.Count<3||Passage(at,offset.normalized,Mathf.Min(5,offset.magnitude))))path.Clear();
            while(path.Count>0&&DistanceXZ(at,path[^1])<.47f){
                path.RemoveAt(path.Count-1);CornersPassed++;
            }
            if(path.Count==0&&retry<=0&&lastPlan!=Time.frameCount&&
                (stuck||!Passage(at,offset.normalized,Mathf.Min(5,offset.magnitude))||
                 !Landing(at,at+offset.normalized*.65f,out _))){Plan(at,goal);stationary=0;}
            if(path.Count>0){
                offset=path[^1]-at;offset.y=0;
                if(offset.magnitude>1.85f||retry< (stale>1?-5f:-1.8f))path.Clear();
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
            return heading.normalized;
        }
    }
}
