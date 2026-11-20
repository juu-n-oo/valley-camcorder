using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleyBicycleRider : MonoBehaviour
    {
        ValleyBicycle bike;
        Collider hitTarget;
        readonly Dictionary<string,Transform> limbs=new();
        public Vector3 LeftFoot {get;private set;}
        public Vector3 RightFoot {get;private set;}
        public Vector3 HipCenter {get;private set;}
        public string Mode {get;private set;}="rest";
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
            var left=Pedal(1);var right=Pedal(-1);var t=bike.MountAge/1.45f;Mode=bike.Motion.Climbing?"climb":bike.Motion.BackDriven?"downhill":bike.Motion.Active?"pedal":"coast";
            if(t<1)
            {
                Mode="mount";var phase=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.17f,.82f,t));
                var ground=new Vector3(bike.MountSide*.22f,.055f,-.17f);
                var swing=new Vector3(Mathf.Lerp(bike.MountSide*.5f,-bike.MountSide*.114f,phase),
                    .055f+Mathf.Sin(phase*Mathf.PI)*.49f,-.105f);
                swing=Vector3.Lerp(swing,Pedal(-(int)bike.MountSide),Mathf.InverseLerp(.72f,1,t));
                left=bike.MountSide>0?ground:swing;right=bike.MountSide>0?swing:ground;
            }
            else if(bike.Speed<-.035f)
            {
                Mode="reverse";var p=Time.time*5;
                left=new(.2f,.055f+Mathf.Max(0,Mathf.Sin(p))*.055f,-.11f+Mathf.Cos(p)*.19f);
                right=new(-.2f,.055f+Mathf.Max(0,-Mathf.Sin(p))*.055f,-.11f-Mathf.Cos(p)*.19f);
            }
            else if(bike.PushAge>=0&&bike.PushAge<.73f)
            {
                Mode="push";var a=bike.PushAge/.73f;
                var push=new Vector3(bike.MountSide*.21f,.055f+Mathf.Pow(Mathf.Max(0,(a-.58f)/.42f),2)*.18f,.03f-.34f*Mathf.Sin(a*Mathf.PI*.7f));
                push=Vector3.Lerp(push,Pedal((int)bike.MountSide),Mathf.InverseLerp(.66f,1,a));
                if(bike.MountSide>0)left=push;else right=push;
            }
            else if(Mathf.Abs(bike.Speed)<.08f){Mode="rest";if(bike.MountSide>0)left=new(.21f,.055f,-.18f);else right=new(-.21f,.055f,-.18f);}
            LeftFoot=bike.At(left);RightFoot=bike.At(right);
            var hipY=Mathf.Lerp(1.02f,.88f,Mathf.SmoothStep(0,1,Mathf.Clamp01(t)));
            var hipZ=Mathf.Lerp(-.19f,-.255f,Mathf.Clamp01(t));
            var hipX=bike.MountSide*.47f*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(t)));
            var rise=bike.Motion.Hip;hipX+=rise.x;hipY+=rise.y;hipZ+=rise.z;
            HipCenter=bike.At(new Vector3(hipX,hipY,hipZ));
            bike.bodyReference.localPosition=new Vector3(hipX,1.49f+rise.y,-hipZ-.035f);
            hitTarget.transform.localPosition=new Vector3(hipX,hipY+.25f,-hipZ-.055f);
            foreach(var side in new[]{-1,1})
            {
                var label=side>0?"left":"right";var hip=bike.At(new Vector3(hipX+side*.11f,hipY,hipZ));
                var foot=side>0?LeftFoot:RightFoot;
                var ankle=foot+bike.transform.up*.045f;
                var knee=Knee(hip,ankle,bike.Forward+bike.Right*(-side*.35f),.42f,.43f);
                Segment(limbs[label+"_thigh"],hip,knee,.42f);
                Segment(limbs[label+"_shin"],knee,ankle,.43f);
                limbs[label+"_boot"].SetPositionAndRotation(foot,Quaternion.LookRotation(bike.Forward,bike.transform.up));
            }
            var torso=limbs["torso"];torso.SetPositionAndRotation(bike.At(new Vector3(hipX,hipY+.18f,hipZ+.035f)),bike.transform.rotation*Quaternion.Euler(-10*bike.Motion.Standing,0,-2*bike.Motion.Standing*Mathf.Sin(bike.Motion.Phase)));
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
