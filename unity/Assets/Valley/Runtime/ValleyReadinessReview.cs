using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // The fixture only resets the inventory before each case. In the
        // measured interval every operation goes through the player's controls.
        void PrepareReadiness(int id,float dt,bool empty){
            player.shotMotion=default;
            player.BenchBegin(id);
            player.Step(dt,new ValleyPlayer.Controls{slot=id});
            for(int i=0;i<Mathf.CeilToInt(1.16f/dt);i++)player.Step(dt,default);
            var gear=player.Equipment;
            gear.BenchFill(empty?0:gear.Capacity);
            player.Step(dt,default);
        }

        static bool LooseFeed(int id)=>id is 1 or 12 or 13 or 14 or 15 or 19 or 28;

        // A real tap holds the key for its first update. Selective props
        // can defer R until release while listening for the E+R chord.
        int ReadinessReload(float dt){
            var gear=player.Equipment;
            var tap=new ValleyPlayer.Controls{reload=true,reloadHeld=true};
            player.ResolveGlockKeys(ref tap,dt);
            player.Step(dt,tap);
            int steps=1;
            while(!gear.Busy&&steps*dt<.25f){
                var release=default(ValleyPlayer.Controls);
                player.ResolveGlockKeys(ref release,dt);
                player.Step(dt,release);
                ++steps;
            }
            return steps;
        }

        bool ReadinessStop(int id,float dt,int test){
            PrepareReadiness(id,dt,true);
            var gear=player.Equipment;
            int before=gear.Total,shots=gear.Shots;
            bool late=test==1,switching=test==2,single=LooseFeed(id);
            float stop=late?(id==19?.49f:id==15?.436f:single?.694f:.58f):.13f;
            ReadinessReload(dt);
            for(int i=0;i*dt<5&&gear.Busy&&gear.BenchPhase<stop;i++)player.Step(dt,default);
            float at=gear.BenchPhase;
            int old=gear.Ammo;
            bool reached=gear.Busy&&at>=stop&&(!single||old==0);
            int saved=player.gadgets[0],other=id==6?9:6;
            bool changed=false;
            try{
                if(switching)player.gadgets[0]=other;
                player.Step(dt,new ValleyPlayer.Controls{trigger=!switching,triggerHeld=!switching,slot=switching?other:0});
                if(switching){
                    for(int i=0;i*dt<.60f;i++)player.Step(dt,default);
                    changed=gear.Selected==other&&gear.Visible&&!gear.Busy;
                    player.Step(dt,new ValleyPlayer.Controls{slot=id});
                    for(int i=0;i*dt<.84f;i++)player.Step(dt,default);
                }
                for(int i=0;i*dt<8&&gear.Busy;i++)player.Step(dt,default);
                // A click consumed by loading must not fire a delayed shot.
                for(int i=0;i*dt<.22f;i++)player.Step(dt,default);
            }finally{player.gadgets[0]=saved;}
            int expected=switching?old:single?(late?1:0):gear.Capacity;
            bool ok=reached&&(!switching||changed)&&gear.Selected==id&&gear.Visible&&!gear.Busy&&
                gear.Ammo==expected&&gear.Total==before&&gear.Shots==shots;
            string key=switching?"switch":late?"late":"early";
            Debug.Log($"READY-CANCEL id={id} case={key} single={single} phase={at:F4} hit={reached} changed={changed} old={old} load={gear.Ammo}/{expected} total={gear.Total}/{before} shots={gear.Shots-shots} pass={ok}");
            return ok;
        }

        bool ReadinessEmpty(int id,float dt){
            PrepareReadiness(id,dt,true);
            var gear=player.Equipment;
            int total=gear.Total,shots=gear.Shots;
            int ticks=ReadinessReload(dt);
            bool began=gear.Busy;
            float first=-1;
            while(gear.Busy&&ticks*dt<30){
                if(gear.Ammo>0&&first<0)first=ticks*dt;
                player.Step(dt,default);
                ++ticks;
            }
            if(gear.Ammo>0&&first<0)first=ticks*dt;
            bool ok=began&&!gear.Busy&&gear.Selected==id&&gear.Total==total&&
                gear.Ammo==gear.Capacity&&gear.Shots==shots;
            Debug.Log($"READY-EMPTY id={id} firstSec={first:F4} fullSec={ticks*dt:F4} load={gear.Ammo}/{gear.Capacity} total={gear.Total}/{total} pass={ok}");
            return ok;
        }

        // This pass is deliberately paced by rendered game updates. A burst
        // run inside the fixed-step probe would overfill the real-time mixer.
        IEnumerator ReadinessBurst(int id,System.Action<bool> result){
            var gear=player.Equipment;
            var audio=player.sound.Touch;
            var body=player.GetComponent<ValleyNajin>();
            const int goal=12;
            PrepareReadiness(id,1f/30,false);
            // Empty the preceding compressed test's sounds before baseline.
            yield return new WaitForSecondsRealtime(.62f);
            int shots=gear.Shots,stock=gear.Ammo,events=audio.Rebounds,played=audio.ReboundPlays;
            int busy=audio.ReboundBusy,missing=audio.Missing,stolen=audio.Stolen,frames=0;
            double start=Time.realtimeSinceStartupAsDouble,dsp=AudioSettings.dspTime;
            float game=0,tail=0,maxStep=0;
            while(game<3.2f&&Time.realtimeSinceStartupAsDouble-start<8){
                yield return null;
                float step=Mathf.Min(Time.deltaTime,.045f);
                if(step<=0)continue;
                bool firing=gear.Shots-shots<goal;
                if(body){body.RestoreDisplay();body.ReviewStepSeconds=step;}
                player.ReviewEndurance();
                player.Step(step,new ValleyPlayer.Controls{trigger=frames==0,triggerHeld=firing});
                ++frames;
                game+=step;
                maxStep=Mathf.Max(maxStep,step);
                if(!firing){tail+=step;if(tail>.20f)break;}
            }
            double elapsed=Time.realtimeSinceStartupAsDouble-start,mixer=AudioSettings.dspTime-dsp;
            bool ok=gear.Selected==id&&gear.eagle.Automatic&&gear.Shots-shots==goal&&stock-gear.Ammo==goal&&
                audio.Rebounds-events==goal&&audio.ReboundPlays-played==goal&&audio.ReboundBusy==busy&&
                audio.Missing==missing&&mixer>0;
            Debug.Log($"READY-BURST id={id} frames={frames} elapsed={elapsed:F4} game={game:F4} mixer={mixer:F4} longestMs={maxStep*1000:F2} shots={gear.Shots-shots} events={audio.Rebounds-events} submitted={audio.ReboundPlays-played} busy={audio.ReboundBusy-busy} sharedSteals={audio.Stolen-stolen} missing={audio.Missing-missing} pass={ok}");
            result(ok);
        }

        IEnumerator ReviewReadiness(string folder,int only,float dt,bool save,bool emptyAll,bool testBursts){
            var gear=player.Equipment;
            var eye=player.view;
            var audio=player.sound.Touch;
            var body=player.GetComponent<ValleyNajin>();
            var frame=new WaitForEndOfFrame();
            int count=0,errors=0,scopes=0,stops=0,empties=0,bursts=0;
            var retry=gear.ReviewInsertionRetry;
            // The live BeginOptic callback runs before this observer. Check
            // what is submitted to the actual view, before EndOptic restores
            // normal visibility for reflections and third-person cameras.
            string sampling=null;
            int lensSamples=0,lensLeaks=0,lensPhases=0;
            var parts=new System.Collections.Generic.List<Renderer>(96);
            int VisibleParts(Transform node){
                if(!node)return 0;
                node.GetComponentsInChildren<Renderer>(false,parts);
                int visible=0;
                foreach(var r in parts)if(r.enabled&&!r.forceRenderingOff)++visible;
                return visible;
            }
            void ObserveOptic(ScriptableRenderContext context,Camera camera){
                if(sampling==null||camera!=eye)return;
                int gun=VisibleParts(gear.WeaponRoot);
                int hands=VisibleParts(player.hands.CurrentLeft?.frame)+VisibleParts(player.hands.CurrentRight?.frame);
                bool masked=LensBlend>.96f&&gun==0&&hands==0;
                ++lensSamples;
                lensPhases|=sampling=="aim"?1:sampling=="cycle"?2:4;
                if(!masked)++lensLeaks;
                Debug.Log($"READY-LENS id={gear.Selected} phase={sampling} blend={LensBlend:F3} gun={gun} hands={hands} hidden={opticHidden.Count} masked={masked}");
            }
            if(body)body.ReviewStepSeconds=dt;
            RenderPipelineManager.beginCameraRendering+=ObserveOptic;
            try{
                // Keep timings comparable across runs. The forced retry and
                // live cassette clearances are exercised in --weapon-magazines.
                gear.ReviewInsertionRetry=false;
                foreach(int id in BenchIds){
                    if(id==5||id>29||only!=0&&id!=only)continue;
                    ++count;
                    PrepareReadiness(id,dt,false);
                    var size=new Vector2(eye.pixelWidth,eye.pixelHeight);
                    bool scoped=id>=6&&gear.eagle.Scoped;
                    if(scoped)++scopes;
                    int total=gear.Total,shots=gear.Shots;
                    player.Step(dt,new ValleyPlayer.Controls{aim=true});
                    for(int i=0;i*dt<.51f;i++)player.Step(dt,default);
                    bool ready=gear.Selected==id&&gear.Visible&&!gear.Busy&&gear.Aim>.98f&&gear.Ammo==gear.Capacity;
                    var view=eye.transform.forward;
                    float arc=0,low=1,cyclePx=0,loadPx=0,magChange=0,loadOffset=0;
                    float field=eye.fieldOfView;
                    for(int i=0;i*dt<.61f;i++){
                        player.Step(dt,default);
                        arc=Mathf.Max(arc,Vector3.Distance(view,eye.transform.forward)*Mathf.Rad2Deg);
                    }
                    void Measure(bool loading){
                        if(!scoped)return;
                        low=Mathf.Min(low,gear.ScopePosition);
                        magChange=Mathf.Max(magChange,Mathf.Abs(field-eye.fieldOfView));
                        var delta=gear.ScopeDrift;
                        float px=Vector2.Scale(delta,size).magnitude;
                        if(loading){
                            loadPx=Mathf.Max(loadPx,px);
                            loadOffset=Mathf.Max(loadOffset,delta.magnitude);
                        }else cyclePx=Mathf.Max(cyclePx,px);
                    }
                    lensSamples=lensLeaks=lensPhases=0;
                    if(scoped){
                        sampling="aim";
                        yield return frame;
                        if(save)SaveIndexFrame(folder,$"Ready-{id:D2}-aim",null);
                        sampling=null;
                        body?.RestoreDisplay();
                    }
                    player.Step(dt,new ValleyPlayer.Controls{trigger=true,triggerHeld=true});
                    int cycle=1;
                    bool operating=false;
                    Measure(false);
                    while((gear.Busy||id>=6&&gear.eagle.kick>0)&&cycle*dt<5){
                        player.Step(dt,default);
                        ++cycle;
                        Measure(false);
                        if(scoped&&!operating&&gear.eagle.CycleProgress>=.35f){
                            operating=true;
                            sampling="cycle";
                            yield return frame;
                            if(save)SaveIndexFrame(folder,$"Ready-{id:D2}-cycle",null);
                            sampling=null;
                            body?.RestoreDisplay();
                        }
                    }
                    bool shot=gear.Shots==shots+1&&gear.Ammo==gear.Capacity-1;
                    int before=audio.Played,missing=audio.Missing,serial=audio.Serial;
                    int seats=audio.SeatCues,clicks=audio.SeatPlays;
                    Debug.Log($"READY-LOAD id={id} scoped={scoped} shots={gear.Shots-shots}");
                    int ticks=ReadinessReload(dt);
                    Measure(true);
                    bool began=gear.Busy,captured=false;
                    float seat=-1;
                    while(gear.Busy&&ticks*dt<12){
                        if(scoped&&!captured&&gear.BenchPhase>=.48f){
                            captured=true;
                            sampling="load";
                            yield return frame;
                            if(save)SaveIndexFrame(folder,$"Ready-{id:D2}-load",null);
                            sampling=null;
                            body?.RestoreDisplay();
                        }
                        player.Step(dt,default);
                        ++ticks;
                        if(gear.Ammo==gear.Capacity&&seat<0)seat=ticks*dt;
                        Measure(true);
                    }
                    bool sound=audio.Played>before&&audio.Missing==missing;
                    if(scoped)sound&=audio.SeatCues-seats==1&&audio.SeatPlays-clicks==1;
                    bool sight=!scoped||operating&&captured&&lensPhases==7&&lensLeaks==0&&low>.96f&&magChange<.15f&&gear.UsingScope&&
                        cyclePx>.02f&&loadPx>.02f&&loadOffset<.009f;
                    bool ok=ready&&shot&&began&&!gear.Busy&&gear.Selected==id&&gear.Ammo==gear.Capacity&&
                        gear.Shots==shots+1&&gear.Total==total-1&&seat>0&&sight&&sound;
                    Debug.Log($"READY-INPUT id={id} ready={ready} fired={shot} shots={gear.Shots-shots} began={began} cycleSec={cycle*dt:F4} seatSec={seat:F4} loadSec={ticks*dt:F4} total={gear.Total}/{total-1} aimArcDeg={arc:F5} cues={audio.Serial-serial} submitted={audio.Played-before} seatCues={audio.SeatCues-seats} seatPlays={audio.SeatPlays-clicks} missing={audio.Missing-missing} pass={ok}");
                    if(scoped)
                        Debug.Log($"READY-SCOPE id={id} minScope={low:F4} fov={field:F2} change={magChange:F4} cyclePx={cyclePx:F3} loadPx={loadPx:F3} fraction={loadOffset:F6} renders={lensSamples} phases={lensPhases} leaks={lensLeaks} size={size.x}x{size.y} pass={sight}");
                    if(!ok)++errors;
                    yield return null;
                    for(int test=0;test<3;test++){
                        if(!ReadinessStop(id,dt,test))++errors;
                        ++stops;
                    }
                    if(emptyAll||LooseFeed(id)){
                        if(!ReadinessEmpty(id,dt))++errors;
                        ++empties;
                    }
                    if(testBursts&&id>=6&&gear.eagle.Automatic){
                        ++bursts;
                        yield return ReadinessBurst(id,valid=>{if(!valid)++errors;});
                        if(body)body.ReviewStepSeconds=dt;
                    }
                    yield return null;
                }
            }finally{
                RenderPipelineManager.beginCameraRendering-=ObserveOptic;
                if(body)body.ReviewStepSeconds=null;
                gear.ReviewInsertionRetry=retry;
            }
            bool passed=count==(only==0?25:1)&&errors==0&&(!testBursts||only!=0||bursts==10);
            Debug.Log($"READY-END count={count} scopes={scopes} cancels={stops} empty={empties} bursts={bursts} dt={dt:F6} failures={errors} pass={passed}");
            Application.Quit(passed?0:1);
        }
    }
}
