using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleyAudio : MonoBehaviour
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
        AudioClip previous;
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
            if(!listener||(listener.position-at).sqrMagnitude>55*55)return;
            var sample=ActionClip("Arc");
            if(!sample)return;
            var source=WorldSource("Broken line",at,transform,.8f);
            source.minDistance=5;source.maxDistance=55;source.spatialBlend=1;
            source.clip=sample;source.Play();Destroy(source.gameObject,sample.length+.15f);
        }

        internal AudioClip ActionClip(string key){
            if(!actions.TryGetValue(key,out var bank))return null;
            int i;
            if(bank.Count>1&&previousAction.TryGetValue(key,out int skip)){
                i=actionRandom.Next(bank.Count-1);
                if(i>=skip)i++;
            }else i=actionRandom.Next(bank.Count);
            previousAction[key]=i;
            return bank[i];
        }
        internal int OpenedDoors,ClosedDoors;
        internal void DoorCue(Vector3 at,bool opening,bool sliding=false){
            if(!listener||(listener.position-at).sqrMagnitude>18*18)return;
            void Play(string key,float delay,float amount){
                var clip=ActionClip(key);
                if(!clip)return;
                var speaker=WorldSource(key,at,transform,amount);
                speaker.clip=clip;
                speaker.dopplerLevel=0;
                speaker.spatialBlend=1;
                speaker.minDistance=2.4f;
                speaker.maxDistance=18;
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
        internal void CaseRing(Vector3 point,bool ground,int ordinal){
            if(!listener||(point-listener.position).sqrMagnitude>18*18)return;
            var clip=ActionClip("Eject")??ActionClip("Latch");
            if(!clip)return;
            var voice=WorldSource("Tumbling brass",point,transform,ground?.26f:.17f);
            voice.pitch=(ground?1.37f:1.79f)+.055f*(ordinal%4);
            var filter=voice.gameObject.AddComponent<AudioHighPassFilter>();
            filter.cutoffFrequency=ground?950:1800;
            // Keep individual transients distinct even when several cases clear in one frame.
            double now=AudioSettings.dspTime;
            double when=System.Math.Max(now+.008,nextBrassContact);
            nextBrassContact=when+(ground?.033:.024);
            voice.clip=clip;
            voice.PlayScheduled(when);
            if(ground)BrassLandings++;else BrassRings++;
            Destroy(voice.gameObject,(float)(when-now)+clip.length+.12f);
        }
        internal void MeleeCue(Vector3 at,bool hit,bool blade){
            var clip=hit?softImpact:swing;
            if(!clip||Vector3.Distance(at,listener.position)>22)return;
            var source=WorldSource("Melee",at,transform,hit?.71f:.43f);
            source.pitch=(blade?1.17f:.88f)*UnityEngine.Random.Range(.94f,1.06f);
            source.clip=clip;source.Play();Destroy(source.gameObject,clip.length/.8f+.12f);
        }
        internal int SmsPresses {get;private set;}
        internal void SmsButton(){
            if(!phoneKey)return;
            SmsPresses++;
            cues.pitch=1;
            cues.PlayOneShot(phoneKey,.31f);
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
            steps.volume=.465f;
            var contactFilter=steps.gameObject.AddComponent<AudioHighPassFilter>();
            contactFilter.cutoffFrequency=82;contactFilter.highpassResonanceQ=.66f;
            var tread=steps.gameObject.AddComponent<AudioLowPassFilter>();
            tread.cutoffFrequency=3850;tread.lowpassResonanceQ=.62f;
            breath=Source("Najin breathing");breath.volume=.54f;
            var breathRumble=breath.gameObject.AddComponent<AudioHighPassFilter>();
            breathRumble.cutoffFrequency=175;
            breathRumble.highpassResonanceQ=.72f;
            var breathHiss=breath.gameObject.AddComponent<AudioLowPassFilter>();
            breathHiss.cutoffFrequency=3900;
            breathHiss.lowpassResonanceQ=.75f;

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
            foreach(var group in actions.Values)foreach(var sample in group)Prepare(sample);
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
            falls.spatialBlend=.46f;
            falls.minDistance=32;
            falls.maxDistance=88;
            falls.clip=WaterLoop();
            fallsFilter=falls.gameObject.AddComponent<AudioLowPassFilter>();
            falls.volume=0;
            falls.Play();
        }

        void Update()
        {
            if (world.Map == null) return;
            var at=world.Map.FallPoint(listener.position);
            falls.transform.position=at;
            var range=Vector3.Distance(at,listener.position);
            falls.volume=.62f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,74,range)))*(1-.82f*depthTarget);
            Fade(depth,depthTarget,Time.deltaTime);
            var cutoff=Mathf.Lerp(22000,610,Mathf.SmoothStep(0,1,depth.volume/.47f));
            cueFilter.cutoffFrequency=motorFilter.cutoffFrequency=boosterFilter.cutoffFrequency=fallsFilter.cutoffFrequency=cutoff;
        }

        AudioSource Source(string name)
        {
            var child=new GameObject(name);
            child.transform.SetParent(transform,false);
            var source=child.AddComponent<AudioSource>();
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

        public void Cue(string name,float volume=1)
        {
            if(!effects.TryGetValue(name,out var clip)) return;
            LastCue=name;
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
            Fade(mechanism,mechanismTarget,dt);
            Fade(booster,boosterTarget,dt*1.65f);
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
            if((at-listener.position).sqrMagnitude>64*64||AudioListener.pause)return null;
            if(!treeRecording)treeRecording=Resources.Load<AudioClip>("HouseArmor/TreeFall");
            if(!treeRecording)return null;
            var voice=WorldSource("Timber",at,transform,.98f);
            voice.spatialBlend=1;
            voice.dopplerLevel=0;
            voice.minDistance=5;
            voice.maxDistance=64;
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

        public void WorldCue(string key,Vector3 at,float volume)
        {
            bool blast=key is "blast" or "wreck", water=key is "water-impact" or "water-stroke" or "water-wade";
            bool gun=key is "shot-rifle" or "shot-smg" or "shot-pistol";
            float range=gun ? 165 : blast ? 200 : key=="water-impact" ? 42 : 20;
            // Do not allocate scene objects for distant impact and collapse clips.
            if(key is "ArmorPing" or "metal-ricochet")range=46;
            else if(key=="structure-collapse")range=85;
            else if(!gun&&!blast&&!water)range=32;
            float distance=listener?Vector3.Distance(at,listener.position):0;
            if(distance>=range) return;
            AudioClip clip;
            var recording=key=="ceramic" && !worldCues.ContainsKey(key) ? "small" : key;
            if(key=="flyby"&&effects.TryGetValue("BulletPass",out var pass))clip=pass;
            else if(key=="wreck")clip=ActionClip("Wreck")??NextBlast();
            else if(worldCues.TryGetValue(recording,out var choices)) clip=blast?NextBlast():choices[UnityEngine.Random.Range(0,choices.Count)];
            else if(blast && effects.TryGetValue("blast-body",out var body)) clip=body;
            else if(!effects.TryGetValue(key,out clip)) return;
            LastWorldCue=key;
            if(gun||key=="flyby"||key=="RocketPass"){
                var pool=gun?gunVoices:passVoices;
                AudioSource voice=null;
                foreach(var candidate in pool)
                    if(!candidate.isPlaying){voice=candidate;break;}
                if(!voice){
                    if(pool.Count>=(gun?16:6))return;
                    voice=WorldSource(key,at,transform,1);
                    voice.spatialBlend=1;
                    voice.priority=gun?78:35;
                    voice.dopplerLevel=0;
                    voice.maxDistance=gun?range:6;
                    voice.minDistance=gun?7:2.3f;
                    pool.Add(voice);
                }
                voice.transform.position=at;
                voice.pitch=gun?UnityEngine.Random.Range(.96f,1.04f):
                    key=="RocketPass"?UnityEngine.Random.Range(.78f,1.07f):UnityEngine.Random.Range(.88f,1.22f);
                float level=volume*Mathf.Lerp(1,.46f,depthTarget/.62f);
                voice.PlayOneShot(clip,level);
                if(key=="RocketPass"&&effects.TryGetValue("BulletPass",out var edge))
                    voice.PlayOneShot(edge,level*.28f);
                return;
            }
            var source=WorldSource(key,at,transform,volume);
            source.clip=clip;
            if(key=="structure-collapse"){source.spatialBlend=1;source.maxDistance=range;}
            source.pitch=UnityEngine.Random.Range(blast ? .967f : .92f,blast ? 1.032f : 1.08f)*(key=="ceramic" ? .78f : 1);
            if(key=="ArmorPing"||key=="metal-ricochet"){
                source.pitch=UnityEngine.Random.Range(.78f,1.18f);
                source.maxDistance=46;
                if(effects.TryGetValue("BulletPass",out var whine))source.PlayOneShot(whine,.27f);
            }
            float seconds=clip.length;
            if(blast || water)
            {
                source.spatialBlend=1;
                source.maxDistance=range;
                source.minDistance=blast ? 15f : key=="water-impact" ? 2.0f : 1.1f;
                source.dopplerLevel=0;
                source.priority=blast ? 43 : 113;
                var filter=source.gameObject.AddComponent<AudioLowPassFilter>();
                var air=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,range,distance));
                filter.cutoffFrequency=Mathf.Lerp(Mathf.Lerp(14000,blast?3400:1800,air),720,depthTarget/.62f);
                source.volume*=Mathf.Lerp(1,.46f,depthTarget/.62f);
            }
            if(blast && effects.TryGetValue("blast-body",out var impact) && clip!=impact)
            {
                source.PlayOneShot(clip,.73f);
                source.PlayOneShot(impact,.43f);
                seconds=Mathf.Max(seconds,impact.length);
            }
            else source.Play();
            Destroy(source.gameObject,seconds/source.pitch+.15f);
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
            var distance=Vector3.Distance(at,listener.position);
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
                source.minDistance=1.6f;
                source.maxDistance=24;
                source.gameObject.AddComponent<AudioLowPassFilter>().lowpassResonanceQ=.64f;
                var ground=source.gameObject.AddComponent<AudioHighPassFilter>();
                ground.cutoffFrequency=95;ground.highpassResonanceQ=.66f;
                footVoices.Add(source);
            }
            source.GetComponent<AudioLowPassFilter>().cutoffFrequency=Mathf.Lerp(4100,1850,far);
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
            source.spatialBlend=.87f;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.minDistance=1.1f;
            source.maxDistance=14;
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

        public void Move(float travelled,float rise,bool running,bool grounded,bool wet,RaycastHit floor,string groundBank,bool prone,bool swimming)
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
                        Play(steps,"grassBrush",running ? .36f : .22f,1.03f);
                    }
                }
                else brushDistance=0;
                var stride=prone?.73f:StepDistance(running,marker&&marker.stair);
                if (distance>=stride)
                {
                    distance-=stride;
                    var name=material+(running ? "Run" : "Walk");
                    if(marker && marker.stair)
                        name=(material.Contains("Wood",StringComparison.OrdinalIgnoreCase) ? "wood" : "rock")+
                            (rise<-.001f ? "StairDown" : "StairUp");
                    Play(steps,contact??name,prone?.41f:running ? .50f : .39f, .96f+UnityEngine.Random.value*.08f);
                }
            }
            else distance=Mathf.Max(0,distance-dt*.7f);

            bool exerting=running&&travelled>.008f;
            fatigue=Mathf.Clamp01(fatigue+dt*(exerting ? .17f : -.13f));
            breath.volume=Mathf.Lerp(breath.volume,exerting?.49f:.405f,1-Mathf.Exp(-dt*2.4f));
            nextBreath-=dt;
            if (wet || nextBreath>0) return;
            if (fatigue>.15f)
            {
                hadEffort=true;
                var key = exerting ? fatigue>.65f ? "runBreathHard" : fatigue>.39f ? "runBreathMedium" : "runBreathLight" : "recoveryBreath";
                nextBreath=Play(breath,key,Mathf.Lerp(.205f,.50f,Mathf.SmoothStep(0,1,fatigue)),exerting ? 1.05f : .90f);
            }
            else if (hadEffort)
            {
                hadEffort=false;
                nextBreath=Play(breath,"deepBreath",.24f,.92f);
            }
        }

        public void CycleBreath(float dt,float effort)
        {
            breath.volume=Mathf.Lerp(breath.volume,.49f,1-Mathf.Exp(-dt*2.4f));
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
                nextBreath=Play(breath,key,Mathf.Lerp(.22f,.62f,fatigue),effort>.22f?1.05f:.90f);
            }
            else if(hadEffort)
            {
                hadEffort=false;nextBreath=Play(breath,"deepBreath",.24f,.92f);
            }
        }

        internal void DuffelDrop(Vector3 at){
            if(!banks.TryGetValue("supply-duffel",out var clips)||clips.Count==0)return;
            var source=WorldSource("Duffel landing",at,transform,1);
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
            if(source==breath)BreathBank=bank;
            var clip=clips[UnityEngine.Random.Range(0,clips.Count)];
            if (clips.Count>1 && clip==previous) clip=clips[(clips.IndexOf(clip)+1)%clips.Count];
            previous=clip;
            source.pitch=source==breath?pitch*1.16f:pitch;
            source.PlayOneShot(clip,volume);
            return clip.length/source.pitch;
        }
    }
}
