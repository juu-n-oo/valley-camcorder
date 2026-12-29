using UnityEngine;
namespace ValleyCamcorder {
    public sealed partial class ValleyAudio {
        enum Occasion { Flinch,CloseBlast,Bold,Spent }
        readonly AudioClip[][] acting={new AudioClip[8],new AudioClip[8],new AudioClip[8]};
        readonly int[] lastGesture=new int[3];
        readonly RaycastHit[] hazardHits=new RaycastHit[12];
        float nextGlance,dangerAt,dangerSpeed,strain;
        float lastScare=-100,precedingScare=-100,shakenUntil;
        int dangerBike;
        Vector3 dangerPoint,dangerHeading;
        double nextChatter,voiceEnd;
        float due,expire,intensity;
        Occasion pending;
        int playedGesture,lastSelfRole;
        Occasion lastSelfOccasion;
        private void WarmActing(){
            for(int i=0;i<3;i++)for(int j=0;j<8;j++){
                string path="Reflex/"+(i==0?"Najin":i==1?"Bear":"Rabbit")+"Cue"+j;
                var clip=Resources.Load<AudioClip>(path);
                if(!clip)Debug.LogError("Missing character gesture "+path);
                else if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                acting[i][j]=clip;
            }
        }
        bool Say(Vector3 at,ValleyCharacterDemo actor,Occasion cue,int role,float weight){
            if(!listener||!supportReady||role<0||role>=3)return false;
            double now=AudioSettings.dspTime;
            bool self=!actor;
            if(!self&&(now<nextChatter||actor.Health<=0||actor.Fallen))return false;
            float range=self?13:11;
            float d2=(at-Ear).sqrMagnitude;
            if(d2>=range*range)return false;
            ref var memory=ref(actor?ref actor.spoken:ref mine[role]);
            if(now<memory.until||now<memory.gestureAfter)return false;
            int mark=1<<(int)cue;
            int choice=2*(int)cue;
            if((memory.spokenOnce&mark)==0){
                if((lastGesture[role]&mark)==0)memory.even|=mark;
                memory.spokenOnce|=mark;
            }
            if((memory.even&mark)==0)choice++;
            var clip=acting[role][choice];
            if(!clip)return false;
            float timbre=actor?((actor.GetEntityId().GetHashCode()&63)-31.5f)*.00142f:0;
            float pitch=1+timbre+((float)actionRandom.NextDouble()-.5f)*.019f;
            float gain=(role==0?.326f:role==1?.269f:.306f)*(self?1:.70f);
            var voice=Impact(responses,at,gain*Mathf.Lerp(.52f,1,weight),1.65f,range,pitch,.018f);
            if(!voice)return false;
            for(int i=0;i<responses.Length;i++)if(responses[i].source==voice){
                talking[i]=actor;selfRead[i]=self&&d2<6.25f;break;
            }
            double end=now+.018+clip.length/pitch;
            memory.until=end+.07;
            memory.gestureAfter=end+(self?2.3:6.7);
            memory.even^=mark;
            lastGesture[role]=(lastGesture[role]&~mark)|(choice%2==0?mark:0);
            nextChatter=end+.78;
            playedGesture++;
            if(self){
                lastSelfOccasion=cue;lastSelfRole=role;
                voiceEnd=end;nextBreath=Mathf.Max(nextBreath,(float)(end-now)+.19f);
                if(rushing.isPlaying)rushUntil=Time.time+.095f;
            }
            voice.clip=clip;voice.PlayDelayed(.018f);
            return true;
        }

        internal void Cheek(ValleyPlayer p,ValleyCharacterDemo actor){
            if(!actor||!p||!p.BattleLive||p.Staging||p.Underwater||
                actor.Health<38||actor.Fallen||!listener)return;
            var point=actor.Position+Vector3.up*.88f;
            if((Ear-point).sqrMagnitude>121)return;
            Say(point,actor,Occasion.Bold,actor.Rabbit?2:1,.72f);
        }

        internal void SaddleLift(ValleyPlayer p){
            if(!ReadyForVoice(p)||intensity>.1f||strain>.45f||p.Health<55)return;
            Remember(Occasion.Bold,.64f,.24f);
        }
        internal void Passage(ValleyPlayer p,bool rocket,float strength){
            if(!ReadyForVoice(p))return;
            // A salvo counts as one shock, not one reaction per pellet.
            if(rocket||strength>.72f)
                Remember(rocket?Occasion.CloseBlast:Occasion.Flinch,rocket?.92f:.45f,rocket?.29f:.183f);
        }
        internal void Escaped(ValleyPlayer p,Vector3 center,float radius){
            if(!ReadyForVoice(p))return;
            float distance=Vector3.Distance(center,p.GameCentre);
            if(distance>Mathf.Min(18,radius+6)||distance<.08f)return;
            float power=1-Mathf.InverseLerp(radius*.54f,radius+6,distance);
            if(power>.12f)Remember(Occasion.CloseBlast,.64f+.36f*power,.29f+.24f*power);
        }
        bool ReadyForVoice(ValleyPlayer p)=>listener&&supportReady&&p&&p.Health>0&&p.BattleLive&&
            !p.Staging&&!p.Paused&&!p.Underwater&&!p.Rewinding&&(Ear-p.GameCentre).sqrMagnitude<144;
        void Remember(Occasion what,float weight,float lag){
            if(intensity>0&&Time.time<=expire&&weight<=intensity&&pending!=Occasion.Bold)return;
            due=Time.time+lag;expire=due+2.25f;pending=what;intensity=weight;
            if(what!=Occasion.Bold)strain=Mathf.Min(2.5f,strain+weight*.85f);
            // Speech has its own cooldown. Count distinct close calls even
            // when the time between two audible responses varies. A rocket
            // passing the ear and immediately bursting is one such event.
            if(what==Occasion.CloseBlast&&weight>=.72f&&Time.time-lastScare>=1.25f){
                if(Time.time-precedingScare<=18)shakenUntil=Time.time+6;
                precedingScare=lastScare;
                lastScare=Time.time;
            }
        }
        internal void ClearCloseCalls(){
            intensity=dangerSpeed=strain=0;voiceEnd=0;nextGlance=0;
            lastScare=precedingScare=-100;shakenUntil=0;
            for(int k=0;k<3;k++)mine[k].until=mine[k].gestureAfter=mine[k].nextCry=0;
            for(int k=0;k<selfRead.Length;k++)if(selfRead[k]){
                selfRead[k]=false;if(responses[k]!=null&&responses[k].source)responses[k].source.Stop();
            }
        }

        internal void BodyCheck(ValleyPlayer p,float speed){
            if(speed<1.8f||!ReadyForVoice(p))return;
            // Clear the pending dodge when the body actually made contact.
            nextGlance=Time.time+.36f;
            dangerSpeed=0;
            if(speed>=4.3f)Remember(Occasion.Flinch,Mathf.Clamp01(speed/12),.085f);
        }
        // React after clearing the hazard or braking to a stop before it.
        void DodgeCheck(ValleyPlayer p){
            if(Time.time<nextGlance)return;
            nextGlance=Time.time+.085f;
            var car=p.Car;
            var cycle=p.Bicycle;
            float speed=cycle?cycle.Speed:car?car.Speed:0;
            if(!cycle&&!car){dangerSpeed=0;return;}
            var root=cycle?cycle.transform:car.transform;
            int key=root.GetEntityId().GetHashCode();
            var direction=cycle?cycle.Forward:root.forward;
            var point=root.position+root.up*(cycle?.47f:.67f);
            if(dangerSpeed>0){
                var relative=dangerPoint-point;
                if(key!=dangerBike||Time.time-dangerAt>1.15f)dangerSpeed=0;
                else if((Vector3.Dot(relative,dangerHeading)<-.22f&&relative.sqrMagnitude<12.25f)||
                        (speed<.32f*dangerSpeed&&relative.sqrMagnitude<7)){
                    Remember(Occasion.Flinch,Mathf.Clamp01(dangerSpeed/17),.10f);dangerSpeed=0;
                }
            }
            if(dangerSpeed>0||speed<6||intensity>.4f||strain>2||mine[(int)FieldUniform.Role].gestureAfter>AudioSettings.dspTime+.9)return;
            float reach=Mathf.Min(7.75f,speed*.47f);
            var radius=cycle?.45f:.83f;
            int count=Physics.SphereCastNonAlloc(point,radius,direction,hazardHits,reach,p.interactionMask,QueryTriggerInteraction.Ignore);
            float closest=reach+.01f;
            for(int i=0;i<count;i++){
                var h=hazardHits[i];
                if(h.distance<.01f||h.distance>closest||h.normal.y>.55f||h.transform.IsChildOf(root)||h.transform.IsChildOf(p.transform))continue;
                closest=h.distance;dangerPoint=h.point;dangerAt=Time.time;
                dangerSpeed=speed;dangerHeading=direction;dangerBike=key;
            }
        }

        void Act(ValleyPlayer p){
            if(!ReadyForVoice(p)){
                intensity=dangerSpeed=0;
                return;
            }
            DodgeCheck(p);
            strain=Mathf.MoveTowards(strain,0,Time.deltaTime*.073f);
            int role=(int)FieldUniform.Role;
            double clock=AudioSettings.dspTime;
            if(breath&&clock<voiceEnd)breath.volume=Mathf.MoveTowards(breath.volume,.017f,Time.deltaTime*6);
            if(intensity<=0)return;
            if(Time.time>expire){intensity=0;return;}
            if(Time.time<due||clock<mine[role].until||clock<mine[role].gestureAfter)return;
            // The aftershock is audibly different after repeated stress.
            // A badly hurt soldier never laughs at a near miss.
            bool low=p.Health<=28||strain>1.55f||Time.time<shakenUntil;
            var cue=low?Occasion.Spent:pending;
            if(Say(p.GameCentre,null,cue,role,intensity))intensity=0;
        }
    }
}
