using UnityEngine;

namespace ValleyCamcorder
{
    // A slow return current below each rocky lip. Follow the local water datum
    // at the centre of the vessel, not its Blender origin on the ground.
    internal sealed class ValleyEddy : MonoBehaviour
    {
        ValleyManifest map;
        Vector3 pivot;
        float phase;
        internal Vector3 Pool { get; private set; }

        internal void Bind(ValleyManifest river, Vector3 pool, Mesh mesh, int side)
        {
            map=river;
            Pool=pool;
            pivot=mesh.bounds.center;
            phase=side*2.7f;
            Sample(Time.time);
        }

        void LateUpdate()=>Sample(Time.time);

        internal void Sample(float seconds)
        {
            float angle=phase+seconds*(.53f+.06f*phase);
            float wave=seconds*3.27f+phase;
            var centre=Pool+new Vector3(.22f*Mathf.Sin(angle),0,.14f*Mathf.Cos(angle));
            centre.y=map.WaterLevel(centre)+.006f+.005f*Mathf.Sin(wave)+.002f*Mathf.Cos(1.71f*wave);
            var tilt=Quaternion.Euler(9*Mathf.Sin(wave*.77f),-48+phase*29+22*Mathf.Sin(angle),
                3.2f*Mathf.Cos(wave)+1.4f*Mathf.Sin(wave*1.87f));
            transform.SetPositionAndRotation(centre-tilt*pivot,tilt);
        }
    }
}
