using System;
using UnityEngine;
namespace ValleyCamcorder
{
 // One physical rider in bicycle coordinates: +X rider-left, +Y up, +Z forward.
 public static class ValleyCycleAnatomy
 {
  [Serializable] sealed class Joint {public string name;public float[] at;}
  [Serializable] sealed class Skeleton {public float upperArm,forearm,thigh,shin,wristHeight,hipHeight,ankleOffset;}
  [Serializable] sealed class Recipe {public Joint[] rig;public Skeleton skeleton;}
  static Recipe recipe;
  static Recipe Data {get{
   if(recipe==null)recipe=JsonUtility.FromJson<Recipe>(Resources.Load<TextAsset>("ValleyYunmi/Character").text);
   return recipe;
  }}
  public sealed class Arm
  {
   public int Side;public Vector3 Shoulder,Elbow,Wrist,DesiredWrist,Guide,Palm,PalmContact,Contact,Forward,Up;
   public Vector3 Hip,Knee,Ankle,Shoe;public Matrix4x4 HandMatrix,ShoeMatrix;
   public float Grip,Pitch,Ground,ReachError,ContactError,SoleError;
  }
  public sealed class Frame
  {
   public Vector3 Hip,Head,Eye,Forward,Up;public Matrix4x4 TorsoMatrix,HeadMatrix;
   public Arm Left,Right;public ValleyCycleReference.Pose Pose;
  }
  struct Reach {public Vector3 Middle,End;public float Error;}
  public static Vector3 Flip(Vector3 p)=>new(-p.x,p.y,-p.z);
  static Vector3 Offset(int i){var r=Data.rig;return Flip(new Vector3(r[i].at[0]-r[0].at[0],r[i].at[1]-r[0].at[1],r[i].at[2]-r[0].at[2]));}
  public static Matrix4x4 Transform(Vector3 p,float pitch=0,float yaw=0,float roll=0)
  {
   var q=Quaternion.AngleAxis(yaw*Mathf.Rad2Deg,Vector3.up)*Quaternion.AngleAxis(pitch*Mathf.Rad2Deg,Vector3.right)*Quaternion.AngleAxis(roll*Mathf.Rad2Deg,Vector3.forward);
   return Matrix4x4.TRS(p,q,Vector3.one);
  }
  static Reach Solve(Vector3 start,Vector3 wanted,float upper,float lower,Vector3 pole)
  {
   var delta=wanted-start;var distance=delta.magnitude;
   var end=start+delta.normalized*Mathf.Clamp(distance,Mathf.Abs(upper-lower)+.004f,upper+lower-.004f);
   var axis=(end-start).normalized;var length=(end-start).magnitude;
   var bend=Vector3.ProjectOnPlane(pole,axis);if(bend.sqrMagnitude<.000001f)bend=Vector3.Cross(axis,Vector3.right);bend.Normalize();
   var along=(upper*upper-lower*lower+length*length)/(2*length);
   return new Reach{Middle=start+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along)),End=end,Error=(wanted-end).magnitude};
  }
  static Matrix4x4 Hand(int side,Vector3 wrist,Vector3 forward,Vector3 up)
  {
   var f=forward.normalized;var u=Vector3.ProjectOnPlane(up,f).normalized;var r=Vector3.Cross(u,f).normalized;
   var m=Matrix4x4.identity;m.SetColumn(0,new Vector4(f.x,f.y,f.z,0));m.SetColumn(1,new Vector4(u.x,u.y,u.z,0));
   m.SetColumn(2,new Vector4(side*r.x,side*r.y,side*r.z,0));
   var p=wrist-m.MultiplyVector(new Vector3(-.122f,-.011f,.032f));m.SetColumn(3,new Vector4(p.x,p.y,p.z,1));return m;
  }
  public static Vector3 WorldPoint(ValleyBicycle bike,Vector3 p)=>bike.At(p);
  public static Vector3 WorldDirection(ValleyBicycle bike,Vector3 p)=>bike.transform.TransformDirection(new Vector3(p.x,p.y,-p.z));
  static Vector3 LocalPoint(ValleyBicycle bike,Vector3 world){var p=bike.transform.InverseTransformPoint(world);return new Vector3(p.x,p.y,-p.z);}
  public static Frame FromBike(ValleyBicycle bike)=>Evaluate(ValleyCycleReference.Evaluate(bike),p=>LocalPoint(bike,bike.Steered(p)),bike.HornPressure);
  public static Frame Evaluate(ValleyCycleReference.Pose pose,Func<Vector3,Vector3> steered=null,float hornPressure=0)
  {
   steered??=p=>p;var s=Data.skeleton;
   var torso=Transform(pose.Hip+pose.Chest,pose.Lean,pose.Turn,pose.Roll);
   var head=torso*Transform(Offset(2),pose.Head.x,pose.Head.y,pose.Head.z);
   var frame=new Frame{Pose=pose,Hip=pose.Hip,TorsoMatrix=torso,HeadMatrix=head,Head=head.MultiplyPoint3x4(Vector3.zero),
    Eye=head.MultiplyPoint3x4(new Vector3(0,-.024f,.132f)),Forward=head.MultiplyVector(Vector3.forward).normalized,Up=head.MultiplyVector(Vector3.up).normalized};
   foreach(var side in new[]{1,-1})
   {
    bool left=side>0;var shoulder=torso.MultiplyPoint3x4(Offset(left?3:5));
    var grip=Mathf.Clamp01(left?pose.LeftGrip:pose.RightGrip);
    var hardware=ValleyCycleHand.Data.hardware;
    var bar=ValleyCycleHand.P(left?hardware.left_grip:hardware.right_grip);var barCenter=steered(bar);
    var f=(steered(bar+ValleyCycleHand.P(hardware.grip_forward))-barCenter).normalized;
    var up=(steered(bar+ValleyCycleHand.P(hardware.grip_up))-barCenter).normalized;
    var gi=ValleyCycleHand.P(hardware.grip_in_hand);var wr=ValleyCycleHand.P(ValleyCycleHand.Data.wrist);
    var across=Vector3.Cross(up,f).normalized*side;
    var contact=barCenter+up*(hardware.palm_contact[1]-gi.y);
    var desired=barCenter-f*(gi.x-wr.x)-up*(gi.y-wr.y)-across*(gi.z-wr.z);
    if(left)desired+=steered(bar+ValleyCycleHand.P(ValleyCycleHand.Data.hornWristShift)*hornPressure)-barCenter;
    var guide=left?pose.LeftWrist:pose.RightWrist;
    var arm=Solve(shoulder,Vector3.Lerp(guide,desired,grip),s.upperArm,s.forearm,new Vector3(side*.48f,-.55f,-.36f));
    var forward=Vector3.Lerp((arm.End-arm.Middle).normalized,f,grip).normalized;
    var palmUp=Vector3.Lerp(new Vector3(-side,.08f,.18f),up,grip).normalized;
    var matrix=Hand(side,arm.End,forward,palmUp);
    var pitch=left?pose.LeftPitch:pose.RightPitch;var shoeTurn=Transform(Vector3.zero,-pitch);
    var shoeTarget=left?pose.Left:pose.Right;var ankleTarget=shoeTarget+shoeTurn.MultiplyVector(Vector3.up*s.ankleOffset);
    var hip=pose.Hip+Offset(left?7:9);var leg=Solve(hip,ankleTarget,s.thigh,s.shin,new Vector3(side*.27f,-.02f,1));
    var shoe=leg.End-shoeTurn.MultiplyVector(Vector3.up*s.ankleOffset);
    var palmContact=matrix.MultiplyPoint3x4(ValleyCycleHand.P(ValleyCycleHand.Data.palmSurface));
    var item=new Arm{Side=side,Shoulder=shoulder,Elbow=arm.Middle,Wrist=arm.End,DesiredWrist=desired,Guide=guide,
     Grip=grip,Palm=matrix.MultiplyPoint3x4(new Vector3(-.060f,-.010f,.032f)),PalmContact=palmContact,Contact=contact,
     Forward=forward,Up=palmUp,HandMatrix=matrix,ReachError=arm.Error,ContactError=(palmContact-contact).magnitude,
     Hip=hip,Knee=leg.Middle,Ankle=leg.End,Shoe=shoe,Pitch=pitch,Ground=left?pose.LeftGround:pose.RightGround,
     SoleError=(shoe-shoeTarget).magnitude,ShoeMatrix=Transform(shoe,-pitch)};
    if(left)frame.Left=item;else frame.Right=item;
   }
   return frame;
  }
 }
}
