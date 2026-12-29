using System.Collections;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal bool HumanInspector;
    }
    public sealed partial class ValleyPlayer
    {
        // Lab only. Use the actual stride length function at steady speed
        // without reading movement keys or generating a footstep sound.
        internal float LabClock(float pace,float seconds){
            stepSpan=0;
            groundGrade=default;
            ReadContact(pace/60,1/60f,false,pace>0);
            float distance=pace*seconds;
            FootClock=Mathf.Repeat(distance/GaitStepDistance,2);
            return GaitStepDistance*FootClock;
        }
    }
    internal sealed partial class ValleyCharacterDemo
    {
        internal Transform[] LabJoints=>joints;
        internal Transform[] LabTips=>tipHinges;
        internal int LabParent(int i)=>recipe.bones[i].parent;
        internal double LabIK {get;private set;}
        internal float LabGait=>gait/25;
        internal bool LabLoaded(int side){
            StepArc(Mathf.Repeat(LabGait+.5f*side,1),stepSpan,runBlend,ActorScale,out _,out bool support,groundGrade);
            return support;
        }
        internal void LabArm(){
            ArmForMatch();
            if(patrolEagle==null)patrolEagle=new ValleyEagle(guide,transform,true,model:23);
            remaining=patrolEagle.Capacity;
        }
        internal Vector3 LabContact(bool left)=>patrolEagle.Contact(left,false).Point;
        internal Vector3 LabPalm(int side)=>joints[8+side*6].TransformPoint(GripDatum);
        internal void LabPose(int mode,float frame,float dt,Vector3 origin,Quaternion facing,bool enhance){
            LabIK=0;
            if(mode<3&&Holding)cargo.gameObject.SetActive(false);
            if(mode>=10){
                body.SetPositionAndRotation(origin,facing);
                SamplePatrolGun(mode==10?-1:mode==11?0:Mathf.Max(1,(int)frame));
                return;
            }
            if(mode>=3){
                Present(frame);
                Vector3 offset=body.InverseTransformPoint(cargo.position);
                var turn=Quaternion.Inverse(body.rotation)*cargo.rotation;
                var scale=cargo.localScale;
                var old=body.rotation;
                body.localScale=Vector3.one*ValleyNajin.PatrolScale;
                body.SetPositionAndRotation(origin,facing*Quaternion.Inverse(Turn(poses,0))*old);
                if(Holding){
                    cargo.SetPositionAndRotation(body.TransformPoint(offset),body.rotation*turn);
                    cargo.localScale=scale*ValleyNajin.PatrolScale;
                }
                return;
            }
            bool run=mode==2;
            float speed=run?3.25f:mode==1?1.28f:0;
            runBlend=run?1:0;
            locomotionWeight=mode==0?0:1;
            groundGrade=default;
            stepSpan=enhance?StepSpanTarget(speed):25/(run?13.4f:18.8f);
            float distance=speed*frame/60;
            float prior=gait;
            gait=25*Mathf.Repeat(distance/stepSpan,1);
            if(gait<prior||dt<=0)footSupport[0]=footSupport[1]=default;
            body.localScale=Vector3.one*ValleyNajin.PatrolScale;
            var middle=origin+facing*Vector3.forward*(LabGait*stepSpan);
            body.SetPositionAndRotation(ValleyHumanLab.TerrainPose(middle,transform),facing);
            int a=49+(int)gait,b=a<73?a+1:49;
            float r=93+gait*18/25;
            int ra=(int)r,rb=ra<110?ra+1:93;
            var breath=ValleyGait.At(3,frame/222);
            var sway=ValleyGait.At(run?1:0,gait/25);
            StrideBones((2+joints.Length)*PoseWidth,a,b,ra,rb,gait%1,r-ra,locomotionWeight,breath,sway);
            if(enhance)TransferWeight(StepBlend());
            float beat=gait*(2*Mathf.PI/25);
            float swing=Mathf.Cos(beat-.42f);
            joints[1].localRotation*=Quaternion.Euler(0,3.4f*swing*runBlend,-1.6f*Mathf.Sin(beat)*runBlend);
            joints[3].localRotation*=Quaternion.Euler((3.3f+1.1f*Mathf.Sin(2*beat))*runBlend,-5.6f*swing*runBlend,1.9f*Mathf.Sin(beat-.23f)*runBlend);
            joints[5].localRotation*=Quaternion.Euler(-2.4f*runBlend,2.3f*swing*runBlend,0);
            foreach(int index in freeElbows){
                float lift=Mathf.Cos(beat-.64f)*(index==7?1:-1);
                joints[index].localRotation*=Quaternion.Euler((-6-5*lift)*runBlend,0,0);
                joints[index+1].localRotation*=Quaternion.Euler(3*lift*runBlend,0,3*runBlend*Mathf.Sin(beat));
            }
            joints[3].localRotation*=Quaternion.Euler(breath.z*.9f,0,0);
            bool loose=enhance&&NaturalPatrol;
            if(loose){
                if(mode==0)RelaxPatrolHands(1,frame/60);
                for(int i=0;i<patrolDigits.Length;i++){
                    var finger=patrolDigits[i];
                    if(!finger)continue;
                    float target=27+3*(i%4);
                    if(mode==0)target+=2.9f*Mathf.Sin(frame/60*1.63f-i*.37f)-6;
                    finger.localRotation=Quaternion.Slerp(finger.localRotation,Quaternion.Euler(target,0,0),1-Mathf.Exp(-dt*(23-2*(i%4))));
                }
                EmptyArmCycle(locomotionWeight,runBlend,beat,dt);
            }
            FlexGloves(dt,loosePalm:loose);
            if(mode==0&&ReviewAdjust!=0&&loose)CheckGear(ReviewAdjust,ReviewAdjust==2?-1:1,frame/60,1,true);
            double t=Time.realtimeSinceStartupAsDouble;
            // Isolated clip playback bypasses AdvancePatrol. Give its foot
            // solver the same heading as an actor travelling this path.
            var savedTravel=patrolVelocity;
            patrolVelocity=facing*Vector3.forward*speed;
            FollowSlope(dt,enhance);
            patrolVelocity=savedTravel;
            LabIK=(Time.realtimeSinceStartupAsDouble-t)*1000;
        }
    }

    public sealed partial class ValleyTape
    {
        IEnumerator ReviewHumanLab(string folder,bool smoke){
            shootingReview=true;
            player.GetComponent<ValleyWeather>().SetSky(ValleyWeather.Sky.Fair);
            var at=ValleyManifest.Point(player.world.Map.spawn);
            player.Warp(at,270);
            player.GetComponent<ValleyYunmi>().ThirdPerson=true;
            player.GetComponent<ValleyNajin>().ReviewSlide=true;
            FieldUniform.ReviewDress(0,player);
            yield return new WaitForSeconds(.5f);
            player.enabled=false;
            // The held-item update stops with the player. Do not leave either
            // palm locked to the last first-person weapon under the camera.
            player.GetComponent<ValleyNajin>().RestoreDisplay();
            player.hands.CurrentLeft?.Visible(false);
            player.hands.CurrentRight?.Visible(false);
            if(player.StrategicView)player.StrategicView.HumanInspector=true;
            player.Equipment.PresentationRoot.gameObject.SetActive(false);
            var lab=gameObject.AddComponent<ValleyHumanLab>();
            lab.Open(player,smoke);
            if(!smoke)yield break;
            Time.captureDeltaTime=1/60f;
            yield return new WaitForEndOfFrame();
            var flags=System.Environment.GetCommandLineArgs();
            bool grades=System.Array.IndexOf(flags,"--grade-motion")>=0;
            if(grades&&System.Array.IndexOf(flags,"--grade-only")>=0){
                bool checkedRoute=false;
                yield return ReviewGrades(folder,lab,(_,ok)=>checkedRoute=ok);
                Application.Quit(checkedRoute?0:1);
                yield break;
            }
            var rows=new StringBuilder("model,clip,improved,tick,phase,side,loaded,ankleX,ankleY,ankleZ,drift,poseMs,ikMs\n");
            bool pass=true;
            int photos=0;
            for(int model=0;model<3;model++){
                if(model==2){
                    lab.Select(model,0);
                    for(int k=0;k<90;k++){
                        lab.Turn(k<25?0:k<53?42:95);
                        lab.Focus(1);
                        yield return null;yield return new WaitForEndOfFrame();
                        if(k is 15 or 37 or 67){
                            SaveIndexFrame(folder,$"Human-Face-{k}",null);photos++;
                            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--cloth-cut")>=0)lab.CaptureClothCut(folder,k);
                        }
                    }
                    if(System.Array.IndexOf(flags,"--face-fixation")>=0)
                        yield return ReviewFixation(folder,lab,(count,ok)=>{photos+=count;pass&=ok;});
                    if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--human-hero")>=0)
                    for(int pace=1;pace<=2;pace++){
                        lab.Select(2,pace);
                        lab.Turn(65);
                        float maxGap=0;
                        for(int k=0;k<46;k++){
                            lab.Seek(k);
                            yield return null;yield return new WaitForEndOfFrame();
                            if(k is 9 or 16 or 22 or 28 or 40){
                                SaveIndexFrame(folder,$"Human-2-{pace}-1-{k:D2}",null);photos++;
                            }
                            var hero=player.GetComponent<ValleyNajin>();
                            pass&=hero.FieldBody.gameObject.activeInHierarchy&&float.IsFinite(hero.ReviewLegError);
                            maxGap=Mathf.Max(maxGap,lab.HandGap());
                        }
                        pass&=maxGap<.003f;
                        Debug.Log($"HUMAN PALM pace={pace} peakMm={maxGap*1000:F4} pass={maxGap<.003f}");
                    }
                    lab.Select(2,0);
                    yield return null;yield return new WaitForEndOfFrame();
                    continue;
                }
                foreach(int clip in new[]{1,2,11,12}){
                    lab.Select(model,clip);
                    bool movement=clip<3;
                    for(int version=movement?0:1;version<=1;version++){
                        lab.enhanced=version==1;
                        lab.Turn(movement?68:48);
                        lab.Focus(0);
                        var last=new Vector3[2];
                        int loaded=0,count=0;
                        float previous=-1,sum=0,max=0;
                        float swingMin=float.PositiveInfinity,swingMax=float.NegativeInfinity;
                        float twist=0,rearReach=0;
                        for(int k=0;k<(movement?68:25);k++){
                            lab.Seek(k);
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            var actor=lab.Actor;
                            if(!actor||!actor.Figure.gameObject.activeInHierarchy){pass=false;break;}
                            if(movement){
                                var palms=actor.LabJoints[8].position-actor.LabJoints[14].position;
                                float swing=Vector3.Dot(actor.Figure.forward,palms);
                                swingMin=Mathf.Min(swingMin,swing);swingMax=Mathf.Max(swingMax,swing);
                            }else twist=Mathf.Max(twist,actor.ReviewTwistGap);
                            int mask=0;
                            for(int side=0;side<2;side++){
                                var p=actor.LabJoints[11+6*side].position;
                                bool planted=actor.LabLoaded(side);
                                if(planted)mask|=1<<side;
                                else if(movement)rearReach=Mathf.Max(rearReach,Vector3.Dot(actor.Figure.forward,actor.Figure.position-p));
                                float slip=-1;
                                if(movement&&k>2&&planted&&actor.LabGait>previous&&(loaded&(1<<side))!=0){
                                    slip=Vector3.ProjectOnPlane(last[side]-p,Vector3.up).magnitude;
                                    sum+=slip;max=Mathf.Max(max,slip);count++;
                                }
                                if(!float.IsFinite(p.sqrMagnitude)||actor.LabJoints[11+6*side].lossyScale.x<.2f)pass=false;
                                rows.AppendLine(System.FormattableString.Invariant($"{model},{clip},{version},{k},{actor.LabGait:F4},{side},{planted},{p.x:F5},{p.y:F5},{p.z:F5},{slip:F6},{lab.PoseMs:F4},{actor.LabIK:F4}"));
                                last[side]=p;
                            }
                            previous=actor.LabGait;loaded=mask;
                            if(k is 6 or 15||movement&&k is 9 or 26 or 44){
                                SaveIndexFrame(folder,$"Human-{model}-{clip}-{version}-{k:D2}",null);photos++;
                            }
                        }
                        if(movement){
                            float mean=sum/Mathf.Max(1,count);
                            Debug.Log($"HUMAN GAIT model={model} mode={clip} enhance={version} n={count} driftMean={mean:F5} peak={max:F5}");
                            Debug.Log($"HUMAN FOOT ARC model={model} mode={clip} enhance={version} rearMetres={rearReach:F4}");
                            Debug.Log($"HUMAN ARM ARC model={model} mode={clip} enhance={version} travel={swingMin:F4}/{swingMax:F4}");
                            if(version==1)pass&=count>=8&&mean<.012f&&max<.045f&&(!ValleyCharacterDemo.NaturalPatrol||swingMin<-.055f&&swingMax>.055f);
                        }else{
                            Debug.Log($"HUMAN ROLL model={model} mode={clip} peakMm={twist*1000:F4} last={lab.Actor.ReviewRoll:F1}");
                            pass&=twist<.0005f;
                        }
                    }
                }
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--human-channels")>=0){
                lab.Focus(0);lab.Turn(35);
                for(int c=1;c<ValleyHumanChannels.Names.Length;c++){
                    lab.Channel(c);
                    yield return null;yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,$"Channel-{c}",null);photos++;
                    pass&=lab.ActiveChannel==c;
                }
                lab.Channel(0);
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--human-atlas")>=0)
                yield return ReviewHumanAtlas(folder,lab,(count,ok)=>{photos+=count;pass&=ok;});
            File.WriteAllText(Path.Combine(folder,"Human.csv"),rows.ToString());
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--human-fidelity")>=0)
                yield return ReviewHumanFidelity(folder,lab,(count,ok)=>{photos+=count;pass&=ok;});
            if(grades)yield return ReviewGrades(folder,lab,(count,ok)=>{photos+=count;pass&=ok;});
            Debug.Log($"HUMAN LAB photos={photos} pass={pass}");
            Application.Quit(pass?0:1);
        }
    }

    // This inspector is attached only by the explicit command-line review.
    [DefaultExecutionOrder(520)]
    internal sealed partial class ValleyHumanLab : MonoBehaviour
    {
        static readonly float[] speeds={.1f,.25f,.5f,1,2};
        static readonly string[] views={"BODY","FACE","LEFT PALM","RIGHT PALM","L FOOT","R FOOT","L SHOULDER","R SHOULDER"};
        static readonly string[] angles={"FRONT","RIGHT","BACK","LEFT","3/4","REAR 3/4","TOP","LOW"};
        static readonly string[] heroMoves={"IDLE","WALK","RUN"};
        static readonly string[] moves={"IDLE","WALK","RUN","SOURCE","LIFT","CARRY","SPRINT","TURN","DROP","RETURN","HOLD","AIM","RELOAD"};
        static readonly int[] starts={0,0,0,0,0,42,87,145,240,269,0,0,1};
        static readonly int[] ends={240,150,150,366,42,87,145,240,269,366,40,40,40};
        static readonly string[] bodies={"BEAR","RABBIT","NAJIN"};
        static readonly int[] chain={-1,15,16,17,3,18,5,0,7,0,9,2,11,12,13,0,1,1,1,8,10,19,20,4,6};
        readonly FrameTiming[] timings=new FrameTiming[1];
        ProfilerRecorder draws,triangles,physics;
        ValleyPlayer player;
        ValleyNajin rig;
        Camera view;
        internal ValleyCharacterDemo Actor {get;private set;}
        internal double PoseMs {get;private set;}
        Transform[] bones;
        int model,clip,focus,rate=3,joint,sky;
        float frame,azimuth=35,elevation=4,distance=1.85f,prior=-1,accum;
        float lightYaw,energy;
        Quaternion lightBasis;
        Light sun;
        Vector3 origin,heroOrigin;
        float lastHeroFrame=-1,clothStep,gradeSeconds;
        bool clothReset;
        internal float InspectionSpeed;
        // The inspector repeats one stride across the same piece of terrain.
        // Match the root to the terrain just as the live controller does.
        // Deliberately keep all previous sole contacts and independent probes.
        static readonly RaycastHit[] baseHits=new RaycastHit[12];
        internal static Vector3 TerrainPose(Vector3 at,Transform owner){
            int n=Physics.RaycastNonAlloc(at+Vector3.up*.4f,Vector3.down,baseHits,.85f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float height=float.NegativeInfinity;
            for(int i=0;i<n;i++){
                var h=baseHits[i];
                if(h.normal.y<.55f||h.collider.transform.IsChildOf(owner)||
                    h.collider is CharacterController||Mathf.Abs(h.point.y-at.y)>.32f)continue;
                height=Mathf.Max(height,h.point.y);
            }
            if(float.IsFinite(height))at.y=height;
            return at;
        }
        Quaternion facing;
        internal bool enhanced=true;
        bool smoke,paused,debug=true,axes,markers=true,controls=true,loop=true;
        bool air,cloth=true,hair=true;
        float heading,strength;
        readonly ValleyHumanChannels channels=new();
        internal int ActiveChannel=>channels.View;
        internal void Channel(int index){
            if(Actor)channels.Apply(index,Actor.Figure,bones,joint);
            else channels.Apply(index,rig.FieldBody,bones,joint,player.hands.CurrentLeft?.frame,player.hands.CurrentRight?.frame);
        }
        internal float HandGap(){
            float gap=0;
            for(int i=0;i<2;i++){
                var hand=i==0?player.hands.CurrentLeft:player.hands.CurrentRight;
                if(hand==null||!hand.frame||!hand.frame.gameObject.activeInHierarchy)return 1;
                var at=2*bones[23+i].position-bones[4+i*2].position;
                gap=Mathf.Max(gap,Vector3.Distance(at,hand.frame.position));
            }
            return gap;
        }
        int measured,rangeJoint;
        Vector3 rangeLow,rangeHigh;
        Quaternion restTurn;
        bool firstRange=true;
        int sampled;
        float maxPalmDistance;
        void MeasureJoint(){
            Quaternion local=bones[joint].localRotation;
            if(firstRange||rangeJoint!=joint){
                firstRange=false;
                rangeJoint=joint;
                restTurn=local;
                rangeLow=rangeHigh=Vector3.zero;
                sampled=0;
                maxPalmDistance=0;
            }
            var euler=(Quaternion.Inverse(restTurn)*local).eulerAngles;
            var change=new Vector3(Mathf.DeltaAngle(0,euler.x),Mathf.DeltaAngle(0,euler.y),Mathf.DeltaAngle(0,euler.z));
            rangeLow=Vector3.Min(rangeLow,change);rangeHigh=Vector3.Max(rangeHigh,change);
            sampled++;
            if(Actor&&clip>=10&&Actor.patrolEagle!=null)
                for(int side=0;side<2;side++)
                    maxPalmDistance=Mathf.Max(maxPalmDistance,Vector3.Distance(Actor.LabContact(side==0),Actor.LabPalm(side)));
        }
        float fps;
        double cpu,gpu;
        internal void Open(ValleyPlayer p,bool auto){
            player=p;view=p.view;smoke=paused=auto;controls=debug=!auto;
            rig=p.GetComponent<ValleyNajin>();
            heroOrigin=p.transform.position;
            origin=heroOrigin+p.transform.forward*3;
            if(Physics.Raycast(origin+Vector3.up*1.5f,Vector3.down,out var hit,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))origin=hit.point;
            facing=Quaternion.LookRotation(-p.transform.forward);
            sun=RenderSettings.sun;
            if(sun){lightBasis=sun.transform.rotation;energy=sun.intensity;}
            draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
            triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);
            physics=ProfilerRecorder.StartNew(ProfilerCategory.Physics,"Physics.Simulate",2);
            Select(0,0);
        }
        internal void Select(int who,int motion)=>Select(who,motion,false);
        void Select(int who,int motion,bool carry){
            channels.Restore();
            foreach(var probe in shoes){probe.ankle=null;probe.count=0;}
            bool rebuild=!Actor||model!=who||(clip>=10)!=(motion>=10)||Actor.Fallen||Actor.Rising;
            if(model==2&&who!=2){
                player.transform.position=heroOrigin;
                player.hands.CurrentLeft?.Visible(false);
                player.hands.CurrentRight?.Visible(false);
            }
            model=who;clip=who==2?Mathf.Clamp(motion,0,2):motion;
            lastHeroFrame=-1;
            joint=0;prior=-1;firstRange=true;frame=starts[clip];
            if(rebuild&&Actor){Actor.gameObject.SetActive(false);Destroy(Actor.gameObject);Actor=null;}
            if(model==2){
                bones=rig.LabJoints;
            }else{
                if(!Actor){
                    Actor=player.Facilities.CreateAnimationDemo();
                    var rules=SchoolRules.Current;
                    var style=rules.Draw(52746+who*131,rules.storiesThrough);
                    style.rabbit=who!=0;
                    if(carry){style.torso=1;style.hood=who!=0;style.helmet=who==0?1:0;style.Reset();}
                    Actor.BeginPatrol(origin,style.rabbit,player.transform,1,style);
                    Actor.enabled=false;Actor.recordTwist=true;
                    if(clip>=10)Actor.LabArm();
                    Actor.exposure=ValleyExposure.Bind(player,Actor,true);
                }
                bones=Actor.LabJoints;
            }
            rig.enabled=false;
            rig.FieldBody.gameObject.SetActive(model==2);
            Focus(0);
        }
        internal void Turn(float yaw){azimuth=yaw;elevation=4;}
        internal void Focus(int area){focus=area;distance=area==0?1.86f:area==1?.52f:area>=6?.62f:.41f;}
        internal void Seek(float t){frame=Mathf.Clamp(t,starts[clip],ends[clip]-.01f);}
        void Update(){
            if(!player)return;
            clothStep=0;clothReset=false;
            if(gradePilot){clothStep=GradeDt;gradeSeconds+=GradeDt;WalkGrade();return;}
            if(!smoke){
                Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
                if(Input.GetKeyDown(KeyCode.Space))Command(KeyCode.Space);
                if(Input.GetKeyDown(KeyCode.F2))Command(KeyCode.F2);
                if(Input.GetKeyDown(KeyCode.RightArrow))Command(KeyCode.RightArrow);
                if(Input.GetKeyDown(KeyCode.LeftArrow))Command(KeyCode.LeftArrow);
                if(Input.GetMouseButton(1)){
                    azimuth+=Input.GetAxisRaw("Mouse X")*4;
                    elevation=Mathf.Clamp(elevation-Input.GetAxisRaw("Mouse Y")*3,-86,86);
                }
                distance=Mathf.Clamp(distance*Mathf.Exp(-.19f*Input.mouseScrollDelta.y),.10f,6);
            }
            TickClock(Time.deltaTime);
            if(model==2&&smoke&&clip==0)frame+=1;
            if(Actor&&(Actor.Fallen||Actor.Rising)){
                clothStep=Time.deltaTime;
                Actor.ReviewRiseStep();
                if(!Actor.Fallen&&!Actor.Rising)prior=-1;
                return;
            }
            if(Actor&&frame!=prior){
                double start=Time.realtimeSinceStartupAsDouble;
                float dt=prior<0||Mathf.Abs(frame-prior)>4?0:Mathf.Abs(frame-prior)/(clip<3?60:30);
                clothReset=prior<0||frame<prior||frame-prior>4;
                clothStep=clothReset?0:dt;
                Actor.LabPose(clip,frame,dt,origin,facing,enhanced);
                PoseMs=(Time.realtimeSinceStartupAsDouble-start)*1000;
            }
            prior=frame;
            if(smoke)return;
            FrameTimingManager.CaptureFrameTimings();
            measured++;accum+=Time.unscaledDeltaTime;
            if(accum>.4f){
                fps=measured/accum;measured=0;accum=0;
                if(FrameTimingManager.GetLatestTimings(1,timings)>0){cpu=timings[0].cpuFrameTime;gpu=timings[0].gpuFrameTime;}
            }
        }
        void LateUpdate(){
            if(!player||bones==null)return;
            bool hero=model==2;
            if(hero&&gradePilot){
                double start=Time.realtimeSinceStartupAsDouble;
                rig.GradeFrame(GradeDt);
                PoseMs+=(Time.realtimeSinceStartupAsDouble-start)*1000;
            }else if(hero&&frame!=lastHeroFrame){
                bool reset=lastHeroFrame<0||frame<lastHeroFrame||frame-lastHeroFrame>4;
                float dt=reset?1/60f:(frame-lastHeroFrame)/60;
                double start=Time.realtimeSinceStartupAsDouble;
                clothStep=dt;clothReset=reset;
                rig.LabFrame(heroOrigin,InspectionSpeed>0?InspectionSpeed:clip==2?5.05f:clip==1?2.4f:0,frame/60,dt,reset);
                lastHeroFrame=frame;
                PoseMs=(Time.realtimeSinceStartupAsDouble-start)*1000;
            }
            if(!hero&&rig.FieldBody.gameObject.activeSelf)rig.FieldBody.gameObject.SetActive(false);
            if(!smoke&&debug&&bones[joint])MeasureJoint();
            if(!smoke&&controls&&debug&&shoeDebug)ProbeSoles();
            var root=hero?rig.FieldBody:Actor.Figure;
            int index=hero?focus switch{1=>2,2=>4,3=>6,4=>19,5=>20,6=>3,7=>5,_=>0}:
                focus switch{1=>5,2=>8,3=>14,4=>11,5=>17,6=>6,7=>12,_=>1};
            var centre=focus==0?root.position+Vector3.up*.52f:bones[index].position;
            if(Actor&&Actor.Fallen&&focus==0)centre=Actor.Position;
            if(gradePilot&&gradeCarry)centre=bones[hero?1:3].TransformPoint(new Vector3(0,-.10f,-.055f));
            if(focus==1)centre+=root.up*.07f;
            if(focus>=6)centre=Vector3.Lerp(centre,bones[index+1].position,.31f);
            var left=hero?player.hands.CurrentLeft?.frame:null;
            var right=hero?player.hands.CurrentRight?.frame:null;
            if(left&&focus==2)centre=left.position+left.forward*.045f;
            if(right&&focus==3)centre=right.position+right.forward*.045f;
            var offset=Quaternion.AngleAxis(azimuth,Vector3.up)*Quaternion.AngleAxis(-elevation,root.right)*root.forward;
            view.nearClipPlane=.015f;view.fieldOfView=40;
            // Hand chains can live under the camera. Preserve their solved world
            // transforms through this second camera move just like ValleyNajin.Camera.
            var item=hero&&gradePilot?player.Equipment.PresentationRoot:null;
            var ip=item?item.position:default;var ir=item?item.rotation:default;
            var lp=left?left.position:default;var lr=left?left.rotation:default;
            var rp=right?right.position:default;var rr=right?right.rotation:default;
            view.transform.SetPositionAndRotation(centre+offset*distance,Quaternion.LookRotation(-offset,Vector3.up));
            // A paused or fractional frame must also hold the cloth, wind
            // phase and hanging gear. Scrubbing backwards resets their inertia.
            float clock=gradePilot?gradeSeconds:frame/(clip<3?60:30);
            if(Actor&&(Actor.Fallen||Actor.Rising))clock=Time.time;
            ValleyClothEdge.ObservePose(view.transform.position,cloth?clothStep:0,clock,
                clothReset||!cloth,air?rig.LabWind:null);
            if(item)item.SetPositionAndRotation(ip,ir);
            if(left)left.SetPositionAndRotation(lp,lr);
            if(right)right.SetPositionAndRotation(rp,rr);
        }
        void OnDestroy(){
            channels.Restore();
            if(lightMode!=0)KeyLight(0);
            if(!player)return;
            if(player.StrategicView)player.StrategicView.HumanInspector=false;
            draws.Dispose();triangles.Dispose();physics.Dispose();
            if(Actor)Destroy(Actor.gameObject);
            if(rig){
                rig.enabled=true;rig.ReviewStepSeconds=null;
                rig.LabWind=null;rig.LabHair=rig.LabCloth=true;
            }
            if(sun){sun.transform.rotation=lightBasis;sun.intensity=energy;}
        }
        static string Number(ProfilerRecorder counter,float divisor=1)=>counter.Valid&&counter.Count>0?(counter.LastValue/divisor).ToString(divisor==1?"F0":"F2"):"--";
        static string TimeText(double value)=>value>0?value.ToString("F2"):"--";

        Vector2 ScreenPoint(Vector3 p){
            var s=view.WorldToScreenPoint(p);
            return new Vector2(s.x,Screen.height-s.y);
        }
        static void Dot(Vector2 at,Color color,float size){
            var saved=GUI.color;GUI.color=color;
            GUI.DrawTexture(new Rect(at.x-size*.5f,at.y-size*.5f,size,size),Texture2D.whiteTexture);
            GUI.color=saved;
        }
        void Link(Vector3 from,Vector3 to,Color color,float width=1){
            var a=ScreenPoint(from);var d=ScreenPoint(to)-a;
            var m=GUI.matrix;var c=GUI.color;GUI.color=color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,a);
            GUI.DrawTexture(new Rect(a.x,a.y-width*.5f,d.magnitude,width),Texture2D.whiteTexture);
            GUI.matrix=m;GUI.color=c;
        }
        void PoseOverlay(){
            if(Event.current.type!=EventType.Repaint)return;
            bool hero=model==2;
            for(int i=0;i<bones.Length;i++){
                var t=bones[i];
                if(!t||Vector3.Dot(view.transform.forward,t.position-view.transform.position)<.01f)continue;
                int p=hero?(i<chain.Length?chain[i]:-1):Actor.LabParent(i);
                if(p>=0)Link(bones[p].position,t.position,Color.cyan,1.3f);
                Dot(ScreenPoint(t.position),i==joint?Color.yellow:Color.white,i==joint?7:4);
                if(axes){
                    Link(t.position,t.position+t.right*.035f,Color.red,2);
                    Link(t.position,t.position+t.up*.035f,Color.green,2);
                    Link(t.position,t.position+t.forward*.035f,Color.blue,2);
                }
            }
            if(shoeDebug)DrawSoles();
            if(!markers)return;
            // A pose balance proxy, not a measured anthropometric centre of mass.
            var hip=bones[hero?0:1].position;
            var centre=.43f*hip+.30f*bones[hero?1:3].position+.14f*bones[hero?2:5].position+
                .065f*(bones[hero?8:10].position+bones[hero?10:16].position);
            Dot(ScreenPoint(centre),Color.magenta,9);
            if(Physics.Raycast(centre,Vector3.down,out var floor,1.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                Link(centre,floor.point,Color.magenta);
            for(int side=0;side<2;side++){
                var foot=bones[hero?19+side:11+6*side].position;
                var root=hero?rig.FieldBody:Actor.Figure;
                var below=new Vector3(foot.x,root.position.y,foot.z);
                var probe=below+Vector3.up*.42f;
                RaycastHit ground;
                bool grounded=hero?Physics.Raycast(probe,Vector3.down,out ground,.9f,player.interactionMask,QueryTriggerInteraction.Ignore)
                    :Actor.GroundBelow(probe,.9f,out ground);
                if(grounded&&ground.normal.y>.55f&&!ground.collider.transform.IsChildOf(player.transform))
                    below=ground.point;
                float ankle=hero?ValleyNajinAssets.Point(ValleyNajinAssets.Data.rig[19+side].at).y*ValleyNajin.ChildScale:.088f*Actor.ActorScale;
                var sole=foot-Vector3.up*ankle;
                float gap=sole.y-below.y;
                var tint=gap<-.012f?Color.red:gap<.012f?Color.green:Color.yellow;
                Dot(ScreenPoint(below),tint,7);
                Link(below,sole,tint,2);
                if(!hero&&clip>=10&&Actor.patrolEagle!=null){
                    var target=Actor.LabContact(side==0);
                    Dot(ScreenPoint(target),Color.yellow,7);
                    var palm=Actor.LabPalm(side);
                    var error=Vector3.Distance(palm,target);
                    var c=error>.022f?Color.red:error>.006f?Color.yellow:Color.green;
                    Dot(ScreenPoint(palm),c,4);
                    Link(palm,target,c,2);
                }
            }
            if(hero)for(int side=0;side<2;side++){
                var hand=side==0?player.hands.CurrentLeft:player.hands.CurrentRight;
                if(hand==null)continue;
                Vector3 wrist=2*bones[23+side].position-bones[4+2*side].position;
                Link(wrist,hand.frame.position,Color.red,3);
                for(int i=0;i<5;i++)Dot(ScreenPoint(hand.DigitPad(i)),Color.green,4);
            }
            if(!hero)foreach(var tip in Actor.LabTips)
                if(tip)Link(tip.parent.position,tip.position,Color.green,2);
        }
        Vector2 scroll;
        void OnGUI(){
            if(smoke||!controls||!player||bones==null)return;
            if(debug)PoseOverlay();
            GUILayout.BeginArea(new Rect(8,8,264,Screen.height-16),GUI.skin.box);
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("HUMAN   /   KINEMATICS      F2 hide");
            int next=GUILayout.SelectionGrid(model,bodies,3);
            if(next!=model)Select(next,0);
            {
                int m=GUILayout.SelectionGrid(clip,model==2?heroMoves:moves,3);
                if(m!=clip)Select(model,m);
                float to=GUILayout.HorizontalSlider(frame,starts[clip],ends[clip]-.01f);
                if(Mathf.Abs(frame-to)>.001f){Seek(to);paused=true;}
                GUILayout.BeginHorizontal();
                if(GUILayout.Button(" < "))Command(KeyCode.LeftArrow);
                GUILayout.Label(frame.ToString("F1"));
                if(GUILayout.Button(" > "))Command(KeyCode.RightArrow);
                loop=GUILayout.Toggle(loop,"Loop");
                GUILayout.EndHorizontal();
            }
            if(GUILayout.Button(paused?"Play   [Space]":"Pause   [Space]"))paused=!paused;
            rate=GUILayout.SelectionGrid(rate,new[]{"0.1","0.25","0.5","1x","2x"},5);
            if(model!=2&&clip is 1 or 2){
                bool improved=GUILayout.Toggle(enhanced,"Distance matched feet");
                if(improved!=enhanced){enhanced=improved;prior=-1;}
            }
            GUILayout.Label("CAMERA   /   RMB orbit + wheel");
            int angle=GUILayout.SelectionGrid(-1,angles,3);
            if(angle>=0){Turn(new float[]{0,90,180,-90,45,135,0,0}[angle]);if(angle>=6)elevation=angle==6?82:-14;}
            int f=GUILayout.SelectionGrid(focus,views,2);if(f!=focus)Focus(f);
            distance=GUILayout.HorizontalSlider(distance,.12f,3.2f);
            debug=GUILayout.Toggle(debug,"Skeleton");
            if(debug){
                axes=GUILayout.Toggle(axes,"Local axes");
                markers=GUILayout.Toggle(markers,"Balance / contact overlay");
                shoeDebug=GUILayout.Toggle(shoeDebug,"Outsole clearance");
                if(shoeDebug)foreach(var sole in shoes)
                    GUILayout.Label(sole.hits==0?"No shoe surface":$"{sole.hits} probes   {sole.gap*1000:F1} mm");
                int chosen=Mathf.RoundToInt(GUILayout.HorizontalSlider(joint,0,bones.Length-1));
                if(chosen!=joint){
                    joint=chosen;
                    if(ActiveChannel==4)Channel(4);
                }
                GUILayout.Label($"{bones[joint].name}   {bones[joint].localEulerAngles:F0}");
                GUILayout.Label($"Local range from first pose   {sampled} f\nMin {rangeLow:F0}    Max {rangeHigh:F0}");
                if(!Actor)GUILayout.Label($"Wrist continuity   {HandGap()*1000:F2} mm");
                if(Actor&&clip>=10)GUILayout.Label($"Palm to grip target   peak {maxPalmDistance*1000:F1} mm");
                if(GUILayout.Button("Reset sampled range"))firstRange=true;
            }
            int pass=GUILayout.SelectionGrid(ActiveChannel,ValleyHumanChannels.Names,3);
            if(pass!=ActiveChannel)Channel(pass);
            GUILayout.Label(channels.Hint);
            if(model==2)hair=GUILayout.Toggle(hair,"Hair dynamics");
            cloth=GUILayout.Toggle(cloth,"Cloth dynamics");
            air=GUILayout.Toggle(air,"Override wind");
            if(air){
                heading=GUILayout.HorizontalSlider(heading,-180,180);
                strength=GUILayout.HorizontalSlider(strength,0,10);
                GUILayout.Label($"Yaw {heading:F0}    Speed {strength:F1} m/s");
            }
            rig.LabWind=air?Quaternion.Euler(0,heading,0)*Vector3.forward*strength:null;
            rig.LabHair=hair;rig.LabCloth=cloth;
            if(Actor&&!Actor.Fallen&&!Actor.Rising&&clip<3&&GUILayout.Button("Gravity   /   fall and recover")){
                channels.Restore();
                Actor.BikeCrash(Actor.Figure.right*.33f+Vector3.up*.31f,0);
            }
            int setting=GUILayout.SelectionGrid(sky,new[]{"Clear","Mist","Honey","Rain"},4);
            if(setting!=sky){
                KeyLight(0);
                sky=setting;player.GetComponent<ValleyWeather>().SetSky((ValleyWeather.Sky)sky);
                if(sun){lightBasis=sun.transform.rotation;lightYaw=0;}
            }
            if(sun)InspectLight();
            if(sun&&lightMode==0){
                GUILayout.Label("Light orbit  /  intensity");
                float y=GUILayout.HorizontalSlider(lightYaw,-180,180),b=GUILayout.HorizontalSlider(sun.intensity,0,3);
                if(y!=lightYaw){lightYaw=y;sun.transform.rotation=Quaternion.AngleAxis(y,Vector3.up)*lightBasis;}
                if(b!=sun.intensity)sun.intensity=b;
            }
            GUILayout.Label($"FPS  {fps:F1}      Bones  {bones.Length}\nCPU  {TimeText(cpu)}   GPU  {TimeText(gpu)} ms\nDraws  {Number(draws)}   Tris  {Number(triangles)}\nPhysics  {Number(physics,1e6f)} ms");
            if(Actor)GUILayout.Label($"Pose  {PoseMs:F3}    Foot IK  {Actor.LabIK:F3} ms");
            else GUILayout.Label($"Hero pose  {PoseMs:F3} ms");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
