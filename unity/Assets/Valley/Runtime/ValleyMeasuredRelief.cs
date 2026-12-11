using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal static class ValleyMeasuredRelief
    {
        // The coarse DEM supplies outer topography. The traced river grades
        // only the adjoining channel, including matching local collision tiles.
        internal static Mesh Apply(ValleyWorld world, out Mesh river, List<Mesh> carvedTerrain, out ValleyManifest.Tree[] outerTrees, out Vector4[] channelRoute)
        {
            river=null;
            channelRoute=Array.Empty<Vector4>();
            outerTrees=Array.Empty<ValleyManifest.Tree>();
            var heights=Resources.Load<TextAsset>("HwayangRelief");
            var reference=Resources.Load<TextAsset>("HwayangStrategic");
            if(!heights||!reference)return null;
            var ridge=world.transform.Find("Scenery beyond the walkable boundary/Interlocking ridges");
            var filter=ridge?ridge.GetComponent<MeshFilter>():null;
            if(!filter||!filter.sharedMesh||!filter.sharedMesh.isReadable)return null;
            var layout=JsonUtility.FromJson<ValleyStrategicLayout>(reference.text);
            if(!layout.Register(world.Map))return null;
            using var reader=new BinaryReader(new MemoryStream(heights.bytes));
            int size=reader.ReadInt32();
            double north=reader.ReadDouble(),west=reader.ReadDouble(),latitude=reader.ReadDouble(),longitude=reader.ReadDouble();
            if(size!=261||reader.BaseStream.Length!=36L+size*size*2)return null;
            var grid=new short[size*size];
            for(int i=0;i<grid.Length;i++)grid[i]=reader.ReadInt16();
            float Sample(double lat,double lon)
            {
                var row=Mathf.Clamp((float)((north-lat)*3600),0,size-1.001f);
                var column=Mathf.Clamp((float)((lon-west)*3600),0,size-1.001f);
                int a=Mathf.FloorToInt(row),b=Mathf.FloorToInt(column);
                return Mathf.Lerp(Mathf.Lerp(grid[a*size+b],grid[a*size+b+1],column-b),
                    Mathf.Lerp(grid[(a+1)*size+b],grid[(a+1)*size+b+1],column-b),row-a);
            }
            var shrine=Array.Find(layout.anchors,item=>item.landmark=="shrine");
            if(shrine==null)return null;
            double eastMetresPerDegree=111320*Math.Cos(latitude*Math.PI/180);
            float datum=Sample(latitude+75/111132d,longitude);
            var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
            mesh.name="Hwayang surrounding ridges from SRTM";
            var vertices=mesh.vertices;
            var banks=world.Map.river;
            var connection=Array.FindIndex(banks,bank=>bank.z>=485);
            var route=Downstream(layout,banks[connection<0?banks.Length-1:connection]);
            channelRoute=route;
            var innerTerrain=world.transform.Find("Terrain");
            if(innerTerrain)CarveLocalTerrain(innerTerrain,route,carvedTerrain);
            for(int i=0;i<vertices.Length;i++)
            {
                var at=vertices[i];
                var span=layout.metresPerPixel*(layout.Pixel(at)-shrine.pixel);
                float elevation=Sample(latitude-span.y/111132d,longitude+span.x/eastMetresPerDegree)-datum;
                float edge=new Vector2((at.x+110)/555,(at.z+90)/669).magnitude;
                float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.08f,1.49f,edge));
                var surface=Mathf.Lerp(at.y,elevation,weight);
                var distance=DistanceToRiver(route,at,out var waterHeight);
                var channel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(17,60,distance));
                vertices[i].y=Mathf.Lerp(Mathf.Min(surface,waterHeight-1.3f),surface,channel);
            }
            mesh.vertices=vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            filter.sharedMesh=mesh;
            outerTrees=BuildCanopy(vertices,mesh.triangles,route);
            var horizon=ridge.parent;
            if(horizon.childCount>2 && horizon.GetChild(2).TryGetComponent<MeshFilter>(out var tail)
               && tail.name=="River continuation")
            {
                river=BuildRiver(route);
                tail.sharedMesh=river;
            }
            return mesh;
        }
        // Pixel stations traced from 화양계곡위성맵연장.png (200 m / 133 px).
        // Registration uses the two road bridges, then blends the initial reach into the baked bank.
        static Vector4[] Downstream(ValleyStrategicLayout layout,ValleyManifest.RiverBank bank)
        {
            var pixels=new Vector3[] {
                new(1405,911,9), new(1430,922,7), new(1457,930,8), new(1500,936,6), new(1550,929,9), new(1594,925,12),
                new(1659,947,8), new(1730,977,13), new(1818,1007,8),new(1895,1028,12),
                new(1979,1065,10),new(2056,1069,9),new(2140,1057,7),new(2216,1073,12),
                new(2305,1105,13),new(2390,1122,13),new(2500,1123,16),new(2605,1103,13),
                new(2690,1066,11),new(2790,1015,9)
            };
            var start=new Vector3((bank.left+bank.right)*.5f,0,-bank.z);
            var track=new Vector4[pixels.Length+1];
            track[0]=new(start.x,start.y,start.z,(bank.right-bank.left)*.5f);
            const float extendedMetresPerPixel=200f/133;
            var scale=extendedMetresPerPixel/layout.metresPerPixel;
            var offset=new Vector2(1290,805);
            var bridge=new Vector2(1690,940);
            var referenceStart=layout.World(bridge+(new Vector2(pixels[0].x-15,pixels[0].y-10)-offset)*scale);
            for(int i=0;i<pixels.Length;i++)
            {
                Vector3 pixel=pixels[i];
                Vector3 world=layout.World(bridge+(new Vector2(pixel.x,pixel.y)-offset)*scale);
                world+=(start-referenceStart)*(1-Mathf.SmoothStep(0,1,(i+1)/6f));
                track[i+1]=new(world.x,-(i+1)*.24f,world.z,pixel.z);
            }
            return track;
        }

        static float DistanceToRiver(Vector4[] route,Vector3 at,out float waterHeight) =>
            DistanceToRiver(route,at,out waterHeight,out _);

        static float DistanceToRiver(Vector4[] route,Vector3 at,out float waterHeight,out float width)
        {
            float best=float.PositiveInfinity;
            waterHeight=0;
            width=0;
            var horizontal=new Vector2(at.x,at.z);
            for(int i=1;i<route.Length;i++)
            {
                Vector4 a=route[i-1],b=route[i];
                var p=new Vector2(a.x,a.z);
                var segment=new Vector2(b.x-a.x,b.z-a.z);
                float t=Mathf.Clamp01(Vector2.Dot(horizontal-p,segment)/segment.sqrMagnitude);
                float distance=(horizontal-p-segment*t).sqrMagnitude;
                if(distance>=best)continue;
                best=distance;
                waterHeight=Mathf.Lerp(a.y,b.y,t);
                width=Mathf.Lerp(a.w,b.w,t);
            }
            return Mathf.Sqrt(best);
        }

        static void CarveLocalTerrain(Transform terrain,Vector4[] route,List<Mesh> carvedTerrain)
        {
            var routeBounds=new Bounds(new Vector3(route[0].x,0,route[0].z),Vector3.zero);
            foreach(var at in route)routeBounds.Encapsulate(new Vector3(at.x,0,at.z));
            routeBounds.Expand(new Vector3(92,1000,92));
            foreach(var filter in terrain.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh||!filter.sharedMesh.isReadable||!filter.TryGetComponent<MeshRenderer>(out var render)
                   ||!routeBounds.Intersects(render.bounds))continue;
                var vertices=filter.sharedMesh.vertices;
                bool changed=false;
                for(int i=0;i<vertices.Length;i++)
                {
                    var at=filter.transform.TransformPoint(vertices[i]);
                    if(!routeBounds.Contains(at))continue;
                    var distance=DistanceToRiver(route,at,out var surface,out var width);
                    var shoulder=Mathf.SmoothStep(0,1,Mathf.InverseLerp(width+3,width+30,distance));
                    float grade=Mathf.Lerp(Mathf.Min(at.y,surface-1f),at.y,shoulder);
                    if(Mathf.Abs(grade-at.y)<.01f)continue;
                    at.y=grade;
                    vertices[i]=filter.transform.InverseTransformPoint(at);
                    changed=true;
                }
                if(!changed)continue;
                var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
                mesh.name="Terrain graded into extended Hwayang river bank";
                mesh.vertices=vertices;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                filter.sharedMesh=mesh;
                if(filter.TryGetComponent<MeshCollider>(out var collider))collider.sharedMesh=mesh;
                carvedTerrain.Add(mesh);
            }
        }

        static Mesh BuildRiver(Vector4[] route)
        {
            var vertices=new Vector3[route.Length*3];
            var uv=new Vector2[vertices.Length];
            var indices=new List<int>(12*(route.Length-1));
            for(int i=0;i<route.Length;i++)
            {
                var station=route[i];
                var before=route[Mathf.Max(i-1,0)];
                var after=route[Mathf.Min(i+1,route.Length-1)];
                var side=i==0?Vector3.right:new Vector3(before.z-after.z,0,after.x-before.x).normalized;
                var center=new Vector3(station.x,station.y,station.z);
                int a=i*3;
                vertices[a]=center-side*station.w;
                vertices[a+1]=center;
                vertices[a+2]=center+side*station.w*.94f;
                uv[a]=new(-.26f,0);uv[a+1]=new(-1.28f,0);uv[a+2]=new(-.26f,0);
                if(i==0)continue;
                for(int j=a-3;j<a-1;j++)
                {
                    indices.Add(j);indices.Add(j+3);indices.Add(j+1);
                    indices.Add(j+1);indices.Add(j+3);indices.Add(j+4);
                }
            }
            var mesh=new Mesh{name="Downstream channel traced from the extended reference",vertices=vertices,uv=uv};
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        internal static bool InChannel(Vector4[] route,ValleyManifest.Tree tree)
        {
            if(route.Length==0 || tree.z < -route[0].z-24 || tree.x>route[0].x+36)return false;
            var distance=DistanceToRiver(route,new Vector3(tree.x,tree.y,-tree.z),out _,out var width);
            return distance<width+3f;
        }

        static ValleyManifest.Tree[] BuildCanopy(Vector3[] vertices,int[] indices,Vector4[] route)
        {
            var trees=new List<ValleyManifest.Tree>();
            var random=new System.Random(61241);
            for(int i=0;i<indices.Length;i+=3)
            {
                var a=vertices[indices[i]];
                var b=vertices[indices[i+1]];
                var c=vertices[indices[i+2]];
                var center=(a+b+c)/3;
                var radius=new Vector2((center.x+110)/555,(center.z+90)/669).magnitude;
                if(radius<1.005f||radius>3.1f)continue;
                float area=Mathf.Abs(Vector3.Cross(b-a,c-a).y)*.5f;
                float spacing=Mathf.Lerp(6.5f,17,Mathf.InverseLerp(1.15f,3.1f,radius));
                int count=Mathf.Min(32,Mathf.RoundToInt(area/(spacing*spacing)));
                for(int j=0;j<count;j++)
                {
                    var u=(float)random.NextDouble();
                    var v=(float)random.NextDouble();
                    if(u+v>1){u=1-u;v=1-v;}
                    var at=a+(b-a)*u+(c-a)*v;
                    if(DistanceToRiver(route,at,out _)<21)continue;
                    var height=6+8*(float)random.NextDouble();
                    trees.Add(new ValleyManifest.Tree{x=at.x,y=at.y,z=-at.z,height=height,
                        angle=(float)random.NextDouble()*Mathf.PI*2,width=.8f+.45f*(float)random.NextDouble(),
                        variant=random.Next(3)});
                }
            }
            return trees.ToArray();
        }
    }
}
