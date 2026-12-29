using UnityEngine;
namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal bool CrewRecognises(){
            if(!guide.Teams||!guide.StrategicView.Managed||arena)return true;
            if(!RecognisedContact||!guide.StrategicView.MayAttack(this))return false;
            return opponent?opponent.Health>0&&!opponent.Fallen&&guide.StrategicView.Enemies(this,opponent):
                selectedPlayer&&!guide.Staging&&guide.Health>0&&!guide.Allied(this);
        }
        internal bool BusyContact=>Time.time-observedAt<3.5f||State==MatchState.Attack||State==MatchState.Tag;
        internal bool Rally(int side,out Vector3 goal,out BattleDuty need){
            goal=default;need=BattleDuty.Resupply;
            if(armor||patrolBike||Swimming||RoomAssault||BusyContact||guide.Resupply==null)return false;
            bool hurt=Health<48;
            bool low=patrolEagle!=null&&remaining<=patrolEagle.Capacity/3||patrolCase&&patrolCase.Reserve==0;
            if(!hurt&&!low)return false;
            var pack=guide.Resupply.Find(Position,hurt?22:14,hurt);
            if(pack==null||pack.solo||pack.team!=side)return false;
            goal=pack.point;
            if(hurt)need=BattleDuty.Retreat;
            return true;
        }
    }
    internal sealed partial class ValleyHouseArmor {
        internal bool SightFromCrew(ValleyCharacterDemo observer,Vector3 origin,Vector3 point){
            Vector3 delta=point-origin;
            if(!observer||!observer.InField(delta)||Obscured(origin,point))return false;
            int n=Physics.RaycastNonAlloc(origin,delta,samples,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==samples.Length)return false;
            float first=delta.magnitude;
            Collider front=null;
            for(int i=0;i<n;i++){
                var hit=samples[i];
                if(hit.distance>=first||Self(hit.collider))continue;
                first=hit.distance;front=hit.collider;
            }
            return (!front||observer.IsPlayer(front))&&observer.ConfirmContact();
        }
    }
    public sealed partial class ValleyStrategicView {
        // A team can learn that a route is unproductive from one unit's own
        // progress. Do not demote an objective while holding it or fighting there.
        void ObserveApproach(BattleMember m,ValleyCharacterDemo unit){
            int k=Rules.Posts?m.task:m.searchSite;
            if(k<0||k>=objectives.Count||unit.BusyContact||m.item>=0||
               m.duty is BattleDuty.Sniper or BattleDuty.Retreat or BattleDuty.Resupply){
                m.approachSite=-1;return;
            }
            var post=objectives[k];
            if(m.duty==BattleDuty.Defend&&(post.point-unit.Position).sqrMagnitude<225){m.approachSite=-1;return;}
            float gap=TravelCost(unit,unit.Position,post.point);
            if(m.approachSite!=k||gap+1.8f<m.bestGap||gap<=Mathf.Max(2,post.interiorRadius)&&EligiblePost(post,unit.Position)){
                m.approachSite=k;m.bestGap=gap;m.progressAt=roundTime;return;
            }
            if(roundTime-m.progressAt<(unit.armor?25:unit.patrolBike?16:31))return;
            m.bypassSite=k;m.bypassUntil=roundTime+32+m.index%9;
            if(!Rules.Posts&&objectives.Count>1)m.searchUntil=roundTime;
            m.approachSite=-1;m.diversions++;
        }
        BattleDuty DrivingDuty(ValleyCharacterDemo unit,BattleDuty foot){
            var car=unit.armor;
            if(!car)return foot;
            if(car.Repairing||car.ReviewMotion(Time.time)=="reverse")return BattleDuty.Recovery;
            if(car.Scout&&car.places[0].actor==unit){
                for(int i=1;i<car.places.Length;i++)if(car.places[i].Taken)return BattleDuty.Transport;
            }
            return BattleDuty.Operator;
        }
        float StrategicPressure(int team){
            float strongest=0;
            foreach(var other in sides)if(other.id!=team&&!other.outOfPlay)
                strongest=Mathf.Max(strongest,other.tickets);
            float gap=Mathf.Max(0,strongest-sides[team].tickets)/Mathf.Max(1,Rules.tickets);
            float clock=Rules.minutes<=0?0:Mathf.Clamp01(1-timeLeft/110);
            float share=sides[team].posts/(float)Mathf.Max(1,activePosts);
            return Mathf.Clamp01(gap*1.5f+clock*Mathf.Clamp01(1-share*sides.Length));
        }
    }
}
