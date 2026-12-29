using System;
using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // Active solely during --match-natural --frame-report. Do not compare
    // simulation-only runs (e.g. a minimized player) with actually drawn frames.
    internal sealed class FieldFrameReport : IDisposable
    {
        readonly string folder;
        readonly int round;
        ProfilerRecorder batches,triangles,graphics,main;
        readonly FrameTiming[] wait=new FrameTiming[1];
        bool hardware;
        ulong lastStamp;
        int draws,drawFrame=-1;
        bool stages;
        int renderedViews;
        readonly ValleyRenderInventory inventory;
        FieldWork prior;
        FieldWork[] usage;
        long allocated;
        struct Point{
            internal double dt,cpu,gpu,thread,present,render;
            internal long calls,tri;
            internal int frame,collections,views;
            internal long allocated;
            internal string post;
            internal float time;
            internal Vector3 position;
            internal bool drawn;
        }
        Point[] data;
        int size;
        long heap,driver;
        readonly double start;
        internal FieldFrameReport(int id,Camera view,int minutes){
            round=id;folder=BattleRules.Param("--index-review");
            stages=BattleRules.Has("--match-stages");
            if(stages)FieldTrace.StartMatchStages();
            allocated=GC.GetAllocatedBytesForCurrentThread();
            start=Time.realtimeSinceStartupAsDouble;
            data=new Point[Math.Clamp((minutes*60+45)*95,4096,180000)];
            if(BattleRules.Has("--os-work")){
                prior=FieldWork.Read();
                if(prior.measured)usage=new FieldWork[data.Length];
                Debug.Log($"DISPLAY local process counters enabled={usage!=null}");
            }
            if(BattleRules.Has("--draw-census"))inventory=new ValleyRenderInventory();
            hardware=FrameTimingManager.IsFeatureEnabled();
            batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",4);
            triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",4);
            graphics=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Gfx Used Memory",4);
            main=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",4);
            RenderPipelineManager.endCameraRendering+=Rendered;
            Debug.Log($"DISPLAY START round={id} timing={hardware} graphics={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} viewport={view.pixelWidth}x{view.pixelHeight} window={Screen.width}x{Screen.height} sinceStartup={start:F3}s allocatedBytes={Profiler.GetTotalAllocatedMemoryLong()}");
        }
        void Rendered(ScriptableRenderContext context,Camera camera){
            renderedViews++;
            if(camera.cameraType!=CameraType.Game||camera.targetTexture||camera.pixelHeight<200)return;
            drawFrame=Time.frameCount;
            if(inventory!=null)inventory.view=camera;
        }
        static long Read(ProfilerRecorder recorder)=>recorder.Valid&&recorder.Count>0?recorder.LastValue:-1;
        internal void Sample(double ms,int frame,float t,Vector3 loc,string post){
            if(size==data.Length)Array.Resize(ref data,size*2);
            if(usage!=null){
                if(size==usage.Length)Array.Resize(ref usage,data.Length);
                var now=FieldWork.Read();
                usage[size]=now.Difference(prior);
                prior=now;
            }
            ref Point p=ref data[size++];
            p.dt=ms;p.time=t;p.position=loc;p.post=post;p.frame=frame;
            p.drawn=drawFrame==frame||drawFrame==Time.frameCount;
            if(p.drawn)draws++;
            p.calls=Read(batches);p.tri=Read(triangles);
            p.views=renderedViews;renderedViews=0;
            p.collections=GC.CollectionCount(0);
            long total=GC.GetAllocatedBytesForCurrentThread();
            p.allocated=total-allocated;allocated=total;
            p.thread=Read(main)*1e-6;
            if(hardware){
                FrameTimingManager.CaptureFrameTimings();
                if(FrameTimingManager.GetLatestTimings(1,wait)>0&&wait[0].frameStartTimestamp>lastStamp){
                    lastStamp=wait[0].frameStartTimestamp;
                    p.cpu=wait[0].cpuFrameTime;
                    p.gpu=wait[0].gpuFrameTime;
                    p.present=wait[0].cpuMainThreadPresentWaitTime;
                    p.render=wait[0].cpuRenderThreadFrameTime;
                }
            }
            inventory?.Sample(t,frame,p.calls,p.tri);
            if(size%90==1){
                heap=Math.Max(heap,Profiler.GetTotalAllocatedMemoryLong());
                driver=Math.Max(driver,Read(graphics));
            }
        }
        public void Dispose(){
            RenderPipelineManager.endCameraRendering-=Rendered;
            batches.Dispose();triangles.Dispose();graphics.Dispose();main.Dispose();
            if(stages)FieldTrace.StopMatchStages();
            inventory?.Save(folder,round);
            if(size==0){Debug.LogWarning("DISPLAY empty series");return;}
            var ms=new double[size];
            double wall=0,thread=0,cpu=0,gpu=0,dc=0,tr=0;
            int nCpu=0,nGpu=0,nThread=0,nDc=0,nTr=0,miss=0;
            using var log=new StreamWriter(Path.Combine(folder,"Rendering-"+round+".csv"));
            log.WriteLine("frame,seconds,ms,rendered,mainMs,cpuAsyncMs,gpuAsyncMs,drawCalls,triangles,nearest,x,y,z,collections,mainBytes,views"+(usage==null?"":",userMs,kernelMs,mainCycles,readOps,readBytes,pageFaults,residentKB")+",presentWaitAsyncMs,renderThreadAsyncMs");
            string V(double value)=>value>0?value.ToString("F4",CultureInfo.InvariantCulture):"";
            for(int i=0;i<size;i++){
                ref Point p=ref data[i];
                ms[i]=p.dt;wall+=p.dt;
                if(p.dt>50)miss++;
                if(p.thread>0){thread+=p.thread;nThread++;}
                if(p.cpu>0){cpu+=p.cpu;nCpu++;}
                if(p.gpu>0){gpu+=p.gpu;nGpu++;}
                if(p.calls>0){dc+=p.calls;nDc++;}
                if(p.tri>0){tr+=p.tri;nTr++;}
                log.WriteLine(FormattableString.Invariant($"{p.frame},{p.time:F3},{p.dt:F4},{(p.drawn?1:0)},{V(p.thread)},{V(p.cpu)},{V(p.gpu)},{V(p.calls)},{V(p.tri)},{p.post},{p.position.x:F3},{p.position.y:F3},{p.position.z:F3},{p.collections},{p.allocated},{p.views}")+(usage==null?"":usage[i].Columns())+","+V(p.present)+","+V(p.render));
            }
            Array.Sort(ms);
            double slowTotal=0;
            int tail=Math.Max(1,(size+99)/100);
            for(int i=size-tail;i<size;i++)slowTotal+=ms[i];
            double P(int percent)=>ms[Math.Clamp((size*percent+99)/100-1,0,size-1)];
            string Mean(double sum,int n)=>n>0?V(sum/n):"NA";
            string speed=draws<size*.95?"insufficient-rendering":FormattableString.Invariant($"fps={size*1000/wall:F2} low1={tail*1000/slowTotal:F2} p50Ms={P(50):F3} p95Ms={P(95):F3} p99Ms={P(99):F3} maxMs={ms[^1]:F3} over50={miss}");
            Debug.Log($"DISPLAY REPORT round={round} frames={size} drawn={draws} {speed} mainMs={Mean(thread,nThread)} cpuMs={Mean(cpu,nCpu)} gpuMs={Mean(gpu,nGpu)} sampled={nCpu}/{nGpu} calls={Mean(dc,nDc)} triangles={Mean(tr,nTr)} peakUnityBytes={heap} peakGfxTrackedBytes={(driver>0?driver.ToString():"NA")}");
        }
    }
}
