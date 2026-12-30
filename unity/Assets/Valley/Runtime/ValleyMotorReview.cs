using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  // Isolate the speed/torque envelopes without requiring the driver to
  // cross the same incline and pick up exactly the same road every take.
  internal void DrumSpeed(float speed,float pedal,float turn){
   Speed=speed;Steer=turn;
   motorPedal=pedal>0?pedal:0;
   pedalInput=pedal>0?1:pedal<0?-1:0;
   Animate(Mathf.Min(Time.deltaTime,.05f),pedal<0);
  }
  internal bool MeterDrive(bool cabin,int stage){
   bool live=running&&meshLive&&motor.clip==shaftLoop&&shaftLoop&&motor.isPlaying&&
     idleVoice.isPlaying&&gearSound.isPlaying&&motor.pitch<1.89f&&motor.pitch>.32f&&
     (cabin?cabinMix>.985f&&roadVoice.isPlaying:cabinMix<.01f&&!roadVoice.isPlaying);
   if(stage==0)live&=motor.volume<.068f;
   if(stage is 1 or 2 or 5)live&=motor.volume>.099f&&gearSound.volume>.05f;
   Debug.Log($"CURRENT DRIVE stage={stage} V={Speed:F2} load={effort:F3} winding={motor.pitch:F3} gear={driveGear} gain={idleVoice.volume:F3}/{motor.volume:F3}/{gearSound.volume:F3}/{roadVoice.volume:F3} road={rollingOn} cabin={cabinMix:F3} pass={live}");
   return live;
  }
  internal bool MotorQuiet=>!running&&!meshLive&&!motor.isPlaying&&!idleVoice.isPlaying&&!roadVoice.isPlaying&&!gearSound.isPlaying;
 }
 public sealed partial class ValleyTape
 {
  IEnumerator ReviewMotorTrack(ValleyHouseArmor entered,string folder){
   if(BattleRules.Has("--drive-contact")){yield return ReviewRoadContact(entered,folder);yield break;}
   var origin=entered.transform.position;
   var axis=entered.transform.forward;
   var avatar=player.GetComponent<ValleyYunmi>();
   entered.Release();entered.gameObject.SetActive(false);Destroy(entered.gameObject);
   var tap=player.view.gameObject.AddComponent<ValleyMixTap>();
   bool pass=true;
   var end=new WaitForEndOfFrame();
   for(int k=0;k<3;k++){
    var kit=new HouseKit();kit.Preset(3,k==1);if(k==2)kit.ScoutSet(4);
    var car=ValleyHouseArmor.Spawn(player,origin,axis,kit);car.ReviewDrive=true;
    car.RollingStart();car.DrumSpeed(0,0,0);
    string name=k==0?"EV":k==1?"Tractor":"Scout";
    float speed=k==0?12: k==1?6:16;
    foreach(bool cabin in new[]{true,false}){
     string label=name+(cabin?"-Cabin":"-Exterior");
     avatar.ThirdPerson=!cabin;
     tap.StartTap(19);
     int n=0;
     foreach(var stage in new[]{(1.44f,0f,0f,0f),(2.42f,speed,1.18f,.14f),(1.41f,speed,.78f,0f),
               (1.48f,speed*.18f,0f,0f),(.81f,0f,-1f,0f),(1.46f,-speed*.42f,.98f,-.43f),
               (.83f,0f,-1f,0f),(1.38f,0f,0f,k==1?1f:0f)}){
      Debug.Log($"CURRENT TAKE {label} stage={n} elapsed={tap.Seconds:F3} ear={player.sound.Ear:F2}");
      float start=Time.time,v=car.Speed;
      while(true){
       float u=Mathf.Clamp01((Time.time-start)/stage.Item1);
       car.DrumSpeed(Mathf.Lerp(v,stage.Item2,Mathf.SmoothStep(0,1,Mathf.Min(1,u*1.12f))),stage.Item3,stage.Item4);
       yield return null;
       if(u>=1)break;
      }
      pass&=car.MeterDrive(cabin,n++);
     }
     tap.Flush(Path.Combine(folder,label+".wav"));
     pass&=tap.HasSignal();
     yield return end;
     SaveIndexFrame(folder,label,null);
    }
    // Now cover a real launch on the approach, not just stationary test speeds.
    car.ReviewDrive=false;avatar.ThirdPerson=false;
    tap.StartTap(12);
    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
    var before=car.transform.position;
    yield return new WaitForSeconds(1.96f);
    avatar.ThirdPerson=true;
    yield return new WaitForSeconds(.84f);
    player.rideControls=default;
    yield return new WaitForSeconds(1.07f);
    float moved=Vector3.Distance(before,car.transform.position);
    tap.Flush(Path.Combine(folder,name+"-Road.wav"));
    pass&=tap.HasSignal()&&moved>1&&car.ReviewMotor;
    car.Release();
    yield return null;yield return end;
    pass&=car.MotorQuiet;
    Debug.Log($"CURRENT END {name} travelled={moved:F3} park={car.MotorQuiet} pass={pass}");
    car.gameObject.SetActive(false);Destroy(car.gameObject);
    yield return null;
   }
   Debug.Log("CURRENT TOTAL "+pass);Destroy(tap);Application.Quit(pass?0:1);
  }
 }
}
