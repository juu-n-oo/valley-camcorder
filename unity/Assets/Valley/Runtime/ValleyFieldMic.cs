using UnityEngine;

namespace ValleyCamcorder
{
 public sealed partial class ValleyAudio
 {
  // World positions used when deciding *whether* to start an event must
  // agree with the active AudioListener. The first person rig stays on
  // the ground during deployment and is not the microphone on the flight.
  internal static bool OnAir {
   get {var camera=ValleyStrategicView.Overhead;return camera&&camera.isActiveAndEnabled;}
  }
  internal Vector3 Ear {
   get {var camera=ValleyStrategicView.Overhead;
    return camera&&camera.isActiveAndEnabled?camera.transform.position:listener?listener.position:transform.position;}
  }

  // Normalised pressure envelopes, not a volume adjustment per frame.
  // Unity applies them on the mixer at the actual listener-to-emitter
  // distance, including while a listener moves past a sustained voice.
  static AnimationCurve bed,hard,inside,transmission;
  static AnimationCurve Range(bool loud)
  {
   if(loud)return hard??=new AnimationCurve(new Keyframe(0,1),new Keyframe(.015f,1),
    new Keyframe(.05f,.65f,-7,-7),new Keyframe(.12f,.347f,-2.5f,-2.5f),
    new Keyframe(.25f,.148f,-.75f,-.75f),new Keyframe(.50f,.053f,-.17f,-.17f),
    new Keyframe(.78f,.014f,-.088f,-.088f),new Keyframe(1,0));
   return bed??=new AnimationCurve(new Keyframe(0,1),new Keyframe(.048f,1),
    new Keyframe(.125f,.718f,-3.5f,-3.5f),new Keyframe(.26f,.345f,-1.8f,-1.8f),
    new Keyframe(.49f,.116f,-.5f,-.5f),new Keyframe(.72f,.038f,-.18f,-.18f),
    new Keyframe(1,0));
  }
  internal static void Space(AudioSource source,float range,bool loud=false)
  {
   if(!source)return;
   source.minDistance=Mathf.Clamp(range*(loud?.015f:.048f),.28f,3f);
   source.maxDistance=range;
   source.spatialBlend=1;
   source.SetCustomCurve(AudioSourceCurveType.CustomRolloff,Range(loud));
   source.rolloffMode=AudioRolloffMode.Custom;
  }
  // Retain the close stereo performance in the user's hands. Move it
  // into the scene as the microphone detaches for aerial / replay shots.
  internal static void NearMic(AudioSource source,float range=12)
  {
   Space(source,range);
   source.dopplerLevel=0;
   inside??=new AnimationCurve(new Keyframe(0,1),new Keyframe(.14f,1),
    new Keyframe(.33f,.4f,-1.7f,-1.7f),new Keyframe(.65f,.073f,-.41f,-.41f),new Keyframe(1,0));
   transmission??=new AnimationCurve(new Keyframe(0,0),new Keyframe(.115f,0),
    new Keyframe(.25f,1),new Keyframe(1,1));
   source.SetCustomCurve(AudioSourceCurveType.CustomRolloff,inside);
   source.SetCustomCurve(AudioSourceCurveType.SpatialBlend,transmission);
  }
  readonly AudioLowPassFilter[] gunAir=new AudioLowPassFilter[16];
  static float AirBand(float distance,float range,bool explosive){
   float loss=Mathf.Pow(Mathf.Clamp01(distance/Mathf.Max(1,range)),.72f);
   float cutoff=explosive?1880:1390;
   return Mathf.Exp(Mathf.Lerp(9.82f,Mathf.Log(cutoff),loss));
  }
 }
}
