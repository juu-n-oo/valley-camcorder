using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 // One continuous skin/cotton mesh spans the first-person elbow, using the same
 // shoulder/elbow/wrist solution as the articulated contact hand.
 public sealed class ValleyYunmiViewArm:MonoBehaviour
 {
  Transform upper,lower;Mesh mesh;
  public static ValleyYunmiViewArm Create(Transform parent,Mesh source){
   if(!source)return null;
   var o=new GameObject("Yunmi continuous view arm");o.transform.SetParent(parent,false);
   var arm=o.AddComponent<ValleyYunmiViewArm>();arm.mesh=Instantiate(source);
   arm.upper=new GameObject("View shoulder").transform;arm.lower=new GameObject("View elbow").transform;
   arm.upper.SetParent(o.transform,false);arm.lower.SetParent(o.transform,false);
   var weights=new BoneWeight[source.vertexCount];var positions=source.vertices;
   for(int i=0;i<weights.Length;i++){
    var t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.43f,.61f,-positions[i].z));
    weights[i]=new BoneWeight{boneIndex0=0,boneIndex1=1,weight0=1-t,weight1=t};
   }
   arm.mesh.boneWeights=weights;arm.mesh.bindposes=new[]{Matrix4x4.identity,Matrix4x4.Translate(Vector3.forward*.52f)};
   var r=o.AddComponent<SkinnedMeshRenderer>();r.sharedMesh=arm.mesh;r.sharedMaterial=ValleyYunmi.Colour;
   r.bones=new[]{arm.upper,arm.lower};r.rootBone=o.transform;r.quality=SkinQuality.Bone2;r.updateWhenOffscreen=true;
   r.localBounds=new Bounds(Vector3.zero,Vector3.one*4);r.shadowCastingMode=ShadowCastingMode.Off;
   o.SetActive(false);return arm;
  }
  public void Pose(Vector3 shoulder,Vector3 elbow,Vector3 wrist,bool active){
   upper.SetPositionAndRotation(shoulder,Quaternion.FromToRotation(Vector3.back,elbow-shoulder));upper.localScale=new Vector3(1,1,(elbow-shoulder).magnitude/.52f);
   lower.SetPositionAndRotation(elbow,Quaternion.FromToRotation(Vector3.back,wrist-elbow));lower.localScale=new Vector3(1,1,(wrist-elbow).magnitude/.48f);
   gameObject.SetActive(active);
  }
  void OnDestroy(){if(mesh)Destroy(mesh);}
 }
}
