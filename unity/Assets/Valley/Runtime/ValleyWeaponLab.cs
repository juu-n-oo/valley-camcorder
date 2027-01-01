using UnityEngine;

namespace ValleyCamcorder
{
    // This component is only attached by ReviewIndex with --arms-review --weapon-lab.
    internal sealed class ValleyWeaponLab : MonoBehaviour
    {
        static readonly string[] Phrases={
            "Idle","Breathe","Equip","First equip","Holster","Switch","Inspect","Hip","Point","ADS",
            "Raise sights","Lower sights","Single","Burst","Automatic","Recover","Last","Dry","Reload","Empty",
            "Cancel","Run","Sprint","Walk","Crouch","Jump","Land","At wall","Lower","Raise"
        };
        static readonly string[] Rates={"0.1","0.25","0.5","1","2"};
        static readonly float[] Speeds={.1f,.25f,.5f,1,2};
        const float Quantum=1f/60;
        ValleyPlayer player;
        ValleyNajin figure;
        int poseTicks;
        ValleyEquipment gear;
        ValleyTouchAudio mix;
        ValleyWeather weather;
        Camera orbit;
        BoxCollider wall;
        float range;
        void Clearance(float distance){
            if(!wall){
                wall=new GameObject("Review clearance plane").AddComponent<BoxCollider>();
                wall.size=new Vector3(3,2.6f,.05f);
            }
            var rotation=Quaternion.Euler(0,heading,0);
            wall.transform.SetPositionAndRotation(start+Vector3.up*.85f+rotation*Vector3.forward*(distance+.025f),rotation);
            wall.enabled=true;
            range=distance;
            Physics.SyncTransforms();
        }
        Light keyLight;
        int action=6,slot,speed=3,tick,seek=-1,sky;
        float phase,ms,azimuth=-31,elevation=8,distance=.82f;
        bool play=true,loop=true,free,bones=true,pads,targets=true,reset=true;
        Vector3 start,pan;
        float heading;
        int Id=>ValleyTape.BenchIds[slot];
        int StartFrame=>Id==5?183:58;
        int End=>action==6?StartFrame+Mathf.CeilToInt(ValleyEquipment.Phrase(Id).length*60)+18:
            action is 18 or 19 or 20?StartFrame+(Id==1?900:Id==5?400:ValleyEagle.IsBeltGun(Id)?465:325):StartFrame+158;
        internal void Open(ValleyPlayer p,int id){
            player=p;gear=p.Equipment;mix=p.sound.Touch;
            figure=p.GetComponent<ValleyNajin>();
            if(p.StrategicView){
                p.StrategicView.OpenSurvey=false;
                p.StrategicView.BenchOverlay=this;
            }
            slot=System.Array.IndexOf(ValleyTape.BenchIds,id);
            weather=p.GetComponent<ValleyWeather>();
            start=p.transform.position;heading=p.transform.eulerAngles.y;
            var holder=new GameObject("Review orbit");
            orbit=holder.AddComponent<Camera>();orbit.CopyFrom(p.view);orbit.enabled=false;
            orbit.depth=p.view.depth+10;orbit.nearClipPlane=.007f;
            keyLight=holder.AddComponent<Light>();keyLight.type=LightType.Spot;
            keyLight.range=3;keyLight.spotAngle=85;keyLight.intensity=1;keyLight.enabled=false;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        void OnDestroy(){
            if(player&&player.StrategicView&&player.StrategicView.BenchOverlay==this)
                player.StrategicView.BenchOverlay=null;
            if(figure)figure.ReviewStepSeconds=null;
            if(orbit)Destroy(orbit.gameObject);
            if(wall)Destroy(wall.gameObject);
            if(mix!=null){mix.Scrubbing=false;mix.ReviewEvent=null;}
        }
        void Restart(){
            reset=false;
            phase=0;tick=0;
            if(wall)wall.enabled=false;
            player.Warp(start,heading);
            player.shotMotion=default;
            player.BenchBegin(Id);
            gear.SetLabStart(Id,action==3);
            player.Step(Quantum,new ValleyPlayer.Controls{slot=Id});
            if((action is 16 or 17 or 18 or 19 or 20)&&!ValleyMelee.IsWeapon(Id)&&(Id<30||ValleyEagle.IsFirearm(Id)))
                gear.BenchFill(action==16?1:action==18?Mathf.Max(1,gear.Capacity/2):0);
        }
        internal bool CheckPassed { get; private set; }
        internal System.Collections.IEnumerator Check(System.Action<string> capture){
            // Drive the same seek, pause and orbit code as the visible desk.
            // Never call Frame manually or advance the preview through Update twice.
            var eof=new WaitForEndOfFrame();
            int first=mix.Serial;
            play=loop=false;reset=true;action=6;
            bones=pads=targets=false;
            int target=StartFrame+Mathf.RoundToInt(ValleyEquipment.Phrase(Id).length*27);
            seek=target;
            int budget=120;
            do{yield return null;}while(seek>=0&&--budget>0);
            yield return eof;
            bool active=tick==target&&gear.Observing&&!mix.Scrubbing;
            float phaseAtTarget=gear.InspectPhase;
            var original=gear.CarryEnd;
            capture("Lab-Inspect");
            yield return null;yield return eof;
            bool paused=tick==target&&Mathf.Abs(phaseAtTarget-gear.InspectPhase)<.00001f;
            int beforeStep=mix.Serial;
            seek=target+1;
            yield return null;yield return eof;
            bool advanced=tick==target+1&&gear.InspectPhase>phaseAtTarget&&!mix.Scrubbing;
            free=bones=pads=targets=true;
            seek=target;
            do{yield return null;}while(seek>=0&&--budget>0);
            yield return eof;
            float driftMm=Vector3.Distance(original,gear.CarryEnd)*1000;
            bool restored=tick==target&&Mathf.Abs(phaseAtTarget-gear.InspectPhase)<.00001f&&orbit.enabled&&!mix.Scrubbing;
            capture("Lab-Orbit");
            free=bones=pads=targets=false;
            // Use the regular playback accumulator for one live event. Do not
            // count markers emitted during muted timeline seeking as playback.
            int beforeLive=mix.Serial;
            int played=mix.Played;
            speed=4;play=reset=true;
            float until=Time.realtimeSinceStartup+15;
            while((reset||tick<target)&&Time.realtimeSinceStartup<until)yield return null;
            play=false;yield return eof;
            bool live=tick>=target&&!orbit.enabled&&mix.Serial>beforeLive&&mix.Played>played;
            CheckPassed=active&&paused&&advanced&&restored&&live;
            Debug.Log($"LAB-CHECK id={Id} check={CheckPassed} inspect={active} paused={paused} advanced={advanced} restored={restored} playback={live} phase={phaseAtTarget:F4} target={target} repeatMm={driftMm:F3} markers={beforeStep-first} events={mix.Serial-beforeLive} played={mix.Played-played}");
        }
        // Render the same contact beats at native and quarter speed. Leave
        // the slide, hand pose and sound scheduler on the live Frame path.
        int stopAt=int.MaxValue;
        ValleyMixTap take;
        bool recording;
        internal System.Collections.IEnumerator CompareRates(string folder,System.Action<string> capture){
            var eof=new WaitForEndOfFrame();
            int frames=Mathf.CeilToInt(ValleyEquipment.Phrase(Id).length*60);
            var beats=new[]{.14f,.27f,.39f,.56f,.70f,.90f,1.0f};
            var samples=new float[beats.Length];
            var listener=player.view.GetComponent<AudioListener>();
            bool listen=listener&&listener.isActiveAndEnabled&&!AudioListener.pause;
            recording=true;free=bones=pads=targets=loop=false;
            for(int pass=0;pass<2;pass++){
                string key=$"Lab-{Id:D2}-"+(pass==0?"100":"025");
                speed=pass==0?3:1;action=6;play=false;reset=true;seek=StartFrame;
                int guard=120;
                do{yield return null;}while(seek>=0&&--guard>0);
                yield return eof;
                if(tick!=StartFrame||mix.Scrubbing){CheckPassed=false;break;}
                yield return new WaitForSecondsRealtime(.16f);
                int cue=mix.Serial,played=mix.Played,lost=mix.Missing,count=0;
                float delta=0;
                if(listen){
                    take=player.view.gameObject.AddComponent<ValleyMixTap>();
                    take.StartTap(Mathf.CeilToInt(frames/(60*Speeds[speed]))+5);
                }
                float elapsed=Time.realtimeSinceStartup;
                float deadline=elapsed+frames/(60*Speeds[speed])*2+6;
                play=true;
                for(int i=0;i<beats.Length;i++){
                    stopAt=StartFrame+Mathf.RoundToInt(frames*beats[i])+(i==beats.Length-1?3:0);
                    while(tick<stopAt&&Time.realtimeSinceStartup<deadline)yield return null;
                    yield return eof;
                    if(tick!=stopAt)break;
                    if(i<beats.Length-1&&gear.Observing)count++;
                    if(pass==0)samples[i]=gear.InspectPhase;
                    else delta=Mathf.Max(delta,Mathf.Abs(samples[i]-gear.InspectPhase));
                    capture(key+"-"+i);
                    Debug.Log($"LAB-BEAT id={Id} rate={Rates[speed]} n={i} tick={tick} phase={gear.InspectPhase:F4} active={gear.Observing} sample={(take?take.Seconds:-1):F4}");
                }
                play=false;
                yield return new WaitForSecondsRealtime(.30f);
                float span=Time.realtimeSinceStartup-elapsed;
                bool signal=false;
                if(take){
                    take.Flush(System.IO.Path.Combine(folder,key+".wav"));
                    signal=take.HasSignal();
                    Destroy(take);take=null;
                }
                bool ok=count==beats.Length-1&&!gear.Observing&&delta<.0002f&&mix.Serial>cue&&mix.Played>played&&mix.Missing==lost&&signal;
                CheckPassed&=ok;
                Debug.Log($"LAB-TAKE id={Id} rate={Rates[speed]} beats={count} delta={delta:F6} wallSec={span:F2} events={mix.Serial-cue} played={mix.Played-played} heard={signal} ok={ok}");
            }
            stopAt=int.MaxValue;recording=false;
        }
        // --lab-recoil. Drive the same trigger edges through the live desk.
        // Compare the per-tick shoulder response, hand location and sound
        // markers instead of scaling timestamps in a pre-recorded take.
        internal System.Collections.IEnumerator CompareRecoilRates(string folder,System.Action<string> capture){
            var profile=ValleyGunFeel.For(Id);
            if(profile.rate==0){Debug.LogError("LAB-RECOIL requires a firing item");CheckPassed=false;yield break;}
            int crest=Mathf.CeilToInt(Mathf.PI*.25f/(profile.rate*Quantum));
            var stops=new[]{1,1+crest,8,12,15,23,27,39,78};
            var poses=new Vector3[stops.Length];
            var pressures=new float[stops.Length];
            var contacts=new Vector3[stops.Length];
            var baseline=new System.Collections.Generic.List<(int tick,ValleyTouchAudio.Event kind)>();
            var eof=new WaitForEndOfFrame();
            var listener=player.view.GetComponent<AudioListener>();
            bool listen=listener&&listener.isActiveAndEnabled&&!AudioListener.pause;
            recording=true;free=bones=pads=targets=loop=false;
            for(int pass=0;pass<2;pass++){
                string key=$"Burst-{Id:D2}-"+(pass==0?"100":"025");
                speed=pass==0?3:1;action=13;play=false;reset=true;seek=StartFrame;
                int guard=120;
                do{yield return null;}while(seek>=0&&--guard>0);
                yield return eof;
                if(tick!=StartFrame||mix.Scrubbing){CheckPassed=false;break;}
                yield return new WaitForSecondsRealtime(.18f);
                if(listen){
                    take=player.view.gameObject.AddComponent<ValleyMixTap>();
                    take.StartTap(10);
                }
                int events=0,before=gear.Shots,accents=mix.Rebounds,lost=mix.Missing,stock=gear.Ammo;
                int sourceCount=mix.ReboundPlays,sourceBusy=mix.ReboundBusy;
                float error=0,palm=0;
                bool match=true;
                void OnEvent(int weapon,ValleyTouchAudio.Event kind){
                    if(weapon!=Id)return;
                    if(pass==0)baseline.Add((tick,kind));
                    else match&=events<baseline.Count&&baseline[events]==(tick,kind);
                    events++;
                    Debug.Log($"LAB-BURST-CUE id={Id} rate={Rates[speed]} tick={tick} kind={kind} sample={(take?take.Seconds:-1):F5}");
                }
                mix.ReviewEvent=OnEvent;
                float deadline=Time.realtimeSinceStartup+17;
                play=true;
                for(int i=0;i<stops.Length;i++){
                    stopAt=StartFrame+stops[i];
                    while(tick<stopAt&&Time.realtimeSinceStartup<deadline)yield return null;
                    yield return eof;
                    if(tick!=stopAt){match=false;break;}
                    var grip=player.view.transform.InverseTransformPoint(player.hands.CurrentRight.PalmContact);
                    if(pass==0){
                        poses[i]=gear.motion.Rotation;
                        pressures[i]=gear.motion.Pressure;
                        contacts[i]=grip;
                    }else{
                        error=Mathf.Max(error,Vector3.Distance(poses[i],gear.motion.Rotation));
                        error=Mathf.Max(error,Mathf.Abs(pressures[i]-gear.motion.Pressure)*1000);
                        palm=Mathf.Max(palm,Vector3.Distance(contacts[i],grip));
                    }
                    capture(key+"-"+stops[i].ToString("D2"));
                }
                play=false;mix.ReviewEvent=null;
                yield return new WaitForSecondsRealtime(.28f);
                bool signal=false;
                if(take){
                    take.Flush(System.IO.Path.Combine(folder,key+".wav"));
                    signal=take.HasSignal();
                    Destroy(take);take=null;
                }
                int fired=gear.Shots-before,pulses=mix.Rebounds-accents;
                int plays=mix.ReboundPlays-sourceCount,busy=mix.ReboundBusy-sourceBusy;
                Debug.Log($"LAB-VOICE id={Id} rate={Rates[speed]} events={pulses} played={plays} busy={busy} last={(mix.ReboundClip?mix.ReboundClip.name:"-")}");
                bool ok=match&&events==baseline.Count&&fired>0&&fired==stock-gear.Ammo&&pulses==fired&&plays==fired&&
                    mix.Missing==lost&&error<.001f&&gear.motion.Rotation.magnitude<.01f&&signal;
                CheckPassed&=ok;
                Debug.Log($"LAB-BURST id={Id} rate={Rates[speed]} shots={fired} accents={pulses} events={events} error={error:F6} palmMm={palm*1000:F2} heard={signal} ok={ok}");
            }
            recording=false;stopAt=int.MaxValue;
        }
        // --lab-service. Listen to the live animation markers instead of
        // inferring audio timing from frame screenshots or replaying clips.
        // A 60 Hz step may issue more than one marker (seat/commit/regrip).
        internal System.Collections.IEnumerator CompareReloadRates(string folder,System.Action<string> capture){
            if(Id is not (6 or 7 or 9 or 10 or 11)){
                Debug.LogError("LAB-SERVICE requires an interchangeable magazine on 6,7,9,10 or 11");
                CheckPassed=false;
                yield break;
            }
            var first=new System.Collections.Generic.List<(int tick,ValleyTouchAudio.Event kind)>();
            var eof=new WaitForEndOfFrame();
            var listener=player.view.GetComponent<AudioListener>();
            bool listen=listener&&listener.isActiveAndEnabled&&!AudioListener.pause;
            recording=true;free=bones=pads=targets=loop=false;
            for(int pass=0;pass<2;pass++){
                string key=$"Service-{Id:D2}-"+(pass==0?"100":"025");
                speed=pass==0?3:1;action=19;play=false;reset=true;seek=StartFrame;
                stopAt=int.MaxValue;
                int guard=120;
                do{yield return null;}while(seek>=0&&--guard>0);
                yield return eof;
                if(tick!=StartFrame||mix.Scrubbing||gear.Ammo!=0){CheckPassed=false;break;}
                yield return new WaitForSecondsRealtime(.2f);
                int played=mix.Played,lost=mix.Missing,stolen=mix.Stolen;
                if(listen){
                    take=player.view.gameObject.AddComponent<ValleyMixTap>();
                    take.StartTap(17);
                }
                int events=0,release=-1,seat=-1,commit=-1,complete=-1;
                bool match=true;
                void OnEvent(int weapon,ValleyTouchAudio.Event kind){
                    if(weapon!=Id)return;
                    if(pass==0)first.Add((tick,kind));
                    else match&=events<first.Count&&first[events]==(tick,kind);
                    events++;
                    if(kind==ValleyTouchAudio.Event.ComponentDetach)release=tick;
                    if(kind==ValleyTouchAudio.Event.ComponentSeat)seat=tick;
                    if(kind==ValleyTouchAudio.Event.ReloadCommit)commit=tick;
                    if(kind==ValleyTouchAudio.Event.ReloadComplete){complete=tick;stopAt=tick+1;}
                    Debug.Log($"LAB-MARK id={Id} rate={Rates[speed]} seq={events} tick={tick} kind={kind} phase={gear.BenchPhase:F5} sample={(take?take.Seconds:-1):F5}");
                }
                mix.ReviewEvent=OnEvent;
                float deadline=Time.realtimeSinceStartup+16;
                play=true;
                int lastEvents=0;
                while(tick<End&&complete<0&&Time.realtimeSinceStartup<deadline){
                    yield return null;yield return eof;
                    if(lastEvents==events)continue;
                    var arm=player.hands.CurrentLeft;
                    var goal=gear.SupportHand;
                    float gap=goal.HasValue&&arm!=null?1000*Vector3.Distance(arm.PalmContact,goal.Value.Point):-1;
                    Debug.Log($"LAB-GRIP id={Id} rate={Rates[speed]} seq={events} tick={tick} gripMm={gap:F3} clip={mix.Latest} texture={mix.Sample(3)} sample={(take?take.Seconds:-1):F5}");
                    if(pass==1&&(release>=0&&seat<0&&lastEvents==0||seat>=0&&commit<0||complete>=0))
                        capture(key+"-"+tick);
                    lastEvents=events;
                }
                play=false;mix.ReviewEvent=null;
                yield return new WaitForSecondsRealtime(.32f);
                bool sound=false;
                if(take){
                    take.Flush(System.IO.Path.Combine(folder,key+".wav"));
                    sound=take.HasSignal();
                    Destroy(take);take=null;
                }
                bool ok=match&&events==first.Count&&release>=StartFrame&&seat>release&&commit>=seat&&
                    complete>=commit&&gear.Ammo==gear.Capacity&&mix.Missing==lost&&mix.Stolen==stolen&&mix.Played>played&&sound;
                Debug.Log($"LAB-SERVICE id={Id} rate={Rates[speed]} events={events} detach={release} seat={seat} commit={commit} complete={complete} matched={match} voices={mix.Played-played} missing={mix.Missing-lost} stolen={mix.Stolen-stolen} heard={sound} ok={ok}");
                CheckPassed&=ok;
            }
            stopAt=int.MaxValue;recording=false;
        }
        // Use real samples last emitted by Inspect and Single. This test
        // intentionally does not substitute other samples for empty buses.
        internal System.Collections.IEnumerator CheckMixer(System.Action<string> capture){
            var eof=new WaitForEndOfFrame();
            play=true;reset=true;loop=false;speed=3;action=12;seek=-1;
            float until=Time.realtimeSinceStartup+8;
            while((reset||tick<StartFrame+40)&&Time.realtimeSinceStartup<until)yield return null;
            play=false;
            if(Id==8){
                bool priorMute=mix.mute[6];
                float priorLevel=mix.levels[6];
                for(int pass=0;pass<3;pass++){
                    int strikes=player.sound.BrassRings,landings=player.sound.BrassLandings;
                    int missed=player.sound.BrassDrops;
                    action=19;reset=true;loop=false;speed=3;
                    int target=StartFrame+149;
                    stopAt=target;play=pass!=0;seek=pass==0?target:-1;
                    mix.mute[6]=pass==1;mix.levels[6]=.78f;
                    until=Time.realtimeSinceStartup+11;
                    do{yield return null;}while((reset||seek>=0||tick<target)&&Time.realtimeSinceStartup<until);
                    play=false;yield return eof;
                    int rings=player.sound.BrassRings-strikes,ground=player.sound.BrassLandings-landings;
                    int lost=player.sound.BrassDrops-missed;
                    bool passOk=tick==target&&lost==0&&(pass==2?rings==3&&ground>0:rings==0&&ground==0);
                    Debug.Log($"LAB-BRASS pass={pass} tick={tick} rings={rings} landings={ground} drops={lost} ok={passOk}");
                    CheckPassed&=passOk;
                }
                stopAt=int.MaxValue;mix.mute[6]=priorMute;mix.levels[6]=priorLevel;
            }
            int used=0;
            for(int i=0;i<ValleyTouchAudio.Layer.Length;i++){
                var sample=mix.Sample(i);
                if(sample=="-"){Debug.Log($"LAB-CHANNEL id={Id} layer={i} unpopulated");continue;}
                used++;
                float old=mix.levels[i];bool muted=mix.mute[i];
                mix.mute[i]=true;
                bool silence=!mix.Audition(i);
                mix.mute[i]=false;mix.levels[i]=.52f;
                mix.Scrubbing=true;
                bool seekMute=!mix.Audition(i);
                mix.Scrubbing=false;
                var voice=mix.Audition(i);
                bool live=voice&&voice.isPlaying&&Mathf.Abs(voice.volume-.54f*.52f)<.001f;
                bool ok=silence&&seekMute&&live;
                CheckPassed&=ok;
                Debug.Log($"LAB-CHANNEL id={Id} layer={i} sample={sample} mute={silence} seek={seekMute} play={live} ok={ok}");
                if(voice){yield return new WaitForSecondsRealtime(Mathf.Min(.72f,voice.clip.length+.025f));voice.Stop();}
                mix.levels[i]=old;mix.mute[i]=muted;
            }
            bool lights=false;
            if(weather){
                var original=ValleyWeather.Today;
                lights=true;
                for(int i=0;i<4;i++){
                    weather.SetSky((ValleyWeather.Sky)i);
                    keyLight.enabled=(i&1)!=0;
                    yield return null;yield return eof;
                    lights&=(int)ValleyWeather.Today==i&&keyLight.enabled==((i&1)!=0);
                    capture($"Lab-Sky-{i}");
                }
                keyLight.enabled=false;weather.SetSky(original);
            }
            CheckPassed&=lights&&(Id is 8 or 9?used==ValleyTouchAudio.Layer.Length:used>0);
            Debug.Log($"LAB-MIXER id={Id} layers={used} weather={lights} ok={CheckPassed}");
        }
        void Frame(){
            int marker=recording?mix.Serial:0;
            int n=tick-StartFrame;
            var c=new ValleyPlayer.Controls();
            switch(action){
                case 4:c.hand=n==0;break;
                case 27:case 28:case 29:
                    float q=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,action==27?22:56,n));
                    if(action==27)q*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(68,94,n));
                    Clearance(Mathf.Lerp(1.65f,.31f,action==29?1-q:q));
                    break;
                case 5:c.slot=n==0?(Id==6?9:6):0;break;
                case 6:c.examine=n==0;break;
                case 8:c.aim=n==0||n==8;break;
                case 9:case 10:c.aim=n==0;break;
                case 11:c.aim=n==0||n==62;break;
                case 12:case 15:case 16:case 17:c.trigger=n==0;break;
                case 13:c.trigger=n is 0 or 11 or 22;c.triggerHeld=n>=0&&n<21;break;
                case 14:c.trigger=n==0;c.triggerHeld=n>=0&&n<60;break;
                case 18:case 19:c.reload=n==0;break;
                case 20:c.reload=n==0;c.trigger=n==24;break;
                case 21:case 22:case 23:
                    if(n>=0&&n<106)c.move=Vector2.up*(action==23?.5f:1);
                    c.run=action==22;break;
                case 24:c.crouch=n>=0&&n<120;break;
                case 25:c.jump=n==0;c.jumpHeld=n>=0&&n<15;break;
                case 26:c.jump=n==-29;c.jumpHeld=n>=-29&&n<-14;break;
            }
            player.ReviewEndurance();
            player.Step(Quantum,c);
            poseTicks++;
            if(recording&&take&&mix.Serial!=marker)
                Debug.Log($"LAB-CUE id={Id} rate={Rates[speed]} event={mix.LastEvent} tick={tick} phase={gear.InspectPhase:F4} sample={take.Seconds:F4}");
            tick++;
        }
        void Update(){
            if(!player)return;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            if(Input.GetKeyDown(KeyCode.Escape)){Application.Quit();return;}
            if(Input.GetKeyDown(KeyCode.Space))play=!play;
            ms=Mathf.Lerp(ms,Time.unscaledDeltaTime*1000,.1f);
            poseTicks=0;
            if(seek>=0){
                mix.Scrubbing=true;
                if(reset||tick>seek)Restart();
                int budget=10;
                while(tick<seek&&budget-->0)Frame();
                if(tick>=seek){seek=-1;mix.Scrubbing=false;}
            }else{
                mix.Scrubbing=false;
                if(reset)Restart();
                if(play){
                    phase+=Mathf.Min(.125f,Time.unscaledDeltaTime)*Speeds[speed];
                    while(phase>=Quantum&&tick<End&&tick<stopAt){phase-=Quantum;Frame();}
                    if(tick>=End){if(loop)reset=true;else play=false;}
                }
            }
            // The body solves once per displayed frame. Use the same clock
            // as the weapon when stepping, pausing or viewing at 1/4 speed.
            if(figure)figure.ReviewStepSeconds=poseTicks*Quantum;
            if(free){
                if(Input.GetMouseButton(1)){
                    azimuth+=Input.GetAxisRaw("Mouse X")*3;
                    elevation=Mathf.Clamp(elevation-Input.GetAxisRaw("Mouse Y")*3,-87,87);
                }
                distance=Mathf.Clamp(distance-Input.mouseScrollDelta.y*.046f,.08f,3);
                float Axis(KeyCode a,KeyCode b)=>(Input.GetKey(a)?1:0)-(Input.GetKey(b)?1:0);
                var step=new Vector3(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.E,KeyCode.Q),Axis(KeyCode.W,KeyCode.S));
                pan+=Quaternion.Euler(elevation,azimuth,0)*step*(Time.unscaledDeltaTime*distance*.6f);
                if(Input.GetKeyDown(KeyCode.F))pan=Vector3.zero;
            }
        }
        void LateUpdate(){
            if(!player)return;
            var main=player.view.transform;
            var center=ValleyMelee.IsWeapon(Id)&&player.CloseWeapon&&player.melee.root?player.melee.root.position:
                gear.Visible?gear.WeaponRoot.position:main.position+main.forward*.43f;
            var rotation=main.rotation*Quaternion.Euler(elevation,azimuth,0);
            orbit.enabled=free;
            orbit.transform.SetPositionAndRotation(free?center+main.rotation*pan-rotation*Vector3.forward*distance:main.position,free?rotation:main.rotation);
        }
        void Plot(Vector3 point,Color color,float size){
            var camera=free?orbit:player.view;
            var screen=camera.WorldToScreenPoint(point);
            if(screen.z<=0)return;
            var previous=GUI.color;GUI.color=color;
            GUI.DrawTexture(new Rect(screen.x-size*.5f,Screen.height-screen.y-size*.5f,size,size),Texture2D.whiteTexture);
            GUI.color=previous;
        }
        void Trace(ValleyHands.Chain chain,bool support){
            if(chain==null||!chain.frame)return;
            if(bones){
                Plot(chain.frame.position,Color.yellow,6);
                Plot(chain.sleeveElbow,Color.yellow,7);
                if(chain.upper)Plot(chain.upper.position,Color.cyan,8);
                for(int i=0;i<5;i++){
                    for(int j=0;j<3;j++){
                        var joint=chain.ReviewJoint(i,j);
                        if(joint)Plot(joint.position,j==0?Color.yellow:Color.white,3);
                    }
                    Plot(chain.DigitPad(i),Color.cyan,4);
                }
            }
            if(!gear.Visible||player.CloseWeapon)return;
            if(targets){
                ValleyHandContact? contact=support?gear.SupportHand:gear.MainHand;
                if(contact.HasValue)Plot(contact.Value.Point,Color.magenta,7);
            }
            if(pads){
                var points=gear.FingerTargets(support);
                if(points!=null)for(int i=0;i<points.Length;i++)Plot(points[i],Color.green,3);
            }
        }
        void OnGUI(){
            if(!player||recording)return;
            if(Event.current.type==EventType.Repaint){
                Trace(player.hands.CurrentLeft,true);Trace(player.hands.CurrentRight,false);
            }
            var old=GUI.matrix;
            float scale=Mathf.Min(Screen.width/1080f,Screen.height/680f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float width=Screen.width/scale,height=Screen.height/scale;
            GUI.Box(new Rect(8,8,260,640),"VALLEY    /    WEAPON LAB");
            GUI.Label(new Rect(20,35,235,25),$"{Id:D2}   {(player.CloseWeapon?Id==33?"GYM CLUB":"YEDO":gear.Label)}");
            if(GUI.Button(new Rect(18,64,115,25),"< Previous")){slot=(slot+ValleyTape.BenchIds.Length-1)%ValleyTape.BenchIds.Length;reset=true;seek=-1;}
            if(GUI.Button(new Rect(140,64,115,25),"Next >")){slot=(slot+1)%ValleyTape.BenchIds.Length;reset=true;seek=-1;}
            int next=GUI.SelectionGrid(new Rect(16,96,244,378),action,Phrases,2);
            if(next!=action){action=next;reset=play=true;seek=-1;}
            bones=GUI.Toggle(new Rect(20,478,115,24),bones,"Skeleton");
            targets=GUI.Toggle(new Rect(142,478,112,24),targets,"IK targets");
            pads=GUI.Toggle(new Rect(20,504,115,24),pads,"Finger pads");
            free=GUI.Toggle(new Rect(142,504,115,24),free,"Orbit");
            if(GUI.Button(new Rect(20,530,112,25),"Weather")&&weather)weather.SetSky((ValleyWeather.Sky)(sky=(sky+1)%4));
            keyLight.enabled=GUI.Toggle(new Rect(142,530,114,25),keyLight.enabled,"Fill light");
            keyLight.intensity=GUI.HorizontalSlider(new Rect(22,565,218,20),keyLight.intensity,0,5);
            GUI.Label(new Rect(20,587,230,55),$"{1000f/Mathf.Max(1,ms):F0} FPS   {ms:F2} ms\nRMB orbit   Scroll zoom   F center\nWASD + Q/E pan");
            GUI.Box(new Rect(width-259,8,251,48+59*ValleyTouchAudio.Layer.Length),"AUDIO    /    MIX");
            for(int i=0;i<ValleyTouchAudio.Layer.Length;i++){
                float y=39+i*59;
                GUI.Label(new Rect(width-248,y,126,22),ValleyTouchAudio.Layer[i]);
                mix.mute[i]=GUI.Toggle(new Rect(width-125,y,51,21),mix.mute[i],"Mute");
                if(GUI.Button(new Rect(width-67,y,45,21),"Play"))mix.Audition(i);
                mix.levels[i]=GUI.HorizontalSlider(new Rect(width-243,y+25,216,16),mix.levels[i],0,1.5f);
                GUI.Label(new Rect(width-246,y+38,217,20),mix.Sample(i));
            }
            if(wall&&wall.enabled){
                var tuck=gear.ReviewTuck;
                GUI.Box(new Rect(283,height-137,380,25),$"Plane {range:F2} m     Fold {tuck.x:F1} deg     Tuck {tuck.y*1000:F1} mm");
            }
            GUI.Box(new Rect(280,height-108,width-290,100),"");
            GUI.Label(new Rect(294,height-102,width-322,24),$"{Phrases[action]}    {tick}/{End}     {gear.Action}    {mix.LastEvent} #{mix.Serial}   {mix.Mechanical}/{mix.Latest}    {gear.Ammo} / {gear.Capacity}");
            float slider=GUI.HorizontalSlider(new Rect(294,height-75,width-341,20),tick,0,End);
            if(Mathf.Abs(slider-tick)>.6f){play=false;seek=Mathf.RoundToInt(slider);}
            if(GUI.Button(new Rect(294,height-48,68,26),play?"Pause":"Play"))play=!play;
            if(GUI.Button(new Rect(369,height-48,68,26),"Replay")){reset=play=true;seek=-1;}
            if(GUI.Button(new Rect(443,height-48,54,26),"-1")){play=false;seek=Mathf.Max(0,tick-1);}
            if(GUI.Button(new Rect(503,height-48,54,26),"+1")){play=false;seek=Mathf.Min(End,tick+1);}
            loop=GUI.Toggle(new Rect(567,height-46,68,26),loop,"Loop");
            speed=GUI.Toolbar(new Rect(644,height-48,278,26),speed,Rates);
            GUI.matrix=old;
        }
    }
}
