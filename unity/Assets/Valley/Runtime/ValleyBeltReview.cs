using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // --arms-review --weapon-bench --belt-review. Use the normal player
        // input/timing, including inventory accounting on interrupted changes.
        IEnumerator ReviewBelts(string folder,int only,bool save){
            const float dt=1f/60;
            int failures=0,checkedGuns=0;
            var end=new WaitForEndOfFrame();
            var gear=player.Equipment;
            var cam=player.view;
            var view=player.GetComponent<ValleyYunmi>();
            var body=player.GetComponent<ValleyNajin>();
            if(body)body.ReviewStepSeconds=dt;
            void T(ValleyPlayer.Controls controls=default){
                // Bench mode disables Player.Update. Restore the authored
                // view size as the live player does before each new pose.
                if(body)body.RestoreDisplay();
                player.ReviewEndurance();
                player.Step(dt,controls);
            }
            void Reset(int id){
                gear.ReviewClearShots();
                player.BenchBegin(id);
                T(new ValleyPlayer.Controls{slot=id});
                for(int i=0;i<84;i++)T();
            }
            foreach(int id in new[]{ValleyEagle.M60,ValleyEagle.Pecheneg}){
                if(only!=0&&id!=only)continue;
                FieldUniform.Wear(FieldRole.Najin,player);
                Reset(id);
                var gun=gear.eagle;
                int maximum=id==ValleyEagle.M60?5:8;
                bool ValidSeat()=>gun.FeedRegistered&&gun.LidTravel<.05f&&
                    gun.mag.localPosition.sqrMagnitude<1e-8f&&Quaternion.Angle(gun.mag.localRotation,Quaternion.identity)<.05f;
                bool pass=CanEquip(id)&&gear.Selected==id&&gun.Capacity==100&&gun.Automatic&&
                    gun.ExposedLinks==maximum&&ValidSeat();
                ++checkedGuns;
                void Shot(string moment){
                    if(save)SaveIndexFrame(folder,$"Belt-{id:D2}-{moment}",null);
                }
                yield return end;Shot("00-Hip");
                int initial=gear.Total,shots=gun.shots;
                float maxBolt=0;
                const int samples=53;
                bool cadence=true;
                for(int j=0;j<samples;j++){
                    T(new ValleyPlayer.Controls{trigger=j==0,triggerHeld=true});
                    // The first trigger is sampled at t=0, the last at
                    // (samples-1)*dt. Test every shot boundary, including
                    // updates between shots, without adding a phantom frame.
                    cadence&=gun.shots-shots==1+Mathf.FloorToInt((j*dt+.000001f)/gun.CadencePeriod);
                    maxBolt=Mathf.Max(maxBolt,gun.SlideTravel);
                    if(j==2||j==16){yield return end;Shot(j==2?"01-Kick":"02-Hold");}
                }
                int fired=gun.shots-shots;
                bool burst=cadence&&fired>1&&
                    gun.ammo==100-fired&&gear.Total==initial-fired&&maxBolt>.035f;
                pass&=burst;
                Debug.Log($"BELT BURST id={id} fired={fired} slide={maxBolt:F3} ammo={gun.ammo} pass={burst}");
                T(new ValleyPlayer.Controls{reload=true});
                for(int i=0;i<350&&gun.reload<.44f&&gun.reload>0;i++)T();
                pass&=gun.LidTravel>75&&gun.mag.localPosition.magnitude>.19f;
                int original=player.gadgets[0];
                player.gadgets[0]=6;
                T(new ValleyPlayer.Controls{slot=6});
                for(int i=0;i<52;i++)T();
                bool stopped=gear.Selected==6&&gun.ammo==100-fired&&ValidSeat();
                T(new ValleyPlayer.Controls{slot=id});
                for(int i=0;i<65;i++)T();
                player.gadgets[0]=original;
                stopped&=gear.Selected==id&&gun.ammo==100-fired&&gear.Total==initial-fired&&ValidSeat();
                pass&=stopped;
                Debug.Log($"BELT INTERRUPT id={id} pass={stopped}");
                for(int run=0;run<2;run++){
                    bool dry=run==1;
                    if(dry){
                        gear.BenchFill(3);T();
                        for(int left=3;left>0;left--){
                            pass&=gun.ExposedLinks==left;
                            T(new ValleyPlayer.Controls{trigger=true});
                            for(int i=0;i<14;i++)T();
                        }
                        pass&=gun.ammo==0&&gun.ExposedLinks==0;
                        yield return end;Shot("03-Empty");
                    }
                    int budget=gear.Total,before=gun.ammo;
                    float lid=0,separation=0,rack=0;
                    float[] frames={.080f,.158f,.245f,.336f,.424f,.522f,.574f,.627f,.698f,.756f,.874f,.913f,.958f};
                    int step=0;bool fitted=true;
                    int ticks=0;
                    T(new ValleyPlayer.Controls{reload=true});
                    while(gear.Busy&&ticks++<720){
                        float progress=gun.reload;
                        lid=Mathf.Max(lid,gun.LidTravel);
                        separation=Mathf.Max(separation,gun.mag.localPosition.magnitude);
                        if(progress>.81f)rack=Mathf.Max(rack,gun.SlideTravel);
                        fitted&=gun.FeedRegistered&&gun.ammo==before&&gear.Total==budget;
                        if(progress>.56f)fitted&=gun.mag.localPosition.magnitude<.0001f;
                        if(step<frames.Length&&progress>=frames[step]){
                            ++step;
                            if(dry||step==7){
                                yield return end;
                                var leftHand=player.hands.CurrentLeft;
                                var rightHand=player.hands.CurrentRight;
                                // Measure the animated palms against the transformed contact
                                // frames, not just the model's local latch coordinates.
                                var leftGoal=gear.SupportHand.Value.Point;
                                var rightGoal=gear.MainHand.Point;
                                float PalmGap(ValleyHands.Chain c,Vector3 at)=>Vector3.Distance(c.PalmContact,at)*1000;
                                float NearestPad(ValleyHands.Chain c,bool left){
                                    float min=float.MaxValue;
                                    var pads=gear.FingerTargets(left);
                                    for(int digit=0;digit<5;digit++)
                                        min=Mathf.Min(min,Vector3.Distance(c.DigitPad(digit),pads[digit]));
                                    return min*1000;
                                }
                                var gapL=PalmGap(leftHand,leftGoal);
                                var gapR=PalmGap(rightHand,rightGoal);
                                fitted&=gapL<2.0f&&gapR<2.0f;
                                Debug.Log($"BELT HAND id={id} at={progress:F3} palmL={gapL:F2} palmR={gapR:F2} padL={NearestPad(leftHand,true):F2} padR={NearestPad(rightHand,false):F2}");
                                Debug.Log($"BELT POSE id={id} dry={dry} fraction={progress:F3} lid={gun.LidTravel:F2} box={gun.mag.localPosition.magnitude:F4} links={gun.ExposedLinks} left={leftHand.ReviewWristBend:F2} right={rightHand.ReviewWristBend:F2}");
                                Shot((dry?"D":"T")+step.ToString("D2"));
                            }
                        }
                        T();
                    }
                    fitted&=step==frames.Length&&lid>83&&separation>.23f&&(!dry||rack>.051f)&&
                        !gear.Busy&&gun.ammo==100&&gear.Total==budget&&gun.ExposedLinks==maximum&&ValidSeat();
                    pass&=fitted;
                    Debug.Log($"BELT RELOAD id={id} dry={dry} seconds={ticks*dt:F2} angle={lid:F1} travel={separation:F3} rack={rack:F3} total={gear.Total} pass={fitted}");
                }
                for(int i=0;i<25;i++)T();
                yield return end;Shot("04-Ready");
                float originalSize=gear.WeaponRoot.lossyScale.x;
                bool Visible(string moment){
                    float size=gear.WeaponRoot.lossyScale.x;
                    var bounds=GeometryUtility.CalculateFrustumPlanes(cam);
                    int seen=0;
                    foreach(var renderer in gear.WeaponRoot.GetComponentsInChildren<MeshRenderer>())
                        if(renderer.enabled&&GeometryUtility.TestPlanesAABB(bounds,renderer.bounds))seen++;
                    bool visible=gear.Visible&&seen>=4&&size>originalSize*.35f&&originalSize>.05f;
                    Debug.Log($"BELT VIEW id={id} phase={moment} visible={seen} size={size:F4} pass={visible}");
                    return visible;
                }
                pass&=Visible("front");
                view.ThirdPerson=true;
                for(int i=0;i<6;i++){T();yield return end;}
                Shot("05-Third");pass&=Visible("third");
                if(save&&body){
                    body.ReviewSlide=body.ReviewGrip=true;
                    T();yield return end;Shot("06-Right");
                    body.ReviewOverhead=true;
                    T();yield return end;Shot("07-Left");
                    body.ReviewSlide=body.ReviewGrip=body.ReviewOverhead=false;
                }
                view.ThirdPerson=false;T();yield return end;
                Shot("08-Return");pass&=Visible("return");
                if(!pass)failures++;
                Debug.Log($"BELT CASE id={id} registered={gun.FeedRegistered} pass={pass}");
            }
            if(body)body.ReviewStepSeconds=null;
            Debug.Log($"BELT END count={checkedGuns} failures={failures}");
            Application.Quit(checkedGuns>0&&failures==0?0:1);
        }

        IEnumerator ReviewMountedMix(string folder){
            var eye=player.view;
            var tap=eye.gameObject.AddComponent<ValleyMixTap>();
            tap.StartTap(6);
            yield return new WaitForSecondsRealtime(.16f);
            for(int i=0;i<11;i++){
                player.sound.MountedReport(eye.transform.TransformPoint(.27f,-.04f,1.7f));
                yield return new WaitForSecondsRealtime(.092f);
            }
            yield return new WaitForSecondsRealtime(.89f);
            tap.Flush(Path.Combine(folder,"Mounted.wav"));
            bool ok=tap.HasSignal()&&tap.Seconds>=1;
            Debug.Log($"MOUNTED MIX seconds={tap.Seconds:F3} pass={ok}");
            Destroy(tap);
            Application.Quit(ok?0:1);
        }
    }
}
