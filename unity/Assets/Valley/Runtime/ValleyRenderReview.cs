using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Exclusive to --time-stages --detail-cpu. Aggregate invocations within a
    // display frame, especially the 36 agents and multiple physics substeps.
    // Categories can nest. A zero includes frames when a method didn't run.
    internal static class ValleyFrameCost
    {
        sealed class Line
        {
            internal int frame=-1,peakFrame,calls,active,over;
            internal double elapsed,peak,step,slowest;
            internal long bytes,stepBytes,peakBytes;
            internal readonly int[] histogram=new int[801]; // 0.05 ms
            internal void Close(){
                if(frame<0)return;
                if(step>peak){peak=step;peakFrame=frame;}
                if(step>=4)over++;
                if(stepBytes>peakBytes)peakBytes=stepBytes;
                histogram[Mathf.Min(800,(int)(step*20+.5))]++;
                active++;
                step=0;
                stepBytes=0;
                frame=-1;
            }
            internal float Quantile(int frames,float q){
                int left=Mathf.CeilToInt(frames*q)-(frames-active);
                for(int i=0;i<histogram.Length;i++)if((left-=histogram[i])<=0)return i*.05f;
                return 40;
            }
        }
        static Dictionary<string,Line> rows;
        static int first;
        internal static bool Enabled=>rows!=null;
        internal static void Start(){
            first=Time.frameCount+60;
            rows=new Dictionary<string,Line>(384);
        }
        internal static void Note(string name,double ms,long allocated){
            if(rows==null||Time.frameCount<first||string.IsNullOrEmpty(name))return;
            if(!rows.TryGetValue(name,out var line))rows[name]=line=new Line();
            int frame=Time.frameCount;
            if(frame!=line.frame){line.Close();line.frame=frame;}
            line.step+=ms;
            line.stepBytes+=allocated;
            line.elapsed+=ms;
            line.bytes+=allocated;
            line.calls++;
            if(ms>line.slowest)line.slowest=ms;
        }
        internal static void Summarize(){
            var data=rows;rows=null;
            if(data==null)return;
            int frames=Mathf.Max(1,Time.frameCount-first+1);
            foreach(var pair in data){
                var line=pair.Value;
                line.Close();
                if(line.peak<.3&&line.bytes<32768&&line.elapsed<5)continue;
                Debug.Log($"FIELDCOST stage={pair.Key.Replace(' ','_')} nf={frames} active={line.active} n={line.calls} total={line.elapsed:F2} avg={line.elapsed/frames:F4} p95={line.Quantile(frames,.95f):F2} p99={line.Quantile(frames,.99f):F2} peak={line.peak:F2} frame={line.peakFrame} single={line.slowest:F2} over4={line.over} bytes={line.bytes} maxB={line.peakBytes}");
            }
        }
        internal readonly struct Scope:System.IDisposable
        {
            readonly double start;
            readonly long memory;
            readonly string label;
            internal Scope(string name){
                label=name;
                memory=Enabled?System.GC.GetAllocatedBytesForCurrentThread():0;
                start=Enabled?Time.realtimeSinceStartupAsDouble:0;
            }
            public void Dispose(){
                if(start==0||!Enabled)return;
                Note(label,(Time.realtimeSinceStartupAsDouble-start)*1000,System.GC.GetAllocatedBytesForCurrentThread()-memory);
            }
        }
    }

    public sealed partial class ValleyTape
    {
        // Developer-only pass isolation. These frozen views are never counted
        // as combat. Keep the same world, tape compositor and player camera.
        internal enum RenderGroup { Reference, Shadows, HalfPixels, Vegetation,
            GroundCover, Distant, Crowns, Stems, Nearby, PerPixelSun, DaylightOff, Stabilise, FieldCrown, LeafShadow, ShadowMesh, Forks, RangeLeaves, SingleShade, End }
        static double Percent(List<double> samples,int p){
            if(samples.Count==0)return -1;
            samples.Sort();
            return samples[(samples.Count-1)*p/100];
        }
        IEnumerator ReviewBrush(string folder)
        {
            var yieldEnd=new WaitForEndOfFrame();
            player.Equipment.Select(1);
            for(int i=0;i<36;i++)yield return null;
            Time.captureDeltaTime=.0001f;
            var crossing=new Vector3(-80.79f,5.41f,-470.26f);
            var mid=new Vector3(-81.57f,5.30f,-473.3f);
            try{
                for(int view=0;view<9;view++){
                    var p=Vector3.Lerp(mid,crossing,(view/3)*.5f);
                    player.Warp(p,295+26*(view%3-1),1.6f);
                    for(int i=0;i<4;i++)yield return null;
                    for(int mode=0;mode<2;mode++){
                        ValleyForest.KeepBrush=mode==0;
                        yield return null;
                        yield return yieldEnd;
                        SaveIndexFrame(folder,$"Brush-{view:D2}-{mode}",null);
                        Debug.Log($"BRUSH view={view} clear={mode} eye={player.view.transform.position:F3} dir={player.view.transform.forward:F3}");
                    }
                }
            }finally{ValleyForest.KeepBrush=false;Time.captureDeltaTime=0;}
            Application.Quit(0);
        }

        IEnumerator ReviewRenderCost(string folder,bool images)
        {
            bool available=FrameTimingManager.IsFeatureEnabled();
            var sample=new FrameTiming[1];
            var gpu=new List<double>(128);
            var intervals=new List<double>(128);
            var present=new List<double>(128);
            var main=new List<double>(128);
            var view=player.view;
            var awake=new WaitForEndOfFrame();
            float baselineScale=pipeline.renderScale,baselineShadow=pipeline.shadowDistance;
            float step=Time.captureDeltaTime;
            int priorCount=QualitySettings.vSyncCount,priorRate=Application.targetFrameRate;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            var point=new Vector3(-78.61f,4.94f,-477.63f);
            var tests=new[]{RenderGroup.Reference,RenderGroup.Shadows,RenderGroup.HalfPixels,
                RenderGroup.Vegetation,RenderGroup.GroundCover,RenderGroup.Distant,
                RenderGroup.Crowns,RenderGroup.Stems,RenderGroup.Nearby,RenderGroup.Stabilise,RenderGroup.End};
            var glare=new[]{RenderGroup.Reference,RenderGroup.PerPixelSun,RenderGroup.DaylightOff,
                RenderGroup.Stabilise,RenderGroup.PerPixelSun,RenderGroup.End};
            if(ValleyForest.compareCanopy){
                // Mirrored test order to limit clock and temperature bias. The old
                // and new views share the same camera and frozen simulation.
                glare=tests=new[]{RenderGroup.Reference,RenderGroup.FieldCrown,RenderGroup.LeafShadow,
                    RenderGroup.ShadowMesh,RenderGroup.Stabilise,RenderGroup.ShadowMesh,
                    RenderGroup.LeafShadow,RenderGroup.FieldCrown,RenderGroup.End};
            }
            using var polys=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render,"Triangles Count",2);
            using var calls=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render,"Draw Calls Count",2);
            if(ValleyForest.compareReach)
                glare=tests=new[]{RenderGroup.Reference,RenderGroup.RangeLeaves,RenderGroup.Stabilise,RenderGroup.RangeLeaves,RenderGroup.End};
            if(ValleyForest.compareShade)
                glare=tests=new[]{RenderGroup.Reference,RenderGroup.SingleShade,RenderGroup.Stabilise,RenderGroup.SingleShade,RenderGroup.End};
            if(ValleyForest.compareFans)
                glare=tests=new[]{RenderGroup.Reference,RenderGroup.Forks,RenderGroup.Stabilise,RenderGroup.Forks,RenderGroup.End};
            bool valid=true;
            try{
                player.Warp(point,311,1.5f);
                for(int j=0;j<30;j++)yield return null;
                // Leave deltaTime positive for anything using a derivative.
                Time.captureDeltaTime=.00005f;
                for(int scene=0;scene<3;scene++){
                    player.Warp(point,scene==0?311:scene==1?136:303,scene==0?1.5f:scene==1?-4f:-41);
                    for(int j=0;j<6;j++)yield return null;
                    var at=view.transform.position;
                    foreach(var test in scene==2?glare:tests){
                        pipeline.renderScale=test==RenderGroup.HalfPixels?baselineScale*.7071f:baselineScale;
                        pipeline.shadowDistance=test==RenderGroup.Shadows?0:baselineShadow;
                        ValleyForest.RenderProbe=test;
                        ValleyForest.ReportTrees=test==RenderGroup.SingleShade||test==RenderGroup.RangeLeaves||test==RenderGroup.Reference||test==RenderGroup.Forks||
                            (ValleyForest.compareCanopy&&test==RenderGroup.FieldCrown);
                        gpu.Clear();intervals.Clear();present.Clear();main.Clear();
                        ulong priorStamp=0;
                        double prior=Time.realtimeSinceStartupAsDouble;
                        for(int j=0;j<144;j++){
                            if(available)FrameTimingManager.CaptureFrameTimings();
                            if(ValleyForest.compareFans&&test==RenderGroup.Forks&&j==26)ValleyForest.ReportTrees=true;
                            yield return awake;
                            double now=Time.realtimeSinceStartupAsDouble;
                            if(j>=32){
                                intervals.Add((now-prior)*1000);
                                if(available&&FrameTimingManager.GetLatestTimings(1,sample)>0&&sample[0].frameStartTimestamp>priorStamp){
                                    var t=sample[0];priorStamp=t.frameStartTimestamp;
                                    if(t.gpuFrameTime>0)gpu.Add(t.gpuFrameTime);
                                    if(t.cpuMainThreadFrameTime>0)main.Add(t.cpuMainThreadFrameTime);
                                    if(t.cpuMainThreadPresentWaitTime>=0)present.Add(t.cpuMainThreadPresentWaitTime);
                                }
                            }
                            prior=now;
                        }
                        float drift=Vector3.Distance(at,view.transform.position);
                        valid&=drift<.16f&&view.enabled;
                        Debug.Log($"PASS-CHECK view={scene} without={test} drift={drift:F3} location={view.transform.position:F2} frames={intervals.Count} median={Percent(intervals,50):F2} p95={Percent(intervals,95):F2} gpuN={gpu.Count} gpu50={Percent(gpu,50):F2} gpu95={Percent(gpu,95):F2} main50={Percent(main,50):F2} wait={Percent(present,50):F2} triangles={(polys.Valid?polys.LastValue:0)} calls={(calls.Valid?calls.LastValue:0)}");
                        if(images||test==RenderGroup.Reference||test==RenderGroup.End)
                            SaveIndexFrame(folder,$"Render-{scene}-{test}",null);
                    }
                }
            }finally{
                ValleyForest.ReportTrees=false;
                ValleyForest.RenderProbe=RenderGroup.Reference;
                pipeline.renderScale=baselineScale;
                pipeline.shadowDistance=baselineShadow;
                Application.targetFrameRate=priorRate;
                QualitySettings.vSyncCount=priorCount;
                Time.captureDeltaTime=step;
            }
            Debug.Log($"PASS-CHECK complete valid={valid} timing={available}");
            Application.Quit(valid?0:1);
        }
    }
}
