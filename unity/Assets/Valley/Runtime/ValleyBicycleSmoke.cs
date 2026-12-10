using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed class ValleyBicycleSmoke:MonoBehaviour
    {
        string folder;
        ValleyPlayer player;
        ValleyBicycle bike;
        readonly System.Collections.Generic.List<string> passed=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args=Environment.GetCommandLineArgs();var i=Array.IndexOf(args,"--valley-bicycle-smoke");
            if(i<0||i+1>=args.Length)return;
            var run=new GameObject("Bicycle play mode verification").AddComponent<ValleyBicycleSmoke>();run.folder=args[i+1];run.StartCoroutine(run.Check());
        }
        internal static void Run(string output)
        {
            var runner=new GameObject("Bicycle play mode verification").AddComponent<ValleyBicycleSmoke>();
            runner.folder=output;runner.StartCoroutine(runner.Check());
        }
        bool Assert(bool condition,string message)
        {
            if(condition){passed.Add(message);Debug.Log("BICYCLE PASS "+message);return true;}
            File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));
            if(bike)File.AppendAllText(Path.Combine(folder,"result.txt"),"\nState: speed "+bike.Speed+" mount "+bike.MountAge+" mode "+bike.visualRider.Mode+" grade "+bike.Motion.Grade);
            Debug.LogError("BICYCLE FAIL "+message);Exit(1);return false;
        }
        static int MountFrames=>Mathf.CeilToInt((ValleyCycleReference.MountDuration+.15f)/Time.fixedDeltaTime);
        static int ExitFrames=>Mathf.CeilToInt((ValleyCycleReference.DismountDuration+.15f)/Time.fixedDeltaTime);
        IEnumerator Check()
        {
            Directory.CreateDirectory(folder);yield return null;yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();bike=FindAnyObjectByType<ValleyBicycle>();
            if(!Assert(player&&bike&&bike.parts.Length>=49&&bike.wheels.Length==4,"49 articulated parts, four real wheel contacts"))yield break;
            player.PlayTape(false);player.enabled=false;
            yield return new WaitForSeconds(.4f);
            for(int i=0;i<2;i++){
                var parkedWheel=bike.wheels[i];
                if(!Assert(parkedWheel.GetGroundHit(out var hit),"Parked wheel contacts the courtyard: "+i))yield break;
                parkedWheel.GetWorldPose(out var hub,out _);
                var parkedTire=bike.Part(i==0?"front_tire":"rear_tire");
                if(!Assert(Vector3.Distance(parkedTire.transform.position,hub)<.025f,"Visible wheel follows suspension: "+i))yield break;
                if(!Assert(Vector3.Dot(hub-hit.point,hit.normal)>=parkedWheel.radius-.04f,"Tyre clears courtyard surface: "+i))yield break;
            }
            player.HitByBlast(player.transform.position-Vector3.forward,1,true);
            for(var i=0;i<400&&!player.Rewinding;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            var rewindStart=Time.realtimeSinceStartup;
            if(!Assert(player.Rewinding&&player.sound.RewindClipName=="camcorder-rewind"&&player.sound.RewindDuration>8,"Original camcorder recording holds blue screen"))yield break;
            while(Time.realtimeSinceStartup-rewindStart<player.sound.RewindDuration-.25f){player.Step(Time.unscaledDeltaTime,default);yield return null;}
            if(!Assert(player.Rewinding&&player.Health==0&&player.sound.RewindPlaying,"Blue screen remains until the complete eight second recording ends"))yield break;
            while(player.Rewinding&&Time.realtimeSinceStartup-rewindStart<player.sound.RewindDuration+1){player.Step(Time.unscaledDeltaTime,default);yield return null;}
            if(!Assert(!player.Rewinding&&player.Health==100&&!player.sound.RewindPlaying,"Recorded audio end respawns player once"))yield break;
            File.WriteAllText(Path.Combine(folder,"rewind-duration.txt"),(Time.realtimeSinceStartup-rewindStart).ToString("F3"));
            if(!Assert(bike.sirens.Length==9&&bike.sirens.All(c=>c&&c.length>.5f),"Nine original siren recordings loaded"))yield break;
            var sonatas=FindObjectsByType<ValleyFixture>().Where(f=>f.kind=="carBody"&&f.name.StartsWith("Sonata ")).ToArray();
            var carCount=sonatas.Select(f=>new Vector2(Mathf.Round(f.transform.position.x*10),Mathf.Round(f.transform.position.z*10))).Distinct().Count();
            if(!Assert(carCount==11,"Current Sonata model is placed at all 11 map parking locations"))yield break;
            var car=sonatas.OrderBy(f=>(f.transform.position-ValleyManifest.Point(player.world.Map.spawn)).sqrMagnitude).First();
            player.Warp(car.transform.position+car.transform.rotation*new Vector3(-3.8f,0,-5.1f),0,0);
            player.view.transform.position=car.transform.position+car.transform.rotation*new Vector3(-3.8f,1.5f,-5.1f);
            player.view.transform.LookAt(car.transform.position+Vector3.up*.72f);
            Capture("sonata-in-game.png");
            File.WriteAllText(Path.Combine(folder,"sonata-placement.txt"),carCount+" parked Sonatas in the actual HwayangValley scene. Existing revised geometry retained.");
            var park=bike.transform.position;
            var view=bike.transform.position-bike.Forward*1.5f+bike.Right*1.5f+Vector3.up*.9f;
            player.Warp(view,0,0);player.view.transform.position=view;player.view.transform.LookAt(bike.transform.position+Vector3.up*.55f);
            Capture("01-parked.png");
            player.Warp(bike.transform.position+bike.Right*.78f,0,0);
            player.Step(.016f,new ValleyPlayer.Controls{range=true});
            if(!Assert(player.Bicycle==bike&&!player.GetComponent<CharacterController>().enabled,"F mounts the courtyard bicycle before range teleport"))yield break;
            for(var i=0;i<MountFrames;i++){player.Step(.016f,new ValleyPlayer.Controls{jumpHeld=true});yield return new WaitForFixedUpdate();}
            Capture("02-mounted.png");
            if(!Assert(bike.Ready&&bike.visualRider.Mode=="rest","Stopped rider has one foot on ground and one on pedal"))yield break;
            var heading=bike.transform.eulerAngles.y;
            for(var i=0;i<25;i++){player.Step(.016f,new ValleyPlayer.Controls{move=Vector2.right,jumpHeld=true});yield return new WaitForFixedUpdate();}
            if(!Assert(bike.Steer>25&&Mathf.Abs(Mathf.DeltaAngle(heading,bike.transform.eulerAngles.y))<12,"Stationary steering turns fork without rotating parked frame"))yield break;
            var left=player.hands.left.PalmContact;var right=player.hands.right.PalmContact;
            for(var i=0;i<10;i++){player.Step(.016f,new ValleyPlayer.Controls{look=new Vector2(3,-1)});yield return new WaitForFixedUpdate();}
            if(!Assert(player.hands.BicycleLeftGripError<.05f&&player.hands.BicycleRightGripError<.05f,"Najin hands stay attached during free head look"))yield break;
            for(var i=0;i<10;i++){player.Step(.016f,new ValleyPlayer.Controls{look=new Vector2(-3,1)});yield return new WaitForFixedUpdate();}
            File.WriteAllText(Path.Combine(folder,"hand-positions.txt"),string.Join("\n",player.hands.right.model.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Thumb")||t.name=="Wrist").Select(t=>t.name+" "+bike.transform.InverseTransformPoint(t.position))));
            Debug.Log("BICYCLE HAND ERRORS "+player.hands.BicycleLeftGripError+" "+player.hands.BicycleRightGripError+" thumb "+player.hands.BicycleRightThumbError);
            for(var sirenIndex=0;sirenIndex<9;sirenIndex++)
            {
                player.Step(.016f,new ValleyPlayer.Controls{sirenHeld=true});
                yield return new WaitForSeconds(.08f);
                if(!Assert(bike.SirenIndex==sirenIndex&&bike.SirenPlaying,"RMB rising edge selects siren "+sirenIndex))yield break;
                player.Step(.016f,new ValleyPlayer.Controls{sirenHeld=true});
                if(!Assert(bike.SirenIndex==sirenIndex,"Holding RMB does not advance siren "+sirenIndex))yield break;
                if(sirenIndex==0){Capture("03-siren-thumb.png");if(!Assert(player.hands.BicycleRightThumbError<.018f,"Right thumb pad contacts the red button"))yield break;}
                if(sirenIndex<8){yield return new WaitForSeconds(bike.sirens[sirenIndex].length+.10f);if(!Assert(bike.SirenPlaying,"Held siren repeats"))yield break;}
                if(sirenIndex==8){yield return new WaitForSeconds(bike.sirens[8].length+.2f);if(!Assert(!bike.SirenPlaying&&bike.beacon.intensity==0,"Compilation plays once and lamp stops while RMB remains held"))yield break;}
                player.Step(.016f,default);
                if(sirenIndex<8){if(!Assert(!bike.SirenPlaying&&!bike.SirenHeld,"Releasing the siren stops its loop "+sirenIndex))yield break;yield return new WaitForSeconds(bike.sirens[sirenIndex].length+.15f);}
                if(!Assert(!bike.SirenPlaying&&!bike.SirenHeld,"One-shot audio ends without looping "+sirenIndex))yield break;
            }
            player.Step(.016f,new ValleyPlayer.Controls{sirenHeld=true});yield return new WaitForSeconds(.06f);
            if(!Assert(bike.SirenIndex==0,"Compilation wraps back to siren 1"))yield break;
            player.Step(.016f,default);
            var next=bike.SirenNext;
            player.Step(.016f,new ValleyPlayer.Controls{range=true});
            for(var i=0;i<ExitFrames&&player.Bicycle;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(!player.Bicycle&&bike.SirenNext==next,"Dismount preserves per-bicycle siren sequence"))yield break;
            player.Warp(bike.transform.position+bike.Right*.78f,0,0);player.Step(.016f,new ValleyPlayer.Controls{range=true});
            for(var i=0;i<MountFrames;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            player.Step(.016f,new ValleyPlayer.Controls{sirenHeld=true});yield return new WaitForSeconds(.06f);
            if(!Assert(bike.SirenIndex==next,"Remount continues with the next siren"))yield break;
            player.Step(.016f,default);
            // Move to an open road segment for repeatable dynamic tests.
            yield return SettleOnRoad();
            var start=bike.transform.position;var push=false;var pedal=false;
            for(var i=0;i<250;i++)
            {
                player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up});yield return new WaitForFixedUpdate();
                push|=bike.visualRider.Mode=="push";pedal|=bike.visualRider.Mode=="pedal";
                if(i%25==0)File.AppendAllText(Path.Combine(folder,"wheel-trace.txt"),i+" speed "+bike.Speed+" push "+bike.PushAge+" mount "+bike.MountAge+" "+string.Join(" / ",bike.wheels.Select(w=>"ground "+(w.GetGroundHit(out var contact)?contact.collider.name+" axis "+Vector3.Dot(contact.forwardDir,bike.Forward):"none")+" rpm "+w.rpm+" motor "+w.motorTorque+" brake "+w.brakeTorque))+"\n");
                if(i==25)Capture("04-push-off.png");if(i==180)Capture("05-pedaling.png");
            }
            File.WriteAllText(Path.Combine(folder,"dynamics.txt"),"start "+start+" now "+bike.transform.position+" speed "+bike.Speed+" modes "+push+" "+pedal+" rotation "+bike.transform.eulerAngles);
            if(!Assert(push&&pedal&&bike.Speed>.8f&&Vector3.Distance(start,bike.transform.position)>1.2f,"W pushes off, transitions to pedals and drives real wheels"))yield break;
            var before=bike.Speed;
            for(var i=0;i<25;i++){player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.down});yield return new WaitForFixedUpdate();}
            Capture("06-braking.png");
            if(!Assert(bike.Speed<before&&bike.Brake>.3f,"S applies both animated levers and slows bicycle smoothly"))yield break;
            bike.Body.linearVelocity=bike.Forward*5.7f;var rearLift=0f;
            for(var i=0;i<90;i++){
                player.Step(.02f,new ValleyPlayer.Controls{jumpHeld=true});yield return new WaitForFixedUpdate();
                var rear=bike.At(new Vector3(0,.25f,-.435f));var front=bike.At(new Vector3(0,.25f,.465f));
                rearLift=Mathf.Max(rearLift,rear.y-front.y);
                if(i==7)Capture("06b-hard-stop.png");
            }
            File.WriteAllText(Path.Combine(folder,"rear-lift.txt"),rearLift.ToString("F4"));
            if(!Assert(rearLift>.035f,"Fast hard braking physically lifts the rear wheel"))yield break;
            if(!Assert(Mathf.Abs(bike.Speed)<.6f,"Space performs a hard stop"))yield break;
            // Check reverse after placing both tyres on the road again following the stoppie.
            yield return SettleOnRoad();
            for(var i=0;i<120;i++){player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.down});yield return new WaitForFixedUpdate();}
            Capture("07-foot-reverse.png");
            if(!Assert(bike.Speed<-.05f&&bike.visualRider.Mode=="reverse","Holding S after stopping walks bicycle backwards"))yield break;
            bike.StopControls();bike.Body.linearVelocity=Vector3.zero;
            var tire=bike.Part("front_tire");
            var tireAt=tire.transform.position+bike.transform.up*(-.16f)+bike.Forward*.175f;
            player.Equipment.SpawnProjectile(0,tireAt+bike.Right*.8f,-bike.Right*40,.003f,.35f,true);
            yield return new WaitForSeconds(.15f);
            if(!Assert(tire.Health<tire.maximum,"Live projectile ray path damages the separate tyre mesh"))yield break;
            tire.Hit(70,tire.transform.position,Vector3.right);
            var rim=bike.Part("rear_rim");rim.Hit(60,rim.transform.position,Vector3.right);
            var brake=bike.Part("front_brake");brake.Hit(80,brake.transform.position,Vector3.right);
            var basket=bike.Part("basket");basket.Hit(80,basket.transform.position,Vector3.right*2);
            var siren=bike.Part("siren");siren.Hit(80,siren.transform.position,Vector3.up*2);
            yield return null;
            if(!Assert(tire.Broken&&brake.Broken&&basket.Detached&&bike.SirenBroken&&!bike.SirenPlaying,"Punctures, failed brakes, plastic fractures and broken siren are independent"))yield break;
            Capture("08-part-damage.png");
            if(!Assert(bike.CanRide,"Accessory and tyre damage retain the structural frame and both axles"))yield break;
            yield return SettleOnRoad();
            player.Step(.02f,new ValleyPlayer.Controls{range=true});
            for(var i=0;i<ExitFrames&&player.Bicycle;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(!player.Bicycle,"Rider dismounts the damaged bicycle before remount"))yield break;
            // Hold the fixture upright, clear of the previous projectile and accessory debris.
            bike.StopControls();bike.Body.linearVelocity=Vector3.zero;bike.Body.angularVelocity=Vector3.zero;bike.Body.isKinematic=true;
            var remountAt=ValleyManifest.Point(player.world.Map.rangeSpawn)+new Vector3(12,.04f,12);
            var remountTurn=Quaternion.Euler(0,180,0);
            bike.transform.SetPositionAndRotation(remountAt,remountTurn);bike.Body.position=remountAt;bike.Body.rotation=remountTurn;Physics.SyncTransforms();
            for(var i=0;i<120&&player.Equipment.Busy;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(bike.CanRide&&!player.Equipment.Busy,"Damaged upright fixture has intact axles and the rider has free hands"))yield break;
            player.Warp(bike.transform.position+bike.Right*.8f,0,0);bike.Body.isKinematic=false;bike.Body.WakeUp();
            player.Step(.02f,new ValleyPlayer.Controls{range=true});
            if(!Assert(player.Bicycle==bike,"F mounts the upright damaged bicycle"))yield break;
            for(var i=0;i<MountFrames;i++){player.Step(.02f,new ValleyPlayer.Controls{jumpHeld=true});yield return new WaitForFixedUpdate();}
            Debug.Log($"REMOUNT RESULT rider={player.Bicycle==bike} fall={player.BicycleFall?.name} canRide={bike.CanRide} up={bike.transform.up} health={player.Health}");
            if(!Assert(player.Bicycle==bike,"Damaged bicycle can be remounted while both axles remain attached"))yield break;
            if(!Assert(tire.Broken&&brake.Broken&&basket.Detached&&bike.SirenBroken,"Upright remount preserves the existing component damage"))yield break;
            var riderAt=bike.At(new Vector3(0,1.2f,-.2f));
            player.Equipment.SpawnProjectile(0,riderAt+bike.Right*1.2f,-bike.Right*38,.003f,.35f,true);
            for(var i=0;i<25&&!player.BicycleFall;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(player.BicycleFall&&player.BicycleFall.GetComponentsInChildren<Rigidbody>().Length>=12&&player.BicycleFall.GetComponentsInChildren<CharacterJoint>().Length>=11,"Live projectile ejects a jointed physical rider ragdoll"))yield break;
            for(var i=0;i<60;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();if(i==10)Capture("09-ejection.png");}
            var fall=player.BicycleFall;
            if(fall)File.WriteAllText(Path.Combine(folder,"ragdoll.txt"),"hips "+fall.Hips.position+" head "+fall.Head.position+" max impact "+fall.LargestImpact);
            for(var i=0;i<450&&player.BicycleFall;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(!player.BicycleFall&&player.Health>0,"Physical tumble recovers to a valid standing capsule"))yield break;
            // Use a fresh bicycle for the independent wall crash after the projectile tumble.
            DontDestroyOnLoad(gameObject);
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#else
            UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
#endif
            yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();bike=FindAnyObjectByType<ValleyBicycle>();
            player.PlayTape(false);player.enabled=false;
            yield return new WaitForFixedUpdate();
            player.Warp(bike.transform.position+bike.Right*.8f,0,0);player.Step(.02f,new ValleyPlayer.Controls{range=true});
            for(var i=0;i<MountFrames;i++){player.Step(.02f,new ValleyPlayer.Controls{jumpHeld=true});yield return new WaitForFixedUpdate();}
            yield return SettleOnRoad();
            if(!Assert(player.Bicycle==bike&&bike.CanRide,"Fresh structural bicycle is mounted for the independent wall impact"))yield break;
            var obstacle=GameObject.CreatePrimitive(PrimitiveType.Cube);obstacle.name="Verification collision wall";
            obstacle.transform.SetPositionAndRotation(bike.transform.position+bike.Forward*1.4f+Vector3.up*.7f,Quaternion.LookRotation(bike.Forward));
            obstacle.transform.localScale=new Vector3(4,2,.25f);
            var wallMaterial=new Material(bike.MaterialOf("frame"));wallMaterial.SetColor("_BaseColor",new Color(.35f,.35f,.35f));obstacle.GetComponent<Renderer>().sharedMaterial=wallMaterial;
            bike.Body.linearVelocity=bike.Forward*5.3f;
            for(var i=0;i<100&&!player.BicycleFall;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(player.BicycleFall,"Real rigidbody collision launches rider forwards"))yield break;
            Capture("10-collision-ragdoll.png");
            Destroy(obstacle);
            var wheel=bike.Part("front_rim");wheel.Hit(170,wheel.transform.position,Vector3.forward*7);
            yield return new WaitForSeconds(.15f);
            if(!Assert(wheel.Detached&&!bike.CanRide,"Accumulated major wheel damage detaches axle and prevents remount"))yield break;
            Vector3? pool=null;
            foreach(var bank in player.world.Map.river.OrderBy(row=>Mathf.Abs(row.z-player.world.Map.spawn[2])))
            {
                var at=new Vector3((bank.left+bank.right)*.5f,0,-bank.z);
                var water=player.world.Map.WaterLevel(at);at.y=water-.65f;
                if(!player.world.Map.Walkable(at)||!Physics.Raycast(at+Vector3.up*.25f,Vector3.down,out var floor,8,Physics.DefaultRaycastLayers)||floor.point.y>water-1.76f)continue;
                pool=at;break;
            }
            if(!Assert(pool.HasValue&&player.BicycleFall,"A deep river section is available after the physical crash"))yield break;
            var fallen=player.BicycleFall;var shift=pool.Value-fallen.Hips.position;
            foreach(var limb in fallen.GetComponentsInChildren<Rigidbody>()){limb.position+=shift;limb.linearVelocity=Vector3.zero;limb.angularVelocity=Vector3.zero;}
            for(var frame=0;frame<450&&player.BicycleFall;frame++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            for(var frame=0;frame<50;frame++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(!player.BicycleFall&&player.Swimming&&player.Health>0,"Rider thrown into deep water recovers into swimming"))yield break;
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+passed.Count+" live bicycle assertions\n"+string.Join("\n",passed));Exit(0);
        }
        IEnumerator SettleOnRoad()
        {
            bike.StopControls();
            var at=ValleyManifest.Point(player.world.Map.rangeSpawn)+Vector3.right*3+Vector3.up*.04f;
            var rotation=Quaternion.Euler(0,180,0);
            bike.transform.SetPositionAndRotation(at,rotation);bike.Body.position=at;bike.Body.rotation=rotation;
            bike.Body.linearVelocity=Vector3.zero;bike.Body.angularVelocity=Vector3.zero;
            Physics.SyncTransforms();
            for(var i=0;i<50;i++){player.Step(.02f,new ValleyPlayer.Controls{jumpHeld=true});yield return new WaitForFixedUpdate();}
        }
        void Capture(string name)
        {
            var camera=player.view;var prev=RenderTexture.active;var rect=camera.rect;
            var target=RenderTexture.GetTemporary(1200,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(1200,900,TextureFormat.RGBA32,false);
            try{camera.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1200,900),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());}
            finally{camera.rect=rect;RenderTexture.active=prev;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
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
