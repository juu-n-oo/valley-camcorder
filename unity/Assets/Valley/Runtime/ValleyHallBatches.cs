using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
 // A floor kit repeats vertically but the permanent walls, standable
 // surfaces, lights, doors and occupants must keep independent lifetimes.
 // Draw the repeated visual kits directly; do not disable a floor root.
 internal sealed class ValleyHallBatches : MonoBehaviour
 {
  sealed class Batch {
   internal Mesh mesh;
   internal int visible;
   internal Matrix4x4[] matrix;
   internal Bounds box;
  }
  struct Kit{
   internal Vector3 center;
   internal float radius,limit;
   internal Matrix4x4 matrix;
   internal Batch owner;
  }
  Kit[] floors;
  Batch[] batches;
  Bounds estate;
  Material skin;
  readonly Plane[] planes=new Plane[6];
  internal int Visible {get;private set;}
  internal int Submitted {get;private set;}
  internal int Count=>floors?.Length??0;

  internal bool Collect(ValleyQuarter.Plan data,Dictionary<string,Mesh> library)
  {
   var material=Resources.Load<Material>("Block/Halls");
   if(!SystemInfo.supportsInstancing||!material||!material.enableInstancing||
      !material.shader||!material.shader.isSupported||BattleRules.Has("--individual-halls"))return false;
   skin=material;
   var byMesh=new Dictionary<Mesh,Batch>();
   var parts=new List<Kit>();
   foreach(var item in data.geometry){
    if(!Accept(item))continue;
    var mesh=library["ValleyMesh-"+item.id+"-0"];
    var tr=Matrix4x4.TRS(transform.TransformPoint(ValleyQuarter.Point(item.at)),
        Quaternion.Euler(item.tilt,item.yaw,0),ValleyQuarter.Point(item.size));
    if(!byMesh.TryGetValue(mesh,out var batch)){
     batch=new Batch{mesh=mesh};
     byMesh.Add(mesh,batch);
    }
    batch.visible++;
    var center=tr.MultiplyPoint3x4(mesh.bounds.center);
    float radius=Vector3.Scale(mesh.bounds.extents,ValleyQuarter.Point(item.size)).magnitude;
    var box=new Bounds(center,Vector3.one*2*radius);
    if(parts.Count==0)estate=box;else estate.Encapsulate(box);
    parts.Add(new Kit{center=center,radius=radius,matrix=tr,limit=item.limit,owner=batch});
   }
   if(parts.Count==0)return false;
   floors=parts.ToArray();
   batches=new Batch[byMesh.Count];
   int index=0;
   foreach(var group in byMesh.Values){
    group.matrix=new Matrix4x4[group.visible];
    batches[index++]=group;group.visible=0;
   }
   Debug.Log($"STOREYS batch={index} shells+trim={parts.Count}");
   return true;
  }
  internal static bool Accept(ValleyQuarter.Entry item)=>
   item.style==95&&item.limit>0&&string.IsNullOrEmpty(item.group)&&!(item.parts?.Length>0)&&
   ((item.kind=="Hall"||item.kind=="Inside"&&item.limit==35)&&string.IsNullOrEmpty(item.bank)||
    (item.kind=="Balustrade"||item.kind=="GalleryStep")&&item.bank=="metal");
  void OnEnable()=>RenderPipelineManager.beginCameraRendering+=Render;
  void OnDisable()=>RenderPipelineManager.beginCameraRendering-=Render;

  void Render(ScriptableRenderContext context,Camera eye){
   if(!eye||!skin||floors==null)return;
   using var watch=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Block.Floors"):default;
   GeometryUtility.CalculateFrustumPlanes(eye,planes);
   if(!GeometryUtility.TestPlanesAABB(planes,estate))return;
   var observer=eye.transform.position;
   float scale=eye.orthographic?1:Mathf.Clamp(.57735f/Mathf.Tan(.5f*Mathf.Deg2Rad*eye.fieldOfView),.913f,5);
   scale*=Mathf.Max(1,QualitySettings.lodBias);
   int visible=0,submitted=0;
   foreach(var group in batches)group.visible=0;
   for(int i=0;i<floors.Length;i++){
    ref var kit=ref floors[i];
    float distance=(kit.center-observer).sqrMagnitude;
    float maximum=kit.limit*scale+kit.radius;
    if(distance>maximum*maximum)continue;
    // Include the closest off-screen cast shadows. A second camera,
    // including a mirror, gets its own complete independent submission.
    float margin=kit.radius+(distance<625?6:.11f);
    int j=0;
    for(;j<6;j++)if(planes[j].GetDistanceToPoint(kit.center)<-margin)break;
    if(j!=6)continue;
    var group=kit.owner;
    var bounds=new Bounds(kit.center,Vector3.one*(2*kit.radius+.036f));
    if(group.visible==0)group.box=bounds;else group.box.Encapsulate(bounds);
    group.matrix[group.visible++]=kit.matrix;visible++;
   }
   var setup=new RenderParams(skin){camera=eye,receiveShadows=true,shadowCastingMode=ShadowCastingMode.On};
   foreach(var group in batches)if(group.visible>0){
    setup.worldBounds=group.box;
    for(int k=0;k<group.visible;k+=511){
     Graphics.RenderMeshInstanced(setup,group.mesh,0,group.matrix,Mathf.Min(511,group.visible-k),k);submitted++;
    }
   }
   if(eye.cameraType==CameraType.Game){Visible=visible;Submitted=submitted;}
  }
 }
}
