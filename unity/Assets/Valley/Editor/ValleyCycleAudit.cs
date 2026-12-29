using System;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace ValleyCamcorder.Editor
{
    // Only the editor has raw CPU access to all the imported models.
    // Keep this review sidecar outside the game's Resources and release.
    internal static class ValleyCycleAudit
    {
        public static void Build()
        {
            var args=Environment.GetCommandLineArgs();
            int arg=Array.IndexOf(args,"-valley-cycle-surfaces");
            if(arg<0||arg+1>=args.Length)throw new ArgumentException("Provide the review directory.");
            string folder=Path.GetFullPath(args[arg+1]);
            Directory.CreateDirectory(folder);
            int meshes=0;
            using(var writer=new BinaryWriter(new FileStream(Path.Combine(folder,"Clearance.vca"),FileMode.Create,FileAccess.Write)))
            {
                writer.Write(0x56434132);
                var files=new System.Collections.Generic.List<string>();
                foreach(var family in new[]{"deagle","EagleDetail","revolver","glock18","m9","mac10","uzi","mp5","spas12","Linings","Legends","Tips"})
                foreach(string subfolder in new[]{"","Close/"})files.Add("ScanArms/"+subfolder+family);
                foreach(var series in new[]{"Eagle","Glock","Revolver","M9","Mac10","Uzi"})files.Add(series+"/"+series);
                files.Add("FieldArms/MP5");
                files.Add("FieldArms/Inscription");
                foreach(string file in files){
                    string path="Assets/Valley/Resources/"+file+".fbx";
                    if(!File.Exists(path))continue;
                    foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(path)){
                        if(asset is not Mesh mesh||mesh.vertexCount==0)continue;
                        using var view=MeshUtility.AcquireReadOnlyMeshData(mesh);
                        var data=view[0];
                        using var points=new NativeArray<Vector3>(data.vertexCount,Allocator.TempJob);
                        data.GetVertices(points);
                        // Name and topology alone collide across seven imported weapons.
                        // Save the exact Unity-local bounds used by the player lookup.
                        writer.Write(mesh.name);
                        var box=mesh.bounds;
                        writer.Write(box.min.x);writer.Write(box.min.y);writer.Write(box.min.z);
                        writer.Write(box.max.x);writer.Write(box.max.y);writer.Write(box.max.z);
                        writer.Write(data.vertexCount);
                        for(int j=0;j<points.Length;j++){
                            var pt=points[j];
                            writer.Write(pt.x);writer.Write(pt.y);writer.Write(pt.z);
                        }
                        int indices=0;
                        for(int j=0;j<data.subMeshCount;j++)indices+=data.GetSubMesh(j).indexCount;
                        writer.Write(indices);
                        for(int j=0;j<data.subMeshCount;j++){
                            if(data.GetSubMesh(j).topology!=MeshTopology.Triangles)throw new InvalidDataException(path);
                            using var ix=new NativeArray<int>(data.GetSubMesh(j).indexCount,Allocator.TempJob);
                            data.GetIndices(ix,j,true);
                            for(int k=0;k<ix.Length;k++)writer.Write(ix[k]);
                        }
                        meshes++;
                    }
                }
            }
            Debug.Log("CYCLE REFERENCE surfaces="+meshes);
            if(meshes<7)throw new InvalidOperationException("Incomplete imported mesh review set.");
            ValleySceneBuilder.BuildWindows();
        }
    }
}
