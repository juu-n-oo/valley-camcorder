using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    // Only attached for the isolated revolver recording. Confirm the mixer
    // actually emitted nonzero samples rather than just counting requests.
    internal sealed class ValleyBrassMonitor : MonoBehaviour
    {
        int armed;
        internal int rings,landings;
        internal void Arm(bool ground)=>System.Threading.Volatile.Write(ref armed,ground?2:1);
        void OnAudioFilterRead(float[] data,int channels){
            int kind=System.Threading.Volatile.Read(ref armed);
            if(kind==0)return;
            for(int i=0;i<data.Length;i++){
                if(data[i]>=-.0001f&&data[i]<=.0001f)continue;
                if(System.Threading.Interlocked.CompareExchange(ref armed,0,kind)!=kind)return;
                if(kind==1)System.Threading.Interlocked.Increment(ref rings);
                else System.Threading.Interlocked.Increment(ref landings);
                return;
            }
        }
    }
    public sealed partial class ValleyTape
    {
        // --impact-mix --jet-listen exercises the production jet loop without spawning damage.
        IEnumerator ReviewJetMix(string folder,bool impactsPassed){
            var cam=player.view;
            var sound=player.sound;
            var tap=cam.gameObject.AddComponent<ValleyMixTap>();
            tap.StartTap(8);
            var jet=new GameObject("Jet mix probe").AddComponent<AudioSource>();
            jet.transform.SetParent(cam.transform,false);
            sound.SetJetSource(jet);
            bool valid=jet.clip&&jet.loop;
            yield return new WaitForSecondsRealtime(.2f);
            for(int i=0;i<2;i++){
                jet.transform.localPosition=i==0?new Vector3(-1,-.2f,2):new Vector3(6,0,8);
                sound.StartJet(jet);
                float start=Time.realtimeSinceStartup;
                float duration=i==0?3.45f:.68f;
                bool sustained=false;
                while(true){
                    float elapsed=Time.realtimeSinceStartup-start;
                    if(elapsed>=duration+.65f)break;
                    ValleyAudio.MixJet(jet,Mathf.Max(0,elapsed-duration),elapsed,Time.unscaledDeltaTime);
                    if(elapsed>duration*.8f&&elapsed<duration&&jet.isPlaying&&jet.volume>.7f)sustained=true;
                    yield return null;
                }
                valid&=sustained&&!jet.isPlaying&&jet.volume==0;
                Debug.Log($"JET MIX burst={i} sustained={sustained} stopped={!jet.isPlaying} volume={jet.volume:F3}");
            }
            tap.Flush(Path.Combine(folder,"JetMix.wav"));
            valid&=tap.Seconds>5&&tap.HasSignal();
            Debug.Log($"JET MIX seconds={tap.Seconds:F2} pass={valid}");
            Destroy(jet.gameObject);Destroy(tap);
            Application.Quit(impactsPassed&&valid?0:1);
        }
        // Explicit --index-review <folder> --arms-review --weapon-mix only.
        // Capture the game listener in real time, one file per action.
        IEnumerator ReviewWeaponMix(string folder)
        {
            player.valleyPopulation=0;
            player.enabled=false;
            player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            var args=System.Environment.GetCommandLineArgs();
            int first=System.Array.IndexOf(args,"--weapon-slot"),selected=0;
            if(first>=0&&(first+1>=args.Length||!int.TryParse(args[first+1],out selected)||
                !ValleyEagle.IsFirearm(selected))){
                Debug.LogError("WEAPON MIX invalid slot");Application.Quit(1);yield break;
            }
            var cam=player.view;
            var listener=cam.GetComponent<AudioListener>();
            if(!listener||!listener.isActiveAndEnabled||AudioListener.pause){
                Debug.LogError("WEAPON MIX listener not active");Application.Quit(1);yield break;
            }
            var gear=player.Equipment;
            bool pass=true;
            int files=0;
            // A/B only the acoustic switch, holding scene, player and controls constant.
            bool compare=System.Array.IndexOf(args,"--rifle-compare")>=0;
            bool pistolTest=System.Array.IndexOf(args,"--sidearm-audio")>=0;
            bool service=BattleRules.Has("--service-mix");
            int[] ids=service?new[]{ValleyEagle.FN2000,ValleyEagle.SCAR,ValleyEagle.MP7,ValleyEagle.TEC9}:
                compare?new[]{20,22,23,20,22,23}:pistolTest?new[]{6,7,9,10,11,21,24}:null;
            if(service&&(pistolTest||compare||selected!=0)){
                Debug.LogError("Use --service-mix on its own.");Application.Quit(1);yield break;
            }
            if(pistolTest&&(compare||selected!=0)){
                Debug.LogError("Sidearm mix requires its own comparison pass.");Application.Quit(1);yield break;
            }
            if(compare&&selected!=0){Debug.LogError("Use --rifle-compare without --weapon-slot");Application.Quit(1);yield break;}
            if(selected==8)player.sound.ReviewBrassPlayback();
            bool listen=System.Array.IndexOf(args,"--handling-listen")>=0;
            if(listen&&(selected==0||compare||pistolTest)){
                Debug.LogError("HANDLING MIX requires --weapon-slot and a standalone pass");
                Application.Quit(1);yield break;
            }
            if(listen)player.sound.Touch.Trace=true;
            for(int index=0;index<(ids!=null?ids.Length:ValleyEagle.LastField-5);index++){
                int id=ids!=null?ids[index]:index+6;
                if(!ValleyEagle.IsFirearm(id)||(selected!=0&&selected!=id))continue;
                if(compare)player.sound.ReviewRifleShelter=index>=3;
                player.gadgets[1]=id;
                gear.Select(id);
                var gun=gear.eagle;
                gun.Reset();
                // Finish drawing before the report. Do not include the previous cue.
                for(int frame=0;frame<36;frame++){
                    player.ReviewEndurance();
                    player.Step(.03f,new ValleyPlayer.Controls{slot=frame==0?id:0});
                }
                yield return new WaitForSecondsRealtime(.65f);
                if(listen){
                    var contact=player.sound.Touch;
                    var live=cam.gameObject.AddComponent<ValleyMixTap>();
                    live.StartTap(11);
                    int beforeCues=contact.Played,lost=contact.Missing;
                    float start=contact.Timeline;
                    yield return new WaitForSecondsRealtime(.09f);
                    player.BenchBegin(id);
                    gear.FirstLiftAgain(id);
                    float elapsed=0;
                    bool began=false,visible=false;
                    int cue=contact.Serial;
                    double dsp=AudioSettings.dspTime;
                    while(elapsed<ValleyEquipment.Phrase(id).length+1.6f){
                        float step=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.06f);
                        bool begin=!began&&elapsed>=.92f;
                        player.ReviewEndurance();
                        player.Step(step,new ValleyPlayer.Controls{slot=elapsed==0?id:0,examine=begin});
                        began|=begin;visible|=gear.Observing;
                        if(contact.Serial!=cue){
                            Debug.Log($"HAND-SYNC id={id} seq={contact.Serial} frame={Time.frameCount} t={contact.Timeline-start:F4} dsp={AudioSettings.dspTime-dsp:F4} sample={live.Seconds:F4} event={contact.LastEvent} played={contact.Played-beforeCues}");
                            cue=contact.Serial;
                        }
                        elapsed+=step;
                        yield return null;
                    }
                    yield return new WaitForSecondsRealtime(.24f);
                    var seconds=live.Seconds;
                    live.Flush(Path.Combine(folder,$"Gun{id:D2}-Handling.wav"));
                    bool heard=live.HasSignal();
                    bool done=visible&&!gear.Observing&&contact.LastEvent==ValleyTouchAudio.Event.InspectionComplete;
                    bool valid=heard&&done&&contact.Missing==lost&&contact.Played-beforeCues>=10&&gear.Ammo==gear.Capacity;
                    Debug.Log($"HANDLING MIX id={id} visible={visible} done={done} seconds={seconds:F3} layers={contact.Played-beforeCues} heard={heard} pass={valid}");
                    pass&=valid;
                    if(live.written>0)files++;
                    Destroy(live);
                    yield return null;
                }
                // The normal post-burst reload intentionally leaves a round.
                // Start a separate empty action to exercise the live rack cue.
                int stages=pistolTest?4:gun.BeltFed||gun.ServiceGun||compare&&index<3?3:2;
                int firedHulls=0;
                for(int stage=0;stage<stages;stage++){
                    bool reload=pistolTest?(stage&1)!=0:stage>0,empty=pistolTest?stage>=2:stage==2;
                    if(pistolTest&&stage==2)gun.ammo=1;
                    int endCount=gun.EndReports,rackCount=gun.EmptyLocks;
                    int racks=player.sound.ReviewRifleRacks;
                    int rings=player.sound.BrassRings,landings=player.sound.BrassLandings,drops=player.sound.BrassDrops;
                    if(empty&&!pistolTest)gun.ammo=0;
                    var tap=cam.gameObject.AddComponent<ValleyMixTap>();
                    tap.StartTap(gun.BeltFed?14:reload?9:4);
                    yield return new WaitForSecondsRealtime(.085f);
                    int before=gun.ammo,count=gun.shots,hulls=gun.HullsEjected;
                    int shellHit=gun.HullContacts,bounced=gun.HullRebounds,foley=player.sound.HullCues,rolls=player.sound.HullRollCues;
                    bool started=false;
                    float t=0,worstMs=0,atWorst=0;
                    double previousFrame=Time.realtimeSinceStartupAsDouble;
                    for(int frame=0;t<(reload&&gun.BeltFed?12f:reload?7f:2.12f);frame++){
                        float dt=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.05f);
                        player.ReviewEndurance();
                        player.Step(dt,new ValleyPlayer.Controls{
                            trigger=!reload&&frame==0,triggerHeld=!reload&&gun.Automatic&&t<(gun.BeltFed?.80f:gun.ServiceGun?.64f:.24f)&&(!pistolTest||!empty),
                            reload=reload&&frame==0});
                        t+=dt;
                        yield return null;
                        double now=Time.realtimeSinceStartupAsDouble;
                        float ms=(float)((now-previousFrame)*1000);
                        if(ms>worstMs){worstMs=ms;atWorst=t;}
                        previousFrame=now;
                        started|=gun.reload>0;
                        if(reload&&started&&gun.reload==0&&gun.kick<=0)break;
                    }
                    yield return new WaitForSecondsRealtime(.43f);
                    string name=$"Gun{id:D2}-"+(reload?"Reload":"Fire");
                    if(compare)name+=empty?"-Empty":index<3?"-Open":"-Covered";
                    if((gun.BeltFed||gun.ServiceGun)&&empty)name+="-Empty";
                    if(pistolTest)name+=empty?"-Last":"-Regular";
                    // The mixer keeps running while Flush writes. Sample BEFORE
                    // disk IO to match the exported clip rather than disk speed.
                    float recorded=tap.Seconds;
                    tap.Flush(Path.Combine(folder,name+".wav"));
                    bool action=reload?started&&gun.ammo>before:gun.shots>count&&gun.ammo<before;
                    bool signal=tap.HasSignal();
                    bool ok=action&&signal&&recorded>.4f;
                    if(pistolTest){
                        int end=gun.EndReports-endCount,locks=gun.EmptyLocks-rackCount;
                        bool dedicated=id is 6 or 9;
                        bool last=end==(dedicated&&empty&&!reload?1:0);
                        if(empty)last&=reload?before==0:before==1&&gun.ammo==0&&gun.shots-count==1;
                        if(dedicated)last&=locks==(empty&&reload?1:0);
                        ok&=last;
                        Debug.Log($"SLIDE MIX clip={name} end={end} locks={locks} pass={last}");
                    }
                    if(gun.ServiceGun){
                        int spent=gun.shots-count;
                        int expected=reload?0:id==ValleyEagle.FN2000?Mathf.Max(0,spent-4):spent;
                        bool valid=gun.HullsEjected-hulls==expected&&(reload?gun.ammo==gun.Capacity:
                            gun.Automatic?spent>5:spent==1);
                        Debug.Log($"CASE MIX clip={name} opened={started} ejected={gun.HullsEjected-hulls} expected={expected} pass={valid}");
                        ok&=valid;
                    }
                    if(gun.Shotgun){
                        // The break-action holds its fired hulls until opened.
                        // A pump or self-loader ejects during the preceding shot.
                        if(!reload)firedHulls=gun.shots-count;
                        int expected=gun.M30==reload?firedHulls:0;
                        int ejected=gun.HullsEjected-hulls;
                        Debug.Log($"HULL MIX clip={name} ejected={ejected} expected={expected} pass={ejected==expected}");
                        ok&=ejected==expected;
                        if(!reload&&id!=15){
                            shellHit=gun.HullContacts-shellHit;bounced=gun.HullRebounds-bounced;
                            foley=player.sound.HullCues-foley;rolls=player.sound.HullRollCues-rolls;
                            bool landed=shellHit==ejected&&shellHit>0&&foley==shellHit;
                            Debug.Log($"HULL LAND clip={name} hits={shellHit} rebounds={bounced} sounds={foley}/{rolls} pass={landed}");
                            ok&=landed;
                        }
                    }
                    if(selected==8){
                        player.sound.ReadBrassPlayback(out int heardRings,out int heardLandings);
                        rings=player.sound.BrassRings-rings;landings=player.sound.BrassLandings-landings;
                        drops=player.sound.BrassDrops-drops;
                        bool brass=rings==(reload?3:0)&&(reload?landings>0:landings==0)&&
                            heardRings==rings&&heardLandings==landings&&drops==0;
                        Debug.Log($"BRASS MIX clip={name} rendered={heardRings}/{rings} landed={heardLandings}/{landings} drops={drops} pass={brass}");
                        ok&=brass;
                    }
                    if(compare){
                        // A world stall can still emit all the right cues but
                        // stretch magazine insertion into several seconds of silence.
                        float drift=recorded-(.085f+t+.43f);
                        bool timely=Mathf.Abs(drift)<=.25f&&worstMs<250;
                        Debug.Log($"RIFLE TIME clip={name} delta={drift:F3} worstMs={worstMs:F1} at={atWorst:F3} timely={timely}");
                        ok&=timely;
                        int played=player.sound.ReviewRifleRacks-racks;
                        ok&=played==(empty?1:0)&&(!empty||before==0);
                        Debug.Log($"RIFLE RACK clip={name} events={played} empty={empty}");
                    }
                    Debug.Log($"WEAPON MIX clip={name} seconds={recorded:F3} shots={gun.shots-count} ammo={before}->{gun.ammo} signal={signal} pass={ok}");
                    pass&=ok;
                    if(tap.written>0)files++;
                    Destroy(tap);
                    yield return null;
                }
            }
            if(pistolTest)pass&=files==28;
            if(service)pass&=files==12;
            if(ValleyEagle.IsBeltGun(selected)||ValleyEagle.IsServiceGun(selected))pass&=files==(listen?4:3);
            if(selected!=0)pass&=files>0;
            if(compare){player.sound.ReviewRifleShelter=null;pass&=files==15;}
            Debug.Log($"WEAPON MIX files={files} pass={pass}");
            Application.Quit(pass?0:1);
        }
    }
}
