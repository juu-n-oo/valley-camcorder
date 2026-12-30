using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace ValleyCamcorder
{
    // Only driven by the explicit human inspector. Both routes retain normal
    // contact queries, controller sweeps, acceleration and live pose updates.
    public sealed partial class ValleyPlayer
    {
        internal void ResetGradeClock()
        {
            FootClock=stepSpan=0;
            DriveContacts=false;
        }
    }

    public sealed partial class ValleyNajin
    {
        internal bool inspectingStride;
        internal void GradeFrame(float dt)
        {
            ReviewStepSeconds=dt;
            ApplyFrame();
        }
    }

    internal sealed partial class ValleyCharacterDemo
    {
        internal void StartGrade(Vector3 at,Quaternion rotation)
        {
            body.SetPositionAndRotation(at,rotation);
            groundGrade=default;
            patrolVelocity=Vector3.zero;
            momentum=default;
            runningLoad=runningLoadRate=Vector2.zero;
            previousSpeed=runBlend=locomotionWeight=gait=restClock=0;
            footSupport[0]=footSupport[1]=default;
            leftToe=rightToe=default;
            soleRise[0]=soleRise[1]=0;
            refillDelay=100;
            stepSpan=StepSpanTarget(0);
        }
        internal bool GradeSliding=>momentum.Sliding;
        internal void WalkGrade(Vector3 velocity,float dt)=>AdvancePatrol(dt,velocity);
    }

    internal sealed partial class ValleyHumanLab
    {
        const float GradeDt=1/60f;
        bool gradePilot,gradeReference,gradeCarry;
        int gradePace;
        Vector3 gradeCourse;
        internal bool GradeMoving;
        internal Transform GradeRoot=>Actor?Actor.Figure:rig.FieldBody;
        internal ValleyGrade Grade=>Actor?Actor.groundGrade:player.groundGrade;
        internal Vector2 GradeRelease=>Actor?Actor.reviewToeShift:rig.ReviewToeShift*ValleyNajin.ChildScale;
        internal Vector2 GradeLift=>Actor?Actor.reviewKneeLift:Vector2.zero;
        internal bool GradeSliding=>Actor?Actor.GradeSliding:player.momentum.Sliding;

        internal float GradePhase=>Actor?Actor.LabGait:Mathf.Repeat(rig.ReviewPhase/(Mathf.PI*2),1);
        internal void EquipStride(int who){
            // Keep the active third-person gun solve. The inspector still
            // drives its single late update after the controller, at 60 Hz.
            Focus(0);elevation=3;distance=1.95f;
            gradeCarry=false;
            if(Actor){Actor.ArmForMatch();return;}
            rig.inspectingStride=true;
            rig.enabled=true;
            player.Equipment.PresentationRoot.gameObject.SetActive(true);
            int slot=who==2?23:who==3?2:7;
            player.gadgets[1]=slot;
            player.Equipment.Select(slot);
        }
        internal bool StrideEquipped=>Actor?
            Actor.FieldGun&&Actor.FieldGun.gameObject.activeInHierarchy:
            player.FitThirdPersonShot&&player.Equipment.Visible&&
            player.Equipment.WeaponRoot&&player.Equipment.WeaponRoot.gameObject.activeInHierarchy&&
            Mathf.Abs(player.Equipment.PresentationRoot.localScale.y)>.1f&&
            player.hands.CurrentLeft?.frame.gameObject.activeInHierarchy==true&&
            player.hands.CurrentRight?.frame.gameObject.activeInHierarchy==true;
        internal void StartGrade(int subject,int motion,Vector3 at,Vector3 direction,bool reference,bool carry=false)
        {
            // Player.Update normally restores the previous third-person
            // presentation before changing kit or driving the next step.
            rig.RestoreDisplay();
            gradeReference=reference;
            gradeCarry=carry;
            gradePace=motion;
            gradeCourse=direction;
            GradeMoving=false;
            gradePilot=true;gradeSeconds=0;
            enhanced=true;
            // Start with a fresh pair of sleeves and shoes for each subject.
            if(Actor){Actor.gameObject.SetActive(false);Destroy(Actor.gameObject);Actor=null;}
            FieldUniform.ReviewDress(Mathf.Max(0,subject-2)*3+(carry&&subject>=3?1:0),player);
            Select(Mathf.Min(2,subject),motion==3?1:motion,carry);
            var facing=Quaternion.LookRotation(direction);
            if(Actor){
                player.Warp(at-facing*Vector3.right*4,0);
                Actor.StartGrade(at,facing);
            }else{
                player.Warp(at,facing.eulerAngles.y);
                player.ResetGradeClock();
            }
            Turn(86);Focus(0);elevation=3;
            if(carry){Turn(137);distance=1.36f;elevation=9;}
        }
        void WalkGrade()
        {
            double start=Time.realtimeSinceStartupAsDouble;
            if(Actor){
                Actor.groundGrade.HoldLevelPitch=gradeReference;
                float speed=gradePace==2?3.25f:1.28f;
                Actor.WalkGrade(GradeMoving?gradeCourse*speed:Vector3.zero,GradeDt);
            }else{
                rig.RestoreDisplay();
                player.CombatBoundary.Reset();
                player.ReviewEndurance();
                var input=new ValleyPlayer.Controls{
                    run=gradePace==2,
                    move=GradeMoving?Vector2.up*(gradePace==2?1:gradePace==3?1.28f/2.75f:2.4f/2.75f):Vector2.zero
                };
                player.Step(GradeDt,input);
                player.groundGrade.HoldLevelPitch=gradeReference;
            }
            PoseMs=(Time.realtimeSinceStartupAsDouble-start)*1000;
        }
    }

    // Capture the matrices and actual material overrides for independent
    // offline overlap tests. No renderer readback in normal gameplay.
    internal sealed partial class ValleyClothEdge
    {
        internal static StringBuilder WaistTrace(){
            var rows=new StringBuilder("tag,tick,pattern,wide,time");
            foreach(string field in new[]{"hem","jointX","jointZ","centre"})
                for(int i=0;i<4;i++)rows.Append(',').Append(field).Append(i);
            foreach(string field in new[]{"waist","left","right"})
                for(int row=0;row<3;row++)for(int col=0;col<4;col++)
                    rows.Append(',').Append(field).Append(row).Append(col);
            return rows.AppendLine();
        }
        internal bool RecordWaist(StringBuilder rows,string tag,int tick){
            if(!belt||!leftLeg||!rightLeg||!wasBound||!surface||boundFrame!=Time.frameCount)return false;
            surface.GetPropertyBlock(block);
            var axis=block.GetVector(JointCentre);
            if(axis.w>-.9999f)return false;
            rows.Append(tag).Append(',').Append(tick).Append(',').Append(pattern).Append(',').Append(broad?1:0);
            bool finite=true;
            void Number(float v){
                finite&=float.IsFinite(v);
                rows.Append(',').Append(v.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
            }
            void Vector(Vector4 v){Number(v.x);Number(v.y);Number(v.z);Number(v.w);}
            var matrix=transform.localToWorldMatrix;
            void Inverse(Transform bone){
                var inv=bone.worldToLocalMatrix*matrix;
                for(int row=0;row<3;row++)for(int col=0;col<4;col++)Number(inv[row,col]);
            }
            float clock=block.GetFloat(ClockId);
            Number(clock>0?clock-1:Time.time);
            Vector(block.GetVector(HemId));Vector(block.GetVector(JointX));Vector(block.GetVector(JointZ));Vector(axis);
            Inverse(belt);Inverse(leftLeg);Inverse(rightLeg);
            rows.AppendLine();
            return finite;
        }
    }

    public sealed partial class ValleyTape
    {
        // Select a real, traversable stretch of the current map. Search both
        // directions and the width of the footprints. Reject ledges, roofs,
        // water and obstacles between the side camera and the measured path.
        bool GradeRoute(out Vector3 centre,out Vector3 uphill,bool flat=false)
        {
            centre=uphill=Vector3.zero;
            float best=float.NegativeInfinity;
            var map=player.world.Map;
            var anchors=new[]{new Vector3(7.88f,8.36f,-578.13f),ValleyManifest.Point(map.spawn)};
            const int layers=Physics.DefaultRaycastLayers;
            const QueryTriggerInteraction noTriggers=QueryTriggerInteraction.Ignore;
            foreach(var anchor in anchors){
                for(int i=0;i<1250;i++){
                    float a=i*2.399963f,r=i*.037f;
                    var above=anchor+new Vector3(Mathf.Sin(a)*r,12,Mathf.Cos(a)*r);
                    if(!Physics.Raycast(above,Vector3.down,out var h,29,layers,noTriggers))continue;
                    float angle=Vector3.Angle(Vector3.up,h.normal);
                    if((flat?angle>1.5f:angle<8||angle>17.5f)||!map.Walkable(h.point)||map.RiverAbove(h.point))continue;
                    var direction=flat?Vector3.forward:-Vector3.ProjectOnPlane(h.normal,Vector3.up).normalized;
                    var right=Vector3.Cross(Vector3.up,direction);
                    var basis=Quaternion.LookRotation(Vector3.ProjectOnPlane(direction,h.normal),h.normal);
                    if(Physics.CheckBox(h.point+h.normal*.92f,new Vector3(.42f,.76f,2.84f),basis,layers,noTriggers))continue;
                    float error=0;
                    bool clear=true;
                    for(int step=-11;step<=11&&clear;step++){
                        var middle=h.point+direction*(step*.23f);
                        middle.y=h.point.y-Vector3.Dot(middle-h.point,h.normal)/h.normal.y;
                        for(int side=-1;side<=1;side++){
                            var at=middle+right*(side*.13f);
                            if(!Physics.Raycast(at+Vector3.up*.33f,Vector3.down,out var ground,.7f,layers,noTriggers)||
                                !map.Walkable(ground.point)||map.RiverAbove(ground.point)||
                                Vector3.Dot(ground.normal,h.normal)<.993f||
                                Mathf.Abs(ground.point.y-at.y)>.052f){clear=false;break;}
                            error=Mathf.Max(error,Mathf.Abs(ground.point.y-at.y));
                        }
                        if(clear&&step%3==0&&Physics.Raycast(middle+Vector3.up*.55f,right,1.95f,layers,noTriggers))clear=false;
                        if(clear&&step%3==0&&Physics.Raycast(middle+Vector3.up*.55f,-right,1.95f,layers,noTriggers))clear=false;
                    }
                    float score=16-Mathf.Abs((flat?0:15.5f)-angle)-error*110;
                    if(!clear||score<=best)continue;
                    centre=h.point;uphill=direction;best=score;
                    if(score>15.55f)break;
                }
                if(best>=13)break;
            }
            Debug.Log($"GRADE ROUTE centre={centre:F3} uphill={uphill:F4} score={best:F2}");
            return uphill.sqrMagnitude>.99f;
        }

        static bool GradeTransitions()
        {
            bool pass=true;
            var course=new Vector3(.6f,0,.8f);
            var across=Vector3.Cross(Vector3.up,course);
            var normal=(Vector3.up-.27f*course).normalized;
            foreach(int hz in new[]{30,60,120}){
                float dt=1f/hz;
                var grade=new ValleyGrade();
                for(int i=0;i<hz;i++)grade.Follow(course*dt*3,dt,normal,true);
                pass&=grade.Up>.8f&&grade.Pace(course)<1&&grade.Pace(-course)==1;
                float peak=1;
                for(int i=0;i<2*hz;i++){
                    grade.Follow(-course*dt*3,dt,normal,true);
                    peak=Mathf.Max(peak,grade.Pace(-course));
                }
                float steady=grade.Pace(-course);
                pass&=grade.Down>.8f&&steady>1&&peak>steady+.03f&&peak<=1.156f&&grade.Drop(-course*dt*3)>0;
                Debug.Log($"GRADE BRAKE hz={hz} peak={peak:F4} settled={steady:F4}");
                for(int i=0;i<hz;i++)grade.Follow(across*dt*3,dt,normal,true);
                pass&=grade.Weight<.001f;
                for(int i=0;i<hz;i++)grade.Follow(course*dt*3,dt,normal,true);
                for(int i=0;i<hz;i++)grade.Follow(Vector3.zero,dt,normal,true);
                pass&=grade.Weight<.001f&&grade.Pace(Vector3.zero)==1;
                grade.Follow(course*dt,dt,normal,true);
                grade.Follow(course*dt,dt,normal,false);
                pass&=grade.Weight==0;
                // On stairs only the actual successive rises should count.
                for(int i=0;i<hz;i++){
                    float rise=(i+1)*5/hz>i*5/hz?.11f:0;
                    grade.Follow(course*dt*2+Vector3.up*rise,dt,Vector3.up,true,true);
                }
                pass&=grade.Up>.25f;
                grade.Follow(course*2,dt,normal,true);
                pass&=grade.Weight==0&&grade.Pace(course)==1;
            }
            Debug.Log($"GRADE TRANSITIONS rates=30,60,120 reverse=true traverse=true stop=true airborne=true pass={pass}");
            return pass;
        }

        static float GradeKnee(Transform[] bones,bool hero,int side)
        {
            int thigh=hero?7+2*side:9+6*side;
            var knee=bones[thigh+1].position;
            var ankle=bones[hero?19+side:thigh+2].position;
            return Vector3.Angle(knee-bones[thigh].position,ankle-knee);
        }

        // Sample the actual posed mesh at the same frames as the inspection
        // photographs. Position continuity alone misses the original folded
        // section, whose inner wall turned towards the centre of the leg.
        static bool GradeThigh(Transform body,string tag,int tick)
        {
            foreach(var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                var mesh=skin.sharedMesh;
                if(!mesh||!mesh.name.StartsWith("ValleyMesh-0-52",System.StringComparison.Ordinal))continue;
                var bones=skin.bones;
                if(bones.Length<11||!bones[7]||!bones[8]||!bones[9]||!bones[10])break;
                var pose=new Mesh();
                try{
                    skin.BakeMesh(pose,true);
                    var live=pose.vertices;
                    var bind=mesh.vertices;
                    var tri=mesh.triangles;
                    if(live.Length!=bind.Length)break;
                    // Derive each axis from its rigid band in the same bake.
                    // The character has a uniform authoring scale below the
                    // player root. Do not apply it a second time to a pivot.
                    Vector3 left=default,right=default;
                    int nl=0,nr=0;
                    for(int v=0;v<bind.Length;v++){
                        var p=bind[v];
                        if(p.y<=.623f||p.y>=.644f)continue;
                        if(p.x<0){left+=live[v];nl++;}
                        else{right+=live[v];nr++;}
                    }
                    if(nl==0||nr==0)break;
                    left/=nl;right/=nr;
                    Vector3 Axis(int i)=>skin.transform.InverseTransformDirection(bones[i].position-bones[i+1].position).normalized;
                    var leftAxis=Axis(7);var rightAxis=Axis(9);
                    int leftCount=0,rightCount=0,inward=0;
                    float least=1,minArea=1;
                    for(int i=0;i<tri.Length;i+=3){
                        int a=tri[i],b=tri[i+1],c=tri[i+2];
                        var centre=(bind[a]+bind[b]+bind[c])/3;
                        if(centre.y<=.548f||centre.y>=.622f)continue;
                        bool l=centre.x<0;
                        if(l)leftCount++;else rightCount++;
                        var axis=l?leftAxis:rightAxis;
                        var radial=(live[a]+live[b]+live[c])/3-(l?left:right);
                        radial-=axis*Vector3.Dot(radial,axis);
                        var normal=Vector3.Cross(live[b]-live[a],live[c]-live[a]);
                        float area=normal.magnitude;
                        float rest=Vector3.Cross(bind[b]-bind[a],bind[c]-bind[a]).magnitude;
                        float dot=Vector3.Dot(normal,radial)/Mathf.Max(1e-13f,area*radial.magnitude);
                        if(!(dot>0))inward++;
                        least=Mathf.Min(least,dot);
                        minArea=Mathf.Min(minArea,area/Mathf.Max(1e-12f,rest));
                    }
                    bool ok=leftCount>1000&&rightCount>1000&&inward==0&&minArea>.1f&&float.IsFinite(least+minArea);
                    Debug.Log($"GRADE THIGH {tag} tick={tick} left={leftCount} right={rightCount} inward={inward} minDot={least:F4} minArea={minArea:F4} pass={ok}");
                    return ok;
                }finally{
                    UnityEngine.Object.Destroy(pose);
                }
            }
            Debug.LogError($"GRADE THIGH {tag} tick={tick} missing mesh or hip joints pass=False");
            return false;
        }

        // --grade-landing checks both knees after rendering, including
        // acceleration and touchdown. On the short-sleeved player profiles
        // also measure the real forearm section against each hand socket.
        sealed class GradeClothing
        {
            readonly ValleyClothEdge[] edges;
            readonly bool uniform;
            readonly ValleyUniformArms arms;
            readonly Mesh[] models=new Mesh[2];
            readonly Vector3[][] rings=new Vector3[2][];
            readonly Vector3[] centres=new Vector3[2];
            readonly MaterialPropertyBlock sleevePaint=new();
            int waists,knees,wrists,skinSamples,missingKnee=-1,missingWrist=-1,kneePeak=-1,wristPeak=-1;
            float gap,flex,centreError,radiusError;
            internal GradeClothing(Transform body,bool worn){
                edges=body.GetComponentsInChildren<ValleyClothEdge>();
                uniform=worn;
                if(worn)arms=body.GetComponentInChildren<ValleyUniformArms>();
            }
            readonly Vector3[] cuffEdge=new Vector3[24];
            int cuffSamples,cuffContacts,tiltTick=-1;
            float cuffTilt,cuffGap,deepest,leastDepth=float.PositiveInfinity,leastCover=float.PositiveInfinity;
            bool Cuff(int side,Transform socket,MeshFilter part,Mesh mesh,int tick){
                if(!part.TryGetComponent<MeshRenderer>(out var cloth)||!cloth.enabled||cloth.forceRenderingOff)return false;
                cloth.GetPropertyBlock(sleevePaint);
                if(Mathf.Abs(sleevePaint.GetFloat("_PlayerWrist")-1)>.01f)return false;
                if(models[side]!=mesh){
                    var lip=System.Array.FindAll(mesh.vertices,p=>Mathf.Abs(p.y+.299f)<.00001f);
                    if(lip.Length!=24)return false;
                    System.Array.Sort(lip,(a,b)=>Mathf.Atan2(a.z,a.x).CompareTo(Mathf.Atan2(b.z,b.x)));
                    rings[side]=lip;models[side]=mesh;
                }
                // Reproduce SchoolInk's wind on the turned-in edge. The
                // terminal ring is at the hem minimum so its weight is 1.
                var hem=sleevePaint.GetVector("_Hem");
                float clock=sleevePaint.GetFloat("_HemClock");
                float phase=(clock>0?clock-1:Time.time)*3.2f;
                var m=part.transform.localToWorldMatrix;
                var axis=m.MultiplyVector(Vector3.down).normalized;
                var mid=Vector3.zero;
                for(int i=0;i<24;i++){
                    var p=rings[side][i];
                    var shift=(Vector3)hem*(.8f+.2f*Mathf.Sin(49*p.x+34*p.z+phase));
                    // Work in offsets from the joint to retain precision on
                    // routes hundreds of metres from the world origin.
                    cuffEdge[i]=m.MultiplyPoint3x4(p+shift)-socket.position;
                    mid+=cuffEdge[i];
                }
                mid/=24;
                float mm=1000*(mid-m.MultiplyVector(Vector3.down*.005f)).magnitude;
                float tilt=Vector3.Angle(axis,socket.forward);
                float radius=16*Mathf.Abs(socket.lossyScale.y);
                float cover=float.PositiveInfinity,inset=float.PositiveInfinity,error=0;
                for(int i=0;i<24;i++){
                    // Check the whole chord against the real hand socket,
                    // not just its vertices. Require coverage of the full
                    // wrist radius even when the palm bends relative to it.
                    var a=Vector3.ProjectOnPlane(cuffEdge[i],axis);
                    var edge=Vector3.ProjectOnPlane(cuffEdge[(i+1)%24],axis)-a;
                    if(edge.sqrMagnitude<1e-10f)return false;
                    var near=a+edge*Mathf.Clamp01(-Vector3.Dot(a,edge)/edge.sqrMagnitude);
                    cover=Mathf.Min(cover,1000*near.magnitude-radius);
                    inset=Mathf.Min(inset,1000*Vector3.Dot(cuffEdge[i],axis));
                    var p=rings[side][i];p.y=0;
                    float k=new Vector2(p.x/.035f,p.z/.037f).magnitude;
                    if(k<.0001f)return false;
                    error=Mathf.Max(error,1000*(cuffEdge[i]-mid-m.MultiplyVector(p/k)).magnitude);
                }
                if(!float.IsFinite(mm+tilt+radius+cover+inset+error)||radius<1)return false;
                if(mm>centreError||error>radiusError)wristPeak=tick;
                centreError=Mathf.Max(centreError,mm);radiusError=Mathf.Max(radiusError,error);
                if(tilt>cuffTilt){cuffTilt=tilt;tiltTick=tick;}
                cuffGap=Mathf.Max(cuffGap,-Mathf.Min(cover,inset));
                leastCover=Mathf.Min(leastCover,cover);leastDepth=Mathf.Min(leastDepth,inset);
                deepest=Mathf.Max(deepest,1000*Vector3.Dot(mid,axis));
                cuffSamples++;
                if(cover>=0&&inset>0)cuffContacts++;
                return true;
            }
            bool Wrist(int side,Transform socket,int tick){
                var part=arms?arms.WristSurface(side):null;
                if(!socket||!socket.gameObject.activeInHierarchy||!part||!part.gameObject.activeInHierarchy)return false;
                var mesh=part.sharedMesh;
                if(!mesh)return false;
                if(arms.Cuffed)return Cuff(side,socket,part,mesh,tick);
                if(models[side]!=mesh){
                    var points=System.Array.FindAll(mesh.vertices,p=>Mathf.Abs(p.y+.294f)<.00001f);
                    if(points.Length!=56)return false; // two side normals per point
                    Vector3 sum=default;
                    foreach(var p in points)sum+=p;
                    centres[side]=sum/points.Length;
                    rings[side]=points;models[side]=mesh;
                }
                if(part.TryGetComponent<MeshRenderer>(out var forearm)&&forearm.enabled){
                    forearm.GetPropertyBlock(sleevePaint);
                    if(sleevePaint.GetFloat("_PlayerWrist")>1.5f)skinSamples++;
                }
                var mid=centres[side];
                var m=part.transform.localToWorldMatrix;
                float mm=1000*Vector3.Distance(m.MultiplyPoint3x4(mid),socket.position);
                float radius=16*Mathf.Abs(socket.lossyScale.y),error=0;
                foreach(var p in rings[side]){
                    float actual=1000*m.MultiplyVector(p-mid).magnitude;
                    error=Mathf.Max(error,Mathf.Abs(actual-radius));
                }
                if(!float.IsFinite(mm+error)||radius<1)return false;
                if(mm>centreError||error>radiusError)wristPeak=tick;
                centreError=Mathf.Max(centreError,mm);radiusError=Mathf.Max(radiusError,error);
                return true;
            }
            internal void Read(int tick,ValleyPlayer player,StringBuilder rows,string tag){
                int pairs=0;
                foreach(var edge in edges){
                    if(!edge||!edge.isActiveAndEnabled)continue;
                    if(edge.RecordWaist(rows,tag,tick))waists++;
                    if(!edge.ReviewKnee(out float mm,out float bend))continue;
                    if(mm>gap){gap=mm;kneePeak=tick;}
                    flex=Mathf.Max(flex,bend);pairs++;
                }
                knees+=pairs;
                if(pairs!=2&&missingKnee<0)missingKnee=tick;
                if(!uniform)return;
                for(int side=0;side<2;side++){
                    var hand=side==0?player.hands.CurrentLeft:player.hands.CurrentRight;
                    if(Wrist(side,hand?.frame,tick))wrists++;
                    else if(missingWrist<0)missingWrist=tick;
                }
            }
            internal bool Report(string tag,int frames){
                bool aligned=knees==frames*2&&missingKnee<0&&gap<.5f&&flex>3;
                Debug.Log($"GRADE SEAM {tag} frames={frames} pairs={knees} gapMm={gap:F4} tick={kneePeak} missing={missingKnee} bendDeg={flex:F2} pass={aligned}");
                bool traced=waists==frames;
                Debug.Log($"GRADE WAIST {tag} frames={frames} snapshots={waists} pass={traced}");
                aligned&=traced;
                if(!uniform)return aligned;
                if(arms&&arms.Cuffed){
                    bool joined=wrists==frames*2&&cuffSamples==wrists&&cuffContacts==wrists&&
                        missingWrist<0&&centreError<.5f&&radiusError<1&&cuffGap<.5f;
                    Debug.Log($"GRADE WRIST {tag} frames={frames} samples={wrists} centreMm={centreError:F4} radiusErrorMm={radiusError:F4} tick={wristPeak} missing={missingWrist} cuff={cuffSamples} contacts={cuffContacts} tiltDeg={cuffTilt:F2} tiltTick={tiltTick} gapMm={cuffGap:F4} coverMm={leastCover:F4} insetMm={leastDepth:F4} deepestMm={deepest:F4} pass={joined}");
                    return aligned&&joined;
                }
                bool fitted=wrists==frames*2&&skinSamples==wrists&&missingWrist<0&&centreError<.5f&&radiusError<1;
                Debug.Log($"GRADE WRIST {tag} frames={frames} samples={wrists} centreMm={centreError:F4} radiusErrorMm={radiusError:F4} tick={wristPeak} missing={missingWrist} skin={skinSamples} pass={fitted}");
                return aligned&&fitted;
            }
        }

        // Separate launch → run → no input on the same surface. End the run
        // near the route centre, leaving the verified downhill run-out free.
        // Report measured speed separately from the grade's next pace factor.
        IEnumerator ReviewGradeStops(string folder,ValleyHumanLab lab,Vector3[,,] starts,
            Vector3 axis,int subjects,bool reference,System.Action<int,bool> finish)
        {
            var rows=new StringBuilder("subject,sign,tick,command,speed,effort,slide,loading,neckForeHipMm,leftForeHipMm,rightForeHipMm,kneeLeftDeg,kneeRightDeg,kneeDeltaDeg,rollLeftMm,rollRightMm,leftReleaseMm,rightReleaseMm,travelMm,hipYmm,chestDeg\n");
            int photos=0;
            bool pass=true;
            var wait=new WaitForEndOfFrame();
            for(int who=0;who<subjects;who++)for(int sign=1;sign>=-1;sign-=2){
                bool hero=who>=2;
                var dir=axis*sign;
                var start=starts[hero?1:0,1,sign>0?0:1];
                lab.StartGrade(who,2,start,dir,reference);
                int run=hero?30:44;
                const int settle=76;
                var prior=start;
                var previous=Vector2.zero;
                float runSpeed=0,endSpeed=0,endWeight=0,travel=0,depth=0,rotation=0,peakShift=0;
                int slow=-1,worst=-1,skidding=0;
                bool finite=true;
                string tag=$"Stop-{who}-"+(sign>0?"Up":"Down");
                for(int t=-11;t<run+settle;t++){
                    int tick=t-run;
                    bool moving=t>=0&&tick<0;
                    lab.GradeMoving=moving;
                    yield return null;
                    yield return wait;
                    var at=lab.GradeRoot.position;
                    var delta=at-prior;
                    prior=at;
                    if(t<0)continue;
                    float speed=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude*60;
                    var bones=lab.TrackedJoints;
                    var hip=bones[hero?0:1].position;
                    var spine=bones[hero?16:4].position-hip;
                    float neck=Vector3.Dot(spine,dir);
                    float pitch=Mathf.Atan2(neck,spine.y)*Mathf.Rad2Deg;
                    float left=Vector3.Dot(bones[hero?19:11].position-hip,dir);
                    float right=Vector3.Dot(bones[hero?20:17].position-hip,dir);
                    var knee=new Vector2(GradeKnee(bones,hero,0),GradeKnee(bones,hero,1));
                    float change=t==0?0:Mathf.Max(Mathf.Abs(knee.x-previous.x),Mathf.Abs(knee.y-previous.y));
                    previous=knee;
                    lab.ReadSoles(out _,out int hits,out int mask);
                    var soles=lab.RollingSoles;
                    var release=lab.GradeRelease;
                    var grade=lab.Grade;
                    bool skid=lab.GradeSliding;
                    finite&=hits>=8&&float.IsFinite(speed+pitch+left+right+change+soles.x+soles.y+grade.Weight+release.x+release.y);
                    if(moving)runSpeed=speed;
                    else{
                        travel+=Vector3.Dot(delta,dir);
                        if(slow<0&&speed<.1f)slow=tick;
                        if(change>rotation){rotation=change;worst=tick;}
                        depth=Mathf.Max(depth,-Mathf.Min(soles.x,soles.y));
                        if(skid)skidding++;
                        if(tick>=settle-6){
                            endSpeed=Mathf.Max(endSpeed,speed);
                            endWeight=Mathf.Max(endWeight,grade.Weight);
                            peakShift=Mathf.Max(peakShift,release.magnitude);
                        }
                    }
                    rows.AppendLine(System.FormattableString.Invariant($"{who},{sign},{tick},{(moving?1:0)},{speed:F4},{grade.Up-grade.Down:F4},{(skid?1:0)},{mask},{neck*1000:F3},{left*1000:F3},{right*1000:F3},{knee.x:F3},{knee.y:F3},{change:F3},{soles.x*1000:F3},{soles.y*1000:F3},{release.x*1000:F3},{release.y*1000:F3},{travel*1000:F3},{(hip.y-at.y)*1000:F3},{pitch:F3}"));
                    if(tick==-1||tick==7||tick==settle-1||slow>=0&&tick==slow){
                        SaveIndexFrame(folder,$"{tag}-"+(tick<0?"Run":tick.ToString("D3")),null);photos++;
                    }
                }
                bool stopped=finite&&runSpeed>1.9f&&slow>=0&&endSpeed<.10f&&endWeight<.01f&&peakShift<.0001f;
                bool clear=depth<.012f,continuous=rotation<38;
                bool ok=stopped&&clear&&continuous;
                pass&=ok;
                Debug.Log($"GRADE STOP {tag} initial={runSpeed:F3} final={endSpeed:F3} stopTick={slow} travelMm={travel*1000:F1} slideFrames={skidding} weight={endWeight:F4} releaseEndMm={peakShift*1000:F2} kneeStepDeg={rotation:F2} kneeTick={worst} depthMm={depth*1000:F2} stopped={stopped} clear={clear} continuous={continuous} pass={ok}");
            }
            File.WriteAllText(Path.Combine(folder,"GradeStop.csv"),rows.ToString());
            finish(photos,pass);
        }

        // --stride-contact supplements GradeMotion and Footprints. A marker
        // that crossed to another collider or left the band has no measured
        // displacement on that frame. Leave that sample NaN instead of zero.
        sealed class StrideContactReview
        {
            readonly ValleyHumanLab.SoleContactTrace[] soles={new(),new()};
            readonly Vector3[] planted=new Vector3[2];
            readonly int[] onset={-1,-1};
            int previous,lastFoot=-1,steps,pairs,unsupported,switches,supports,seen,pairedSides;
            int anklePeakTick=-1,stepPeakTick=-1,widthPeakTick=-1,spanPeakTick=-1,flightTouch,flights;
            Vector3 lastSpot;
            float widthSum,maxWidth,maxKnee,maxHip,loadedDrift,stepPeak,spanPeak;
            float widestRatio,maximumOffset,lowestAdvance=float.PositiveInfinity,highestAdvance=float.NegativeInfinity;
            bool gotEntry,gotPair,gotFlight;
            internal static StringBuilder Header()=>new StringBuilder(
                "subject,pace,sign,tick,side,mask,cycle,loading,groundMarkers,commonMarkers,marker,rollGapMm,"+
                "tangentMm,alongMm,acrossMm,samePointExcursionMm,ankleFromPlantMm,stepWidthMm,soleZmm,"+
                "toeDownDeg,bankDeg,footYawDeg,shinForwardDeg,ankleWidthMm,kneeWidthMm,hipWidthMm,kneeOutMm,"+
                "ankleForeHipMm,kneeForeHipMm,hipOverAnkleMm,torsoForwardDeg,torsoSideDeg,pelvisYawDeg,shouldersYawDeg,twistDeg,neckAdvanceMm").AppendLine();

            internal bool Record(StringBuilder rows,ValleyHumanLab lab,int subject,int pace,int sign,int tick,
                Vector3 dir,int mask,Vector2 rolled,Vector3 hip,Vector3 spine,float pitch)
            {
                bool hero=subject>=2,sample=tick>=18;
                var j=lab.TrackedJoints;
                int l=hero?7:9,r=hero?9:15,a=hero?19:11,b=hero?20:17;
                var sideAxis=Vector3.Cross(Vector3.up,dir).normalized;
                var pelvis=j[r].position-j[l].position;
                var shoulders=j[hero?5:12].position-j[hero?3:6].position;
                float Side(Vector3 delta)=>Vector3.Dot(delta,sideAxis)*1000;
                float Fore(Vector3 delta)=>Vector3.Dot(delta,dir)*1000;
                float Yaw(Vector3 delta)=>Mathf.Atan2(-Fore(delta),Side(delta))*Mathf.Rad2Deg;
                float hips=Side(pelvis),knees=Side(j[r+1].position-j[l+1].position);
                float width=Side(j[b].position-j[a].position);
                float yaw=Yaw(pelvis),upper=Yaw(shoulders),twist=Mathf.DeltaAngle(yaw,upper);
                float sideLean=Mathf.Atan2(Vector3.Dot(spine,sideAxis),spine.y)*Mathf.Rad2Deg;
                float advance=Fore(spine);
                if(sample){
                    if(width>maxWidth){maxWidth=width;widthPeakTick=tick;}
                    if(hips>1)widestRatio=Mathf.Max(widestRatio,width/hips);
                    maxHip=Mathf.Max(maxHip,hips);maxKnee=Mathf.Max(maxKnee,knees);
                    lowestAdvance=Mathf.Min(lowestAdvance,advance);highestAdvance=Mathf.Max(highestAdvance,advance);
                }
                bool photo=false;
                for(int side=0;side<2;side++){
                    int bit=1<<side;
                    bool loaded=(mask&bit)!=0,prior=(previous&bit)!=0;
                    int leg=side==0?l:r;
                    var pivot=j[leg].position;
                    var knee=j[leg+1].position;
                    var foot=j[side==0?a:b].position;
                    var support=soles[side];
                    support.Sample(lab,side,loaded,knee,dir);
                    float step=float.NaN,drift=float.NaN;
                    if(loaded&&!prior){
                        planted[side]=foot;
                        onset[side]=tick;
                        if(sample){
                            if(lastFoot==1-side){
                                step=(side==0?-1:1)*Side(foot-lastSpot);
                                widthSum+=step;++steps;
                            }
                            lastFoot=side;lastSpot=foot;
                            if(!gotEntry){photo=true;gotEntry=true;}
                        }
                    }
                    if(loaded){
                        drift=Vector3.ProjectOnPlane(foot-planted[side],Vector3.up).magnitude*1000;
                        if(sample){
                            ++supports;
                            if(support.bearing>0)seen|=bit;
                            else ++unsupported;
                            if(onset[side]>=18&&(anklePeakTick<0||drift>loadedDrift)){loadedDrift=drift;anklePeakTick=tick;}
                            if(prior&&support.common==0)++switches;
                            if(support.common>0){
                                ++pairs;pairedSides|=bit;
                                if(stepPeakTick<0||support.travel>stepPeak){stepPeak=support.travel;stepPeakTick=tick;}
                                if(spanPeakTick<0||support.excursion>spanPeak){spanPeak=support.excursion;spanPeakTick=tick;}
                                if(gotEntry&&!gotPair){photo=true;gotPair=true;}
                            }
                        }
                    }else if(sample){
                        ++flights;
                        if(support.bearing>0)++flightTouch;
                        if(!gotFlight&&gotPair&&prior){photo=true;gotFlight=true;}
                    }
                    var span=foot-pivot;
                    float u=Mathf.Clamp01(Vector3.Dot(knee-pivot,span)/Mathf.Max(.000001f,span.sqrMagnitude));
                    float outboard=(side==0?-1:1)*Side(knee-(pivot+u*span));
                    if(sample)maximumOffset=Mathf.Max(maximumOffset,outboard);
                    rows.Append(System.FormattableString.Invariant($"{subject},{pace},{sign},{tick},{side},{mask},{lab.GradePhase:F6},{(loaded?1:0)},{support.bearing},{support.common},{support.marker},{rolled[side]*1000:F3},"));
                    rows.Append(System.FormattableString.Invariant($"{support.travel:F3},{support.forward:F3},{support.lateral:F3},{support.excursion:F3},{drift:F3},{step:F3},{support.contactZ:F3},"));
                    rows.Append(System.FormattableString.Invariant($"{support.pitch:F3},{support.bank:F3},{support.yaw:F3},{support.flex:F3},{width:F3},{knees:F3},{hips:F3},{outboard:F3},"));
                    rows.AppendLine(System.FormattableString.Invariant($"{Fore(foot-pivot):F3},{Fore(knee-pivot):F3},{-span.y*1000:F3},{pitch:F3},{sideLean:F3},{yaw:F3},{upper:F3},{twist:F3},{advance:F3}"));
                }
                previous=mask;
                return photo&&pace==2;
            }
            internal void Report(string tag){
                float step=steps==0?float.NaN:widthSum/steps;
                Debug.Log($"STRIDE WIDTH {tag} steps={steps} stepMm={step:F2} anklePeakMm={maxWidth:F2} tick={widthPeakTick} kneePeakMm={maxKnee:F2} hipPeakMm={maxHip:F2} ankleHipRatio={widestRatio:F3} kneeOutMm={maximumOffset:F2} neckMm={lowestAdvance:F1}..{highestAdvance:F1}");
                Debug.Log($"STRIDE CONTACT {tag} loaded={supports} noPatch={unsupported} noPair={switches} paired={pairs} freeNear={flightTouch}/{flights} sides={seen} pairedSides={pairedSides} measuredBoth={pairedSides==3} ankleDriftMm={(anklePeakTick>=0?loadedDrift:float.NaN):F3} ankleTick={anklePeakTick} materialStepMm={(pairs>0?stepPeak:float.NaN):F3} stepTick={stepPeakTick} materialSpanMm={(pairs>0?spanPeak:float.NaN):F3} spanTick={spanPeakTick}");
            }
        }

        // --index-review <folder> --human-lab --human-smoke --grade-motion
        // --grade-only skips the other inspector clips. --grade-film keeps
        // every sprint frame for side-by-side appraisal at the original rate.
        IEnumerator ReviewGrades(string folder,ValleyHumanLab lab,System.Action<int,bool> finish)
        {
            bool pass=GradeTransitions();
            int shots=0;
            var args=System.Environment.GetCommandLineArgs();
            bool film=System.Array.IndexOf(args,"--grade-film")>=0;
            bool contactTrace=System.Array.IndexOf(args,"--stride-contact")>=0;
            var contactRows=contactTrace?StrideContactReview.Header():null;
            bool tracks=contactTrace||System.Array.IndexOf(args,"--stride-views")>=0;
            bool tracksOnly=System.Array.IndexOf(args,"--stride-only")>=0;
            bool profileView=System.Array.IndexOf(args,"--stride-side")>=0;
            bool armedStride=System.Array.IndexOf(args,"--stride-carry")>=0;
            bool reverseView=System.Array.IndexOf(args,"--stride-rear")>=0;
            var lanes=new StringBuilder("subject,pace,sign,tick,cycle,mask,leftHip,rightHip,leftKnee,rightKnee,leftAnkle,rightAnkle,leftUp,rightUp,leftForward,rightForward,leftKneeForward,rightKneeForward,leftKneeY,rightKneeY,leftHipAhead,rightHipAhead,leftHipHeight,rightHipHeight,shoeProjection,leftToCalf,rightToCalf,leftElbowDrop,rightElbowDrop,leftArmSwing,rightArmSwing\n");
            bool reference=System.Array.IndexOf(args,"--grade-reference")>=0;
            bool slow=System.Array.IndexOf(args,"--grade-slow")>=0;
            bool landing=System.Array.IndexOf(args,"--grade-landing")>=0;
            var waists=landing?ValleyClothEdge.WaistTrace():null;
            int subjects=System.Array.IndexOf(args,"--grade-roles")>=0?5:3;
            int cases=0;
            Debug.Log($"GRADE MODE reference={reference} slow={slow} film={film}");
            bool flat=System.Array.IndexOf(args,"--stride-plane")>=0;
            if(!GradeRoute(out var site,out var axis,flat)){
                Debug.LogError("GRADE no unobstructed two-way route");
                finish(0,false);yield break;
            }
            var rows=new StringBuilder("subject,pace,sign,tick,x,y,z,speed,risePerMetre,effort,chestDeg,headDeg,loading,leftMm,rightMm,leadMm,rearMm,ankleTravelMm,stepMs,reference,cycle,hipYmm,kneeLeftDeg,kneeRightDeg,kneeDeltaDeg,rollLeftMm,rollRightMm,rollPoints,hipLeadMm,hipRearMm,neckAdvanceMm,leftForeHipMm,rightForeHipMm,leftReleaseMm,rightReleaseMm,leftFlexLiftMm,rightFlexLiftMm,nextPace\n");
            // Query all starts before walking the route. The previous
            // subject can finish within a capsule's width of the next start.
            var starts=new Vector3[2,3,2];
            for(int type=0;type<2;type++)for(int p=1;p<=(slow&&type==1?3:2);p++)for(int leg=0;leg<2;leg++){
                float approach=type==1?(p==3?.81f:p==2?2.19f:1.29f):(p==2?1.38f:.88f);
                if(!Physics.Raycast(site-axis*(leg==0?approach:-approach)+Vector3.up,Vector3.down,out var start,2,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    Debug.LogError("GRADE missing start surface");finish(0,false);yield break;
                }
                starts[type,p-1,leg]=start.point;
            }
            bool kitOnly=System.Array.IndexOf(args,"--kit-only")>=0;
            bool kitFilm=System.Array.IndexOf(args,"--kit-film")>=0;
            IEnumerator InspectCarry()=>ReviewCarry(folder,lab,starts,axis,kitFilm,(n,ok)=>{shots+=n;pass&=ok;});
            bool fit=System.Array.IndexOf(args,"--kit-fit")>=0;
            IEnumerator InspectFit()=>ReviewHeadgear(folder,lab,starts,axis,(n,ok)=>{shots+=n;pass&=ok;});
            if(kitOnly){
                yield return InspectCarry();
                if(fit)yield return InspectFit();
                finish(shots,pass);yield break;
            }
            var wait=new WaitForEndOfFrame();
            ValleyNajin.OldRunTrack=System.Array.IndexOf(args,"--stride-reference")>=0;
            for(int who=0;who<subjects;who++)for(int pace=1;pace<=(slow&&who>=2?3:2);pace++){
                if(tracksOnly&&pace!=2)continue;
                bool hero=who>=2;
                float ascending=0,climbSpeed=0;
                for(int sign=1;sign>=-1;sign-=2){
                    var dir=axis*sign;
                    var start=starts[hero?1:0,pace-1,sign>0?0:1];
                    lab.StartGrade(who,pace,start,dir,reference,armedStride);
                    if(tracks){
                        lab.Turn(profileView?(reverseView?-90:90):((sign<0)^reverseView?180:0));
                        if(armedStride)lab.EquipStride(who);
                    }
                    cases++;
                    int count=hero&&pace==2?51:70;
                    int n=0,support=0,feet=0,previous=0,slips=0,unsupported=0,doubleContact=0;
                    Vector2 previousKnee=default;
                    float peakKnee=0,peakHip=0,priorHip=0;
                    int kneeTick=-1,hipTick=-1;
                    int nearPairs=0,initialPairs=0,equippedFrames=0;
                    float lowArm=float.PositiveInfinity,maxArm=-180,minArm=180;
                    var minRoom=Vector3.positiveInfinity;
                    float startDepth=0,startHip=0,startKnee=0;
                    float hipFore=0,hipRear=0,flexPeak=0,releasePeak=0,loadedShift=0;
                    float maxPace=0,tailPace=0;
                    int startDepthTick=-1;
                    bool startFinite=true;
                    var roll=new RollingSoleReview();
                    GradeClothing garment=null;
                    var last=new Vector3[2];
                    var prior=start;
                    float chest=0,grade=0,paceSum=0,fore=0,aft=0,gap=0,deep=0,drift=0,peak=0;
                    bool finite=true;
                    string tag=$"Grade-{who}-{pace}-"+(sign>0?"Up":"Down");
                    var trace=contactTrace?new StrideContactReview():null;
                    for(int tick=-11;tick<count;tick++){
                        lab.GradeMoving=tick>=0;
                        yield return null;
                        yield return wait;
                        var root=lab.GradeRoot;
                        var at=root.position;
                        float speed=Vector3.ProjectOnPlane(at-prior,Vector3.up).magnitude*60;
                        prior=at;
                        if(tick<0)continue;
                        if(landing&&who!=2){
                            garment??=new GradeClothing(root,hero);
                            garment.Read(tick,player,waists,tag);
                        }
                        var bones=lab.TrackedJoints;
                        var hip=bones[hero?0:1].position;
                        // Read pelvis height relative to the moving root. The
                        // drop of the road itself is not a leg compression.
                        float hipY=hip.y-at.y;
                        float hipStep=Mathf.Abs(hipY-priorHip);
                        priorHip=hipY;
                        var neck=bones[hero?16:4].position;
                        var spine=neck-hip;
                        var gaze=bones[hero?2:5].up;
                        var knee=new Vector2(GradeKnee(bones,hero,0),GradeKnee(bones,hero,1));
                        float kneeDelta=tick==0?0:Mathf.Max(Mathf.Abs(knee.x-previousKnee.x),Mathf.Abs(knee.y-previousKnee.y));
                        previousKnee=knee;
                        float pitch=Mathf.Atan2(Vector3.Dot(spine,dir),spine.y)*Mathf.Rad2Deg;
                        float head=Mathf.Atan2(Vector3.Dot(gaze,dir),gaze.y)*Mathf.Rad2Deg;
                        lab.ReadSoles(out var y,out int hits,out int mask);
                        var rolled=lab.RollingSoles;
                        // Measure both rigs in the path frame, not the pelvis frame.
                        // Counter-rotation and forward travel must not inflate width.
                        var across=Vector3.Cross(Vector3.up,dir).normalized;
                        float Lateral(int joint)=>Vector3.Dot(bones[joint].position-at,across)*1000;
                        float Depth(int joint)=>Vector3.Dot(bones[joint].position-at,dir)*1000;
                        float Height(int joint)=>(bones[joint].position.y-at.y)*1000;
                        int l=hero?7:9,r=hero?9:15,fl=hero?19:11,fr=hero?20:17;
                        var room=tracks?lab.ShoeSpacing(dir,bones[l+1].position,bones[r+1].position):Vector3.one*float.NaN;
                        int upper=hero?3:6,other=hero?5:12;
                        var armL=bones[upper+1].position-bones[upper].position;
                        var armR=bones[other+1].position-bones[other].position;
                        float angleL=Mathf.Atan2(-Vector3.Dot(armL,dir),-armL.y)*Mathf.Rad2Deg;
                        float angleR=Mathf.Atan2(-Vector3.Dot(armR,dir),-armR.y)*Mathf.Rad2Deg;
                        if(tracks){
                            bool close=!float.IsFinite(room.x+room.y+room.z)||room.x<=0||room.y<=0||room.z<=0;
                            if(tick>=18){
                                minRoom=Vector3.Min(minRoom,room);
                                if(armedStride&&lab.StrideEquipped)equippedFrames++;
                                lowArm=Mathf.Min(lowArm,Mathf.Min(-armL.y,-armR.y));
                                maxArm=Mathf.Max(maxArm,Mathf.Max(angleL,angleR));
                                minArm=Mathf.Min(minArm,Mathf.Min(angleL,angleR));
                                if(close)nearPairs++;
                            }else if(close)initialPairs++;
                        }
                        lanes.AppendLine(System.FormattableString.Invariant($"{who},{pace},{sign},{tick},{lab.GradePhase:F6},{mask},{Lateral(l):F3},{Lateral(r):F3},{Lateral(l+1):F3},{Lateral(r+1):F3},{Lateral(fl):F3},{Lateral(fr):F3},{Height(fl):F3},{Height(fr):F3},{Depth(fl):F3},{Depth(fr):F3},{Depth(l+1):F3},{Depth(r+1):F3},{Height(l+1):F3},{Height(r+1):F3},{Depth(l):F3},{Depth(r):F3},{Height(l):F3},{Height(r):F3},{room.x:F3},{room.y:F3},{room.z:F3},{-armL.y*1000:F2},{-armR.y*1000:F2},{angleL:F2},{angleR:F2}"));
                        bool sample=tick>=18;
                        if(!sample){
                            startFinite&=hits>=8&&float.IsFinite(rolled.x+rolled.y+hipStep+kneeDelta);
                            float depth=-Mathf.Min(rolled.x,rolled.y);
                            if(depth>startDepth){startDepth=depth;startDepthTick=tick;}
                            if(tick>0)startHip=Mathf.Max(startHip,hipStep);
                            startKnee=Mathf.Max(startKnee,kneeDelta);
                        }
                        // Legacy lead/rear columns use the neck's vertical.
                        // Split out the effect of trunk flexion. Preserve the
                        // signed distance to both ankles, including swing.
                        float lead=0,rear=0,slip=0,pelvisLead=0,pelvisRear=0;
                        var foreHip=Vector2.zero;
                        var release=lab.GradeRelease;
                        var flex=lab.GradeLift;
                        float advance=Vector3.Dot(neck-hip,dir);
                        for(int side=0;side<2;side++){
                            int bit=1<<side;
                            var ankle=bones[hero?19+side:11+6*side].position;
                            float reach=foreHip[side]=Vector3.Dot(ankle-hip,dir);
                            flexPeak=Mathf.Max(flexPeak,flex[side]);
                            releasePeak=Mathf.Max(releasePeak,Mathf.Abs(release[side]));
                            if((mask&bit)!=0){
                                loadedShift=Mathf.Max(loadedShift,Mathf.Abs(release[side])+flex[side]);
                                pelvisLead=Mathf.Max(pelvisLead,reach);pelvisRear=Mathf.Max(pelvisRear,-reach);
                                float ahead=Vector3.Dot(ankle-neck,dir);
                                lead=Mathf.Max(lead,ahead);rear=Mathf.Max(rear,-ahead);
                                if(sample){
                                    support++;feet|=bit;
                                    gap=Mathf.Max(gap,y[side]);
                                    if((previous&bit)!=0){
                                        float slide=Vector3.ProjectOnPlane(ankle-last[side],Vector3.up).magnitude;
                                        drift+=slide;slips++;slip=Mathf.Max(slip,slide);
                                    }
                                }
                            }
                            last[side]=ankle;
                        }
                        previous=mask;
                        var state=lab.Grade;
                        float nextPace=state.Pace(dir);
                        maxPace=Mathf.Max(maxPace,nextPace);tailPace=nextPace;
                        if(sample){
                            hipFore=Mathf.Max(hipFore,pelvisLead);hipRear=Mathf.Max(hipRear,pelvisRear);
                            roll.Read(y,rolled,mask,tick);
                            if(mask==0)unsupported++;
                            if(mask==3)doubleContact++;
                            if(kneeDelta>peakKnee){peakKnee=kneeDelta;kneeTick=tick;}
                            if(hipStep>peakHip){peakHip=hipStep;hipTick=tick;}
                            finite&=hits>=8&&state.HoldLevelPitch==reference&&float.IsFinite(speed+pitch+head+y.x+y.y+state.Measured+kneeDelta+hipStep);
                            chest+=pitch;grade+=state.Measured;paceSum+=speed;n++;
                            peak=Mathf.Max(peak,slip);
                            fore=Mathf.Max(fore,lead);aft=Mathf.Max(aft,rear);
                            deep=Mathf.Max(deep,-Mathf.Min(y.x,y.y));
                        }
                        rows.AppendLine(System.FormattableString.Invariant($"{who},{pace},{sign},{tick},{at.x:F5},{at.y:F5},{at.z:F5},{speed:F4},{state.Measured:F4},{state.Up-state.Down:F4},{pitch:F3},{head:F3},{mask},{y.x*1000:F3},{y.y*1000:F3},{lead*1000:F3},{rear*1000:F3},{slip*1000:F3},{lab.PoseMs:F4},{(reference?1:0)},{lab.GradePhase:F6},{(hip.y-at.y)*1000:F3},{knee.x:F3},{knee.y:F3},{kneeDelta:F3},{rolled.x*1000:F3},{rolled.y*1000:F3},{lab.RollingSamples},{pelvisLead*1000:F3},{pelvisRear*1000:F3},{advance*1000:F3},{foreHip.x*1000:F3},{foreHip.y*1000:F3},{release.x*1000:F3},{release.y*1000:F3},{flex.x*1000:F3},{flex.y*1000:F3},{nextPace:F5}"));
                        if(landing&&who==2&&pace==2&&(tick is 33 or 40||sign<0&&tick==48))
                            pass&=GradeThigh(root,tag,tick);
                        bool contactFrame=trace!=null&&trace.Record(contactRows,lab,who,pace,sign,tick,dir,mask,rolled,hip,spine,pitch);
                        bool landingDetail=landing&&hero&&sign<0&&pace==2&&(tick is 47 or 48 or 49);
                        bool launchDetail=landing&&hero&&sign>0&&pace==3&&tick<3;
                        if(contactFrame||(film&&pace==2)||(tracks&&pace==2&&tick is 18 or 30 or 35 or 37 or 42)||(profileView&&pace==2&&tick is >=23 and <=29)||landingDetail||launchDetail||tick is 21 or 26 or 33 or 40 or 46){
                            SaveIndexFrame(folder,$"{tag}-{tick:D3}",null);shots++;
                        }
                    }
                    grade/=n;chest/=n;paceSum/=n;
                    bool moving=finite&&n>20&&feet==3&&slips>2&&(flat?Mathf.Abs(grade)<.038f:grade*sign>.08f)&&paceSum>(pace==2?1.9f:.85f);
                    bool contact=gap<.015f&&deep<.012f&&peak<.04f;
                    contact&=roll.Report($"GRADE ROLL {tag}");
                    if(pace==3)contact&=unsupported==0&&doubleContact>0;
                    if(sign>0){ascending=chest;climbSpeed=paceSum;}
                    bool pose=sign>0?chest>8&&aft>.08f:
                        ascending-chest>10&&fore>.075f&&paceSum>climbSpeed;
                    if(flat)pose=chest>0&&chest<24&&fore>.03f&&aft>.03f;
                    trace?.Report(tag);
                    if(tracks){
                        // A positive projected separation excludes contact. A
                        // negative one calls for a mesh review, not a claim
                        // of intersection. Keep the transient count separate.
                        if(armedStride){
                            Debug.Log($"STRIDE KIT {tag} visible={equippedFrames}/{n} pass={equippedFrames>n/2}");
                            pass&=equippedFrames>n/2;
                        }
                        Debug.Log($"STRIDE PAIR {tag} flat={flat} shoeMm={minRoom.x:F2} calfMm={Mathf.Min(minRoom.y,minRoom.z):F2} candidates={nearPairs} launch={initialPairs} elbowDropMm={lowArm*1000:F1} swing={minArm:F1}..{maxArm:F1}");
                    }
                    // The paired control disables only the pitch split
                    // across torso, pelvis and neck. Foot tests still run.
                    // Optional stricter continuity check at the fixed 60 Hz
                    // inspector clock. It never replaces the contact checks.
                    bool continuous=finite&&peakKnee<38&&peakHip<.024f;
                    if(landing){
                        // Keep acceleration visible even though the main motion
                        // averages start at tick 18.
                        bool clear=startFinite&&startDepth<.012f;
                        Debug.Log($"GRADE START {tag} depthMm={startDepth*1000:F2} tick={startDepthTick} kneeStepDeg={startKnee:F2} hipStepMm={startHip*1000:F2} pass={clear}");
                        pass&=clear;
                    }
                    if(landing)Debug.Log($"GRADE LANDING {tag} kneeStepDeg={peakKnee:F2} kneeTick={kneeTick} hipStepMm={peakHip*1000:F2} hipTick={hipTick} pass={continuous}");
                    bool split=loadedShift<.00001f&&float.IsFinite(hipFore+hipRear+flexPeak+releasePeak+maxPace+tailPace);
                    if(landing)Debug.Log($"GRADE BALANCE {tag} hipForeMm={hipFore*1000:F1} hipRearMm={hipRear*1000:F1} releasePeakMm={releasePeak*1000:F2} flexLiftMm={flexPeak*1000:F2} loadedShiftMm={loadedShift*1000:F4} pacePeak={maxPace:F4} paceTail={tailPace:F4} pass={split}");
                    bool aligned=(garment?.Report(tag,count)??true)&&split;
                    bool ok=moving&&contact&&(reference||pose)&&(!landing||continuous)&&aligned;
                    pass&=ok;
                    Debug.Log($"GRADE SAMPLE {tag} frames={n} slope={grade:F3} speed={paceSum:F3} torso={chest:F2} foreMm={fore*1000:F1} rearMm={aft*1000:F1} support={support} feet={feet} slipPairs={slips} slipMeanMm={drift*1000/Mathf.Max(1,slips):F3} slipPeakMm={peak*1000:F3} liftMm={gap*1000:F3} depthMm={deep*1000:F3} kneeStepDeg={peakKnee:F2} unloaded={unsupported} double={doubleContact} motion={moving} contact={contact} pose={pose} reference={reference} pass={ok}");
                }
            }
            Debug.Log($"STRIDE TRACES old={ValleyNajin.OldRunTrack} frontRear={tracks} reverse={reverseView} sweeps={cases}");
            ValleyNajin.OldRunTrack=false;
            if(contactTrace)File.WriteAllText(Path.Combine(folder,"StrideContact.csv"),contactRows.ToString());
            File.WriteAllText(Path.Combine(folder,"Footprints.csv"),lanes.ToString());
            File.WriteAllText(Path.Combine(folder,"GradeMotion.csv"),rows.ToString());
            if(landing)File.WriteAllText(Path.Combine(folder,"WaistTrace.csv"),waists.ToString());
            if(System.Array.IndexOf(args,"--grade-stop")>=0)
                yield return ReviewGradeStops(folder,lab,starts,axis,subjects,reference,(n,ok)=>{shots+=n;pass&=ok;});
            if(System.Array.IndexOf(args,"--kit-carry")>=0)yield return InspectCarry();
            if(fit)yield return InspectFit();
            Debug.Log($"GRADE SUMMARY subjects={subjects} cases={cases} photos={shots} reference={reference} pass={pass}");
            finish(shots,pass);
        }
    }
}
