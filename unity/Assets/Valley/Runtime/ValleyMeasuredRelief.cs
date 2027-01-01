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
            // The last baked water triangles stop near station 493, long before
            // the end of the bank table. Start the crossfade on intact water.
            var connection=Array.FindIndex(banks,bank=>bank.z>=banks[^1].z-30);
            var extension=Downstream(layout,banks[connection<0?banks.Length-1:connection]);
            var reach=new List<Vector4>();
            for(int i=0;i<connection;i++)
            {
                var bank=banks[i];
                if(bank.z<470)continue;
                float center=(bank.left+bank.right)*.5f;
                float width=(bank.right-bank.left)*.5f;
                // Stay inside the surveyed banks, varying the wetted section
                // between the exposed gravel shelves. Match both endpoints.
                float envelope=Mathf.SmoothStep(0,1,(bank.z-490)/20f)
                    *Mathf.SmoothStep(0,1,(banks[connection].z-bank.z)/25f);
                float offset=envelope*(.48f*Mathf.Sin(bank.z*.083f)+.23f*Mathf.Sin(bank.z*.16f));
                reach.Add(new Vector4(center+offset,0,-bank.z,width-envelope*(.94f+.3f*Mathf.Sin(bank.z*.21f))));
            }
            reach.AddRange(extension);
            var route=reach.ToArray();
            channelRoute=route;
            var innerTerrain=world.transform.Find("Terrain");
            if(innerTerrain)
            {
                CarveLocalTerrain(innerTerrain,route,carvedTerrain,world.Map.riffles,world.Map);
                ShapeGeumsadam(innerTerrain,world.Map,carvedTerrain);
                FieldStartup.Stamp("levelled");
            }
            // Match the rectangular survey footprint before transitioning to the distant oval.
            var rim=new ValleyGroundSurface();
            var tiles=innerTerrain.GetComponentsInChildren<MeshFilter>();
            var bounds=tiles[0].GetComponent<Renderer>().bounds;
            foreach(var tile in tiles)bounds.Encapsulate(tile.GetComponent<Renderer>().bounds);
            var lo=bounds.min;var hi=bounds.max;
            float Margin(Vector3 p)=>Mathf.Min(Mathf.Min(p.x-lo.x,hi.x-p.x),Mathf.Min(p.z-lo.z,hi.z-p.z));
            bool Border(MeshFilter f){
                var box=f.GetComponent<Renderer>().bounds;
                return Margin(box.min)<80||Margin(box.max)<80;
            }
            foreach(var tile in tiles)if(Border(tile))rim.Add(tile);
            FieldStartup.Stamp("rim");
            var tint=mesh.colors;
            int joins=0;
            const int bearings=257,rows=28;
            var rays=new Vector3[bearings];
            var origins=new Vector3[bearings];
            var heightsAtRim=new float[bearings];
            if(vertices.Length==bearings*(rows+1)){
                for(int k=0;k<bearings;k++){
                    var ray=vertices[k]-new Vector3(-110,-27,-90);
                    ray.y=0;
                    float sx=ray.x/(ray.x<0?lo.x+110:hi.x+110);
                    float sz=ray.z/(ray.z<0?lo.z+90:hi.z+90);
                    var edgePoint=new Vector3(-110,0,-90)+ray/Mathf.Max(sx,sz);
                    var dir=ray.normalized;
                    if(!rim.Sample(edgePoint-dir*18,out heightsAtRim[k]))continue;
                    origins[k]=edgePoint-dir*48;
                    rays[k]=vertices[rows*bearings+k]-origins[k];
                    joins++;
                }
            }
            for(int i=0;i<vertices.Length;i++)
            {
                var at=vertices[i];
                int row=i/bearings,k=i%bearings;
                float influence=0;
                float edgeHeight=heightsAtRim[k];
                if(joins==bearings){
                    // Keep all rings on the same rays, including the four diagonal joins.
                    var v=origins[k]+rays[k]*(row/(float)rows);
                    at.x=v.x;at.z=v.z;
                    influence=1-Mathf.SmoothStep(0,1,(row-1)/5f);
                    if(tint.Length==vertices.Length){
                        float light=.94f+.07f*Mathf.Cos(at.x*.125f-at.z*.19f)*Mathf.Sin(-at.z*.071f-at.x*.16f);
                        tint[i]=Color.Lerp(tint[i],new Color(light,light,light,1),influence);
                    }
                }
                var span=layout.metresPerPixel*(layout.Pixel(at)-shrine.pixel);
                float elevation=Sample(latitude-span.y/111132d,longitude+span.x/eastMetresPerDegree)-datum;
                float edge=new Vector2((at.x+110)/555,(at.z+90)/669).magnitude;
                float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.08f,1.49f,edge));
                var surface=Mathf.Lerp(Mathf.Lerp(at.y,elevation,weight),edgeHeight+(row==0?-9:row==1?1:5),influence);
                var distance=DistanceToRiver(route,at,out var waterHeight,out var width);
                at.y=ChannelGrade(surface,waterHeight,width,distance,38);
                at.y=world.Map.riffles.Grade(at,true);
                vertices[i]=at;
            }
            mesh.vertices=vertices;
            if(tint.Length==vertices.Length)mesh.colors=tint;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            filter.sharedMesh=mesh;
            var distant=new ValleyGroundSurface();
            distant.Add(filter);
            FieldStartup.Stamp("outer");
            int blended=0;
            foreach(var tile in tiles){
                if(!Border(tile)||!tile.sharedMesh.isReadable)continue;
                var points=tile.sharedMesh.vertices;
                bool changed=false;
                for(int j=0;j<points.Length;j++){
                    var pos=tile.transform.TransformPoint(points[j]);
                    float margin=Margin(pos);
                    if(margin>=39||!distant.Sample(pos,out var y))continue;
                    pos.y=Mathf.Lerp(y-2.2f,pos.y,Mathf.SmoothStep(0,1,margin/39));
                    points[j]=tile.transform.InverseTransformPoint(pos);
                    blended++;changed=true;
                }
                if(!changed)continue;
                var copy=UnityEngine.Object.Instantiate(tile.sharedMesh);
                carvedTerrain.Add(copy);
                copy.vertices=points;copy.RecalculateNormals();copy.RecalculateBounds();
                tile.sharedMesh=copy;
                if(tile.TryGetComponent<MeshCollider>(out var collider))collider.sharedMesh=copy;
            }
            Debug.Log($"RIM joins={joins} blended={blended} bounds={lo}..{hi}");
            FieldStartup.Stamp("canopy");
            outerTrees=BuildCanopy(vertices,mesh.triangles,route,bounds);
            FieldStartup.Stamp("downstream");
            var horizon=ridge.parent;
            if(horizon.childCount>2 && horizon.GetChild(2).TryGetComponent<MeshFilter>(out var tail)
               && tail.name=="River continuation")
            {
                river=BuildRiver(route);
                tail.sharedMesh=river;
                world.Map.continuation=new ValleyGroundSurface();
                world.Map.continuation.Add(tail);
                world.Map.continuation.SealWater("continuation");
                // The first 21 m blend into the baked sheet before it ends.
                world.Map.continuationJoin=route[0].z-21;
                Shader.SetGlobalVector("_ValleyDownstreamJoin",new Vector4(-route[0].z+12,-route[0].z+29,1,0));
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
            var track=new List<Vector4>{new(start.x,start.y,start.z,(bank.right-bank.left)*.5f)};
            track.Add(new Vector4(start.x,0,start.z-23,track[0].w));
            const float extendedMetresPerPixel=200f/133;
            var scale=extendedMetresPerPixel/layout.metresPerPixel;
            var offset=new Vector2(1290,805);
            var bridge=new Vector2(1690,940);

            for(int i=0;i<pixels.Length;i++)
            {
                Vector3 pixel=pixels[i];
                Vector3 world=layout.World(bridge+(new Vector2(pixel.x,pixel.y)-offset)*scale);
                if(world.z>start.z-45)continue;
                float join=Mathf.SmoothStep(0,1,(start.z-world.z-23)/110f);
                float width=Mathf.Lerp(track[0].w,pixel.z*1.27f,join);
                track.Add(new Vector4(Mathf.Lerp(start.x,world.x,join),-(i+1)*.24f*join,world.z,width));
            }
            // Subdivide the survey line before grading or shading it. The
            // same smooth banks define the water ribbon and its underlying bed.
            var stations=new List<Vector4>{track[0]};
            for(int i=0;i<track.Count-1;i++)
            {
                var a=track[Mathf.Max(0,i-1)];
                var b=track[i];
                var c=track[i+1];
                var d=track[Mathf.Min(track.Count-1,i+2)];
                int segments=Mathf.CeilToInt(Vector3.Distance(b,c)/6);
                for(int j=1;j<=segments;j++)
                {
                    float t=j/(float)segments;
                    var point=.5f*((2*b)+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
                    point.w=Mathf.Clamp(point.w,Mathf.Min(b.w,c.w),Mathf.Max(b.w,c.w));
                    stations.Add(point);
                }
            }
            return stations.ToArray();
        }

        static float DistanceToRiver(Vector4[] route,Vector3 at,out float waterHeight) =>
            DistanceToRiver(route,at,out waterHeight,out _);

        // Most terrain vertices and trees are nowhere near the downstream bend.
        // Bin the very same expanded intervals once. Keep the original inclusive
        // boundary test, tie order and interpolation, including at tile seams.
        sealed class RiverCells
        {
            internal readonly Vector4[] path;
            internal readonly Dictionary<Vector2Int,List<int>> bins=new();
            internal readonly bool audit=Array.IndexOf(Environment.GetCommandLineArgs(),"--river-query-review")>=0;
            internal int checks,mismatches;
            internal RiverCells(Vector4[] path){
                this.path=path;
                for(int i=1;i<path.Length;i++){
                    var a=path[i-1];var b=path[i];
                    int x0=Cell(Mathf.Min(a.x,b.x)-64),x1=Cell(Mathf.Max(a.x,b.x)+64);
                    int z0=Cell(Mathf.Min(a.z,b.z)-64),z1=Cell(Mathf.Max(a.z,b.z)+64);
                    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                        var key=new Vector2Int(x,z);
                        if(!bins.TryGetValue(key,out var hit))bins.Add(key,hit=new List<int>());
                        hit.Add(i);
                    }
                }
            }
            internal static int Cell(float n)=>Mathf.FloorToInt(n/64);
        }
        [ThreadStatic] static RiverCells riverCells;
        internal static void ReviewRiver(){
            if(riverCells?.audit==true)
                Debug.Log($"RIVER QUERY entries={riverCells.path.Length} bins={riverCells.bins.Count} checks={riverCells.checks} mismatches={riverCells.mismatches}");
        }
        static float DistanceToRiver(Vector4[] route,Vector3 at,out float waterHeight,out float width)
        {
            if(riverCells==null||riverCells.path!=route)riverCells=new RiverCells(route);
            var key=new Vector2Int(RiverCells.Cell(at.x),RiverCells.Cell(at.z));
            var distance=float.PositiveInfinity;
            waterHeight=width=0;
            if(riverCells.bins.TryGetValue(key,out var candidates))
                distance=ChannelDistance(route,at,candidates,out waterHeight,out width);
            if(riverCells.audit){
                riverCells.checks++;
                float old=ChannelDistance(route,at,null,out var height,out var span);
                if(old!=distance||height!=waterHeight||span!=width)riverCells.mismatches++;
            }
            return distance;
        }
        static float ChannelDistance(Vector4[] route,Vector3 at,List<int> candidates,out float waterHeight,out float width)
        {
            float best=float.PositiveInfinity;
            waterHeight=0;
            width=0;
            var horizontal=new Vector2(at.x,at.z);
            int count=candidates==null?route.Length-1:candidates.Count;
            for(int n=0;n<count;n++)
            {
                int i=candidates==null?n+1:candidates[n];
                Vector4 a=route[i-1],b=route[i];
                var p=new Vector2(a.x,a.z);
                if(horizontal.x<Mathf.Min(a.x,b.x)-64||horizontal.x>Mathf.Max(a.x,b.x)+64||
                   horizontal.y<Mathf.Min(a.z,b.z)-64||horizontal.y>Mathf.Max(a.z,b.z)+64)continue;
                var segment=new Vector2(b.x-a.x,b.z-a.z);
                if(segment.sqrMagnitude<.00001f)continue;
                float t=Mathf.Clamp01(Vector2.Dot(horizontal-p,segment)/segment.sqrMagnitude);
                float distance=(horizontal-p-segment*t).sqrMagnitude;
                if(distance>=best)continue;
                best=distance;
                waterHeight=Mathf.Lerp(a.y,b.y,t);
                width=Mathf.Lerp(a.w,b.w,t);
            }
            return Mathf.Sqrt(best);
        }

        static float ChannelGrade(float original,float surface,float width,float distance,float shoulder)
        {
            var bank=Mathf.SmoothStep(0,1,Mathf.InverseLerp(width*.55f,width*1.06f,distance));
            float shallows=Mathf.SmoothStep(0,1,Mathf.InverseLerp(7,3,width));
            var bed=surface-Mathf.Lerp(Mathf.Lerp(1.65f,.58f,shallows),.13f,bank);
            // A narrow channel crosses coarse relief triangles. Keep the bed
            // under both vertices of a straddling cell before blending uphill.
            var blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(width*.92f+shallows*3,width+shoulder,distance));
            return Mathf.Lerp(Mathf.Min(original,bed),original,blend);
        }

        // Sediment around the Amseojae bend. The measured bank table constrains
        // the section. Bar outlines are artistic estimates, not bathymetry.
        // The baked road cut spans several 33x33 tiles. Relax upper vertices
        // across shared edges, leaving low points and the road bed intact.
        internal static void GradeChaeun(Transform terrain,List<Mesh> owned)
        {
            var area=new Bounds(new Vector3(-256,24,-528),new Vector3(192,100,142));
            var nodes=new Dictionary<Vector2Int,int>();
            var heights=new List<float>();
            var tiles=new List<(MeshFilter filter,int[] ids)>();
            var edges=new List<(int a,int b,float rise)>();
            foreach(var filter in terrain.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=filter.sharedMesh;
                if(!mesh||!mesh.isReadable||mesh.vertexCount!=1089||
                   !filter.GetComponent<Renderer>().bounds.Intersects(area))continue;
                var points=mesh.vertices;
                var ids=new int[points.Length];
                for(int i=0;i<points.Length;i++)
                {
                    var p=points[i]=filter.transform.TransformPoint(points[i]);
                    var key=new Vector2Int(Mathf.RoundToInt(p.x*100),Mathf.RoundToInt(p.z*100));
                    if(!nodes.TryGetValue(key,out int id))
                    {
                        id=heights.Count;
                        nodes.Add(key,id);
                        heights.Add(p.y);
                    }
                    ids[i]=id;
                    if(!area.Contains(p))continue;
                    float grade=.68f+.32f*Mathf.PerlinNoise(70+p.x*.12f,81+p.z*.13f);
                    void Link(int j)
                    {
                        var d=p-points[j];
                        d.y=0;
                        if(d.sqrMagnitude<6)edges.Add((id,ids[j],grade*d.magnitude));
                    }
                    if(i%33>0)Link(i-1);
                    if(i>=33)
                    {
                        Link(i-33);
                        if(i%33>0)Link(i-34);
                        if(i%33<32)Link(i-32);
                    }
                }
                tiles.Add((filter,ids));
            }
            var level=heights.ToArray();
            for(int pass=0;pass<32;pass++)
            {
                bool changed=false;
                foreach(var (a,b,rise) in edges)
                {
                    if(level[a]>level[b]+rise){level[a]=level[b]+rise;changed=true;}
                    else if(level[b]>level[a]+rise){level[b]=level[a]+rise;changed=true;}
                }
                if(!changed)break;
            }
            foreach(var (filter,ids) in tiles)
            {
                var points=filter.sharedMesh.vertices;
                bool changed=false;
                for(int i=0;i<points.Length;i++)
                {
                    float drop=heights[ids[i]]-level[ids[i]];
                    if(drop<.001f)continue;
                    points[i]-=filter.transform.InverseTransformVector(Vector3.up*drop);
                    changed=true;
                }
                if(!changed)continue;
                var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
                mesh.name="Chaeun graded "+filter.sharedMesh.name;
                mesh.vertices=points;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                filter.sharedMesh=mesh;
                if(filter.TryGetComponent<MeshCollider>(out var collider))collider.sharedMesh=mesh;
                owned.Add(mesh);
            }
        }

        internal static void GradeBarbecue(Transform terrain,Vector3 center,Quaternion turn,List<Mesh> owned)
        {
            // Feather the cut into the uphill edge without raising the road or the lodge.
            var inverse=Quaternion.Inverse(turn);
            foreach(var filter in terrain.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.TryGetComponent<MeshRenderer>(out var renderer) ||
                    renderer.bounds.SqrDistance(center)>144 || !filter.sharedMesh || !filter.sharedMesh.isReadable)continue;
                var vertices=filter.sharedMesh.vertices;
                bool changed=false;
                for(int i=0;i<vertices.Length;i++)
                {
                    var at=filter.transform.TransformPoint(vertices[i]);
                    var p=inverse*(at-center);
                    float outside=Mathf.Max(Mathf.Abs(p.x)-3.85f,Mathf.Abs(p.z)-3.35f);
                    if(outside>=3.5f || p.y<=-.12f)continue;
                    at.y=Mathf.Lerp(center.y-.12f,at.y,Mathf.SmoothStep(0,1,outside/3.5f));
                    vertices[i]=filter.transform.InverseTransformPoint(at);
                    changed=true;
                }
                if(!changed)continue;
                var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
                mesh.vertices=vertices;
                mesh.RecalculateBounds();
                mesh.RecalculateNormals();
                filter.sharedMesh=mesh;
                if(filter.TryGetComponent<MeshCollider>(out var collider))collider.sharedMesh=mesh;
                owned.Add(mesh);
            }
        }

        static void ShapeGeumsadam(Transform terrain,ValleyManifest map,List<Mesh> owned)
        {
            var pavilion=Array.Find(map.landmarks,l=>l.id=="amseojae");
            if(pavilion==null)return;
            float station=pavilion.at[2];
            var banks=map.river;
            foreach(var filter in terrain.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.TryGetComponent<MeshRenderer>(out var renderer)||!filter.sharedMesh||!filter.sharedMesh.isReadable)continue;
                var box=renderer.bounds;
                if(-box.max.z>station+34||-box.min.z<station-26)continue;
                var vertices=filter.sharedMesh.vertices;
                var sand=new Vector2[vertices.Length];
                bool changed=false;
                for(int i=0;i<vertices.Length;i++)
                {
                    var p=filter.transform.TransformPoint(vertices[i]);
                    float z=-p.z,along=z-station;
                    if(along< -26||along>34||p.y>.45f)continue;
                    int j=Mathf.FloorToInt((z-banks[0].z)/(banks[1].z-banks[0].z));
                    if(j<0||j>=banks.Length-1)continue;
                    var a=banks[j];var b=banks[j+1];
                    float t=Mathf.InverseLerp(a.z,b.z,z);
                    float left=Mathf.Lerp(a.left,b.left,t),right=Mathf.Lerp(a.right,b.right,t);
                    float cross=Mathf.InverseLerp(left,right,p.x);
                    if(cross<=.02f||cross>=.98f)continue;
                    float grain=Mathf.PerlinNoise(p.x*.21f+59,z*.23f);
                    const float core=.235f;
                    float ledge=Mathf.Abs(cross-(core+.047f*Mathf.Sin(along*.22f)));
                    float far=Mathf.Abs(cross-(.81f+.045f*Mathf.Sin(along*.27f)));
                    float bar=Mathf.Max(1-ledge/.215f,1-far/.193f);
                    float taper=Mathf.SmoothStep(0,1,(along+26)/12)*Mathf.SmoothStep(0,1,(34-along)/11);
                    float weight=taper*Mathf.SmoothStep(0,1,bar*1.95f);
                    if(weight<=0)continue;
                    float crest=.26f-.74f*(1-bar)+.31f*(grain-.5f)+.12f*Mathf.Sin(p.x*.33f+z*.14f);
                    p.y=Mathf.Lerp(p.y,Mathf.Max(p.y,crest),weight);
                    vertices[i]=filter.transform.InverseTransformPoint(p);
                    sand[i]=new Vector2(weight,-weight);
                    changed=true;
                }
                if(!changed)continue;
                var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
                mesh.vertices=vertices;
                mesh.uv2=sand;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                filter.sharedMesh=mesh;
                if(filter.TryGetComponent<MeshCollider>(out var collision))collision.sharedMesh=mesh;
                owned.Add(mesh);
            }
        }

        static void CarveLocalTerrain(Transform terrain,Vector4[] route,List<Mesh> carvedTerrain,ValleyRiffles riffles,ValleyManifest map)
        {
            var routeBounds=new Bounds(new Vector3(route[0].x,0,route[0].z),Vector3.zero);
            foreach(var at in route)routeBounds.Encapsulate(new Vector3(at.x,0,at.z));
            routeBounds.Encapsulate(new Vector3(1150,0,610));
            routeBounds.Encapsulate(new Vector3(-465,0,-680));
            routeBounds.Expand(new Vector3(92,1000,92));
            var entry=System.Array.Find(map.landmarks,l=>l.id=="gate");
            var shrine=System.Array.Find(map.landmarks,l=>l.id=="shrine");
            var gate=ValleyManifest.Point(entry.at);
            var inward=Vector3.ProjectOnPlane(ValleyManifest.Point(shrine.at)-gate,Vector3.up);
            var depth=inward.magnitude/25.2f;
            inward.Normalize();
            var across=Vector3.Cross(Vector3.up,inward);
            // The imported courtyard has two rows of seven tread stones and two edging strips.
            // Use the same survey as roadview-layout, leaving the stair rise beyond the last row.
#if UNITY_EDITOR
            void MeasureCourt(string stage){
                var surface=new ValleyGroundSurface();
                foreach(var f in terrain.GetComponentsInChildren<MeshFilter>())
                    if(f.TryGetComponent<Renderer>(out var render)&&render.bounds.Intersects(new Bounds(gate,new Vector3(48,16,48))))surface.Add(f);
                int samples=0;float gap=-100;
                foreach(int side in new[]{-1,1})for(int j=0;j<7;j++){
                    var at=gate+inward*((1.1f+j*1.46f)*depth)+across*(side*(1.53f+j%3*.17f));
                    foreach(float dx in new[]{-.355f,0,.355f})foreach(float dz in new[]{-.36f,0,.36f})
                        if(surface.Sample(at+across*dx+inward*dz,out float floor)){
                            samples++;gap=Mathf.Max(gap,gate.y-.0415f-floor);
                        }
                }
                Debug.Log($"COURT {stage} {samples} samples maximum underside gap {gap:F4}");
            }
            MeasureCourt("before");
#endif
            // Preserve the original graded banks under built paths and lookouts.
            // Index short spans separately so a bend cannot fill the river.
            var supports=new Dictionary<Vector2Int,List<Vector4>>();
            Vector2Int Cell(Vector3 p)=>new(Mathf.FloorToInt(p.x/12),Mathf.FloorToInt(p.z/12));
            void Seat(Vector3 p,float radius){
                var cell=Cell(p);
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){
                    var key=cell+new Vector2Int(x,z);
                    if(!supports.TryGetValue(key,out var list))supports[key]=list=new();
                    list.Add(new Vector4(p.x,p.y,p.z,radius));
                }
            }
            var buildings=terrain.parent.Find("Roads, buildings and structures");
            foreach(var f in buildings.GetComponentsInChildren<MeshFilter>()){
                if(!f.sharedMesh||!f.sharedMesh.isReadable)continue;
                string id=f.sharedMesh.name;
                if(id is "ValleyMesh-4306-13" or "ValleyMesh-4307-13"){
                    var bounds=f.GetComponent<Renderer>().bounds;
                    foreach(var v in f.sharedMesh.vertices)
                        if(f.transform.TransformPoint(v).y<=bounds.min.y+.07f)Seat(f.transform.TransformPoint(v),1.3f);
                }
                if(!id.EndsWith("-17"))continue;
                var verts=f.sharedMesh.vertices;
                for(int j=0;j+3<verts.Length;j+=4){
                    var a=f.transform.TransformPoint(verts[j]);
                    var b=f.transform.TransformPoint(verts[j+1]);
                    var c=f.transform.TransformPoint(verts[j+2]);
                    var d=f.transform.TransformPoint(verts[j+3]);
                    var first=(a+d)/2;var last=(b+c)/2;
                    float radius=Mathf.Min(5,(a-d).magnitude*.5f+1.1f);
                    int steps=Mathf.Max(1,Mathf.CeilToInt((first-last).magnitude/1.5f));
                    for(int k=0;k<=steps;k++)Seat(Vector3.Lerp(first,last,k/(float)steps),radius);
                }
            }
            Seat(new Vector3(-113.2f,1.46f,-350.5f),6.4f);
            // These are independent height samples over immutable channel, road
            // and courtyard data. Read and write meshes and transforms only on
            // the main thread. Workers see no components or physics objects.
            float Project(Vector3 at,bool reference=false)
            {
                var distance=DistanceToRiver(route,at,out var surface,out var width);
                float grade=Mathf.Min(riffles.Grade(at,false),ChannelGrade(at.y,surface,width,distance,19));
                if(supports.TryGetValue(Cell(at),out var seats)){
                    float top=float.NegativeInfinity,weight=0;
                    foreach(var q in seats){
                        float dx=q.x-at.x,dz=q.z-at.z;
                        // Outside the softened road edge the weight is zero.
                        // A small margin retains the rounded boundary values.
                        float reach=q.w+4.21f;
                        if(!reference&&dx*dx+dz*dz>reach*reach)continue;
                        float t=1-Mathf.SmoothStep(0,1,(Mathf.Sqrt(dx*dx+dz*dz)-q.w)/4.2f);
                        if(t<=0)continue;
                        top=Mathf.Max(top,Mathf.Lerp(grade,q.y-.063f,t));
                        weight=Mathf.Max(weight,t);
                    }
                    if(weight>0)grade=Mathf.Max(grade,Mathf.Min(top,Mathf.Max(at.y,1.4f)));
                }
                if((at-gate).sqrMagnitude<625){
                    float along=Vector3.Dot(at-gate,inward);
                    float lateral=Mathf.Abs(Vector3.Dot(at-gate,across));
                    float margin=Mathf.Max(Mathf.Max(-along-.6f,along-10.58f*depth),lateral-4.6f);
                    float blend=1-Mathf.SmoothStep(0,1,margin/1.4f);
                    grade=Mathf.Max(grade,Mathf.Lerp(grade,gate.y-.012f,blend));
                }
                return grade;
            }
            var tiles=new List<(MeshFilter filter,Vector3[] points,Vector3[] survey)>();
            foreach(var filter in terrain.GetComponentsInChildren<MeshFilter>()){
                if(!filter.sharedMesh||!filter.sharedMesh.isReadable||!filter.TryGetComponent<MeshRenderer>(out var render)
                   ||!routeBounds.Intersects(render.bounds))continue;
                var local=filter.sharedMesh.vertices;
                var survey=new Vector3[local.Length];
                var tr=filter.transform;
                for(int i=0;i<local.Length;i++){
                    var at=tr.TransformPoint(local[i]);
                    if(!routeBounds.Contains(at))at.y=float.NaN;
                    survey[i]=at;
                }
                tiles.Add((filter,local,survey));
            }
            void GradeTile(int tile){
                var points=tiles[tile].survey;
                for(int i=0;i<points.Length;i++){
                    var p=points[i];
                    if(float.IsNaN(p.y))continue;
                    float h=Project(p);
                    points[i].y=Mathf.Abs(h-p.y)<.005f?float.NaN:h;
                }
            }
            FieldStartup.Stamp("banksRead");
            bool check=Array.IndexOf(Environment.GetCommandLineArgs(),"--bank-parity")>=0;
            int lanes=Math.Min(6,SystemInfo.processorCount/2);
            if(lanes<2||tiles.Count<8||Array.IndexOf(Environment.GetCommandLineArgs(),"--river-query-review")>=0)
                for(int i=0;i<tiles.Count;i++)GradeTile(i);
            else System.Threading.Tasks.Parallel.For(0,tiles.Count,
                new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=lanes},GradeTile);
            FieldStartup.Stamp("banksGrade");
            int compared=0,mismatches=0;
            foreach(var (filter,vertices,survey) in tiles)
            {
                bool changed=false;
                var tr=filter.transform;
                for(int i=0;i<vertices.Length;i++)
                {
                    var at=survey[i];
                    if(check){
                        var p=tr.TransformPoint(vertices[i]);
                        float h=routeBounds.Contains(p)?Project(p,true):p.y;
                        bool keep=Mathf.Abs(h-p.y)<.005f;
                        if(keep?!float.IsNaN(at.y):h!=at.y)mismatches++;
                        compared++;
                    }
                    if(float.IsNaN(at.y))continue;
                    vertices[i]=tr.InverseTransformPoint(at);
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
            if(check)Debug.Log($"BANK PARITY tiles={tiles.Count} lanes={lanes} samples={compared} mismatches={mismatches}");
#if UNITY_EDITOR
            MeasureCourt("after");
#endif
        }

        static Mesh BuildRiver(Vector4[] route)
        {
            const int lanes=9;
            var vertices=new Vector3[route.Length*lanes];
            var uv=new Vector2[vertices.Length];
            var indices=new List<int>(6*(lanes-1)*(route.Length-1));
            float chainage=0;
            for(int i=0;i<route.Length;i++)
            {
                var station=route[i];
                if(i>0)chainage+=Vector3.Distance(station,route[i-1]);
                var before=route[Mathf.Max(i-1,0)];
                var after=route[Mathf.Min(i+1,route.Length-1)];
                var side=new Vector3(before.z-after.z,0,after.x-before.x).normalized;
                side=Vector3.Slerp(Vector3.right,side,Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,34,chainage)));
                var center=new Vector3(station.x,station.y+.035f,station.z);
                var coverage=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,21,chainage));
                for(int j=0;j<lanes;j++)
                {
                    float cross=2*j/(float)(lanes-1)-1;
                    float edge=Mathf.Abs(cross);
                    int a=i*lanes+j;
                    vertices[a]=center+side*(cross*station.w);
                    float depth=Mathf.Lerp(Mathf.Lerp(.58f,1.73f,Mathf.InverseLerp(3,7,station.w)),
                        .035f,Mathf.SmoothStep(0,1,edge*edge));
                    uv[a]=new(-depth,1+coverage);
                    if(i==0||j==0)continue;
                    indices.Add(a-lanes-1);indices.Add(a-1);indices.Add(a-lanes);
                    indices.Add(a-lanes);indices.Add(a-1);indices.Add(a);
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

        static ValleyManifest.Tree[] BuildCanopy(Vector3[] vertices,int[] indices,Vector4[] route,Bounds bounds)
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
                if(radius>3.1f)continue;
                float area=Mathf.Abs(Vector3.Cross(b-a,c-a).y)*.5f;
                float spacing=Mathf.Lerp(9.8f,16,Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.35f,3.1f,radius)));
                int count=Mathf.Min(48,Mathf.FloorToInt(area/(spacing*spacing)+(float)random.NextDouble()));
                for(int j=0;j<count;j++)
                {
                    var u=(float)random.NextDouble();
                    var v=(float)random.NextDouble();
                    if(u+v>1){u=1-u;v=1-v;}
                    var at=a+(b-a)*u+(c-a)*v;
                    float inset=Mathf.Min(bounds.extents.x-Mathf.Abs(at.x-bounds.center.x),bounds.extents.z-Mathf.Abs(at.z-bounds.center.z));
                    float feather=1-Mathf.SmoothStep(0,1,(inset-8)/22);
                    if(random.NextDouble()>feather||DistanceToRiver(route,at,out _)<21)continue;
                    var height=7.2f+9.5f*Mathf.Pow((float)random.NextDouble(),.68f);
                    trees.Add(new ValleyManifest.Tree{x=at.x,y=at.y,z=-at.z,height=height,
                        angle=(float)random.NextDouble()*Mathf.PI*2,width=.8f+.45f*(float)random.NextDouble(),
                        variant=random.Next(3)});
                }
            }
            return trees.ToArray();
        }
    }
}
