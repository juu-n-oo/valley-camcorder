using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Each fixture owns its mesh copies. Repeated impacts never edit a shared parked-car asset.
    public sealed class ValleyVehicleDamage : MonoBehaviour
    {
        sealed class Skin
        {
            public Mesh mesh;
            public Vector3[] rest, current;
            public MeshCollider collider;
            public Transform transform;
            public bool painted;
        }

        readonly List<Skin> skins=new();
        float accumulated;
        internal int Stage { get; private set; }
        internal float MaximumDepth { get; private set; }

        void Awake()
        {
            var owner=GetComponent<ValleyFixture>();
            foreach(var filter in GetComponentsInChildren<MeshFilter>())
            {
                if(filter.GetComponentInParent<ValleyFixture>()!=owner) continue;
                var render=filter.GetComponent<MeshRenderer>();
                if(!render || !render.sharedMaterial) continue;
                var mesh=filter.mesh;
                skins.Add(new Skin {mesh=mesh,rest=mesh.vertices,current=mesh.vertices,
                    collider=filter.GetComponent<MeshCollider>(),transform=filter.transform,
                    painted=render.sharedMaterial.HasProperty("_Kind")&&render.sharedMaterial.GetInt("_Kind") is 39 or 58 or 59});
            }
        }

        internal void Apply(Vector3 at,Vector3 direction,float impulse)
        {
            if(skins.Count==0 || impulse<=.17f) return;
            accumulated+=impulse;
            Stage=accumulated<.9f ? 1 : accumulated<2.4f ? 2 : accumulated<5.2f ? 3 : 4;
            var inward=direction.sqrMagnitude>.001f ? direction.normalized : (transform.position-at).normalized;
            if(inward.sqrMagnitude<.01f) return;
            float radius=.20f+.14f*Mathf.Sqrt(Mathf.Min(impulse,2));
            float depth=.006f+.018f*Mathf.Min(impulse,2)+.002f*Stage;
            foreach(var skin in skins)
            {
                var local=skin.transform.InverseTransformPoint(at);
                if(skin.mesh.bounds.SqrDistance(local)>.65f*.65f) continue;
                var press=skin.transform.InverseTransformVector(inward);
                var axis=press.normalized;
                bool changed=false;
                for(int i=0;i<skin.current.Length;i++)
                {
                    var separation=skin.current[i]-local;
                    var along=Vector3.Dot(separation,axis);
                    if(Mathf.Abs(along)>.45f) continue;
                    var distance=(separation-axis*along).magnitude;
                    if(distance>=radius) continue;
                    float reach=1-Mathf.SmoothStep(0,1,distance/radius);
                    var offset=skin.current[i]-skin.rest[i]+press*(depth*reach*reach);
                    offset=Vector3.ClampMagnitude(offset,.24f);
                    skin.current[i]=skin.rest[i]+offset;
                    if(skin.painted) MaximumDepth=Mathf.Max(MaximumDepth,offset.magnitude);
                    changed=true;
                }
                if(!changed) continue;
                skin.mesh.vertices=skin.current;
                skin.mesh.RecalculateNormals();
                skin.mesh.RecalculateBounds();
                if(skin.collider)
                {
                    skin.collider.sharedMesh=null;
                    skin.collider.sharedMesh=skin.mesh;
                }
            }
        }

        void OnDestroy()
        {
            foreach(var skin in skins) if(skin.mesh) Destroy(skin.mesh);
        }
    }
}
