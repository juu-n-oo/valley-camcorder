using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 // Opt-in integration review: real controller, scene fixtures, renderer and contact hands.
 public sealed class ValleyNajinReview:MonoBehaviour
 {
  string folder;ValleyPlayer player;ValleyYunmi avatar;ValleyNajin body;
  readonly List<string> checks=new();readonly List<string> samples=new();bool failed,interactive;
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){
   var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"--valley-najin-player-review");
   var output=i>=0&&i+1<args.Length?args[i+1]:null;
   bool interactive=false;
#if UNITY_EDITOR
   if(string.IsNullOrEmpty(output)){
    output=UnityEditor.SessionState.GetString("Valley.NajinReview.Output","");
    UnityEditor.SessionState.EraseString("Valley.NajinReview.Output");
    interactive=!string.IsNullOrEmpty(output);
   }
#endif
   if(string.IsNullOrEmpty(output))return;
   var r=new GameObject("Najin and bicycle playable review").AddComponent<ValleyNajinReview>();
   r.folder=output;r.interactive=interactive;r.StartCoroutine(r.Run());
  }
  void Require(bool ok,string text){checks.Add((ok?"PASS ":"FAIL ")+text);if(!ok)failed=true;Debug.Log(checks[^1]);}
  IEnumerator Frames(int n,ValleyPlayer.Controls input){
   for(int i=0;i<n;i++){player.Step(.02f,input);yield return null;}
   samples.Add(body.Pose+" error="+body.MaxSegmentError+" feet="+body.LeftFootTravel+","+body.RightFootTravel+" camera="+player.view.transform.localPosition);
   Require(body.MaxSegmentError<.002f,body.Pose+" preserves the source limb lengths");
  }
  void CheckContactArmBounds(){
   var baked=new Mesh();int armCount=0;float farthest=0;
   foreach(var chain in new[]{player.hands.CurrentLeft,player.hands.CurrentRight}){
    var arm=chain?.najinArm;
    if(!arm||!arm.gameObject.activeInHierarchy)continue;
    foreach(var surface in arm.GetComponentsInChildren<SkinnedMeshRenderer>()){
     surface.BakeMesh(baked);armCount++;
     foreach(var p in baked.vertices)farthest=Mathf.Max(farthest,Vector3.Distance(surface.transform.TransformPoint(p),player.transform.position));
    }
   }
   Destroy(baked);
   Require(armCount>0 && farthest<3,"Active contact sleeves remain within three metres of the player: "+farthest);
  }
  int VisibleHand(ValleyHands.Chain chain){
   int count=0;var baked=new Mesh();
   foreach(var r in chain.model.GetComponentsInChildren<SkinnedMeshRenderer>()){
    r.BakeMesh(baked);foreach(var p in baked.vertices){var v=player.view.WorldToViewportPoint(r.transform.TransformPoint(p));if(v.z>0&&v.x>0&&v.x<1&&v.y>0&&v.y<1)count++;}
   }
   Destroy(baked);return count;
  }
  void Capture(string name){
   var view=player.view;var old=RenderTexture.active;var rect=view.rect;
   var target=RenderTexture.GetTemporary(1100,850,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var pixels=new Texture2D(1100,850,TextureFormat.RGBA32,false);
   try{
    view.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest{destination=target});
    RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1100,850),0,0);pixels.Apply();
    File.WriteAllBytes(Path.Combine(folder,name+".png"),pixels.EncodeToPNG());
   }finally{view.rect=rect;RenderTexture.active=old;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
  }
  void External(string name,float side=0){
   bool before=avatar.ThirdPerson;avatar.ThirdPerson=true;
   // Pose is already solved; enable head only for the next frame, then capture.
   StartCoroutine(ExternalFrame(name,side,before));
  }
  IEnumerator ExternalFrame(string name,float side,bool before){
   yield return null;
   var focus=player.transform.position+Vector3.up*(body.Pose=="prone"||body.Pose=="crawl"?.35f:.90f);
   var view=player.view.transform;var p=player.transform.position+player.transform.forward*2.45f+player.transform.right*side+Vector3.up*.96f;
   view.SetPositionAndRotation(p,Quaternion.LookRotation(focus-p));Capture(name);avatar.ThirdPerson=before;
  }
  IEnumerator Run(){
   Directory.CreateDirectory(folder);
#if UNITY_EDITOR
   UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
   yield return null;yield return null;yield return null;
   player=FindAnyObjectByType<ValleyPlayer>();avatar=player.GetComponent<ValleyYunmi>();body=player.GetComponent<ValleyNajin>();
   if(!body){Require(false,"canonical Najin backend loaded");Finish();yield break;}
   Time.captureDeltaTime=.02f;
   player.PlayTape(false);player.enabled=false;avatar.ThirdPerson=false;
   Require(avatar.DeformationJoints.Length==32&&player.hands.ArticulatedJoints==16,"32 body joints and both source 16-joint hands imported");
   for(int i=0;i<25;i++)yield return new WaitForFixedUpdate();
   var parked=FindAnyObjectByType<ValleyBicycle>();
   Require(parked&&parked.wheels.Length>=2,"Courtyard bicycle has both main wheel colliders");
   if(parked&&parked.wheels.Length>=2){
    for(int i=0;i<2;i++){
     var collider=parked.wheels[i];var tire=parked.Part(i==0?"front_tire":"rear_tire");
     collider.GetWorldPose(out var hub,out _);
     bool grounded=collider.GetGroundHit(out var hit);
     float clearance=grounded?Vector3.Dot(hub-hit.point,hit.normal)-collider.radius:float.NaN;
     Require(grounded&&clearance>=-.04f&&Vector3.Distance(tire.transform.position,hub)<.025f,
      "Courtyard wheel "+i+" touches ground without sinking; clearance="+clearance);
    }
   }
   float spawnExtent=body.FarthestVisibleVertex();
   Require(spawnExtent>0 && spawnExtent<3,"Najin body remains inside its local envelope at level spawn: "+spawnExtent);
   var spawn=ValleyManifest.Point(player.world.Map.rangeSpawn)+Vector3.up*.05f;
   player.Warp(spawn,0,0);yield return Frames(12,default);
   player.Step(.02f,new ValleyPlayer.Controls{hand=true});yield return Frames(35,default);
   player.Warp(spawn,0,86);yield return Frames(4,default);Capture("01-standing-look-down");
   External("02-canonical-front");yield return Frames(3,default);
   player.Warp(spawn,0,74);yield return Frames(22,new ValleyPlayer.Controls{move=Vector2.up});Capture("03-walk-feet");
   Require(body.LeftFootTravel>.02f||body.RightFootTravel>.02f,"walking moves the rendered source feet");
   player.Warp(spawn,0,74);yield return Frames(22,new ValleyPlayer.Controls{move=Vector2.up,run=true});Capture("04-run-feet");
   Require(body.Pose=="run","Shift W drives the running body");
   player.Warp(spawn,0,65);yield return Frames(24,new ValleyPlayer.Controls{crouch=true,move=Vector2.up});Capture("05-crouch-walk");
   Require(body.Pose=="crouch_walk","Ctrl W drives crouched locomotion");
   External("06-crouch-profile",1.8f);yield return Frames(3,new ValleyPlayer.Controls{crouch=true});
   player.Step(.02f,new ValleyPlayer.Controls{z=true});yield return Frames(25,default);Capture("07-prone-view");
   Require(player.Prone&&body.Pose=="prone","Z synchronizes prone body, controller and camera");
   yield return Frames(26,new ValleyPlayer.Controls{move=Vector2.up});Capture("08-crawl-view");
   Require(body.Pose=="crawl","prone movement drives crawl");
   External("09-crawl-profile",1.8f);yield return Frames(3,new ValleyPlayer.Controls{move=Vector2.up});
   player.Step(.02f,new ValleyPlayer.Controls{z=true});player.Warp(spawn,0,0);yield return Frames(25,default);
   if(!player.Equipment.Visible)player.Step(.02f,new ValleyPlayer.Controls{hand=true});
   yield return Frames(35,default);Capture("10-weapon-hands");
   Require(player.hands.CurrentRight.ContactActive&&player.hands.CurrentRight.female,"equipped weapon uses the canonical articulated hand");
   var weaponContact=Vector3.Distance(player.hands.CurrentRight.PalmContact,player.Equipment.MainHand.Point);
   int visible=VisibleHand(player.hands.CurrentRight);samples.Add("weapon palm error="+weaponContact+" visible vertices="+visible);
   Require(visible>30,"actual source hand skin is visible in the first-person weapon view");
   Require(weaponContact<.035f,"weapon rear grip remains on the source palm");
   player.Step(.02f,new ValleyPlayer.Controls{reload=true});yield return Frames(18,new ValleyPlayer.Controls{reloadHeld=true});Capture("11-reload-hands");
   player.Equipment.Cancel();
   foreach(int slot in new[]{1,2,3}){
    player.Step(.02f,new ValleyPlayer.Controls{slot=slot});
    yield return Frames(70,default);
    var hip=player.view.WorldToViewportPoint(player.Equipment.VisibleMuzzle);
    Require(player.Equipment.Selected==slot&&!player.Equipment.Aiming&&hip.z>0&&hip.x>.525f,
     "Slot "+slot+" hip muzzle stays right of screen centre: "+hip);
    Capture("12-weapon-slot-"+slot);
    player.Step(.02f,new ValleyPlayer.Controls{aim=true});
    yield return Frames(34,default);
    var aimed=player.view.WorldToViewportPoint(player.Equipment.VisibleMuzzle);
    Require(player.Equipment.Aiming&&Mathf.Abs(aimed.x-.5f)<.075f,
     "Slot "+slot+" presents centred sights only while aiming: "+aimed);
    var gripError=Vector3.Distance(player.hands.CurrentRight.PalmContact,player.Equipment.MainHand.Point);
    Require(gripError<.035f,"Slot "+slot+" rear grip stays within 35 mm of its palm: "+gripError);
    Capture("12-weapon-aim-"+slot);
    player.Step(.02f,new ValleyPlayer.Controls{aim=true});
    yield return Frames(25,default);
   }
   ValleyFixture chair=null,item=null;
   var doors=new List<ValleyFixture>();
   foreach(var f in FindObjectsByType<ValleyFixture>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)){
    if(!chair&&f.kind=="chair")chair=f;
    if(!item&&f.CanPickup&&f.small)item=f;
    if(f.kind=="door"&&f.CanUse&&!f.IsLocked)doors.Add(f);
   }
   if(chair){
    player.Warp(chair.transform.position,chair.transform.eulerAngles.y,25);player.SendMessage("Sit",chair);yield return Frames(25,default);Capture("13-seated-feet");
    Require(player.Seated==chair&&body.Pose=="seated","map chair produces a seated body pose");
    External("14-seated-profile",1.7f);yield return Frames(3,default);
    player.Warp(spawn,0,0);yield return Frames(25,default);
   }else Require(false,"map chair available");
   if(item){
    player.Warp(item.transform.position-player.transform.forward*.45f,0,35);player.SendMessage("BeginPickup",item);yield return Frames(14,default);Capture("15-pickup-contact");
    Require(body.RightContact,"map item interaction displays a source hand");
    yield return Frames(35,default);Capture("16-carried-item");
    CheckContactArmBounds();
    int carriedVisible=VisibleHand(player.hands.CurrentRight);samples.Add("carried hand visible vertices="+carriedVisible);
    Require(carriedVisible>30,"source hand skin is visible while carrying a map item");
    player.Step(.02f,new ValleyPlayer.Controls{toss=true});yield return Frames(40,default);
   }else Require(false,"portable map item available");
   bool doorContact=false,retained=false;
   if(player.Held==null){
    player.Step(.02f,new ValleyPlayer.Controls{slot=1});yield return Frames(55,default);
    foreach(var door in doors){
     foreach(var side in new[]{1,-1}){
      var at=door.Contact+door.transform.forward*(side*.65f);
      if(!Physics.Raycast(at+Vector3.up*.4f,Vector3.down,out var floor,2.2f,
       player.interactionMask,QueryTriggerInteraction.Ignore)||floor.normal.y<.55f)continue;
      var foot=floor.point+Vector3.up*.03f;
      var delta=door.Contact-(foot+Vector3.up*1.5f);
      float heading=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
      float pitch=-Mathf.Atan2(delta.y,new Vector2(delta.x,delta.z).magnitude)*Mathf.Rad2Deg;
      player.Warp(foot,heading,pitch);yield return Frames(3,default);
      if(!Physics.Raycast(player.view.transform.position,player.view.transform.forward,out var target,2.26f,
       player.interactionMask,QueryTriggerInteraction.Collide)||target.collider.GetComponentInParent<ValleyFixture>()!=door)continue;
      player.Step(.02f,new ValleyPlayer.Controls{interact=true,interactHeld=true});
      yield return Frames(10,new ValleyPlayer.Controls{interactHeld=true});
      doorContact=player.DoorProgress>.1f&&body.LeftContact;
      retained=player.Equipment.DoorRetention&&player.Equipment.Visible&&body.RightContact;
      if(doorContact){Capture("17-door-contact");break;}
      yield return Frames(48,default);
     }
     if(doorContact)break;
    }
   }
   Require(doorContact,"E on a map door drives the visible contact hand");
   Require(retained,"Right hand retains the long launcher while the left hand opens the door");
   var attendant=player.SetAnimationDemo(true);
   Require(attendant&&attendant.BoneCount==18,"Practice attendant has an 18-joint skin");
   if(attendant){
    var before=attendant.Position;
    float travel=0;
    for(int i=0;i<305&&travel<.14f;i++){
     player.Step(.02f,default);yield return null;
     travel=Mathf.Max(travel,Vector3.Distance(before,attendant.Position));
    }
    Require(travel>=.14f,"Practice attendant walks along the authored route: "+travel);
    player.SetAnimationDemo(false);
   }
   var bike=FindAnyObjectByType<ValleyBicycle>();
   if(bike){
    player.Warp(bike.transform.position+bike.Right*.78f,0,0);yield return Frames(3,default);
    player.Step(.02f,new ValleyPlayer.Controls{range=true});yield return Frames(35,new ValleyPlayer.Controls{move=Vector2.up});
    Capture("18-existing-bicycle-contact");
    Require(player.Bicycle==bike&&body.Pose=="cycling","existing bicycle mount uses the canonical body");
    if(player.Bicycle==bike){
     var headBefore=body.Joints[2].position;
     bike.Eject(4,"play review");
     var fall=player.BicycleFall;
     Require(fall&&Vector3.Distance(fall.Head.position,headBefore)<.035f,
      "Ejection starts at the current animated head position");
     Require(fall&&fall.GetComponentsInChildren<SkinnedMeshRenderer>().Length>0,
      "Ejected rider keeps the Najin skin on physics joints");
     for(int i=0;i<16;i++){player.Step(.02f,default);yield return null;}
     if(fall)Capture("19-skinned-ragdoll");
    }
   }
   File.WriteAllText(Path.Combine(folder,"samples.txt"),string.Join("\n",samples));
   Finish();
  }
  void Finish(){
   File.WriteAllText(Path.Combine(folder,"result.txt"),(failed?"FAIL\n":"PASS\n")+string.Join("\n",checks));
#if UNITY_EDITOR
   if(interactive){Debug.Log("Najin and bicycle review: "+folder);UnityEditor.EditorApplication.isPlaying=false;}
   else UnityEditor.EditorApplication.Exit(failed?1:0);
#else
   Application.Quit(failed?1:0);
#endif
  }
 }
}
