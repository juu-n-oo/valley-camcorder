using UnityEngine;

namespace ValleyCamcorder
{
    // The body, straps, zip and handle are one authored mesh. Filtering the
    // acceleration at the shoulder also picks up turns, footfalls and the
    // small lift from adjusting a strap. Never move gear colliders or grips.
    [DefaultExecutionOrder(560)]
    internal sealed class ValleyPackSpring:MonoBehaviour
    {
        internal static readonly int TurnId=Shader.PropertyToID("_PackTurn");
        internal static readonly int ShiftId=Shader.PropertyToID("_PackShift");
        internal static readonly Vector3 Pivot=new(0,.038f,-.146f);
        static MaterialPropertyBlock paint;
        Renderer surface;
        Vector3 previous,filtered;
        Spring load;
        bool tracked,started,applied;

        // Under-damped response to the change in carrier velocity. Exact
        // integration between impulses avoids a different spring at low fps.
        internal struct Spring
        {
            internal Vector3 offset;
            Vector3 rate;

            static void Stop(ref float p,ref float v,float lo,float hi)
            {
                if(p<lo){p=lo;v=Mathf.Max(0,-.1f*v);}
                if(p>hi){p=hi;v=Mathf.Min(0,-.16f*v);}
            }

            internal void Step(Vector3 impulse,float dt)
            {
                const float damping=12,stiffness=22*22;
                float w=Mathf.Sqrt(stiffness-damping*damping);
                float decay=Mathf.Exp(-damping*dt);
                float c=decay*Mathf.Cos(w*dt),s=decay*Mathf.Sin(w*dt)/w;
                rate-=impulse*.31f;
                var next=offset*(c+damping*s)+rate*s;
                rate=rate*(c-damping*s)-offset*(stiffness*s);
                offset=next;
                Stop(ref offset.x,ref rate.x,-.017f,.017f);
                Stop(ref offset.y,ref rate.y,-.019f,.016f);
                // The back stops forward travel sooner than a taut strap
                // stops the pack trailing behind an accelerating shoulder.
                Stop(ref offset.z,ref rate.z,-.023f,.007f);
            }
        }
        internal static float Detail(float distance2)=>
            1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(12*12,20*20,distance2));

        void Awake()=>surface=GetComponent<Renderer>();
        void OnDisable()=>ResetLoad();

        void ResetLoad()
        {
            tracked=started=false;
            load=default;
            if(applied&&surface)Publish(default);
        }

        void Publish(Vector3 travel)
        {
            bool active=travel.sqrMagnitude>1e-10f;
            if(!active&&!applied)return;
            // The lower bag is about 38 cm below the top seam. Fold most of
            // its horizontal excursion into a swing around the shoulder tabs.
            const float swing=.8f/.38f*Mathf.Rad2Deg;
            var turn=Quaternion.Euler(-travel.z*swing,0,travel.x*swing);
            var shift=Pivot-turn*Pivot+new Vector3(.2f*travel.x,travel.y,.2f*travel.z);
            paint??=new MaterialPropertyBlock();
            surface.GetPropertyBlock(paint);
            paint.SetVector(TurnId,new Vector4(turn.x,turn.y,turn.z,turn.w));
            paint.SetVector(ShiftId,new Vector4(shift.x,shift.y,shift.z,active?1:0));
            surface.SetPropertyBlock(paint);
            applied=active;
        }

        void LateUpdate()
        {
            if(!surface)return;
            var at=transform.TransformPoint(Pivot);
            bool inspected=ValleyClothEdge.SamplePose(at,out float distance2,out float dt,out bool reset);
            if(reset)ResetLoad();
            if(distance2>=20*20||(!inspected&&!surface.isVisible)){
                ResetLoad();return;
            }
            if(dt<=0)return;
            var delta=at-previous;
            previous=at;
            if(!tracked||dt>.16f||delta.sqrMagnitude>Mathf.Max(.16f,24*24*dt*dt)){
                ResetLoad();tracked=true;return;
            }
            var v=delta/dt;
            if(!started){filtered=v;started=true;return;}
            var change=(v-filtered)*(1-Mathf.Exp(-40*dt));
            filtered+=change;
            load.Step(transform.InverseTransformVector(change),dt);
            Publish(load.offset*Detail(distance2));
        }
    }
}
