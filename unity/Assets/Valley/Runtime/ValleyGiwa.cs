using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
 internal sealed partial class ValleyMapInteractions
 {
  // Triangle runs in the original export. A hit releases a plate or a
  // complete curved eave tile, never part of a beam or its neighbours.
  struct TileRun
  {
   internal int start,n;
   internal bool lost,roll;
   internal Bounds bounds;
  }
  sealed class Roof
  {
   internal int id;
   internal MeshFilter finish;
   internal MeshRenderer lath;
   internal MeshCollider deck;
   internal Mesh damaged;
   internal int[] intact,written;
   internal TileRun[] runs;
   internal int gaps;
   internal void RemoveBroken()
   {
    int from=0,to=0;
    foreach(ref var tile in runs.AsSpan()){
     if(!tile.lost)continue;
     int n=tile.start-from;
     if(n>0)System.Array.Copy(intact,from,written,to,n);
     to+=n;
     from=tile.start+tile.n;
    }
    int last=intact.Length-from;
    if(last>0)System.Array.Copy(intact,from,written,to,last);
    // Retain the original bounds for acoustics, culling and the underlay.
    damaged.SetTriangles(written,0,to+last,0,false);
    lath.enabled=true;
   }
  }
  readonly Dictionary<Collider,Roof> roofSkin=new();
  int roofLoss;

  void FitEaves(Dictionary<string,MeshFilter> filters)
  {
   var bytes=Resources.Load<TextAsset>("FieldCourse/Jacketing");
   if(!bytes)return;
   var shapes=new Dictionary<int,Mesh>();
   foreach(var mesh in Resources.LoadAll<Mesh>("FieldCourse/Underlay"))shapes[int.Parse(mesh.name.Split('-')[1])]=mesh;
   using var input=new BinaryReader(new MemoryStream(bytes.bytes));
   static Vector3 Read(BinaryReader r)=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
   int runs=0;
   while(input.BaseStream.Position<input.BaseStream.Length){
    int key=input.ReadInt32(),indices=input.ReadInt32()*3,code=input.ReadInt32(),n=input.ReadInt32();
    var chunks=new TileRun[n];
    for(int i=0;i<n;i++){
     ref var t=ref chunks[i];
     t.start=input.ReadInt32()*3;t.n=input.ReadInt32()*3;t.roll=input.ReadInt32()==1;
     t.bounds=new Bounds(Read(input),Read(input)*2);
    }
    if(!filters.TryGetValue($"ValleyMesh-{key}-20",out var f)||!f.sharedMesh.isReadable||
       f.sharedMesh.GetIndexCount(0)!=indices||!f.GetComponent<MeshRenderer>().enabled||
       !shapes.TryGetValue(code,out var exposed)||!shapes.TryGetValue(code+1,out var bed)){
     Debug.LogWarning($"Giwa dependency {key} changed");continue;
    }
    var under=new GameObject("Loess bed "+key);
    under.transform.SetParent(f.transform,false);
    under.AddComponent<MeshFilter>().sharedMesh=exposed;
    var render=under.AddComponent<MeshRenderer>();
    render.sharedMaterial=courseFinish;
    render.enabled=false;
    var solid=under.AddComponent<MeshCollider>();
    solid.sharedMesh=bed;
    under.AddComponent<ValleySurface>().bank="outdoorStone";
    roofSkin[solid]=new Roof{id=key,finish=f,lath=render,deck=solid,runs=chunks};
    runs+=n;
   }
   Debug.Log($"GIWA skin={roofSkin.Count} courses={runs}");
  }

  bool StrikeGiwa(Collider solid,Vector3 at,Vector3 dir,float strength,bool ram)
  {
   if(!roofSkin.TryGetValue(solid,out var roof))return false;
   float radius=ram?1.2f:Mathf.Clamp(.19f+strength*.205f,.23f,1.45f);
   var hit=solid.transform.InverseTransformPoint(at);
   int broke=0,rolls=0;
   foreach(ref var tile in roof.runs.AsSpan()){
    if(tile.lost)continue;
    float d2=tile.bounds.SqrDistance(hit);
    if(d2>radius*radius || !tile.roll&&(tile.bounds.center-hit).sqrMagnitude>(radius+.285f)*(radius+.285f))continue;
    tile.lost=true;
    if(tile.roll)rolls++;
    broke++;
   }
   if(broke<=0)return true;
   if(!roof.damaged){
    var old=roof.finish.sharedMesh;
    roof.intact=old.triangles;
    roof.written=new int[roof.intact.Length];
    roof.damaged=Instantiate(old);
    damagedTiles.Add(roof.damaged);
    roof.damaged.MarkDynamic();
    roof.finish.sharedMesh=roof.damaged;
   }
   roofLoss+=broke;roof.gaps+=broke;
   roof.RemoveBroken();
   Cue("ceramic",at,rolls>0?.84f:.66f);
   if(NearbyDebris(at)){
    var normal=Vector3.up;
    if(roof.deck.Raycast(new Ray(at+Vector3.up*.46f,Vector3.down),out var surface,.92f))normal=surface.normal;
    var slope=Vector3.ProjectOnPlane(Vector3.down,normal).normalized;
    Eject("clay",at+normal*.122f,slope*1.44f+dir*.45f,.94f,.42f,Mathf.Clamp(7+broke*2,8,28),Vector3.Cross(normal,slope));
    Eject("plaster",at+normal*.115f,dir,.55f,.31f,5);
    var plume=AtmosphereParticles(at+normal*.08f,"Mortar",ParticleLook.Mist,false,.27f,.88f,.05f,.22f,.37f,1.11f,.16f,new Color(.55f,.46f,.36f,.41f));
    plume.Emit(Mathf.Min(5+broke,12));
   }
   return true;
  }

  internal IEnumerator CheckEaves(string folder,System.Action<string> snap){
   var seen=0;
   bool good=roofSkin.Count==8;
   var tap=player.view.gameObject.AddComponent<ValleyMixTap>();tap.StartTap(32);
   var end=new WaitForEndOfFrame();
   player.rideTest=true;
   foreach(var roof in roofSkin.Values){
    var foot=roof.runs[0].bounds.center;
    float widest=-1;
    var center=roof.deck.bounds.center;
    foreach(var section in roof.runs){
     if(!section.roll)continue;
     var p=section.bounds.center;
     float d=Vector3.Dot(p-center,new Vector3(.11f,0,1));
     if(d>widest){widest=d;foot=p;}
    }
    if(widest<0){Debug.LogWarning($"GIWA {roof.id} missing rim");good=false;continue;}
    var toCenter=Vector3.ProjectOnPlane(center-foot,Vector3.up).normalized;
    var q=Vector3.Lerp(foot,center,.149f);
    if(!roof.deck.Raycast(new Ray(q+Vector3.up*3,Vector3.down),out var h,6)){
     Debug.LogWarning($"GIWA {roof.id} missed support");good=false;continue;
    }
    bool record=roof.id is 5157 or 5185 or 5205;
    string label="Giwa-"+roof.id;
    if(record){
     var eye=foot-toCenter*2.37f+Vector3.up*.77f;
     var from=eye+toCenter*3.9f+Vector3.up*.77f;
     if(!roof.deck.Raycast(new Ray(from,Vector3.down),out var step,4))step=h;
     var look=Quaternion.LookRotation(foot-step.point-Vector3.up*.97f);
     player.Warp(step.point,look.eulerAngles.y,Mathf.DeltaAngle(0,look.eulerAngles.x));
     yield return null;yield return null;yield return end;snap(label+"-0");
    }
    int starting=(int)roof.finish.sharedMesh.GetIndexCount(0);
    SendProbe(h,-h.normal);
    int first=roof.gaps;
    if(record){
     yield return new WaitForSeconds(.12f);
     yield return end;snap(label+"-1");
    }
    BreachImpact(roof.deck,h.point,-h.normal,4.15f);
    int after=(int)roof.finish.sharedMesh.GetIndexCount(0);
    bool intact=roof.deck.Raycast(new Ray(q+Vector3.up*3,Vector3.down),out var rem,6);
    bool tested=first>0&&roof.gaps>first&&after<starting&&after>starting*.62f&&intact&&roof.lath.enabled;
    good&=tested;
    seen++;
    if(record){yield return new WaitForSeconds(.25f);yield return end;snap(label+"-2");yield return new WaitForSeconds(.86f);yield return end;snap(label+"-3");}
    Debug.Log($"GIWA {roof.id} origin={h.point:F2} chips={first}/{roof.gaps} remaining={after}/{starting} contact={intact} pass={tested}");
   }
   tap.Flush(Path.Combine(folder,"Giwa.wav"));
   Debug.Log($"GIWA all={seen} coursesLost={roofLoss} sounds={clatterCount} pass={good}");
   Application.Quit(good&&seen==8?0:1);
  }
 }
}
