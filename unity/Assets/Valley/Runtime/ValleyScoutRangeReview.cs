using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Opt-in only, run after an actual S4 purchase and boarding.
        // Use a raised, unobstructed test lane so a village roof cannot
        // change the measured maximum. Same driver, HUD, darts and hits.
        IEnumerator ReviewScoutRange(ValleyHouseArmor car,string folder){
            const float height=1.6f;
            float Level(bool scout){
                var p=ValleyHouseArmor.ProjectileCurve(true,scout);
                var v=Vector3.forward*p.speed;
                var at=Vector3.up*height;
                for(int i=0;i<960&&at.y>0&&at.z<p.limit;i++){
                    var step=p.Step(ref v,ValleyFlight.MaxStep,Vector3.zero);
                    at+=step*(step.y<0?Mathf.Clamp01(at.y/-step.y):1);
                }
                return Mathf.Min(p.limit,at.z);
            }
            float old=Level(false),flat=Level(true);
            var other=ValleyHouseArmor.ProjectileCurve(false,false);
            bool ok=flat>500&&old<90&&other.limit==180&&other.speed==110;
            Debug.Log($"RANGE LEVEL old={old:F2} scout={flat:F2} height={height:F2} other={other.limit} pass={ok}");
            var panel=new ValleySightFilm();
            var avatar=player.GetComponent<ValleyYunmi>();
            var end=new WaitForEndOfFrame();
            var delta=Time.captureDeltaTime;
            bool third=avatar.ThirdPerson;
            var initial=car.transform.position;
            var rotation=car.transform.rotation;
            var board=new GameObject("Range stop (review)");
            var wall=board.AddComponent<BoxCollider>();
            wall.size=new Vector3(20,20,.2f);
            try{
                avatar.ThirdPerson=false;
                car.ReviewDrive=true;
                car.scoutPrimary=false;
                car.aimFilm=panel;
                car.transform.SetPositionAndRotation(initial+Vector3.up*186,Quaternion.identity);
                car.localSeat.pan=0;
                car.localSeat.tilt=0;
                Time.captureDeltaTime=1f/(BattleRules.Has("--reticle-60")?60:30);
                Physics.SyncTransforms();
                for(int i=0;i<7;i++)yield return null;
                var eye=player.view.transform;
                for(int test=0;test<2;test++){
                    bool blocked=test==0;
                    float line=blocked?438:554;
                    board.transform.SetPositionAndRotation(eye.position+eye.forward*line,eye.rotation);
                    Physics.SyncTransforms();
                    for(int i=0;i<8;i++)yield return null;
                    yield return end;
                    SaveIndexFrame(folder,blocked?"Range-Far":"Range-Cap",null);
                    float focused=Vector3.Distance(eye.position,car.rangePoint);
                    bool painted=panel.rocket&&!panel.limit&&panel.ticks>=7&&
                        (blocked?panel.metres>430&&panel.metres<444:panel.metres==-ValleyHouseArmor.ScoutRocketRange);
                    bool picked=Mathf.Abs(focused-(blocked?line-.1f:ValleyHouseArmor.ScoutRocketRange))<.25f;
                    panel.Watch();
                    player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
                    yield return null;
                    player.rideControls=default;
                    for(int i=0;i<540&&panel.pending;i++)yield return null;
                    float deltaM=Vector3.Distance(panel.expected,panel.actual);
                    bool match=!panel.pending&&panel.contact==blocked&&panel.frames>20&&
                        Mathf.Abs(panel.flight-Mathf.Abs(panel.expectedDistance))<1f&&deltaM<3f&&
                        Mathf.Abs(panel.elapsed-panel.age)<=Time.captureDeltaTime*1.25f+.002f;
                    bool hit=match&&painted&&picked;
                    Debug.Log($"RANGE SCOUT lane={line:F2} view={focused:F2} hud={panel.expectedDistance} shot={panel.flight:F3} miss={deltaM:F4} frames={panel.frames} age={panel.age:F3} elapsed={panel.elapsed:F3} contact={panel.contact} display={painted} focus={picked} pass={hit}");
                    ok&=hit;
                }
            }finally{
                Destroy(board);
                Time.captureDeltaTime=delta;
                player.rideControls=default;
                avatar.ThirdPerson=third;
                if(car){
                    car.aimFilm=null;
                    car.transform.SetPositionAndRotation(initial,rotation);
                    car.ReviewDrive=false;
                }
            }
            Debug.Log($"RANGE END pass={ok}");
            Application.Quit(ok?0:1);
        }
    }
}