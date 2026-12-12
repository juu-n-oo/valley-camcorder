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
            internal Trunk(ValleyManifest.Tree tree,float delta)
            {
                root=new Vector3(tree.x,tree.y-.08f,-tree.z);
                tip=new Vector3(tree.x+tree.height*.018f,tree.y+tree.height*.52f,-tree.z+tree.height*.015f);
                radius=tree.height*.024f*tree.width;
                correction=delta;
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
                if(float.IsInfinity(correction)||Mathf.Abs(correction)<.025f)continue;
                var key=Cell(root);
                if(!moved.TryGetValue(key,out var trunks))moved.Add(key,trunks=new List<Trunk>());
                trunks.Add(new Trunk(tree,correction));
                tree.y+=correction;
            }
            if(!physicsRoot)return;
            foreach(var collider in physicsRoot.GetComponentsInChildren<MeshCollider>())
            {
                if(collider.name!="outdoorWood mesh collision" || !collider.sharedMesh || !collider.sharedMesh.isReadable)continue;
                var vertices=collider.sharedMesh.vertices;
                bool changed=false;
                // The exporter stores these independent proxy triangles in 36 m tiles.
                for(int i=0;i+2<vertices.Length;i+=3)
                {
                    var a=collider.transform.TransformPoint(vertices[i]);
                    var b=collider.transform.TransformPoint(vertices[i+1]);
                    var c=collider.transform.TransformPoint(vertices[i+2]);
                    var cell=Cell(a);
                    bool matched=false;
                    for(int x=-1;x<=1&&!matched;x++)for(int z=-1;z<=1&&!matched;z++)
                    {
                        if(!moved.TryGetValue(cell+new Vector2Int(x,z),out var trunks))continue;
                        foreach(var trunk in trunks)
                        {
                            if(!trunk.IsRingVertex(a)||!trunk.IsRingVertex(b)||!trunk.IsRingVertex(c))continue;
                            var shift=collider.transform.InverseTransformVector(Vector3.up*trunk.correction);
                            for(int v=0;v<3;v++)vertices[i+v]+=shift;
                            matched=changed=true;
                            break;
                        }
                    }
                }
                if(!changed)continue;
                var mesh=Object.Instantiate(collider.sharedMesh);
                mesh.vertices=vertices;
                mesh.RecalculateBounds();
                collider.sharedMesh=mesh;
                owned.Add(mesh);
            }
        }
    }
}
