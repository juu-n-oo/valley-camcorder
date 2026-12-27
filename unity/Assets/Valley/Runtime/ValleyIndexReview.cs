using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer{
        internal void ClearFieldReview()=>ClearRivals();
        internal void ClearReviewFall()=>BicycleFall=null;
        internal bool rideTest;
        internal Controls rideControls;
        internal bool RestartRide(Vector3 at,Vector3 forward){
            if(BicycleFall||Rewinding)return false;
            var bike=Bicycle;
            if(!bike){
                bike=Instantiate(ValleyBicycle.Template,at,Quaternion.LookRotation(-forward));
                bike.gameObject.SetActive(true);
                bike.KeepFinish();
                fleet.Add(bike);
                Warp(at+Vector3.right*.38f,Quaternion.LookRotation(forward).eulerAngles.y,0);
                nearbyBicycle=bike;
                BoardCycle();
                if(!Bicycle)return false;
            }
            bike.Body.position=at;
            bike.Body.rotation=Quaternion.LookRotation(-forward);
            bike.Body.linearVelocity=bike.Body.angularVelocity=Vector3.zero;
            bike.Body.WakeUp();
            bicycleHeadYaw=pitch=0;
            return true;
        }
        internal void ReviewTip(){
            var bike=Bicycle;
            Bicycle=null;bike.Dismount();
            var at=bike.transform.position;
            var line=Quaternion.LookRotation(Vector3.ProjectOnPlane(bike.Forward,Vector3.up));
            Warp(at+line*Vector3.right*.72f,line.eulerAngles.y);
            var turn=line*Quaternion.Euler(0,180,90);
            at.y=ValleyCharacterDemo.TowFloor(bike,at,turn);
            bike.transform.SetPositionAndRotation(at,turn);
            bike.Body.position=at;bike.Body.rotation=turn;
            Physics.SyncTransforms();
        }
    }
    internal sealed partial class ValleyCharacterDemo
    {
        internal bool ReviewWindowSight(Vector3 target)=>CanSee(target);
        internal bool ReviewParking(ValleyPlayer user){
            var bike=patrolBike;
            blockedRide=0;
            ParkCycle(bike);
            bool transfer=bike.Owner==this&&bike.AvailableTo(user)&&bike.Register(user)&&bike.Owner==user;
            transfer&=bike.AvailableTo(this)&&bike.Register(this)&&bike.Owner==this;
            user.FleetTick(121);
            rideDelay=0;
            bike.Body.linearVelocity=bike.Forward*4;
            CycleMove(.02f,bike.transform.position,bike.Forward*40,false,out _);
            return transfer&&bike.Owner==this&&bike.Pilot==this&&patrolBike==bike&&!bike.Register(user);
        }
        internal bool ReviewRollingExit(){
            var bike=patrolBike;
            if(!bike||bike.CatchSpeed<3)return false;
            bike.LaunchFromHQ();
            RidePose();
            CycleMove(.02f,Position,bike.Forward*4,false,out _);
            return Fallen&&!patrolBike&&!bike.Occupied&&riseAt-Time.time<1.1f;
        }
        internal bool ReviewGuardEquipment(){
            var checks=new System.Collections.Generic.HashSet<string>();
            foreach(var f in guide.Facilities.WatchPoints){
                if(!f||!f.isActiveAndEnabled||!f.CanUse||f.IsLocked||f.enabledState||f.opened||checks.Contains(f.kind))continue;
                if(f.gasValve)f.gasValve.GuardCooldown=0;
                if(!StartService(f,f.Contact))continue;
                bool active=f.Igniting||f.enabledState||f.opened;
                FinishUse();
                if(active&&!f.Igniting&&!f.enabledState&&!f.opened)checks.Add(f.kind);
            }
            var prop=System.Array.Find(FindObjectsByType<ValleyFixture>(),
                f=>f.CanBarricade&&f.kind=="chair");
            if(!prop)prop=System.Array.Find(FindObjectsByType<ValleyFixture>(),f=>f.CanBarricade);
            bool built=false;
            if(prop){
                CarryBarrier(prop);
                placed=1;watchDirection=Vector3.forward;
                foreach(var p in guide.stations){
                    GuardGoal=p;
                    PlaceBarrier(p);
                    if(!shield){built=!prop.IsCarried;break;}
                }
                if(shield)DropShield();
            }
            Debug.Log($"GUARD switches={string.Join(",",checks)} barrier={built} prop={prop?.kind}");
            return built&&checks.Contains("faucet")&&checks.Contains("burner")&&checks.Contains("valve");
        }
    }
    internal static class FieldTrace {
        static ValleyStrategicView map;
        static float start;
        static System.Text.StringBuilder events;
        // The player log can be on slow removable storage. Keep every sample,
        // including outliers, and issue the writes after the final measured frame.
        static readonly System.Collections.Generic.List<string> traceLines=new(2048);
        internal static void Record(string line){
            if(map)traceLines.Add(line);
            else if(Debug.isDebugBuild)Debug.Log(line);
        }
        internal static void Flush(){
            foreach(string line in traceLines)Debug.Log(line);
            traceLines.Clear();
        }
        internal static void Begin(ValleyStrategicView field){
            traceLines.Clear();map=field;start=Time.time;
            events=new System.Text.StringBuilder(1024*1024);
        }
        internal static void Finish(string folder){
            Flush();map=null;
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"battle-events.log"),events.ToString());
            events=null;
        }
        internal static void Note(ValleyCharacterDemo actor,string action,Vector3? location=null){
            if(!map||!actor)return;
            var p=location??actor.Position;
            if(action is ("shot" or "passengerShot" or "mg" or "burn" or "ball" or "launch" or "scoutLaunch" or "foot" or "aboard")){
                foreach(var hit in Physics.RaycastAll(p+Vector3.up*.37f,Vector3.down,1.2f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    if(!hit.collider.TryGetComponent<ValleySurface>(out var surface)||surface.stair||surface.bank is not ("indoorStone" or "indoorWood")||hit.normal.y<.8f)continue;
                    if(Physics.Raycast(p+Vector3.up*1.26f,Vector3.up,3.7f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        events.AppendLine($"COVERED {Time.time-start:F1} {(actor.Rabbit?"R":"B")} {action} {p}");
                    events.AppendLine($"ROOM {Time.time-start:F1} {(actor.Rabbit?"R":"B")} {action} {p}");
                    break;
                }
            }
            float best=60;string near="road";
            foreach(var id in flags){
                float distance=Vector3.Distance(map.MarkerFor(id),p);
                if(distance<best){near=id;best=distance;}
            }
            events.AppendLine($"EVENT {Time.time-start:F1} {(actor.Rabbit?"R":"B")} {near} {action} {p.x:F1} {p.z:F1}");
        }
        internal static readonly string[] flags={"A","B","C","D","E"};
    }

    public sealed partial class ValleyTape
    {
        System.Collections.IEnumerator ReviewFlood(string folder,string hq){
            var map=player.StrategicView;
                var rain=player.GetComponent<ValleyWeather>();
                var streamMap=player.world.Map;
                rain.SetSky(ValleyWeather.Sky.Monsoon);
                player.rideTest=true;
                bool floodOK=true;
                var wear=new FieldFinish();
                wear.Advance(95,4,false,false,true,false);
                float Cycle(FieldFinish state,float seconds){
                    int frames=0;
                    for(float phase=0;phase<1&&frames<1200;frames++)phase+=state.Stroke(phase)/(seconds*120);
                    return frames/120f;
                }
                float dust=wear.dust,sticky=wear.Stroke(.29f);
                float dirtyPump=Cycle(wear,1.48f),dirtyMag=Cycle(wear,1.86f);
                wear.Advance(22,3,true,false,true,false);
                float mud=wear.mud;
                wear.Advance(1,0,false,true,true,false);
                floodOK&=dust>.8f&&sticky<.4f&&mud>.5f&&wear.Grit==0&&wear.Stroke(.29f)==1;
                float cleanPump=Cycle(wear,1.48f),cleanMag=Cycle(wear,1.86f);
                Debug.Log($"EXPOSURE simulated pump={dirtyPump:F2}->{cleanPump:F2} magazine={dirtyMag:F2}->{cleanMag:F2}");
                floodOK&=dirtyPump>cleanPump*1.3f&&dirtyMag>cleanMag*1.3f;
                wear.Advance(90,0,false,false,false,false);wear.fire=3;
                wear.Advance(1,0,false,false,true,false);
                floodOK&=wear.charred>0&&wear.fire>0;
                wear.Advance(.2f,0,false,true,true,false);
                floodOK&=wear.fire==0;
                Debug.Log($"EXPOSURE sand={dust} mud={mud} dirtyStroke={sticky} clean={wear.Stroke(.29f)} burn={wear.charred} pass={floodOK}");
                var channel=streamMap.river;
                var bankRow=channel[channel.Length/2];
                var leftBank=new Vector3(bankRow.left-15,2,-bankRow.z);
                var rightBank=new Vector3(bankRow.right+15,2,-bankRow.z);
                int wetBefore=0,wetAfter=0,shallow=0;
                var bankSamples=new System.Collections.Generic.List<Vector3>();
                for(int side=-1;side<=1;side+=2)for(int test=0;test<240;test++){
                    var q=new Vector3((side<0?bankRow.left:bankRow.right)+test*.2f*side,10,-bankRow.z);
                    if(!Physics.Raycast(q,Vector3.down,out var bed,18,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    bankSamples.Add(bed.point);
                    if(streamMap.RiverAbove(bed.point))wetBefore++;
                }
                rain.AdvanceFlood(365);
                foreach(var q in bankSamples)if(streamMap.RiverAbove(q)){
                    wetAfter++;if(streamMap.WaterLevel(q)-q.y<.45f)shallow++;
                }
                var bend=player.Facilities.RoadGoal(leftBank,rightBank);
                float drift=streamMap.HullDrift((leftBank+rightBank)*.5f).magnitude;
                Debug.Log($"FLOOD transect={bankSamples.Count} dryStageWet={wetBefore} crestWet={wetAfter} shallow={shallow} via={bend} goal={rightBank} drift={drift}");
                floodOK&=wetAfter>wetBefore&&drift>1&&drift<4&&bend!=rightBank;
                var pool=(leftBank+rightBank)*.5f;
                pool.y=streamMap.WaterLevel(pool)-.16f;
                var kit=new HouseKit();kit.Preset(5,true);
                var ship=ValleyHouseArmor.Spawn(player,pool,Vector3.right,kit,null,true);
                ship.Board=1;
                for(int j=0;j<36;j++)ship.Drive(.04f,1,0,false,false,false,false,false);
                var delta=ship.transform.position-pool;
                Debug.Log($"FLOOD carrier displacement={delta} stalled={ship.CheckFlood()}");
                floodOK&=!ship.CheckFlood()&&delta.x>.1f&&Mathf.Abs(delta.z)>.15f;
                Destroy(ship.gameObject);
                map.Choose(hq,false);
                floodOK&=map.Deploy();
                float timeout=Time.realtimeSinceStartup+50;
                while(map.Active&&Time.realtimeSinceStartup<timeout)yield return null;
                var seen=new System.Collections.Generic.HashSet<ValleyCharacterDemo>();
                int swims=0,observations=0,bikes=0,cars=0;
                for(int tick=0;tick<30;tick++){
                    yield return new WaitForSeconds(1);
                    foreach(var unit in player.rivals){
                        if(!unit||unit.Fallen)continue;
                        observations++;if(unit.Swimming){
                            swims++;
                            if(seen.Add(unit))Debug.Log($"FLOOD rescue t={tick} actor={unit.name} at={unit.Position} mounted={unit.armor!=null}");
                        }
                        if(unit.armor)cars++;
                    }
                    foreach(var bike in player.fleet)if(bike&&bike.Pilot)bikes++;
                    if(tick==0||tick==25){
                        var eyeCam=player.view.transform;
                        var saveAt=eyeCam.position;var saveQ=eyeCam.rotation;
                        eyeCam.SetPositionAndRotation(rightBank+Vector3.up*8+Vector3.right*24,Quaternion.LookRotation(Vector3.left+Vector3.down*.49f));
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,"HighBank"+tick,null);
                        eyeCam.SetPositionAndRotation(saveAt,saveQ);
                    }
                }
                floodOK&=observations>0&&swims==0&&shallow>0;
                var coat=player.exposure;
                if(coat){
                    coat.enabled=false;
                    for(int stage=0;stage<3;stage++){
                        coat.ReviewSurface(stage);
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,new[]{"Sand","Mud","Rinsed"}[stage],null);
                        Debug.Log($"EXPOSURE player stage={stage} slot={player.Equipment.Selected} drawn={player.Equipment.Visible} grit={coat.GunDirt} stroke={player.StrokeSpeed(.73f)}");
                        floodOK&=stage==2?coat.GunDirt==0:coat.GunDirt>.9f;
                    }
                }else floodOK=false;
                Debug.Log($"FLOOD pass={floodOK} observations={observations} swimming={swims} bicycle={bikes} mounted={cars}");
                Application.Quit(floodOK?0:1);yield break;
        }

        // Run only in a separate validation process, using the normal scene and UI.
        // Diagnostic only. Bracket subsystems so a long physics or render
        // frame can be distinguished from an actor Update or coroutine.
        static UnityEngine.LowLevel.PlayerLoopSystem TraceRide(UnityEngine.LowLevel.PlayerLoopSystem root){
            var stages=new System.Collections.Generic.List<UnityEngine.LowLevel.PlayerLoopSystem>();
            foreach(var stage in root.subSystemList){
                if(stage.subSystemList!=null&&stage.subSystemList.Length>0){
                    stages.Add(TraceRide(stage));continue;
                }
                double started=0;
                stages.Add(new UnityEngine.LowLevel.PlayerLoopSystem{type=typeof(ValleyTape),updateDelegate=()=>started=Time.realtimeSinceStartupAsDouble});
                stages.Add(stage);
                stages.Add(new UnityEngine.LowLevel.PlayerLoopSystem{type=typeof(ValleyTape),updateDelegate=()=>{
                    double duration=Time.realtimeSinceStartupAsDouble-started;
                    if(duration>.082)Debug.Log($"RIDE stage={stage.type?.Name} frame={Time.frameCount} ms={duration*1000:F1}");
                }});
            }
            root.subSystemList=stages.ToArray();
            return root;
        }

        IEnumerator ReviewPickup(string folder){
            player.rideTest=true;player.ClearFieldReview();player.valleyPopulation=1;
            var host=player.Car;
            if(!host||!host.Scout){Debug.LogError("PICKUP missing HQ scout");Application.Quit(1);yield break;}
            var at=host.transform.position;
            var forward=host.transform.forward;
            host.Release();host.gameObject.SetActive(false);Destroy(host.gameObject);
            var map=player.StrategicView;
            var kit=new HouseKit();kit.ScoutSet(3);
            var pilot=player.rivals[0]=player.Facilities.CreateAnimationDemo();
            pilot.BeginPatrol(at,map.HomeRabbit,player.transform,1);
            pilot.ArmForMatch();pilot.Dispatch(at,1);
            var scout=ValleyHouseArmor.Spawn(player,at,forward,kit,pilot);
            var seat=scout.places[2];
            var side=-scout.transform.right;
            var door=scout.Threshold(seat);
            void Walk(float away){
                var p=door+side*away;
                if(scout.Floor(p,out var floor))p=floor;
                player.Warp(p,Quaternion.LookRotation(-side).eulerAngles.y,0);
            }
            Walk(4);yield return new WaitForSeconds(.5f);
            Walk(2);yield return new WaitForSeconds(.35f);
            bool cancel=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--walk-away")>=0;
            bool valid=scout.WaitingForPlayer!=map.Solo;
            Debug.Log($"PICKUP role={FieldUniform.Role} wait={scout.WaitingForPlayer} expected={!map.Solo}");
            if(map.Solo){
                Walk(0);
                valid&=!scout.JoinPlayer()&&!player.Car;
            }else if(cancel){
                Walk(5);yield return new WaitForSeconds(.3f);
                valid&=!scout.WaitingForPlayer;
                yield return new WaitForSeconds(3);
                valid&=!player.Car&&Vector3.Distance(at,scout.transform.position)>.1f;
            }else{
                Walk(.25f);
                yield return new WaitForSeconds(2.5f);
                valid&=scout.WaitingForPlayer&&scout.AtPassengerDoor&&scout.Speed==0&&scout.places[0].Settled;
                player.GetComponent<ValleyYunmi>().ThirdPerson=false;
                Debug.Log($"PICKUP door={scout.AtPassengerDoor} stopped={scout.Speed==0} ready={scout.places[0].Settled}");
                yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Pickup",null);
                player.rideControls=new ValleyPlayer.Controls{interact=true};yield return null;player.rideControls=default;
                yield return new WaitForSeconds(.5f);
                valid&=player.Car==scout&&scout.localSeat==seat&&!seat.Settled&&scout.Speed==0;
                float limit=Time.time+6;
                while(player.Car&&Time.time<limit&&!seat.Settled)yield return null;
                valid&=seat.Settled&&scout.places[0].actor==pilot&&!scout.WaitingForPlayer;
                yield return new WaitForSeconds(1.25f);
                valid&=Vector3.Distance(at,scout.transform.position)>.1f;
                Debug.Log($"PICKUP motor={scout.ReviewMotor} cruise={scout.ReviewCruise} open={player.sound.OpenedDoors} close={player.sound.ClosedDoors}");
                yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"PassengerRide",null);
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--drop-review")>=0){
                    float rolling=Mathf.Abs(scout.Speed);
                    valid&=rolling>1&&!scout.OnHandle&&scout.AlliedPassenger;
                    player.rideControls=new ValleyPlayer.Controls{interact=true};
                    yield return null;player.rideControls=default;
                    bool braking=scout.DropRequested&&Mathf.Abs(scout.Speed)<rolling&&!seat.exit;
                    valid&=braking;
                    limit=Time.time+10;
                    while(player.Car&&!seat.exit&&Time.time<limit)yield return null;
                    var stoppedAt=scout.transform.position;
                    bool held=seat.exit&&scout.Speed==0;
                    bool opened=false;
                    while(player.Car&&Time.time<limit){
                        held&=scout.Speed==0&&Vector3.Distance(stoppedAt,scout.transform.position)<.01f;
                        if(!opened&&seat.enter<.72f&&seat.enter>.32f){
                            opened=Quaternion.Angle(seat.door.localRotation,Quaternion.identity)>45;
                            yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"DropDoor",null);
                        }
                        yield return null;
                    }
                    bool closed=!player.Car&&!seat.Taken&&Quaternion.Angle(seat.door.localRotation,Quaternion.identity)<.1f;
                    yield return new WaitForSeconds(1.6f);
                    float resumed=Vector3.Distance(stoppedAt,scout.transform.position);
                    valid&=held&&opened&&closed&&resumed>.1f&&!scout.WaitingForPlayer&&scout.places[0].actor==pilot;
                    Debug.Log($"DROP initial={rolling} braking={braking} stationary={held} opened={opened} closed={closed} resumed={resumed} valid={valid}");
                }
            }
            Debug.Log($"PICKUP final open={player.sound.OpenedDoors} close={player.sound.ClosedDoors}");
            Debug.Log($"PICKUP cancel={cancel} seated={seat.Settled} distance={Vector3.Distance(at,scout.transform.position)} valid={valid}");
            Application.Quit(valid?0:1);
        }

        IEnumerator ReviewScout(string folder){
            var car=player.Car;
            if(!car||!car.Scout){Debug.LogError("SCOUT spawn failed");Application.Quit(1);yield break;}
            var avatar=player.GetComponent<ValleyYunmi>();
            avatar.ThirdPerson=false;
            IEnumerator Until(System.Func<bool> ready){
                float limit=Time.realtimeSinceStartup+10;
                while(!ready()&&Time.realtimeSinceStartup<limit)yield return null;
            }
            IEnumerator Snap(string id,float time){
                yield return new WaitForSeconds(time);yield return new WaitForEndOfFrame();SaveIndexFrame(folder,id,null);
            }
            yield return Until(()=>car.localSeat.Settled);yield return Snap("Driver",2.1f);
            var seat=car.localSeat;
            bool ok=seat.Settled&&car.Occupants==1&&FixedSize("scout");Debug.Log($"SCOUT initial={ok} passengers={car.Occupants}");
            player.rideControls=new ValleyPlayer.Controls{trigger=true};yield return null;player.rideControls=default;
            yield return Snap("One",.4f);
            player.rideControls=new ValleyPlayer.Controls{trigger=true};yield return null;player.rideControls=default;
            yield return Snap("Empty",.3f);
            Debug.Log($"SCOUT launched={car.Salvo}");
            ok&=car.Salvo==2;
            seat.pan=-63;seat.tilt=48;
            yield return Snap("Crank",.26f);
            var aim=car.transform.InverseTransformDirection(seat.crank.position-player.view.transform.position);
            var rot=Quaternion.LookRotation(aim).eulerAngles;
            seat.pan=Mathf.DeltaAngle(0,rot.y);seat.tilt=rot.x;yield return Snap("Handle",.24f);
            if(!car.OnHandle){Debug.LogError("SCOUT crank outside ray");Application.Quit(1);yield break;}
            yield return null;
            player.rideControls=new ValleyPlayer.Controls{interact=true};yield return null;player.rideControls=default;
            yield return Until(()=>seat.Exposed);yield return Snap("Side",1.95f);
            Debug.Log($"SCOUT side={seat.lean} glass={seat.glass} armed={player.ScoutArmed}");
            ok&=seat.Exposed&&player.ScoutArmed;
            if(car.localSeat==null||!car.localSeat.Settled){Application.Quit(1);yield break;}
            seat.pan=-37;seat.tilt=0;yield return Snap("WindowAim",.4f);avatar.ThirdPerson=true;yield return Snap("Lean",.2f);
            if(seat.open)car.Window(seat);
            yield return Until(()=>seat.Inside&&car.Salvo==0);yield return Snap("Closed",2.35f);
            ok&=seat.Inside&&car.Salvo==0;
            avatar.ThirdPerson=false;
            ok&=car.Transfer(seat,1);seat=car.localSeat;
            player.Equipment.Select(7);
            yield return Until(()=>seat.Settled);yield return Snap("Passenger",1.7f);Debug.Log($"SCOUT passenger={seat.index} armed={car.Personal} visible={player.Equipment.Visible} ok={ok}");
            player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};yield return null;player.rideControls=default;
            yield return Snap("Front",.46f);
            Debug.Log($"SCOUT broken={car.BrokenGlass} ammo={player.Equipment.Ammo}");
            ok&=car.BrokenGlass;
            ok&=car.Transfer(seat,2);seat=car.localSeat;
            yield return Until(()=>seat.Settled);yield return Snap("Rear",1);
            var pilot=player.Facilities.CreateAnimationDemo();
            pilot.BeginPatrol(car.Threshold(car.places[3]),true,player.transform,1);
            pilot.ArmForMatch();pilot.Dispatch(pilot.Position,1);
            car.Embark(car.places[3],pilot);
            ok&=car.Roof(seat);
            yield return Until(()=>seat.Exposed&&car.places[3].Settled);yield return Snap("Roof",2.1f);
            bool lockHeld=car.roofSeat==seat&&!car.Roof(car.places[3]);
            Debug.Log($"SCOUT roof={seat.rise} lock={lockHeld} passengers={car.Occupants}");
            ok&=lockHeld;
            seat.pan=173;yield return Snap("RoofBack",.2f);
            car.Roof(seat);seat.pan=0;yield return Until(()=>seat.Inside);
            yield return new WaitForSeconds(1.2f);
            if(!car.places[0].Taken)car.Transfer(seat,0);
            yield return Until(()=>car.localSeat.Settled);
            if(car.localSeat==car.places[0]){
                car.localSeat.exit=true;
                yield return Until(()=>car.places[0].actor==pilot&&car.places[0].Settled);
            }
            ok&=car.places[0].actor==pilot;
            Debug.Log($"SCOUT driverAI={car.places[0].actor!=null} ok={ok}");
            foreach(int i in HouseKit.Scouts){
                var p=car.transform.position;var d=car.transform.forward;
                car.Release();car.gameObject.SetActive(false);Destroy(car.gameObject);
                if(i==HouseKit.Scouts[0]&&pilot){pilot.gameObject.SetActive(false);Destroy(pilot.gameObject);}
                var kit=new HouseKit();kit.ScoutSet(i);
                car=ValleyHouseArmor.Spawn(player,p,d,kit);
                avatar.ThirdPerson=true;car.ReviewAngle=true;
                yield return Until(()=>car.localSeat.Settled);yield return Snap("Scout"+i,.27f);
            }
            car.ReviewAngle=false;
            var allies=new ValleyCharacterDemo[3];
            for(int i=1;i<4;i++){
                var seatAt=car.places[i];
                var at=car.Threshold(seatAt)+car.transform.right*(seatAt.Side*.26f);
                var ally=allies[i-1]=player.Facilities.CreateAnimationDemo();
                ally.BeginPatrol(at,i%2==0,player.transform,1);
                ally.ArmForMatch();ally.Dispatch(at,i);
                // Hold the test volunteers at the doors until offered a seat.
                ally.enabled=false;
                player.StrategicView.SetParticipant(ally.transform,false,true);
            }
            yield return Until(()=>car.Occupants==4);
            foreach(var ally in allies)if(ally.armor==car)ally.enabled=true;
            yield return Until(()=>System.Array.TrueForAll(car.places,p=>p.Settled));
            ok&=car.Occupants==4&&System.Array.TrueForAll(car.places,p=>p.Settled);
            foreach(var ally in allies)if(ally.armor==car){
                var box=ally.OccupantBounds(car.transform);
                float clearance=Mathf.Min(car.Headroom-box.max.y,car.InnerWidth-Mathf.Max(-box.min.x,box.max.x));
                Debug.Log($"CABIN {box} scale={ally.ActorScale} clearance={clearance:F3}");
                ok&=Mathf.Abs(ally.ActorScale-ValleyNajin.PatrolScale)<.0001f;
            }
            car.ReviewAngle=true;yield return Snap("Occupied",.2f);car.ReviewAngle=false;
            Debug.Log($"SCOUT full={car.Occupants} ok={ok}");
            avatar.ThirdPerson=false;car.localSeat.pan=171;car.localSeat.tilt=22;
            yield return Snap("Crew",.3f);
            car.localSeat.pan=0;car.localSeat.tilt=0;avatar.ThirdPerson=true;
            var start=car.transform.position;
            player.rideControls=new ValleyPlayer.Controls{move=Vector2.up,run=true};
            yield return new WaitForSeconds(1.4f);player.rideControls=default;
            ok&=Vector3.Distance(start,car.transform.position)>1;
            Debug.Log($"SCOUT moved={Vector3.Distance(start,car.transform.position)} ok={ok}");
            player.GetComponent<ValleyWeather>()?.SetSky(ValleyWeather.Sky.Monsoon);
            for(int tick=0;tick<90;tick++)car.CabinRain(.5f,true);
            Debug.Log($"CABIN water={car.RainDepth}");
            avatar.ThirdPerson=false;car.localSeat.pan=180;car.localSeat.tilt=66;
            yield return Snap("Puddle",.4f);
            car.Damage(105);
            bool fatal=player.Health==0&&!player.Car&&System.Array.TrueForAll(allies,a=>a.Health==0&&!a.armor);
            Debug.Log($"WRECK scout health={player.Health} allDown={fatal}");
            ok&=fatal;
            Application.Quit(ok?0:1);
        }
        IEnumerator ReviewBreach(string folder){
            yield return new WaitForSeconds(2);
            var car=player.Car;
            if(!car){Debug.LogError("BREACH missing car");Application.Quit(1);yield break;}
            car.ReviewDrive=true;car.Board=1;
            var woods=FindAnyObjectByType<ValleyForest>();
            int small=0,large=0,wall=0,blast=0,bumper=0;
            var dir=Vector3.forward;
            foreach(var tile in player.world.timberTiles){
                if(!tile.Key.enabled)continue;
                foreach(var tree in tile.Value){
                    if(tree==null||woods.Down(tree))continue;
                    float r=tree.height*.024f*tree.width;
                    if(r<=.16f?small!=0:large!=0)continue;
                    var root=new Vector3(tree.x,tree.y,-tree.z);
                    if(!car.Floor(root-dir*(1.94f*car.SizeFactor+r),out var ground)||Mathf.Abs(ground.y-root.y)>.17f)continue;
                    car.transform.SetPositionAndRotation(ground,Quaternion.identity);
                    // Put the listener at the test vehicle before the first synchronous impact.
                    player.sound.listener.position=ground+Vector3.up;
                    Physics.SyncTransforms();
                    int tries=0;
                    int before=tile.Key.sharedMesh.triangles.Length;
                    while(!woods.Down(tree)&&tries<5){
                        yield return new WaitForSeconds(.24f);car.Speed=12;
                        car.Drive(.03f,1,0,true,false,false,false,false);
                        tries++;
                    }
                    if(!woods.Down(tree))continue;
                    var voice=GameObject.Find("Timber sound")?.GetComponent<AudioSource>();
                    bool recorded=voice&&voice.clip&&voice.isPlaying;
                    yield return new WaitForSeconds(1.5f);
                    if(r>.16f){yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Tilting",null);}
                    yield return new WaitForSeconds(2.4f);
                    Debug.Log($"TIMBER recorded={recorded} angle settled after impact");
                    if(!recorded){Application.Quit(1);yield break;}
                    int removed=before-(tile.Key.enabled?tile.Key.sharedMesh.triangles.Length:0);
                    Debug.Log($"BREACH scout={car.Scout} radius={r} hits={tries} removed={removed}");
                    if(removed<=0)continue;
                    if(r<=.16f)small=tries;else large=tries;
                    if(small>0&&large>0)break;
                }
                if(small>0&&large>0)break;
            }
            yield return new WaitForSeconds(2.1f);yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Breach",null);
            foreach(var part in FindObjectsByType<ValleyFixture>()){
                if(part.kind!="wallPanel")continue;
                var panel=part.GetComponentInChildren<BoxCollider>();
                if(!panel)continue;
                if(bumper==0){
                    var inward=panel.size.x<panel.size.z?panel.transform.right:panel.transform.forward;
                    var face=panel.bounds.center-inward*(Mathf.Min(panel.size.x,panel.size.z)*.5f+1.95f*car.SizeFactor);
                    face.y=panel.bounds.min.y-.12f;
                    for(int side=-1;side<=1&&!part.Broken;side+=2){
                        var startAt=side==1?face:face+inward*(3.9f*car.SizeFactor+Mathf.Min(panel.size.x,panel.size.z));
                        car.transform.SetPositionAndRotation(startAt,Quaternion.LookRotation(inward*side));
                        Physics.SyncTransforms();
                        for(int n=1;n<=6;n++){
                            yield return new WaitForSeconds(.24f);car.Speed=11;
                            car.Drive(.03f,1,0,true,false,false,false,false);
                            if(part.Broken){bumper=n;break;}
                            if(car.Speed>0)break;
                        }
                    }
                    if(part.Broken)continue;
                }
                if(wall==0){
                    int count=0;
                    while(!part.Broken&&count<7){player.Facilities.BreachImpact(panel,panel.bounds.center,dir,1);count++;}
                    if(part.Broken&&count>1)wall=count;
                }else{
                    var center=panel.bounds.center;
                    for(int n=0;n<2&&!part.Broken;n++)player.Facilities.FlagCaseBlast(center,5.6f,55,9);
                    if(part.Broken){blast=1;break;}
                }
            }
            Debug.Log($"BREACH small={small} large={large} panel={wall} rocket={blast} bumper={bumper}");
            bool passed=small==1&&large>=1&&wall>1&&blast==1&&bumper>0;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--water-review")>=0){
                var map=player.world.Map;
                bool pool=false;
                foreach(var bank in map.river){
                    var at=new Vector3((bank.left+bank.right)*.5f,0,-bank.z);
                    at.y=map.WaterLevel(at)-.65f;
                    if(!map.Walkable(at)||!map.RiverAbove(at)||!Physics.Raycast(at+Vector3.up*.25f,Vector3.down,out var hit,8,Physics.DefaultRaycastLayers)||hit.point.y>at.y-1.15f)continue;
                    if(!map.RiverAbove(at+Vector3.left*2)||!map.RiverAbove(at+Vector3.right*2))continue;
                    pool=true;
                    var from=new Vector3(bank.left-10,0,-bank.z);
                    var to=new Vector3(bank.right+10,0,-bank.z);
                    var waypoint=player.Facilities.RoadGoal(from,to);
                    Debug.Log($"WATER bridge {from} to {to} via {waypoint}");
                    passed&=waypoint!=to;
                    car.transform.SetPositionAndRotation(hit.point,Quaternion.identity);
                    car.Speed=6;car.ReviewDrive=false;Physics.SyncTransforms();
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
                    yield return new WaitForSeconds(.4f);
                    passed&=car.Flooded&&car.Speed==0;
                    player.rideControls=new ValleyPlayer.Controls{interact=true};
                    yield return null;yield return null;
                    player.rideControls=default;
                    yield return new WaitForSeconds(2.6f);
                    Debug.Log($"WATER flooded={car.Flooded} speed={car.Speed} out={!player.Car} swim={player.Swimming}");
                    passed&=!player.Car&&player.Swimming;
                    yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Swim",null);
                    var bikeAt=player.transform.position+Vector3.forward*1.4f;
                    bikeAt.y=map.WaterLevel(bikeAt)-1.12f;
                    var cycle=player.IssueCycle(player.StrategicView.Home,bikeAt,Vector3.forward,false);
                    if(!cycle){passed=false;break;}
                    Physics.SyncTransforms();
                    bool prevented=!cycle.Mount(player);
                    player.rideControls=new ValleyPlayer.Controls{range=true};
                    yield return null;
                    player.rideControls=default;
                    yield return new WaitForSeconds(.32f);
                    Debug.Log($"WATER mountBlocked={prevented} towing={player.waterTow==cycle} rideTest={player.rideTest} swim={player.Swimming} cycle={cycle.transform.position} player={player.transform.position}");
                    passed&=prevented&&player.waterTow==cycle;
                    player.DropTow();
                    break;
                }
                passed&=pool;
            }
            Application.Quit(passed?0:1);
        }
        IEnumerator ReviewLodging(string folder){
            int passed=0;
            for(int model=0;model<3;model++){
                var kit=new HouseKit();
                if(model==0)kit.ScoutSet(4);else kit.Preset(1,model==2);
                var rig=ValleyHouseArmor.Spawn(player,player.field.Tread(0),Vector3.forward,kit,null,true);
                rig.Board=1;
                int attempts=0;
                bool crossed=false;
                foreach(var skin in FindObjectsByType<ValleySurface>()){
                    if(skin.stair||skin.bank!="indoorStone"||skin.GetComponentInParent<ValleyFixture>())continue;
                    var box=skin.GetComponent<BoxCollider>();
                    if(!box||!box.enabled||box.size.y<2.1f||Mathf.Max(box.size.x,box.size.z)<3.4f)continue;
                    var center=box.bounds.center;
                    float closest=99;
                    for(int k=0;k<player.field.steps.Length/3;k+=18)closest=Mathf.Min(closest,Vector3.Distance(center,player.field.Tread(k)));
                    if(closest>13)continue;
                    // Require a grade-level entry, not an isolated balcony or upstairs partition.
                    bool groundLevel=false;
                    for(int k=0;k<player.field.steps.Length/3;k+=18){
                        var foot=player.field.Tread(k);
                        if(Vector3.Distance(foot,center)>14)continue;
                        if(foot.y<box.bounds.min.y-1){groundLevel=false;break;}
                        if(Mathf.Abs(foot.y-box.bounds.min.y)<.5f)groundLevel=true;
                    }
                    if(!groundLevel)continue;
                    var dir=box.size.x<box.size.z?skin.transform.right:skin.transform.forward;
                    if(Vector3.Dot(center-player.field.Tread(0),dir)<0)dir=-dir;
                    for(int side=-1;side<=1;side+=2){
                        var axis=dir*side;
                        center.y=box.bounds.min.y+.08f;
                        var start=center-axis*(2.02f*rig.SizeFactor+.15f);
                        if(!rig.Floor(start,out var from)||!rig.Floor(center+axis*1.5f,out var to)||Mathf.Abs(from.y-center.y)>.21f||Mathf.Abs(to.y-from.y)>.25f)continue;
                        var rotation=Quaternion.LookRotation(axis);
                        if(Physics.CheckBox(from+Vector3.up*.76f,new(.79f*rig.SizeFactor,.51f,1.61f*rig.SizeFactor),rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                        attempts++;
                        rig.transform.SetPositionAndRotation(from,rotation);
                        rig.Speed=11;
                        for(int step=0;step<54;step++){
                            rig.Drive(.04f,.68f,0,false,false,false,false,false);
                            if(!box.enabled&&Vector3.Dot(rig.transform.position-center,axis)>rig.SizeFactor*1.85f){crossed=true;break;}
                            if(rig.Speed==0){
                                if(step>19)break;
                                yield return new WaitForSeconds(.24f);
                            }
                        }
                        Debug.Log($"LODGE {model} at={center} broken={!box.enabled} travel={Vector3.Dot(rig.transform.position-from,axis)} crossed={crossed}");
                        if(crossed||!box.enabled||attempts>=9)break;
                    }
                    if(crossed||attempts>=9)break;
                }
                if(crossed)passed++;
                Destroy(rig.gameObject);
            }
            Debug.Log($"LODGE passed={passed}/3");
            Application.Quit(passed==3?0:1);
        }
        IEnumerator ReviewSupply(string folder,string hq){
            yield return new WaitForSeconds(.5f);
            var supply=player.Resupply;
            player.gadgets[3]=ValleyResupply.Slot;
            player.Step(.02f,new ValleyPlayer.Controls{slot=ValleyResupply.Slot});
            player.Step(.02f,new ValleyPlayer.Controls{trigger=true});
            bool placed=supply.Count==1;
            Debug.Log($"SUPPLY player={placed} selected={player.bagSelected} score={player.CombatScore}");
            if(!placed){Application.Quit(1);yield break;}
            var p=player.transform.position;
            var drop=supply.Find(p);
            if(drop==null){Debug.LogError("SUPPLY cannot reach");Application.Quit(1);yield break;}
            bool ok=!supply.Place()&&drop.model.GetComponentInChildren<Renderer>()!=null;
            var variant=new HouseKit();
            for(int id=1;id<=5;id++)for(int drive=0;drive<2;drive++)for(int weapon=0;weapon<3;weapon++){
                variant.Preset(id,drive==1);variant.main=weapon;
                ok&=variant.hull==id&&variant.cabin==id&&variant.wheel==id&&variant.horn==id&&variant.tracks==(drive==1);
            }
            for(int id=2;id<=7;id++){
                variant.ScoutSet(id);
                ok&=variant.scout==id&&!variant.tracks&&variant.main==1;
            }
            Debug.Log($"SUPPLY fixed variants={ok}");
            var view=player.view.transform;
            var pos=view.position;var rot=view.rotation;
            view.position=drop.point+Vector3.Cross(Vector3.up,player.transform.forward).normalized*1.65f+Vector3.up*1.1f;
            view.LookAt(drop.point+Vector3.up*.22f);
            yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"SupplyBag",null);
            view.SetPositionAndRotation(pos,rot);
            int before=player.CombatScore;
            supply.Near(p,false);supply.Advance(.8f,true);
            supply.Advance(.1f,false);
            ok&=!supply.Active;
            supply.Near(p,false);supply.Advance(2.5f,true);
            Debug.Log($"SUPPLY result={supply.Result} noSelf={before==player.CombatScore}");
            ok&=supply.Result=="RESUPPLIED  4 WEAPONS"&&before==player.CombatScore;
            for(int refill=0;refill<12;refill++)supply.Advance(2.4f,true);
            Debug.Log($"DUFFEL full={supply.Result} unchanged={before==player.CombatScore}");
            ok&=supply.Result=="AMMO FULL"&&before==player.CombatScore;
            supply.Cancel();
            var ally=player.Facilities.CreateAnimationDemo();
            ally.BeginPatrol(p,true,player.transform,1);ally.enabled=false;
            ally.wallet=new ValleyPlayer.Wallet();
            supply.Credit(drop,ally);
            bool enemy=before==player.CombatScore;
            drop.rabbit=ally.Rabbit;
            supply.Credit(drop,ally);
            bool paid=player.CombatScore>before;
            ok&=enemy&&paid;
            drop.until=Time.time-.1f;
            bool expired=!supply.Near(p,false)&&supply.Count==0;
            bool locked=ValleyResupply.CooldownSeconds(player.account)>0&&!supply.Place();
            player.account.nextDuffel=Time.time;
            bool ready=supply.Place()&&ValleyResupply.CooldownSeconds(player.account)==180;
            supply.ClearField();
            ok&=expired&&locked&&ready;
            var wallet=ally.wallet;ally.carriesBag=true;
            bool npcBag=supply.Place(ally);
            Debug.Log($"SUPPLY enemyBlocked={enemy} allyPaid={paid} expired={expired} npcPlaced={npcBag}");
            ok&=npcBag;
            supply.ClearField();
            bool npcLocked=ValleyResupply.CooldownSeconds(wallet)==180&&!supply.Place(ally);
            wallet.nextDuffel=Time.time;
            bool npcReady=supply.Place(ally);
            Debug.Log($"SUPPLY locked={locked} ready={ready} npcLocked={npcLocked} npcReady={npcReady}");
            ok&=npcLocked&&npcReady;
            supply.ClearField();
            player.gadgets[3]=ValleyResupply.AidSlot;
            player.Step(.02f,new ValleyPlayer.Controls{slot=ValleyResupply.AidSlot});
            player.Step(.02f,new ValleyPlayer.Controls{trigger=true});
            var kit=supply.Find(p,3,true);
            if(kit==null){Debug.LogError("SUPPLY no aid kit");Application.Quit(1);yield break;}
            bool unique=!supply.Place(null,true)&&supply.Find(p)==null;
            yield return null;
            view.position=kit.point-player.transform.forward*1.32f+player.transform.right*.65f+Vector3.up*.73f;
            view.LookAt(kit.point+Vector3.up*.22f);
            yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"FirstAid",null);
            view.SetPositionAndRotation(pos,rot);
            before=player.CombatScore;
            player.FireDamage(35);
            player.RecoverHealth(1);
            bool self=player.Health==90&&before==player.CombatScore;
            player.RecoverHealth(1);
            self&=player.Health==100;
            float interval=0;
            bool range=supply.Treat(kit.point+Vector3.right*3.1f,50,1,ref interval)==0&&
                       supply.Treat(p,0,1,ref interval)==0&&supply.Treat(p,100,1,ref interval)==0;
            ally.BlastHit(ally.Position+Vector3.up*.85f,3,50,0);
            int injured=ally.Health;
            kit.rabbit=!ally.Rabbit;
            ally.RecoverHealth(1);
            bool hostile=ally.Health==injured+25&&before==player.CombatScore;
            kit.rabbit=ally.Rabbit;
            ally.RecoverHealth(1);
            bool reward=ally.Health==100&&player.CombatScore>before&&player.account.healingAwards==1;
            kit.until=Time.time-.1f;
            bool gone=supply.Treat(p,50,1,ref interval)==0&&!supply.Place(null,true);
            ally.carriesAid=true;
            bool npcAid=supply.Place(ally,true)&&!supply.Place(ally,true);
            Debug.Log($"SUPPLY aid unique={unique} self={self} range={range} enemy={hostile} ally={reward} expired={gone} npc={npcAid} injured={injured}");
            ok&=unique&&self&&range&&hostile&&reward&&gone&&npcAid;
            supply.ClearField();Destroy(ally.gameObject);
            player.Warp(p,player.transform.eulerAngles.y,65);
            player.Step(.02f,new ValleyPlayer.Controls{slot=1});
            for(int i=0;i<45;i++)player.Step(.02f,default);
            var gear=player.Equipment;
            bool drawn=gear.OwnsSelection&&gear.Visible;
            player.Step(.02f,new ValleyPlayer.Controls{toss=true});
            for(int i=0;i<35;i++)player.Step(.02f,default);
            bool retained=gear.OwnsSelection&&gear.Visible;
            player.Step(.02f,new ValleyPlayer.Controls{hand=true});
            for(int i=0;i<35;i++)player.Step(.02f,default);
            bool stowed=gear.OwnsSelection&&!gear.Visible;
            player.Step(.02f,new ValleyPlayer.Controls{hand=true});
            for(int i=0;i<35;i++)player.Step(.02f,default);
            bool redrawn=gear.OwnsSelection&&gear.Visible;
            Debug.Log($"SUPPLY drawn={drawn} T={retained} H={stowed} redraw={redrawn}");
            ok&=drawn&&retained&&stowed&&redrawn;
            before=player.CombatScore;
            var bike=player.IssueCycle(hq,p+Vector3.right*4,Vector3.forward,false);
            bool bought=bike&&player.CombatScore==before-ValleyPlayer.BicyclePrice;
            bool collision=!player.IssueCycle(hq,p+Vector3.right*4,Vector3.forward,false)&&player.CombatScore==before-ValleyPlayer.BicyclePrice;
            supply.ClearField();
            var carrierKit=new HouseKit();carrierKit.Preset(1);
            var carrier=ValleyHouseArmor.Spawn(player,p,Vector3.forward,carrierKit,null,true);
            bool cargo=false;
            for(int turn=0;turn<8&&!cargo;turn++){
                carrier.transform.rotation=Quaternion.Euler(0,turn*45,0);
                cargo=supply.Place(null,true,carrier);
            }
            cargo&=supply.Seconds(player.account,true)>=179&&!carrier.CargoReady(true)&&!supply.Place(null,true,carrier);
            yield return new WaitForSeconds(1.6f);
            cargo&=!carrier.CargoReady(true)&&carrier.CargoReady(false);
            Debug.Log($"SUPPLY carrier={cargo}");
            ok&=cargo;
            Destroy(carrier.gameObject);
            bool afloat=false;
            foreach(var bank in player.world.Map.river){
                var pool=new Vector3((bank.left+bank.right)*.5f,0,-bank.z);
                float water=player.world.Map.WaterLevel(pool);
                pool.y=water-.16f;
                if(!player.world.Map.Walkable(pool)||!player.world.Map.RiverAbove(pool+Vector3.up*.08f))continue;
                if(!Physics.Raycast(pool+Vector3.up*.3f,Vector3.down,out var bed,9)||bed.point.y>water-1.7f)continue;
                carrierKit.Preset(5,true);
                var rover=ValleyHouseArmor.Spawn(player,pool,Vector3.forward,carrierKit,null,true);
                rover.Board=1;
                for(int j=0;j<12;j++)rover.Drive(.04f,1,0,false,false,false,false,false);
                afloat=!rover.CheckFlood()&&Mathf.Abs(rover.transform.position.y-pool.y)<.1f&&rover.transform.position.z>pool.z+.1f;
                Destroy(rover.gameObject);
                if(afloat)break;
            }
            Debug.Log($"SUPPLY amphibious={afloat}");
            ok&=afloat;
            if(player.field?.steps!=null){
                var stairKit=new HouseKit();stairKit.Preset(1,true);
                var crawler=ValleyHouseArmor.Spawn(player,player.field.Tread(0),Vector3.forward,stairKit,null,true);
                crawler.Board=1;
                for(int k=0;k+17<player.field.steps.Length/3;k+=18){
                    var foot=player.field.Tread(k);
                    var run=Vector3.ProjectOnPlane(player.field.Tread(k+17)-foot,Vector3.up).normalized;
                    crawler.transform.SetPositionAndRotation(foot+Vector3.up*.08f,Quaternion.LookRotation(run));
                    crawler.Speed=0;
                    for(int j=0;j<75;j++){
                        crawler.Drive(.04f,.48f,0,false,false,false,false,false);
                        if(Vector3.Dot(crawler.transform.position-foot,run)>5.55f)break;
                    }
                    var rise=crawler.transform.position-foot;
                    ok&=rise.y>2.5f&&Vector3.Dot(rise,run)>5.2f;
                    Debug.Log($"STAIR {k} run={Vector3.Dot(rise,run)} rise={rise.y}");
                }
                // Exercise steering from an oblique approach, without a fixed throttle.
                var entry=player.field.Tread(0);
                var exitPoint=player.field.Tread(17);
                var along=Vector3.ProjectOnPlane(exitPoint-entry,Vector3.up).normalized;
                crawler.transform.SetPositionAndRotation(entry-along*1.72f-Vector3.Cross(Vector3.up,along)*.25f-Vector3.up*.15f,Quaternion.LookRotation(along)*Quaternion.Euler(0,23,0));
                crawler.Speed=0;
                for(int j=0;j<340;j++){
                    float gas=.7f,wheel=0;bool boost=false;
                    crawler.Navigate(exitPoint+along*.71f,ref gas,ref wheel,ref boost);
                    crawler.Drive(.04f,gas,wheel,boost,false,false,false,false);
                    if(Vector3.Dot(crawler.transform.position-entry,along)>5.12f)break;
                }
                var progress=crawler.transform.position-entry;
                Debug.Log($"AUTOCLIMB run={Vector3.Dot(progress,along)} rise={progress.y}");
                ok&=progress.y>2.35f&&Vector3.Dot(progress,along)>5.1f;
                Destroy(crawler.gameObject);
            }
            Debug.Log($"BUY charged={bought} failedFree={collision} pass={ok&&bought&&collision}");
            Application.Quit(ok&&bought&&collision?0:1);
        }

        bool FixedSize(string state){
            float value=player.GetComponent<ValleyNajin>().ActorScale;
            Debug.Log($"SCALE {state} {value} height={player.GetComponent<CharacterController>().height}");
            return Mathf.Abs(value-ValleyNajin.ChildScale)<.0001f;
        }
        IEnumerator ReviewHouse(string folder){
            player.rideTest=true;
            var car=player.Car;
            if(!car){Debug.LogError("HOUSE no HQ vehicle");Application.Quit(1);yield break;}
            yield return new WaitForSeconds(.71f);
            SaveIndexFrame(folder,"Board",null);
            yield return new WaitForSeconds(1.2f);
            var avatar=player.GetComponent<ValleyYunmi>();avatar.ThirdPerson=false;
            car.Toggle();player.rideControls=new ValleyPlayer.Controls{move=new Vector2(.52f,0)};
            yield return new WaitForSeconds(.45f);yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Inside",null);
            int bags=0;
            foreach(var f in FindObjectsByType<ValleyFixture>())if(f.kind=="supply"&&f.enabled)bags++;
            Debug.Log($"SUPPLY active={bags} caches={player.Resupply.caches.Count}");
            bool ok=car.Ready&&bags==0&&player.Resupply.caches.Count==0;
            avatar.ThirdPerson=true;
            player.rideControls=default;
            yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"ChaseHouse",null);
            car.ReviewDrive=true;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--boarding-review")>=0){
                player.GetComponent<ValleyWeather>().SetSky(ValleyWeather.Sky.Fair);
                var at=car.transform.position;var direction=car.transform.forward;
                bool waterOnly=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--foam-review")>=0;
                for(int model=0;model<(waterOnly?1:14);model++){
                    var kit=new HouseKit();
                    if(model<10)kit.Preset(5-model/2,model%2==0);else kit.ScoutSet(HouseKit.Scouts[model-10]);
                    string id=model<10?"H"+kit.hull+(kit.tracks?"T":"W"):"S"+kit.scout;
                    car.Release();car.gameObject.SetActive(false);Destroy(car.gameObject);
                    car=ValleyHouseArmor.Spawn(player,at,direction,kit);car.ReviewDrive=true;
                    var s=car.localSeat;
                    car.Outside=car.Entry;
                    if(s!=null)s.outside=car.Threshold(s);
                    player.transform.position=s==null?car.Entry:s.outside;
                    car.ReviewBoard=true;
                    if(model==0){
                        car.slot=1;ok&=car.Capacity==108;
                        foreach(var fx in new[]{"RocketPass","BulletPass","JetRoar","ArmorPing"}){
                            var clip=Resources.Load<AudioClip>("ValleyEffects/"+fx);
                            ok&=clip&&clip.length>.1f;
                            Debug.Log($"CUE {fx} seconds={(clip?clip.length:0)}");
                        }
                        var point=car.transform.TransformPoint(-1,1,0);
                        car.HullHit(10,false,null,false,point,Vector3.left,Vector3.right,true);
                        float direct=100-car.Hull;
                        car.HullHit(10,false,null,false,point,Vector3.left,new Vector3(.18f,0,1),true);
                        float glance=100-car.Hull-direct;
                        Debug.Log($"ARMOUR direct={direct} glance={glance} capacity={car.Capacity}");
                        ok&=glance>0&&glance<direct*.25f;
                        car.Hull=100;car.slot=0;
                        int hits=0;
                        while(car.Hull>25&&hits<6){car.HullHit(55,false,null);hits++;}
                        Debug.Log($"ARMOUR disabled after {hits} hits hull={car.Hull}");
                        ok&=hits==4;car.Hull=100;
                    }
                    for(int pass=0;pass<2;pass++){
                        if(pass==1){if(s==null)car.Leaving=true;else s.exit=true;}
                        for(int n=1;n<=40;n++){
                            if(s==null)car.Drive(1/(40*.61f),0,0,false,false,false,false,false);
                            else car.MoveSeat(s,1/(40*.613f));
                            yield return null;
                            if(n==9||n==18||n==26||n==36){
                                yield return new WaitForEndOfFrame();
                                SaveIndexFrame(folder,id+(pass==0?"In":"Out")+n,null);
                                if(model<2&&pass==0&&n==18){
                                    car.ReviewLiner=true;yield return null;yield return new WaitForEndOfFrame();
                                    SaveIndexFrame(folder,id+"Door",null);car.ReviewLiner=false;
                                }
                            }
                        }
                        if(player.Car){
                            if(s==null)car.Drive(.005f,0,0,false,false,false,false,false);
                            else car.MoveSeat(s,.005f);
                        }
                        bool settled=pass==0?(s==null?car.Ready:s.Settled):!player.Car;
                        Debug.Log($"BOARD {id} pass={pass} complete={settled}");ok&=settled;
                    }
                }
                car.gameObject.SetActive(false);
                avatar.ThirdPerson=false;
                yield return null;
                var ear=player.GetComponent<ValleyNajin>().Joints[2].position;
                bool bullet=player.NearPass(ear+Vector3.up*.44f-Vector3.right,Vector3.right*2,1,false);
                bool stopped=player.NearPass(ear+Vector3.up*.44f-Vector3.right,Vector3.right*2,.25f,false);
                bool fly=player.NearPass(ear+Vector3.up*.66f-Vector3.right,Vector3.right*2,1,true);
                Debug.Log($"PASS bullet={bullet} stopped={stopped} rocket={fly}");ok&=bullet&&!stopped&&fly;
                if(Physics.Raycast(player.transform.position+Vector3.up*.55f,Vector3.down,out var floorHit,2)){
                    var materials=new[]{"rock","soil","sand","metal"};
                    for(int m=0;m<4;m++){
                        var centre=floorHit.point+Vector3.forward*2.1f;
                        var cameraPos=centre+new Vector3(0,.69f,-1.75f);
                        Time.captureDeltaTime=.023f;
                        for(int frame=0;frame<7;frame++){
                            yield return null;
                            player.view.transform.SetPositionAndRotation(cameraPos,Quaternion.LookRotation(centre+Vector3.up*.24f-cameraPos));
                            if(frame==2)player.Facilities.Contact(centre,Vector3.up,new Vector3(.56f,-.7f,.24f),materials[m],1.22f);
                            yield return new WaitForEndOfFrame();
                        }
                        SaveIndexFrame(folder,"Impact"+materials[m],null);
                        Time.captureDeltaTime=0;
                        yield return new WaitForSeconds(1);
                    }
                }
                var map=player.world.Map;
                float depth=0;
                Vector3 pool=default;
                foreach(var row in map.river){
                    var q=new Vector3((row.left+row.right)*.5f,0,-row.z);q.y=map.WaterLevel(q);
                    if(!map.RiverAbove(q-Vector3.up*.16f)||!Physics.Raycast(q+Vector3.up*.1f,Vector3.down,out var bed,9,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    if(q.y-bed.point.y>depth){depth=q.y-bed.point.y;pool=q;}
                }
                var focus=pool-Vector3.up*Mathf.Min(1.49f,depth*.5f);
                var camera=player.view.transform;
                Debug.Log($"WATER station={pool} depth={depth}");
                player.Warp(pool+Vector3.right*10,0);
                for(int mode=0;mode<4;mode++){
                    Time.captureDeltaTime=mode==2?.064f:mode==1?.045f:.024f;
                    var eye=mode==2?pool+new Vector3(0,2,-9):focus-Vector3.forward*(mode==1?4.18f:3.5f);
                    for(int frame=0;frame<6;frame++){
                        yield return null;
                        camera.SetPositionAndRotation(eye,Quaternion.LookRotation((mode==2?pool+Vector3.up*2:focus)-eye));
                        if(frame==0&&mode==3){
                            player.Equipment.SpawnMarble(0,pool+new Vector3(-1.68f,.34f,0),new Vector3(64,-41,0),.003f,1,false);
                        }
                        if(frame==1&&mode<3){
                            if(mode==0){
                                for(int j=0;j<2;j++){
                                    var o=focus+Vector3.up*(.44f-j*.89f);
                                    player.Water.Wake(o-Vector3.right*2.7f,o+Vector3.right*2.7f,j==1);
                                }
                            }else player.Facilities.FlagCaseBlast(focus,5.6f,55,9);
                        }
                        yield return new WaitForEndOfFrame();
                    }
                    SaveIndexFrame(folder,new[]{"Wake","Shock","Fountain","MarbleEntry"}[mode],null);
                    Time.captureDeltaTime=0;
                    yield return new WaitForSeconds(1.6f);
                }
                Debug.Log($"BOARD complete={ok}");Application.Quit(ok?0:1);yield break;
            }
            for(int i=1;i<=5;i++){
                var p=car.transform.position;var dir=car.transform.forward;
                var kit=new HouseKit();kit.Preset(i,i%2==0);kit.main=i%3;
                player.LeaveHouse(car);car.gameObject.SetActive(false);Destroy(car.gameObject);
                car=ValleyHouseArmor.Spawn(player,p,dir,kit);car.ReviewDrive=true;car.Board=1;car.Toggle();
                car.Drive(.35f,0,0,false,false,false,false,false);
                car.ReviewAngle=true;ok&=car.HasHorn;car.Horn();
                yield return null;
                yield return new WaitForEndOfFrame();
                car.ReviewAngle=false;
                SaveIndexFrame(folder,"House"+i,null);
                if(i==5){
                    car.Board=.48f;car.Drive(.02f,0,0,false,false,false,false,false);
                    car.ReviewLiner=true;
                    yield return null;yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"AmphibiousDoor",null);
                    car.ReviewLiner=false;
                    for(int step=0;step<50&&car.Board<1;step++)car.Drive(.023f,0,0,false,false,false,false,false);
                    ok&=car.Board==1;
                }
                if(i==1){
                    int Loaded(){
                        int visible=0;
                        foreach(Transform t in car.Active)if(t.name.StartsWith("Round ",System.StringComparison.Ordinal)&&t.gameObject.activeSelf&&t.GetComponentInChildren<MeshRenderer>())visible++;
                        return visible;
                    }
                    bool rack=car.Capacity==8&&Loaded()==8;
                    for(int n=1;n<=8;n++){
                        if(n==1){Time.captureDeltaTime=.014f;car.ReviewStream=true;yield return null;}
                        car.Weapons(true,false);
                        if(n==1){
                            for(int k=0;k<3;k++)yield return null;
                            yield return new WaitForEndOfFrame();
                            SaveIndexFrame(folder,"LaunchFlash",null);car.ReviewStream=false;Time.captureDeltaTime=0;
                        }
                        rack&=Loaded()==8-n&&car.used[0]==n&&(car.reload[0]>Time.time)==(n==8);
                        yield return new WaitForSeconds(.34f);
                    }
                    car.Weapons(true,false);
                    rack&=car.used[0]==8;
                    yield return new WaitForSeconds(6);
                    car.Weapons(false,false);
                    rack&=Loaded()==8&&car.used[0]==0&&car.reload[0]==0;
                    Debug.Log($"RACK 8 reload={rack}");
                    ok&=rack;
                }
                if(i==3)Time.captureDeltaTime=.045f;
                if(i==2||i==3){car.Weapons(true,true);ok&=car.used[0]>0;}
                if(i==2){
                    car.ReviewStream=true;
                    for(int frame=0;frame<5;frame++){car.Weapons(true,true);yield return new WaitForSeconds(.083f);}
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"JetFire",null);car.ReviewStream=false;
                }
                if(i==3){
                    var before=car.transform.position;
                    var axis=car.transform.forward;
                    bool kicked=car.Speed<0;
                    car.ReviewAngle=true;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"HunterFlash",null);
                    Time.captureDeltaTime=0;
                    car.ReviewAngle=false;
                    for(int tick=0;tick<18;tick++)car.Drive(.02f,0,0,false,false,false,false,false);
                    float travel=Vector3.Dot(before-car.transform.position,axis);
                    car.HullHit(ValleyHouseArmor.HeatDamage,false,null);
                    float heat=100-car.Hull;
                    car.HullHit(ValleyHouseArmor.SalvoDamage,false,null);
                    float salvo=100-heat-car.Hull;
                    car.HullHit(ValleyHouseArmor.PiercingDamage,false,null,true);
                    float ap=100-heat-salvo-car.Hull;
                    Debug.Log($"HUNTER impulse={kicked} travel={travel:F3} heat={heat:F2} salvo={salvo:F2} ap={ap:F2}");
                    ok&=kicked&&heat>0&&heat<salvo&&salvo<ap;
                    var dummy=player.Facilities.CreateAnimationDemo();
                    var mark=car.transform.position+car.transform.right*4;
                    dummy.BeginPatrol(mark,true,player.transform,1);
                    dummy.enabled=false;
                    dummy.BilliardHit(mark+Vector3.up,axis);
                    Debug.Log($"HUNTER direct hp={dummy.Health}");
                    ok&=dummy.Health==0;
                    Destroy(dummy.gameObject);
                }
            }
            car.ReviewDrive=false;
            var start=car.transform.position;
            player.rideControls=new ValleyPlayer.Controls{move=Vector2.up,run=true};
            yield return new WaitForSeconds(1.4f);
            float dist=Vector3.Distance(start,car.transform.position);
            player.rideControls=default;
            car.ReviewAngle=true;Time.captureDeltaTime=.014f;
            yield return null;
            car.Damage(40,false,car.transform.TransformPoint(-1.18f,.91f,.51f),-car.transform.right,car.transform.forward,true);car.Drive(.02f,0,0,false,true,false,false,false);
            yield return null;yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Friction",null);Time.captureDeltaTime=0;car.ReviewAngle=false;
            Debug.Log($"DENT depth={car.DentDepth} shed={car.ShedCount} friction={car.FrictionCount}");
            ok&=!car.Repairing&&car.Hull==60&&car.DentDepth>0&&car.ShedCount>0&&car.FrictionCount>0;
            yield return new WaitForSeconds(2);
            car.ReviewDrive=true;
            for(int i=0;i<50;i++)car.Drive(.04f,0,0,false,true,false,false,false);
            ok&=car.Hull>60;
            car.slot=1;car.Weapons(false,true);ok&=car.used[1]==1;
            car.slot=2;car.Weapons(true,false);ok&=car.reload[2]>Time.time;
            yield return new WaitForSeconds(.55f);yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Powder",null);
            car.ReviewDrive=false;
            player.rideControls=new ValleyPlayer.Controls{interact=true};yield return null;yield return null;player.rideControls=default;
            yield return new WaitForSeconds(2);
            Debug.Log($"HOUSE pass={ok} distance={dist} exit={!player.Car} HP={car.Hull}");
            bool exited=!player.Car;ok&=FixedSize("outside");
            player.rideControls=new ValleyPlayer.Controls{interact=true};
            yield return null;yield return null;player.rideControls=default;
            yield return new WaitForSeconds(2);
            bool mounted=player.Car==car&&car.Ready;
            Debug.Log($"HOUSE remount={mounted}");
            ok&=mounted&&FixedSize("house");
            car.Damage(120);
            Debug.Log($"WRECK house health={player.Health}");
            ok&=player.Health==0&&!player.Car;
            yield return new WaitForSeconds(.4f);
            var scout=player.Facilities.CreateAnimationDemo();
            var pilotAt=start;
            scout.BeginPatrol(pilotAt,true,player.transform,1);
            scout.enabled=false;scout.ArmForMatch();scout.Dispatch(pilotAt,1);
            var testCar=ValleyHouseArmor.Spawn(player,pilotAt,Vector3.forward,HouseKit.Patrol(),scout);
            for(int i=0;i<45;i++)scout.AdvancePatrol(.04f);
            yield return new WaitForSeconds(5);testCar.Damage(79);scout.AdvancePatrol(.04f);
            bool smoke=testCar.reload[2]>Time.time;
            Debug.Log($"HOUSE pilot ready={testCar.Board} smoke={smoke} speed={testCar.Speed}");
            bool escape=testCar.Escaping;
            if(escape){
                for(int frame=0;frame<80&&scout.armor;frame++)scout.AdvancePatrol(.04f);
                ok&=!scout.armor&&!scout.Fallen&&scout.Health>0;
                Debug.Log($"HOUSE infantry={!scout.armor} health={scout.Health}");
            }
            Application.Quit(ok&&dist>1&&exited&&smoke?0:1);
        }
        IEnumerator ReviewRide(string folder){
            var loop=UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(TraceRide(loop));
            var map=player.StrategicView;
            var route=new[]{"E","B","A","C","D","B","C","D","E","C","B","A","C"};
            player.rideTest=true;
            Application.runInBackground=true;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
            double heartbeat=0,lastBike=Time.realtimeSinceStartupAsDouble;
            float blastAt=10;
            int blasts=0;
            int frames=0,slow=0,stops=0,resets=0,leg=-1,enemyShots=0;
            var counts=new System.Collections.Generic.Dictionary<ValleyCharacterDemo,int>();
            float elapsed=0,travel=0,stuck=0,nextLog=0,shot=0,legTime=0,remount=0;
            double prior=Time.realtimeSinceStartupAsDouble,peak=0;
            Vector3 target=player.transform.position;
            while(elapsed<615){
                yield return null;
                double now=Time.realtimeSinceStartupAsDouble,gap=now-prior;
                prior=now;frames++;peak=System.Math.Max(peak,gap);
                if(gap>.1)slow++;
                if(gap>.5){stops++;Debug.Log($"RIDE stall={gap:F3} at={player.transform.position} frame={Time.frameCount}");}
                if(now>=heartbeat){
                    Debug.Log($"RIDE tick time={elapsed:F1} paused={player.Paused} bike={player.Bicycle!=null} down={player.BicycleFall!=null} frame={Time.frameCount} hp={player.Health} blasts={blasts}");
                    heartbeat=now+20;
                }
                if(player.Bicycle)lastBike=now;
                if(now-lastBike>10){
                    if(player.BicycleFall){Destroy(player.BicycleFall.gameObject);player.ClearReviewFall();}
                    player.RespawnAt(target,0,0);
                    lastBike=now;
                }
                player.ReviewEndurance();
                foreach(var npc in player.rivals)if(npc){
                    counts.TryGetValue(npc,out int previous);
                    enemyShots+=Mathf.Max(0,npc.Throws-previous);counts[npc]=npc.Throws;
                }
                var bike=player.Bicycle;
                float dt=Mathf.Min(.05f,Time.deltaTime);
                if(bike){
                    elapsed+=dt;legTime+=dt;
                    travel+=Mathf.Clamp(bike.Speed,0,14)*dt;
                    stuck=bike.Speed<.5f?stuck+dt:0;
                }
                if(elapsed>=nextLog){
                    Debug.Log($"RIDE seconds={elapsed:F0} metres={travel:F0} pos={player.transform.position} own={player.Equipment.Shots} enemy={enemyShots} peak={peak:F3} resets={resets} frames={frames}");
                    nextLog+=30;
                }
                if(leg<0||legTime>48){leg++;legTime=0;target=map.MarkerFor(route[leg]);Debug.Log($"RIDE target={route[leg]} {target}");}
                if((!bike||stuck>2||legTime==0&&leg>0)&&Time.time>remount&&!player.BicycleFall){
                    // Relaunch on open ground near each objective, preserving the live battle.
                    for(int j=0;j<45;j++){
                        var dir=Quaternion.Euler(0,j*137+resets*31,0)*Vector3.forward;
                        var p=target+dir*(24+j%7*6);
                        if(!Physics.Raycast(p+Vector3.up*45,Vector3.down,out var h,90,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                            h.normal.y<.91f||player.world.Map.RiverAbove(h.point)||!h.collider.GetComponent<ValleySurface>()||
                            Physics.CheckCapsule(h.point+Vector3.up*.54f,h.point+Vector3.up*1.7f,.49f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                        if(!player.RestartRide(h.point+Vector3.up*.08f,-dir))continue;
                        resets++;stuck=0;remount=Time.time+1;break;
                    }
                    continue;
                }
                if(!bike)continue;
                Vector3 aim=target;float best=95;
                foreach(var n in player.rivals)if(n&&!n.Fallen){
                    var offset=n.Position-bike.transform.position;
                    if(offset.magnitude<best&&Vector3.Dot(bike.Forward,offset.normalized)>.25f){best=offset.magnitude;aim=n.Position;}
                }
                var to=aim-bike.transform.position;to.y=0;
                float steer=Vector3.SignedAngle(bike.Forward,to,Vector3.up);
                if(to.magnitude<12)steer=45;
                if(Physics.SphereCast(bike.transform.position+bike.Forward*.95f+Vector3.up*.77f,.32f,bike.Forward,out var obstacle,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    steer=Vector3.Dot(obstacle.normal,bike.transform.right)>0?45:-45;
                bool fire=Time.time>=shot&&bike.Ready&&player.CycleWeapon;
                if(fire)shot=Time.time+.46f;
                if(player.Equipment.Reserve==0)player.Equipment.Replenish();
                if(elapsed>=blastAt){
                    blastAt=elapsed+18;
                    double stamp=Time.realtimeSinceStartupAsDouble;
                    player.Facilities.FlagCaseBlast(bike.transform.position+bike.Forward*14,5,60,9);
                    Debug.Log($"RIDE blast={++blasts} cost={(Time.realtimeSinceStartupAsDouble-stamp)*1000:F1} frame={Time.frameCount}");
                }
                player.rideControls=new ValleyPlayer.Controls{move=new Vector2(Mathf.Clamp(steer/33,-1,1),bike.Speed<6?1:0),
                    run=Mathf.Abs(steer)<20,slot=bike.Ready&&!player.CycleWeapon?2:0,
                    trigger=fire,triggerHeld=fire,reload=player.Equipment.Ammo==0,sirenHeld=elapsed%12<1};
            }
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
            bool pass=travel>1000&&enemyShots>0&&player.Equipment.Shots>0&&stops==0;
            Debug.Log($"RIDE result pass={pass} seconds={elapsed} metres={travel} frames={frames} peak={peak:F3} over100={slow} stops={stops} own={player.Equipment.Shots} enemy={enemyShots}");
            File.WriteAllText(Path.Combine(folder,"index.txt"),pass?"PASS":"FAIL");
            Application.Quit(pass?0:1);
        }

        static bool DrillReview=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--m30")>=0;
        static bool PumpReview=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--m1897")>=0;
        static bool LeverReview=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--m1887")>=0;
        static bool SpasReview=>DrillReview||PumpReview||LeverReview||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--spas")>=0;
        static bool UziReview=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--uzi")>=0;
        static bool MacReview=>UziReview||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--mac10")>=0;
        static bool M9Review=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--m9")>=0;
        static bool RevolverReview=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--revolver")>=0;
        static bool GlockReview=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--glock")>=0;
        IEnumerator ReviewEagleRide(string folder)
        {
            player.enabled=false;
            int id=DrillReview?15:PumpReview?14:LeverReview?13:SpasReview?12:UziReview?11:MacReview?10:M9Review?9:RevolverReview?8:GlockReview?7:6;
            player.gadgets[1]=id;
            var gear=player.Equipment;
            var avatar=player.GetComponent<ValleyYunmi>();
            var body=player.GetComponent<ValleyNajin>();
            avatar.ThirdPerson=true;
            bool ok=player.Bicycle!=null;
            int checks=0;
            for(int i=0;i<(PumpReview?200:100)&&player.Bicycle;i++){
                if((GlockReview||MacReview)&&i==24){
                    var keys=new ValleyPlayer.Controls{interact=true,reload=true,interactHeld=true,reloadHeld=true};
                    player.ResolveGlockKeys(ref keys,.02f);
                    ok&=!gear.eagle.Automatic&&!keys.interact&&!keys.reload;
                    keys=default;player.ResolveGlockKeys(ref keys,.02f);
                }
                if(DrillReview&&i==76)gear.eagle.SwitchMode();
                bool shoot=PumpReview?i is 30 or 110 or 190:i is 30 or 60 or 90;
                int before=gear.Shots;
                player.ReviewEndurance();
                player.Step(.02f,new ValleyPlayer.Controls{
                    slot=i<5?id:0,trigger=shoot,move=Vector2.up,
                    look=new Vector2(i>=33&&i<43?-1.5f:i>=63&&i<83?1.5f:0,0)});
                yield return new WaitForEndOfFrame();
                if(!shoot)continue;
                var shot=gear.eagle.LastShot;
                var range=Vector3.Distance(shot.origin,gear.eagle.SightPoint);
                var screen=view.WorldToViewportPoint(shot.GetPoint(range));
                var offset=body.ThirdPersonReticleOffset;
                float error=Vector2.Distance((Vector2)screen,Vector2.one*.5f+offset);
                ok&=gear.Selected==id&&gear.Shots==before+1&&body.ThirdPersonView&&screen.z>0&&error<.002f
                    &&Vector3.Dot(shot.direction,gear.eagle.root.forward)>.85f;
                Debug.Log($"EAGLE ride frame={i} offset={offset} range={range:F2} error={error:F5} pass={ok}");
                SaveIndexFrame(folder,"Ride"+i,null);
                checks++;
            }
            ok&=checks==3;
            File.WriteAllText(Path.Combine(folder,"index.txt"),ok?"PASS":"FAIL");
            Application.Quit(ok?0:1);
        }

        IEnumerator ReviewFieldArms(string folder){
            player.valleyPopulation=0;player.enabled=false;
            player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            var gear=player.Equipment;
            bool pass=true;
            for(int id=6;id<=29;id++){
                if(id==16||id==17)continue;
                FieldUniform.Wear((FieldRole)(id%3),player);
                player.gadgets[1]=id;
                gear.Select(id);
                var gun=gear.eagle;gun.Reset();
                int before=gun.shots,stock=gun.reserve;
                float center=0,mainGap=0,loadGap=0;
                var avatar=player.GetComponent<ValleyNajin>();
                float reach=0;
                bool fired=false;
                for(int i=0;i<213;i++){
                    player.ReviewEndurance();
                    player.Step(.03f,new ValleyPlayer.Controls{slot=i==0?id:0,aim=i==15||i==32,trigger=i==30,reload=i==90});
                    if(i>15){
                        var hands=player.hands;
                        mainGap=Mathf.Max(mainGap,Vector3.Distance(hands.WeaponRight.PalmContact,gun.Contact(false,false).Point));
                        if(gun.reload>=.15f&&gun.reload<=.7f)
                            loadGap=Mathf.Max(loadGap,Vector3.Distance(hands.WeaponLeft.PalmContact,gun.Contact(true,false).Point));
                    }
                    if(i==26&&id>=18){
                        var target=view.WorldToViewportPoint(gun.root.TransformPoint(0,gun.Scoped?.135f:.125f,.18f));
                        center=Vector2.Distance((Vector2)target,Vector2.one*.5f);
                    }
                    if(i==33)fired=gun.ammo==gun.Capacity-1;
                    if(i==13||i==26||i==46||i==111||((id==6||id==21||id==25)&&i>95&&i<154&&i%6==0)||i%27==0){
                        yield return new WaitForEndOfFrame();
                        if(i>5&&avatar)reach=Mathf.Max(reach,Mathf.Max(avatar.ReviewReach(true),avatar.ReviewReach(false)));
                        if(i==13||i==26||i==46||i==111||((id==6||id==21||id==25)&&i>95&&i<154&&i%6==0))SaveIndexFrame(folder,$"Gun{id:D2}_{i:D3}",null);
                    }
                }
                bool valid=gear.Selected==id&&gun.shots==before+1&&fired&&gun.ammo==gun.Capacity&&gun.reload==0&&gun.reserve<stock&&center<.015f&&mainGap<.003f&&loadGap<.003f;
                Debug.Log($"ARMS id={id} ok={valid} fired={fired} shots={gun.shots-before} ammo={gun.ammo}/{gun.Capacity} reserve={stock}->{gun.reserve} center={center:F4} role={FieldUniform.Role} reach={reach:F3} main={mainGap:F4} load={loadGap:F4}");
                pass&=valid;
            }
            // Check the live melee contact frame against a temporary collision target.
            var footTarget=new GameObject("Review foot contact");
            footTarget.layer=player.gameObject.layer==0?1:0;
            footTarget.transform.position=player.view.transform.position-Vector3.up*.57f+player.view.transform.forward*.96f;
            footTarget.AddComponent<BoxCollider>().size=Vector3.one*.38f;
            Physics.SyncTransforms();
            var audioReview=player.sound;
            int swingsBefore=audioReview.Swings,hitsBefore=audioReview.Impacts;
            for(int j=0;j<30;j++)player.Step(.02f,new ValleyPlayer.Controls{melee=j==0});
            footTarget.SetActive(false);Destroy(footTarget);
            Debug.Log($"KICK swing={audioReview.Swings-swingsBefore} impact={audioReview.Impacts-hitsBefore}");
            pass&=audioReview.Swings==swingsBefore+1&&audioReview.Impacts==hitsBefore+1;
            int jumped=audioReview.TakeOffs,landed=audioReview.Landings;
            for(int j=0;j<62;j++)player.Step(.02f,new ValleyPlayer.Controls{jump=j==3});
            Debug.Log($"JUMP takeoff={audioReview.TakeOffs-jumped} land={audioReview.Landings-landed}");
            var actionSet=new System.Collections.Generic.HashSet<AudioClip>();
            int bad=0;
            foreach(var name in new[]{"Auto","Rifle","Scatter","Light","Pump","Rack","Seat","Draw","Latch","Eject","Open","Close","Slide","Idle","Cruise","Pass","Shift","Pedal","Skid","Wreck","Ignition","Jump","Soil","Hollow","Paved","Ring","Arc","Press","Alarm"}){
                AudioClip previous=null;
                for(int j=0;j<128;j++){
                    var sample=player.sound.ActionClip(name);
                    if(!sample||(name!="Ignition"&&name!="Alarm"&&sample==previous)||sample.length<=0)bad++;
                    actionSet.Add(sample);previous=sample;
                }
            }
            Debug.Log($"ACTIONS clips={actionSet.Count} invalidOrRepeated={bad}");
            pass&=actionSet.Count==101&&bad==0;
            pass&=ValleyAudio.LandingBank("asphalt",null)=="Paved"&&ValleyAudio.LandingBank("grass",null)=="Soil"
                &&ValleyAudio.LandingBank("indoorWood",null)=="Hollow"&&ValleyAudio.LandingBank("outdoorStone","metal")=="Ring";
            var playlist=new System.Collections.Generic.HashSet<AudioClip>();
            AudioClip previousBlast=null;
            int repeats=0;
            for(int j=0;j<2300;j++){
                var clip=player.sound.NextBlast();
                if(!clip||previousBlast==clip||clip.length<=0)repeats++;
                playlist.Add(clip);previousBlast=clip;
            }
            Debug.Log($"BLAST variants={playlist.Count} invalidOrRepeated={repeats}");
            pass&=playlist.Count>=23&&repeats==0;
            var weatherCounts=new int[4];
            for(int j=0;j<3000;j++)weatherCounts[(int)ValleyWeather.RollBattleSky()]++;
            pass&=weatherCounts[0]>0&&weatherCounts[1]>0&&weatherCounts[2]>0&&weatherCounts[3]==0;
            Debug.Log("SKY fair/fog/honey/storm "+string.Join("/",weatherCounts));
            foreach(int id in new[]{5,30,31,32}){
                player.gadgets[1]=id;
                gear.Select(id);
                float separation=10;
                for(int i=0;i<222;i++){
                    player.ReviewEndurance();
                    if(id==32&&i==34)player.Warp(player.transform.position,player.transform.eulerAngles.y,62);
                    bool trigger=id==5?i==73:id==30?i==32:id==31&&(i==24||i==62||i==100||i==138);
                    player.Step(.03f,new ValleyPlayer.Controls{slot=i==0?id:0,trigger=trigger,triggerHeld=id==30&&i>=32&&i<59,aim=id==31&&i==212,reload=id==5&&i==94});
                    if(id==32&&i==42&&Physics.Raycast(view.transform.position,view.transform.forward,out var floor,4,player.interactionMask,QueryTriggerInteraction.Ignore))gear.eagle.kit.Place(floor);
                    if(id==32&&i==81){gear.eagle.kit.seconds=173;gear.eagle.kit.Confirm();}
                    if(id==5&&gear.ReviewFlagCase.Feeding){
                        var launcher=gear.ReviewFlagCase;
                        separation=Mathf.Min(separation,Vector3.Dot(launcher.Right.Point-launcher.Left.Point,player.view.transform.right));
                    }
                    if(id==5&&(i==132||i==137||i==153||i==164||i==177)||i==27||i==48||i==66||i==100||i==141||i==172||i==215||i==149||i==157){
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,$"Prop{id}_{i}",null);
                    }
                }
                if(id==5){
                    Debug.Log($"LAUNCHER selected={gear.Selected} loaded={gear.Ammo} reserve={gear.Reserve}");
                    var jaws=gear.ReviewFlagCase;
                    Debug.Log($"JAW separation={separation} insert={jaws.InsertSounds} plug={jaws.PlugSounds} fireClicks={jaws.FireClicks} release={jaws.ReleasedSounds} grip={jaws.GrippedSounds}");
                    pass&=separation>0&&separation<2&&jaws.InsertSounds==1&&jaws.PlugSounds==1&&jaws.FireClicks==1&&jaws.ReleasedSounds==2&&jaws.GrippedSounds==2;
                    pass&=gear.Selected==5&&gear.Ammo==1&&gear.Reserve<4;
                    continue;
                }
                var kit=gear.eagle.kit;
                bool good=gear.Selected==id&&gear.Ammo==(id==30?2:0);
                if(id==31){
                    good&=!kit.Supply()&&kit.Active==3;
                    if(kit.Active==3){
                        var a=kit.Charge(0);var b=kit.Charge(1);var c=kit.Charge(2);
                        good&=a.TimeLeft<b.TimeLeft&&b.TimeLeft<c.TimeLeft&&!c.Waiting;
                    }
                }
                if(id==32)good&=kit.Active==1&&kit.Supply()&&!kit.Supply();
                Debug.Log($"PROP id={id} ok={good} stock={gear.Ammo} live={kit.Active}");
                pass&=good;
                kit.Clear();
            }
            // Exercise the actual pane colliders, away from terrain and ambient traffic.
            var preset=new HouseKit();preset.ScoutSet(4);
            var scout=ValleyHouseArmor.Spawn(player,player.transform.position+Vector3.up*60,Vector3.forward,preset,null,true);
            foreach(var c in scout.GetComponentsInChildren<BoxCollider>())c.enabled=true;
            var seat=scout.places[0];
            foreach(bool open in new[]{false,true}){
                seat.pane.localPosition=Vector3.down*(open?.628f:0);
                Physics.SyncTransforms();
                foreach(bool bank in new[]{false,true}){
                    var t=new GameObject("Review prop").transform;
                    t.position=scout.transform.TransformPoint(-1.5f,1.48f,seat.Z+.098f);
                    var shot=new GameObject("Review throw").AddComponent<ValleyThrown>();
                    shot.Init(player,null,t,bank,new System.Collections.Generic.List<ValleyThrown>());
                    shot.Release(t,scout.transform.right*16);
                    shot.Advance(.054f);
                    pass&=shot.Inside==open;
                    Debug.Log($"WINDOW bank={bank} open={open} inside={shot.Inside}");
                    Destroy(t.gameObject);Destroy(shot.gameObject);
                }
            }
            Destroy(scout.gameObject);
            var poles=UnityEngine.Object.FindObjectsByType<ValleyRoadPole>(FindObjectsSortMode.None);
            var mast=System.Array.Find(poles,p=>p.Wired&&!p.Down);
            var lamp=System.Array.Find(poles,p=>p.Lamp&&!p.Down);
            if(mast&&lamp){
                player.Facilities.BreachImpact(mast.Mast,mast.transform.position,Vector3.forward,4);
                player.Facilities.FlagCaseBlast(lamp.transform.position+Vector3.up,3,55,9);
                yield return new WaitForSeconds(2);
                float angle=Vector3.Angle(mast.transform.up,Vector3.up);
                Debug.Log($"POLE count={poles.Length} severed={mast.Severed} angle={angle} lamp={lamp.Down}");
                pass&=mast.Severed>=3&&lamp.Down&&angle>70;
            }else{Debug.Log($"POLE missing count={poles.Length}");pass=false;}
            // Cross the yaw wrap at three sample rates and verify settling without overshoot.
            foreach(int hz in new[]{30,60,120}){
                var response=new ValleyNajin.TurnResponse();
                float dt=1f/hz;
                response.Step(350,dt,true);
                Vector2 atSpeed=default,settled=default;
                for(int i=1;i<=hz;i++)atSpeed=response.Step((350+180f*i/hz)%360,dt,true);
                for(int i=1;i<=hz;i++)settled=response.Step(170,dt,true);
                bool stable=Mathf.Abs(atSpeed.x-3.96f)<.02f&&Mathf.Abs(atSpeed.y-6.48f)<.02f&&settled.magnitude<.01f;
                Debug.Log($"TURN hz={hz} response={atSpeed} settled={settled} stable={stable}");
                pass&=stable;
            }
            var bendPlane=new ValleyNajin.BendPlane();
            var bent=bendPlane.Resolve(Vector3.forward,Vector3.forward,.02f);
            pass&=Mathf.Abs(bent.sqrMagnitude-1)<.001f&&Mathf.Abs(bent.z)<.001f;
            foreach(int rate in new[]{30,60,120,144}){
                Vector3 p=default,d=default,windy=default;
                var v=new Vector3(0,3,10);var slow=v;var blown=v;
                int subdivisions=Mathf.CeilToInt(1f/(rate*ValleyFlight.MaxStep));
                int steps=rate*subdivisions;
                for(int n=0;n<steps;n++){
                    p+=ValleyFlight.Step(ref v,1f/steps,0,Vector3.zero);
                    d+=ValleyFlight.Step(ref slow,1f/steps,.02f,Vector3.zero);
                    windy+=ValleyFlight.Step(ref blown,1f/steps,.02f,Vector3.right*3);
                }
                float error=Vector3.Distance(p,new Vector3(0,3-.5f*ValleyToyCar.AirGravity,10));
                bool valid=error<.0001f&&d.z<10&&d.z>0&&windy.x>.01f;
                Debug.Log($"FLIGHT hz={rate} vacuumError={error} drag={d} wind={windy} valid={valid}");
                pass&=valid;
            }
            Debug.Log($"ARMS pass={pass}");
            Application.Quit(pass?0:1);
        }
        IEnumerator ReviewEagle(string folder)
        {
            // The review dispatches its own scout. Keep ambient patrols out of the line of fire.
            if(UziReview||SpasReview)player.valleyPopulation=0;
            player.enabled=false;
            int id=DrillReview?15:PumpReview?14:LeverReview?13:SpasReview?12:UziReview?11:MacReview?10:M9Review?9:RevolverReview?8:GlockReview?7:6;
            player.gadgets[1]=id;
            player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            var gear=player.Equipment;
            gear.Select(id);
            var eagle=gear.eagle;
            int capacity=DrillReview?3:PumpReview?6:LeverReview?5:SpasReview?8:UziReview?25:MacReview?30:M9Review?15:RevolverReview?6:GlockReview?20:7;
            bool ok=true;
            if(DrillReview){
                void Toggle(){
                    bool old=eagle.RifleMode;
                    var keys=new ValleyPlayer.Controls{interact=true,reload=true,interactHeld=true,reloadHeld=true};
                    player.ResolveGlockKeys(ref keys,.02f);
                    ok&=old!=eagle.RifleMode&&!keys.interact&&!keys.reload&&!keys.interactHeld&&!keys.reloadHeld;
                    keys=new ValleyPlayer.Controls{interactHeld=true,reloadHeld=true};
                    player.ResolveGlockKeys(ref keys,.02f);
                    ok&=old!=eagle.RifleMode;
                    keys=default;player.ResolveGlockKeys(ref keys,.02f);
                }
                for(int i=0;i<45;i++){
                    player.Step(.02f,new ValleyPlayer.Controls{slot=i==0?id:0,aim=i==23});
                    yield return new WaitForEndOfFrame();
                    if(i==20||i==40)SaveIndexFrame(folder,"Eagle"+i,null);
                }
                eagle.SupplyDrill();
                foreach(int mask in new[]{4,3,1,5,7}){
                    int reserve=gear.Reserve,hulls=eagle.HullsEjected,bb=eagle.PelletsFired;
                    int used=0,expected=0;
                    for(int bore=0;bore<3;bore++){
                        if((mask&(1<<bore))==0)continue;
                        if(eagle.RifleMode!=(bore==2))Toggle();
                        for(int i=0;i<34;i++){
                            player.Step(.025f,new ValleyPlayer.Controls{trigger=i==10});
                            yield return new WaitForEndOfFrame();
                            if(i==9){
                                var post=view.WorldToViewportPoint(eagle.root.TransformPoint(0,.09f,.742f));
                                ok&=gear.Aim>.99f&&Vector2.Distance((Vector2)post,Vector2.one*.5f)<.002f;
                            }
                            if(i==9||i==12)SaveIndexFrame(folder,(i==9?"Sight":"Gas")+bore,null);
                        }
                        used++;expected+=bore==2?1:6;
                    }
                    ok&=eagle.Live==(7^mask)&&eagle.VisibleSeats==7&&eagle.PelletsFired==bb+expected;
                    bool open=false,insert=false;
                    for(int i=0;i<120;i++){
                        player.Step(.04f,new ValleyPlayer.Controls{reload=i==0});
                        yield return new WaitForEndOfFrame();
                        if(eagle.reload>=.24f&&eagle.reload<.26f)SaveIndexFrame(folder,"Eject"+mask,null);
                        if(!open&&eagle.reload>.305f){
                            open=true;
                            ok&=eagle.VisibleSeats==(7^mask)&&eagle.BreakAngle>50&&eagle.HullsEjected==hulls+used;
                            SaveIndexFrame(folder,"Open"+mask,null);
                        }
                        if(!insert&&eagle.ShowingShell&&eagle.reload>.32f+.255f/used){
                            insert=true;SaveIndexFrame(folder,"Load"+mask,null);
                        }
                        if(i>0&&!gear.Busy)break;
                    }
                    ok&=open&&insert&&gear.Reserve==reserve-used&&eagle.Live==7&&gear.Ammo==3&&!gear.Busy;
                    Debug.Log($"SHOTGUN M30 mask={mask} pass={ok} ejected={eagle.HullsEjected-hulls} BB={eagle.PelletsFired-bb} reserve={gear.Reserve}");
                }
            }
            else if(SpasReview){
                // Allow both long pump strokes to finish before starting the reload checks.
                for(int frame=0;frame<(PumpReview?380:LeverReview?232:188);frame++){
                    int i=PumpReview&&frame>=204?frame-100:frame;
                    player.Step(.02f,new ValleyPlayer.Controls{slot=i==0?id:0,aim=frame==22||frame==58,
                        trigger=frame==43||frame==(PumpReview?124:74),triggerHeld=frame>=43&&frame<(PumpReview?200:100),reload=frame==(PumpReview?204:104)});
                    yield return new WaitForEndOfFrame();
                    if(i==40){
                        foreach(float z in PumpReview?new[]{.04f,.648f}:LeverReview?new[]{.11f,.547f}:new[]{.19f,.654f}){
                            var sight=view.WorldToViewportPoint(eagle.root.TransformPoint(0,PumpReview?.09f:LeverReview?.098f:.1f,z));
                            ok&=gear.Aim>.99f&&Vector2.Distance((Vector2)sight,Vector2.one*.5f)<.002f;
                        }
                    }
                    if(LeverReview&&i==56)ok&=eagle.LeverOpen>.95f&&eagle.HullsEjected==1;
                    if(!LeverReview&&frame==(PumpReview?96:49))ok&=eagle.SlideTravel>.05f&&eagle.HullsEjected==1;
                    if(PumpReview&&frame==96)ok&=eagle.root.Find("Pump").localPosition.z<-.07f;
                    if(PumpReview&&frame==80)ok&=eagle.HullsEjected==0;
                    if(PumpReview&&frame>=104&&frame<204)continue;
                    if(i==(PumpReview?145:120))ok&=eagle.ShowingShell&&gear.Ammo==capacity-2;
                    if(i==(PumpReview?171:LeverReview?151:135))ok&=gear.Ammo==capacity-1&&gear.Reserve==capacity*3-1;
                    if(PumpReview&&(i is 45 or 92 or 96 or 99 or 131)||i is 20 or 40 or 49 or 52 or 56 or 58 or 63 or 78 or 82 or 117 or 120 or 125 or 135 or 139 or 145 or 154 or 160 or 171)
                        SaveIndexFrame(folder,"Eagle"+i,null);
                }
                ok&=gear.Selected==id&&gear.Ammo==capacity&&gear.Reserve==capacity*3-2&&eagle.PelletsFired==12&&eagle.HullsEjected==2;
                Debug.Log($"SHOTGUN id={id} partial={ok} pellets={eagle.PelletsFired} ejected={eagle.HullsEjected} ammo={gear.Ammo} reserve={gear.Reserve}");
                eagle.ammo=1;
                for(int i=0;i<(PumpReview?578:322);i++){
                    player.Step(.02f,new ValleyPlayer.Controls{trigger=i==0,reload=i==(PumpReview?77:26)});
                    yield return new WaitForEndOfFrame();
                    if(i==50)ok&=gear.Ammo==0;
                    if(i==(PumpReview?113:77))SaveIndexFrame(folder,"Empty",null);
                }
                ok&=gear.Ammo==capacity&&gear.Reserve==capacity*2-2&&eagle.HullsEjected==3&&!gear.Busy;
                Debug.Log($"SHOTGUN id={id} empty={ok} ammo={gear.Ammo} reserve={gear.Reserve}");
            }else{
                var coil=eagle.mag.Find("Spring");
                var follower=eagle.mag.Find("Follower");
                float lastHeight=float.PositiveInfinity;
                bool feed=true;
                for(int count=0;!RevolverReview&&count<=capacity;count++){
                    eagle.Magazine(count,0);
                    int visible=0;
                    foreach(Transform part in eagle.mag)
                        if(part.name=="BB"&&part.gameObject.activeSelf)visible++;
                    float height=coil.localScale.y*.098f;
                    feed&=visible==count&&height>0&&height<lastHeight
                        &&Mathf.Abs(coil.localPosition.y+height+.0015f-follower.localPosition.y)<.00001f;
                    lastHeight=height;
                }
                if(!RevolverReview)Debug.Log($"EAGLE feed 0-{capacity} pass={feed}");
                for(int i=0;i<(RevolverReview?212:170);i++){
                    player.Step(.02f,new ValleyPlayer.Controls{slot=i==0?id:0,aim=i==22||i==52,trigger=i==43||i==61,reload=i==67});
                    yield return new WaitForEndOfFrame();
                    if(i==40){
                        var front=view.WorldToViewportPoint(eagle.root.TransformPoint(0,UziReview?.097f:MacReview?.099f:M9Review?.080f:GlockReview?.077f:.089f,UziReview?.155f:MacReview?.122f:M9Review?.136f:RevolverReview?.197f:GlockReview?.124f:.170f));
                        var rear=view.WorldToViewportPoint(eagle.root.TransformPoint(0,UziReview?.097f:MacReview?.099f:M9Review?.080f:GlockReview?.077f:.089f,UziReview?-.1f:MacReview?-.086f:M9Review?-.0445f:RevolverReview?.004f:GlockReview?-.046f:-.0512f));
                        feed&=gear.Aim>.99f&&Vector2.Distance((Vector2)front,Vector2.one*.5f)<.002f
                            &&Vector2.Distance((Vector2)rear,(Vector2)front)<.002f;
                        Debug.Log($"EAGLE ADS {gear.Aim} front={front} rear={rear}");
                    }
                    if(MacReview&&i==44)feed&=eagle.SlideTravel>.01f;
                    if(UziReview)feed&=eagle.root.Find("Top handle").localPosition.sqrMagnitude<1e-6f;
                    if(M9Review&&i==45)feed&=eagle.SlideTravel>.01f;
                    if(i==62)feed&=gear.Aim<.01f;
                    if(i==109)feed&=gear.Ammo==capacity-2&&(RevolverReview?eagle.VisibleCases==6&&eagle.VisibleBalls==4:eagle.mag.gameObject.activeSelf);
                    if(RevolverReview&&i==152)feed&=eagle.IncomingCases==6;
                    if(i>=74&&i<=152)feed&=eagle.SlideTravel<.001f;
                    if(i is 20 or 40 or 45 or 91 or 97 or 106 or 109 or 116 or 121 or 132 or 145 or 169||RevolverReview&&(i is 112 or 113 or 114 or 115 or 119 or 135 or 149 or 160))
                        SaveIndexFrame(folder,"Eagle"+i,null);
                }
                ok=feed&&gear.Selected==id&&gear.Ammo==capacity&&gear.Reserve==capacity*3-2&&eagle.shots==2;
                Debug.Log($"EAGLE pass={ok} id={gear.Selected} shots={eagle.shots} ammo={gear.Ammo} reserve={gear.Reserve}");
                if(RevolverReview){
                    for(int i=0;i<95;i++)player.Step(.02f,new ValleyPlayer.Controls{trigger=i%19==0});
                }else eagle.ammo=1;
                bool extracted=false;
                float rackTravel=0;
                var top=UziReview?eagle.root.Find("Top handle"):null;
                for(int i=0;i<(RevolverReview?158:118);i++){
                    player.Step(.02f,new ValleyPlayer.Controls{trigger=i==0,reload=i==12});
                    yield return new WaitForEndOfFrame();
                    if(i==(RevolverReview?54:24))ok&=gear.Ammo==0&&(RevolverReview?eagle.VisibleCases==6&&eagle.VisibleBalls==0:eagle.SlideTravel>.034f);
                    if(i==44||i==90||RevolverReview&&(i is 54 or 59 or 86))SaveIndexFrame(folder,"Empty"+i,null);
                    if(!RevolverReview&&eagle.mag.localPosition.y<-.02f)extracted=true;
                    if(top){
                        rackTravel=Mathf.Max(rackTravel,-top.localPosition.z);
                        if(i==98)SaveIndexFrame(folder,"Handle",null);
                    }
                }
                // A detachable magazine must leave the well before it can reseat.
                if(!RevolverReview)ok&=extracted&&eagle.mag.localPosition.y>-.02f;
                if(UziReview){
                    ok&=top&&rackTravel>.04f&&top.localPosition.sqrMagnitude<1e-6f;
                    Debug.Log($"TOP extracted={extracted} peak={rackTravel:F5} seated={eagle.mag.localPosition.y:F4}");
                }
                ok&=gear.Ammo==capacity&&gear.Reserve==capacity*2-2&&eagle.SlideTravel<.001f;
                Debug.Log($"EAGLE empty pass={ok} ammo={gear.Ammo} reserve={gear.Reserve}");
            }
            // Isolate the grip silhouette from the hands for side-profile review.
            var profile=new GameObject("Profile review").AddComponent<Camera>();
            profile.CopyFrom(view);
            profile.enabled=false;
            profile.clearFlags=CameraClearFlags.SolidColor;
            profile.backgroundColor=new Color(.52f,.58f,.64f);
            profile.orthographic=true;profile.orthographicSize=DrillReview?.455f:LeverReview?.296f:SpasReview?.405f:MacReview?.19f:GlockReview?.156f:.13f;
            var prop=Object.Instantiate(eagle.root);
            if(MacReview||SpasReview&&!LeverReview)prop.Find("Stock").GetComponent<MeshRenderer>().enabled=true;
            if(SpasReview&&!LeverReview&&!PumpReview&&!DrillReview)prop.Find("StockHole").GetComponent<MeshRenderer>().enabled=true;
            prop.SetPositionAndRotation(Vector3.up*3000,Quaternion.identity);
            prop.localScale=Vector3.one;
            profile.transform.position=prop.position+new Vector3(-.5f,MacReview?-.023f:GlockReview?-.028f:.01f,PumpReview?.17f:SpasReview?.23f:UziReview?.008f:MacReview?-.04f:GlockReview?.046f:.064f);
            profile.transform.rotation=Quaternion.LookRotation(Vector3.right,Vector3.up);
            var rt=RenderTexture.GetTemporary(960,720,24);
            var old=RenderTexture.active;
            profile.targetTexture=rt;profile.Render();
            RenderTexture.active=rt;
            var photo=new Texture2D(960,720,TextureFormat.RGB24,false);
            photo.ReadPixels(new Rect(0,0,960,720),0,0);photo.Apply();
            File.WriteAllBytes(Path.Combine(folder,"Profile.png"),photo.EncodeToPNG());
            profile.transform.position=prop.position+new Vector3(-.45f,.16f,.36f);
            profile.transform.LookAt(prop.position+new Vector3(0,MacReview?-.024f:GlockReview?-.025f:.011f,PumpReview?.17f:SpasReview?.23f:UziReview?.008f:MacReview?-.04f:.06f));
            profile.Render();RenderTexture.active=rt;
            photo.ReadPixels(new Rect(0,0,960,720),0,0);photo.Apply();
            File.WriteAllBytes(Path.Combine(folder,"Quarter.png"),photo.EncodeToPNG());
            RenderTexture.active=old;profile.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
            Destroy(photo);Destroy(profile.gameObject);Destroy(prop.gameObject);
            gear.Select(2);ok&=gear.Selected==2;
            gear.Select(id);gear.ResetAmmunition();ok&=gear.Reserve==capacity*3;
            if(id==6){
                int before=eagle.shots;
                for(int i=0;i<160;i++)player.Step(.02f,new ValleyPlayer.Controls{trigger=i>=24&&(i-24)%17==0});
                bool seven=gear.Ammo==0&&eagle.shots-before==7;
                for(int i=0;i<135;i++)player.Step(.02f,new ValleyPlayer.Controls{reload=i==2});
                seven&=gear.Ammo==7;
                Debug.Log($"DEAGLE fired={eagle.shots-before} refill={gear.Ammo} pass={seven}");
                ok&=seven;
            }
            if(M9Review||MacReview){
                for(int i=0;i<180;i++){
                    player.Step(.02f,new ValleyPlayer.Controls{
                        trigger=i>=20&&i<=68&&(i-20)%12==0,triggerHeld=!MacReview&&i>=20&&i<80,reload=i==82});
                    if(i==80)ok&=gear.Ammo==capacity-5&&gear.Reserve==capacity*3;
                    if(i==123){
                        int CountBalls(Transform magazine){
                            int n=0;
                            foreach(Transform part in magazine)
                                if(part.name=="BB"&&part.gameObject.activeInHierarchy)n++;
                            return n;
                        }
                        ok&=CountBalls(eagle.mag)==(eagle.reload>.455f?capacity:capacity-5)&&eagle.mag.localPosition.y<-.02f;
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,"Exchange",null);
                    }
                }
                ok&=gear.Ammo==capacity&&gear.Reserve==capacity*3-5;
                Debug.Log($"EAGLE {capacity-5} to {capacity} pass={ok} ammo={gear.Ammo} reserve={gear.Reserve}");
            }
            if(GlockReview||MacReview){
                for(int i=0;i<48;i++)player.Step(.02f,new ValleyPlayer.Controls{triggerHeld=i>=20});
                int burst=gear.Ammo;
                ok&=burst<capacity-2;
                foreach(bool firstE in new[]{true,false,true}){
                    bool wasAuto=eagle.Automatic;
                    var keys=new ValleyPlayer.Controls{interact=firstE,interactHeld=firstE,reload=!firstE,reloadHeld=!firstE};
                    player.ResolveGlockKeys(ref keys,.02f);
                    ok&=!keys.interact&&!keys.reload&&eagle.Automatic==wasAuto;
                    for(int frame=0;frame<5;frame++){
                        keys=new ValleyPlayer.Controls{interactHeld=true,reloadHeld=true,interact=!firstE&&frame==0,reload=firstE&&frame==0};
                        player.ResolveGlockKeys(ref keys,.02f);
                        ok&=!keys.interact&&!keys.reload&&!keys.reloadHeld&&!keys.interactHeld&&eagle.Automatic!=wasAuto;
                    }
                    keys=default;player.ResolveGlockKeys(ref keys,.02f);
                }
                for(int i=0;i<30;i++)player.Step(.02f,new ValleyPlayer.Controls{trigger=i==10,triggerHeld=i>=10});
                ok&=gear.Ammo==burst-1;
                gear.Select(6);ok&=gear.Ammo==7;
                gear.Select(id);ok&=gear.Ammo==burst-1;
                Debug.Log($"EAGLE id={id} auto={capacity-burst} semi={burst-gear.Ammo} pass={ok}");
            }
            gear.StowImmediately();
            // Mode checks above advance input in one frame. Let FixedUpdate carry
            // those projectiles past the scout spawn point before dispatch.
            if(GlockReview||MacReview||id==6)yield return new WaitForSeconds(.5f);
            var scout=player.Facilities.CreateAnimationDemo();
            var start=player.transform.position+player.transform.forward*5;
            scout.BeginPatrol(start,true,player.transform,1);
            scout.enabled=false;scout.ArmForMatch();scout.Dispatch(start,DrillReview?7:PumpReview?5:LeverReview?9:SpasReview?8:UziReview?0:MacReview?6:M9Review?2:RevolverReview?4:GlockReview?3:1);
            bool captured=false,leverCaptured=false;
            for(int i=0;i<1100&&scout.RefillCycles==0;i++){
                scout.AdvancePatrol(.04f);
                player.ReviewEndurance();
                bool loading=scout.State==ValleyCharacterDemo.MatchState.Refill;
                if(LeverReview&&!leverCaptured&&!loading&&scout.patrolEagle.LeverOpen>.94f){
                    var receiver=scout.patrolEagle.root;
                    view.transform.position=receiver.TransformPoint(.78f,-.013f,.15f);
                    view.transform.LookAt(receiver.TransformPoint(0,.004f,.106f));
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Lever",null);
                    leverCaptured=true;
                }
                if(PumpReview&&scout.patrolEagle.ShowingShell)ok&=scout.patrolEagle.kick<=0;
                if(i==28||loading&&!captured&&(DrillReview?scout.patrolEagle.ShowingShell&&scout.patrolEagle.mag.localPosition.y>0:SpasReview?scout.patrolEagle.ShowingShell&&scout.patrolEagle.mag.localPosition.y>-.056f:RevolverReview?scout.patrolEagle.IncomingCases==6&&scout.patrolEagle.root.Find("Loader").localPosition.z>-.035f:scout.patrolEagle.mag.localPosition.y<-.125f)){
                    var gun=scout.patrolEagle.root;
                    view.transform.position=(DrillReview||PumpReview)&&loading?gun.position+scout.transform.TransformDirection(-.92f,.12f,.54f):
                        SpasReview?gun.TransformPoint(loading?1.05f:-1.05f,.24f,.69f):gun.TransformPoint(-.59f,.14f,.54f);
                    view.transform.LookAt(gun.position+Vector3.down*.05f);
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,loading?"Eagle201":"Eagle200",null);
                    captured|=loading;
                }
                yield return null;
            }
            Debug.Log($"EAGLE npc hp={scout.Health} shots={scout.patrolEagle.shots} reloads={scout.RefillCycles} state={scout.State}");
            if(DrillReview)ok&=captured&&scout.patrolEagle.M30&&scout.patrolEagle.Live==7&&scout.patrolEagle.PelletsFired==13;
            if(PumpReview)ok&=captured;
            if(LeverReview)ok&=leverCaptured;
            if(SpasReview)ok&=scout.patrolEagle.Shotgun&&scout.patrolEagle.M1897==PumpReview&&scout.patrolEagle.M1887==LeverReview&&scout.patrolEagle.HullsEjected==capacity;
            ok&=!scout.Fallen&&scout.Health>0&&scout.patrolEagle.Uzi==UziReview&&scout.patrolEagle.Mac==(MacReview&&!UziReview)&&scout.patrolEagle.M9==M9Review&&scout.patrolEagle.Revolver==RevolverReview&&scout.patrolEagle.Glock==GlockReview&&scout.patrolEagle.shots>=capacity&&scout.RefillCycles>0;
            File.WriteAllText(Path.Combine(folder,"index.txt"),ok?"PASS":"FAIL");
            Application.Quit(ok?0:1);
        }

        IEnumerator ReviewWindow(string folder)
        {
            player.enabled=false;
            var scout=player.Facilities.CreateAnimationDemo();
            scout.enabled=false;
            ValleyFixture pane=null;
            Vector3 start=default,aim=default;
            var origin=player.transform.position;
            foreach(var item in FindObjectsByType<ValleyFixture>())
            {
                if(item.kind!="glass"||item.Broken||item.durability<=0)continue;
                var shape=item.GetComponentInChildren<Collider>();
                if(!shape||shape.bounds.size.y<.65f)continue;
                var p=shape.bounds.center;
                var axis=shape.bounds.size.x<shape.bounds.size.z?Vector3.right:Vector3.forward;
                if(!shape.Raycast(new Ray(p+axis*2,-axis),out var h,4))continue;
                axis=Vector3.ProjectOnPlane(h.normal,Vector3.up).normalized;
                if(axis.sqrMagnitude<.9f)continue;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var eye=h.point+axis*(sign*3.4f);
                    var centre=h.point-axis*(sign*1.5f);
                    if(!Physics.Linecast(eye,centre,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                        ||hit.collider!=shape||Physics.Linecast(centre,h.point-axis*(sign*.15f),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    start=eye-Vector3.up*1.24f;
                    aim=centre;
                    pane=item;
                    break;
                }
                if(pane)break;
            }
            if(!pane){Debug.LogError("WINDOW no test pane");Application.Quit(1);yield break;}
            player.Warp(aim-(player.GameCentre-origin),Quaternion.LookRotation(start-aim).eulerAngles.y);
            scout.BeginPatrol(start,true,player.transform,1);
            scout.ArmForMatch();scout.Dispatch(start,0);
            Physics.SyncTransforms();
            var wall=new GameObject("Window review opaque cover").AddComponent<BoxCollider>();
            wall.transform.position=Vector3.Lerp(start+Vector3.up*1.24f,aim,.84f);
            wall.size=new Vector3(.44f,2,.44f);
            Physics.SyncTransforms();
            bool blocked=!scout.ReviewWindowSight(aim);
            wall.enabled=false;Destroy(wall.gameObject);
            Physics.SyncTransforms();
            bool seen=scout.ReviewWindowSight(aim)&&!pane.Broken;
            int hp=player.Health;
            Debug.Log($"WINDOW {pane.name} hp={pane.durability} blocked={blocked} seen={seen} start={start} target={player.GameCentre}");
            for(int i=0;i<200&&player.Health==hp;i++)
            {
                scout.AdvancePatrol(.02f);
                yield return null;
            }
            bool ok=seen&&blocked&&scout.Throws>0&&pane.Broken&&player.Health<hp;
            Debug.Log($"WINDOW pass={ok} shots={scout.Throws} state={scout.State} broken={pane.Broken} hp={hp}->{player.Health} pos={scout.Position}");
            File.WriteAllText(Path.Combine(folder,"index.txt"),ok?"PASS":"FAIL");
            Application.Quit(ok?0:1);
        }

        IEnumerator ReviewForestFire(string folder)
        {
            player.enabled=false;
            var bike=player.Bicycle;
            if(!bike){Application.Quit(1);yield break;}
            bike.Body.constraints=RigidbodyConstraints.FreezeAll;
            player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            for(int i=0;i<8;i++){player.Step(.02f,default);yield return null;}
            yield return new WaitForEndOfFrame();
            var pose=ValleyCycleAnatomy.FromBike(bike);
            var grip=view.WorldToViewportPoint(bike.At((pose.Left.Contact+pose.Right.Contact)*.5f));
            Debug.Log($"FIRE grip={grip} fov={view.fieldOfView} rot={view.transform.eulerAngles}");
            SaveIndexFrame(folder,"Bar",null);
            var target=Vector3.zero;
            foreach(var site in player.world.Map.landmarks)if(site.id=="muljon")target=ValleyManifest.Point(site.at);
            ValleyFixture tank=null;
            var parts=FindObjectsByType<ValleyFixture>();
            foreach(var part in parts)if(part.kind=="tank"&&(!tank||
                (part.transform.position-target).sqrMagnitude<(tank.transform.position-target).sqrMagnitude))tank=part;
            var at=tank.transform.position;
            var walkable=new System.Collections.Generic.List<ValleyFixture>();
            var supports=new System.Collections.Generic.List<Collider>();
            foreach(var f in parts)if(f.kind is "woodFloor" or "woodStair"){
                walkable.Add(f);
                foreach(var c in f.GetComponentsInChildren<Collider>())if(c.enabled&&!c.isTrigger&&c.GetComponentInParent<ValleyFixture>()==f)supports.Add(c);
            }
            var fx=player.Facilities;
            for(int i=0;i<3;i++)tank.ToyImpact(1.1f);
            tank.ToyImpact(4.5f);
            view.transform.position=at+Vector3.up;
            yield return new WaitForSeconds(2.8f);
            int early=fx.ForestBurns;
            bool wood=false;
            foreach(var part in parts)if(part&&part.Burning&&part.kind is "woodStair" or "woodFloor")wood=true;
            Debug.Log($"FIRE near={fx.AlarmAudible}/{fx.SprayAudible} wood={wood} start={early} tank={at}");
            bool ok=grip.y>.04f&&grip.y<.47f&&wood&&fx.AlarmAudible&&fx.SprayAudible;
            view.transform.position=at+new Vector3(0,18,-55);
            view.transform.LookAt(at+Vector3.up*7);
            yield return new WaitForSeconds(6);
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"GroundFire",null);
            Debug.Log($"FIRE far={fx.AlarmAudible}/{fx.SprayAudible} trees={fx.ForestBurns}");
            ok&=!fx.AlarmAudible&&!fx.SprayAudible;
            view.transform.position=at+Vector3.up;
            yield return new WaitForSeconds(.55f);
            player.StrategicView.ReturnAfterDeath();
            yield return new WaitForSecondsRealtime(17);
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"AerialFire",null);
            int failed=walkable.FindAll(f=>!f||f.Broken||!f.gameObject.activeInHierarchy).Count;
            int missing=supports.FindAll(c=>!c||!c.enabled||!c.gameObject.activeInHierarchy).Count;
            Debug.Log($"ROUTES floorsAndStairs={walkable.Count} missing={failed} colliders={supports.Count} missing={missing}");
            ok&=walkable.Count>0&&failed==0&&missing==0;
            Debug.Log($"FIRE aerial={fx.AlarmAudible}/{fx.SprayAudible} trees={fx.ForestBurns} smoke={fx.SmokeCount} map={player.StrategicView.Active}");
            ok&=player.StrategicView.Active&&!fx.AlarmAudible&&!fx.SprayAudible&&fx.ForestBurns>early+4&&fx.SmokeCount>25;
            File.WriteAllText(Path.Combine(folder,"index.txt"),ok?"PASS":"FAIL");
            Application.Quit(ok?0:1);
        }

        Event pendingTap;
        Vector2 pendingPosition;
        IEnumerator ReviewTap(float x,float y){
            foreach(var type in new[]{EventType.MouseDown,EventType.MouseUp}){
                pendingPosition=new Vector2(x,y);
                pendingTap=new Event{type=type,button=0,mousePosition=new Vector2(x,y),clickCount=1};
                for(int i=0;i<12&&pendingTap!=null;i++)yield return null;
                if(pendingTap!=null){pendingTap=null;Debug.LogError("Tab review did not see a GUI update");}
            }
        }
        IEnumerator ReviewHandWeapons(string folder){
            var rig=player.GetComponent<ValleyNajin>();
            var orbit=player.GetComponent<ValleyYunmi>();
            player.GetComponent<ValleyWeather>().SetSky(ValleyWeather.Sky.Fair);
            Time.captureDeltaTime=.04f;
            player.gadgets[0]=33;player.gadgets[1]=34;player.gadgets[2]=8;
            var start=ValleyManifest.Point(player.world.Map.spawn);
            player.Warp(start,270);
            yield return new WaitForSeconds(.6f);
            bool pass=true;
            for(int role=0;role<3;role++){
                FieldUniform.ReviewDress(role*3,player);
                foreach(int id in new[]{33,34}){
                    float peak=0,reach=0;
                    for(int i=0;i<=107;i++){
                        orbit.ThirdPerson=rig.ReviewSlide=i<84;
                        player.CombatBoundary.Reset();player.ReviewEndurance();
                        rig.ReviewClubSide=id==33&&role==0?(i==14?1:i==15?2:0):0;
                        player.rideControls=new ValleyPlayer.Controls{slot=i==0?id:0,trigger=i==16||i==37,aim=i==59||i==84};
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if(i>=2&&!player.CloseWeapon){Debug.LogError("MELEE selection "+id);Application.Quit(1);yield break;}
                        if(i>=13&&i<84){
                            peak=Mathf.Max(peak,rig.WristGap);
                            reach=Mathf.Max(reach,Vector3.Distance(player.melee.Tip,player.transform.position));
                        }
                        if(rig.ReviewClubSide>0)SaveIndexFrame(folder,"Club-axis-"+rig.ReviewClubSide,null);
                        if(i is 4 or 13 or 21 or 24 or 28 or 45 or 70 or 87 or 94 or 105)
                            SaveIndexFrame(folder,$"Melee-{role}-{id}-{i:D3}",null);
                    }
                    bool valid=player.CloseWeapon&&player.melee.id==id&&reach>.65f&&peak<.04f;
                    pass&=valid;
                    Debug.Log($"MELEE role={role} id={id} wrist={peak:F5} radius={reach:F3} valid={valid}");
                }
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--hand-fits")>=0){
                orbit.ThirdPerson=rig.ReviewSlide=true;
                int failed=0;
                foreach(int id in new[]{33,34}){
                    for(int role=0;role<3;role++)for(int mask=0;mask<64;mask++){
                        ReviewFit(role,mask);
                        rig.ReviewOverhead=(mask&1)!=0;
                        for(int frame=0;frame<(role==0&&mask==0?15:3);frame++){
                            player.CombatBoundary.Reset();
                            player.rideControls=new ValleyPlayer.Controls{slot=frame==0?id:0};
                            yield return null;
                        }
                        yield return new WaitForEndOfFrame();
                        bool fits=player.CloseWeapon&&player.melee.id==id&&rig.WristGap<.003f&&player.melee.PadError<.003f;
                        if(!fits)failed++;
                        string tag=$"HandFit-{role}-{mask:D2}-{id}";
                        SaveIndexFrame(folder,tag,null);
                        Debug.Log($"HANDFIT {tag} pass={fits} wrist={rig.WristGap:F5} pads={player.melee.PadError:F5}");
                    }
                }
                pass&=failed==0;
                Debug.Log($"MELEE apparel failures={failed}");
                rig.ReviewOverhead=orbit.ThirdPerson=rig.ReviewSlide=false;
            }
            var brassTap=player.view.gameObject.AddComponent<ValleyMixTap>();
            brassTap.StartTap();
            var brass=player.sound.BrassRings;var landings=player.sound.BrassLandings;
            for(int i=0;i<120;i++){
                player.CombatBoundary.Reset();player.ReviewEndurance();
                    player.rideControls=new ValleyPlayer.Controls{slot=i==0?8:0,trigger=i==22,triggerHeld=i==22,reload=i==36};
                yield return null;
                if(i==60||i==67){yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Revolver-"+i,null);}
            }
            brassTap.Flush(Path.Combine(folder,"Revolver.wav"));
            Destroy(brassTap);
            int rings=player.sound.BrassRings-brass;
            Debug.Log($"MELEE ejection rings={rings} landings={player.sound.BrassLandings-landings}");pass&=rings==3&&player.sound.BrassLandings>landings;
            player.rideControls=default;
            foreach(int id in new[]{33,34}){
                var enemy=player.Facilities.CreateAnimationDemo();
                var target=player.transform.position+player.transform.forward*(id==33?.55f:.62f);
                enemy.BeginPatrol(target,true,player.transform,1);enemy.enabled=false;enemy.ArmForMatch();
                enemy.exposure=ValleyExposure.Bind(player,enemy,true);
                FieldUniform.ReviewDress(0,player);
                orbit.ThirdPerson=rig.ReviewSlide=true;
                int confirmed=0;
                int remaining=enemy.Health;
                for(int i=0;i<210;i++){
                    player.CombatBoundary.Reset();player.ReviewEndurance();
                    player.rideControls=new ValleyPlayer.Controls{slot=i==0?id:0,trigger=remaining>0&&(i is 20 or 44 or 68 or 92 or 116 or 140 or 164 or 188)};
                    yield return null;
                    if(enemy.Health<remaining){confirmed++;remaining=enemy.Health;Debug.Log($"CONTACT id={id} frame={i} remaining={remaining}");}
                    if(i is 29 or 53 or 76 or 115){yield return new WaitForEndOfFrame();SaveIndexFrame(folder,$"Duel-{id}-{i}",null);}
                }
                Debug.Log($"MELEE duel={id} health={enemy.Health} fallen={enemy.Fallen} landed={confirmed}");
                pass&=enemy.Fallen&&enemy.Health==0&&confirmed is 3 or 4;
                Destroy(enemy.gameObject);yield return null;
            }
            Time.captureDeltaTime=0;
            Debug.Log($"MELEE end={pass}");Application.Quit(pass?0:1);
        }
        IEnumerator ReviewBurn(string folder){
            player.GetComponent<ValleyWeather>().SetSky(ValleyWeather.Sky.Fair);
            var origin=player.transform.position;
            player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            ValleyCharacterDemo Scout(float x,bool rabbit){
                var unit=player.Facilities.CreateAnimationDemo();
                var style=SchoolRules.Current.Draw(rabbit?375:374,SchoolRules.Current.storiesThrough);
                style.rabbit=rabbit;
                unit.BeginPatrol(origin+Vector3.right*x,rabbit,player.transform,1,style);
                unit.enabled=false;unit.ArmForMatch();
                unit.exposure=ValleyExposure.Bind(player,unit,true);
                return unit;
            }
            var left=Scout(.49f,false);var right=Scout(1.03f,true);var far=Scout(2.6f,true);
            var suit=player.exposure;
            IEnumerator Frame(string key){
                var target=origin+new Vector3(1.36f,.54f,0);
                player.Equipment.PresentationRoot.gameObject.SetActive(false);
                player.view.transform.position=target+new Vector3(0,1.15f,2.85f);
                player.view.transform.LookAt(target);
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,"Burn-"+key,null);
            }
            yield return Frame("Dry");
            left.exposure.Ignite();
            yield return new WaitForSeconds(1.65f);
            bool spread=right.exposure.surface.fire>0&&suit.surface.fire>0&&far.exposure.surface.fire==0;
            Debug.Log($"BURN spread={spread} player={suit.surface.fire} left={left.exposure.surface.fire} right={right.exposure.surface.fire} far={far.exposure.surface.fire} dist={(left.Position-origin).magnitude}");
            yield return Frame("Flame");
            float scar=suit.surface.charred;
            player.Facilities.ReviewSpray(origin+Vector3.up*.71f);
            yield return new WaitForSeconds(.42f);
            bool wash=suit.surface.fire==0&&suit.surface.charred>=scar&&scar>0;
            int hp=player.Health;
            yield return new WaitForSeconds(1.1f);
            wash&=player.Health>=hp&&suit.surface.charred>=scar;
            yield return Frame("Wash");
            player.RespawnAt(origin,0,0);
            bool fresh=suit.surface.charred==0&&suit.surface.fire==0;
            var river=player.world.Map;
            var row=river.river[river.river.Length/2];
            var at=new Vector3((row.left+row.right)/2,0,-row.z);
            at.y=river.WaterLevel(at)-.45f;
            player.Warp(origin+Vector3.right*4,0);
            suit.Ignite();
            yield return new WaitForSeconds(.55f);
            float before=suit.surface.charred;
            player.Warp(at,0);
            yield return new WaitForSeconds(.35f);
            bool riverWash=before>0&&suit.surface.fire==0&&suit.surface.charred>=before;
            Debug.Log($"BURN river={riverWash} before={before} after={suit.surface.charred}");
            wash&=riverWash;
            player.RespawnAt(origin,0,0);
            yield return new WaitForSeconds(4.5f);
            yield return Frame("After");
            bool death=right.Health==0&&right.exposure.surface.charred==1&&far.Health==100;
            Debug.Log($"BURN wash={wash} scar={scar} fresh={fresh} death={death} hp={left.Health}/{right.Health}/{far.Health}");
            Application.Quit(spread&&wash&&fresh&&death?0:1);
        }
        IEnumerator ReviewIndex(string folder){
            yield return null;
            yield return null;
            var args=System.Environment.GetCommandLineArgs();
            if(System.Array.IndexOf(args,"--campaign")>=0){
                int seed=int.Parse(args[System.Array.IndexOf(args,"--campaign")+1]);
                UnityEngine.Random.InitState(seed);
                // Unattended campaigns must not count a paused menu as combat.
                player.rideTest=true;
                Application.runInBackground=true;
                Open(Page.Battle);player.StartValley(false);
                for(int i=0;i<20;i++)yield return null;
                var field=player.StrategicView;
                bool rabbit=System.Array.IndexOf(args,"--bear")<0;
                var home=System.Array.IndexOf(args,"--north-east")>=0?"NE HQ":"SW HQ";
                field.PickRole(rabbit?FieldRole.Rabbit:FieldRole.Bear);
                player.GetComponent<ValleyWeather>().SetSky(ValleyWeather.Sky.Fair);
                if(System.Array.IndexOf(args,"--room-water")>=0){
                    bool ok=player.Facilities.ReviewRoomWater();
                    Debug.Log("FLOOD passed="+ok);
                    Application.Quit(ok?0:1);yield break;
                }
                if(System.Array.IndexOf(args,"--original-count")>=0)player.valleyPopulation=32;
                FieldTrace.Begin(field);
                if(!field.Choose(home,false)){Debug.LogError("CAMPAIGN setup failed");Application.Quit(1);yield break;}
                Debug.Log($"CAMPAIGN {seed} {home} {rabbit} {ValleyWeather.Today}");
                foreach(var flag in FieldTrace.flags)Debug.Log($"POST {flag} {field.MarkerFor(flag)}");
                bool renderBattle=System.Array.IndexOf(args,"--render-battle")>=0;
                bool ground=System.Array.IndexOf(args,"--ground")>=0;
                ValleyCharacterDemo.fullRatePlanning=System.Array.IndexOf(args,"--full-planning")>=0;
                if(ground){
                    if(!field.Deploy()){Debug.LogError("DEPLOY failed");Application.Quit(1);yield break;}
                    for(int i=0;i<1100&&field.Active;i++)yield return null;
                    if(field.Active||!player.view.enabled){Debug.LogError("GROUND unavailable");Application.Quit(1);yield break;}
                    Debug.Log("GROUND "+player.transform.position);
                }
                double bikeCost=0,footCost=0,otherCost=0;
                double aiTotal=0,moveTotal=0,strideTotal=0,poseTotal=0,peakAI=0;
                if(!renderBattle)foreach(var cam in Camera.allCameras)cam.enabled=false;
                else{Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;}
                Time.captureDeltaTime=renderBattle?0:.05f;
                var times=new System.Collections.Generic.List<double>(3601);
                double previous=Time.realtimeSinceStartupAsDouble;
                float startTime=Time.time;
                string last="";
                int duration=renderBattle?450:3600;
                int lengthArg=System.Array.IndexOf(args,"--battle-frames");
                if(lengthArg>=0&&lengthArg+1<args.Length&&int.TryParse(args[lengthArg+1],out int requested))
                    duration=Mathf.Clamp(requested,450,108000);
                if(duration>times.Capacity)times.Capacity=duration;
                double rolling=0,slowest=0;
                int lateFrames=0;
                for(int tick=0;tick<=duration;tick++){
                    if(ground&&(player.Paused||Time.timeScale<=0)){
                        FieldTrace.Flush();
                        Debug.LogError($"Invalid campaign at tick {tick}: game paused");
                        Application.Quit(1);yield break;
                    }
                    double now=Time.realtimeSinceStartupAsDouble;
                    double ai=0;
                    foreach(var unit in player.rivals)if(unit&&!unit.Fallen){
                        unit.MeasurePatrol=true;
                        if(tick<=60)continue;
                        ai+=unit.PatrolMs;
                        if(unit.patrolBike)bikeCost+=unit.MoveMs;
                        else if(unit.armor)otherCost+=unit.PatrolMs;
                        else footCost+=unit.MoveMs;
                        moveTotal+=unit.MoveMs;strideTotal+=unit.StrideMs;poseTotal+=unit.PoseMs;
                    }
                    aiTotal+=ai;peakAI=System.Math.Max(peakAI,ai);
                    if(tick>60){
                        double elapsed=(now-previous)*1000;
                        if(elapsed>=65)FieldTrace.Record($"SPIKE tick={tick} t={Time.time-startTime:F2} ms={elapsed:F2} ai={ai:F2} gc={System.GC.CollectionCount(0)}");
                        times.Add(elapsed);rolling+=elapsed;slowest=System.Math.Max(slowest,elapsed);
                        if(elapsed>50)lateFrames++;
                        if(times.Count%600==0){
                            FieldTrace.Record($"WINDOW frame={tick} t={Time.time-startTime:F1} mean={rolling/600:F2} max={slowest:F2} over50={lateFrames} gc={System.GC.CollectionCount(0)}");
                            rolling=slowest=lateFrames=0;
                        }
                    }
                    previous=now;
                    string owners="";
                    foreach(var flag in FieldTrace.flags){
                        int ownership=field.Score(flag).owner;
                        owners+=ownership==0?"-":(ownership>0)==rabbit?"R":"B";
                    }
                    if(owners!=last||tick%200==0){
                        int b=0,r=0;
                        foreach(var unitRecord in player.rivals)if(unitRecord&&!unitRecord.Fallen&&unitRecord.Health>0){
                            if(unitRecord.Rabbit)r++;else b++;
                            if(tick%200==0&&unitRecord.armor&&unitRecord.armor.Tracked)FieldTrace.Record($"TRACKPOS {Time.time-startTime:F1} {unitRecord.name} {unitRecord.armor.transform.position} {unitRecord.armor.Speed:F2}");
                            if(tick%200==0)FieldTrace.Note(unitRecord,unitRecord.armor?"aboard":unitRecord.patrolBike?"cycling":"foot");
                        }
                        FieldTrace.Record($"POSTS {Time.time-startTime:F2} {owners} {b} {r}");
                        last=owners;
                    }
                    yield return null;
                }
                FieldTrace.Flush();
                times.Sort();double totalMs=0;int stalls=0;
                foreach(double ms in times){totalMs+=ms;if(ms>50)stalls++;}
                Debug.Log($"COST foot={footCost/times.Count:F2} bikes={bikeCost/times.Count:F2} armor={otherCost/times.Count:F2} ground={ground} ai={aiTotal/times.Count:F2} peak={peakAI:F2} move={moveTotal/times.Count:F2} stride={strideTotal/times.Count:F2} pose={poseTotal/times.Count:F2}");
                Debug.Log($"PACE render={renderBattle} n={times.Count} mean={totalMs/times.Count:F2}ms p95={times[(int)(times.Count*.95)]:F2}ms max={times[^1]:F2}ms over50={stalls}");
                if(renderBattle){yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"LiveBattle",null);}
                FieldTrace.Finish(folder);player.ReportWallets();Debug.Log("CAMPAIGN complete");Application.Quit(0);yield break;
            }
            bool settings=true;
            foreach(var p in new[]{Page.Title,Page.Options,Page.Single,Page.Battle,Page.Maps,Page.Player,Page.Vehicles,Page.Bicycle}){
                Open(p);
                if(p==Page.Player&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--tabs-review")>=0){
                    category=0;
                    for(int i=0;i<4;i++)yield return null;
                    yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Kick",null);
                    Debug.Log($"TABS ready {Screen.width}x{Screen.height}");
                    bool verified=true;
                    foreach(var role in new[]{FieldRole.Bear,FieldRole.Rabbit,FieldRole.Najin,FieldRole.Bear}){
                        yield return ReviewTap(76+118*(int)role,496);
                        if(role==FieldRole.Bear&&IndexFit.Clothes[0]==0){
                            yield return ReviewTap(606,154);
                            yield return ReviewTap(649,311);
                            yield return ReviewTap(649,311);
                        }
                        float stop=Time.realtimeSinceStartup+.5f;
                        while((FieldUniform.Role!=role||role==FieldRole.Bear&&IndexFit.Clothes[0]!=1)&&Time.realtimeSinceStartup<stop)yield return null;
                        verified&=FieldUniform.Role==role&&(role==FieldRole.Bear?IndexFit.Clothes[0]==1:IndexFit.Clothes[0]==0);
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,"Tabs-"+role,null);
                        Debug.Log($"TABS selected {FieldUniform.Role} shirt={IndexFit.Clothes[0]} pass={verified}");
                        if(!verified)break;
                    }
                    Open(Page.Single);Open(Page.Player);
                    yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Reopen",null);
                    verified&=FieldUniform.Role==FieldRole.Bear&&IndexFit.Clothes[0]==1;
                    Debug.Log($"TABS reopen={verified}");Application.Quit(verified?0:1);yield break;
                }
                if(p==Page.Player&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--supply-review")>=0){
                    player.gadgets[3]=ValleyResupply.Slot;category=7;slot=3;
                    yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"SupplySetup",null);
                }
                if(p==Page.Player&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--eagle-review")>=0)category=SpasReview?5:UziReview?2:1;
                for(int n=0;n<4;n++)yield return null;
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,p.ToString(),null);
                if(preview!=null)SaveIndexFrame(folder,p+"-model",preview.image);
                if(p==Page.Vehicles&&(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--supply-review")>=0||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--front-review")>=0)){
                    for(int id=0;id<2;id++){
                        EditVehicle(id);
                        var model=cars[id].root.GetComponentInChildren<ValleyHouseArmor>();
                        var extent=new Bounds(model.transform.position,Vector3.zero);
                        foreach(var f in model.GetComponentsInChildren<MeshFilter>()){
                            var local=model.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
                            var bounds=f.sharedMesh.bounds;
                            for(int corner=0;corner<8;corner++){
                                var v=bounds.center+Vector3.Scale(bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                                extent.Encapsulate(local.MultiplyPoint3x4(v)*model.SizeFactor+model.transform.position);
                            }
                        }
                        Debug.Log($"GARAGE size={extent.size} model={id}");
                        yield return null;yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,id==0?"HouseSetup":"ScoutSetup",null);
                        Back();
                    }
                }
                if(p==Page.Vehicles&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--supply-review")>=0){
                    for(int i=0;i<14;i++){
                        var kit=new HouseKit();
                        if(i<10){kit.Preset(i%5+1,i>=5);kit.main=i%3;}
                        else{kit.ScoutSet(HouseKit.Scouts[i-10]);kit.flameScout=i==11;}
                        var check=new IndexPreview(null,player,kit);
                        check.root.parent.position+=Vector3.right*80;
                        var car=check.root.GetComponentInChildren<ValleyHouseArmor>();
                        if(!car.HasSkin){Debug.LogError("SUPPLY missing skin "+i);Application.Quit(1);yield break;}
                        check.SetAngles(new Vector2(55,10));
                        yield return null;yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,"Fleet"+i.ToString("00"),check.image);
                        if(i<10){
                            check.SetAngles(new Vector2(0,1));
                            yield return null;yield return new WaitForEndOfFrame();
                            SaveIndexFrame(folder,"Ports"+i.ToString("00"),check.image);
                        }
                        if(i==4||i==9||i>=10){
                            check.SetAngles(new Vector2(180,0));
                            yield return null;yield return new WaitForEndOfFrame();
                            SaveIndexFrame(folder,"Back"+i.ToString("00"),check.image);
                            check.SetAngles(new Vector2(94,31));
                            yield return null;yield return new WaitForEndOfFrame();
                            SaveIndexFrame(folder,"Detail"+i.ToString("00"),check.image);
                        }
                        check.Close();
                    }
                    Debug.Log("SUPPLY all fleet shells ready");
                }
                if(p==Page.Options){
                    for(int i=0;i<3;i++)AdjustOptions(new Vector2(440,195+i*59),true,false);
                    SelectGraphicsPreset(3);
                    float ultra=pipeline.renderScale;
                    SelectGraphicsPreset(0);
                    settings=pipeline&&ultra>pipeline.renderScale&&pipeline.shadowDistance<baseShadowDistance&&
                        Mathf.Approximately(AudioListener.volume,.25f)&&Mathf.Approximately(brightness,.8f)&&
                        Mathf.Approximately(player.mouseGain,.8125f);
                    Debug.Log($"OPTIONS {settings} sound={AudioListener.volume} brightness={brightness} mouse={player.mouseGain} scale={pipeline.renderScale}");
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Adjusted",null);
                    SelectGraphicsPreset(2);
                    AudioListener.volume=brightness=player.mouseGain=1;
                }
                if(p==Page.Player){
                    category=9;styleGroup=10;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Armor",null);
                    if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--fit-review")>=0){
                        yield return ReviewFit(folder);
                        settings&=fitVerified;
                        ClosePreview();
                        File.WriteAllText(Path.Combine(folder,"index.txt"),settings?"PASS":"FAIL");
                        Application.Quit(settings?0:1);
                        yield break;
                    }
                    category=8;styleGroup=0;
                    IndexFit.Clothes[1]=4;
                    IndexFit.Clothes[3]=2;
                    IndexFit.Clothes[7]=1;
                    IndexFit.Clothes[8]=3;
                    preview.Dress();preview.Turn(42,-12);
                    player.GetComponent<ValleyNajin>().Redress();
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Outfit",preview.image);
                }
                if(p==Page.Bicycle){
                    preview.Turn(38);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Clamp",preview.image);
                    for(int j=0;j<9;j++)IndexFit.Cycle[j]=1;
                    displayBike.ApplyFinish();
                    Open(Page.Bicycle);
                    preview.Turn(-56);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"CycleFinish",preview.image);
                }
            }
            Open(Page.Battle);
            player.StartValley(false);
            for(int n=0;n<20;n++)yield return null;
            bool pass=settings&&player.StrategicView&&player.StrategicView.Active&&
                displayBike.Part("basket").GetComponentInChildren<BoxCollider>(true)&&
                player.GetComponent<ValleyNajin>()&&player.gadgets.Length==5;
            var map=player.StrategicView;
            bool rimReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--rim-review")>=0;
            if(rimReview){
                map.ToggleMapPause();
                yield return null;
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,"MapPause",null);
                pass&=map.MapPaused&&player.Paused&&page==Page.Pause;
                Back();
                pass&=!map.MapPaused&&map.Active;
                Debug.Log($"RIM pause={pass}");
            }
            foreach(string id in new[]{"A","B","C","D","E"})
                pass&=!map.Choose(id,true)&&!map.Choose(id,false)&&!map.Select(id);
            pass&=map.Choose("NE HQ",false,true)&&map.Choose("SW HQ",false,true);
            SetupFromMap(false);
            preview.Turn(38,16);
            var looking=preview.root.rotation;
            preview.Dress();
            pass&=Quaternion.Angle(looking,preview.root.rotation)<.1f;
            yield return null;
            Back();
            string hq=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--north-east")>=0?"NE HQ":"SW HQ";
            yield return new WaitForEndOfFrame();
            pass&=map.Choose(hq,false,true)&&map.PickCycle(map.CycleCenter(hq),true);
            SetupFromMap(true);
            preview.Turn(30,21);
            looking=preview.root.rotation;
            var savedAngles=preview.Angles;
            displayBike.ApplyFinish();
            Open(Page.Bicycle);
            preview.SetAngles(savedAngles);
            pass&=Quaternion.Angle(looking,preview.root.rotation)<.1f;
            Debug.Log($"RIM setup={pass}");
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Rotate",null);
            Back();
            yield return null;
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Overview",null);
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--phone-review")>=0){
                player.valleyPopulation=0;player.rideTest=true;
                map.Choose(hq,false);
                player.Equipment.Select(player.gadgets[0]);
                bool phoneOk=map.Deploy();
                var rngPhone=new System.Random(1103);
                int daysPhone=0,datesPhone=0;
                for(int samplePhone=0;samplePhone<4096;samplePhone++){
                    bool morningPhone=samplePhone%2==0;
                    var stampPhone=ValleyRoundClock.Pick(morningPhone,rngPhone);
                    phoneOk&=stampPhone.Year==2004&&(int)stampPhone.DayOfWeek==(stampPhone.Day+3)%7&&stampPhone.Month==7&&
                        (morningPhone?stampPhone.Hour>=6&&stampPhone.Hour<=10:stampPhone.Hour>=12&&stampPhone.Hour<=17);
                    datesPhone|=1<<(stampPhone.Day-1);
                    daysPhone|=1<<(int)stampPhone.DayOfWeek;
                }
                var screenPhone=new PhoneDisplay();
                var smsPhone=new Texture2D(176,220);var outerPhone=new Texture2D(148,102);
                var bodiesPhone=PhoneDisplay.Messages();
                phoneOk&=datesPhone==int.MaxValue&&ValleyRoundClock.Start.Year==2004&&daysPhone==127&&bodiesPhone.Length==10;
                int pagesPhone=0;
                foreach(var bodyPhone in bodiesPhone){
                    screenPhone.Wrap(bodyPhone);
                    for(int idxPhone=0;idxPhone<screenPhone.Pages;idxPhone++){
                        screenPhone.Read(smsPhone,idxPhone,ValleyRoundClock.Now.AddMinutes(-15));
                        pagesPhone++;
                    }
                }
                for(int dayPhone=1;dayPhone<=31;dayPhone++)
                    screenPhone.Clock(outerPhone,new System.DateTime(2004,7,dayPhone,dayPhone%24,59,0));
                Destroy(smsPhone);Destroy(outerPhone);
                Debug.Log($"PHONE calendar={daysPhone} pages={pagesPhone} checks={phoneOk}");
                float phoneUntil=Time.realtimeSinceStartup+50;
                var phoneFrames=new System.Collections.Generic.Dictionary<string,int>();
                int phoneAmmo=-1;
                while(phoneOk&&Time.realtimeSinceStartup<phoneUntil){
                    yield return new WaitForEndOfFrame();
                    if(map.Active)continue;
                    if(!player.PhoneActive)break;
                    if(phoneAmmo<0)phoneAmmo=player.Equipment.Ammo;
                    string phonePhase=player.PhoneStage;
                    phoneFrames.TryGetValue(phonePhase,out int phoneCount);
                    phoneFrames[phonePhase]=phoneCount+1;
                    if(phoneCount==0||phoneCount==4||phoneCount==9||phoneCount==16)SaveIndexFrame(folder,"Phone"+phonePhase+phoneCount,null);
                }
                phoneOk&=phoneFrames.ContainsKey("Clock")&&phoneFrames.ContainsKey("Read")&&!player.PhoneActive&&phoneAmmo==player.Equipment.Ammo;
                player.BeginPhone(false);phoneOk&=!player.PhoneActive;
                yield return new WaitForSeconds(1.6f);yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,"PhoneReady",null);
                Debug.Log($"PHONE finalSlot={player.Equipment.Selected} finalAmmo={player.Equipment.Ammo} date={ValleyRoundClock.Now:yyyy-MM-dd}");
                phoneOk&=player.Equipment.Selected==player.gadgets[0]&&player.Equipment.Draw>.95f;
                Debug.Log($"PHONE button sounds={player.sound.SmsPresses}");
                Debug.Log($"PHONE pass={phoneOk} phoneAmmo={phoneAmmo} drawn={player.Equipment.Draw}");
                Application.Quit(phoneOk?0:1);yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--flood-review")>=0){
                yield return ReviewFlood(folder,hq);yield break;
            }
            bool weatherReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--weather-review")>=0;
            if(weatherReview){
                var skies=player.GetComponent<ValleyWeather>();
                foreach(ValleyWeather.Sky sky in System.Enum.GetValues(typeof(ValleyWeather.Sky))){
                    skies.SetSky(sky);map.RefreshReviewFog();
                    yield return null;yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Above"+sky,null);
                    if(ValleyWeather.ClearSky){
                        skies.ReviewDrift(18);
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,"AboveLater",null);
                    }
                }
                player.valleyPopulation=0;
                map.Choose(hq,false);
            }
            bool handReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--duel-review")>=0;
            bool fireReview=handReview||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--burn-review")>=0;
            if(fireReview){player.valleyPopulation=0;player.rideTest=true;map.PickRole(FieldRole.Bear);map.Choose(hq,false);}
            bool routeReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--route-review")>=0;
            bool windowReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--window-review")>=0;
            bool armsReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--arms-review")>=0;
            if(armsReview)player.valleyPopulation=0;
            bool eagleReview=armsReview||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--eagle-review")>=0;
            if(routeReview||windowReview||eagleReview)map.Choose(hq,false);
            bool scoutReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--scout-review")>=0;
            bool houseReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--house-review")>=0;
            if(scoutReview){player.valleyPopulation=0;map.Choose(hq,false);map.ChooseHouse();map.kit.ScoutSet(4);player.rideTest=true;yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Garage",null);}
            if(houseReview){player.valleyPopulation=0;map.Choose(hq,false);map.ChooseHouse();map.kit.Preset(3);player.rideTest=true;yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Garage",null);}
            if(houseReview&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--slide-review")>=0){
                var clouds=player.GetComponent<ValleyWeather>();
                foreach(ValleyWeather.Sky sky in System.Enum.GetValues(typeof(ValleyWeather.Sky))){
                    clouds.SetSky(sky);map.RefreshReviewFog();
                    yield return null;yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Sky-"+sky,null);
                }
                clouds.SetSky(ValleyWeather.Sky.Fair);map.RefreshReviewFog();
                SetupVehicle(false);
                for(int i=0;i<2;i++){
                    EditVehicle(i);yield return null;yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Setup"+i,null);
                }
                EditVehicle(0);Back();
            }
            bool fieldReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--field-review")>=0;
            bool fieldCar=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--field-car")>=0;
            if(fieldReview){
                foreach(var choice in new[]{FieldRole.Bear,FieldRole.Rabbit,FieldRole.Najin}){
                    map.PickRole(choice,true);
                    if(choice!=FieldRole.Najin)map.Choose(hq,false,true);
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Map"+choice,null);
                    SetupFromMap(false);
                    yield return new WaitForSecondsRealtime(.32f);yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Uniform"+choice,null);
                    Back();yield return null;
                }
                var role=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--solo")>=0?FieldRole.Najin:
                    System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--bear")>=0?FieldRole.Bear:FieldRole.Rabbit;
                map.PickRole(role);
                if(fieldCar&&role!=FieldRole.Najin){yield return new WaitForEndOfFrame();map.PickCombat(map.CombatCenter(hq));}else if(role!=FieldRole.Najin)map.Choose(hq,false);
                player.valleyPopulation=10;
                if(fieldCar){map.ChooseHouse();map.kit.ScoutSet(3);}
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--early-review")>=0){
                    yield return new WaitForSecondsRealtime(3);
                    int eb=0,er=0;
                    foreach(var unit in player.rivals)if(unit&&!unit.Fallen){if(unit.Rabbit)er++;else eb++;}
                    bool earlyOK=map.Active&&player.Paused&&player.BattleLive&&!player.PlaybackStarted&&player.Staging&&eb>0&&er>0;
                    Debug.Log($"EARLY {role} ready={earlyOK} teams={eb}/{er} live={player.BattleLive} paused={player.Paused} playback={player.PlaybackStarted}");
                    yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Early",null);
                    SetupFromMap(false);
                    float earlyTime=Time.time;
                    yield return new WaitForSecondsRealtime(1.5f);
                    earlyOK&=Time.time>earlyTime&&player.BattleLive;
                    Back();yield return null;
                    map.ToggleMapPause();yield return null;
                    earlyTime=Time.time;
                    yield return new WaitForSecondsRealtime(.35f);
                    earlyOK&=Time.time==earlyTime;
                    map.ToggleMapPause();
                    Debug.Log($"EARLY setup and pause={earlyOK}");
                    if(!earlyOK){Application.Quit(1);yield break;}
                }
            }
            bool stockReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--hq-stock-review")>=0;
            if(stockReview){
                player.account.balance=10000;
                player.valleyPopulation=0;
                foreach(var depot in new[]{"NE HQ","SW HQ"}){
                    pass&=player.AvailableCombat(depot)==5&&player.AvailableCycles(depot)==5;
                    pass&=map.PickCombat(map.CombatCenter(depot),true)&&map.houseSelected;
                    pass&=map.PickCycle(map.CycleCenter(depot),true)&&!map.houseSelected;
                }
                pass&=map.PickCombat(map.CombatCenter(hq))&&map.houseSelected;
                map.kit.ScoutSet(4);
                yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"CombatHQ",null);
                Debug.Log($"STOCK icons={pass}");
            }
            bool supplyReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--supply-review")>=0;
            if(supplyReview){
                player.valleyPopulation=0;
                map.PickRole(FieldRole.Bear);
                map.Choose(hq,false);map.ChooseHouse();
                bool held=map.Reserved(hq,true);
                player.account.balance=0;
                bool denied=!map.Deploy()&&player.AvailableCombat(hq)==5;
                player.account.balance=350;
                yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"SupplyPrice",null);
                map.Choose(hq,false);
                bool released=!map.Reserved(hq,true);
                Debug.Log($"BUY hold={held} denied={denied} released={released}");
                if(!(held&&denied&&released)){Application.Quit(1);yield break;}
            }
            bool launched=map.Deploy();
            var deadline=Time.realtimeSinceStartup+28;
            bool chase=false;
            var start=Vector3.zero;
            int altitudeIndex=0;
            int[] altitudes={420,180,90,44};
            while(launched&&map.Active&&Time.realtimeSinceStartup<deadline){
                yield return new WaitForEndOfFrame();
                if(weatherReview&&map.Active&&altitudeIndex<altitudes.Length){
                    float height=map.OverviewCamera.transform.position.y;
                    if(height<=altitudes[altitudeIndex]){
                        Debug.Log($"DESCENT {ValleyWeather.Today} eye={height:F1}");
                        SaveIndexFrame(folder,"Descending"+altitudes[altitudeIndex++],null);
                    }
                }
                if(!map.Riding)continue;
                if(start==Vector3.zero)start=player.transform.position;
                if(!chase&&Vector3.Distance(start,player.transform.position)>5){
                    SaveIndexFrame(folder,"Chase",null);chase=true;
                }
            }
            yield return new WaitForEndOfFrame();
            if(handReview){yield return ReviewHandWeapons(folder);yield break;}
            if(fireReview){yield return ReviewBurn(folder);yield break;}
            if(supplyReview){
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--lodge-review")>=0){yield return ReviewLodging(folder);yield break;}
                yield return ReviewSupply(folder,hq);
                yield break;
            }
            if(weatherReview){
                var climate=player.GetComponent<ValleyWeather>();
                var river=player.world.Map;
                bool validWeather=launched&&!map.Active&&climate;
                foreach(var (surface,wet,crawl,run,key) in new[]{
                    ("grass",false,true,false,"grassCrawl"),("indoorWood",false,true,false,"woodCrawl"),
                    ("dirtLeaf",false,true,false,"leafCrawl"),("asphalt",false,true,false,"roadCrawl"),
                    ("grass",true,true,false,"poolCrawl"),("asphalt",true,false,true,"poolRun"),
                    ("terrain",true,false,false,"poolWalk")}){
                    validWeather &= ValleyAudio.Contact(surface,wet,crawl,run)==key && player.sound.RecordedContact(key);
                }
                Debug.Log($"Recorded locomotion banks + routing: {validWeather}");
                var cam=player.view;
                var at=new Vector3(-31,2,115);
                var row=river.river[river.river.Length/2];
                at.x=(row.left+row.right)/2;at.z=-row.z;
                float level=river.WaterLevel(at)-river.rise;
                player.rideTest=true;
                foreach(ValleyWeather.Sky mode in System.Enum.GetValues(typeof(ValleyWeather.Sky))){
                    climate.SetSky(mode);
                    validWeather&=river.rise==0;
                    var eye=new Vector3(at.x,level+3.3f,at.z);
                    void Aim(){
                        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(-RenderSettings.sun.transform.forward+Vector3.down*.29f));
                    }
                    if(ValleyWeather.Storm){
                        climate.AdvanceFlood(180);
                        validWeather&=river.rise>.9f&&river.rise<1.1f;
                        climate.AdvanceFlood(181);
                    }
                    var endTime=Time.realtimeSinceStartup+3;
                    do{yield return null;Aim();}while(Time.realtimeSinceStartup<endTime);
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Weather"+mode,null);
                    Debug.Log($"WEATHER {mode} fog={RenderSettings.fogDensity} rise={river.rise} current={river.Current(at)} flotsam={climate.FloatingCount} eye={cam.transform.position}");
                    if(!ValleyWeather.ClearSky){
                        Debug.Log($"WEATHER mist={climate.FogCount}");
                        validWeather&=climate.FogCount>0;
                    }
                    if(ValleyWeather.Storm){
                        validWeather&=river.rise>1.9f&&climate.FloatingCount>2&&river.Current(at).magnitude>1;
                        var facing=-RenderSettings.sun.transform.forward;
                        climate.Strike(Mathf.Atan2(facing.z,facing.x));
                        yield return null;Aim();yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Flash",null);
                        var rainCylinder=System.Array.Find(FindObjectsByType<ValleyFixture>(),f=>f.kind=="tank");
                        for(int n=0;n<3;n++)rainCylinder.ToyImpact(1.1f);
                        rainCylinder.ToyImpact(4.5f);
                        var (outlet,normalOut)=climate.Outlet;
                        var drainView=normalOut*1.27f+Vector3.Cross(normalOut,Vector3.up)*.47f+Vector3.up*.47f;
                        float until=Time.time+5.6f;
                        bool heard=false;
                        while(Time.time<until){
                            yield return null;
                            if(!heard && climate.ThunderPlaying)Debug.Log($"WEATHER recorded thunder after {Time.time-until+5.6f:F2}s");
                            heard|=climate.ThunderPlaying;
                            cam.transform.SetPositionAndRotation(outlet+drainView,Quaternion.LookRotation(-drainView-Vector3.up*.08f));
                        }
                        yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Drain",null);
                        int burning=0;
                        foreach(var obj in FindObjectsByType<ValleyFixture>())if(obj.Burning)burning++;
                        Debug.Log($"WEATHER drain={climate.DrainDrops} thunder={heard} burning={burning} trees={player.Facilities.ForestBurns} tankBroken={rainCylinder.Broken}");
                        var parts=FindObjectsByType<ValleyFixture>();
                        foreach(string vehicle in new[]{"Starex","Sonata","Room"}){
                            bool room=vehicle=="Room";
                            var car=room?null:System.Array.Find(parts,f=>f.kind=="carBody"&&f.name.StartsWith(vehicle));
                            var pos=room?outlet-normalOut*1.75f-Vector3.Cross(normalOut,Vector3.up)*1.6f+Vector3.up*1.32f:
                                car.transform.TransformPoint(vehicle=="Starex"?new Vector3(0,1.43f,-.35f):new Vector3(0,1.07f,0));
                            float stop=Time.time+1.65f;
                            while(Time.time<stop){
                                yield return null;
                                cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(room?normalOut:-car.transform.forward+car.transform.right*.22f));
                            }
                            yield return new WaitForEndOfFrame();
                            SaveIndexFrame(folder,"Rain"+vehicle,null);
                            validWeather &= room?climate.RoofVolume>.3f:climate.MetalVolume>.3f;
                            Debug.Log($"RAIN {vehicle} roof={climate.RoofVolume} metal={climate.MetalVolume}");
                        }
                        validWeather&=heard&&climate.DrainDrops>0&&burning==0&&player.Facilities.ForestBurns==0;
                    }
                }
                climate.SetSky(ValleyWeather.Sky.Fair);
                validWeather&=river.rise==0&&climate.FloatingCount==0;
                Debug.Log($"WEATHER pass={validWeather}");
                Application.Quit(validWeather?0:1);yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--eagle-ride-review")>=0){
                yield return ReviewEagleRide(folder);yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--pickup-review")>=0){
                yield return ReviewPickup(folder);yield break;
            }
            if(fieldReview){
                Debug.Log($"FIELD role={FieldUniform.Role} launched={launched} home={map.Home} live={player.BattleLive}");
                player.Mobilize();
                yield return new WaitForSecondsRealtime(2);
                if(map.Solo&&player.rivals[0]&&player.rivals[1]){
                    float gap=Vector3.Distance(player.rivals[0].Position,player.rivals[1].Position);
                    Debug.Log($"FIELD advance gap={gap} shots={player.rivals[0].Throws}/{player.rivals[1].Throws} car={player.Car!=null}");
                }
                yield return new WaitForSecondsRealtime(4);
                int friends=0,bears=0,rabbits=0;
                ValleyCharacterDemo bear=null,rabbit=null;
                foreach(var n in player.rivals)if(n&&!n.Fallen){
                    if(n.Rabbit){rabbits++;rabbit=n;}else{bears++;bear=n;}
                    if(player.Allied(n))friends++;
                }
                var valid=launched&&(!fieldCar||player.Car&&player.Car.Scout)&&!map.Active&&bear&&rabbit&&(map.Solo?friends==0:friends>=2);
                if(bear&&rabbit){
                    valid&=player.CanHit(bear,rabbit)&&player.CanHit(rabbit,bear)&&!player.CanHit(bear,bear);
                    valid&=player.CanHit(null,bear)==(FieldUniform.Role!=FieldRole.Bear)&&player.CanHit(null,rabbit)==(FieldUniform.Role!=FieldRole.Rabbit);
                    var ally=map.HomeRabbit?rabbit:bear;
                    if(!map.Solo)valid&=ally.Acquire(ally.Position)&&ally.opponent;
                }
                Debug.Log($"FIELD bears={bears} rabbits={rabbits} friends={friends} valid={valid}");
                player.GetComponent<ValleyYunmi>().ThirdPerson=true;
                yield return new WaitForSecondsRealtime(.5f);yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,"Team",null);
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--front-review")>=0){
                    player.GetComponent<ValleyYunmi>().ThirdPerson=false;player.rideTest=true;
                    player.GetComponent<ValleyWeather>().SetSky(ValleyWeather.Sky.Fair);
                    var scenes=player.world.transform.Find("Roads, buildings and structures");
                    foreach(var name in new[]{"Painted lotus rafter ends","Broad waterline granite","Eupgungam granite"}){
                        var t=scenes.Find(name);
                        var focus=t.position+Vector3.up*(name.StartsWith("Painted")?1.7f:name.StartsWith("Broad")?2.65f:.6f);
                        var eye=focus+t.rotation*(name.StartsWith("Painted")?new Vector3(0,.25f,-9):name.StartsWith("Broad")?new Vector3(-15,4,9):new Vector3(12,10,7));
                        for(int k=0;k<6;k++){
                            yield return null;
                            player.view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                        }
                        yield return new WaitForEndOfFrame();SaveIndexFrame(folder,name,null);
                    }
                    player.rideTest=false;Time.timeScale=3;
                    for(int k=0;k<8;k++){
                        yield return new WaitForSecondsRealtime(5);
                        int shots=0,cars=0,bikes=0,alive=0;
                        foreach(var unit in player.rivals)if(unit){
                            shots+=unit.Throws;
                            if(unit.Fallen)continue;
                            alive++;
                            if(unit.armor)cars++;
                            if(unit.patrolBike)bikes++;
                            if(k==0||k==7)Debug.Log($"UNIT {unit.name} at={unit.Position} goal={unit.raidGoal} car={unit.armor!=null} bike={unit.patrolBike!=null} shots={unit.Throws}");
                        }
                        Debug.Log($"FRONT time={Time.time} active={alive} seats={cars} riding={bikes} shots={shots}");
                    }
                    var rock=GameObject.Find("Flag granite").GetComponent<MeshCollider>();
                    var original=rock.sharedMesh;
                    player.Facilities.BreachImpact(rock,rock.bounds.center,Vector3.forward,6);
                    var markerCar=FindAnyObjectByType<ValleyHouseArmor>();
                    if(markerCar)player.ArmorContact(markerCar,2);
                    Debug.Log($"GARAGE rock={rock.sharedMesh!=original||!rock.enabled} marker={player.armorImpact}");
                    yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"ArmorMarker",null);
                    Application.Quit(valid?0:1);yield break;
                }
                // Exercise the normal patrol and projectile loop on an unobstructed lane.
                if(player.Car)player.Car.Release();
                player.ClearFieldReview();player.valleyPopulation=2;
                // Combat now starts during setup. A stationary observer can die before this separate fixture.
                if(player.Health<=0||player.Rewinding)player.RespawnAt(player.transform.position,0,0);
                foreach(var car in FindObjectsByType<ValleyHouseArmor>())car.gameObject.SetActive(false);
                bool lane=false;
                foreach(var post in player.stations){
                    if(map.Restricted(post,true)||map.Restricted(post,false)||(post-player.transform.position).sqrMagnitude<60*60)continue;
                    if(!map.FindSpawn(post,out var a)||!map.FindSpawn(post+Vector3.forward*9,out var b))continue;
                    if(Mathf.Abs(a.y-b.y)>1||Vector3.Distance(a,b)<6||Physics.Linecast(a+Vector3.up,b+Vector3.up))continue;
                    for(int k=0;k<2;k++){
                        var duelist=player.rivals[k]=player.Facilities.CreateAnimationDemo();
                        duelist.BeginPatrol(k==0?a:b,k==1,player.transform,1);
                        duelist.ArmForMatch();duelist.Dispatch(k==0?a:b,1);
                    }
                    lane=true;break;
                }
                bear=player.rivals[0];rabbit=player.rivals[1];
                if(lane){
                    yield return new WaitForSecondsRealtime(1);
                    var focus=(bear.Position+rabbit.Position)*.5f+Vector3.up;
                    if(map.FindSpawn(focus+Vector3.right*14,out var observer)){
                        player.Warp(observer,Quaternion.LookRotation(focus-observer).eulerAngles.y,0);
                        yield return new WaitForSecondsRealtime(.32f);
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,"Contact",null);
                    }
                    float end=Time.realtimeSinceStartup+9;
                    while(Time.realtimeSinceStartup<end&&bear&&rabbit&&(bear.Health+ rabbit.Health>=200||bear.Throws==0||rabbit.Throws==0))yield return null;
                    Debug.Log($"FIELD duel shots={bear.Throws}/{rabbit.Throws} health={bear.Health}/{rabbit.Health}");
                    valid&=bear.Throws>0&&rabbit.Throws>0&&bear.Health+rabbit.Health<200;
                }
                Application.Quit(valid&&lane?0:1);yield break;
            }
            if(stockReview){
                pass&=launched&&!map.Active&&player.Car&&player.Car.Scout&&player.AvailableCombat(hq)==4;
                if(!player.Car){Debug.LogError("STOCK no vehicle");Application.Quit(1);yield break;}
                var depotOther=map.EnemyHome;
                var originPoint=player.Car.transform.position;
                ValleyHouseArmor lastCar=null;
                var preset=new HouseKit();
                for(int k=1;k<=4;k++){
                    var testPad=originPoint+Vector3.right*(12*k);
                    var driver=player.Facilities.CreateAnimationDemo();
                    driver.BeginPatrol(testPad,map.HomeRabbit,player.transform,1);
                    driver.enabled=false;
                    if(k%2==1)preset.ScoutSet(3);else preset.Preset(2);
                    lastCar=player.IssueCombat(hq,testPad,Vector3.forward,preset,driver);
                    pass&=lastCar&&player.AvailableCombat(hq)==4-k;
                }
                pass&=!player.IssueCombat(hq,originPoint,Vector3.forward,preset)
                    &&player.AvailableCombat(depotOther)==5&&player.AvailableCycles(hq)==5;
                for(int k=0;k<5;k++)
                    pass&=player.IssueCycle(hq,originPoint+Vector3.back*(7+k*3),Vector3.forward,false)!=null;
                pass&=player.AvailableCycles(hq)==0&&!player.IssueCycle(hq,originPoint,Vector3.forward,false)
                    &&player.AvailableCombat(hq)==0&&player.AvailableCycles(depotOther)==5;
                Debug.Log($"STOCK {hq} cars={player.AvailableCombat(hq)} bikes={player.AvailableCycles(hq)} other={player.AvailableCombat(depotOther)}/{player.AvailableCycles(depotOther)} pass={pass}");
                if(lastCar){
                    lastCar.Release();
                    player.FleetTick(1);
                    pass&=player.AvailableCombat(hq)==0;
                    lastCar.Damage(150);
                    player.FleetTick(59);
                    pass&=player.AvailableCombat(hq)==0;
                    player.FleetTick(1);
                    pass&=player.AvailableCombat(hq)==1&&player.AvailableCycles(hq)==0;
                }else pass=false;
                Debug.Log($"STOCK refill={player.AvailableCombat(hq)} pass={pass}");
                Application.Quit(pass?0:1);yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--breach-review")>=0){yield return ReviewBreach(folder);yield break;}
            if(scoutReview){yield return ReviewScout(folder);yield break;}
            if(houseReview){
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--mix-review")>=0)yield return CheckMix(folder,player.Car);
                else if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--slopes-review")>=0)yield return CheckInclines(folder,player.Car);
                else yield return ReviewHouse(folder);
                yield break;
            }
            if(armsReview){yield return ReviewFieldArms(folder);yield break;}
            if(eagleReview){yield return ReviewEagle(folder);yield break;}
            if(windowReview){yield return ReviewWindow(folder);yield break;}
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--fire-review")>=0){
                yield return ReviewForestFire(folder);
                yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--ride-review")>=0){
                yield return ReviewRide(folder);
                yield break;
            }
            if(routeReview){
                bool impactReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--impact-review")>=0;
                if(impactReview){
                    player.HitByBlast(player.transform.position-view.transform.forward*3,.3f,false,1);
                    float downAt=Time.time;
                    bool fell=player.BicycleFall;
                    while(player.BicycleFall&&Time.time-downAt<13)yield return null;
                    Debug.Log($"IMPACT fell={fell} up={!player.BicycleFall} seconds={Time.time-downAt:F2}");
                    player.ReviewEndurance();
                    foreach(var axis in new[]{Vector3.right,Vector3.forward,Vector3.left,-Vector3.forward, new Vector3(1,1,1)}){
                        player.TakeToyHit(3,null,view.transform.TransformDirection(axis));
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,"Hit"+player.Health,null);
                        yield return new WaitForSeconds(.55f);
                    }
                }
                player.Encounters(26);
                int originalRiders=0;
                var units=new System.Collections.Generic.List<(ValleyCharacterDemo npc,ValleyBicycle cycle,Vector3 start,Vector3 goal)>();
                foreach(var n in player.rivals)if(n&&n.raidGoal.HasValue)
                    units.Add((n,n.patrolBike,n.Position,n.raidGoal.Value));
                foreach(var entry in units)if(entry.cycle)originalRiders++;
                float until=Time.time+12;
                while(Time.time<until)yield return null;
                // Put a live opponent on a clear stretch ahead of a moving rider.
                ValleyCharacterDemo leadRider=null;
                foreach(var u in units){
                    if(!u.npc||!u.npc.patrolBike||u.npc.Fallen)continue;
                    var bike=u.npc.patrolBike;
                    var front=Vector3.ProjectOnPlane(bike.Forward,Vector3.up).normalized;
                    for(int j=0;j<9;j++){
                        var dir=Quaternion.AngleAxis((j%2==0?1:-1)*((j+1)/2)*10,Vector3.up)*front;
                        if(!u.npc.GroundBelow(u.npc.Position+dir*24+Vector3.up*9,18,out var ground)||
                            ground.normal.y<.8f||player.world.Map.RiverAbove(ground.point)||
                            Physics.Linecast(u.npc.Position+Vector3.up*1.24f,ground.point+Vector3.up,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                        leadRider=u.npc;
                        player.Warp(ground.point,Quaternion.LookRotation(-dir).eulerAngles.y,0);
                        Physics.SyncTransforms();break;
                    }
                    if(leadRider)break;
                }
                if(leadRider){
                    until=Time.time+2;
                    while(Time.time<until)yield return null;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Approach",null);
                }
                int riding=0,hits=0,falls=0,walkers=0,scans=0,combat=0,progressing=0;
                foreach(var u in units){
                    var n=u.npc;
                    if(!n){falls++;continue;}
                    combat+=n.CombatScans;
                    var distance=Vector3.Distance(u.start,n.Position);
                    var advance=Vector3.Distance(u.start,u.goal)-Vector3.Distance(n.Position,u.goal);
                    if(u.cycle){
                        if(advance>5)progressing++;
                        hits+=u.cycle.HardContacts;
                        if(n.patrolBike)riding++;
                        scans+=n.LaneScans;
                    }else if(advance>5)walkers++;
                    if(n.Fallen)falls++;
                    Debug.Log($"ROUTE {n.name} bike={u.cycle!=null} travel={distance:F1} gain={advance:F1} scans={n.LaneScans} avoids={n.Avoided} contacts={u.cycle?.HardContacts} mounted={n.patrolBike!=null} plans={n.Plans} cuts={n.Shortcuts} dodges={n.FootDetours} fallen={n.Fallen}");
                }
                bool ok=units.Count>=7&&originalRiders>=2&&scans>0&&riding*2>=originalRiders&&
                    progressing*2>=originalRiders&&walkers>=2&&falls==0&&hits<originalRiders&&combat>0;
                Debug.Log($"ROUTE result {hq} originalRiders={originalRiders} mounted={riding} hits={hits} falls={falls} walkers={walkers} combat={combat} ok={ok}");
                if(impactReview){
                    double last=Time.realtimeSinceStartupAsDouble,peak=0;
                    int slowFrames=0,count=0;
                    until=Time.time+90;
                    while(Time.time<until&&player.Health>0){
                        player.ReviewEndurance();
                        yield return null;
                        double now=Time.realtimeSinceStartupAsDouble;
                        double gap=(now-last)*1000;
                        count++;
                        if(gap>100){
                            slowFrames++;
                            Debug.Log($"IMPACT gap={gap:F1} frame={Time.frameCount}");
                        }
                        peak=System.Math.Max(peak,gap);
                        last=now;
                    }
                    int shots=0;
                    foreach(var enemy in player.rivals)if(enemy)shots+=enemy.Throws;
                    Debug.Log($"IMPACT frames={count} peak={peak:F1} over100={slowFrames} shots={shots} hp={player.Health}");
                }
                File.WriteAllText(Path.Combine(folder,"index.txt"),ok?"PASS":"FAIL");
                Application.Quit(ok?0:1);yield break;
            }
            SaveIndexFrame(folder,"Arrival",null);
            Debug.Log($"DEPLOY setup={pass} launched={launched} chase={chase} bike={player.Bicycle} SW={player.AvailableCycles("SW HQ")} NE={player.AvailableCycles("NE HQ")}");
            pass&=launched&&chase&&!map.Active&&player.Bicycle&&!player.GetComponent<ValleyYunmi>().ThirdPerson&&player.AvailableCycles(hq)==4;
            pass&=map.Home==hq&&map.CanSpawn(hq)&&!map.CanSpawn(map.EnemyHome)&&map.CanSpawn(map.EnemyHome,true);
            // Isolate the exhaust visually without detonating a projectile on the route.
            var sample=new GameObject("Exhaust review").AddComponent<Projectile_RocketFlagCase>();
            sample.enabled=false;
            sample.transform.SetPositionAndRotation(view.transform.TransformPoint(-1,.05f,2.3f),view.transform.rotation);
            sample.Launch(player,Vector3.forward*10,1,1,0,0,0);
            for(int n=0;n<8;n++){
                sample.transform.position=view.transform.TransformPoint(-1+n*.32f,.05f+n*.08f,2.3f+n*.45f);
                yield return null;
            }
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Exhaust",null);
            Destroy(sample.gameObject);
            float gain=player.mouseGain;
            float before=player.BikeLook;
            player.mouseGain=.5f;
            player.Step(.016f,new ValleyPlayer.Controls{look=Vector2.right});
            float slow=Mathf.DeltaAngle(before,player.BikeLook);
            before=player.BikeLook;
            player.mouseGain=2;
            player.Step(.016f,new ValleyPlayer.Controls{look=Vector2.right});
            float fast=Mathf.DeltaAngle(before,player.BikeLook);
            player.mouseGain=gain;
            pass&=slow>0&&Mathf.Abs(fast-4*slow)<.001f;
            Debug.Log($"LOOK slow={slow} fast={fast}");
            player.mouseGain=1;
            for(int j=0;j<3;j++)player.Step(.016f,new ValleyPlayer.Controls{look=Vector2.right*40});
            float side=player.BikeLook;
            player.Step(.016f,new ValleyPlayer.Controls{rearView=true,look=Vector2.right*40});
            float rear=Vector3.Dot(player.view.transform.forward,player.transform.forward);
            pass&=side==90&&player.BikeLook==90&&rear<0;
            Debug.Log($"GUARD side={side} rear={rear}");
            player.Step(.016f,new ValleyPlayer.Controls{look=Vector2.left*40});
            player.Step(.016f,new ValleyPlayer.Controls{look=Vector2.left*(player.BikeLook/2.14f)});
            player.mouseGain=gain;
            // Isolate detection from terrain occlusion with a clear approach above the HQ.
            var scout=player.Facilities.CreateAnimationDemo();
            Physics.SyncTransforms();
            var contact=player.transform.position;
            for(int i=0;i<36;i++){
                contact=player.transform.position+Quaternion.Euler(0,10*i,0)*Vector3.left*65+Vector3.up*28;
                if(!Physics.Linecast(contact+Vector3.up*1.24f,player.GameCentre,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    hit.collider.GetComponentInParent<ValleyPlayer>()==player||
                    player.Bicycle&&hit.collider.GetComponentInParent<ValleyBicycle>()==player.Bicycle)break;
            }
            scout.BeginPatrol(contact,false,player.transform,1);
            scout.enabled=false;scout.ArmForMatch();scout.Dispatch(contact,0);
            Physics.SyncTransforms();
            for(int tick=0;tick<36&&scout.Throws==0;tick++){
                scout.AdvancePatrol(.02f);
                if(tick==0)Debug.Log($"CONTACT first={scout.State} sight={scout.ReviewReport(player.transform.position)} swimming={scout.Swimming}");
            }
            int fired=scout.Throws;
            scout.AdvancePatrol(.02f);
            Debug.Log($"CONTACT range={Vector3.Distance(contact,player.transform.position)} fired={fired} next={scout.State}");
            pass&=fired>0&&scout.State==ValleyCharacterDemo.MatchState.Chase;
            pass&=scout.ReviewGuardEquipment();
            scout.gameObject.SetActive(false);Destroy(scout.gameObject);
            var reserve=player.AvailableCycles(map.EnemyHome);
            var testSite=player.ReservePoint(map.EnemyHome);
            var testBike=player.IssueCycle(map.EnemyHome,testSite,Vector3.forward,true);
            if(testBike){
                player.FleetTick(119);
                pass&=testBike.CanRide;
                player.FleetTick(1);
                pass&=!testBike.CanRide;
                Debug.Log($"GUARD expiry={!testBike.CanRide} occupied={player.Bicycle&&player.Bicycle.CanRide}");
                player.FleetTick(59);
                pass&=player.AvailableCycles(map.EnemyHome)==reserve-1;
                player.FleetTick(1);
                pass&=player.AvailableCycles(map.EnemyHome)==reserve;
            }else pass=false;
            Debug.Log($"RESERVE {reserve} after 60s {player.AvailableCycles(map.EnemyHome)} verified={pass}");
            player.Encounters(26);
            var goals=new System.Collections.Generic.HashSet<Vector3>();
            int riders=0;
            foreach(var n in player.rivals)if(n&&n.raidGoal.HasValue){
                goals.Add(n.raidGoal.Value);
                if(n.patrolBike)riders++;
            }
            foreach(var n in player.rivals)if(n&&n.patrolBike)
                pass&=Vector3.Dot(n.patrolBike.Forward,map.Frontline(n.patrolBike.transform.position))>.9f;
            var actor=new GameObject("Capture probe").transform;
            actor.position=map.MarkerFor("A");
            map.SetParticipant(actor,false,true);
            map.Advance(35);
            int response=0,lead=0;
            foreach(var n in player.rivals)if(n&&n.retake&&n.raidGoal==actor.position){
                response++;if(n.patrolBike)lead++;
            }
            Debug.Log($"RAID goals={goals.Count} riders={riders} response={response} lead={lead} home={hq}");
            pass&=goals.Count==5&&riders>=2&&response>=6&&lead==riders&&map.CanSpawn("A");
            map.SetParticipant(actor,true,true);
            map.Advance(35);
            pass&=!map.Retaking&&map.CanSpawn("A",true);
            map.SetParticipant(actor,true,false);Destroy(actor.gameObject);
            var flagsBefore=new (int owner,float balance)[5];
            for(int i=0;i<5;i++){
                var flag=map.Score("ABCDE"[i].ToString());
                flagsBefore[i]=(flag.owner,flag.balance);
                flag.balance=flag.owner=-1;
            }
            map.OrderRaids();
            var roles=new System.Collections.Generic.HashSet<int>();
            foreach(var n in player.rivals)if(n&&n.GuardSlot>=0)roles.Add(n.GuardSlot);
            pass&=map.Secured&&roles.Count>=7;
            map.Score("C").Step(true,false,1);
            map.OrderRaids();
            pass&=!map.Secured;
            foreach(var n in player.rivals)if(n)pass&=n.GuardSlot<0;
            Debug.Log($"GUARD roles={roles.Count} resumed={!map.Secured} pass={pass}");
            for(int i=0;i<5;i++){
                var flag=map.Score("ABCDE"[i].ToString());
                (flag.owner,flag.balance)=flagsBefore[i];
            }
            map.OrderRaids();
            var point=map.Score("A");
            point.balance=point.owner=0;
            pass&=!map.CanSpawn("A");
            point.Step(true,false,1);pass&=map.CanSpawn("A");
            point.Step(false,true,1);pass&=!map.CanSpawn("A");
            point.Step(false,true,1);pass&=!map.CanSpawn("A")&&map.CanSpawn("A",true);
            map.Score("C").Step(true,false,1);
            if(player.Bicycle&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--cycle-life")>=0){
                player.enabled=false;
                foreach(var rider in player.rivals){
                    if(!rider||!rider.patrolBike)continue;
                    var fallen=rider.patrolBike;
                    rider.enabled=false;
                    fallen.Body.rotation*=Quaternion.Euler(0,0,88);
                    Physics.SyncTransforms();
                    bool staged=rider.RecoverCycle(.02f,rider.Position)&&!fallen.Pilot;
                    for(int k=0;k<100&&rider.tow;k++){
                        yield return new WaitForFixedUpdate();
                        rider.AdvancePatrol(.02f);
                    }
                    bool upright=staged&&!rider.tow&&fallen.Pilot==rider&&fallen.transform.up.y>.96f;
                    Debug.Log($"CYCLE51 npcLift={upright} staged={staged} end={fallen.transform.up.y}");
                    pass&=upright;
                    bool parkedOK=upright&&rider.ReviewParking(player);
                    Debug.Log($"OWNER NPC return={parkedOK} owner={fallen.Owner}");
                    pass&=parkedOK;
                    if(rimReview){
                        bool rolledNPC=parkedOK&&rider.ReviewRollingExit();
                        Debug.Log($"RIM NPC moving mount and roll={rolledNPC}");
                        pass&=rolledNPC;
                    }
                    rider.enabled=true;
                    break;
                }
                var bike=player.Bicycle;
                float alignment=Vector3.Dot(bike.Forward,map.Frontline(bike.transform.position));
                bool facing=alignment>0;

                pass&=facing;
                bike.Body.constraints=RigidbodyConstraints.FreezeAll;
                var avatar=player.GetComponent<ValleyYunmi>();
                avatar.ThirdPerson=true;
                player.FireDamage(5);
                for(int i=0;i<46;i++)player.Step(.04f,new ValleyPlayer.Controls{slot=i==0?2:0});
                yield return null;
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,"Mounted",null);
                var hand=player.hands.CurrentLeft.frame;
                float gap=Vector3.Distance(hand.position,player.Equipment.MainHand.Point);
                var palm=player.hands.CurrentLeft.PalmContact;
                var sideCam=new GameObject("Mounted grip review").AddComponent<Camera>();
                sideCam.CopyFrom(view);sideCam.enabled=false;
                var gripTarget=RenderTexture.GetTemporary(960,720,24);
                sideCam.targetTexture=gripTarget;
                var look=hand.position+player.transform.forward*.05f;
                var angle=player.transform.right+player.transform.forward*.32f-Vector3.up*.2f;
                sideCam.transform.SetPositionAndRotation(look-angle*.84f,Quaternion.LookRotation(angle));
                sideCam.Render();
                SaveIndexFrame(folder,"Grip",gripTarget);
                sideCam.targetTexture=null;RenderTexture.ReleaseTemporary(gripTarget);Destroy(sideCam.gameObject);
                Debug.Log($"CYCLE51 palm={Vector3.Distance(palm,player.Equipment.Grip)} hand={view.WorldToScreenPoint(hand.position)}");
                bool held=hand.gameObject.activeInHierarchy&&player.CycleWeapon&&gap<.2f;
                pass&=held&&player.Health==95;
                for(int i=0;i<95;i++)player.Step(.04f,default);
                pass&=player.Health==100;
                Debug.Log($"CYCLE51 heading={alignment} facing={facing} held={held} wristGrip={gap} hp={player.Health} pass={pass}");
                player.ReviewTip();
                avatar.ThirdPerson=false;
                player.Step(.02f,default);
                var aimBike=Quaternion.LookRotation(bike.FrameCentre-view.transform.position);
                var priorOwner=System.Array.Find(player.rivals,n=>n&&n.Health>0);
                pass&=priorOwner&&bike.Register(priorOwner);
                player.Warp(player.transform.position,aimBike.eulerAngles.y,aimBike.eulerAngles.x);
                player.Step(.02f,new ValleyPlayer.Controls{interact=true});
                player.FleetTick(121);
                bool registered=bike.Owner==player&&bike.CanRide;
                Debug.Log($"OWNER player={registered} prompt={player.Prompt} aim={aimBike.eulerAngles} eye={view.transform.position} frame={bike.FrameCentre}");
                pass&=registered;
                yield return null;
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,"Owner",null);
                player.Step(.02f,new ValleyPlayer.Controls{range=true});
                bool delayed=player.lifting==bike&&!player.Bicycle;
                for(int i=0;i<19;i++)player.Step(.02f,default);
                float middle=bike.transform.up.y;
                yield return null;
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,"Raising",null);
                for(int i=0;i<23;i++)player.Step(.02f,default);
                bool raised=delayed&&middle>0&&middle<.99f&&player.Bicycle==bike&&bike.transform.up.y>.95f;
                pass&=raised;
                Debug.Log($"CYCLE51 lift={raised} delayed={delayed} middle={middle} end={bike.transform.up.y}");
                if(rimReview&&player.Bicycle){
                    player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up});
                    yield return new WaitForFixedUpdate();
                    Debug.Log($"RIM push torque={bike.DriveTorque} age={bike.MountAge} ready={bike.Ready}");
                    pass&=bike.DriveTorque>0;
                    for(int k=0;k<36;k++){
                        yield return new WaitForFixedUpdate();
                        player.Step(.02f,default);
                    }
                    bike.Body.linearVelocity=bike.Forward*5;
                    player.Step(.02f,new ValleyPlayer.Controls{range=true});
                    var rolled=player.BicycleFall&&!player.Bicycle;
                    float began=Time.time;
                    for(int k=0;k<165&&player.BicycleFall;k++){
                        yield return new WaitForFixedUpdate();
                        player.Step(.02f,default);
                        if(k==9){yield return new WaitForEndOfFrame();SaveIndexFrame(folder,"Roll",null);}
                    }
                    Debug.Log($"RIM roll={rolled} recovered={!player.BicycleFall} seconds={Time.time-began}");
                    pass&=rolled&&!player.BicycleFall;
                    if(!player.BicycleFall&&!player.Bicycle){
                        var spot=player.transform.position+player.transform.right*.62f;
                        var heading=Quaternion.LookRotation(-player.transform.forward);
                        bike.transform.SetPositionAndRotation(spot,heading);
                        bike.Body.position=spot;bike.Body.rotation=heading;
                        bike.Body.angularVelocity=Vector3.zero;
                        bike.Body.linearVelocity=bike.Forward*4;
                        Physics.SyncTransforms();
                        avatar.ThirdPerson=true;
                        player.Step(.02f,new ValleyPlayer.Controls{range=true});
                        bool caught=player.Bicycle==bike&&bike.CatchSpeed>3;
                        for(int k=0;k<32&&player.Bicycle;k++){
                            yield return new WaitForFixedUpdate();
                            player.Step(.02f,default);
                            if(k==6||k==13||k==25){
                                yield return new WaitForEndOfFrame();
                                SaveIndexFrame(folder,"Catch"+k,null);
                            }
                        }
                        Debug.Log($"RIM catch={caught} ready={bike.Ready} rider={player.Bicycle==bike}");
                        pass&=caught&&bike.Ready&&player.Bicycle==bike;
                    }
                }
                if(player.Bicycle)player.ReviewTip();
                player.Equipment.Replenish();
                int extra=player.Equipment.Total;
                player.RespawnAt(player.transform.position,0,0);
                Debug.Log($"CYCLE51 ammo={extra} reset={player.Equipment.Total} selected={player.Equipment.Selected}");
                pass&=extra>player.Equipment.Total&&player.Equipment.Ammo==player.Equipment.Capacity;
                avatar.ThirdPerson=false;
                var saved=view.transform.position;var turn=view.transform.rotation;
                view.transform.SetPositionAndRotation(new Vector3(-290,5,-377),Quaternion.LookRotation(new Vector3(-40,-7,-21)));
                yield return null;
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,"Shore",null);
                if(rimReview){
                    int n=0;
                    var shed=player.world.transform.Find("Roads, buildings and structures/C hillside sheds").GetComponent<Renderer>().bounds;
                    Debug.Log($"RIM sheds={shed}");
                    foreach(var pos in new[]{new Vector3(512,470,-90),new Vector3(-710,470,-90),new Vector3(-90,470,570),new Vector3(-90,470,-750),shed.center+new Vector3(12,10,0)}){
                        view.transform.SetPositionAndRotation(pos,n==4?Quaternion.LookRotation(new Vector3(-12,-8,0)):Quaternion.Euler(90,0,0));
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,"Edge"+n++,null);
                        if(n==5){
                            for(int j=0;j<12;j++){
                                view.transform.position+=Vector3.forward*.08f;
                                yield return new WaitForEndOfFrame();
                                if(j==5||j==11)SaveIndexFrame(folder,"Roof"+j,null);
                            }
                        }
                    }
                }
                view.transform.SetPositionAndRotation(saved,turn);
                if(rimReview){
                    var attacker=player.Facilities.CreateAnimationDemo();
                    attacker.name="BEAR PATROL";
                    attacker.BeginPatrol(player.transform.position+player.transform.forward*5,false,player.transform,1);
                    attacker.ArmForMatch();
                    yield return null;
                    player.RunOver(attacker,player.transform.position-player.transform.forward,8);
                    float downAt=Time.time;
                    for(int k=0;k<100&&!player.Rewinding;k++){
                        yield return new WaitForFixedUpdate();
                        player.Step(.02f,default);
                    }
                    bool focused=player.Rewinding&&attacker&&player.killer==attacker&&
                        Vector3.Distance(view.transform.position,attacker.Position)<5;
                    Debug.Log($"RIM death camera={focused} elapsed={Time.time-downAt}");
                    pass&=focused&&Time.time-downAt>=.38f&&Time.time-downAt<1.65f;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Death",null);
                    Destroy(attacker.gameObject);
                    player.RespawnAt(player.transform.position,0,0);
                }
                player.enabled=true;
            }
            map.ReturnAfterDeath();map.Advance(5);
            pass&=!map.Choose("A",false)&&!map.Choose("B",false)&&!map.Choose(map.EnemyHome,true)
                &&!map.Choose(map.EnemyHome,false)&&map.Choose(hq,true)&&map.Choose("C",false);
            yield return null;
            yield return new WaitForEndOfFrame();
            pass&=map.PickCycle(map.CycleCenter(hq))&&!map.PickCycle(map.CycleCenter(map.EnemyHome));
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Respawn",null);
            IndexFit.Clothes[10]=2;
            pass&=IndexFit.ArmoredHit(20)==12;
            var doll=new GameObject("Check fall").AddComponent<ValleyRiderRagdoll>();
            doll.Begin(player,null,Vector3.zero);
            bool tank=false,cap=false,shirt=false;
            var block=new MaterialPropertyBlock();
            foreach(var r in doll.GetComponentsInChildren<Renderer>(true)){
                if(r.name=="Najin shirt"){
                    r.GetPropertyBlock(block);
                    shirt=block.GetColor("_BaseColor")==IndexFit.Paint[4];
                }
                if(r.name=="Index 3"&&r.enabled)cap=true;
                if(r is SkinnedMeshRenderer skin){
                    int morph=skin.sharedMesh.GetBlendShapeIndex("Uncovered shoulder");
                    if(morph>=0&&skin.GetBlendShapeWeight(morph)>99)tank=true;
                }
            }
            Debug.Log($"FALL shirt={shirt} tank={tank} cap={cap} prior={pass}");
            pass&=tank&&cap&&shirt;
            Destroy(doll.gameObject);

            var probe=player.Facilities.CreateAnimationDemo();
            probe.BeginPatrol(player.transform.position+Vector3.up*6,false,player.transform,1);
            probe.ArmForMatch();
            var target=probe.GetComponentInChildren<CapsuleCollider>();
            for(int i=1;i<=3;i++){
                probe.ToyContact(probe.Position+Vector3.up*1.75f,Vector3.forward,50,target);
                Debug.Log($"HEAD hit={i} health={probe.Health}");
                pass&=probe.Health==Mathf.Max(0,100-38*i);
            }
            Destroy(probe.gameObject);
            var torso=player.Facilities.CreateAnimationDemo();
            torso.BeginPatrol(player.transform.position+Vector3.up*10,false,player.transform,1);
            torso.ArmForMatch();
            for(int i=1;i<=6;i++){
                torso.ToyContact(torso.Position+Vector3.up*1.2f,Vector3.forward,50);
                pass&=torso.Health==Mathf.Max(0,100-18*i);
            }
            Debug.Log($"TORSO health={torso.Health} prior={pass}");
            torso.RecoverHealth(.1f);
            pass&=torso.Health==0;
            Destroy(torso.gameObject);
            var medic=player.Facilities.CreateAnimationDemo();
            medic.BeginPatrol(player.transform.position+Vector3.up*10,false,player.transform,1);
            medic.ReactToImpact(medic.Position,Vector3.forward,1);
            for(int i=0;i<150;i++)medic.RecoverHealth(.02f);
            pass&=medic.Health==92;
            for(int i=0;i<160;i++)medic.RecoverHealth(.02f);
            pass&=medic.Health==100;
            Debug.Log($"CYCLE51 npcHP={medic.Health} pass={pass}");
            Destroy(medic.gameObject);
            var armor=new SchoolLook{helmet=1};
            armor.Reset();
            pass&=armor.Reduce(0,38)<38&&armor.Reduce(1,18)==18;
            var rocket=new GameObject("Smoke test").AddComponent<Projectile_RocketFlagCase>();
            rocket.transform.position=player.transform.position+Vector3.up*10;
            rocket.Launch(player,Vector3.forward*10,1,1,0,0,0);
            var particles=rocket.GetComponentInChildren<ParticleSystem>();
            var smoke=particles.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            pass&=smoke.shader==Resources.Load<Shader>("ValleyEffects/Atmosphere")&&smoke.shader.isSupported
                &&smoke.GetFloat("_Mode")==2&&particles.main.startColor.colorMin.g>.5f;
            Debug.Log($"SMOKE {smoke.shader.name} supported={smoke.shader.isSupported} final={pass}");
            Destroy(rocket.gameObject);
            File.WriteAllText(Path.Combine(folder,"index.txt"),pass?"PASS":"FAIL");
            Application.Quit(pass?0:1);
        }
        bool fitVerified;
        IEnumerator ReviewFit(string folder){
            var cam=preview.camera;var root=preview.root;
            void Focus(Vector3 eye,Vector3 target,float halfHeight){
                cam.orthographicSize=halfHeight;
                cam.transform.position=root.TransformPoint(eye);
                cam.transform.LookAt(root.TransformPoint(target));
            }
            bool CheckDyes(int shoe,int sock){
                int shoes=0,cuffs=0;
                var block=new MaterialPropertyBlock();
                foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    var name=r.transform.parent.name;
                    if(name.StartsWith("Najin sleeve_")&&r.sharedMesh.vertexCount==840)cuffs++;
                    if(!name.StartsWith("Najin shoe_"))continue;
                    if(r.sharedMesh.subMeshCount!=2)return false;
                    for(int i=0;i<2;i++){
                        r.GetPropertyBlock(block,i);
                        var expected=IndexFit.Paint[i==0?shoe:sock]*(i==0?1.6f:1.06f);
                        if(block.GetColor("_BaseColor")!=expected||r.sharedMesh.GetIndexCount(i)==0)return false;
                    }
                    shoes++;
                }
                return cuffs==2&&shoes==2;
            }
            IndexFit.Clothes[7]=1;IndexFit.Clothes[8]=3;
            preview.Dress();
            Focus(new(.64f,.37f,.75f),new(0,.125f,.09f),.28f);
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Footwear",preview.image);
            fitVerified=CheckDyes(1,3);
            IndexFit.Clothes[8]=4;
            preview.Dress();
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"SocksOnly",preview.image);
            fitVerified&=CheckDyes(1,4);
            IndexFit.Clothes[7]=2;
            preview.Dress();
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Footwear2",preview.image);
            fitVerified&=CheckDyes(2,4);
            Focus(new(-.46f,.68f,.26f),new(-.128f,1.123f,.023f),.133f);
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Cuff",preview.image);
            Focus(new(-.45f,1.01f,.33f),new(-.12f,1.135f,.02f),.17f);
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Sleeve",preview.image);
            var original=player.GetComponentInChildren<ValleyFlagCase>(true).Root;
            var sample=Instantiate(original,root,false);
            sample.SetLocalPositionAndRotation(Vector3.up*3,Quaternion.identity);
            sample.localScale=Vector3.one;
            sample.gameObject.SetActive(true);
            foreach(var t in sample.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;
            sample.Find("Lid").gameObject.SetActive(false);
            var round=sample.Find("Fictional rocket");round.gameObject.SetActive(true);
            round.localPosition=new(0,0,-.094f);
            cam.orthographic=false;cam.fieldOfView=36;cam.nearClipPlane=.01f;
            Focus(new(.035f,3.033f,.94f),new(0,3,.4f),.18f);
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Loaded",preview.image);
            round.gameObject.SetActive(false);
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Empty",preview.image);
            round.gameObject.SetActive(true);
            round.localPosition=new(0,3,0);round.localRotation=Quaternion.Euler(0,48,0);
            Focus(new(0,6,2.2f),new(0,6,0),.6f);
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Rocket",preview.image);
            fitVerified&=sample.Find("Side liner")&&sample.Find("Inner rim")&&round.Find("Nose")&&round.Find("Tail");
            Debug.Log($"FIT independent dyes, cuff returns and case parts verified={fitVerified}");
        }
        static void SaveIndexFrame(string folder,string name,RenderTexture target){
            var old=RenderTexture.active;
            RenderTexture.active=target;
            Texture2D shot;
            if(target){
                shot=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                shot.Apply();
            }else shot=ScreenCapture.CaptureScreenshotAsTexture();
            RenderTexture.active=old;
            if(!shot)return;
            File.WriteAllBytes(Path.Combine(folder,name+".png"),shot.EncodeToPNG());
            Destroy(shot);
        }
    }
    // Opt-in listener tap for --mix-review. No microphone, system volume changes or files during regular play.
    internal sealed class ValleyMixTap : MonoBehaviour {
        float[] samples;
        int rate,channels;
        internal volatile int written;
        internal void StartTap(){
            rate=AudioSettings.outputSampleRate;
            samples=new float[rate*24*2];
        }
        void OnAudioFilterRead(float[] input,int count){
            var dst=samples;if(dst==null)return;
            channels=count;
            int size=System.Math.Min(input.Length,dst.Length-written);
            System.Array.Copy(input,0,dst,written,size);written+=size;
        }
        internal void Flush(string filename){
            int n=written;
            if(n==0)return;
            using var w=new BinaryWriter(File.Create(filename));
            w.Write(0x46464952);w.Write(36+n*2);w.Write(0x45564157);w.Write(0x20746D66);w.Write(16);
            w.Write((short)1);w.Write((short)channels);w.Write(rate);w.Write(rate*channels*2);
            w.Write((short)(channels*2));w.Write((short)16);w.Write(0x61746164);w.Write(n*2);
            for(int i=0;i<n;i++)w.Write((short)Mathf.Clamp(samples[i]*32767,-32768,32767));
        }
    }
    public sealed partial class ValleyTape {
        IEnumerator CheckMix(string folder,ValleyHouseArmor vehicle){
            vehicle.Release();vehicle.gameObject.SetActive(false);
            player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            player.GetComponent<ValleyWeather>().SetSky(ValleyWeather.Sky.Fair);
            var map=player.world.Map;
            var at=ValleyManifest.Point(map.spawn);
            float best=0,heading=0;
            for(int k=0;k<32;k++){
                var axis=Quaternion.Euler(0,k*11.25f,0)*Vector3.forward;
                for(int i=0;i<48;i++){
                    var p=at+axis*i;
                    if(!Physics.Raycast(p+Vector3.up*1.5f,Vector3.down,out var floor,3)||map.RiverAbove(floor.point)||floor.normal.y<.85f||
                       Physics.CheckCapsule(floor.point+Vector3.up*.36f,floor.point+Vector3.up*1.05f,.24f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))break;
                    if(i>best){best=i;heading=k*11.25f;}
                }
            }
            player.Warp(at,heading);
            yield return new WaitForSeconds(1);
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--slide-review")>=0){
                yield return CheckSlides(folder,at,heading);
                yield break;
            }
            var tap=player.view.gameObject.AddComponent<ValleyMixTap>();
            tap.StartTap();
            float start=Time.time,travel=0,next=2;
            var prev=player.transform.position;
            while(Time.time-start<17){
                float t=Time.time-start;
                player.rideControls=new ValleyPlayer.Controls{move=t<2||t>12?Vector2.zero:Vector2.up,run=t>5};
                travel+=Vector3.Distance(prev,player.transform.position);prev=player.transform.position;
                if(t>next){
                    Debug.Log($"MIX t={t:F2} path={travel:F2} run={player.sound.BreathBank} samples={tap.written}");
                    next+=2;
                }
                if(t>12.5f&&t<15.7f&&nextFoot<t){
                    nextFoot=t+.48f;
                    player.sound.DemoFoot("outdoorStone",true,player.transform.position+player.transform.right*(2+(t-12.5f)*3));
                }
                yield return null;
            }
            player.rideControls=default;
            tap.Flush(Path.Combine(folder,"Gameplay.wav"));
            Debug.Log($"MIX path={travel} samples={tap.written} heading={heading} clearance={best}");
            var check=new FieldFinish();
            bool ok=player.sound.GritLayer(check)==-1;
            var grit=player.view.gameObject.AddComponent<ValleyMixTap>();
            grit.StartTap();
            for(int i=0;i<3;i++){
                check=default;
                check.Advance(60,6,i==1,false,true,true,i==2);
                player.sound.Cue("seat");
                int kind=player.sound.GritLayer(check);
                ok&=kind==i;
                yield return new WaitForSeconds(1.12f);
                check.Advance(1,0,false,true,false,false);
                ok&=player.sound.GritLayer(check)==-1;
            }
            grit.Flush(Path.Combine(folder,"Grit.wav"));
            Debug.Log($"GRIT soil mud sand wash={ok}");
            Application.Quit(ok&&tap.written>0&&travel>5?0:1);
        }
        IEnumerator CheckViewHandling(string folder,Vector3 at,float heading){
            var tool=player.Equipment;
            for(int profile=0;profile<9;profile++){
                FieldUniform.ReviewDress(profile,player);
                player.Warp(at,heading);tool.ResetAmmunition();
                int before=tool.Shots;
                bool reloading=false;
                for(int f=0;f<188;f++){
                    player.CombatBoundary.Reset();player.ReviewEndurance();
                    player.rideControls=new ValleyPlayer.Controls{
                        slot=f==1?2:0,aim=f==25||f==51,trigger=f==44,triggerHeld=f==44,
                        reload=f==61,reloadHeld=f>=61&&f<68,
                        crouch=f>=142&&f<=174,
                        look=f>=68&&f<=76?new Vector2(0,-3):f>=143&&f<=154?new Vector2(0,3):Vector2.zero};
                    yield return null;
                    if(f>=62&&tool.Busy)reloading=true;
                    if(f==20||f==41||f==46||f==73||f==85||f==102||f==122||f==138||f==149||f==166||f==186){
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,$"Handle-{profile}-{f}",null);
                    }
                }
                Debug.Log($"HANDLE profile={profile} shots={tool.Shots-before} reload={reloading}");
            }
        }
        IEnumerator CheckGrips(string folder,Vector3 at,float heading){
            var tool=player.Equipment;
            var rig=player.GetComponent<ValleyNajin>();
            var orbit=player.GetComponent<ValleyYunmi>();
            Time.captureDeltaTime=.05f;
            int count=0,failed=0;
            bool shortRun=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--fit-only")>=0;
            bool exits=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--exit-review")>=0;
            bool custom=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--custom-grips")>=0;
            bool toys=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--toy-grid")>=0;
            bool allWeapons=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--wardrobe-grid")>=0;
            bool smgOnly=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--smg-grid")>=0;
            bool drillOnly=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--m30-grid")>=0;
            if(custom||allWeapons){
                // Exhaust the six geometry switches independently of tint, on each role.
                int[] slots={14,18,25,5,1,15,9,28,3,11,21,12};

                for(int weapon=allWeapons?1:0;weapon<=(allWeapons?ValleyEagle.LastField:0);weapon++){
                 if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--focus-grips")>=0&&
                    weapon is not (1 or 2 or 3 or 21 or 26 or 28 or 32))continue;
                 if(toys&&weapon>3&&weapon!=32)continue;
                 if(drillOnly&&weapon!=15)continue;
                 if(weapon!=25&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--aug-grid")>=0)continue;
                 if(smgOnly&&weapon!=3)continue;
                 if(weapon==4||weapon!=0&&ValleyResupply.IsFieldItem(weapon))continue;
                 for(int role=0;role<3;role++)for(int mask=0;mask<64;mask++){
                    ReviewFit(role,mask);
                    var clothes=IndexFit.Clothes;
                    player.Warp(at,heading);
                    orbit.ThirdPerson=rig.ReviewGrip=rig.ReviewSlide=true;
                    rig.ReviewOverhead=(mask&1)!=0;
                    int slot=allWeapons?weapon:slots[mask*slots.Length/64];
                    for(int frame=0;frame<60;frame++){
                        player.CombatBoundary.Reset();player.ReviewEndurance();
                        player.rideControls=new ValleyPlayer.Controls{slot=tool.Selected!=slot&&frame==0?slot:0};
                        yield return null;
                        if(frame>=(allWeapons?1:3)&&tool.Selected==slot&&tool.Draw>.99f&&!tool.Busy)break;
                    }
                    yield return new WaitForEndOfFrame();
                    string tag=$"Fit-{role}-{mask:D2}-{slot:D2}";
                    if(allWeapons){
                        var shot=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder,tag+".jpg"),shot.EncodeToJPG(94));
                        Destroy(shot);
                    }else SaveIndexFrame(folder,tag,null);
                    float padPeak=0,overlap=0;
                    for(int hand=0;hand<2;hand++){
                        if(hand==1&&!tool.SupportHand.HasValue)continue;
                        var fingers=hand==0?player.hands.CurrentRight:player.hands.CurrentLeft;
                        var goals=tool.FingerTargets(hand==1);
                        if(fingers==null||goals==null)continue;
                        for(int finger=0;finger<5;finger++){
                            var goal=rig.DisplayFactor<1?fingers.DisplayPad(finger)+rig.DisplayCorrection:goals[finger];
                            padPeak=Mathf.Max(padPeak,Vector3.Distance(fingers.DigitPad(finger),goal));
                        }
                        overlap=Mathf.Max(overlap,fingers.JointOverlap());
                        if(toys&&role==1&&mask==21){
                            var targets=new Vector3[5];
                            string residual="";
                            for(int j=0;j<5;j++){
                                targets[j]=rig.DisplayFactor<1?fingers.DisplayPad(j)+rig.DisplayCorrection:goals[j];
                                residual+=" "+tool.WeaponRoot.InverseTransformVector(fingers.DigitPad(j)-targets[j]).ToString("F5");
                            }
                            var pose=fingers.ReviewWrist(targets,out var err);
                            Debug.Log($"TRIAL {slot} {hand} {pose:F1} {err:F5} {residual}");
                        }
                    }
                    bool held=tool.Selected==slot&&tool.Draw>.98f&&rig.WristGap<.005f&&rig.PalmGap<.003f&&rig.StockGap<.005f;
                    if(!held)failed++;
                    Debug.Log($"CUSTOM {tag} pads={padPeak:F5} joints={overlap:F5} outfit={string.Join(",",clothes)} pass={held} stock={rig.StockGap:F5} wrist={rig.WristGap:F5} palm={rig.PalmGap:F5}");
                 }
                }
                rig.ReviewGrip=rig.ReviewSlide=rig.ReviewOverhead=orbit.ThirdPerson=false;
                tool.ResetAmmunition();
            }
            bool portReview=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--port-review")>=0;
            for(int p=0;p<(exits?1:shortRun?2:12);p++){
                if(portReview&&p%3!=0)continue;
                FieldUniform.ReviewDress(p<9?p:0,player);
                if(p>=9){
                    for(int j=0;j<10;j++)IndexFit.Clothes[j]=1+(p+j)%6;
                    IndexFit.Clothes[10]=p-9;
                    rig.Redress();
                }
                player.Warp(at,heading);
                tool.ResetAmmunition();
                for(int id=1;id<=ValleyEagle.LastField;id++){
                    if(portReview&&id!=5&&id!=29)continue;
                    if(drillOnly&&id!=15&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--all-parts")<0)continue;
                    if(p>0&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--part-focus")>=0&&id!=3&&id!=15)continue;
                    if(smgOnly&&id!=3)continue;
                    if(id==4||ValleyResupply.IsFieldItem(id))continue;
                    orbit.ThirdPerson=rig.ReviewGrip=rig.ReviewSlide=true;
                    rig.ReviewOverhead=p%2==1;
                    int steps=0;
                    do{
                        player.CombatBoundary.Reset();player.ReviewEndurance();
                        player.rideControls=new ValleyPlayer.Controls{slot=steps==0?id:0};
                        if(portReview){rig.ReviewGrip=false;rig.ReviewOverhead=true;}
                        yield return null;
                        if(portReview&&tool.FlagSelected&&tool.ReviewFlagCase.Busy&&steps%2==0){
                            yield return new WaitForEndOfFrame();
                            SaveIndexFrame(folder,$"Lid-{p}-{tool.ReviewFlagCase.State}-{steps:D2}",null);
                        }
                        steps++;
                    }while(steps<3||(steps<45&&(tool.Selected!=id||tool.Draw<.99f||id==5&&tool.Busy)));
                    yield return new WaitForEndOfFrame();
                    rig.ReviewGrip=true;rig.ReviewOverhead=p%2==1;
                    if(portReview){yield return null;yield return new WaitForEndOfFrame();}
                    bool ok=tool.Selected==id&&tool.Draw>.98f&&rig.PalmGap<.003f&&rig.WristGap<.005f;
                    if(!ok)failed++;
                    count++;
                    string key=$"Grip-{p:D2}-{id:D2}";
                    SaveIndexFrame(folder,key+"-side",null);
                    if(portReview&&id==5){
                        var prop=tool.ReviewFlagCase.Root;
                        var head=player.transform.position+Vector3.up*1.25f;
                        float face=prop.InverseTransformPoint(head).x;
                        var hinges=prop.Find("Hinge");
                        bool near=hinges&&face*hinges.localPosition.x>0;
                        Debug.Log($"PORT {key} face={face} near={near}");
                        if(!near)failed++;
                    }
                    if(p==0&&(id>=6||portReview&&id==5)&&id<=29){
                        rig.ReviewLetters=true;
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,key+"-marks",null);
                        rig.ReviewReverse=true;
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,key+"-reverse",null);
                        rig.ReviewReverse=false;
                        if(id>=18){
                            rig.ReviewProfile=true;
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            SaveIndexFrame(folder,key+"-profile",null);
                            rig.ReviewReverse=true;
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            SaveIndexFrame(folder,key+"-contact",null);
                            rig.ReviewReverse=rig.ReviewProfile=false;
                        }
                        rig.ReviewLetters=false;
                    }
                    string errors="";
                    for(int side=0;side<2;side++){
                        if(side==1&&!tool.SupportHand.HasValue)continue;
                        var chain=side==0?player.hands.CurrentRight:player.hands.CurrentLeft;
                        var pads=tool.FingerTargets(side==1);
                        if(chain==null||pads==null)continue;
                        float peakPad=0;
                        for(int i=0;i<5;i++){
                            float gap=Vector3.Distance(chain.DigitPad(i),rig.DisplayFactor<1?chain.DisplayPad(i)+rig.DisplayCorrection:pads[i]);
                            errors+=" "+gap.ToString("F5");
                            peakPad=Mathf.Max(peakPad,gap);
                        }
                        if(peakPad>.003f&&ok){
                            ok=false;failed++;
                            Debug.LogWarning($"PAD GAP {key} side={side} peak={peakPad:F5}");
                        }
                        errors+=" "+chain.JointOverlap().ToString("F5");
                        if(p==0&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--tune-grip")>=0){
                            var targets=new Vector3[5];
                            for(int j=0;j<5;j++)targets[j]=rig.DisplayFactor<1?chain.DisplayPad(j)+rig.DisplayCorrection:pads[j];
                            var best=chain.ReviewWrist(targets,out var peak);
                            Debug.Log($"TUNE {id} {side} {best:F1} {peak:F5}");
                        }
                        if(p==0){
                            string residual="";
                            for(int j=0;j<5;j++){
                                var v=tool.WeaponRoot.InverseTransformVector(chain.DigitPad(j)-(rig.DisplayFactor<1?chain.DisplayPad(j)+rig.DisplayCorrection:pads[j]));
                                residual+=" "+v.ToString("F5");
                            }
                            Debug.Log($"PADOFFSET {key} side={side}{residual}");
                        }
                    }
                    Debug.Log($"MATRIX {key} selected={tool.Selected} draw={tool.Draw:F2} pass={ok} palm={rig.PalmGap:F5} wrist={rig.WristGap:F5} stock={rig.StockGap:F5} scale={rig.DisplayFactor:F2} pads{errors}");
                    if(exits){
                        if(id>29)continue;
                        int prior=tool.ExitSamples;
                        for(int frame=0;frame<60;frame++){
                            player.CombatBoundary.Reset();player.ReviewEndurance();
                            player.rideControls=new ValleyPlayer.Controls{aim=frame==0,trigger=frame==10,triggerHeld=frame>=10};
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if(tool.ExitSamples>prior){
                                SaveIndexFrame(folder,key+"-exit",null);
                                break;
                            }
                        }
                        bool aligned=tool.ExitSamples>prior&&tool.LastExitError<.0001f;
                        Debug.Log($"EXIT {key} samples={tool.ExitSamples-prior} shift={tool.LastExitShift:F6} error={tool.LastExitError:F6} pass={aligned}");
                        if(!aligned)failed++;
                        player.rideControls=default;
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,key+"-flight",null);
                        continue;
                    }
                    if(id==1||id==5||id==9||id==18){
                        rig.ReviewGrip=false;
                        rig.ReviewOverhead=false;
                        for(int f=0;f<24;f++){
                            rig.ReviewOverhead=f==11;
                            player.rideControls=new ValleyPlayer.Controls{aim=f==0||f==14,trigger=f==10&&id!=5,triggerHeld=f==10&&id!=5};
                            yield return null;
                            if(f==2||f==5||f==9||f==11||f==16||f==23){
                                yield return new WaitForEndOfFrame();
                                SaveIndexFrame(folder,$"Stand-{p:D2}-{id:D2}-{f:D2}",null);
                                var feet=rig.Joints[19].position-rig.Joints[20].position;
                                Debug.Log($"STAND {key} f={f} aim={tool.Aim:F2} width={Mathf.Abs(Vector3.Dot(feet,player.transform.right)):F4} split={Vector3.Dot(feet,player.transform.forward):F4} hip={rig.Joints[0].position.y-player.transform.position.y:F4} wrist={rig.WristGap:F4} stock={rig.StockGap:F4} palm={rig.PalmGap:F5}");
                            }
                        }
                    }
                    orbit.ThirdPerson=rig.ReviewOverhead=rig.ReviewGrip=rig.ReviewSlide=false;
                    for(int t=0;t<4;t++){
                        player.rideControls=new ValleyPlayer.Controls{aim=t==0};
                        yield return null;
                    }
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,key+"-aim",null);
                    if(p==0&&id>=6&&id<=29&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--action-parts")>=0){
                        int prior=tool.Shots,phase=0;
                        var pieces=tool.eagle.root.GetComponentsInChildren<Transform>(true);
                        var baseline=System.Array.ConvertAll(pieces,x=>x.localPosition);
                        var angles=System.Array.ConvertAll(pieces,x=>x.localRotation);
                        var moving=new System.Collections.Generic.HashSet<string>();
                        float[] marks={.08f,.28f,.46f,.64f,.78f,.84f,.92f,.98f};
                        for(int frame=0;frame<146;frame++){
                            Time.captureDeltaTime=frame<6?.0125f:phase>=6?.015f:.05f;
                            bool load=frame>=6&&!tool.Busy&&tool.eagle.kick<=0&&phase==0;
                            player.CombatBoundary.Reset();player.ReviewEndurance();
                            player.rideControls=new ValleyPlayer.Controls{trigger=frame==0,triggerHeld=frame==0,reload=load,reloadHeld=load};
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            for(int j=0;j<pieces.Length;j++){
                                var part=pieces[j];
                                if(!part||part==tool.eagle.root)continue;
                                if((part.localPosition-baseline[j]).sqrMagnitude>1e-8f||Quaternion.Angle(part.localRotation,angles[j])>.2f)
                                    moving.Add(part.name);
                            }
                            if(frame==1||frame==3||frame==5)SaveIndexFrame(folder,key+"-kick"+frame,null);
                            if(phase<marks.Length&&tool.eagle.reload>=marks[phase]){
                                SaveIndexFrame(folder,key+"-load"+phase,null);
                                phase++;
                            }
                            if(!tool.Busy&&phase>0)break;
                        }
                        if(tool.Shots==prior||phase!=marks.Length||tool.Busy||!moving.Contains("Trigger")||
                                !moving.Contains(id==8?"Drum":"Action")||id==27&&!moving.Contains("Barrel group"))failed++;
                        Debug.Log($"MOVING {key} {string.Join(",",moving)}");
                        Debug.Log($"PARTS {key} shots={tool.Shots-prior} phases={phase} busy={tool.Busy}");
                        Time.captureDeltaTime=.05f;
                    }
                    player.rideControls=new ValleyPlayer.Controls{aim=true};
                    yield return null;
                }
            }
            Debug.Log($"MATRIX total={count} failed={failed}");
            Time.captureDeltaTime=0;
            Application.Quit(failed==0?0:1);
        }
        bool shootingReview;
        IEnumerator CheckSlides(string folder,Vector3 at,float heading){
            var rig=player.GetComponent<ValleyNajin>();
            player.GetComponent<ValleyYunmi>().ThirdPerson=true;
            rig.ReviewSlide=shootingReview=true;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--foot-review")>=0){
                for(int profile=0;profile<9;profile++){
                    FieldUniform.ReviewDress(profile,player);
                    player.Warp(at,heading);
                    float peak=0,total=0;
                    int samples=0;
                    Vector3[] last=new Vector3[2];
                    float previous=-1;
                    for(int tick=-12;tick<84;tick++){
                        player.CombatBoundary.Reset();player.ReviewEndurance();
                        player.rideControls=new ValleyPlayer.Controls{slot=tick==-10?4:0,
                            move=tick>=0&&tick<75?Vector2.up:Vector2.zero,run=tick>=36};
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        float phase=rig.ReviewPhase/(2*Mathf.PI);
                        for(int i=0;i<2;i++){
                            var foot=rig.ReviewAnkle(i*2-1);
                            float u=Mathf.Repeat(phase+i*.5f,1);
                            float old=Mathf.Repeat(previous+i*.5f,1);
                            if(tick>9&&tick<74&&u>old&&u<rig.ReviewDuty&&old>.005f){
                                float slip=Vector3.ProjectOnPlane(foot-last[i],Vector3.up).magnitude;
                                peak=Mathf.Max(peak,slip);total+=slip;samples++;
                            }
                            last[i]=foot;
                        }
                        previous=phase;
                        if(tick>=12&&tick%2==0)SaveIndexFrame(folder,$"Step-{profile}-{tick:D2}",null);
                        if(tick==30||tick==66)Debug.Log($"PACE profile={profile} tick={tick} lean={rig.ReviewLean:F2} duty={rig.ReviewDuty:F3}");
                    }
                    Debug.Log($"FOOT profile={profile} samples={samples} mean={total/Mathf.Max(1,samples):F5} peak={peak:F5}");
                }
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--grip-matrix")>=0){
                yield return CheckGrips(folder,at,heading);
                yield break;
            }
            Time.captureDeltaTime=.025f;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--handling-only")>=0){
                rig.ReviewSlide=false;
                player.GetComponent<ValleyYunmi>().ThirdPerson=false;
                yield return CheckViewHandling(folder,at,heading);
                Time.captureDeltaTime=0;
                Application.Quit(0);
                yield break;
            }
            int failures=0;
            bool dressMoves=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--dress-moves")>=0;
            bool wardrobe=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--wardrobe")>=0;
            bool fullDress=dressMoves&&wardrobe&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--all-dress-moves")>=0;
            for(int model=0;model<(fullDress?192:wardrobe?9:3);model++)for(int kind=0;kind<2;kind++){
                if(fullDress)ReviewFit(model/64,model%64);
                else if(dressMoves)ReviewFit(model/3,(model*17+kind*27+1)%64);
                else FieldUniform.ReviewDress(wardrobe?model:model*3,player);
                bool dive=kind==1;
                player.Warp(at,heading);
                player.Equipment.ResetAmmunition();float gap=0,palmGap=0,height=-10;
                var launch=at;
                bool active=false;float kick=0;int prior=player.Equipment.Shots;
                for(int step=-55;step<=(wardrobe&&dive?69:45);step++){
                    rig.ReviewOverhead=wardrobe&&(step==-21||step==29||step==65);
                    player.CombatBoundary.Reset();player.ReviewEndurance();
                    player.rideControls=new ValleyPlayer.Controls{
                        slot=step==-51?(wardrobe&&dive?1:2):0,run=step<0,move=step<0||wardrobe&&dive&&step>=38?Vector2.up:Vector2.zero,
                        aim=step==16||wardrobe&&dive&&step==38,look=step>=31&&step<38?new Vector2(5,0):Vector2.zero,trigger=step==27,triggerHeld=step==27,z=step==0&&dive,crouch=step>=0&&!dive};
                    if(step==0)launch=player.transform.position;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if(step>=-30){
                        if(rig.WristGap>.0001f&&rig.WristGap>gap)
                            Debug.Log($"REACH model={model} dive={dive} frame={step} gap={rig.WristGap:F5}");
                        gap=Mathf.Max(gap,rig.WristGap);
                        palmGap=Mathf.Max(palmGap,rig.PalmGap);
                        if(step<=5)height=Mathf.Max(height,rig.CarryHeight);
                    }
                    active|=player.lowEntry.Active;kick=Mathf.Max(kick,player.shotMotion.Push);
                    if(wardrobe&&(step==-31||step==-21||step==29||step==54||step==65)||step==-1||step==4||step==9||step==14||step==21||step==28||step==32||step==41)
                        SaveIndexFrame(folder,$"Slide-{model}-{kind}-{step+1:D2}",null);
                }
                float distance=Vector3.Distance(player.transform.position,launch);
                bool ok=active&&player.Prone==dive&&!player.lowEntry.Active&&distance>.43f&&distance<(wardrobe&&dive?3.2f:2.1f)&&player.Equipment.Shots>prior&&kick>.01f&&gap<.017f&&palmGap<.003f&&height<.12f;
                if(!ok)failures++;
                Debug.Log($"SLIDE model={model} dive={dive} moved={distance:F3} active={active} shots={player.Equipment.Shots-prior} kick={kick:F3} wrist={gap:F4} palm={palmGap:F4} carry={height:F3} pass={ok}");
            }
            player.rideControls=default;
            FieldUniform.ReviewDress(0,player);
            player.Warp(at,heading);
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--entry-only")>=0){
                Time.captureDeltaTime=0;
                Application.Quit(failures==0?0:1);
                yield break;
            }
            for(int eye=1;eye<=2;eye++){
                rig.HairAngle=eye;
                player.Warp(at,heading);
                for(int n=0;n<83;n++){
                    player.CombatBoundary.Reset();player.ReviewEndurance();
                    player.rideControls=new ValleyPlayer.Controls{
                        hand=eye==1&&n==0,move=n>=14&&n<42?Vector2.up:Vector2.zero,run=n<42,
                        look=new Vector2(n>=45&&n<51?5:n>=55&&n<61?-5:0,n>=45&&n<51?2:n>=55&&n<61?-2:0)};
                    yield return null;
                    if(n==13||n==39||n==48||n==51||n==58||n==62||n==82){
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,$"Hair-{eye}-{n}",null);
                        Debug.Log($"HAIR angle={eye} step={n} swing={rig.HairDeflection:F3} head={rig.ReviewHead:F2} gaze={rig.ReviewGaze:F3}");
                    }
                }
            }
            IndexFit.Clothes[3]=2;IndexFit.Clothes[4]=3;IndexFit.Clothes[6]=3;IndexFit.Clothes[8]=2;
            rig.Redress();player.Warp(at,heading);
            for(int n=0;n<=37;n++){
                rig.HairAngle=n<13?1:0;
                player.CombatBoundary.Reset();player.ReviewEndurance();
                player.rideControls=new ValleyPlayer.Controls{run=n>=13,move=n>=13?Vector2.up:Vector2.zero};
                yield return null;
                if(n==12||n>=20){
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,n==12?"FitFront":"Run-"+n,null);
                }
            }
            rig.ReviewSlide=false;
            var yun=player.GetComponent<ValleyYunmi>();
            yun.ThirdPerson=false;
            var tool=player.Equipment;
            for(int k=0;k<(fullDress?576:wardrobe?27:5);k++){
                int load=wardrobe?k%3:k==0||k==3?0:k==2?2:1;
                if(fullDress)ReviewFit(k/192,(k/3)%64);
                else if(dressMoves)ReviewFit(k/9,(k*31+7)%64);
                else FieldUniform.ReviewDress(wardrobe?k/3:k<3?0:(k-2)*3,player);
                player.Warp(at,heading);
                float cars=0,lift=0,gripGap=0;
                for(int n=0;n<=66;n++){
                    player.CombatBoundary.Reset();player.ReviewEndurance();
                    player.rideControls=new ValleyPlayer.Controls{
                        slot=n==1?(load==0?4:load==2?1:2):0,z=n==17,
                        look=wardrobe&&n>=46&&n<=54?new Vector2(0,-3):Vector2.zero,
                        move=n>=25?Vector2.up:Vector2.zero};
                    yield return null;
                    if(n>=32&&tool.Visible)
                        gripGap=Mathf.Max(gripGap,Mathf.Max(player.hands.CurrentLeft.PalmError.magnitude,player.hands.CurrentRight.PalmError.magnitude));
                    cars=Mathf.Max(cars,tool.CarDeflection);lift=Mathf.Max(lift,tool.ContactLift);
                    if(wardrobe&&(n==10||n==20||n==26)||n==32||n==38||n==44||n==50||n==56||n==62){
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,$"Crawl-{k}-{n}",null);
                    }
                }
                Debug.Log($"CRAWL mode={k} prone={player.Prone} drawn={tool.Visible} slot={tool.Selected} travel={Vector3.Distance(at,player.transform.position):F2} lift={lift:F4} cars={cars:F5} grip={gripGap:F4}");
            }
            FieldUniform.ReviewDress(0,player);
            player.Warp(at,heading);
            var obstacle=new GameObject("Review clearance plane").AddComponent<BoxCollider>();
            obstacle.size=new Vector3(2,2,.05f);
            obstacle.transform.rotation=Quaternion.Euler(0,heading,0);
            float wall=0,jitter=0;
            for(int n=0;n<68;n++){
                player.CombatBoundary.Reset();player.ReviewEndurance();
                player.rideControls=new ValleyPlayer.Controls{slot=n==1?1:0,look=new Vector2(n>=51&&n<55?6:0,0)};
                obstacle.transform.position=at+Vector3.up*.81f+obstacle.transform.forward*(n>=23&&n<48?.26f:2);
                Physics.SyncTransforms();
                yield return null;
                wall=Mathf.Max(wall,tool.clearancePose.wall);jitter=Mathf.Max(jitter,tool.CarDeflection);
                if(n==21||n==43||n==54||n==67){
                    yield return new WaitForEndOfFrame();SaveIndexFrame(folder,$"Wall-{n}",null);
                }
            }
            obstacle.enabled=false;Destroy(obstacle.gameObject);
            Debug.Log($"CLEARANCE wall={wall:F3} cars={jitter:F5}");
            if(wardrobe)yield return CheckViewHandling(folder,at,heading);
            FieldUniform.ReviewDress(0,player);
            for(int slot=1;slot<=2;slot++){
                player.Warp(at,heading);
                var displacement=new float[3];
                for(int n=0;n<90;n++){
                    player.CombatBoundary.Reset();player.ReviewEndurance();
                    int phase=n/30;
                    player.rideControls=new ValleyPlayer.Controls{slot=n==1?slot:0,move=Vector2.up,run=phase==1,
                        look=new Vector2(phase==2&&n<68?7:0,0)};
                    yield return null;
                    if(n==25||n==53||n==65){
                        yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,$"Load-{slot}-{phase}",null);
                    }
                    if(n>=16)displacement[phase]=Mathf.Max(displacement[phase],tool.CarDeflection);
                }
                Debug.Log($"MOTIONLOAD slot={tool.Selected} drawn={tool.Visible} walk={displacement[0]:F5} run={displacement[1]:F5} turn={displacement[2]:F5}");
            }
            var river=player.world.Map;
            bool inspected=false;
            foreach(var row in river.river){
                if(inspected)break;
                for(int sample=1;sample<20;sample++){
                    var bank=new Vector3(Mathf.Lerp(row.left,row.right,sample*.05f),0,-row.z);
                    float level=river.WaterLevel(bank);
                    bank.y=level+.8f;
                    if(!Physics.Raycast(bank,Vector3.down,out var bottom,1.5f,player.interactionMask,QueryTriggerInteraction.Ignore)||
                       bottom.normal.y<.84f||level-bottom.point.y<.36f||level-bottom.point.y>.61f||!river.RiverAbove(bottom.point+Vector3.up*.15f))continue;
                    player.Warp(bottom.point+Vector3.up*.02f,0);
                    for(int n=0;n<35;n++){
                        player.CombatBoundary.Reset();player.ReviewEndurance();
                        player.rideControls=new ValleyPlayer.Controls{slot=n==0?1:0,move=n>26?Vector2.up:Vector2.zero};
                        yield return null;
                        if(n==25||n==34){
                            yield return new WaitForEndOfFrame();SaveIndexFrame(folder,$"Wade-{n}",null);
                            Debug.Log($"WADE height={level-player.transform.position.y:F2} water={tool.clearancePose.water:F3} swimming={player.Swimming}");
                        }
                    }
                    inspected=true;break;
                }
            }
            Time.captureDeltaTime=0;
            Application.Quit(failures==0?0:1);
        }
        float nextFoot;
    }
    public sealed partial class ValleyTape {
        // Cycle the six independent visual switches without correlating them to a single seat.
        void ReviewFit(int role,int mask){
            FieldUniform.ReviewDress(role*3+mask%3,player);
            var clothes=IndexFit.Clothes;
            int[] switches={1,3,4,5,6,9};
            for(int j=0;j<10;j++)clothes[j]=(mask+j+role)%7;
            for(int j=0;j<switches.Length;j++)clothes[switches[j]]=(mask&(1<<j))==0?0:1+(mask+role+j)%6;
            if(clothes[1]!=0)clothes[0]=0;
            clothes[10]=(mask+role)%3;
            player.GetComponent<ValleyNajin>().Redress();
        }
        IEnumerator CheckInclines(string folder,ValleyHouseArmor car){
            var origin=car.transform.position;
            car.Release();car.gameObject.SetActive(false);
            var avatar=player.GetComponent<ValleyYunmi>();avatar.ThirdPerson=true;
            var naj=player.GetComponent<ValleyNajin>();
            player.GetComponent<ValleyWeather>().SetSky(ValleyWeather.Sky.Fair);
            Vector3 site=default,normal=Vector3.up;
            float best=0;
            bool terrainGrid=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--terrain-grid")>=0;
            Vector3 flat=default,flatUp=Vector3.up;
            bool hasFlat=false;
            for(int i=0;i<1800;i++){
                float a=i*2.39996f,r=5+.026f*i;
                var search=origin+new Vector3(Mathf.Sin(a)*r,12,Mathf.Cos(a)*r);
                if(!Physics.Raycast(search,Vector3.down,out var ground,29,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                float grade=Vector3.Angle(Vector3.up,ground.normal);
                if(!player.world.Map.Walkable(ground.point)||(!(terrainGrid&&!hasFlat&&grade<2)&&(grade<5||grade>16||grade<=best))||player.world.Map.RiverAbove(ground.point))continue;
                bool good=true;
                for(int j=0;j<12&&good;j++){
                    var d=new Vector3(Mathf.Cos(j*Mathf.PI/6),0,Mathf.Sin(j*Mathf.PI/6))*1.52f;
                    if(!Physics.Raycast(ground.point+d+Vector3.up,Vector3.down,out var edge,2,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                       Mathf.Abs(Vector3.Dot(edge.point-ground.point,ground.normal))>.115f)good=false;
                }
                if(!good||Physics.CheckBox(ground.point+ground.normal*1.05f,new Vector3(1.95f,.86f,1.95f),Quaternion.FromToRotation(Vector3.up,ground.normal),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                if(grade<2){flat=ground.point;flatUp=ground.normal;hasFlat=true;continue;}
                site=ground.point;normal=ground.normal;best=grade;
            }
            Debug.Log($"GRADE site={site} angle={best}");
            bool fullFleet=terrainGrid&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--full-fleet")>=0;
            bool crossSeats=fullFleet||terrainGrid&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--seat-grid")>=0;
            if(terrainGrid)Debug.Log($"LEVEL site={flat} present={hasFlat}");
            if(best<5||terrainGrid&&!hasFlat){Application.Quit(1);yield break;}
            int total=0,failed=0;
            var downhill=Vector3.ProjectOnPlane(Vector3.down,normal).normalized;
            bool quick=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--quick")>=0;
            bool cabinPass=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--cabin-pass")>=0;
            bool seats=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--seat-grips")>=0;
            if(seats)shootingReview=true;
            var crew=new ValleyCharacterDemo[4];
            for(int i=0;i<4;i++){
                var ai=crew[i]=player.Facilities.CreateAnimationDemo();
                ai.BeginPatrol(site,i%2==0,player.transform,1);
                ai.ArmForMatch();ai.Dispatch(site,i);ai.enabled=false;
                Debug.Log($"GLOVE npc={i} hinges={ai.GloveHinges}");
                if(ai.GloveHinges!=20)failed++;
            }
            Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;Time.captureDeltaTime=.0125f;
            int seatIndex=-1;
            bool sweep=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--seat-sweep")>=0;
            for(int model=0;model<14;model++){
                if(seats&&model<10)continue;
                if(quick&&model!=0&&model!=10)continue;
                var kit=new HouseKit();
                if(model<10)kit.Preset(5-model/2,model%2==0);else kit.ScoutSet(HouseKit.Scouts[model-10]);
                string id=model<10?"H"+kit.hull+(kit.tracks?"T":"W"):"S"+kit.scout;
                var rig=ValleyHouseArmor.Spawn(player,site,downhill,kit);
                rig.ReviewDrive=true;rig.ReviewBoard=true;
                rig.Release();
                for(int slot=0;slot<(rig.Scout?4:1);slot++){
                    var s=rig.Scout?rig.places[slot]:null;
                    seatIndex++;
                    for(int i=0;i<4;i++){
                        var ai=crew[i];ai.gameObject.SetActive(rig.Scout&&i!=slot);
                        if(rig.Scout&&i!=slot){rig.Embark(rig.places[i],ai);rig.places[i].enter=1;}
                    }
                    // Each seat number sees the complete switch grid per role and grade.
                    // Distribute it over the available hulls for that seat.
                    int variants=fullFleet?1:slot==0?14:4;
                    int variant=fullFleet?0:slot==0?model:model-10;
                    for(int batch=0;batch<(crossSeats&&!sweep?(64+variants-1)/variants:1);batch++)
                    for(int outfit=0;outfit<(terrainGrid?3:9);outfit++){
                        if(seats&&outfit%3!=2)continue;
                        if((quick||cabinPass)&&outfit%3!=2)continue;
                        if(!terrainGrid)FieldUniform.ReviewDress(outfit,player);
                        for(int slope=0;slope<(terrainGrid?3:2);slope++){
                            if(seats&&slope!=0)continue;
                            int mask=((seatIndex*3+slope)*37+outfit*11)%64;
                            if(crossSeats){
                                int code=sweep?(seatIndex*9+slope*3+outfit)%64:batch*variants+variant;
                                if(code>=64)continue;
                                mask=(code*37+outfit*11+slope*7+slot*5)%64;
                            }
                            if(terrainGrid)ReviewFit(outfit,mask);
                            var up=slope==2?flatUp:normal;
                            var dir=Quaternion.AngleAxis(slope==0?26:206,up)*Vector3.ProjectOnPlane(downhill,up);
                            rig.transform.SetPositionAndRotation(slope==2?flat:site,Quaternion.LookRotation(dir,up));
                            var entry=s==null?rig.Entry:rig.Threshold(s);
                            if(!rig.Floor(entry,out var landing)){failed++;Debug.LogError("No slope landing");continue;}
                            player.Warp(landing,rig.transform.eulerAngles.y);
                            if(s==null)player.BoardHouse(rig);else rig.Embark(s,null);
                            rig.Outside=landing;if(s!=null)s.outside=landing;
                            string key=id+"-"+slot+"-"+outfit+"-"+slope+(terrainGrid?$"-C{mask:D2}":"");
                            float closest=10,top=-10;
                            for(int pass=0;pass<2;pass++){
                                if(pass==1){if(s==null)rig.Leaving=true;else s.exit=true;}
                                int step=crossSeats?2:1;
                                for(int n=step;n<=10;n+=step){
                                    // Keep the simulation increments identical in both grids.
                                    for(int tick=0;tick<step;tick++){
                                        if(s==null)rig.Drive(.10001f/.61f,0,0,false,false,false,false,false);
                                        else rig.MoveSeat(s,.10001f/.613f);
                                    }
                                    if(s!=null)for(int i=0;i<4;i++)if(i!=slot)crew[i].ScoutPose(.04f);
                                    bool peek=!crossSeats&&n==2&&pass==0&&slot==0&&outfit==2&&slope==0;
                                    if(peek)rig.InspectCabin=5;
                                    player.EnduranceHealth();player.CombatBoundary.Reset();
                                    yield return null;
                                    if(n==10&&pass==1)continue;
                                    yield return new WaitForEndOfFrame();
                                    if(peek){SaveIndexFrame(folder,"Cab-"+id+"-5",null);rig.InspectCabin=0;player.view.nearClipPlane=player.CabinNear;}
                                    var tr=rig.transform;
                                    var head=tr.InverseTransformPoint(naj.Joints[2].position);
                                    if(Mathf.Abs(head.x)<rig.InnerWidth)top=Mathf.Max(top,head.y-rig.Headroom);
                                    if(s!=null)for(int i=0;i<4;i++)if(i!=slot)closest=Mathf.Min(closest,crew[i].ReviewGap(naj.Joints)/rig.SizeFactor);
                                    if(!crossSeats&&pass==1&&n==4&&slot==0&&slope==0&&outfit==5){
                                        var parts=rig.GetComponentsInChildren<MeshRenderer>();
                                        var muted=new System.Collections.Generic.List<MeshRenderer>();
                                        foreach(var r in parts)if(r.enabled&&!r.name.Contains("enamel")){r.enabled=false;muted.Add(r);}
                                        var cam=player.view;
                                        var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24);
                                        var old=cam.targetTexture;
                                        cam.targetTexture=target;cam.Render();cam.targetTexture=old;
                                        SaveIndexFrame(folder,"Shell-"+id,target);
                                        RenderTexture.ReleaseTemporary(target);
                                        foreach(var r in muted)r.enabled=true;
                                    }
                                    if(n==(crossSeats?(pass==0?4:8):(pass==0?5:4))){
                                        var label=key+(pass==0?"-In":"-Out");
                                        if(crossSeats){
                                            var shot=ScreenCapture.CaptureScreenshotAsTexture();
                                            File.WriteAllBytes(Path.Combine(folder,label+".jpg"),shot.EncodeToJPG(93));
                                            Destroy(shot);
                                        }else SaveIndexFrame(folder,label,null);
                                    }
                                }
                                if(seats&&pass==0&&s!=null){
                                    avatar.ThirdPerson=false;rig.ReviewBoard=false;
                                    Time.captureDeltaTime=.045f;
                                    if(slot==0||slot==3)rig.Window(s);
                                    if(slot==2)rig.Roof(s);
                                    for(int j=0;j<16;j++)rig.MoveSeat(s,.1f);
                                    for(int w=1;w<=ValleyEagle.LastField;w++){
                                        if(w==4||ValleyResupply.IsFieldItem(w)||(w+slot+model)%3!=outfit/3)continue;
                                        player.Equipment.Select(w);
                                        for(int f=0;f<45;f++){
                                            player.EnduranceHealth();player.CombatBoundary.Reset();
                                            yield return null;
                                            if(f>=3&&player.Equipment.Selected==w&&player.Equipment.Draw>.99f)break;
                                        }
                                        yield return new WaitForEndOfFrame();
                                        bool ready=player.ScoutArmed&&player.Equipment.Selected==w&&player.Equipment.Draw>.98f;
                                        if(!ready)failed++;
                                        Debug.Log($"SEATED {key} gun={w} ready={ready}");
                                        SaveIndexFrame(folder,$"Seated-{key}-{w:D2}",null);
                                    }
                                    if(s.open)rig.Window(s);
                                    if(s.hatch)rig.Roof(s);
                                    for(int j=0;j<16;j++)rig.MoveSeat(s,.1f);
                                    rig.ReviewBoard=avatar.ThirdPerson=true;
                                    Time.captureDeltaTime=.0125f;
                                }
                                if(!seats&&!crossSeats&&pass==0&&slot==0&&outfit==2&&slope==0){
                                    avatar.ThirdPerson=false;
                                    for(int eye=1;eye<=6;eye++){
                                        if(eye==5)continue;
                                        rig.InspectCabin=eye;
                                        yield return null;
                                        yield return new WaitForEndOfFrame();
                                        SaveIndexFrame(folder,"Cab-"+id+"-"+eye,null);
                                    }
                                    if(quick){
                                        rig.InspectCabin=0;
                                        rig.Hull=52;
                                        for(int tick=0;tick<24;tick++)rig.Drive(.1f,0,0,false,true,false,false,false);
                                        yield return null;
                                        yield return new WaitForEndOfFrame();
                                        SaveIndexFrame(folder,"Repair-"+id,null);
                                        rig.Hull=100;rig.Drive(.01f,0,0,false,false,false,false,false);
                                    }
                                    rig.InspectCabin=0;avatar.ThirdPerson=true;
                                    player.view.nearClipPlane=player.CabinNear;
                                }
                                bool done=pass==0?(s==null?rig.Ready:s.Settled):!player.Car;
                                total++;if(!done||top<-5||top>0||player.Health<=0)failed++;
                            }
                            if(top<-5||top>0)Debug.LogWarning($"Blocked {key} rewind={player.Rewinding} paused={player.Paused} map={player.StrategicView.Active} down={player.Incapacitated} t={Time.time}");
                            Debug.Log($"FIT {key} gap={closest:F3} roof={top:F3} others={(rig.Scout?rig.Occupants:0)}");
                        }
                    }
                    if(rig.Scout)rig.Release();
                }
                rig.gameObject.SetActive(false);Destroy(rig.gameObject);
            }
            Time.captureDeltaTime=0;
            Debug.Log($"GRADE total={total} failed={failed}");Application.Quit(failed==0?0:1);
        }
    }
    internal sealed partial class ValleyCharacterDemo {
        internal float ReviewGap(Transform[] b){
            float d=100;
            for(int i=0;i<9;i++)for(int j=1;j<=17;j++)d=Mathf.Min(d,(b[i].position-joints[j].position).sqrMagnitude);
            return Mathf.Sqrt(d);
        }
    }
}
