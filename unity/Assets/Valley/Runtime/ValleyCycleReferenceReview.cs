using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 // Opt-in live F-input review; captures both perspectives from the real simulation.
 public sealed class ValleyCycleReferenceReview:MonoBehaviour
 {
  ValleyPlayer.Controls current;
  string folder;ValleyPlayer player;ValleyBicycle bike;ValleyYunmi avatar;
  readonly List<string> passed=new();readonly List<CaptureInfo> captures=new();
  [Serializable] sealed class CaptureInfo {public string file,mode;public float mountAge,dismountAge,pushAge,speed,gripLeft,gripRight;}
  [Serializable] sealed class Report {public string[] assertions;public CaptureInfo[] captures;}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){
   var args=Environment.GetCommandLineArgs();var i=Array.IndexOf(args,"--valley-cycle-reference-review");
   if(i<0||i+1>=args.Length)return;
   var review=new GameObject("Najin bicycle and hand reference review").AddComponent<ValleyCycleReferenceReview>();
   review.folder=args[i+1];review.StartCoroutine(review.Check());
  }
  bool Require(bool ok,string text){
   if(ok){passed.Add(text);Debug.Log("CYCLE REFERENCE PASS "+text);return true;}
   File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+text+"\n"+string.Join("\n",passed));
   Debug.LogError("CYCLE REFERENCE FAIL "+text);Exit(1);return false;
  }
  IEnumerator Frames(int n,ValleyPlayer.Controls input){
   current=input;for(int i=0;i<n;i++){player.Step(.02f,input);yield return new WaitForFixedUpdate();}
  }
  IEnumerator UntilMount(float time){
   for(int i=0;i<300&&bike.MountAge<time;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
  }
  IEnumerator UntilExit(float time){
   for(int i=0;i<300&&player.Bicycle&&bike.DismountAge<time;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
  }
  IEnumerator Pair(string name){
   avatar.ThirdPerson=false;player.Step(0,current);yield return null;Capture(name+"-fp.png",false);
   avatar.ThirdPerson=true;player.Step(0,current);yield return null;Capture(name+".png",true);
   avatar.ThirdPerson=false;
  }
  IEnumerator Check(){
   Directory.CreateDirectory(folder);Time.captureDeltaTime=.02f;Time.maximumDeltaTime=.04f;
#if UNITY_EDITOR
   UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
   yield return null;yield return null;
   player=FindAnyObjectByType<ValleyPlayer>();bike=FindAnyObjectByType<ValleyBicycle>();avatar=player.GetComponent<ValleyYunmi>();
   player.PlayTape(false);player.enabled=false;avatar.ThirdPerson=false;
   yield return Frames(80,default);
   if(!Require(bike.wheels[0].isGrounded&&bike.wheels[1].isGrounded,"Parked tyre contacts remain stable"))yield break;
   if(!Require(bike.Part("rear_cable")!=null,"Refreshed bicycle includes the frame-routed rear brake cable"))yield break;
   foreach(var side in new[]{1,-1}){
    var tag=side>0?"left":"right";var origin=bike.At(new Vector3(side*.78f,0,.06f));
    player.Warp(origin,Quaternion.LookRotation(bike.Forward).eulerAngles.y,10);
    var eye=player.view.transform.position;var facing=player.view.transform.rotation;
    player.Step(.02f,new ValleyPlayer.Controls{range=true});
    var first=ValleyCycleReference.Evaluate(bike);
    if(!Require(player.Bicycle==bike&&Mathf.Sign(bike.MountSide)==side&&Mathf.Abs(first.Hip.x-side*.78f)<.01f,"F begins from the "+tag+" approach without a hip teleport"))yield break;
    if(!Require(Vector3.Distance(eye,player.view.transform.position)<.005f&&Quaternion.Angle(facing,player.view.transform.rotation)<.2f,"F preserves the "+tag+" first-person eye and free gaze"))yield break;
    foreach(var percent in new[]{0,25,50,75,100}){
     yield return UntilMount(ValleyCycleReference.MountDuration*percent/100);
     yield return Pair("mount-"+tag+"-"+percent.ToString("00"));
    }
    if(!Require(bike.Ready&&player.hands.BicycleLeftGripError<.002f&&player.hands.BicycleRightGripError<.002f,"Both actual hand meshes settle on the grips from "+tag))yield break;
    var seated=ValleyCycleReference.Evaluate(bike);int far=side>0?-1:1;
    if(!Require(Vector3.Distance(side>0?seated.Right:seated.Left,ValleyCycleReference.PedalSole(far,bike.CrankAngle*Mathf.Deg2Rad))<.001f,"Shoe ball contact meets the existing pedal phase from "+tag))yield break;
    var old=player.transform.position;player.Step(.02f,new ValleyPlayer.Controls{range=true});
    if(!Require(player.Bicycle==bike&&bike.Dismounting&&Vector3.Distance(old,player.transform.position)<.001f,"F begins a timed "+tag+" exit before releasing the player"))yield break;
    var age=bike.DismountAge;Time.timeScale=0;for(int i=0;i<6;i++)yield return null;
    var frozen=Mathf.Abs(bike.DismountAge-age)<.00001f;Time.timeScale=1;
    if(!Require(frozen,"Paused "+tag+" exit preserves the animation clock"))yield break;
    foreach(var percent in new[]{0,25,50,75,100}){
     yield return UntilExit(ValleyCycleReference.DismountDuration*percent/100);
     yield return Pair("dismount-"+tag+"-"+percent.ToString("00"));
    }
    yield return Frames(3,default);
    if(!Require(!player.Bicycle&&player.GetComponent<CharacterController>().enabled&&Vector3.Distance(player.transform.position,bike.At(new Vector3(side*.54f,0,0)))<.12f,"Completed "+tag+" exit returns to its final standing position"))yield break;
    if(!Require(player.hands.GetComponentsInChildren<ValleyCycleHand>(true).Length==2&&Array.TrueForAll(player.hands.GetComponentsInChildren<ValleyCycleHand>(true),h=>!h.gameObject.activeSelf),"Dedicated bicycle hands hide after the "+tag+" exit"))yield break;
   }
   // Block both actual landing capsules, then exercise a real push and ride.
   player.Warp(bike.At(new Vector3(.78f,0,0)),0,10);player.Step(.02f,new ValleyPlayer.Controls{range=true});
   yield return UntilMount(ValleyCycleReference.MountDuration+.1f);
   var blocks=new List<GameObject>();
   foreach(var side in new[]{-1,1}){
    var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);cube.name="Exit clearance review";
    cube.transform.position=bike.At(new Vector3(side*.54f,.8f,0));cube.transform.localScale=new Vector3(.5f,1.6f,.7f);blocks.Add(cube);
   }
   Physics.SyncTransforms();player.Step(.02f,new ValleyPlayer.Controls{range=true});
   if(!Require(player.Bicycle==bike&&!bike.Dismounting,"Blocked landing spaces reject the exit"))yield break;
   foreach(var block in blocks)Destroy(block);yield return null;
   var road=ValleyManifest.Point(player.world.Map.rangeSpawn)+Vector3.right*3+Vector3.up*.04f;
   bike.StopControls();bike.Body.linearVelocity=Vector3.zero;bike.Body.angularVelocity=Vector3.zero;
   var q=Quaternion.Euler(0,180,0);bike.transform.SetPositionAndRotation(road,q);bike.Body.position=road;bike.Body.rotation=q;Physics.SyncTransforms();
   yield return Frames(50,new ValleyPlayer.Controls{jumpHeld=true});
   bool push=false,pedal=false;var drive=new ValleyPlayer.Controls{move=Vector2.up};
   for(int i=0;i<220;i++){
    current=drive;player.Step(.02f,drive);yield return new WaitForFixedUpdate();push|=bike.visualRider.Mode=="push";pedal|=bike.visualRider.Mode=="pedal";
    if(i==20){yield return Pair("push");}
    if(i>=130&&i<=166&&(i-130)%12==0){yield return Pair("ride-"+((i-130)/12*25).ToString("00"));}
   }
   if(!Require(push&&pedal&&bike.Speed>.6f,"W retains a grounded push followed by alternating pedals"))yield break;
   var neutral=ValleyCycleAnatomy.FromBike(bike);var leftPalm=bike.At(neutral.Left.PalmContact);var rightPalm=bike.At(neutral.Right.PalmContact);
   yield return Frames(8,new ValleyPlayer.Controls{look=new Vector2(4,0)});
   var looked=ValleyCycleAnatomy.FromBike(bike);
   if(!Require(Vector3.Distance(neutral.Left.PalmContact,looked.Left.PalmContact)<.002f&&player.hands.BicycleRightGripError<.002f,"Free look preserves the world-space handlebar grip"))yield break;
   yield return Frames(6,new ValleyPlayer.Controls{look=new Vector2(0,-4)});yield return Pair("first-person-looking-down");
   yield return Pair("feet-contact");
   yield return Frames(24,new ValleyPlayer.Controls{sirenHeld=true});yield return Pair("button");
   if(!Require(player.hands.BicycleRightThumbError<.003f,"Rendered opposed thumb meets the red siren button"))yield break;
   yield return Frames(24,new ValleyPlayer.Controls{hornHeld=true});yield return Pair("horn");
   yield return Frames(24,new ValleyPlayer.Controls{move=Vector2.down});yield return Pair("brake");
   yield return Frames(5,default);yield return Pair("coast");
   File.WriteAllText(Path.Combine(folder,"review.json"),JsonUtility.ToJson(new Report{assertions=passed.ToArray(),captures=captures.ToArray()},true));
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
    RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1100,825),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());
    var p=ValleyCycleReference.Evaluate(bike);captures.Add(new CaptureInfo{file=name,mode=p.Mode,mountAge=bike.MountAge,dismountAge=bike.DismountAge,pushAge=bike.PushAge,speed=bike.Speed,gripLeft=p.LeftGrip,gripRight=p.RightGrip});
   }finally{view.rect=rect;view.transform.SetPositionAndRotation(position,rotation);RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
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
