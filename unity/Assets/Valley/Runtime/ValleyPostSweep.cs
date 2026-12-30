using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // Optional room searches have no bearing on stair traversal or footpath selection.
        // Keep the real approach planner free to detour around a river, wall or locked door.
        static readonly bool oldRoomChoice=BattleRules.Has("--match-legacy-rooms");

        float PostSweepDistance(Vector3 goal){
            if(oldRoomChoice||!guide.Teams||arena||armor||patrolBike||InTransit||FloorActive||
               !guide.StrategicView.Managed)return -1;
            // Direct capture orders and last-mile flank pads may differ from the strategic pin.
            if(!assignedGroundAdvance&&!guide.StrategicView.GroundPostOrder(this,goal))return -1;
            return DistanceXZ(Position,goal);
        }

        static bool SweepOnRoute(float direct,float toDoor,float fromDoor){
            if(direct<0)return true;
            // A stop at an unrelated building must leave a shorter run to the post.
            // A necessary turn or staircase in Route/FloorMove is never tested here.
            float budget=Mathf.Clamp(direct*.18f,4,14);
            return fromDoor<direct&&toDoor+fromDoor<=direct+budget;
        }

        internal static bool ReviewPostSweep(){
            bool forward=SweepOnRoute(55,21,36);
            bool rear=SweepOnRoute(38,39,76);
            bool lateral=SweepOnRoute(39,35,30);
            bool bypass=SweepOnRoute(-1,39,76);
            bool backAround=SweepOnRoute(35,38,3);
            bool ok=forward&&!rear&&!lateral&&bypass&&backAround;
            Debug.Log($"MATCH POST SWEEP pass={ok} forward={forward} rear={rear} lateral={lateral} bypass={bypass} beyond={backAround} legacy={oldRoomChoice}");
            return ok;
        }
    }

    public sealed partial class ValleyStrategicView {
        internal bool GroundPostOrder(ValleyCharacterDemo actor,Vector3 goal){
            if(!MatchLive||Rules.mode is not (BattleKind.Conquest or BattleKind.TotalWar))return false;
            var m=Member(actor);
            if(m==null||m.item>=0||m.duty is not (BattleDuty.Capture or BattleDuty.Attack)||
               (uint)m.task>=(uint)objectives.Count)return false;
            var p=objectives[m.task];
            return !p.home&&!p.InBuilding&&!p.disabled&&!p.locked&&p.owner!=m.team&&p.Contains(goal);
        }
    }
}
