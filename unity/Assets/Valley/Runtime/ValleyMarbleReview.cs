using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 // Opt-in integration checks against the real equipment, imported meshes and physics.
 public sealed class ValleyMarbleReview:MonoBehaviour
 {
  string folder;ValleyPlayer player;
  readonly List<string> passed=new();
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){
   var a=Environment.GetCommandLineArgs();var i=Array.IndexOf(a,"--valley-marble-review");if(i<0||i+1>=a.Length)return;
   var r=new GameObject("Glass marble SMG verification").AddComponent<ValleyMarbleReview>();r.folder=a[i+1];r.StartCoroutine(r.Check());
  }
  bool Require(bool ok,string message){
   if(ok){passed.Add(message);Debug.Log("MARBLE PASS "+message);return true;}
   File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));
   Debug.LogError("MARBLE FAIL "+message);Exit(1);return false;
  }
  IEnumerator Frames(int n,ValleyPlayer.Controls c){for(int i=0;i<n;i++){player.Step(.02f,c);yield return new WaitForFixedUpdate();}}
  int LoadedShells()=>player.Equipment.Magazine.GetComponentsInChildren<Transform>().Count(t=>t.name=="Marble glass shell");
  IEnumerator Check(){
   Directory.CreateDirectory(folder);
#if UNITY_EDITOR
   UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
   yield return null;yield return null;
   player=FindAnyObjectByType<ValleyPlayer>();player.PlayTape(false);player.enabled=false;
   var road=ValleyManifest.Point(player.world.Map.rangeSpawn);player.Warp(road,180,0);
   player.Step(.02f,new ValleyPlayer.Controls{slot=3});yield return Frames(95,default);
   var gear=player.Equipment;
   if(!Require(gear.Selected==3&&gear.AmmoKind=="marble"&&gear.Ammo==20&&gear.Total==60,"SMG starts with three fully filled twenty-marble magazines"))yield break;
   if(!Require(LoadedShells()==20,"All twenty loaded rounds have separate spherical glass shells"))yield break;
   var shells=gear.Magazine.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Marble glass shell").ToArray();
   if(!Require(shells.All(r=>r.sharedMaterial.GetInt("_Kind")==53&&r.sharedMaterial.renderQueue==2990&&r.sharedMaterial.shader.isSupported),"Imported shells use the supported transparent marble material"))yield break;
   var bounds=shells[0].GetComponent<MeshFilter>().sharedMesh.bounds;
   if(!Require(Mathf.Abs(bounds.size.x-.036f)<.0003f&&Mathf.Abs(bounds.size.y-.036f)<.0001f&&Mathf.Abs(bounds.size.z-.036f)<.0003f,"The loaded shell is spherical rather than a miniature car"))yield break;
   Capture("01-smg-ready.png");CaptureMagazine("02-full-magazine.png");
   var before=gear.Shots;
   yield return Frames(35,new ValleyPlayer.Controls{trigger=true,triggerHeld=true});
   yield return Frames(16,default);
   var fired=gear.Shots-before;var rounds=FindObjectsByType<ValleyToyCar>().Where(p=>p.IsMarble).ToArray();
   if(!Require(fired>=3&&gear.Ammo==20-fired&&rounds.Length==fired,"A live SMG burst consumes and launches one marble per shot"))yield break;
   if(!Require(rounds.All(r=>r.transform.Find("Marble glass shell")&&r.CollisionRadius>.009f),"Every launched round retains its glass shell and spherical collision radius"))yield break;
   if(!Require(LoadedShells()==gear.Ammo,"The visible magazine loses exactly the rounds that were fired"))yield break;
   if(!Require(Vector3.Dot(gear.LastLaunch,gear.LastRailHeading)>.999f&&Vector3.Distance(rounds.Last().transform.position,gear.LastMuzzle)>.01f,"Marbles travel out of the actual orange feed rail"))yield break;
   CaptureMagazine("03-partial-magazine.png");
   var total=gear.Total;player.Step(.02f,new ValleyPlayer.Controls{reload=true});yield return Frames(170,default);
   if(!Require(gear.Ammo==20&&gear.Total==total&&LoadedShells()==20,"Reload inserts a full glass-marble magazine and saves the partial one"))yield break;
   player.Step(.02f,new ValleyPlayer.Controls{inspect=true});yield return Frames(170,default);
   if(!Require(gear.InspectionMotor&&LoadedShells()==20,"Inspection keeps all marbles visible in the detached magazine"))yield break;
   Capture("04-inspection.png");CaptureMagazine("05-inspected-glass.png");yield return Frames(115,default);
   if(!Require(!gear.Busy,"Inspection reseats the filled magazine"))yield break;
   // Sphere sweep catches an edge that its centre ray passes outside.
   var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Marble grazing contact test";
   wall.transform.position=road+Vector3.right*5+Vector3.up*4;wall.transform.localScale=new Vector3(.15f,.8f,.05f);
   Physics.SyncTransforms();
   var start=wall.transform.position+Vector3.right*.085f-Vector3.forward*1.5f;
   var grazing=gear.SpawnMarble(0,start,Vector3.forward*12,.0056f,1);
   yield return Frames(12,default);
   if(!Require(grazing&&grazing.Velocity.magnitude<10,"Spherical sweep detects grazing contact beyond the centre ray"))yield break;
   Destroy(wall);
   var platform=GameObject.CreatePrimitive(PrimitiveType.Cube);platform.name="Marble floor clearance test";
   platform.transform.position=road+Vector3.right*5+Vector3.up*2;platform.transform.localScale=new Vector3(2,.1f,2);
   Physics.SyncTransforms();var top=platform.GetComponent<Collider>().bounds.max.y;
   var at=platform.transform.position;at.y=top+.08f;var resting=gear.SpawnMarble(1,at,Vector3.down*.3f,.0056f,1);
   yield return Frames(30,default);
   if(!Require(resting.AtRest&&Mathf.Abs(resting.transform.position.y-top-resting.CollisionRadius-.001f)<.004f,"A stopped marble rests on its radius above the floor"))yield break;
   CaptureProjectile("06-landed-marble.png",resting.transform.position,resting.CollisionRadius);Destroy(platform);
   foreach(var slot in new[]{1,2}){
    player.Step(.02f,new ValleyPlayer.Controls{slot=slot});yield return Frames(100,default);
    before=gear.Shots;yield return Frames(1,new ValleyPlayer.Controls{trigger=true,triggerHeld=true});yield return Frames(35,default);
    if(!Require(gear.AmmoKind=="minicar"&&gear.Shots==before+1&&FindObjectsByType<ValleyToyCar>().Any(p=>!p.IsMarble),"Weapon "+slot+" retains its original miniature-car projectile"))yield break;
   }
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+passed.Count+" live marble assertions\n"+string.Join("\n",passed));Exit(0);
  }
  void CaptureMagazine(string name){
   var gear=player.Equipment;var center=gear.Magazine.TransformPoint(new Vector3(0,-.51f,0));
   var mag=gear.Magazine;CaptureAt(name,center-mag.right*.62f+mag.forward*.20f+mag.up*.05f,center,46);
  }
  void CaptureProjectile(string name,Vector3 at,float radius)=>CaptureAt(name,at+new Vector3(radius*5,radius*3,-radius*5),at,34);
  void CaptureAt(string name,Vector3 at,Vector3 focus,float fov){
   var original=player.view;var go=new GameObject("Independent marble review camera");var view=go.AddComponent<Camera>();view.CopyFrom(original);view.enabled=false;
   view.transform.SetPositionAndRotation(at,Quaternion.LookRotation(focus-at));view.fieldOfView=fov;view.nearClipPlane=.003f;
   player.view=view;try{Capture(name);}finally{player.view=original;Destroy(go);}
  }
  void Capture(string name){
   var view=player.view;var previous=RenderTexture.active;var rect=view.rect;
   var target=RenderTexture.GetTemporary(1100,825,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var pixels=new Texture2D(1100,825,TextureFormat.RGBA32,false);
   try{view.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest{destination=target});
    RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1100,825),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());}
   finally{view.rect=rect;RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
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
