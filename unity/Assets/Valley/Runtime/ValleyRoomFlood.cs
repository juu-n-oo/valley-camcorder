using UnityEngine;
using System.Collections.Generic;
namespace ValleyCamcorder {
 internal sealed partial class ValleyMapInteractions {
  // Each suite is a separate volume, even when the next floor has the same plan.
  sealed class Spill {
   public Transform room,bath,lounge,entry,threshold;
   public ValleyFixture door;
   public int feeds;
   public float width,depth,wet,spread;
   public float PoolArea=>1.95f*2.33f;
   public float DryArea=>(width-2.86f)*(depth-1.41f)-PoolArea;
   public float Head=>wet/PoolArea+.026f;
   public float Hall=>spread/DryArea;
   public bool Open=>!door||door.opened||door.Broken;
  }
  readonly List<Spill> pools=new();
  Material waterSheet;
  Mesh[] rubble;
  Mesh sheet;
  void DetailAssets(){
   if(sheet)return;
   var model=Resources.Load<GameObject>("FloodDetail");
   if(!model)return;
   var fragments=new List<Mesh>();
   foreach(var part in model.GetComponentsInChildren<MeshFilter>()){
    if(part.name=="Ripples")sheet=part.sharedMesh;
    else fragments.Add(part.sharedMesh);
   }
   rubble=fragments.ToArray();
  }
  void BrokenPipe(Vector3 at){
   var mirrors=player.world.GetComponent<ValleyGuestMirror>();
   if(!mirrors||!mirrors.Locate(at,out var room,out var width,out var depth))return;
   foreach(var pool in pools)if(pool.room==room){pool.feeds++;return;}
   DetailAssets();
   if(!sheet)return;
   if(!waterSheet)waterSheet=new Material(Resources.Load<Shader>("RoomWater"));
   var spill=new Spill{width=width,depth=depth,room=room,feeds=1};
   foreach(var door in floodDoors){
    if(!door||door.kind!="door")continue;
    var hinge=room.InverseTransformPoint(door.transform.position);
    if(Mathf.Abs(hinge.y)<.17f&&Mathf.Abs(hinge.x-1.95f)<.12f&&Mathf.Abs(hinge.z+6.5f)<.35f){
     spill.door=door;break;
    }
   }
   Transform Patch(string label,float x,float z,float w,float d){
    var go=new GameObject(label);
    go.transform.SetParent(room,false);
    go.transform.localPosition=new Vector3(x,0,z);
    go.transform.localScale=new Vector3(w,1,d);
    go.AddComponent<MeshFilter>().sharedMesh=sheet;
    var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=waterSheet;
    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    go.SetActive(false);return go.transform;
   }
   float inner=width-2.86f;
   spill.bath=Patch("Bathroom water",.975f,-depth+1.165f,1.82f,2.21f);
   spill.threshold=Patch("Door surge",1.95f,-depth+1.24f,.19f,.94f);
   spill.lounge=Patch("Lounge water",(inner+1.95f)/2,-(depth+1.41f)/2,inner-2.07f,depth-1.56f);
   spill.entry=Patch("Entry water",.975f,-(depth-.92f)/2,1.95f,depth-3.9f);
   pools.Add(spill);
   Debug.Log($"PIPE {room.name} door={spill.door!=null}");
  }
  void WaterTick(float dt){
   if(dt<=0)return;
   foreach(var p in pools){
    if(!p.room)continue;
    p.wet=Mathf.Min(.66f*p.PoolArea,p.wet+dt*.105f*p.feeds);
    if(p.Open&&p.Head>p.Hall){
     float gap=p.Head-p.Hall;
     float equal=gap/(1/p.PoolArea+1/p.DryArea);
     float amount=Mathf.Min(p.wet*.84f,Mathf.Min(equal,dt*1.45f*Mathf.Sqrt(gap)));
     p.wet-=amount;p.spread+=amount;
    }
    p.spread=Mathf.Min(p.DryArea*.63f,p.spread);
    void Set(Transform patch,float height,bool visible){
     if(patch.gameObject.activeSelf!=visible)patch.gameObject.SetActive(visible);
     if(visible){var pos=patch.localPosition;pos.y=height;patch.localPosition=pos;}
    }
    Set(p.bath,p.Head+.006f,p.wet>.0001f);
    Set(p.threshold,(p.Head+p.Hall)*.5f,p.Open&&p.Hall>.001f);
    Set(p.lounge,p.Hall+.012f,p.spread>.004f);
    Set(p.entry,p.Hall+.012f,p.spread>.12f);
   }
  }
  internal bool ReviewRoomWater(){
   foreach(var item in all){
    if(!item||item.Broken||item.kind!="ceramic"||item.Recipe==null||!HasPoint(item.Recipe.leakAt))continue;
    var outlet=ValleyManifest.Point(item.Recipe.leakAt);
    var mirrors=player.world.GetComponent<ValleyGuestMirror>();
    if(!mirrors||!mirrors.Locate(outlet,out _,out _,out _))continue;
    item.Break(outlet);
    if(pools.Count==0||!pools[0].door)return false;
    var p=pools[0];bool old=p.door.opened;
    try{
     p.door.opened=false;
     for(int i=0;i<320;i++)WaterTick(.05f);
     float closed=p.Head,initial=p.wet;
     if(closed<.25f||p.spread!=0)return false;
     p.door.opened=true;
     for(int i=0;i<80;i++)WaterTick(.05f);
     float error=Mathf.Abs(initial+.42f-p.wet-p.spread);
     Debug.Log($"FLOOD closed={closed:F3} open={p.Head:F3} lounge={p.Hall:F3} massError={error:F6}");
     return p.Head<closed&&p.Hall>.02f&&error<.001f&&p.lounge.gameObject.activeSelf;
    }finally{p.door.opened=old;}
   }
   Debug.LogError("FLOOD missing test suite");
   return false;
  }
  float lastCrack;
  internal void Chips(Vector3 at,Vector3 direction,bool ceramic){
   if(!player||(player.transform.position-at).sqrMagnitude>45*45)return;
   DetailAssets();
   if(rubble==null||rubble.Length==0)return;
   var spray=Particles(at,"Fracture chips",tint,false,.22f,ceramic?.84f:1.37f,
      ceramic?.014f:.044f,ceramic?.082f:.24f,1.2f,5.8f,1.3f,ceramic?new Color(.85f,.86f,.8f):new Color(.52f,.45f,.38f));
   var render=spray.GetComponent<ParticleSystemRenderer>();
   render.renderMode=ParticleSystemRenderMode.Mesh;render.SetMeshes(rubble);
   var spin=spray.rotationOverLifetime;spin.enabled=true;spin.z=new ParticleSystem.MinMaxCurve(-11,13);
   if(direction.sqrMagnitude>.001f)spray.transform.rotation=Quaternion.LookRotation(direction);
   spray.Emit(ceramic?9:24);
   if(!ceramic&&Time.time>lastCrack){Cue("structure-collapse",at,.83f);lastCrack=Time.time+.23f;}
  }
 }
}