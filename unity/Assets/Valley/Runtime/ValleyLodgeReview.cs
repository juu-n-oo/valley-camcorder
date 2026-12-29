using System;
using System.Collections;
using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyMapInteractions
 {
  internal IEnumerator WindowsAndSeats(Action<string> frame){
   bool pass=suites.Length==24&&settings.Count==75;
   Debug.Log($"LODGE rooms={suites.Length} furnishings={settings.Count} pass={pass}");
   if(!pass){Application.Quit(1);yield break;}
   var cam=player.view;
   var snap=new WaitForEndOfFrame();
   player.rideTest=true;
   Physics.SyncTransforms();
   bool full=BattleRules.Has("--lodge-all");
   int inspected=0,climbed=0,matched=0,broken=0;
   var buildings=new System.Collections.Generic.HashSet<string>();
   bool launch=player.enabled;
   foreach(var suite in suites){
    var t=suite.transform;
    bool walk=buildings.Add(t.name.Split(' ')[0]);
    var face=-t.forward;
    Vector3 Position(float x,float h,float d)=>t.TransformPoint(x,h,-suite.depth+d);
    void Look(Vector3 eye,Vector3 at)=>cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye,Vector3.up));
    float window=(1.95f+suite.width-2.86f)*.5f;
    var seat=settings.Find(x=>x.kind=="settee"&&(x.transform.position-Position(window,0,.461f)).sqrMagnitude<.05f);
    var steps=settings.Find(x=>x.kind=="treads"&&(x.transform.position-Position(suite.width-1.92f,0,.496f)).sqrMagnitude<.05f);
    var tea=settings.Find(x=>x.kind=="tealeaf"&&(x.transform.position-Position(suite.width-3.56f,0,2.575f)).sqrMagnitude<.05f);
    if(!seat||!steps||!tea){Debug.LogError($"LODGE missing {suite.name} seat={seat!=null} steps={steps!=null} tea={tea!=null}");pass=false;continue;}
    if(walk){
     player.Warp(Position(window,0,3.8f),Quaternion.LookRotation(face).eulerAngles.y,0);
     yield return null;
     player.enabled=false;
     Look(Position(2.29f,1.18f,3.31f),Position(window,.362f,.85f));
     yield return snap;frame("Seat"+matched);
     Look(Position(suite.width-1.16f,.69f,1.536f),steps.transform.position+Vector3.up*.29f);
     yield return snap;frame("Step"+matched);
     Look(Position(suite.width-4.5f,.57f,2.24f),tea.transform.position+Vector3.up*.24f);
     yield return snap;frame("Table"+matched);
     player.enabled=launch;
     matched++;
    }
    foreach(var b in new[]{seat,steps}){
     var x=t.InverseTransformPoint(b.transform.position).x+(b==seat?-.155f:0);
     var start=Position(x,.44f,.526f);
     bool lands=Physics.Raycast(start+Vector3.up*.55f,Vector3.down,out var h,.84f,player.interactionMask,QueryTriggerInteraction.Ignore)&&h.collider==b.body;
     var eye=h.point+Vector3.up*(1.51f*ValleyNajin.ChildScale-.019f);
     bool blocked=Physics.Raycast(eye,face,out var cover,1.14f,player.interactionMask,QueryTriggerInteraction.Ignore)&&
       cover.collider.GetComponentInParent<ValleyFixture>()?.kind!="glass";
     bool ClearSpan(Vector3 centre,Vector3 direction){
      for(int j=-1;j<=1;j++)
       if(Physics.Raycast(centre+t.right*(j*.065f),direction,out var sideRay,1.14f,player.interactionMask,QueryTriggerInteraction.Ignore)&&
          sideRay.collider.GetComponentInParent<ValleyFixture>()?.kind!="glass")return false;
      return true;
     }
     bool wide=lands&&t.InverseTransformPoint(eye).y>1.015f&&!blocked&&ClearSpan(eye,face);
     if(!wide||walk)Debug.Log($"LODGE SUPPORT {suite.name} {b.kind} foot={h.collider?.name} eye={t.InverseTransformPoint(eye).y:F2} ray={cover.collider?.name} pass={wide}");
     pass&=wide;inspected++;
     if(!walk&&!full)continue;
     var initial=Position(x,.04f,1.51f);
     player.Warp(initial,Quaternion.LookRotation(face).eulerAngles.y,0);
     yield return null;
     player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
     var timeout=Time.time+1.46f;
     while(Time.time<timeout&&t.InverseTransformPoint(player.transform.position).z+suite.depth>.595f)yield return null;
     player.rideControls=default;
     yield return new WaitForSeconds(.31f);yield return snap;
     frame("LodgeFire"+matched+b.kind+(walk?"":"-"+suite.name.Replace(" ","-")));
     var foot=t.InverseTransformPoint(player.transform.position);
     var level=t.InverseTransformPoint(cam.transform.position);
     bool span=ClearSpan(cam.transform.position,cam.transform.forward);
     bool actual=Physics.Raycast(player.transform.position+Vector3.up*.13f,Vector3.down,out var support,.26f,
        player.interactionMask,QueryTriggerInteraction.Ignore)&&support.collider==b.body;
     bool reached=foot.y>.341f&&foot.y<.65f&&level.y>1.01f&&foot.z+suite.depth<.855f&&span&&actual;
     Debug.Log($"LODGE STEP suite={suite.name} kind={b.kind} feet={foot:F3} camera={level:F3} rayClear={span} support={support.collider?.name} pass={reached}");
     if(reached)climbed++;
     pass&=reached;
    }
    if(walk){
     player.Warp(Position(3.5f,0,4.2f),0);player.rideControls=default;
     yield return null;
     player.enabled=false;
     Look(Position(2.29f,1.18f,3.31f),Position(window,.362f,.85f));
     var contact=Position(window,.439f,0);
     var ray=new Ray(contact+face*.355f,-face);
     foreach(var h in Physics.RaycastAll(ray,.64f,player.interactionMask,QueryTriggerInteraction.Ignore)){
      if(h.collider is not BoxCollider box||!SceneryContact(box)||!box.enabled)continue;
      BreachImpact(box,h.point,-face,8);break;
     }
     BreachImpact(tea.body,tea.body.bounds.center,face,5);
     yield return new WaitForSeconds(.15f);yield return snap;frame("LodgeBreak"+matched);
     yield return new WaitForSeconds(.945f);yield return snap;frame("LodgeFloor"+matched);
     bool fell=seat.Free&&tea.Free&&!seat.gameObject.activeInHierarchy&&!tea.gameObject.activeInHierarchy;
     if(fell)broken++;
     pass&=fell;Debug.Log($"LODGE COLLAPSE suite={suite.name} splinters={DebrisCount} pass={fell}");
     player.enabled=launch;
    }
   }
   int required=full?48:6;
   pass&=inspected==48&&climbed==required&&broken==3;
   Debug.Log($"LODGE DONE posts={inspected} climbed={climbed}/{required} destroyed={broken}/3 pass={pass}");
   Application.Quit(pass?0:1);
  }
 }
}
