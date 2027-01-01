using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // --campaign 73 --impact-mix --traffic-review --traffic-hunter
        // Add --hunter-plate for a scout door instead of the ordinary hull.
        // Only the target poses and the driver's input are scripted. Never
        // issue a hit, refill, replace the aim pose, or step a projectile here.
        IEnumerator ReviewHunter(DriveStrip lane,string folder)
        {
            bool plate=BattleRules.Has("--hunter-plate");
            bool images=!BattleRules.Has("--traffic-quiet");
            float saved=Time.captureDeltaTime;
            var end=new WaitForEndOfFrame();
            var probe=new ValleyGunneryProbe();
            ValleyHouseArmor gun=null,target=null;
            ValleyBicycle cycle=null;
            ValleyCharacterDemo defender=null;
            bool cycleOk=false,armorOk=false;
            string stage="driver";
            bool Driving()=>gun&&gun.Ready&&gun.HumanDriver&&player.Car==gun&&!gun.ReviewDrive&&
                !gun.Flooded&&gun.slot==0&&gun.Capacity==1&&player.Health>0;
            int spent=0;
            IEnumerator Shoot(Vector3 aimPoint)
            {
                // Let the previous shot reload and let the recoil settle.
                // No R input is supplied anywhere in this drill.
                player.rideControls=default;
                for(int f=0;Driving()&&f<140&&(gun.used[0]!=0||gun.Feeding(0));f++)yield return null;
                if(!Driving()||gun.used[0]!=0||gun.Feeding(0))yield break;
                for(int f=0;f<4;f++){
                    var to=aimPoint-gun.Active.position;
                    to+=Vector3.up*(.5f*9.81f*to.sqrMagnitude/(110*110));
                    var aim=Quaternion.LookRotation(gun.transform.InverseTransformDirection(to)).eulerAngles;
                    var look=new Vector2(Mathf.DeltaAngle(gun.yaw,aim.y),Mathf.DeltaAngle(aim.x,gun.pitch));
                    player.rideControls=new ValleyPlayer.Controls{look=look/(1.45f*Mathf.Max(.15f,player.mouseGain))};
                    yield return null;yield return end;
                    if(!Driving())yield break;
                }
                int before=probe.solidHits;
                player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
                yield return null;yield return end;
                player.rideControls=default;
                if(!Driving()||gun.used[0]!=1)yield break;
                spent++;
                for(int f=0;f<35&&probe.solidHits==before;f++)yield return null;
                yield return end;
            }
            Vector3 side=Vector3.Cross(Vector3.up,lane.heading);
            bool Surface(float distance,out Vector3 mark){
                mark=lane.start+lane.heading*distance;
                if(!Physics.Raycast(mark+Vector3.up*1.8f,Vector3.down,out var floor,2.55f,
                    player.interactionMask,QueryTriggerInteraction.Ignore)||floor.normal.y<.94f)return false;
                mark=floor.point;return true;
            }
            try{
                Time.captureDeltaTime=1f/40;
                player.rideControls=default;
                player.Warp(lane.door,Quaternion.LookRotation(lane.heading).eulerAngles.y);
                yield return null;
                if(!Surface(9.4f,out var cycleMark)||!Surface(7.4f,out var pad))yield break;
                var kit=new HouseKit();
                kit.Preset(3);kit.main=0;
                gun=ValleyHouseArmor.Spawn(player,lane.start,lane.heading,kit);
                for(int f=0;f<200&&!Driving();f++)yield return null;
                if(!Driving())yield break;
                gun.gunneryProbe=probe;
                stage="cycle";
                if(!ValleyBicycle.Template)yield break;
                cycle=Instantiate(ValleyBicycle.Template,cycleMark+Vector3.up*.051f,Quaternion.LookRotation(-side));
                cycle.gameObject.SetActive(true);cycle.KeepFinish();
                player.fleet.Add(cycle);
                for(int i=0;i<14;i++)yield return null;
                var frame=cycle.Part("frame");
                if(!frame||!cycle.CanRide||frame.Health!=frame.maximum)yield break;
                Physics.SyncTransforms();
                // Pick an actual, attached collision shape near the down tube.
                var centre=cycle.transform.TransformPoint(0,.46f,0);
                float best=float.PositiveInfinity;
                Vector3 point=centre;
                foreach(var c in cycle.GetComponentsInChildren<Collider>()){
                    if(!c.enabled||c.isTrigger||c is WheelCollider||c.gameObject.layer==2||c.gameObject.layer==27)continue;
                    float d=(c.bounds.center-centre).sqrMagnitude;
                    if(d>=best)continue;
                    best=d;point=c.bounds.center;
                }
                if(float.IsInfinity(best))yield break;
                yield return Shoot(point);
                cycleOk=Driving()&&spent==1&&probe.solidHits==1&&probe.solidCycle==cycle&&probe.solidRange>4&&
                    !cycle.CanRide&&frame.Broken&&cycle.Part("front_rim").Detached&&cycle.Part("rear_rim").Detached;
                Debug.Log($"HUNTER CYCLE shots={spent} hit={probe.solidPart} range={probe.solidRange:F2} frame={frame.maximum:F1}->{frame.Health:F1} rideable={cycle.CanRide} pass={cycleOk}");
                if(images)SaveIndexFrame(folder,"Hunter-Cycle",null);
                stage="opponent";
                // Place the second target closer than the cycle, out of its
                // path. Let this opponent board normally before testing hits.
                var door=pad+(Quaternion.LookRotation(side)*Quaternion.Inverse(Quaternion.LookRotation(lane.heading)))*(lane.door-lane.start);
                defender=player.Facilities.CreateAnimationDemo();
                defender.BeginPatrol(door,!player.StrategicView.HomeRabbit,player.transform,1);
                defender.enabled=false;defender.ArmForMatch();defender.Dispatch(door,1);
                var enemy=new HouseKit();
                if(plate)enemy.ScoutSet(4);else enemy.Preset(3);
                target=ValleyHouseArmor.Spawn(player,pad,side,enemy,defender);
                for(int t=0;t<220&&target&&defender.armor==target&&!target.MatchDriverReady;t++){
                    defender.AdvancePatrol(Time.deltaTime);
                    yield return null;
                }
                if(!Driving()||!target||!target.DrivesMatchVehicle(defender)||target.Hull!=100||!player.CanHit(null,defender))yield break;
                // Hold only the target driver's orders; it cannot start a
                // repair or drive off while its full-strength hull is measured.
                target.ReviewDrive=true;
                Physics.SyncTransforms();
                stage="hull";
                point=target.transform.TransformPoint(0,.66f,0);
                if(plate){
                    float closest=float.PositiveInfinity;
                    foreach(var c in target.GetComponentsInChildren<BoxCollider>()){
                        if(!c.enabled||c.isTrigger||c.name is not ("Vent" or "Shield"))continue;
                        float d=(c.bounds.center-gun.Muzzle).sqrMagnitude;
                        if(d>=closest)continue;
                        closest=d;point=c.bounds.center;
                    }
                    if(float.IsInfinity(closest))yield break;
                }
                bool impacts=true;
                int shots=0;
                while(Driving()&&target&&target.Hull>0&&shots<4){
                    float hull=target.Hull;
                    int hits=probe.solidHits,previous=spent;
                    yield return Shoot(point);
                    shots++;
                    bool armored=probe.solidPart is "Vent" or "Shield" or "Bonnet";
                    float loss=armored?28.875f:52.5f;
                    bool direct=target&&spent==previous+1&&probe.solidHits==hits+1&&probe.solidCar==target&&
                        probe.solidRange>3&&probe.solidCosine>=.39f&&(!plate||shots>1||armored)&&
                        Mathf.Abs(target.Hull-Mathf.Max(0,hull-loss))<.015f;
                    Debug.Log($"HUNTER HULL shot={shots} plate={armored} hit={probe.solidPart} range={probe.solidRange:F2} cosine={probe.solidCosine:F3} hull={hull:F2}->{(target?target.Hull:-1):F2} pass={direct}");
                    if(images)SaveIndexFrame(folder,"Hunter-Hull-"+shots,null);
                    if(!direct){impacts=false;break;}
                }
                armorOk=impacts&&Driving()&&shots>=2&&shots<=4&&target&&target.Hull==0&&!target.gameObject.activeSelf;
                stage="complete";
            }finally{
                player.rideControls=default;
                if(gun){
                    gun.gunneryProbe=null;
                    if(player.Car==gun)gun.Release();
                    gun.gameObject.SetActive(false);Destroy(gun.gameObject);
                }
                if(target){
                    if(defender&&defender.armor==target)target.RetireCrew(defender);
                    if(target.gameObject.activeSelf){target.gameObject.SetActive(false);Destroy(target.gameObject);}
                }
                if(defender){defender.gameObject.SetActive(false);Destroy(defender.gameObject);}
                if(cycle){player.fleet.Remove(cycle);cycle.gameObject.SetActive(false);Destroy(cycle.gameObject);}
                Time.captureDeltaTime=saved;
                bool ok=cycleOk&&armorOk;
                Debug.Log($"HUNTER RESULT stage={stage} plate={plate} fired={spent} hits={probe.solidHits} cycle={cycleOk} armor={armorOk} pass={ok}");
                Application.Quit(ok?0:1);
            }
        }
    }
}
