using System;
using System.Collections;
using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyMapInteractions
 {
  internal IEnumerator RecordSpill(string folder,Action<string> frame){
   manualFloodClock=true;
   player.enabled=false;
   var shot=new WaitForEndOfFrame();
   var view=player.view;view.fieldOfView=61;
   void Look(Vector3 pos,Vector3 goal)=>view.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(goal-pos));
   bool pass=suites.Length>=24&&tornPipe&&streamCurtain&&flowMaterial&&audio.HasCue("coupling");
   int count=0;
   var pairs=serviceBreaks.ToArray();
   Debug.Log($"DRAIN units={suites.Length} services={pairs.Length} voice={audio.HasCue("coupling")} ready={pass}");
   if(!pass){Application.Quit(1);yield break;}
   var tap=view.gameObject.AddComponent<ValleyMixTap>();tap.StartTap(32);
   foreach(var a in suites){
    if(!a||a.transform.position.y<1)continue;
    var room=a.transform;
    var basin=Array.Find(all,t=>t&&!t.Broken&&t.kind=="ceramic"&&t.Recipe!=null&&HasPoint(t.Recipe.leakAt)
      &&player.world.GetComponent<ValleyGuestMirror>().Locate(ValleyManifest.Point(t.Recipe.leakAt),out var target,out _,out _)&&target==room);
    if(!basin)continue;
    var leak=ValleyManifest.Point(basin.Recipe.leakAt);
    bool Hit(float x,float y,float z,Vector3 backward){
     var point=room.TransformPoint(x,y,z);
     var v=room.TransformDirection(backward);
     var ray=new Ray(point+v*.27f,-v);
     foreach(var hit in Physics.RaycastAll(ray,.61f,player.interactionMask,QueryTriggerInteraction.Ignore)){
      if(hit.collider is not BoxCollider b||!SceneryContact(b)||!b.enabled)continue;
      BreachImpact(b,hit.point,-v,9);
      if(!b.enabled)return true;
     }
     return false;
    }
    Vector3 Spot(float x,float y,float z)=>room.TransformPoint(x,y,-a.depth+z);
    player.Warp(Spot(3.3f,.034f,4.7f),0);
    Physics.SyncTransforms();
    float gap=(a.width-2.86f+1.95f)*.5f;
    Look(Spot(gap+.5f,.57f,-4.9f),Spot(gap,.41f,0));
    string label="Drain"+count;
    if(count==1){
     // Punch the exterior opening first, before the fixture leaks.
     pass&=Hit(gap,.52f,-a.depth,Vector3.back);
     yield return shot;frame(label+"-Early");
    }
    basin.Break(leak);
    var p=pools.Find(s=>s.room==room);
    if(p==null||!p.door){Debug.LogError("DRAIN missing door/supply "+room.name);pass=false;continue;}
    p.door.opened=false;p.door.AnimateFixture(1);
    float supplied=0;
    void Advance(int ticks){
     for(int i=0;i<ticks;i++){
      supplied+=.05f*.105f*p.feeds;
      WaterTick(.05f);
     }
    }
    Advance(282);
    float initial=p.Head;
    bool sealedRoom=p.Head>.22f&&p.spread<.0001f&&p.escaped==0;
    Look(Spot(3.76f,1.15f,2.46f),Spot(1.76f,.46f,1.86f));
    yield return shot;frame(label+"-Door");
    bool cut=Hit(.91f,.69f,-a.depth+2.33f,Vector3.forward);
    yield return new WaitForSeconds(.34f);Advance(65);
    Look(Spot(1.62f,1.07f,3.75f),Spot(.93f,.32f,1.94f));
    yield return shot;frame(label+"-Wall");
    bool inside=p.Hall>.024f&&a.breaches.Exists(b=>b.partition)&&!p.door.opened;
    if(count==0)pass&=Hit(gap,.52f,-a.depth,Vector3.back);
    Advance(178);
    yield return new WaitForSeconds(.71f);
    var b=a.breaches.Find(o=>!o.partition&&!o.bathroom);
    Look(Spot(gap+.74f,.33f,-2.7f),Spot(gap,.04f,-.25f));
    yield return shot;frame(label+"-Lip");
    Look(Spot(gap+2.83f,-.52f,-6.06f),Spot(gap,-1.6f,-.31f));
    yield return shot;frame(label+"-Fall");
    if(b!=null&&b.active){
     Look(b.land-room.forward*1.62f+Vector3.up*.48f,b.land);
     yield return shot;frame(label+"-Spray");
    }
    float imbalance=Mathf.Abs(p.wet+p.spread+p.escaped-supplied);
    bool outside=p.escaped>.041f&&b!=null&&b.active&&b.drop>.15f&&b.sound&&b.sound.isPlaying;
    bool ok=sealedRoom&&inside&&outside&&cut&&imbalance<.0015f;
    Debug.Log($"DRAIN {room.name} closed={sealedRoom} initial={initial:F3} interior={inside} opening={cut} exterior={outside} massError={imbalance:F5} escaped={p.escaped:F3} height={b?.drop:F2} holes={a.breaches.Count} pass={ok}");
    pass&=ok;
    if(++count==2)break;
   }
   int fittings=0;
   foreach(var link in pairs){
    if(!link.unit||link.unit.Broken||!link.wall||link.wall.Broken)continue;
    var unit=link.unit.transform;
    if(fittings==0){
     var socket=unit.TransformPoint(-.72f,1.18f,-.03f);
     player.Warp(socket-unit.right*4,0);
     Look(socket-unit.right*2.44f+unit.forward*1.13f,socket-unit.forward*.68f);
     yield return shot;frame("Meter-Intact");
    }
    int before=vents.Count;
    Collapse(link.wall,link.initial-unit.right*2,6,true,link.initial);
    if(before>=vents.Count){Debug.LogError("DRAIN no hose "+link.unit.name);pass=false;continue;}
    var vent=vents[^1];
    if(fittings==0){
     yield return new WaitForSeconds(.19f);yield return shot;frame("Meter-Free");
     yield return new WaitForSeconds(.63f);
     var u=vent.vapour.transform.position;
     Look(u-unit.right*.51f+unit.forward*.62f+Vector3.up*.22f,u);
     yield return shot;frame("Meter-Leak");
    }
    bool intact=vent.tank&&!vent.tank.Broken&&vent.voice&&vent.voice.isPlaying&&vent.vapour&&link.released;
    StopVent(vent.tank);
    bool stop=vents.Count==before&&!vent.joint.gameObject.activeSelf&&(!vent.voice||!vent.voice.isPlaying);
    if(fittings==0){yield return shot;frame("Meter-Stop");}
    Debug.Log($"DRAIN coupling={fittings} tank={intact} stop={stop} pass={intact&&stop}");
    pass&=intact&&stop;
    fittings++;
   }
   tap.Flush(System.IO.Path.Combine(folder,"Drainage.wav"));
   pass&=count==2&&fittings==6&&tap.HasSignal();
   Debug.Log($"DRAIN finished rooms={count} tanks={fittings} pass={pass}");
   Application.Quit(pass?0:1);
  }
 }
}
