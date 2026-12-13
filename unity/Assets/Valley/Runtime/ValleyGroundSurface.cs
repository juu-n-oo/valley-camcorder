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

        readonly Dictionary<Vector2Int,List<Triangle>> cells=new();
        static int Cell(float n)=>Mathf.FloorToInt(n/16f);

        public void Add(MeshFilter filter)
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
                var min=Vector3.Min(a,Vector3.Min(b,c));var max=Vector3.Max(a,Vector3.Max(b,c));
                for(int x=Cell(min.x);x<=Cell(max.x);x++)
                    for(int z=Cell(min.z);z<=Cell(max.z);z++)
                    {
                        var key=new Vector2Int(x,z);
                        if(!cells.TryGetValue(key,out var list))cells.Add(key,list=new List<Triangle>());
                        list.Add(triangle);
                    }
            }
        }

        // Long ribbons can be kilometres from the origin. Allow sub-millimetre
        // rounding at their triangle seams without changing land sampling.
        public bool Sample(Vector3 point,out float height,float tolerance=.00001f)
        {
            height=0;
            if(!cells.TryGetValue(new Vector2Int(Cell(point.x),Cell(point.z)),out var list))return false;
            float best=float.PositiveInfinity;
            foreach(var t in list)
            {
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
