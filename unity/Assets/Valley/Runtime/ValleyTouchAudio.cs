using UnityEngine;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    // Local close-mic layers only. NPCs keep spatialized action/body voices.
    // All samples are preloaded by ValleyAudio; no runtime synthesis or path creation.
    internal sealed class ValleyTouchAudio
    {
        internal static readonly string[] Layer={"Transient","Body","Foley","Material","Impact","Tail","Secondary"};
        internal enum Event {
            None,HandContact,GripStart,GripRelease,ComponentDetach,ComponentMove,ComponentContact,
            ComponentSeat,MechanicalClick,SecondaryImpact,Regrip,ReloadCommit,ReloadComplete,
            EquipComplete,InspectionComplete,ServiceInterrupted,Empty,LastRound
        }
        internal Event LastEvent {get;private set;}
        internal int Serial {get;private set;}
        internal int Stolen {get;private set;}
        internal bool Trace;
        internal float Timeline;
        internal System.Action<int,Event> ReviewEvent;
        internal void Mark(int slot, Event marker){
            LastEvent=marker;
            Serial++;
            ReviewEvent?.Invoke(slot,marker);
            if(Trace) Debug.Log($"HAND-EVENT seq={Serial} id={slot} t={Timeline:F4} kind={marker} played={Played}");
        }
        enum Part { Plastic,Timber,Alloy,Drum,Key,Seat,Empty,Charm,Case,Palm,Cloth,Lift,Tape,Shade,Court }
        readonly AudioClip[] clips=new AudioClip[30];
        readonly AudioSource[] bank=new AudioSource[10];
        readonly byte[] counter=new byte[15];
        readonly AudioClip[] recent=new AudioClip[Layer.Length];
        int cursor;
        internal readonly float[] levels={1,1,1,1,1,1,1};
        internal readonly bool[] mute=new bool[Layer.Length];
        internal bool Scrubbing;
        internal string Latest,Mechanical;
        internal int Played,Missing;
        internal int Loaded {get;private set;}
        internal void Prepare(Transform host,Dictionary<string,AudioClip> library){
            for(int i=0;i<clips.Length;i++){
                string key="Touch"+(Part)(i/2)+(i&1);
                if(library.TryGetValue(key,out clips[i]))Loaded++;
            }
            for(int i=0;i<bank.Length;i++){
                var go=new GameObject("Handling "+i);
                go.transform.SetParent(host,false);
                var voice=bank[i]=go.AddComponent<AudioSource>();
                voice.playOnAwake=false;ValleyAudio.NearMic(voice);voice.priority=104;
            }
        }
        internal float Register(int layer,AudioClip clip,string key){
            recent[layer]=clip;
            if(layer<=1)Mechanical=key;
            return Scrubbing||mute[layer]?0:levels[layer];
        }
        internal AudioSource Audition(int layer){
            if(Scrubbing||mute[layer]||levels[layer]<=0||!recent[layer]||!bank[0])return null;
            var v=Reserve();if(!v||!v.isActiveAndEnabled)return null;
            v.clip=recent[layer];v.pitch=1;v.volume=.54f*levels[layer];v.Play();
            return v;
        }
        internal string Sample(int layer)=>recent[layer]?recent[layer].name:"-";
        // Prefer an idle voice. Under sustained fire protect the attack and
        // replace the least audible, furthest advanced texture or ambience.
        AudioSource Reserve(){
            int chosen=cursor%bank.Length;
            float quiet=float.PositiveInfinity;
            for(int k=0;k<bank.Length;k++){
                int index=(cursor+k)%bank.Length;
                var voice=bank[index];
                if(!voice||!voice.isActiveAndEnabled)continue;
                if(!voice.isPlaying){cursor=(index+1)%bank.Length;return voice;}
                float remaining=voice.clip?Mathf.Clamp01(1-voice.time/Mathf.Max(.01f,voice.clip.length)):0;
                float score=voice.volume*(.08f+remaining);
                if(score<quiet){chosen=index;quiet=score;}
            }
            cursor=(chosen+1)%bank.Length;
            if(bank[chosen]&&bank[chosen].isPlaying){bank[chosen].Stop();Stolen++;}
            return bank[chosen];
        }
        void Add(int layer,Part part,float rate,float volume){
            int index=(int)part;
            int take=counter[index]++&1;
            var clip=clips[index*2+take];
            if(!clip){Missing++;return;}
            // Reduced ringing leaves more transient headroom in held metal.
            float trim=part switch {
                Part.Charm=>1.46f, Part.Alloy=>1.13f, Part.Key=>.86f,
                Part.Drum=>1.22f, Part.Empty=>1.28f, Part.Case=>1.29f,
                _=>1f
            };
            float gain=Register(layer,clip,null)*volume*trim;
            if(gain<=0)return;
            var v=Reserve();
            if(!v||!v.isActiveAndEnabled)return;
            v.clip=clip;
            v.pitch=rate*(take==0?1.018f:.984f);
            v.volume=gain*(take==0?.975f:1.022f);
            v.Play();
            Played++;
        }
        internal void Cue(int slot,string key,bool covered=false,bool last=false){
            if(slot<=0||!bank[0])return;
            var action=key switch{
                "Lift"=>Event.GripStart,"Catch"=>Event.EquipComplete,"Tap"=>Event.HandContact,
                "Stow"=>Event.GripRelease,"Dry"=>Event.Empty,"Return"=>Event.Regrip,
                "release" or "Latch" or "latch" or "SlideOut" or "smg-latch" or "throw"=>Event.ComponentDetach,
                "Seat" or "seat" or "Strip"=>Event.ComponentSeat,
                "Single" or "Vent" or "Shot"=>last?Event.LastRound:Event.MechanicalClick,
                "Spill" or "Settle" or "Jostle"=>Event.SecondaryImpact,
                "power" or "Rack" or "Index"=>Event.MechanicalClick,
                "Press"=>Event.ComponentContact,
                _=>Event.ComponentMove
            };
            Mark(slot,action);
            Latest=key;
            if(Scrubbing)return;
            var model=ValleyEquipment.Phrase(slot);
            float rate=Mathf.Clamp(1.2f-.225f*model.mass+.013f*(slot%5),.81f,1.18f);
            var material=slot switch{
                1 or 2 or 3 or 7 or 22 or 25 or 30 or 31 or 32=>Part.Plastic,
                13 or 14 or 15 or 19 or 24 or 33=>Part.Timber,
                5 or 10 or 11 or 18 or 20 or 23 or 26 or 28=>Part.Drum,
                _=>Part.Alloy
            };
            switch(key){
                case "Press":
                    Add(2,Part.Palm,rate,.059f);Add(3,material,rate*.95f,.08f);break;
                case "Return":
                    Add(2,Part.Cloth,rate,.062f);Add(3,Part.Palm,rate,.081f);break;
                case "Jostle":
                    Add(6,Part.Charm,rate*.93f,.054f);Add(3,Part.Plastic,rate,.047f);break;
                case "Settle":
                    Add(6,slot<=5?Part.Tape:Part.Charm,rate,.043f+.036f*model.mass);break;
                case "Lift":
                    Add(2,Part.Lift,rate,.121f);Add(3,Part.Cloth,rate,.103f);break;
                case "Catch":
                    Add(2,Part.Palm,rate,.11f);Add(3,material,rate,.20f);break;
                case "Stow":
                    Add(2,Part.Cloth,rate*.91f,.128f);Add(3,Part.Drum,rate,.155f);break;
                case "Tap":
                    Add(2,slot<=5?Part.Tape:Part.Palm,rate,.062f);Add(3,material,rate*1.08f,.26f);break;
                case "Turn":
                    Add(2,Part.Palm,rate,.093f);Add(6,slot<=5?Part.Tape:Part.Charm,rate,.122f);break;
                case "Dry":
                    Add(4,Part.Key,rate,.31f);Add(3,Part.Empty,rate,.19f);break;
                case "release":case "smg-latch":case "Latch":case "LiftBolt":case "power":case "latch":
                    Add(4,Part.Key,rate,.163f);break;
                case "Seat":case "seat":case "Strip":
                    Add(3,material,rate*.86f,.16f);Add(4,Part.Seat,rate,.24f);break;
                case "Fabric":case "throw":case "pocket":case "discard":case "SlideOut":
                    Add(2,Part.Cloth,rate,.092f);break;
                case "Rack":case "Pump":case "Eject":case "slide":
                    Add(4,Part.Key,rate*.89f,.158f);Add(3,material,rate*.96f,.109f);break;
                case "Spill":
                    Add(6,Part.Case,rate,.23f);break;
                case "Single":case "Vent":case "Shot":
                    Add(4,last?Part.Empty:Part.Key,rate,last?.31f:.142f);
                    if(slot<6||slot is 8 or 10 or 11 or 18 or 25 or 29)
                        Add(3,material,rate,.144f);
                    Add(5,covered?Part.Shade:Part.Court,rate,covered?.143f:.086f);
                    break;
            }
        }
    }
}