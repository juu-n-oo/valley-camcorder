using UnityEngine;
namespace ValleyCamcorder
{
    internal sealed partial class ValleyLift
    {
        const float Reach=1.86f;
        static readonly string[] captions={
            "", "E   1F","E   2F","E   3F","E   4F","E   5F","E   6F","E   7F","E   8F",
            "E   9F","E   10F","E   11F","E   12F","E   13F","E   14F","E   15F",
            "E   OPEN DOORS","E   CLOSE DOORS","E   CALL UP","E   CALL DOWN"
        };
        internal readonly struct Switch
        {
            internal readonly ValleyLift car;
            internal readonly int landing,key;
            internal string Label=>captions[key];
            internal Switch(ValleyLift car,int landing,int key){
                this.car=car;this.landing=landing;this.key=key;
            }
            internal void Press()
            {
                var dispatch=car.run;
                if(key<16)dispatch.Ask(key);
                else if(key==16)dispatch.OpenDoors();
                else if(key==17)dispatch.CloseDoors();
                else if(dispatch.Ask(landing,key==18?1:-1)&&dispatch.CanEnter(landing))dispatch.OpenDoors();
                car.Push(landing,key);
            }
        }
        internal Vector3 KeyCentre(int level,int key)
        {
            if(level>0)return Landing(level)-across*.777f+front*.047f+Vector3.up*(key==18?1.307f:1.173f);
            bool right=key>15?key==17:(key&1)==0;
            float y=key>15?.701f:.84f+.104f*((key-1)/2);
            return sill+across*(BoardX+(right?.061f:-.061f))+Vector3.up*(Height+y)-front*.391f;
        }
        void Push(int level,int code)
        {
            Plate p=gates[level].plate;
            p.pressedAt=Time.time;p.pushed=code;
            Click(KeyCentre(level,code));
        }

        internal static bool Aim(Camera eye,out Switch selected)
        {
            selected=default;
            if(!ValleyQuarter.Live||!eye)return false;
            return AimAt(eye.transform.position,eye.transform.forward,out selected,true);
        }
        static bool AimAt(Vector3 origin,Vector3 ray,out Switch selected,bool focus)
        {
            selected=default;
            for(int k=0;k<bank.Count;k++){
                var car=bank[k];
                Vector3 gap=origin-car.sill;
                if(gap.x*gap.x+gap.z*gap.z>9||!car.Usable)continue;
                var p=car.Relative(origin);
                bool inside=p.z<-.392f&&Inside(p,car.Height);
                if(!inside&&(p.z<.048f||p.z>1.92f))continue;
                int n=inside?0:1+Mathf.FloorToInt(p.y/LiftDispatch.Pitch);
                if(!inside&&!car.run.Valid(n))continue;
                Plate panel=car.gates[n].plate;
                if(!Physics.Raycast(origin,ray,out var hit,Reach,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)||hit.collider!=panel.face)return false;
                var q=car.Relative(hit.point);
                if(inside?q.z>-.391f:q.z<.047f)return false;
                int slot;
                if(inside){
                    float y=q.y-car.Height;
                    bool right=q.x>BoardX;
                    if(y<.77f)slot=right?17:16;
                    else{
                        int row=Mathf.RoundToInt((y-.84f)/.104f);
                        slot=2*row+(right?2:1);
                        if(!car.run.Valid(slot))return false;
                    }
                }else{
                    slot=q.y-LiftDispatch.Level(n)>1.24f?18:19;
                    if(n==1&&slot==19||n==car.Floors&&slot==18)return false;
                }
                Vector3 d=hit.point-car.KeyCentre(n,slot);
                if(Mathf.Abs(Vector3.Dot(d,car.across))>.054f||Mathf.Abs(d.y)>(inside?.046f:.055f))return false;
                if(focus){panel.focus=slot;panel.stamp=Time.frameCount;}
                selected=new(car,n,slot);
                return true;
            }
            return false;
        }
    }
}
