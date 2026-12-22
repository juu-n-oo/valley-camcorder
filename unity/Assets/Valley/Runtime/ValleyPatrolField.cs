using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        static readonly int[] DryTurns={35,-35,70,-70,110,-110};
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
               (visitor.position-at).sqrMagnitude<=15*15)return false;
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
