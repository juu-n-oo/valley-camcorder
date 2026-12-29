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
        float lastSpeed,charge,rampTime,peakGrade,cooldown;
        bool airborne;
        // Only arm on a sustained ascent. A brake wheelie or a drop from level ground cannot launch.
        internal float Crest(float dt,bool drive,float speed,float slope,bool front,bool rear)
        {
            cooldown=Mathf.Max(0,cooldown-dt);
            if(airborne&&front&&rear&&cooldown<=0)airborne=false;
            if(!drive||airborne||speed<0){
                charge=rampTime=peakGrade=0;
                return 0;
            }
            charge=Mathf.Clamp(charge*Mathf.Exp(-dt*.64f)+speed-lastSpeed,0,4);
            if(front&&rear&&slope>.105f&&slope>peakGrade*.55f){
                peakGrade=Mathf.Max(slope,peakGrade);
                rampTime+=dt;
                return 0;
            }
            bool takeoff=rampTime>=.08f&&speed>=5.5f&&charge>.18f&&
                (!front||slope<peakGrade*.55f);
            rampTime=peakGrade=0;
            if(!takeoff)return 0;
            airborne=true;cooldown=.45f;
            return Mathf.Min(4.2f,1.4f+charge*.7f);
        }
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
            float rise=.22f+.58f*Mathf.InverseLerp(.3f,6,speed)+.20f*Mathf.Clamp01(Grade*5+Mathf.Max(0,Transfer));
            Standing=Mathf.Lerp(Standing,Climbing?rise:0,1-Mathf.Exp(-dt*(Climbing?3.8f:3.2f)));
            var load=Mathf.Clamp01((Grade-.025f)/.15f);
            // Change gearing under load, preserving crank phase. Wheel rpm
            // and the sound of the freewheel continue to use road speed.
            float rim=Mathf.Max(0,speed)*60/Gearing;
            float rpm=rim<=83?rim:83+46*(1-Mathf.Exp(-(rim-83)/265));
            var target=(Active||BackDriven)?rpm*(Active?1-.38f*load:1):0;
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
