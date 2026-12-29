using System;
using UnityEngine;

namespace ValleyCamcorder
{
    // Loading time and combat latency are different quantities. Record both
    // on a real player, without relying on file timestamps or profiler data.
    internal static class FieldStartup
    {
        static bool enabled;
        static FieldWork previous;
        static double since;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Bootstrap(){
            var args=Environment.GetCommandLineArgs();
            enabled=Array.IndexOf(args,"--startup-report")>=0||Array.IndexOf(args,"--frame-report")>=0;
            if(!enabled)return;
            since=0;
            previous=FieldWork.Read();
            Stamp("assemblies");
        }
        // Use only with display geometry whose CPU consumers have been ruled
        // out. Leave all collision, deformation, fracture and contact data alone.
        internal static void FinishScenery(string group,System.Collections.Generic.IEnumerable<Mesh> draws,
            System.Collections.Generic.HashSet<Mesh> keep=null)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            bool retain=Array.IndexOf(Environment.GetCommandLineArgs(),"--retain-static-meshes")>=0;
            double start=Time.realtimeSinceStartupAsDouble;
            long bytes=0;
            int count=0,left=0;
            foreach(var mesh in draws){
                if(!mesh||!mesh.isReadable||keep!=null&&keep.Contains(mesh)){left++;continue;}
                if(enabled){
                    for(int i=0;i<mesh.vertexBufferCount;i++)bytes+=(long)mesh.vertexCount*mesh.GetVertexBufferStride(i);
                    int width=mesh.indexFormat==UnityEngine.Rendering.IndexFormat.UInt16?2:4;
                    for(int i=0;i<mesh.subMeshCount;i++)bytes+=(long)width*mesh.GetIndexCount(i);
                }
                if(!retain)mesh.UploadMeshData(true);
                count++;
            }
            if(enabled)Debug.Log(FormattableString.Invariant($"LOAD MESH group={group} eligible={count} excluded={left} bytes={bytes} retain={retain} ms={1000*(Time.realtimeSinceStartupAsDouble-start):F1}"));
#endif
        }

        internal static void Stamp(string phase){
            if(!enabled)return;
            var now=Time.realtimeSinceStartupAsDouble;
            var work=FieldWork.Read();
            var delta=work.Difference(previous);
            Debug.Log(FormattableString.Invariant($"LOAD phase={phase} t={now:F3} ms={(now-since)*1000:F1} cpuMs={(delta.user+delta.kernel)*.0001:F2} reads={delta.reads} readMiB={delta.readBytes/1048576.0:F2} pageFaults={delta.faults} ramMiB={delta.workingKB/1024.0:F1} os={delta.measured}"));
            previous=work;since=now;
        }
    }
}
