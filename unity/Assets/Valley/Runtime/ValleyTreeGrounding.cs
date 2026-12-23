using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal static class ValleyTreeGrounding
    {
        readonly struct Trunk
        {
            readonly Vector3 root,tip;
            readonly float radius;
            internal readonly float correction;
            internal readonly ValleyManifest.Tree source;
            internal readonly bool hidden;
            internal Trunk(ValleyManifest.Tree tree,float delta,bool culled)
            {
                root=new Vector3(tree.x,tree.y-.08f,-tree.z);
                tip=new Vector3(tree.x+tree.height*.018f,tree.y+tree.height*.52f,-tree.z+tree.height*.015f);
                radius=tree.height*.024f*tree.width;
                correction=delta;
                source=tree;
                hidden=culled;
            }

            internal bool IsRingVertex(Vector3 vertex)
            {
                // Authored seven-sided trunk proxies have vertices on just two end rings.
                var end=vertex.y>(root.y+tip.y)*.5f;
                var center=end?tip:root;
                var ring=end?radius*.56f:radius;
                var delta=vertex-center;
                return Mathf.Abs(delta.y)<.03f+ring*.09f &&
                    Mathf.Abs(delta.magnitude-ring)<.012f;
            }
        }

        static Vector2Int Cell(Vector3 at)=>new(Mathf.FloorToInt(at.x/4),Mathf.FloorToInt(at.z/4));

        internal static void Align(ValleyWorld world,List<Mesh> owned)
        {
            var terrain=world.transform.Find("Terrain");
            var physicsRoot=world.transform.Find("Terrain and structure physics");
            if(!terrain||world.Map.forestTrees==null)return;
            var moved=new Dictionary<Vector2Int,List<Trunk>>();
            var visualGround=new ValleyGroundSurface();
            foreach(var filter in terrain.GetComponentsInChildren<MeshFilter>())
                visualGround.Add(filter);
            ValleyRockAudit.GroundReach(world.transform.Find("Forest and riverbanks"),physicsRoot,visualGround,owned,world.Map);
            var ridge=new ValleyGroundSurface();
            var far=world.transform.Find("Scenery beyond the walkable boundary/Interlocking ridges");
            if(far)ridge.Add(far.GetComponent<MeshFilter>());
            float Ground(Vector3 p){
                bool local=visualGround.Sample(p,out float y);
                if(ridge.Sample(p,out float other))return local?Mathf.Max(y,other):other;
                return local?y:p.y;
            }
            void SeatRoots(ValleyManifest.Tree tree){
                var at=new Vector3(tree.x,tree.y,-tree.z);
                tree.groundNormal=new Vector3(Ground(at-Vector3.right*.55f)-Ground(at+Vector3.right*.55f),
                    1.1f,Ground(at-Vector3.forward*.55f)-Ground(at+Vector3.forward*.55f)).normalized;
            }
            foreach(var tree in world.OuterTrees){
                tree.y=Ground(new Vector3(tree.x,tree.y,-tree.z));
                SeatRoots(tree);
            }
            var hits=new RaycastHit[48];
            foreach(var tree in world.Map.forestTrees)
            {
                var root=new Vector3(tree.x,tree.y,-tree.z);
                int count=Physics.RaycastNonAlloc(root+Vector3.up*32,Vector3.down,hits,64,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                float correction=float.PositiveInfinity;
                for(int i=0;i<count;i++)
                {
                    if(!hits[i].transform.IsChildOf(terrain))continue;
                    float delta=hits[i].point.y-root.y;
                    if(Mathf.Abs(delta)<Mathf.Abs(correction))correction=delta;
                }
                if(float.IsInfinity(correction) && visualGround.Sample(root,out var surface))correction=surface-root.y;
                if(ridge.Sample(root,out var ridgeY))correction=Ground(root)-root.y;
                if(float.IsInfinity(correction)||Mathf.Abs(correction)<.025f)correction=0;
                var key=Cell(root);
                if(!moved.TryGetValue(key,out var trunks))moved.Add(key,trunks=new List<Trunk>());
                trunks.Add(new Trunk(tree,correction,world.InSite(tree)||ValleyMeasuredRelief.InChannel(world.ExtendedChannel,tree)));
                tree.y+=correction;SeatRoots(tree);
            }
            if(!physicsRoot)return;
            var covered=new HashSet<ValleyManifest.Tree>();
            foreach(var collider in physicsRoot.GetComponentsInChildren<MeshCollider>())
            {
                if(collider.name!="outdoorWood mesh collision" || !collider.sharedMesh || !collider.sharedMesh.isReadable)continue;
                var vertices=collider.sharedMesh.vertices;
                var entries=new ValleyManifest.Tree[vertices.Length/3];
                bool changed=false;
                HashSet<int> hiddenVertices=null;
                // The exporter stores these independent proxy triangles in 36 m tiles.
                for(int i=0;i+2<vertices.Length;i+=3)
                {
                    var a=collider.transform.TransformPoint(vertices[i]);
                    var b=collider.transform.TransformPoint(vertices[i+1]);
                    var c=collider.transform.TransformPoint(vertices[i+2]);
                    if(world.Map.riffles!=null&&world.Map.riffles.Clear((a+b+c)/3f))
                    {
                        hiddenVertices??=new HashSet<int>();
                        hiddenVertices.Add(i);
                        changed=true;
                        continue;
                    }
                    var cell=Cell(a);
                    bool matched=false;
                    for(int x=-1;x<=1&&!matched;x++)for(int z=-1;z<=1&&!matched;z++)
                    {
                        if(!moved.TryGetValue(cell+new Vector2Int(x,z),out var trunks))continue;
                        foreach(var trunk in trunks)
                        {
                            if(!trunk.IsRingVertex(a)||!trunk.IsRingVertex(b)||!trunk.IsRingVertex(c))continue;
                            if(trunk.hidden)
                            {
                                hiddenVertices??=new HashSet<int>();
                                hiddenVertices.Add(i);
                                matched=changed=true;
                                break;
                            }
                            entries[i/3]=trunk.source;
                            covered.Add(trunk.source);
                            if(trunk.correction==0){matched=true;break;}
                            var shift=collider.transform.InverseTransformVector(Vector3.up*trunk.correction);
                            for(int v=0;v<3;v++)vertices[i+v]+=shift;
                            matched=changed=true;
                            break;
                        }
                    }
                }
                world.timberTiles[collider]=entries;
                if(!changed)continue;
                var mesh=Object.Instantiate(collider.sharedMesh);
                if(hiddenVertices!=null)
                {
                    var indices=mesh.triangles;
                    var keep=new List<int>(indices.Length);
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        if(hiddenVertices.Contains(indices[i]/3*3))continue;
                        keep.Add(indices[i]);keep.Add(indices[i+1]);keep.Add(indices[i+2]);
                    }
                    if(keep.Count==0)
                    {
                        collider.enabled=false;
                        Object.Destroy(mesh);
                        continue;
                    }
                    mesh.SetTriangles(keep,0);
                }
                mesh.vertices=vertices;
                mesh.RecalculateBounds();
                collider.sharedMesh=mesh;
                owned.Add(mesh);
            }
            // The old exporter omitted collisions outside its original playable polygon.
            // Batch just the missing trunks. Keep leaves, grass and the culled channel clear.
            var tiles=new Dictionary<Vector2Int,List<ValleyManifest.Tree>>();
            void Collect(ValleyManifest.Tree tree)
            {
                if(covered.Contains(tree)||world.InSite(tree)||ValleyMeasuredRelief.InChannel(world.ExtendedChannel,tree))return;
                var key=new Vector2Int(Mathf.FloorToInt(tree.x/36),Mathf.FloorToInt(-tree.z/36));
                if(!tiles.TryGetValue(key,out var group))tiles.Add(key,group=new());
                group.Add(tree);
            }
            foreach(var tree in world.Map.forestTrees)Collect(tree);
            foreach(var tree in world.SurroundingTrees)
                if(world.Map.Walkable(new Vector3(tree.x,tree.y,-tree.z)))Collect(tree);
            int added=0;
            foreach(var group in tiles.Values)
            {
                const int sides=8;
                var points=new List<Vector3>();
                var triangles=new List<int>();
                foreach(var tree in group)
                {
                    int start=points.Count;
                    float radius=tree.height*.024f*tree.width;
                    var foot=new Vector3(tree.x,tree.y-.16f,-tree.z);
                    var top=new Vector3(tree.x+.018f*tree.height,tree.y+.52f*tree.height,-tree.z+.015f*tree.height);
                    for(int i=0;i<sides;i++)
                    {
                        float angle=i*2*Mathf.PI/sides;
                        var offset=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
                        points.Add(physicsRoot.InverseTransformPoint(foot+offset));
                        points.Add(physicsRoot.InverseTransformPoint(top+offset*.56f));
                        int a=start+i*2,b=start+((i+1)%sides)*2;
                        triangles.Add(a);triangles.Add(a+1);triangles.Add(b);
                        triangles.Add(b);triangles.Add(a+1);triangles.Add(b+1);
                    }
                }
                var mesh=new Mesh{name="Additional grounded trunk collisions"};
                mesh.SetVertices(points);
                mesh.SetTriangles(triangles,0);
                owned.Add(mesh);
                var tile=new GameObject("outdoorWood mesh collision");
                tile.transform.SetParent(physicsRoot,false);
                var proxy=tile.AddComponent<MeshCollider>();
                proxy.sharedMesh=mesh;
                world.timberTiles[proxy]=group.ToArray();
                added+=group.Count;
            }
            Debug.Log($"Forest trunk coverage: {covered.Count} imported, {added} additional in {tiles.Count} tiles.");
        }
    }
}
