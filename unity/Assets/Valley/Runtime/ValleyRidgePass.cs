using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ValleyCamcorder
{
    // Groups renderers geographically, independently of gameplay ownership.
    // A camera can suppress drawing a group only behind a whole ridge.
    // Never disable a GameObject, its colliders, or a renderer.enabled flag.
    internal sealed class ValleyRidgePass : MonoBehaviour
    {
        sealed class Cell
        {
            internal Bounds bounds;
            internal readonly List<MeshRenderer> parts=new(12);
        }
        readonly List<Cell> cells=new();
        readonly Plane[] frustum=new Plane[6];
        readonly List<MeshRenderer> hidden=new(4096);
        ValleyRidgeGrid grid;
        Camera active;
        int frames,maxHidden;
        double cost;
        long skipped;
        bool audit;

        internal static bool Enabled=>BattleRules.Has("--terrain-mask")||BattleRules.Has("--terrain-review");
        internal static bool Reference;
        internal int HiddenCount { get; private set; }
        internal int CellCount=>cells.Count;

        internal void Prepare(ValleyRidgeGrid value)
        {
            grid=value;
            grid.Finish();
            audit=BattleRules.Has("--terrain-review")||BattleRules.Has("--frame-report");
        }
        void Start()
        {
            if(grid==null){enabled=false;return;}
            var sets=new Dictionary<Vector3Int,Cell>();
            var views=new List<MeshRenderer>(3000);
            void Register(Transform root){
                if(!root)return;
                root.GetComponentsInChildren(true,views);
                foreach(var view in views){
                    if(view.forceRenderingOff||!view.TryGetComponent<MeshFilter>(out var f)||!f.sharedMesh)continue;
                    var bounds=view.bounds;
                    Vector3 h=bounds.extents,p=bounds.center;
                    if(h.x>15||h.z>15||h.y>9||h.sqrMagnitude<.0000001f)continue;
                    var key=new Vector3Int(Mathf.FloorToInt(p.x*.1f),Mathf.FloorToInt(p.y*.25f),Mathf.FloorToInt(p.z*.1f));
                    if(!sets.TryGetValue(key,out var cell)){
                        sets[key]=cell=new Cell{bounds=bounds};
                        cells.Add(cell);
                    }else cell.bounds.Encapsulate(bounds);
                    cell.parts.Add(view);
                }
            }
            Register(transform.Find("Roads, buildings and structures"));
            Register(transform.Find("Forest and riverbanks"));
            var fixtures=GameObject.Find("02  Facilities and props");
            if(fixtures&&fixtures.scene==gameObject.scene)Register(fixtures.transform);
            int count=0;
            foreach(var cell in cells){
                count+=cell.parts.Count;
                cell.bounds.Expand(.5f);
            }
            hidden.Capacity=Mathf.Max(hidden.Capacity,count);
            if(audit)Debug.Log($"RIDGE GROUPS cells={cells.Count} renderers={count}");
        }
        void OnEnable(){
            RenderPipelineManager.beginCameraRendering+=Begin;
            RenderPipelineManager.endCameraRendering+=End;
        }
        void OnDisable(){
            RenderPipelineManager.beginCameraRendering-=Begin;
            RenderPipelineManager.endCameraRendering-=End;
            Restore();
            if(audit&&frames!=0)Debug.Log($"RIDGE REPORT frames={frames} max={maxHidden} mean={skipped/(double)frames:F1} cpuMs={cost*1000/frames:F4}");
        }
        static bool Held(Bounds clip,Bounds current){
            var d=clip.center-current.center;
            var h=clip.extents-current.extents;
            return Mathf.Abs(d.x)<=h.x&&Mathf.Abs(d.y)<=h.y&&Mathf.Abs(d.z)<=h.z;
        }
        void Begin(ScriptableRenderContext context,Camera cam)
        {
            if(active)Restore();
            if(Reference||!cam||cam.orthographic||cam.cameraType!=CameraType.Game||
               cam.farClipPlane<=146||cells.Count==0||ValleyBlock.Active)return;
            double then=audit?Time.realtimeSinceStartupAsDouble:0;
            active=cam;
            var eye=cam.transform.position;
            GeometryUtility.CalculateFrustumPlanes(cam,frustum);
            float protect=GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline?
                Mathf.Max(146,pipeline.shadowDistance+36):cam.farClipPlane;
            float near=protect*protect;
            foreach(var cell in cells){
                var b=cell.bounds;
                if(b.SqrDistance(eye)<near||!GeometryUtility.TestPlanesAABB(frustum,b))continue;
                var p=b.center;var e=b.extents;
                if(!grid.Hidden(eye.x,eye.y,eye.z,p.x,p.y+e.y,p.z,e.x,e.z))continue;
                foreach(var view in cell.parts){
                    // Shattered, carried or swung out of the original group? Be
                    // conservative. Never claim a part hidden by another system.
                    if(!view||!view.enabled||view.forceRenderingOff||!Held(b,view.bounds))continue;
                    hidden.Add(view);
                    view.forceRenderingOff=true;
                }
            }
            HiddenCount=hidden.Count;
            if(!audit)return;
            frames++;
            skipped+=HiddenCount;
            maxHidden=Mathf.Max(maxHidden,HiddenCount);
            cost+=Time.realtimeSinceStartupAsDouble-then;
        }

        void End(ScriptableRenderContext context,Camera cam)
        {
            if(active!=cam)return;
            double then=audit?Time.realtimeSinceStartupAsDouble:0;
            Restore();
            if(audit)cost+=Time.realtimeSinceStartupAsDouble-then;
        }

        void Restore()
        {
            foreach(var view in hidden)if(view)view.forceRenderingOff=false;
            hidden.Clear();
            active=null;
        }
    }
}
