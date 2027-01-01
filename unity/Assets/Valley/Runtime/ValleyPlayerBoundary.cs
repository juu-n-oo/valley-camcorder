using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        public ValleyCombatBoundary CombatBoundary {get;}=new();
        internal enum Limit { None, Perimeter, Headquarters }
        internal Limit WarningCause {get;private set;}
        internal Limit LimitAt(Vector3 at)
        {
            if(!world.Map.Walkable(at))return Limit.Perimeter;
            if(StrategicView&&(StrategicView.Restricted(at,false)||StrategicView.NoAllies&&StrategicView.Restricted(at,true)))
                return Limit.Headquarters;
            return Limit.None;
        }
        void LateUpdate()=>TickCombatBoundary(Time.deltaTime);
        internal void TickCombatBoundary(float dt)
        {
            if(!PlaybackStarted||Paused||world==null||world.Map==null)return;
            WarningCause=OnDeck?Limit.None:LimitAt(transform.position);
            if(!CombatBoundary.Step(dt,WarningCause==Limit.None,Health>0&&!Rewinding))return;
            Damage(Health);
            if(Bicycle)Bicycle.Eject(3,"outside combat area");
        }
    }
}
