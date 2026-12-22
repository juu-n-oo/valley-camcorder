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
        internal bool RecoverCycle(float dt,Vector3 at){
            if(!tow){
                if(!patrolBike||!guide.world.Map.RiverAbove(patrolBike.Body.position+Vector3.up*.58f))return false;
                var lost=patrolBike;
                ReleaseBike();
                if(!FindBank(at,out bank))return false;
                tow=lost;tow.Claim=this;tow.Body.isKinematic=true;towAge=0;
                if(matchProp)matchProp.gameObject.SetActive(false);
                if(patrolCase)patrolCase.HideImmediately();
            }
            State=MatchState.Search;
            patrolVelocity=Vector3.zero;
            var delta=Vector3.ProjectOnPlane(bank-at,Vector3.up);
            towAge+=dt;
            if((delta.magnitude<.16f&&Vector3.Distance(tow.Body.position,at)<1.25f)||towAge>60){
                var cycle=tow;
                bool ride=ChooseRide(cycle,at);
                DropTow();
                if(ride){
                    BeginRide(cycle);
                    cycle.HoldForBoarding();
                }else BeginRegrip();
                return true;
            }
            var face=delta.sqrMagnitude>.001f?Quaternion.LookRotation(delta):body.rotation;
            var next=at+delta.normalized*Mathf.Min(dt*1.32f,delta.magnitude);
            if(Physics.Raycast(next+Vector3.up*2,Vector3.down,out var ground,9,Physics.DefaultRaycastLayers,
               QueryTriggerInteraction.Ignore)&&!ground.collider.GetComponentInParent<ValleyCharacterDemo>()&&
               !ground.collider.GetComponentInParent<ValleyBicycle>())
                next.y=Mathf.MoveTowards(at.y,Mathf.Max(ground.point.y,guide.world.Map.WaterLevel(next)-1.02f),dt*2.3f);
            body.SetPositionAndRotation(next,Quaternion.RotateTowards(body.rotation,face,dt*210));
            gait=Mathf.Repeat(gait+dt*19,25);
            var dragged=next+body.right*.51f-body.forward*.25f;
            dragged.y=Mathf.Max(next.y+.06f,guide.world.Map.WaterLevel(next)-.45f);
            tow.Body.MovePosition(Vector3.MoveTowards(tow.Body.position,dragged,dt*2.8f));
            tow.Body.MoveRotation(Quaternion.RotateTowards(tow.Body.rotation,face*Quaternion.Euler(0,180,0),dt*220));
            return true;
        }
        internal bool ChooseRide(ValleyBicycle cycle,Vector3 at){
            if(towAge>60||!cycle.CanRide||Swimming||cycle.transform.up.y<.8f||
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
