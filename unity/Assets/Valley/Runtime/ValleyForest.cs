using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 public sealed class ValleyForest:MonoBehaviour
 {
  public ValleyWorld world;
  public Mesh[] nearMeshes,farMeshes;
  public int[] nearVariants,farVariants;
  public Material bark,leaves;
  Material nearLeaves;
  ValleyManifest.Tree[] recipe;
  Matrix4x4[] trees;Matrix4x4[][] visible;
  readonly int[] counts=new int[6];readonly Plane[] planes=new Plane[6];
  internal static float DetailFactor=1;
  public int VisibleNear {get;private set;}
  public int VisibleFar {get;private set;}
  void OnEnable()=>RenderPipelineManager.beginCameraRendering+=Render;
  void OnDisable()=>RenderPipelineManager.beginCameraRendering-=Render;
  void Start(){
   if(!world||world.Map.forestTrees==null)return;
   bark=new Material(bark){enableInstancing=true};leaves=new Material(leaves){enableInstancing=true};
   nearLeaves=new Material(leaves){name="Individual folded leaves",enableInstancing=true};nearLeaves.SetFloat("_Kind",51);
  }
  void Render(ScriptableRenderContext context,Camera camera){
   if(!camera||!world||world.OuterTrees==null||world.Map.forestTrees==null||!nearLeaves)return;
   if(trees==null){
    var main=Array.FindAll(world.Map.forestTrees,tree=>!ValleyMeasuredRelief.InChannel(world.ExtendedChannel,tree));
    recipe=new ValleyManifest.Tree[main.Length+world.OuterTrees.Length];
    Array.Copy(main,recipe,main.Length);Array.Copy(world.OuterTrees,0,recipe,main.Length,world.OuterTrees.Length);
    trees=new Matrix4x4[recipe.Length];visible=new Matrix4x4[6][];
    for(int i=0;i<6;i++)visible[i]=new Matrix4x4[recipe.Length];
    for(int i=0;i<trees.Length;i++){
     var t=recipe[i];trees[i]=Matrix4x4.TRS(new Vector3(t.x,t.y-.035f,-t.z),ValleyManifest.Turn(t.angle),new Vector3(t.height*t.width,t.height,t.height*t.width));
    }
   }
   GeometryUtility.CalculateFrustumPlanes(camera,planes);Array.Clear(counts,0,6);
   var eye=camera.transform.position;
   // The high map camera sees both banks and uses the distant canopy meshes.
   var maxDistance=Mathf.Lerp(420*DetailFactor,1250,Mathf.InverseLerp(55,430,eye.y));
   var detailDistance=48*DetailFactor;
   for(int i=0;i<trees.Length;i++){
    var t=recipe[i];var p=new Vector3(t.x,t.y+t.height*.53f,-t.z);var dx=p.x-eye.x;var dz=p.z-eye.z;var d=dx*dx+dz*dz;
    if(d>maxDistance*maxDistance)continue;float radius=t.height*.64f;bool inside=true;
    for(int j=0;j<6;j++)if(planes[j].GetDistanceToPoint(p)<-radius){inside=false;break;}
    if(!inside)continue;int g=(d+(p.y-eye.y)*(p.y-eye.y)<detailDistance*detailDistance?0:3)+t.variant;visible[g][counts[g]++]=trees[i];
   }
   VisibleNear=counts[0]+counts[1]+counts[2];VisibleFar=counts[3]+counts[4]+counts[5];
   for(int lod=0;lod<2;lod++){
    var meshes=lod==0?nearMeshes:farMeshes;var variants=lod==0?nearVariants:farVariants;
    for(int m=0;m<meshes.Length;m++){
     int g=lod*3+variants[m],n=counts[g];if(n==0)continue;
     var style=int.Parse(meshes[m].name.Split('-')[2]);var mat=style==3?bark:lod==0?nearLeaves:leaves;
     var rp=new RenderParams(mat){camera=camera,shadowCastingMode=lod==0?ShadowCastingMode.On:ShadowCastingMode.Off,
      receiveShadows=true,worldBounds=new Bounds(new Vector3(0,80,-100),new Vector3(5900,1500,5900))};
     for(int offset=0;offset<n;offset+=1023)Graphics.RenderMeshInstanced(rp,meshes[m],0,visible[g],Mathf.Min(1023,n-offset),offset);
    }
   }
  }
  void OnDestroy(){if(nearLeaves)Destroy(nearLeaves);if(bark)Destroy(bark);if(leaves)Destroy(leaves);}
 }
}
