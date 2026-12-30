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
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--training-wheel-review")>=0){
                avatar.ThirdPerson=true;yield return TrainingWheels();yield break;
            }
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
        // A physics frame may be several ticks ahead of the last rendered body.
        // Sampling there showed a floating rider at speed. Queue screen work while
        // the simulator continues at its normal rate, then inspect the same posed
        // meshes that the camera saw, after body, wrists and wheel hubs updated.
        sealed class RideView
        {
            internal string trial;
            internal float t,behindBefore,hipLag,offset,wrist,palm,sole,platform,hub,steering;
            internal bool wantLoad,wantReturn,sawLoad,sawReturn,active=true;
            internal int frames,stale,planted,feet,pedals,grips,wheels;
            internal float firstTurn,lastTurn;
            internal ValleyYunmi avatar;
            internal ValleyCycleHand left,right;
            internal System.Text.StringBuilder csv;

            internal RideView(string name,ValleyPlayer rider,System.Text.StringBuilder report)
            {
                trial=name;avatar=rider.GetComponent<ValleyYunmi>();csv=report;
                if(report==null)return;
                var hands=rider.hands.transform;
                left=hands.Find("Najin bicycle left hand")?.GetComponent<ValleyCycleHand>();
                right=hands.Find("Najin bicycle right hand")?.GetComponent<ValleyCycleHand>();
            }

            internal void Request(bool release,ValleyBicycle bike)
            {
                if(release)wantReturn=true;else wantLoad=true;
                if(csv==null||avatar.BicycleAnatomy==null)return;
                var expected=bike.At(avatar.BicycleAnatomy.Hip);
                var delta=avatar.DeformationJoints[0].position-expected;
                behindBefore=Mathf.Max(behindBefore,Mathf.Abs(Vector3.Dot(delta,bike.Forward)));
            }

            internal void Inspect(ValleyBicycle bike,ValleyPlayer rider)
            {
                if(csv==null)return;
                var pose=avatar.BicycleAnatomy;
                var bones=avatar.DeformationJoints;
                if(pose==null||!avatar.ThirdPerson||!bike.Ready||bike.Rider!=rider||rider.Bicycle!=bike||
                   bones==null||bones.Length<25||!bones[0].gameObject.activeInHierarchy){
                    stale++;return;
                }
                frames++;
                var d=bones[0].position-bike.At(pose.Hip);
                var delta=bike.transform.InverseTransformDirection(d);
                hipLag=Mathf.Max(hipLag,Mathf.Abs(delta.z));offset=Mathf.Max(offset,d.magnitude);
                var wristLocal=ValleyCycleHand.P(ValleyCycleHand.Data.wrist);
                wristLocal.z=-wristLocal.z;
                float turn=Quaternion.Angle(bike.steering.localRotation,Quaternion.Euler(0,bike.Steer,0));
                steering=Mathf.Max(steering,turn);
                firstTurn=Mathf.Min(firstTurn,bike.Steer);
                lastTurn=Mathf.Max(lastTurn,bike.Steer);
                for(int i=0;i<2;i++){
                    bool L=i==0;
                    var hand=L?left:right;
                    var pedal=bike.Part(L?"pedal_left":"pedal_right");
                    var prop=bike.Part(L?"training_left":"training_right");
                    var tyre=bike.Part(L?"front_tire":"rear_tire");
                    if(!hand||!hand.gameObject.activeInHierarchy||!pedal||pedal.Detached||
                       !tyre||tyre.Detached||!prop||prop.Detached){stale++;continue;}
                    var arm=L?pose.Left:pose.Right;
                    var elbow=bones[L?4:6].position;
                    var end=2*bones[L?23:24].position-elbow;
                    float joint=Vector3.Distance(hand.transform.TransformPoint(wristLocal),end);
                    // The bar's own contact is independent of the arm solver.
                    float grip=Vector3.Distance(hand.PalmSurface,bike.At(arm.Contact));
                    wrist=Mathf.Max(wrist,joint);palm=Mathf.Max(palm,grip);grips++;
                    var shoe=bones[L?19:20];
                    var ankle=Vector3.up*ValleyNajinAssets.Data.skeleton.ankleOffset;
                    var anchor=shoe.TransformPoint(-ankle);
                    var goal=bike.At(L?pose.Pose.Left:pose.Pose.Right);
                    float target=Vector3.Distance(anchor,goal);
                    sole=Mathf.Max(sole,target);feet++;
                    var foot=shoe.TransformPoint(ValleyCycleReference.BallOffset-ankle);
                    var top=pedal.transform.TransformPoint(Vector3.up*ValleyCycleReference.PlatformHeight);
                    float gap=Vector3.Distance(top,foot);
                    // At rest one foot leaves the crank and bears weight on the ground.
                    bool onPedal=arm.Ground<.001f&&pose.Pose.Mode!="reverse"&&pose.Pose.Mode!="push";
                    if(onPedal){platform=Mathf.Max(platform,gap);pedals++;}
                    if(arm.Ground>.999f)planted++;
                    var wheel=bike.wheels[L?3:2];
                    wheel.GetWorldPose(out var support,out _);
                    bike.wheels[i].GetWorldPose(out var centre,out _);
                    float axisError=Vector3.Distance(support,prop.transform.position);
                    float mainError=Vector3.Distance(centre,tyre.transform.position);
                    hub=Mathf.Max(hub,Mathf.Max(axisError,mainError));wheels+=2;
                    csv.AppendLine(FormattableString.Invariant($"{trial},{Time.frameCount},{t:F3},{(L?"L":"R")},{bike.Speed:F3},{bike.Steer:F3},{turn:F4},{delta.z*1000:F2},{d.magnitude*1000:F2},{joint*1000:F3},{grip*1000:F3},{target*1000:F3},{arm.Ground:F3},{(onPedal?1:0)},{gap*1000:F3},{axisError*1000:F3},{mainError*1000:F3}"));
                }
            }

            internal bool Finish()
            {
                if(csv==null)return sawLoad&&sawReturn;
                bool valid=sawLoad&&sawReturn&&stale==0&&frames>=4&&grips==frames*2&&
                    feet==frames*2&&wheels==frames*4&&pedals>=frames&&hipLag<.16f&&offset<.27f&&
                    steering<.10f&&wrist<.003f&&palm<.004f&&sole<.003f&&platform<.003f&&hub<.003f&&
                    (trial!="Weave"||firstTurn<-.2f&&lastTurn>.2f);
                Debug.Log($"RIDER-CONTACT {trial} frames={frames} stale={stale} grips={grips} pedals={pedals} plant={planted} hubs={wheels} preLateMm={behindBefore*1000:F1} alongMm={hipLag*1000:F2} hipMm={offset*1000:F2} wristMm={wrist*1000:F2} palmMm={palm*1000:F2} soleMm={sole*1000:F2} pedalMm={platform*1000:F2} wheelMm={hub*1000:F2} forkDeg={steering:F3} pass={valid}");
                return valid;
            }
        }
        IEnumerator PresentRide(RideView shot)
        {
            var frame=new WaitForEndOfFrame();
            while(shot.active){
                yield return frame;
                if(!shot.active)yield break;
                shot.Inspect(bike,player);
                if(shot.wantLoad&&!shot.sawLoad){
                    Capture(shot.trial+"-load.png",false);
                    if(shot.csv!=null&&(shot.trial=="Weave"||shot.trial=="BankInside"))
                        Capture(shot.trial+"-grips.png",true,1);
                    shot.sawLoad=true;
                }
                if(shot.wantReturn&&!shot.sawReturn){
                    Capture(shot.trial+"-release.png",true);
                    if(shot.csv!=null&&(shot.trial=="Weave"||shot.trial=="BankPark"))
                        Capture(shot.trial+"-supports.png",true,2);
                    shot.sawReturn=true;
                }
            }
        }
        // Optional mounted input replay. Place only sets the initial
        // conditions. Accelerate, turn, release and brake with player input,
        // leaving the suspension, steering, wheel loads and collisions live.
        IEnumerator TrainingWheels()
        {
            var end=new WaitForFixedUpdate();
            float dt=Time.fixedDeltaTime;
            var samples=new System.Text.StringBuilder("trial,seconds,speed,command,steer,rollDeg,yawDegPerSecond,sideSlip,leftN,rightN,mainContacts,brake,pitchDeg,frontN,rearN\n");
            bool valid=true;
            int loaded=0;
            ramp.transform.localScale=new Vector3(114,.3f,440);
            bool banks=Array.IndexOf(Environment.GetCommandLineArgs(),"--bank-return")>=0;
            var report=Array.IndexOf(Environment.GetCommandLineArgs(),"--rider-contact")>=0?
                new System.Text.StringBuilder("trial,frame,seconds,side,speed,steerDeg,forkErrorDeg,hipLongMm,hipDistanceMm,wristMm,palmMm,soleMm,plantWeight,onPedal,ballToPlatformMm,propHubMm,mainHubMm\n"):null;
            foreach(var test in new[]{
                (key:"Left",speed:5f,sign:-1,bank:0f,weave:false),
                (key:"Right",speed:8f,sign:1,bank:0f,weave:false),
                (key:"Weave",speed:16f,sign:1,bank:0f,weave:true),
                (key:"BankBrake",speed:10f,sign:-1,bank:6f,weave:false),
                (key:"BankOutside",speed:10f,sign:1,bank:6f,weave:false),
                (key:"BankMirror",speed:10f,sign:1,bank:-6f,weave:false),
                (key:"BankInside",speed:10f,sign:-1,bank:-6f,weave:false),
                (key:"BankPark",speed:10f,sign:-1,bank:6f,weave:false)
            }){
                if(!banks&&test.bank!=0&&test.key!="BankBrake")continue;
                bool park=test.key=="BankPark";
                Place(0,0);
                var bank=Quaternion.AngleAxis(test.bank,Vector3.forward);
                ramp.transform.rotation=bank;
                var up=ramp.transform.up;
                bike.Body.position=ramp.transform.position-ramp.transform.forward*42+up*.19f;
                bike.Body.rotation=Quaternion.LookRotation(-ramp.transform.forward,up);
                Physics.SyncTransforms();
                yield return Drive(Mathf.CeilToInt(.37f/dt),false,true);
                bool sprint=test.speed>12;
                for(int j=0;j<Mathf.CeilToInt(6/dt)&&bike.Rider==player&&bike.Speed<test.speed;j++){
                    player.Step(dt,new ValleyPlayer.Controls{move=Vector2.up,run=sprint});
                    yield return end;
                }
                float launch=bike.Speed,peakRoll=0,peakYaw=0,tail=0,turn=0,reverse=0,slip=0,coast=0;
                float held=test.weave?.48f:.56f;
                float release=held*(test.weave?2:1);
                int count=0,onRoad=0,support=0,unloaded=0,peakUnloaded=0;
                var shot=new RideView(test.key,player,report);
                StartCoroutine(PresentRide(shot));
                int both=0,bothLoaded=0,rearFree=0,peakRearFree=0;
                var start=bike.Forward;
                float low=launch,backward=0,pitchMax=0,settleYaw=0;
                float brakeEnd=release+(park?1.36f:.36f);
                float settle=brakeEnd+.32f;
                for(float t=0;t<settle+.37f&&bike.Rider==player;t+=dt){
                    bool brake=test.bank!=0&&t>held*.61f&&t<brakeEnd;
                    float cmd=t<held?test.sign:t<release?-test.sign:0;
                    player.Step(dt,new ValleyPlayer.Controls{move=new Vector2(cmd,cmd==0||brake?0:1),run=sprint,jumpHeld=brake});
                    yield return end;
                    var forward=bike.Forward;
                    float roll=Vector3.SignedAngle(Vector3.ProjectOnPlane(up,forward),bike.transform.up,forward);
                    float yaw=Vector3.Dot(bike.Body.angularVelocity,up)*Mathf.Rad2Deg;
                    float side=Vector3.Dot(bike.Body.linearVelocity,bike.Right);
                    float left=bike.wheels[3].GetGroundHit(out var l)?l.force:0;
                    float right=bike.wheels[2].GetGroundHit(out var r)?r.force:0;
                    int contact=(bike.wheels[0].isGrounded?1:0)+(bike.wheels[1].isGrounded?1:0);
                    if(contact>0)onRoad++;
                    if(left>2||right>2)support++;
                    float pitch=Vector3.SignedAngle(up,bike.transform.up,bike.Right);
                    float frontN=bike.wheels[0].GetGroundHit(out var front)?front.force:0;
                    float rearN=bike.wheels[1].GetGroundHit(out var rear)?rear.force:0;
                    if(contact==2)both++;
                    if(frontN>2&&rearN>2)bothLoaded++;
                    rearFree=rearN<=2?rearFree+1:0;
                    peakRearFree=Mathf.Max(peakRearFree,rearFree);
                    unloaded=brake&&left<2&&right<2?unloaded+1:0;
                    peakUnloaded=Mathf.Max(peakUnloaded,unloaded);
                    peakRoll=Mathf.Max(peakRoll,Mathf.Abs(roll));
                    peakYaw=Mathf.Max(peakYaw,Mathf.Abs(yaw));
                    slip=Mathf.Max(slip,Mathf.Abs(side));
                    if(t<held)turn=Vector3.SignedAngle(start,forward,up)*test.sign;
                    if(t>=held&&t<release)reverse=Mathf.Max(reverse,-yaw*test.sign);
                    low=Mathf.Min(low,bike.Speed);
                    backward+=Mathf.Max(0,-bike.Speed)*dt;
                    pitchMax=Mathf.Max(pitchMax,Mathf.Abs(pitch));
                    if(t>=settle){
                        settleYaw+=yaw*dt;
                        tail=Mathf.Max(tail,Mathf.Abs(yaw));
                        coast=Mathf.Max(coast,Mathf.Abs(bike.Steer));
                    }
                    shot.t=t;
                    if(!shot.wantLoad&&t>=held*.8f)shot.Request(false,bike);
                    if(!shot.wantReturn&&t>settle+.08f)shot.Request(true,bike);
                    samples.AppendLine(FormattableString.Invariant($"{test.key},{t:F4},{bike.Speed:F3},{cmd:F1},{bike.Steer:F3},{roll:F3},{yaw:F3},{side:F3},{left:F1},{right:F1},{contact},{(brake?1:0)},{pitch:F3},{frontN:F1},{rearN:F1}"));
                    count++;
                }
                // Finish a queued frame before the fixture is moved to the next trial.
                if(shot.wantReturn&&!shot.sawReturn)yield return new WaitForEndOfFrame();
                shot.active=false;
                bool shown=shot.Finish();
                bool pass=shown&&bike.Rider==player&&bike.Ready&&launch>=test.speed-.3f&&count>0&&onRoad>=count*.87f&&
                    (report==null||both>=count*.96f)&&
                    turn>1.6f&&turn<80&&(!test.weave||reverse>1.5f)&&peakRoll<12&&peakYaw<146&&tail<23&&coast<.35f&&
                    (test.bank==0||peakUnloaded*dt<.18f&&slip<1.65f);
                if(banks&&test.bank!=0){
                    // Coasting downhill must not trigger the reverse step or a second turn.
                    bool recovered=shot.sawLoad&&shot.sawReturn&&Mathf.Abs(settleYaw)<3&&backward<.2f&&low>-.65f&&
                        (park?Mathf.Abs(bike.Speed)<.65f:low>0);
                    Debug.Log($"BANK-RETURN {test.key} minV={low:F3} endV={bike.Speed:F3} reversedM={backward:F3} pitchDeg={pitchMax:F2} releaseDeg={settleYaw:F3} pass={recovered}");
                    pass&=recovered;
                }
                Debug.Log($"TRAINING {test.key} v={launch:F2} bank={test.bank:F2} turn={turn:F2} opposite={reverse:F2} peakRoll={peakRoll:F2} yawDeg={peakYaw:F2} releaseYaw={tail:F2} bar={coast:F2} slip={slip:F2} support={support} unloadedMs={peakUnloaded*dt*1000:F0} contacts={onRoad}/{count} both={both} bothLoaded={bothLoaded} rearLightMs={peakRearFree*dt*1000:F0} seated={bike.Rider==player} pass={pass}");
                valid&=pass;
                loaded+=support;
                if(!bike.Rider)break;
            }
            File.WriteAllText(Path.Combine(folder,"Training.csv"),samples.ToString());
            if(report!=null)File.WriteAllText(Path.Combine(folder,"Rider.csv"),report.ToString());
            if(!Assert(valid&&loaded>0,"Mounted steering, reversal, support contact, bank and braking"))yield break;
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+string.Join("\n",passed));
            Exit(0);
        }
        void Capture(string name,bool side,int detail=0)
        {
            var camera=player.view;Camera observer=null;
            if(side)
            {
                observer=new GameObject("Rider posture verification view").AddComponent<Camera>();observer.CopyFrom(camera);observer.enabled=false;
                observer.transform.position=bike.transform.position+bike.Right*3.1f-bike.Forward*.6f+Vector3.up*1.4f;
                observer.transform.LookAt(bike.transform.position+Vector3.up*.80f);observer.fieldOfView=48;camera=observer;
                if(detail!=0){
                    bool hands=detail==1;
                    var focus=hands?(bike.RiderGrip(1)+bike.RiderGrip(-1))*.5f:
                        (bike.Part("training_left").transform.position+bike.Part("training_right").transform.position)*.5f+
                            bike.transform.up*.105f+bike.Forward*.112f;
                    observer.transform.position=focus+bike.Right*(hands?.39f:.59f)+
                        bike.Forward*(hands?.45f:-.61f)+bike.transform.up*(hands?.19f:.195f);
                    observer.transform.LookAt(focus,bike.transform.up);
                    observer.nearClipPlane=.018f;
                }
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
