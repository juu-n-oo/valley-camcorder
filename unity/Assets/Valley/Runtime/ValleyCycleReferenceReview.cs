using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 // Explicitly opt-in, exercising the real F flow, imported meshes and wheel contacts.
 public sealed class ValleyCycleReferenceReview:MonoBehaviour
 {
  string folder;ValleyPlayer player;ValleyBicycle bike;ValleyYunmi yunmi;
  readonly List<string> passed=new();
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){
   var args=Environment.GetCommandLineArgs();var i=Array.IndexOf(args,"--valley-cycle-reference-review");
   if(i<0||i+1>=args.Length)return;
   var review=new GameObject("Video bicycle motion verification").AddComponent<ValleyCycleReferenceReview>();
   review.folder=args[i+1];review.StartCoroutine(review.Check());
  }
  bool Require(bool ok,string message){
   if(ok){passed.Add(message);Debug.Log("CYCLE REFERENCE PASS "+message);return true;}
   File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));
   File.AppendAllText(Path.Combine(folder,"result.txt"),"\nState: mounted="+(player.Bicycle!=null)+" age="+bike.DismountAge+" mode="+bike.visualRider.Mode+" player="+player.transform.position+" bicycle="+bike.transform.position+" capsule="+player.GetComponent<CharacterController>().enabled+" prompt="+player.Prompt);
   Debug.LogError("CYCLE REFERENCE FAIL "+message);Exit(1);return false;
  }
  IEnumerator Frames(int n,ValleyPlayer.Controls controls){
   for(int i=0;i<n;i++){player.Step(.02f,controls);yield return new WaitForFixedUpdate();}
  }
  IEnumerator Check(){
   Directory.CreateDirectory(folder);
#if UNITY_EDITOR
   UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
   yield return null;yield return null;
   player=FindAnyObjectByType<ValleyPlayer>();bike=FindAnyObjectByType<ValleyBicycle>();yunmi=player.GetComponent<ValleyYunmi>();
   player.PlayTape(false);player.enabled=false;yunmi.ThirdPerson=true;
   yield return Frames(80,default);
   if(!Require(bike.wheels[0].isGrounded&&bike.wheels[1].isGrounded,"Parked tyre contacts remain stable"))yield break;
   foreach(var side in new[]{1,-1}){
    var tag=side>0?"left":"right";
    var origin=bike.At(new Vector3(side*.78f,0,.06f));
    player.Warp(origin,Quaternion.LookRotation(bike.Forward).eulerAngles.y,10);
    player.Step(.02f,new ValleyPlayer.Controls{range=true});
    var first=bike.visualRider.PoseData;
    if(!Require(player.Bicycle==bike&&Mathf.Sign(bike.MountSide)==side&&Mathf.Abs(first.Hip.x-side*.78f)<.01f,"F begins from the "+tag+" approach without a hip teleport"))yield break;
    yield return Frames(30,default);yield return null;Capture(tag+"-01-cross-frame.png",true);
    var crossing=bike.visualRider.PoseData;
    if(!Require(crossing.Grip>.99f&&(side>0?crossing.Right.y:crossing.Left.y)>.5f&&(side>0?crossing.Left.y:crossing.Right.y)<.01f,"Handlebar grip precedes the "+tag+" low-frame step"))yield break;
    yield return Frames(50,default);yield return null;Capture(tag+"-02-seated.png",true);
    if(!Require(bike.Ready&&bike.visualRider.Mode=="rest"&&player.hands.BicycleLeftGripError<.05f&&player.hands.BicycleRightGripError<.05f,"Both articulated palms settle on the handlebar from "+tag))yield break;
    var seated=bike.visualRider.PoseData;var expected=(side>0?seated.Right:seated.Left);
    var angle=bike.CrankAngle*Mathf.Deg2Rad;var sign=side>0?-1:1;
    var pedal=new Vector3(sign*.114f,.288f-sign*.125f*Mathf.Cos(angle)+.013f,-.105f-sign*.125f*Mathf.Sin(angle));
    if(!Require(Vector3.Distance(expected,pedal)<.001f,"Seated shoe meets the existing pedal phase from "+tag))yield break;
    var old=player.transform.position;
    player.Step(.02f,new ValleyPlayer.Controls{range=true});
    if(!Require(player.Bicycle==bike&&bike.Dismounting&&Vector3.Distance(old,player.transform.position)<.001f,"F begins a timed "+tag+" exit before releasing the player"))yield break;
    var age=bike.DismountAge;Time.timeScale=0;
    for(int i=0;i<8;i++)yield return null;
    var frozen=Mathf.Abs(bike.DismountAge-age)<.00001f;Time.timeScale=1;
    if(!Require(frozen,"Paused "+tag+" exit preserves its animation clock"))yield break;
    yield return Frames(18,new ValleyPlayer.Controls{move=Vector2.up,run=true});
    yield return null;Capture(tag+"-03-foot-down.png",true);
    var lift=bike.visualRider.PoseData;
    if(!Require(bike.Dismounting&&lift.Hip.y>.88f&&(side>0?lift.Left.y:lift.Right.y)<.01f&&Mathf.Abs(bike.Speed)<.2f,"Planted "+tag+" foot supports the rise and blocks propulsion"))yield break;
    yield return Frames(14,default);yield return null;Capture(tag+"-04-return.png",true);
    yield return Frames(40,default);yield return null;Capture(tag+"-05-standing.png",true);
    if(!Require(!player.Bicycle&&player.GetComponent<CharacterController>().enabled&&Vector3.Distance(player.transform.position,bike.At(new Vector3(side*.72f,0,0)))<.1f,"Completed "+tag+" exit returns to a valid standing capsule"))yield break;
   }
   // A newly occupied exit must never warp a player into its collider.
   player.Warp(bike.At(new Vector3(.78f,0,0)),0,10);player.Step(.02f,new ValleyPlayer.Controls{range=true});
   yield return Frames(80,default);
   var blocks=new List<GameObject>();
   foreach(var side in new[]{-1,1}){
    var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);cube.name="Exit clearance verification";
    cube.transform.position=bike.At(new Vector3(side*.72f,.8f,0));cube.transform.localScale=new Vector3(.50f,1.6f,.7f);blocks.Add(cube);
   }
   Physics.SyncTransforms();player.Step(.02f,new ValleyPlayer.Controls{range=true});
   if(!Require(player.Bicycle==bike&&!bike.Dismounting,"Blocked side spaces reject the exit before its animation starts"))yield break;
   foreach(var block in blocks)Destroy(block);yield return null;
   // Exercise a real push and cadence after the new entry motions.
   var road=ValleyManifest.Point(player.world.Map.rangeSpawn)+Vector3.right*3+Vector3.up*.04f;
   bike.StopControls();bike.Body.linearVelocity=Vector3.zero;bike.Body.angularVelocity=Vector3.zero;
   var q=Quaternion.Euler(0,180,0);bike.transform.SetPositionAndRotation(road,q);bike.Body.position=road;bike.Body.rotation=q;Physics.SyncTransforms();
   yield return Frames(50,new ValleyPlayer.Controls{jumpHeld=true});
   bool push=false,pedalMode=false;
   for(int i=0;i<180;i++){
    player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up});yield return new WaitForFixedUpdate();
    push|=bike.visualRider.Mode=="push";pedalMode|=bike.visualRider.Mode=="pedal";
    if(i==18)Capture("drive-01-push.png",true);if(i==150)Capture("drive-02-pedal.png",true);
   }
   if(!Require(push&&pedalMode&&bike.Speed>.6f,"W retains the planted-foot push and alternating pedal drive"))yield break;
   yunmi.ThirdPerson=false;yield return Frames(2,default);Capture("drive-03-first-person.png",false);
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+passed.Count+" live reference assertions\n"+string.Join("\n",passed));Exit(0);
  }
  void Capture(string name,bool external){
   var view=player.view;var position=view.transform.position;var rotation=view.transform.rotation;
   if(external){var at=bike.transform.position+bike.Right*2.3f+bike.Forward*2.5f+Vector3.up*1.65f;
    view.transform.SetPositionAndRotation(at,Quaternion.LookRotation(bike.transform.position+Vector3.up*.85f-at));}
   var previous=RenderTexture.active;var rect=view.rect;
   var target=RenderTexture.GetTemporary(1100,825,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var pixels=new Texture2D(1100,825,TextureFormat.RGBA32,false);
   try{view.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest{destination=target});
    RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1100,825),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());}
   finally{view.rect=rect;view.transform.SetPositionAndRotation(position,rotation);RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
  }
  static void Exit(int code){
#if UNITY_EDITOR
   UnityEditor.EditorApplication.Exit(code);
#else
   Application.Quit(code);
#endif
  }
 }
}
