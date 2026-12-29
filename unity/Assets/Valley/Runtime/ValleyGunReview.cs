using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Independent of Update timing. Evaluate the closed-form peaks, then
        // apply two impulses at identical instants at each sample frequency.
        static bool CheckSpring(int id,out float difference){
            var p=ValleyGunFeel.For(id);
            var check=new ValleyGunMotion();
            check.Pulse(id);
            bool quiet=check.Rotation==default&&check.Pressure==0;
            var axial=check;
            check.Step(id,Mathf.PI*.25f/p.rate,0,0,0);
            axial.Step(id,1/(1.81f*p.rate),0,0,0);
            difference=Vector3.Distance(check.Rotation,p.turn);
            float mm=Mathf.Abs(axial.Pressure-p.travel)*1000;
            var baseline=new ValleyGunMotion();
            foreach(int hz in new[]{30,60,120,144}){
                var state=new ValleyGunMotion();
                float dt=1f/hz;
                for(int i=0;i<hz/2;i++){
                    if(i==0||i==hz/6)state.Pulse(id);
                    state.Step(id,dt,1,.88f*dt,-.41f*dt);
                }
                if(hz==30)baseline=state;
                difference=Mathf.Max(difference,Vector3.Distance(baseline.Rotation,state.Rotation));
                difference=Mathf.Max(difference,Vector2.Distance(baseline.Lag,state.Lag));
                difference=Mathf.Max(difference,Vector2.Distance(baseline.Drift,state.Drift));
                difference=Mathf.Max(difference,Mathf.Abs(baseline.Pressure-state.Pressure)*1000);
                quiet&=state.Lag.sqrMagnitude>.01f&&state.Sight.sqrMagnitude>1e-9f;
                state.Step(id==1?2:1,dt,0,0,0);
                quiet&=state.Rotation==default&&state.Pressure==0&&state.Lag==default;
            }
            return quiet&&mm<.001f&&difference<.001f;
        }

        static System.Collections.Generic.IEnumerable<int> RecoilOrder(int only){
            foreach(int id in BenchIds)
                if(id<30&&id!=5&&(only==0||only==id))yield return id;
            // Its live delayed effect can knock down the holder of the next
            // weapon while the bench advances many simulation steps per frame.
            // Fire it last. Keep live damage and trigger gates in the test.
            if(only==0||only==5)yield return 5;
        }

        // A fixed lateral camera reveals the path of the grip and shoulder
        // behind the normal chase view. Never aim the camera again at lift.
        void RecoilFlank(string folder,string name,Vector3 focus,Vector3 offset){
            var watch=new GameObject("Side profile of release").AddComponent<Camera>();
            var target=RenderTexture.GetTemporary(864,648,24);
            try{
                watch.CopyFrom(player.view);watch.enabled=false;watch.useOcclusionCulling=false;
                watch.targetTexture=target;watch.rect=new Rect(0,0,1,1);watch.aspect=4f/3;
                watch.nearClipPlane=.01f;watch.fieldOfView=42;watch.ResetProjectionMatrix();
                watch.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                watch.Render();SaveIndexFrame(folder,name+"-side",target);
            }finally{
                watch.targetTexture=null;RenderTexture.ReleaseTemporary(target);Destroy(watch.gameObject);
            }
        }

        // Quaternion.Angle rounds very small breathing arcs down to zero.
        static float RecoilAngle(Quaternion prior,Quaternion pose){
            var turn=Quaternion.Inverse(prior)*pose;
            return 2*Mathf.Rad2Deg*Mathf.Atan2(new Vector3(turn.x,turn.y,turn.z).magnitude,Mathf.Abs(turn.w));
        }

        IEnumerator ReviewRecoil(string folder,int only,bool save,bool third){
            var gear=player.Equipment;
            var avatar=player.GetComponent<ValleyYunmi>();
            var frame=new WaitForEndOfFrame();
            const float dt=1f/60;
            int count=0,failures=0;
            var body=player.GetComponent<ValleyNajin>();
            if(body)body.ReviewStepSeconds=dt;
            foreach(int id in RecoilOrder(only)){
                var p=ValleyGunFeel.For(id);
                if(p.rate<=0){Debug.LogError("RECOIL missing response "+id);failures++;continue;}
                bool model=CheckSpring(id,out float difference);
                bool capture=save&&(only>0||id is 1 or 5 or 6 or 8 or 10 or 12 or 19 or 24 or 27);
                // A full simulated second can fit between two rendered frames.
                // Let the previous live trail and dust leave the baseline shot.
                if(capture&&count>0){
                    yield return new WaitForSecondsRealtime(.43f);
                    body?.RestoreDisplay();
                }
                avatar.ThirdPerson=third;
                if(id==5)player.Warp(player.transform.position,CaseReviewHeading(player.transform.eulerAngles.y));
                player.shotMotion=default;
                player.BenchBegin(id);
                player.Step(dt,new ValleyPlayer.Controls{slot=id});
                int warm=id==5?198:76;
                float idleArc=0,idleTravel=0;
                Vector3 idlePalm=default;Quaternion idlePose=default;
                for(int i=1;i<warm;i++){
                    player.Step(dt,default);
                    if(i<warm-24)continue;
                    var gripPoint=player.view.transform.InverseTransformPoint(gear.MainHand.Point);
                    var pose=Quaternion.Inverse(player.view.transform.rotation)*gear.WeaponRoot.rotation;
                    if(i==warm-24){idlePalm=gripPoint;idlePose=pose;}
                    idleArc=Mathf.Max(idleArc,RecoilAngle(idlePose,pose));
                    idleTravel=Mathf.Max(idleTravel,1000*Vector3.Distance(idlePalm,gripPoint));
                }
                gear.BenchFill(gear.Capacity);
                int before=gear.Shots,ammo=gear.Ammo,exits=gear.ExitSamples;
                var audio=player.sound.Touch;
                int accents=audio.Rebounds,plays=audio.ReboundPlays,busy=audio.ReboundBusy;
                bool ready=gear.Selected==id&&gear.Visible&&gear.motion.Rotation==default&&
                    gear.Draw>.99f&&!player.Incapacitated;
                bool interrupted=player.Incapacitated;
                float exposure=player.BlastExposure;
                string label=$"Recoil-{id:D2}-{(third?3:1)}";
                yield return frame;
                var rig=player.transform;
                var basePose=Quaternion.Inverse(rig.rotation)*gear.WeaponRoot.rotation;
                var basePalm=rig.InverseTransformPoint(gear.MainHand.Point);
                var baseLip=player.view.WorldToScreenPoint(gear.CarryEnd);
                float frameArc=-1,frameTravel=-1,liftPixels=float.NaN;
                void ReadLift(){
                    frameArc=RecoilAngle(basePose,Quaternion.Inverse(rig.rotation)*gear.WeaponRoot.rotation);
                    frameTravel=1000*Vector3.Distance(basePalm,rig.InverseTransformPoint(gear.MainHand.Point));
                    var screen=player.view.WorldToScreenPoint(gear.CarryEnd);
                    if(screen.z>0&&baseLip.z>0)liftPixels=screen.y-baseLip.y;
                }
                bool side=capture&&third&&BattleRules.Has("--handling-flanks");
                var shoulder=rig.position+Vector3.up*(1.23f*ValleyNajin.ChildScale);
                var focus=Vector3.Lerp(shoulder,Vector3.Lerp(gear.MainHand.Point,gear.CarryEnd,.23f),.78f);
                float span=Mathf.Clamp(Vector3.Distance(gear.CarryEnd,shoulder)+.42f,1.12f,1.85f);
                var offset=(-rig.right+rig.forward*.22f+Vector3.up*.084f)*span;
                if(capture)SaveIndexFrame(folder,label+"-rest",null);
                if(side)RecoilFlank(folder,label+"-rest",focus,offset);
                // Player.Update is disabled on the bench. Restore the regular
                // view scale before every frame that follows a full-body solve.
                yield return null;
                body?.RestoreDisplay();
                for(int i=0;i<105&&gear.Shots==before;i++){
                    interrupted|=player.Incapacitated;
                    exposure=Mathf.Max(exposure,player.BlastExposure);
                    player.ReviewEndurance();
                    player.Step(dt,new ValleyPlayer.Controls{trigger=i==0});
                }
                yield return frame;
                bool launch=gear.Shots==before+1&&ammo==gear.Ammo+1;
                float lip=gear.LastExitLipError;
                int registered=gear.ExitSamples-exits;
                if(capture)SaveIndexFrame(folder,label+"-release",null);
                if(side)RecoilFlank(folder,label+"-release",focus,offset);
                float peak=0,pressure=0,grip=0,eye=0,anchor=0;
                int crest=Mathf.RoundToInt(Mathf.PI*.25f/(p.rate*dt));
                yield return null;
                body?.RestoreDisplay();
                for(int i=1;i<=60;i++){
                    player.Step(dt,default);
                    peak=Mathf.Max(peak,-gear.motion.Rotation.x);
                    pressure=Mathf.Max(pressure,gear.motion.Pressure*1000);
                    eye=Mathf.Max(eye,gear.motion.Eye(0,gear.Aim,gear.GunBrace).magnitude);
                    interrupted|=player.Incapacitated;
                    exposure=Mathf.Max(exposure,player.BlastExposure);
                    if(!third&&gear.MainHand.Anchored){
                        // Blender's grip correction moves the palm from the raw
                        // prop origin. Record that offset separately from slip.
                        var nominal=gear.MainHand;
                        var contact=gear.FitPalm(nominal,false);
                        var palm=player.hands.CurrentRight.PalmContact;
                        grip=Mathf.Max(grip,Vector3.Distance(palm,contact.Point));
                        anchor=Mathf.Max(anchor,Vector3.Distance(contact.Point,nominal.Point));
                    }
                    if(i==crest&&!third&&!capture)ReadLift();
                    if(third&&i<=crest||capture&&i==crest){
                        yield return frame;
                        if(third&&body)grip=Mathf.Max(grip,body.PalmGap);
                        if(i==crest)ReadLift();
                        if(capture&&i==crest)SaveIndexFrame(folder,label+"-lift",null);
                        if(side&&i==crest)RecoilFlank(folder,label+"-lift",focus,offset);
                        yield return null;
                        body?.RestoreDisplay();
                    }
                }
                float home=gear.motion.Rotation.magnitude;
                int contacts=audio.Rebounds-accents;
                string selected=audio.ReboundClip?audio.ReboundClip.name:"-";
                bool specific=selected==$"TouchReturn{id:D2}0"||selected==$"TouchReturn{id:D2}1";
                Debug.Log($"RECOIL-SOUND id={id} third={third} events={contacts} played={audio.ReboundPlays-plays} busy={audio.ReboundBusy-busy} clip={selected} modelClip={specific}");
                bool submitted=audio.ReboundPlays-plays==1&&audio.ReboundBusy==busy;
                bool ok=model&&ready&&launch&&!interrupted&&contacts==1&&specific&&submitted&&gear.Shots==before+1&&peak>-.70f*p.turn.x&&
                    pressure>p.travel*640&&home<.002f&&(id==5||eye>.03f)&&
                    (!third||registered>0&&lip<.001f);
                count++;if(!ok)failures++;
                Debug.Log($"RECOIL-POSE id={id} third={third} idleDeg={idleArc:F4} idleMm={idleTravel:F3} frameDeg={frameArc:F3} frameMm={frameTravel:F3} lipYpx={liftPixels:F2}");
                Debug.Log($"RECOIL-FIT id={id} third={third} anchorMm={anchor*1000:F2} slipMm={grip*1000:F2} down={interrupted} blast={exposure:F3}");
                Debug.Log($"RECOIL id={id} third={third} model={model} delta={difference:F6} ready={ready} shots={gear.Shots-before} ammo={ammo}->{gear.Ammo} accents={contacts} peak={peak:F3} pressureMm={pressure:F2} eye={eye:F3} home={home:F5} gripMm={grip*1000:F2} registered={registered} lipMm={lip*1000:F3} ok={ok}");
            }
            if(body)body.ReviewStepSeconds=null;
            Debug.Log($"RECOIL END third={third} count={count} failures={failures}");
            Application.Quit(failures==0&&count==(only==0?26:1)?0:1);
        }
    }
}
