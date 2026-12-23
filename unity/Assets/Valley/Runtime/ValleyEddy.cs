using UnityEngine;

namespace ValleyCamcorder
{
    // Advect a floating prop inside a recirculation zone. The speed is a
    // gameplay estimate from river stations and bed depth, not a field reading.
    internal sealed class ValleyEddy : MonoBehaviour
    {
        ValleyManifest map;
        Vector3 pivot,along,across;
        Vector2 offset,velocity;
        float phase,clock,heading;
        internal Vector3 Pool { get; private set; }
        internal float Speed { get; private set; }

        internal void Bind(ValleyManifest river,Vector3 pool,Mesh mesh,int side,float depth)
        {
            map=river;
            Pool=pool;
            pivot=mesh.bounds.center;
            phase=side*2.7f;
            var banks=map.river;
            float index=(-pool.z-banks[0].z)/(banks[1].z-banks[0].z);
            int i=Mathf.Clamp(Mathf.FloorToInt(index),0,banks.Length-2);
            var tangent=Vector2.Lerp(ValleyWater.StationFlow(map,i),ValleyWater.StationFlow(map,i+1),index-i).normalized;
            along=new Vector3(tangent.x,0,tangent.y);
            across=Vector3.Cross(Vector3.up,along)*(side==0?1:-1);
            float width=Mathf.Lerp(banks[i].right-banks[i].left,banks[i+1].right-banks[i+1].left,index-i);
            float channel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,1.6f,depth));
            Speed=.21f*Mathf.Lerp(1.23f,.70f,channel)*Mathf.Clamp(50/width,.65f,1.3f);
            ResetDrift();
        }

        internal void ResetDrift()
        {
            velocity=Vector2.zero;
            offset=new Vector2(.154f,0);
            clock=0;
            heading=phase*29-48;
            Pose();
        }

        void LateUpdate()=>Advance(Time.deltaTime,1+map.rise*1.4f);

        internal void Advance(float dt,float flowScale)
        {
            while(dt>0)
            {
                float step=Mathf.Min(dt,1f/60);
                dt-=step;
                clock+=step;
                // The river-facing edge moves downstream; the bank side returns.
                float rate=Speed*Mathf.Max(0,flowScale)*(1+.16f*Mathf.Sin(clock*1.34f+phase));
                var tangent=new Vector2(-offset.y,offset.x)/.18f;
                var target=rate*(tangent*(1+offset.x*.92f)+offset*(.16f-offset.magnitude)*42);
                velocity=Vector2.Lerp(velocity,target,1-Mathf.Exp(-step*5.1f));
                offset=Vector2.ClampMagnitude(offset+step*velocity,.206f);
                var current=across*velocity.x+along*velocity.y;
                if(current.sqrMagnitude>.00001f)
                    heading=Mathf.LerpAngle(heading,Mathf.Atan2(-current.z,current.x)*Mathf.Rad2Deg,1-Mathf.Exp(-step*2));
            }
            Pose();
        }

        void Pose()
        {
            float wave=clock*3.27f+phase;
            var centre=Pool+across*offset.x+along*offset.y;
            centre.y=map.WaterLevel(centre)+.006f+.005f*Mathf.Sin(wave)+.002f*Mathf.Cos(1.71f*wave);
            var tilt=Quaternion.Euler(9*Mathf.Sin(wave*.77f),heading,
                3.2f*Mathf.Cos(wave)+1.4f*Mathf.Sin(wave*1.87f));
            transform.SetPositionAndRotation(centre-tilt*pivot,tilt);
        }
    }
}
