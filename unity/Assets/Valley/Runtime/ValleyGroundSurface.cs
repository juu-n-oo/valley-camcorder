using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // The outer scenery has rendered terrain but deliberately has no gameplay colliders.
    public sealed class ValleyGroundSurface
    {
        readonly struct Triangle
        {
            internal readonly Vector3 a, ab, ac;
            internal readonly float determinant;
            internal Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                this.a=a; ab=b-a; ac=c-a;
                determinant=ab.x*ac.z-ab.z*ac.x;
            }
        }

        // Preserve triangle order and barycentric arithmetic. The dense river bed
        // can have thousands of triangles per 16 m cell, queried by every flying
        // toy and every bead. Build an 8-by-8 lookup once, only for dense cells.
        sealed class SurfaceCell : List<Triangle>
        {
            internal int[] bins;
            internal int visits;
            internal void Build(Vector2Int cell)
            {
                if(Count<64||bins!=null)return;
                var spans=new int[Count];
                var starts=new int[65];
                int n=0;
                for(int i=0;i<Count;i++){
                    var t=this[i];
                    var b=t.a+t.ab;
                    var c=t.a+t.ac;
                    var low=Vector3.Min(t.a,Vector3.Min(b,c));
                    var high=Vector3.Max(t.a,Vector3.Max(b,c));
                    // Preserve the original long-ribbon barycentric tolerance,
                    // including samples exactly on local cut boundaries.
                    float ex=.002f+.0005f*(Mathf.Abs(t.ab.x)+Mathf.Abs(t.ac.x));
                    float ez=.002f+.0005f*(Mathf.Abs(t.ab.z)+Mathf.Abs(t.ac.z));
                    int x0=Index(low.x-ex,cell.x),x1=Index(high.x+ex,cell.x);
                    int z0=Index(low.z-ez,cell.y),z1=Index(high.z+ez,cell.y);
                    spans[i]=x0|(x1<<4)|(z0<<8)|(z1<<12);
                    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)starts[1+(z<<3)+x]++;
                    n+=(x1-x0+1)*(z1-z0+1);
                }
                if(n>=Count*20)return;
                bins=new int[65+n];
                bins[0]=65;
                for(int j=1;j<=64;j++)bins[j]=bins[j-1]+starts[j];
                for(int j=0;j<64;j++)starts[j]=bins[j];
                for(int i=0;i<Count;i++){
                    int packed=spans[i];
                    for(int z=(packed>>8)&7;z<=packed>>12;z++)
                        for(int x=packed&7;x<=((packed>>4)&7);x++)
                            bins[starts[(z<<3)+x]++]=i;
                }
            }
            internal static int Index(float value,int cell)
                => Mathf.Clamp(Mathf.FloorToInt(value*.5f)-(cell<<3),0,7);
        }
        readonly Dictionary<Vector2Int,SurfaceCell> cells=new();
        bool land,verifyLand;
        internal void IndexLand(){
            land=!coarse;
            verifyLand=land&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--bank-parity")>=0;
        }
        static readonly bool survey=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--check-shoals")>=0;
        static readonly bool coarse=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--wide-water")>=0;
        internal void SealWater(string label)
        {
            int indexed=0,largest=0,misses=0;long total=0,subset=0,bytes=0;
            foreach(var pair in cells){
                var list=pair.Value;
                if(!coarse)list.Build(pair.Key);
                if(list.bins==null)continue;
                indexed++;
                largest=Mathf.Max(largest,list.Count);
                bytes+=list.bins.Length*4;
                if(!survey)continue;
                for(int i=0;i<96;i++){
                    var p=new Vector3(pair.Key.x*16+(i&7)*2,(i%7)-2,pair.Key.y*16+((i>>3)&7)*2);
                    if(i>=64)p+=new Vector3((i%13)*.129f,0,(i%17)*.092f);
                    int k=(SurfaceCell.Index(p.z,pair.Key.y)<<3)+SurfaceCell.Index(p.x,pair.Key.x);
                    int a=list.bins[k],b=list.bins[k+1];
                    total+=list.Count;subset+=b-a;
                    bool before=Height(p,out float old,.00012f,list,null,0,list.Count);
                    bool after=Height(p,out float now,.00012f,list,list.bins,a,b);
                    if(before!=after||old!=now)misses++;
                }
            }
            if(survey)Debug.Log($"WATER GRID {label} dense={indexed} max={largest} bytes={bytes} samples={indexed*96} wide={total} fine={subset} mismatch={misses}");
        }
        static int Cell(float n)=>Mathf.FloorToInt(n/16f);

        public void Add(MeshFilter filter)=>Add(filter,null);
        internal void Add(MeshFilter filter,ValleyRidgeGrid grid)
        {
            var mesh=filter.sharedMesh;
            if(!mesh || !mesh.isReadable)return;
            var vertices=mesh.vertices;
            var indices=mesh.triangles;
            var matrix=filter.transform.localToWorldMatrix;
            for(int i=0;i<vertices.Length;i++)vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);
            for(int i=0;i<indices.Length;i+=3)
            {
                var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                var triangle=new Triangle(a,b,c);
                if(Mathf.Abs(triangle.determinant)<.00001f)continue;
                // The importer reverses winding along with Z. Only upward facing
                // opaque terrain can occlude a view from above.
                if(triangle.determinant<0)grid?.Triangle(a.x,a.y,a.z,b.x,b.y,b.z,c.x,c.y,c.z);
                var min=Vector3.Min(a,Vector3.Min(b,c));var max=Vector3.Max(a,Vector3.Max(b,c));
                for(int x=Cell(min.x);x<=Cell(max.x);x++)
                    for(int z=Cell(min.z);z<=Cell(max.z);z++)
                    {
                        var key=new Vector2Int(x,z);
                        if(!cells.TryGetValue(key,out var list))cells.Add(key,list=new SurfaceCell());
                        list.bins=null;
                        list.Add(triangle);
                    }
            }
        }

        // Long ribbons can be kilometres from the origin. Allow sub-millimetre
        // rounding at their triangle seams without changing land sampling.
        public bool Sample(Vector3 point,out float height,float tolerance=.00001f)
        {
            height=0;
            var key=new Vector2Int(Cell(point.x),Cell(point.z));
            if(!cells.TryGetValue(key,out var list))return false;
            // The bank survey is only dense at rock outcrops. Index the
            // occupied cells after repeated queries, preserving triangle order.
            if(land&&list.bins==null&&list.Count>=64&&++list.visits==12)list.Build(key);
            var index=list.bins;
            if(index==null||tolerance>.00012f)return Height(point,out height,tolerance,list,null,0,list.Count);
            int k=(SurfaceCell.Index(point.z,key.y)<<3)+SurfaceCell.Index(point.x,key.x);
            bool found=Height(point,out height,tolerance,list,index,index[k],index[k+1]);
            if(verifyLand){
                bool expected=Height(point,out float old,tolerance,list,null,0,list.Count);
                if(expected!=found||old!=height)throw new System.InvalidOperationException("Ground survey mismatch at "+point);
            }
            return found;
        }

        static bool Height(Vector3 point,out float height,float tolerance,SurfaceCell list,int[] indices,int from,int to)
        {
            height=0;
            float best=float.PositiveInfinity;
            for(int j=from;j<to;j++)
            {
                var t=list[indices==null?j:indices[j]];
                var d=point-t.a;
                float u=(d.x*t.ac.z-d.z*t.ac.x)/t.determinant;
                float v=(t.ab.x*d.z-t.ab.z*d.x)/t.determinant;
                if(u< -tolerance || v< -tolerance || u+v>1+tolerance)continue;
                float y=t.a.y+t.ab.y*u+t.ac.y*v;
                float gap=Mathf.Abs(y-point.y);
                if(gap>=best)continue;
                height=y;best=gap;
            }
            return !float.IsInfinity(best);
        }
    }
}
