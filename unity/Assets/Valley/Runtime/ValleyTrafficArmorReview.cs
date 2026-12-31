using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    // Read the actual slots allocated by ReportAt. No test voice or substitute
    // sound is played. The second blast of a wreck has its own point and range.
    public sealed partial class ValleyAudio
    {
        internal AudioSource ArmorVoice(Vector3 at,double began,float radius,out double booked,out int count)
        {
            float far=Mathf.Lerp(210,318,Mathf.InverseLerp(3.8f,10,radius));
            booked=0;count=0;
            AudioSource last=null;
            foreach(var entry in reports){
                if(entry==null||!entry.source||!entry.source.clip||entry.ready<began+.035||
                   Mathf.Abs(entry.source.maxDistance-far)>.1f||
                   (entry.source.transform.position-at).sqrMagnitude>.003f)continue;
                count++;last=entry.source;booked=entry.ready-began-.045;
            }
            return last;
        }
    }

    public sealed partial class ValleyTape
    {
        int armorChecks,armorPhotos,armorBanners;
        string nearVoice;
        readonly float[] armorAudio=new float[1024];
        IEnumerator HearArmor(Vector3 at,double began,double scheduled,float radius,bool far,int shot)
        {
            var audio=player.sound;
            var voice=audio.ArmorVoice(at,began,radius,out double booked,out int count);
            var clip=voice?voice.clip:null;
            float d=Vector3.Distance(at,audio.Ear);
            float delay=Mathf.Max(0,d-3)/343;
            bool named=clip&&(far?clip.name=="FarPressure":clip.name is "HunterA" or "HunterB");
            bool alternated=shot!=2||(clip&&nearVoice!=null&&nearVoice!=clip.name);
            if(shot==1&&clip)nearVoice=clip.name;
            bool timing=booked>=delay-.013&&booked<=delay+.019+scheduled-began;
            bool source=voice&&voice.spatialBlend>.99f&&voice.volume>.001f&&!voice.mute&&
                        clip&&clip.loadState==AudioDataLoadState.Loaded;
            float rms=0;
            int advanced=0;
            double deadline=Time.realtimeSinceStartupAsDouble+delay+.74;
            while(voice&&clip&&voice.clip==clip&&Time.realtimeSinceStartupAsDouble<deadline){
                if(voice.isPlaying&&!voice.isVirtual){
                    advanced=Mathf.Max(advanced,voice.timeSamples);
                    voice.GetOutputData(armorAudio,0);
                    double sq=0;
                    foreach(float v in armorAudio)sq+=v*v;
                    rms=Mathf.Max(rms,Mathf.Sqrt((float)(sq/armorAudio.Length)));
                    if(rms>.0001f&&advanced>0)break;
                }
                yield return null;
            }
            bool ok=source&&timing&&count==1&&named&&alternated&&advanced>0&&rms>.00001f&&
                    (far?d>=62:d<20);
            if(ok)armorChecks++;
            Debug.Log($"TRAFFIC ARMOR AUDIO shot={shot} far={far} clip={(clip?clip.name:"-")} voices={count} metres={d:F2} expectedDelay={delay:F3} booked={booked:F3} advanced={advanced} rms={rms:F6} pass={ok}");
        }

        // Sample the tape itself after OnGUI. Both rows must contain blue
        // backing and visible type, including the stage-specific headline.
        void ArmorFrame(string folder,string name,int stage)
        {
            if(BattleRules.Has("--traffic-quiet")||BattleRules.Has("--review-surface")){
                Debug.Log($"TRAFFIC ARMOR HUD stage={stage} screen=not-requested");
                return;
            }
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            if(!FrameHasRange(image)){
                if(image)Destroy(image);
                Debug.LogWarning($"TRAFFIC ARMOR HUD stage={stage} screen=unavailable");return;
            }
            try{
                var viewport=player.view.pixelRect;
                float h=viewport.height;
                float bottom=viewport.center.y-h*.197f;
                int blue=0,headline=0,detail=0;
                for(int i=0;i<100;i++)for(int j=0;j<24;j++){
                    int x=Mathf.RoundToInt(viewport.center.x+(i-49.5f)*h*.0029f);
                    int y=Mathf.RoundToInt(bottom+(j+.5f)*h*.003f);
                    Color32 c=image.GetPixel(x,y);
                    if(c.r<45&&c.g<45&&c.b>145){blue++;continue;}
                    if(j<11){
                        if(c.r>148&&c.g>148&&c.b>128)detail++;
                    }else if(stage==1?c.g>165&&c.b>144&&c.g>c.r+32:
                        stage==2?c.r>165&&c.g>165&&c.g>c.b+54:
                        c.r>175&&c.r>c.g+45&&c.g>c.b+10)headline++;
                }
                bool shown=blue>=1050&&headline>=18&&detail>=18&&vehicleLine!=null&&
                    vehicleLine.font==tapeFont&&tapeFont!=null&&navy==ValleyOsd.Blue;
                if(shown){
                    foreach(char c in player.hullReport+player.hullParts+"UNDER 1% DMG")
                        if(c!=' '&&!tapeFont.HasCharacter(c))shown=false;
                }
                File.WriteAllBytes(Path.Combine(folder,"Armor-"+name+".png"),image.EncodeToPNG());
                armorPhotos++;if(shown)armorBanners++;
                Debug.Log($"TRAFFIC ARMOR HUD stage={stage} file=Armor-{name}.png blue={blue}/2400 title={headline} detail={detail} observed={shown}");
            }finally{Destroy(image);}
        }
        void CheckBanner(ValleyHouseArmor target,int stage,float before,float power,string name)
        {
            float left=target.Hull;
            float expected=Mathf.Max(0,before-.42f*power);
            string title=stage==3?"VEHICLE DESTROYED":stage==2?"VEHICLE DISABLED":"VEHICLE HIT";
            string effect=stage==3?"HULL DESTROYED":stage==2?"DRIVE OFFLINE":"";
            var label=player.hullReport??"";
            var parts=player.hullParts??"";
            string zone=name=="Timer"?"TOP":"REAR";
            int balance=left<=0?0:Mathf.Max(1,Mathf.RoundToInt(left));
            string amount="-"+(Mathf.RoundToInt(before)-balance)+"%";
            bool ok=player.Car!=target&&player.Health>0&&player.reportUntil>Time.unscaledTime&&
                    player.reportSeverity==stage&&label.StartsWith(title,System.StringComparison.Ordinal)&&
                    label.EndsWith(amount,System.StringComparison.Ordinal)&&parts.Contains(effect)&&
                    parts.StartsWith(zone+" / ",System.StringComparison.Ordinal)&&
                    parts.EndsWith(" / HP "+balance+"%",System.StringComparison.Ordinal)&&
                    left<before&&Mathf.Abs(left-expected)<.75f&&
                    (stage==1?left>45:stage==2?left>0&&left<=25:left==0&&!target.gameObject.activeSelf);
            foreach(char c in label)if(c<32||c>126)ok=false;
            foreach(char c in parts)if(c<32||c>126)ok=false;
            if(ok)armorChecks++;
            Debug.Log($"TRAFFIC ARMOR HIT id={name} stage={stage} power={power} before={before:F2} left={left:F2} expected={expected:F2} header={label} parts={parts} pass={ok}");
        }

        // These are the real throw-kit objects. Trigger a grenade or remote
        // charge at the measured shell face, or install a timer on its roof.
        ValleyThrown ArmorCharge(Vector3 at,int itemId)
        {
            var holder=new GameObject("Review charge carrier").transform;
            _=new ValleyThrowKit(player,holder,itemId);
            var prop=holder.GetChild(0);
            prop.position=at;
            var charge=new GameObject("Review charged item").AddComponent<ValleyThrown>();
            charge.Init(player,null,prop,itemId!=30,new List<ValleyThrown>(1));
            if(itemId==32)charge.Install(prop,1);
            else {charge.Release(prop,Vector3.zero);charge.Delay(0);}
            holder.gameObject.SetActive(false);Destroy(holder.gameObject);
            return charge;
        }

        static bool FindStrike(ValleyHouseArmor target,bool roof,out Vector3 point)
        {
            var t=target.transform;
            Vector3 direction=roof?-t.up:t.forward;
            Vector3 origin=roof?t.TransformPoint(-.32f,3.45f,-.46f):t.TransformPoint(.29f,.64f,-3.4f);
            var ray=new Ray(origin,direction);
            float best=5;bool found=false;point=default;
            foreach(var panel in target.GetComponentsInChildren<BoxCollider>()){
                if(!panel.enabled||panel.isTrigger||!panel.Raycast(ray,out var hit,best))continue;
                found=true;best=hit.distance;point=hit.point+hit.normal*(roof?.006f:.038f);
            }
            return found;
        }
        bool FarObserver(Vector3 car,out Vector3 position)
        {
            position=default;
            for(int i=0;i<48;i++){
                var pin=car+Quaternion.Euler(0,i*137.508f,0)*Vector3.forward*(72+6*(i%4));
                if(!player.world.Map.Walkable(pin)||!Physics.Raycast(pin+Vector3.up*46,Vector3.down,
                   out var ground,99,player.interactionMask,QueryTriggerInteraction.Ignore)||
                   ground.normal.y<.83f||player.world.Map.RiverAbove(ground.point+Vector3.up*.03f)||
                   Physics.CheckCapsule(ground.point+Vector3.up*.3f,ground.point+Vector3.up*1.4f,.22f,
                       player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                position=ground.point;return true;
            }
            return false;
        }

        IEnumerator ReviewArmor(DriveStrip lane,string folder)
        {
            armorChecks=armorPhotos=armorBanners=0;nearVoice=null;
            var end=new WaitForEndOfFrame();
            var tap=player.view.gameObject.AddComponent<ValleyMixTap>();
            int startingHealth=player.Health;
            player.rideControls=default;
            var kit=new HouseKit();kit.Preset(3,true);kit.main=0;
            var watch=lane.start-lane.heading*.64f;
            player.Warp(watch,Quaternion.LookRotation(lane.heading).eulerAngles.y,2);
            yield return null;
            try{
                tap.StartTap(26);
                for(int phase=0;phase<3;phase++){
                    bool far=phase>0;
                    var pad=lane.start+lane.heading*(far?1.74f:6.9f);
                    if(!Physics.Raycast(pad+Vector3.up*1.8f,Vector3.down,out var ground,2.6f,
                         player.interactionMask,QueryTriggerInteraction.Ignore)||ground.normal.y<.92f){
                        Debug.LogError($"TRAFFIC ARMOR no footing phase={phase} pass=False");continue;
                    }
                    pad=ground.point;
                    if(far){
                        if(!FarObserver(pad,out var ear)){
                            Debug.LogError("TRAFFIC ARMOR no distant listener pass=False");continue;
                        }
                        player.Warp(ear,Quaternion.LookRotation(pad-ear).eulerAngles.y,0);
                        for(int j=0;j<4;j++)yield return null;
                    }
                    var driver=player.Facilities.CreateAnimationDemo();
                    var door=pad+lane.door-lane.start;
                    driver.BeginPatrol(door,!player.StrategicView.HomeRabbit,player.transform,1);
                    driver.enabled=false;driver.ArmForMatch();driver.Dispatch(door,1);
                    var target=ValleyHouseArmor.Spawn(player,pad,lane.heading,kit,driver);
                    try{
                        // Audio needs the real DSP clock. In particular, do not
                        // force a frame rate or time out early in a fast hidden window.
                        double deadline=Time.realtimeSinceStartupAsDouble+9;
                        while(Time.realtimeSinceStartupAsDouble<deadline&&target&&driver.armor==target&&!target.MatchDriverReady){
                            driver.AdvancePatrol(Mathf.Min(Time.deltaTime,.045f));yield return null;
                        }
                        if(!target||!target.DrivesMatchVehicle(driver)||!player.CanHit(null,driver)||
                           target==player.Car||target.Hull!=100){
                            Debug.LogError($"TRAFFIC ARMOR phase={phase} target unavailable pass=False");continue;
                        }
                        Physics.SyncTransforms();
                        if(phase==2){
                            // Verify a fresh hull too. The finishing strike above is capped by the
                            // few points remaining after the grenade and the flag rocket.
                            if(!FindStrike(target,false,out var rear)){
                                Debug.LogError("TRAFFIC ARMOR missing remote contact pass=False");continue;
                            }
                            var remote=ArmorCharge(rear,31);
                            remote.Advance(.001f);
                            CheckBanner(target,1,100,126,"Remote");
                            continue;
                        }
                        target.slot=0;
                        // Fire the actual cannon twice nearby. At distance its
                        // initial crack must give way to a single delayed report.
                        for(int j=0;j<(far?1:2);j++){
                            // The Hunter is a single-shot NPC feed. Let Weapons finish
                            // the reload with the trigger released before measuring used.
                            // Reloading and firing in one call would show 1 -> 1.
                            target.Weapons(false,false);
                            int old=target.used[0];
                            bool ready=target.DrivesMatchVehicle(driver)&&!target.HumanDriver&&target.slot==0&&
                                       old<target.Capacity&&target.reload[0]<=0&&Time.time>=target.next[0];
                            if(!ready){
                                Debug.LogError($"TRAFFIC ARMOR HUNTER far={far} live=False used={old} reload={target.reload[0]-Time.time:F3} cooldown={target.next[0]-Time.time:F3} pass=False");
                                break;
                            }
                            var mouth=target.Muzzle;
                            float shotTime=Time.time;
                            double start=AudioSettings.dspTime;
                            target.Weapons(true,false);
                            double booked=AudioSettings.dspTime;
                            bool fired=target.used[0]==old+1;
                            Debug.Log($"TRAFFIC ARMOR HUNTER far={far} live={fired} muzzle={mouth:F3} tap={tap.Seconds:F3} used={old}->{target.used[0]} feed={target.reload[0]-shotTime:F3}");
                            if(!fired)break;
                            var sound=player.sound.ArmorVoice(mouth,start,5.4f,out double onset,out _);
                            double tail=sound&&sound.clip?start+onset+sound.clip.length/Mathf.Max(.01f,Mathf.Abs(sound.pitch))+.14:booked;
                            yield return HearArmor(mouth,start,booked,5.4f,far,far?3:j+1);
                            // Game time owns the breech. DSP time owns the initial
                            // crack, decay and distance delay. Do not truncate either.
                            bool again=!far&&j==0;
                            deadline=Time.realtimeSinceStartupAsDouble+10;
                            while(Time.realtimeSinceStartupAsDouble<deadline){
                                if(Mathf.Abs(target.Speed)>.001f)
                                    target.Drive(Mathf.Min(.045f,Time.deltaTime),0,0,false,false,false,false,false,true);
                                else target.Weapons(false,false);
                                bool loaded=target.used[0]<target.Capacity&&target.reload[0]<=0&&Time.time>=target.next[0];
                                if((loaded||!again)&&AudioSettings.dspTime>=tail&&Mathf.Abs(target.Speed)<=.001f)break;
                                yield return null;
                            }
                            Debug.Log($"TRAFFIC ARMOR FEED far={far} again={again} game={Time.time-shotTime:F3} audio={AudioSettings.dspTime-start:F3} tail={tail-start:F3} used={target.used[0]} ready={target.reload[0]<=0&&Time.time>=target.next[0]&&target.used[0]<target.Capacity}");
                            if(again&&AudioSettings.dspTime<tail)break;
                        }
                        Physics.SyncTransforms();
                        if(far){
                            if(!FindStrike(target,true,out var roof)){
                                Debug.LogError("TRAFFIC ARMOR missing roof pass=False");continue;
                            }
                            float full=target.Hull;
                            var charge=ArmorCharge(roof,32);
                            // Step the registered timer itself, using the game
                            // clock, so the DSP observation brackets its blast.
                            charge.enabled=false;
                            double start=0,booked=0;
                            deadline=Time.realtimeSinceStartupAsDouble+8;
                            while(Time.realtimeSinceStartupAsDouble<deadline&&charge&&target&&target.Hull>0){
                                start=AudioSettings.dspTime;
                                charge.Advance(Mathf.Min(Time.deltaTime,.045f));
                                booked=AudioSettings.dspTime;
                                if(target.Hull<=0)break;
                                yield return null;
                            }
                            if(charge)Destroy(charge.gameObject);
                            CheckBanner(target,3,full,252,"Timer");
                            Debug.Log($"TRAFFIC ARMOR TIMER at={roof:F3} full={full:F1} left={target.Hull:F1} tap={tap.Seconds:F3}");
                            yield return HearArmor(roof,start,booked,9.6f,true,4);
                            if(full==100&&target.Hull==0&&player.Health==startingHealth)armorChecks++;
                            continue;
                        }
                        if(!FindStrike(target,false,out var face)){
                            Debug.LogError("TRAFFIC ARMOR missing rear face pass=False");continue;
                        }
                        float before=target.Hull;
                        var small=ArmorCharge(face,30);
                        small.Advance(.001f);
                        CheckBanner(target,1,before,76,"Wand");
                        yield return null;yield return end;
                        ArmorFrame(folder,"01-Hit",1);
                        yield return new WaitForSecondsRealtime(.48f);
                        if(!target||target.Hull<=25||!FindStrike(target,false,out face))continue;
                        // Launch the actual sticky projectile from behind a
                        // moving target, with its game nose, fuse and blast.
                        var launcher=player.Equipment.ReviewFlagCase;
                        var payload=launcher.Root.Find("Fictional rocket");
                        if(!payload){Debug.LogError("TRAFFIC ARMOR no payload pass=False");continue;}
                        var axis=target.transform.forward;
                        var model=Instantiate(payload,face-axis*1.18f,Quaternion.LookRotation(axis));
                        model.localScale=payload.lossyScale;
                        model.gameObject.SetActive(true);
                        foreach(var r in model.GetComponentsInChildren<MeshRenderer>()){r.enabled=true;r.forceRenderingOff=false;}
                        var rocket=model.gameObject.AddComponent<Projectile_RocketFlagCase>();
                        rocket.PlaceNose(face-axis*1.18f);
                        rocket.playerRound=true;
                        rocket.Launch(player,axis*19,.32f,launcher.ImpactDelay,launcher.BlastRadius,85,11);
                        before=target.Hull;
                        float running=0;bool stuck=false;
                        var startAt=target.transform.position;
                        deadline=Time.realtimeSinceStartupAsDouble+6;
                        while(Time.realtimeSinceStartupAsDouble<deadline&&rocket&&target.Hull==before){
                            target.Drive(Mathf.Min(Time.deltaTime,.045f),.24f,0,false,false,false,false,false);
                            running=target.Speed;stuck|=rocket.Attached;
                            yield return null;
                        }
                        if(rocket)Destroy(rocket.gameObject);
                        CheckBanner(target,2,before,154,"Rocket");
                        var stopped=target.transform.position;
                        float rolling=Vector3.Dot(stopped-startAt,lane.heading);
                        target.Drive(.033333f,1,0,true,false,false,false,false);
                        float cut=target.Speed;
                        yield return end;
                        ArmorFrame(folder,"02-Disabled",2);
                        for(int j=0;j<12;j++){
                            target.Drive(.033333f,1,0,true,false,false,false,false);
                            yield return null;
                        }
                        float creep=Vector3.ProjectOnPlane(target.transform.position-stopped,Vector3.up).magnitude;
                        bool fixedInPlace=stuck&&running>.5f&&rolling>.35f&&target.Hull>0&&target.Hull<=25&&
                                          Mathf.Abs(cut)<.001f&&Mathf.Abs(target.Speed)<.001f&&creep<.005f;
                        if(fixedInPlace)armorChecks++;
                        Debug.Log($"TRAFFIC ARMOR STOP attached={stuck} entry={running:F3} moved={rolling:F3} cut={cut:F3} creep={creep:F4} pass={fixedInPlace}");
                        yield return new WaitForSecondsRealtime(.46f);
                        Physics.SyncTransforms();
                        if(!FindStrike(target,false,out face))continue;
                        before=target.Hull;
                        var final=ArmorCharge(face,31);
                        final.Advance(.001f);
                        CheckBanner(target,3,before,126,"Finish");
                        yield return null;yield return end;
                        ArmorFrame(folder,"03-Destroyed",3);
                        yield return new WaitForSecondsRealtime(.36f);
                    }finally{
                        if(target&&target.Hull>0){
                            if(driver&&driver.armor==target)target.RetireCrew(driver);
                            target.gameObject.SetActive(false);Destroy(target.gameObject);
                        }
                        if(driver){driver.gameObject.SetActive(false);Destroy(driver.gameObject);}
                    }
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(.48f);
                tap.Flush(Path.Combine(folder,"Traffic-Armor.wav"));
                bool bus=tap.HasSignal();
                Debug.Log($"TRAFFIC ARMOR BUS seconds={tap.Seconds:F3} pass={bus}");
                if(bus)armorChecks++;
            }finally{
                player.rideControls=default;
                if(tap)Destroy(tap);
            }
            // Four independent report voices, five hull changes, one drive
            // cutout, one full-strength timer wreck and one listener mix.
            bool pass=armorChecks==12&&player.Health==startingHealth&&armorPhotos==armorBanners;
            Debug.Log($"TRAFFIC ARMOR TOTAL {armorChecks}/12 hud={armorBanners}/{armorPhotos} screenVerified={armorBanners==3} player={startingHealth}/{player.Health} pass={pass}");
            Application.Quit(pass?0:1);
        }
    }
}
