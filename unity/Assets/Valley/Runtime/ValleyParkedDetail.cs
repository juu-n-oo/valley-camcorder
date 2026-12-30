using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Variant 1 comes from the exact parked part in Source/World.json.
    // Use the engine's per-camera screen size selection for mirrors, optics
    // and the deployment view. No per-frame mesh swaps or physics updates.
    internal static class ValleyParkedDetail
    {
        internal const string Child="Distant coating";
        internal static void Fit(ValleyManifest data,ValleyFixture[] items)
        {
            if(BattleRules.Has("--parking-original"))return;
            // Match angular detail, including optics. Unity multiplies the
            // relative object size by QualitySettings.lodBias before selection.
            bool previous=BattleRules.Has("--park-legacy-distance");
            var models=new Dictionary<string,Mesh>();
            foreach(var mesh in Resources.LoadAll<Mesh>("ParkedDistance"))models[mesh.name]=mesh;
            if(models.Count==0)return;
            var bundled=ValleyParkedShell.Build(data,items);
            var surfaces=new List<MeshRenderer>();
            var near=new List<Renderer>();
            var far=new List<Renderer>();
            var block=new MaterialPropertyBlock();
            long before=0,after=0;
            int tiers=0,parts=0;
            var fleet=new HashSet<int>();
            for(int i=0;i<items.Length;i++){
                var item=items[i];
                int car=data.objects[i].car;
                if(!item||car<0||item.TryGetComponent<LODGroup>(out _))continue;
                item.GetComponentsInChildren<MeshRenderer>(true,surfaces);
                near.Clear();far.Clear();
                foreach(var skin in surfaces){
                    if(!skin.enabled||skin.forceRenderingOff||skin.isPartOfStaticBatch||bundled!=null&&bundled.Contains(skin)||
                       !skin.TryGetComponent<MeshFilter>(out var view)||!view.sharedMesh||
                       !models.TryGetValue(view.sharedMesh.name,out var proxy)||
                       skin.GetComponentInParent<ValleyFixture>()!=item)continue;
                    // Leave the high-resolution shell as the sole collision,
                    // deformation and attachment reference. Moving parts carry
                    // their alternate under the same pivot, not on a fixed car.
                    var src=view.sharedMesh;
                    if(src.subMeshCount!=1||proxy.subMeshCount!=1||proxy.GetIndexCount(0)>=src.GetIndexCount(0))continue;
                    var piece=new GameObject(Child){layer=skin.gameObject.layer};
                    piece.transform.SetParent(skin.transform,false);
                    piece.AddComponent<MeshFilter>().sharedMesh=proxy;
                    var display=piece.AddComponent<MeshRenderer>();
                    display.sharedMaterial=skin.sharedMaterial;
                    display.renderingLayerMask=skin.renderingLayerMask;
                    display.shadowCastingMode=skin.shadowCastingMode;
                    display.receiveShadows=skin.receiveShadows;
                    display.lightProbeUsage=skin.lightProbeUsage;
                    display.reflectionProbeUsage=skin.reflectionProbeUsage;
                    display.probeAnchor=skin.probeAnchor;
                    display.allowOcclusionWhenDynamic=skin.allowOcclusionWhenDynamic;
                    if(skin.HasPropertyBlock()){
                        skin.GetPropertyBlock(block);display.SetPropertyBlock(block);
                    }
                    before+=src.GetIndexCount(0)/3;after+=proxy.GetIndexCount(0)/3;
                    near.Add(skin);far.Add(display);
                }
                if(near.Count==0)continue;
                var group=item.gameObject.AddComponent<LODGroup>();
                var layers=new[]{new LOD(.04f,near.ToArray()),new LOD(0,far.ToArray())};
                group.SetLODs(layers);
                group.RecalculateBounds();
                // On the project's 2x baseline at 60 degrees, the original
                // 0.0085 scale kept the detailed tyre and trim past 200 m.
                // At 0.024 the handoff is ~72 m (13 pixels/m at 1080p).
                // Higher model quality and a narrow scope extend this range.
                var scale=item.transform.lossyScale;
                float extent=group.size*Mathf.Max(Mathf.Abs(scale.x),Mathf.Max(Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
                layers[0].screenRelativeTransitionHeight=previous
                    ?Mathf.Clamp(extent*.0085f,.0006f,.06f)
                    :Mathf.Clamp(extent*.024f,.0006f,.146f);
                group.SetLODs(layers);
                tiers++;fleet.Add(car);parts+=near.Count;
            }
            if(BattleRules.Developer||BattleRules.Has("--frame-report"))
                Debug.Log($"PARK DETAIL sets={tiers} vehicles={fleet.Count} parts={parts} source={before} distant={after} lodBias={QualitySettings.lodBias:F2} previous={previous}");
        }
    }
}
