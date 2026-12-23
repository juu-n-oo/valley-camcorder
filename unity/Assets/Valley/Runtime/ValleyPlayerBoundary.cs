using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        public ValleyCombatBoundary CombatBoundary {get;}=new();
        void LateUpdate()=>TickCombatBoundary(Time.deltaTime);
        internal void TickCombatBoundary(float dt)
        {
            if(!PlaybackStarted||Paused||world==null||world.Map==null)return;
            if(!CombatBoundary.Step(dt,world.Map.Walkable(transform.position)&&
                (!StrategicView||!(StrategicView.Restricted(transform.position,false)||StrategicView.Solo&&StrategicView.Restricted(transform.position,true))),Health>0&&!Rewinding))return;
            Damage(Health);
            if(Bicycle)Bicycle.Eject(3,"outside combat area");
        }
    }
}
