using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Each fixture owns its mesh copies. Repeated impacts never edit a shared parked-car asset.
    public sealed class ValleyVehicleDamage : MonoBehaviour
    {
        sealed class Skin
        {
            public MeshFilter view;
            public Mesh source,mesh;
            public Vector3[] rest,current,normals,authored;
            public Bounds influence;
            // A vehicle can have hundreds of authored parts. Do not allocate
            // unique render buffers (or even read back positions) for distant
            // trim, the entire cabin and the roof because the door was hit.
            public void Commit(){
                if(!mesh){
                    mesh=Object.Instantiate(source);
                    view.sharedMesh=mesh;
                    mesh.MarkDynamic();
                    var bounds=source.bounds;
                    bounds.Expand(.48f);
                    mesh.bounds=bounds;
                }
                const UnityEngine.Rendering.MeshUpdateFlags flags=UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds;
                mesh.SetVertices(current,0,current.Length,flags);
                if(normals.Length==current.Length)mesh.SetNormals(normals,0,normals.Length,flags);
            }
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
            var housing=GetComponent<ValleyLampMount>();
            if(owner)owner.distantShell?.Retire();
            // ForceLOD only selects a draw level. Retire the intact copies
            // too, so geometry queries and detached pieces cannot find an
            // undeformed outer panel on the damaged part.
            if(owner&&TryGetComponent<LODGroup>(out var group))group.ForceLOD(0);
            foreach(var filter in GetComponentsInChildren<MeshFilter>())
            {
                if(filter.GetComponentInParent<ValleyFixture>()!=owner)continue;
                if(filter.name==ValleyParkedDetail.Child){
                    filter.gameObject.SetActive(false);
                    continue;
                }
                // Independent glass breaks on its fixture. Denting its render
                // mesh here would separate it from its moving hit surface.
                if(housing&&housing.optics.Contains(filter))continue;
                var render=filter.GetComponent<MeshRenderer>();
                if(!render || render.forceRenderingOff || !render.sharedMaterial) continue;
                var mesh=filter.sharedMesh;
                if(!mesh)continue;
                mesh=ValleyVanPanels.Bendable(mesh);
                if(!mesh.isReadable)continue;
                skins.Add(new Skin {view=filter,source=mesh,influence=mesh.bounds,
                    transform=filter.transform,
                    painted=ValleyVanPanels.IsPanelPaint(render.sharedMaterial)||
                        (render.sharedMaterial.HasProperty("_Kind")&&render.sharedMaterial.GetInt("_Kind") is 39 or 58 or 59)});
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
            float squareRadius=radius*radius;
            double start=FieldTrace.Timing?Time.realtimeSinceStartupAsDouble:0;
            int tested=0,edited=0,uploaded=0;
            double uploadTime=0;
            foreach(var skin in skins)
            {
                if(!skin.view||!skin.source)continue;
                var local=skin.transform.InverseTransformPoint(at);
                // The influence is a short cylinder with a rounded falloff.
                // A circumscribed sphere is conservative with any impact angle.
                if(skin.influence.SqrDistance(local)>.45f*.45f+squareRadius)continue;
                skin.rest??=skin.source.vertices;
                var points=skin.current??skin.rest;
                tested+=points.Length;
                var press=skin.transform.InverseTransformVector(inward);
                var axis=press.normalized;
                bool changed=false;
                for(int i=0;i<points.Length;i++)
                {
                    var separation=points[i]-local;
                    var along=Vector3.Dot(separation,axis);
                    if(Mathf.Abs(along)>.45f) continue;
                    var radial=separation-axis*along;
                    if(radial.sqrMagnitude>=squareRadius)continue;
                    float distance=radial.magnitude,t=distance/radius;
                    float reach=1-t*t*(3-2*t);
                    var before=points[i]-skin.rest[i];
                    // As the folded sheet approaches its depth limit it
                    // increasingly resists additional loading. This preserves
                    // a rounded highlight across a repeated strike.
                    float prior=Vector3.Dot(before,axis);
                    float reserve=Mathf.Clamp01((.24f-prior)/.14f);
                    float load=depth*reach*reach;
                    var offset=Vector3.ClampMagnitude(before+press*(load*reserve),.24f);
                    if((offset-before).sqrMagnitude<1e-14f)continue;
                    if(skin.current==null){
                        skin.current=(Vector3[])skin.rest.Clone();
                        skin.normals=skin.source.normals;
                        skin.influence.Expand(.48f);
                    }
                    skin.current[i]=skin.rest[i]+offset;
                    // Inverse-transpose of the local dent deformation. Its
                    // radial gradient is perpendicular to the pressing axis.
                    // Preserve the authored split normals beyond the footprint.
                    if(skin.normals.Length==points.Length&&distance>.00001f){
                        var n=skin.normals[i];
                        float gain=12*depth*reach*t*(1-t)*reserve/(distance*radius);
                        // The gradient of the old fold decays with the same
                        // derivative as the deformation above. Scale only
                        // the part introduced by bending, not the base coat.
                        if(prior>.1f&&reserve>0){
                            skin.authored??=skin.source.normals;
                            var original=skin.authored[i];
                            float dot=Vector3.Dot(original,axis);
                            if(Mathf.Abs(dot)>.002f){
                                float k=Vector3.Dot(n,axis)/dot;
                                if(k>0&&k<8)n=Vector3.Lerp(n,original*k,load*press.magnitude/.14f);
                            }
                        }
                        if(offset.sqrMagnitude>=.05759f)
                            gain*=Mathf.Clamp01((offset-before).magnitude/Mathf.Max(.00001f,press.magnitude*depth*reach*reach));
                        skin.normals[i]=(n+radial*(gain*Vector3.Dot(n,press))).normalized;
                    }
                    if(skin.painted)MaximumDepth=Mathf.Max(MaximumDepth,offset.magnitude);
                    edited++;changed=true;
                }
                if(!changed)continue;
                double commitStart=start>0?Time.realtimeSinceStartupAsDouble:0;
                skin.Commit();
                if(start>0)uploadTime+=Time.realtimeSinceStartupAsDouble-commitStart;
                uploaded+=points.Length;
            }
            if(start>0){
                double ms=1000*(Time.realtimeSinceStartupAsDouble-start);
                if(ms>=1)FieldTrace.Record($"DENT frame={Time.frameCount} name={name} ms={ms:F2} skins={skins.Count} tested={tested} edited={edited} upload={uploaded} uploadMs={1000*uploadTime:F2}");
            }
        }

        void OnDestroy()
        {
            foreach(var skin in skins) if(skin.mesh) Destroy(skin.mesh);
        }
    }
}
