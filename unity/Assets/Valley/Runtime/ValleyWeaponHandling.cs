using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyEquipment
    {
        // Same categories as the loadout screen. Slot 4 is retained only for legacy saves.
        public static bool CycleAimAllowed(int id)=>id is 2 or 3 or (>=6 and <=11) or 21 or ValleyEagle.MP7 or ValleyEagle.TEC9;
        public static bool CycleUtility(int id)=>id==30||ValleyMelee.IsWeapon(id);
        public static bool CycleAllowed(int id)=>CycleAimAllowed(id)||CycleUtility(id);
        public static bool IsSniper(int id)=>id is 19 or 26 or 27 or 29 or ValleyEagle.Model700;

        // Use the steering assembly in world space. On a slope, a fixed screen
        // offset can coincide with a grip as the player looks down or turns.
        internal Vector3 CycleReach(bool service){
            var eye=camera.transform;
            var target=new Vector3(service?-.146f:-.211f,service?-.107f:-.129f,service?.324f:.353f);
            var bar=eye.InverseTransformPoint(owner.Bicycle.RiderGrip(1));
            float proximity=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.10f,Mathf.Abs(bar.y-target.y)));
            proximity*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.14f,Mathf.Abs(bar.z-target.z)));
            target.x-=Mathf.Clamp(target.x-bar.x+.116f,0,.104f)*proximity;
            target.y+=.061f*proximity;
            target.z-=.052f*proximity;
            return eye.TransformPoint(target);
        }
        internal Quaternion CycleHeading=>camera.transform.rotation*Quaternion.Euler(1.36f,-2.83f,-5);
        internal float PostureTime=>clock;
        internal Vector2 ScopeDrift=>eagleSelected&&eagle.Scoped?eagle.SightDrift:Vector2.zero;
    }

    internal sealed partial class ValleyCharacterDemo
    {
        ValleyEagle packedLongArm;
        int packedToy=-1,packedRounds,cycleRounds=4;
        void PrepareCycleGear(){
            if(packedToy>=0)return;
            if(patrolEagle!=null?ValleyEquipment.CycleAllowed(patrolEagle.WeaponId):item!=0)return;
            packedLongArm=patrolEagle;packedToy=item;packedRounds=remaining;
            packedLongArm?.Hide();
            patrolEagle=null;
            EquipToy(Rabbit?1:2);remaining=cycleRounds;
            refillPhase=0;
        }
        void RestoreCycleGear(){
            if(packedToy<0)return;
            cycleRounds=remaining;
            EquipToy(packedToy);
            patrolEagle=packedLongArm;remaining=packedRounds;
            packedLongArm=null;packedToy=-1;refillPhase=0;
        }
    }
}
