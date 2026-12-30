using System;
using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // Opt-in natural battle or deployment review only. Do not compare
    // simulation-only runs (e.g. a minimized player) with actually drawn frames.
    internal sealed class FieldFrameReport : IDisposable
    {
        // Optional diagnostic lines may otherwise block a measured tick on
        // the user's log volume. Keep errors and warnings on the normal path.
        static FieldFrameReport recording;
        readonly System.Collections.Generic.List<string> trace=new(256);
        readonly bool immediate;
        double traceCost,surfaceCost;
        int traced;
        internal static void Trace(string line){
            var capture=recording;
            if(capture==null){Debug.Log(line);return;}
            capture.traced++;
            if(!capture.immediate){capture.trace.Add(line);return;}
            double at=Time.realtimeSinceStartupAsDouble;
            Debug.Log(line);
            capture.traceCost+=(Time.realtimeSinceStartupAsDouble-at)*1000;
        }

        readonly string folder;
        readonly int round;
        ProfilerRecorder batches,triangles,graphics,main;
        readonly FrameTiming[] wait=new FrameTiming[1];
        bool hardware;
        ulong lastStamp;
        int draws,drawFrame=-1;
        bool stages;
        int renderedViews;
        readonly bool surfacePass;
        RenderTexture surface;
        RenderPipeline.StandardRequest request;
        Camera submitting;
        int lastSurface=-1,surfaceCount,nativeCount;
        // In a background run Windows can skip presentation entirely. Request
        // a real URP render in that case, using the current match camera. This
        // has no IMGUI or swap-chain cost, so keep these measurements separate
        // from normal window and pure simulation reports.
        internal void DrawSurface(Camera camera){
            if(!surfacePass||!camera||!camera.isActiveAndEnabled||camera.targetTexture||
               lastSurface==Time.frameCount||nativeCount>0)return;
            int w=camera.pixelWidth,h=camera.pixelHeight;
            if(w<200||h<200)return;
            lastSurface=Time.frameCount;
            double begin=Time.realtimeSinceStartupAsDouble;
            if(!surface||surface.width!=w||surface.height!=h){
                if(surface)RenderTexture.ReleaseTemporary(surface);
                surface=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                request=new RenderPipeline.StandardRequest{destination=surface};
            }
            var rect=camera.rect;
            float aspect=camera.aspect;
            var previous=RenderTexture.active;
            try{
                submitting=camera;
                camera.rect=new Rect(0,0,1,1);
                camera.aspect=aspect;
                RenderPipeline.SubmitRenderRequest(camera,request);
            }finally{
                submitting=null;
                camera.rect=rect;
                camera.aspect=aspect;
                RenderTexture.active=previous;
                surfaceCost+=(Time.realtimeSinceStartupAsDouble-begin)*1000;
            }
        }
        void SaveSurface(){
            if(!surface)return;
            var active=RenderTexture.active;
            Texture2D snapshot=null;
            try{
                int w=surface.width,h=surface.height;
                RenderTexture.active=surface;
                snapshot=new Texture2D(w,h,TextureFormat.RGB24,false);
                snapshot.ReadPixels(new Rect(0,0,w,h),0,0,false);
                snapshot.Apply(false,false);
                File.WriteAllBytes(Path.Combine(folder,"BattleSurface-"+round+".png"),snapshot.EncodeToPNG());
                Debug.Log($"DISPLAY SURFACE size={w}x{h} draws={surfaceCount} native={nativeCount} overlay=False");
            }finally{
                if(snapshot)UnityEngine.Object.Destroy(snapshot);
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(surface);
                surface=null;
            }
        }
        readonly ValleyRenderInventory inventory;
        FieldWork prior;
        FieldWork[] usage;
        long allocated;
        struct Point{
            internal double dt,cpu,gpu,thread,present,render,traceMs,surfaceMs;
            internal int lines;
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
        internal FieldFrameReport(int id,Camera view,int minutes,bool entry=false){
            round=id;folder=BattleRules.Param("--index-review");
            surfacePass=entry||BattleRules.Has("--frame-surface");
            immediate=BattleRules.Has("--frame-trace-sync");
            recording=this;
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
            if(camera.cameraType!=CameraType.Game||camera.pixelHeight<200)return;
            if(submitting){
                if(camera!=submitting)return;
                surfaceCount++;
            }else{
                if(camera.targetTexture)return;
                nativeCount++;
            }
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
            p.lines=traced;p.traceMs=traceCost;p.surfaceMs=surfaceCost;
            traced=0;traceCost=surfaceCost=0;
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
            if(recording==this)recording=null;
            RenderPipelineManager.endCameraRendering-=Rendered;
            batches.Dispose();triangles.Dispose();graphics.Dispose();main.Dispose();
            if(stages)FieldTrace.StopMatchStages();
            if(trace.Count>0){
                double began=Time.realtimeSinceStartupAsDouble;
                foreach(var line in trace)Debug.Log(line);
                Debug.Log($"DISPLAY delayed trace={trace.Count} writeMs={(Time.realtimeSinceStartupAsDouble-began)*1000:F3}");
                trace.Clear();
            }
            inventory?.Save(folder,round);
            SaveSurface();
            if(size==0){Debug.LogWarning("DISPLAY empty series");return;}
            var ms=new double[size];
            double wall=0,thread=0,cpu=0,gpu=0,dc=0,tr=0;
            int nCpu=0,nGpu=0,nThread=0,nDc=0,nTr=0,miss=0;
            using var log=new StreamWriter(Path.Combine(folder,"Rendering-"+round+".csv"));
            log.WriteLine("frame,seconds,ms,rendered,mainMs,cpuAsyncMs,gpuAsyncMs,drawCalls,triangles,nearest,x,y,z,collections,mainBytes,views"+(usage==null?"":",userMs,kernelMs,mainCycles,readOps,readBytes,pageFaults,residentKB,writeOps,writeBytes")+",presentWaitAsyncMs,renderThreadAsyncMs,traceCount,traceMs,surfaceSubmitMs");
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
                log.WriteLine(FormattableString.Invariant($"{p.frame},{p.time:F3},{p.dt:F4},{(p.drawn?1:0)},{V(p.thread)},{V(p.cpu)},{V(p.gpu)},{V(p.calls)},{V(p.tri)},{p.post},{p.position.x:F3},{p.position.y:F3},{p.position.z:F3},{p.collections},{p.allocated},{p.views}")+(usage==null?"":usage[i].Columns())+","+V(p.present)+","+V(p.render)+","+p.lines+","+V(p.traceMs)+","+V(p.surfaceMs));
            }
            Array.Sort(ms);
            double slowTotal=0;
            int tail=Math.Max(1,(size+99)/100);
            for(int i=size-tail;i<size;i++)slowTotal+=ms[i];
            double P(int percent)=>ms[Math.Clamp((size*percent+99)/100-1,0,size-1)];
            string Mean(double sum,int n)=>n>0?V(sum/n):"NA";
            string speed=draws<size*.95?"insufficient-rendering":FormattableString.Invariant($"fps={size*1000/wall:F2} low1={tail*1000/slowTotal:F2} p50Ms={P(50):F3} p95Ms={P(95):F3} p99Ms={P(99):F3} maxMs={ms[^1]:F3} over50={miss}");
            Debug.Log($"DISPLAY REPORT round={round} frames={size} drawn={draws} {speed} mainMs={Mean(thread,nThread)} cpuMs={Mean(cpu,nCpu)} gpuMs={Mean(gpu,nGpu)} sampled={nCpu}/{nGpu} calls={Mean(dc,nDc)} triangles={Mean(tr,nTr)} peakUnityBytes={heap} peakGfxTrackedBytes={(driver>0?driver.ToString():"NA")} worldSurface={surfaceCount} presentedViews={nativeCount}");
        }
    }
}
