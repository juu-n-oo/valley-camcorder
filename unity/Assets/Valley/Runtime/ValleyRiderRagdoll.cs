using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // Jointed rigid bodies remain physical after ejection, including ground impacts.
    public sealed class ValleyRiderRagdoll : MonoBehaviour
    {
        public Rigidbody Head {get;private set;}
        public Rigidbody Hips {get;private set;}
        public float Age {get;private set;}
        public float LargestImpact {get;private set;}
        readonly List<Rigidbody> bodies=new();
        readonly List<Collider> contactShapes=new();
        static readonly int[] SkinOwners={0,1,2,3,4,5,6,7,8,9,10,2,2,2,2,1,1,1,1,19,20,19,20,4,6,8,10,4,6,8,10,0};
        ValleyPlayer owner;
        SkinnedMeshRenderer fallSideHair;
        Transform[] fallSkinBones;
        ValleyUniformArms fallArms;
        readonly Collider[] hairHits=new Collider[12];
        readonly RaycastHit[] tailHits=new RaycastHit[16];
        readonly Vector3[] tailRest=new Vector3[4];

        (Transform part,Quaternion pose)[] release;
        int releaseCount;
        float releaseTime;
        internal int ReleasedDigits=>releaseCount;
        internal float PalmSkew{get;private set;}
        void LateUpdate()
        {
            if(release!=null&&releaseCount!=0){
                releaseTime+=Time.deltaTime;
                for(int i=0;i<releaseCount;i++){
                    var target=release[i];
                    if(!target.part)continue;
                    float t=releaseTime>=.24f?1:1-Mathf.Exp(-Time.deltaTime*(21-2*(i%3)));
                    target.part.localRotation=Quaternion.Slerp(target.part.localRotation,target.pose,t);
                }
                if(releaseTime>=.24f)release=null;
            }
            if(fallSkinBones==null||!owner)return;
            if(fallSkinBones.Length>30)
            {
                // Keep the intermediate knee skin in the bend plane once the
                // animated hierarchy has given way to rigid thigh/shin pairs.
                fallSkinBones[29].rotation=Quaternion.Slerp(fallSkinBones[7].rotation,fallSkinBones[8].rotation,.5f);
                fallSkinBones[30].rotation=Quaternion.Slerp(fallSkinBones[9].rotation,fallSkinBones[10].rotation,.5f);
            }
            if(fallArms)fallArms.Pose(fallSkinBones,true,false,true);
            ValleyNajin.UpdateSideHair(fallSideHair,fallSkinBones,transform,null,hairHits,owner.interactionMask,Time.deltaTime);
            for(int i=12;i<=14;i++)
            {
                var link=fallSkinBones[i];
                var target=link.parent.TransformPoint(tailRest[i-11]);
                var from=fallSkinBones[i-1].position;
                var path=target-from;
                if(path.sqrMagnitude<.000001f)continue;
                int count=Physics.SphereCastNonAlloc(from,.035f,path.normalized,tailHits,path.magnitude,
                    owner.interactionMask,QueryTriggerInteraction.Ignore);
                for(int j=0;j<count;j++)
                {
                    var hit=tailHits[j];
                    if(hit.collider.transform.IsChildOf(transform)||hit.collider.transform.IsChildOf(owner.transform))continue;
                    if(hit.distance>Vector3.Distance(from,target))continue;
                    target=from+path.normalized*Mathf.Max(0,hit.distance-.007f);
                }
                link.position=Vector3.Lerp(link.position,target,1-Mathf.Exp(-Time.deltaTime*28));
            }
        }
        float impactAt;
        static PhysicsMaterial groundContact;
        public void Begin(ValleyPlayer rider,ValleyBicycle bike,Vector3 velocity)
        {
            using var measure=new FieldTrace.Measurement("Fall.Rider");
            owner=rider;
            var najin=rider.GetComponent<ValleyNajin>();
            var joints=najin?najin.Joints:null;
            var segments=new Rigidbody[32];
            release=new (Transform part,Quaternion pose)[30];
            releaseCount=0;releaseTime=0;PalmSkew=0;
            Vector3 At(int index,Vector3 fallback)=>joints!=null?joints[index].position:fallback;
            Quaternion Turn(int index,Quaternion fallback)=>joints!=null?joints[index].rotation:fallback;
            var forward=bike?bike.Forward:rider.transform.forward;
            var right=bike?bike.Right:rider.transform.right;
            Vector3 PosePoint(Vector3 local)=>bike?bike.At(local):rider.transform.TransformPoint(local);
            var turn=Quaternion.LookRotation(forward,Vector3.up);
            Hips=Bone(bike,"Hips","rider_torso",At(0,PosePoint(new(0,.89f,-.255f))),Turn(0,turn),new(.9f,.31f,.55f),17,.16f,.20f);
            var torso=Bone(bike,"Torso","rider_torso",At(1,PosePoint(new(0,1.13f,-.18f))),Turn(1,turn),new(1,1,.65f),25,.16f,.43f);
            Join(torso,Hips,Hips.position,24,22);
            Head=Bone(bike,"Head","rider_head",At(2,PosePoint(new(0,1.46f,-.15f))),Turn(2,turn),Vector3.one,5,.087f,.19f);
            // The camera is inside the physical head; keep its mesh out of that camera.
            Head.GetComponentInChildren<Renderer>().shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            Join(Head,torso,At(16,PosePoint(new(0,1.35f,-.15f))),27,23,torso.transform.up,torso.transform.right);
            segments[0]=Hips;segments[1]=torso;segments[2]=Head;
            foreach(var side in new[]{-1,1})
            {
                bool left=side>0;
                int leg=left?7:9,arm=left?3:5,shoe=left?19:20;
                var hip=At(leg,PosePoint(new Vector3(side*.11f,.88f,-.255f)));
                var foot=At(shoe,bike?(left?bike.visualRider.LeftFoot:bike.visualRider.RightFoot):PosePoint(new Vector3(side*.13f,.08f,0)));
                var knee=At(leg+1,ValleyBicycleRider.Knee(hip,foot,forward+right*(-side*.35f),.42f,.43f));
                var thigh=Limb(bike,"Thigh "+side,"rider_thigh",hip,knee,.42f,8,.064f,joints!=null);
                var shin=Limb(bike,"Shin "+side,"rider_shin",knee,foot,.43f,5,.046f,joints!=null);
                var boot=Bone(bike,"Boot "+side,"rider_boot",foot,turn,Vector3.one,1.4f,.05f,.20f);
                segments[leg]=thigh;segments[leg+1]=shin;segments[shoe]=boot;
                Join(thigh,Hips,hip,65,50);JoinBending(shin,thigh,knee,knee-hip,foot-knee,right,6,66);
                Join(boot,shin,foot,10,24,foot-knee,right,11);
                var shoulder=At(arm,PosePoint(new(side*.20f,1.26f,-.17f)));
                var handRig=left?rider.hands.CurrentLeft:rider.hands.CurrentRight;
                var source=handRig.model;
                var elbowPoint=At(arm+1,shoulder);
                var hand=joints!=null?2*joints[left?23:24].position-elbowPoint:
                    bike?bike.Steered(new(side*.239f,1.015f,.278f)):PosePoint(new Vector3(side*.28f,.87f,0));
                var elbow=At(arm+1,ValleyBicycleRider.Knee(shoulder,hand,-rider.transform.up+right*(-side*.5f),.325f,.296f));
                var upper=Limb(bike,"Upper arm "+side,"rider_upper_arm",shoulder,elbow,.325f,3,.043f,joints!=null);
                var forearm=Limb(bike,"Forearm "+side,"rider_forearm",elbow,hand,.296f,2,.033f,joints!=null);
                Join(upper,torso,shoulder,75,60);JoinBending(forearm,upper,elbow,elbow-shoulder,hand-elbow,right,9,67);
                segments[arm]=upper;segments[arm+1]=forearm;
                using var handTimer=new FieldTrace.Measurement("Fall.Hand");
                var fingers=Instantiate(source,forearm.transform);fingers.name="Articulated fall hand";
                releaseCount=handRig.ReleaseFallingHand(fingers,release,releaseCount);
                var forearmDirection=(hand-elbow).normalized;
                var wristFrame=handRig.frame.rotation;
                if(forearmDirection.sqrMagnitude>.01f)
                {
                    var neutral=Quaternion.FromToRotation(wristFrame*Vector3.forward,forearmDirection)*wristFrame;
                    wristFrame=Quaternion.RotateTowards(neutral,wristFrame,24);
                }
                var modelOffset=Quaternion.Inverse(handRig.frame.rotation)*source.rotation;
                var modelPosition=handRig.frame.InverseTransformPoint(source.position);
                fingers.SetPositionAndRotation(hand+wristFrame*Vector3.Scale(modelPosition,handRig.frame.lossyScale),
                    wristFrame*modelOffset);
                var parentScale=forearm.transform.lossyScale;
                var handScale=source.lossyScale;
                fingers.localScale=new Vector3(handScale.x/parentScale.x,handScale.y/parentScale.y,handScale.z/parentScale.z);
                var basis=fingers.localToWorldMatrix;
                Vector3 x=basis.GetColumn(0),y=basis.GetColumn(1),z=basis.GetColumn(2);
                x.Normalize();y.Normalize();z.Normalize();
                PalmSkew=Mathf.Max(PalmSkew,Mathf.Max(Mathf.Abs(Vector3.Dot(x,y)),
                    Mathf.Max(Mathf.Abs(Vector3.Dot(y,z)),Mathf.Abs(Vector3.Dot(z,x)))));
                var palm=new GameObject("Hand contact").transform;
                palm.SetParent(forearm.transform,false);
                palm.localScale=new Vector3(1/parentScale.x,1/parentScale.y,1/parentScale.z);
                palm.SetPositionAndRotation(hand+wristFrame*Vector3.forward*.066f,wristFrame);
                var palmContact=palm.gameObject.AddComponent<CapsuleCollider>();
                palmContact.direction=2;palmContact.radius=.039f;palmContact.height=.136f;
                palmContact.contactOffset=.012f;palmContact.sharedMaterial=groundContact;
            }
            if(joints!=null)CopyNajinSkin(najin,joints,segments);
            using var ignoreTimer=new FieldTrace.Measurement("Fall.Physics");
            GetComponentsInChildren(true,contactShapes);
            for(int i=0;i<contactShapes.Count;i++)
            {
                var shape=contactShapes[i];
                if(!shape.enabled)continue;
                for(int j=i+1;j<contactShapes.Count;j++)
                    if(contactShapes[j].enabled && IgnoreInitialSelfContact(shape,contactShapes[j]))
                        Physics.IgnoreCollision(shape,contactShapes[j]);
                if(bike)foreach(var own in bike.GetComponentsInChildren<Collider>())Physics.IgnoreCollision(shape,own);
            }
            ClearInitialOverlap(rider.GetComponent<CharacterController>());
            var angular=Vector3.ClampMagnitude((bike?bike.Body.angularVelocity:Vector3.zero)+right*4.2f,9);
            foreach(var body in bodies)
            {
                body.linearVelocity=velocity+Vector3.Cross(angular,body.position-Hips.position);
                body.angularVelocity=angular;
                var impact=body.gameObject.AddComponent<ValleyRiderImpact>();impact.ragdoll=this;
            }
        }
        internal void ProjectileSpin(Vector3 point,Vector3 direction,Vector3 speed){
            var angular=ValleyHitMotion.Spin(Hips.position,point,direction,1);
            foreach(var rb in bodies){
                rb.angularVelocity=angular;
                rb.linearVelocity=speed+Vector3.Cross(angular,rb.position-Hips.position)*.58f;
            }
        }
        static bool IgnoreInitialSelfContact(Collider a,Collider b)
        {
            var first=a.attachedRigidbody;
            var second=b.attachedRigidbody;
            if(!first || !second || first==second)return true;
            var firstJoint=first.GetComponent<CharacterJoint>();
            var secondJoint=second.GetComponent<CharacterJoint>();
            if((firstJoint && firstJoint.connectedBody==second)||(secondJoint && secondJoint.connectedBody==first))
                return true;
            if(!a.bounds.Intersects(b.bounds))return false;
            return Physics.ComputePenetration(a,a.transform.position,a.transform.rotation,
                b,b.transform.position,b.transform.rotation,out _,out var depth) && depth>.005f;
        }

        void CopyNajinSkin(ValleyNajin najin,Transform[] bones,Rigidbody[] segments)
        {
            var sources=najin.FallSurfaces();
            if(sources.Length==0)return;
            using(new FieldTrace.Measurement("Fall.Surfaces"))FitSkinContacts(najin,sources,segments);
            using var copyTimer=new FieldTrace.Measurement("Fall.Copy");
            var physicalBones=new Transform[bones.Length];
            for(int i=0;i<bones.Length;i++)
            {
                var node=new GameObject(bones[i].name+" skin anchor").transform;
                node.SetParent(segments[SkinOwners[i]].transform,false);
                node.SetPositionAndRotation(bones[i].position,bones[i].rotation);
                var scale=node.parent.lossyScale;
                var src=bones[i].lossyScale;
                node.localScale=new Vector3(src.x/scale.x,src.y/scale.y,src.z/scale.z);
                physicalBones[i]=node;
            }
            fallSkinBones=physicalBones;
            for(int i=0;i<tailRest.Length;i++)tailRest[i]=physicalBones[11+i].localPosition;
            var model=new GameObject("Najin skinned fall").transform;
            model.SetParent(transform,false);
            model.localScale=Vector3.one*ValleyNajin.ChildScale;
            foreach(var source in sources)
            {
                var node=new GameObject(source.transform.parent.name);
                node.transform.SetParent(model,false);
                node.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
                var skin=node.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh=source.sharedMesh;
                skin.sharedMaterials=source.sharedMaterials;
                skin.bones=physicalBones;
                // The container is created at world zero. Its centre can be
                // hundreds of metres outside the shot. Anchor the culling volume
                // to the physical pelvis instead. Keep the authored bind poses.
                skin.rootBone=physicalBones[0];
                skin.localBounds=new Bounds(Vector3.zero,Vector3.one*5.2f);
                skin.updateWhenOffscreen=false;
                if(source.sharedMesh.GetBlendShapeIndex("Left sidelock clearance")>=0)
                {
                    fallSideHair=skin;
                    for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)
                        skin.SetBlendShapeWeight(i,source.GetBlendShapeWeight(i));
                }
                if(source.TryGetComponent<ZULY00.FaceStamps.NazinFaceStampController>(out var preparedFace))
                {
                    var face=node.AddComponent<ZULY00.FaceStamps.NazinFaceStampController>();
                    if(face.Bind(skin,preparedFace))face.SetExpression("panic");
                }
            }
            // Restore clothing morphs, tints and bone-mounted accessories on the physics rig.
            using var wardrobeTimer=new FieldTrace.Measurement("Fall.Clothes");
            IndexFit.Dress(model,physicalBones);
            fallArms=model.GetComponentInChildren<ValleyUniformArms>(true);
            if(fallArms)fallArms.Pose(physicalBones,true,false,true);
            foreach(var body in bodies)body.GetComponent<MeshRenderer>().enabled=false;
        }

        // Use the player's actual bind weights for collision. Re-baking the
        // full, colour/normal/UV-rich character on the frame of impact creates
        // a large transient mesh. We only need the extrema in each rigid space.
        // Parts rigidly fixed to the pelvis/chest/head share those exact axes.
        // Retain every vertex affected by clothing, hair or a second joint.
        internal sealed class SurfaceFit
        {
            readonly Mesh source;
            readonly Matrix4x4[] bind;
            readonly Transform[] joints;
            readonly Vector3[] points;
            readonly BoneWeight[] weights;
            readonly Bounds[] fixedBounds=new Bounds[3];
            readonly int[] fixedCount=new int[3];
            readonly Offset[][] poses;
            readonly struct Offset
            {
                internal readonly int index;
                internal readonly Vector3 delta;
                internal Offset(int i,Vector3 shift){index=i;delta=shift;}
            }

            internal static SurfaceFit Prepare(SkinnedMeshRenderer skin)
            {
                var mesh=skin.sharedMesh;
                if(!mesh||!mesh.isReadable||mesh.vertexCount<1024||skin.quality!=SkinQuality.Bone4)return null;
                for(int i=0;i<mesh.blendShapeCount;i++)
                    if(mesh.GetBlendShapeFrameCount(i)!=1||mesh.GetBlendShapeFrameWeight(i,0)!=100)return null;
                var nodes=skin.bones;
                if(nodes.Length!=SkinOwners.Length||mesh.bindposeCount!=nodes.Length)return null;
                return new SurfaceFit(mesh,nodes);
            }
            SurfaceFit(Mesh mesh,Transform[] nodes)
            {
                source=mesh;bind=mesh.bindposes;joints=nodes;
                var all=mesh.vertices;
                var initial=mesh.boneWeights;
                var keep=new int[all.Length];
                var delta=mesh.blendShapeCount==0?null:new Vector3[all.Length];
                poses=new Offset[mesh.blendShapeCount][];
                for(int j=0;j<poses.Length;j++)
                {
                    mesh.GetBlendShapeFrameVertices(j,0,delta,null,null);
                    var list=new List<Offset>();
                    for(int v=0;v<all.Length;v++)if(delta[v].sqrMagnitude>0)
                    {
                        keep[v]=1;
                        list.Add(new Offset(v,delta[v]));
                    }
                    poses[j]=list.ToArray();
                }
                int count=0;
                for(int v=0;v<all.Length;v++)
                {
                    int bone=initial[v].boneIndex0;
                    if(keep[v]==0&&(uint)bone<3&&initial[v].weight0==1&&initial[v].weight1==0)
                    {
                        if(fixedCount[bone]++==0)fixedBounds[bone]=new Bounds(all[v],Vector3.zero);
                        else fixedBounds[bone].Encapsulate(all[v]);
                        keep[v]=-1;
                    }
                    else keep[v]=count++;
                }
                if(split&&count>=Chunk*2&&workers.MaxDegreeOfParallelism>1){
                    chunks=new Extrema[(count+Chunk-1)/Chunk];
                    for(int k=0;k<chunks.Length;k++)chunks[k]=new Extrema();
                }
                points=new Vector3[count];weights=new BoneWeight[count];
                for(int v=0;v<all.Length;v++)if(keep[v]>=0){
                    int k=keep[v];
                    points[k]=all[v];weights[k]=initial[v];
                }
                for(int j=0;j<poses.Length;j++){
                    var pose=poses[j];
                    for(int k=0;k<pose.Length;k++)pose[k]=new Offset(keep[pose[k].index],pose[k].delta);
                }
            }
            internal int ActivePoints=>points.Length;
            // Only plain bind data and copied matrices enter the worker pool.
            // Transforms, blend weights, BakeMesh and all rigid bodies stay on
            // the main thread. No point or influence is dropped.
            const int Chunk=12000;
            static readonly bool split=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--batch-fit")>=0;
            static readonly System.Threading.Tasks.ParallelOptions workers=new(){
                MaxDegreeOfParallelism=System.Math.Max(1,System.Math.Min(5,System.Environment.ProcessorCount-2))
            };
            sealed class Extrema {
                internal readonly Vector3[] min=new Vector3[32],max=new Vector3[32];
                internal readonly int[] n=new int[32];
                internal void Clear(){
                    for(int i=0;i<n.Length;i++){
                        n[i]=0;min[i]=Vector3.positiveInfinity;max[i]=Vector3.negativeInfinity;
                    }
                }
            }
            Extrema[] chunks;
            void MeasureRange(int begin,int end,Vector3[] input,Matrix4x4[] matrices,Matrix4x4[] toBody,
                Vector3[] low,Vector3[] high,int[] counts){
                for(int k=begin;k<end;k++)
                {
                    var w=weights[k];
                    if(w.weight0<=0)continue;
                    int bone=w.boneIndex0,owner=SkinOwners[bone];
                    var p=input[k];
                    var world=matrices[bone].MultiplyPoint3x4(p);
                    if(w.weight1>0){
                        world=world*w.weight0+matrices[w.boneIndex1].MultiplyPoint3x4(p)*w.weight1;
                        if(w.weight2>0)world+=matrices[w.boneIndex2].MultiplyPoint3x4(p)*w.weight2;
                        if(w.weight3>0)world+=matrices[w.boneIndex3].MultiplyPoint3x4(p)*w.weight3;
                    }
                    var q=toBody[owner].MultiplyPoint3x4(world);
                    low[owner]=Vector3.Min(low[owner],q);
                    high[owner]=Vector3.Max(high[owner],q);
                    counts[owner]++;
                }
            }
            void MeasureSkin(Vector3[] input,Matrix4x4[] matrices,Matrix4x4[] toBody,
                Vector3[] low,Vector3[] high,int[] counts)
            {
                if(chunks==null){
                    MeasureRange(0,weights.Length,input,matrices,toBody,low,high,counts);
                    return;
                }
                System.Threading.Tasks.Parallel.For(0,chunks.Length,workers,index=>{
                    var c=chunks[index];c.Clear();
                    MeasureRange(index*Chunk,System.Math.Min((index+1)*Chunk,weights.Length),
                        input,matrices,toBody,c.min,c.max,c.n);
                });
                foreach(var c in chunks)
                    for(int j=0;j<counts.Length;j++){
                        if(c.n[j]==0)continue;
                        low[j]=Vector3.Min(low[j],c.min[j]);
                        high[j]=Vector3.Max(high[j],c.max[j]);
                        counts[j]+=c.n[j];
                    }
            }
            internal bool Accumulate(SkinnedMeshRenderer skin,Matrix4x4[] toBody,Matrix4x4[] matrices,
                Vector3[] scratch,Vector3[] low,Vector3[] high,int[] counts)
            {
                if(source!=skin.sharedMesh||source.blendShapeCount!=poses.Length)return false;
                for(int i=0;i<joints.Length;i++)matrices[i]=joints[i].localToWorldMatrix*bind[i];
                // Bind matrices are translations. Reject a new rig with skew,
                // different axes or mirrored scale instead of overestimating it.
                for(int i=0;i<3;i++)if(fixedCount[i]>0){
                    var m=toBody[i]*matrices[i];
                    if(m.m00<0||m.m11<0||m.m22<0||Mathf.Abs(m.m01)+Mathf.Abs(m.m02)+Mathf.Abs(m.m10)
                        +Mathf.Abs(m.m12)+Mathf.Abs(m.m20)+Mathf.Abs(m.m21)>.00001f)return false;
                }
                for(int i=0;i<3;i++)if(fixedCount[i]>0){
                    var m=toBody[i]*matrices[i];
                    low[i]=Vector3.Min(low[i],m.MultiplyPoint3x4(fixedBounds[i].min));
                    high[i]=Vector3.Max(high[i],m.MultiplyPoint3x4(fixedBounds[i].max));
                    counts[i]+=fixedCount[i];
                }
                var input=points;
                for(int i=0;i<poses.Length;i++){
                    float amount=skin.GetBlendShapeWeight(i)*.01f;
                    if(amount==0)continue;
                    if(input==points){System.Array.Copy(points,scratch,points.Length);input=scratch;}
                    foreach(var d in poses[i])input[d.index]+=amount*d.delta;
                }
                MeasureSkin(input,matrices,toBody,low,high,counts);
                return true;
            }
        }

        void FitSkinContacts(ValleyNajin najin,SkinnedMeshRenderer[] sources,Rigidbody[] segments)
        {
            bool compare=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--fit-volume-diff")>=0;
            var toBody=new Matrix4x4[segments.Length];
            var matrices=new Matrix4x4[segments.Length];
            for(int i=0;i<segments.Length;i++)
                if(segments[i])toBody[i]=Matrix4x4.TRS(segments[i].position,segments[i].rotation,Vector3.one).inverse;
            var extents=new Bounds[segments.Length];
            var counts=new int[segments.Length];
            var low=new Vector3[segments.Length];
            var high=new Vector3[segments.Length];
            var vertices=new List<Vector3>();
            Mesh baked=null;
            int bakedPoints=0,posed=0,all=0;
            void Measure(bool reference,bool compensate=true)
            {
                for(int i=0;i<segments.Length;i++){
                    counts[i]=0;
                    low[i]=Vector3.positiveInfinity;
                    high[i]=Vector3.negativeInfinity;
                }
                foreach(var skin in sources)
                {
                    if(!reference){
                        all+=skin.sharedMesh.vertexCount;
                        if(najin.fallFits.TryGetValue(skin,out var fit)&&fit.Accumulate(skin,toBody,matrices,
                            najin.fallPoints,low,high,counts)){
                            posed+=fit.ActivePoints;
                            continue;
                        }
                        bakedPoints+=skin.sharedMesh.vertexCount;
                    }
                    if(!baked)baked=new Mesh();
                    // Request unscaled local vertices; the following matrix includes
                    // the actor's parent scale. The old path is retained for A/B tests.
                    skin.BakeMesh(baked,compensate);
                    var world=skin.transform.localToWorldMatrix;
                    for(int i=0;i<segments.Length;i++)matrices[i]=toBody[i]*world;
                    baked.GetVertices(vertices);
                    var weights=skin.sharedMesh.GetAllBoneWeights();
                    var perVertex=skin.sharedMesh.GetBonesPerVertex();
                    int first=0;
                    for(int i=0;i<vertices.Count&&i<perVertex.Length;i++)
                    {
                        int n=perVertex[i];
                        if(n==0)continue;
                        int index=weights[first].boneIndex;
                        first+=n;
                        if((uint)index>=SkinOwners.Length)continue;
                        int owner=SkinOwners[index];
                        var q=matrices[owner].MultiplyPoint3x4(vertices[i]);
                        low[owner]=Vector3.Min(low[owner],q);
                        high[owner]=Vector3.Max(high[owner],q);
                        counts[owner]++;
                    }
                }
            }
            double began=Time.realtimeSinceStartupAsDouble;
            using(new FieldTrace.Measurement("Fall.Fit"))Measure(false);
            if(FieldTrace.Timing||compare)FieldTrace.Record($"FALL-EXTENTS frame={Time.frameCount} vertices={all} baked={bakedPoints} posed={posed} ms={(Time.realtimeSinceStartupAsDouble-began)*1000:F3}");
            for(int i=0;i<segments.Length;i++)
                if(counts[i]>0)extents[i].SetMinMax(low[i],high[i]);
            if(compare){
                var original=(int[])counts.Clone();
                float Difference(bool compensate,out int worst,out int mismatch)
                {
                    Measure(true,compensate);
                    float largest=0;
                    worst=-1;mismatch=0;
                    for(int i=0;i<segments.Length;i++){
                        if(!segments[i]||counts[i]==0&&original[i]==0)continue;
                        if(counts[i]!=original[i])mismatch++;
                        float diff=Mathf.Max((low[i]-extents[i].min).magnitude,(high[i]-extents[i].max).magnitude);
                        if(!float.IsFinite(diff))diff=float.PositiveInfinity;
                        if(diff>largest){largest=diff;worst=i;}
                    }
                    return largest;
                }
                float legacy=Difference(false,out int oldWorst,out int oldMismatch);
                float max=Difference(true,out int worst,out int mismatch);
                var node=sources[0].transform;
                Debug.Log($"FIT-SPACE local={node.localScale:F4} parent={(node.parent?node.parent.lossyScale:Vector3.one):F4} world={node.lossyScale:F4} falseWorst={oldWorst} falseCountMismatch={oldMismatch} falseMm={legacy*1000:F4} trueMm={max*1000:F4}");
                Debug.Log($"FIT-SKIN vertices={all} baked={bakedPoints} posed={posed} worst={worst} errorMm={max*1000:F4} countMismatch={mismatch}");
                if(max>.001f||mismatch!=0)Debug.LogError("Fitted collision surface differs from reference by more than 1 mm or vertex counts differ.");
                counts=original;
            }
            if(baked)Destroy(baked);
            for(int i=0;i<segments.Length;i++)
            {
                var body=segments[i];
                if(!body || counts[i]<4)continue;
                var bounds=extents[i];
                var existing=body.GetComponent<CapsuleCollider>();
                var shape=new GameObject("Skin contact").transform;
                shape.SetParent(body.transform,false);
                var scale=body.transform.lossyScale;
                shape.localScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);
                shape.position=body.position+body.rotation*bounds.center;
                Collider contact;
                if(i is 0 or 1 or 19 or 20)
                {
                    var box=shape.gameObject.AddComponent<BoxCollider>();
                    box.size=Vector3.Max(bounds.size+Vector3.one*.016f,new Vector3(.065f,.05f,.08f));
                    contact=box;
                }
                else
                {
                    var capsule=shape.gameObject.AddComponent<CapsuleCollider>();
                    capsule.radius=Mathf.Max(.033f,Mathf.Max(bounds.extents.x,bounds.extents.z)+.012f);
                    capsule.height=Mathf.Max(bounds.size.y+.060f,2*capsule.radius);
                    contact=capsule;
                }
                contact.sharedMaterial=groundContact;
                contact.contactOffset=.012f;
                existing.enabled=false;
                Destroy(existing);
                body.ResetCenterOfMass();
                body.ResetInertiaTensor();
            }
        }

        void ClearInitialOverlap(Collider controller)
        {
            Physics.SyncTransforms();
            using var resolveTimer=new FieldTrace.Measurement("Fall.Resolve");
            var nearby=new Collider[48];
            for(int pass=0;pass<4;pass++)
            {
                Vector3 lift=Vector3.zero;
                foreach(var shape in contactShapes)
                {
                    if(!shape.enabled)continue;
                    var bounds=shape.bounds;
                    int count=Physics.OverlapBoxNonAlloc(bounds.center,bounds.extents,nearby,Quaternion.identity,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<count;i++)
                    {
                        var other=nearby[i];
                        if(other==controller || other.transform.IsChildOf(transform) || other.attachedRigidbody
                            || !Physics.ComputePenetration(shape,shape.transform.position,shape.transform.rotation,
                                other,other.transform.position,other.transform.rotation,out var direction,out var distance))continue;
                        if(distance>lift.magnitude)lift=direction*(distance+.004f);
                    }
                }
                if(lift.sqrMagnitude<.000001f)break;
                foreach(var body in bodies)body.position+=Vector3.ClampMagnitude(lift,.045f);
                Physics.SyncTransforms();
            }
        }

        Rigidbody Bone(ValleyBicycle bike,string label,string mesh,Vector3 at,Quaternion turn,Vector3 scale,float mass,float radius,float height)
        {
            var node=new GameObject(label);node.transform.SetParent(transform);
            node.transform.SetPositionAndRotation(at,turn);node.transform.localScale=scale;
            node.AddComponent<MeshRenderer>();
            if(bike)
            {
                node.AddComponent<MeshFilter>().sharedMesh=bike.MeshOf(mesh);
                node.GetComponent<MeshRenderer>().sharedMaterial=bike.MaterialOf(mesh);
            }
            var col=node.AddComponent<CapsuleCollider>();col.radius=radius/Mathf.Max(.1f,scale.x);col.height=height/Mathf.Max(.1f,scale.y);col.direction=1;
            if(!groundContact)groundContact=new PhysicsMaterial("Ragdoll ground contact")
            {
                staticFriction=.49f,dynamicFriction=.42f,bounciness=.10f,
                frictionCombine=PhysicsMaterialCombine.Average,bounceCombine=PhysicsMaterialCombine.Average
            };
            col.sharedMaterial=groundContact;
            var body=node.AddComponent<Rigidbody>();body.mass=mass;body.linearDamping=.045f;body.angularDamping=.48f;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.interpolation=RigidbodyInterpolation.Interpolate;
            body.maxAngularVelocity=12;body.solverIterations=20;body.solverVelocityIterations=10;bodies.Add(body);return body;
        }
        Rigidbody Limb(ValleyBicycle bike,string label,string mesh,Vector3 a,Vector3 b,float length,float mass,float radius,bool skinned)
        {
            // Scaling a rotated child under a short upper/lower arm shears its
            // fingers. Only the rigid fallback mesh needs the authoring length.
            var span=(b-a).magnitude;
            return Bone(skinned?null:bike,label,mesh,(a+b)*.5f,Quaternion.FromToRotation(Vector3.up,b-a),
                skinned?Vector3.one:new Vector3(1,span/length,1),mass,radius,span);
        }
        static void JoinBending(Rigidbody child,Rigidbody parent,Vector3 at,Vector3 proximal,
            Vector3 distal,Vector3 fallback,float twist,float bend)
        {
            var bendAxis=Vector3.Cross(proximal.normalized,distal.normalized);
            if(bendAxis.sqrMagnitude<.01f)bendAxis=fallback;
            Join(child,parent,at,twist,bend,distal,bendAxis,10);
        }

        static void Join(Rigidbody child,Rigidbody parent,Vector3 at,float twist,float swing,
            Vector3? twistAxis=null,Vector3? bendAxis=null,float? sideSwing=null)
        {
            var joint=child.gameObject.AddComponent<CharacterJoint>();joint.connectedBody=parent;joint.anchor=child.transform.InverseTransformPoint(at);
            joint.autoConfigureConnectedAnchor=false;joint.connectedAnchor=parent.transform.InverseTransformPoint(at);
            joint.axis=twistAxis.HasValue&&twistAxis.Value.sqrMagnitude>.0001f
                ?child.transform.InverseTransformDirection(twistAxis.Value.normalized):Vector3.right;
            var swingAxis=bendAxis.HasValue?child.transform.InverseTransformDirection(bendAxis.Value):Vector3.forward;
            joint.swingAxis=Vector3.ProjectOnPlane(swingAxis,joint.axis).normalized;
            if(joint.swingAxis.sqrMagnitude<.01f)
                joint.swingAxis=Vector3.ProjectOnPlane(Mathf.Abs(joint.axis.x)<.8f?Vector3.right:Vector3.up,joint.axis).normalized;
            joint.enableProjection=true;joint.projectionDistance=.035f;joint.projectionAngle=12;
            joint.lowTwistLimit=new SoftJointLimit{limit=-twist};joint.highTwistLimit=new SoftJointLimit{limit=twist};
            joint.swing1Limit=new SoftJointLimit{limit=swing};joint.swing2Limit=new SoftJointLimit{limit=sideSwing??swing*.7f};
        }
        float stillTime;
        bool rolling;
        internal bool Landed {get;private set;}
        internal void Breakfall(Vector3 travel){
            rolling=true;
            var spin=Vector3.Cross(Vector3.up,travel.normalized)*6.8f;
            foreach(var segment in bodies){
                segment.angularVelocity=spin;
                segment.linearVelocity+=Vector3.Cross(spin*.42f,segment.position-Hips.position);
            }
        }
        internal bool CanRecover => rolling
            ? Age>=.56f&&Landed&&Mathf.Abs(Hips.linearVelocity.y)<1.8f||Age>=1.45f&&Landed||Age>=2.1f
            : Age>=1.35f && Landed && (stillTime>=.28f || Age>=3.5f&&Mathf.Abs(Hips.linearVelocity.y)<2) || Age>=12;
        void FixedUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("Ragdoll.FixedUpdate");
            Age+=Time.fixedDeltaTime;
            if(!Hips || !Head)return;
            bool settled=Hips.linearVelocity.sqrMagnitude<.60f && Head.linearVelocity.sqrMagnitude<.60f
                && Hips.angularVelocity.sqrMagnitude<1.5f && Head.angularVelocity.sqrMagnitude<1.5f;
            stillTime=settled?stillTime+Time.fixedDeltaTime:0;
        }
        internal void Impact(Collision collision)
        {
            using var elapsedContact=new FieldTrace.Measurement("ValleyRiderRagdoll.contact");
            if(collision.contactCount>0&&collision.GetContact(0).normal.y>.42f)Landed=true;
            var speed=collision.relativeVelocity.magnitude;
            if(rolling)speed*=.4f;
            LargestImpact=Mathf.Max(LargestImpact,speed);
            if(Time.time<impactAt||speed<2.8f)return;impactAt=Time.time+.27f;
            owner.FireDamage(Mathf.Clamp(Mathf.RoundToInt((speed-2.4f)*1.8f),1,18));
            if(collision.contactCount>0)owner.sound.WorldCue("floor-land",collision.GetContact(0).point,Mathf.Clamp01(speed/9));
        }
    }
    public sealed class ValleyRiderImpact:MonoBehaviour
    {
        public ValleyRiderRagdoll ragdoll;
        void OnCollisionEnter(Collision collision)=>ragdoll.Impact(collision);
    }
    public sealed class ValleyBicycleRiderHit:MonoBehaviour
    {
        public ValleyBicycle bicycle;
        public void Hit(float energy,Vector3 direction)
        {
            if(!bicycle.Rider)return;
            bicycle.Rider.FireDamage(Mathf.Clamp(Mathf.RoundToInt(energy*14),2,35));
            if(energy>.37f)bicycle.Eject(Mathf.Max(3,Mathf.Abs(bicycle.Speed)+energy*3),"projectile");
        }
    }
}
