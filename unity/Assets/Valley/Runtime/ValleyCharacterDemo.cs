using System;
using System.IO;
using System.Collections.Generic;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo : MonoBehaviour
    {
        [Serializable] sealed class Bone {public string name; public int parent; public float[] rest;}
        [Serializable] sealed class Foot {public int frame; public bool run; public string bank; public float[] at;}
        [Serializable] sealed class Recipe {public Bone[] bones;public int frames,rate;public Foot[] events;}
        const int PoseWidth=10;
        Recipe recipe;
        ValleyAudio audio;
        Transform body,cargo;
        Transform[] joints;
        float[] poses;
        float elapsed;
        int lastFrame;
        internal bool Holding => cargo && cargo.gameObject.activeSelf;
        internal int BoneCount => joints?.Length??0;
        internal float ActorScale=>body.lossyScale.y;
        internal Vector3 Position => Fallen&&physicalBones[1]?physicalBones[1].position:body.position;

        // Shared read-only source data. Each actor still owns its skin and transforms.
        static Recipe sharedRecipe;
        static Mesh sourceSkin,sourceBox,patrolSkin;
        static Mesh[] costumes;
        static BoneWeight[] sourceWeights;
        static float[] motionFrames;
        internal static void PrepareActors()
        {
            if(sourceSkin&&sourceBox&&costumes?.Length>0&&costumes[0])return;
            // First use otherwise blocks the patrol on its first reload.
            PrepareGestures();
            PrepareKit();
            _=SchoolRules.Current;
            const string folder="ValleyDemo/";
            var recipe=JsonUtility.FromJson<Recipe>(Resources.Load<TextAsset>(folder+"Rig").text);
            var models=Resources.LoadAll<Mesh>(folder+"Models");
            var bind=Array.Find(models,mesh=>mesh.name.StartsWith("ValleyMesh-0-",StringComparison.Ordinal));
            var box=Array.Find(models,mesh=>mesh.name.StartsWith("ValleyMesh-1-",StringComparison.Ordinal));
            var weights=new BoneWeight[bind.vertexCount];
            var data=Resources.Load<TextAsset>(folder+"Motion");
            using var file=new MemoryStream(data.bytes);
            using var gzip=new GZipStream(file,CompressionMode.Decompress);
            using var reader=new BinaryReader(gzip);
            for(int i=0;i<weights.Length;i++)
            {
                weights[i].boneIndex0=reader.ReadUInt16();weights[i].weight0=reader.ReadSingle();
                weights[i].boneIndex1=reader.ReadUInt16();weights[i].weight1=reader.ReadSingle();
                weights[i].boneIndex2=reader.ReadUInt16();weights[i].weight2=reader.ReadSingle();
                weights[i].boneIndex3=reader.ReadUInt16();weights[i].weight3=reader.ReadSingle();
            }
            var poses=new float[recipe.frames*(recipe.bones.Length+2)*PoseWidth];
            for(int i=0;i<poses.Length;i++) poses[i]=reader.ReadSingle();
            costumes=Resources.LoadAll<Mesh>(folder+"Mascots");
            sharedRecipe=recipe;sourceSkin=bind;sourceBox=box;
            sourceWeights=weights;motionFrames=poses;
        }

        public void Bind(Transform map,Material material,ValleyAudio sound)
        {
            PrepareActors();
            audio=sound;recipe=sharedRecipe;poses=motionFrames;
            var bind=sourceSkin;var box=sourceBox;
            transform.SetParent(map,false);
            body=Node(transform,"Procedural character");
            cargo=Node(transform,"Two-hand box");
            joints=new Transform[recipe.bones.Length];
            for(int i=0;i<joints.Length;i++)
            {
                var bone=recipe.bones[i];
                joints[i]=Node(bone.parent<0 ? body : joints[bone.parent],bone.name);
                Apply(joints[i],bone.rest,0);
            }
            // All actors use the same rest pose. Renderers still own independent bones.
            if(!patrolSkin){
                var mesh=Object.Instantiate(bind);
                mesh.name="Skinned Valley character demo";
                var matrices=new Matrix4x4[joints.Length];
                for(int i=0;i<joints.Length;i++) matrices[i]=joints[i].worldToLocalMatrix*body.localToWorldMatrix;
                mesh.bindposes=matrices;
                mesh.boneWeights=sourceWeights;
                patrolSkin=mesh;
            }
            var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=patrolSkin;
            skin.bones=joints;
            skin.rootBone=joints[0];
            skin.sharedMaterial=material;
            skin.localBounds=new Bounds(new Vector3(0,.92f,0),new Vector3(1.9f,2.9f,1.6f));
            cargo.gameObject.AddComponent<MeshFilter>().sharedMesh=box;
            cargo.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            Present(0);
        }

        static Transform Node(Transform parent,string name)
        {
            var node=new GameObject(name).transform;
            node.SetParent(parent,false);
            return node;
        }

        CapsuleCollider patrolCollider;
        SkinnedMeshRenderer skin;
        ValleyGait.Momentum momentum;
        Vector3 home,patrolVelocity,impactDirection;
        Rigidbody[] physicalBones;
        float gait,flinch,runBlend;
        Vector2 runningLoad,runningLoadRate;
        float previousSpeed;
        readonly float[] soleRise=new float[2];
        struct FootSupport {
            Vector3 contact;
            bool planted,releasing;
            internal Vector3 Hold(Vector3 heel,float height,float scale){
                // Release at toe-off. No replant until the next swing, even on a hard turn.
                if(height>.18f){planted=releasing=false;return heel;}
                if(releasing)return heel;
                if(!planted){
                    if(height>.123f)return heel;
                    contact=heel;planted=true;
                }
                var offset=contact-heel;offset.y=0;
                float range=offset.magnitude/scale;
                if(range>=.165f){releasing=true;return heel;}
                float lift=Mathf.InverseLerp(.115f,.18f,height);
                float turn=Mathf.InverseLerp(.055f,.165f,range);
                return heel+offset*Mathf.SmoothStep(1,0,Mathf.Max(lift,turn));
            }
        }
        readonly FootSupport[] footSupport=new FootSupport[2];
        ValleyToeRelease leftToe,rightToe;
        internal Vector2 reviewToeShift,reviewKneeLift;

        // The clip translates an adult-scale root. The child takes shorter
        // steps, and covers the remainder of a sprint during flight.
        float stepSpan=.69f;
        internal float StepSpan=>stepSpan;
        internal ValleyGrade groundGrade;
        float StepSpanTarget(float speed)
        {
            // The source parcel walk contains a large pelvis drop and a long
            // unloaded interval. A shorter child step restores double support
            // at low speed. Keep the sprint clock bounded at high speed.
            float length=Mathf.Lerp(.593f,1.32f,runBlend)*(1+fit.span);
            float walk=Mathf.Min(2.75f,2.54f+.17f*groundGrade.Down+.16f*groundGrade.Steep);
            float cadence=Mathf.Lerp(walk,2.38f,runBlend);
            return Mathf.Max(length*groundGrade.StepScale(runBlend),speed/cadence);
        }
        void StepClock(float speed,float dt){
            stepSpan=Mathf.Lerp(stepSpan,StepSpanTarget(speed),1-Mathf.Exp(-dt*14));
            float cycles=Mathf.Min(2.75f,speed/stepSpan);
            gait=Mathf.Repeat(gait+cycles*25*dt,25);
        }
        static float StepDuty(float travel,float run,ValleyGrade grade)
        {
            float reach=Mathf.Lerp(.329f,.289f,run);
            reach*=Mathf.Lerp(1-.08f*grade.Up-.11f*grade.Down,grade.ReachScale,run);
            reach-=.019f*grade.Steep*(1-run);
            return Mathf.Min(.57f,2*reach/Mathf.Max(.001f,travel));
        }
        // Retreat at root speed through loading. The return arc has the
        // same velocity at both ends. Pitch over the heel, then the toe.
        internal static Vector3 StepArc(float cycle,float span,float run,float scale,out float pitch,out bool contact,ValleyGrade grade=default)
            =>StepArc(cycle,span,run,scale,out pitch,out contact,out _,grade);
        static Vector3 StepArc(float cycle,float span,float run,float scale,out float pitch,out bool contact,out float flight,ValleyGrade grade){
            float travel=span/scale;
            float duty=StepDuty(travel,run,grade);
            float reach=travel*duty*.5f;
            float strike=Mathf.Lerp(-7,-8,run)*(1-.82f*grade.Up+.54f*grade.Down);
            float push=Mathf.Lerp(13,19,run)*(1+.34f*grade.Up-.18f*grade.Down);
            contact=cycle<duty;
            flight=0;
            float z,lift;
            if(contact){
                float load=cycle/duty;
                pitch=strike*(1-Mathf.SmoothStep(0,1,load*3.6f))
                     +push*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,1,load));
                z=reach-cycle*travel;
                lift=0;
            }else{
                float t=flight=(cycle-duty)/(1-duty);
                float arch=Mathf.Sin(Mathf.PI*t);
                float end=travel*(1-duty)*t*(1-t)*(1-2*t);
                z=Mathf.Lerp(-reach,reach,t*t*(3-2*t))-end/(1+Mathf.Abs(end)*16);
                // The heel folds early in flight, then the knee comes through.
                float fold=run*arch*arch*(1-t)*(1-t);
                z-=.54f*fold;
                float room=grade.Lift-run*(.033f*grade.Down+.035f*grade.Steep);
                lift=(Mathf.Lerp(.116f,.302f,run)+room)*arch*arch*(1.32f-.64f*t+run*.13f*(1-t));
                pitch=arch*(Mathf.Lerp(14,34,run)*Mathf.Sin(2*Mathf.PI*t)+4)+38*fold
                    +push*(1-Mathf.SmoothStep(0,1,t*3.2f))
                    +strike*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1,t));
            }
            float clearance=ValleyOutsole.HeelLift(pitch,true);
            return new Vector3(0,.09024f+Mathf.Sqrt(lift*lift+clearance*clearance),z+grade.Lead);
        }
        float StepDistanceSquared()
        {
            if(!visitor)return float.PositiveInfinity;
            float sq=(visitor.position-body.position).sqrMagnitude;
            if(guide&&guide.view&&guide.StrategicView&&guide.StrategicView.Active)
                sq=Mathf.Min(sq,(guide.view.transform.position-body.position).sqrMagnitude);
            return sq;
        }
        float StepBlend(){
            if(!visitor||Swimming||patrolBike||hurdleTime>0||lowAim>.05f||attackEntry.Active||
                momentum.Sliding||InExchange||tow||locomotionWeight<=.3f)return 0;
            float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(100,225,StepDistanceSquared()));
            return near*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.95f,locomotionWeight));
        }
        void TransferWeight(float blend){
            if(blend<=0)return;
            float duty=StepDuty(stepSpan/Mathf.Max(.1f,ActorScale),runBlend,groundGrade);
            float cycle=gait/25;
            float load=Mathf.Clamp01(Mathf.Repeat(cycle,.5f)/duty);
            float bend=Mathf.Sin(Mathf.PI*load);
            float flight=duty>=.5f?0:Mathf.Sin(Mathf.PI*Mathf.InverseLerp(duty,.5f,Mathf.Repeat(cycle,.5f)));
            float side=-Mathf.Cos((cycle-.5f*duty)*2*Mathf.PI);
            var hip=joints[1];
            var p=hip.localPosition;
            p.x=Mathf.Lerp(p.x,Mathf.Lerp(.031f,.018f,runBlend)*side,.83f*blend);
            float walk=.894f+.019f*bend*bend;
            float run=.888f-(.032f-.022f*groundGrade.Down)*bend*bend
                +(.049f-.012f*groundGrade.Down)*flight*flight;
            p.y=Mathf.Lerp(p.y,Mathf.Lerp(walk,run,runBlend),.92f*blend);
            hip.localPosition=p;
        }
        void GradePosture(float shaping)
        {
            if(groundGrade.Weight<.001f)return;
            float scale=Mathf.Max(.1f,ActorScale);
            float duty=StepDuty(stepSpan/scale,runBlend,groundGrade);
            float pressure=Mathf.Clamp01(Mathf.Repeat(gait/25,.5f)/duty);
            var axis=groundGrade.Direction;
            var hip=joints[1];
            // Keep the sign tied to the route, even when turning to look
            // or aim. The head settles later and remains close to level.
            float variation=(fit.phase-.5f)*2.5f+(Rabbit?.7f:-.7f);
            var lean=groundGrade.Lean(joints[4].position-hip.position,axis,runBlend,pressure,
                armed&&State==MatchState.Attack?.86f:1,variation);
            float sink=groundGrade.Sink(pressure)+.043f*groundGrade.Steep*(1-runBlend);
            // At distance the original leg motion takes over. Continue to
            // show the lean without pushing those unsolved soles underground.
            hip.position+=shaping*scale*(axis*groundGrade.Shift-body.up*sink);
            var pelvis=Quaternion.SlerpUnclamped(Quaternion.identity,lean,.40f);
            hip.rotation=pelvis*hip.rotation;
            // Legs inherit the shift, not the trunk's pitch. Retain the
            // original bend plane at distance, where per-foot IK fades out.
            var keep=Quaternion.Inverse(pelvis);
            joints[9].rotation=keep*joints[9].rotation;
            joints[15].rotation=keep*joints[15].rotation;
            joints[2].rotation=Quaternion.Slerp(Quaternion.identity,lean,.64f)*joints[2].rotation;
            joints[3].rotation=Quaternion.Slerp(Quaternion.identity,lean,.11f)*joints[3].rotation;
            var stabilise=Quaternion.Inverse(lean);
            joints[4].rotation=Quaternion.Slerp(Quaternion.identity,stabilise,.38f)*joints[4].rotation;
            joints[5].rotation=Quaternion.Slerp(Quaternion.identity,stabilise,.59f+.13f*groundGrade.Down)*joints[5].rotation;
        }
        // The patrol outsole has a narrow tread and a larger oval rim.
        // Project both onto the contact normal in shoe coordinates. The
        // captured walk tilts sideways as well as rolling through the toe.
        static float PatrolSupportDepth(Vector3 n)
        {
            float x=.02743f*n.x,z=.042964f*n.z;
            float tread=.09024f*n.y-.042f*n.z+Mathf.Sqrt(x*x+z*z);
            x=.108f*n.x;z=.171f*n.z;
            float rim=.088f*n.y-.053f*n.z+Mathf.Sqrt(x*x+z*z);
            return Mathf.Max(tread,rim);
        }
        // The boot passes the planted shin just after peak heel lift.
        // Bias the crest a little later without adding any drift at the toe.
        static float ReturnClearance(float flight,float curve){
            float through=flight-.061f*curve;
            float window=4*through*(1-through);
            float crest=window*window*window;
            return .062f*curve*curve*curve+.042f*crest*crest;
        }
        void FollowSlope(float dt,bool enhance=true){
            reviewToeShift=reviewKneeLift=Vector2.zero;
            float distanceSq=StepDistanceSquared();
            bool onFoot=!Swimming&&!patrolBike&&hurdleTime<=0;
            bool upright=lowAim<.05f&&!attackEntry.Active&&!momentum.Sliding&&!InExchange&&!tow;
            bool stepping=locomotionWeight>.3f&&upright;
            float track=0;
            if(onFoot&&stepping&&!ValleyNajin.OldRunTrack&&patrolVelocity.sqrMagnitude>.01f){
                float forward=Vector3.Dot(body.forward,patrolVelocity.normalized);
                // Hallways, turns out of a lift and short approaches seldom
                // reach sprint cadence. Blend down to a wider walking lane
                // instead of reverting to the stationary, braced pose.
                track=Mathf.Lerp(.565f,1,runBlend)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.95f,locomotionWeight))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,.97f,forward));
                if(track>0&&distanceSq>100){
                    // Long shots retain the recorded sagittal motion. Adduct
                    // the thighs around their sockets without more raycasts
                    // or stretching either leg. Fade into near-foot IK below.
                    float roll=4.8f*track;
                    var axis=body.forward;
                    float duty=StepDuty(stepSpan/Mathf.Max(.1f,ActorScale),runBlend,groundGrade);
                    for(int i=0;i<2;i++){
                        float t=Mathf.InverseLerp(duty,1,Mathf.Repeat(gait/25+i*.5f,1));
                        float curve=4*t*(1-t);
                        float release=ReturnClearance(t,curve)*10;
                        int upper=9+i*6;
                        joints[upper].rotation=Quaternion.AngleAxis((i==0?roll:-roll)*(1-release),axis)*joints[upper].rotation;
                    }
                }
            }
            if(!onFoot||distanceSq>225){
                leftToe=rightToe=default;
                footSupport[0]=footSupport[1]=default;
                soleRise[0]=soleRise[1]=0;
                return;
            }
            float scale=Mathf.Max(.1f,ActorScale);
            float shaping=stepping&&enhance?StepBlend():0;
            if(shaping<=0)leftToe=rightToe=default;
            float clearance=upright&&enhance&&shaping<.999f?
                1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(100,225,distanceSq)):0;
            for(int side=0;side<2;side++){
                int thigh=9+side*6;
                var foot=joints[thigh+2];
                var heel=foot.position;
                var target=heel;
                var rotation=foot.rotation;
                bool planted=false;
                float flight=0;
                if(shaping>0){
                    var local=StepArc(Mathf.Repeat(gait/25+side*.5f,1),stepSpan,runBlend,scale,
                        out float pitch,out planted,out flight,groundGrade);
                    float curve=planted?0:4*flight*(1-flight);
                    float halfWidth=Mathf.Lerp(.118f,.095f,runBlend)+.014f*groundGrade.Down;
                    // Only the free heel arcs around the supporting calf.
                    local.x=(side==0?-1:1)*Mathf.Lerp(halfWidth,
                        .046f+.006f*groundGrade.Down+ReturnClearance(flight,curve),track);
                    var projected=body.TransformPoint(local);
                    ref var toe=ref (side==0?ref leftToe:ref rightToe);
                    var course=body.forward;
                    if(planted){
                        var held=footSupport[side].Hold(projected,.09f,scale);
                        toe.Load(Vector3.Dot(held-projected,course)/scale,course);
                        projected=held;
                    }else{
                        footSupport[side]=default;
                        float shift=toe.Swing(flight,course)*scale;
                        projected+=course*shift;
                        reviewToeShift[side]=shift*shaping;
                    }
                    target=Vector3.Lerp(heel,projected,shaping);
                    rotation=Quaternion.Slerp(rotation,body.rotation*Quaternion.Euler(pitch,0,0),shaping);
                }else if(stepping)target=footSupport[side].Hold(heel,(heel.y-body.position.y)/scale,scale);
                else footSupport[side]=default;
                float dy=0;
                Vector3 normal=Vector3.up;
                var probe=new Vector3(target.x,body.position.y+.31f,target.z);
                bool hasPlane=GroundBelow(probe,.70f,out var hit)&&hit.normal.y>.61f;
                if(hasPlane){
                    float height=hit.point.y-body.position.y;
                    normal=hit.normal;
                    if(normal.y<.9999f||stepping&&Mathf.Abs(height)>.003f)
                        dy=Mathf.Clamp(height,-.19f,.19f);
                    // Account for ankle-to-sole distance along the plane's
                    // normal. Both feet can rest on different stair treads.
                    dy+=shaping*(target.y-body.position.y)*(1/Mathf.Max(.82904f,normal.y)-1);
                }
                float eased=Mathf.MoveTowards(soleRise[side],dy,dt*1.2f);
                soleRise[side]=planted?dy:shaping>0?Mathf.Max(eased,dy):eased;
                target.y+=soleRise[side];
                if(clearance<=0&&(target-heel).sqrMagnitude<.0000001f&&normal.y>.9999f)continue;
                var incline=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,normal),34);
                rotation=Quaternion.Slerp(Quaternion.identity,incline,Mathf.Lerp(.75f,1,shaping))*rotation;
                if(hasPlane&&clearance>0&&Mathf.Abs(hit.point.y-body.position.y)<=.19f){
                    // During acceleration and stopping, the original clip still
                    // contributes to foot height. Keep both soles above the
                    // sampled plane without forcing a swinging foot to land.
                    float depth=PatrolSupportDepth(Quaternion.Inverse(rotation)*normal);
                    float minimum=hit.point.y+depth*scale/normal.y;
                    target.y+=clearance*Mathf.Max(0,minimum-target.y);
                }
                // The leading leg can approach full extension while the
                // pelvis is still high on the previous step. Take up a little
                // reach along the leg, then fully release before heel strike.
                if(hasPlane&&flight>.65f&&groundGrade.Down>.001f){
                    var pivot=joints[thigh].position;
                    var line=target-pivot;
                    var knee=joints[thigh+1].position;
                    float reserve=Vector3.Distance(pivot,knee)+Vector3.Distance(knee,heel)-.033f*scale;
                    if(line.y<0&&line.sqrMagnitude>reserve*reserve){
                        float length=line.magnitude,excess=length-reserve;
                        float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,.85f,flight))
                            *Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,.92f,flight));
                        float amount=Mathf.Min(.028f*scale,excess*excess/(excess+.006f*scale));
                        var lift=-line*(blend*groundGrade.Down*shaping*amount/length);
                        target+=lift;
                        reviewKneeLift[side]=lift.y;
                    }
                }
                if((target-heel).sqrMagnitude<.0000001f&&normal.y>.9999f)continue;
                var pole=joints[thigh+1].position-(joints[thigh].position+heel)*.5f;
                var bend=body.forward+pole.normalized*.45f;
                if(track*shaping>0){
                    var sideAxis=body.right;
                    var sagittal=Vector3.Cross(target-joints[thigh].position,sideAxis);
                    bend=Vector3.Lerp(bend,sagittal.normalized+sideAxis*(side==0?-.018f:.018f),track*shaping);
                }
                ReachMatch(thigh,target,bend);
                foot.rotation=rotation;
            }
        }
        internal bool Running=>runBlend>.5f;
        internal ValleyGait.ShotMotion shotMotion;
        Vector3 attentionAngles,attentionVelocity;
        void OrientHead(Vector3 angles){
            var head=joints[5];
            // Split between the cervical joint and skull only on the linked hierarchy.
            float neck=head.parent==joints[4]?.38f:0;
            if(neck>0)joints[4].localRotation*=Quaternion.Euler(angles*neck);
            head.localRotation*=Quaternion.Euler(angles*(1-neck));
        }
        void RecoilPose(float dt){
            var p=shotMotion.Step(dt)*(1-lowAim*(attackEntry.dive?.6f:.36f));
            if(p.sqrMagnitude<.000001f)return;
            joints[2].rotation=body.rotation*Quaternion.Euler(-5.8f*p.x,2.35f*p.x+1.9f*p.y,2.6f*p.y)*Quaternion.Inverse(body.rotation)*joints[2].rotation;
            joints[5].rotation=Quaternion.AngleAxis(4.7f*p.x-1.52f*p.z,body.right)*joints[5].rotation;
        }
        ValleyPlayer.LowEntry attackEntry;
        float lowAim,cheek;
        ValleyGait.LowTurn patrolLowTurn;
        bool lowCollider;
        void StopLowAim(){
            attackEntry=default;lowAim=0;
            if(!lowCollider)return;
            lowCollider=false;
            patrolCollider.direction=1;patrolCollider.height=2.04f;
            patrolCollider.center=Vector3.up*1.02f;
        }
        void AttackSlide(float dt,Vector3 desired,bool afloat){
            if(!armed||afloat||patrolBike||armor||InExchange||tow||hurdleTime>0||shield||usingFixture||flinch>.35f||
                overwatch&&ValleyGallery.Locate(body.position,out _,out _,out _)){
                StopLowAim();return;
            }
            bool aiming=!KeptHigh&&State==MatchState.Attack&&desired.sqrMagnitude<.16f;
            if(!attackEntry.Active&&lowAim<=.001f&&aiming&&patrolVelocity.sqrMagnitude>2.43f*2.43f){
                // Only extend prone where the ground ahead and behind is clear.
                bool dive=(squadSlot&1)==0&&ClearStep(body.position,body.forward,.95f,out var y)&&
                    Mathf.Abs(y-body.position.y)<.115f&&ClearStep(body.position,-body.forward,.53f,out _);
                attackEntry=new ValleyPlayer.LowEntry{launch=patrolVelocity,dive=dive,span=dive?.61f:.48f};
            }
            if(attackEntry.span<=0)return;
            if(attackEntry.Active){
                attackEntry.age+=dt;
                lowAim=attackEntry.Lower;
            }else{
                lowAim=Mathf.MoveTowards(lowAim,aiming?1:0,dt*3.3f);
                if(lowAim<=0)StopLowAim();
            }
        }
        void LowAimPose(float dt){
            float yaw=body.eulerAngles.y;
            patrolLowTurn.Step(yaw,dt,lowAim,attackEntry.dive);
            if(lowAim<=0)return;
            float down=lowAim;
            bool prone=attackEntry.dive;
            var root=joints[1];
            var left=joints[11].position;var right=joints[17].position;
            float reach=attackEntry.Float,land=attackEntry.Brace;
            var hip=body.InverseTransformPoint(root.position);
            hip.y=Mathf.Lerp(hip.y,prone?.32f:.545f,down)+.08f*reach-.039f*land;
            hip.z+=.10f*reach-(prone?.205f:.12f)*down;
            root.position=body.TransformPoint(hip);
            float pitch=(prone?79:12)*down+15*reach;
            root.rotation=Quaternion.AngleAxis(pitch,body.right)*root.rotation;
            var lag=Quaternion.AngleAxis(patrolLowTurn.Lag,body.up);
            root.rotation=lag*root.rotation;
            joints[2].rotation=Quaternion.Inverse(lag)*joints[2].rotation;
            joints[5].rotation=Quaternion.AngleAxis(-pitch*.88f,body.right)*joints[5].rotation;
            for(int i=0;i<2;i++){
                var rot=patrolLowTurn.Foot(i==0,yaw,down,out float lift);
                var foot=i==0?new Vector3(-.164f,.105f,prone?-.93f:.25f):new Vector3(.164f,.106f,prone?-1.02f:-.60f);
                var pos=body.TransformPoint(rot*foot+Vector3.up*lift*(prone||i>0?.023f:.073f));
                ReachMatch(i==0?9:15,Vector3.Lerp(i==0?left:right,pos,down),lag*(body.forward+body.right*(i==0?-.20f:.22f)));
            }
            lowCollider=true;
            patrolCollider.height=Mathf.Lerp(2.04f,prone?.68f:1.54f,down);
            patrolCollider.center=Vector3.up*(patrolCollider.height*.5f)+Vector3.forward*((prone?.245f:0)*down);
        }
        int destination;
        bool patrol;
        internal bool MeasurePatrol;
        internal double PatrolMs,PeakRefillMs,MoveMs,StrideMs,PoseMs;
        double poseStamp;
        void PoseCheck(string stage){
            if(!MeasurePatrol||poseStamp<=0)return;
            double now=Time.realtimeSinceStartupAsDouble;
            if(now-poseStamp>.025)Debug.LogWarning($"POSE HITCH {name} {stage} ms={(now-poseStamp)*1000:F1}");
            poseStamp=now;
        }
        internal bool Fallen=>physicalBones!=null;
        internal float ImpactBlend=>flinch;
        internal Transform Pelvis=>joints[1];

        internal bool Rabbit {get;private set;}
        float remainingHealth=100,healDelay,aidTick,nextAidAttempt;
        float healthExact{
            get=>remainingHealth;
            set{
                if(value<remainingHealth){
                    if(guide&&guide.StrategicView&&guide.StrategicView.CombatBlocked)return;
                    if(guide&&guide.StrategicView)guide.StrategicView.RecordLoss(this,Mathf.CeilToInt(remainingHealth)-Mathf.CeilToInt(value));
                    healDelay=4;
                }
                remainingHealth=value;
            }
        }
        internal void RecoverHealth(float dt){
            if(remainingHealth<=0||remainingHealth>=100)return;
            if(guide&&guide.Teams&&wallet!=null){
                int hp=guide.Resupply.Treat(Position,Health,dt,ref aidTick,this);
                if(hp>0){remainingHealth=Mathf.Min(100,remainingHealth+hp);healDelay=.2f;return;}
            }
            healDelay=Mathf.Max(0,healDelay-dt);
            if(healDelay<=0)remainingHealth=Mathf.MoveTowards(remainingHealth,100,dt*5);
        }
        internal int Health=>Mathf.CeilToInt(healthExact);
        internal int CostumeParts {get;private set;}
        internal Transform Figure=>body;
        Transform visitor;
        float paceScale,restClock;
        int laps;
        // Blast callbacks can disable actors or trigger another blast. Iterate a
        // snapshot of live candidates, without searching every scene object.
        static readonly List<ValleyCharacterDemo> blastActors=new();
        internal static ValleyCharacterDemo[] BlastActors()=>blastActors.ToArray();
        void Awake()=>blastActors.Add(this);
        void OnDestroy()
        {
            blastActors.Remove(this);
            StandDown();DropShield();ReleaseBike();
        }

        static readonly int[] freeElbows={7,13};
        readonly Transform[] patrolDigits=new Transform[8];
        internal int DigitCount {get; private set;}
        internal float FingerOpening {get; private set;}

        // Bind the existing mascot lofts at their authored knuckle stations.
        // Bind matrices are in each digit's local space, shared across outfits.
        static readonly System.Collections.Generic.Dictionary<Mesh,Mesh> gloveSkins=new();
        readonly Transform[] middleHinges=new Transform[10],tipHinges=new Transform[10];
        readonly float[] gloveCurl=new float[10];
        internal int GloveHinges {get;private set;}

        bool BindGlove(int id,Transform item,Mesh source)
        {
            if(!source.isReadable)return false;
            bool thumb=id==8||id==14;
            int i=thumb?(id==8?8:9):id-20;
            float side=thumb?(id==8?-1:1):(i<4?-1:1);
            float length=-source.bounds.min.y;
            var pivot=thumb?new Vector3(-side*.031f,-.034f,0):
                new Vector3((i%4-1.5f)*.020f*side,-length*.415f,.002f);
            var distal=thumb?new Vector3(-side*.053f,-.063f,.016f):
                new Vector3(pivot.x,-length*.70f,.009f);
            var mid=middleHinges[i]=Node(item,thumb?"Thumb opposition":"PIP");
            mid.localPosition=pivot;
            var tip=tipHinges[i]=Node(mid,thumb?"Thumb IP":"DIP");
            tip.localPosition=distal-pivot;
            if(!gloveSkins.TryGetValue(source,out var bound)){
                bound=Instantiate(source);
                bound.name=source.name+" articulated";
                bound.bindposes=new[]{Matrix4x4.identity,Matrix4x4.Translate(-pivot),Matrix4x4.Translate(-distal)};
                var v=source.vertices;
                var weights=new BoneWeight[v.Length];
                for(int j=0;j<v.Length;j++){
                    float d=-v[j].y;
                    float a=thumb?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.032f,.047f,-side*v[j].x)):
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(.31f,.51f,d/length));
                    float b=a*Mathf.SmoothStep(0,1,thumb?Mathf.InverseLerp(.054f,.072f,d):
                        Mathf.InverseLerp(.61f,.79f,d/length));
                    weights[j]=new BoneWeight{boneIndex0=0,weight0=1-a,boneIndex1=1,weight1=a-b,boneIndex2=2,weight2=b};
                }
                bound.boneWeights=weights;
                gloveSkins[source]=bound;
            }
            var glove=item.gameObject.AddComponent<SkinnedMeshRenderer>();
            glove.bones=new[]{item,mid,tip};glove.rootBone=item;glove.sharedMesh=bound;
            glove.quality=SkinQuality.Bone4;
            glove.localBounds=new Bounds(Vector3.zero,Vector3.one*.26f);
            glove.sharedMaterial=ink;
            GloveHinges+=2;
            return true;
        }

        readonly float[] tipCurl=new float[10];
        void FlexGloves(float dt,ValleyHouseArmor car=null,ValleyHouseArmor.Place place=null,bool loosePalm=false)
        {
            bool stock=!car&&(loosePalm||GrippingStock);
            float leftGrip=car?car.GripBlend(place,-1):0;
            float rightGrip=car?car.GripBlend(place,1):0;
            for(int i=0;i<10;i++){
                if(!middleHinges[i])continue;
                int first=i<8?i/4*4:(i-8)*4;
                int sign=first==0?-1:1;
                float curl;
                if(car)curl=sign<0?leftGrip:rightGrip;
                else{
                    var digit=patrolDigits[i<8?i:first+1];
                    curl=digit?Mathf.InverseLerp(5,66,(stock?1:-1)*Mathf.DeltaAngle(0,digit.localEulerAngles.x)):0;
                }
                if(!car&&armed&&i==4&&State==MatchState.Attack)
                    curl=Mathf.Lerp(.36f,.84f,Mathf.Clamp01(shotMotion.Push*2));
                // The proximal joint leads the fingertip on closing. On release
                // relax the tip first instead of straightening every joint in sync.
                float previous=gloveCurl[i];
                float rate=(curl>previous?26:31)-i%4;
                float w=gloveCurl[i]=Mathf.Lerp(previous,curl,1-Mathf.Exp(-dt*rate));
                float tip=tipCurl[i]=Mathf.Lerp(tipCurl[i],w,1-Mathf.Exp(-dt*(curl>previous?41:62)));
                if(i>=8){
                    middleHinges[i].localRotation=Quaternion.Euler(-10*w,sign*9*w,sign*14*w);
                    tipHinges[i].localRotation=Quaternion.Euler(-18*tip,0,sign*12*tip);
                }else{
                    if(car)patrolDigits[i].localRotation=Quaternion.Euler(-Mathf.Lerp(7,44+2*(i%4),w),0,0);
                    float flex=(i%4==0?21:31+2*(i%4))*(stock?1:-1);
                    middleHinges[i].localRotation=Quaternion.Euler(flex*w,0,0);
                    tipHinges[i].localRotation=Quaternion.Euler(.62f*flex*tip,0,0);
                }
            }
        }

        // Keep explicit references to the fabric and mask, independent of
        // book covers, helmets and the hidden source skin. The print LOD is
        // allowed to disappear. These two opaque pieces are not optional.
        Renderer patrolChest,patrolMask;
        internal int RestoredBodyParts {get;private set;}
        void CorePiece(Renderer part,int bone)
        {
            if(bone==3&&!patrolChest)patrolChest=part;
            else if(bone==5&&!patrolMask)patrolMask=part;
            else return;
            // The joints can move from one side of a portal to the other
            // in one tick. Keep normal frustum, depth and layer testing.
            part.allowOcclusionWhenDynamic=false;
        }

        void GuardPiece(Renderer part)
        {
            // Never alter an inactive actor, opted-out layer, hidden item
            // or first-person replacement. A fall reparents the real joints.
            if(!part||part.enabled&&!part.forceRenderingOff&&part.gameObject.activeSelf)return;
            var anchor=part.transform.parent;
            if(!anchor||!anchor.gameObject.activeInHierarchy)return;
            part.gameObject.SetActive(true);
            part.forceRenderingOff=false;
            part.enabled=true;
            RestoredBodyParts++;
        }

        void FitCostume()
        {
            // Match the school outfit shader. The fallback character used
            // the particle tint, causing white masks to emit light in shade.
            PrepareKit();
            var parts=costumes;
            foreach(var mesh in parts)
            {
                int id=int.Parse(mesh.name.Split('-')[1]);
                if(id==28){caseMesh=mesh;continue;}
                if(look!=null&&id<20&&id!=8&&id!=14)continue;
                if(id==(Rabbit?5:18))continue;
                int parent=id>=20?(id<24?8:14):(id==18?5:id);
                var item=Node(joints[parent],"Mascot "+id);
                if(id>=20){
                    patrolDigits[id-20]=item;
                    item.localPosition=Vector3.down*.078f;
                    DigitCount++;
                }
                item.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                if(!(id==8||id==14||id>=20)||!BindGlove(id,item,mesh))
                    item.gameObject.AddComponent<MeshRenderer>().sharedMaterial=ink;
                if(look==null&&parent is 3 or 5)CorePiece(item.GetComponent<Renderer>(),parent);
                if(id<20)CostumeParts++;
            }
            skin.enabled=look==null&&CostumeParts!=15;
            if(look!=null)Dress(look);
        }

        internal void BeginPatrol(Vector3 start,bool rabbit,Transform player,float speed,SchoolLook style=null)
        {
            if(patrol)return;
            patrol=true;
            // The first mounted update can precede the match telemetry coroutine.
            if(BattleRules.Has("--match-patrol")||BattleRules.Has("--match-entry"))MeasurePatrol=true;
            Present(0);
            home=start;
            visitor=player;
            guide=player ? player.GetComponent<ValleyPlayer>() : null;
            look=style;
            Rabbit=style?.rabbit??rabbit;
            refillDelay=rabbit?1.1f:.65f;
            paceScale=speed;
            body.localScale=Vector3.one*ValleyNajin.PatrolScale;
            body.SetPositionAndRotation(home,Quaternion.LookRotation(Rabbit?Vector3.left:Vector3.right));
            skin=body.GetComponent<SkinnedMeshRenderer>();
            FitCostume();
            joints[6].localPosition+=Vector3.left*.059f;
            joints[12].localPosition+=Vector3.right*.059f;
            patrolCollider=body.gameObject.AddComponent<CapsuleCollider>();
            patrolCollider.center=Vector3.up*1.02f;
            patrolCollider.height=2.04f;
            patrolCollider.radius=.25f;
            cargo.gameObject.SetActive(false);
        }

        double stepSweepMs;
        int stepSweeps;
        bool ClearStep(Vector3 at,Vector3 direction,float distance,out float floor)
            =>ClearStep(at,direction,distance,out floor,out _);
        bool ClearStep(Vector3 at,Vector3 direction,float distance,out float floor,out RaycastHit support)
        {
            support=default;
            floor=at.y;
            // This patrol stays on the practice lane. Probe torso clearance and
            // ground at the prospective foot position before taking each step.
            double began=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            float scale=ClearanceScale;
            var core=at+Vector3.up*(.74f*scale);
            bool separate=useRoadSkin&&armed&&!arena;
            int count=Physics.SphereCastNonAlloc(core,.26f*scale,direction,sweep,distance,
                separate?RoadSolids:Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(MeasurePatrol){
                stepSweeps++;
                stepSweepMs+=(Time.realtimeSinceStartupAsDouble-began)*1000;
            }
            if(count==sweep.Length)return DenyFoot(FootStop.Full);
            for(int i=0;i<count;i++){
                var collider=sweep[i].collider;
                if(collider==patrolCollider)continue;
                // Let overlapping squadmates separate. Static walls still block.
                if(sweep[i].distance==0&&(LeavingBox(collider,at,direction)||
                   LeavingMesh(collider,at,core,core,.26f*scale,direction,distance)))continue;
                var mate=armed?collider.GetComponentInParent<ValleyCharacterDemo>():null;
                if(mate&&Vector3.Dot(direction,mate.Position-at)<=.02f)continue;
                if(armed&&sweep[i].distance==0&&collider.GetComponentInParent<ValleyBicycle>()&&Vector3.Dot(direction,collider.bounds.center-at)<0)continue;
                return DenyFoot(FootStop.Sweep,collider,sweep[i].distance);
            }
            if(separate&&!RoadSkinClear(core,core+Vector3.up*.0001f,.26f*scale,direction,distance))return DenyFoot(FootStop.Surface);
            if(SwimFloor(at,at+direction*distance,out floor))return true;
            var next=at+direction*distance;
            if(!GroundBelow(next+Vector3.up*.55f,1.12f,out var hit)){
                if(!StairJointSupport(next,direction,null,out hit)&&
                   (!FloorActive||!floorTrip.car||!floorTrip.car.SillSupport(next,out hit)))return DenyFoot(FootStop.Support);
            }
            if(hit.normal.y<.62f){
                // The inclined end face may be the first hit in the joint.
                if(!StairJointSupport(next,direction,hit.collider,out var sole))return DenyFoot(FootStop.Slope,hit.collider);
                hit=sole;
            }
            if(armed&&guide&&guide.world.Map.UnsafeBank(hit.point)&&!guide.world.Map.UnsafeBank(at))return DenyFoot(FootStop.Bank,hit.collider);
            support=hit;
            floor=hit.point.y;
            return Mathf.Abs(floor-at.y)<.35f||DenyFoot(FootStop.Height,hit.collider,Mathf.Abs(floor-at.y));
        }

        static readonly float[] AvoidanceAngles={0,38,-38,75,-75};
        internal enum Greeting { Patrol, Talking, Calling, Yielding }
        internal Greeting Response {get;set;}
        internal bool InExchange,Answering;
        internal float ExchangePhase;
        static float[] freezeTracks;
        const int Channels=21;
        static void PrepareGestures()
        {
            if(freezeTracks==null){
                var bytes=Resources.Load<TextAsset>("ValleyDemo/Freeze32").bytes;
                if(bytes.Length!=41*Channels*sizeof(float))throw new InvalidDataException("Patrol track size");
                freezeTracks=new float[bytes.Length/4];
                Buffer.BlockCopy(bytes,0,freezeTracks,0,bytes.Length);
            }
        }

        static float GestureKey(float phase,int channel)
        {
            float f=40*Mathf.Clamp01(phase);
            int frame=Mathf.Min(39,(int)f);
            int start=frame*Channels+channel;
            return Mathf.Lerp(freezeTracks[start],freezeTracks[start+Channels],f-frame);
        }

        internal Transform RefillVisual {get;private set;}
        float refillPhase;
        Mesh caseMesh;
        Transform[] displayGlass;
        float refillDelay;
        float swapDelay=-1;
        internal int RefillCycles {get;private set;}
        internal int CaseCount {get;private set;}=12;

        void AnimateRefill(bool request,float dt)
        {
            // Keep the support hand on the fore-end until the final extraction has finished.
            if((patrolEagle?.Shotgun==true||patrolEagle?.Manual==true)&&patrolEagle.kick>0)request=false;
            if(!request||InExchange||Swimming||showing>0){
                if(InExchange)refillDelay=12f;
                else if(refillPhase>0)refillDelay=1.2f;
                refillPhase=0;
                if(RefillVisual)RefillVisual.gameObject.SetActive(false);
                return;
            }
            if(refillPhase==0){
                // Armed patrols use the weapon magazine, never the demo tray and its 40 renderers.
                if(!armed&&!RefillVisual)BuildRefill();
                CaseCount=12;
            }
            refillPhase=Mathf.Min(1,refillPhase+dt*(exposure?exposure.Stroke(refillPhase):1)*(patrolEagle?.SeriesGun==true?1f/patrolEagle.PatrolSeriesTime:patrolEagle?.ServiceGun==true?1f/patrolEagle.PatrolServiceSeconds:patrolEagle?.Shotgun==true?1f/(patrolEagle.ShellSeconds*patrolEagle.Capacity):patrolEagle?.Revolver==true?1f/2.65f:(patrolEagle?.Mac==true||patrolEagle?.Uzi==true)?1f/2.02f:patrolEagle?.M9==true?1f/1.91f:.65f));
            float Key(int i)=>GestureKey(refillPhase,i);
            CaseCount=Mathf.RoundToInt(Mathf.Lerp(12,displayGlass?.Length??20,
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.67f,refillPhase))));
            if(!armed&&displayGlass!=null)for(int i=0;i<displayGlass.Length;i++)
                if(displayGlass[i].gameObject.activeSelf!=(i<CaseCount))displayGlass[i].gameObject.SetActive(i<CaseCount);
            joints[6].rotation=Quaternion.AngleAxis(-Key(14),body.right)*joints[6].rotation;
            joints[7].localRotation*=Quaternion.Euler(-Key(15),0,0);
            joints[8].localRotation*=Quaternion.Euler(0,Key(16),0);
            joints[5].rotation=Quaternion.AngleAxis(Key(18),body.right)*joints[5].rotation;
            if(RefillVisual)RefillVisual.gameObject.SetActive(!armed&&refillPhase>.11f&&refillPhase<.91f);
            if(refillPhase>=1){
                refillPhase=0;
                RefillCycles++;
                if(armed){
                    if(patrolEagle!=null)remaining=patrolEagle.Capacity;
                    else if(patrolBike)remaining=4;
                    else if(!arena){
                        float gap=Vector3.Distance(body.position,visitor.position);
                        int next=gap>13?0:gap<4.4f?1:2;
                        if(next!=item)EquipToy(next);else remaining=4;
                    }
                    else if(Swaps==0)EquipToy(item==2?1:2);
                    else if(UnityEngine.Random.value<.55f)EquipToy((item+UnityEngine.Random.Range(1,3))%3);
                    else remaining=4;
                    recoverProp=1;cooldown=.55f;
                }else swapDelay=.21f;
                refillDelay=Rabbit?23:19;
            }
        }

        void BuildRefill()
        {
            RefillVisual=Node(joints[8],"Patrol glass refill");
            // Rest the bottom on the broad palm. The raised thumb needs the
            // near corner clear while the curled little finger wraps the other.
            RefillVisual.SetLocalPositionAndRotation(new Vector3(0,-.051f,.0261f),Quaternion.Euler(0,-10,15));
            RefillVisual.gameObject.AddComponent<MeshFilter>().sharedMesh=caseMesh;
            RefillVisual.gameObject.AddComponent<MeshRenderer>().sharedMaterial=skin.sharedMaterial;
            displayGlass=guide.Equipment.PatrolGlass(RefillVisual);
        }

        internal Transform DisplayCar {get;private set;}
        float showing;
        bool presented;
        void ShowToy(bool requested,float dt)
        {
            if(!requested)presented=false;
            if(InExchange||Swimming||!guide){
                showing=0;
                if(DisplayCar)DisplayCar.gameObject.SetActive(false);
                return;
            }
            if(requested&&!presented&&showing==0){
                presented=true;
                showing=.001f;
                if(!DisplayCar){
                    var assets=guide.Equipment.Assets;
                    DisplayCar=assets.NewPart(assets.Data.carIds[Rabbit?1:0],joints[14],"Patrol diecast");
                    // The patrol skeleton is child-sized. Preserve the actual
                    // diecast dimensions, and lay the tyres on the palm.
                    DisplayCar.localScale=Vector3.one/ValleyNajin.PatrolScale;
                    DisplayCar.localPosition=new Vector3(0,-.064f,.05f);
                    DisplayCar.localRotation=Quaternion.Euler(98,0,0);
                }
            }
            if(showing==0)return;
            showing=Mathf.Min(1,showing+dt*.75f);
            float At(int i)=>GestureKey(showing,i);
            joints[12].rotation=Quaternion.AngleAxis(-At(10),body.right)*joints[12].rotation;
            joints[13].localRotation*=Quaternion.Euler(-At(11),0,0);
            joints[14].localRotation*=Quaternion.Euler(0,At(12),0);
            joints[5].rotation=Quaternion.AngleAxis(At(13),body.right)*joints[5].rotation;
            DisplayCar.gameObject.SetActive(showing>.08f&&showing<.92f);
            if(showing>=1)showing=0;
        }

        void Exchange(float dt)
        {
            patrolVelocity=Vector3.zero;
            restClock=.35f;
            var gaze=Vector3.ProjectOnPlane(visitor.position-body.position,Vector3.up);
            if(gaze.sqrMagnitude>.001f)
                body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(gaze),dt*390);
            float At(int i)=>GestureKey(ExchangePhase,i);
            joints[3].rotation=Quaternion.AngleAxis(At(0),body.right)*joints[3].rotation;
            joints[5].rotation=Quaternion.AngleAxis(At(Answering?9:1),body.right)*joints[5].rotation;
            // When initiating, raise one hand. When tagged, show both palms.
            FingerOpening=At(6);
            for(int side=-1;side<=1;side+=2){
                if(Answering&&side<0)continue;
                int arm=side<0?6:12;
                float lift=Answering?At(7):At(2);
                joints[arm].rotation=Quaternion.AngleAxis(side*lift,body.forward)*joints[arm].rotation;
                joints[arm+1].rotation=Quaternion.AngleAxis(side*At(Answering?8:4),body.forward)*
                    Quaternion.AngleAxis(-At(3)*.35f,body.right)*joints[arm+1].rotation;
                joints[arm+2].localRotation*=Quaternion.Euler(0,side*At(5),side*At(3)*.42f);
            }
        }

        float nextDrop,stockTime;
        ValleyResupply.Drop usingBag;
        bool FieldSupply(float dt,ref Vector3 desired){
            if(!guide||!guide.Teams||wallet==null||patrolBike||Swimming||InExchange||hurdleTime>0||Health<=0||Fallen){
                stockTime=0;usingBag=null;return false;
            }
            var supply=guide.Resupply;
            if(carriesAid&&Time.time>=nextAidAttempt&&Time.time>=wallet.nextAid){
                nextAidAttempt=Time.time+1;
                if(Health<90||supply.InjuredAlly(this))supply.Place(this,true);
            }
            if(carriesBag&&Time.time>=nextDrop&&Time.time>=wallet.nextDuffel&&Throws>0){
                nextDrop=Time.time+5;
                supply.Place(this);
            }
            int cap=patrolEagle?.Capacity??4;
            if(refillPhase>0||remaining>=cap&&(explosives==null||explosives.stock>=(squadSlot%6==2?1:3))&&(saddleKit==null||saddleKit.stock>=3)&&(!patrolCase||patrolCase.Reserve>=4)){
                stockTime=0;usingBag=null;return false;
            }
            var bag=supply.Find(Position);
            if(bag!=usingBag){usingBag=bag;stockTime=0;}
            if(bag==null){
                if(remaining>cap/2)return false;
                var near=supply.Find(Position,6f);
                if(near==null||near.solo||(guide.StrategicView.Managed?near.team!=guide.StrategicView.TeamOf(this):near.rabbit!=Rabbit))return false;
                var dir=Vector3.ProjectOnPlane(near.point-Position,Vector3.up).normalized;
                if(!ClearStep(Position,dir,.56f,out _))return false;
                desired=dir*2.8f;
                return true;
            }
            stockTime+=dt;
            if(stockTime>=ValleyResupply.Duration){
                int previous=remaining,reserve=patrolCase?patrolCase.Reserve:0;
                remaining=Mathf.Max(remaining,cap);
                if(patrolCase)patrolCase.Replenish();
                bool wandSupplied=saddleKit?.Supply()??false;
                if((explosives?.Supply()??false)||wandSupplied||remaining>previous||patrolCase&&patrolCase.Reserve>reserve)supply.Credit(bag,this);
                stockTime%=ValleyResupply.Duration;
            }
            return false;
        }
        ValleyNajin.TurnResponse patrolTurn;
        float locomotionWeight;
        internal static bool fullRatePlanning;
        int failedFoot;
        Vector3 plannedVelocity,decisionPoint;
        float decisionAge;
        int decisionFrame=-100;
        Vector3 DecideMovement(float dt,Vector3 at){
            // Only distant walking decisions are shared across display frames.
            // Integrate collision, contact, firing, stance and gait every step.
            bool distant=guide.Staging||(guide.transform.position-at).sqrMagnitude>48*48;
            bool periodic=!fullRatePlanning&&!Retracing&&!LocalFloorStep&&distant&&!arena&&!patrolBike&&!tow&&!Swimming&&
                !InExchange&&!intent&&firstStep<0&&!shield&&!coverDoor&&
                !attackEntry.Active&&tagPhase<=0&&State is MatchState.Search or MatchState.Chase;
            decisionAge+=dt;
            int elapsed=Time.frameCount-decisionFrame;
            if(periodic&&elapsed>0&&elapsed<5&&decisionAge<.22f&&
                ((Time.frameCount+rosterOrder)&3)!=0&&(decisionPoint-at).sqrMagnitude<.81f){
                if(remainingNodes>0)AdvancePlan();
                return plannedVelocity;
            }
            decisionPoint=at;decisionFrame=Time.frameCount;
            float interval=Mathf.Min(decisionAge,.25f);
            decisionAge=0;
            return plannedVelocity=MatchMove(interval,at);
        }

        internal void RecordAirborne(Camera camera,string label)
        {
            if(!camera||!body||Fallen||armor||patrolBike||Swimming||Health<=0||joints==null)return;
            var origin=body.position;
            var screen=camera.WorldToViewportPoint(joints[2].position);
            if(screen.z<=0||screen.z>50||screen.x<0||screen.x>1||screen.y<0||screen.y>1)return;
            bool hit=GroundBelow(origin+Vector3.up*.26f,9,out var floor);
            var left=body.InverseTransformPoint(joints[11].position);
            var right=body.InverseTransformPoint(joints[17].position);
            FieldTrace.Record($"POSE-FIELD {label} {screen:F3} pos={origin:F3} gap={(hit?origin.y-floor.point.y:-9):F3} floor={(hit?floor.collider.name:"none")} state={State} armed={armed} hop={hurdleTime:F3} total={hops} walk={patrolVelocity.magnitude:F3} low={lowAim:F3} ankles={left:F3}/{right:F3}");
        }

        internal void AdvancePatrol(float dt)=>AdvancePatrol(dt,null);
        void AdvancePatrol(float dt,Vector3? reviewVelocity)
        {
            using var sampledCost=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope(armor?"Actor.Drive":patrolBike?"Actor.Pedal":"Actor.Walk"):default;
            if(armor||InTransit){
                groundGrade=default;
                double seatStart=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
                for(int j=0;j<joints.Length;j++){
                    int address=(j+2)*PoseWidth;
                    var spacing=j==6?Vector3.left*.059f:j==12?Vector3.right*.059f:Vector3.zero;
                    joints[j].SetLocalPositionAndRotation(Point(poses,address)+spacing,Turn(poses,address));
                }
                // Apply hit response to the fresh pose before the seat
                // solve. Re-solving the hands last keeps them on the controls.
                if(flinch>0){
                    var axis=Vector3.Cross(Vector3.up,body.InverseTransformDirection(impactDirection));
                    float weight=flinch*flinch*(3-2*flinch);
                    if(axis.sqrMagnitude>.001f)
                        joints[2].localRotation=Quaternion.AngleAxis(9*weight,axis)*joints[2].localRotation;
                    flinch=Mathf.MoveTowards(flinch,0,dt*3.4f);
                }
                if(armor)CrewPose(dt);else PassengerPose(dt);
                if(MeasurePatrol)PoseMs=(Time.realtimeSinceStartupAsDouble-seatStart)*1000;
                return;
            }
            bool ridingAir=airPassenger!=null;
            if(ridingAir){
                StepAirPatrol(dt);
                reviewVelocity=patrolVelocity;
            }
            if(InExchange){patrolVelocity=Vector3.zero;restClock=.35f+dt;}
            var at=body.position;
            bool attentive=!armed&&visitor && (visitor.position-at).sqrMagnitude<7*7;
            var gear=guide?guide.Equipment:null;
            bool showcase=attentive&&gear!=null&&gear.Selected==1&&gear.Visible&&
                (gear.Action=="inspect"||gear.LoadingCar)&&(visitor.position-at).sqrMagnitude<16;
            // Finish the left-hand gesture before presenting the right-hand toy.
            // An interruption clears the pending presentation, never the visitor's inventory.
            if(InExchange||Swimming||!attentive||showcase)swapDelay=-1;
            if(swapDelay>=0){
                swapDelay-=dt;
                if(swapDelay<=0){swapDelay=-1;showcase=true;}
            }
            if(refillPhase>0)showcase=false;
            // The patrol's own clock runs even when the visitor is empty-handed.
            if(!InExchange&&!Swimming&&!showcase&&showing==0)
                refillDelay=Mathf.Max(0,refillDelay-dt);
            bool refill=(refillPhase>0||attentive||restClock>0)&&gear!=null&&caseMesh&&!InExchange&&!Swimming&&!showcase&&showing==0&&refillDelay<=0;
            if(ridingAir)refill=State==MatchState.Refill;
            if(swapDelay>=0||showing>0||showcase||refill||Response==Greeting.Talking)restClock=.35f+dt;
            var goal=home+Vector3.right*(Rabbit?-1:1)*(destination==0?6.5f:0);
            var offset=Vector3.ProjectOnPlane(goal-at,Vector3.up);
            if(offset.magnitude<.42f)
            {
                destination=1-destination;
                restClock=attentive ? .8f:.24f+.17f*(laps++%3);
            }
            restClock=Mathf.Max(0,restClock-dt);
            if(restClock>0 && attentive)
            {
                var gaze=Vector3.ProjectOnPlane(visitor.position-at,Vector3.up);
                if(gaze.sqrMagnitude>.001f)body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(gaze),dt*235);
            }
            var desired=Vector3.zero;
            if(!reviewVelocity.HasValue&&!armed&&restClock==0 && offset.sqrMagnitude>.18f)
                foreach(var angle in AvoidanceAngles)
                {
                    var direction=Quaternion.AngleAxis(angle,Vector3.up)*offset.normalized;
                    if(!ClearStep(at,direction,.56f,out _))continue;
                    desired=direction*((attentive && offset.magnitude>3 ? 2.55f:1.38f)*paceScale*(1-.70f*flinch));
                    break;
                }
            double stamp=MeasurePatrol?Time.realtimeSinceStartupAsDouble:0;
            if(MatchObserver!=null)BeginMoveWatch(stamp);
            footSweepCost=stepSweepMs=0;
            footSweeps=stepSweeps=0;
            if(armed&&!reviewVelocity.HasValue){
                using var plan=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Actor.Decide"):default;
                if(!arena&&!armor&&!patrolBike&&hurdleTime<=0&&ValleyWeather.Storm&&guide.world.Map.UnsafeBank(at)){
                    desired=LeaveFlood(at,dt);
                }else if(!FloorCritical&&FieldSupply(dt,ref desired)){
                    State=MatchState.Search;
                    cooldown=Mathf.Max(cooldown,.2f);
                }else if(hurdleTime<=0){MoveStage("plan");desired=DecideMovement(dt,at);}
                refill=State==MatchState.Refill;
                showcase=false;
            }
            if(MeasurePatrol){
                double end=Time.realtimeSinceStartupAsDouble;
                if(MatchObserver!=null)MoveStage(end,null);
                MoveMs=(end-stamp)*1000;stamp=end;
                if(MoveMs>6&&FieldTrace.Timing)
                    FieldTrace.Record($"WALKMOVE frame={Time.frameCount} slot={rosterOrder} ms={MoveMs:F2} pos={at:F2} checks={stepSweepMs:F2}/{stepSweeps} plan={footSweepCost*1000:F2}/{footSweeps} swimming={Swimming} flood={ValleyWeather.Storm} first={firstStep} stuck={stationary:F2}");
            }
            if(reviewVelocity.HasValue)desired=reviewVelocity.Value;
            AttackSlide(dt,desired,afloat);
            momentum.Tick(dt,patrolVelocity.magnitude,desired.magnitude,armed&&!afloat&&!InExchange&&lowAim<=0);
            if(guide&&guide.Teams)desired*=guide.StrategicView.PaceScale(this);
            bool gradeWalk=!ridingAir&&!Swimming&&!patrolBike&&!InExchange&&!tow&&hurdleTime<=0&&
                lowAim<.05f&&!attackEntry.Active;
            if(gradeWalk)desired*=groundGrade.Pace(desired);
            var stepFrom=at;
            RaycastHit floorHit=default;
            if(attackEntry.Active)patrolVelocity=attackEntry.Coast(desired);
            else patrolVelocity=Vector3.MoveTowards(patrolVelocity,desired,dt*(momentum.Sliding&&desired.sqrMagnitude<.0625f?15f:armed&&(path.Count>0||stationary>0||LocalFloorStep)?18f:4.5f));
            float speed=patrolVelocity.magnitude;
            if(ridingAir){
                patrolVelocity=reviewVelocity.Value;
                at=body.position;
            }else if(hurdleTime>0){
                float takeoff=hurdleTime;
                hurdleTime=Mathf.Min(1,hurdleTime+dt/Mathf.Max(.4f,hurdleSpan));
                // Keep the end of a vertical release as a real pose even when
                // one long frame would otherwise start the lateral arc too.
                if(takeoff<liftFraction&&hurdleTime>liftFraction)hurdleTime=liftFraction;
                var face=Vector3.ProjectOnPlane(hurdleTo-hurdleFrom,Vector3.up);
                at=HurdlePoint(hurdleTime);
                body.SetPositionAndRotation(at,Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(face),dt*480));
                patrolVelocity=Vector3.zero;
                if(hurdleTime>=1){
                    hurdleTime=0;hurdleSettle=.20f;
                    patrolVelocity=face.normalized*Mathf.Min(1.6f,face.magnitude/hurdleSpan*.45f);
                    audio.DemoFoot("outdoorStone",false,at);
                }
            }
            else if(speed>.025f&&ClearStep(at,patrolVelocity.normalized,Mathf.Max(.015f,speed*dt),out var floor,out floorHit)
                &&(!armed||Passage(at,patrolVelocity.normalized,speed*dt+.035f))
                &&PlaceGroundStride(at,patrolVelocity,dt,floor,out var nextFoot))
            {
                failedFoot=0;
                at=nextFoot;
                body.SetPositionAndRotation(at,Quaternion.RotateTowards(body.rotation,
                    Quaternion.LookRotation(patrolVelocity),dt*480));
            }
            else if(speed>.025f){
                failedFoot++;
                patrolVelocity=Vector3.zero;
                plannedVelocity=Vector3.zero;
            }
            hurdleSettle=Mathf.Max(0,hurdleSettle-dt);
            speed=patrolVelocity.magnitude;
            // Keep the route planner and the body on exactly the same floor.
            // No extra terrain query for the distant members of a squad.
            var travel=at-stepFrom;
            bool tread=gradeWalk&&floorHit.collider&&(Mathf.Abs(travel.y)>.018f||groundGrade.OnTread)
                &&floorHit.collider.TryGetComponent<ValleySurface>(out var surface)&&surface.stair;
            groundGrade.Follow(travel,dt,floorHit.collider?floorHit.normal:Vector3.up,gradeWalk,tread);
            runBlend=Mathf.MoveTowards(runBlend,Mathf.InverseLerp(1.6f,2.45f,speed),dt*5);
            float previous=gait;
            StepClock(speed,dt);
            if(!ridingAir&&!attackEntry.Active&&speed>.18f && ((previous<12.5f&&gait>=12.5f)||gait<previous))
                audio.DemoFoot("outdoorStone",Running,at);
            int a=49+(int)gait,b=a<73?a+1:49;
            int stride=(2+joints.Length)*PoseWidth;
            float desiredMove=tow?1:Mathf.Clamp01(speed/1.18f);
            locomotionWeight=Mathf.Lerp(locomotionWeight,desiredMove,1-Mathf.Exp(-dt*16));
            float move=locomotionWeight;
            var turn=patrolTurn.Step(body.eulerAngles.y,dt,!tow&&!Swimming&&!patrolBike&&!InExchange&&!refill&&!showcase);
            // Frames 93 and 111 are successive contacts of the same foot.
            float phase=((look?.seed??GetEntityId().GetHashCode())&255)/256f;
            var breath=ValleyGait.At(3,Time.time/(3.7f+.85f*phase)+phase);
            var sway=Vector3.Lerp(ValleyGait.At(0,gait/25),ValleyGait.At(1,gait/25),runBlend);
            float beat=gait*(2*Mathf.PI/25);
            float strideWeight=Swimming||patrolBike||tow||InExchange||attackEntry.Active?0:move;
            float ease=strideWeight*runBlend;
            float runFrame=93+gait*18/25;
            int ra=(int)runFrame,rb=ra<110?ra+1:93;
            StrideBones(stride,a,b,ra,rb,gait%1,runFrame-ra,move,breath,sway);
            float shaping=StepBlend();
            TransferWeight(shaping);
            if(MeasurePatrol){
                double end=Time.realtimeSinceStartupAsDouble;
                StrideMs=(end-stamp)*1000;poseStamp=stamp=end;
            }
            // Carry weight through the spine, allowing the head to lag by a few degrees.
            // Feed acceleration into the spine before the armed grip solve.
            // Let the neck compensate without changing the planted leg chain.
            float drive=Mathf.Clamp((speed-previousSpeed)/Mathf.Max(.001f,dt),-6,6);
            previousSpeed=speed;
            float load=ease*(1-lowAim);
            // Keep a small forward weight transfer through the walk-to-run
            // transition. Backpedalling and strafing must not tip towards the aim.
            float walkTransfer=strideWeight*(1-runBlend)*(1-lowAim)*
                Mathf.Clamp01(Vector3.Dot(patrolVelocity,body.forward)/1.18f);
            float walkPitch=(2.1f+.27f*drive+.38f*Mathf.Sin(2*beat-.32f))*walkTransfer;
            var targetLoad=new Vector2(walkPitch+(2.4f+drive*.55f)*load,Mathf.Clamp(turn.x,-5,5)*load*.42f);
            if(dt>0)runningLoad=Vector2.SmoothDamp(runningLoad,targetLoad,ref runningLoadRate,.14f,55,dt);
            joints[3].rotation=Quaternion.AngleAxis(runningLoad.x,body.right)*
                Quaternion.AngleAxis(-runningLoad.y,body.forward)*joints[3].rotation;
            joints[5].rotation=Quaternion.AngleAxis(-runningLoad.x*.56f,body.right)*joints[5].rotation;
            float swing=Mathf.Cos(beat-.42f);
            joints[1].localRotation*=Quaternion.Euler(0,3.4f*swing*ease,-1.6f*Mathf.Sin(beat)*ease);
            joints[3].localRotation*=Quaternion.Euler((3.3f+1.1f*Mathf.Sin(2*beat))*ease,-5.6f*swing*ease,1.9f*Mathf.Sin(beat-.23f)*ease);
            joints[5].localRotation*=Quaternion.Euler(-2.4f*ease,2.3f*swing*ease,0);
            if(!armed&&!showcase&&!refill){
                foreach(int index in freeElbows){
                    float lift=Mathf.Cos(beat-.64f)*(index==7?1:-1);
                    joints[index].localRotation*=Quaternion.Euler((-6-5*lift)*ease,0,0);
                    joints[index+1].localRotation*=Quaternion.Euler(3*lift*ease,0,3*ease*Mathf.Sin(beat));
                }
            }
            // Counterrotate up the chain, leaving authored foot positions and weapon grips alone.
            if(armed)turn*=.38f;
            joints[3].rotation=Quaternion.AngleAxis(-turn.x,body.up)*joints[3].rotation;
            // Spread counterrotation across the neck and head rather than
            // twisting at the skull while the neck stays rigid.
            float neckShare=joints[4]&&joints[5].parent==joints[4]?.58f:0;
            if(neckShare>0)joints[4].rotation=Quaternion.AngleAxis(neckShare*turn.x,body.up)*joints[4].rotation;
            joints[5].rotation=Quaternion.AngleAxis((1.6f-neckShare)*turn.x,body.up)*joints[5].rotation;
            float balance=Mathf.Lerp(breath.x,sway.y,move);
            joints[1].localRotation*=Quaternion.Euler(0,2*balance,-balance);
            joints[3].localRotation*=Quaternion.Euler(breath.z*.9f,-3*balance,balance);
            joints[5].localRotation*=Quaternion.Euler(-.5f*breath.z,balance*.7f,0);
            if(!armed&&!showcase&&!refill&&!InExchange&&!Swimming&&!patrolBike){
                float relaxed=1-move;
                float t=Time.time+phase*23;
                float glance=Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Sin(t*.91f)-.57f)*3));
                float settle=Mathf.Sin(t*1.39f)*relaxed;
                joints[5].localRotation*=Quaternion.Euler(2*settle,relaxed*glance*(phase<.5f?-17:15),0);
                joints[1].position+=body.right*(.016f*settle);
                joints[3].rotation=Quaternion.AngleAxis(2*settle,body.up)*joints[3].rotation;
                for(int side=0;side<2;side++){
                    int arm=6+side*6;
                    float sign=side==0?-1:1;
                    joints[arm].rotation=Quaternion.AngleAxis(sign*8*relaxed-.21f*turn.y,body.forward)*
                        Quaternion.AngleAxis((5+sign*2)*relaxed-sign*.58f*turn.y,body.right)*joints[arm].rotation;
                    joints[arm+1].rotation=Quaternion.AngleAxis((-17+sign*4)*relaxed-.36f*Mathf.Abs(turn.y),body.right)*joints[arm+1].rotation;
                    joints[arm+3].rotation=Quaternion.AngleAxis(sign*4*relaxed,body.forward)*joints[arm+3].rotation;
                }
            }
            // Impact must precede grip IK. Moving the chest afterwards moves
            // the arms away from weapons which are anchored outside the rig.
            GradePosture(shaping);
            AbsorbImpact(dt);
            PoseCheck("spine");
            ShowToy(showcase,dt);
            if(MeasurePatrol&&refill){
                double startRefill=Time.realtimeSinceStartupAsDouble;
                AnimateRefill(true,dt);
                var spent=(Time.realtimeSinceStartupAsDouble-startRefill)*1000;
                PeakRefillMs=Math.Max(PeakRefillMs,spent);
                if(spent>25)Debug.LogWarning($"REFILL HITCH {name} ms={spent:F2} phase={refillPhase:F2}");
            }else AnimateRefill(refill,dt);
            FingerOpening=0;
            if(InExchange && visitor)Exchange(dt);
            else if(Response==Greeting.Talking)
                joints[5].localRotation*=Quaternion.Euler(4*Mathf.Sin(Time.time*7),0,3);
            bool loosePalm=NaturalPatrol&&!armed&&!showcase&&showing<=0&&!refill&&refillPhase<=0&&!InExchange&&!tow&&!patrolBike&&!Swimming&&hurdleTime<=0;
            float easeHand=loosePalm?1-Mathf.SmoothStep(0,1,move):0;
            if(easeHand>0)RelaxPatrolHands(easeHand,Time.time+phase*21);
            for(int i=0;i<patrolDigits.Length;i++){
                if(!patrolDigits[i])continue;
                float opening=Answering&&InExchange&&i<4?0:FingerOpening;
                float curl=(27+3*(i%4))*(1-opening/27f);
                if(i<4&&refillPhase>0)curl=8+GestureKey(refillPhase,17);
                if(i>=4&&showing>0){
                    if(i==5||i==6)curl=GestureKey(showing,19+i-5);
                    else curl*=1-.76f*GestureKey(showing,11)/72;
                }
                if(easeHand>0)curl+=(2.9f*Mathf.Sin(Time.time*1.63f+phase*22-i*.37f)-6)*easeHand;
                var goalCurl=Quaternion.Euler(loosePalm?curl:-curl,0,0);
                bool precise=armed||tow||patrolBike||refillPhase>0||showing>0||InExchange;
                patrolDigits[i].localRotation=precise?goalCurl:Quaternion.Slerp(
                    patrolDigits[i].localRotation,goalCurl,1-Mathf.Exp(-dt*(23-2*(i%4))));
            }
            Swim(dt);
            if(armed){
                LowAimPose(dt);RecoilPose(dt);PoseCheck("gesture");
                using(ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Actor.Hold"):default)MatchPose(dt);
                PoseCheck("match");
                bool focus=State==MatchState.Attack&&!Swimming&&!patrolBike&&!InExchange&&FieldGun&&FieldGun.gameObject.activeInHierarchy;
                float gap=focus?Vector3.Distance(joints[5].position,FieldGun.position):0;
                cheek=Mathf.Lerp(cheek,Mathf.InverseLerp(.17f,.33f,gap),1-Mathf.Exp(-dt*13));
                if(focus&&gap>.17f){
                    joints[5].localRotation*=Quaternion.Euler(4.6f*cheek,1.4f*cheek,-4*cheek);
                }
            }
            float scan=Time.time*1.43f+phase*18;
            float lookYaw=turn.x*1.7f+Mathf.Sin(scan)*(move>.1f?4:7);
            float lookDown=1.7f*Mathf.Sin(scan*1.32f)+ease*Mathf.Sin(beat*2)*1.3f;
            if(refill||InExchange||Answering)lookDown+=refill?15:8;
            else if(armed&&guide&&(State==MatchState.Attack||State==MatchState.Chase)){
                var delta=body.InverseTransformDirection(EnemyCentre-joints[5].position);
                float angle=Mathf.Atan2(delta.x,Mathf.Max(.05f,delta.z))*Mathf.Rad2Deg;
                lookYaw=Mathf.Clamp(angle,-31,31)*(State==MatchState.Attack?.24f:.68f);
                lookDown-=Mathf.Clamp(Mathf.Atan2(delta.y,new Vector2(delta.x,delta.z).magnitude)*Mathf.Rad2Deg,-25,25)*.28f;
            }
            var attention=new Vector3(lookDown,lookYaw,-.13f*lookYaw+.9f*Mathf.Cos(scan));
            if(!armor&&dt>0){
                attentionAngles=Vector3.SmoothDamp(attentionAngles,attention,ref attentionVelocity,.148f,150,dt);
                OrientHead(attentionAngles);
            }
            // A one-frame show request can leave the toy on the wrist for the
            // remainder of its gesture. Preserve that arm until it is stowed.
            if(loosePalm)
                EmptyArmCycle(move,runBlend,beat,dt);
            RollSleeves(dt);
            using(ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Actor.Flex"):default)FlexGloves(dt,loosePalm:loosePalm);
            if(loosePalm||adjustment>0)AccessoryBeat(dt,move,loosePalm);
            using(ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Actor.Slope"):default)FollowSlope(dt);
            PoseCheck("head-gloves");poseStamp=0;
            if(MeasurePatrol)PoseMs=(Time.realtimeSinceStartupAsDouble-stamp)*1000;
        }

        ValleyPlayer guide;
        float buoyancy,submerged,cycle;
        bool afloat;
        internal float Immersion=>submerged;
        internal bool Swimming=>afloat;

        void Swim(float dt)
        {
            if(!guide || !guide.world)return;
            var at=body.position;
            var map=guide.world.Map;
            afloat=map.RiverAbove(at+Vector3.up*(afloat?.73f:.94f));
            if(!afloat && buoyancy<=0)return;
            float depth=map.WaterLevel(at)-at.y;
            buoyancy=Mathf.MoveTowards(buoyancy,afloat?1:0,dt*3);
            submerged=Mathf.MoveTowards(submerged,afloat?Mathf.InverseLerp(1.55f,2.45f,depth):0,dt*2);
            cycle=Mathf.Repeat(cycle+dt*Mathf.Lerp(.84f,.61f,submerged),1);
            float roll=Mathf.Sin(cycle*2*Mathf.PI)*(1-submerged)*13;
            float lift=depth-.19f-submerged*.82f;
            patrolCollider.direction=buoyancy>.5f?2:1;
            // Hip lift is measured in world metres, collider.center in
            // scaled rig units. They must describe the same swimming body.
            patrolCollider.center=Vector3.up*Mathf.Lerp(1.02f,lift/Mathf.Max(.05f,body.lossyScale.y),buoyancy);
            var hips=joints[1];
            hips.position=Vector3.Lerp(hips.position,at+Vector3.up*lift,buoyancy);
            hips.rotation=Quaternion.Slerp(hips.rotation,body.rotation*Quaternion.Euler(84,0,0)*Quaternion.Euler(0,roll,0),buoyancy);
            joints[5].localRotation=Quaternion.Slerp(joints[5].localRotation,
                Quaternion.Euler(-50+submerged*32,-roll,0),buoyancy);
            for(int side=-1;side<=1;side+=2)
            {
                Paddle(side<0?6:12,side,0,new Vector3(side,.38f-.50f*submerged,-.27f));
                Paddle(side<0?9:15,side,1,new Vector3(side*.85f*submerged,-1,0));
            }
        }

        // Preserve each costume rig's segment lengths when retargeting the Blender paths.
        void Paddle(int index,int side,int track,Vector3 pole)
        {
            var upper=joints[index];
            var lower=joints[index+1];
            var end=joints[index+2];
            if(buoyancy<=0)return;
            var root=upper.position;
            float a=Vector3.Distance(root,lower.position),b=Vector3.Distance(lower.position,end.position);
            var path=body.rotation*ValleyGait.Stroke(side,track,cycle,submerged);
            var delta=Vector3.Lerp(end.position-root,path*((a+b)/(track==0?.36f:.58f)),buoyancy);
            float length=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            var axis=delta.normalized;
            float along=(a*a-b*b+length*length)/(2*length);
            var bend=Vector3.ProjectOnPlane(body.rotation*pole,axis).normalized;
            var middle=along*axis+Mathf.Sqrt(Mathf.Max(0,a*a-along*along))*bend;
            upper.rotation=Quaternion.FromToRotation(lower.position-root,middle)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(end.position-lower.position,axis*length-middle)*lower.rotation;
        }

        internal void ReactToImpact(Vector3 point,Vector3 direction,float strength)
        {
            if(!patrol||Health<=0)return;
            healthExact=Mathf.Max(0,healthExact-(look==null?Mathf.RoundToInt(Mathf.Max(0,strength)*8):Mathf.Max(0,strength)*8));
            if(Fallen){
                physicalBones[1].AddForceAtPosition(direction.normalized*Mathf.Min(3,strength*.13f),point,ForceMode.VelocityChange);
                if(Health<=0&&matchProp)matchProp.gameObject.SetActive(false);
                return;
            }
            if(Health>0)
            {
                if(strength>0)StopStanding();
                impactDirection=direction.normalized;
                flinch=Mathf.Max(flinch,Mathf.Clamp01(strength/13));
                return;
            }
            var axis=direction.normalized;
            float power=Mathf.Clamp01(strength/6);
            patrolVelocity=ValleyHitMotion.Speed(patrolBike?patrolBike.Body.linearVelocity:patrolVelocity,axis,power);
            Fall(point,axis*.45f);
            var spin=ValleyHitMotion.Spin(physicalBones[1].position,point,axis,power);
            foreach(var part in physicalBones)if(part){
                part.angularVelocity=spin;
                part.linearVelocity+=Vector3.Cross(spin,part.position-physicalBones[1].position)*.58f;
            }
        }

        internal void BikeCrash(Vector3 launch,float speed){
            if(Fallen||!patrol)return;
            ReleaseBike();
            healthExact=Mathf.Max(0,healthExact-Mathf.RoundToInt(speed*speed*1.9f));
            patrolVelocity=Vector3.ClampMagnitude(launch,12);
            Fall(body.position+Vector3.up,launch);
        }
        internal void BilliardHit(Vector3 point,Vector3 direction){
            if(!patrol||Health<=0||armor)return;
            healthExact=0;
            ReleaseBike();
            patrolVelocity=direction*9+Vector3.up*2;
            if(!Fallen)Fall(point,patrolVelocity);
        }
        internal void BlastHit(Vector3 from,float radius,float damage,float force){
            if(armor&&armor.Hull>0)return;
            if(!patrol||Health<=0)return;
            var d=Position+Vector3.up*(Fallen?0:.85f)-from;
            float w=1-Mathf.SmoothStep(0,1,d.magnitude/radius);
            if(w<.035f)return;
            if(airPassenger!=null)w*=airPassenger.CabinTransmission(from);
            if(w>.25f&&exposure)using(new FieldTrace.Measurement("Blast.ignite"))exposure.Ignite();
            healthExact=Mathf.Max(0,healthExact-Mathf.RoundToInt(damage*w));
            if(w*force<3&&Health>0){StopStanding();flinch=w;return;}
            var v=(d.normalized+Vector3.up*.65f).normalized*Mathf.Min(14,w*force);
            if(Fallen){
                foreach(var part in physicalBones)if(part)part.AddForce(v,ForceMode.VelocityChange);
                riseAt=Time.time+2.4f;
                if(Health<=0&&matchProp)matchProp.gameObject.SetActive(false);
                return;
            }
            ReleaseBike();patrolVelocity=v;
            Fall(body.position+Vector3.up,v);
        }
        float riseAt;
        // A ragdoll is parented to unit-scale physics bodies in world space.
        // Do not feed those scales back into the much smaller nested child rig.
        struct PatrolJointPose {
            internal Vector3 position,scale;
            internal Quaternion rotation;
        }
        PatrolJointPose[] beforeFall;
        Transform beforeFallRoot;
        Bounds beforeFallBounds;
        bool beforeFallOffscreen;

        void RecoverFall(){
            GroundDefence();
            if(Health<=0||Time.time<riseAt||!physicalBones[1]||Mathf.Abs(physicalBones[1].linearVelocity.y)>1.4f)return;
            var origin=physicalBones[1].position;
            if(!GroundBelow(origin+Vector3.up*.6f,2,out var hit)||hit.normal.y<.65f)return;
            CaptureLanding();
            foreach(var rb in physicalBones)if(rb){
                int index=System.Array.IndexOf(physicalBones,rb);
                int parent=recipe.bones[index].parent;
                var bone=joints[index];
                var pose=beforeFall[index];
                bone.SetParent(parent>=0?joints[parent]:body,false);
                bone.SetLocalPositionAndRotation(pose.position,pose.rotation);
                bone.localScale=pose.scale;
                rb.gameObject.SetActive(false);Destroy(rb.gameObject);
            }
            physicalBones=null;body.position=hit.point;patrolVelocity=Vector3.zero;
            skin.rootBone=beforeFallRoot;
            skin.updateWhenOffscreen=beforeFallOffscreen;
            skin.localBounds=beforeFallBounds;
            patrolCollider.enabled=true;rideDelay=5;cooldown=1;flinch=.6f;
            StandAfterLanding();
        }
        static void LinkFall(Transform node,Rigidbody parent,Vector3 anchor)
        {
            var joint=node.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody=parent;
            joint.anchor=node.InverseTransformPoint(anchor);
            joint.autoConfigureConnectedAnchor=false;
            joint.connectedAnchor=parent.transform.InverseTransformPoint(anchor);
            joint.lowTwistLimit=new SoftJointLimit{limit=-22};
            joint.highTwistLimit=new SoftJointLimit{limit=22};
            joint.swing1Limit=new SoftJointLimit{limit=55};
            joint.swing2Limit=new SoftJointLimit{limit=35};
            joint.enableProjection=true;
        }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Exercise the real constraint, CCD and contact paths in an
        // isolated physics scene. Never tick the live level or a player.
        static bool primedFall;
        internal static void PrimeFall()
        {
            if(primedFall||Array.IndexOf(Environment.GetCommandLineArgs(),"--skip-fall-prime")>=0)return;
            primedFall=true;
            double start=Time.realtimeSinceStartupAsDouble;
            Scene scene=SceneManager.CreateScene("Fall contact preparation",new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            try{
                var local=scene.GetPhysicsScene();
                GameObject Node(string name,Vector3 at){
                    var n=new GameObject(name);
                    SceneManager.MoveGameObjectToScene(n,scene);
                    n.transform.position=at;
                    return n;
                }
                var floor=Node("Contact",Vector3.down*.1f);
                floor.AddComponent<BoxCollider>().size=new Vector3(3,.2f,3);
                Rigidbody parent=null;
                for(int k=0;k<3;k++){
                    var node=Node("Joint",Vector3.up*(.23f+.42f*k));
                    var c=node.AddComponent<CapsuleCollider>();
                    c.radius=.085f;c.height=.43f;
                    var bone=node.AddComponent<Rigidbody>();
                    bone.mass=2;bone.interpolation=RigidbodyInterpolation.Interpolate;
                    bone.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                    bone.linearVelocity=Vector3.down*2;
                    if(parent){
                        Physics.IgnoreCollision(parent.GetComponent<CapsuleCollider>(),c);
                        LinkFall(node.transform,parent,node.transform.position-Vector3.up*.21f);
                    }
                    parent=bone;
                }
                parent.AddForceAtPosition(Vector3.right*3,parent.position+Vector3.up*.09f,ForceMode.VelocityChange);
                for(int i=0;i<6;i++)local.Simulate(.02f);
            }finally{
                SceneManager.UnloadSceneAsync(scene);
            }
            Debug.Log($"FALL PRIME startupMs={(Time.realtimeSinceStartupAsDouble-start)*1000:F1}");
        }
#endif
        void Fall(Vector3 point,Vector3 impulse)
        {
            using var fallTime=new FieldTrace.Measurement("Npc.Fall");
            StopStanding();
            EndPass();kneelTime=0;melee?.Hide();
            if(Health<=0)FieldTrace.Note(this,"down");
            explosives?.Hide();
            patrolEagle?.Hide();
            if(patrolCase)patrolCase.HideImmediately();
            if(matchProp)matchProp.gameObject.SetActive(false);
            if(RefillVisual)RefillVisual.gameObject.SetActive(false);
            StandDown();
            if(shield)DropShield();
            if(disarmed>0&&matchProp){matchProp.SetParent(joints[14],true);disarmed=0;}
            groundShot=Time.time+.52f;
            hurdleTime=0;ReleaseBike();riseAt=Time.time+2.4f;
            patrolCollider.enabled=false;
            physicalBones=new Rigidbody[joints.Length];
            var anchors=new Vector3[joints.Length];
            for(int i=0;i<joints.Length;i++)anchors[i]=joints[i].position;
            // Leave the rendered pose intact and bind each visible joint to its
            // corresponding physical segment at that joint's current transform.
            int[] segments={1,2,3,4,5,6,7,9,10,12,13,15,16};
            var colliders=new List<Collider>();
            Rigidbody closest=null;
            float distance=float.PositiveInfinity;
            foreach(int i in segments)
            {
                Vector3 end=anchors[i]+Vector3.up*.18f;
                for(int j=i+1;j<joints.Length;j++)
                    if(recipe.bones[j].parent==i){end=anchors[j];break;}
                var delta=end-anchors[i];
                var node=new GameObject(recipe.bones[i].name+" physics").transform;
                node.SetParent(transform,true);
                node.SetPositionAndRotation((anchors[i]+end)*.5f,Quaternion.FromToRotation(Vector3.up,delta.normalized));
                float radius=ValleyNajin.PatrolScale*(i<=5?.105f:i is 9 or 10 or 15 or 16?.065f:.047f);
                var capsule=node.gameObject.AddComponent<CapsuleCollider>();
                capsule.radius=radius;capsule.height=Mathf.Max(2*radius,delta.magnitude+radius);
                foreach(var other in colliders)Physics.IgnoreCollision(capsule,other);
                colliders.Add(capsule);
                var rigid=node.gameObject.AddComponent<Rigidbody>();
                rigid.mass=i<=3?7f:2f;rigid.linearDamping=.16f;rigid.angularDamping=1.5f;
                rigid.interpolation=RigidbodyInterpolation.Interpolate;
                rigid.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                rigid.linearVelocity=patrolVelocity;
                physicalBones[i]=rigid;
                if((point-node.position).sqrMagnitude<distance){distance=(point-node.position).sqrMagnitude;closest=rigid;}
                int parent=recipe.bones[i].parent;
                if(parent>=0&&physicalBones[parent])LinkFall(node,physicalBones[parent],anchors[i]);
            }
            beforeFall??=new PatrolJointPose[joints.Length];
            beforeFallRoot=skin.rootBone;
            beforeFallBounds=skin.localBounds;
            beforeFallOffscreen=skin.updateWhenOffscreen;
            foreach(int i in segments){
                var bone=joints[i];
                beforeFall[i]=new PatrolJointPose {
                    position=bone.localPosition,rotation=bone.localRotation,scale=bone.localScale
                };
                bone.SetParent(physicalBones[i].transform,true);
            }
            skin.rootBone=transform;
            skin.localBounds=new Bounds(transform.InverseTransformPoint(body.position),Vector3.one*20);
            skin.updateWhenOffscreen=true;
            closest.AddForceAtPosition(impulse,closest.position+Vector3.ClampMagnitude(point-closest.position,.12f),ForceMode.VelocityChange);
        }

        // Evaluate one gait when its blend is exactly at an endpoint.
        // Keep angular interpolation for all mixed walk/run and idle poses.
        void StrideBones(int stride,int a,int b,int ra,int rb,float walkT,float runT,
            float move,Vector3 breath,Vector3 sway)
        {
            using var cost=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Actor.Bones"):default;
            bool running=runBlend>=1;
            int from=(running?ra:a)*stride,to=(running?rb:b)*stride;
            float phase=running?runT:walkT;
            bool mixed=!running&&runBlend>0;
            var center=Vector3.Lerp(new Vector3(breath.x*.005f,breath.z*.003f,0),
                new Vector3(sway.y*.006f,sway.z*.004f,0),move);
            for(int i=0;i<joints.Length;i++)
            {
                int k=(i+2)*PoseWidth;
                var pos=Point(poses,k);
                var rotation=Turn(poses,k);
                if(move>0){
                    var p=Vector3.Lerp(Point(poses,from+k),Point(poses,to+k),phase);
                    var q=Quaternion.Slerp(Turn(poses,from+k),Turn(poses,to+k),phase);
                    if(mixed){
                        p=Vector3.Lerp(p,Vector3.Lerp(Point(poses,ra*stride+k),
                            Point(poses,rb*stride+k),runT),runBlend);
                        q=Quaternion.Slerp(q,Quaternion.Slerp(Turn(poses,ra*stride+k),
                            Turn(poses,rb*stride+k),runT),runBlend);
                    }
                    pos=Vector3.Lerp(pos,p,move);
                    rotation=Quaternion.Slerp(rotation,q,move);
                }
                if(i==1)pos+=center;
                else if(i==6)pos.x-=.059f;
                else if(i==12)pos.x+=.059f;
                joints[i].SetLocalPositionAndRotation(pos,rotation);
            }
        }
        float patrolDebt;
        void Update()
        {
            using var entryAudit=ValleyEntryReview.Measure(1);
            using var sampledCost=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Actor.Total"):default;
            if(patrol&&guide&&guide.StrategicView&&guide.StrategicView.HoldActor(this))return;
            if(kneelTime>0){Kneel(Time.deltaTime);return;}
            if(patrol&&armed&&guide&&guide.BattleLive){
                GuardPiece(patrolChest);
                GuardPiece(patrolMask);
                RecoverHealth(Time.deltaTime);
            }
            if(Fallen){if(Time.timeScale>0)RecoverFall();return;}
            if(Rising){AdvanceStanding(Time.deltaTime);return;}
            if(recipe==null)return;
            if(patrol){
                double start=Time.realtimeSinceStartupAsDouble;
                if(MeasurePatrol)MoveMs=StrideMs=PoseMs=0;
                float step=Time.deltaTime;
                if(step<=0)return;
                // Decimate only distant walking searches. Vehicles, transitions,
                // close combat and attacks always advance on the display clock.
                if(airPassenger==null&&fullRatePlanning&&armed&&guide&&guide.view&&State==MatchState.Search&&!armor&&!patrolBike&&!InTransit&&
                    !InExchange&&hurdleTime<=0&&!afloat&&!attackEntry.Active&&
                    (body.position-guide.view.transform.position).sqrMagnitude>80*80){
                    patrolDebt+=step;
                    if(patrolDebt<.039f+(GetEntityId().GetHashCode()&7)*.002f){PatrolMs=0;return;}
                    step=patrolDebt;
                }else step+=patrolDebt;
                patrolDebt=0;
                AdvancePatrol(Mathf.Min(.064f,step));
                PatrolMs=(Time.realtimeSinceStartupAsDouble-start)*1000;
                if(MeasurePatrol)MatchObserver?.SamplePatrol(this);
                if(MeasurePatrol&&PatrolMs>3.5)FieldTrace.Record($"AGENT frame={Time.frameCount} name={name} ms={PatrolMs:F1} move={MoveMs:F1} stride={StrideMs:F1} pose={PoseMs:F1} state={State} bike={(bool)patrolBike} armor={(bool)armor}");
                if(PatrolMs>80)Debug.LogWarning($"PATROL HITCH {name} {PatrolMs:F1}ms {State} move={MoveMs:F1} stride={StrideMs:F1} pose={PoseMs:F1} bike={(bool)patrolBike} armor={(bool)armor} frame={Time.frameCount} measured={MeasurePatrol} other={(MeasurePatrol?PatrolMs-MoveMs-StrideMs-PoseMs:-1):F1}");
                return;
            }
            elapsed=Mathf.Repeat(elapsed+Time.deltaTime,recipe.frames/(float)recipe.rate);
            var frame=elapsed*recipe.rate;
            Present(frame);
            var whole=(int)frame;
            if(whole==lastFrame) return;
            foreach(var foot in recipe.events)
                if(lastFrame<whole ? foot.frame>lastFrame && foot.frame<=whole : foot.frame>lastFrame || foot.frame<=whole)
                    audio.DemoFoot(foot.bank,foot.run,new Vector3(foot.at[0],foot.at[1],foot.at[2]));
            lastFrame=whole;
        }

        internal void Present(float frame)
        {
            using var sampledCost=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Actor.Pose"):default;
            frame=Mathf.Repeat(frame,recipe.frames);
            var a=(int)frame;
            var b=(a+1)%recipe.frames;
            var stride=(2+joints.Length)*PoseWidth;
            Blend(body,a*stride,b*stride,frame-a);
            body.localPosition=SmoothRoot(a,b,stride,frame-a);
            int box=a*stride+PoseWidth;
            cargo.gameObject.SetActive(poses[box+7]>.1f);
            if(Holding) Blend(cargo,box,b*stride+PoseWidth,frame-a);
            for(int i=0;i<joints.Length;i++)
            {
                var address=(i+2)*PoseWidth;
                Blend(joints[i],a*stride+address,b*stride+address,frame-a);
            }
        }

        Vector3 SmoothRoot(int a,int b,int stride,float t)
        {
            var from=Point(poses,a*stride);
            var to=Point(poses,b*stride);
            var before=Point(poses,((a+recipe.frames-1)%recipe.frames)*stride);
            var after=Point(poses,((b+1)%recipe.frames)*stride);
            var step=(to-from).magnitude;
            if(step<.00001f)return from;
            // Keep the baked route and ease frame-to-frame root velocity.
            var incoming=Vector3.ClampMagnitude((to-before)*.5f,step*2);
            var outgoing=Vector3.ClampMagnitude((after-from)*.5f,step*2);
            float t2=t*t,t3=t2*t;
            var smooth=Vector3.LerpUnclamped(from,to,3*t2-2*t3)+incoming*(t3-2*t2+t)+outgoing*(t3-t2);
            return Vector3.Max(Vector3.Min(from,to),Vector3.Min(Vector3.Max(from,to),smooth));
        }

        static Vector3 Point(float[] values,int at) => new(values[at],values[at+1],values[at+2]);
        static Quaternion Turn(float[] values,int at) => new(values[at+3],values[at+4],values[at+5],values[at+6]);
        static void Apply(Transform joint,float[] data,int at)
        {
            joint.SetLocalPositionAndRotation(Point(data,at),Turn(data,at));
            joint.localScale=Point(data,at+7);
        }

        void Blend(Transform joint,int a,int b,float blend)
        {
            joint.SetLocalPositionAndRotation(Vector3.Lerp(Point(poses,a),Point(poses,b),blend),
                Quaternion.Slerp(Turn(poses,a),Turn(poses,b),blend));
            joint.localScale=Vector3.Lerp(Point(poses,a+7),Point(poses,b+7),blend);
        }
    }
}
