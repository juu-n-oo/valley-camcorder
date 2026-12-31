using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyAudio
    {
        // Separate from the body/fragment pool. A delayed impact in another
        // street must not consume the last voice available to the driver's gun.
        readonly ImpactVoice[] reports=new ImpactVoice[8];
        AudioClip hunterA,hunterB,distantCharge;
        int hunterCycle;
        static readonly bool trackReports=BattleRules.Has("--report-audit");
        void PrepareReports(){
            PrepareImpactVoices(reports,"Pressure",44);
            AudioClip Read(string file){
                var clip=Resources.Load<AudioClip>("HouseArmor/"+file);
                if(clip&&clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                return clip;
            }
            hunterA=Read("HunterA");hunterB=Read("HunterB");distantCharge=Read("FarPressure");
        }
        internal void HunterReport(Vector3 source)=>ReportAt(source,5.4f,true,false);
        internal void SurfaceReport(Vector3 source,float radius,bool wreck)=>ReportAt(source,radius,false,wreck);
        void ReportAt(Vector3 source,float radius,bool hunter,bool wreck){
            if(!listener)return;
            float distance=Vector3.Distance(source,Ear);
            float range=Mathf.Lerp(210,318,Mathf.InverseLerp(3.8f,10,radius));
            if(distance>=range)return;
            // Use the active microphone including its height. The bright
            // debris and short crack give way to one delayed low transient.
            float far=Mathf.SmoothStep(0,1,Mathf.InverseLerp(20,62,distance));
            bool pressure=radius>=3.9f&&distantCharge;
            if(!pressure)far=0;
            if(hunter&&hunterA&&hunterB){
                if(far<1)PlayReport((hunterCycle++&1)==0?hunterA:hunterB,source,distance,
                    (1-far)*.94f,.97f+.064f*(float)actionRandom.NextDouble(),range,false);
            }else if(far<1)WorldCue(wreck?"wreck":"blast",source,1-far);
            if(far>0)PlayReport(distantCharge,source,distance,far*Mathf.Lerp(.74f,1,Mathf.InverseLerp(4,9,radius)),
                (hunter?1.08f:1.02f)-.16f*Mathf.InverseLerp(35,range,distance)+.038f*(float)actionRandom.NextDouble(),range,true);
        }
        void PlayReport(AudioClip clip,Vector3 source,float distance,float level,float rate,float range,bool far){
            float delay=Mathf.Max(0,distance-3)/343f;
            var voice=Impact(reports,source,level,3,range,rate,delay);
            if(!voice)return;
            voice.clip=clip;voice.spread=far?39:19;
            if(delay<.012f)voice.Play();else voice.PlayDelayed(delay);
            if(trackReports)Debug.Log($"FIELD REPORT clip={clip.name} distance={distance:F2} delay={delay:F3} level={voice.volume:F3} rate={rate:F2} range={range:F0}");
        }
    }
}
