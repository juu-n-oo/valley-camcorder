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
            ramp=GameObject.CreatePrimitive(PrimitiveType.Cube);ramp.name="Slope verification road";
            ramp.transform.position=new Vector3(1400,35,1400);ramp.transform.localScale=new Vector3(6,.3f,140);
            var material=new Material(bike.MaterialOf("frame"));material.SetColor("_BaseColor",new Color(.47f,.48f,.43f));
            ramp.GetComponent<Renderer>().sharedMaterial=material;
            Place(0,0);player.Warp(bike.transform.position+bike.Right*.78f,0,0);
            player.Step(.02f,new ValleyPlayer.Controls{range=true});yield return Drive(Mathf.CeilToInt((ValleyCycleReference.MountDuration+.15f)/Time.fixedDeltaTime));
            if(!Assert(player.Bicycle==bike&&bike.Ready,"F mounts and settles on the physical test road"))yield break;
            Place(0,3);yield return Drive(250,true);Trace("flat");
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
            var before=bike.Speed;for(var sample=0;sample<12;sample++){yield return Drive(25,false,true);Trace("downhill brake "+sample);WheelTrace();}Capture("07-downhill-brake.png",true);
            if(!Assert(Mathf.Abs(bike.Speed)<.35f&&!bike.Motion.BackDriven&&bike.Motion.Cadence<.5f,"Braking on a descent slows the wheels and stops passive pedaling"))yield break;
            if(!Assert(bike.Rider==player&&player.Bicycle==bike&&Vector3.Dot(bike.transform.up,ramp.transform.up)>.95f,"Hard braking retains the rider and returns both tyres to the road"))yield break;
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+passed.Count+" live bicycle slope assertions\n"+string.Join("\n",passed));Exit(0);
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
