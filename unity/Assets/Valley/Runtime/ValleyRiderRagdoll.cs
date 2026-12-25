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

        void LateUpdate()
        {
            if(fallSkinBones==null||!owner)return;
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
            owner=rider;
            var najin=rider.GetComponent<ValleyNajin>();
            var joints=najin?najin.Joints:null;
            var segments=new Rigidbody[32];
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
                var thigh=Limb(bike,"Thigh "+side,"rider_thigh",hip,knee,.42f,8,.064f);
                var shin=Limb(bike,"Shin "+side,"rider_shin",knee,foot,.43f,5,.046f);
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
                var upper=Limb(bike,"Upper arm "+side,"rider_upper_arm",shoulder,elbow,.325f,3,.043f);
                var forearm=Limb(bike,"Forearm "+side,"rider_forearm",elbow,hand,.296f,2,.033f);
                Join(upper,torso,shoulder,75,60);JoinBending(forearm,upper,elbow,elbow-shoulder,hand-elbow,right,9,67);
                segments[arm]=upper;segments[arm+1]=forearm;
                var fingers=Instantiate(source,forearm.transform);fingers.name="Articulated fall hand";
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
                var palm=new GameObject("Hand contact").transform;
                palm.SetParent(forearm.transform,false);
                palm.localScale=new Vector3(1/parentScale.x,1/parentScale.y,1/parentScale.z);
                palm.SetPositionAndRotation(hand+wristFrame*Vector3.forward*.066f,wristFrame);
                var palmContact=palm.gameObject.AddComponent<CapsuleCollider>();
                palmContact.direction=2;palmContact.radius=.039f;palmContact.height=.136f;
                palmContact.contactOffset=.012f;palmContact.sharedMaterial=groundContact;
            }
            if(joints!=null)CopyNajinSkin(najin,joints,segments);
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
            FitSkinContacts(sources,segments);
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
                skin.rootBone=model;
                skin.localBounds=new Bounds(Vector3.zero,Vector3.one*12);
                skin.updateWhenOffscreen=true;
                if(source.sharedMesh.GetBlendShapeIndex("Left sidelock clearance")>=0)
                {
                    fallSideHair=skin;
                    for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)
                        skin.SetBlendShapeWeight(i,source.GetBlendShapeWeight(i));
                }
                if(source.GetComponent<ZULY00.FaceStamps.NazinFaceStampController>())
                {
                    var face=node.AddComponent<ZULY00.FaceStamps.NazinFaceStampController>();
                    if(face.Bind(skin))face.SetExpression("panic");
                }
            }
            // Restore clothing morphs, tints and bone-mounted accessories on the physics rig.
            IndexFit.Dress(model,physicalBones);
            fallArms=model.GetComponentInChildren<ValleyUniformArms>(true);
            if(fallArms)fallArms.Pose(physicalBones,true,false,true);
            foreach(var body in bodies)body.GetComponent<MeshRenderer>().enabled=false;
        }

        void FitSkinContacts(SkinnedMeshRenderer[] sources,Rigidbody[] segments)
        {
            var extents=new Bounds[segments.Length];
            var counts=new int[segments.Length];
            // Convert baked vertices to each rigid segment without crossing the
            // native Transform boundary for every vertex of the outfit.
            var toBody=new Matrix4x4[segments.Length];
            var toLocal=new Matrix4x4[segments.Length];
            for(int i=0;i<segments.Length;i++)
                if(segments[i])toBody[i]=Matrix4x4.TRS(segments[i].position,segments[i].rotation,Vector3.one).inverse;
            var baked=new Mesh();
            var vertices=new List<Vector3>();
            foreach(var skin in sources)
            {
                skin.BakeMesh(baked);
                var world=skin.transform.localToWorldMatrix;
                for(int i=0;i<segments.Length;i++)toLocal[i]=toBody[i]*world;
                baked.GetVertices(vertices);
                var weights=skin.sharedMesh.boneWeights;
                for(int i=0;i<vertices.Count;i++)
                {
                    var w=weights[i];
                    int owner=SkinOwners[w.boneIndex0];
                    var point=toLocal[owner].MultiplyPoint3x4(vertices[i]);
                    if(counts[owner]++==0)extents[owner]=new Bounds(point,Vector3.zero);
                    else extents[owner].Encapsulate(point);
                }
            }
            Destroy(baked);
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
        Rigidbody Limb(ValleyBicycle bike,string label,string mesh,Vector3 a,Vector3 b,float length,float mass,float radius)
            =>Bone(bike,label,mesh,(a+b)*.5f,Quaternion.FromToRotation(Vector3.up,b-a),new(1,(a-b).magnitude/length,1),mass,radius,(a-b).magnitude);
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
            Age+=Time.fixedDeltaTime;
            if(!Hips || !Head)return;
            bool settled=Hips.linearVelocity.sqrMagnitude<.60f && Head.linearVelocity.sqrMagnitude<.60f
                && Hips.angularVelocity.sqrMagnitude<1.5f && Head.angularVelocity.sqrMagnitude<1.5f;
            stillTime=settled?stillTime+Time.fixedDeltaTime:0;
        }
        internal void Impact(Collision collision)
        {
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
