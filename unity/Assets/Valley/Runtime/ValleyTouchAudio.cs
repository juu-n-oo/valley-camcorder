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
        enum Part { Plastic,Timber,Alloy,Drum,Key,Seat,Empty,Charm,Case,Palm,Cloth,Lift,Tape,Shade,Court,Stock,Buffer,Rattle,Axles,Runner,Marbles,Count }
        // Dense pairs follow the base foley. The gaps in the equipment
        // catalogue are intentional. No resource lookup in a live event.
        const int ReturnCount=26;
        internal const int SampleCount=2*((int)Part.Count+ReturnCount);
        static int ReturnIndex(int slot)=>slot switch{
            ValleyEagle.FN2000=>25-4, ValleyEagle.SCAR=>18-4, ValleyEagle.MP7=>21-4, ValleyEagle.TEC9=>11-2,
            ValleyEagle.G11=>20-4,ValleyEagle.FFAR=>25-4,ValleyEagle.Model700=>29-4,
            >=1 and <=3=>slot-1, >=5 and <=15=>slot-2, >=18 and <=29=>slot-4, ValleyEagle.M60=>18-4, ValleyEagle.Pecheneg=>24-4, _=>-1
        };
        readonly AudioClip[] clips=new AudioClip[SampleCount];
        // Reserve a small independent tail pool. A draw, catch, dry click
        // and report can all land in one mixer buffer during a rapid switch.
        // Their priority must not suppress the next prop's return transient.
        const int GeneralVoices=10,ReturnVoices=4;
        readonly AudioSource[] bank=new AudioSource[GeneralVoices+ReturnVoices];
        readonly byte[] counter=new byte[SampleCount/2];
        readonly AudioClip[] recent=new AudioClip[Layer.Length];
        int cursor;
        internal readonly float[] levels={1,1,1,1,1,1,1};
        internal readonly bool[] mute=new bool[Layer.Length];
        internal bool Scrubbing;
        internal string Latest,Mechanical;
        internal int Played,Missing;
        internal int Loaded {get;private set;}
        internal void Prepare(Transform host,Dictionary<string,AudioClip> library){
            for(int i=0;i<2*(int)Part.Count;i++){
                string key="Touch"+(Part)(i/2)+(i&1);
                if(library.TryGetValue(key,out clips[i]))Loaded++;
            }
            for(int slot=1;slot<=29;slot++){
                int model=ReturnIndex(slot);
                if(model<0)continue;
                int index=2*((int)Part.Count+model);
                for(int take=0;take<2;take++){
                    string key="TouchReturn"+slot.ToString("D2")+take;
                    if(library.TryGetValue(key,out clips[index+take]))Loaded++;
                }
            }
            for(int i=0;i<bank.Length;i++){
                var go=new GameObject("Handling "+i);
                go.transform.SetParent(host,false);
                var voice=bank[i]=go.AddComponent<AudioSource>();
                voice.playOnAwake=false;ValleyAudio.NearMic(voice);voice.priority=i<GeneralVoices?104:116;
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
        AudioSource Reserve(bool optional=false){
            if(optional){
                for(int i=GeneralVoices;i<bank.Length;i++){
                    var tail=bank[i];
                    if(tail&&tail.isActiveAndEnabled&&!tail.isPlaying)return tail;
                }
            }
            int chosen=cursor%GeneralVoices;
            float quiet=float.PositiveInfinity;
            for(int k=0;k<GeneralVoices;k++){
                int index=(cursor+k)%GeneralVoices;
                var voice=bank[index];
                if(!voice||!voice.isActiveAndEnabled)continue;
                if(!voice.isPlaying){cursor=(index+1)%GeneralVoices;return voice;}
                float remaining=voice.clip?Mathf.Clamp01(1-voice.time/Mathf.Max(.01f,voice.clip.length)):0;
                float score=voice.volume*(.08f+remaining);
                if(score<quiet){chosen=index;quiet=score;}
            }
            if(optional)return null;
            cursor=(chosen+1)%GeneralVoices;
            if(bank[chosen]&&bank[chosen].isPlaying){bank[chosen].Stop();Stolen++;}
            return bank[chosen];
        }
        void Add(int layer,Part part,float rate,float volume,bool optional=false,int signature=0){
            int model=ReturnIndex(signature);
            int index=model<0?(int)part:(int)Part.Count+model;
            int take=counter[index]++&1;
            var clip=clips[index*2+take];
            if(model>=0&&!clip){
                // A broken content bundle still gets its ordinary material.
                Missing++;
                clip=clips[2*(int)part+take];
            }
            if(!clip){Missing++;return;}
            // Reduced ringing leaves more transient headroom in held metal.
            float trim=part switch {
                Part.Charm=>1.46f, Part.Alloy=>1.13f, Part.Key=>.86f,
                Part.Drum=>1.22f, Part.Empty=>1.28f, Part.Case=>1.29f,
                _=>1f
            };
            float gain=Register(layer,clip,null)*volume*(model<0?trim:1f);
            if(gain<=0)return;
            var v=Reserve(optional);
            if(!v||!v.isActiveAndEnabled)return;
            v.clip=clip;
            v.pitch=rate*(take==0?1.018f:.984f);
            v.volume=gain*(take==0?.975f:1.022f);
            v.Play();
            Played++;
            if(part==Part.Seat)SeatPlays++;
        }
        // The after-stroke follows this weapon's actual spring. The short
        // detail has lower priority than reports, actions and reload cues.
        // A motion marker is not an audio submission. Keep these separate
        // when scrubbing, muted or when every local source is occupied.
        internal int SeatCues {get;private set;}
        internal int SeatPlays {get;private set;}
        internal int SeatSlot {get;private set;}
        internal int Rebounds {get;private set;}
        internal int ReboundPlays {get;private set;}
        internal int ReboundBusy {get;private set;}
        internal AudioClip ReboundClip {get;private set;}
        internal void Rebound(int slot){
            if(!bank[0])return;
            var feel=ValleyGunFeel.For(slot);
            var part=slot switch{
                1 or 2 or 3=>Part.Rattle,
                6 or 7 or 8 or 9 or 10 or 11 or 21 or 22 or 23 or 25=>Part.Buffer,
                _=>Part.Stock
            };
            Mark(slot,Event.SecondaryImpact);
            Rebounds++;
            ReboundClip=null;
            Latest=part==Part.Buffer?"BUFFER":part==Part.Stock?"STOCK":"RATTLE";
            if(Scrubbing)return;
            float pitch=Mathf.Clamp(.61f+.019f*feel.rate-.043f*feel.shoulder,.81f,1.19f);
            float weight=.091f+.066f*feel.shoulder;
            int before=Played,unavailable=Missing;
            Add(6,part,pitch,weight,true,slot);
            if(Missing==unavailable)ReboundClip=recent[6];
            if(Played!=before)ReboundPlays++;
            else if(Missing==unavailable&&!mute[6]&&levels[6]>0)ReboundBusy++;
        }

        internal void Cue(int slot,string key,bool covered=false,bool last=false){
            if(slot<=0||!bank[0])return;
            var action=key switch{
                "Lift"=>Event.GripStart,"Catch"=>Event.EquipComplete,"Tap"=>Event.HandContact,
                "Stow" or "LetGo"=>Event.GripRelease,"Dry"=>Event.Empty,"Return"=>Event.Regrip,
                "Wind"=>Event.HandContact,
                "release" or "Latch" or "latch" or "SlideOut" or "smg-latch" or "throw"=>Event.ComponentDetach,
                "Seat" or "seat" or "Strip"=>Event.ComponentSeat,
                "Single" or "Vent" or "Shot"=>last?Event.LastRound:Event.MechanicalClick,
                "Spill" or "Settle" or "Jostle"=>Event.SecondaryImpact,
                "power" or "Rack" or "Index"=>Event.MechanicalClick,
                "Press"=>Event.ComponentContact,
                _=>Event.ComponentMove
            };
            Mark(slot,action);
            if(action==Event.ComponentSeat){SeatCues++;SeatSlot=slot;}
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
                case "Wind":
                    Add(2,Part.Cloth,rate,.090f);Add(3,Part.Rattle,rate,.096f);break;
                case "LetGo":
                    Add(2,Part.Palm,rate*.93f,.123f);Add(6,Part.Tape,rate,.083f);break;
                case "Press":
                    Add(2,Part.Palm,rate,.059f);Add(3,material,rate*.95f,.08f);break;
                case "Return":
                    Add(2,Part.Cloth,rate,.062f);Add(3,Part.Palm,rate,.081f);break;
                case "Jostle":
                    if(slot is 1 or 2 or 3)Add(6,Part.Rattle,rate*.93f,.070f,false,slot);
                    else Add(6,Part.Charm,rate*.93f,.054f);
                    Add(3,Part.Plastic,rate,.047f);break;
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
                    Add(2,Part.Palm,rate,.093f);
                    if(slot is 1 or 2 or 3)Add(6,slot==1?Part.Axles:slot==2?Part.Runner:Part.Marbles,rate*.96f,.128f);
                    else Add(6,slot<=5?Part.Tape:Part.Charm,rate,.122f);
                    break;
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