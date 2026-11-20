using System;
using UnityEngine;
namespace ValleyCamcorder
{
 // Shared, Blender-authored targets measured in bicycle coordinates, with sole contacts.
 public static class ValleyCycleReference
 {
  [Serializable] sealed class Key {public float t,lean,grip;public float[] hip,left,right;}
  [Serializable] sealed class Clip {public float duration;public Key[] keys;}
  [Serializable] sealed class Riding {public float[] hip;public float lean,eyeAboveHip,pedalSoleOffset,hipSway,hipBob;}
  [Serializable] sealed class Recipe {public Clip mount,push,dismount;public Riding riding;}
  public struct Pose {public Vector3 Hip,Left,Right;public float Lean,Grip;public string Mode;}
  static Recipe recipe;
  static Recipe Data {
   get{
    if(recipe==null){var asset=Resources.Load<TextAsset>("ValleyBicycle/RiderReference");if(!asset)throw new InvalidOperationException("Missing bicycle rider reference targets");recipe=JsonUtility.FromJson<Recipe>(asset.text);}
    return recipe;
   }
  }
  public static float MountDuration=>Data.mount.duration;
  public static float DismountDuration=>Data.dismount.duration;
  static Vector3 Point(float[] a)=>new(a[0],a[1],a[2]);
  static float Curve(float a,float b,float c,float d,float t){
   var v=b+.5f*t*((c-a)+t*(2*a-5*b+4*c-d+t*(3*b-a-3*c+d)));
   return Mathf.Clamp(v,Mathf.Min(b,c),Mathf.Max(b,c));
  }
  static Vector3 Curve(float[] a,float[] b,float[] c,float[] d,float t)=>new(
   Curve(a[0],b[0],c[0],d[0],t),Curve(a[1],b[1],c[1],d[1],t),Curve(a[2],b[2],c[2],d[2],t));
  static Pose Sample(Clip clip,float time,float side,string mode){
   var keys=clip.keys;time=Mathf.Clamp(time,0,clip.duration);int i=0;
   while(i<keys.Length-2&&time>keys[i+1].t)i++;
   var a=keys[Mathf.Max(0,i-1)];var b=keys[i];var c=keys[i+1];var d=keys[Mathf.Min(keys.Length-1,i+2)];
   var u=Mathf.Clamp01((time-b.t)/(c.t-b.t));
   var p=new Pose{Hip=Curve(a.hip,b.hip,c.hip,d.hip,u),Left=Curve(a.left,b.left,c.left,d.left,u),Right=Curve(a.right,b.right,c.right,d.right,u),
    Lean=Curve(a.lean,b.lean,c.lean,d.lean,u),Grip=Curve(a.grip,b.grip,c.grip,d.grip,u),Mode=mode};
   if(side<0){p.Hip.x=-p.Hip.x;var left=p.Left;p.Left=p.Right;p.Right=left;p.Left.x=-p.Left.x;p.Right.x=-p.Right.x;}
   return p;
  }
  public static Pose Evaluate(ValleyBicycle b){
   var side=b.MountSide;
   if(b.Dismounting){
    var p=Sample(Data.dismount,b.DismountAge,side,"dismount");var t=Mathf.SmoothStep(0,1,b.DismountAge/.25f);var start=b.ExitPose;
    p.Hip=Vector3.Lerp(start.Hip,p.Hip,t);p.Left=Vector3.Lerp(start.Left,p.Left,t);p.Right=Vector3.Lerp(start.Right,p.Right,t);
    p.Lean=Mathf.Lerp(start.Lean,p.Lean,t);p.Grip=Mathf.Lerp(start.Grip,p.Grip,t);return p;
   }
   if(b.MountAge<MountDuration){
    var p=Sample(Data.mount,b.MountAge,side,"mount");var target=Pedal(side>0?-1:1,b.CrankAngle*Mathf.Deg2Rad);
    var join=Mathf.SmoothStep(0,1,(b.MountAge-.83f)/(MountDuration-.83f));
    if(side>0)p.Right=Vector3.Lerp(p.Right,target,join);else p.Left=Vector3.Lerp(p.Left,target,join);
    var fade=1-Mathf.SmoothStep(0,1,b.MountAge/(MountDuration*.48f));
    var offset=b.MountOrigin-new Vector3(side*.54f,0,0);offset*=fade;
    p.Hip+=offset;p.Left+=offset;p.Right+=offset;return p;
   }
   var motion=b.Motion;var phase=b.CrankAngle*Mathf.Deg2Rad;
   var p0=new Pose{Hip=Point(Data.riding.hip)+motion.Hip,Left=Pedal(1,phase),Right=Pedal(-1,phase),
    Lean=Data.riding.lean+motion.Standing*.16f,Grip=1};
   var effort=motion.Active?Mathf.Clamp01(motion.Cadence/35):0;
   p0.Hip.x+=Mathf.Sin(phase)*Data.riding.hipSway*effort;p0.Hip.y+=(1-Mathf.Cos(phase*2))*Data.riding.hipBob*effort;
   if(b.Speed<-.025f){
    var a=Time.time*5;p0.Left=new(.22f,Mathf.Max(0,Mathf.Sin(a))*.055f,-.11f+Mathf.Cos(a)*.19f);
    p0.Right=new(-.22f,Mathf.Max(0,-Mathf.Sin(a))*.055f,-.11f-Mathf.Cos(a)*.19f);p0.Mode="reverse";
   }else if(b.PushAge>=0&&b.PushAge<Data.push.duration){
    var rideHip=p0.Hip;var p=Sample(Data.push,b.PushAge,side,"push");p.Hip+=rideHip-Point(Data.riding.hip);
    if(side>0)p.Right=p0.Right;else p.Left=p0.Left;
    var join=Mathf.SmoothStep(0,1,(b.PushAge-.46f)/(Data.push.duration-.46f));
    if(side>0)p.Left=Vector3.Lerp(p.Left,p0.Left,join);else p.Right=Vector3.Lerp(p.Right,p0.Right,join);return p;
   }else if(Mathf.Abs(b.Speed)<.08f){
    if(side>0)p0.Left=new(.22f,0,-.18f);else p0.Right=new(-.22f,0,-.18f);p0.Mode="rest";
   }else p0.Mode=motion.Climbing?"climb":motion.BackDriven?"downhill":motion.Active?"pedal":"coast";
   return p0;
  }
  static Vector3 Pedal(int side,float phase)=>new(side*.114f,.288f-side*.125f*Mathf.Cos(phase)+Data.riding.pedalSoleOffset,-.105f-side*.125f*Mathf.Sin(phase));
 }
}
