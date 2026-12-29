using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    // --index-review <folder> --campaign 54 --impact-mix --wand-mix
    // No replacement sounds, synthetic fuse clock or direct damage calls.
    internal sealed partial class ValleyCharacterDemo
    {
        internal ValleyThrown ReviewWandThrow(Vector3 aim){
            if(patrolEagle==null)return null;
            var facing=Vector3.ProjectOnPlane(aim-body.position,Vector3.up);
            body.rotation=Quaternion.LookRotation(facing,Vector3.up);
            var chest=(joints[6].position+joints[12].position)*.5f;
            var turn=Quaternion.LookRotation(aim-chest,Vector3.up);
            ThrowPose(Mathf.Min(.05f,Time.deltaTime),chest,turn,aim,Throws==0);
            return explosives!=null&&explosives.Active>0?explosives.Charge(0):null;
        }
    }

    public sealed partial class ValleyAudio
    {
        internal AudioSource ReviewRingSource=>afterShock;
        internal AudioSource ReviewRushSource=>rushing;
        internal int ReviewWandRings=>pressure;
        internal int ReviewWandBreaths=>threats;
        internal AudioSource ReviewWandBlast(){
            foreach(var v in blasts)if(v!=null&&v.source&&v.source.isPlaying)return v.source;
            return null;
        }
    }

    public sealed partial class ValleyTape
    {
        // Keep short PCM windows from the real AudioSources. Their samples
        // already include the runtime pitch, moving source and random take.
        sealed class WandEvent
        {
            internal readonly string label;
            internal float start=-1,until=-1,peak,heard=-1,match,componentRms;
            internal int reads;
            readonly float[] waveform=new float[2048];
            float center;
            internal WandEvent(string name){label=name;}
            internal void Observe(AudioSource source,float seconds,float[] scratch){
                if(!source||!source.isPlaying||source.isVirtual||source.mute)return;
                source.GetOutputData(scratch,0);
                double power=0;
                for(int i=0;i<scratch.Length;i++)power+=scratch[i]*scratch[i];
                float level=(float)Math.Sqrt(power/scratch.Length);
                if(level<.000001f)return;
                if(start<0)start=seconds;
                until=seconds;reads++;
                if(level<=peak)return;
                center=seconds;peak=level;
                Array.Copy(scratch,waveform,waveform.Length);
            }

            // Compare the wave, not just its level, to the listener's recorded
            // PCM. Allow for the audio queue and a partial render block. A
            // sparse pass locates the lag and verifies it with the full-rate signal.
            internal bool Compare(float[] recording,int rate,int lagLimit=int.MaxValue){
                if(start<0||recording.Length<waveform.Length)return false;
                int guess=Mathf.RoundToInt(center*rate)-waveform.Length;
                int lag=Math.Min(rate/8,lagLimit);
                int lo=Math.Max(0,guess-lag),hi=Math.Min(recording.Length-waveform.Length,guess+lag);
                if(lo>hi)return false;
                float Score(int offset,int stride){
                    double xx=0,xy=0,yy=0;
                    for(int i=0;i<waveform.Length;i+=stride){
                        float a=waveform[i],b=recording[offset+i];
                        xx+=a*a;xy+=a*b;yy+=b*b;
                    }
                    return (float)(xy/Math.Sqrt(Math.Max(1e-30,xx*yy)));
                }
                int best=lo;float coarse=-1;
                for(int k=lo;k<=hi;k++){
                    float c=Score(k,6);
                    if(c>coarse){best=k;coarse=c;}
                }
                for(int k=Math.Max(lo,best-4);k<=Math.Min(hi,best+4);k++){
                    float c=Score(k,1);
                    if(c>match){
                        match=c;heard=(k+waveform.Length*.5f)/rate;
                        // RMS of the listener signal projected onto the live
                        // source. A loud, unrelated impact is not its level.
                        double dot=0;
                        for(int i=0;i<waveform.Length;i++)dot+=waveform[i]*recording[k+i];
                        componentRms=(float)(dot/(waveform.Length*peak));
                    }
                }
                return match>=.18f&&peak>.00001f;
            }
        }

        static float[] ReadWandCapture(string file,out int rate){
            rate=0;
            if(!File.Exists(file))return Array.Empty<float>();
            // ValleyMixTap writes a 44-byte PCM16 header even on surround systems.
            var data=File.ReadAllBytes(file);
            if(data.Length<44||BitConverter.ToInt16(data,34)!=16)return Array.Empty<float>();
            int channels=BitConverter.ToUInt16(data,22);
            rate=BitConverter.ToInt32(data,24);
            if(channels<1||rate<1)return Array.Empty<float>();
            int frames=(data.Length-44)/(channels*2);
            var mono=new float[frames];
            for(int frame=0,at=44;frame<frames;frame++){
                int sum=0;
                for(int channel=0;channel<channels;channel++,at+=2)sum+=BitConverter.ToInt16(data,at);
                mono[frame]=sum/(32768f*channels);
            }
            return mono;
        }

        // A dry, level sightline across the listener's field of view. The
        // projectile still determines its own landing, rebounds and damage.
        bool WandLane(out Vector3 enemy,out Vector3 aim){
            Vector3 here=player.transform.position;
            bool Ground(Vector3 at,out Vector3 floor){
                floor=default;
                if(!Physics.Raycast(at+Vector3.up*2.4f,Vector3.down,out var hit,4.8f,
                    player.interactionMask,QueryTriggerInteraction.Ignore))return false;
                floor=hit.point;
                return hit.normal.y>.91f&&Mathf.Abs(floor.y-here.y)<1.1f&&
                    !hit.collider.GetComponentInParent<ValleyFixture>()&&!player.world.Map.RiverAbove(floor);
            }
            enemy=aim=default;
            for(int i=0;i<32;i++){
                var along=Quaternion.Euler(0,(i/2)*22.5f,0)*player.transform.forward;
                var side=Vector3.Cross(Vector3.up,along)*(i%2==0?-1:1);
                if(!Ground(here+along*4.65f,out aim)||!Ground(aim+side*9.6f,out enemy))continue;
                if(Physics.CheckCapsule(enemy+Vector3.up*.34f,enemy+Vector3.up*1.37f,.26f,
                    player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                var from=enemy+Vector3.up*1.24f;
                var to=aim+Vector3.up*.21f;
                if(Physics.Linecast(player.view.transform.position,to,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                Vector3 prev=from;bool clear=true;
                for(int j=1;j<=12;j++){
                    float t=j/12f;
                    var next=Vector3.Lerp(from,to,t)+Vector3.up*(2.7f*t*(1-t));
                    var chord=next-prev;
                    if(Physics.SphereCast(prev,.105f,chord.normalized,out _,chord.magnitude,
                        player.interactionMask,QueryTriggerInteraction.Ignore)){clear=false;break;}
                    prev=next;
                }
                if(clear)return true;
            }
            return false;
        }

        IEnumerator ReviewWandMix(string folder){
            var sound=player.sound;
            var cam=player.view;
            var chimes=ValleyThrowKit.Chimes;
            if(!chimes||!player.BattleLive||!WandLane(out var start,out var target)){
                Debug.LogError($"WAND MIX unavailable clip={chimes!=null} live={player.BattleLive} pass=False");
                Application.Quit(1);yield break;
            }
            // The actual soldier arms, winds up and releases via ThrowPose.
            // Only the decision to attack and the test placement are scripted.
            player.rideControls=default;
            player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            var aim=Vector3.Lerp(target,start,.23f)-player.transform.position;
            player.Warp(player.transform.position,Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg,6);
            var enemy=player.Facilities.CreateAnimationDemo();
            enemy.MatchSlot=1; // First opposing formation slot in a two-team campaign.
            enemy.wallet=new ValleyPlayer.Wallet();
            enemy.BeginPatrol(start,!player.StrategicView.HomeRabbit,player.transform,1);
            enemy.enabled=false;
            enemy.ArmForMatch();
            enemy.Dispatch(target,enemy.MatchSlot);
            Physics.SyncTransforms();
            bool hostile=!player.Allied(enemy);
            var tap=cam.gameObject.AddComponent<ValleyMixTap>();
            tap.StartTap(14);
            double timeout=Time.realtimeSinceStartupAsDouble+4;
            while(tap.Seconds<.48f&&Time.realtimeSinceStartupAsDouble<timeout)yield return null;
            if(!hostile||tap.Seconds<.4f||sound.ReviewWandBlast()||sound.PressurePlaying){
                Debug.LogError($"WAND MIX setup hostile={hostile} mic={tap.Seconds:F3} pressure={sound.PressurePlaying} pass=False");
                Application.Quit(1);yield break;
            }
            int hp=player.Health,rings=sound.ReviewWandRings,breaths=sound.ReviewWandBreaths;
            var first=new WandEvent("warning1");var second=new WandEvent("warning2");
            var gap=new WandEvent("gap");var breathing=new WandEvent("breath");
            var burst=new WandEvent("blast");
            // The loudest pressure-decay block coincides with the initial
            // impact. Sample fixed intervals through the whole ringing tail.
            const float ringSpan=.4f;
            var ringing=new WandEvent[6];
            for(int i=0;i<ringing.Length;i++)ringing[i]=new WandEvent("tinnitus"+(i+1));
            var scratch=new float[2048];
            var timing=new System.Text.StringBuilder("event,recorded_s,dsp_s,game_s,clip_s,fuse_s,distance_m\n");
            double origin=AudioSettings.dspTime;
            float baseGame=Time.time;
            string F(double n)=>n.ToString("0.000000",CultureInfo.InvariantCulture);
            float clipTime=0,left=-1,dist=-1;
            void Mark(string name){
                timing.AppendLine($"{name},{F(tap.Seconds)},{F(AudioSettings.dspTime-origin)},{F(Time.time-baseGame)},{F(clipTime)},{F(left)},{F(dist)}");
            }
            Mark("ready");
            ValleyThrown wand=null;
            AudioSource source=null,blast=null;
            float armed=-1,launched=-1,expired=-1,pressureAt=-1,breathAt=-1;
            float firstGame=-1,flightClock=-1,peakClock=0,range=float.MaxValue;
            int gapFrames=0,starts=0;
            bool live=false,owned=false,moving=false,restarted=false;
            Vector3 launchPoint=default,location=default;
            float lastSample=-1;
            int phase=0;
            timeout=Time.realtimeSinceStartupAsDouble+13;
            while(Time.realtimeSinceStartupAsDouble<timeout){
                // Exactly one cast. The projectile's MonoBehaviour owns the
                // clock, all contacts, the sound source and the explosion.
                if(launched<0||Time.time-firstGame<1.05f){
                    var current=enemy.ReviewWandThrow(target);
                    if(current&&current!=wand){
                        starts++;wand=current;source=current.GetComponent<AudioSource>();
                        if(!source||source.clip!=chimes)break;
                        armed=tap.Seconds;firstGame=Time.time;left=wand.TimeLeft;Mark("armed");
                    }
                }
                if(wand){
                    location=wand.transform.position;
                    dist=Vector3.Distance(cam.transform.position,location);
                    left=wand.TimeLeft;
                    if(ValleyThrown.Live.Contains(wand)){
                        if(!live){
                            live=true;launched=tap.Seconds;owned=wand.Hostile;
                            launchPoint=location;Mark("released");
                        }
                        moving|=(location-launchPoint).sqrMagnitude>9;
                        range=Mathf.Min(range,(player.GameCentre-location).magnitude);
                    }
                }
                if(live&&expired<0&&(!wand||!ValleyThrown.Live.Contains(wand))){
                    expired=tap.Seconds;flightClock=Time.time-firstGame;Mark("detonated");
                }
                if(source&&source.isPlaying&&expired<0){
                    clipTime=(float)source.timeSamples/chimes.frequency;
                    if(clipTime+.13f<peakClock)restarted=true;
                    peakClock=Mathf.Max(peakClock,clipTime);
                    if(phase==0&&clipTime>.045f){Mark("warning1");phase++;}
                    if(phase==1&&clipTime>1.80f){Mark("quiet");phase++;}
                    if(phase==2&&clipTime>2.25f){Mark("warning2");phase++;}
                }
                if(!blast){
                    var active=sound.ReviewWandBlast();
                    if(active){blast=active;Mark("blast-source");}
                }
                if(pressureAt<0&&sound.ReviewWandRings>rings){pressureAt=tap.Seconds;Mark("pressure-queued");}
                if(breathAt<0&&sound.ReviewWandBreaths>breaths){breathAt=tap.Seconds;Mark("intake");}
                float sec=tap.Seconds;
                if(sec>lastSample+.006f){
                    lastSample=sec;
                    // A single 4.080 s recording contains two distinct phrases.
                    // Leave a safety margin on both sides of its quiet gap.
                    if(source&&expired<0){
                        if(clipTime>.045f&&clipTime<1.69f)first.Observe(source,sec,scratch);
                        if(clipTime>1.80f&&clipTime<2.14f){gapFrames++;gap.Observe(source,sec,scratch);}
                        if(clipTime>2.25f&&clipTime<3.9f)second.Observe(source,sec,scratch);
                    }
                    if(live&&expired<0)breathing.Observe(sound.ReviewRushSource,sec,scratch);
                    if(blast&&expired>=0&&sec-expired<1)burst.Observe(blast,sec,scratch);
                    if(pressureAt>=0){
                        int band=Mathf.FloorToInt((sec-pressureAt)/ringSpan)-1;
                        if(band>=0&&band<ringing.Length)ringing[band].Observe(sound.ReviewRingSource,sec,scratch);
                    }
                }
                if(expired>=0&&sec-expired>3.65f)break;
                if(armed<0&&Time.time-baseGame>2.2f)break;
                yield return null;
            }
            Mark("end");
            float recorded=tap.Seconds;
            string wav=Path.Combine(folder,"WandMix.wav");
            bool mixed=tap.HasSignal();
            tap.Flush(wav);Destroy(tap);
            var data=ReadWandCapture(wav,out int rate);
            var signals=new System.Text.StringBuilder("event,first_output_s,last_output_s,windows,max_rms,listener_match_s,correlation,pass\n");
            bool Match(WandEvent e){
                bool good=e.Compare(data,rate);
                signals.AppendLine($"{e.label},{F(e.start)},{F(e.until)},{e.reads},{F(e.peak)},{F(e.heard)},{F(e.match)},{good}");
                Debug.Log($"WAND AUDIO {e.label} source={e.start:F3}..{e.until:F3} windows={e.reads} maxRms={e.peak:F6} listenerAt={e.heard:F3} match={e.match:F3} pass={good}");
                return good;
            }
            bool one=Match(first),two=Match(second),air=Match(breathing),boom=Match(burst);
            AudioSettings.GetDSPBufferSize(out int block,out _);
            var evidence=new System.Text.StringBuilder("event,source_start_s,source_end_s,source_peak_rms,listener_match_s,listener_component_rms,correlation,matched\n");
            int matches=0,observations=0;
            float from=-1,to=-1,loudest=0;
            var values=new float[ringing.Length];
            WandEvent early=null,late=null;
            for(int i=0;i<ringing.Length;i++){
                var part=ringing[i];
                bool valid=part.Compare(data,rate,Math.Max(1,block)*2);
                values[i]=part.match;
                evidence.AppendLine($"{part.label},{F(part.start)},{F(part.until)},{F(part.peak)},{F(part.heard)},{F(part.componentRms)},{F(part.match)},{valid}");
                if(part.start>=0&&from<0)from=part.start;
                to=Mathf.Max(to,part.until);observations+=part.reads;loudest=Mathf.Max(loudest,part.peak);
                if(!valid)continue;
                matches++;early??=part;late=part;
            }
            // The same waveform threshold applies independently to each
            // interval. Reject a single transient or a steady background tone.
            Array.Sort(values);
            float median=(values[2]+values[3])*.5f;
            float span=early==null?0:late.heard-early.heard;
            bool fading=early!=null&&early.peak>2*late.peak&&early.componentRms>2*late.componentRms;
            bool tone=matches>=4&&span>=1&&fading;
            float detected=early?.heard??-1;
            signals.AppendLine($"tinnitus,{F(from)},{F(to)},{observations},{F(loudest)},{F(detected)},{F(median)},{tone}");
            File.WriteAllText(Path.Combine(folder,"WandRinging.csv"),evidence.ToString());
            Debug.Log($"WAND AUDIO tinnitus source={from:F3}..{to:F3} windows={observations} maxRms={loudest:F6} listenerAt={detected:F3} match={median:F3} matched={matches}/{ringing.Length} span={span:F3} fading={fading} pass={tone}");
            bool distinct=gapFrames>=2&&gap.peak<Mathf.Min(first.peak,second.peak)*.38f;
            bool sequence=one&&two&&boom&&distinct&&first.heard<second.heard&&second.heard<burst.heard&&
                first.until<second.start&&second.until<=burst.start&&peakClock>chimes.length-.36f&&!restarted&&phase==3;
            bool shot=starts==1&&enemy.Throws==1&&owned&&moving&&launched>armed&&expired>launched&&
                Mathf.Abs(flightClock-chimes.length)<.23f&&blast&&(blast.transform.position-location).sqrMagnitude<.16f;
            bool response=air&&tone&&breathAt>=launched&&breathAt<expired&&pressureAt>=expired-.08f&&
                pressureAt<expired+.22f&&sound.ReviewWandRings-rings==1&&!sound.PressurePlaying&&range<8&&player.Health<hp;
            bool pass=shot&&mixed&&sequence&&response;
            File.WriteAllText(Path.Combine(folder,"WandTimeline.csv"),timing.ToString());
            File.WriteAllText(Path.Combine(folder,"WandSignals.csv"),signals.ToString());
            Debug.Log($"WAND THROW armed={armed:F3} released={launched:F3} expired={expired:F3} clock={flightClock:F3}/{chimes.length:F3} played={peakClock:F3} gap={gap.peak:F6} distinct={distinct} near={range:F2} throws={enemy.Throws} pass={shot}");
            Debug.Log($"WAND REFLEX breaths={sound.ReviewWandBreaths-breaths} ring={sound.ReviewWandRings-rings} pressure={pressureAt:F3} hp={hp}/{player.Health} pass={response}");
            Debug.Log($"WAND MIX recorded={recorded:F3} rate={rate} signal={mixed} order={sequence} reflex={response} pass={pass}");
            Application.Quit(pass?0:1);
        }
    }
}
