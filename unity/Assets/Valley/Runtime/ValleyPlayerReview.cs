using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 // Opt-in verification against the actual scene, physics contacts and imported hand rig.
 public sealed class ValleyPlayerReview:MonoBehaviour
 {
  string folder;ValleyPlayer player;ValleyBicycle bike;ValleyYunmi yunmi;
  readonly List<string> passed=new();
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){
   var a=Environment.GetCommandLineArgs();var i=Array.IndexOf(a,"--valley-player-review");if(i<0||i+1>=a.Length)return;
   var r=new GameObject("Player and bicycle verification").AddComponent<ValleyPlayerReview>();r.folder=a[i+1];r.StartCoroutine(r.Check());
  }
  bool Require(bool condition,string message){
   if(condition){passed.Add(message);Debug.Log("PLAYER PASS "+message);return true;}
   File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));
   Debug.LogError("PLAYER FAIL "+message);Exit(1);return false;
  }
  IEnumerator Frames(int n,ValleyPlayer.Controls input){
   for(int i=0;i<n;i++){player.Step(.02f,input);yield return new WaitForFixedUpdate();}
  }
  IEnumerator FrameProof(string id){
   for(int i=0;i<12;i++)yield return null;
   for(int i=0;i<5;i++){
    yield return new WaitForEndOfFrame();
    var shot=ScreenCapture.CaptureScreenshotAsTexture();
    var pixels=shot.GetPixels32();
    bool visible=false;
    for(int n=0;n<pixels.Length;n+=157){
     var c=pixels[n];if(c.r+c.g+c.b>120){visible=true;break;}
    }
    if(visible)File.WriteAllBytes(Path.Combine(folder,id+".png"),shot.EncodeToPNG());
    Destroy(shot);
    if(visible)yield break;
   }
   Debug.LogWarning("No visible back buffer for "+id);
  }
  IEnumerator Check(){
   Directory.CreateDirectory(folder);
#if UNITY_EDITOR
   UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
   yield return null;yield return null;
   if(!Application.isBatchMode)yield return FrameProof("title");
   player=FindAnyObjectByType<ValleyPlayer>();player.PlayTape(false);player.enabled=false;
   if(!Application.isBatchMode)yield return FrameProof("hud");
   IndexFit.Clothes[1]=4;IndexFit.Clothes[3]=2;IndexFit.Clothes[4]=3;IndexFit.Clothes[7]=1;
   player.GetComponent<ValleyNajin>().Redress();
   bike=FindAnyObjectByType<ValleyBicycle>();yunmi=player.GetComponent<ValleyYunmi>();
   File.WriteAllText(Path.Combine(folder,"park-trace.txt"),"");for(int i=0;i<150;i++){if(i%10==0)File.AppendAllText(Path.Combine(folder,"park-trace.txt"),i+" "+bike.transform.position+" up="+bike.transform.up+" angular="+bike.Body.angularVelocity+"\n");yield return new WaitForFixedUpdate();}
   var log="position="+bike.transform.position+" up="+bike.transform.up+" speed="+bike.Speed+"\n";
   for(int i=0;i<4;i++){var wheel=bike.wheels[i];log+=i+" grounded="+wheel.GetGroundHit(out var h)+" contact="+h.point+" hub="+wheel.transform.position+"\n";}
   File.WriteAllText(Path.Combine(folder,"parked.txt"),log);
   var at=bike.transform.position+bike.Right*2.7f+Vector3.up*.9f;
   player.view.transform.SetPositionAndRotation(at,Quaternion.LookRotation(bike.transform.position+Vector3.up*.62f-at));Capture("01-parked.png");
   if(!Require(bike.wheels[0].GetGroundHit(out _)&&bike.wheels[1].GetGroundHit(out _)&&bike.transform.up.y>.95f,"Both parked tyres touch the ground without a rear-wheel lift"))yield break;
   if(!Require(yunmi&&player.hands.ArticulatedJoints>=16&&player.hands.left.female&&player.hands.right.female,"Yunmi full body and both 16-joint hoodie hands are loaded"))yield break;
   player.Warp(bike.transform.position+bike.Right*1.2f,0,86);yield return Frames(4,default);Capture("02-look-down.png");
   yunmi.ThirdPerson=true;player.Warp(bike.transform.position+bike.Right*1.2f,180,0);yield return Frames(2,default);yield return null;Capture("03-full-body.png");
   // Look back towards the face using an external review camera.
   yunmi.enabled=false;player.view.transform.position=player.transform.position+player.transform.forward*2.5f+Vector3.up*.95f;
   player.view.transform.LookAt(player.transform.position+Vector3.up*.94f);
   Capture("04-face.png");yunmi.enabled=true;yunmi.ThirdPerson=false;
   player.Warp(bike.transform.position+bike.Right*.78f,0,0);player.Step(.02f,new ValleyPlayer.Controls{range=true});
   if(!Require(player.Bicycle==bike&&!player.Equipment.Visible,"F mounts with the weapon holstered"))yield break;
   int mountFrames=Mathf.CeilToInt((ValleyCycleReference.MountDuration+.15f)/Time.fixedDeltaTime);
   yield return Frames(mountFrames,new ValleyPlayer.Controls{jumpHeld=true});
   if(!Require(bike.Ready,"Mount completed before siren input"))yield break;
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--rollover")>=0){
    yield return Rollover();
    yield break;
   }
   yield return Frames(3,default);
   if(!Require(bike.Part("frame").GetComponentInChildren<MeshRenderer>(true).enabled,"Bicycle remains visible when replacing the rider body"))yield break;
   Capture("05-mounted-hands.png");
   File.WriteAllText(Path.Combine(folder,"hands.txt"),"left="+player.hands.BicycleLeftGripError+" right="+player.hands.BicycleRightGripError+" thumb="+player.hands.BicycleRightThumbError);
   if(!Require(player.hands.BicycleLeftGripError<.05f&&player.hands.BicycleRightGripError<.05f,"Both palms remain on the handlebar"))yield break;
   player.Step(.02f,new ValleyPlayer.Controls{sirenHeld=true});yield return new WaitForSeconds(.08f);
   var index=bike.SirenIndex;player.Step(.02f,default);
   if(!Require(bike.SirenPlaying&&!bike.SirenHeld,"Releasing RMB leaves the recording playing"))yield break;
   player.Step(.02f,new ValleyPlayer.Controls{sirenHeld=true});
   if(!Require(bike.SirenIndex==index,"An extra RMB press cannot interrupt the recording"))yield break;
   player.Step(.02f,default);yield return new WaitForSeconds(bike.sirens[index].length+bike.sirens[(index+1)%9].length+.20f);
   if(!Require(bike.SirenIndex==(index+1)%9,"Queued tap follows the previous recording"))yield break;
   if(!Require(!bike.SirenPlaying&&bike.beacon.intensity==0,"The full recording ends once and the lamp stops"))yield break;
   // Same clear forest lane used by the Hwayang mounted-fire pass.
   // The old spawn courtyard is shorter than a five-second sprint.
   var road=new Vector3(-51.08f,2.60f,-195.76f);
   yield return Settle(road);yield return Frames(250,new ValleyPlayer.Controls{move=Vector2.up});var normal=Mathf.Abs(bike.Speed);Debug.Log($"Cruise {bike.transform.position} riding={player.Bicycle==bike} rideable={bike.CanRide}");
   yield return Settle(road);yield return Frames(250,new ValleyPlayer.Controls{move=Vector2.up,run=true});var sprint=Mathf.Abs(bike.Speed);Debug.Log($"Sprint {bike.transform.position} riding={player.Bicycle==bike} rideable={bike.CanRide}");
   File.WriteAllText(Path.Combine(folder,"acceleration.txt"),"W="+normal+" Shift W="+sprint);
   if(!Require(player.Bicycle==bike&&bike.CanRide&&normal>0&&sprint>normal*1.15f,"Shift W accelerates faster than W in real wheel physics"))yield break;
   yunmi.ThirdPerson=true;yield return Frames(2,new ValleyPlayer.Controls{move=Vector2.up,run=true});Capture("06-cycling-full-body.png");
   bike.Eject(5,"Yunmi visual verification");yield return Frames(15,default);yield return null;Capture("07-fall.png");
   var fall=player.BicycleFall;
   if(!Require(fall&&fall.GetComponentsInChildren<Rigidbody>().Length>=12,"Rider follows the physical fall"))yield break;
   // The active Najin face belongs to the ragdoll, not the hidden standing avatar.
   var face=fall.GetComponentInChildren<ZULY00.FaceStamps.NazinFaceStampController>(true);
   var reaction=face?face.CurrentExpression:yunmi.Expression;
   if(!Require(face?reaction=="panic":reaction is "surprised" or "hurt","Fall expression "+reaction))yield break;
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS\n"+string.Join("\n",passed));Exit(0);
  }
  IEnumerator Rollover(){
   var rb=bike.Body;
   var upright=rb.rotation;
   var hub=rb.position+Vector3.up*1.05f;
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--bank-roll")>=0){
    bool bank=false;
    foreach(var rock in FindObjectsByType<Collider>(FindObjectsSortMode.None)){
     if(rock.name!="Granite cover"||rock.bounds.size.y<.65f)continue;
     var edge=rock.bounds.center+Vector3.right*(rock.bounds.extents.x+1.35f);
     if(!Physics.Raycast(edge+Vector3.up*3,Vector3.down,out var ground,6,player.interactionMask,QueryTriggerInteraction.Ignore)
        ||ground.normal.y<.85f||player.world.Map.RiverAbove(ground.point+Vector3.up*.15f)
        ||!player.world.Map.Walkable(ground.point)||Physics.CheckSphere(ground.point+Vector3.up*1.15f,.82f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
     hub=ground.point+Vector3.up*1.1f;
     bank=true;break;
    }
    if(!Require(bank,"Riverbank beside granite "+hub))yield break;
   }
   rb.linearVelocity=rb.angularVelocity=Vector3.zero;
   rb.constraints=RigidbodyConstraints.FreezeAll;
   void Tilt(float degrees){
    var rotation=upright*Quaternion.AngleAxis(degrees,Vector3.forward);
    bike.transform.SetPositionAndRotation(hub,rotation);
    rb.position=hub;rb.rotation=rotation;
    Physics.SyncTransforms();
   }
   Tilt(82);yield return Frames(6,default);
   Tilt(0);yield return Frames(4,default);
   if(!Require(player.Bicycle==bike&&!player.BicycleFall,"Brief bank does not eject"))yield break;
   bool side=Array.IndexOf(Environment.GetCommandLineArgs(),"--on-side")>=0;
   Tilt(side?90:180);
   int ticks=0;
   while(player.Bicycle&&ticks<25){ticks++;yield return Frames(1,default);}
   if(!Require((side?ticks>=19:ticks==3)&&!player.Bicycle&&!bike.Occupied&&player.BicycleFall&&player.BicycleFall.name.EndsWith("rollover"),
       $"Stationary rollover released both sides in {ticks} steps"))yield break;
   yield return Frames(20,default);
   Capture("rollover.png");
   for(int i=0;i<670&&player.BicycleFall;i++)yield return Frames(1,default);
   if(!Require(!player.BicycleFall&&player.Health>0&&player.GetComponent<CharacterController>().enabled,
       "Recovered on foot"))yield break;
   var start=player.transform.position;
   yield return Frames(35,new ValleyPlayer.Controls{move=Vector2.up});
   var travel=Vector3.ProjectOnPlane(player.transform.position-start,Vector3.up).magnitude;
   if(!Require(!player.Bicycle&&travel>.2f,$"Walked {travel:F2} m after recovery"))yield break;
   Capture("walking.png");
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS\n"+string.Join("\n",passed));Exit(0);
  }
  IEnumerator Settle(Vector3 at){
   bike.StopControls();bike.Body.linearVelocity=Vector3.zero;bike.Body.angularVelocity=Vector3.zero;
   var q=Quaternion.Euler(0,190,0);bike.transform.SetPositionAndRotation(at,q);bike.Body.position=at;bike.Body.rotation=q;Physics.SyncTransforms();
   yield return Frames(50,new ValleyPlayer.Controls{jumpHeld=true});
  }
  void Capture(string name){
   var view=player.view;var previous=RenderTexture.active;var r=view.rect;
   var target=RenderTexture.GetTemporary(1000,750,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var pixels=new Texture2D(1000,750,TextureFormat.RGBA32,false);
   try{view.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest{destination=target});
    RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1000,750),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());}
   finally{view.rect=r;RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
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
