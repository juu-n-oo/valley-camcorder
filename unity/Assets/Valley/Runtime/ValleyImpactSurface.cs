using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        // The walkable collision proxy encloses the whole bowl/tank. Intersect
        // the actual imported shell once per strike so a mark cannot hang in
        // the gap under the basin or stay hidden inside the pedestal.
        sealed class BathShell
        {
            public Vector3[] points;
            public int[] triangles;
        }
        readonly Dictionary<Mesh,BathShell> bathShells=new();
        readonly List<MeshFilter> struckSurfaces=new(8);
        readonly List<MeshRenderer> struckPlaster=new(6);
        readonly MaterialPropertyBlock wallDamage=new();
        internal int surfaceHits;
        internal float glazeTravel;

        internal Vector3 ShellImpact(ValleyFixture item,Vector3 impact,Vector3 direction)
        {
            if(direction.sqrMagnitude<.00001f)return impact;
            var approach=direction.normalized;
            item.GetComponentsInChildren(false,struckSurfaces);
            var start=impact-approach*.053f;
            var at=impact;
            float best=.68f;
            foreach(var face in struckSurfaces){
                var mesh=face.sharedMesh;
                // Ignore the taps and water. Only the glazed shell has this profile.
                if(!mesh||!mesh.isReadable||mesh.bounds.size.y<.67f||mesh.bounds.size.x<.35f)continue;
                if(!bathShells.TryGetValue(mesh,out var shell)){
                    shell=new BathShell {points=mesh.vertices,triangles=mesh.triangles};
                    bathShells.Add(mesh,shell);
                }
                var basis=face.transform.worldToLocalMatrix;
                var ray=basis.MultiplyVector(approach);
                var origin=basis.MultiplyPoint3x4(start);
                var v=shell.points;var f=shell.triangles;
                for(int i=0;i<f.Length;i+=3){
                    var a=v[f[i]];var e=v[f[i+1]]-a;var g=v[f[i+2]]-a;
                    var axis=Vector3.Cross(ray,g);
                    float det=Vector3.Dot(e,axis);
                    if(Mathf.Abs(det)<1e-9f)continue;
                    var from=origin-a;
                    float u=Vector3.Dot(from,axis)/det;
                    if(u<-.00001f||u>1.00001f)continue;
                    var plane=Vector3.Cross(from,e);
                    float w=Vector3.Dot(ray,plane)/det;
                    if(w<-.00001f||u+w>1.00001f)continue;
                    float t=Vector3.Dot(g,plane)/det;
                    if(t>=0&&t<best)best=t;
                }
            }
            if(best<.68f){
                at=start+approach*best;
                surfaceHits++;
                glazeTravel=(impact-at).magnitude;
            }
            return at;
        }

        // Reuse the shell's impact channels for this wall alone. Tube fittings,
        // glass, doors and switches keep their own wear even when parented here.
        internal void PlasterHit(ValleyFixture wall,Vector3 location,float dose)
        {
            if((player.transform.position-location).sqrMagnitude>96*96)return;
            wall.GetComponentsInChildren(false,struckPlaster);
            foreach(var part in struckPlaster){
                if(part.GetComponentInParent<ValleyFixture>()!=wall)continue;
                part.GetPropertyBlock(wallDamage);
                var prev=wallDamage.GetVector("_GlazeImpactA");
                var next=new Vector4(location.x,location.y,location.z,-(.11f+.45f*dose));
                if(prev.w<0&&((Vector3)prev-location).sqrMagnitude<.004f){
                    next=new Vector4(prev.x,prev.y,prev.z,Mathf.Min(prev.w,next.w));
                }else wallDamage.SetVector("_GlazeImpactB",prev);
                wallDamage.SetVector("_GlazeImpactA",next);
                part.SetPropertyBlock(wallDamage);
            }
            if(dose>.22f)Chips(location,Vector3.up,false,Mathf.Min(1,dose),null,true);
        }
    }
}
