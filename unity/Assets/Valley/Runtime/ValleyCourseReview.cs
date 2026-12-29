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
  // A full chip pool still contains pieces from previous test sites.
  internal int CourseDebris(float since,Vector3 at){
   int active=0;
   if(shards!=null)foreach(var chip in shards)
    if(chip.start>=since&&chip.expire>Time.time&&chip.shape&&(chip.p-at).sqrMagnitude<16)active++;
   return active;
  }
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
  // Keep the original approach as the control. A solid building can
  // enclose that camera position. Only use an intervening patch of floor
  // on the SAME side and in front of the SAME masonry bay. Never probe
  // through a blocker or redirect a miss to a neighbouring segment.
  bool CourseStand(ValleyBay bay,Vector3 mid,RaycastHit first,CharacterController walker,out Vector3 feet)
  {
   feet=default;
   if(!bay.Stone||!walker||!walker.enabled||!first.collider||first.collider.TryGetComponent<ValleyBay>(out _))return false;
   var normal=bay.transform.right;
   float wall=bay.body.size.x*.5f;
   float room=Vector3.Dot(mid-first.point,normal);
   float offset=Mathf.Min(1.11f,room-walker.radius-.10f);
   // The initial ray gives the far side of a building. A column or
   // projecting base on its near side can occupy an otherwise clear
   // sight line. Sample the whole standing capsule toward the same wall.
   float nearest=wall+walker.radius+.40f;
   if(offset<nearest)return false;
   const QueryTriggerInteraction ignore=QueryTriggerInteraction.Ignore;
   int mask=player.interactionMask;
   var span=Vector3.up*Mathf.Max(0,walker.height*.5f-walker.radius);
   int intervals=Mathf.CeilToInt((offset-nearest)/.09f);
   for(int i=0;i<=intervals;i++){
    float distance=Mathf.Max(nearest,offset-i*.09f);
    var above=mid-normal*distance+Vector3.up*(bay.body.size.y*.5f+.2f);
    if(!Physics.Raycast(above,Vector3.down,out var ground,bay.body.size.y+.50f,mask,ignore)||
       ground.normal.y<.78f||ground.point.y>=mid.y||ground.collider.TryGetComponent<ValleyBay>(out _)){
     Debug.Log($"COURSES stand {bay.transform.parent.name} offset={distance:F3} floorRejected={ground.collider?.name}");
     continue;
    }
    var origin=ground.point+Vector3.up*.025f; // Warp's starting sole clearance
    var center=origin+walker.center;
    var touching=Physics.OverlapCapsule(center-span,center+span,walker.radius,mask,ignore);
    if(touching.Length>0){
     Debug.Log($"COURSES stand {bay.transform.parent.name} offset={distance:F3} radius={walker.radius:F3} overlaps={touching[0].name}");
     continue;
    }
    var eye=origin+(player.view.transform.position-player.transform.position);
    var delta=mid-eye;
    if(Physics.Raycast(eye,delta,out var hit,delta.magnitude,mask,ignore)&&hit.collider==bay.body){
     feet=ground.point;
     Debug.Log($"COURSES stand {bay.transform.parent.name} offset={distance:F3} feet={feet:F3} clear=True");
     return true;
    }
    Debug.Log($"COURSES stand {bay.transform.parent.name} offset={distance:F3} lineBlocked={hit.collider?.name}");
   }
   return false;
  }

  IEnumerator ApproachCourse(Vector3 feet,Vector3 mid)
  {
   var front=Quaternion.LookRotation(mid-(feet+Vector3.up*.96f));
   player.Warp(feet,front.eulerAngles.y,Mathf.DeltaAngle(0,front.eulerAngles.x));
   yield return null;yield return null;yield return null;
  }

  IEnumerator CourseReview(string folder)
  {
   player.rideTest=true;
   var map=player.Facilities;
   var walker=player.GetComponent<CharacterController>();
   if(!walker){Debug.LogError("COURSES missing player controller");Application.Quit(1);yield break;}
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
    string label="Bay-"+target.Item1+"-"+target.Item2;
    yield return ApproachCourse(at,mid);
    yield return snap;
    var origin=player.view.transform.position;
    var ray=new Ray(origin,mid-origin);
    var reach=Vector3.Distance(origin,mid);
    int mask=player.interactionMask;
    const QueryTriggerInteraction ignore=QueryTriggerInteraction.Ignore;
    bool before=Physics.Raycast(ray,out var h,reach+.05f,mask,ignore)&&h.collider.gameObject==section.gameObject;
    var original=ray;var first=h;
    bool relocated=false;
    if(!before&&CourseStand(section,mid,h,walker,out var approach)){
     SaveIndexFrame(folder,label+"-blocked",null);
     Debug.Log($"COURSES approach {label} primary=False origin={origin:F3} target={mid:F3} blocker={h.collider.name} point={h.point:F3} distance={h.distance:F3} alternateFeet={approach:F3}");
     yield return ApproachCourse(approach,mid);
     yield return snap;
     relocated=true;
     origin=player.view.transform.position;
     ray=new Ray(origin,mid-origin);
     reach=Vector3.Distance(origin,mid);
     before=Physics.Raycast(ray,out h,reach+.05f,mask,ignore)&&h.collider==section.body;
    }
    SaveIndexFrame(folder,label+"-0",null);
    if(!before)Debug.LogWarning($"COURSES {label} aiming at {mid} from {origin}, blocked by {h.collider?.name} at {h.point}");
    // Probe a player-width cross section at the same height on both
    // sides of the impact. The intact wall must block it before any hit.
    float extent=section.body.size.x*.5f+walker.radius+.24f;
    var across=new Ray(mid-t.right*extent,t.right);
    bool stopped=section.Stone&&Physics.SphereCast(across,walker.radius,out var stop,extent*2,mask,ignore)&&stop.collider==section.body;
    float burstAt=Time.time;
    int chimes=map.Chimes;
    bool live=false;
    if(before){
     map.SendProbe(h,ray.direction);
     live=!section.Free&&section.fatigue>0;
     Debug.Log($"COURSES live shot {label} fatigue={section.fatigue:F3} remains={!section.Free}");
     yield return new WaitForSeconds(.14f);
     burstAt=Time.time;
     if(section.Stone||section.Rail)map.BreachImpact(h.collider,h.point,ray.direction,5.4f,ram:section.Stone);
     else for(int i=0;i<7&&!section.Free;i++){
      map.SendProbe(h,ray.direction);
      yield return new WaitForSeconds(.086f);
     }
    }
    yield return new WaitForSeconds(.144f);
    yield return snap;SaveIndexFrame(folder,label+"-1",null);
    int shards=map.CourseDebris(burstAt,mid);
    yield return new WaitForSeconds(1.12f);
    yield return snap;SaveIndexFrame(folder,label+"-2",null);
    bool floor=Physics.Raycast(mid+Vector3.up*.11f,Vector3.down,out var land,3.5f,player.interactionMask,QueryTriggerInteraction.Ignore)&&land.normal.y>.3f;
    // A sign may leave its handrail. Across masonry, test all solids
    // through the far face, including an accidentally retained old proxy.
    float depth=section.kind=="sign"?h.distance+.012f:reach;
    if(section.Stone)depth+=(section.body.size.x*.5f+.02f)/Mathf.Max(.1f,Vector3.Dot(ray.direction,t.right));
    bool after=Physics.Raycast(ray,out var r,depth,mask,ignore)&&(section.Stone||r.collider.TryGetComponent<ValleyBay>(out _));
    bool residual=section.Stone&&Physics.SphereCast(across,walker.radius,out _,extent*2,mask,ignore);
    bool preserved=!relocated||Physics.Raycast(original,out var control,first.distance+.04f,mask,ignore)&&
      control.collider==first.collider&&Mathf.Abs(control.distance-first.distance)<.02f;
    bool pass=before&&live&&section.Free&&!after&&preserved&&floor&&shards>0&&(!section.sign||section.sign.Free);
    if(section.Stone){
     pass&=stopped&&!residual;
     Debug.Log($"COURSES width {label} radius={walker.radius:F3} stopped={stopped} residual={residual} blockerIntact={preserved}");
    }
    if(section.Stone&&pass){
     // Walk the real controller all the way through the opening without
     // another warp. A clear centre ray cannot certify shoulder clearance.
     var axis=t.right;
     var start=player.transform.position;
     float clearance=section.body.size.x*.5f+walker.radius;
     float entry=Vector3.Dot(start-mid,axis);
     var travel=Vector3.ProjectOnPlane(mid+axis*(clearance+.24f)-start,Vector3.up);
     // The uphill control rises 43 cm. A move request can lose some
     // horizontal distance on that grade. Measure actual travel along
     // the original line. Stop at a blockage without steering around it.
     var heading=travel.normalized;
     float length=travel.magnitude;
     int budget=Mathf.CeilToInt(length/.055f)+2;
     bool measured=entry< -clearance&&length>0&&budget<=64&&walker.enabled;
     int steps=0,stalls=0;
     while(measured&&walker.enabled&&steps<budget&&stalls<3){
      var prior=player.transform.position;
      float left=length-Vector3.Dot(prior-start,heading);
      if(left<.006f)break;
      walker.Move(heading*Mathf.Min(.085f,left)-Vector3.up*.035f);
      steps++;
      yield return null;
      stalls=Vector3.Dot(player.transform.position-prior,heading)<.002f?stalls+1:0;
     }
     var finish=player.transform.position;
     float exit=Vector3.Dot(finish-mid,axis);
     float side=Mathf.Abs(Vector3.Dot(finish-mid,t.forward));
     bool walked=measured&&walker.enabled&&exit>clearance&&side+walker.radius<section.body.size.z*.5f&&
       Mathf.Abs(finish.y-land.point.y)<walker.stepOffset+.12f;
     Debug.Log($"COURSES walk {label} from={start:F3} to={finish:F3} entry={entry:F3} exit={exit:F3} required={clearance:F3} lateral={side:F3} steps={steps} stalls={stalls} walked={walked}");
     pass&=walked;
    }
    Debug.Log($"COURSES {label} before={before} after={after} floor={floor} behind={r.collider?.name} support={land.collider?.name} debris={shards} audio={map.Chimes} localChimes={map.Chimes-chimes} relocated={relocated} blockerIntact={preserved} shot={live} pass={pass}");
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
