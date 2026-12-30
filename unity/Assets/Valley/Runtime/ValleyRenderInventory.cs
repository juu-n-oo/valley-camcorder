using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // Opt in with --match-natural --frame-report --draw-census only.
    // Traversing all renderers perturbs the measurement. The csv is for
    // picking assets to profile, never for normal frame-time comparisons.
    internal sealed class ValleyRenderInventory
    {
        internal Camera view;
        readonly float[] moments={.95f,6.1f,8.6f,17.0f,28.5f,32.5f,45,54};
        int key;
        readonly StringBuilder rows=new("frame,seconds,callCounter,triangleCounter,class,mesh,range,instances,visible,submeshes,triangles,cast,receive,shadowTriangles\n");
        readonly Dictionary<Transform,string> roots=new(4096);
        readonly Dictionary<(string kind,string label,int band),Totals> sums=new(512);
        readonly Dictionary<Mesh,(string name,int calls,long tris)> models=new(512);
        struct Totals
        {
            public int instances,visible,calls,cast,receive;
            public long triangles,shadowTriangles;
        }

        static string Escape(string id)=>id.Replace(',',' ').Replace('"',' ').Replace('\n',' ').Replace('\r',' ');
        string Category(Transform t)
        {
            if(!t)return "other";
            if(roots.TryGetValue(t,out var found))return found;
            if(t.TryGetComponent<ValleyBicycle>(out _))found="bicycle";
            else if(t.TryGetComponent<ValleyHouseArmor>(out _))found="vehicle";
            else if(t.TryGetComponent<ValleyCharacterDemo>(out _))found="soldier";
            else if(t.TryGetComponent<ValleyPlayer>(out _))found="player";
            else if(t.TryGetComponent<ValleyFixture>(out var item))found="fixture "+Escape(item.kind??"");
            else found=t.parent?Category(t.parent):Escape(t.name);
            return roots[t]=found;
        }
        internal void Sample(float seconds,int frame,long calls,long triangles)
        {
            if(!view||key>=moments.Length||seconds<moments[key])return;
            key++;
            double then=Time.realtimeSinceStartupAsDouble;
            roots.Clear();sums.Clear();models.Clear();
            var planes=GeometryUtility.CalculateFrustumPlanes(view);
            var eye=view.transform.position;
            int count=0,unclassified=0;
            long total=0;
            // Include all geometry in the main frustum and count renderers
            // reported visible separately. isVisible includes shadow and
            // secondary cameras. Submeshes are not necessarily draw calls.
            foreach(var obj in UnityEngine.Object.FindObjectsByType<Renderer>()){
                if(!obj.enabled||obj.forceRenderingOff||(view.cullingMask&(1<<obj.gameObject.layer))==0)continue;
                var bounds=obj.bounds;
                if(!GeometryUtility.TestPlanesAABB(planes,bounds))continue;
                Mesh mesh=null;
                if(obj is SkinnedMeshRenderer skin)mesh=skin.sharedMesh;
                else if(obj is MeshRenderer&&obj.TryGetComponent<MeshFilter>(out var filter))mesh=filter.sharedMesh;
                if(!mesh){unclassified++;continue;}
                if(!models.TryGetValue(mesh,out var info)){
                    int parts=mesh.subMeshCount;
                    long faces=0;
                    for(int i=0;i<parts;i++)if(mesh.GetTopology(i)==MeshTopology.Triangles)faces+=mesh.GetIndexCount(i)/3;
                    models[mesh]=info=(Escape(mesh.name),parts,faces);
                }
                var sq=bounds.SqrDistance(eye);
                var kind=Category(obj.transform);
                if(kind.StartsWith("fixture car",StringComparison.Ordinal)&&obj.name==ValleyParkedDetail.Child)
                    kind+=" distant";
                var bucket=(kind,info.name,sq<144?0:sq<1600?12:sq<14400?40:120);
                sums.TryGetValue(bucket,out var s);
                s.instances++;count++;
                if(obj.isVisible)s.visible++;
                if(obj.shadowCastingMode!=ShadowCastingMode.ShadowsOnly){
                    s.calls+=info.calls;s.triangles+=info.tris;total+=info.tris;
                }
                if(obj.shadowCastingMode!=ShadowCastingMode.Off){s.cast++;s.shadowTriangles+=info.tris;}
                if(obj.receiveShadows)s.receive++;
                sums[bucket]=s;
            }
            foreach(var row in sums){
                var i=row.Key;var s=row.Value;
                rows.AppendLine(FormattableString.Invariant($"{frame},{seconds:F3},{calls},{triangles},{i.kind},{i.label},{i.band},{s.instances},{s.visible},{s.calls},{s.triangles},{s.cast},{s.receive},{s.shadowTriangles}"));
            }
            ValleyForest.ReportTrees=true;
            Debug.Log($"RENDER AUDIT frame={frame} at={seconds:F2} eye={eye:F1} objects={count} nonmesh={unclassified} frustum={total} scopeMs={(Time.realtimeSinceStartupAsDouble-then)*1000:F1} benchmark=False");
        }
        internal void Save(string folder,int round)
        {
            File.WriteAllText(Path.Combine(folder,"DrawCensus-"+round+".csv"),rows.ToString());
        }
    }
}
