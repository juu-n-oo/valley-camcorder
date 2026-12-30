using System;
using UnityEngine;
namespace ValleyCamcorder
{
 // The same time-aware channels are exported from Blender for both runtimes.
 public static class ValleyCycleReference
 {
  [Serializable] sealed class Key
  {
   public float t,lean,turn,roll,leftGrip,rightGrip,leftPitch,rightPitch,leftGround,rightGround,seat;
   public float[] hip,left,right,chest,head,leftWrist,rightWrist;
  }
  [Serializable] sealed class Clip {public float duration;public Key[] keys;}
  [Serializable] sealed class Riding
  {
   public float[] hip,restHip,chest,head,pedalContact;
   public float lean,turn,roll,eyeAboveHip,pedalSoleOffset,hipSway,hipBob,torsoSway,ankleAmplitude,mountPedalJoin,pushPedalJoin,pushRelease,steerLean,steerChest,steerTurn;
  }
  [Serializable] sealed class Recipe {public int schema;public Clip mount,push,dismount;public Riding riding;}
  public struct Pose
  {
   public Vector3 Hip,Left,Right,Chest,Head,LeftWrist,RightWrist;
   public float Lean,Turn,Roll,LeftGrip,RightGrip,Grip,LeftPitch,RightPitch,LeftGround,RightGround,Seat;
   public string Mode;
  }
  static Recipe recipe;
  static Recipe Data {get{
   if(recipe==null){
    var asset=Resources.Load<TextAsset>("ValleyBicycle/RiderReference");
    if(!asset)throw new InvalidOperationException("Missing bicycle rider reference targets");
    recipe=JsonUtility.FromJson<Recipe>(asset.text);
    if(recipe.schema!=2)throw new InvalidOperationException("Bicycle rider reference requires schema 2");
   }
   return recipe;
  }}
  const float TransitionRate=4.8f;
  public static float MountDuration=>Data.mount.duration/TransitionRate;
  public static float PushDuration=>Data.push.duration;
  public static float PushRelease=>Data.riding.pushRelease;
  public static float PushPedalJoin=>Mathf.Clamp(Data.riding.pushPedalJoin,PushRelease,PushDuration);
  public static float DismountDuration=>Data.dismount.duration/TransitionRate;
  static Vector3 Point(float[] a)=>new(a[0],a[1],a[2]);
  static float Smooth(float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
  static float Slope(float a,float b)=>a*b<=0?0:2*a*b/(a+b);
  static float Curve(float a,float b,float c,float d,float t,float ab,float bc,float cd)
  {
   var mb=ab>0?Slope((b-a)/ab,(c-b)/bc):0;
   var mc=cd>0?Slope((c-b)/bc,(d-c)/cd):0;var t2=t*t;var t3=t2*t;
   return Mathf.Clamp((2*t3-3*t2+1)*b+(t3-2*t2+t)*bc*mb+(-2*t3+3*t2)*c+(t3-t2)*bc*mc,Mathf.Min(b,c),Mathf.Max(b,c));
  }
  static Pose Sample(Clip clip,float time,float side,string mode)
  {
   var keys=clip.keys;time=Mathf.Clamp(time,0,clip.duration);int i=0;
   while(i<keys.Length-2&&time>keys[i+1].t)i++;
   var a=keys[Mathf.Max(0,i-1)];var b=keys[i];var c=keys[i+1];var d=keys[Mathf.Min(keys.Length-1,i+2)];
   var t=Mathf.Clamp01((time-b.t)/(c.t-b.t));var ab=b.t-a.t;var bc=c.t-b.t;var cd=d.t-c.t;
   float S(Func<Key,float> f)=>Curve(f(a),f(b),f(c),f(d),t,ab,bc,cd);
   Vector3 V(Func<Key,float[]> f)=>new(
    Curve(f(a)[0],f(b)[0],f(c)[0],f(d)[0],t,ab,bc,cd),
    Curve(f(a)[1],f(b)[1],f(c)[1],f(d)[1],t,ab,bc,cd),
    Curve(f(a)[2],f(b)[2],f(c)[2],f(d)[2],t,ab,bc,cd));
   var p=new Pose{Hip=V(k=>k.hip),Left=V(k=>k.left),Right=V(k=>k.right),Chest=V(k=>k.chest),Head=V(k=>k.head),
    LeftWrist=V(k=>k.leftWrist),RightWrist=V(k=>k.rightWrist),Lean=S(k=>k.lean),Turn=S(k=>k.turn),Roll=S(k=>k.roll),
    LeftGrip=S(k=>k.leftGrip),RightGrip=S(k=>k.rightGrip),LeftPitch=S(k=>k.leftPitch),RightPitch=S(k=>k.rightPitch),
    LeftGround=S(k=>k.leftGround),RightGround=S(k=>k.rightGround),Seat=S(k=>k.seat),Mode=mode};
   if(side<0)Mirror(ref p);p.Grip=(p.LeftGrip+p.RightGrip)*.5f;return p;
  }
  static void Mirror(ref Pose p)
  {
   p.Hip.x*=-1;p.Chest.x*=-1;
   (p.Left,p.Right)=(p.Right,p.Left);p.Left.x*=-1;p.Right.x*=-1;
   (p.LeftWrist,p.RightWrist)=(p.RightWrist,p.LeftWrist);p.LeftWrist.x*=-1;p.RightWrist.x*=-1;
   (p.LeftGrip,p.RightGrip)=(p.RightGrip,p.LeftGrip);
   (p.LeftPitch,p.RightPitch)=(p.RightPitch,p.LeftPitch);
   (p.LeftGround,p.RightGround)=(p.RightGround,p.LeftGround);
   p.Turn*=-1;p.Roll*=-1;p.Head.y*=-1;p.Head.z*=-1;
  }
  static Pose Blend(Pose start,Pose p,float t)
  {
   p.Hip=Vector3.Lerp(start.Hip,p.Hip,t);p.Left=Vector3.Lerp(start.Left,p.Left,t);p.Right=Vector3.Lerp(start.Right,p.Right,t);
   p.Chest=Vector3.Lerp(start.Chest,p.Chest,t);p.Head=Vector3.Lerp(start.Head,p.Head,t);
   p.LeftWrist=Vector3.Lerp(start.LeftWrist,p.LeftWrist,t);p.RightWrist=Vector3.Lerp(start.RightWrist,p.RightWrist,t);
   p.Lean=Mathf.Lerp(start.Lean,p.Lean,t);p.Turn=Mathf.Lerp(start.Turn,p.Turn,t);p.Roll=Mathf.Lerp(start.Roll,p.Roll,t);
   p.LeftGrip=Mathf.Lerp(start.LeftGrip,p.LeftGrip,t);p.RightGrip=Mathf.Lerp(start.RightGrip,p.RightGrip,t);
   p.LeftPitch=Mathf.Lerp(start.LeftPitch,p.LeftPitch,t);p.RightPitch=Mathf.Lerp(start.RightPitch,p.RightPitch,t);
   p.LeftGround=Mathf.Lerp(start.LeftGround,p.LeftGround,t);p.RightGround=Mathf.Lerp(start.RightGround,p.RightGround,t);
   p.Seat=Mathf.Lerp(start.Seat,p.Seat,t);p.Grip=(p.LeftGrip+p.RightGrip)*.5f;return p;
  }
  public static float AnklePitch(int side,float phase)=>Mathf.Sin(phase+(side<0?Mathf.PI:0))*Data.riding.ankleAmplitude;
  public static Vector3 PedalPoint(int side,float phase)=>new(side*.114f,.288f-side*.125f*Mathf.Cos(phase)+Data.riding.pedalSoleOffset,-.105f-side*.125f*Mathf.Sin(phase));
  // Contact anchors in the local axes of the animated shoe and the pedal.
  public static Vector3 BallOffset=>Point(Data.riding.pedalContact);
  public static float PlatformHeight=>Data.riding.pedalSoleOffset;
  public static Vector3 PedalSole(int side,float phase)
  {
   var p=PedalPoint(side,phase);var pitch=AnklePitch(side,phase);var a=Data.riding.pedalContact;
   return p-new Vector3(a[0],a[1]*Mathf.Cos(pitch)+a[2]*Mathf.Sin(pitch),a[2]*Mathf.Cos(pitch)-a[1]*Mathf.Sin(pitch));
  }
  static Vector3? PlantLocal(ValleyBicycle b)
  {
   if(!b.PushPlant.HasValue)return null;
   var p=b.transform.InverseTransformPoint(b.PushPlant.Value);return new Vector3(p.x,p.y,-p.z);
  }
  public static Pose Evaluate(ValleyBicycle b)
  {
   var side=b.MountSide;var phase=b.CrankAngle*Mathf.Deg2Rad;var r=Data.riding;
   if(b.Dismounting)return Blend(b.ExitPose,Sample(Data.dismount,b.DismountAge*TransitionRate,side,"dismount"),Smooth(b.DismountAge*TransitionRate/.25f));
   if(b.MountAge<MountDuration)
   {
    bool running=b.CatchSpeed>1.6f;
    float t=b.MountAge/MountDuration;
    float clock=running?Data.mount.duration*Mathf.Lerp(.12f,1,Mathf.Clamp01((t-.34f)/.66f)):b.MountAge*TransitionRate;
    var p=Sample(Data.mount,clock,side,"mount");var join=Smooth((clock-r.mountPedalJoin)/(Data.mount.duration-r.mountPedalJoin));
    if(side>0){p.Right=Vector3.Lerp(p.Right,PedalSole(-1,phase),join);p.RightPitch=Mathf.Lerp(p.RightPitch,AnklePitch(-1,phase),join);}
    else {p.Left=Vector3.Lerp(p.Left,PedalSole(1,phase),join);p.LeftPitch=Mathf.Lerp(p.LeftPitch,AnklePitch(1,phase),join);}
    var offset=(b.MountOrigin-new Vector3(side*.54f,0,0))*(1-Smooth(b.MountAge/(MountDuration*.28f)));
    if(running){
     // Catch the bars, match the rolling wheel with two steps, then swing across.
     float grip=Smooth(t/.16f);
     var pelvis=Vector3.Lerp(b.MountOrigin,new Vector3(side*.39f,0,-.13f),Smooth(t/.29f));
     float stride=t*Mathf.Clamp(b.CatchSpeed*2.2f,12,18);
     var run=p;
     run.Hip=pelvis+Vector3.up*(.85f+.045f*Mathf.Abs(Mathf.Sin(stride)));
     run.Lean=.38f;run.Seat=0;
     run.Left=pelvis+new Vector3(.085f,.035f+.2f*Mathf.Max(0,Mathf.Sin(stride)),.34f*Mathf.Cos(stride));
     run.Right=pelvis+new Vector3(-.085f,.035f+.2f*Mathf.Max(0,-Mathf.Sin(stride)),-.34f*Mathf.Cos(stride));
     run.LeftGround=run.RightGround=0;
     p=Blend(run,p,Smooth((t-.3f)/.32f));
     p.LeftGrip=p.RightGrip=p.Grip=grip;
     return p;
    }
    p.Hip+=offset;p.Left+=offset;p.Right+=offset;p.LeftWrist+=offset;p.RightWrist+=offset;return p;
   }
   var m=b.Motion;
   var p0=new Pose{Hip=Point(r.hip)+m.Hip,Chest=Point(r.chest),Head=Point(r.head),Lean=r.lean,Turn=r.turn,Roll=r.roll,
    Left=PedalSole(1,phase),Right=PedalSole(-1,phase),LeftPitch=AnklePitch(1,phase),RightPitch=AnklePitch(-1,phase),
    LeftWrist=new Vector3(.239f,1.015f,.216f),RightWrist=new Vector3(-.239f,1.015f,.216f),
    LeftGrip=1,RightGrip=1,Grip=1,Seat=1-m.Standing};
   var steer=-b.Steer*Mathf.Deg2Rad;p0.Turn+=steer*r.steerTurn;p0.Lean+=Mathf.Abs(steer)*r.steerLean;p0.Chest.z+=Mathf.Abs(steer)*r.steerChest;p0.Head.y-=p0.Turn;
   var effort=m.Active?Mathf.Clamp01(m.Cadence/35):0;
   p0.Hip.x+=Mathf.Sin(phase)*r.hipSway*effort;p0.Hip.y+=(1-Mathf.Cos(phase*2))*r.hipBob*effort;
   p0.Roll+=Mathf.Sin(phase)*r.torsoSway*effort;p0.Head.z-=p0.Roll*.75f;
   p0.Lean+=m.Standing*.32f;p0.Head.x-=m.Standing*.24f;
   p0.Chest+=new Vector3(0,-.055f,.075f)*m.Standing;
   if(b.Speed<-.025f)
   {
    var a=Time.time*4.5f;p0.Hip.y=.884f;
    p0.Left=new(.23f,Mathf.Max(0,Mathf.Sin(a))*.055f,-.10f+Mathf.Cos(a)*.16f);
    p0.Right=new(-.23f,Mathf.Max(0,-Mathf.Sin(a))*.055f,-.10f-Mathf.Cos(a)*.16f);
    p0.LeftPitch=p0.RightPitch=0;p0.LeftGround=p0.Left.y<.002f?1:0;p0.RightGround=p0.Right.y<.002f?1:0;p0.Mode="reverse";
   }
   else if(b.PushAge>=0&&b.PushAge<PushDuration)
   {
    var p=Sample(Data.push,b.PushAge,side,"push");p.Hip+=p0.Hip-Point(r.hip);
    if(side>0){p.Right=p0.Right;p.RightPitch=p0.RightPitch;}else {p.Left=p0.Left;p.LeftPitch=p0.LeftPitch;}
    var plant=PlantLocal(b);var release=Smooth((b.PushAge-r.pushRelease)/(r.pushPedalJoin-r.pushRelease));
    if(plant.HasValue){if(side>0)p.Left=Vector3.Lerp(plant.Value,p.Left,release);else p.Right=Vector3.Lerp(plant.Value,p.Right,release);}
    var join=Smooth((b.PushAge-r.pushPedalJoin)/(PushDuration-r.pushPedalJoin));
    if(side>0){p.Left=Vector3.Lerp(p.Left,p0.Left,join);p.LeftPitch=Mathf.Lerp(p.LeftPitch,p0.LeftPitch,join);}
    else {p.Right=Vector3.Lerp(p.Right,p0.Right,join);p.RightPitch=Mathf.Lerp(p.RightPitch,p0.RightPitch,join);}
    return p;
   }
   else
   {
    var settle=1-Smooth((Mathf.Abs(b.Speed)-.08f)/.32f);
    if(settle>0){
     var hip=Point(r.restHip);if(side<0)hip.x*=-1;p0.Hip=Vector3.Lerp(p0.Hip,hip,settle);
     if(side>0){p0.Left=Vector3.Lerp(p0.Left,new Vector3(side*.26f,0,-.16f),settle);p0.LeftPitch*=1-settle;p0.LeftGround=settle;}
     else {p0.Right=Vector3.Lerp(p0.Right,new Vector3(side*.26f,0,-.16f),settle);p0.RightPitch*=1-settle;p0.RightGround=settle;}
    }
    p0.Mode=settle>=1?"rest":m.Climbing?"climb":m.BackDriven?"downhill":m.Active?"pedal":"coast";
   }
   return p0;
  }
 }
}
