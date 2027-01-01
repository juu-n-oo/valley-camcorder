using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // --arms-review --weapon-bench --service-review. Drive the normal
        // selector, fire, aim, slot and reload input, including the FAL.
        IEnumerator ReviewServiceArms(string folder,int only,bool save){
            int fps=BattleRules.Has("--service-30")?30:BattleRules.Has("--service-120")?120:60;
            float dt=1f/fps;
            int failures=0,cases=0,checks=0;
            var end=new WaitForEndOfFrame();
            var gear=player.Equipment;
            var cam=player.view;
            var view=player.GetComponent<ValleyYunmi>();
            var body=player.GetComponent<ValleyNajin>();
            if(body)body.ReviewStepSeconds=dt;
            void Tick(ValleyPlayer.Controls controls=default){
                if(body)body.RestoreDisplay();
                player.ReviewEndurance();
                player.Step(dt,controls);
            }
            void Idle(float seconds){
                for(int j=0;j<Mathf.CeilToInt(fps*seconds);j++)Tick();
            }
            void Toggle(){
                var c=new ValleyPlayer.Controls{interact=true,interactHeld=true,reload=true,reloadHeld=true};
                player.ResolveGlockKeys(ref c,dt);
                // Do not pass an unconsumed E to a nearby scene prop.
                Tick();
                c=default;
                player.ResolveGlockKeys(ref c,dt);
                Idle(.18f);
            }
            foreach(int id in new[]{ValleyEagle.FN2000,ValleyEagle.SCAR,ValleyEagle.MP7,ValleyEagle.TEC9,ValleyEagle.FAL}){
                if(only!=0&&id!=only)continue;
                ++cases;
                int start=failures;
                bool fal=id==ValleyEagle.FAL;
                bool select=id is not (ValleyEagle.FAL or ValleyEagle.TEC9);
                void Check(string label,bool pass,string message){
                    if(!pass)failures++;
                    checks++;
                    Debug.Log($"ARMS CHECK id={id} {label} pass={pass} {message}");
                }
                void Shot(string key){
                    if(save)SaveIndexFrame(folder,$"Series-{id:D2}-{key}",null);
                }
                FieldUniform.Wear(BattleRules.Has("--service-soldier")?FieldRole.Bear:FieldRole.Najin,player);
                gear.ReviewClearShots();
                player.BenchBegin(id);
                Tick(new ValleyPlayer.Controls{slot=id});
                Idle(1.5f);
                var gun=gear.eagle;
                if(!gun.root||gear.Selected!=id){
                    Check("selected",false,$"selected={gear.Selected}");continue;
                }
                int capacity=id switch{ValleyEagle.TEC9=>21,ValleyEagle.FN2000=>30,ValleyEagle.MP7=>40,_=>20};
                bool Seat(){
                    var read=gun.ReadMagazine();
                    return read.Registered&&read.present&&read.docked&&!gun.SecondMagazine;
                }
                bool visible=gear.Visible&&gear.WeaponRoot&&gun.root.gameObject.activeInHierarchy;
                Check("fitted",CanEquip(id)&&visible&&gun.Capacity==capacity&&gun.ammo==capacity&&gun.Selective==select&&
                    gun.Automatic==select&&(fal||gun.ServiceFrameReady)&&Seat(),
                    $"capacity={gun.Capacity} visible={visible} close={gun.HasCloseMesh} skin={gun.ServiceFrameReady} seated={Seat()} auto={gun.Automatic}");
                yield return end;Shot("00-Ready");
                Tick(new ValleyPlayer.Controls{aim=true});Idle(.91f);
                yield return end;Shot("01-Aim");
                var marks=gun.OpticalMarks;
                // Screen points include both pillarbox margins. pixelWidth / 2
                // alone is the centre of a zero-origin render target.
                var centre=cam.pixelRect.center;
                var rear=cam.WorldToScreenPoint(gun.root.TransformPoint(marks.rear));
                var fore=cam.WorldToScreenPoint(gun.root.TransformPoint(marks.front));
                float a=Vector2.Distance(rear,centre),b=Vector2.Distance(fore,centre);
                Check("aim",gear.Aim>.99f&&fore.z>rear.z&&rear.z>cam.nearClipPlane&&a<=2&&b<=2&&
                    (fal||gun.OpticalTrimVisible),$"aim={gear.Aim:F3} rear={a:F3} fore={b:F3}");
                Tick(new ValleyPlayer.Controls{aim=true});Idle(.62f);
                int first=gun.shots,hulls=gun.HullsEjected,total=gear.Total;
                float peak=0,lever=0;
                bool beat=true;
                int pulses=1;
                for(int j=0;j<fps;j++){
                    Tick(new ValleyPlayer.Controls{trigger=j==0,triggerHeld=true});
                    if(select)pulses=1+Mathf.FloorToInt((j*dt+.000001f)/gun.CadencePeriod);
                    beat&=gun.shots-first==pulses;
                    if(!fal){peak=Mathf.Max(peak,gun.ActionStroke);lever=Mathf.Max(lever,gun.LeverStroke);}
                    if(j==Mathf.RoundToInt(.05f*fps)||j==Mathf.RoundToInt(.54f*fps)){
                        yield return end;Shot(j<fps/3?"02-Recoil":"03-Held");
                    }
                }
                Idle(.29f);
                int fired=gun.shots-first;
                int released=gun.HullsEjected-hulls;
                Check("hold",beat&&fired==pulses&&gun.ammo==capacity-fired&&gear.Total==total-fired,
                    $"fired={fired} expected={pulses} ammo={gun.ammo} cadence={beat}");
                if(!fal){
                    bool forward=id==ValleyEagle.FN2000;
                    Check("motion",peak>.012f&&((id is ValleyEagle.SCAR or ValleyEagle.TEC9)?lever>.012f:lever==0)&&
                        released==fired-(forward?4:0)&&(!forward||gun.CasesInChute==4&&gun.ChuteAngle>70),
                        $"slide={peak:F4} lever={lever:F4} released={released} queued={gun.CasesInChute} gate={gun.ChuteAngle:F2}");
                }
                Toggle();
                first=gun.shots;
                for(int j=0;j<fps/2;j++)Tick(new ValleyPlayer.Controls{trigger=j==0,triggerHeld=true});
                float angle=gun.ModeAngle;
                Check("single",!gun.Automatic&&gun.shots-first==1&&(!select||angle>30),
                    $"auto={gun.Automatic} fired={gun.shots-first} mode={angle:F2}");
                Toggle();
                Check("selector",gun.Automatic==select&&gun.ModeAngle<.5f,$"auto={gun.Automatic} mode={gun.ModeAngle:F2}");
                if(fal)continue;
                int budget=gear.Total,held=gun.ammo,firstSlot=player.gadgets[0];
                Tick(new ValleyPlayer.Controls{reload=true});
                for(int j=0;j<fps*5&&gun.reload<.44f&&gun.reload>0;j++)Tick();
                bool pulled=gun.mag.localPosition.magnitude>.06f&&gun.reload>.39f;
                player.gadgets[0]=6;
                Tick(new ValleyPlayer.Controls{slot=6});Idle(1.13f);
                bool swapped=gear.Selected==6&&gun.ammo==held&&Seat();
                Tick(new ValleyPlayer.Controls{slot=id});Idle(1.21f);
                player.gadgets[0]=firstSlot;
                Check("interrupt",pulled&&swapped&&gear.Selected==id&&gun.ammo==held&&gear.Total==budget&&Seat(),
                    $"pulled={pulled} swapped={swapped} selected={gear.Selected} ammo={gun.ammo} total={gear.Total}");
                for(int run=0;run<2;run++){
                    bool dry=run==1;
                    if(dry){
                        gear.BenchFill(1);Tick();
                        Tick(new ValleyPlayer.Controls{trigger=true});
                        Idle(.31f);yield return end;Shot("04-Empty");
                        Check("spent",gun.ammo==0,$"ammo={gun.ammo}");
                    }
                    string name=dry?"D":"T";
                    int stock=gear.Total,before=gun.ammo;
                    int i=0,ticks=0,bad=0;
                    float pull=0,drift=0,tilt=0,gap=0,palm=0,bend=0,fingers=0,nearLever=float.MaxValue;
                    bool paired=false;
                    float[] marksAt={.091f,.176f,.219f,.278f,.328f,.393f,.44f,.493f,.582f,.626f,.689f,.752f,.81f,.873f,.925f,.971f};
                    Tick(new ValleyPlayer.Controls{reload=true});
                    while(gear.Busy&&ticks++<fps*8){
                        float t=gun.reload;
                        var read=gun.ReadMagazine();
                        if(!read.Registered||!read.present){
                            if(bad++<2)Debug.Log($"ARMS SEAM id={id} {name} t={t:F4} present={read.present} docked={read.docked} seat={read.seat:F6} correct={read.correct} edge={read.edge:F4} drift={read.drift:F6} tilt={read.tilt:F3} gap={read.gap:F4}");
                        }
                        if(read.AtMouth){
                            drift=Mathf.Max(drift,read.drift);tilt=Mathf.Max(tilt,read.tilt);
                        }
                        gap=Mathf.Max(gap,read.gap);
                        paired|=gun.SecondMagazine;
                        if(t>.7f)pull=Mathf.Max(pull,gun.LeverStroke);
                        if(i<marksAt.Length&&t>=marksAt[i]){
                            i++;
                            yield return end;
                            var l=player.hands.CurrentLeft;
                            var r=player.hands.CurrentRight;
                            float ml=gear.SupportHand.HasValue?Vector3.Distance(l.PalmContact,gear.SupportHand.Value.Point)*1000:999;
                            float mr=Vector3.Distance(r.PalmContact,gear.MainHand.Point)*1000;
                            float Pad(ValleyHands.Chain limb,bool support){
                                var targets=gear.FingerTargets(support);float smallest=float.MaxValue;
                                if(targets!=null)for(int d=0;d<5;d++)
                                    smallest=Mathf.Min(smallest,1000*Vector3.Distance(limb.DigitPad(d),targets[d]));
                                return smallest;
                            }
                            float pl=Pad(l,true),pr=Pad(r,false);
                            if(dry&&t>=.80f&&t<.90f){
                                var hand=id==ValleyEagle.MP7?r:l;
                                for(int d=0;d<5;d++)
                                    nearLever=Mathf.Min(nearLever,1000*Vector3.Distance(hand.DigitPad(d),gun.ChargeAnchor));
                            }
                            palm=Mathf.Max(palm,Mathf.Max(ml,mr));
                            bend=Mathf.Max(bend,Mathf.Max(l.ReviewWristBend,r.ReviewWristBend));
                            fingers=Mathf.Max(fingers,Mathf.Max(pl,pr));
                            if(i==2||i==5||i==8||i==10){
                                var hand=cam.WorldToViewportPoint(l.PalmContact);
                                var ctr=cam.WorldToViewportPoint(gun.mag.TransformPoint(ValleyEagle.MagazinePalm(id)));
                                var local=cam.transform.InverseTransformPoint(gun.root.position);
                                Debug.Log($"ARMS FRAME id={id} {name}{i:D2} palm={hand:F3} clip={ctr:F3} anchor={local:F3} fov={cam.fieldOfView:F2} close={gun.HasCloseMesh}");
                            }
                            Debug.Log($"ARMS HAND id={id} {name}{i:D2} t={t:F3} L={ml:F2} R={mr:F2} padL={pl:F2} padR={pr:F2} bendL={l.ReviewWristBend:F1} bendR={r.ReviewWristBend:F1} gap={read.gap:F3} lever={gun.LeverStroke:F3} pair={gun.SecondMagazine}");
                            if(dry||id==ValleyEagle.TEC9||i is 2 or 5 or 7 or 10)Shot(name+i.ToString("D2"));
                        }
                        Tick();
                    }
                    Check(name+"-seam",bad==0&&gap>.1f&&drift<.0002f&&tilt<.2f&&Seat(),
                        $"ticks={ticks} bad={bad} gap={gap:F4} drift={drift:F6} tilt={tilt:F3} seated={Seat()}");
                    Check(name+"-feed",!gear.Busy&&i==marksAt.Length&&gun.ammo==capacity&&gear.Total==stock&&
                        before<capacity&&paired==(dry||id==ValleyEagle.TEC9)&&(dry?pull>.02f:pull<.0001f),
                        $"steps={i} seconds={ticks*dt:F3} stock={gear.Total} ammo={gun.ammo} lever={pull:F4} pair={paired}");
                    Check(name+"-hands",palm<2&&bend<100&&(!dry||nearLever<27),
                        $"palm={palm:F3} closestPadMax={fingers:F2} bend={bend:F2} leverGap={(dry?nearLever:-1):F2}");
                    Idle(.31f);
                }
                view.ThirdPerson=true;
                for(int j=0;j<6;j++){Tick();yield return end;}
                Shot("05-Third");
                bool third=gear.Visible&&gun.root.gameObject.activeInHierarchy&&Seat();
                if(save&&body){
                    body.ReviewSlide=body.ReviewGrip=true;
                    Tick();yield return end;Shot("06-Right");
                    body.ReviewOverhead=true;Tick();yield return end;Shot("07-Left");
                    body.ReviewSlide=body.ReviewGrip=body.ReviewOverhead=false;
                }
                view.ThirdPerson=false;
                for(int j=0;j<6;j++){Tick();yield return end;}
                Shot("08-Return");
                Check("return",third&&gear.Visible&&Seat()&&gun.ServiceFrameReady,
                    $"third={third} visible={gear.Visible} seated={Seat()}");
                Debug.Log($"ARMS CASE id={id} fps={fps} pass={failures==start}");
            }
            if(body)body.ReviewStepSeconds=null;
            Debug.Log($"ARMS END cases={cases} checks={checks} failures={failures} fps={fps}");
            Application.Quit(cases>0&&failures==0?0:1);
        }
    }
}