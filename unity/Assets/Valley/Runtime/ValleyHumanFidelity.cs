using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyNajin
    {
        // Diagnostic only. Sample the rendered locks after all three
        // additive shapes, not just the lookup point used by the solver.
        internal bool InspectWindLocks(Mesh sample,int tick,out float drift){
            drift=0;
            if(!sideHair||!sideHair.enabled||!sideHair.gameObject.activeInHierarchy)return false;
            var src=sideHair.sharedMesh;
            if(!src||!src.isReadable||src.blendShapeCount<4)return false;
            var rest=src.vertices;
            var colors=src.colors;
            sideHair.BakeMesh(sample,true);
            var posed=sample.vertices;
            if(posed.Length!=rest.Length||colors.Length!=rest.Length)return false;
            drift=sideHair.GetBlendShapeWeight(1);
            bool ok=true;
            for(int side=-1;side<=1;side+=2){
                int n=0;
                var centre=Vector3.zero;
                for(int i=0;i<rest.Length;i++){
                    var p=rest[i];
                    if(p.x*side<=.070f||Mathf.Abs(p.y-1.20f)>=.010f||p.z<.015f||colors[i].g<=colors[i].r)continue;
                    n++;centre+=posed[i];
                }
                if(n<3)return false;
                centre=sideHair.transform.TransformPoint(centre/n);
                int arm=side<0?3:5;
                var shoulder=bones[arm].position;
                var axis=bones[arm+1].position-shoulder;
                float t=Mathf.Clamp01(Vector3.Dot(centre-shoulder,axis)/Mathf.Max(.00001f,axis.sqrMagnitude));
                float mm=Vector3.Distance(centre,shoulder+axis*t)*1000;
                float clearance=sideHair.GetBlendShapeWeight(src.blendShapeCount-(side<0?2:1));
                var local=bones[2].InverseTransformPoint(centre);
                ok&=float.IsFinite(mm)&&mm>0&&float.IsFinite(clearance)&&float.IsFinite(drift);
                Debug.Log($"HUMAN LOCK tick={tick} side={side} vertices={n} headLocal={local:F4} armAxisMm={mm:F3} trail={sideHair.GetBlendShapeWeight(0):F2} cross={drift:F2} clearance={clearance:F2}");
            }
            return ok;
        }
    }

    // Review only. Sample the animated body and shorts mesh near both
    // knees, including the temporarily masked first-person skin.
    internal sealed class ValleyKneeCheck : System.IDisposable
    {
        readonly Mesh posed=new Mesh();
        readonly List<Vector3> vertices=new();
        readonly List<SkinnedMeshRenderer> skins=new();
        readonly Transform[] joints;
        internal int samples;
        internal float ring=float.PositiveInfinity,spoke=float.PositiveInfinity,thumb=float.PositiveInfinity;
        internal Vector3 deepest;
        internal ValleyKneeCheck(ValleyNajin player){
            joints=player.LabJoints;
            foreach(string name in new[]{"Najin body","Najin shorts"}){
                var part=player.FieldBody.Find(name);
                if(part)skins.AddRange(part.GetComponentsInChildren<SkinnedMeshRenderer>(true));
            }
        }
        public void Dispose(){Object.Destroy(posed);}
        internal void Measure(ValleyHouseArmor car,ValleyHands.Chain a,ValleyHands.Chain b){
            var left=joints[8].position;
            var right=joints[10].position;
            var mat=car.helm.worldToLocalMatrix;
            float scale=car.helm.lossyScale.y;
            var ta=a.DigitPad(4);var tb=b.DigitPad(4);
            foreach(var skin in skins){
                if(!skin||!skin.sharedMesh)continue;
                // TransformPoint below applies the full hierarchy scale exactly once.
                skin.BakeMesh(posed,true);
                posed.GetVertices(vertices);
                var world=skin.transform.localToWorldMatrix;
                foreach(var v in vertices){
                    var p=world.MultiplyPoint3x4(v);
                    if((p-left).sqrMagnitude>.011f&&(p-right).sqrMagnitude>.011f)continue;
                    samples++;
                    var q=mat.MultiplyPoint3x4(p);
                    float d=Mathf.Sqrt(q.x*q.x+q.y*q.y)-.209f;
                    float gap=(Mathf.Sqrt(d*d+q.z*q.z)-.036f)*scale;
                    if(gap<ring){ring=gap;deepest=p;}
                    // Conservative spoke box without its small bevel.
                    var c=new Vector3(Mathf.Abs(q.x)-.2115f,Mathf.Abs(q.y)-.0215f,Mathf.Abs(q.z)-.023f);
                    float sd=Vector3.Max(c,Vector3.zero).magnitude+Mathf.Min(0,Mathf.Max(c.x,Mathf.Max(c.y,c.z)));
                    spoke=Mathf.Min(spoke,sd*scale);
                    thumb=Mathf.Min(thumb,Mathf.Min((p-ta).magnitude,(p-tb).magnitude)-.006f);
                }
            }
        }
        internal bool Report(){
            bool ok=samples>0&&ring>=-.002f&&thumb>=-.002f&&spoke>=-.002f;
            Debug.Log($"SCOUT KNEE samples={samples} rimMm={ring*1000:F2} spokeMm={spoke*1000:F2} thumbMm={thumb*1000:F2} closest={deepest:F4} pass={ok}");
            return ok;
        }
    }

    // Explicit inspector only. Capture the bottom of each actual shoe in
    // ankle space once per costume, rather than assuming a fixed ankle height.
    internal sealed partial class ValleyHumanLab
    {
        static readonly string[] lightNames={"WORLD","DAY","EVENING","INDOOR KEY","OVERCAST"};
        int lightMode;
        Color savedLight;
        float savedPower,savedShadow;
        Quaternion savedDirection;
        internal bool KeyLight(int index){
            if(!sun)return false;
            if(lightMode==index)return true;
            if(lightMode==0){
                savedLight=sun.color;
                savedPower=sun.intensity;
                savedShadow=sun.shadowStrength;
                savedDirection=sun.transform.rotation;
            }
            lightMode=index;
            if(index==0){
                sun.color=savedLight;sun.intensity=savedPower;sun.shadowStrength=savedShadow;
                sun.transform.rotation=savedDirection;
                return true;
            }
            // One directional key for repeatable shade and pigment comparisons.
            // These are test lamps and do not change world time, rain or flooding.
            var axis=index switch{
                1=>new Vector3(-.81f,.38f,.45f),
                2=>new Vector3(.84f,.22f,.34f),
                3=>new Vector3(-.15f,.97f,.21f),
                _=>new Vector3(-.48f,.72f,.45f)
            };
            sun.transform.rotation=Quaternion.LookRotation(-axis);
            sun.color=index switch{
                1=>new Color(1,.925f,.78f),2=>new Color(1,.71f,.29f),
                3=>new Color(1,.86f,.70f),_=>new Color(.71f,.8f,1)
            };
            sun.intensity=index switch{1=>1.76f,2=>1.51f,3=>.76f,_=>.49f};
            sun.shadowStrength=index switch{1=>.89f,2=>.56f,3=>.34f,_=>.24f};
            return true;
        }
        void InspectLight(){
            int mode=GUILayout.SelectionGrid(lightMode,lightNames,3);
            if(mode!=lightMode)KeyLight(mode);
        }
        void Command(KeyCode key){
            switch(key){
                case KeyCode.Space:paused=!paused;break;
                case KeyCode.F2:controls=!controls;break;
                case KeyCode.RightArrow:
                    paused=true;Seek(Mathf.Min(ends[clip]-1,Mathf.Floor(frame)+1));break;
                case KeyCode.LeftArrow:
                    paused=true;Seek(Mathf.Max(starts[clip],Mathf.Ceil(frame)-1));break;
            }
        }
        void TickClock(float dt){
            if(paused)return;
            frame+=dt*(clip<3?60:30)*speeds[rate];
            if(frame>=ends[clip]){
                if(loop)frame=starts[clip]+Mathf.Repeat(frame-starts[clip],ends[clip]-starts[clip]);
                else{Seek(ends[clip]-1);paused=true;}
            }
        }
        internal bool ReviewKeys(){
            bool ok=true;
            var start=frame;int speed=rate;
            bool wasPaused=paused,cycle=loop,panel=controls;
            try{
                paused=true;Seek(starts[clip]+3.25f);
                Command(KeyCode.RightArrow);ok&=paused&&frame==starts[clip]+4;
                Command(KeyCode.LeftArrow);ok&=paused&&frame==starts[clip]+3;
                Command(KeyCode.F2);ok&=panel!=controls;Command(KeyCode.F2);ok&=panel==controls;
                for(rate=0;rate<speeds.Length;rate++){
                    Seek(starts[clip]);Command(KeyCode.Space);
                    TickClock(1f/(clip<3?60:30));Command(KeyCode.Space);
                    TickClock(.3f);
                    ok&=paused&&Mathf.Abs(frame-starts[clip]-speeds[rate])<.0001f;
                }
                rate=3;paused=false;loop=true;Seek(ends[clip]-.25f);
                TickClock(1f/(clip<3?60:30));ok&=Mathf.Abs(frame-starts[clip]-.75f)<.0001f;
                loop=false;Seek(ends[clip]-1);TickClock(.2f);
                ok&=paused&&frame==ends[clip]-1;
            }finally{frame=start;rate=speed;paused=wasPaused;loop=cycle;controls=panel;}
            Debug.Log($"HUMAN KEYS clip={clip} phase=dispatch rates={speeds.Length} pass={ok}");
            return ok;
        }
        sealed class Outsole
        {
            internal Transform ankle;
            internal readonly Vector3[] markers=new Vector3[12];
            internal readonly Vector3[] points=new Vector3[12],floor=new Vector3[12];
            internal readonly bool[] sampled=new bool[12];
            internal int count,hits;
            internal float gap;
            internal void Capture(Transform joint,Transform shoe)
            {
                ankle=joint;
                count=0;
                if(!joint||!shoe)return;
                var vertices=new List<Vector3>();
                var scratch=new List<Vector3>();
                void Collect(Mesh mesh,Transform space){
                    if(!mesh||!mesh.isReadable)return;
                    mesh.GetVertices(scratch);
                    var transfer=joint.worldToLocalMatrix*space.localToWorldMatrix;
                    foreach(var v in scratch)vertices.Add(transfer.MultiplyPoint3x4(v));
                }
                foreach(var part in shoe.GetComponentsInChildren<MeshFilter>()){
                    if(part.TryGetComponent<MeshRenderer>(out var r)&&r.enabled)Collect(part.sharedMesh,part.transform);
                }
                foreach(var skin in shoe.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    if(!skin.enabled||!skin.sharedMesh)continue;
                    var mesh=new Mesh();
                    try{skin.BakeMesh(mesh,true);Collect(mesh,skin.transform);}
                    finally{Object.Destroy(mesh);}
                }
                if(vertices.Count==0)return;
                var box=new Bounds(vertices[0],Vector3.zero);
                foreach(var v in vertices)box.Encapsulate(v);
                for(int i=0;i<markers.Length;i++)markers[i]=Vector3.one*float.PositiveInfinity;
                var lo=box.min;var hi=box.max;
                foreach(var v in vertices){
                    int x=Mathf.Min(2,(int)(Mathf.InverseLerp(lo.x,hi.x,v.x)*3));
                    int z=Mathf.Min(3,(int)(Mathf.InverseLerp(lo.z,hi.z,v.z)*4));
                    int ix=3*z+x;
                    if(v.y<markers[ix].y)markers[ix]=v;
                }
                for(int i=0;i<markers.Length;i++)
                    if(!float.IsInfinity(markers[i].y))markers[count++]=markers[i];
            }
        }
        readonly Outsole[] shoes={new(),new()};
        readonly RaycastHit[] underFoot=new RaycastHit[16];
        bool shoeDebug;
        void ProbeSoles()
        {
            for(int side=0;side<2;side++){
                var probe=shoes[side];
                var ankle=bones[Actor?11+side*6:19+side];
                if(probe.ankle!=ankle){
                    var shoe=ankle;
                    if(!Actor){
                        rig.ShoeRoots(out var l,out var r);
                        if(FieldUniform.Role==FieldRole.Najin)shoe=side==0?l:r;
                    }
                    probe.Capture(ankle,shoe);
                }
                probe.hits=0;
                probe.gap=float.PositiveInfinity;
                for(int i=0;i<probe.count;i++){
                    var p=ankle.TransformPoint(probe.markers[i]);
                    probe.points[i]=p;
                    int n=Physics.RaycastNonAlloc(p+Vector3.up*.18f,Vector3.down,underFoot,.83f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    float below=float.NegativeInfinity;
                    for(int q=0;q<n;q++){
                        var h=underFoot[q];
                        var tr=h.collider.transform;
                        if(h.normal.y<.55f||tr.IsChildOf(player.transform)||
                           (Actor?tr.IsChildOf(Actor.transform):tr.IsChildOf(rig.FieldBody)))continue;
                        if(h.point.y>below){below=h.point.y;probe.floor[i]=h.point;}
                    }
                    probe.sampled[i]=!float.IsInfinity(below);
                    if(!probe.sampled[i])continue;
                    probe.hits++;
                    probe.gap=Mathf.Min(probe.gap,p.y-below);
                }
            }
        }
        void DrawSoles(){
            foreach(var shoe in shoes)for(int i=0;i<shoe.count;i++){
                if(!shoe.sampled[i])continue;
                var p=shoe.points[i];var floor=shoe.floor[i];
                float y=p.y-floor.y;
                var color=y<-.006f?Color.red:y>.009f?Color.yellow:Color.green;
                Dot(ScreenPoint(p),color,5);
                Link(p,floor,color,1.5f);
            }
        }
        internal void ReadSoles(out Vector2 gaps,out int hitCount,out int support){
            ProbeSoles();
            hitCount=shoes[0].hits+shoes[1].hits;
            gaps=new Vector2(shoes[0].gap,shoes[1].gap);
            support=Actor?(Actor.LabLoaded(0)?1:0)|(Actor.LabLoaded(1)?2:0):rig.ReviewStance;
        }
        internal SkinnedMeshRenderer TrouserSkin=>rig.FieldBody.Find("Najin shorts") is Transform shorts?shorts.GetComponentInChildren<SkinnedMeshRenderer>():null;
        internal Transform[] TrackedJoints=>bones;
    }

    public sealed partial class ValleyTape
    {
        // --human-lab --human-smoke --human-fidelity. Include the frame of
        // the peak so a numerical outlier can be matched to a specific pose.
        // Training-room inspection only. Measure the live skinned cloth, with
        // both positions in the same local units. This includes hem motion.
        sealed class InnerSeam : System.IDisposable
        {
            readonly SkinnedMeshRenderer surface;
            readonly Mesh result=new Mesh();
            readonly List<Vector3> frame=new();
            readonly Vector3[] bind;
            readonly int[] triangles;
            float peak;
            int valid,worst=-1,longEdges,collapsed;
            public InnerSeam(SkinnedMeshRenderer surface){
                this.surface=surface;
                if(!surface||!surface.sharedMesh||!surface.sharedMesh.isReadable)return;
                bind=surface.sharedMesh.vertices;
                triangles=surface.sharedMesh.triangles;
            }
            internal void Read(int tick){
                if(bind==null||!surface||!surface.enabled||!surface.gameObject.activeInHierarchy||surface.forceRenderingOff)return;
                surface.BakeMesh(result,true);
                result.GetVertices(frame);
                if(frame.Count!=bind.Length)return;
                for(int i=0;i<triangles.Length;i++){
                    int a=triangles[i],b=triangles[i%3==2?i-2:i+1];
                    if(a>=b)continue;
                    float before=(bind[b]-bind[a]).sqrMagnitude;
                    if(before<1e-8f)continue;
                    float ratio=(frame[b]-frame[a]).sqrMagnitude/before;
                    if(float.IsNaN(ratio)||float.IsInfinity(ratio))return;
                    if(ratio>peak){peak=ratio;worst=tick;}
                    if(ratio>9)longEdges++;
                    if(ratio<.01f)collapsed++;
                }
                valid++;
            }
            internal bool Report(int pace){
                bool complete=valid==68&&peak>0;
                Debug.Log($"HUMAN SEAM pace={pace} frames={valid} peak={Mathf.Sqrt(peak):F4} frame={worst} stretch3={longEdges} crush10={collapsed} complete={complete}");
                return complete;
            }
            public void Dispose(){Object.Destroy(result);}
        }

        IEnumerator ReviewHumanFidelity(string folder,ValleyHumanLab lab,System.Action<int,bool> finish){
            int photos=0;
            bool pass=true;
            FieldUniform.ReviewDress(0,player);
            var wait=new WaitForEndOfFrame();
            lab.Select(2,1);lab.Focus(1);lab.Turn(27);lab.Seek(0);
            yield return null;yield return wait;
            try{
                var pose=lab.TrackedJoints[2].localRotation;
                for(int mode=1;mode<=4;mode++){
                    pass&=lab.KeyLight(mode);
                    yield return null;yield return wait;
                    float drift=Quaternion.Angle(pose,lab.TrackedJoints[2].localRotation);
                    SaveIndexFrame(folder,$"Human-Light-{mode}",null);photos++;
                    pass&=drift<.1f;
                    Debug.Log($"HUMAN LIGHT preset={mode} poseDegrees={drift:F4}");
                }
            }finally{lab.KeyLight(0);}
            var rows=new StringBuilder("model,pace,frame,stance,points,leftMm,rightMm,joint,angleDeg,speedDegSec,maxSpeedChangeDegSec\n");
            bool slow=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--walk-support")>=0;
            for(int who=0;who<3;who++)for(int pace=1;pace<=((slow&&who==2)?4:2);pace++){
                lab.Select(who,pace>2?1:pace);lab.enhanced=true;lab.Focus(4);lab.Turn(-83);
                lab.InspectionSpeed=pace==3?.90f:pace==4?1.28f:0;
                int doubleContact=0,noContact=0;
                pass&=lab.ReviewKeys();
                var bones=lab.TrackedJoints;
                var previous=new Quaternion[bones.Length];
                var trouser=who<2?lab.Actor.Figure.GetComponentsInChildren<ValleyClothEdge>():null;
                using var probe=who==2?new InnerSeam(lab.TrouserSkin):null;
                int kneePairs=0;
                float seam=0,maxFlex=0;
                var speed=new float[bones.Length];
                float deep=0,gap=0,peak=0,step=0;
                int deepest=-1,fastest=-1,joint=-1,ground=0,valid=0;
                for(int k=0;k<68;k++){
                    lab.Seek(k);
                    yield return null;yield return wait;
                    probe?.Read(k);
                    lab.ReadSoles(out var y,out int n,out int contact);
                    if(pace>2&&k>=2){
                        if(contact==0)noContact++;
                        if(contact==3)doubleContact++;
                        if(k is 10 or 21 or 36){
                            SaveIndexFrame(folder,$"Walk-{pace}-{k}",null);photos++;
                        }
                    }
                    if(who<2&&k>=60){
                        foreach(var piece in trouser){
                            if(piece&&piece.ReviewKnee(out var separation,out var flex)){
                                kneePairs++;seam=Mathf.Max(seam,separation);maxFlex=Mathf.Max(maxFlex,flex);
                            }
                        }
                        if(k==64){SaveIndexFrame(folder,$"Knee-{who}-{pace}",null);photos++;}
                    }else if(who<2&&k==59){lab.Focus(0);lab.Turn(32);}
                    float delta=0,change=0;
                    int channel=-1;
                    for(int i=0;i<bones.Length;i++){
                        if(!bones[i])continue;
                        var q=bones[i].localRotation;
                        float arc=k==0?0:Quaternion.Angle(previous[i],q);
                        float velocity=arc*60;
                        if(k>1)change=Mathf.Max(change,Mathf.Abs(velocity-speed[i]));
                        if(arc>delta){delta=arc;channel=i;}
                        previous[i]=q;speed[i]=velocity;
                    }
                    rows.AppendLine(System.FormattableString.Invariant($"{who},{pace},{k},{contact},{n},{y.x*1000:F3},{y.y*1000:F3},{channel},{delta:F3},{delta*60:F2},{change:F2}"));
                    if(k>1){
                        if(n>=8&&!float.IsInfinity(y.x)&&!float.IsInfinity(y.y))valid++;
                        if(delta>peak){peak=delta;fastest=k;joint=channel;}
                        step=Mathf.Max(step,change);
                        for(int i=0;i<2;i++){
                            if(-y[i]>deep){deep=-y[i];deepest=k;}
                            if((contact&(1<<i))!=0){ground++;gap=Mathf.Max(gap,y[i]);}
                        }
                    }
                    if(k is 6 or 15 or 26 or 44){SaveIndexFrame(folder,$"Sole-{who}-{pace}-{k:D2}",null);photos++;}
                }
                if(who<2){
                    bool aligned=kneePairs>=8&&seam<.5f&&maxFlex>3;
                    pass&=aligned;
                    Debug.Log($"HUMAN KNEE model={who} pace={pace} pairs={kneePairs} offsetMm={seam:F4} peakBend={maxFlex:F2} pass={aligned}");
                }
                if(probe!=null)pass&=probe.Report(pace);
                bool ok=valid==66&&ground>0&&deep<.012f&&gap<.015f&&peak<45;
                if(pace>2){
                    ok&=noContact==0&&doubleContact>0;
                    Debug.Log($"HUMAN WALK pace={pace} mps={lab.InspectionSpeed:F2} airborne={noContact} double={doubleContact} pass={ok}");
                }
                lab.InspectionSpeed=0;
                pass&=ok;
                Debug.Log($"HUMAN SOLE model={who} pace={pace} frames={valid} stance={ground} depthMm={deep*1000:F3} at={deepest} liftMm={gap*1000:F3} angle={peak:F2} joint={joint} frame={fastest} speedChange={step:F2} pass={ok}");
            }
            File.WriteAllText(Path.Combine(folder,"HumanSole.csv"),rows.ToString());
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--hair-motion")>=0){
                var rig=player.GetComponent<ValleyNajin>();
                Vector3? wind=rig.LabWind;
                bool enabledBefore=rig.LabHair;
                var sample=new Mesh();
                float peak=-100,trough=100;
                int valid=0;
                try{
                    lab.Select(2,1);lab.Focus(1);lab.Turn(37);
                    rig.LabHair=true;
                    for(int k=0;k<60;k++){
                        rig.LabWind=rig.FieldBody.TransformDirection(k<2?Vector3.zero:
                            k<17?Vector3.left*7:k<32?Vector3.right*7:k<44?Vector3.back*6:Vector3.zero);
                        lab.Seek(k);
                        yield return null;yield return wait;
                        if(k is not (1 or 16 or 23 or 31 or 43 or 59))continue;
                        if(rig.InspectWindLocks(sample,k,out float drift)){
                            valid++;
                            peak=Mathf.Max(peak,drift);
                            trough=Mathf.Min(trough,drift);
                        }
                        SaveIndexFrame(folder,$"Hair-Wind-{k:D2}",null);photos++;
                    }
                }finally{
                    rig.LabWind=wind;rig.LabHair=enabledBefore;
                    Object.Destroy(sample);
                }
                bool responded=valid==6&&peak>10&&trough< -10;
                Debug.Log($"HUMAN WIND shots={valid} cross={trough:F2}/{peak:F2} pass={responded}");
                pass&=responded;
            }
            if(ValleyCharacterDemo.NaturalPatrol){
                for(int item=1;item<=3;item++){
                    lab.Select(item==2?1:0,0);lab.enhanced=true;
                    var actor=lab.Actor;
                    actor.ReviewKit(item);
                    lab.Focus(item==1?1:item==2?6:7);lab.Turn(item==2?-28:35);
                    float gap=0,bend=0,jump=0,meshGap=float.PositiveInfinity;
                    int hits=0;
                    var wrist=actor.LabJoints[item==2?8:14];
                    Vector3 prior=default;
                    for(int k=0;k<48;k++){
                        lab.Seek(k*2);
                        yield return null;yield return wait;
                        if(k>1)jump=Mathf.Max(jump,Vector3.Distance(prior,wrist.position));
                        prior=wrist.position;
                        if(k>=20&&k<=30&&actor.ReviewPad>=0){
                            gap=Mathf.Max(gap,actor.ReviewPad);
                            bend=Mathf.Max(bend,actor.ReviewWrist);
                            hits++;
                        }
                        if(k==23)meshGap=actor.ReviewKitGap();
                        if(k is 11 or 23 or 37){SaveIndexFrame(folder,$"Rest-{item}-{k:D2}",null);photos++;}
                    }
                    bool ok=hits==11&&gap<3&&meshGap<3&&bend<65&&jump<.115f;
                    pass&=ok;
                    Debug.Log($"HUMAN REST item={item} hold={hits} gapMm={gap:F3} meshMm={meshGap:F3} wristDeg={bend:F2} step={jump:F4} pass={ok}");
                    actor.ReviewAdjust=0;
                }
            }
            finish(photos,pass);
        }
    }
}
