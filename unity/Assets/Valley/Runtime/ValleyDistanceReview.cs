using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
 public sealed partial class ValleyAudio
 {
  // Keep the source sample and variant constant between listening
  // positions for these recordings. Gameplay keeps its full shuffle.
  internal void DistanceSample(string name,Vector3 source)
  {
   var state=Random.state;
   int previous=collapseVariant,deck=blastsLeft;
   var last=lastBlast;
   try{
    Random.InitState(3723);
    collapseVariant=1;
    blastsLeft=1;
    WorldCue(name,source,.83f);
   }finally{
    Random.state=state;collapseVariant=previous;lastBlast=last;blastsLeft=deck;
   }
  }
  internal void ClearDistanceProbes(){
   foreach(var slot in gunVoices)slot.Stop();
   foreach(var group in new[]{blasts,impacts,details})foreach(var s in group)if(s.source)s.source.Stop();
  }
  internal bool InspectDistance(){
   bool ok=true;
   foreach(var source in new[]{blasts[0].source,gunVoices[0],impacts[0].source,steps,mechanism}){
    var shape=source.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
    bool valid=source.rolloffMode==AudioRolloffMode.Custom&&shape!=null;
    if(valid){
     float last=1.01f;
     for(int i=0;i<=200;i++){float g=shape.Evaluate(i/200f);valid&=g<=last+.001f&&g>=-.001f;last=g;}
     valid&=last<.0001f;
     Debug.Log($"HEARING {source.name} 5%={shape.Evaluate(.05f):F4} 25%={shape.Evaluate(.25f):F4} 50%={shape.Evaluate(.5f):F4} 100%={last:F4} monotone={valid}");
    }
    ok&=valid;
   }
   return ok;
  }
 }
 public sealed partial class ValleyTape
 {
  IEnumerator ReviewAltitude(string folder,ValleyStrategicView field)
  {
   var camera=field.OverviewCamera;
   var tap=camera.gameObject.AddComponent<ValleyMixTap>();
   tap.StartTap(6);var sound=player.sound;
   var source=field.MarkerFor("SW HQ");
   var before=sound.ImpactUses;
   yield return new WaitForSecondsRealtime(.78f);
   bool switched=ValleyAudio.OnAir&&Vector3.Distance(camera.transform.position,sound.Ear)<.01f;
   float height=Vector3.Distance(source,sound.Ear);
   foreach(string cue in new[]{"shot-rifle","blast","structure-collapse"}){
    sound.DistanceSample(cue,source);
    yield return new WaitForSecondsRealtime(.67f);
   }
   yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Altitude",null);
   Debug.Log($"HEARING SKY ear={sound.Ear:F2} height={height:F1} recorded={tap.Seconds:F2} issued={sound.ImpactUses-before} pass={switched&&height>200&&before==sound.ImpactUses}");
   tap.Flush(Path.Combine(folder,"Altitude.wav"));Destroy(tap);
  }
  IEnumerator ReviewDistance(string folder)
  {
   var ear=player.view;
   var sound=player.sound;
   bool good=!ValleyAudio.OnAir&&sound.InspectDistance();
   var tap=ear.gameObject.AddComponent<ValleyMixTap>();
   tap.StartTap(32);yield return new WaitForSecondsRealtime(.65f);
   foreach(var name in new[]{"shot-rifle","blast","structure-collapse","metal-ricochet"}){
    float range=name=="shot-rifle"?165:name=="blast"?200:name=="structure-collapse"?85:46;
    foreach(float fraction in new[]{.01f,.14f,.40f,.75f,1.1f}){
     var position=sound.Ear+Vector3.Normalize(new Vector3(.31f,0,.94f))*range*fraction;
     Debug.Log($"HEARING GAME cue={name} sample={tap.Seconds:F4} metres={range*fraction:F2}");
     sound.DistanceSample(name,position);
     yield return new WaitForSecondsRealtime(name=="blast"?1.54f:name=="structure-collapse"?1.1f:.87f);
     sound.ClearDistanceProbes();yield return new WaitForSecondsRealtime(.125f);
    }
   }
   tap.Flush(Path.Combine(folder,"Distances.wav"));
   good&=tap.HasSignal();
   Debug.Log($"HEARING WALK seconds={tap.Seconds:F3} pass={good}");
   Destroy(tap);Application.Quit(good?0:1);
  }
 }
}
