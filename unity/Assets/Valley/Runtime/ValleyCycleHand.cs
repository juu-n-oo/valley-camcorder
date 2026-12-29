using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 // The web and native bicycle use the same source mesh, weights and finger curves.
 public sealed class ValleyCycleHand:MonoBehaviour
 {
  [Serializable] public sealed class State {public float[] angles;public float spread;}
  [Serializable] public sealed class Digit {public string name;public float[] root,a,b,c,tip;}
  [Serializable] public sealed class HardwareData
  {
   public float[] left_grip,right_grip,right_button,left_horn,grip_forward,grip_up,grip_in_hand,palm_contact;
   public float grip_radius;
  }
  [Serializable] public sealed class SkinData {public int id,count;public string joints,weights;}
  [Serializable] public sealed class ContactData
  {
   public HardwareData hardware;public Digit[] digits;public float[] wrist,palm,palmSurface,hornWristShift;
   public State[] wrap,brake,relaxed;public State button,horn;public SkinData[] skins;
  }
  static ContactData data;
  public static ContactData Data=>data??=JsonUtility.FromJson<ContactData>(Resources.Load<TextAsset>("ValleyBicycle/Hand").text);
  public static Vector3 P(float[] a)=>new(a[0],a[1],a[2]);
  static readonly Matrix4x4 Flip=Matrix4x4.Scale(new Vector3(1,1,-1));
  // Only bone transforms change at run time. Decode the reference and fit
  // the fixed wrist once for both hands, before the first AI reaches a bike.
  static Mesh[] palms;
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
  static void PrepareRide()
  {
   double start=Time.realtimeSinceStartupAsDouble;
   _=ValleyCycleReference.MountDuration;
   _=Data;
   double ready=Time.realtimeSinceStartupAsDouble;
   _=Templates();
   if(Debug.isDebugBuild||Array.IndexOf(Environment.GetCommandLineArgs(),"--match-review")>=0)
    Debug.Log($"CYCLE PREP references={(ready-start)*1000:F2}ms palms={(Time.realtimeSinceStartupAsDouble-ready)*1000:F2}ms meshes={palms.Length}");
  }
  static Mesh[] Templates()
  {
   if(palms!=null&&palms.Length>0&&palms[0])return palms;
   var meshes=new Dictionary<int,Mesh>();
   foreach(var source in Resources.LoadAll<Mesh>("ValleyBicycle/HandMeshes"))meshes[int.Parse(source.name.Split('-')[1])]=source;
   var skins=Data.skins;
   var templates=new Mesh[skins.Length];
   for(int s=0;s<skins.Length;s++){
    var source=skins[s];
    var mesh=Instantiate(meshes[source.id]);templates[s]=mesh;
    mesh.hideFlags=HideFlags.DontSave;
    var jb=Convert.FromBase64String(source.joints);var wb=Convert.FromBase64String(source.weights);
    var indices=new ushort[jb.Length/2];var weights=new float[wb.Length/4];Buffer.BlockCopy(jb,0,indices,0,jb.Length);Buffer.BlockCopy(wb,0,weights,0,wb.Length);
    var bw=new BoneWeight[mesh.vertexCount];for(int i=0;i<bw.Length;i++){var a=i*4;bw[i]=new BoneWeight{
     boneIndex0=indices[a],boneIndex1=indices[a+1],boneIndex2=indices[a+2],boneIndex3=indices[a+3],
     weight0=weights[a],weight1=weights[a+1],weight2=weights[a+2],weight3=weights[a+3]};}
    FitWrist(mesh,bw);
    mesh.boneWeights=bw;var bind=new Matrix4x4[16];for(int i=0;i<16;i++)bind[i]=Matrix4x4.identity;mesh.bindposes=bind;
   }
   Application.quitting-=DisposePalms;
   Application.quitting+=DisposePalms;
   return palms=templates;
  }
  static void DisposePalms()
  {
   Application.quitting-=DisposePalms;
   if(palms==null)return;
   foreach(var mesh in palms)if(mesh)Destroy(mesh);
   palms=null;
  }
  readonly Matrix4x4[] palette=new Matrix4x4[16];
  readonly Vector3[] pads=new Vector3[5];
  Transform[] joints;
  public Vector3 Pad(int i)=>transform.TransformPoint(Flip.MultiplyPoint3x4(pads[i]));
  public Vector3 PalmSurface=>transform.TransformPoint(Flip.MultiplyPoint3x4(P(Data.palmSurface)));
  static Matrix4x4 Around(Vector3 p,Vector3 axis,float angle)=>Matrix4x4.Translate(p)*Matrix4x4.Rotate(Quaternion.AngleAxis(angle*Mathf.Rad2Deg,axis))*Matrix4x4.Translate(-p);
  static void FitWrist(Mesh mesh,BoneWeight[] weights){
   // The authored grip and finger surfaces remain fixed. Blend only the
   // rigid heel into the narrower forearm behind the measured wrist.
   var wrist=Flip.MultiplyPoint3x4(P(Data.wrist));
   var points=mesh.vertices;
   // ValleyMeshImporter stores the forearm's RGB channels in 1/180
   // increments. Color32 normalizes by 255 and left a dark wrist edge.
   var tones=new Color[points.Length];
   var forearm=new Color(171/180f,140/180f,119/180f);
   for(int i=0;i<points.Length;i++){
    tones[i]=forearm;
    var delta=points[i]-wrist;
    var w=weights[i];
    if(delta.x>=.015f||w.boneIndex0!=0||w.weight0<.99999f)continue;
    float taper=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.023f,.015f,delta.x));
    if(delta.x<0)delta.x*=Mathf.Lerp(.51f,1,taper);
    delta.y*=Mathf.Lerp(.50f,1,taper);
    delta.z*=Mathf.Lerp(.31f,1,taper);
    points[i]=wrist+delta;
   }
   mesh.vertices=points;
   mesh.colors=tones;
   mesh.RecalculateNormals();
  }
  public static ValleyCycleHand Create(Transform parent,int side)
  {
   var obj=new GameObject(side>0?"Najin bicycle left hand":"Najin bicycle right hand");obj.transform.SetParent(parent,false);
   var hand=obj.AddComponent<ValleyCycleHand>();hand.joints=new Transform[16];
   for(int i=0;i<16;i++){var t=new GameObject("Contact joint "+i).transform;t.SetParent(obj.transform,false);hand.joints[i]=t;}
   foreach(var mesh in Templates()){
    var child=new GameObject("Continuous palm and five fingers");child.transform.SetParent(obj.transform,false);
    var r=child.AddComponent<SkinnedMeshRenderer>();r.sharedMesh=mesh;r.bones=hand.joints;r.rootBone=obj.transform;r.quality=SkinQuality.Bone4;
    r.sharedMaterial=ValleyNajinAssets.CyclePalm;r.localBounds=new Bounds(Vector3.zero,Vector3.one*.6f);r.updateWhenOffscreen=true;r.shadowCastingMode=ShadowCastingMode.Off;
   }
   return hand;
  }
  static void SetMatrix(Transform node,Matrix4x4 m,bool world=false)
  {
   var pos=m.GetColumn(3);var up=(Vector3)m.GetColumn(1);var f=(Vector3)m.GetColumn(2);
   var rotation=Quaternion.LookRotation(f,up);
   if(world)node.SetPositionAndRotation(pos,rotation);else node.SetLocalPositionAndRotation(pos,rotation);
   node.localScale=new Vector3(m.determinant<0?-1:1,1,1);
  }
  // Thumb proximal, middle, distal flexion and opposition in radians.
  // The thumb curls around the underside of the 16 mm grip, then unhooks
  // on the way to the button. Keep the authored end contacts and wrist.
  static Vector4 ThumbCurve(bool horn,float press)
  {
   var rest=new Vector4(-.011347f,-.096166f,.694138f,-.051831f);
   var lift=horn?new Vector4(.05f,-.38f,-.44f,0):new Vector4(.36f,-.72f,-.84f,.12f);
   var reach=horn?new Vector4(.1f,-.16f,-.30f,0):new Vector4(.42f,-.56f,-.48f,.1f);
   float t=Mathf.Clamp01(press);
   return rest*(1-t)+Vector4.Lerp(lift,reach,t)*Mathf.Sin(t*Mathf.PI);
  }
  public void Pose(ValleyBicycle bike,ValleyCycleAnatomy.Arm arm,float horn,float button,float brake)
  {
   gameObject.SetActive(true);
   var world=bike.transform.localToWorldMatrix*Flip*arm.HandMatrix*Flip;SetMatrix(transform,world,true);
   // Match hand and painted grip as one assembly, including reflected
   // left/right transforms. Never touch the local finger matrices.
   if(ValleyBicycle.Fit168){
    var parent=transform.parent.lossyScale;
    float size=bike.transform.lossyScale.y;
    transform.localScale=Vector3.Scale(transform.localScale,new Vector3(
     size/Mathf.Max(.0001f,Mathf.Abs(parent.x)),size/Mathf.Max(.0001f,Mathf.Abs(parent.y)),
     size/Mathf.Max(.0001f,Mathf.Abs(parent.z))));
   }
   palette[0]=Matrix4x4.identity;
   var thumb=ThumbCurve(arm.Side>0,arm.Side>0?horn:button);
   for(int i=0;i<5;i++){
    var d=Data.digits[i];var relaxed=Data.relaxed[i];var wrap=Data.wrap[i];
    var press=i==4?(arm.Side>0?horn:button):0;var target=i==4?(arm.Side>0?Data.horn:Data.button):wrap;
    var grip=Mathf.Clamp01(arm.Grip)*(i<4&&arm.Side>0?1-horn*.5f:1);
    var spread=wrap.spread;
    if(i<2)spread=Mathf.Lerp(spread,Data.brake[i].spread,brake);
    if(i==4)spread=Mathf.Lerp(spread,target.spread,press)+thumb.w;
    spread=Mathf.Lerp(relaxed.spread,spread,grip);
    var m=Around(P(d.root),Vector3.up,spread);
    for(int j=0;j<3;j++){
     var angle=wrap.angles[j];
     if(i<2)angle=Mathf.Lerp(angle,Data.brake[i].angles[j],brake);
     if(i==4)angle=Mathf.Lerp(angle,target.angles[j],press)+thumb[j];
     angle=Mathf.Lerp(relaxed.angles[j],angle,grip);
     var pivot=P(j==0?d.a:j==1?d.b:d.c);var next=P(j==0?d.b:j==1?d.c:d.tip);var direction=next-pivot;
     var axis=new Vector3(-direction.z,0,direction.x).normalized;
     m*=Around(pivot,axis,angle);palette[1+i*3+j]=m;
    }
    pads[i]=m.MultiplyPoint3x4(P(d.tip));
   }
   for(int i=0;i<16;i++)SetMatrix(joints[i],Flip*palette[i]*Flip);
  }
 }
}
