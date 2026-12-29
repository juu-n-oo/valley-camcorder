using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // Opt-in play-mode checks use actual WheelCollider contacts on a continuous ramp.
    public sealed class ValleyBicycleSlopeSmoke:MonoBehaviour
    {
        string folder;
        ValleyPlayer player;
        ValleyBicycle bike;
        GameObject ramp;
        readonly List<string> passed=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args=Environment.GetCommandLineArgs();var index=Array.IndexOf(args,"--valley-bicycle-slopes");
            if(index<0||index+1>=args.Length)return;
            var run=new GameObject("Bicycle slope play mode verification").AddComponent<ValleyBicycleSlopeSmoke>();
            run.folder=args[index+1];run.StartCoroutine(run.Check());
        }
        bool Assert(bool condition,string message)
        {
            if(condition){passed.Add(message);Debug.Log("BICYCLE SLOPE PASS "+message);return true;}
            File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));
            Debug.LogError("BICYCLE SLOPE FAIL "+message);Exit(1);return false;
        }
        void Place(float degrees,float speed)
        {
            bike.StopControls();
            ramp.transform.rotation=Quaternion.Euler(-degrees,0,0);
            var up=ramp.transform.up;var forward=ramp.transform.forward;
            bike.Body.position=ramp.transform.position-forward*42+up*.19f;
            bike.Body.rotation=Quaternion.LookRotation(-forward,up);
            bike.Body.angularVelocity=Vector3.zero;bike.Body.linearVelocity=forward*speed;
            Physics.SyncTransforms();bike.Body.WakeUp();
        }
        IEnumerator Drive(int frames,bool pedal=false,bool brake=false)
        {
            for(var i=0;i<frames;i++)
            {
                player.Step(.02f,new ValleyPlayer.Controls{move=pedal?Vector2.up:Vector2.zero,jumpHeld=brake});
                yield return new WaitForFixedUpdate();
            }
        }
        void Trace(string name)
        {
            var m=bike.Motion;
            File.AppendAllText(Path.Combine(folder,"dynamics.txt"),name+" speed "+bike.Speed+" grade "+m.Grade+
                " rpm "+m.Cadence+" standing "+m.Standing+" hip "+bike.visualRider.HipCenter+
                " effort "+m.Effort+" breath "+player.sound.BreathBank+" playing "+player.sound.BreathPlaying+
                " active "+m.Active+" passive "+m.BackDriven+" motor "+bike.DriveTorque+"\n");
        }
        void WheelTrace(){File.AppendAllText(Path.Combine(folder,"dynamics.txt"),"up "+bike.transform.up+" velocity "+bike.Body.linearVelocity+" angular "+bike.Body.angularVelocity+"\n");for(var w=0;w<2;w++){var grounded=bike.wheels[w].GetGroundHit(out var hit);File.AppendAllText(Path.Combine(folder,"dynamics.txt"),"wheel "+w+" contact "+grounded+" rpm "+bike.wheels[w].rpm+" brake "+bike.wheels[w].brakeTorque+" normal "+hit.normal+" axis "+hit.forwardDir+" force "+hit.force+"\n");}}
        IEnumerator Check()
        {
            Directory.CreateDirectory(folder);yield return null;yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();bike=FindAnyObjectByType<ValleyBicycle>();
            if(!Assert(player&&bike,"Actual scene player and bicycle loaded"))yield break;
            player.PlayTape(false);player.enabled=false;
            var courtyard=bike.Body.position;var parked=bike.Body.rotation;
            ramp=GameObject.CreatePrimitive(PrimitiveType.Cube);ramp.name="Slope verification road";
            ramp.transform.position=new Vector3(1400,35,1400);ramp.transform.localScale=new Vector3(6,.3f,140);
            var material=new Material(bike.MaterialOf("frame"));material.SetColor("_BaseColor",new Color(.47f,.48f,.43f));
            ramp.GetComponent<Renderer>().sharedMaterial=material;
            bool racing=Array.IndexOf(Environment.GetCommandLineArgs(),"--open-pace")>=0;
            ramp.transform.localScale=new Vector3(22,.3f,racing?928:440);
            if(racing){Physics.SyncTransforms();yield return FleetRun();}
            Place(0,0);player.Warp(bike.transform.position+bike.Right*.78f,0,0);
            player.Step(.02f,new ValleyPlayer.Controls{range=true});yield return Drive(Mathf.CeilToInt((ValleyCycleReference.MountDuration+.15f)/Time.fixedDeltaTime));
            if(!Assert(player.Bicycle==bike&&bike.Ready,"F mounts and settles on the physical test road"))yield break;
            var avatar=player.GetComponent<ValleyYunmi>();
            if(racing){avatar.ThirdPerson=true;yield return PedalRun();yield break;}
            var cam=player.view.transform;
            avatar.ThirdPerson=true;
            var first=Vector3.zero;
            for(int quadrant=0;quadrant<=4;quadrant++)
            {
                if(quadrant>0)for(int n=0;n<3;n++)
                    player.Step(.02f,new ValleyPlayer.Controls{look=new Vector2(30/2.14f,0)});
                yield return Drive(32);
                yield return null;
                var direction=Vector3.ProjectOnPlane(cam.forward,Vector3.up).normalized;
                if(quadrant==0)first=direction;
                var center=cam.position+cam.forward*2.38f;
                File.AppendAllText(Path.Combine(folder,"orbit.txt"),quadrant+" "+direction+" center "+(center-bike.transform.position)+"\n");
                Capture("orbit-"+quadrant+".png",false);
                if(!Assert(Vector3.Angle(direction,Quaternion.Euler(0,90*quadrant,0)*first)<5&&
                    Vector3.ProjectOnPlane(center-bike.transform.position,Vector3.up).magnitude<.12f,
                    "Centered orbit at "+90*quadrant+" degrees"))yield break;
            }
            var wall=new GameObject("Camera clearance fixture").AddComponent<BoxCollider>();
            wall.size=new Vector3(3,3,.1f);wall.transform.SetPositionAndRotation(cam.position+cam.forward,cam.rotation);
            Physics.SyncTransforms();yield return Drive(8);yield return null;
            if(!Assert(Vector3.Dot(cam.position-wall.transform.position,wall.transform.forward)>.15f,"Camera retracts before wall"))yield break;
            Destroy(wall.gameObject);yield return Drive(40);yield return null;
            if(!Assert(Vector3.Distance(cam.position,bike.transform.position)>1.95f,"Orbit recovers after obstruction"))yield break;
            var down=cam.forward.y;
            player.Step(.02f,new ValleyPlayer.Controls{look=new Vector2(0,10)});
            yield return Drive(32);yield return null;
            if(!Assert(cam.forward.y>down+.2f,"Vertical orbit follows mouse"))yield break;
            player.Step(.02f,new ValleyPlayer.Controls{look=new Vector2(0,-10)});
            avatar.ThirdPerson=false;
            foreach(int sign in new[]{-1,1})
            {
                Place(0,3);yield return Drive(6);
                var start=bike.Forward;var spin=bike.WheelAngle;
                for(int n=0;n<20;n++){
                    player.Step(.02f,new ValleyPlayer.Controls{move=new Vector2(sign*.5f,1)});
                    yield return new WaitForFixedUpdate();
                }
                yield return null;
                var turn=Vector3.SignedAngle(start,bike.Forward,Vector3.up);
                var roll=Vector3.Dot(bike.Right,Vector3.up);
                File.AppendAllText(Path.Combine(folder,"orbit.txt"),"turn "+turn+" steer "+bike.Steer+" roll "+roll+" supports "+bike.wheels[2].isGrounded+" "+bike.wheels[3].isGrounded+"\n");
                if(!Assert(turn*sign>1&&bike.Steer*sign>0&&Mathf.Abs(roll)<.055f&&
                    Mathf.Abs(Mathf.DeltaAngle(bike.steering.localEulerAngles.y,bike.wheels[0].steerAngle))<1&&
                    Mathf.Abs(spin-bike.WheelAngle)>10&&bike.wheels[0].isGrounded&&bike.wheels[1].isGrounded,
                    "Turn, fork, roll and rolling tires "+sign))yield break;
            }
            Place(0,3);yield return Drive(250,true);Trace("flat");
            if(!Assert(bike.Motion.Transfer>0,"Pedaling acceleration transfers load forward "+bike.Motion.Transfer))yield break;
            var flatSpeed=bike.Speed;var flatRPM=bike.Motion.Cadence;var flatHip=bike.transform.InverseTransformPoint(bike.visualRider.HipCenter).y;
            if(!Assert(flatSpeed>2&&flatRPM>35&&bike.Motion.Active,"Flat pedaling drives the real wheels"))yield break;
            var low=100f;var high=-100f;
            for(var i=0;i<65;i++){yield return Drive(1,true);low=Mathf.Min(low,bike.Motion.CameraOffset.y);high=Mathf.Max(high,bike.Motion.CameraOffset.y);}
            if(!Assert(high-low>.004f&&high-low<.008f,"Flat pedal strokes produce mild camera bob"))yield break;
            Capture("01-seated-side.png",true);Capture("02-flat-view.png",false);
            Place(10,flatSpeed);yield return Drive(250,true);Trace("uphill");
            var hip=bike.transform.InverseTransformPoint(bike.visualRider.HipCenter).y;
            if(!Assert(bike.Motion.Grade>.13f&&bike.Motion.Climbing&&bike.Motion.Standing>.95f,"Ground contacts identify the uphill grade and rider stands"))yield break;
            if(!Assert(hip-flatHip>.12f&&bike.visualRider.Mode=="climb","Rider lifts hips clear of the saddle"))yield break;
            if(!Assert(bike.Speed>0&&bike.Speed<flatSpeed&&bike.Motion.Cadence<flatRPM*.8f,"Uphill speed and pedal revolutions decrease"))yield break;
            if(!Assert(bike.Motion.Effort>.9f&&player.sound.BreathBank=="runBreathHard"&&player.sound.BreathPlaying,"Steep climbing plays the original hard breathing recording"))yield break;
            if(!Assert(player.hands.BicycleLeftGripError<.05f&&player.hands.BicycleRightGripError<.05f,"Standing hands retain both handlebar contacts"))yield break;
            foreach(var side in new[]{-1,1})
            {
                var a=bike.CrankAngle*Mathf.Deg2Rad;var anatomy=ValleyCycleAnatomy.FromBike(bike);
                var arm=side>0?anatomy.Left:anatomy.Right;
                var actual=bike.At(arm.ShoeMatrix.MultiplyPoint3x4(new Vector3(0,.013f,.075f)));
                var target=bike.At(ValleyCycleReference.PedalPoint(side,a));
                if(!Assert(Vector3.Distance(actual,target)<.008f,"Standing shoe ball follows pedal "+side))yield break;
            }
            Capture("03-standing-side.png",true);Capture("04-uphill-view.png",false);
            var stand=bike.Motion.Standing;Place(0,Mathf.Max(1,bike.Speed));yield return Drive(1,true);
            if(!Assert(Mathf.Abs(stand-bike.Motion.Standing)<.1f,"Crest posture transition begins without snapping"))yield break;
            yield return Drive(180,true);Trace("crest");
            if(!Assert(bike.Motion.Standing<.01f&&Mathf.Abs(bike.transform.InverseTransformPoint(bike.visualRider.HipCenter).y-flatHip)<.01f,"After the crest hips settle back onto the saddle"))yield break;
            Capture("05-crest-seated.png",true);
            Place(-6,1.2f);yield return Drive(150);Trace("gentle descent");
            var gentle=bike.Speed;
            if(!Assert(gentle>1.7f&&bike.Motion.BackDriven&&!bike.Motion.Active,"Gentle downhill accelerates without W and back-drives the crank"))yield break;
            if(!Assert(Mathf.Abs(bike.DriveTorque)<.001f&&Mathf.Abs(bike.wheels[0].motorTorque)<.001f&&Mathf.Abs(bike.wheels[1].motorTorque)<.001f,"Downhill acceleration has zero pedal motor torque"))yield break;
            Place(-12,1.2f);var crank=bike.CrankAngle;yield return Drive(150);Trace("steep descent");
            if(!Assert(bike.Speed>gentle+.5f&&bike.CrankAngle-crank>90&&bike.Motion.Cadence>10,"Steeper downhill adds more gravity acceleration and passive revolutions"))yield break;
            Capture("06-downhill-view.png",false);
            var before=bike.Speed;for(var sample=0;sample<12;sample++){yield return Drive(25,false,true);if(sample==0&&!Assert(bike.Motion.Transfer<0,"Braking shifts hips rearward "+bike.Motion.Transfer))yield break;Trace("downhill brake "+sample);WheelTrace();}Capture("07-downhill-brake.png",true);
            if(!Assert(Mathf.Abs(bike.Speed)<.35f&&!bike.Motion.BackDriven&&bike.Motion.Cadence<.5f,"Braking on a descent slows the wheels and stops passive pedaling"))yield break;
            if(!Assert(bike.Rider==player&&player.Bicycle==bike&&Vector3.Dot(bike.transform.up,ramp.transform.up)>.95f,"Hard braking retains the rider and returns both tyres to the road"))yield break;
            var sprint=bike.sprintSpeed;var scale=bike.accelerationScale;
            var baseline=0f;
            for(int trial=0;trial<2;trial++){
                bike.sprintSpeed=trial==0?10.3f:sprint;
                bike.accelerationScale=trial==0?1:scale;
                Place(0,3);
                for(int n=0;n<320;n++){
                    player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up,run=true});
                    yield return new WaitForFixedUpdate();
                }
                Trace("sprint "+trial);
                if(trial==0)baseline=bike.Speed;
                else if(!Assert(bike.Speed>baseline+.2f,"Flat sprint exceeds previous drive settings"))yield break;
            }
            // StandingPoint requires authored walkable land. Return from the off-map ramp.
            bike.StopControls();bike.Body.position=courtyard;bike.Body.rotation=parked;
            bike.Body.linearVelocity=Vector3.zero;bike.Body.angularVelocity=Vector3.zero;
            Physics.SyncTransforms();bike.Body.WakeUp();yield return Drive(55,false,true);
            avatar.ThirdPerson=true;
            yield return Drive(25);yield return null;Capture("courtyard-ride.png",false);
            player.Step(.02f,new ValleyPlayer.Controls{range=true});
            File.AppendAllText(Path.Combine(folder,"orbit.txt"),"exit "+player.Prompt+" "+bike.transform.position+"\n");
            for(int n=0;player.Bicycle&&n<Mathf.CeilToInt((ValleyCycleReference.DismountDuration+.2f)/Time.fixedDeltaTime);n++)
                yield return Drive(1);
            yield return null;Capture("08-courtyard.png",false);
            if(!Assert(!player.Bicycle&&!bike.Rider&&avatar.ThirdPerson,"Dismount returns to walking in third person"))yield break;
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+passed.Count+" live bicycle slope assertions\n"+string.Join("\n",passed));Exit(0);
        }
        float carPace,carBoost;
        IEnumerator FleetRun(){
            var start=ramp.transform.position+Vector3.up*.15f-Vector3.forward*94;
            int count=0;
            // Run the player drive function with real hull, ground and cast
            // filters. Sample final full seconds, also verify displacement.
            // The four exported scout shells have non-consecutive keys.
            // Exercise exactly the same catalogue as the vehicle menu.
            int wheeled=HouseKit.Houses.Length,standard=2*wheeled;
            int fleet=standard+HouseKit.Scouts.Length;
            for(int c=0;c<fleet;c++){
                var kit=new HouseKit();
                if(c<standard)kit.Preset(HouseKit.Houses[c%wheeled],c>=wheeled);
                else kit.ScoutSet(HouseKit.Scouts[c-standard]);
                string key=c<standard?(c<wheeled?"H":"T")+kit.hull:"S"+kit.scout;
                if(c>=standard&&kit.scout!=HouseKit.Scouts[c-standard]){
                    Assert(false,"Invalid scout key at position "+c);yield break;
                }
                player.Warp(start-Vector3.right*1.5f,0,0);
                var car=ValleyHouseArmor.Spawn(player,start,Vector3.forward,kit);
                car.ReviewDrive=true;car.RollingStart();
                Physics.SyncTransforms();
                float road=0,fast=0;
                for(int tick=0;tick<420;tick++){
                    bool surge=tick>=195;
                    var prev=car.transform.position;
                    car.Drive(.02f,1,0,surge,false,false,false,false);
                    float distance=Vector3.Dot(car.transform.position-prev,Vector3.forward);
                    if(tick>=145&&tick<195)road+=distance;
                    if(tick>=370)fast+=distance;
                    if(tick%25==24)yield return null;
                }
                float travel=Vector3.Dot(car.transform.position-start,Vector3.forward);
                carPace=Mathf.Max(carPace,road);
                carBoost=Mathf.Max(carBoost,fast);
                bool passed=travel>45&&road>=5.8f&&fast>road*1.49f&&!car.Flooded;
                if(passed)count++;
                Debug.Log($"ROAD HULL key={key} ride={road:F3} boost={fast:F3} x={travel:F2} pass={passed}");
                car.Release();car.gameObject.SetActive(false);Destroy(car.gameObject);
                yield return null;
            }
            if(!Assert(count==fleet&&carPace>16&&carBoost>26,"All land patrols cover a straight and attain both cruise speeds"))yield break;
        }

        IEnumerator PedalRun(){
            var end=new WaitForFixedUpdate();
            var avatar=player.GetComponent<ValleyYunmi>();
            bool valid=true;
            float pace=0,boost=0;
            float tick=Time.fixedDeltaTime;
            for(int mode=0;mode<2;mode++){
                bool sprint=mode==1;
                Place(0,0);yield return Drive(27);
                float travel=0,measured=0,peakRPM=0,high=0,side=0,angle=0;
                var line=bike.Body.position;int firstAir=-1;
                // Physics may run several times before a character is skinned.
                // Observe the rig at presentation, without skipping over any fixed steps.
                float maxAlong=0,maxOffset=0;
                int samples=0;
                bool pictured=false,checking=true;
                IEnumerator ObserveRide(){
                    var fence=new WaitForEndOfFrame();
                    while(checking){
                        yield return fence;
                        if(!checking)yield break;
                        if(bike.Rider!=player||bike.Speed<12||avatar.BicycleAnatomy==null)continue;
                        var hip=avatar.DeformationJoints[0].position;
                        var reference=ValleyCycleAnatomy.WorldPoint(bike,avatar.BicycleAnatomy.Hip);
                        maxOffset=Mathf.Max(maxOffset,Vector3.Distance(hip,reference));
                        maxAlong=Mathf.Max(maxAlong,Mathf.Abs(Vector3.Dot(hip-reference,bike.Forward)));
                        samples++;
                        if(!pictured&&travel>=(sprint?172:100)){
                            pictured=true;
                            Capture(sprint?"Sprint.png":"Cruise.png",true);
                        }
                    }
                }
                StartCoroutine(ObserveRide());
                int contacts=0,total=0;
                for(float time=0;time<12;time+=tick){
                    var p=bike.Body.position;
                    player.Step(tick,new ValleyPlayer.Controls{move=Vector2.up,run=sprint});
                    yield return end;
                    float step=bike.Body.position.z-p.z;
                    travel+=step;
                    var drift=bike.Body.position.x-line.x;
                    side=Mathf.Max(side,Mathf.Abs(drift));
                    float yaw=Vector3.SignedAngle(Vector3.forward,Vector3.ProjectOnPlane(bike.Forward,Vector3.up),Vector3.up);
                    angle=Mathf.Max(angle,Mathf.Abs(yaw));
                    int index=Mathf.RoundToInt(time/tick);
                    bool lost=!bike.wheels[0].isGrounded||!bike.wheels[1].isGrounded;
                    bool left=firstAir<0&&lost;
                    if(left)firstAir=index;
                    if(index%50==0||left)Debug.Log($"CYCLE TRACE sprint={sprint} t={time:F2} z={travel:F2} v={bike.Speed:F2} dx={drift:F3} height={bike.Body.position.y-line.y:F3} yaw={yaw:F3} steer={bike.Steer:F2} up={bike.transform.up.y:F4} airborne={lost}");
                    if(time>=10){measured+=step;total++;if(bike.wheels[0].isGrounded&&bike.wheels[1].isGrounded)contacts++;}
                    peakRPM=Mathf.Max(peakRPM,bike.Motion.Cadence);
                    high=Mathf.Max(high,bike.Speed);
                }
                checking=false;
                // The artist's fit allows up to 114 mm of forward reach and 217 mm of compression.
                bool together=pictured&&samples>=25&&maxAlong<.16f&&maxOffset<.27f;
                Debug.Log($"ROAD POSE sprint={sprint} frames={samples} forward={maxAlong:F4} offset={maxOffset:F4} pass={together}");
                valid&=together;
                float result=measured/(total*tick);
                if(sprint)boost=result;else pace=result;
                bool run=bike.Rider==player&&player.Bicycle==bike&&bike.CanRide&&peakRPM<134&&contacts>=total*.9f&&
                    result>(sprint?carBoost:carPace)+.7f&&side<2.5f;
                var from=bike.Body.position;
                float brake=0;
                for(;brake<8&&Mathf.Abs(bike.Speed)>.15f;brake+=tick){
                    player.Step(tick,new ValleyPlayer.Controls{jumpHeld=true});yield return end;
                }
                float stop=(bike.Body.position-from).magnitude;
                run&=brake<6&&bike.Rider==player&&bike.transform.up.y>.86f;
                valid&=run;
                Debug.Log($"ROAD CYCLE sprint={sprint} mps={result:F3} peak={high:F3} rpm={peakRPM:F2} wheels={contacts}/{total} x={travel:F2} stop={stop:F2} seconds={brake:F3} drift={side:F3} yaw={angle:F2} firstAir={firstAir} seated={bike.Rider==player} pass={run}");
            }
            Debug.Log($"ROAD VERDICT bike={pace:F3}/{boost:F3} car={carPace:F3}/{carBoost:F3} pass={valid}");
            if(!Assert(valid,"A grounded bicycle beats the quickest patrol in both gears, brakes and retains the rider"))yield break;
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+string.Join("\n",passed));Exit(0);
        }
        void Capture(string name,bool side)
        {
            var camera=player.view;Camera observer=null;
            if(side)
            {
                observer=new GameObject("Rider posture verification view").AddComponent<Camera>();observer.CopyFrom(camera);observer.enabled=false;
                observer.transform.position=bike.transform.position+bike.Right*3.1f-bike.Forward*.6f+Vector3.up*1.4f;
                observer.transform.LookAt(bike.transform.position+Vector3.up*.80f);observer.fieldOfView=48;camera=observer;
            }
            var previous=RenderTexture.active;var rect=camera.rect;
            var target=RenderTexture.GetTemporary(1200,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(1200,900,TextureFormat.RGBA32,false);
            try
            {
                camera.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});
                RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1200,900),0,0);pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());
            }
            finally{camera.rect=rect;RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(target);if(observer)Destroy(observer.gameObject);}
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
