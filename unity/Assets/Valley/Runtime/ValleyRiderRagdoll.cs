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
            var turn=Quaternion.LookRotation(bike.Forward,Vector3.up);
            Hips=Bone(bike,"Hips","rider_torso",bike.At(new(0,.89f,-.255f)),turn,new(.9f,.31f,.55f),17,.16f,.20f);
            var torso=Bone(bike,"Torso","rider_torso",bike.At(new(0,1.13f,-.18f)),turn,new(1,1,.65f),25,.16f,.43f);
            Join(torso,Hips,bike.At(new(0,.95f,-.22f)),24,22);
            Head=Bone(bike,"Head","rider_head",bike.At(new(0,1.46f,-.15f)),turn,Vector3.one,5,.087f,.19f);
            // The camera is inside the physical head; keep its mesh out of that camera.
            Head.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            Join(Head,torso,bike.At(new(0,1.35f,-.15f)),35,28);
            foreach(var side in new[]{-1,1})
            {
                var hip=bike.At(new Vector3(side*.11f,.88f,-.255f));
                var foot=side>0?bike.visualRider.LeftFoot:bike.visualRider.RightFoot;
                var knee=ValleyBicycleRider.Knee(hip,foot,bike.Forward+bike.Right*(-side*.35f),.42f,.43f);
                var thigh=Limb(bike,"Thigh "+side,"rider_thigh",hip,knee,.42f,8,.064f);
                var shin=Limb(bike,"Shin "+side,"rider_shin",knee,foot,.43f,5,.046f);
                var boot=Bone(bike,"Boot "+side,"rider_boot",foot,turn,Vector3.one,1.4f,.05f,.20f);
                Join(thigh,Hips,hip,65,50);Join(shin,thigh,knee,7,72);Join(boot,shin,foot,22,25);
                var shoulder=bike.At(new(side*.20f,1.26f,-.17f));
                var hand=bike.Steered(new(side*.239f,1.015f,.278f));
                var elbow=ValleyBicycleRider.Knee(shoulder,hand,-bike.transform.up+bike.Right*(-side*.5f),.325f,.296f);
                var upper=Limb(bike,"Upper arm "+side,"rider_upper_arm",shoulder,elbow,.325f,3,.043f);
                var forearm=Limb(bike,"Forearm "+side,"rider_forearm",elbow,hand,.296f,2,.033f);
                Join(upper,torso,shoulder,75,60);Join(forearm,upper,elbow,8,73);
                var source=(side>0?rider.hands.left:rider.hands.right).model;
                var fingers=Instantiate(source,forearm.transform);fingers.name="Original articulated male hand";
                fingers.SetPositionAndRotation(source.position,source.rotation);
                fingers.localScale=source.lossyScale;
            }
            foreach(var body in bodies)
            {
                body.linearVelocity=velocity+Random.insideUnitSphere*.25f;
                body.angularVelocity=bike.Right*Random.Range(3f,6f)+Random.insideUnitSphere*.8f;
                foreach(var other in bodies)if(body!=other)Physics.IgnoreCollision(body.GetComponent<Collider>(),other.GetComponent<Collider>());
                foreach(var own in bike.GetComponentsInChildren<Collider>())Physics.IgnoreCollision(body.GetComponent<Collider>(),own);
                var impact=body.gameObject.AddComponent<ValleyRiderImpact>();impact.ragdoll=this;
            }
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
