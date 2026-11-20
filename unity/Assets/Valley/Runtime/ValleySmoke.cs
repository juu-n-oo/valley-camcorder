using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed class ValleySmoke : MonoBehaviour
    {
        string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Debug.isDebugBuild) return;
            var args=Environment.GetCommandLineArgs();
            var index=Array.IndexOf(args,"--valley-smoke");
            if(index<0 || index+1>=args.Length) return;
            var run=new GameObject("Native play-mode verification").AddComponent<ValleySmoke>();
            run.folder=args[index+1];
            run.StartCoroutine(args.Contains("--valley-body-capture") ? run.CheckBodyCapture() : run.Check());
        }

        IEnumerator CheckBodyCapture()
        {
            Directory.CreateDirectory(folder);
            yield return new WaitForSeconds(.25f);
            var player=FindAnyObjectByType<ValleyPlayer>();
            var items=FindObjectsByType<ValleyFixture>();
            var latch=items.Where(item=>item.kind=="carLock" && item.vehicleDoors?.Length==4)
                .OrderByDescending(item=>item.vehicleDoors[0].GetComponentsInChildren<MeshFilter>()
                    .First(filter=>filter.GetComponent<MeshRenderer>().sharedMaterial.name=="Automotive lacquer")
                    .sharedMesh.colors[0].maxColorComponent).First();
            var error=CheckVehicleDamage(items,latch.vehicleDoors,player,true);
            if(error!=null) {Fail(error);yield break;}
            yield return null;
            error=CheckVehicleDamage(items,latch.vehicleDoors,player);
            yield return null;
            Capture(player.view,"car-body-after.png");
            if(error!=null) {Fail(error);yield break;}
            var line="PASS: Visible exterior panel progressed through four isolated damage stages; nearby meshes and glass collision verified.";
            File.WriteAllText(Path.Combine(folder,"play-mode.txt"),line);
            Debug.Log(line);
            Exit(0);
        }

        IEnumerator Check()
        {
            Directory.CreateDirectory(folder);
            var player=FindAnyObjectByType<ValleyPlayer>();
            yield return new WaitForSeconds(.25f);
            var map=player.world.Map;
            if(Mathf.Abs(player.transform.position.y-map.spawn[1])>.25f || player.hands.ArticulatedJoints!=16)
            {
                Fail($"Spawn or Blender rig failed: y={player.transform.position.y:F3}, expected={map.spawn[1]:F3}, joints={player.hands.ArticulatedJoints}");
                yield break;
            }
            var font=Resources.Load<Font>("ValleyTape/Tape");
            if(!font || !font.HasCharacter('A') || ValleyTape.TapeClock(60)!="PM 2:42")
            {Fail("The original tape font or recorded clock was not loaded");yield break;}
            var film=Shader.Find("Hidden/Valley/Tape Signal");
            if(!film || !film.isSupported || film.passCount!=1)
            {Fail("The camcorder signal pass could not be rendered");yield break;}
            var atmosphere=Resources.Load<Shader>("ValleyEffects/Atmosphere");
            if(!atmosphere || !atmosphere.isSupported ||
                new[] {"blast-body","water-impact","water-wade","water-stroke","venue-spray","venue-fire"}
                    .Any(cue=>!player.sound.HasCue(cue)))
            {Fail("The atmosphere shader or one of its sound banks did not load");yield break;}
            player.Pause(true);
            var pausedAt=player.TapeTime;
            yield return new WaitForSecondsRealtime(.12f);
            var paused=player.Paused && player.TapeTime==pausedAt && AudioListener.pause;
            player.PlayTape(false);
            if(!paused || player.Paused || !player.PlaybackStarted || AudioListener.pause)
            {Fail("Tape pause did not freeze simulation and audio or resume playback");yield break;}
            var riverPosition=new Vector3(map.spawn[0]-1.1f,map.spawn[1],-2);
            var lookAt=new Vector3(36,3.3f,39);
            var outline=map.river.OrderBy(item=>Mathf.Abs(item.z+39)).First();
            lookAt.x=outline.right+3.7f;
            if(Physics.Raycast(riverPosition+Vector3.up*9,Vector3.down,out var shore,15,Physics.DefaultRaycastLayers))
                riverPosition.y=shore.point.y;
            var heading=Mathf.Atan2(lookAt.x-riverPosition.x,lookAt.z-riverPosition.z)*Mathf.Rad2Deg;
            player.Warp(riverPosition,heading,-1.5f);
            yield return null;
            Capture(player.view,"valley-river.png");
#if UNITY_EDITOR
            if(UnityEditor.ShaderUtil.ShaderHasError(film))
            {Fail("The camcorder signal failed shader compilation");yield break;}
#endif
            yield return new WaitForSeconds(.35f);

            var bank=map.river.First(section=>Mathf.Abs(section.z-map.spawn[2])<3 && section.right-section.left>2);
            var wet=new Vector3((bank.left+bank.right)*.5f,0,-bank.z);
            wet.y=map.WaterLevel(wet);
            var splashes=player.Water.Splashes;
            var sinking=player.Equipment.SpawnProjectile(0,wet+Vector3.up*.61f,Vector3.down*5,.07f,1,false);
            yield return new WaitForSeconds(.32f);
            if(!sinking || !sinking.Sinking || player.Water.Splashes<=splashes)
            {Fail("A live mini-car did not splash and sink in the river");yield break;}
            player.Equipment.ClearProjectiles();

            var range=ValleyManifest.Point(map.rangeSpawn);
            player.Warp(range,0,38);
            var cup=FindObjectsByType<ValleyFixture>().First(item=>item.kind=="cup");
            cup.transform.position=range+new Vector3(.05f,.69f,.78f);
            player.BeginPickup(cup);
            yield return new WaitForSeconds(.79f);
            if(player.Held!=cup || !cup.IsCarried)
            {
                Fail("Pickup never reached carry");
                yield break;
            }
            Capture(player.view,"valley-hand.png");
            yield return new WaitForSeconds(.25f);
            if(!player.BeginPlacement())
            {
                Fail("Native placement refused a clear floor");
                yield break;
            }
            yield return new WaitForSeconds(.79f);
            if(player.Held || cup.IsCarried)
            {
                Fail("Placement failed to release");
                yield break;
            }

            var items=FindObjectsByType<ValleyFixture>();
            var installed=items.FirstOrDefault(item=>item.kind=="ashtray" && item.Support);
            if(!installed || installed.CanPickup || !installed.Support.Use())
            {Fail("A closed car tray did not conceal its removable insert");yield break;}
            yield return new WaitForSeconds(.58f);
            if(!installed.CanPickup || installed.transform.parent!=installed.Support.transform)
            {Fail("The removable tray insert did not follow the compartment");yield break;}
            var door=items.First(item=>item.kind=="door" && Mathf.Abs(item.swing)>25 && !item.opened);
            var closed=door.transform.localRotation;
            door.Use();
            yield return new WaitForSeconds(.58f);
            if(!door.opened || Quaternion.Angle(closed,door.transform.localRotation)<10)
            {
                Fail("A lodge door did not rotate");
                yield break;
            }
            var latch=items.First(item=>item.kind=="carLock" && item.window && item.vehicleDoors?.Length==4);
            if(latch.Use()) { Fail("Car lock was exposed through intact glazing"); yield break; }
            latch.window.ToyImpact(10);
            if(!latch.Use() || latch.vehicleDoors.Any(panel=>panel.locked))
            {
                Fail("A car lock did not unlock its four doors");
                yield break;
            }
            var carError=CheckVehicleDamage(items,latch.vehicleDoors,player);
            if(carError!=null) {Fail(carError);yield break;}
            foreach(var opponent in new[] {false,true})
            {
                var pane=items.Where(item=>item.kind=="glass" && item.name.StartsWith("Sonata") && !item.Broken &&
                    item.GetComponentsInChildren<MeshRenderer>().Any(render=>render.sharedMaterial.name=="Glazing"))
                    .OrderBy(item=>(item.transform.position-latch.vehicleDoors[0].transform.position).sqrMagnitude).First();
                var glass=pane.GetComponentInChildren<MeshCollider>();
                var mesh=glass.sharedMesh;
                int triangle=mesh.triangles.Length/6*3;
                var indices=mesh.triangles;
                var paneCenter=glass.transform.TransformPoint((mesh.vertices[indices[triangle]]+mesh.vertices[indices[triangle+1]]+mesh.vertices[indices[triangle+2]])/3);
                var paneNormal=glass.transform.TransformDirection(mesh.normals[indices[triangle]]).normalized;
                var label=opponent ? "npc" : "player";
                var nearbyDoor=items.Where(item=>item.kind=="carDoor")
                    .OrderBy(item=>(item.transform.position-pane.transform.position).sqrMagnitude).First().transform;
                var captureFoot=nearbyDoor.position+nearbyDoor.rotation*new Vector3(3.5f,0,-3.9f);
                LookFrom(player,captureFoot,nearbyDoor.position+Vector3.up*.35f);
                yield return null;
                Capture(player.view,"car-"+label+"-before.png");
                var shot=new GameObject("Vehicle projectile verification "+label);
                shot.transform.position=paneCenter+paneNormal*.75f;
                shot.AddComponent<ValleyToyCar>().Begin(player,-paneNormal*55,.002f,opponent);
                yield return new WaitForSeconds(.25f);
                if(!pane.Broken) {Fail(label+" projectile did not shatter the vehicle pane");yield break;}
                Capture(player.view,"car-"+label+"-after.png");
                Destroy(shot);
            }
            player.targets[0].Mark();
            if(player.MarkedCount!=1) { Fail("Mini-car range scoring failed"); yield break; }

            player.enabled=false;
            string controlsError;
            try { controlsError=CheckControls(player); }
            catch(Exception error) { controlsError=error.ToString(); }
            player.enabled=true;
            if(controlsError!=null) {Fail(controlsError);yield break;}

            var target=player.targets[0];
            target.ResetMark();
            var center=target.transform.position;
            LookFrom(player,center-Vector3.forward*4.4f,center+Vector3.up*.03f);
            player.Step(1/60f,new ValleyPlayer.Controls {slot=1});
            var live=player.Equipment;
            var timeout=Time.realtimeSinceStartup+5;
            while((live.Selected!=1 || !live.CanAct) && Time.realtimeSinceStartup<timeout) yield return null;
            if(live.Selected!=1 || !live.CanAct) {Fail("The live rifle switch did not finish");yield break;}
            var previous=live.Shots;
            player.Step(1/60f,new ValleyPlayer.Controls {trigger=true});
            timeout=Time.realtimeSinceStartup+5;
            while(live.Shots==previous && Time.realtimeSinceStartup<timeout) yield return null;
            if(live.Shots==previous) {Fail("The live rifle cycle did not release a projectile");yield break;}
            yield return new WaitForSeconds(.47f);
            if(!target.Marked)
            {
                var camera=player.view.transform;
                Physics.Raycast(camera.position,camera.forward,out var hit,10,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                Fail($"A live Unity rifle projectile missed. Muzzle {live.LastMuzzle}, heading {live.LastLaunch}, disc {target.transform.position}, view {camera.position} {camera.forward}, sight hit {hit.collider?.name}");
                yield break;
            }
            if(player.sound.LastCue!="target-mark" || !target.name.Contains("Target"))
            {Fail("The scored target did not emit its original confirmation");yield break;}
            var demo=player.SetAnimationDemo(true);
            var idle=demo.Position;
            demo.Present(132);
            if(demo.BoneCount!=18 || Vector3.Distance(idle,demo.Position)<.5f)
            {Fail("The full-body animation fixture did not skin or locomote");yield break;}
            bool carrying=false;
            for(int frame=150;frame<288 && !carrying;frame+=8)
            {
                demo.Present(frame);
                carrying=demo.Holding;
            }
            if(!carrying) {Fail("The character demo skipped its two-handed box hold");yield break;}
            player.SetAnimationDemo(false);

            var lodge=map.landmarks.First(site=>site.id=="muljon");
            var lodgeAt=ValleyManifest.Point(lodge.at);
            var facing=ValleyManifest.Turn(lodge.yaw);
            if(player.Facilities.PlaceName(lodgeAt,false,false,false)!="MULJON LODGE 1F")
            {Fail("The original lodge and floor label were not given to the tape");yield break;}
            var monitors=FindObjectsByType<ValleyMonitor>();
            if(monitors.Length!=3 || monitors.Any(item=>item.views.Length!=2))
            {Fail("Lobby monitors did not receive both camera angles");yield break;}
            var monitor=monitors.OrderBy(screen=>(screen.transform.position-lodgeAt).sqrMagnitude).First();
            var screenAt=monitor.transform.position+Vector3.up*.24f;
            LookFrom(player,monitor.transform.position+monitor.transform.forward*1.52f,screenAt);
            yield return new WaitForSeconds(.35f);
            if(!monitor.Showing) {Fail("A nearby lobby monitor did not render its native camera feed");yield break;}

            var tent=items.FirstOrDefault(item=>item.kind=="tent");
            var cloth=tent ? tent.GetComponentInChildren<ValleyFabric>() : null;
            if(!cloth || !player.Facilities.InsideTent(tent.transform.position) ||
                player.Facilities.CanEnterTent(tent.transform.position,tent.transform.position,1.62f,false) ||
                !player.Facilities.CanEnterTent(tent.transform.position,tent.transform.position,.39f,true))
            {Fail("Tent posture or impact geometry was missing");yield break;}
            var clothMesh=cloth.GetComponent<MeshFilter>();
            var vertices=clothMesh.sharedMesh.vertices;
            var faces=clothMesh.sharedMesh.triangles;
            var hitPoint=cloth.transform.TransformPoint((vertices[faces[0]]+vertices[faces[1]]+vertices[faces[2]])/3);
            cloth.Hit(hitPoint,cloth.transform.forward,38);
            if(clothMesh.sharedMesh.triangles.Length>=faces.Length)
            {Fail("An impact did not cut a hole in the tent cloth");yield break;}

            var porch=lodgeAt+facing*new Vector3(6.5f,0,-11.5f);
            LookFrom(player,porch,lodgeAt+Vector3.up*3);
            yield return null;
            Capture(player.view,"valley-lodge.png");
            var car=latch.vehicleDoors[0].transform;
            var outside=car.position+car.rotation*new Vector3(3.5f,0,-3.9f);
            LookFrom(player,outside,car.position+Vector3.up*.35f);
            yield return null;
            Capture(player.view,"valley-car.png");

            var burners=items.Where(item=>item.kind=="burner" && item.gasValve).ToArray();
            var pair=burners.GroupBy(item=>item.gasValve).FirstOrDefault(group=>group.Count()==2)?.ToArray();
            if(pair==null) {Fail("The two stove burners were not linked to the same valve");yield break;}
            var valve=pair[0].gasValve;
            if(valve.enabledState) valve.Use();
            pair[0].Use();
            yield return new WaitForSeconds(.52f);
            if(!pair[0].Igniting || pair[0].enabledState || player.sound.LastWorldCue!="stove-click")
            {Fail("A closed stove line did not produce sparks only");yield break;}
            pair[0].Release();
            valve.Use();
            foreach(var burner in pair) burner.Use();
            yield return new WaitForSeconds(.55f);
            if(pair.Any(item=>!item.enabledState)) {Fail("Both stove burners must light with the gas valve open");yield break;}
            valve.Use();
            yield return null;
            if(pair.Any(item=>item.enabledState)) {Fail("Closing the gas valve did not extinguish the burners");yield break;}
            foreach(var burner in pair) burner.Release();

            var basins=items.Where(item=>item.kind=="ceramic" && item.Recipe?.remnant?.Length>0).Take(2).ToArray();
            if(basins.Length!=2) {Fail("Bathroom plumbing data was not linked");yield break;}
            foreach(var basin in basins)
            {
                basin.ToyImpact(1.3f);
                if(basin.Broken) {Fail("Ceramic durability was skipped");yield break;}
                basin.ToyImpact(1.3f);
            }
            if(basins.Any(item=>!item.Broken) || player.Facilities.Leaks!=2 || player.sound.LastWorldCue!="ceramic")
            {Fail("Bathroom breakage did not trigger shards, jet and the recording");yield break;}
            var tank=items.Where(item=>item.kind=="tank").OrderBy(item=>(item.transform.position-lodgeAt).sqrMagnitude).First();
            player.Warp(riverPosition,heading);
            player.HitByBlast(player.transform.position-Vector3.right*7,.40f);
            if(!player.Incapacitated || player.Health>=100 || player.Health<=0 || player.BlastExposure<.35f)
            {Fail("A survivable blast did not knock down the player");yield break;}
            yield return new WaitForSeconds(3.15f);
            if(player.Incapacitated) {Fail("The player did not stand after a survivable blast");yield break;}
            player.Warp(ValleyManifest.Point(map.spawn),0);
            for(int hit=0;hit<3;hit++) tank.ToyImpact(1.1f);
            if(tank.Broken || player.Facilities.ActiveAlarms!=0) {Fail("Tank durability was skipped");yield break;}
            tank.ToyImpact(4.5f);
            yield return new WaitForSeconds(2.10f);
            var stairs=items.Where(item=>item.kind=="woodStair" && item.Burning).ToArray();
            if(!tank.Broken || stairs.Length==0 || !GameObject.Find("Breached wall") ||
                player.Facilities.ActiveAlarms==0 || player.Facilities.ActiveSprinklers==0 || player.Facilities.ScorchCount==0)
            {Fail("The breach, timber fire, fire alarm, sprinklers or persistent soot were missing");yield break;}
            var stream=GameObject.Find("Ceiling sprinkler")?.GetComponent<ParticleSystem>();
            if(!stream || !stream.collision.enabled ||
                stream.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader!=atmosphere ||
                !GameObject.Find("Sprinkler floor mist") || !GameObject.Find("Fire embers"))
            {Fail("The sprinkler jets, rebounding droplets or burning embers were missing");yield break;}
#if UNITY_EDITOR
            if(UnityEditor.ShaderUtil.ShaderHasError(atmosphere) ||
                UnityEditor.ShaderUtil.ShaderHasError(Shader.Find("Valley/River")))
            {Fail("The atmosphere or water shader failed compilation");yield break;}
#endif
            yield return new WaitForSeconds(9.4f);
            if(!stairs.Any(item=>item.Broken) || player.Facilities.ScorchCount==0)
            {Fail("The burning stairs did not collapse or the soot did not persist");yield break;}
            player.FireDamage(100);
            yield return new WaitForSeconds(.17f);
            if(!player.Rewinding || player.sound.LastCue!="rewind") {Fail("The death rewind and sound did not start");yield break;}
            yield return new WaitForSeconds(player.sound.RewindDuration+.25f);
            if(player.Rewinding || player.Health!=100 || Vector3.Distance(player.transform.position,ValleyManifest.Point(map.spawn))>.25f ||
                !tank.Broken) {Fail("Respawn did not return to the valley or preserve scene damage");yield break;}

            var line="PASS: Unity tape, original font and location, 16-joint hands, supported props, car glass and locks, four-stage isolated body deformation, player and NPC car projectiles, projectile and chime, 18-joint character demo, all launchers, inventory, ADS, supply, swimming and bubbles, sinking mini-car, CCTV, cloth, stove, fixtures, blast recovery, alarm, sprinklers, soot, timber collapse and rewind.";
            Debug.Log(line);
            File.WriteAllText(Path.Combine(folder,"play-mode.txt"),line);
            Exit(0);
        }

        string CheckControls(ValleyPlayer player)
        {
            var map=player.world.Map;
            var gear=player.Equipment;
            var origin=ValleyManifest.Point(map.spawn);
            player.Warp(origin,0);
            player.Step(1/60f,new ValleyPlayer.Controls {slot=2});
            Advance(player,.28f);
            if(gear.Selected!=2 || gear.Ammo!=5 || !gear.Visible) return "Pistol not available after spawning";
            player.Step(1/60f,new ValleyPlayer.Controls {range=true});
            if(!player.InRange || player.MarkedCount!=0) return "F did not start a fresh range round";
            Advance(player,.28f);
            if(FindObjectsByType<MeshRenderer>().Any(item=>item.name=="Mini-car being loaded"))
                return "A spare loading mesh was visible on the pistol";
            if(!player.sound.HasCue("booster")) return "The booster was missing from the Unity audio set";
            var reticle=gear.ReticleOffset;
            Advance(player,.21f);
            if((reticle-gear.ReticleOffset).sqrMagnitude<.000000001f || gear.ReticleOffset.magnitude>.00351f)
                return "The hip reticle did not drift within its small screen range";
            if(Vector3.Distance(gear.Grip,player.hands.WeaponRight.PalmContact)>.022f)
                return "The right palm did not touch the pistol grip";
            var hip=player.view.fieldOfView;
            player.Step(1/60f,new ValleyPlayer.Controls {aim=true});
            Advance(player,.31f);
            if(!gear.Aiming || gear.Aim<.94f || player.view.fieldOfView>=hip-4) return "RMB did not enter ADS";
            Capture(player.view,"valley-pistol-ads.png");
            player.Step(1/60f,new ValleyPlayer.Controls {aim=true,motor=true});
            Advance(player,.74f);
            if(gear.Powered) return "Pistol motor did not toggle";
            player.Step(1/60f,new ValleyPlayer.Controls {trigger=true});
            Advance(player,.24f);
            if(gear.Shots!=0 || gear.Ammo!=5 || player.sound.LastCue!="jam") return "Unpowered pistol launched a car";
            player.Step(1/60f,new ValleyPlayer.Controls {motor=true});
            Advance(player,.73f);
            var beforeShots=gear.Shots;
            var fingers=player.hands.WeaponRight.model.GetComponentsInChildren<Transform>(true);
            var index=fingers.First(joint=>joint.name=="Index.PIP" || joint.name.StartsWith("Index") && joint.name.EndsWith("02"));
            var middle=fingers.First(joint=>joint.name=="Middle.PIP" || joint.name.StartsWith("Middle") && joint.name.EndsWith("02"));
            var indexAtRest=index.localRotation;
            var middleAtRest=middle.localRotation;
            player.Step(1/60f,new ValleyPlayer.Controls {trigger=true,triggerHeld=true});
            Advance(player,.075f,new ValleyPlayer.Controls {triggerHeld=true});
            if(gear.Shots!=beforeShots || player.sound.BoosterCharge<.35f || player.sound.FeederCue!=null)
                return "The booster did not rise before the belt and release";
            Advance(player,.102f,new ValleyPlayer.Controls {triggerHeld=true});
            if(!gear.CarOnTrack || player.sound.FeederCue!="motor-pistol" || player.sound.BoosterCharge<.92f)
                return "The pistol did not feed its leading mini-car at the top of the spin-up";
            if(Quaternion.Angle(index.localRotation,indexAtRest)<5 || Quaternion.Angle(middle.localRotation,middleAtRest)>2)
                return "The index finger did not move independently of the grip";
            Capture(player.view,"valley-pistol-track.png");
            Advance(player,.70f,new ValleyPlayer.Controls {triggerHeld=true});
            if(gear.Ammo!=0 || gear.Shots!=5 || player.sound.LastCue!="shot-pistol") return "Pistol trigger or sound failed";
            if(Vector3.Angle(gear.LastLaunch,gear.LastRailHeading)>.03f ||
                Vector3.Dot(gear.LastLaunch,player.view.transform.up)<-.013f)
                return "The pistol launched downwards off its visible channel";
            player.Step(1/60f,new ValleyPlayer.Controls {reload=true,reloadHeld=true});
            Advance(player,3.04f);
            if(gear.Ammo!=5 || gear.Discarded!=1 || player.sound.LastCue!="seat") return "Empty pistol cartridge did not reload and eject";

            player.Step(1/60f,new ValleyPlayer.Controls {slot=1});
            Advance(player,.63f);
            if(gear.Selected!=1 || gear.Ammo!=6 || gear.Reserve!=18) return "Rifle switch or inventory failed";
            Capture(player.view,"valley-rifle-grip.png");
            if(gear.SupportHand is not ValleyHandContact rifleGrip ||
                Vector3.Distance(rifleGrip.Point,player.hands.WeaponLeft.PalmContact)>.022f)
                return $"The rifle support palm missed the front handle by {Vector3.Distance(gear.SupportHand?.Point??Vector3.zero,player.hands.WeaponLeft.PalmContact):0.000} m";
            player.Step(1/60f,new ValleyPlayer.Controls {trigger=true});
            Advance(player,.25f);
            if(gear.Ammo!=5 || player.sound.LastCue!="shot-rifle") return "Rifle shot did not fire";
            gear.ClearProjectiles();
            player.Step(1/60f,new ValleyPlayer.Controls {reload=true,reloadHeld=true});
            Advance(player,.91f);
            Capture(player.view,"valley-rifle-loading.png");
            Advance(player,2.05f);
            if(gear.Ammo!=6 || gear.Reserve!=17 || gear.Busy || player.sound.LastCue!="rifle-latch")
                return "Rifle manual loading sequence or inventory failed";

            player.Step(1/60f,new ValleyPlayer.Controls {slot=3});
            Advance(player,.63f);
            if(gear.Selected!=3 || gear.Ammo!=20 || gear.Total!=56) return "SMG switch or capacity failed";
            Capture(player.view,"valley-smg-grip.png");
            if(gear.SupportHand is not ValleyHandContact smgGrip ||
                Vector3.Distance(smgGrip.Point,player.hands.WeaponLeft.PalmContact)>.022f)
                return $"The SMG support palm missed the front handle by {Vector3.Distance(gear.SupportHand?.Point??Vector3.zero,player.hands.WeaponLeft.PalmContact):0.000} m";
            player.Step(1/60f,new ValleyPlayer.Controls {trigger=true});
            Advance(player,.245f);
            if(gear.Ammo!=19 || player.sound.LastCue!="shot-smg" ||
                Vector3.Angle(gear.LastLaunch,gear.LastRailHeading)>.03f ||
                Vector3.Dot(gear.LastLaunch,player.view.transform.up)<-.013f)
                return "SMG hip fire did not exit along its visible rail";
            var mounted=gear.Magazine.localPosition;
            player.Step(1/60f,new ValleyPlayer.Controls {inspect=true});
            Advance(player,3.37f);
            if(!gear.InspectionMotor || Vector3.Distance(mounted,gear.Magazine.localPosition)<.13f)
                return "SMG inspection did not detach the magazine and start the housing motor";
            var still=gear.Magazine.GetChild(1).localRotation;
            Advance(player,.31f);
            if(Quaternion.Angle(still,gear.Magazine.GetChild(1).localRotation)>.05f)
                return "The detached spiral elevator moved during the housing test";
            if(gear.VisibleLaunchers!=1) return "More than one launcher was visible after switching";
            gear.ClearProjectiles();
            Capture(player.view,"valley-smg-inspect.png");
            Advance(player,2.00f);
            if(gear.Busy || Vector3.Distance(mounted,gear.Magazine.localPosition)>.015f) return "SMG inspection never reseated";
            player.Step(1/60f,new ValleyPlayer.Controls {reload=true,reloadHeld=true});
            Advance(player,3.25f);
            if(gear.Ammo!=16 || gear.Total!=55 || gear.Discarded!=1) return "Partial SMG cartridge was not saved";

            var crate=player.Resupply.RangeCrate;
            player.Warp(crate+Vector3.right*1.26f,-90,31);
            Advance(player,.32f);
            player.Step(1/60f,new ValleyPlayer.Controls {reload=true,reloadHeld=true});
            Advance(player,.165f,new ValleyPlayer.Controls {reloadHeld=true});
            var flaps=GameObject.Find("Target range carton flaps").transform;
            if(flaps.GetChild(0).TransformDirection(Vector3.back).y<.3f)
                return "The carton flaps rotated through the box instead of lifting outward";
            Advance(player,.59f,new ValleyPlayer.Controls {reloadHeld=true});
            if(player.Resupply.CrateOpen<.95f || player.sound.SearchBank!="crate")
                return "Range carton did not open or play its recording";
            Capture(player.view,"valley-range-resupply.png");
            Advance(player,.53f);
            if(player.Resupply.CrateOpen>.02f || gear.Total!=55) return "Cancelled resupply changed inventory or left the carton open";
            player.Step(1/60f,new ValleyPlayer.Controls {reload=true,reloadHeld=true});
            Advance(player,2.62f,new ValleyPlayer.Controls {reloadHeld=true});
            if(gear.Total!=95 || player.Resupply.Busy) return "Holding R did not add two magazines after 2.4 seconds";
            Advance(player,.5f);
            player.Step(1/60f,new ValleyPlayer.Controls {range=true});
            if(player.InRange || Vector3.Distance(player.transform.position,origin)>.35f) return "F did not return to the valley";
            player.Step(1/60f,new ValleyPlayer.Controls {z=true});
            Advance(player,.30f);
            if(!player.Prone || player.view.transform.localPosition.y>.69f) return "Z did not toggle prone on dry land";
            player.Step(1/60f,new ValleyPlayer.Controls {z=true});

            Vector3? pool=null;
            foreach(var bank in map.river.OrderBy(bank=>Mathf.Abs(bank.z-map.spawn[2])))
            {
                var at=new Vector3((bank.left+bank.right)*.5f,0,-bank.z);
                var water=map.WaterLevel(at);
                at.y=water-.65f;
                if(!map.Walkable(at) || !Physics.Raycast(at+Vector3.up*.25f,Vector3.down,out var bottom,8,Physics.DefaultRaycastLayers) ||
                    bottom.point.y>water-1.76f) continue;
                pool=at;
                break;
            }
            if(!pool.HasValue) return "Deep-water test could not find a swimmable river bed";
            player.Warp(pool.Value,0);
            var bubbles=player.Water.BubbleBursts;
            Advance(player,.73f);
            if(!player.Swimming || player.Underwater) return "Player did not float at the surface in deep water";
            player.Step(1/60f,new ValleyPlayer.Controls {z=true});
            Advance(player,1.2f);
            if(!player.Diving || !player.Underwater || player.Air>=19.7f || player.Water.BubbleBursts<=bubbles)
                return "Z did not dive, create bubbles or consume breath";
            Capture(player.view,"valley-dive.png");
            player.Step(1/60f,new ValleyPlayer.Controls {z=true});
            Advance(player,.93f);
            if(player.Diving || player.Underwater || player.Air<19.9f) return "Z did not surface and recover breath";
            player.Warp(origin,0);
            Advance(player,.36f);
            var grip=gear.Grip;
            player.Step(1/60f,new ValleyPlayer.Controls {toss=true});
            Advance(player,.13f);
            if(!gear.OwnsSelection || Vector3.Distance(grip,gear.Grip)<.04f) return "T skipped the launcher throw motion";
            Advance(player,.40f);
            if(gear.OwnsSelection || gear.Visible) return "The launcher did not leave the player's hands";
            gear.RecoverLaunchers();
            return null;
        }

        static void Advance(ValleyPlayer player,float seconds,ValleyPlayer.Controls input=default)
        {
            int steps=Mathf.CeilToInt(seconds*60);
            for(int frame=0;frame<steps;frame++) player.Step(1/60f,input);
        }

        static void LookFrom(ValleyPlayer player,Vector3 cameraFoot,Vector3 target)
        {
            if(Physics.Raycast(cameraFoot+Vector3.up*5,Vector3.down,out var terrain,10,Physics.DefaultRaycastLayers))
                cameraFoot.y=terrain.point.y;
            var ray=target-cameraFoot-Vector3.up*1.62f;
            player.Warp(cameraFoot,Mathf.Atan2(ray.x,ray.z)*Mathf.Rad2Deg,
                -Mathf.Atan2(ray.y,Mathf.Sqrt(ray.x*ray.x+ray.z*ray.z))*Mathf.Rad2Deg);
        }

        void Fail(string message)
        {
            Debug.LogError(message);
            File.WriteAllText(Path.Combine(folder,"play-mode.txt"),message);
            Exit(2);
        }

        string CheckVehicleDamage(ValleyFixture[] items,ValleyFixture[] preferred,ValleyPlayer player,bool previewOnly=false)
        {
            var doors=preferred.Concat(items.Where(item=>item.kind=="carDoor" && !preferred.Contains(item))).ToArray();
            if(doors.Length<2) return "Missing independently damageable parked cars";
            MeshFilter Paint(ValleyFixture item)=>item.GetComponentsInChildren<MeshFilter>()
                .First(filter=>filter.GetComponentInParent<ValleyFixture>()==item &&
                    filter.GetComponent<MeshRenderer>().sharedMaterial.name=="Automotive lacquer");
            var viewFrom=preferred[0].transform.position+preferred[0].transform.rotation*new Vector3(3.5f,0,-3.9f);
            doors=preferred.OrderBy(item=>(Paint(item).GetComponent<MeshRenderer>().bounds.center-viewFrom).sqrMagnitude)
                .Concat(items.Where(item=>item.kind=="carDoor" && !preferred.Contains(item))).ToArray();
            var painted=Paint(doors[0]);
            var other=doors.Skip(1).Select(Paint).FirstOrDefault(filter=>filter.sharedMesh==painted.sharedMesh);
            if(!other) return "Missing a second instance of the same painted door";
            var neighbor=other.sharedMesh;
            var neighborRest=neighbor.vertices;
            var target=painted.GetComponent<MeshRenderer>().bounds.center;
            target.y=doors[0].transform.position.y+.32f;
            var vertices=painted.sharedMesh.vertices;
            var normals=painted.sharedMesh.normals;
            int index=Enumerable.Range(0,vertices.Length)
                .Where(i=>Mathf.Abs(painted.transform.TransformDirection(normals[i]).y)<.25f &&
                    Vector3.Dot(painted.transform.TransformDirection(normals[i]),(viewFrom-target).normalized)>.05f)
                .OrderBy(i=>(painted.transform.TransformPoint(vertices[i])-target).sqrMagnitude).DefaultIfEmpty(-1).First();
            if(index<0) return "No painted door vertices";
            var normal=painted.transform.TransformDirection(painted.sharedMesh.normals[index]).normalized;
            var contact=painted.transform.TransformPoint(vertices[index]);
            var liner=doors[0].GetComponentsInChildren<MeshFilter>()
                .Where(filter=>filter.GetComponentInParent<ValleyFixture>()==doors[0] &&
                    filter.GetComponent<MeshRenderer>().sharedMaterial.name=="Textile")
                .SelectMany(filter=>filter.sharedMesh.vertices.Select((p,i)=>new {filter,index=i,at=filter.transform.TransformPoint(p)}))
                .Select(sample=>new {sample,gap=Vector3.Dot(contact-sample.at,normal),
                    tangent=Vector3.ProjectOnPlane(contact-sample.at,normal).sqrMagnitude})
                .Where(sample=>sample.gap>.015f && sample.gap<.28f && sample.tangent<.0144f)
                .OrderBy(sample=>sample.tangent).FirstOrDefault();
            if(liner==null) return "Missing an interior liner behind the struck panel";
            var bodyFoot=contact+Vector3.ProjectOnPlane(normal,Vector3.up).normalized*2.4f;
            bodyFoot.y=doors[0].transform.position.y;
            LookFrom(player,bodyFoot,contact);
            if(previewOnly) return null;
            Capture(player.view,"car-body-before.png");
            float previous=0;
            int previousStage=0;
            for(int hit=0;hit<32;hit++)
            {
                var at=painted.transform.TransformPoint(painted.sharedMesh.vertices[index]);
                doors[0].ToyImpact(.55f,at,-normal);
                var damage=doors[0].GetComponent<ValleyVehicleDamage>();
                if(!damage || damage.MaximumDepth<previous || damage.MaximumDepth>.24001f)
                    return "Vehicle deformation did not accumulate within its limit";
                if(damage.Stage>previousStage && previousStage>0 && damage.MaximumDepth<previous+.003f)
                    return "A new damage stage did not visibly deepen the panel";
                previousStage=damage.Stage;
                previous=damage.MaximumDepth;
            }
            Capture(player.view,"car-body-after.png");
            var linerAfter=liner.sample.filter.transform.TransformPoint(liner.sample.filter.sharedMesh.vertices[liner.sample.index]);
            var steelAfter=painted.transform.TransformPoint(painted.sharedMesh.vertices[index]);
            if(Vector3.Distance(liner.sample.at,linerAfter)<.14f || Vector3.Dot(steelAfter-linerAfter,normal)<.005f)
                return "The crushed door liner crossed the painted exterior";
            var state=doors[0].GetComponent<ValleyVehicleDamage>();
            Debug.Log($"Vehicle damage view: mesh={painted.sharedMesh.name}, contact={contact}, normal={normal}, depth={state.MaximumDepth:F3}");
            if(state.Stage!=4 || state.MaximumDepth<.16f) return "Vehicle did not progress through all damage stages";
            if(!neighborRest.SequenceEqual(neighbor.vertices)) return "Vehicle damage modified a shared neighboring mesh";
            var panes=items.Where(item=>item.kind=="glass" && item.name.StartsWith("Sonata") && !item.Broken).Take(10).ToArray();
            if(panes.Length<10) return "Missing separate vehicle glass and lens fixtures";
            foreach(var pane in panes)
            {
                pane.ToyImpact(2,pane.transform.position,Vector3.forward);
                if(!pane.Broken || pane.gameObject.activeSelf) return "Vehicle glazing retained its collision after shattering";
            }
            return null;
        }

        void Capture(Camera camera,string filename)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
            var previous=RenderTexture.active;
            var bounds=camera.rect;
            using var output=new RenderTextureScope(960,720);
            var pixels=new Texture2D(960,720,TextureFormat.RGBA32,false);
            try
            {
                camera.rect=new Rect(0,0,1,1);
                var request=new RenderPipeline.StandardRequest { destination=output.Target };
                RenderPipeline.SubmitRenderRequest(camera,request);
                RenderTexture.active=output.Target;
                pixels.ReadPixels(new Rect(0,0,960,720),0,0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder,filename),pixels.EncodeToPNG());
            }
            finally
            {
                camera.rect=bounds;
                RenderTexture.active=previous;
                Destroy(pixels);
            }
        }

        sealed class RenderTextureScope : IDisposable
        {
            public RenderTexture Target { get; }
            public RenderTextureScope(int width,int height)
            {
                Target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            }
            public void Dispose() => RenderTexture.ReleaseTemporary(Target);
        }

        static void Exit(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }
    }
}
