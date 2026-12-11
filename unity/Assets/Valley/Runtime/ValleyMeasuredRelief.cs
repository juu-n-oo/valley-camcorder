using System;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    internal static class ValleyMeasuredRelief
    {
        // This coarse regional DEM is for the distant silhouette. The existing
        // ground, roads, river bed and collision meshes keep their local grade.
        internal static Mesh Apply(ValleyWorld world)
        {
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
            for(int i=0;i<vertices.Length;i++)
            {
                var at=vertices[i];
                var span=layout.metresPerPixel*(layout.Pixel(at)-shrine.pixel);
                float elevation=Sample(latitude-span.y/111132d,longitude+span.x/eastMetresPerDegree)-datum;
                float edge=new Vector2((at.x+110)/555,(at.z+90)/669).magnitude;
                float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.08f,1.49f,edge));
                vertices[i].y=Mathf.Lerp(at.y,elevation,weight);
            }
            mesh.vertices=vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            filter.sharedMesh=mesh;
            return mesh;
        }
    }
}
