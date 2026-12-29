using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed class ValleyPavingEdges : MonoBehaviour
    {
        sealed class Strip
        {
            public MeshFilter filter;
            public MeshRenderer renderer;
            public Vector3[] points;
            public Vector2[] uv;
            public Color[] tint;
        }

        readonly List<Mesh> meshes=new();
        Material pavement,kerb;
        internal int RebuiltEntrances { get; private set; }
        internal int SeatedBenches=>Seated.Count;
        // Keep the surveyed reference as well as the final curb clearance.
        internal readonly List<(Vector3 start,BoxCollider box)> Seated=new(7);
        internal int RebuiltTiles=>meshes.Count;

        ValleyGroundSurface heritageGround;
        readonly Bounds heritageApproach=new(new Vector3(-51,3,-178),new Vector3(25,6,74));
        internal void Prepare(ValleyWorld world)
        {
            var roads=world.transform.Find("Roads, buildings and structures");
            var terrain=world.transform.Find("Terrain");
            if(!roads||!terrain)return;
            var ground=terrain.GetComponentInChildren<MeshRenderer>();
            if(!ground)return;

            var strips=new List<Strip>();
            var entries=new List<Strip>();
            var shoulders=new Dictionary<Vector2Int,List<Vector3>>();
            var endpoints=new Dictionary<Vector3Int,(Vector3 point,int uses)>();
            foreach(var renderer in roads.GetComponentsInChildren<MeshRenderer>())
            {
                var material=renderer.sharedMaterial;
                if(!material||!material.HasProperty("_Kind")||
                   (material.GetFloat("_Kind")!=17&&material.GetFloat("_Kind")!=19)||
                    !renderer.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh||!filter.sharedMesh.isReadable)continue;
                var mesh=filter.sharedMesh;
                var points=mesh.vertices;
                var uv=mesh.uv;
                var triangles=mesh.triangles;
                if(points.Length%4!=0||uv.Length!=points.Length||triangles.Length!=points.Length/4*6)continue;
                bool route=true;
                for(int v=0;v<uv.Length;v+=4)
                {
                    if(uv[v].x<-.15f&&uv[v+1].x<-.15f&&uv[v+2].x>.15f&&uv[v+3].x>.15f&&
                       Mathf.Abs(uv[v].y-uv[v+3].y)<.003f&&Mathf.Abs(uv[v+1].y-uv[v+2].y)<.003f)continue;
                    route=false;
                    break;
                }
                if(!route||uv.Length==0)continue;
                var strip=new Strip{filter=filter,renderer=renderer,points=points,uv=uv,tint=mesh.colors};
                if(material.GetFloat("_Kind")==19)
                {
                    // Concrete entrance ramps use the same signed cross-path UVs as the paved approaches.
                    if(uv[0].y<0 && uv[^1].y>=0 && Mathf.Abs(points[0].y-points[3].y)<.015f)entries.Add(strip);
                    continue;
                }
                if(!pavement)
                {
                    pavement=new Material(material){name="Pavers with soil over the edges"};
                    pavement.SetTexture("_GroundCover",ground.sharedMaterial.GetTexture("_GroundCover"));
                    pavement.SetTexture("_PaverGravel",ground.sharedMaterial.GetTexture("_BaseMap"));
                    pavement.SetFloat("_Kind",63);
                }
                strips.Add(strip);
                for(int v=0;v<points.Length;v+=4)
                {
                    Register(Row(filter,points,v,v+3),endpoints);
                    Register(Row(filter,points,v+1,v+2),endpoints);
                    var fromLeft=filter.transform.TransformPoint(points[v]);
                    var toLeft=filter.transform.TransformPoint(points[v+1]);
                    var fromRight=filter.transform.TransformPoint(points[v+3]);
                    var toRight=filter.transform.TransformPoint(points[v+2]);
                    for(int step=0;step<=4;step++)
                    {
                        RegisterShoulder(Vector3.Lerp(fromLeft,toLeft,step*.25f),shoulders);
                        RegisterShoulder(Vector3.Lerp(fromRight,toRight,step*.25f),shoulders);
                    }
                }
            }

            var ends=new List<Vector3>();
            foreach(var end in endpoints.Values)if(end.uses==1)ends.Add(end.point);
            heritageGround=new ValleyGroundSurface();
            foreach(var f in terrain.GetComponentsInChildren<MeshFilter>())
                if(f.TryGetComponent<Renderer>(out var render)&&render.bounds.Intersects(heritageApproach))heritageGround.Add(f);
            foreach(var strip in strips)Rebuild(strip,ends);
            if(pavement)foreach(var entry in entries){Rebuild(entry,ends);RebuiltEntrances++;}
            heritageGround=null;
            RebuildKerbs(roads,shoulders);
            SeatBenches(world,roads,terrain);
        }

        void SeatBenches(ValleyWorld world,Transform roads,Transform terrain)
        {
            var physicsRoot=world.transform.Find("Terrain and structure physics");
            if(!physicsRoot)return;
            var fixtures=roads.GetComponentsInChildren<MeshRenderer>();
            foreach(var seat in physicsRoot.GetComponentsInChildren<BoxCollider>())
            {
                // The roadside seats are 1.69 m boards with two separate iron feet.
                if((seat.size-new Vector3(.45f,.092f,1.69f)).sqrMagnitude>.000001f)continue;
                var frame=seat.transform;
                var board=frame.TransformPoint(seat.center);
                var destination=board-frame.right*.39f;
                var ray=new Ray(destination+Vector3.up*2,Vector3.down);
                foreach(var hit in Physics.RaycastAll(ray,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    if(hit.transform.IsChildOf(terrain)){destination.y=hit.point.y+.44f;break;}
                var offset=destination-board;
                var boardsAndFeet=new List<MeshRenderer>(2);
                foreach(var visual in fixtures)
                {
                    var center=frame.InverseTransformPoint(visual.bounds.center)-seat.center;
                    if(Mathf.Abs(center.x)>.16f||Mathf.Abs(center.z)>.035f||center.y<-.25f||center.y>.20f)continue;
                    if(visual.bounds.size.y>.58f||visual.bounds.size.y<.40f)continue;
                    boardsAndFeet.Add(visual);
                }
                if(boardsAndFeet.Count!=2)continue;
                foreach(var visual in boardsAndFeet)visual.transform.position+=offset;
                frame.position+=offset;
                Seated.Add((board,seat));
            }
        }

        static Vector2Int ShoulderCell(Vector3 point)=>new(Mathf.FloorToInt(point.x),Mathf.FloorToInt(point.z));

        static void RegisterShoulder(Vector3 point,Dictionary<Vector2Int,List<Vector3>> shoulders)
        {
            var cell=ShoulderCell(point);
            if(!shoulders.TryGetValue(cell,out var samples))shoulders.Add(cell,samples=new List<Vector3>());
            samples.Add(point);
        }

        void RebuildKerbs(Transform roads,Dictionary<Vector2Int,List<Vector3>> shoulders)
        {
            foreach(var renderer in roads.GetComponentsInChildren<MeshRenderer>())
            {
                var material=renderer.sharedMaterial;
                if(!material||renderer.gameObject.name!="Wall finish"||!material.HasProperty("_Kind")||
                   material.GetFloat("_Kind")!=19||!renderer.TryGetComponent<MeshFilter>(out var filter)||
                   !filter.sharedMesh||!filter.sharedMesh.isReadable)continue;
                var points=filter.sharedMesh.vertices;
                if(points.Length<8||points.Length>1200)continue;
                bool IsKerbPoint(Vector3 point)
                {
                    var cell=ShoulderCell(point);
                    for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                    {
                        if(!shoulders.TryGetValue(new Vector2Int(cell.x+x,cell.y+z),out var samples))continue;
                        foreach(var sample in samples)
                        {
                            var delta=point-sample;
                            if(Mathf.Abs(delta.y)<.12f&&delta.x*delta.x+delta.z*delta.z<.22f*.22f)return true;
                        }
                    }
                    return false;
                }
                bool found=true;
                for(int i=0;i<points.Length;i++)
                {
                    var point=filter.transform.TransformPoint(points[i]);
                    if(!IsKerbPoint(point))
                    {
                        found=false;
                        break;
                    }
                    float wear=Mathf.PerlinNoise(point.x*.92f+12,point.z*1.40f+18);
                    point.y-=.012f+.054f*Mathf.SmoothStep(0,1,wear);
                    points[i]=filter.transform.InverseTransformPoint(point);
                }
                if(!found)continue;
                if(!kerb)
                {
                    kerb=new Material(material){name="Weathered kerbs at paved trail edges"};
                    kerb.SetFloat("_Kind",64);
                    kerb.SetTexture("_GroundCover",pavement.GetTexture("_GroundCover"));
                }
                var mesh=Instantiate(filter.sharedMesh);
                mesh.name="Settled and worn trail kerb";
                mesh.vertices=points;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                filter.sharedMesh=mesh;
                renderer.sharedMaterial=kerb;
                meshes.Add(mesh);
            }
        }

        static Vector3 Row(MeshFilter filter,Vector3[] points,int a,int b)=>
            filter.transform.TransformPoint((points[a]+points[b])*.5f);

        static void Register(Vector3 position,Dictionary<Vector3Int,(Vector3 point,int uses)> endpoints)
        {
            var key=Vector3Int.RoundToInt(position*100);
            endpoints.TryGetValue(key,out var existing);
            endpoints[key]=(position,existing.uses+1);
        }

        static float EndDistance(Vector3 row,List<Vector3> ends)
        {
            float distance=2;
            foreach(var end in ends)
            {
                var delta=end-row;
                if(Mathf.Abs(delta.x)>distance||Mathf.Abs(delta.z)>distance||Mathf.Abs(delta.y)>.35f)continue;
                distance=Mathf.Min(distance,new Vector2(delta.x,delta.z).magnitude);
            }
            return distance;
        }

        void Rebuild(Strip strip,List<Vector3> ends)
        {
            const int columns=13;
            int segments=strip.points.Length/4;
            var points=new List<Vector3>(segments*columns*2);
            var uv=new List<Vector2>(points.Capacity);
            var edge=new List<Vector2>(points.Capacity);
            var colors=new List<Color>(points.Capacity);
            var triangles=new List<int>(segments*(columns-1)*6);
            for(int v=0;v<strip.points.Length;v+=4)
            {
                int rowStart=points.Count;
                AddRow(v,v+3);
                AddRow(v+1,v+2);
                for(int j=0;j<columns-1;j++)
                {
                    int a=rowStart+j,b=a+columns;
                    triangles.Add(a);triangles.Add(b+1);triangles.Add(b);
                    triangles.Add(a);triangles.Add(a+1);triangles.Add(b+1);
                }
            }
            var mesh=new Mesh{name="Subdivided weathered paving edge",indexFormat=points.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.SetUVs(1,edge);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            strip.filter.sharedMesh=mesh;
            strip.renderer.sharedMaterial=pavement;
            var collider=strip.filter.GetComponent<MeshCollider>();
            if(!collider)collider=strip.filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh=mesh;
            if(!collider.TryGetComponent<ValleySurface>(out var surface))
                surface=collider.gameObject.AddComponent<ValleySurface>();
            surface.bank="outdoorStone";
            meshes.Add(mesh);

            void AddRow(int a,int b)
            {
                var center=Row(strip.filter,strip.points,a,b);
                var end=EndDistance(center,ends);
                var half=(strip.uv[b].x-strip.uv[a].x)*.5f;
                for(int j=0;j<columns;j++)
                {
                    var t=j/(float)(columns-1);
                    var at=Vector3.Lerp(strip.points[a],strip.points[b],t);
                    var side=half*(1-Mathf.Abs(2*t-1));
                    float wear=Mathf.PerlinNoise(at.x*1.57f+8,at.z*1.64f+21);
                    float contact=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.32f,Mathf.Min(side,end)));
                    at.y-=contact*(.016f+.027f*wear);
                    var global=strip.filter.transform.TransformPoint(at);
                    if(heritageApproach.Contains(global)&&heritageGround.Sample(global,out float floor)&&Mathf.Abs(global.y-floor)<.28f){
                        global.y=floor+Mathf.Lerp(.018f,-.008f,contact);
                        at=strip.filter.transform.InverseTransformPoint(global);
                    }
                    points.Add(at);
                    uv.Add(Vector2.Lerp(strip.uv[a],strip.uv[b],t));
                    edge.Add(new Vector2(half,end));
                    colors.Add(strip.tint.Length==strip.points.Length?Color.Lerp(strip.tint[a],strip.tint[b],t):Color.white);
                }
            }
        }

        void OnDestroy()
        {
            foreach(var mesh in meshes)Destroy(mesh);
            if(pavement)Destroy(pavement);
            if(kerb)Destroy(kerb);
        }
    }
}
