using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        internal CastHistory spoken;
    }

    // The schedule belongs to the speaker. Hash collisions must not silence
    // independent soldiers, and a volley must not make a single soldier a chorus.
    internal struct CastHistory
    {
        internal double until,nextCry,gestureAfter;
        internal int spokenOnce,even;
        internal int soft,loud,hot,bag,notes;
    }

    public sealed partial class ValleyAudio
    {
        readonly AudioClip[][] takes={new AudioClip[8],new AudioClip[8],new AudioClip[8]};
        readonly ValleyCharacterDemo[] talking=new ValleyCharacterDemo[7];
        readonly bool[] selfRead=new bool[7];
        readonly int[] mostRecent=new int[3];
        readonly CastHistory[] mine=new CastHistory[3];
        int words;

        void WarmTakes(){
            WarmActing();
            WarmArrivals();
            for(int i=0;i<takes.Length;i++){
                string who=i==0?"Najin":i==1?"":"Rabbit";
                for(int n=0;n<8;n++){
                    string id=who+(n<6?"Check"+n:"Heat"+(n-6));
                    var clip=Resources.Load<AudioClip>("Reflex/"+id);
                    if(!clip){Debug.LogError("Missing ADR "+id);continue;}
                    if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                    takes[i][n]=clip;
                }
            }
        }
        int ReadNext(ref CastHistory memory,int role,int line){
            if(line==0){
                int mask=memory.bag==0?15:memory.bag;
                int options=mask&~((1<<memory.soft)>>1)&~((1<<mostRecent[role])>>1);
                if(options==0)options=mask&~(1<<memory.soft>>1);
                if(options==0)options=mask;
                int k=actionRandom.Next(4);
                while((options&(1<<k))==0)k=(k+1)&3;
                memory.bag=mask&~(1<<k);
                memory.soft=k+1;
                return k;
            }
            ref int last=ref (line==2?ref memory.hot:ref memory.loud);
            int first=line==2?6:4;
            int pick=last!=0?1-(last-1):actionRandom.Next(2);
            if(last==0&&mostRecent[role]==first+pick+1)pick=1-pick;
            last=pick+1;
            return first+pick;
        }
        internal void Reaction(Vector3 at,ValleyCharacterDemo actor,float force,bool burning=false){
            int role=actor?(int)(actor.Rabbit?FieldRole.Rabbit:FieldRole.Bear):(int)FieldUniform.Role;
            ReadCue(at,actor,force,burning,role);
        }
        void ReadCue(Vector3 at,ValleyCharacterDemo actor,float force,bool burning,int role)
        {
            if(!listener||!supportReady||!(force>0))return;
            float d2=(Ear-at).sqrMagnitude;
            if(d2>24*24)return;
            if(!burning&&d2<17*17){
                var punch=Impact(impacts,at,Mathf.Lerp(.158f,.374f,force/30),1.25f,17,.93f+.09f*(float)actionRandom.NextDouble());
                if(punch){punch.clip=hits[actionRandom.Next(hits.Length)];punch.Play();shotContact++;}
            }
            float range=burning?24:16;
            if(d2>=range*range)return;
            ref var state=ref (actor?ref actor.spoken:ref mine[role]);
            double now=AudioSettings.dspTime;
            if(burning?now<state.nextCry:now<state.until)return;
            // A fire can start immediately after a hit. Preserve the vowel
            // tail and queue a single cry after it rather than cutting it.
            float delay=Mathf.Max(.075f+.056f*(float)actionRandom.NextDouble(),(float)(state.until-now));
            int line=burning?2:force>=24?1:0;
            float color=actor?((actor.GetEntityId().GetHashCode()&63)-31.5f)*.00155f:0;
            float pitch=1+color+((float)actionRandom.NextDouble()-.5f)*.032f;
            float level=(burning?.338f:line==1?.362f:.319f)*(actor?.88f:1)*(role==2?1.29f:1);
            var voice=Impact(responses,at,level,1.25f,range,pitch,delay);
            if(!voice)return;
            int pick=ReadNext(ref state,role,line);
            var sample=takes[role][pick];
            if(!sample)return;
            mostRecent[role]=pick+1;words++;
            state.notes++;
            state.until=now+delay+sample.length/pitch+(burning?.33f:.10f);
            if(burning){state.nextCry=state.until+1.3;heatContact++;}
            if(!actor){
                voiceEnd=state.until;
                nextBreath=Mathf.Max(nextBreath,(float)(state.until-now));
                if(pending==Occasion.Bold)intensity=0;
                if(!burning&&force>=24)Remember(Occasion.Spent,.85f,.77f);
            }
            for(int i=0;i<responses.Length;i++)if(responses[i].source==voice){
                talking[i]=actor;
                selfRead[i]=!actor&&d2<2.7f*2.7f;
                break;
            }
            voice.clip=sample;
            voice.PlayDelayed(delay);
        }
        void TrackSpeech(){
            for(int i=0;i<responses.Length;i++){
                var who=talking[i];
                if(!who&&!selfRead[i])continue;
                var speaker=responses[i].source;
                if(!speaker.isPlaying&&AudioSettings.dspTime>responses[i].ready){
                    talking[i]=null;selfRead[i]=false;continue;
                }
                Vector3 dest=who?who.Position+Vector3.up*.84f:listener.position;
                if((dest-speaker.transform.position).sqrMagnitude<36)speaker.transform.position=dest;
            }
        }
    }
}
