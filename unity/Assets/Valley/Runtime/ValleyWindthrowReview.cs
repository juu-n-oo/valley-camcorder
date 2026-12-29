using UnityEngine;
using System.Collections;
namespace ValleyCamcorder
{
 public sealed partial class ValleyTape
 {
  bool logsClear=true;
  IEnumerator ShowTimber(Collider fallen,string folder,string tag,Vector3 right)
  {
   if(!fallen||!fallen.TryGetComponent<ValleyFallen>(out var mass)){
    Debug.LogError("LOG missing "+tag);logsClear=false;yield break;
   }
   Physics.SyncTransforms();
   var root=fallen.transform.position;
   var up=fallen.transform.up;
   bool solid=fallen.enabled&&mass.settled&&fallen.gameObject.activeInHierarchy;
   int contacts=0;
   for(int j=1;j<=5;j++){
    var site=root+up*(mass.span*.154f*j);
    if(fallen.Raycast(new Ray(site+Vector3.up*1.3f,Vector3.down),out var h,2.25f)&&Mathf.Abs(h.point.y-site.y)<mass.radius+.12f)contacts++;
   }
   bool pole=fallen.GetComponent<ValleyRoadPole>();
   var plate=fallen.transform.Find("Torn root plate");
   int patches=plate?plate.GetComponentsInChildren<MeshRenderer>().Length:0;
   solid&=contacts>=4&&(pole||patches>=3);
   var cam=new GameObject("Trunk position contact").AddComponent<Camera>();
   cam.CopyFrom(player.view);cam.enabled=false;
   var target=RenderTexture.GetTemporary(1140,772,24);
   cam.targetTexture=target;cam.aspect=1140f/772;cam.rect=new Rect(0,0,1,1);
   cam.nearClipPlane=.014f;cam.fieldOfView=53;
   for(int k=0;k<5;k++){
    var eye=k==0?root-up*1.19f+right*.96f+Vector3.up*.53f:
     k==1?root+right*3.6f+up*mass.span*.42f+Vector3.up*1.55f:
      root+up*(mass.span+.83f)-right*2.02f+Vector3.up*.62f;
    var aim=k==0?root:root+up*(mass.span*(k==1?.36f:.74f));
    if(k>=3){
     var rear=-Vector3.ProjectOnPlane(up,Vector3.up).normalized;
     float d0=Mathf.Clamp(mass.radius*8,.97f,2.46f);
     aim=root+Vector3.up*(pole?.08f:mass.radius);
     float best=-1;
     for(int s=0;s<11;s++){
      var d=Quaternion.Euler(0,(k==3?-1:1)*(31+s*11),0)*rear;
      var trial=aim+d*d0+Vector3.up*(.32f+.31f*(s%3))*d0;
      var ray=new Ray(trial,(aim-trial).normalized);
      float distance=Vector3.Distance(trial,aim);
      if(Physics.CheckSphere(trial,.1f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
      float span=Physics.Raycast(ray,out var obstacle,distance,player.interactionMask,QueryTriggerInteraction.Ignore)?
       obstacle.distance/distance:1;
      float rank=span-s*.012f;
      if(rank>best){best=rank;eye=trial;}
     }
    }
    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
    cam.Render();SaveIndexFrame(folder,$"Trunk-{tag}-{k}",target);
    yield return null;
   }
   Debug.Log($"LOG {tag} enabled={fallen.enabled} settled={mass.settled} radius={mass.radius:F3} hits={contacts}/5 roots={patches} base={root:F2} pass={solid}");
   logsClear&=solid;
   cam.targetTexture=null;Destroy(cam.gameObject);RenderTexture.ReleaseTemporary(target);
  }
  IEnumerator InspectMast(string folder)
  {
   foreach(var post in FindObjectsByType<ValleyRoadPole>()){
    if(post.Down||post.Lamp||!post.Mast||!post.Mast.enabled)continue;
    var right=post.transform.right;
    var dir=Vector3.Cross(right,Vector3.up).normalized;
    post.Strike(dir,3,true);
    yield return new WaitForSeconds(.72f);
    yield return ShowTimber(post.Mast,folder,"Mast",right);
    yield break;
   }
   Debug.LogError("LOG no pole");logsClear=false;
  }
 }
}
