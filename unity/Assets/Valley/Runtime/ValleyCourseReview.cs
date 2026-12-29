using System.Collections;
using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyMapInteractions
 {
  internal void SendProbe(RaycastHit contact,Vector3 toward){
   var shot=new GameObject("Fitting review round");
   shot.transform.position=contact.point-toward*.22f;
   var marble=shot.AddComponent<ValleyToyCar>();
   marble.enabled=false;
   marble.Begin(player,toward*33,.0002f,false,.006f);
   marble.SourceWeapon=9;
   marble.AdvanceShot(.010f);
   Destroy(shot);
  }
  internal int ReplacedBays=>bays.Count;
  internal int RetiredProxies=>retiredProxies;
  internal int RetiredTriangles=>retiredCount;
  internal int Chimes=>clatterCount;
  internal System.Collections.Generic.List<ValleyBay> BreachAreas=>bays;
  internal int DebrisCount {
   get{
    int active=0;
    if(shards!=null)foreach(var chip in shards)if(chip.expire>Time.time&&chip.shape)active++;
    return active;
   }
  }
 }
 public sealed partial class ValleyTape
 {
  IEnumerator CourseReview(string folder)
  {
   player.rideTest=true;
   var map=player.Facilities;
   bool good=map.ReplacedBays>124&&map.RetiredProxies>=40&&map.RetiredTriangles>150000;
   Debug.Log($"COURSES count={map.ReplacedBays} cut={map.RetiredTriangles} proxies={map.RetiredProxies} installed={good}");
   if(!good){Application.Quit(1);yield break;}
   var snap=new WaitForEndOfFrame();
   var tap=player.view.gameObject.AddComponent<ValleyMixTap>();
   tap.StartTap(34);
   int events=0;
   foreach(var target in new[]{("1355","course"),("1042","seat"),("1042","sign"),("1314","bar"),("74","backrest"),("1684","course"),("1690","course")}){
    var slots=map.BreachAreas.FindAll(x=>x.transform.parent.name=="Course "+target.Item1&&x.kind==target.Item2);
    if(target.Item2=="bar")slots.RemoveAll(x=>!x.sign);
    if(slots.Count==0){good=false;Debug.LogError("MISSING BAY "+target);continue;}
    var section=slots[slots.Count/2];
    var t=section.transform;
    var mid=section.body.bounds.center;
    var eye=mid-t.right*(section.Stone?2.54f:section.kind=="seat"?1.08f:1.75f)+t.forward*(section.Stone?.32f:.59f)+Vector3.up*(section.Stone?.62f:section.Rail||section.kind=="sign"?.09f:.42f);
    var at=eye;
    if(Physics.Raycast(eye+Vector3.up,Vector3.down,out var footing,4,player.interactionMask,QueryTriggerInteraction.Ignore))
     at=footing.point;
    else at-=Vector3.up;
    var front=Quaternion.LookRotation(mid-(at+Vector3.up*.96f));
    player.Warp(at,front.eulerAngles.y,Mathf.DeltaAngle(0,front.eulerAngles.x));
    yield return null;yield return null;yield return null;
    string label="Bay-"+target.Item1+"-"+target.Item2;
    yield return snap;SaveIndexFrame(folder,label+"-0",null);
    var origin=player.view.transform.position;
    var ray=new Ray(origin,mid-origin);
    var reach=Vector3.Distance(origin,mid);
    bool before=Physics.Raycast(ray,out var h,reach+.05f,player.interactionMask,QueryTriggerInteraction.Ignore)&&h.collider.gameObject==section.gameObject;
    if(!before)Debug.LogWarning($"COURSES {label} aiming at {mid} from {origin}, blocked by {h.collider?.name} at {h.point}");
    if(before){
     map.SendProbe(h,ray.direction);
     good&=!section.Free&&section.fatigue>0;
     Debug.Log($"COURSES live shot {label} fatigue={section.fatigue:F3} remains={!section.Free}");
     yield return new WaitForSeconds(.14f);
     if(section.Stone||section.Rail)map.BreachImpact(h.collider,h.point,ray.direction,5.4f,ram:section.Stone);
     else for(int i=0;i<7&&!section.Free;i++){
      map.SendProbe(h,ray.direction);
      yield return new WaitForSeconds(.086f);
     }
    }
    yield return new WaitForSeconds(.144f);
    yield return snap;SaveIndexFrame(folder,label+"-1",null);
    int shards=map.DebrisCount;
    yield return new WaitForSeconds(1.12f);
    yield return snap;SaveIndexFrame(folder,label+"-2",null);
    bool floor=Physics.Raycast(mid+Vector3.up*.11f,Vector3.down,out var land,3.5f,player.interactionMask,QueryTriggerInteraction.Ignore)&&land.normal.y>.3f;
    // The board is fastened in front of the handrail. Removing it leaves the rail.
    bool after=Physics.Raycast(ray,out var r,section.kind=="sign"?h.distance+.012f:reach,player.interactionMask,QueryTriggerInteraction.Ignore)&&r.collider.TryGetComponent<ValleyBay>(out _);
    bool pass=before&&section.Free&&!after&&floor&&shards>0&&(!section.sign||section.sign.Free);
    Debug.Log($"COURSES {label} before={before} after={after} floor={floor} behind={r.collider?.name} support={land.collider?.name} debris={shards} audio={map.Chimes} pass={pass}");
    events++;good&=pass;
   }
   tap.Flush(System.IO.Path.Combine(folder,"Clay.wav"));
   bool signal=tap.HasSignal();
   good&=map.Chimes>0&&signal;
   Debug.Log($"COURSES total={events} chimes={map.Chimes} signal={signal} pass={good}");
   Application.Quit(good?0:1);
  }
 }
}
