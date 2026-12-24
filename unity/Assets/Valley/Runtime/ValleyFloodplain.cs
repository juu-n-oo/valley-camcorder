using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // One metre terrain samples. Each vertex stores the minimum river rise
    // that reaches it through connected ground, including intervening ridges.
    internal sealed class ValleyFloodplain
    {
        struct Cell
        {
            internal float bed,datum,gate;
            internal bool source;
            internal int index,steps;
        }
        readonly Dictionary<Vector2Int,Cell> cells=new();
        static readonly Vector2Int[] sides={Vector2Int.right,Vector2Int.up,Vector2Int.left,Vector2Int.down};
        readonly GameObject sheet;
        const float Limit=2.05f;
        internal void Show(bool visible)=>sheet.SetActive(visible);

        // Reuse the final graded terrain, including the gravel bars beneath bridges.
        void Sample(MeshFilter tile)
        {
            var mesh=tile.sharedMesh;
            if(!mesh||!mesh.isReadable)return;
            var v=mesh.vertices;var tri=mesh.triangles;
            var m=tile.transform.localToWorldMatrix;
            for(int i=0;i<v.Length;i++)v[i]=m.MultiplyPoint3x4(v[i]);
            for(int i=0;i<tri.Length;i+=3){
                var a=v[tri[i]];var b=v[tri[i+1]];var c=v[tri[i+2]];
                var lo=Vector3.Min(a,Vector3.Min(b,c));
                if(lo.y>9)continue;
                var hi=Vector3.Max(a,Vector3.Max(b,c));
                b-=a;c-=a;
                float det=b.x*c.z-c.x*b.z;
                if(Mathf.Abs(det)<.00001f)continue;
                for(int z=Mathf.CeilToInt(lo.z);z<=hi.z;z++)
                for(int x=Mathf.CeilToInt(lo.x);x<=hi.x;x++){
                    float u=((x-a.x)*c.z-(z-a.z)*c.x)/det;
                    float w=((z-a.z)*b.x-(x-a.x)*b.z)/det;
                    if(u<-.0001f||w<-.0001f||u+w>1.0001f)continue;
                    float y=a.y+b.y*u+c.y*w;
                    if(y>9)continue;
                    var k=new Vector2Int(x,z);
                    if(!cells.TryGetValue(k,out var old)||old.bed<y)
                        cells[k]=new Cell{bed=y,gate=99,index=-1};
                }
            }
        }

        internal ValleyFloodplain(ValleyWorld world,List<Mesh> owned)
        {
            var root=world.transform;
            var map=world.Map;
            foreach(var tile in root.Find("Terrain").GetComponentsInChildren<MeshFilter>())Sample(tile);
            var ridge=root.Find("Scenery beyond the walkable boundary/Interlocking ridges");
            if(ridge)Sample(ridge.GetComponent<MeshFilter>());
            var bars=root.Find("Hwayang gravel reaches");
            foreach(var tile in bars.GetComponentsInChildren<MeshFilter>())
                if(tile.name.StartsWith("Gravel bar"))Sample(tile);
            var queue=new Queue<Vector2Int>();
            foreach(var k in new List<Vector2Int>(cells.Keys)){
                var p=new Vector3(k.x,0,k.y);
                var cell=cells[k];
                p.y=cell.bed;
                if(!map.RiverAbove(p))continue;
                cell.datum=map.WaterLevel(p);cell.gate=0;cell.source=true;
                cells[k]=cell;queue.Enqueue(k);
            }
            int seeds=queue.Count;
            while(queue.Count>0){
                var k=queue.Dequeue();var c=cells[k];
                foreach(var dir in sides){
                    var n=k+dir;
                    if(!cells.TryGetValue(n,out var b)||b.source)continue;
                    // Confine backwater to the valley. Beyond the broad shallows the
                    // hydraulic head tapers to the sampled bed instead of flooding the distant skirt.
                    int steps=c.steps+1;
                    if(steps>36)continue;
                    float head=c.datum;
                    if(steps>21)head=Mathf.Min(head,b.bed+Mathf.Lerp(4,-2.12f,(steps-21)/15f));
                    float gate=Mathf.Max(c.gate,b.bed-head);
                    if(gate>=b.gate-.0001f)continue;
                    b.steps=steps;b.gate=gate;b.datum=head;cells[n]=b;
                    if(gate<=Limit)queue.Enqueue(n);
                }
            }
            var verts=new List<Vector3>();var uv=new List<Vector2>();var faces=new List<int>();
            int Index(Vector2Int k,Cell c){
                if(c.index>=0)return c.index;
                c.index=verts.Count;cells[k]=c;
                verts.Add(new Vector3(k.x,c.datum-.006f,k.y));
                uv.Add(new Vector2(c.gate,5));
                return c.index;
            }
            void Triangle(Vector2Int a,Vector2Int b,Vector2Int c){
                if(!cells.TryGetValue(a,out var x)||!cells.TryGetValue(b,out var y)||!cells.TryGetValue(c,out var z)
                    ||x.source&&y.source&&z.source||x.gate>=99||y.gate>=99||z.gate>=99
                    ||Mathf.Min(x.gate,Mathf.Min(y.gate,z.gate))>Limit)return;
                faces.Add(Index(a,x));faces.Add(Index(b,y));faces.Add(Index(c,z));
            }
            foreach(var k in new List<Vector2Int>(cells.Keys)){
                var u=k+Vector2Int.up;var r=k+Vector2Int.right;var ur=u+Vector2Int.right;
                Triangle(k,u,r);Triangle(ur,r,u);
            }
            var mesh=new Mesh{name="Connected summer floodplain",indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);
            var bounds=mesh.bounds;bounds.Expand(new Vector3(0,5,0));mesh.bounds=bounds;
            owned.Add(mesh);
            sheet=new GameObject(mesh.name);sheet.transform.SetParent(root,true);
            sheet.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=sheet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=root.Find("Scenery beyond the walkable boundary").GetChild(1).GetComponent<MeshRenderer>().sharedMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            foreach(var k in new List<Vector2Int>(cells.Keys))if(cells[k].index<0)cells.Remove(k);
            cells.TrimExcess();
            Debug.Log($"FLOOD terrain seeds={seeds} fringe={cells.Count} triangles={faces.Count/3}");
        }

        internal bool Level(Vector3 p,float rise,out float level)
        {
            level=0;
            var k=new Vector2Int(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.z));
            float x=p.x-k.x,z=p.z-k.y;
            var a=k;var b=k+Vector2Int.right;var c=k+Vector2Int.up;
            if(x+z>1){a+=Vector2Int.one;(b,c)=(c,b);x=1-x;z=1-z;}
            if(!cells.TryGetValue(a,out var u)||!cells.TryGetValue(b,out var v)||!cells.TryGetValue(c,out var w)
                ||u.source&&v.source&&w.source||u.gate*(1-x-z)+v.gate*x+w.gate*z>=rise)return false;
            level=u.datum*(1-x-z)+v.datum*x+w.datum*z+rise-.006f;
            return true;
        }
    }
}
