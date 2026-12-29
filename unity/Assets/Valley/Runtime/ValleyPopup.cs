using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  // Both H3 variants use their own apron cuts. Only original donor triangles
  // affected by the Blender boolean are removed before the door header pass.
  sealed class LiftKit
  {
   public Mesh apron,well,lid,glass;
   public byte[] cut;
   internal bool Valid=>apron&&well&&lid&&glass&&cut!=null;
   public LiftKit(string code,int count){
    var mask=Resources.Load<TextAsset>("Fleet/"+code+"Trim");
    if(!mask||mask.bytes.Length!=(count/3+7)/8)return;
    cut=mask.bytes;
    foreach(var mesh in Resources.LoadAll<Mesh>("Fleet/"+code+"Lift"))
     switch(mesh.name){
      case "ValleyMesh-0-0":apron=mesh;break;
      case "ValleyMesh-1-0":well=mesh;break;
      case "ValleyMesh-2-0":lid=mesh;break;
      case "ValleyMesh-3-0":glass=mesh;break;
     }
   }
  }
  Material radiant;
  float releaseDelay;
  void Hinges()
  {
   var set=fit.liftKit;
   Material Enamel(string name,float gloss){
    var m=new Material(Shader.Find("Valley/Weathered Surface")){name=name,enableInstancing=true};
    m.SetFloat("_Kind",96);m.SetFloat("_Smoothness",gloss);
    paints[name]=m;return m;
   }
   RenderPart(Node(transform,"Retained fender",Vector3.zero),set.apron,fit.paint);
   var enamel=Enamel("Cobalt cap",.53f);
   RenderPart(Node(transform,"Rolled seat",Vector3.zero),set.well,enamel);
   radiant=Enamel("Sealed beam",.72f);radiant.SetFloat("_Kind",99);
   for(int i=0;i<2;i++){
    var pivot=lamps[i];
    pivot.localPosition=new((2*i-1)*.754f,tracks?.852f:.891f,1.18f);
    pivot.localRotation=Quaternion.Euler(24.3f,0,0);
    RenderPart(Node(pivot,"Retractor",Vector3.zero),set.lid,enamel);
    var lens=Node(pivot,"Fluted lens",Vector3.zero);
    RenderPart(lens,set.glass,radiant);
    var light=beams[i];
    light.transform.localPosition=Quaternion.Euler(9.4f,0,0)*new Vector3(0,-.071f,.496f);
    light.transform.localRotation=Quaternion.Euler(12.6f,0,0);
    light.color=new Color(1,.934f,.81f);
    light.range=34;light.spotAngle=51;light.innerSpotAngle=24;
   }
  }
  void Lighting(float dt)
  {
   if(!popup){
    foreach(var b in beams)b.enabled=lit;
    Glow("Beam",Color.white,lit);return;
   }
   // The switch cuts current immediately. Release the hinge detent only
   // after the bulbs go dark. Reversing L during travel keeps the same phase.
   if(lit)releaseDelay=.08f;
   float motion=lit?dt:Mathf.Max(0,dt-releaseDelay);
   if(!lit)releaseDelay=Mathf.Max(0,releaseDelay-dt);
   lift=Mathf.MoveTowards(lift,lit?1:0,motion/(lit?.47f:.40f));
   var alpha=Mathf.SmoothStep(0,1,lift);
   if(radiant){
    var pitch=Quaternion.Euler(Mathf.Lerp(24.3f,-9.4f,alpha),0,0);
    foreach(var t in lamps)t.localRotation=pitch;
   }else foreach(var t in lamps)t.localPosition=new(t.localPosition.x,.43f+.238f*alpha,1.555f);
   bool powered=lit&&lift>=.96f;
   float warm=powered?Mathf.SmoothStep(.12f,1,Mathf.InverseLerp(.96f,1,lift)):0;
   foreach(var b in beams){b.enabled=powered;b.intensity=19*warm;}
   if(radiant)radiant.SetColor("_EmissionColor",new Color(1,.82f,.55f)*1.14f*warm);
   else Glow("Beam",Color.white,powered);
  }

  internal bool ExamineLamp(string label,float dt,bool power,float low,float high)
  {
   Lighting(dt);
   bool ok=radiant&&lamps.Count==2&&beams.Count==2&&lift>=low&&lift<=high;
   int i=0;
   foreach(var b in beams){
    ok&=b.enabled==power;
    if(power)ok&=Vector3.Dot(b.transform.forward,transform.forward)>.985f&&b.intensity>2;
    ok&=b.transform.parent.Find("Fluted lens")&&b.transform.parent.Find("Retractor");
    i++;
   }
   if(radiant)ok&=(radiant.GetColor("_EmissionColor").maxColorComponent>.1f)==power;
   Debug.Log($"POPUP {label} tracks={tracks} phase={lift:F3} power={power} lamps={i} pass={ok}");
   return ok;
  }
 }

 public sealed partial class ValleyTape
 {
  IEnumerator ReviewPopup(ValleyHouseArmor start,string folder)
  {
   var origin=start.transform.position;
   var forward=start.transform.forward;
   start.Release();start.gameObject.SetActive(false);Destroy(start.gameObject);
   var cam=new GameObject("Retractable lamp plate").AddComponent<Camera>();
   cam.CopyFrom(player.view);cam.enabled=false;
   var rt=RenderTexture.GetTemporary(1192,764,24);
   cam.targetTexture=rt;cam.rect=new Rect(0,0,1,1);cam.aspect=1192f/764;
   cam.nearClipPlane=.012f;
   bool pass=true;
   for(int side=0;side<2;side++){
    var kit=new HouseKit();kit.Preset(3,side==1);
    var item=ValleyHouseArmor.Spawn(player,origin,forward,kit);item.ReviewDrive=true;
    yield return null;
    void Pose(string key,float dt,bool power,float a,float b)
    {
     pass&=item.ExamineLamp(key,dt,power,a,b);
     for(int view=0;view<3;view++){
      var target=view==0?new Vector3(0,.802f,.96f):new Vector3(.75f,.796f,1.441f);
      var offset=view switch{0=>new Vector3(1.1f,.89f,3.23f),1=>new Vector3(.4f,.403f,.895f),_=>new Vector3(.006f,.127f,.94f)};
      cam.fieldOfView=view==0?46:34;
      cam.transform.SetPositionAndRotation(item.transform.TransformPoint(target+offset),
       Quaternion.LookRotation(-item.transform.TransformDirection(offset),item.transform.up));
      cam.Render();SaveIndexFrame(folder,$"Lift-{side}-{key}-{view}",rt);
     }
    }
    Pose("Closed",0,false,0,0);
    item.Toggle();Pose("Rise",.238f,false,.46f,.61f);Pose("Light",.237f,true,1,1);
    item.Toggle();Pose("Dark",.07f,false,1,1);Pose("Return",.20f,false,.42f,.6f);Pose("Shut",.26f,false,0,0);
    item.Toggle();pass&=item.ExamineLamp("partial",.24f,false,.45f,.63f);
    item.Toggle();pass&=item.ExamineLamp("reverse",.16f,false,.26f,.38f);
    item.Toggle();pass&=item.ExamineLamp("reverse again",.06f,false,.38f,.50f);
    item.gameObject.SetActive(false);Destroy(item.gameObject);
    yield return null;
   }
   cam.targetTexture=null;Destroy(cam.gameObject);RenderTexture.ReleaseTemporary(rt);
   Debug.Log("POPUP total pass="+pass);Application.Quit(pass?0:1);
  }
 }
}
