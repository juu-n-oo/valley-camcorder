using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder.Editor
{
    internal static class ValleyRockAudit
    {
        // Export preserves the Blender model's UV sequence across every transformed stamp.
        static readonly (int length,Vector2 first,Vector2 second,Vector2 last)[] stamps={
            (88,new Vector2(-2.08292007f,-0.649154007f),new Vector2(-2.70967889f,-1.10022604f),new Vector2(-0.946102977f,0.916997015f)), // river_shelf_0
            (44,new Vector2(-2.08292007f,-0.649154007f),new Vector2(-2.82741690f,-1.30283904f),new Vector2(-0.946102977f,0.916997015f)), // river_shelf_0_collision
            (88,new Vector2(-2.09508896f,-0.645492971f),new Vector2(-2.72184706f,-1.09656596f),new Vector2(-1.14122105f,0.887688994f)), // river_shelf_1
            (44,new Vector2(-2.09508896f,-0.645492971f),new Vector2(-2.83958507f,-1.29917896f),new Vector2(-1.14122105f,0.887688994f)), // river_shelf_1_collision
            (88,new Vector2(-1.86280596f,-0.715363979f),new Vector2(-2.48956394f,-1.16643703f),new Vector2(-0.757901013f,0.945266008f)), // river_shelf_2
            (44,new Vector2(-1.86280596f,-0.715363979f),new Vector2(-2.60730290f,-1.36904895f),new Vector2(-0.757901013f,0.945266008f)), // river_shelf_2_collision
            (168,new Vector2(1.99222505f,0.595749974f),new Vector2(2.59965992f,0.632968009f),new Vector2(1.79694200f,0.0411799997f)), // granite_ledge
            (36,new Vector2(2.06924510f,2.74329400f),new Vector2(1.23993897f,2.12172198f),new Vector2(2.00132990f,-0.275824010f)), // granite_ledge_collision
            (112,new Vector2(2.21374106f,0.692032993f),new Vector2(2.93365312f,0.765133023f),new Vector2(1.32074904f,0.219903007f)), // granite_river
            (36,new Vector2(-1.27085102f,1.58446395f),new Vector2(-1.88016498f,2.08569098f),new Vector2(-1.21270704f,-1.35028994f)), // granite_river_collision
            (168,new Vector2(2.26054907f,0.501357019f),new Vector2(2.97354507f,0.501865983f),new Vector2(1.59844601f,-0.0173330009f)), // granite_weathered
            (36,new Vector2(2.08467889f,-1.89721203f),new Vector2(1.54256904f,-0.821941972f),new Vector2(2.42306209f,-0.516870022f)), // granite_weathered_collision
            (168,new Vector2(1.87499905f,0.303095013f),new Vector2(2.45652795f,0.230198994f),new Vector2(1.59337997f,0.0308570005f)), // granite_cleft
            (36,new Vector2(1.69982696f,2.24048591f),new Vector2(0.443149000f,3.23739409f),new Vector2(0.0997499973f,-1.83653796f)), // granite_cleft_collision
            (656,new Vector2(-2.27958488f,-1.71059000f),new Vector2(-2.53638911f,-0.961718023f),new Vector2(0.206882998f,-1.54158902f)), // cliff_face_0
            (96,new Vector2(-2.27958488f,-1.71059000f),new Vector2(-2.66491103f,-0.243398994f),new Vector2(1.44278395f,-1.14716804f)), // cliff_face_0_collision
            (656,new Vector2(-2.14443111f,-1.81068802f),new Vector2(-2.32953405f,-1.15053797f),new Vector2(-0.0995789990f,-1.47371101f)), // cliff_face_1
            (96,new Vector2(-2.14443111f,-1.81068802f),new Vector2(-2.15864992f,-0.377012014f),new Vector2(1.15586197f,-1.12583303f)), // cliff_face_1_collision
            (720,new Vector2(-1.96790302f,-1.55947900f),new Vector2(-2.17636490f,-1.03257096f),new Vector2(0.201819003f,-1.47639501f)), // cliff_face_2
            (104,new Vector2(-1.96790302f,-1.55947900f),new Vector2(-2.19979811f,-0.369695991f),new Vector2(1.10587800f,-1.09532595f)), // cliff_face_2_collision
        };

        internal sealed class Stone
        {
            internal string tile;
            internal Vector3[] points;
            internal readonly List<int> indices=new();
            internal Bounds bounds;
            internal float groundGap;
            internal bool supported;
        }

        internal static List<Stone> Inspect(Transform scenery,ValleyGroundSurface surface)
        {
            var stones=new List<Stone>();
            foreach(var filter in scenery.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=filter.sharedMesh;
                if(!mesh||!mesh.isReadable||!mesh.name.EndsWith("-2",StringComparison.Ordinal))continue;
                var uv=mesh.uv;
                var vertices=mesh.vertices;
                var owners=new Stone[vertices.Length];
                var localIndices=new int[vertices.Length];
                for(int first=0;first<uv.Length;first++)
                {
                    foreach(var stamp in stamps)
                    {
                        int last=first+stamp.length-1;
                        if(last>=uv.Length||!stamp.first.Equals(uv[first])||!stamp.second.Equals(uv[first+1])||!stamp.last.Equals(uv[last]))continue;
                        var stone=new Stone{tile=filter.name,points=new Vector3[stamp.length],groundGap=float.PositiveInfinity};
                        for(int j=0;j<stamp.length;j++)
                        {
                            var p=filter.transform.TransformPoint(vertices[first+j]);
                            stone.points[j]=p;
                            if(j==0)stone.bounds=new Bounds(p,Vector3.zero);else stone.bounds.Encapsulate(p);
                            if(surface.Sample(p,out var y))stone.groundGap=Mathf.Min(stone.groundGap,p.y-y);
                            owners[first+j]=stone;
                            localIndices[first+j]=j;
                        }
                        stone.supported=stone.groundGap<=.12f;
                        stones.Add(stone);
                        first=last;
                        break;
                    }
                }
                foreach(int index in mesh.triangles)
                    owners[index]?.indices.Add(localIndices[index]);
            }
            // Resolve shelves resting on other grounded stones, including multi-level stacks.
            bool changed;
            do
            {
                changed=false;
                foreach(var stone in stones)
                {
                    if(stone.supported)continue;
                    var box=stone.bounds;
                    box.Expand(.24f);
                    foreach(var other in stones)
                    {
                        if(!other.supported||!box.Intersects(other.bounds))continue;
                        if(!Touches(stone,other)&&!Touches(other,stone))continue;
                        changed=stone.supported=true;
                        break;
                    }
                }
            }while(changed);
            return stones;
        }

        static bool Touches(Stone probe,Stone target)
        {
            foreach(var point in probe.points)
            {
                float lower=float.PositiveInfinity,upper=float.NegativeInfinity;
                for(int i=0;i<target.indices.Count;i+=3)
                {
                    var a=target.points[target.indices[i]];
                    var b=target.points[target.indices[i+1]]-a;
                    var c=target.points[target.indices[i+2]]-a;
                    var p=point-a;
                    float det=b.x*c.z-b.z*c.x;
                    if(Mathf.Abs(det)<1e-8f)continue;
                    float u=(p.x*c.z-p.z*c.x)/det,v=(b.x*p.z-b.z*p.x)/det;
                    if(u<-.0001f||v<-.0001f||u+v>1.0001f)continue;
                    float y=a.y+u*b.y+v*c.y;
                    lower=Mathf.Min(lower,y);
                    upper=Mathf.Max(upper,y);
                }
                if(point.y>=lower-.12f&&point.y<=upper+.12f)return true;
            }
            return false;
        }
    }
}
