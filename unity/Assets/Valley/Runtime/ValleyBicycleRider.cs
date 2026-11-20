using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleyBicycleRider : MonoBehaviour
    {
        ValleyBicycle bike;
        Collider hitTarget;
        internal Collider HitTarget=>hitTarget;
        readonly Dictionary<string,Transform> limbs=new();
        public Vector3 LeftFoot {get;private set;}
        public Vector3 RightFoot {get;private set;}
        public Vector3 HipCenter {get;private set;}
        public string Mode {get;private set;}="rest";
        public ValleyCycleReference.Pose PoseData {get;private set;}
        public void Bind(ValleyBicycle owner)
        {
            bike=owner;
            foreach(var side in new[]{"left","right"})foreach(var segment in new[]{"thigh","shin","boot"})limbs[side+"_"+segment]=Make(side+" "+segment,segment);
            limbs["torso"]=Make("Seated operator torso","torso");
            var target=new GameObject("Seated rider projectile target");target.transform.SetParent(bike.transform,false);target.transform.localPosition=new Vector3(0,1.13f,.20f);target.layer=27;
            var capsule=target.AddComponent<CapsuleCollider>();capsule.radius=.175f;capsule.height=.76f;
            target.AddComponent<ValleyBicycleRiderHit>().bicycle=bike;hitTarget=capsule;
            Hide();
        }
        Transform Make(string name,string shape)
        {
            var n=new GameObject(name).transform;n.SetParent(bike.transform,false);
            n.gameObject.AddComponent<MeshFilter>().sharedMesh=bike.MeshOf("rider_"+shape);
            n.gameObject.AddComponent<MeshRenderer>().sharedMaterial=bike.MaterialOf("rider_"+shape);
            return n;
        }
        public void UseYunmiBody(){foreach(var limb in limbs.Values)limb.GetComponent<MeshRenderer>().enabled=false;}
        public void Hide(){if(hitTarget)hitTarget.enabled=false;foreach(var limb in limbs.Values)limb.gameObject.SetActive(false);}
        Vector3 Pedal(int side)
        {
            var a=bike.CrankAngle*Mathf.Deg2Rad;
            return new Vector3(side*.114f,.288f-side*.125f*Mathf.Cos(a),-.105f-side*.125f*Mathf.Sin(a));
        }
        public void Pose(float dt)
        {
            if(!bike.Rider){Hide();return;}
            hitTarget.enabled=true;foreach(var limb in limbs.Values)limb.gameObject.SetActive(true);
            var p=PoseData=ValleyCycleReference.Evaluate(bike);Mode=p.Mode;
            LeftFoot=bike.At(p.Left);RightFoot=bike.At(p.Right);HipCenter=bike.At(p.Hip);
            bike.bodyReference.localPosition=new Vector3(p.Hip.x,p.Hip.y+.58f*Mathf.Cos(p.Lean),-p.Hip.z-.58f*Mathf.Sin(p.Lean)-.035f);
            hitTarget.transform.localPosition=new Vector3(p.Hip.x,p.Hip.y+.25f,-p.Hip.z-.055f);
            foreach(var side in new[]{-1,1})
            {
                var label=side>0?"left":"right";var hip=bike.At(p.Hip+Vector3.right*(side*.11f));
                var foot=side>0?LeftFoot:RightFoot;var ankle=foot+bike.transform.up*.104f;
                var knee=Knee(hip,ankle,bike.Forward+bike.Right*(-side*.35f),.39f,.38f);
                Segment(limbs[label+"_thigh"],hip,knee,.42f);Segment(limbs[label+"_shin"],knee,ankle,.43f);
                limbs[label+"_boot"].SetPositionAndRotation(foot+bike.transform.up*.045f,Quaternion.LookRotation(bike.Forward,bike.transform.up));
            }
            var torso=limbs["torso"];torso.SetPositionAndRotation(bike.At(p.Hip+new Vector3(0,.18f,.035f)),bike.transform.rotation*Quaternion.Euler(p.Lean*Mathf.Rad2Deg,0,0));
            torso.localScale=new Vector3(1,1,.67f);
        }
        internal static Vector3 Knee(Vector3 start,Vector3 end,Vector3 pole,float upper,float lower)
        {
            var delta=end-start;var len=Mathf.Clamp(delta.magnitude,.06f,upper+lower-.002f);var axis=delta.normalized;
            var x=(upper*upper-lower*lower+len*len)/(2*len);
            var bend=Vector3.ProjectOnPlane(pole,axis).normalized;
            return start+axis*x+bend*Mathf.Sqrt(Mathf.Max(.00001f,upper*upper-x*x));
        }
        internal static void Segment(Transform node,Vector3 a,Vector3 b,float rest)
        {
            node.SetPositionAndRotation((a+b)*.5f,Quaternion.FromToRotation(Vector3.up,b-a));
            node.localScale=new Vector3(1,(a-b).magnitude/rest,1);
        }
    }
}
