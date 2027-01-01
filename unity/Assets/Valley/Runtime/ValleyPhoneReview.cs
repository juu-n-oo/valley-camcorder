using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Compare a live, typed message with play from the same point.
        // Never benchmark capture I/O, automatic camera moves or pauses.
        static void LogHandsetTime(List<float> sample,string phase){
            if(sample.Count==0)return;
            sample.Sort();
            float At(float q)=>sample[Mathf.Clamp(Mathf.CeilToInt(sample.Count*q)-1,0,sample.Count-1)];
            double total=0;
            int slow=0;
            foreach(float ms in sample){total+=ms;if(ms>33.34f)slow++;}
            Debug.Log($"SMS FRAME phase={phase} samples={sample.Count} avgMs={total/sample.Count:F2} medianMs={At(.5f):F2} p95Ms={At(.95f):F2} p99Ms={At(.99f):F2} over33={slow} lcdHz={Screen.currentResolution.refreshRateRatio.value:F2}");
        }
        // --match-review --phone-review --phone-play exercises a real Deploy.
        // Only this diagnostic can bypass first-arrival gating with a preview.
        IEnumerator ReviewMessages(string folder,string initial,Action<string> save){
            var game=player.StrategicView;
            var avatar=player.GetComponent<ValleyYunmi>();
            var profile=BattleRules.Has("--phone-profile")?player.GetComponent<ValleyNajin>():null;
            var end=new WaitForEndOfFrame();
            bool vehicle=initial is "car" or "scout" or "bike";
            bool najin=FieldUniform.Role==FieldRole.Najin;
            bool pass=true;
            void Check(string test,bool ok){
                pass&=ok;
                Debug.Log($"SMS CHECK test={test} pass={ok} active={player.PhoneActive} held={player.HeldEquipment} hp={player.Health} sent={player.Outbox.pair} reply={player.Inbox.pair} count={player.IncomingCount}");
            }
            Check("display",ValleyPhoneTexts.Verify());
            if(ValleyQuarter.Live){
                // The upper court annex had a cap 45.45 cm above the wall
                // collider. Keep both the collision height and the actual
                // outdoor-spawn decision covered, including a mounted start.
                var site=ValleyQuarter.Site.transform.position;
                bool hit=Physics.Raycast(site+new Vector3(-104.51f,40,215.52f),Vector3.down,
                    out var roof,26,player.interactionMask,QueryTriggerInteraction.Ignore);
                Debug.Log($"SMS STREET roof={roof.point:F4} spawn={player.transform.position:F3}");
                Check("hall-roof",hit&&Mathf.Abs(roof.point.y-site.y-24.35757f)<.002f&&
                    !ValleyQuarter.StreetSurface(roof.point));
                if(!vehicle&&najin)Check("street",ValleyQuarter.StreetSurface(player.transform.position));
            }
            Check("initial",game.ReviewIssued(initial)&&player.ArrivalConsumed&&
                player.PhoneActive==!vehicle&&(vehicle||player.PhoneActive&&najin==(player.ActivePhone.Pair>0)));
            int.TryParse(BattleRules.Param("--phone-set"),out int forced);
            bool tour=BattleRules.Has("--phone-tour"),outside=BattleRules.Has("--phone-exterior");
            bool death=BattleRules.Has("--phone-death");
            int count=vehicle?0:tour&&najin?10:1;
            bool probes=BattleRules.Has("--phone-exceptions");
            bool timing=BattleRules.Has("--phone-timing");
            if(timing)Check("timing-options",save==null&&najin&&!vehicle&&!death&&!tour&&!probes&&
                !BattleRules.Has("--phone-switch")&&!BattleRules.Has("--phone-move")&&!BattleRules.Has("--phone-audio"));
            if(!pass){Application.Quit(1);yield break;}
            var sampler=BattleRules.Has("--phone-audio")?player.view.gameObject.AddComponent<ValleyMixTap>():null;
            if(sampler)sampler.StartTap(24);
            if(!vehicle){
                float deadline=Time.realtimeSinceStartup+105;
                for(int run=0;run<count;run++){
                    if(run>0){
                        player.BeginPhone(true,run+1);
                        deadline=Time.realtimeSinceStartup+100;
                    }
                    if(!player.PhoneActive){Check("missing-phone",false);break;}
                    var phone=player.ActivePhone;
                    int id=phone.Pair;
                    if(run>0||forced!=0&&najin)Check("forced",id==(run>0?run+1:forced));
                    bool before=avatar.ThirdPerson;
                    bool seenThird=false,seenFirst=false,exclusive=true,clicked=false;
                    int frames=0;
                    float clock=game.MatchTime;
                    var stages=new HashSet<string>();
                    var times=timing?new List<float>(2048):null;
                    var photos=new HashSet<string>();
                    string cancel=BattleRules.Param("--phone-cancel");
                    bool paused=false;
                    var origin=player.transform.position;
                    var gaze=player.view.transform.forward;
                    bool walk=BattleRules.Has("--phone-move");
                    bool moved=false,looked=false;
                    bool wide=outside||tour&&run%2==1;
                    bool change=BattleRules.Has("--phone-switch")||tour&&run%3==1;
                    if(before!=wide)player.reentryViewPress=true;
                    while(player.PhoneActive&&Time.realtimeSinceStartup<deadline){
                        yield return end;
                        if(!player.PhoneActive)break;
                        ++frames;
                        string step=player.PhoneStage;
                        stages.Add(step);
                        if(timing&&step is ("Type" or "Reply"))times.Add(Time.unscaledDeltaTime*1000);
                        if(walk){
                            player.rideControls=new ValleyPlayer.Controls{
                                move=frames<=20?new Vector2(.22f,.23f):default,
                                look=frames<=10?new Vector2(.42f,-.19f):default};
                            moved|=(origin-player.transform.position).sqrMagnitude>.0001f;
                            looked|=Vector3.Angle(gaze,player.view.transform.forward)>.5f;
                        }
                        if(!paused&&step=="Type"&&probes){
                            paused=true;
                            float phase=phone.Duration;
                            int keys=phone.KeyCount;
                            player.Pause(true);
                            yield return new WaitForSecondsRealtime(.26f);
                            player.Pause(false);
                            Check("pause",player.PhoneActive&&phone.Duration==phase&&keys==phone.KeyCount);
                        }
                        if(!clicked&&change&&step is ("Check" or "Read")){
                            clicked=true;player.reentryViewPress=true;
                        }
                        if(step is "Type" or "Reply" or "Read"){
                            seenThird|=avatar.ThirdPerson;
                            seenFirst|=!avatar.ThirdPerson;
                        }
                        exclusive&=player.HeldEquipment==0&&!player.Equipment.Visible;
                        if(profile){
                            profile.ReviewSlide=profile.ReviewGrip=avatar.ThirdPerson&&
                                step is ("Unfold" or "Standby" or "Menu" or "Type" or "Check" or "Send" or "Sending" or "Sent" or "Incoming" or "Confirm" or "Reply" or "Read");
                            profile.ReviewOverhead=profile.ReviewSlide&&step is ("Incoming" or "Confirm" or "Reply" or "Read");
                        }
                        if(cancel==step){
                            player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
                            yield return null;yield return null;
                            player.rideControls=default;break;
                        }
                        if(death&&step is ("Type" or "Read")){
                            player.FireDamage(10000);
                            Check("death",player.Health==0&&!player.PhoneActive);
                            break;
                        }
                        if(save!=null){
                            string label=step;
                            if(step=="Type"){
                                if(phone.KeyErrorMm<0||phone.KeyTravelMm<=0)continue;
                                label=phone.TypedCount<6?"FirstKey":phone.TypedCount<phone.StrokeCount/2?"Type":"Mid";
                            }
                            if(step=="Reply"&&player.Inbox.pair!=0&&phone.Duration>0){
                                if(!photos.Contains("Answer")){
                                    File.WriteAllBytes(Path.Combine(folder,"Answer-"+id+".png"),phone.PanelImage.EncodeToPNG());
                                    photos.Add("Answer");
                                }
                                if(photos.Contains("Reply")&&phone.Duration%1f>.80f)label="Reaction";
                            }
                            if(step=="Check"&&!photos.Contains("Body")){
                                File.WriteAllBytes(Path.Combine(folder,"Body-"+id+".png"),phone.PanelImage.EncodeToPNG());
                                photos.Add("Body");
                            }
                            if(step=="Sent"&&player.ReplyRemaining<.17f)label="HalfClose";
                            if(step=="Incoming"&&player.Inbox.pair!=0&&photos.Add("Notice"))
                                File.WriteAllBytes(Path.Combine(folder,"Notice-"+id+".png"),phone.PanelImage.EncodeToPNG());
                            if(step=="Unfold"&&phone.Duration<1.095f)continue;
                            if(step=="PocketOut"&&phone.Duration<.666f)continue;
                            if(step=="Slam"&&phone.Duration%1f<.05f)continue;
                            if((!tour||run==0||label is "Reply" or "Reaction" or "Check" or "Slam")&&photos.Add(label))
                                save($"Phone-{id:D2}-{label}");
                        }
                    }
                    player.rideControls=default;
                    if(profile)profile.ReviewSlide=profile.ReviewOverhead=profile.ReviewGrip=false;
                    Debug.Log($"SMS WATCH id={id} seconds={phone.Duration:F2} frames={frames} lcd={phone.ScreenUpdates} mm={phone.PeakContact:F2} third={seenThird} first={seenFirst} stages={string.Join(",",stages)}");
                    if(death)break;
                    if(cancel!=null){
                        Check("skip",!player.PhoneActive&&player.HeldEquipment!=0);
                        break;
                    }
                    Check("sequence",!player.PhoneActive&&exclusive&&frames>1&&game.MatchTime>clock&&stages.Contains("Clock")&&
                        (!change||seenThird&&seenFirst)&&(change||wide?seenThird:seenFirst));
                    if(walk)Check("movement",moved&&looked);
                    if(najin){
                        var data=ValleyPhoneTexts.Pick(id);
                        Check("paired",id>0&&player.Outbox.pair==id&&player.Inbox.pair==id&&
                            player.IncomingCount==1&&player.Outbox.body==data.outgoingMessage&&
                            player.Inbox.body==data.incomingMessage&&player.Inbox.date>=player.Outbox.date);
                        Check("input",phone.TypedCount==data.keys.Length&&phone.KeyCount==phone.StrokeCount&&
                            phone.PeakContact<3.5f&&phone.ScreenUpdates>=data.keys.Length&&
                            stages.Contains("Check")&&stages.Contains("Sending")&&stages.Contains("Incoming")&&stages.Contains("Reply"));
                    }else Check("ordinary",id==0&&stages.Contains("Read")&&player.Outbox.pair==0&&player.Inbox.pair==0);
                    yield return new WaitForSeconds(.65f);
                    Check("restore",player.HeldEquipment!=0&&player.view.enabled&&player.Health>0&&!game.Active&&
                        player.HeldEquipment==(player.HasReviewLoadout?player.Loadout.active.held:player.gadgets[0]));
                    if(int.TryParse(BattleRules.Param("--phone-item"),out int chosen))
                        Check("chosen",player.HeldEquipment==chosen&&player.Equipment.Selected==chosen&&player.Equipment.Visible);
                    if(run==0)save?.Invoke("Phone-Restored");
                    if(timing){
                        LogHandsetTime(times,"phone");
                        int active=times.Count;
                        times.Clear();
                        float until=Time.realtimeSinceStartup+6;
                        while(Time.realtimeSinceStartup<until){
                            yield return end;
                            times.Add(Time.unscaledDeltaTime*1000);
                        }
                        LogHandsetTime(times,"ready");
                        Check("frame-sample",active>=30&&times.Count>=30&&game.MatchLive&&!player.PhoneActive);
                    }
                    player.BeginPhone(najin);
                    Check("once",!player.PhoneActive);
                    if(!pass&&!tour)break;
                }
                if(sampler){
                    sampler.Flush(Path.Combine(folder,"Handset.wav"));
                    Check("listener",sampler.HasSignal());Destroy(sampler);
                }
            }else{
                yield return new WaitForSeconds(1.8f);
                Check("vehicle",!player.PhoneActive&&game.ReviewIssued(initial));
                save?.Invoke("Phone-Ride");
            }
            if(probes&&najin&&!death&&!vehicle&&player.Health>0){
                yield return ReviewInterruptions(Check);
            }
            if(death||vehicle||BattleRules.Has("--phone-respawn")){
                if(!death){
                    yield return game.ReviewDepot("observer");
                    Check("death-map",game.ReviewDepotOK);
                }
                float limit=Time.realtimeSinceStartup+80;
                while(!game.ReadyToRedeploy&&!game.MatchEnded&&Time.realtimeSinceStartup<limit)yield return null;
                bool selected=game.ReadyToRedeploy&&game.SelectDeployment(game.Home,"foot");
                limit=Time.realtimeSinceStartup+70;
                while(selected&&game.Active&&!game.MatchEnded&&Time.realtimeSinceStartup<limit)yield return null;
                yield return end;
                Check("respawn",selected&&game.MatchLive&&!game.Active&&!player.Car&&!player.Bicycle&&
                    !player.PhoneActive&&player.ArrivalConsumed&&player.Health>0&&player.view.enabled);
                save?.Invoke("Phone-Return");
            }
            Debug.Log($"SMS RESULT role={FieldUniform.Role} release={initial??"foot"} count={count} result={pass}");
            Application.Quit(pass?0:1);
        }

        IEnumerator ReviewInterruptions(Action<string,bool> check){
            var input=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
            player.BeginPhone(true,4);
            yield return new WaitForSeconds(.61f);
            int total=player.Equipment.Total;
            player.rideControls=input;yield return null;
            player.rideControls=new ValleyPlayer.Controls{triggerHeld=true};
            yield return new WaitForSeconds(.7f);
            player.rideControls=default;yield return null;
            check("pre-send",!player.PhoneActive&&player.HeldEquipment!=0&&player.Equipment.Total==total&&
                player.Outbox.pair==0&&player.IncomingCount==0);
            player.BeginPhone(true,1);
            int previous=player.Health;
            player.FireDamage(1);
            check("hit",!player.PhoneActive&&player.Health==previous-1&&player.HeldEquipment!=0);
            foreach(string reason in new[]{"run","aim","melee","slot","hand","manual"}){
                player.BeginPhone(true,2);
                var command=new ValleyPlayer.Controls{run=reason=="run",aim=reason=="aim",melee=reason=="melee",
                    slot=reason=="slot"?player.gadgets[1]:0,hand=reason=="hand"};
                bool done=!player.PhoneFrame(ref command,reason=="manual");
                check(reason,done&&!player.PhoneActive&&!command.hand&&!command.melee&&!command.aim&&player.HeldEquipment!=0);
            }
            player.BeginPhone(true,1);
            float until=Time.realtimeSinceStartup+52;
            while(player.PhoneActive&&player.Outbox.pair==0&&Time.realtimeSinceStartup<until)yield return null;
            var skip=default(ValleyPlayer.Controls);
            player.PhoneFrame(ref skip,true);
            check("sent-skip",!player.PhoneActive&&player.Outbox.pair==1&&player.IncomingCount==0);
            yield return new WaitForSeconds(2.65f);
            check("late",!player.PhoneActive&&player.Inbox.pair==1&&player.IncomingCount==1&&player.HeldEquipment!=0);
            player.BeginPhone(true,7);
            player.CompleteSend(ValleyPhoneTexts.Pick(7),.3f);
            player.ResetPhone();
            yield return new WaitForSeconds(.42f);
            check("no-leak",!player.PhoneActive&&player.IncomingCount==0&&player.Outbox.pair==0);
            player.SkipArrival();player.IssueLoadout(true);
        }
    }
    public sealed partial class ValleyPlayer
    {
        internal bool HasReviewLoadout=>reviewKitPath!=null;
    }
}
