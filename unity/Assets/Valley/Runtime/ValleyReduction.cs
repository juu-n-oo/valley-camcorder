using UnityEngine;

namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  // Recut field recordings, including the player's own rotor recording.
  // Drive speed/torque is shared by all listeners. The mount picks up a
  // lower-passed version of the very same winding through a closed cabin.
  static AudioClip caseLoop,shaftLoop,teethLoop,mountLoop;
  static void CacheMotor(){
   static AudioClip Take(string key){
    var clip=Resources.Load<AudioClip>("Reflex/"+key);
    if(clip&&clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
    return clip;
   }
   if(!caseLoop)caseLoop=Take("Casing");
   if(!shaftLoop)shaftLoop=Take("Armature");
   if(!teethLoop)teethLoop=Take("Reduction");
   if(!mountLoop)mountLoop=Take("Mounts");
  }

  AudioSource gearSound;
  float effort,winding,cabinMix,motorPedal,rpmRate;
  bool meshLive;
  float loadBias;
  void MakeMotor(HouseKit kit){
   CacheMotor();
   motor=DriveVoice(null,true);
   motor.clip=shaftLoop;
   motor.loop=true;
   motor.volume=0;
   ValleyAudio.Space(motor,53);
   motor.priority=101;
   loadBias=Scout?1.074f:tracks?.874f:kit.hull==5?.925f:fastHull?1.018f:.969f;
  }

  AudioSource Layer(AudioClip clip,bool exterior,int priority,float radius){
   var v=DriveVoice(null,exterior);
   v.clip=clip;v.volume=0;v.loop=true;v.priority=priority;
   if(exterior)ValleyAudio.Space(v,radius);
   return v;
  }
  void PauseMotor(){
   if(!meshLive)return;
   meshLive=false;
   motor.Stop();idleVoice.Stop();gearSound.Stop();roadVoice.Stop();
   motor.volume=gearSound.volume=roadVoice.volume=idleVoice.volume=0;
   ParkLoop();
  }
  void BootMotor(float speed){
   if(!idleVoice){
    idleVoice=Layer(caseLoop,true,135,34);
    roadVoice=Layer(mountLoop,false,95,12);
    gearSound=Layer(teethLoop,true,128,31);
    engineEvents=DriveVoice(null,true);cabinEvents=DriveVoice(null,false);
    perspective=owner.GetComponent<ValleyYunmi>();
   }
   effort=cabinMix=rpmRate=0;
   winding=.57f;
   driveGear=Mathf.Clamp(Mathf.FloorToInt(speed/(Scout?5:tracks?2.7f:3.8f)),0,4);
   running=true;lastVelocity=speed;startedAt=Time.time;
   nextShift=startedAt+.24f;
  }
  void SpinRotor(float v,float band,float now,float delta,bool cabin,bool nearby){
   float dt=Mathf.Min(.075f,Time.deltaTime);
   if(dt<=0){if(ValleyAudio.OnAir)PauseMotor();return;}
   bool overhead=ValleyAudio.OnAir;
   float tread=tracks?Mathf.Abs(Steer):0;
   float spin=v+tread*.92f;
   float weight=Mathf.Clamp01((v-lastVelocity)/(dt*9));
   float uphill=Mathf.Max(0,transform.forward.y*Mathf.Sign(Speed))*1.8f;
   float current=pedalInput<0?0:Mathf.Clamp01(.52f*motorPedal+.42f*weight+uphill+.49f*tread);
   // The contactors close before the chassis moves. Coasting releases
   // tooth pressure faster than the rotor can spin down.
   effort=Mathf.MoveTowards(effort,current,dt*(current>effort?6.4f:3.55f));
   float bandPosition=Mathf.Clamp01(spin/band-driveGear);
   float reverse=Speed<-.08f?1:0;
   float turn=Mathf.InverseLerp(.03f,2.85f,spin);
   float requested=.57f+.213f*turn+.318f*bandPosition+.188f*effort+.011f*Mathf.Min(spin,20)
                  +.086f*reverse;
   winding=Mathf.SmoothDamp(winding,requested,ref rpmRate,winding<requested?.115f:.189f,4.3f,dt);
   float close=Mathf.InverseLerp(53,41,delta);
   if(overhead||close<=0){
    cabinMix=0;PauseMotor();cabinEvents.Stop();return;
   }
   cabinMix=Mathf.MoveTowards(cabinMix,cabin?1:0,dt*5.2f);
   float blend=cabinMix;
   float gain=Mathf.InverseLerp(.11f,.87f,now-startedAt)*close;
   float load=effort*.77f+tread*.19f;
   float whirr=Mathf.Clamp01(.11f+.66f*turn+.46f*load);
   float flutter=.0055f*Mathf.Sin(20.2f*now)+.0032f*Mathf.Sin(now*29.33f);
   float pitch=loadBias*(winding+flutter);
   if(!meshLive){
    // Decorrelate reinforcement vehicles entering the same area. No
    // global random state changes and no change to game replays.
    meshLive=true;
    float start=Mathf.Repeat((GetEntityId().GetHashCode()&16383)*.001773f,3.19f);
    motor.time=start;idleVoice.time=start;gearSound.time=start;
    motor.Play();idleVoice.Play();gearSound.Play();
   }
   idleVoice.spatialBlend=1-.94f*blend;
   idleVoice.volume=gain*(.265f-.16f*turn+.042f*load)*(1-.27f*blend);
   idleVoice.pitch=loadBias*(.875f+.292f*(winding-.51f));
   motor.pitch=roadVoice.pitch=pitch;
   motor.volume=gain*whirr*(.426f-.219f*blend);
   motor.spatialBlend=1-.88f*blend;
   gearSound.pitch=Mathf.Min(1.73f,pitch*(1.042f+.093f*reverse)+flutter);
   gearSound.volume=gain*(.016f+.061f*turn+.256f*load+.054f*reverse+.052f*tread)
                        *(tracks?1.08f:Scout?.85f:.94f)*(1-.33f*blend);
   gearSound.spatialBlend=1-.83f*blend;
   if(cabin&&!roadVoice.isPlaying){
    roadVoice.timeSamples=Mathf.Min(motor.timeSamples,roadVoice.clip.samples-1);roadVoice.Play();
   }
   roadVoice.volume=blend*gain*whirr*.242f;
   if(!cabin&&blend<=0){
    if(roadVoice.isPlaying)roadVoice.Stop();
    if(cabinEvents.isPlaying)cabinEvents.Stop();
   }
   cabinEvents.volume=blend;
   RollingSound(v,winding-.43f,blend,nearby&&delta<26);
  }
 }
}
