using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Replay normal player inputs on the live rig. Tick rate and renderer
        // rate intentionally differ. Observe the rendered pose before the
        // next input restores the first-person transforms.
        IEnumerator ReviewSeriesArms(string folder,int only,bool save){
            int fps=BattleRules.Has("--series-24")?24:BattleRules.Has("--series-120")?120:60;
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
            foreach(int id in new[]{ValleyEagle.G11,ValleyEagle.FFAR,ValleyEagle.Model700,
                                    ValleyEagle.M16,ValleyEagle.FAL}){
                if(only!=0&&id!=only)continue;
                ++cases;
                int start=failures;
                bool series=ValleyEagle.IsSeries(id),burst=ValleyEagle.IsBurst(id);
                bool select=id==ValleyEagle.FFAR;
                bool single=id==ValleyEagle.Model700;
                void Check(string label,bool pass,string message){
                    if(!pass)failures++;
                    checks++;
                    Debug.Log($"SERIES CHECK id={id} {label} pass={pass} {message}");
                }
                void Shot(string key){
                    if(save)SaveIndexFrame(folder,$"Series-{id:D2}-{key}",null);
                }
                FieldUniform.Wear(BattleRules.Has("--series-soldier")?FieldRole.Bear:FieldRole.Najin,player);
                gear.ReviewClearShots();
                player.BenchBegin(id);
                Tick(new ValleyPlayer.Controls{slot=id});
                Idle(1.5f);
                var gun=gear.eagle;
                if(!gun.root||gear.Selected!=id){
                    Check("selected",false,$"selected={gear.Selected}");continue;
                }
                int capacity=id switch{ValleyEagle.G11=>48,ValleyEagle.FFAR=>30,
                                       ValleyEagle.Model700=>4,_=>20};
                bool Seated()=>single?!gun.HasLooseRound:
                    gun.mag.localPosition.sqrMagnitude<1e-10f&&
                    Quaternion.Angle(Quaternion.identity,gun.mag.localRotation)<.02f;
                Check("fitted",CanEquip(id)&&gear.Visible&&gun.Capacity==capacity&&gun.ammo==capacity&&
                    gun.Selective==select&&gun.Automatic==select&&(!series||gun.SeriesFrameReady)&&Seated(),
                    $"capacity={gun.Capacity} series={gun.SeriesFrameReady} auto={gun.Automatic} close={gun.HasCloseMesh}");
                yield return end;Shot("00-Ready");
                Tick(new ValleyPlayer.Controls{aim=true});Idle(.87f);
                yield return end;Shot("01-Aim");
                var error=gun.ReviewOptics(cam);
                Check("aim",gear.Aim>.99f&&error.x<.003f&&error.y<.003f&&gun.OpticalTrimVisible,
                    $"aim={gear.Aim:F3} rear={error.x:F5} fore={error.y:F5} fov={cam.fieldOfView:F3}");
                Tick(new ValleyPlayer.Controls{aim=true});Idle(.51f);
                int first=gun.shots,total=gear.Total,hulls=gun.HullsEjected,thirdAt=-1;
                bool beat=true;
                int expected=0;
                float peak=0;
                for(int j=0;j<fps;j++){
                    Tick(new ValleyPlayer.Controls{trigger=j==0,triggerHeld=true});
                    int scheduled=1+Mathf.FloorToInt((j*dt+.000001f)/gun.CadencePeriod);
                    expected=burst?Mathf.Min(3,scheduled):select?scheduled:1;
                    if(thirdAt<0&&gun.shots-first>=3)thirdAt=j;
                    beat&=gun.shots-first==expected;
                    peak=Mathf.Max(peak,gun.ActionStroke);
                    if(j==Mathf.RoundToInt(.05f*fps)||j==Mathf.RoundToInt(.51f*fps)){
                        yield return end;Shot(j<fps/3?"02-Recoil":"03-Held");
                    }
                }
                Idle(.53f);
                int fired=gun.shots-first,released=gun.HullsEjected-hulls;
                Check("hold",beat&&fired==expected&&gear.Total==total-fired&&gun.ammo==capacity-fired&&
                     (!burst||thirdAt>=0&&thirdAt*dt<2*gun.CadencePeriod+dt+.00001f),
                    $"fired={fired}/{expected} ammo={gun.ammo} t3={thirdAt*dt:F4} beat={beat}");
                if(series)Check("action",released==(id==ValleyEagle.G11?0:fired)&&
                    (id==ValleyEagle.G11||peak>.025f),$"cases={released} stroke={peak:F4}");
                Toggle();
                first=gun.shots;
                Tick(new ValleyPlayer.Controls{trigger=true,triggerHeld=true});
                Idle(.64f);
                Check("tap",!gun.Automatic&&gun.shots-first==(burst?3:1)&&
                    (!select||gun.ModeAngle>20),$"shots={gun.shots-first} angle={gun.ModeAngle:F1} auto={gun.Automatic}");
                Idle(.9f);Toggle();
                Check("mode",gun.Automatic==select,$"auto={gun.Automatic}");
                if(burst){
                    for(int tail=2;tail>0;tail--){
                        gear.BenchFill(tail);
                        int before=gun.shots;
                        Tick(new ValleyPlayer.Controls{trigger=true});
                        Idle(.48f);
                        Check("short",gun.PendingShots==0&&gun.ammo==0&&gun.shots-before==tail,
                            $"tail={tail} fired={gun.shots-before} ammo={gun.ammo} pending={gun.PendingShots}");
                    }
                }
                if(!series)continue;
                gear.BenchFill(0);
                int stock=gear.Total,progress=0,commits=0,prior=0,step=0;
                float travel=0,tilt=0,palm=0,bend=0;
                bool carried=false,seam=true;
                float pinch=0;
                int looseFrames=0;
                int n=0;
                float[] marksAt={.072f,.165f,.216f,.266f,.322f,.4f,.457f,.518f,.591f,.63f,.688f,.774f,.84f,.908f,.966f};
                Tick(new ValleyPlayer.Controls{reload=true});
                while(gear.Busy&&step++<fps*9){
                    float t=gun.reload;
                    carried|=gun.HasLooseRound;
                    if(!single){
                        var read=gun.ReadMagazine();
                        if(!read.Registered&&seam)Debug.Log($"SERIES COLLAR id={id} t={t:F4} depth={read.depth*1000:F4}mm gap={read.gap*1000:F3} drift={read.drift*1000:F3} tilt={read.tilt:F3} held={read.held} visible={read.present} correct={read.correct} docked={read.docked}");
                        seam&=read.Registered;
                        if(read.AtMouth)tilt=Mathf.Max(tilt,read.tilt);
                        travel=Mathf.Max(travel,gun.mag.localPosition.magnitude);
                    }
                    if(n<marksAt.Length&&t>=marksAt[n]){
                        yield return end;
                        var l=player.hands.CurrentLeft;
                        var r=player.hands.CurrentRight;
                        var ml=gear.SupportHand.HasValue?Vector3.Distance(l.PalmContact,gear.SupportHand.Value.Point)*1000:999;
                        var mr=Vector3.Distance(r.PalmContact,gear.MainHand.Point)*1000;
                        palm=Mathf.Max(palm,Mathf.Max(ml,mr));
                        bend=Mathf.Max(bend,Mathf.Max(l.ReviewWristBend,r.ReviewWristBend));
                        if(gun.HasLooseRound){
                            var targets=gear.FingerTargets(false);
                            var index=targets==null?999:Vector3.Distance(r.DigitPad(0),targets[0])*1000;
                            var thumb=targets==null?999:Vector3.Distance(r.DigitPad(4),targets[4])*1000;
                            looseFrames++;
                            pinch=Mathf.Max(pinch,Mathf.Max(index,thumb));
                            Debug.Log($"SERIES PINCH id={id} stage={n} t={t:F3} index={index:F2} thumb={thumb:F2}");
                        }
                        Debug.Log($"SERIES HAND id={id} stage={n} t={t:F3} L={ml:F1} R={mr:F1} bendL={l.ReviewWristBend:F1} bendR={r.ReviewWristBend:F1}");
                        Shot("D"+(++n).ToString("D2"));
                    }
                    Tick();
                    if(gun.ammo>prior){
                        progress=Mathf.Max(progress,gun.ammo-prior);
                        commits++;
                    }
                    prior=gun.ammo;
                }
                Check("refill",!gear.Busy&&gear.Total==stock&&gun.ammo==capacity&&
                    commits==(single?capacity:1)&&progress==(single?1:capacity)&&
                    (single?carried:travel>.12f&&seam&&tilt<.2f)&&Seated(),
                    $"commits={commits} step={progress} ammo={gun.ammo}/{capacity} total={gear.Total}/{stock} path={travel:F3} seam={seam} tilt={tilt:F3} round={carried}");
                Check("grip",n==marksAt.Length&&palm<2&&bend<100,$"frames={n} palm={palm:F3} bend={bend:F2}");
                if(single)Check("contact",looseFrames>=2&&pinch<5,$"frames={looseFrames} pinch={pinch:F3}");
                Idle(.42f);
                gear.BenchFill(1);
                Tick(new ValleyPlayer.Controls{reload=true});
                for(int j=0;j<fps*5&&gun.reload<.44f&&gun.reload>0;j++)Tick();
                int original=player.gadgets[0],load=gear.Total;
                player.gadgets[0]=6;
                Tick(new ValleyPlayer.Controls{slot=6});Idle(1.25f);
                bool changed=gear.Selected==6&&Seated();
                Tick(new ValleyPlayer.Controls{slot=id});Idle(1.26f);
                player.gadgets[0]=original;
                Check("swap",changed&&gear.Selected==id&&gun.ammo==1&&gear.Total==load&&Seated(),
                    $"changed={changed} selected={gear.Selected} ammo={gun.ammo} stock={gear.Total}/{load}");
                view.ThirdPerson=true;
                for(int j=0;j<6;j++){Tick();yield return end;}
                Shot("05-Third");
                bool third=gear.Visible&&gun.root.gameObject.activeInHierarchy&&Seated();
                if(save&&body){
                    body.ReviewSlide=body.ReviewGrip=true;
                    Tick();yield return end;Shot("06-Right");
                    body.ReviewOverhead=true;Tick();yield return end;Shot("07-Left");
                    body.ReviewSlide=body.ReviewGrip=body.ReviewOverhead=false;
                }
                view.ThirdPerson=false;
                for(int j=0;j<6;j++){Tick();yield return end;}
                Shot("08-Return");
                Check("return",third&&gear.Visible&&Seated()&&gun.SeriesFrameReady,
                    $"third={third} visible={gear.Visible} seated={Seated()}");
                Debug.Log($"SERIES CASE id={id} fps={fps} pass={failures==start}");
            }
            if(body)body.ReviewStepSeconds=null;
            Debug.Log($"SERIES END cases={cases} checks={checks} failures={failures} fps={fps}");
            Application.Quit(cases>0&&failures==0?0:1);
        }
    }
}
