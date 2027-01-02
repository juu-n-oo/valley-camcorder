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

        // Optional extra renders of the disabled review camera only. Never
        // include these selective replays in the measured game workload.
        internal System.Predicate<MeshRenderer> WitnessSelection;
        internal void EndWitness(){WitnessSelection=null;Restore();}
        internal string WitnessProfile(Ray ray,float distance)
        {
            Vector3 p=ray.origin,d=ray.direction*distance;
            return grid.Profile(p.x,p.y,p.z,d.x,d.y,d.z);
        }

        // Review only. This is the frontmost registered CPU triangle before
        // any shader displacement or alpha tests, not a substitute for GPU depth.
        internal MeshRenderer WitnessSurface(Camera cam,Ray ray,int width,int height,out string detail)
        {
            float closest=cam.farClipPlane,next=float.PositiveInfinity,edge=0;
            int missing=0,triangle=0;
            string nameOfMesh="-";
            MeshRenderer owner=null;
            var vertices=new List<Vector3>();
            var indices=new List<int>();
            Vector2 Point(Vector3 p){
                var q=cam.WorldToViewportPoint(p);
                return new Vector2(width*q.x,height*q.y);
            }
            static float Distance(Vector2 p,Vector2 a,Vector2 b){
                var d=b-a;
                float t=Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(1e-12f,d.sqrMagnitude));
                return (p-a-t*d).magnitude;
            }
            foreach(var cell in cells){
                if(!cell.bounds.IntersectRay(ray))continue;
                foreach(var part in cell.parts){
                    if(!part||!part.enabled||part.forceRenderingOff||!part.gameObject.activeInHierarchy||
                        part.shadowCastingMode==ShadowCastingMode.ShadowsOnly||
                        (cam.cullingMask&(1<<part.gameObject.layer))==0||!part.bounds.IntersectRay(ray,out var at)||at>next)continue;
                    if(!part.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
                    var mesh=filter.sharedMesh;
                    if(!mesh.isReadable||part.isPartOfStaticBatch){missing++;continue;}
                    var matrix=part.localToWorldMatrix;
                    mesh.GetVertices(vertices);
                    for(int k=0;k<vertices.Count;k++)vertices[k]=matrix.MultiplyPoint3x4(vertices[k]);
                    for(int sub=0;sub<mesh.subMeshCount;sub++){
                        if(mesh.GetTopology(sub)!=MeshTopology.Triangles)continue;
                        mesh.GetTriangles(indices,sub);
                        for(int i=0;i+2<indices.Count;i+=3){
                            var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                            var h=Vector3.Cross(ray.direction,c-a);
                            float det=Vector3.Dot(b-a,h);
                            if(Mathf.Abs(det)<1e-10f)continue;
                            float u=Vector3.Dot(ray.origin-a,h)/det;
                            if(u<0||u>1)continue;
                            var q=Vector3.Cross(ray.origin-a,b-a);
                            float v=Vector3.Dot(ray.direction,q)/det;
                            if(v<0||u+v>1)continue;
                            float t=Vector3.Dot(c-a,q)/det;
                            if(t<cam.nearClipPlane||t>=cam.farClipPlane||t>=next)continue;
                            if(t>=closest){next=t;continue;}
                            if(owner)next=closest;
                            closest=t;owner=part;nameOfMesh=mesh.name;triangle=i/3;
                            var p=Point(ray.GetPoint(t));var pa=Point(a);var pb=Point(b);var pc=Point(c);
                            edge=Mathf.Min(Distance(p,pa,pb),Mathf.Min(Distance(p,pb,pc),Distance(p,pc,pa)));
                        }
                    }
                }
            }
            detail=owner?$"{nameOfMesh}[{triangle}] at={closest:F4}m edgePx={edge:F4} secondGapMm={(next-closest)*1000:F2} "+
                $"grid={WitnessProfile(ray,closest)}":"none";
            detail+=$" skipped={missing}";
            return owner;
        }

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
               cam.farClipPlane<=146||cells.Count==0||ValleyBlock.HasRoutes)return;
            double then=audit?Time.realtimeSinceStartupAsDouble:0;
            active=cam;
            var eye=cam.transform.position;
            GeometryUtility.CalculateFrustumPlanes(cam,frustum);
            float protect=GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline?
                Mathf.Max(146,pipeline.shadowDistance+36):cam.farClipPlane;
            float near=protect*protect;
            var select=WitnessSelection;
            foreach(var cell in cells){
                var b=cell.bounds;
                if(b.SqrDistance(eye)<near||!GeometryUtility.TestPlanesAABB(frustum,b))continue;
                var p=b.center;var e=b.extents;
                if(!grid.Hidden(eye.x,eye.y,eye.z,p.x,p.y+e.y,p.z,e.x,e.z))continue;
                foreach(var view in cell.parts){
                    // Shattered, carried or swung out of the original group? Be
                    // conservative. Never claim a part hidden by another system.
                    if(!view||!view.enabled||view.forceRenderingOff||!Held(b,view.bounds))continue;
                    if(select!=null&&!select(view))continue;
                    hidden.Add(view);
                    view.forceRenderingOff=true;
                }
            }
            if(select!=null)return;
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
            if(audit&&WitnessSelection==null)cost+=Time.realtimeSinceStartupAsDouble-then;
        }

        void Restore()
        {
            foreach(var view in hidden)if(view)view.forceRenderingOff=false;
            hidden.Clear();
            active=null;
        }
    }
}
