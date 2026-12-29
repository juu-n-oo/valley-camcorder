using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // Allocate a local lane search only in Escort. The model interpolates
        // between two verified positions. Progress uses the checkpoint axis,
        // never wheel travel, so circling a truck cannot add distance.
        sealed class CartLane {
            internal struct Node {
                internal Vector2Int cell;
                internal Vector3 point;
                internal float cost,estimate;
                internal int parent;
                internal bool closed;
            }
            internal readonly List<Node> nodes=new(768);
            internal readonly Dictionary<Vector2Int,int> seen=new(768);
            internal readonly List<Vector3> path=new(48);
            // Return along the last driven route, never cutting across inside bends.
            // Keep steering bends up to the last secured checkpoint. An
            // obstruction can still invalidate the recorded wheel path.
            internal readonly List<Vector3> trail=new(2048);
            internal int backSteps,reroutes,blockedEdges;
            internal Vector3 origin,previous,start;
            internal Quaternion rotation;
            internal int attempts,turns,budgetFrame=-1;
            internal bool forward;
            internal float retry,peak,height,priorHeight,rotationDistance,maxSpring,residual;
            internal void Clear(){
                nodes.Clear();seen.Clear();path.Clear();retry=0;
            }
        }
        CartLane lane;
        static readonly Vector2Int[] cartOffsets={new(1,0),new(1,1),new(0,1),new(-1,1),new(-1,0),new(-1,-1),new(0,-1),new(1,-1)};
        sealed class CartWheel {
            internal Transform hub;
            internal Vector3 offset;
            internal float y,priorY,spin,priorSpin,floor;
        }
        readonly CartWheel[] wheels=new CartWheel[4];
        void MountWheel(int index,Transform piece){
            var wheel=wheels[index];
            if(wheel==null){
                wheel=wheels[index]=new CartWheel{hub=new GameObject("Wheel "+index).transform};
                wheel.hub.SetParent(piece.parent,false);

                Vector3 centre=piece.GetComponent<MeshRenderer>().bounds.center;
                wheel.hub.position=centre;
                wheel.offset=wheel.hub.localPosition;
            }
            piece.SetParent(wheel.hub,true);
        }
        // The four wheel centres determine the rendered support plane only.
        // The authoritative route remains a sequence of checked ground points.
        void SettleWheels(BattleObject cart,float travel){
            var forward=Vector3.ProjectOnPlane(cart.heading*Vector3.forward,Vector3.up).normalized;
            var right=Vector3.Cross(Vector3.up,forward);
            float centre=0,rise=0,roll=0;
            for(int i=0;i<4;i++){
                var w=wheels[i];
                if(w==null||!w.hub)return;
                var o=w.offset;
                var aim=cart.position+forward*o.z+right*o.x;
                float height=Survey(aim,out var g)?Mathf.Clamp(g.y-cart.position.y,-.32f,.32f):0;
                w.floor=height;centre+=height*.25f;
                rise+=height*Mathf.Sign(o.z)/1.744f;
                roll+=height*Mathf.Sign(o.x)/2.02f;
            }
            var n=(Vector3.up-forward*rise-right*roll).normalized;
            cart.heading=Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,n),n);
            lane.height=centre;
            lane.rotationDistance+=Mathf.Abs(travel);
            for(int i=0;i<4;i++){
                var w=wheels[i];
                float clearance=w.floor-centre-(cart.heading*new Vector3(w.offset.x,0,w.offset.z)).y;
                w.y=Mathf.Clamp(clearance,-.046f,.046f);
                w.spin+=travel*(Mathf.Rad2Deg/.196f);
                lane.maxSpring=Mathf.Max(lane.maxSpring,Mathf.Abs(clearance));
                lane.residual=Mathf.Max(lane.residual,Mathf.Abs(clearance-w.y));
            }
        }
        void BeginWheelStep(){
            lane.priorHeight=lane.height;
            foreach(var wheel in wheels)if(wheel!=null){
                wheel.priorSpin=wheel.spin;wheel.priorY=wheel.y;
            }
        }
        void PresentConvoy(){
            if(lane==null||Rules.mode!=BattleKind.Escort||cargo.Count!=1)return;
            var cart=cargo[0];
            float mix=MatchLive?Mathf.Clamp01((float)(debt/BattleInterval)):1;
            cart.model.SetPositionAndRotation(Vector3.Lerp(lane.previous,cart.position,mix)+Vector3.up*Mathf.Lerp(lane.priorHeight,lane.height,mix),Quaternion.Slerp(lane.rotation,cart.heading,mix));
            foreach(var w in wheels)if(w!=null&&w.hub){
                w.hub.localPosition=w.offset+Vector3.up*Mathf.Lerp(w.priorY,w.y,mix);
                w.hub.localRotation=Quaternion.AngleAxis(Mathf.Lerp(w.priorSpin,w.spin,mix),Vector3.right);
            }
        }
        bool CartFooting(Vector3 at,Vector3 next,out Vector3 step){
            if(!Survey(next,out step)||Mathf.Abs(step.y-at.y)>.38f||!player.world.Map.Walkable(step)||
                player.world.Map.RiverAbove(step+Vector3.up*.1f))return false;
            var delta=escortRoute[escortGoal]-lane.start;delta.y=0;
            if(Vector3.Dot(step-lane.start,delta)<-.001f)return false;
            var lift=Vector3.up*.56f;
            return !Physics.CheckCapsule(at+lift,step+lift,.4f,player.interactionMask,QueryTriggerInteraction.Ignore);
        }
        static float GroundGap(Vector3 a,Vector3 b){
            float x=a.x-b.x,z=a.z-b.z;
            return Mathf.Sqrt(x*x+z*z);
        }
        bool SearchLane(Vector3 pos,Vector3 target,float travel){
            if(lane.retry>roundTime||lane.budgetFrame==Time.frameCount)return false;
            lane.budgetFrame=Time.frameCount;
            var nodes=lane.nodes;
            if(nodes.Count==0){
                lane.attempts++;
                lane.origin=pos;
                nodes.Add(new CartLane.Node{point=pos,parent=-1});
                lane.seen.Add(default,0);
            }
            float gap=GroundGap(lane.origin,target);
            // Two expansions per rendered frame at most; no unbounded retries.
            for(int budget=0;budget<2&&nodes.Count<752;budget++){
                int pick=-1;float best=float.PositiveInfinity;
                for(int i=0;i<nodes.Count;i++){
                    var option=nodes[i];
                    if(option.closed||option.estimate>=best)continue;
                    best=option.estimate;pick=i;
                }
                if(pick<0)break;
                var node=nodes[pick];node.closed=true;nodes[pick]=node;
                float remaining=GroundGap(node.point,target);
                if(pick>0&&(remaining<Mathf.Min(1.25f,gap-.08f)||remaining<gap-2.6f)){
                    for(int n=pick;n>0;n=nodes[n].parent)lane.path.Add(nodes[n].point);
                    lane.turns++;
                    nodes.Clear();lane.seen.Clear();
                    return true;
                }
                foreach(var delta in cartOffsets){
                    var cell=node.cell+delta;
                    if(cell.sqrMagnitude>32*32)continue;
                    float cost=node.cost+(delta.sqrMagnitude==2?1.414214f:1);
                    bool found=lane.seen.TryGetValue(cell,out int n);
                    if(found&&(nodes[n].closed||nodes[n].cost<=cost))continue;
                    var next=lane.origin+new Vector3(.85f*cell.x,0,.85f*cell.y);
                    next.y=node.point.y;
                    if(!CartFooting(node.point,next,out var step))continue;
                    // The coarse edge may pass above a rock or across an
                    // unsupported curb. Reject a direction we cannot even enter.
                    if(pick==0&&!CartFooting(pos,Vector3.MoveTowards(pos,next,travel),out _)){
                        lane.blockedEdges++;continue;
                    }
                    var record=new CartLane.Node{cell=cell,point=step,parent=pick,cost=cost,
                        estimate=cost+1.75f*GroundGap(step,target)};
                    if(found)nodes[n]=record;
                    else{lane.seen.Add(cell,nodes.Count);nodes.Add(record);}
                }
                if(budget==1)return false;
            }
            lane.Clear();lane.retry=roundTime+1.5f;
            return false;
        }
        bool AdvanceCart(Vector3 pos,Vector3 target,float travel,out Vector3 step){
            step=pos;
            if(!lane.forward&&lane.trail.Count>0){
                int top=lane.trail.Count-1;
                while(top>=0&&GroundGap(pos,lane.trail[top])<.005f)lane.trail.RemoveAt(top--);
                if(top>=0){
                    var prior=lane.trail[top];prior.y=pos.y;
                    if(CartFooting(pos,Vector3.MoveTowards(pos,prior,travel),out step)){
                        if(GroundGap(step,prior)<.005f)lane.trail.RemoveAt(top);
                        lane.backSteps++;return true;
                    }
                    // A new obstruction or loss of support requires a fresh
                    // path to the secured stop, not a warp onto the trail.
                    lane.trail.Clear();lane.reroutes++;
                }
            }
            if(lane.path.Count==0){
                if(lane.nodes.Count==0){
                    var direct=Vector3.MoveTowards(pos,new Vector3(target.x,pos.y,target.z),travel);
                    if(CartFooting(pos,direct,out step))return true;
                }
                if(!SearchLane(pos,target,travel))return false;
            }
            int k=lane.path.Count-1;
            var waypoint=lane.path[k];
            var end=Vector3.MoveTowards(pos,new Vector3(waypoint.x,pos.y,waypoint.z),travel);
            if(!CartFooting(pos,end,out step)){lane.Clear();return false;}
            if(GroundGap(step,waypoint)<.04f)lane.path.RemoveAt(k);
            return true;
        }
    }
}
