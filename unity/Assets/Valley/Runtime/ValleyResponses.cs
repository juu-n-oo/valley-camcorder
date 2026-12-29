using UnityEngine;
namespace ValleyCamcorder
{
    public sealed partial class ValleyAudio
    {
        readonly ImpactVoice[] responses=new ImpactVoice[7];
        readonly AudioClip[] hits=new AudioClip[2],rush=new AudioClip[2];
        AudioSource afterShock,rushing;
        AudioClip cinder;
        float nextThreat,nextRing,rushUntil,rushLevel,lastLevel;
        int lastRush,shotContact,heatContact,threats,pressure;
        struct Sizzle { internal ValleyExposure who;internal AudioSource sound; internal float since; }
        readonly Sizzle[] smoulder=new Sizzle[5];
        void PrepareReflex()
        {
            PrepareImpactVoices(responses,"Uniform reaction",88);
            void Load(AudioClip[] bank,string id){
                for(int i=0;i<bank.Length;i++)bank[i]=Resources.Load<AudioClip>("Reflex/"+id+i);
            }
            WarmTakes();Load(hits,"Blunt");Load(rush,"Rush");
            cinder=Resources.Load<AudioClip>("Reflex/Cinder");
            afterShock=Source("Pressure decay");
            afterShock.clip=Resources.Load<AudioClip>("Reflex/After");
            afterShock.priority=66;
            rushing=Source("Close charge intake");
            rushing.priority=80;
            var lpf=rushing.gameObject.AddComponent<AudioLowPassFilter>();
            lpf.cutoffFrequency=3700;lpf.lowpassResonanceQ=.64f;
            for(int i=0;i<smoulder.Length;i++){
                var voice=WorldSource("Fabric embers",Vector3.zero,transform,0);
                voice.loop=true;voice.clip=cinder;voice.priority=114;voice.spatialBlend=1;
                voice.minDistance=1.2f;voice.maxDistance=14;voice.dopplerLevel=0;
                smoulder[i].sound=voice;
            }
        }
        internal string ReflexReport=>$"contacts={shotContact} voices={words} fire={heatContact} pressure={pressure} breath={threats}";
        internal bool PressurePlaying=>afterShock&&afterShock.isPlaying;
        internal bool ReflexChannels=>shotContact>0&&pressure>0&&threats>0&&heatContact>0;
        bool supportReady=>afterShock&&responses[0]!=null;
        internal void FireBed(ValleyExposure who,Vector3 p,bool active)
        {
            if(!listener||!supportReady)return;
            float d2=(p-Ear).sqrMagnitude;
            int free=-1;
            for(int i=0;i<smoulder.Length;i++){
                ref var s=ref smoulder[i];
                if(s.who==who){
                    if(!active||d2>16*16){s.who=null;return;}
                    s.sound.transform.position=p;s.since=Time.time;
                    return;
                }
                if(!s.who&&free<0&&s.sound&&!s.sound.isPlaying)free=i;
            }
            if(!active||free<0||d2>15*15||!cinder)return;
            ref var ember=ref smoulder[free];
            ember.who=who;ember.since=Time.time;
            ember.sound.transform.position=p;
            ember.sound.pitch=.81f+.25f*(float)actionRandom.NextDouble();
            ember.sound.time=.62f*cinder.length*(float)actionRandom.NextDouble();
        }
        void ReflexFade()
        {
            float dt=Time.deltaTime;
            if(dt<=0||!supportReady||!listener)return;
            TrackSpeech();
            for(int i=0;i<smoulder.Length;i++){
                ref var fire=ref smoulder[i];
                if(!fire.sound)continue;
                if(fire.who&&Time.time-fire.since>.65f)fire.who=null;
                if(fire.who||fire.sound.isPlaying)Fade(fire.sound,fire.who?.215f:0,dt*.33f);
            }
            if(rushing.isPlaying){
                float remaining=rushUntil-Time.time;
                // Let the close mic fade up across the first inhale. Clipping
                // this to the next frame made the transition stand out at 30 Hz.
                float attack=Mathf.SmoothStep(0,1,rushing.time/.16f);
                float tail=Mathf.SmoothStep(0,1,remaining/.38f);
                rushing.volume=rushLevel*attack*tail;
                if(remaining<=0)rushing.Stop();
            }
        }
        internal void Pressure(Vector3 at,float radius,bool submerged)
        {
            if(!supportReady||!listener||!afterShock.clip)return;
            float dist=(at-Ear).magnitude,edge=Mathf.Clamp(radius*1.28f,6,17);
            if(dist>=edge)return;
            float level=Mathf.SmoothStep(0,1,1-dist/edge)*(submerged?.22f:.64f);
            if(level<.019f||Time.time<nextRing&&level<lastLevel*1.28f)return;
            afterShock.volume=level;
            afterShock.pitch=.93f+.089f*(float)actionRandom.NextDouble();
            afterShock.PlayDelayed(.041f);pressure++;
            nextRing=Time.time+1.7f;lastLevel=level;
        }
        internal void Alert(ValleyPlayer game)
        {
            Act(game);
            if(!supportReady||!game||!game.BattleLive||game.Staging||game.Underwater||game.Paused||game.Health<1||
               Time.time<nextThreat||ValleyThrown.Live.Count==0)return;
            nextThreat=Time.time+.094f;
            float d2=64;
            foreach(var device in ValleyThrown.Live){
                if(!device||!device.Hostile)continue;
                var sq=(device.transform.position-game.GameCentre).sqrMagnitude;
                if(sq<d2)d2=sq;
            }
            if(d2>=64)return;
            if(FieldUniform.Role==FieldRole.Najin){
                if(d2<37)Remember(Occasion.Flinch,.65f,.075f);
                nextThreat=Time.time+1.44f;
            }else if(AudioSettings.dspTime>=voiceEnd)Intake(d2);
        }
        internal void Intake(float d2)
        {
            if(!supportReady||!rushing||rushing.isPlaying)return;
            lastRush^=1;
            rushing.clip=rush[lastRush];
            if(!rushing.clip)return;
            float stress=Mathf.SmoothStep(0,1,1-Mathf.Sqrt(d2)*.125f);
            rushing.pitch=1.02f+.115f*stress;
            rushLevel=.077f+.101f*stress;
            rushing.volume=0;
            rushing.Play();
            rushUntil=Time.time+Mathf.Min(1.56f,rushing.clip.length/rushing.pitch);
            nextBreath=Mathf.Max(nextBreath,1.3f);
            nextThreat=Time.time+Mathf.Lerp(3.8f,1.59f,stress);threats++;
        }
    }
}
