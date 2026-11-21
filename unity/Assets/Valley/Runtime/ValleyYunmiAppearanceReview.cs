using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 // Opt-in verification of the actual imported model, cloth, skinning and contact poses.
 public sealed class ValleyYunmiAppearanceReview:MonoBehaviour
 {
  string folder;ValleyPlayer player;ValleyYunmi yunmi;ValleyBicycle bike;
  readonly List<string> passed=new();
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){
   var a=Environment.GetCommandLineArgs();var i=Array.IndexOf(a,"--valley-yunmi-review");if(i<0||i+1>=a.Length)return;
   var r=new GameObject("Yunmi drawing fidelity review").AddComponent<ValleyYunmiAppearanceReview>();r.folder=a[i+1];r.StartCoroutine(r.Check());
  }
  bool Require(bool ok,string message){
   if(ok){passed.Add(message);Debug.Log("YUNMI PASS "+message);return true;}
   File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));Debug.LogError("YUNMI FAIL "+message);Exit(1);return false;
  }
  IEnumerator Frames(int n,ValleyPlayer.Controls c){for(int i=0;i<n;i++){player.Step(.02f,c);yield return new WaitForFixedUpdate();}}
  Transform Model=>yunmi.DeformationJoints[0].parent;
  bool SkinHealthy(){
   foreach(var r in Model.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
    var m=new Mesh();r.BakeMesh(m);var vertices=m.vertices;Destroy(m);
    if(vertices.Any(v=>!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(v.z)||v.sqrMagnitude>100))return false;
   }
   return true;
  }
  static float AreaFraction(Mesh mesh,Func<Color,bool> accept){
   var v=mesh.vertices;var c=mesh.colors;var triangles=mesh.triangles;float total=0,accepted=0;
   for(int i=0;i<triangles.Length;i+=3){int a=triangles[i],b=triangles[i+1],d=triangles[i+2];float area=Vector3.Cross(v[b]-v[a],v[d]-v[a]).magnitude;total+=area;if(accept(c[a])&&accept(c[b])&&accept(c[d]))accepted+=area;}
   return accepted/Mathf.Max(total,.000001f);
  }
  IEnumerator Check(){
   Directory.CreateDirectory(folder);
#if UNITY_EDITOR
   UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
   yield return null;yield return null;
   player=FindAnyObjectByType<ValleyPlayer>();player.PlayTape(false);player.enabled=false;yunmi=player.GetComponent<ValleyYunmi>();bike=FindAnyObjectByType<ValleyBicycle>();
   yield return Frames(25,default);
   if(!Require(yunmi.DeformationJoints.Length==27,"Twenty-seven FBX-fitted deformation joints are loaded"))yield break;
   var body=Model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
   if(!Require(body.Length==8&&body.All(r=>r.sharedMesh.boneWeights.Length==r.sharedMesh.vertexCount),"Unified skin, cloth, ponytail and first-person proxies retain real skin weights"))yield break;
   bool normalized=body.All(r=>r.sharedMesh.boneWeights.All(w=>Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)<.0001f));
   if(!Require(normalized&&SkinHealthy(),"All imported skin weights are normalized and produce finite vertices"))yield break;
   var tee=Model.Find("shirt").GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
   var shorts=Model.Find("shorts").GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
   if(!Require(AreaFraction(tee,c=>c.r>.9f&&c.g>.9f&&c.b>.9f)>.9f&&AreaFraction(shorts,c=>c.b>c.r*1.3f)>.9f,"Summer outfit uses a white short-sleeve tee and blue shorts"))yield break;
   var shirtPoints=tee.vertices;var headModel=Model.Find("head");
   var headMesh=headModel.GetComponentInChildren<MeshFilter>().sharedMesh;
   float chin=headModel.localPosition.y+headMesh.bounds.min.y;
   float collar=shirtPoints.Where(v=>Mathf.Abs(v.x)<.04f&&Mathf.Abs(v.z)>.060f&&v.y>1.12f).Max(v=>v.y);
   if(!Require(chin-collar>.045f,"The actual tee opening exposes at least 45 mm of neck below the jaw"))yield break;
   if(!Require(player.hands.ArticulatedJoints>=16,"Both body hands use the actual sixteen-joint finger rig"))yield break;
   player.Warp(bike.transform.position+bike.Right*1.3f,180,86);yield return Frames(3,default);Capture("01-first-person.png",player.view);
   if(!Require(!Model.Find("head").gameObject.activeSelf&&Model.Find("legs").gameObject.activeSelf,"First person shows legs and shoes and hides the head"))yield break;
   player.Equipment.PresentationRoot.gameObject.SetActive(false);
   yunmi.ThirdPerson=true;yunmi.ReviewBlink=0;player.Warp(bike.transform.position+bike.Right*1.3f,180,0);yield return Frames(3,default);yield return null;
   CaptureBody("02-front.png",new Vector3(0,.95f,2.8f),new Vector3(0,.84f,0),38);
   CaptureBody("03-three-quarter.png",new Vector3(1.7f,1.03f,2.8f),new Vector3(0,.86f,0),38);
   CaptureBody("04-back.png",new Vector3(1.7f,1.03f,-2.8f),new Vector3(0,.86f,0),38);
   CaptureBody("05-face.png",new Vector3(0,1.51f,.70f),new Vector3(0,1.50f,0),35);
   if(!Require(Model.Find("body").gameObject.activeSelf&&!Model.Find("head").gameObject.activeSelf&&!Model.Find("arms").gameObject.activeSelf&&!Model.Find("legs").gameObject.activeSelf,"Third person displays the complete summer character"))yield break;
   foreach(var expression in new[]{"neutral","focused","tired","hurt","surprised","smile","angry","blink","smirk","laugh","worried","side_eye","disgust","embarrassed","exasperated","wink","proud","delighted"}){
    yunmi.ReviewExpression=expression;yield return Frames(1,default);yield return null;
    if(!Require(yunmi.FacialRenderer.gameObject.activeInHierarchy&&yunmi.FacialRenderer.GetBlendShapeWeight(yunmi.FacialRenderer.sharedMesh.GetBlendShapeIndex(expression+"_Open"))>99,"Expression "+expression+" is rendered"))yield break;
    CaptureBody("face-"+expression+".png",new Vector3(0,1.51f,.70f),new Vector3(0,1.50f,0),35);
   }
   yunmi.ReviewExpression="worried";
   for(int frame=0;frame<4;frame++){
    yunmi.ReviewBlink=frame/3f;yield return Frames(1,default);yield return null;
    string face="face_worried"+(frame>0?"_blink"+frame:"");
    if(!Require(Mathf.Abs(yunmi.FacialRenderer.GetBlendShapeWeight(yunmi.FacialRenderer.sharedMesh.GetBlendShapeIndex("worried_Blink"))-frame/3f*100)<.1f,"Worried expression keeps its mouth during eyelid stage "+frame))yield break;
    CaptureBody("blink-"+frame+".png",new Vector3(0,1.51f,.70f),new Vector3(0,1.50f,0),35);
   }
   foreach(var gesture in new[]{"wave","think","surprise"}){
    yunmi.ReviewGesture=gesture;yield return Frames(25,default);yield return null;
    if(!Require(SkinHealthy()&&player.hands.left.frame.gameObject.activeInHierarchy&&player.hands.right.frame.gameObject.activeInHierarchy,"Fitted body and articulated fingers render "+gesture))yield break;
    CaptureBody("gesture-"+gesture+".png",new Vector3(1.3f,1.05f,2.7f),new Vector3(0,.86f,0),38);
   }
   yunmi.ReviewGesture=null;yunmi.ReviewExpression=null;yunmi.ReviewBlink=null;
   bool blinked=false,reopened=false;int firstClosed=-1;float previous=0;
   for(int i=0;i<275;i++){yield return Frames(1,default);float now=yunmi.BlinkAmount;
    if(now>.9f){blinked=true;if(firstClosed<0)firstClosed=i;}
    if(blinked&&previous>0&&now==0)reopened=true;previous=now;
   }
   if(!Require(blinked&&reopened,"The live idle clock closes and reopens both eyelids"))yield break;
   var voice=Resources.LoadAll<AudioClip>("YunmiVoice");
   if(!Require(voice.Length==15&&voice.All(c=>c.frequency==44100&&c.length>.35f),"Fifteen Korean neural reaction takes are imported at 44.1 kHz"))yield break;
   if(!Require(yunmi.Say("exert")&&yunmi.Say("hurt")&&yunmi.Say("fall")&&yunmi.LastVoiceTake.StartsWith("fall",StringComparison.Ordinal)&&!yunmi.Say("fall"),"Urgent injury and fall reactions interrupt effort without repeating the same event"))yield break;
   yield return Frames(35,new ValleyPlayer.Controls{move=Vector2.up,run=true});yield return null;
   if(!Require(SkinHealthy(),"Continuous arms and legs remain finite while running"))yield break;
   CaptureBody("06-running.png",new Vector3(1.5f,.97f,2.8f),new Vector3(0,.87f,0),38);
   player.Equipment.PresentationRoot.gameObject.SetActive(true);player.Warp(bike.transform.position+bike.Right*1.3f,180,0);
   player.Step(.02f,new ValleyPlayer.Controls{slot=3});yield return Frames(90,default);yield return null;
   bool contact=true;
   for(int side=-1;side<=1;side+=2){var fore=yunmi.DeformationJoints[side<0?4:6];var end=fore.TransformPoint(Vector3.down*.235f);var hand=side<0?player.hands.left:player.hands.right;contact&=Vector3.Distance(end,hand.frame.position)<.004f;}
   if(!Require(contact&&player.hands.ArticulatedJoints>=16,"Both continuous forearms meet the sixteen-joint weapon wrists"))yield break;
   if(!Require(!player.hands.GetComponentsInChildren<ValleyYunmiViewArm>().Any(a=>a.gameObject.activeInHierarchy),"Third person hides the first-person arm copies"))yield break;
   CaptureBody("07-smg-contact.png",new Vector3(1.4f,1.13f,2.5f),new Vector3(0,1.02f,.1f),38);
   yunmi.ThirdPerson=false;yield return Frames(3,default);yield return null;Capture("08-smg-first-person.png",player.view);
   if(!Require(player.hands.GetComponentsInChildren<ValleyYunmiViewArm>().Count(a=>a.gameObject.activeInHierarchy)==2,"First person renders two continuous bare forearms and white short sleeves"))yield break;
   player.Warp(bike.transform.position+bike.Right*.78f,0,0);player.Step(.02f,new ValleyPlayer.Controls{range=true});yield return Frames(90,new ValleyPlayer.Controls{jumpHeld=true});
   if(!Require(player.Bicycle==bike&&player.hands.BicycleLeftGripError<.05f&&player.hands.BicycleRightGripError<.05f,"Reference mount preserves both palms on the handlebars"))yield break;
   yunmi.ThirdPerson=true;yield return Frames(4,default);yield return null;
   if(!Require(SkinHealthy(),"Seated elbows and knees bend through continuous skin"))yield break;
   CaptureBody("09-mounted.png",new Vector3(1.8f,1.05f,2.3f),new Vector3(0,.84f,0),40);
   bike.Eject(5,"Summer character review");yield return Frames(20,default);yield return null;
   if(!Require(player.BicycleFall&&SkinHealthy(),"The continuous summer body follows the physical ragdoll"))yield break;
   CaptureBody("10-ragdoll.png",new Vector3(2,1.8f,2),new Vector3(0,.5f,0),45);
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+passed.Count+" live character assertions\n"+string.Join("\n",passed));Exit(0);
  }
  void CaptureBody(string name,Vector3 offset,Vector3 focus,float fov){
   var cameraObject=new GameObject("Independent Yunmi review camera");var camera=cameraObject.AddComponent<Camera>();camera.CopyFrom(player.view);camera.enabled=false;camera.fieldOfView=fov;camera.nearClipPlane=.015f;
   var at=player.transform.TransformPoint(offset);var target=player.transform.TransformPoint(focus);camera.transform.SetPositionAndRotation(at,Quaternion.LookRotation(target-at));
   try{Capture(name,camera);}finally{Destroy(cameraObject);}
  }
  void Capture(string name,Camera camera){
   var previous=RenderTexture.active;var rect=camera.rect;var target=RenderTexture.GetTemporary(1100,1100,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var pixels=new Texture2D(1100,1100,TextureFormat.RGBA32,false);
   try{camera.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1100,1100),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());}
   finally{camera.rect=rect;RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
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
