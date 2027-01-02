using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyAudio : MonoBehaviour
    {
        public AudioClip[] recordings;
        public Transform listener;
        public ValleyWorld world;
        readonly Dictionary<string,List<AudioClip>> banks = new();
        readonly Dictionary<string,List<AudioClip>> worldCues=new();
        readonly Dictionary<string,AudioClip> effects=new();
        AudioSource steps, breath, falls, cues, mechanism, booster, resupply, depth, rewindRecording;
        bool rewindPlayed;
        public float RewindDuration=>effects.TryGetValue("rewind",out var clip)?clip.length:8.034f;
        public string RewindClipName=>effects.TryGetValue("rewind",out var clip)?clip.name:"";
        public bool RewindFinished=>rewindPlayed&&!AudioListener.pause&&!rewindRecording.isPlaying;
        public bool RewindPlaying=>rewindRecording&&rewindRecording.isPlaying;
        public float RewindPosition=>rewindRecording?rewindRecording.time:0;
        AudioLowPassFilter cueFilter, motorFilter, boosterFilter, fallsFilter;
        float mechanismTarget, boosterTarget, depthTarget;
        float fatigue, distance, nextBreath, brushDistance;
        bool hadEffort;
        AudioClip previous,previousBreath;
        public string BreathBank {get;private set;}
        public bool BreathPlaying=>breath&&breath.isPlaying;
        public string LastCue { get; private set; }
        public string LastWorldCue { get; private set; }
        public string SearchBank { get; private set; }
        public bool HasCue(string name) => effects.ContainsKey(name);
        internal float BoosterCharge { get; private set; }
        internal string FeederCue { get; private set; }

        readonly Dictionary<string,List<AudioClip>> actions=new();
        readonly Dictionary<string,int> previousAction=new();
        readonly System.Random actionRandom=new();
        float nextAdjustment;
        internal void AdjustTimer(){
            if(Time.unscaledTime<nextAdjustment)return;
            nextAdjustment=Time.unscaledTime+.086f;
            cues.pitch=1;
            cues.PlayOneShot(ActionClip("Press"),.46f);
        }

        internal void WorldArc(Vector3 at){
            if(!listener||(Ear-at).sqrMagnitude>55*55)return;
            var sample=ActionClip("Arc");
            if(!sample)return;
            var source=Impact(debrisVoices,at,.8f,5,55,1);
            if(source){source.clip=sample;source.Play();}
        }

        // Model mix of the supplied ActionAudio takes and the local, synthesized
        // gas/mechanism clips (tools/unity/*-model.py). These are game sound
        // designs using shared recordings across models.
        internal readonly struct GunTone {
            internal readonly string body;
            internal readonly float pitch,gas;
            internal readonly int attack,seat,rack,latch;
            internal GunTone(string body,float pitch,float gas,int attack,int seat,int rack,int latch){
                this.body=body;this.pitch=pitch;this.gas=gas;this.attack=attack;
                this.seat=seat;this.rack=rack;this.latch=latch;
            }
        }
        internal static GunTone ToneFor(int slot)=>slot switch{
            // Primary take numbers address the sorted ActionAudio banks.
             6=>new GunTone("Eagle",    .935f,.38f,0,2,0,1),
             7=>new GunTone("Glock",   1.104f,.29f,1,1,3,0),
             8=>new GunTone("Revolver", .976f,.31f,0,0,1,2),
             9=>new GunTone("M9",      1.032f,.34f,1,0,2,1),
            10=>new GunTone("Mac10",   1.128f,.27f,1,1,1,0),
            11=>new GunTone("Uzi",      .966f,.35f,0,2,0,1),
            12=>new GunTone("Spas",     .953f,.30f,0,0,1,1),
            13=>new GunTone("M1887",    .908f,.39f,1,2,0,2),
            14=>new GunTone("M1897",    .996f,.33f,2,1,2,0),
            15=>new GunTone("M30",      .875f,.42f,3,2,2,2),
            18=>new GunTone("Eagle",    .925f,.38f,0,2,2,2), // FAL
            19=>new GunTone("M1887",    .938f,.33f,1,0,0,1), // Kar98
            20=>new GunTone("M9",      1.065f,.28f,2,1,3,0), // M16
            21=>new GunTone("Glock",    .993f,.35f,2,0,1,1), // MP5
            22=>new GunTone("Uzi",     1.018f,.34f,1,2,1,0), // ACR
            23=>new GunTone("Mac10",   1.109f,.30f,0,0,3,1), // AK74U
            24=>new GunTone("M1897",    .973f,.37f,1,2,0,2), // AKM
            25=>new GunTone("Glock",   1.038f,.32f,2,1,2,0), // AUG
            26=>new GunTone("Spas",     .903f,.40f,0,2,0,2), // AWM
            27=>new GunTone("M30",      .822f,.47f,1,3,2,2), // Barrett
            28=>new GunTone("M1897",   1.048f,.32f,3,0,3,1), // Benelli
            29=>new GunTone("M1887",    .867f,.43f,2,3,2,1), // CheyTac
            ValleyEagle.M60=>new GunTone("M30",.859f,.47f,0,2,2,2),
            ValleyEagle.Pecheneg=>new GunTone("M1897",.916f,.45f,1,1,0,1),
            ValleyEagle.FN2000=>new GunTone("Glock",1.054f,.30f,2,1,2,0),
            ValleyEagle.SCAR=>new GunTone("Eagle",.890f,.42f,0,2,1,2),
            ValleyEagle.MP7=>new GunTone("Mac10",1.112f,.27f,0,0,3,1),
            ValleyEagle.TEC9=>new GunTone("Uzi",.982f,.35f,1,1,0,1),
            ValleyEagle.G11=>new GunTone("Glock",1.156f,.3f,2,1,2,1),
            ValleyEagle.FFAR=>new GunTone("Uzi",.996f,.34f,1,1,0,1),
            ValleyEagle.Model700=>new GunTone("M1887",.834f,.47f,2,3,2,1),
            _=>default
        };
        readonly Dictionary<string,Dictionary<string,AudioClip>> fieldLayers=new();
        internal bool ReviewGunAudio {get;private set;}
        readonly Dictionary<string,AudioClip> fieldFoley=new();
        internal readonly ValleyTouchAudio Touch=new();
        // Existing layer slot only. The transient and the pitch-matched body
        // share a source, avoiding another voice for every automatic round.
        // Reuse the canopy check. Never cast an extra ray or create a source per round.
        internal bool ListenerSheltered;
        internal bool? ReviewRifleShelter;
        internal int ReviewRifleRacks;
        internal bool CoveredReport(Vector3 origin){
            if(ReviewRifleShelter.HasValue)return ReviewRifleShelter.Value;
            return ListenerSheltered&&listener&&(Ear-origin).sqrMagnitude<81;
        }
        internal AudioClip FoleyLayer(int slot,string cue,int shots,bool covered=false,bool terminal=false){
            string key=cue switch{
                "Vent" when slot==ValleyEagle.M60=>(shots&1)==0?"HeavyPulse":"ServiceReport",
                "Vent" when slot==ValleyEagle.Pecheneg=>(shots&1)==0?"ServiceReportB":"DistantVolley",
                "Lift" when ValleyEagle.IsBeltGun(slot)=>"StripLift",
                "SlideOut" when ValleyEagle.IsBeltGun(slot)=>"MagCatch",
                "Seat" when ValleyEagle.IsBeltGun(slot)=>"MagLock",
                "Strip" when ValleyEagle.IsBeltGun(slot)=>"StripPress",
                "Latch" when ValleyEagle.IsBeltGun(slot)=>"StripLock",
                "Rack" when ValleyEagle.IsBeltGun(slot)=>"TopBolt",
                "Vent" when slot==ValleyEagle.G11=>covered?"Tone20Room":shots%3==0?"ServiceReportB":"ServiceReport",
                "Vent" when slot==ValleyEagle.FFAR=>covered?"Tone20Room":(shots&1)==0?"DoorBurst":"ServiceReportB",
                "Rack" when slot==ValleyEagle.G11=>"TopBolt",
                "Seat" when slot==ValleyEagle.G11=>"Tone20Seat",
                "Lift" when slot==ValleyEagle.G11=>"Catch",
                "Seat" when slot==ValleyEagle.Model700=>"StripLift",
                "Vent" when slot==ValleyEagle.FN2000=>covered?"Tone20Room":(shots&1)==0?"ServiceReportB":"ServiceReport",
                "Vent" when slot==ValleyEagle.SCAR=>covered?"Tone22Room":(shots&1)==0?"HeavyPulse":"Tone22Fire",
                "Vent" when slot==ValleyEagle.MP7=>terminal?"DoorLast":(shots&1)==0?"DoorBurst":"LightPulse",
                "Vent" when slot==ValleyEagle.TEC9=>terminal?"LightStop":(shots&1)==0?"DoorBurst":"LightPulse",
                "Latch" when slot==ValleyEagle.FN2000=>"Tone20Latch",
                "Seat" when slot==ValleyEagle.FN2000=>"Tone20Seat",
                "Rack" when slot==ValleyEagle.FN2000=>"Tone20Rack",
                "Latch" when slot==ValleyEagle.SCAR=>"Tone22Latch",
                "Seat" when slot==ValleyEagle.SCAR=>"Tone22Seat",
                "Rack" when slot==ValleyEagle.SCAR=>"Tone22Rack",
                "Rack" when slot==ValleyEagle.MP7=>"CompactSlide",
                "Rack" when slot==ValleyEagle.TEC9=>"TopBolt",
                "SlideOut" when ValleyEagle.IsServiceGun(slot)||slot is ValleyEagle.FFAR or ValleyEagle.G11=>"MagCatch",
                "Lift" when ValleyEagle.IsServiceGun(slot)||slot==ValleyEagle.FFAR=>"StripLift",
                "Latch" when ValleyEagle.IsServiceGun(slot)||slot is ValleyEagle.FFAR or ValleyEagle.G11=>"Catch",
                "Seat" when ValleyEagle.IsServiceGun(slot)||slot==ValleyEagle.FFAR=>"Seat",
                "Vent" when slot==6=>terminal?"HeavyStop":"HeavyPulse",
                "Vent" when slot==9=>terminal?"LightStop":"LightPulse",
                "Rack" when slot==6&&terminal=>"HeavyRelease",
                "Rack" when slot==9&&terminal=>"LightRelease",
                "Rack" when slot==7=>"CompactSlide",
                "Rack" when slot==11=>"TopBolt",
                "Latch" when slot==8=>"SwingClear",
                "Vent" when slot is 12 or 13 or 14 or 28=>"ForestTail",
                "Vent" when slot==20&&!covered=>(shots&1)==0?"ServiceReport":"ServiceReportB",
                "Vent" when slot==20=>"Tone20Room",
                "Vent" when slot==22=>covered?"Tone22Room":"Tone22Fire",
                "Vent" when slot==23=>covered?"Tone23Room":"Tone23Fire",
                "Latch" when slot==20=>"Tone20Latch",
                "Latch" when slot==22=>"Tone22Latch",
                "Latch" when slot==23=>"Tone23Latch",
                "Seat" when slot==20=>"Tone20Seat",
                "Seat" when slot==22=>"Tone22Seat",
                "Seat" when slot==23=>"Tone23Seat",
                "Rack" when slot==20=>"Tone20Rack",
                "Rack" when slot==22=>"Tone22Rack",
                "Rack" when slot==23=>"Tone23Rack",
                "Rack" when slot==8=>"Cylinder",
                "Spill" when slot==8=>"Catch",
                "Latch" when slot is 6 or 7 or 9 or 10 or 11 or 21=>"Catch",
                "Latch" when slot is 18 or 24 or 25=>"MagCatch",
                "Seat" when slot is 18 or 24 or 25=>"MagLock",
                "Seat" when slot is 6 or 7 or 9 or 10 or 11 or 21=>"Seat",
                "Rack" when slot is 6 or 9 or 21=>"Slide",
                "Lift" when slot==19=>"StripLift",
                "Lift" when slot is 26 or 29 or ValleyEagle.Model700=>"ScopeLift",
                "SlideOut" when slot is 26 or 29 or ValleyEagle.Model700=>"ScopePull",
                "SlideOut" when slot==19=>"ScopePull",
                "Strip" when slot==19=>"StripPress",
                "Rack" when slot==19=>"StripLock",
                "Rack" when slot is 26 or 29 or ValleyEagle.Model700=>"ScopeClose",
                "Rack" when slot is 18 or 24 or 25 or 27=>"Return",
                "Pump" when slot==14=>(shots&1)==0?"PumpPull":"PumpPullB",
                "Rack" when slot==14=>(shots&1)==0?"PumpClose":"PumpCloseB",
                "Single"=>"Report",
                "Vent" when slot==21=>terminal?"DoorLast":"DoorBurst",
                "Vent" when slot==27&&!covered=>"HeavyRange",
                "Vent" when slot is 19 or 26 or 27 or 29 or ValleyEagle.Model700=>covered?"CarbineSnap":"TreeLine",
                "Vent" when slot is 18 or 25=>"CarbineSnap",
                // Keep the revolver and bolt-action body takes distinct from the common report.
                "Vent" when slot==24=>terminal?"DistantLast":
                    shots%5==0?"StreetRelease":shots%3==0?"CarbineSnap":"DistantVolley",
                "Vent" when (shots&1)!=0&&slot is (7 or 10 or 11)=>"Snap",
                _=>null
            };
            return key!=null&&fieldFoley.TryGetValue(key,out var sample)?sample:null;
        }
        internal AudioClip FieldLayer(string body,string cue){
            if(body!=null&&fieldLayers.TryGetValue(body,out var set)&&set.TryGetValue(cue,out var clip))return clip;
            return null;
        }

        internal AudioClip ActionClip(string key,int primary=-1){
            if(!actions.TryGetValue(key,out var bank))return null;
            int skip=previousAction.TryGetValue(key,out int previousTake)?previousTake:-1;
            int i;
            if(primary>=0&&primary<bank.Count&&primary!=skip&&(skip<0||actionRandom.Next(4)!=0))
                i=primary;
            else if(bank.Count>1&&skip>=0){
                i=actionRandom.Next(bank.Count-1);
                if(i>=skip)i++;
            }else i=actionRandom.Next(bank.Count);
            previousAction[key]=i;
            return bank[i];
        }
        internal int OpenedDoors,ClosedDoors;
        internal void DoorCue(Vector3 at,bool opening,bool sliding=false){
            if(!listener||(Ear-at).sqrMagnitude>18*18)return;
            void Play(string key,float delay,float amount){
                var clip=ActionClip(key);
                if(!clip)return;
                var speaker=WorldSource(key,at,transform,amount*PortalGain(at,out _));
                speaker.clip=clip;
                speaker.dopplerLevel=0;
                speaker.spatialBlend=1;
                Space(speaker,18);
                speaker.PlayDelayed(delay);
                Destroy(speaker.gameObject,delay+clip.length+.1f);
            }
            if(opening)OpenedDoors++;else ClosedDoors++;
            Play(opening?"Open":"Close",0,opening?.61f:.78f);
            if(sliding&&opening)Play("Slide",.115f,.4f);
        }

        AudioClip phoneKey,swing,softImpact,hardImpact;
        internal int Swings,Impacts;
        internal void FootStrike(bool hit=false,bool solid=false){
            var clip=hit?(solid?hardImpact:softImpact):swing;
            if(!clip)return;
            if(hit)Impacts++;else Swings++;
            cues.pitch=1;
            cues.PlayOneShot(clip,hit?.73f:.39f);
        }
        internal int BrassRings,BrassLandings;
        double nextBrassContact;
        internal int BrassDrops;
        struct BrassVoice{
            internal AudioSource source;
            internal AudioHighPassFilter filter;
            internal ValleyBrassMonitor meter;
            internal double available;
        }
        // Six contacts for one cylinder plus room for a second nearby actor.
        readonly BrassVoice[] brassVoices=new BrassVoice[12];
        void PrepareBrass(){
            for(int i=0;i<brassVoices.Length;i++){
                var source=WorldSource("Tumbling brass",Vector3.zero,transform,0);
                source.priority=104;
                source.dopplerLevel=0;
                source.maxDistance=18;
                brassVoices[i].source=source;
                brassVoices[i].filter=source.gameObject.AddComponent<AudioHighPassFilter>();
            }
        }
        internal void ReviewBrassPlayback(){
            for(int i=0;i<brassVoices.Length;i++)
                brassVoices[i].meter=brassVoices[i].source.gameObject.AddComponent<ValleyBrassMonitor>();
        }
        internal void ReadBrassPlayback(out int rings,out int landings){
            rings=landings=0;
            foreach(var slot in brassVoices)if(slot.meter){
                rings+=System.Threading.Volatile.Read(ref slot.meter.rings);
                landings+=System.Threading.Volatile.Read(ref slot.meter.landings);
            }
        }
        internal int HullCues,HullRollCues;
        internal void HullContact(Vector3 at,int ordinal,bool roll,float speed)
        {
            if(!listener||(at-Ear).sqrMagnitude>144)return;
            if(!fieldFoley.TryGetValue(roll?"HullRoll":"HullTouch",out var clip)||!clip)return;
            double now=AudioSettings.dspTime;
            for(int i=0;i<brassVoices.Length;i++){
                ref var slot=ref brassVoices[i];
                if(slot.available>now||slot.source.isPlaying)continue;
                var source=slot.source;
                source.transform.position=at;
                source.pitch=.925f+.044f*(ordinal%5)+(roll?.085f:0);
                source.volume=PortalGain(at,out _)*(roll?.123f:.224f)*Mathf.Lerp(.56f,1,Mathf.InverseLerp(.55f,4,speed));
                slot.filter.cutoffFrequency=roll?865:560;
                slot.available=now+.03+clip.length/source.pitch;
                source.clip=clip;
                if(slot.meter)slot.meter.Arm(true);
                source.PlayScheduled(now+.009);
                if(roll)HullRollCues++;else HullCues++;
                return;
            }
        }

        internal void CaseRing(Vector3 point,bool ground,int ordinal,bool personal){
            if(!listener||(point-Ear).sqrMagnitude>18*18)return;
            // Only the first sorted take is loose metal. The other is a slide stroke.
            var clip=actions.TryGetValue("Eject",out var eject)&&eject.Count>0?eject[0]:ActionClip("Latch");
            if(!clip)return;
            // Table scrubbing must never schedule impacts after a seek.
            // Character-world contacts remain independent of the local bus.
            float gain=personal?Touch.Register(6,clip,"Brass"):1f;
            if(gain<=0)return;
            double now=AudioSettings.dspTime;
            for(int i=0;i<brassVoices.Length;i++){
                ref var slot=ref brassVoices[i];
                if(slot.available>now||slot.source.isPlaying)continue;
                var voice=slot.source;
                voice.transform.position=point;
                int part=ordinal%3;
                voice.volume=gain*PortalGain(point,out _)*(ground?.24f:.215f)*(part==1?.87f:1);
                voice.pitch=(ground?1.06f:1.43f)+(part==0?.14f:part==1?-.09f:.03f);
                slot.filter.cutoffFrequency=ground?740:1230;
                // Keep impacts distinct without accumulating a long queue when
                // several actors reload together. Reserve until the clip ends.
                double when=Math.Min(now+.09,Math.Max(now+.008,nextBrassContact));
                nextBrassContact=when+(ground?.032:.022)+(part==1?.008:part==2?-.006:0);
                slot.available=when+clip.length/voice.pitch+.01;
                voice.clip=clip;
                if(slot.meter)slot.meter.Arm(ground);
                voice.PlayScheduled(when);
                if(ground)BrassLandings++;else BrassRings++;
                return;
            }
            BrassDrops++;
        }
        internal void MeleeCue(Vector3 at,bool hit,bool blade,bool personal=false){
            var clip=hit?softImpact:swing;
            if(!clip||Vector3.Distance(at,Ear)>22)return;
            float level=personal?Touch.Register(hit?4:0,clip,hit?"Strike":"Swing"):1;
            if(level<=0)return;
            var source=Impact(impacts,at,(hit?.71f:.43f)*level,1.1f,22,(blade?1.17f:.88f)*UnityEngine.Random.Range(.94f,1.06f));
            if(source){source.clip=clip;source.Play();}
        }
        // Separate keypad voices keep the variable pitch of a later key from
        // changing a notification or a click that is already playing.
        readonly AudioSource[] foldVoices=new AudioSource[4];
        int foldIndex;
        internal void FoldCue(string name,float gain,float pitch=1){
            if(!effects.TryGetValue(name,out var clip))return;
            var index=foldIndex++%foldVoices.Length;
            var voice=foldVoices[index];
            if(!voice)voice=foldVoices[index]=Source("Flip phone "+index);
            voice.pitch=pitch;
            voice.PlayOneShot(clip,gain);
        }
        internal void Keypad(int key){
            ++SmsPresses;
            bool menu=key>=12;
            string name=key switch{12 or 18=>"fold-ok",20 or 21=>"fold-cancel",>=13=>"fold-menu",_=>"fold-digit"};
            FoldCue(name,(menu?.20f:.142f)*(1+.044f*Mathf.Sin(7.83f*SmsPresses)),
                1+.018f*Mathf.Cos(3.51f*SmsPresses+.37f*key));
        }
        internal int SmsPresses {get;private set;}
        internal void SmsButton(){
            if(!phoneKey)return;
            SmsPresses++;
            cues.pitch=1;
            cues.PlayOneShot(phoneKey,.31f);
        }
        AudioClip cleanSeat,cleanRack;
        // The original Seat-3 and Rack-2 recordings contain strong 70–74 Hz
        // handling rumble. Make short playback copies once, preserving the assets.
        AudioClip TrimRumble(string bank,string take,float cutoff){
            if(!actions.TryGetValue(bank,out var list))return null;
            for(int index=0;index<list.Count;index++){
                var clip=list[index];
                if(!clip||clip.name!=take||clip.loadState!=AudioDataLoadState.Loaded||
                   clip.loadType!=AudioClipLoadType.DecompressOnLoad)continue;
                int channels=clip.channels;
                var data=new float[clip.samples*channels];
                if(!clip.GetData(data,0))continue;
                // Second-order Butterworth high pass with independent channel history.
                double k=Math.Tan(Math.PI*cutoff/clip.frequency),q=Math.Sqrt(2)*k;
                double gain=1/(1+q+k*k),a=2*(k*k-1)*gain,b=(1-q+k*k)*gain;
                for(int ch=0;ch<channels;ch++){
                    double x1=0,x2=0,y1=0,y2=0;
                    for(int i=ch;i<data.Length;i+=channels){
                        double x=data[i],y=gain*(x-2*x1+x2)-a*y1-b*y2;
                        x2=x1;x1=x;y2=y1;y1=y;
                        data[i]=Mathf.Clamp((float)y,-1,1);
                    }
                }
                var copy=AudioClip.Create(take,clip.samples,clip.channels,clip.frequency,false);
                if(!copy.SetData(data,0)){Destroy(copy);return null;}
                list[index]=copy;
                return copy;
            }
            return null;
        }
        void OnDestroy(){
            if(cleanSeat)Destroy(cleanSeat);
            if(cleanRack)Destroy(cleanRack);
        }
        void Awake()
        {
            swing=Resources.Load<AudioClip>("FootStrike/Swing1");
            softImpact=Resources.Load<AudioClip>("FootStrike/Impact1");
            hardImpact=Resources.Load<AudioClip>("FootStrike/Impact2");
            phoneKey=Resources.Load<AudioClip>("MotherSmsKey");
            treeRecording=Resources.Load<AudioClip>("HouseArmor/TreeFall");
            foreach(var folder in new[]{"ActionAudio","DriveAudio","JumpAudio","Street","TimerAudio"})
            foreach(var sample in Resources.LoadAll<AudioClip>(folder)){
                var key=sample.name.Split('-')[0];
                if(!actions.TryGetValue(key,out var group))actions[key]=group=new List<AudioClip>();
                group.Add(sample);
            }
            var movement=new List<AudioClip>(recordings);
            foreach(var clip in Resources.LoadAll<AudioClip>("ValleyEffects")){
                effects[clip.name]=clip;
                if(clip.name.StartsWith("pool",StringComparison.Ordinal)||clip.name.Contains("Crawl-"))
                    movement.Add(clip);
            }
            foreach(var clip in movement)
            {
                var dash=clip.name.LastIndexOf('-');
                var key=dash>=0 && int.TryParse(clip.name[(dash+1)..],out _) ? clip.name[..dash] : clip.name;
                if (!banks.TryGetValue(key,out var clips)) banks[key]=clips=new List<AudioClip>();
                clips.Add(clip);
            }
            steps=Source("Ground contact");
            steps.volume=.435f;
            var contactFilter=steps.gameObject.AddComponent<AudioHighPassFilter>();
            // Remove boot thump without filtering away gravel and sole transients.
            // Field and leaf recordings contain a 55-150 Hz wind pulse.
            // Shape it before the contact mixes with the listener, not on the master.
            contactFilter.cutoffFrequency=218;contactFilter.highpassResonanceQ=.61f;
            var tread=steps.gameObject.AddComponent<AudioLowPassFilter>();
            tread.cutoffFrequency=3850;tread.lowpassResonanceQ=.62f;
            breath=Source("Najin breathing");breath.volume=.44f;
            var breathRumble=breath.gameObject.AddComponent<AudioHighPassFilter>();
            breathRumble.cutoffFrequency=175;
            breathRumble.highpassResonanceQ=.72f;
            var breathHiss=breath.gameObject.AddComponent<AudioLowPassFilter>();
            breathHiss.cutoffFrequency=3170;
            breathHiss.lowpassResonanceQ=.64f;

            foreach(var clip in Resources.LoadAll<AudioClip>("ValleyFixtureAudio"))
            {
                var key=clip.name[..clip.name.LastIndexOf('-')];
                if(!worldCues.TryGetValue(key,out var clips)) worldCues[key]=clips=new List<AudioClip>();
                clips.Add(clip);
            }
            // These small non-streaming clips otherwise load synchronously on first contact.
            int warmed=0;
            void Prepare(AudioClip clip){
                if(clip&&clip.loadType!=AudioClipLoadType.Streaming&&
                    clip.loadState==AudioDataLoadState.Unloaded&&clip.LoadAudioData())warmed++;
            }
            foreach(var clip in Resources.LoadAll<AudioClip>("FieldFoley")){
                if(clip.name=="Rubble0"||clip.name=="Rubble1")effects[clip.name]=clip;
                else fieldFoley[clip.name]=clip;
                Prepare(clip);
            }
            Touch.Prepare(listener?listener:transform,fieldFoley);
            ReviewGunAudio=Array.IndexOf(Environment.GetCommandLineArgs(),"--weapon-cue-log")>=0;
            foreach(var key in new[]{"Auto","Rifle","Scatter","Light","Seat","Rack","Draw","Eject","Latch","Pump"})
                if(actions.TryGetValue(key,out var takes))takes.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));
            // Resolve the shared long-gun layers before gameplay. No paths,
            // synchronous Resources loads or extra voices in the firing loop.
            for(int id=18;id<=29;id++){
                var body=ToneFor(id).body;
                if(fieldLayers.ContainsKey(body))continue;
                var set=fieldLayers[body]=new Dictionary<string,AudioClip>();
                foreach(var clip in Resources.LoadAll<AudioClip>(body)){
                    set[clip.name]=clip;
                    Prepare(clip);
                }
            }
            foreach(var group in actions.Values)foreach(var sample in group)Prepare(sample);
            cleanSeat=TrimRumble("Seat","Seat-3",165);
            cleanRack=TrimRumble("Rack","Rack-2",135);
            if(ReviewGunAudio)Debug.Log($"CUE FILTER seat={cleanSeat!=null} rack={cleanRack!=null}");
            foreach(var clip in recordings)Prepare(clip);
            foreach(var clip in effects.Values)Prepare(clip);
            foreach(var group in worldCues.Values)foreach(var clip in group)Prepare(clip);
#if UNITY_EDITOR
            Debug.Log($"Valley audio prepared {warmed} clips before playback");
#endif
            effects.Remove("rewind");
            var actualRewind=Resources.Load<AudioClip>("ValleyRecorded/camcorder-rewind");
            if(actualRewind)effects["rewind"]=actualRewind;
            else Debug.LogError("The original camcorder rewind recording is missing");
            rewindRecording=Source("Original camcorder rewind recording");
            rewindRecording.loop=false;rewindRecording.pitch=1;rewindRecording.volume=.8f;
            cues=Source("Toy effects");
            gritSounds[0]=Resources.Load<AudioClip>("GritSoil");
            gritSounds[1]=Resources.Load<AudioClip>("GritMud");
            gritSounds[2]=Resources.Load<AudioClip>("GritSand");
            mechanism=Source("Toy feeder motor");
            booster=Source("Toy booster motor");
            cueFilter=cues.gameObject.AddComponent<AudioLowPassFilter>();
            motorFilter=mechanism.gameObject.AddComponent<AudioLowPassFilter>();
            boosterFilter=booster.gameObject.AddComponent<AudioLowPassFilter>();
            resupply=Source("Resupply recordings");
            depth=Source("Underwater sound");
            depth.loop=mechanism.loop=booster.loop=true;
            depth.volume=mechanism.volume=booster.volume=0;
            if(effects.TryGetValue("DroneRotor",out var drone)) booster.clip=drone;
            else if(effects.TryGetValue("booster",out var rotor)) booster.clip=rotor;
            if(effects.TryGetValue("underwater",out var underwater)) depth.clip=underwater;
            falls=new GameObject("Waterfall audio").AddComponent<AudioSource>();
            falls.transform.SetParent(transform,false);
            falls.loop=true;
            Space(falls,88);
            falls.clip=WaterLoop();
            fallsFilter=falls.gameObject.AddComponent<AudioLowPassFilter>();
            falls.volume=0;
            falls.Play();
            PrepareImpactVoices(blasts,"Blast",43);
            PrepareReports();
            PrepareImpactVoices(impacts,"Impact",66);
            PrepareImpactVoices(debrisVoices,"Debris",112);
            PrepareImpactVoices(details,"Impact detail",109);
            PrepareShots(gunVoices,16,true);
            PrepareShots(passVoices,6,false);
            PrepareBrass();
            PrepareReflex();
        }

        void Update()
        {
            using var entryAudit=ValleyEntryReview.Measure(6);
            if (world.Map == null) return;
            ReflexFade();
            ListenInside();
            var at=world.Map.FallPoint(Ear);
            falls.transform.position=at;
            var range=Vector3.Distance(at,Ear);
            falls.volume=ValleyQuarter.Live||ValleyCitadel.Live?0:.62f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,74,range)))*(1-.82f*depthTarget);
            Fade(depth,depthTarget,Time.deltaTime);
            var cutoff=Mathf.Lerp(22000,610,Mathf.SmoothStep(0,1,depth.volume/.47f));
            cueFilter.cutoffFrequency=motorFilter.cutoffFrequency=boosterFilter.cutoffFrequency=fallsFilter.cutoffFrequency=cutoff;
        }

        AudioSource Source(string name)
        {
            var child=new GameObject(name);
            child.transform.SetParent(listener?listener:transform,false);
            var source=child.AddComponent<AudioSource>();
            if(name!="Original camcorder rewind recording")NearMic(source);
            source.playOnAwake=false;
            return source;
        }

        static void Fade(AudioSource source,float target,float dt)
        {
            source.volume=Mathf.MoveTowards(source.volume,target,dt*(target>0 ? 8 : 6));
            if(target>0 && !source.isPlaying && source.clip) source.Play();
            if(target==0 && source.volume<.001f && source.isPlaying) source.Stop();
        }

        readonly AudioClip[] gritSounds=new AudioClip[3];
        internal int GritLayer(FieldFinish finish,AudioSource at=null,bool rack=false)
        {
            float amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,.91f,finish.Grit));
            if(amount<=0)return -1;
            int kind=finish.mud>finish.dust*.72f?1:finish.sand>finish.dust*.5f?2:0;
            var sample=gritSounds[kind];
            if(!sample)return -2;
            var voice=at?at:cues;
            if(voice&&voice.isActiveAndEnabled)voice.PlayOneShot(sample,amount*(rack?.17f:.38f)*(kind==2?1.45f:1));
            return kind;
        }

        public void Cue(string name,float volume=1)=>PlayCue(name,volume,-1);
        internal void PersonalCue(string name,float volume=1,int layer=0)=>PlayCue(name,volume,layer);
        void PlayCue(string name,float volume,int layer)
        {
            if(!effects.TryGetValue(name,out var clip)) return;
            LastCue=name;
            if(layer>=0){
                volume*=Touch.Register(layer,clip,name);
                if(volume<=0)return;
            }
            if(name=="rewind"){rewindRecording.Stop();rewindRecording.clip=clip;rewindRecording.loop=false;rewindRecording.pitch=1;rewindPlayed=true;rewindRecording.Play();return;}
            cues.pitch=UnityEngine.Random.Range(.96f,1.055f);
            cues.PlayOneShot(clip,volume);
        }

        public void StopRewind(){if(rewindRecording)rewindRecording.Stop();rewindPlayed=false;}

        float spindle;
        public void LauncherMotors(string feeder,float feedLevel,float charge,float pitch,float dt)
        {
            FeederCue=feeder;
            mechanismTarget=0;
            if(feeder!=null && effects.TryGetValue(feeder,out var belt))
            {
                if(effects.TryGetValue("DroneRotor",out var rotor))belt=rotor;
                mechanismTarget=feedLevel;
                if(mechanism.clip!=belt)
                {
                    mechanism.Stop();
                    mechanism.clip=belt;
                    mechanism.volume=0;
                }
            }
            spindle=Mathf.MoveTowards(spindle,mechanismTarget>0?1:0,dt*(mechanismTarget>0?3.6f:5f));
            mechanism.pitch=Mathf.SmoothStep(1.04f,feeder=="motor-smg-test"||feeder=="motor-smg"?1.93f:1.69f,spindle)*pitch;
            BoosterCharge=Mathf.Clamp01(charge);
            boosterTarget=charge>0 ? Mathf.Lerp(.10f,.62f,Mathf.Pow(BoosterCharge,1.55f)) : 0;
            if(charge>0) booster.pitch=Mathf.SmoothStep(.94f,2.14f,BoosterCharge)*pitch;
            // The feed and booster share a body bus. Do not change the
            // gameplay spool ramp when muting, seeking or isolating layers.
            float bus=1;
            if(mechanismTarget>0&&mechanism.clip)bus=Touch.Register(1,mechanism.clip,feeder);
            if(boosterTarget>0&&booster.clip)bus=Touch.Register(1,booster.clip,"Boost");
            if(Touch.Scrubbing||Touch.mute[1]){
                mechanism.volume=booster.volume=0;
                bus=0;
            }
            Fade(mechanism,mechanismTarget*bus,dt);
            Fade(booster,boosterTarget*bus,dt*1.65f);
        }

        public void StopLauncherMotors()
        {
            LauncherMotors(null,0,0,1,0);spindle=0;
            booster.Stop();
            mechanism.Stop();
            booster.volume=mechanism.volume=0;
        }

        readonly List<AudioSource> gunVoices=new(16),passVoices=new(6);
        internal void Shot(string kind,Vector3 at){
            WorldCue(kind switch { "pistol"=>"shot-pistol","smg"=>"shot-smg",_=>"shot-rifle" },at,.83f);
        }

        AudioClip treeRecording;
        internal AudioSource TreeFall(Vector3 at,float rate)
        {
            if((at-Ear).sqrMagnitude>64*64||AudioListener.pause)return null;
            if(!treeRecording)treeRecording=Resources.Load<AudioClip>("HouseArmor/TreeFall");
            if(!treeRecording)return null;
            var voice=WorldSource("Timber",at,transform,.98f*PortalGain(at,out _));
            voice.spatialBlend=1;
            voice.dopplerLevel=0;
            Space(voice,64);
            voice.clip=treeRecording;
            voice.pitch=rate;
            voice.Play();
            Destroy(voice.gameObject,treeRecording.length/rate+.25f);
            return voice;
        }

        // Keep the spatial mixer, falloff and body layer shared across explosions.
        // Shuffle in place and guard the boundary between two complete passes.
        int blastsLeft;
        AudioClip lastBlast;
        internal AudioClip NextBlast(){
            var clips=worldCues["blast"];
            if(blastsLeft==0){
                for(int i=clips.Count-1;i>0;i--){
                    int j=UnityEngine.Random.Range(0,i+1);
                    (clips[i],clips[j])=(clips[j],clips[i]);
                }
                blastsLeft=clips.Count;
                int last=blastsLeft-1;
                if(last>0&&clips[last]==lastBlast){
                    int n=UnityEngine.Random.Range(0,last);
                    (clips[last],clips[n])=(clips[n],clips[last]);
                }
            }
            return lastBlast=clips[--blastsLeft];
        }

        // One-shot effects are reused in place. Separate budgets keep a shower
        // of fragments from consuming every voice for nearby blasts or impacts.
        sealed class ImpactVoice {
            internal AudioSource source;
            internal AudioLowPassFilter filter;
            internal double ready;
        }
        readonly ImpactVoice[] blasts=new ImpactVoice[7],impacts=new ImpactVoice[8],
            debrisVoices=new ImpactVoice[12],details=new ImpactVoice[8];
        internal int ImpactUses,ImpactReuses,ImpactDrops,ImpactLayers;
        internal int ImpactCapacity=>blasts.Length+impacts.Length+debrisVoices.Length+details.Length;
        void PrepareImpactVoices(ImpactVoice[] bank,string label,int priority){
            for(int i=0;i<bank.Length;i++){
                var speaker=WorldSource(label,Vector3.zero,transform,1);
                speaker.spatialBlend=1;
                speaker.priority=priority;
                if(bank==blasts)Space(speaker,200,true);
                else if(bank==reports)Space(speaker,246,true);
                speaker.dopplerLevel=0;
                var filter=speaker.gameObject.AddComponent<AudioLowPassFilter>();
                filter.lowpassResonanceQ=.67f;
                bank[i]=new ImpactVoice{source=speaker,filter=filter};
            }
        }
        AudioSource Impact(ImpactVoice[] bank,Vector3 at,float volume,float near,float range,float pitch,float delay=0){
            double now=AudioSettings.dspTime;
            foreach(var slot in bank){
                if(slot.ready>now||slot.source.isPlaying)continue;
                if(slot.ready>0)ImpactReuses++;
                // Reserve through the scheduled onset, even within a single mixer block.
                slot.ready=now+delay+.045;
                var source=slot.source;
                source.transform.position=at;
                source.minDistance=Mathf.Min(near,range*.05f);
                source.maxDistance=range;
                source.pitch=pitch;
                float far=Mathf.SmoothStep(0,1,Mathf.InverseLerp(near,range,listener?Vector3.Distance(at,Ear):0));
                source.volume=volume*PortalGain(at,out float partitionBand)*Mathf.Lerp(1,.46f,depthTarget/.62f);
                source.spread=Mathf.Lerp(bank==blasts?54:15,5,far);
                slot.filter.cutoffFrequency=Mathf.Min(partitionBand,Mathf.Lerp(AirBand(listener?Vector3.Distance(at,Ear):0,range,bank==blasts),720,depthTarget/.62f));
                ImpactUses++;
                return source;
            }
            ImpactDrops++;
            return null;
        }
        void Detail(string key,Vector3 at,float volume,float pitch,float delay,float range){
            if(listener&&(Ear-at).sqrMagnitude>=range*range)return;
            if(!effects.TryGetValue(key,out var clip)&&!fieldFoley.TryGetValue(key,out clip)){
                if(!worldCues.TryGetValue(key,out var options)||options.Count==0)return;
                clip=options[actionRandom.Next(options.Count)];
            }
            var voice=Impact(details,at,volume,1.7f,range,pitch,delay);
            if(!voice)return;
            voice.clip=clip;
            voice.PlayDelayed(delay);
            ImpactLayers++;
        }
        void PrepareShots(List<AudioSource> voices,int count,bool gun){
            for(int i=0;i<count;i++){
                var speaker=WorldSource(gun?"Gun":"Pass",Vector3.zero,transform,1);
                speaker.spatialBlend=1;
                speaker.priority=gun?78:35;
                speaker.dopplerLevel=0;
                Space(speaker,gun?165:6,gun);
                if(gun){
                    var filter=gunAir[i]=speaker.gameObject.AddComponent<AudioLowPassFilter>();
                    filter.cutoffFrequency=18500;filter.lowpassResonanceQ=.69f;
                }
                voices.Add(speaker);
            }
        }
        int roundVariant,rocketVariant,pingVariant,collapseVariant,ceramicVariant;
        float lastCollapse=-1,lastTinkle=-1;
        Vector3 collapseAt,tinkleAt;

        public void WorldCue(string key,Vector3 at,float volume,Vector3 flightDirection=default)
        {
            bool blast=key is "blast" or "wreck", water=key is "water-impact" or "water-stroke" or "water-wade";
            bool gun=key is "shot-rifle" or "shot-smg" or "shot-pistol";
            float range=gun ? 165 : blast ? 200 : key=="water-impact" ? 42 : 20;
            // Do not allocate scene objects for distant impact and collapse clips.
            if(key is "ArmorPing" or "metal-ricochet")range=46;
            else if(key=="structure-collapse")range=85;
            else if(!gun&&!blast&&!water)range=32;
            float distance=listener?Vector3.Distance(at,Ear):0;
            if(distance>=range||volume<=0) return;
            AudioClip clip;
            var recording=key=="ceramic" && !worldCues.ContainsKey(key) ? "small" : key;
            if(key=="flyby"&&effects.TryGetValue("BulletPass",out var pass))clip=pass;
            else if(key=="wreck")clip=ActionClip("Wreck")??NextBlast();
            else if(worldCues.TryGetValue(recording,out var choices)) clip=blast?NextBlast():choices[UnityEngine.Random.Range(0,choices.Count)];
            else if(blast && effects.TryGetValue("blast-body",out var body)) clip=body;
            else if(!effects.TryGetValue(key,out clip)) return;
            LastWorldCue=key;
            if(gun||key=="flyby"||key=="RocketPass"){
                float transfer=PortalGain(at,out float ceilingHz);
                var pool=gun?gunVoices:passVoices;
                AudioSource voice=null;
                for(int i=0;i<pool.Count;i++){
                    if(pool[i].isPlaying)continue;
                    voice=pool[i];
                    if(gun)gunAir[i].cutoffFrequency=Mathf.Min(ceilingHz,Mathf.Lerp(AirBand(distance,range,false),690,depthTarget/.62f));
                    break;
                }
                if(!voice)return;
                voice.transform.position=at;
                bool rocket=key=="RocketPass";
                // Bounded pitch families keep consecutive passes distinct even
                // if the random offsets happen to land on the same value.
                int variantPass=gun?0:rocket?rocketVariant++%3:roundVariant++%3;
                float center=rocket?(variantPass==0?.92f:variantPass==1?1.055f:.813f):
                    (variantPass==0?.91f:variantPass==1?1.18f:1.04f);
                voice.pitch=gun?UnityEngine.Random.Range(.96f,1.04f):center+UnityEngine.Random.Range(-.019f,.019f);
                float level=volume*transfer*Mathf.Lerp(1,.46f,depthTarget/.62f);
                voice.PlayOneShot(clip,level);
                if(!gun){
                    var trail=at+flightDirection*(.38f+.17f*variantPass);
                    if(rocket){
                        // Blend the short air crack into the rising motor,
                        // rather than a separate pistol-like chirp before it.
                        Detail("BulletPass",trail,volume*.22f,.73f+.12f*variantPass,.226f/voice.pitch,7);
                        Detail(variantPass==0?"flyby":"Snap",at,volume*(variantPass==0?.63f:.21f),
                            .59f+.11f*variantPass,.075f+.024f*variantPass,6);
                    }else{
                        Detail(variantPass==1?"flyby":"Snap",at,volume*(variantPass==1?.81f:.19f),
                            .87f+.2f*variantPass,.012f,5);
                        if(variantPass==2)Detail("BulletPass",trail,volume*.26f,.76f,.046f,5);
                    }
                }
                return;
            }
            bool ping=key is "ArmorPing" or "metal-ricochet";
            bool falling=key=="structure-collapse",ceramic=key=="ceramic";
            // A wall break and its chip callback can describe the same impact.
            // Keep separate sources when the other wall is spatially distinct.
            if(falling){
                if(Time.time-lastCollapse<.09f&&(collapseAt-at).sqrMagnitude<9)return;
                lastCollapse=Time.time;collapseAt=at;
            }
            if(key is "window" or "small"){
                if(Time.time-lastTinkle<.034f&&(tinkleAt-at).sqrMagnitude<2.25f)return;
                lastTinkle=Time.time;tinkleAt=at;
            }
            int variant=ping?pingVariant++%3:falling?collapseVariant++%3:ceramic?ceramicVariant++%3:0;
            float pitch=blast?UnityEngine.Random.Range(.967f,1.032f):UnityEngine.Random.Range(.94f,1.06f);
            if(ping)pitch*=.81f+.155f*variant;
            if(ceramic)pitch*=volume>.5f?.75f+.085f*variant:1.09f+.08f*variant;
            if(falling)pitch*=.79f+.092f*variant;
            float near=blast?15:falling?5:ping?3:key=="water-impact"?2:1.1f;
            var bank=blast?blasts:ping||falling||ceramic?impacts:debrisVoices;
            var source=Impact(bank,at,volume,near,range,pitch);
            if(!source)return;
            source.clip=clip;
            if(blast&&effects.TryGetValue("blast-body",out var impact)&&clip!=impact){
                source.PlayOneShot(clip,.73f);
                source.PlayOneShot(impact,.43f);
            }else source.Play();

            // Independent pitch and onset leave the direct hit localized.
            if(ping){
                Detail(key=="ArmorPing"?"metal-ricochet":"ArmorPing",at,volume*.56f,.78f+.13f*variant,.012f,29);
                Detail("BulletPass",at,volume*.30f,1.28f-.19f*variant,.038f+.018f*variant,22);
            }else if(falling){
                Detail(variant==0?"timber":"wood-splinter",at,volume*.69f,.81f+.13f*variant,.029f,35);
                string rubble=(collapseVariant&1)==0?"Rubble0":"Rubble1";
                Detail(effects.ContainsKey(rubble)?rubble:"structure-collapse",at+Vector3.down*.52f,volume*.76f,.91f+.085f*variant,.058f+.014f*variant,60);
            }else if(ceramic){
                Detail("rock-contact",at,volume*.63f,1.39f-.12f*variant,.015f,17);
                if(volume>.5f)Detail("window",at+Vector3.down*.31f,volume*.26f,1.27f+.08f*variant,.095f+.04f*variant,20);
            }
        }

        internal void SetJetSource(AudioSource source){
            source.playOnAwake=false;source.loop=true;
            Space(source,55);
            source.dopplerLevel=.28f;source.volume=0;
            if(effects.TryGetValue("JetRoar",out var jet))source.clip=jet;
        }
        internal void StartJet(AudioSource source){
            if(!source.clip)return;
            source.pitch=.84f;
            source.Play();
            if(effects.TryGetValue("venue-fire",out var ignition))source.PlayOneShot(ignition,.57f);
        }
        internal static void MixJet(AudioSource source,float age,float elapsed,float dt){
            float pressure=Mathf.SmoothStep(.84f,1,Mathf.Clamp01(elapsed*4.6f));
            float ripple=.031f*Mathf.Sin(elapsed*19.7f)+.017f*Mathf.Sin(elapsed*43.1f);
            bool lit=age<.14f;
            source.pitch=Mathf.MoveTowards(source.pitch,lit?pressure+ripple:.74f,dt*1.9f);
            source.volume=Mathf.MoveTowards(source.volume,lit?.86f+ripple:0,dt*(lit?14:4));
            if(!lit&&source.volume==0)source.Stop();
        }

        public AudioSource WorldLoop(string key,Vector3 at,Transform parent,float volume)
        {
            if(!effects.TryGetValue(key,out var clip)) return null;
            var source=WorldSource(key,at,parent,volume);
            source.clip=clip;
            source.loop=true;
            source.Play();
            return source;
        }

        // Reuse short positional voices. Never steal one while it is playing.
        readonly List<AudioSource> footVoices=new(12);
        internal int ReusedSteps {get;private set;}
        internal void DemoFoot(string key,bool running,Vector3 at)
        {
            var distance=Vector3.Distance(at,Ear);
            if(distance>=24 || !banks.TryGetValue(key+(running ? "Run" : "Walk"),out var clips)) return;
            float far=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.8f,18f,distance));
            var volume=(running?.228f:.17f)*Mathf.Lerp(1f,.39f,far);
            AudioSource source=null;
            foreach(var voice in footVoices)
                if(voice&&!voice.isPlaying){source=voice;ReusedSteps++;break;}

            if(!source){
                if(footVoices.Count>=12)return;
                source=WorldSource("Demo footstep",at,transform,volume);
                source.spatialBlend=1;
                Space(source,24);
                source.gameObject.AddComponent<AudioLowPassFilter>().lowpassResonanceQ=.64f;
                var ground=source.gameObject.AddComponent<AudioHighPassFilter>();
                ground.cutoffFrequency=135;ground.highpassResonanceQ=.63f;
                footVoices.Add(source);
            }
            volume*=PortalGain(at+Vector3.up*.075f,out float ceilingHz);
            source.GetComponent<AudioLowPassFilter>().cutoffFrequency=Mathf.Min(ceilingHz,Mathf.Lerp(4100,1850,far));
            source.transform.position=at;
            source.volume=volume;
            source.clip=clips[UnityEngine.Random.Range(0,clips.Count)];
            source.Play();
        }

        static AudioSource WorldSource(string key,Vector3 at,Transform parent,float volume)
        {
            var node=new GameObject(key+" sound");
            node.transform.SetParent(parent);
            node.transform.position=at;
            var source=node.AddComponent<AudioSource>();
            Space(source,14);
            source.volume=volume;
            source.playOnAwake=false;
            return source;
        }

        public void WaterDepth(float amount) => depthTarget=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.205f,amount))*.62f;

        internal int TakeOffs,Landings;
        internal void TakeOff(){
            var air=ActionClip("Jump");
            if(air){steps.PlayOneShot(air,.42f);TakeOffs++;}
        }
        internal static string LandingBank(string ground,string fixture){
            if(fixture=="metal"||ground=="metal")return "Ring";
            if(fixture=="wood"||ground is "indoorWood" or "outdoorWood" or "mat")return "Hollow";
            if(ground is "grass" or "dirt" or "dirtLeaf" or "outdoorGravel" or "sand")return "Soil";
            return "Paved";
        }
        public void Land(RaycastHit floor,float speed,string ground)
        {
            var marker=floor.collider?floor.collider.GetComponent<ValleySurface>():null;
            var material=marker?marker.bank:"outdoorStone";
            var fixture=floor.collider?floor.collider.GetComponentInParent<ValleyFixture>():null;
            if(ValleyWeather.Storm&&marker&&!marker.stair&&
                (material is "terrain" or "outdoorPath" or "outdoorWood" or "asphalt")&&Puddle(floor.point,floor.normal.y))
                Play(steps,"poolRun",.52f,.96f);
            else{
                var bank=LandingBank(material=="terrain"?ground:material,fixture?fixture.ImpactMaterial:null);
                var contact=ActionClip(bank);
                if(contact){steps.PlayOneShot(contact,Mathf.Lerp(.45f,.82f,Mathf.InverseLerp(4,9,speed)));Landings++;}
                if(speed>=6&&bank=="Paved")Play(steps,"rockHeavyLand",.26f,.94f);
            }
            if(speed>6.15f) Play(breath,"landingEffort",.38f,.96f);
        }

        AudioClip WaterLoop()
        {
            const int rate=24000, length=rate*5;
            var rng=new System.Random(20010818);
            var values=new float[length];
            float fast=0, slow=0, drift=0;
            for(var i=0;i<length;i++)
            {
                var n=(float)rng.NextDouble()*2-1;
                fast+=.37f*(n-fast);
                slow+=.018f*(n-slow);
                drift+=.002f*(n-drift);
                var phase=i*2*Mathf.PI/length;
                var level=.85f+.095f*Mathf.Sin(phase*7)+.062f*Mathf.Sin(phase*13+1.4f);
                values[i]=level*(fast*.30f+slow*.45f+drift*1.1f-n*.066f);
            }
            for(var i=0;i<256;i++)
            {
                var end=length-256+i;
                values[end]=Mathf.Lerp(values[end],values[0],i/255f);
            }
            var loop=AudioClip.Create("Broad valley waterfall",length,1,rate,false);
            loop.SetData(values,0);
            return loop;
        }

        internal static float StepDistance(bool running,bool stairs)=>(running?1.14f:.91f)*(stairs?.79f:1);

        // Mirror SummerClouds.hlsl and the puddle mask in ValleySurface.
        static float Cell(float x,float z){
            static float Frac(float f)=>f-Mathf.Floor(f);
            float a=Frac(x*.1031f),b=Frac(z*.1030f),c=Frac(x*.0973f);
            float d=a*(b+33.33f)+b*(a+33.33f)+c*(c+33.33f);
            return Frac(((a+d)+(b+d))*(c+d));
        }
        static float PoolNoise(Vector2 q){
            float x=Mathf.Floor(q.x),z=Mathf.Floor(q.y);
            float u=Mathf.SmoothStep(0,1,q.x-x),v=Mathf.SmoothStep(0,1,q.y-z);
            return Mathf.Lerp(Mathf.Lerp(Cell(x,z),Cell(x+1,z),u),Mathf.Lerp(Cell(x,z+1),Cell(x+1,z+1),u),v);
        }
        internal static bool Puddle(Vector3 p, float up){
            var q=new Vector2(p.x*.68f,p.z*.37f);
            return up>.93f && PoolNoise(q)*.79f+PoolNoise(q*3.7f)*.21f>.64f;
        }
        internal static string Contact(string material,bool shallow,bool prone,bool running){
            if(shallow)return prone?"poolCrawl":running?"poolRun":"poolWalk";
            if(!prone)return null;
            return material switch{
                "grass"=>"grassCrawl",
                "dirtLeaf" or "dirt" or "outdoorGravel"=>"leafCrawl",
                "indoorWood" or "outdoorWood" or "mat"=>"woodCrawl",
                _=>"roadCrawl"
            };
        }
        internal bool RecordedContact(string key)=>banks.TryGetValue(key,out var clips)&&clips.Count>=3;
        string lastContact;

        public void Move(float travelled,float rise,bool running,bool grounded,bool wet,RaycastHit floor,string groundBank,bool prone,bool swimming,int stepCue=-1)
        {
            var dt=Time.deltaTime;
            if (travelled>.0001f && grounded && !swimming)
            {
                distance+=travelled;
                var marker=floor.collider ? floor.collider.GetComponent<ValleySurface>() : null;
                var material=marker?.bank ?? "outdoorStone";
                if(material=="terrain") material=groundBank;
                if(material=="indoorWood") material="outdoorWood";
                bool pool=wet || (ValleyWeather.Storm && marker && !marker.stair &&
                    (marker.bank is "terrain" or "outdoorPath" or "outdoorWood" or "asphalt") &&
                    Puddle(floor.point,floor.normal.y));
                var contact=Contact(material,pool,prone,running);
                if(contact!=lastContact){
                    distance=contact==null?0:prone?.52f:StepDistance(running,false)*.73f;
                    lastContact=contact;
                }
                if(contact==null && material=="grass")
                {
                    brushDistance+=travelled;
                    if(brushDistance>.73f)
                    {
                        brushDistance=0;
                        Play(steps,"grassBrush",running ? .28f : .17f,1.03f);
                    }
                }
                else brushDistance=0;
                var stride=prone?.73f:StepDistance(running,marker&&marker.stair);
                if(stepCue>=0)distance=Mathf.Min(distance,stride);
                if (stepCue>=0?stepCue>0:distance>=stride)
                {
                    distance=stepCue>=0?0:distance-stride;
                    var name=material+(running ? "Run" : "Walk");
                    if(marker && marker.stair)
                        name=(material.Contains("Wood",StringComparison.OrdinalIgnoreCase) ? "wood" : "rock")+
                            (rise<-.001f ? "StairDown" : "StairUp");
                    float gain=prone?.41f:running?.50f:.39f;
                    // More frequent contacts must not make the foley dominate
                    // the same ambience in the closer, shorter stride.
                    if(stepCue>=0)gain*=running?.967f:.907f;
                    Play(steps,contact??name,gain,.96f+UnityEngine.Random.value*.08f);
                }
            }
            else distance=Mathf.Max(0,distance-dt*.7f);

            bool exerting=running&&travelled>.008f;
            fatigue=Mathf.Clamp01(fatigue+dt*(exerting ? .17f : -.13f));
            breath.volume=Mathf.Lerp(breath.volume,exerting?.45f:.365f,1-Mathf.Exp(-dt*2.4f));
            nextBreath-=dt;
            if (wet || nextBreath>0) return;
            if (fatigue>.15f)
            {
                hadEffort=true;
                var key = exerting ? fatigue>.65f ? "runBreathHard" : fatigue>.39f ? "runBreathMedium" : "runBreathLight" : "recoveryBreath";
                nextBreath=Play(breath,key,Mathf.Lerp(.205f,.452f,Mathf.SmoothStep(0,1,fatigue)),exerting ? 1.05f : .90f);
            }
            else if (hadEffort)
            {
                hadEffort=false;
                nextBreath=Play(breath,"deepBreath",.24f,.92f);
            }
        }

        public void CycleBreath(float dt,float effort)
        {
            breath.volume=Mathf.Lerp(breath.volume,.445f,1-Mathf.Exp(-dt*2.4f));
            var previousFatigue=fatigue;
            fatigue=Mathf.Lerp(fatigue,Mathf.Clamp01(effort*.90f),1-Mathf.Exp(-dt*(effort>fatigue?1.8f:.65f)));
            // Upgrade the next recorded breath as the rider begins a steep climb.
            if(previousFatigue<=.65f&&fatigue>.65f)nextBreath=Mathf.Min(nextBreath,.18f);
            nextBreath-=dt;
            if(nextBreath>0)return;
            if(fatigue>.15f)
            {
                hadEffort=true;
                var key=effort>.22f?fatigue>.65f?"runBreathHard":fatigue>.39f?"runBreathMedium":"runBreathLight":"recoveryBreath";
                nextBreath=Play(breath,key,Mathf.Lerp(.22f,.535f,fatigue),effort>.22f?1.05f:.90f);
            }
            else if(hadEffort)
            {
                hadEffort=false;nextBreath=Play(breath,"deepBreath",.24f,.92f);
            }
        }

        internal void DuffelDrop(Vector3 at){
            if(!banks.TryGetValue("supply-duffel",out var clips)||clips.Count==0)return;
            var source=WorldSource("Duffel landing",at,transform,PortalGain(at,out _));
            source.clip=clips[0];
            source.pitch=.79f;
            // Reuse the recorded bag impact between the two zipper strokes.
            source.time=Mathf.Min(1.24f,source.clip.length*.52f);
            source.Play();
            UnityEngine.Object.Destroy(source.gameObject,.62f);
        }
        public void Search(string kind)
        {
            resupply.Stop();
            SearchBank=kind;
            if(kind!=null) Play(resupply,"supply-"+kind,.68f,1);
        }

        float Play(AudioSource source,string bank,float volume,float pitch)
        {
            if (!banks.TryGetValue(bank,out var clips) || clips.Count==0) return .42f;
            bool breathing=source==breath;
            var last=breathing?previousBreath:previous;
            int pick=breathing?actionRandom.Next(clips.Count):UnityEngine.Random.Range(0,clips.Count);
            if(clips.Count>1&&clips[pick]==last)pick=(pick+1)%clips.Count;
            var clip=clips[pick];
            float pause=0;
            if(breathing){
                // Keep the previous breath across intervening steps and rustles.
                // Let the exhale decay before the next attack, especially at rest.
                previousBreath=clip;BreathBank=bank;
                bool recovering=bank=="recoveryBreath"||bank=="deepBreath";
                float drift=(float)actionRandom.NextDouble()*2-1;
                // Preserve the end of each exhale. A fixed 1.22x and no
                // recovery gap made the hard bank pulse like a short loop.
                bool hard=bank=="runBreathHard";
                pitch*=(recovering?1.082f:1.034f)+drift*(recovering?.032f:.043f);
                volume*=Mathf.Lerp(.85f,1f,(float)actionRandom.NextDouble());
                float gap=(float)actionRandom.NextDouble();
                pause=recovering?Mathf.Lerp(.087f,.24f,gap):
                    hard?Mathf.Lerp(.046f,.138f,gap):Mathf.Lerp(.095f,.20f,gap);
            }else previous=clip;
            source.pitch=pitch;
            source.PlayOneShot(clip,volume);
            return clip.length/source.pitch+pause;
        }
    }
}
