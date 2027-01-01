using UnityEngine;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    public sealed partial class ValleyAudio
    {
        // The listener stays physically below the deck while the video comes
        // from the bow, so the world mix cannot follow the optical camera.
        internal float cabinWeight;
    }

    public sealed partial class ValleyStrategicView
    {
        internal sealed partial class Airship
        {
            static readonly Dictionary<string,AudioClip> clips=new();
            sealed class Motor
            {
                internal AudioSource track;
                internal AudioLowPassFilter tone;
                internal void Mix(float gain,float rpm,float high,float dt){
                    if(!track)return;
                    float f=1-Mathf.Exp(-dt*8.8f);
                    track.pitch=Mathf.Lerp(track.pitch,rpm,f);
                    track.volume=Mathf.Lerp(track.volume,gain,f);
                    tone.cutoffFrequency=Mathf.Lerp(tone.cutoffFrequency,high,f);
                }
            }
            readonly Motor[] beds=new Motor[6];
            readonly AudioSource[] foley=new AudioSource[10];
            float cabin,nextRope,stepsAt,movingSound;
            int nextFoley,stepsMade;
            internal float Booth=>cabin;
            internal bool SoundRunning=>beds[0]?.track&&beds[0].track.isPlaying;
            static AudioSource Speaker(Transform here,Vector3 where,string label,float minimum,float maximum){
                var go=ValleyAirKit.Node(here,label,where);
                var voice=go.gameObject.AddComponent<AudioSource>();
                voice.playOnAwake=false;voice.loop=false;
                voice.spatialBlend=1;voice.spread=62;voice.dopplerLevel=.12f;
                voice.rolloffMode=AudioRolloffMode.Logarithmic;
                voice.maxDistance=maximum;voice.minDistance=minimum;
                voice.priority=99;
                return voice;
            }
            void Bed(int i,string key,Transform space,Vector3 local,float range,float reach){
                if(!clips.TryGetValue(key,out var clip))return;
                var audio=Speaker(space,local,key,range,reach);
                var filter=audio.gameObject.AddComponent<AudioLowPassFilter>();
                filter.lowpassResonanceQ=.82f;
                audio.loop=true;audio.clip=clip;audio.volume=0;
                audio.time=Mathf.Repeat(team*2.775f+i*.221f,clip.length);
                audio.Play();
                beds[i]=new Motor{track=audio,tone=filter};
            }
            internal void StartAudio(){
                if(clips.Count==0)foreach(var clip in Resources.LoadAll<AudioClip>("Regatta/Works"))
                    if(clip)clips[clip.name]=clip;
                if(clips.Count<23)Debug.LogWarning($"AIR WORKS only {clips.Count} recordings");
                Bed(0,"port",fans[0],Vector3.zero,6.8f,172);
                Bed(1,"starboard",fans[1],Vector3.zero,6.8f,172);
                Bed(2,"gust",root,Vector3.up*1.1f,5,36);
                Bed(3,"flame",burner,Nozzle,6,103);
                Bed(4,"bilge",root,new Vector3(0,-1.65f,0),3.2f,37);
                Bed(5,"bleed",head,new Vector3(0,9,0),8,79);
                nextRope=1.3f+team;
                if(BattleRules.Developer)Debug.Log($"AIR WORKS {Code} layers={clips.Count}");
            }
            internal void EndAudio(){
                foreach(var motor in beds)if(motor?.track)motor.track.Stop();
                foreach(var v in foley)if(v)v.Stop();
                if(field.player&&field.player.sound&&cabin>.01f)field.player.sound.cabinWeight=0;
            }
            void PlayAt(string key,Vector3 p,float gain,float pitch,int slot=-1){
                if(!clips.TryGetValue(key,out var sample)||!sample||!root)return;
                if(slot<0)slot=nextFoley++%6;
                var voice=foley[slot];
                if(!voice){
                    voice=foley[slot]=Speaker(root,p,"Effects "+slot,4.35f,82);
                    var filter=voice.gameObject.AddComponent<AudioLowPassFilter>();
                    filter.lowpassResonanceQ=.8f;
                }
                var direct=slot==9&&LocalPilot;
                voice.spatialBlend=direct?0:1;
                voice.dopplerLevel=slot==9?0:.12f;
                var tone=voice.GetComponent<AudioLowPassFilter>();
                tone.enabled=!direct;
                tone.cutoffFrequency=slot==6?14500:Mathf.Lerp(12800,1490,cabin);
                voice.transform.localPosition=p;
                voice.pitch=pitch;voice.volume=gain;
                voice.clip=sample;voice.Play();
            }
            internal void LocalCue(string key){
                var inside=new Vector3(0,-1.4f,.28f);
                switch(key){
                    case "shutter":
                        // Recorder audio is stereo at the helm. Keep the second click even if
                        // the alarm sounds mid-exposure. Other crews hear it from the cabin.
                        PlayAt(key,inside,LocalPilot?1f:.495f,1,9);break;
                    case "signal":case "alarm":case "seat":
                        PlayAt(key,inside,key=="alarm"?.245f:.495f,1,6);break;
                    case "recoil":case "roll":case "feed":case "lock":
                        PlayAt(key,Breech,key=="roll"?.354f:.71f,1,7);break;
                    case "ratchet":PlayAt(key,inside,.47f,1,8);break;
                    case "dispatch":PlayAt(key,Haul,.71f,1);break;
                    case "break":PlayAt(key,Pocket,.86f,1);break;
                    default:PlayAt(key,Vector3.up*6,.61f,1);break;
                }
            }
            internal void Foot(Vector3 p,int k){
                if(k!=0&&(age<stepsAt||distant))return;
                stepsAt=age+.076f;
                PlayAt("boot"+stepsMade%3,p,k==0?.42f:.25f,.921f+.13f*Mathf.PingPong(stepsMade++*.31f,1));
            }
            internal void Hear(float dt){
                var listener=field.Rider(0);
                bool ours=listener?.ship==this;
                float target=ours?Mathf.InverseLerp(-.16f,-1.97f,listener.local.y):0;
                cabin=Mathf.MoveTowards(cabin,target,dt*3);
                if(field.player.sound&&ours)field.player.sound.cabinWeight=cabin;
                if(!ours&&field.player.sound&&listener?.ship==null)field.player.sound.cabinWeight=0;
                if(distant&&(movingSound+=dt)<.084f)return;
                if(distant)dt=movingSound;
                movingSound=0;
                float thrust=Mathf.Abs(engine),rot=yawRate/23.5f;
                var cam=field.player.view;
                float span=cam?Vector3.Distance(At,cam.transform.position):300;
                float pass=Mathf.InverseLerp(202,114,span);
                float clear=1-.62f*cabin;
                float band=Mathf.Lerp(Mathf.Lerp(7600,1360,Mathf.InverseLerp(20,127,span)),616,cabin);
                for(int i=0;i<2;i++){
                    float rpm=Mathf.Clamp01(Mathf.Abs(engine+(i==0?rot:-rot)*.61f));
                    beds[i]?.Mix((.231f+.16f*rpm)*clear*pass,.706f+.569f*rpm+.006f*Mathf.Sin(age*1.4f+i),band,dt);
                }
                float weather=ValleyWeather.Storm?.13f:.01f;
                float wind=.06f+weather+.104f*Mathf.InverseLerp(16,82,altitude)+.134f*thrust;
                beds[2]?.Mix(wind*(1-.91f*cabin)*Mathf.InverseLerp(34,13,span),.837f+.35f*thrust,band*1.13f,dt);
                beds[3]?.Mix(.58f*pressure*clear*Mathf.InverseLerp(114,62,span),.84f+.249f*pressure,band,dt);
                beds[4]?.Mix((.078f+.18f*cabin+.07f*thrust)*Mathf.InverseLerp(35,18,span),.864f+.19f*thrust,470,dt);
                beds[5]?.Mix((1-lift)*.53f*clear*pass,1+.08f*shake,band,dt);
                if(age>nextRope&&span<61){
                    nextRope=age+Mathf.Lerp(4.25f,1.86f,thrust)+Mathf.Abs(Mathf.Sin(age*9.75f));
                    int slot=(int)(age*7.14f)%3;
                    PlayAt("hawsers"+slot,new Vector3(Mathf.Sin(age*3)*2.76f,1,Mathf.Cos(age)*4.53f),
                        .163f+shake*.127f,.92f+.12f*Mathf.Sin(age*3));
                }
            }
        }
    }
}
