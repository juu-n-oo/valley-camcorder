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
        ValleyPlayer owner;
        float impactAt;
        public void Begin(ValleyPlayer rider,ValleyBicycle bike,Vector3 velocity)
        {
            owner=rider;
            var najin=rider.GetComponent<ValleyNajin>();
            var joints=najin?najin.Joints:null;
            var segments=new Rigidbody[32];
            Vector3 At(int index,Vector3 fallback)=>joints!=null?joints[index].position:fallback;
            Quaternion Turn(int index,Quaternion fallback)=>joints!=null?joints[index].rotation:fallback;
            var turn=Quaternion.LookRotation(bike.Forward,Vector3.up);
            Hips=Bone(bike,"Hips","rider_torso",At(0,bike.At(new(0,.89f,-.255f))),Turn(0,turn),new(.9f,.31f,.55f),17,.16f,.20f);
            var torso=Bone(bike,"Torso","rider_torso",At(1,bike.At(new(0,1.13f,-.18f))),Turn(1,turn),new(1,1,.65f),25,.16f,.43f);
            Join(torso,Hips,Hips.position,24,22);
            Head=Bone(bike,"Head","rider_head",At(2,bike.At(new(0,1.46f,-.15f))),Turn(2,turn),Vector3.one,5,.087f,.19f);
            // The camera is inside the physical head; keep its mesh out of that camera.
            Head.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            Join(Head,torso,At(16,bike.At(new(0,1.35f,-.15f))),35,28);
            segments[0]=Hips;segments[1]=torso;segments[2]=Head;
            foreach(var side in new[]{-1,1})
            {
                bool left=side>0;
                int leg=left?7:9,arm=left?3:5,shoe=left?19:20;
                var hip=At(leg,bike.At(new Vector3(side*.11f,.88f,-.255f)));
                var foot=At(shoe,left?bike.visualRider.LeftFoot:bike.visualRider.RightFoot);
                var knee=At(leg+1,ValleyBicycleRider.Knee(hip,foot,bike.Forward+bike.Right*(-side*.35f),.42f,.43f));
                var thigh=Limb(bike,"Thigh "+side,"rider_thigh",hip,knee,.42f,8,.064f);
                var shin=Limb(bike,"Shin "+side,"rider_shin",knee,foot,.43f,5,.046f);
                var boot=Bone(bike,"Boot "+side,"rider_boot",foot,turn,Vector3.one,1.4f,.05f,.20f);
                segments[leg]=thigh;segments[leg+1]=shin;segments[shoe]=boot;
                Join(thigh,Hips,hip,65,50);Join(shin,thigh,knee,7,72);Join(boot,shin,foot,22,25);
                var shoulder=At(arm,bike.At(new(side*.20f,1.26f,-.17f)));
                var source=(left?rider.hands.left:rider.hands.right).model;
                var elbowPoint=At(arm+1,shoulder);
                var hand=joints!=null?2*joints[left?23:24].position-elbowPoint:
                    bike.Steered(new(side*.239f,1.015f,.278f));
                var elbow=At(arm+1,ValleyBicycleRider.Knee(shoulder,hand,-bike.transform.up+bike.Right*(-side*.5f),.325f,.296f));
                var upper=Limb(bike,"Upper arm "+side,"rider_upper_arm",shoulder,elbow,.325f,3,.043f);
                var forearm=Limb(bike,"Forearm "+side,"rider_forearm",elbow,hand,.296f,2,.033f);
                Join(upper,torso,shoulder,75,60);Join(forearm,upper,elbow,8,73);
                segments[arm]=upper;segments[arm+1]=forearm;
                var fingers=Instantiate(source,forearm.transform);fingers.name="Articulated fall hand";
                var wristRotation=source.rotation;
                if(joints!=null && (hand-elbow).sqrMagnitude>.0001f)
                    wristRotation=Quaternion.LookRotation(hand-elbow,torso.transform.up);
                fingers.SetPositionAndRotation(joints!=null?hand:source.position,wristRotation);
                fingers.localScale=source.lossyScale;
            }
            if(joints!=null)CopyNajinSkin(najin,joints,segments);
            var angular=Vector3.ClampMagnitude(bike.Body.angularVelocity+bike.Right*3.2f,8);
            foreach(var body in bodies)
            {
                body.linearVelocity=velocity+Vector3.Cross(angular,body.position-Hips.position);
                body.angularVelocity=angular;
                foreach(var other in bodies)if(body!=other)Physics.IgnoreCollision(body.GetComponent<Collider>(),other.GetComponent<Collider>());
                foreach(var own in bike.GetComponentsInChildren<Collider>())Physics.IgnoreCollision(body.GetComponent<Collider>(),own);
                var impact=body.gameObject.AddComponent<ValleyRiderImpact>();impact.ragdoll=this;
            }
        }
        void CopyNajinSkin(ValleyNajin najin,Transform[] bones,Rigidbody[] segments)
        {
            var sources=najin.FallSurfaces();
            if(sources.Length==0)return;
            int[] owners={0,1,2,3,4,5,6,7,8,9,10,2,2,2,2,1,1,1,1,19,20,19,20,4,6,8,10,4,6,8,10,0};
            var physicalBones=new Transform[bones.Length];
            for(int i=0;i<bones.Length;i++)
            {
                var node=new GameObject(bones[i].name+" skin anchor").transform;
                node.SetParent(segments[owners[i]].transform,false);
                node.SetPositionAndRotation(bones[i].position,bones[i].rotation);
                var scale=node.parent.lossyScale;
                node.localScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);
                physicalBones[i]=node;
            }
            var model=new GameObject("Najin skinned fall").transform;
            model.SetParent(transform,false);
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
            }
            foreach(var body in bodies)body.GetComponent<MeshRenderer>().enabled=false;
        }

        Rigidbody Bone(ValleyBicycle bike,string label,string mesh,Vector3 at,Quaternion turn,Vector3 scale,float mass,float radius,float height)
        {
            var node=new GameObject(label);node.transform.SetParent(transform);
            node.transform.SetPositionAndRotation(at,turn);node.transform.localScale=scale;
            node.AddComponent<MeshFilter>().sharedMesh=bike.MeshOf(mesh);
            node.AddComponent<MeshRenderer>().sharedMaterial=bike.MaterialOf(mesh);
            var col=node.AddComponent<CapsuleCollider>();col.radius=radius/Mathf.Max(.1f,scale.x);col.height=height/Mathf.Max(.1f,scale.y);col.direction=1;
            var body=node.AddComponent<Rigidbody>();body.mass=mass;body.linearDamping=.13f;body.angularDamping=1.1f;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.interpolation=RigidbodyInterpolation.Interpolate;
            body.maxAngularVelocity=12;body.solverIterations=12;body.solverVelocityIterations=6;bodies.Add(body);return body;
        }
        Rigidbody Limb(ValleyBicycle bike,string label,string mesh,Vector3 a,Vector3 b,float length,float mass,float radius)
            =>Bone(bike,label,mesh,(a+b)*.5f,Quaternion.FromToRotation(Vector3.up,b-a),new(1,(a-b).magnitude/length,1),mass,radius,(a-b).magnitude);
        static void Join(Rigidbody child,Rigidbody parent,Vector3 at,float twist,float swing)
        {
            var joint=child.gameObject.AddComponent<CharacterJoint>();joint.connectedBody=parent;joint.anchor=child.transform.InverseTransformPoint(at);
            joint.autoConfigureConnectedAnchor=false;joint.connectedAnchor=parent.transform.InverseTransformPoint(at);
            joint.axis=Vector3.right;joint.swingAxis=Vector3.forward;joint.enableProjection=true;joint.projectionDistance=.035f;joint.projectionAngle=12;
            joint.lowTwistLimit=new SoftJointLimit{limit=-twist};joint.highTwistLimit=new SoftJointLimit{limit=twist};
            joint.swing1Limit=new SoftJointLimit{limit=swing};joint.swing2Limit=new SoftJointLimit{limit=swing*.7f};
        }
        void Update(){Age+=Time.deltaTime;}
        internal void Impact(Collision collision)
        {
            var speed=collision.relativeVelocity.magnitude;LargestImpact=Mathf.Max(LargestImpact,speed);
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
