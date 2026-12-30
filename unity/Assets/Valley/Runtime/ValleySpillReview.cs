using System;
using System.Collections;
using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class ValleyMapInteractions
 {
  // Some links are released and stopped in the same review frame. Sample
  // the entire real swing against their own live colliders without moving them.
  static float VentClearance(Vent vent){
   if(!vent.tank||!vent.joint||!vent.vapour)return -1;
   var body=vent.tank.GetComponentInChildren<BoxCollider>();
   if(!body||!body.enabled)return -1;
   var joint=vent.joint;
   var mouth=vent.vapour.transform;
   float gap=float.MaxValue;
   for(int i=0;i<=66;i++){
    var turn=VentTurn(vent,i*.025f);
    for(int n=0;n<2;n++){
     var p=mouth.localPosition+mouth.localRotation*Vector3.forward*(n*.15f);
     var at=joint.parent.TransformPoint(joint.localPosition+turn*Vector3.Scale(joint.localScale,p));
     gap=Mathf.Min(gap,Vector3.Distance(at,body.ClosestPoint(at)));
    }
   }
   return gap;
  }
  bool BathContacts(){
   Physics.SyncTransforms();
   int matched=0,seen=0;
   foreach(var suite in suites){
    var room=suite.transform;
    bool Across(float x,float y,bool glass){
     var ray=new Ray(room.TransformPoint(x,y,-suite.depth-.177f),room.forward);
     bool hit=false;
     foreach(var result in Physics.RaycastAll(ray,.354f,Physics.AllLayers,QueryTriggerInteraction.Ignore)){
      if(result.collider is not BoxCollider b)continue;
      var pivot=room.InverseTransformPoint(b.transform.TransformPoint(b.center));
      if(Mathf.Abs(pivot.z+suite.depth)>.003f)continue;
      var pane=b.GetComponentInParent<ValleyFixture>();
      if(glass){
       if(!pane||pane.kind!="glass"||Mathf.Abs(room.InverseTransformPoint(pane.transform.position).x-x)>.003f||
          Mathf.Abs(pivot.x-x)>.003f||Mathf.Abs(b.size.x-.29f)>.002f)return false;
       var skin=pane.GetComponentInChildren<MeshFilter>();
       if(!skin||!skin.sharedMesh||!skin.TryGetComponent<Renderer>(out var visible)||!visible.enabled||
          visible.forceRenderingOff||Array.IndexOf(indexed,pane)<0)return false;
       var local=room.InverseTransformPoint(skin.transform.TransformPoint(skin.sharedMesh.bounds.center));
       if((local-pivot).sqrMagnitude>.000009f||
          Mathf.Abs(Mathf.Abs(skin.transform.lossyScale.x)*skin.sharedMesh.bounds.size.x-b.size.x)>.002f)return false;
       seen++;
      }else if(pane&&pane.kind=="glass")return false;
      hit=true;
     }
     return hit;
    }
    bool fit=Across(.365f,1.812f,true)&&Across(.705f,1.812f,true)&&
             Across(.535f,1.812f,false)&&Across(.195f,1.812f,false)&&Across(.875f,1.812f,false)&&
             Across(.535f,1.322f,false)&&Across(.535f,2.31f,false)&&Across(.097f,1.812f,false)&&
             Across(1.1425f,1.812f,false)&&Across(1.5375f,1.812f,false);
    if(fit)matched++;
    else Debug.LogError($"DRAIN-BATH alignment failed {suite.name}");
   }
   bool valid=matched==suites.Length&&seen==2*suites.Length;
   Debug.Log($"DRAIN-BATH rooms={matched}/{suites.Length} glass={seen} opaque={matched*8} pass={valid}");
   return valid;
  }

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
   // Continue independent drainage checks even if a pane is misaligned.
   if(BattleRules.Has("--spill-rim"))pass&=BathContacts();
   if(BattleRules.Has("--spill-pane")){
    int visits=0;
    foreach(var room in suites){
     if(!room||!room.name.EndsWith(" suite 301",StringComparison.Ordinal))continue;
     visits++;
     var origin=room.transform;
     Vector3 At(float x,float y,float z)=>origin.TransformPoint(x,y,-room.depth+z);
     player.Warp(At(3.3f,.034f,4.7f),0);Physics.SyncTransforms();
     Look(At(.535f,1.812f,-1.12f),At(.535f,1.812f,0));
     string label="Pane-"+room.name.Split(' ')[0];
     using var proof=BattleRules.Has("--pane-proof")?
       new ValleyTape.PaneProof(this,player,origin,new Vector3(.535f,1.812f,-room.depth),folder,label):null;
     if(proof!=null)for(int warm=0;warm<4;warm++)yield return shot;
     yield return shot;frame(label+"-0-whole");
     bool Through(float x,float y,out RaycastHit pick)=>
        Physics.Raycast(At(x,y,-.273f),origin.forward,out pick,.54f,player.interactionMask,QueryTriggerInteraction.Ignore);
     var glass=Through(.365f,1.812f,out var hit)?hit.collider.GetComponentInParent<ValleyFixture>():null;
     var other=Through(.705f,1.812f,out var adjacent)?adjacent.collider.GetComponentInParent<ValleyFixture>():null;
     var before=glass&&other&&glass!=other&&glass.kind=="glass"&&other.kind=="glass";
     if(proof!=null&&before)pass&=proof.Glass(true,glass,other);
     int emitted=paneBursts;
     if(before)BreachImpact(hit.collider,hit.point,origin.forward,1.1f);
     yield return shot;frame(label+"-1-shatter");
     if(proof!=null&&before){
      pass&=proof.Spray(true);
      for(int i=0;i<4;i++)yield return shot;
      pass&=proof.Spray(false);
      for(int i=0;i<64;i++)yield return shot;
      pass&=proof.Glass(false,glass,other);
     }
     Physics.SyncTransforms();
     int through=0,beside=0,frameHits=0;
     foreach(float y in new[]{1.571f,1.812f,2.055f}){
      foreach(float dx in new[]{-.097f,0,.097f}){
       if(!Through(.365f+dx,y,out _))through++;
       if(Through(.705f+dx,y,out var b)&&other&&b.collider.GetComponentInParent<ValleyFixture>()==other)beside++;
      }
      if(Through(.535f,y,out var bar)&&bar.collider is BoxCollider trim&&SuiteWindowPost(trim))frameHits++;
     }
     bool pane=before&&glass.Broken&&!glass.gameObject.activeInHierarchy&&!other.Broken&&
         through==9&&beside==9&&frameHits==3&&room.breaches.Count==0&&
         paneBursts==emitted+1&&lastPaneVariants==6&&lastPanePieces>0;
     pass&=pane;
     Debug.Log($"DRAIN-PANE {room.name} intact={before} clear={through}/9 kept={beside}/9 posts={frameHits}/3 bursts={paneBursts-emitted} variants={lastPaneVariants} pieces={lastPanePieces} pass={pane}");
    }
    pass&=visits==3;
   }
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
    if(BattleRules.Has("--spill-rim")){
     // The centre mullion sits atop a separate 946 mm apron. Its
     // inner fastener and both jambs share one pre-batched mesh.
     int Furniture(){
      int standing=0;
      foreach(var item in settings)if(item&&!item.Free)standing++;
      return standing;
     }
     (int latch,int left,int right,int runners) Fittings(){
      int latch=0,left=0,right=0,runners=0;
      var surface=a.sashes?a.sashes.sharedMesh:null;
      if(!surface||!surface.isReadable)return (0,0,0,0);
      var points=surface.vertices;var index=surface.triangles;
      var into=room.worldToLocalMatrix*a.sashes.transform.localToWorldMatrix;
      for(int k=0;k<index.Length;k+=3){
       var v=into.MultiplyPoint3x4((points[index[k]]+points[index[k+1]]+points[index[k+2]])/3);
       float dx=v.x-gap;
       if(Mathf.Abs(v.z+a.depth)>.24f)continue;
       if(Mathf.Abs(v.y-.95f)<.066f||Mathf.Abs(v.y-2.05f)<.049f){
        float x0=into.MultiplyPoint3x4(points[index[k]]).x-gap;
        float x1=into.MultiplyPoint3x4(points[index[k+1]]).x-gap;
        float x2=into.MultiplyPoint3x4(points[index[k+2]]).x-gap;
        if(Mathf.Min(x0,Mathf.Min(x1,x2))<-.22f&&Mathf.Max(x0,Mathf.Max(x1,x2))>.22f)runners++;
       }
       if(v.y<1.02f||v.y>2f)continue;
       if(Mathf.Abs(dx)<.09f)latch++;
       if(Mathf.Abs(dx+.725f)<.103f)left++;
       if(Mathf.Abs(dx-.725f)<.103f)right++;
      }
      return (latch,left,right,runners);
     }
     bool Solid(float x,float y){
      var ray=new Ray(Spot(x,y,-.24f),room.forward);
      foreach(var hit in Physics.RaycastAll(ray,.49f,player.interactionMask,QueryTriggerInteraction.Ignore))
       if(hit.collider is BoxCollider solid&&solid.enabled&&SceneryContact(solid))return true;
      return false;
     }
     Look(Spot(gap+.42f,1.49f,1.7f),Spot(gap,1.415f,.04f));
     yield return shot;frame(label+"-RimBefore");
     var original=Fittings();int baseline=a.breaches.Count;
     int beforeFurniture=Furniture();
     bool intact=Solid(gap,1.21f)&&Solid(gap,.48f);
     bool removed=Hit(gap,1.21f,-a.depth,Vector3.back);
     int ticks=0;
     while(FrontCutsQueued&&ticks<420){ticks++;yield return null;}
     Physics.SyncTransforms();
     var final=Fittings();
     bool sides=Solid(gap-.725f,1.21f)&&Solid(gap+.725f,1.21f);
     bool apron=Solid(gap,.48f);
     bool clear=!Solid(gap,1.21f);
     bool isolated=baseline==a.breaches.Count;
     int afterFurniture=Furniture();
     bool valid=removed&&intact&&clear&&sides&&apron&&isolated&&!FrontCutsQueued&&
                beforeFurniture==afterFurniture&&original.runners>0&&original.runners==final.runners&&
                original.latch>0&&final.latch==0&&original.left>0&&original.right>0&&
                original.left==final.left&&original.right==final.right;
     Debug.Log($"DRAIN-RIM {room.name} intact={intact} clear={clear} sill={apron} sides={sides} isolated={isolated} latch={original.latch}->{final.latch} jambs={original.left}/{original.right}->{final.left}/{final.right} runners={original.runners}->{final.runners} furniture={beforeFurniture}->{afterFurniture} ticks={ticks} pass={valid}");
     pass&=valid;
     yield return shot;frame(label+"-RimAfter");
     Look(Spot(gap+.5f,.57f,-4.9f),Spot(gap,.41f,0));
    }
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
    float clearance=VentClearance(vent);
    if(fittings==0){
     yield return new WaitForSeconds(.19f);yield return shot;frame("Meter-Free");
     yield return new WaitForSeconds(.63f);
     var u=vent.vapour.transform.position;
     // The old eye lay on the far side of the cylinder. Look along
     // the broken edge from the same side as the vapour, then orbit
     // out far enough to show the coupler and its support together.
     var openSide=Vector3.ProjectOnPlane(u-vent.joint.position,Vector3.up).normalized;
     var clear=u+openSide*.70f+Vector3.up*.29f;
     var target=Vector3.Lerp(u,vent.joint.position,.15f);
     Look(clear,target);
     yield return shot;frame("Meter-Leak");
     bool VisibleMouth(string label){
      // Read both transforms after rendering, not before the vent animation.
      u=vent.vapour.transform.position;
      var eye=view.transform.position;
      var tip=view.WorldToViewportPoint(u);
      bool seen=tip.z>view.nearClipPlane&&tip.x>.1f&&tip.x<.9f&&tip.y>.1f&&tip.y<.9f;
      var ray=u-eye;
      if(Physics.Raycast(eye,ray,out var blocked,ray.magnitude-.035f,
          Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))seen=false;
      int particles=vent.vapour.particleCount;
      Debug.Log($"DRAIN {label}={tip:F2} visible={seen} obstruction={(blocked.collider?blocked.collider.name:"none")} particles={particles}");
      return seen&&particles>0;
     }
     pass&=VisibleMouth("tip");
     Look(u-unit.forward*1.56f-unit.right*.20f+Vector3.up*.65f,Vector3.Lerp(u,vent.joint.position,.34f));
     yield return shot;frame("Meter-Link");
     pass&=VisibleMouth("linkTip");
    }
    bool intact=vent.tank&&!vent.tank.Broken&&vent.voice&&vent.voice.isPlaying&&vent.vapour&&link.released;
    bool last=fittings==pairs.Length-1;
    if(last){
     // Run the actual fixture state transition for the last service.
     var owner=vent.tank;
     for(int h=0;h<4&&owner&&tanks.ContainsKey(owner);h++)
      owner.ToyImpact(1,owner.transform.position,unit.forward);
     bool released=!owner||!tanks.ContainsKey(owner);
     Debug.Log($"DRAIN final service released={released}");
     pass&=released;
    }else StopVent(vent.tank);
    bool stop=vents.Count==before&&(!vent.joint||!vent.joint.gameObject.activeSelf)&&(!vent.voice||!vent.voice.isPlaying)
     &&(!vent.vapour||!vent.vapour.gameObject.activeInHierarchy);
    if(fittings==0){yield return shot;frame("Meter-Stop");}
    bool couplingOK=intact&&stop&&clearance>.022f;
    Debug.Log($"DRAIN coupling={fittings} tank={intact} stop={stop} pass={couplingOK} minGapMm={clearance*1000:F2}");
    pass&=couplingOK;
    fittings++;
   }
   tap.Flush(System.IO.Path.Combine(folder,"Drainage.wav"));
   pass&=count==2&&fittings==6&&tap.HasSignal();
   Debug.Log($"DRAIN finished rooms={count} tanks={fittings} pass={pass}");
   Application.Quit(pass?0:1);
  }
 }
}
