using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleyCombatBoundary
    {
        public const float Duration=10;
        public float Elapsed {get;private set;}
        public bool Active {get;private set;}
        public bool Expired {get;private set;}
        public float Remaining=>Mathf.Max(0,Duration-Elapsed);
        public int Seconds=>Mathf.CeilToInt(Remaining);
        public void Reset(){Elapsed=0;Active=Expired=false;}
        public bool Step(float dt,bool inside,bool alive=true)
        {
            if(inside||!alive){Reset();return false;}
            if(Expired)return false;
            Active=true;Elapsed+=Mathf.Max(0,dt);
            if(Elapsed+.000001f<Duration)return false;
            Elapsed=Duration;Active=false;Expired=true;return true;
        }
    }
}
