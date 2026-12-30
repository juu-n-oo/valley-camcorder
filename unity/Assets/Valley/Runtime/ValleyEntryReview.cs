using System;
using UnityEngine;
using Unity.Profiling;
using System.Collections;

namespace ValleyCamcorder {
    // Enabled by --match-entry only. Collect the rollout and first 20 active
    // frames in memory. The frame index is the START of each measured span.
    [DefaultExecutionOrder(-30000)]
    public sealed class ValleyEntryReview : MonoBehaviour {
        // Opt-in entry audit only. These scopes use frame timestamps,
        // never reading strings or writing logs inside a behaviour tick.
        static ValleyEntryReview measuring;
        readonly double[] costs=new double[32*10];
        internal readonly struct Timer : IDisposable {
            readonly ValleyEntryReview owner;
            readonly double begun;
            readonly int bucket;
            internal Timer(ValleyEntryReview run,int key){
                owner=run;begun=Now;bucket=(Time.frameCount&31)*10+key;
            }
            public void Dispose(){
                if(!ReferenceEquals(owner,null))owner.costs[bucket]+=Now-begun;
            }
        }
        internal static Timer Measure(int n)=>ReferenceEquals(measuring,null)?default:new Timer(measuring,n);
        string Details(int i){
            int k=(i&31)*10;
            return FormattableString.Invariant($" local={costs[k]:F2} people={costs[k+1]:F2} road={costs[k+2]:F2} env={costs[k+3]:F2} gear={costs[k+4]:F2} exposure={costs[k+5]:F2} audio={costs[k+6]:F2} cicadas={costs[k+7]:F2} cycles={costs[k+8]:F2} targets={costs[k+9]:F2}");
        }
        struct Row {
            internal int frame;
            internal double start,tail,late,render,end,next,strategy,orders,fleet,advance,landing,training;
            internal double main,physics,scripts,draw,present,gc;
            internal int ticks;
            internal double battle,roster,objects,posts,totals,winner;
        }
        readonly Row[] rows=new Row[32];
        int ground=-1;
        FieldFrameReport display;
        ValleyStrategicView field;
        double firstTick;
        Vector3 focus;
        int cameraFrame=-1;
        string lens;
        internal void IncludeView(ValleyStrategicView source,int run){
            field=source;
            firstTick=Now;
            display=new FieldFrameReport(run,field.EntryView,0,true);
            Listen();
        }
        internal void DrawView(){
            if(display==null||!field||cameraFrame==Time.frameCount)return;
            Camera eye=field.EntryView;
            if(!eye)return;
            cameraFrame=Time.frameCount;
            focus=eye.transform.position;
            lens=field.EntrySky?"overview":ground<0?"approach":"deployed";
            display.DrawSurface(eye);
        }
        ProfilerRecorder main,physics,scripts,draw,present,gc;
        ref Row At(int frame)=>ref rows[frame&31];
        // Only present while a diagnostic run is active. Do not log or
        // symbolize a stack while a first-use stall is being measured.
        sealed class Lookup : ResourcesAPI {
            internal struct Read {
                internal string key;
                internal int frame;
                internal double ms;
                internal bool all;
            }
            readonly Read[] reads=new Read[48];
            int count,total;
            void Add(string path,double start,bool many){
                double cost=Now-start;
                total++;
                if(cost<3||count>=reads.Length)return;
                reads[count++]=new Read{key=path,frame=Time.frameCount,ms=cost,all=many};
            }
            protected override UnityEngine.Object Load(string path,Type type) {
                double start=Now;
                var value=base.Load(path,type);
                Add(path,start,false);
                return value;
            }
            protected override UnityEngine.Object[] LoadAll(string path,Type type) {
                double start=Now;
                var value=base.LoadAll(path,type);
                Add(path,start,true);
                return value;
            }
            internal void Report(){
                Debug.Log($"MATCH LOOKUPS total={total} over3={count}");
                for(int i=0;i<count;i++){
                    ref var r=ref reads[i];
                    Debug.Log($"MATCH SLOW RESOURCE frame={r.frame} ms={r.ms:F2} all={r.all} key={r.key}");
                }
                count=total=0;
            }
        }
        internal static void Listen(){
            if(ResourcesAPI.overrideAPI==null)ResourcesAPI.overrideAPI=new Lookup();
        }
        internal static void EndListen(){
            if(ResourcesAPI.overrideAPI is Lookup watch){
                ResourcesAPI.overrideAPI=null;
                watch.Report();
            }
        }
        public void Ground(){ground=Time.frameCount;Listen();}
        internal void Strategy(double first,double rules,double fleet,double advance){
            ref var s=ref At(Time.frameCount);
            s.strategy=(advance-first)*1000;s.orders=(rules-first)*1000;
            s.fleet=(fleet-rules)*1000;s.advance=(advance-fleet)*1000;
        }
        internal void FinishFrame(double begun,double afterRoster){
            ref var r=ref At(Time.frameCount);
            r.roster=(afterRoster-begun)*1000;
            r.battle=(Time.realtimeSinceStartupAsDouble-begun)*1000;
        }
        internal void TickCosts(double begun,double props,double flags,double records){
            ref var r=ref At(Time.frameCount);
            ++r.ticks;r.objects+=(props-begun)*1000;r.posts+=(flags-props)*1000;
            r.totals+=(records-flags)*1000;r.winner+=(Time.realtimeSinceStartupAsDouble-records)*1000;
        }
        internal void Landing(double elapsed){At(Time.frameCount).landing+=elapsed*1000;}
        internal void Training(double elapsed){At(Time.frameCount).training+=elapsed*1000;}
        void Awake(){
            measuring=this;
            main=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",2);
            physics=ProfilerRecorder.StartNew(ProfilerCategory.Physics,"Physics.Simulate",2);
            scripts=ProfilerRecorder.StartNew(ProfilerCategory.Scripts,"BehaviourUpdate",2);
            draw=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Render Thread",2);
            present=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Gfx.WaitForPresentOnGfxThread",2);
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC.Collect",2);
            gameObject.AddComponent<ValleyEntryTail>().owner=this;
            Camera.onPreCull+=RenderStart;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=PipelineStart;
            StartCoroutine(AfterDraw());
        }
        void OnDisable(){
            display?.Dispose();
            display=null;
            if(ReferenceEquals(measuring,this))measuring=null;
            if(!BattleRules.Has("--match-natural")||!BattleRules.Has("--match-patrol"))EndListen();
            Camera.onPreCull-=RenderStart;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=PipelineStart;
            StopAllCoroutines();
            main.Dispose();physics.Dispose();scripts.Dispose();draw.Dispose();present.Dispose();gc.Dispose();
        }
        internal void TailMark(){At(Time.frameCount).tail=Now;}
        void PipelineStart(UnityEngine.Rendering.ScriptableRenderContext context,Camera cam)=>RenderStart(cam);
        void RenderStart(Camera cam){
            ref var row=ref At(Time.frameCount);
            if(row.render==0&&cam&&cam.cameraType==CameraType.Game)row.render=Now;
        }
        IEnumerator AfterDraw(){
            var end=new WaitForEndOfFrame();
            while(enabled){
                yield return end;
                At(Time.frameCount).end=Now;
            }
        }
        static double Now=>Time.realtimeSinceStartupAsDouble*1000;
        static double Cost(ProfilerRecorder p)=>p.Valid&&p.Count>0?p.LastValue/1e6:-1;
        static double Span(double a,double b)=>b>=a&&a>0?b-a:-1;
        void Update(){
            int frame=Time.frameCount;
            double now=Now;
            ref var last=ref At(frame-1);
            if(display!=null&&last.start>0&&last.frame==frame-1){
                display.Sample(now-last.start,last.frame,(float)((last.start-firstTick)*.001),focus,
                    cameraFrame==last.frame?lens:"none");
            }
            last.next=now;last.main=Cost(main);last.scripts=Cost(scripts);last.physics=Cost(physics);
            last.draw=Cost(draw);last.present=Cost(present);last.gc=Cost(gc);
            if(ground>=0&&frame>=ground+21){
                enabled=false;
                for(int i=ground-4;i<frame;i++){
                    ref var r=ref At(i);
                    if(r.frame!=i||r.start==0)continue;
                    Debug.Log(FormattableString.Invariant($"MATCH ENTRY frame={i} offset={i-ground} wall={r.next-r.start:F2} update={Span(r.start,r.late):F2} late={Span(r.late,r.render):F2} draw={Span(r.render,r.end):F2} endToUpdate={Span(r.end,r.next):F2} strategy={r.strategy:F2} rules={r.orders:F2} fleet={r.fleet:F2} advance={r.advance:F2} landing={r.landing:F2} warm={r.training:F2} cpu={r.main:F2} sim={r.physics:F2} scripts={r.scripts:F2} renderThread={r.draw:F2} present={r.present:F2} gc={r.gc:F2} actors={Span(r.start,r.tail):F2} preLate={Span(r.tail,r.late):F2} battle={r.battle:F2} roster={r.roster:F2} ticks={r.ticks} objects={r.objects:F2} posts={r.posts:F2} totals={r.totals:F2} winner={r.winner:F2}{Details(i)}"));
                }
                Destroy(this);
                return;
            }
            Array.Clear(costs,(frame&31)*10,10);
            At(frame)=new Row{frame=frame,start=now};
        }
        void LateUpdate(){At(Time.frameCount).late=Now;}
    }

    public sealed partial class ValleyStrategicView {
        internal ValleyEntryReview EntryTrace;
        internal bool EntrySky=>strategic&&strategic.isActiveAndEnabled;
        internal Camera EntryView=>EntrySky?strategic:player.view;
    }
}
