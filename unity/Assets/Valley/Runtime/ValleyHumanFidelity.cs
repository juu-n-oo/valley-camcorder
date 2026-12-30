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
        internal ValleyBoardingProbe.LockProbe InspectShoulders()=>new(parts);
        internal bool InspectWindLocks(Mesh sample,int tick,ValleyBoardingProbe.LockProbe probe,out float drift){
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
            // Measure baked strand edges as well as the mean sample point.
            // Duplicated edges count once per incident triangle here.
            int edges=0,stretched=0,crushed=0;
            float peak=0,low=float.PositiveInfinity;
            int first=-1,last=-1;
            bool Moving(int i){
                var p=rest[i];
                return colors[i].g>colors[i].r&&p.y<1.4f&&Mathf.Abs(p.x)>.070f&&p.z>.015f;
            }
            void Edge(int a,int b){
                if(!Moving(a)&&!Moving(b))return;
                float span=(rest[a]-rest[b]).sqrMagnitude;
                if(span<=.00012f*.00012f)return;
                float ratio=Mathf.Sqrt((posed[a]-posed[b]).sqrMagnitude/span);
                if(ratio>peak){peak=ratio;first=a;last=b;}
                low=Mathf.Min(low,ratio);
                if(ratio>=3)stretched++;
                if(ratio<.33f)crushed++;
                edges++;
            }
            var index=src.triangles;
            for(int t=0;t<index.Length;t+=3){
                Edge(index[t],index[t+1]);Edge(index[t+1],index[t+2]);Edge(index[t+2],index[t]);
            }
            Debug.Log($"HUMAN HAIR-EDGE tick={tick} edges={edges} peak={peak:F4} shortest={low:F4} from={first} to={last} stretch3={stretched} crush33={crushed}");
            bool ok=edges>0&&float.IsFinite(peak+low);
            if(probe!=null)ok&=probe.Read(tick,bones[2],sideHair.transform,rest,colors,index,posed);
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
            // Retain the original 3 by 4 grid as a separate measurement.
            // A rolled sole can rest on a raised toe that never wins a cell.
            static readonly float[] pitchDegrees={-18,-11,-6,-3,-1,-.75f,.75f,1,4,8,12,14,16,18,22,27,31,35,42,54,68};
            const int gridSize=12;
            internal Transform ankle,source;
            internal Vector3[] localSurface=System.Array.Empty<Vector3>();
            internal Vector3[] worldSurface=System.Array.Empty<Vector3>();
            internal readonly Vector3[] markers=new Vector3[gridSize+pitchDegrees.Length];
            internal readonly Vector3[] points=new Vector3[gridSize+pitchDegrees.Length],floor=new Vector3[gridSize+pitchDegrees.Length];
            internal readonly bool[] sampled=new bool[gridSize+pitchDegrees.Length];
            internal readonly Vector3[] normal=new Vector3[gridSize+pitchDegrees.Length];
            internal readonly Collider[] ground=new Collider[gridSize+pitchDegrees.Length];
            internal int count,grid,hits,rollHits;
            internal float gap,rolling;
            internal void Capture(Transform joint,Transform shoe)
            {
                ankle=joint;source=shoe;
                count=grid=0;
                localSurface=worldSurface=System.Array.Empty<Vector3>();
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
                localSurface=vertices.ToArray();
                worldSurface=new Vector3[vertices.Count];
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
                for(int i=0;i<gridSize;i++)
                    if(!float.IsInfinity(markers[i].y))markers[count++]=markers[i];
                grid=count;
                foreach(float pitch in pitchDegrees){
                    // Choose actual vertices of the displayed shoe, independently
                    // of the compact sole approximation used by the animation.
                    float angle=pitch*Mathf.Deg2Rad;
                    float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
                    float low=float.PositiveInfinity;
                    Vector3 point=default;
                    foreach(var v in vertices){
                        float y=c*v.y-s*v.z;
                        if(y<low){low=y;point=v;}
                    }
                    int j=0;
                    while(j<count&&markers[j]!=point)j++;
                    if(j==count)markers[count++]=point;
                }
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
                var shoe=ankle;
                if(!Actor&&FieldUniform.Role==FieldRole.Najin){
                    rig.ShoeRoots(out var l,out var r);
                    shoe=side==0?l:r;
                }
                if(probe.ankle!=ankle||probe.source!=shoe)probe.Capture(ankle,shoe);
                probe.hits=probe.rollHits=0;
                probe.gap=probe.rolling=float.PositiveInfinity;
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
                        if(h.point.y>below){
                            below=h.point.y;probe.floor[i]=h.point;
                            probe.normal[i]=h.normal;probe.ground[i]=h.collider;
                        }
                    }
                    probe.sampled[i]=!float.IsInfinity(below);
                    if(!probe.sampled[i])continue;
                    if(i<probe.grid){
                        probe.hits++;
                        probe.gap=Mathf.Min(probe.gap,p.y-below);
                    }
                    probe.rollHits++;
                    probe.rolling=Mathf.Min(probe.rolling,p.y-below);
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
        // Reuse the rays taken by ReadSoles after posing. Track a material
        // point relative to its own surface. Switching from heel to toe is
        // not a slip, and a planted ankle alone does not prove traction.
        internal sealed class SoleContactTrace
        {
            struct Touch
            {
                internal Collider floor;
                internal Vector3 start,previous;
                internal float depth;
            }
            Touch[] past;
            Transform ankle,source;
            internal int bearing,common,marker;
            internal float pitch,bank,yaw,flex,contactZ,forward,lateral,travel,excursion;
            internal void Sample(ValleyHumanLab lab,int side,bool support,Vector3 knee,Vector3 course)
            {
                var sole=lab.shoes[side];
                if(past==null||ankle!=sole.ankle||source!=sole.source){
                    ankle=sole.ankle;source=sole.source;
                    past=new Touch[sole.markers.Length];
                }
                bearing=common=0;marker=-1;
                forward=lateral=travel=excursion=float.NaN;
                pitch=bank=yaw=flex=contactZ=float.NaN;
                int low=-1;
                float gap=float.PositiveInfinity,best=float.PositiveInfinity;
                for(int i=0;i<sole.count;i++){
                    var prior=past[i];
                    past[i]=default;
                    if(!sole.sampled[i]||!sole.ground[i])continue;
                    var p=sole.points[i];
                    var n=sole.normal[i];
                    var collider=sole.ground[i];
                    var surface=collider.transform;
                    float height=Vector3.Dot(p-sole.floor[i],n);
                    if(height<gap){gap=height;low=i;}
                    // Restrict both frames to rays at the contact patch,
                    // excluding both distant and deeply sunk material.
                    float error=Mathf.Abs(height);
                    if(error>.003f||p.y-sole.floor[i].y>sole.rolling+.003f)continue;
                    ++bearing;
                    if(!support)continue;
                    var local=surface.InverseTransformPoint(p);
                    past[i]=new Touch{floor=collider,start=local,previous=local,depth=error};
                    if(prior.floor!=collider)continue;
                    ++common;
                    past[i].start=prior.start;
                    var span=Vector3.ProjectOnPlane(p-surface.TransformPoint(prior.start),n);
                    float spanMm=span.magnitude*1000;
                    excursion=common==1?spanMm:Mathf.Max(excursion,spanMm);
                    float score=Mathf.Max(error,prior.depth);
                    if(score>=best)continue;
                    best=score;marker=i;
                    var step=Vector3.ProjectOnPlane(p-surface.TransformPoint(prior.previous),n);
                    var tangent=Vector3.ProjectOnPlane(course,n).normalized;
                    travel=step.magnitude*1000;
                    forward=Vector3.Dot(step,tangent)*1000;
                    lateral=Vector3.Dot(step,Vector3.Cross(n,tangent))*1000;
                }
                if(low<0||!ankle)return;
                var normal=sole.normal[low];
                var toe=ankle.forward;
                var level=Vector3.ProjectOnPlane(toe,normal);
                pitch=Mathf.Atan2(-Vector3.Dot(toe,normal),level.magnitude)*Mathf.Rad2Deg;
                bank=Mathf.Atan2(Vector3.Dot(ankle.right,normal),Vector3.Dot(ankle.up,normal))*Mathf.Rad2Deg;
                yaw=Vector3.SignedAngle(Vector3.ProjectOnPlane(course,normal),level,normal);
                var shin=knee-ankle.position;
                flex=Mathf.Atan2(Vector3.Dot(shin,toe),Vector3.Dot(shin,ankle.up))*Mathf.Rad2Deg;
                contactZ=Vector3.Dot(sole.points[low]-ankle.position,toe)*1000;
            }
        }

        // Inspector only. Compare the actual displayed shoes in the same
        // frame. Positive projection gaps prove separation, negative ones
        // are conservative candidates for a closer look. Calf clearance
        // uses a tapered envelope along the opposite ankle-knee segment.
        internal Vector3 ShoeSpacing(Vector3 forward,Vector3 leftKnee,Vector3 rightKnee){
            var left=shoes[0];var right=shoes[1];
            float Calf(Outsole shoe,Transform other,Vector3 knee){
                var lower=other.position;
                var line=knee-lower;
                float inv=1/Mathf.Max(1e-9f,line.sqrMagnitude);
                var origin=shoe.ankle.localToWorldMatrix;
                float gap=float.PositiveInfinity;
                for(int i=0;i<shoe.localSurface.Length;i++){
                    var point=origin.MultiplyPoint3x4(shoe.localSurface[i]);
                    shoe.worldSurface[i]=point;
                    var delta=point-lower;
                    float u=Mathf.Clamp01(Vector3.Dot(delta,line)*inv);
                    float radius=Mathf.Lerp(.025f,.044f,Mathf.Min(1,u*1.65f));
                    gap=Mathf.Min(gap,(delta-u*line).magnitude-radius);
                }
                return gap;
            }
            if(left.localSurface.Length==0||right.localSurface.Length==0)return Vector3.one*float.NaN;
            float l=Calf(left,right.ankle,rightKnee);
            float r=Calf(right,left.ankle,leftKnee);
            float gap=float.NegativeInfinity;
            void Check(Vector3 axis){
                if(axis.sqrMagnitude<.00001f)return;
                axis.Normalize();
                float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
                float a=lo,b=hi;
                foreach(var p in left.worldSurface){
                    float v=Vector3.Dot(p,axis);
                    lo=Mathf.Min(lo,v);hi=Mathf.Max(hi,v);
                }
                foreach(var p in right.worldSurface){
                    float v=Vector3.Dot(p,axis);
                    a=Mathf.Min(a,v);b=Mathf.Max(b,v);
                }
                gap=Mathf.Max(gap,Mathf.Max(a-hi,lo-b));
            }
            var across=Vector3.Cross(Vector3.up,forward);
            var line=right.ankle.position-left.ankle.position;
            Check(across);Check(forward);Check(Vector3.up);Check(line);
            if(gap<.006f){
                Check(left.ankle.up);Check(right.ankle.up);
                Check(left.ankle.forward);Check(right.ankle.forward);
                Check(Vector3.ProjectOnPlane(line,forward));
                Check(Vector3.ProjectOnPlane(line,Vector3.up));
            }
            return new Vector3(gap,l,r)*1000;
        }
        internal Vector2 RollingSoles=>new(shoes[0].rolling,shoes[1].rolling);
        internal int RollingSamples=>shoes[0].rollHits+shoes[1].rollHits;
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
        // Inspect one stationary face across gaze and blink states. This reads
        // the renderer's parameters; the saved frames check the resulting ink.
        IEnumerator ReviewFixation(string folder,ValleyHumanLab lab,System.Action<int,bool> finish)
        {
            var hero=player.GetComponent<ValleyNajin>();
            var face=hero?hero.Face:null;
            var target=face?face.GetComponent<Renderer>():null;
            if(!target||face.CurrentExpression!="neutral"){
                Debug.LogError("HUMAN EYE missing neutral face");finish(0,false);yield break;
            }
            var before=new MaterialPropertyBlock();
            var sample=new MaterialPropertyBlock();
            target.GetPropertyBlock(before,0);
            bool blinking=face.IsBlinking;
            bool held=hero.FaceReviewOverride;
            var previous=before.GetVector("_Gaze");
            var response=before.GetVector("_FaceResponse");
            var wait=new WaitForEndOfFrame();
            int count=0;
            bool pass=true;
            try{
                hero.FaceReviewOverride=true;
                var states=new (string id,Vector2 gaze,float lid,float yaw)[]{
                    ("centre",Vector2.zero,0,0),
                    ("left",Vector2.left,0,0),("right",Vector2.right,0,0),
                    ("up",Vector2.up,0,0),("down",Vector2.down,0,0),
                    ("closing",Vector2.zero,.5f,0),("closed",Vector2.zero,1,0),
                    ("reopen",Vector2.zero,0,0),("profile",Vector2.zero,0,86)
                };
                foreach(var state in states){
                    lab.Turn(state.yaw);lab.Focus(1);
                    bool closed=state.lid>.84f;
                    bool applied=face.SetBlink(closed);
                    var value=response;value.x=state.lid;
                    face.SetGaze(state.gaze,value);
                    yield return null;yield return wait;
                    target.GetPropertyBlock(sample,0);
                    var sent=sample.GetVector("_Gaze");
                    var expected=new Vector4(state.gaze.x,state.gaze.y,closed?0:1,1);
                    applied&=target.gameObject.activeInHierarchy&&target.enabled&&face.IsBlinking==closed&&
                        (sent-expected).sqrMagnitude<1e-6f&&(sample.GetVector("_FaceResponse")-value).sqrMagnitude<1e-6f;
                    pass&=applied;
                    Debug.Log($"HUMAN EYE {state.id} gaze={sent:F3} lid={value.x:F3} pass={applied}");
                    SaveIndexFrame(folder,"Eye-"+state.id,null);count++;
                }
            }finally{
                face.SetBlink(blinking);
                face.SetGaze(new Vector2(previous.x,previous.y),response);
                target.SetPropertyBlock(before,0);
                hero.FaceReviewOverride=held;
                lab.Turn(95);
            }
            finish(count,pass);
        }

        struct RollingSoleReview
        {
            float gap,depth,delta;
            int loaded,liftTick,lowTick;
            bool invalid;
            internal void Read(Vector2 coarse,Vector2 rolled,int mask,int tick)
            {
                for(int i=0;i<2;i++){
                    invalid|=!float.IsFinite(rolled[i])||rolled[i]>coarse[i]+.00001f;
                    if(-rolled[i]>depth){depth=-rolled[i];lowTick=tick;}
                    if((mask&(1<<i))==0)continue;
                    loaded++;
                    if(rolled[i]>gap){gap=rolled[i];liftTick=tick;}
                    delta=Mathf.Max(delta,coarse[i]-rolled[i]);
                }
            }
            internal bool Report(string tag)
            {
                bool ok=loaded>0&&!invalid&&gap<.015f&&depth<.012f;
                Debug.Log($"{tag} support={loaded} liftMm={gap*1000:F3} liftTick={liftTick} depthMm={depth*1000:F3} depthTick={lowTick} extraReachMm={delta*1000:F3} pass={ok}");
                return ok;
            }
        }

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
            readonly bool compare;
            readonly List<Vector3> control;
            readonly StringBuilder samples;
            readonly Transform[] rig;
            readonly Matrix4x4[] inverseBind;
            readonly int trail=-1,lateral=-1;
            readonly int left=-1,right=-1;
            int paired,worked,rawCrush,rawLong,saved,added,at=-1,edgeA,edgeB;
            float rawPeak,low=float.MaxValue,rawLow=float.MaxValue,drive;
            public InnerSeam(SkinnedMeshRenderer surface,StringBuilder samples){
                this.surface=surface;
                this.samples=samples;
                compare=samples!=null;
                if(!surface||!surface.sharedMesh||!surface.sharedMesh.isReadable)return;
                bind=surface.sharedMesh.vertices;
                triangles=surface.sharedMesh.triangles;
                if(!compare)return;
                left=surface.sharedMesh.GetBlendShapeIndex(ValleyNajinAssets.FoldLeft);
                right=surface.sharedMesh.GetBlendShapeIndex(ValleyNajinAssets.FoldRight);
                control=new List<Vector3>(bind.Length);
                rig=surface.bones;inverseBind=surface.sharedMesh.bindposes;
                trail=surface.sharedMesh.GetBlendShapeIndex("Fabric trail");
                lateral=surface.sharedMesh.GetBlendShapeIndex("Fabric lateral");
                if(samples.Length==0){
                    samples.Append("pace,tick,trail,lateral,foldL,foldR,rawCrush,crush,saved,added,rawMin,min,rawA,rawB,a,b");
                    foreach(var part in new[]{"pelvis","left","right"})
                        for(int i=0;i<3;i++)for(int j=0;j<4;j++)samples.Append($",{part}{i}{j}");
                    samples.AppendLine();
                }
            }
            // Retain the actual cloth-space pose for replay. The two leg
            // pivots can shift laterally under a turning pelvis. A sagittal
            // angle alone cannot reproduce those compressed stitches.
            bool WritePose(){
                if(rig.Length<10||inverseBind.Length<10||!rig[0]||!rig[7]||!rig[9])return false;
                var model=surface.transform.worldToLocalMatrix;
                void Matrix(int k){
                    var skin=model*rig[k].localToWorldMatrix*inverseBind[k];
                    for(int i=0;i<3;i++)for(int j=0;j<4;j++)
                        samples.Append(',').Append(skin[i,j].ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                }
                Matrix(0);Matrix(7);Matrix(9);samples.AppendLine();
                return true;
            }
            // Read the identical joint and wind pose with just the fold
            // weights zeroed. Restore both before any render or other probe.
            bool ReadControl(){
                if(left<0||right<0)return false;
                float a=surface.GetBlendShapeWeight(left),b=surface.GetBlendShapeWeight(right);
                drive=Mathf.Max(drive,Mathf.Max(a,b));
                if(a<=0&&b<=0)return false;
                try{
                    surface.SetBlendShapeWeight(left,0);surface.SetBlendShapeWeight(right,0);
                    surface.BakeMesh(result,true);result.GetVertices(control);
                    worked++;
                    return true;
                }finally{
                    surface.SetBlendShapeWeight(left,a);surface.SetBlendShapeWeight(right,b);
                }
            }
            internal void Read(int pace,int tick){
                if(bind==null||!surface||!surface.enabled||!surface.gameObject.activeInHierarchy||surface.forceRenderingOff)return;
                surface.BakeMesh(result,true);
                result.GetVertices(frame);
                if(frame.Count!=bind.Length)return;
                bool active=compare&&ReadControl();
                if(active&&control.Count!=bind.Length)return;
                int startRaw=rawCrush,startCrush=collapsed,startSaved=saved,startAdded=added;
                float oldMin=float.MaxValue,newMin=float.MaxValue;
                int rawA=-1,rawB=-1,newA=-1,newB=-1;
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
                    if(!compare)continue;
                    float old=active?(control[b]-control[a]).sqrMagnitude/before:ratio;
                    if(float.IsNaN(old)||float.IsInfinity(old))return;
                    if(old>9)rawLong++;
                    if(old<.01f){rawCrush++;if(ratio>=.01f)saved++;}
                    else if(ratio<.01f)added++;
                    rawPeak=Mathf.Max(rawPeak,old);rawLow=Mathf.Min(rawLow,old);
                    if(ratio<low){low=ratio;at=tick;edgeA=a;edgeB=b;}
                    if(old<oldMin){oldMin=old;rawA=a;rawB=b;}
                    if(ratio<newMin){newMin=ratio;newA=a;newB=b;}
                }
                valid++;
                if(!compare||left<0||right<0||trail<0||lateral<0||newA<0)return;
                float Weight(int shape)=>surface.GetBlendShapeWeight(shape)*.01f;
                samples.Append(System.FormattableString.Invariant($"{pace},{tick},{Weight(trail):R},{Weight(lateral):R},{Weight(left):R},{Weight(right):R},{rawCrush-startRaw},{collapsed-startCrush},{saved-startSaved},{added-startAdded},{Mathf.Sqrt(oldMin):R},{Mathf.Sqrt(newMin):R},{rawA},{rawB},{newA},{newB}"));
                if(WritePose())paired++;
                else samples.AppendLine();
            }
            internal bool Report(int pace){
                bool complete=valid==68&&peak>0;
                Debug.Log($"HUMAN SEAM pace={pace} frames={valid} peak={Mathf.Sqrt(peak):F4} frame={worst} stretch3={longEdges} crush10={collapsed} complete={complete}");
                if(compare){
                    bool measured=paired==valid&&complete&&at>=0;
                    bool ok=measured&&collapsed<=rawCrush&&longEdges<=rawLong;
                    string point=at<0?"missing":((bind[edgeA]+bind[edgeB])*.5f).ToString("F4");
                    Debug.Log($"HUMAN FOLD pace={pace} pairs={paired} active={worked} drive={drive:F1} rawCrush={rawCrush} crush={collapsed} saved={saved} added={added} rawPeak={Mathf.Sqrt(rawPeak):F4} peak={Mathf.Sqrt(peak):F4} rawLow={Mathf.Sqrt(rawLow):F4} low={Mathf.Sqrt(low):F4} frame={at} edge={edgeA},{edgeB} centre={point} measured={measured} pass={ok}");
                    complete&=ok;
                }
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
            var rows=new StringBuilder("model,pace,frame,stance,points,leftMm,rightMm,joint,angleDeg,speedDegSec,maxSpeedChangeDegSec,bodyMaxDeg,bodyJoint,ponytailMaxDeg,ponytailJoint,labRebased,rollLeftMm,rollRightMm,rollPoints\n");
            bool slow=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--walk-support")>=0;
            bool folds=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--hip-fold")>=0;
            var foldRows=folds?new StringBuilder(160000):null;
            for(int who=0;who<3;who++)for(int pace=1;pace<=((slow&&who==2)?4:2);pace++){
                lab.Select(who,pace>2?1:pace);lab.enhanced=true;lab.Focus(4);lab.Turn(-83);
                lab.InspectionSpeed=pace==3?.90f:pace==4?1.28f:0;
                int doubleContact=0,noContact=0;
                pass&=lab.ReviewKeys();
                var bones=lab.TrackedJoints;
                var movementRig=who==2?player.GetComponent<ValleyNajin>():null;
                var previous=new Quaternion[bones.Length];
                var trouser=who<2?lab.Actor.Figure.GetComponentsInChildren<ValleyClothEdge>():null;
                using var probe=who==2?new InnerSeam(lab.TrouserSkin,foldRows):null;
                int kneePairs=0;
                float seam=0,maxFlex=0;
                var speed=new float[bones.Length];
                float deep=0,gap=0,peak=0,step=0;
                var roll=new RollingSoleReview();
                int deepest=-1,fastest=-1,joint=-1,ground=0,valid=0;
                for(int k=0;k<68;k++){
                    lab.Seek(k);
                    yield return null;yield return wait;
                    probe?.Read(pace,k);
                    lab.ReadSoles(out var y,out int n,out int contact);
                    var rolled=lab.RollingSoles;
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
                        if(k==64){
                            SaveIndexFrame(folder,$"Knee-{who}-{pace}",null);photos++;
                            if(folds&&pace==2){
                                // Revisit this exact tick on the following
                                // render. Both the hem displacement and the
                                // shader wave phase must survive a pause.
                                var still=new List<(ValleyClothEdge edge,Vector4 hem,float clock)>();
                                foreach(var piece in trouser)
                                    if(piece&&piece.ReadClock(out var savedHem,out float savedClock))still.Add((piece,savedHem,savedClock));
                                lab.Seek(k);
                                yield return null;yield return wait;
                                float shift=0,phase=0;
                                bool same=still.Count>=4;
                                foreach(var item in still){
                                    if(!item.edge||!item.edge.ReadClock(out var hem,out float clock)){same=false;continue;}
                                    shift=Mathf.Max(shift,Vector4.Distance(hem,item.hem)*1000);
                                    phase=Mathf.Max(phase,Mathf.Abs(clock-item.clock));
                                }
                                same&=shift<.001f&&phase<.00001f;
                                pass&=same;
                                Debug.Log($"HUMAN CLOTH-HOLD subject={who} edges={still.Count} shiftMm={shift:F5} clockDelta={phase:F6} pass={same}");
                            }
                        }
                    }else if(who<2&&k==59){lab.Focus(0);lab.Turn(32);}
                    float delta=0,change=0,bodyArc=0,tailArc=0;
                    int channel=-1,bodyBone=-1,tailBone=-1;
                    for(int i=0;i<bones.Length;i++){
                        if(!bones[i])continue;
                        var q=bones[i].localRotation;
                        float arc=k==0?0:Quaternion.Angle(previous[i],q);
                        float velocity=arc*60;
                        if(k>1)change=Mathf.Max(change,Mathf.Abs(velocity-speed[i]));
                        if(arc>delta){delta=arc;channel=i;}
                        if(who==2&&i>=11&&i<=14){
                            if(arc>tailArc){tailArc=arc;tailBone=i;}
                        }else if(arc>bodyArc){bodyArc=arc;bodyBone=i;}
                        previous[i]=q;speed[i]=velocity;
                    }
                    rows.AppendLine(System.FormattableString.Invariant($"{who},{pace},{k},{contact},{n},{y.x*1000:F3},{y.y*1000:F3},{channel},{delta:F3},{delta*60:F2},{change:F2},{bodyArc:F3},{bodyBone},{tailArc:F3},{tailBone},{(movementRig&&movementRig.LabRebased?1:0)},{rolled.x*1000:F3},{rolled.y*1000:F3},{lab.RollingSamples}"));
                    if(k>1){
                        roll.Read(y,rolled,contact,k);
                        if(n>=8&&!float.IsInfinity(y.x)&&!float.IsInfinity(y.y))valid++;
                        if(delta>peak){peak=delta;fastest=k;joint=channel;}
                        step=Mathf.Max(step,change);
                        for(int i=0;i<2;i++){
                            if(-y[i]>deep){deep=-y[i];deepest=k;}
                            if((contact&(1<<i))!=0){ground++;gap=Mathf.Max(gap,y[i]);}
                        }
                    }
                    if(k is 6 or 15 or 26 or 44){SaveIndexFrame(folder,$"Sole-{who}-{pace}-{k:D2}",null);photos++;}
                    if(folds&&who==2){
                        if(k==45||k==55){lab.Focus(0);lab.Turn(k==45?38:-60);}
                        if(k is 51 or 64){SaveIndexFrame(folder,$"Stride-{pace}-{k:D2}",null);photos++;}
                    }
                }
                if(who<2){
                    bool aligned=kneePairs>=8&&seam<.5f&&maxFlex>3;
                    pass&=aligned;
                    Debug.Log($"HUMAN KNEE model={who} pace={pace} pairs={kneePairs} offsetMm={seam:F4} peakBend={maxFlex:F2} pass={aligned}");
                }
                if(probe!=null)pass&=probe.Report(pace);
                bool ok=valid==66&&ground>0&&deep<.012f&&gap<.015f&&peak<45;
                ok&=roll.Report($"HUMAN ROLL model={who} pace={pace}");
                if(pace>2){
                    ok&=noContact==0&&doubleContact>0;
                    Debug.Log($"HUMAN WALK pace={pace} mps={lab.InspectionSpeed:F2} airborne={noContact} double={doubleContact} pass={ok}");
                }
                lab.InspectionSpeed=0;
                pass&=ok;
                Debug.Log($"HUMAN SOLE model={who} pace={pace} frames={valid} stance={ground} depthMm={deep*1000:F3} at={deepest} liftMm={gap*1000:F3} angle={peak:F2} joint={joint} frame={fastest} speedChange={step:F2} pass={ok}");
            }
            File.WriteAllText(Path.Combine(folder,"HumanSole.csv"),rows.ToString());
            if(folds)File.WriteAllText(Path.Combine(folder,"StrideFold.csv"),foldRows.ToString());
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--hair-motion")>=0){
                var rig=player.GetComponent<ValleyNajin>();
                Vector3? wind=rig.LabWind;
                bool enabledBefore=rig.LabHair;
                var sample=new Mesh();
                using var probe=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--lock-fit")>=0?
                    rig.InspectShoulders():null;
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
                        if(rig.InspectWindLocks(sample,k,probe,out float drift)){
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
                probe?.Save(folder);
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
