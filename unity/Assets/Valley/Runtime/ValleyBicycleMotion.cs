using UnityEngine;

namespace ValleyCamcorder
{
    // Rider effort and pose follow wheel contacts, independently of free head look.
    public sealed class ValleyBicycleMotion
    {
        public const float Gearing=2.6f;
        public ValleyBicycleMotion(float phase=0){Phase=phase;}
        public float Grade {get;private set;}
        public float Standing {get;private set;}
        public float Cadence {get;private set;}
        public float Effort {get;private set;}
        public float Phase {get;private set;}
        float lastSpeed;
        public float Transfer {get;private set;}
        public bool Active {get;private set;}
        public bool BackDriven {get;private set;}
        public bool Climbing {get;private set;}
        public void Sample(float dt,float grade)=>Grade=Mathf.Lerp(Grade,Mathf.Clamp(grade,-.65f,.65f),1-Mathf.Exp(-dt*6));
        public void Step(float dt,bool ready,bool pedaling,bool braking,float speed)
        {
            var accel=(speed-lastSpeed)/Mathf.Max(.001f,dt);
            lastSpeed=speed;
            float loadShift=!ready?0:braking?-Mathf.Clamp01(Mathf.Abs(speed)*.4f):
                Mathf.Clamp(accel*.32f,-.65f,1);
            Transfer=Mathf.Lerp(Transfer,loadShift,1-Mathf.Exp(-dt*6));
            Active=ready&&pedaling&&!braking&&speed>-.025f;
            BackDriven=ready&&!pedaling&&!braking&&Grade<-.025f&&speed>.08f;
            Climbing=Active&&Grade>(Climbing ? .018f : .04f);
            Standing=Mathf.Lerp(Standing,Climbing?1:0,1-Mathf.Exp(-dt*(Climbing?3.8f:3.2f)));
            var load=Mathf.Clamp01((Grade-.025f)/.15f);
            var target=(Active||BackDriven)?Mathf.Max(0,speed)*60/Gearing*(Active?1-.38f*load:1):0;
            Cadence=Mathf.Lerp(Cadence,target,1-Mathf.Exp(-dt*(braking?18:5)));
            if(Cadence<.01f)Cadence=0;
            Phase+=Cadence/60*Mathf.PI*2*dt;
            var exertion=Active ? .18f+.80f*load : 0;
            Effort=Mathf.Lerp(Effort,exertion,1-Mathf.Exp(-dt*(exertion>Effort?1.8f:.65f)));
        }
        public Vector3 Hip=>new(Mathf.Sin(Phase)*.012f*Standing,.14f*Standing,.075f*Standing+.015f*Transfer);
        float SwayAmount=>Mathf.Clamp01(Cadence/35)*(Active?1:BackDriven ? .22f : 0);
        public Vector3 CameraOffset=>new(Mathf.Sin(Phase)*(.0015f+.003f*Standing)*SwayAmount,
            Mathf.Sin(Phase*2)*(.0035f+.0055f*Standing)*SwayAmount,0);
        public Vector3 CameraAngles=>new(Mathf.Sin(Phase*2)*(.0035f+.006f*Standing)*SwayAmount*Mathf.Rad2Deg,0,
            Mathf.Sin(Phase)*(.0026f+.0055f*Standing)*SwayAmount*Mathf.Rad2Deg);
    }
}
