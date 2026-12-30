using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // The car never moves as a unit. Its tyre travel, breakable panes,
    // lamps and fitted Starex panels stay independent even in a long lens.
    // An intact finish can share a draw only until the first change of pose.
    internal sealed class ValleyParkedShell
    {
#pragma warning disable CS0649
        [Serializable] sealed class Catalog { public Slot[] cars; }
        [Serializable] sealed class Slot { public int car,root;public Coat[] coats; }
        [Serializable] sealed class Coat { public int id,style,faces;public int[] owners,meshes; }
#pragma warning restore CS0649
        readonly LODGroup group;
        readonly Renderer[] combined;
        bool retired;
        internal bool Intact=>!retired&&group;
        internal LODGroup Controller=>group;

        ValleyParkedShell(LODGroup group,Renderer[] combined)
        {
            this.group=group;
            this.combined=combined;
        }
        internal void Retire()
        {
            if(retired)return;
            retired=true;
            if(group)group.ForceLOD(0);
            foreach(var far in combined)if(far)far.enabled=false;
        }

        internal static HashSet<MeshRenderer> Build(ValleyManifest map,ValleyFixture[] items)
        {
            if(!BattleRules.Has("--park-bundle")||BattleRules.Has("--park-legacy-distance"))return null;
            var sheet=Resources.Load<TextAsset>("ShellCoats");
            var catalog=sheet?JsonUtility.FromJson<Catalog>(sheet.text):null;
            if(catalog?.cars==null)return null;
            var models=new Dictionary<string,Mesh>();
            foreach(var mesh in Resources.LoadAll<Mesh>("ParkedShell"))models[mesh.name]=mesh;
            if(models.Count==0)return null;
            var set=new HashSet<MeshRenderer>();
            var originals=new List<MeshRenderer>(128);
            var copies=new List<(Mesh mesh,MeshRenderer sample)>(16);
            var finishes=new List<MeshRenderer>(36);
            var owners=new HashSet<int>();
            var seen=new HashSet<MeshRenderer>();
            int count=0,draws=0,skipped=0;
            bool trace=BattleRules.Has("--park-shell-review");
            long faces=0;
            foreach(var c in catalog.cars){
                if((uint)c.root>=(uint)items.Length||!items[c.root]||map.objects[c.root].car!=c.car)continue;
                var root=items[c.root].transform;
                originals.Clear();copies.Clear();owners.Clear();seen.Clear();
                // The catalog contains only rigid material islands. If a
                // source, finish, grade or replacement has changed, keep
                // the old per-piece path for that entire coating.
                foreach(var spec in c.coats){
                    if(!models.TryGetValue($"ValleyMesh-{spec.id}-{spec.style}",out var mesh)||
                       mesh.subMeshCount!=1||mesh.GetIndexCount(0)!=spec.faces*3||
                       spec.owners.Length!=spec.meshes.Length||spec.owners.Length<2){skipped++;continue;}
                    finishes.Clear();
                    string refusal=null;
                    for(int i=0;i<spec.owners.Length;i++){
                        int j=spec.owners[i];
                        if((uint)j>=(uint)items.Length||!items[j]||map.objects[j].car!=c.car||
                           items[j].Broken||items[j].opened||items[j].TryGetComponent<ValleyVehicleDamage>(out _)){refusal="state";break;}
                        var owner=items[j];
                        if(!AtRest(map.objects[c.root],map.objects[j],root,owner.transform)){refusal="pose";break;}
                        var tr=owner.transform;
                        string key=$"ValleyMesh-{spec.meshes[i]}-{spec.style}";
                        MeshRenderer match=null;
                        for(int k=0;k<tr.childCount;k++){
                            var child=tr.GetChild(k);
                            if(child.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh&&f.sharedMesh.name==key){
                                match=child.GetComponent<MeshRenderer>();
                                break;
                            }
                        }
                        if(!match||!match.enabled||!match.gameObject.activeInHierarchy||match.forceRenderingOff||
                            !match.sharedMaterial||match.HasPropertyBlock()||seen.Contains(match)||
                            match.isPartOfStaticBatch||match.transform.localPosition.sqrMagnitude>.000001f){
                            refusal=!match?"missing":match.HasPropertyBlock()?"block":match.forceRenderingOff?"hidden":"renderer";
                            break;
                        }
                        if(finishes.Count>0&&!Compatible(finishes[0],match)){refusal="surface";break;}
                        finishes.Add(match);
                    }
                    if(finishes.Count!=spec.owners.Length){
                        int miss=finishes.Count;
                        if(trace)Debug.Log($"PARK SPLIT car={c.car} coat={spec.style} owner={spec.owners[miss]} mesh={spec.meshes[miss]} reason={refusal}");
                        skipped++;
                        continue;
                    }
                    foreach(var owner in spec.owners)owners.Add(owner);
                    foreach(var r in finishes){originals.Add(r);seen.Add(r);}
                    copies.Add((mesh,finishes[0]));
                    faces+=spec.faces;
                }
                if(originals.Count==0)continue;
                var body=new GameObject("Intact parked car "+c.car);
                // A sibling, never inside a hittable or animated fixture.
                body.transform.SetParent(root.parent,false);
                body.transform.SetLocalPositionAndRotation(root.localPosition,root.localRotation);
                body.transform.localScale=root.localScale;
                var group=body.AddComponent<LODGroup>();
                var far=new Renderer[copies.Count];
                for(int k=0;k<copies.Count;k++){
                    var (mesh,sample)=copies[k];
                    var go=new GameObject("Distant "+mesh.name){layer=sample.gameObject.layer};
                    go.transform.SetParent(body.transform,false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var draw=go.AddComponent<MeshRenderer>();
                    draw.sharedMaterial=sample.sharedMaterial;
                    draw.renderingLayerMask=sample.renderingLayerMask;
                    draw.shadowCastingMode=sample.shadowCastingMode;
                    draw.receiveShadows=sample.receiveShadows;
                    draw.lightProbeUsage=sample.lightProbeUsage;
                    draw.reflectionProbeUsage=sample.reflectionProbeUsage;
                    draw.allowOcclusionWhenDynamic=sample.allowOcclusionWhenDynamic;
                    far[k]=draw;
                }
                var levels=new[]{new LOD(.06f,originals.ToArray()),new LOD(0,far)};
                group.SetLODs(levels);
                group.RecalculateBounds();
                Vector3 scale=body.transform.lossyScale;
                float extent=group.size*Mathf.Max(Mathf.Abs(scale.x),Mathf.Max(Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
                levels[0].screenRelativeTransitionHeight=Mathf.Clamp(extent*.024f,.001f,.16f);
                group.SetLODs(levels);
                var shell=new ValleyParkedShell(group,far);
                // A child surface can follow its parent's pivot. Listen on
                // every owner up to the hinge, including uncoated handles.
                foreach(var j in owners){
                    for(int p=j;p>=0&&p<items.Length&&map.objects[p].car==c.car;p=map.objects[p].parent){
                        var part=items[p];
                        if(!part||part.distantShell==shell)break;
                        part.distantShell=shell;
                    }
                }
                foreach(var r in originals)set.Add(r);
                count++;draws+=far.Length;
            }
            if(BattleRules.Developer||BattleRules.Has("--frame-report")||BattleRules.Has("--park-shell-review"))
                Debug.Log($"PARK SHELL cars={count} near={set.Count} draws={draws} triangles={faces} skipped={skipped}");
            FieldStartup.FinishScenery("parkedShell",models.Values);
            return set;
        }

        static bool Compatible(MeshRenderer a,MeshRenderer b)=>
            a.sharedMaterial==b.sharedMaterial&&a.gameObject.layer==b.gameObject.layer&&
            a.renderingLayerMask==b.renderingLayerMask&&a.shadowCastingMode==b.shadowCastingMode&&
            a.receiveShadows==b.receiveShadows&&a.lightProbeUsage==b.lightProbeUsage&&
            a.reflectionProbeUsage==b.reflectionProbeUsage;

        static bool AtRest(ValleyManifest.Part anchor,ValleyManifest.Part piece,Transform root,Transform actual)
        {
            var a=anchor.matrix;var b=piece.matrix;
            if(a==null||b==null||a.Length!=16||b.Length!=16)return false;
            var right=new Vector3(a[0],a[1],-a[2]);
            var up=new Vector3(a[4],a[5],-a[6]);
            var front=new Vector3(-a[8],-a[9],a[10]);
            var origin=new Vector3(a[12],a[13],-a[14]);
            var rest=new Matrix4x4(new Vector4(right.x,right.y,right.z,0),new Vector4(up.x,up.y,up.z,0),
                new Vector4(front.x,front.y,front.z,0),new Vector4(origin.x,origin.y,origin.z,1));
            var transfer=root.localToWorldMatrix*rest.inverse;
            var current=actual.localToWorldMatrix;
            for(int i=0;i<4;i++){
                int j=4*i;
                var column=new Vector4(b[j],b[j+1],-b[j+2],b[j+3]);
                if(i==2)column=-column;
                if((transfer*column-current.GetColumn(i)).sqrMagnitude>.000009f)return false;
            }
            return true;
        }
    }
}
