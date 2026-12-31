using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;
namespace ValleyCamcorder
{
 // Opt-in integration checks against the real equipment, imported meshes and physics.
 public sealed class ValleyMarbleReview:MonoBehaviour
 {
  string folder;ValleyPlayer player;
  // The final exchange runs player.Step directly while Player.Update is
  // disabled. Restore the previous render transform both before manual
  // fixed ticks and on render-only frames, just like the game does before
  // posing. RestoreDisplay is a no-op once the display pose is released.
  ValleyNajin exchangeBody;
  void FixedUpdate(){if(exchangeBody)exchangeBody.RestoreDisplay();}
  void Update(){if(exchangeBody)exchangeBody.RestoreDisplay();}
  readonly List<string> passed=new();
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){
   var a=Environment.GetCommandLineArgs();var i=Array.IndexOf(a,"--valley-marble-review");if(i<0||i+1>=a.Length)return;
   var r=new GameObject("Glass marble SMG verification").AddComponent<ValleyMarbleReview>();r.folder=a[i+1];r.StartCoroutine(r.Check());
  }
  bool Require(bool ok,string message){
   if(ok){passed.Add(message);Debug.Log("MARBLE PASS "+message);return true;}
   File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));
   Debug.LogError("MARBLE FAIL "+message);Exit(1);return false;
  }
  IEnumerator Frames(int n,ValleyPlayer.Controls c){for(int i=0;i<n;i++){player.Step(.02f,c);yield return new WaitForFixedUpdate();}}
  int LoadedShells()=>player.Equipment.Magazine.GetComponentsInChildren<Transform>().Count(t=>t.name=="Marble glass shell");
  // Save posed surfaces in wrist space for offline triangle checks in Blender.
  void WritePose(string tag,bool left,SkinnedMeshRenderer skin,Vector3 wrist){
   var arm=skin.transform.parent.parent;
   var sleeve=arm.Find(left?"Najin sleeve_left":"Najin sleeve_right")?.GetComponentInChildren<SkinnedMeshRenderer>();
   var hand=(left?player.hands.CurrentLeft:player.hands.CurrentRight).frame.GetComponentInChildren<SkinnedMeshRenderer>();
   if(!sleeve||!hand)throw new InvalidOperationException("Missing Najin pose surface "+tag);
   using var output=new BinaryWriter(File.Create(Path.Combine(folder,tag.Replace(' ','-')+(left?"-L":"-R")+".pose")));
   void Surface(SkinnedMeshRenderer piece){
    // Evaluate in world space, including the negative scale of the left hand
    // exactly once. BakeMesh can lose the sign when separating scale.
    var mesh=piece.sharedMesh;
    var vertices=mesh.vertices;
    var triangles=mesh.triangles;
    var weights=mesh.boneWeights;
    var transforms=piece.bones;
    var matrices=mesh.bindposes;
    for(int k=0;k<matrices.Length;k++)matrices[k]=transforms[k].localToWorldMatrix*matrices[k];
    output.Write(vertices.Length);output.Write(triangles.Length);
    for(int k=0;k<vertices.Length;k++){
     var w=weights[k];var local=vertices[k];
     var v=matrices[w.boneIndex0].MultiplyPoint3x4(local)*w.weight0+
        matrices[w.boneIndex1].MultiplyPoint3x4(local)*w.weight1+
        matrices[w.boneIndex2].MultiplyPoint3x4(local)*w.weight2+
        matrices[w.boneIndex3].MultiplyPoint3x4(local)*w.weight3-wrist;
     output.Write(v.x);output.Write(v.y);output.Write(v.z);
    }
    foreach(int index in triangles)output.Write(index);
   }
   Surface(skin);Surface(sleeve);Surface(hand);
  }
  // Save topology once per mesh. Only bone transforms change on successive ticks.
  readonly Dictionary<Mesh,int> recorded=new();
  void RecordSurface(BinaryWriter stream,SkinnedMeshRenderer skin,Vector3 origin){
   var mesh=skin.sharedMesh;
   bool first=!recorded.TryGetValue(mesh,out int id);
   if(first)recorded.Add(mesh,id=recorded.Count);
   stream.Write(id);
   if(first){
    var vertices=mesh.vertices;
    var weights=mesh.boneWeights;
    var triangles=mesh.triangles;
    stream.Write(vertices.Length);stream.Write(triangles.Length);
    foreach(var v in vertices){stream.Write(v.x);stream.Write(v.y);stream.Write(v.z);}
    foreach(var w in weights){
     stream.Write(w.boneIndex0);stream.Write(w.boneIndex1);stream.Write(w.boneIndex2);stream.Write(w.boneIndex3);
     stream.Write(w.weight0);stream.Write(w.weight1);stream.Write(w.weight2);stream.Write(w.weight3);
    }
    foreach(int i in triangles)stream.Write(i);
   }
   var bones=skin.bones;
   var bind=mesh.bindposes;
   stream.Write(bind.Length);
   for(int i=0;i<bind.Length;i++){
    var m=bones[i].localToWorldMatrix*bind[i];
    m.m03-=origin.x;m.m13-=origin.y;m.m23-=origin.z;
    for(int j=0;j<3;j++)for(int k=0;k<4;k++)stream.Write(m[j,k]);
   }
  }
  bool CheckArms(string tag){
   int arms=0,inside=0,distal=0,ends=0,bands=0;
   float width=0,worldWidth=0,extension=0,worldEnd=0;
   var baked=new Mesh();
   try{
    foreach(var skin in FindObjectsByType<SkinnedMeshRenderer>()){
     var parent=skin.transform.parent;
     if(!parent||!skin.enabled||!(parent.name=="Najin arm_left"||parent.name=="Najin arm_right"))continue;
     bool left=parent.name=="Najin arm_left";
     var bones=skin.bones;int upper=left?3:5;
     var start=bones[upper].position;
     var axis=(bones[upper+1].position-start).normalized;
     var elbow=bones[upper+1];
     Vector3 Rest(int k)=>ValleyNajinAssets.Point(ValleyNajinAssets.Data.rig[k].at);
     var armBind=Rest(upper+1)-Rest(upper);
     var fore=2*(Rest(left?23:24)-Rest(upper+1));
     // Locate the same upper-arm skin in both rigs. Selecting every
     // point in a world-space slab also picked up the folded forearm
     // and even the end of the wrist in the third-person inspection.
     float armScale=bones[upper].TransformVector(armBind).magnitude/armBind.magnitude;
     float foreScale=elbow.TransformVector(fore).magnitude/fore.magnitude;
     if(!(armScale>0&&foreScale>0&&float.IsFinite(armScale)&&float.IsFinite(foreScale)))
      return Require(false,"Invalid arm scale "+tag);
     var armBase=Rest(upper);
     var shaft=armBind.normalized;
     // The full avatar is scaled beneath its parent. Omitting that
     // scale moved the sampled end 71.49 mm past the actual wrist.
     var wrist=elbow.TransformPoint(fore);
     var direction=(wrist-elbow.position).normalized;
     skin.BakeMesh(baked,true);
     arms++;
     var bind=skin.sharedMesh.vertices;
     var vertices=baked.vertices;
     float tip=float.NegativeInfinity;
     int firstDistal=distal,section=0,folded=0;
     float radius=0,projection=0;
     for(int n=0;n<vertices.Length;n++){
      var v=skin.transform.TransformPoint(vertices[n]);
      var at=Vector3.Dot(bind[n]-armBase,shaft);
      bool upperBand=at>.064f&&at<.094f;
      var along=Vector3.Dot(v-start,axis);
      float radial=Vector3.ProjectOnPlane(v-start,axis).magnitude;
      if(along>.064f&&along<.094f){
       projection=Mathf.Max(projection,radial);
       if(!upperBand)++folded;
      }
      // Measure the deformed vertex, even if it has moved beyond
      // the original section. Check world and unscaled size below.
      if(upperBand){
       ++inside;++section;
       radius=Mathf.Max(radius,radial);
      }
      if(Vector3.Dot(bind[n]-Rest(upper+1),fore.normalized)>fore.magnitude-.014f){
       distal++;
       tip=Mathf.Max(tip,Vector3.Dot(v-wrist,direction));
      }
     }
     if(section>0){
      bands|=left?1:2;
      width=Mathf.Max(width,radius/armScale);
      worldWidth=Mathf.Max(worldWidth,radius);
      Debug.Log($"MARBLE BAND stage={tag} left={left} samples={section} scale={armScale:F4} worldMm={radius*1000:F3} modelMm={radius*1000/armScale:F3} projectedMm={projection*1000:F3} otherInSlab={folded}");
     }
     // A separate upper-arm panel shares this name. Never overwrite
     // a posed wrist export with the shoulder when enumeration changes.
     if(distal>firstDistal){
      if(!float.IsFinite(tip))return Require(false,"Non-finite wrist contact "+tag);
      ends|=left?1:2;
      // A gap on one side must not disappear behind a larger
      // positive measurement on the other side.
      extension=Mathf.Max(extension,Mathf.Abs(tip)/foreScale);
      worldEnd=Mathf.Max(worldEnd,Mathf.Abs(tip));
      var contact=(left?player.hands.CurrentLeft:player.hands.CurrentRight).frame;
      Debug.Log($"MARBLE WRIST stage={tag} left={left} vertices={vertices.Length} endMm={1000*tip:F3} handMm={1000*Vector3.Distance(contact.position,wrist):F3} elbowScale={elbow.lossyScale.x:F4}");
      WritePose(tag,left,skin,wrist);
     }
    }
   }finally{Destroy(baked);}
   return Require(arms>=2&&inside>0&&distal>0&&bands==3&&ends==3&&
    width<.045f&&worldWidth<.045f&&extension<.007f&&worldEnd<.007f,
    $"Najin {tag} arms {arms}, sleeve skin radius {width*1000:F2} mm, wrist end {extension*1000:F2} mm world={worldWidth*1000:F2}/{worldEnd*1000:F2} mm");
  }
  // Freeze skin and prop at the same instant in prop-local space.
  static void WriteFingers(BinaryWriter output,Transform root,SkinnedMeshRenderer piece){
   var mesh=piece.sharedMesh;
   var vertices=mesh.vertices;
   var triangles=mesh.triangles;
   var weights=mesh.boneWeights;
   var bones=piece.bones;
   var matrices=mesh.bindposes;
   var ids=new int[matrices.Length];
   string[] names={"Index.","Middle.","Ring.","Little.","Thumb."};
   for(int k=0;k<matrices.Length;k++){
    matrices[k]=root.worldToLocalMatrix*bones[k].localToWorldMatrix*matrices[k];
    ids[k]=Array.FindIndex(names,n=>bones[k].name.StartsWith(n,StringComparison.Ordinal));
   }
   output.Write(vertices.Length);output.Write(triangles.Length);
   for(int k=0;k<vertices.Length;k++){
    var w=weights[k];var p=vertices[k];
    var v=matrices[w.boneIndex0].MultiplyPoint3x4(p)*w.weight0+
          matrices[w.boneIndex1].MultiplyPoint3x4(p)*w.weight1+
          matrices[w.boneIndex2].MultiplyPoint3x4(p)*w.weight2+
          matrices[w.boneIndex3].MultiplyPoint3x4(p)*w.weight3;
    output.Write(v.x);output.Write(v.y);output.Write(v.z);output.Write(ids[w.boneIndex0]);
   }
   foreach(int index in triangles)output.Write(index);
  }
  static void WritePart(BinaryWriter dump,Transform root,MeshFilter part){
      Vector3[] vs;int[] indices;
#if UNITY_EDITOR
      if(!part.sharedMesh.isReadable){
       using var snapshot=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(part.sharedMesh);
       var mesh=snapshot[0];
       using var pos=new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount,Unity.Collections.Allocator.Temp);
       mesh.GetVertices(pos);
       vs=pos.ToArray();
       var faces=new List<int>();
       for(int sub=0;sub<mesh.subMeshCount;sub++){
        if(mesh.GetSubMesh(sub).topology!=MeshTopology.Triangles)continue;
        using var tri=new Unity.Collections.NativeArray<int>(mesh.GetSubMesh(sub).indexCount,Unity.Collections.Allocator.Temp);
        mesh.GetIndices(tri,sub);
        faces.AddRange(tri.ToArray());
       }
       indices=faces.ToArray();
      }else
#endif
      {vs=part.sharedMesh.vertices;indices=part.sharedMesh.triangles;}
      dump.Write(vs.Length);dump.Write(indices.Length);
      var matrix=root.worldToLocalMatrix*part.transform.localToWorldMatrix;
      foreach(var v in vs){
       var p=matrix.MultiplyPoint3x4(v);dump.Write(p.x);dump.Write(p.y);dump.Write(p.z);
      }
      foreach(var idx in indices)dump.Write(idx);
  }
#if UNITY_EDITOR
  void RecordGloves(ValleyCharacterDemo a,int tick,int slot){
   if(!a.MatchProp||!a.MatchProp.gameObject.activeInHierarchy)return;
   var digits=a.Figure.GetComponentsInChildren<MeshFilter>().Where(m=>m.name.StartsWith("Mascot ")&&int.TryParse(m.name.Substring(7),out int n)&&n>=20&&n<28).OrderBy(m=>m.name).ToArray();
   if(digits.Length!=8)return;
   var parts=a.MatchProp.GetComponentsInChildren<MeshFilter>().Where(m=>m.sharedMesh&&m.GetComponent<MeshRenderer>().enabled).ToArray();
   if(a.RefillVisual&&a.RefillVisual.gameObject.activeInHierarchy)
    parts=parts.Concat(a.RefillVisual.GetComponentsInChildren<MeshFilter>().Where(m=>m.sharedMesh&&m.GetComponent<MeshRenderer>().enabled)).ToArray();
   using var stream=new BinaryWriter(File.Create(Path.Combine(folder,$"glove-{slot}-{tick}-{a.State}.bin")));
   stream.Write(parts.Length);
   foreach(var part in digits)WritePart(stream,a.MatchProp,part);
   foreach(var part in parts)WritePart(stream,a.MatchProp,part);
  }
#endif
  IEnumerator StrideReview(){
   player.GetComponent<ValleyYunmi>().ThirdPerson=true;
   var najin=FindAnyObjectByType<ValleyNajin>();
   najin.ReviewStepSeconds=.02f;
   var road=ValleyManifest.Point(player.world.Map.spawn);
   var gear=player.Equipment;
   if(Environment.GetCommandLineArgs().Contains("--measure-pace")){
    // A fixed spawn-to-north line runs through loose furniture on the
    // camp map. Keep that contact case and measure unimpeded stride on a
    // separate, prequalified strip. Never retry based on measured speed.
    player.Warp(road,0,0);
    player.Step(.02f,new ValleyPlayer.Controls{slot=3});
    yield return Frames(115,default);
    var spawnOrigin=player.transform.position;
    float released=0;
    for(int t=0;t<86;t++){
     player.Step(.02f,new ValleyPlayer.Controls{move=t<50?Vector2.up:Vector2.zero,run=t<50});
     yield return null;
     if(t==49)released=player.transform.position.z;
     if(t==54){
      var at=player.transform.position+Vector3.up*.75f;
      CaptureAt("brake-camp.png",at+Vector3.right*2.95f+Vector3.forward*.38f,at,39);
     }
    }
    Debug.Log($"PACE spawn={spawnOrigin:F3} coast={player.transform.position.z-released:F3} endSpeed={player.LauncherTravelSpeed:F3}");
    var controller=player.GetComponent<CharacterController>();
    bool DryStrip(Vector3 start,out Vector3 at){
     at=start;
     float previous=0;
     for(int j=0;j<=44;j++){
      var q=start+Vector3.forward*(.25f*j);
      if(!Physics.Raycast(q+Vector3.up*3,Vector3.down,out var h,6,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
         ||h.normal.y<.99f||!player.world.Map.Explorable(h.point)||player.world.Map.RiverAbove(h.point+Vector3.up*.065f))return false;
      if(j==0)at=h.point;
      else if(Mathf.Abs(h.point.y-previous)>.032f||Mathf.Abs(h.point.y-at.y)>.4f)return false;
      previous=h.point.y;
      float radius=controller.radius+.12f;
      if(Physics.CheckCapsule(h.point+Vector3.up*(radius+.085f),h.point+Vector3.up*(controller.height+.1f-radius),
         radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
     }
     return true;
    }
    Vector3 lane=default;
    bool found=false;
    Physics.SyncTransforms();
    for(int ring=0;ring<=12&&!found;ring++)
     for(int a=-ring;a<=ring&&!found;a++)
      for(int b=-ring;b<=ring&&!found;b++)
       if(Mathf.Max(Mathf.Abs(a),Mathf.Abs(b))==ring)
        found=DryStrip(spawnOrigin+new Vector3(2*a,0,2*b),out lane);
    if(!Require(found,$"Dry, clear 11m pace strip {lane:F3}"))yield break;
    var rows=new List<string>{"mode,tick,x,z,phase,step,spread,leftSlip,rightSlip,leftReach,rightReach,armLength"};
    var skeleton=ValleyNajinAssets.Data.skeleton;
    foreach(bool run in new[]{false,true}){
     player.Warp(lane,0,0);
     player.Step(.02f,new ValleyPlayer.Controls{slot=3});
     yield return Frames(115,default);
     var feet=new[]{najin.ReviewAnkle(-1),najin.ReviewAnkle(1)};
     float prior=najin.ReviewPhase;
     for(int tick=0;tick<100;tick++){
      player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up,run=run});
      yield return null;
      var pos=player.transform.position;
      var phase=najin.ReviewPhase;
      var l=najin.ReviewAnkle(-1);var r=najin.ReviewAnkle(1);
      float Slip(int index,Vector3 foot){
       float At(float p)=>Mathf.Repeat(p/(2*Mathf.PI)+index*.5f,1);
       if(phase<=prior||At(prior)<.06f||At(phase)>(run?.30f:.41f)||At(phase)<At(prior))return -1;
       return Vector3.ProjectOnPlane(foot-feet[index],Vector3.up).magnitude;
      }
      float span=Mathf.Abs(Vector3.Dot(r-l,player.transform.forward));
      rows.Add(FormattableString.Invariant($"{(run?1:0)},{tick},{pos.x},{pos.z},{phase},{player.GaitStepDistance},{span},{Slip(0,l)},{Slip(1,r)},{najin.ReviewReach(true)},{najin.ReviewReach(false)},{skeleton.upperArm+skeleton.forearm}"));
      feet[0]=l;feet[1]=r;prior=phase;
      if(tick>=20&&tick<70&&tick%2==0){
       var at=pos+Vector3.up*.75f;
       CaptureAt($"pace-{(run?1:0)}-{tick}.png",at+player.transform.right*2.9f+player.transform.forward*.45f,at,39);
      }
     }
    }
    File.WriteAllLines(Path.Combine(folder,"pace.csv"),rows);
    bool southern=Environment.GetCommandLineArgs().Contains("--south-bank-survey");
    if(southern||Environment.GetCommandLineArgs().Contains("--bank-survey")){
     var ground=new List<string>{"x,z,y,normal,collider"};
     for(int z=southern?-399:-40;z<=(southern?-314:95);z++)for(int x=southern?-290:8;x<=(southern?-196:90);x++)
      if(Physics.Raycast(new Vector3(x,80,z),Vector3.down,out var hit,120,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
       ground.Add(FormattableString.Invariant($"{x},{z},{hit.point.y:F2},{hit.normal.y:F2},{hit.collider.name.Replace(',',' ')}"));
     File.WriteAllLines(Path.Combine(folder,"banks.csv"),ground);
    }
    var transitions=new List<string>{"tick,metres,pitch,sink,extend,span"};
    player.Warp(lane,0,0);
    yield return Frames(45,default);
    var origin=player.transform.position;
    float peakLean=0,peakSink=0,release=0;
    for(int tick=0;tick<86;tick++){
     bool sprint=tick<50;
     player.Step(.02f,new ValleyPlayer.Controls{move=sprint?Vector2.up:Vector2.zero,run=sprint});
     yield return null;
     var pos=player.transform.position;
     var key=player.momentum.pose;
     peakLean=Mathf.Max(peakLean,key.x);peakSink=Mathf.Max(peakSink,key.y);
     if(tick==49)release=Vector3.Dot(pos-origin,player.transform.forward);
     var span=Vector3.Dot(najin.ReviewAnkle(-1)-najin.ReviewAnkle(1),player.transform.forward);
     transitions.Add(FormattableString.Invariant($"{tick},{Vector3.Dot(pos-origin,player.transform.forward)},{key.x},{key.y},{key.z},{span}"));
     if(tick%3==0){
      var focus=pos+Vector3.up*.75f;
      CaptureAt($"brake-{tick}.png",focus+player.transform.right*2.95f+player.transform.forward*.38f,focus,39);
     }
    }
    File.WriteAllLines(Path.Combine(folder,"brake.csv"),transitions);
    float glide=Vector3.Dot(player.transform.position-origin,player.transform.forward)-release;
    if(!Require(peakLean>4&&peakSink>.12f&&glide>.6f&&glide<.9f&&player.momentum.pose.sqrMagnitude<.00001f,
       $"Acceleration {peakLean:F2} deg, brake {glide:F3}m, settle"))yield break;
    // Reuse the measured release point to place a controlled solid wall
    // inside the normal stopping distance. The real controller must stop.
    var stopWall=new GameObject("Sprint brake contact").AddComponent<BoxCollider>();
    try{
     stopWall.size=new Vector3(3,3,.12f);
     float stopAt=origin.z+release+.28f;
     stopWall.transform.position=new Vector3(origin.x,origin.y+1,stopAt+controller.radius+.06f);
     Physics.SyncTransforms();
     player.Warp(lane,0,0);
     yield return Frames(45,default);
     float approach=0,residual=float.PositiveInfinity;
     for(int t=0;t<86;t++){
      player.Step(.02f,new ValleyPlayer.Controls{move=t<50?Vector2.up:Vector2.zero,run=t<50});
      yield return null;
      if(t==49)approach=player.LauncherTravelSpeed;
      if(t==57)residual=player.LauncherTravelSpeed;
     }
     float offset=player.transform.position.z-stopAt;
     if(!Require(approach>4.9f&&Mathf.Abs(offset)<.11f&&residual<.25f,
         $"Brake into wall entry={approach:F3} offset={offset:F3} residual={residual:F3}"))yield break;
    }finally{
     stopWall.enabled=false;
     Destroy(stopWall.gameObject);
    }
    var check=new ValleyGait.Momentum();
    check.Tick(.02f,2.75f,0,true);
    if(!Require(!check.Sliding,"No slide after walking"))yield break;
    check.Tick(.02f,4.9f,0,false);
    if(!Require(!check.Sliding,"No airborne slide"))yield break;
   }
   var reviewArgs=Environment.GetCommandLineArgs();
   int atList=Array.IndexOf(reviewArgs,"--surface-list");
   var requested=new HashSet<(int,int,int)>();
   if(atList>=0){
    foreach(var line in File.ReadLines(reviewArgs[atList+1]).Skip(1)){
     var fields=line.Split(',');
     if(reviewArgs.Contains("--surface-all")||fields[^1]=="uncertain")requested.Add((int.Parse(fields[0]),int.Parse(fields[1]),int.Parse(fields[2])));
    }
   }
   if(reviewArgs.Contains("--contact-cycle"))
    foreach(int index in new[]{1,2,3,5})foreach(int f in new[]{0,8,16,22,33,38,46,54,65})
     for(int hand=0;hand<2;hand++)if(index!=2||hand==0)requested.Add((index,f,hand));
   bool allPads=Environment.GetCommandLineArgs().Contains("--all-pads");
   using var dump=new BinaryWriter(File.Create(Path.Combine(folder,"pads.bin")));
   foreach(int slot in new[]{3,1,2,5}){
    player.Warp(road,180,0);
    player.Step(.02f,new ValleyPlayer.Controls{slot=slot});
    yield return Frames(130,default);
    if(!Require(gear.Selected==slot&&gear.Visible,$"Gear {slot}"))yield break;
    float penetration=0;
    for(int i=0;i<66;i++){
     player.Step(.02f,new ValleyPlayer.Controls{run=true,move=Vector2.up,jump=i==33,jumpHeld=i>=33&&i<40});
     yield return null;
     var focus=player.transform.position+Vector3.up*.75f;
     if((slot==3&&i>=10&&i%2==0)||i==22||i==46)
      CaptureAt($"side-{slot}-{i}.png",focus+player.transform.right*2.9f+player.transform.forward*.45f,focus,39);
     if(i==16||i==24)CaptureAt($"front-{slot}-{i}.png",focus+player.transform.forward*2.95f-player.transform.right*.85f,focus,39);
     var hands=new[]{player.hands.CurrentRight,player.hands.CurrentLeft};
     foreach(var h in hands)penetration=Mathf.Max(penetration,h.JointOverlap());
     if(!allPads&&i%4!=0)continue;
     var root=gear.WeaponRoot;
     dump.Write(slot);dump.Write(i);
     foreach(var hand in hands){
      dump.Write(hand.ContactActive);
      for(int k=0;k<5;k++){
       var v=root.InverseTransformPoint(hand.DigitPad(k));
       dump.Write(v.x);dump.Write(v.y);dump.Write(v.z);
      }
     }
     dump.Write(root.lossyScale.x);
     if(i!=0&&!requested.Contains((slot,i,0))&&!requested.Contains((slot,i,1)))continue;
     var parts=root.GetComponentsInChildren<MeshFilter>().Where(m=>m.sharedMesh&&
#if !UNITY_EDITOR
       m.sharedMesh.isReadable&&
#endif
       m.GetComponent<MeshRenderer>().enabled).ToArray();
     for(int side=0;side<2;side++)if(requested.Contains((slot,i,side))){
      using var file=new BinaryWriter(File.Create(Path.Combine(folder,$"{slot}-{i}-{side}.fingers")));
      file.Write(Mathf.Abs(root.lossyScale.x));
      WriteFingers(file,root,hands[side].frame.GetComponentInChildren<SkinnedMeshRenderer>());
      file.Write(parts.Length);
      foreach(var part in parts)WritePart(file,root,part);
     }
     if(i!=0)continue;
     dump.Write(parts.Length);
     foreach(var part in parts){
      WritePart(dump,root,part);
     }
    }
    Debug.Log($"STRIDE {slot} joint {penetration*1000:F3} mm");
   }
   if(Environment.GetCommandLineArgs().Contains("--pace-gloves")){
    dump.Dispose();
    najin.ReviewStepSeconds=null;
    player.Warp(ValleyManifest.Point(player.world.Map.spawn),0);
    yield return GloveReview();
    yield break;
   }
   if(Environment.GetCommandLineArgs().Contains("--pace-battle")){
    player.Step(.02f,new ValleyPlayer.Controls{slot=3});
    yield return Frames(120,default);
    dump.Dispose();
    najin.ReviewStepSeconds=null;
    player.Warp(ValleyManifest.Point(player.world.Map.spawn),0);
    yield return LiveChase();
    yield break;
   }
   dump.Flush();
   if(Environment.GetCommandLineArgs().Contains("--also-courses")){
    player.Warp(ValleyManifest.Point(player.world.Map.spawn),0);
    player.valleyPopulation=1;player.BeginCrowd();player.Encounters(.02f);
    var npc=player.rivals[0];
    if(!Require(npc!=null,"Moving pursuit actor"))yield break;
    var at=npc.Position+Vector3.up;
    for(int j=0;j<32;j++){
     yield return null;
     if(j%4==0){
      at=npc.Position+Vector3.up;
      CaptureAt($"enemy-{j}.png",at+npc.Figure.right*3+npc.Figure.forward*2,at,44);
     }
    }
    var report=npc.RunCourses(folder);
    Debug.Log(report);
    passed.Add(report);
   }
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+string.Join("\n",passed));Exit(0);
  }
  IEnumerator CourseReview(){
   player.valleyPopulation=1;player.BeginCrowd();player.Encounters(.02f);
   var npc=player.rivals[0];
   if(!Require(npc!=null,"Course actor spawned"))yield break;
   var report=npc.RunCourses(folder);
   File.WriteAllText(Path.Combine(folder,"result.txt"),report);
   Debug.Log(report);Exit(0);
  }
  IEnumerator GloveReview(){
   player.valleyPopulation=2;player.BeginCrowd();
   for(int tick=0;tick<700;tick++){
    player.Encounters(.02f);
    player.Step(.02f,new ValleyPlayer.Controls{move=tick<160?Vector2.up:Vector2.zero,run=tick<65});
    yield return new WaitForFixedUpdate();
    if(tick%50!=25)continue;
    for(int j=0;j<2;j++){
     var a=player.rivals[j];
     if(!a||a.Fallen)continue;
#if UNITY_EDITOR
     RecordGloves(a,tick,j);
#endif
     if(tick==125||tick==425){
      var at=a.Position+Vector3.up*1.25f;
      CaptureAt($"hands-{j}-{tick}.png",at+a.Figure.right*1.9f+a.Figure.forward*1.1f,at,39);
     }
    }
   }
   if(!Require(Directory.GetFiles(folder,"glove-*.bin").Length>=6,"NPC grip samples"))yield break;
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+string.Join("\n",passed));Exit(0);
  }
  IEnumerator PatrolReview(){
   player.ResetTraverse();player.valleyPopulation=0;player.EnduranceHealth();
   var route=player.field;
   ValleyCharacterDemo Spawn(Vector3 p){
    var a=player.Facilities.CreateAnimationDemo();
    a.BeginPatrol(p,false,player.transform,1);a.ArmForMatch();a.Dispatch(p,1);
    return a;
   }
   void Clear(ValleyCharacterDemo a){
    a.gameObject.SetActive(false);Destroy(a.gameObject);player.Equipment.ClearProjectiles();
   }
   var trace=new List<string>{"test,t,x,y,z,flight,turns,shots"};
   int climbed=0,descended=0,protectedCars=0,rides=0;
   for(int i=0;i<12;i++){
    bool down=i>=6;
    int j=(i%6)*18;
    var foot=route.Tread(j+(down?125:0));var exit=route.Tread(j+(down?0:125));
    var dir=Vector3.ProjectOnPlane(exit-foot,Vector3.up).normalized;
    var across=route.Tread(((i%6)^1)*18+(down?0:125))-exit;
    var inward=Vector3.ProjectOnPlane(across,dir).normalized;
    player.Warp(exit+dir*.78f+inward*2.15f+Vector3.up*.07f,0);
    var a=Spawn(foot);a.enabled=false;
    for(int t=0;t<1100;t++){
     a.AdvancePatrol(.02f);
     if(t%10==0){
      var p=a.Position;
      trace.Add(FormattableString.Invariant($"{i},{t},{p.x:F3},{p.y:F3},{p.z:F3},{a.stairsUsed},{a.turnsPassed},{a.Throws}"));
      yield return null;
     }
     if(a.stairsUsed>=2&&a.Throws>0)break;
    }
    if(a.stairsUsed>=2&&a.turnsPassed>=4&&a.Throws>0&&Mathf.Abs(a.Position.y-exit.y)<.5f){
     if(down)descended++;else climbed++;
    }
    Debug.Log($"FIELD tower {i} at={a.Position} exit={exit} turns={a.turnsPassed} floors={a.stairsUsed} shots={a.Throws}");
    Clear(a);
   }
   File.WriteAllLines(Path.Combine(folder,"tower.csv"),trace);
   var tabs=FindObjectsByType<ValleyFixture>().Where(f=>f.kind=="carLock"&&f.window&&f.vehicleDoors!=null).ToArray();
   foreach(int size in new[]{4,3}){
    foreach(var tab in tabs.Where(t=>t.vehicleDoors.Length==size).OrderBy(t=>t.transform.position.x).ThenBy(t=>t.transform.position.z)){
     var door=tab.GetComponentsInParent<ValleyFixture>().FirstOrDefault(c=>c.kind=="carDoor");
     if(!door||!door.locked)continue;
     var center=tab.vehicleDoors.Select(c=>c.Contact).Aggregate(Vector3.zero,(u,v)=>u+v)/size;
     var outward=Vector3.ProjectOnPlane(tab.Contact-center,Vector3.up).normalized;
     var pos=tab.Contact+outward*1.05f;
     if(!Physics.Raycast(pos+Vector3.up*.45f,Vector3.down,out var h,2.5f)||h.normal.y<.78f||
        Physics.CheckCapsule(h.point+Vector3.up*.35f,h.point+Vector3.up*1.7f,.29f))continue;
     player.Warp(h.point-outward*8,0);var a=Spawn(h.point);
     bool covered=false,shielded=false;float age=0;
     while(age<5){
      yield return null;age+=Time.deltaTime;covered|=a.UsingCover;
      if(a.UsingCover&&Physics.Linecast(a.Position+Vector3.up*.82f,player.GameCentre,out var hit,
         Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
       var panel=hit.collider.GetComponentInParent<ValleyFixture>();
       if(panel&&(panel.kind is "carBody" or "carDoor" or "carLid" or "glass" or "carHandle"))shielded=true;
      }
     }
     // A vehicle can be unlocked at one window and used at another door.
     bool broken=tabs.Any(t=>t.vehicleDoors.Contains(door)&&t.window.Broken);
     bool opened=a.ActiveCover&&tab.vehicleDoors.Contains(a.ActiveCover)&&a.ActiveCover.opened;
     if(covered&&shielded&&broken&&!door.locked&&opened)protectedCars++;
     Debug.Log($"FIELD cover {size} {tab.name} glass={broken} range={Vector3.Distance(h.point+Vector3.up*1.24f,tab.window.Contact)} unlocked={!door.locked} open={opened} cover={covered} shielded={shielded} shots={a.Throws} start={h.point} end={a.Position}");
     Clear(a);break;
    }
   }
   for(int i=0;i<24;i++){player.FleetTick(.51f);yield return null;}
   var fleet=player.fleet.ToArray();
   int trials=0;
   foreach(var b in fleet){
    if(!b||!b.CanRide||b.Occupied)continue;
    var baseAt=b.transform.position;
    var pos=baseAt+b.Right;
    if(!Physics.Raycast(pos+Vector3.up,Vector3.down,out var h,2.4f)||h.normal.y<.8f||
       Physics.CheckCapsule(h.point+Vector3.up*.35f,h.point+Vector3.up*1.7f,.27f))continue;
    if(!Physics.Raycast(baseAt+b.Forward*29+Vector3.up*10,Vector3.down,out var dest,20))continue;
    player.Warp(dest.point,0);var a=Spawn(h.point);
    float age=0,travel=0;bool siren=false;ValleyBicycle ridden=null;
    while(age<32&&!a.Fallen){
     yield return null;age+=Time.deltaTime;
     if(a.patrolBike){
      if(!ridden){ridden=a.patrolBike;baseAt=ridden.transform.position;}
      if(a.patrolBike==ridden)travel=Mathf.Max(travel,Vector3.Distance(baseAt,ridden.transform.position));
      siren|=a.patrolBike.SirenHeld;
     }
     if(a.dismounts>0&&a.Throws>0)break;
    }
    if(siren&&travel>2&&a.dismounts>0&&a.Throws>0&&!a.Fallen)rides++;
    Debug.Log($"FIELD ride {(ridden?ridden.name:"none")} mounts={a.mounts} siren={siren} travel={travel:F2} exits={a.dismounts} shots={a.Throws} fallen={a.Fallen} start={baseAt} target={dest.point} end={a.Position}");
    Clear(a);yield return null;
    if(++trials>=3)break;
   }
   var results=$"climbed={climbed}/6 descended={descended}/6 vehicleBlocked={protectedCars}/2 rides={rides}/3";
   Debug.Log("FIELD checks "+results);
   File.WriteAllText(Path.Combine(folder,"patrol.txt"),results);
#if UNITY_EDITOR
   if(Environment.GetCommandLineArgs().Contains("--then-exchange")){yield return TransferReview();yield break;}
#endif
   Exit(0);
  }
  IEnumerator FloorReview(){
   player.ResetTraverse();player.valleyPopulation=0;
   var route=player.field;
   player.StageBicycles();
   yield return null;
   // Test the bank ledge that split the six-actor formation on the westbound leg.
   player.Warp(new Vector3(-175,4,-416),0);
   var pursuer=player.Facilities.CreateAnimationDemo();
   pursuer.BeginPatrol(new Vector3(-160.56f,3.54f,-416),false,player.transform,1);
   pursuer.ArmForMatch();pursuer.Dispatch(pursuer.Position,1);pursuer.enabled=false;
   for(int j=0;j<330&&pursuer.Position.x>-165;j++){
    pursuer.AdvancePatrol(.02f);
    if(j%4==0)yield return null;
   }
   Debug.Log($"FIELD ledge {pursuer.Position} hops {pursuer.hops}");
   pursuer.gameObject.SetActive(false);Destroy(pursuer.gameObject);
   player.Equipment.ClearProjectiles();
   var logs=new List<string>{"flight,t,x,y,z,target,steps,shots"};
   int passedFlights=0;
   for(int j=0;j<route.steps.Length/3;j+=18){
    var foot=route.Tread(j);
    var exit=route.Tread(j+17);
    var forward=Vector3.ProjectOnPlane(exit-foot,Vector3.up).normalized;
    player.Warp(exit+forward*.84f+Vector3.up*.10f,0);
    var a=player.Facilities.CreateAnimationDemo();
    a.BeginPatrol(foot,false,player.transform,1);a.ArmForMatch();a.Dispatch(foot,0);
    a.enabled=false;
    for(int k=0;k<290;k++){
     a.AdvancePatrol(.02f);
     if(k%10==0){
      var p=a.Position;
      logs.Add(FormattableString.Invariant($"{j/18},{k},{p.x:F3},{p.y:F3},{p.z:F3},{exit.y:F3},{a.stairsUsed},{a.Throws}"));
      yield return null;
     }
     if(a.Position.y>exit.y-.24f&&Vector3.Distance(a.Position,exit)<.75f){passedFlights++;break;}
    }
    a.gameObject.SetActive(false);Destroy(a.gameObject);
    player.Equipment.ClearProjectiles();
   }
   File.WriteAllLines(Path.Combine(folder,"stairs.csv"),logs);
   Debug.Log($"FIELD stairs {passedFlights}/{route.steps.Length/54}");
   player.ResetTraverse();
   player.Warp(new Vector3(-90.658f,9.148f,21.001f),90);
   var loc=player.transform.position+Vector3.right*3;
   var victim=player.Facilities.CreateAnimationDemo();
   victim.BeginPatrol(loc,true,player.transform,1);victim.ArmForMatch();
   victim.BlastHit(loc,7,135,14);
   if(!Require(victim.Fallen&&victim.Health==0,"blast ragdoll"))yield break;
   Destroy(victim.gameObject);
   for(int k=0;k<24;k++){player.FleetTick(.51f);yield return null;}
   var bay=player.ReservePoint("SW HQ");
   int initial=player.AvailableCycles("SW HQ");
   var parked=player.IssueCycle("SW HQ",bay,Vector3.right,true);
   if(!Require(parked&&player.AvailableCycles("SW HQ")==initial-1,"HQ issue"))yield break;
   for(int k=0;k<126;k++)player.FleetTick(.51f);
   if(!Require(player.AvailableCycles("SW HQ")==initial-1,"intact bicycle retains allocation"))yield break;
   var rider=player.Facilities.CreateAnimationDemo();
   rider.BeginPatrol(parked.transform.position,true,player.transform,1);rider.ArmForMatch();rider.enabled=false;
   rider.patrolBike=parked;parked.SetPilot(rider);
   for(int i=0;i<6;i++)rider.ToyContact(rider.Position+Vector3.up,Vector3.forward,4);
   if(!Require(!parked.Occupied&&rider.Fallen,"critical rider fall"))yield break;
   rider.gameObject.SetActive(false);Destroy(rider.gameObject);
   var rim=parked.Part("front_rim");
   rim.Hit(rim.maximum*3,rim.transform.position,Vector3.right*4);
   if(!Require(!parked.CanRide,"wheel loss"))yield break;
   player.FleetTick(.01f);
   player.FleetTick(59);
   if(!Require(player.AvailableCycles("SW HQ")==initial-1,"reserve delay"))yield break;
   player.FleetTick(1);
   if(!Require(player.AvailableCycles("SW HQ")==initial,"replacement at original HQ"))yield break;
   int accessible=0;
   foreach(var p in player.Resupply.caches){
    for(int k=0;k<4;k++){
     var q=p+Quaternion.Euler(0,90*k,0)*Vector3.forward*1.15f;
     if(Physics.CheckCapsule(q+Vector3.up*.39f,q+Vector3.up*1.6f,.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
     if(player.Resupply.Near(q,false)){accessible++;break;}
    }
   }
   Debug.Log($"FIELD reachable supplies {accessible}/{player.Resupply.caches.Count}");
   yield return FieldReview();
  }
#if UNITY_EDITOR
  IEnumerator TransferReview(){
   player.ResetTraverse();player.valleyPopulation=0;
   player.GetComponent<ValleyYunmi>().ThirdPerson=true;
   var najin=FindAnyObjectByType<ValleyNajin>();najin.ReviewStepSeconds=.02f;
   player.Warp(ValleyManifest.Point(player.world.Map.spawn),180,0);
   var gear=player.Equipment;
   var rows=new List<string>{"slot,tick,from,to,action,ammo,side"};
   int tick=0;
   // Euler circuit through the twelve directed swaps.
   var slots=new[]{1,2,1,3,1,5,2,3,2,5,3,5,1};
   int prior=0;
   var serviced=new HashSet<int>();
   foreach(int slot in slots){
    bool test=serviced.Add(slot);
    for(int i=0;i<(test?460:130);i++,tick++){
     var input=new ValleyPlayer.Controls{slot=i==0?slot:0,trigger=test&&i==121,triggerHeld=test&&i>=121&&i<=126,reload=test&&i==181};
     player.Step(.02f,input);yield return null;
     if(i%5!=0||!gear.Visible||!gear.WeaponRoot||(!gear.Busy&&i>10))continue;
     var root=gear.WeaponRoot;
     var parts=root.GetComponentsInChildren<MeshFilter>().Where(m=>m.sharedMesh&&
#if !UNITY_EDITOR
         m.sharedMesh.isReadable&&
#endif
         m.TryGetComponent<MeshRenderer>(out var renderer)&&renderer.enabled&&!renderer.forceRenderingOff).ToArray();
     if(parts.Length==0)continue;
     for(int side=0;side<2;side++){
      var hand=side==0?player.hands.CurrentRight:player.hands.CurrentLeft;
      if(!hand.ContactActive)continue;
      var skin=hand.frame.GetComponentInChildren<SkinnedMeshRenderer>();
      if(!skin)continue;
      using var file=new BinaryWriter(File.Create(Path.Combine(folder,$"{gear.Selected}-{tick}-{side}.fingers")));
      file.Write(Mathf.Abs(root.lossyScale.x));WriteFingers(file,root,skin);
      file.Write(parts.Length);
      foreach(var part in parts)WritePart(file,root,part);
      rows.Add($"{gear.Selected},{tick},{prior},{slot},{gear.Action},{gear.Ammo},{side}");
     }
    }
    Debug.Log($"FIELD exchange {prior}->{slot} held={gear.Selected} ammo={gear.Ammo}");
    prior=slot;
    File.WriteAllLines(Path.Combine(folder,"actions.csv"),rows);
   }
   player.Equipment.ClearProjectiles();
   for(int id=0;id<2;id++){
    var a=player.Facilities.CreateAnimationDemo();
    a.BeginPatrol(player.transform.position+Vector3.forward*4,id==1,player.transform,1);a.ArmForMatch();a.enabled=false;
    for(int i=0;i<1000&&a.Swaps<2;i++){
     a.AdvancePatrol(.02f);
     if(i%3==0&&a.State==ValleyCharacterDemo.MatchState.Refill)RecordGloves(a,i,id);
     if(i%15==0){player.Equipment.ClearProjectiles();yield return null;}
    }
    Debug.Log($"FIELD glove {id} cycles={a.RefillCycles} swaps={a.Swaps}");
    Destroy(a.gameObject);yield return null;
   }
   File.WriteAllText(Path.Combine(folder,"hand-result.txt"),"hand samples "+(rows.Count-1));Exit(0);
  }
#endif
  IEnumerator FieldReview(){
   player.ResetTraverse();
   player.Warp(new Vector3(-90.658f,9.148f,21.001f),90);
   var beforeRide=player.transform.position;
   player.Step(.02f,new ValleyPlayer.Controls{range=true});
   if(!Require(Vector3.Distance(beforeRide,player.transform.position)<.4f&&
      !player.world.Map.Walkable(new Vector3(1320,4.16f,-150.5f))&&
      !FindAnyObjectByType<ValleyTarget>()&&!GameObject.Find("Target range carton flaps"),
      "F keeps field position and no range geometry is active"))yield break;
   Debug.Log("FIELD valley only");
   player.valleyPopulation=6;
   player.BeginCrowd();
   player.Encounters(.02f);
   var squad=player.rivals.Where(a=>a).ToArray();
   string status=$"posts={player.stations.Count} caches={player.Resupply.caches.Count} squad={squad.Length}";
   Debug.Log("FIELD "+status);
   foreach(var a in squad)Debug.Log($"FIELD spawn {a.Position} gap {Vector3.Distance(player.transform.position,a.Position)}");
   if(!Require(squad.Length==6,"field spawn and supplies"))yield break;
   var csv=new List<string>{"elapsed,id,x,y,z,state,shots,mounts,exits,steps"};
   float time=0,next=0;
   Time.timeScale=1;
   double priorFrame=Time.realtimeSinceStartupAsDouble,maxGap=0;
   using var mainThread=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",2);
   using var physicsStep=ProfilerRecorder.StartNew(ProfilerCategory.Physics,"Physics.Simulate",2);
   using var scripts=ProfilerRecorder.StartNew(ProfilerCategory.Scripts,"BehaviourUpdate",2);
   double Cost(ProfilerRecorder rec)=>rec.Valid&&rec.Count>0?rec.LastValue/1e6:-1;
   foreach(var actor in squad)actor.MeasurePatrol=true;
   int frames=0;
   bool endurance=Environment.GetCommandLineArgs().Contains("--endurance-review");
   if(endurance)player.EnduranceHealth();
   using var editorLoop=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"EditorLoop",2);
   using var playerLoop=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"PlayerLoop",2);
   using var renderThread=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Render Thread",2);
   using var gcSpike=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC.Collect",2);
   using var presentWait=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Gfx.WaitForPresentOnGfxThread",2);
   int gaps=0;
   while(time<65&&player.Health>0){
    var dt=Mathf.Min(Time.deltaTime,.045f);
    double now=Time.realtimeSinceStartupAsDouble;
    if(frames++>0){
     maxGap=Math.Max(maxGap,now-priorFrame);
     if(now-priorFrame>.1)gaps++;
     if(now-priorFrame>.1)Debug.Log($"FIELD slow {time} gap={now-priorFrame:F3}s main={Cost(mainThread):F2} physics={Cost(physicsStep):F2} scripts={Cost(scripts):F2} editor={Cost(editorLoop):F2} player={Cost(playerLoop):F2} render={Cost(renderThread):F2} present={Cost(presentWait):F2} gc={Cost(gcSpike):F2} patrol={squad.Where(n=>n).Sum(n=>n.PatrolMs):F2} move={squad.Where(n=>n).Sum(n=>n.MoveMs):F2} stride={squad.Where(n=>n).Sum(n=>n.StrideMs):F2} pose={squad.Where(n=>n).Sum(n=>n.PoseMs):F2}");
    }
    priorFrame=now;
    if(player.StrategicView&&player.StrategicView.ManualClock)player.StrategicView.Advance(dt);
    player.GameplayFrame(dt,new ValleyPlayer.Controls{move=time<18?Vector2.up:Vector2.zero});
    time+=dt;
    if(time>=next){
     next+=1;
     int k=0;
     foreach(var a in squad){
      if(!a)continue;
      var v=a.Position;
      csv.Add(FormattableString.Invariant($"{time:F2},{k++},{v.x:F2},{v.y:F2},{v.z:F2},{a.State},{a.Throws},{a.mounts},{a.dismounts},{a.stairsUsed}"));
     }
     if((int)next%5==0)Debug.Log("FIELD "+csv.Last()+" fleet "+player.fleet.Count+" hp "+player.Health);
    }
    yield return null;
   }
   Time.timeScale=1;
   File.WriteAllLines(Path.Combine(folder,"team.csv"),csv);
   status+=$" frames={frames} planPeak={squad.Max(n=>n.PeakSliceMs):F2} refillPeak={squad.Max(n=>n.PeakRefillMs):F2} gapsOver100ms={gaps} maxGap={maxGap:F3}s time={time} bikes={player.fleet.Count} mounts={squad.Where(a=>a).Sum(a=>a.mounts)} shots={squad.Where(a=>a).Sum(a=>a.Throws)}";
   if(endurance&&player.Health>0)player.ResetCourseHealth();
   if(player.Health>0)player.TakeToyHit(101,squad[0]);
   for(int i=0;i<180&&!player.Rewinding;i++){player.Step(.025f,default);yield return null;}
   if(player.Rewinding){
    for(int i=0;i<44;i++){player.Spectate(.025f,false);yield return null;}
    status+=$" camera={player.view.fieldOfView} killer={player.killer}";
    for(int i=0;i<42&&player.Rewinding;i++)player.Spectate(.025f,true);
   }
   if(player.StrategicView){
    var view=player.StrategicView;
    if(!Require(view.Phase=="Ascending","hold triggers ascent"))yield break;
    view.Advance(4);
    if(!Require(view.Phase=="Selecting","aerial respawn selection"))yield break;
   }
   File.WriteAllText(Path.Combine(folder,"result.txt"),status);
   Debug.Log("FIELD "+status);
#if UNITY_EDITOR
   if(Environment.GetCommandLineArgs().Contains("--then-exchange")){
    var view=player.StrategicView;
    if(view&&view.Select("SW HQ")){view.Advance(6);view.Advance(1);view.Advance(4);}
    yield return TransferReview();yield break;
   }
#endif
   Exit(0);
  }
  IEnumerator Traverse(){
   if(Environment.GetCommandLineArgs().Contains("--connected")){
    player.ResetTraverse();
    yield return null;
    yield return TraverseRoute(6);
    var result=Path.Combine(folder,"result.txt");
    Exit(File.Exists(result)&&File.ReadAllText(result).Contains("arrived=True")?0:1);
    yield break;
   }
   if(!Environment.GetCommandLineArgs().Contains("--all-rows")){
    yield return TraverseRoute(-1);Exit(0);yield break;
   }
   string home=folder;
   var args=Environment.GetCommandLineArgs();
   int selected=Array.IndexOf(args,"--rows");
   var rows=selected<0?Enumerable.Range(0,7).ToArray():args[selected+1].Split(',').Select(s=>int.Parse(s)).ToArray();
   int passedRows=0;
   var limits=player.world.Map.fieldBounds;
   int valid=0,total=0;
   for(float x=limits[0];x<Mathf.Lerp(limits[0],limits[1],1f/7);x+=.5f)
    for(float z=limits[3];z>Mathf.Lerp(limits[2],limits[3],6f/7);z-=.5f){
     total++;
     if(player.world.Map.Walkable(new Vector3(x,0,-z)))valid++;
    }
   File.WriteAllText(Path.Combine(home,"southwest.txt"),$"walkable={valid} sampled={total}");
   foreach(int row in rows){
    if(row< -1||row>6)throw new ArgumentOutOfRangeException(nameof(row));
    folder=Path.Combine(home,row<0?"north":"row"+row);
    Directory.CreateDirectory(folder);
    player.ResetTraverse();
    yield return null;
    yield return TraverseRoute(row);
    if(File.ReadAllText(Path.Combine(folder,"result.txt")).Contains("arrived=True"))passedRows++;
   }
   folder=home;
   File.WriteAllText(Path.Combine(home,"result.txt"),$"Completed {passedRows}/{rows.Length} independent routes");
   Exit(0);
  }
  IEnumerator TraverseRoute(int row){
   Time.timeScale=1;
   player.GetComponent<ValleyYunmi>().ThirdPerson=true;
   bool south=row<0&&(Environment.GetCommandLineArgs().Contains("--north-south")||Environment.GetCommandLineArgs().Contains("--rows"));
   float Ahead(Vector3 p)=>south?-p.z:p.x;
   float finish=south?520:81;
   bool bank=Environment.GetCommandLineArgs().Contains("--bank-run");
   bool squadRun=Environment.GetCommandLineArgs().Contains("--formation");
   if(squadRun){Time.timeScale=4;player.EnduranceHealth();}
   Vector3 startPoint=default;
   if(row>=0){
    // Surveyed west-side points, one continuous run per east-west band.
    startPoint=new[]{
     new Vector3(-413.3687f,14.87f,319.1341f),new Vector3(-402.7621f,11.89f,173.1816f),
     new Vector3(-398.3687f,9.61f,21.01588f),new Vector3(-402.7621f,8.94f,-131.1498f),
     new Vector3(-413.3687f,5.16f,-277.1023f),new Vector3(-413.3687f,2.17f,-388.6613f),
     new Vector3(-362.8112f,4.89f,-475.5503f)
    }[row];
     // Start inside the narrow playable corner in the southwest.
     if(row==6){
      var map=player.world.Map;
      for(int k=0;k<80;k++){
       var p=new Vector3(-375-k%5,80,-477-k/5*.5f);
       if(!map.Walkable(p)||!Physics.Raycast(p,Vector3.down,out var hit,120,
         Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.8f||
         !ValleyPlayer.StableFooting(hit.point)||map.RiverAbove(hit.point))continue;
       if(Physics.CheckCapsule(hit.point+Vector3.up*.4f,hit.point+Vector3.up*1.5f,.3f,
         Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
       startPoint=hit.point;break;
      }
     }
    if(bank)startPoint=new Vector3(-90.658f,9.148f,21.001f);
    player.Warp(startPoint+Vector3.up*.05f,90);
   }
   else if(south)player.Warp(new Vector3(-250.8434f,53.02f,289.1341f),180);
   else player.Warp(new Vector3(-398.3687f,9.66f,21.01588f),90);
   player.valleyPopulation=squadRun?6:1;player.BeginCrowd();player.Encounters(.02f);
   for(int retry=0;retry<12&&!player.rivals[0];retry++){
    yield return null;
    player.BeginCrowd();player.Encounters(.02f);
   }
   var actor=player.rivals[0];
   if(row>=0&&!actor){
    File.WriteAllText(Path.Combine(folder,"result.txt"),"arrived=False spawn failed");
    yield break;
   }
   if(!Require(actor!=null,"Traverse spawn"))yield break;
   var members=player.rivals.Where(n=>n).ToArray();
   var teamLog=new List<string>{"t,id,x,y,z,state,shots,mounts,exits,gap"};
   float sampleAt=0;
   int teamPeak=0;
   var bounds=player.world.Map.fieldBounds;
   int Cell(float value,int offset)=>Mathf.Min(6,(int)(7*Mathf.InverseLerp(bounds[offset],bounds[offset+1],value)));
   var start=Time.realtimeSinceStartupAsDouble;
   float elapsed=0,travel=0,chain=0,longest=0,stuck=0,avoid=0;
   int frames=0,collections=GC.CollectionCount(0),slow=0;
   var log=new List<string>{"elapsed,wall,x,z,nx,nz,state,shots,hp,gap,travel,plans,gc,ms,stepMs,patrolMs,swimming,y,ny,i,j"};
   actor.MeasurePatrol=true;
   var stalls=new List<string>{"elapsed,x,y,z,bearing,hit,distance,bed,normalY"};
   var prevFoot=actor.Position;
   float idleTime=0;
   var probe=player.frameProbe=new double[11];
   var spikes=new List<string>{"seconds,encounters,beforeMove,prepare,collision,ground,soundMove,afterMove,location,interaction,gear,animation,hands"};
   bool connected=Environment.GetCommandLineArgs().Contains("--connected");
   // Continuous switchbacks across the seven bands. Only Controls move the player.
   Vector3[] turns={
    new(-235,0,-524),new(52,0,-524),new(52,0,-416),new(-332,0,-416),
    new(-394,0,-392),new(-394,0,-277),new(-225,0,-277),new(-148,0,-249),
    new(58,0,-249),new(58,0,-182),new(25,0,-153),new(25,0,-131),new(-387,0,-131),new(-387,0,21),
    new(-14,0,21),new(14,0,-22),new(58,0,-22),new(58,0,173),
    new(-390,0,173),new(-390,0,319),new(77,0,319)
   };
   if(bank)turns=new Vector3[]{turns[14],turns[15],turns[16],new(58,0,48)};
   int leg=0;
   var previous=startPoint;previous.y=0;
   float held=0,escape=0,side=1,best=float.PositiveInfinity,noProgress=0;
   var anchor=previous;
   var hitches=new List<string>{"time,leg,ms,wallMs,stepMs,patrolMs,mainMs,renderMs,gcMs,presentMs,gcCount,spawnMs,shots,plans"};
   using var main=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",2);
   using var render=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Render Thread",2);
   using var collect=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC.Collect",2);
   using var present=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Gfx.WaitForPresentOnGfxThread",2);
   double Last(ProfilerRecorder rec)=>rec.Valid&&rec.Count>0?rec.LastValue/1e6:-1;
   var next=0f;
   while(elapsed<(connected?1950:south?340:240)&&player.BattleLive&&actor&&actor==player.rivals[0]&&!actor.Fallen){
    float dt=Mathf.Min(.045f,Time.deltaTime);
    var p=player.transform.position;
    float gap=Vector3.Distance(p,actor.Position);
    if(squadRun&&elapsed>=sampleAt){
     sampleAt=elapsed+1;int close=0;
     for(int id=0;id<members.Length;id++){
      var n=members[id];if(!n||n.Fallen)continue;
      var v=n.Position;float away=Vector3.Distance(p,v);
      if(away<25)close++;
      teamLog.Add(FormattableString.Invariant($"{elapsed:F2},{id},{v.x:F2},{v.y:F2},{v.z:F2},{n.State},{n.Throws},{n.mounts},{n.dismounts},{away:F1}"));
     }
     teamPeak=Math.Max(teamPeak,close);
    }
    bool hurry=gap<8||elapsed%18<2;
    bool stop=elapsed%36>1.55f&&elapsed%36<2.24f;
    // Approach the shallow bank south of the Unyeongdam buttresses.
    var direction=p.x< -14?new Vector3(1,0,Mathf.Clamp((21-p.z)*.09f,-.48f,.48f)):
        new Vector3(1,0,Mathf.Clamp((-22-p.z)/Mathf.Max(3,14-p.x),-1.8f,1.8f));
    if(row>=0&&row!=2){
     float lane=startPoint.z;
     if(row==4)lane=Mathf.Lerp(lane,-249,Mathf.InverseLerp(-230,-155,p.x));
     if(row==5)lane=Mathf.Lerp(lane,-416,Mathf.InverseLerp(-411,-350,p.x));
     if(row==6)lane=Mathf.Lerp(lane,-524,Mathf.InverseLerp(-350,-240,p.x));
     direction=new Vector3(1,0,Mathf.Clamp((lane-p.z)*.09f,-.6f,.6f));
    }
    if(south){
     float line=Mathf.Lerp(-251,-236,Mathf.InverseLerp(-280,-380,p.z));
     direction=new Vector3(Mathf.Clamp((line-p.x)*.1f,-.55f,.55f),0,-1);
     if(avoid>0){direction.x=2.3f;avoid-=dt;}
    }else if(avoid>0){direction.z=2.3f;avoid-=dt;}
    if(Ahead(p)>=finish)direction=Vector3.zero;
    if(connected){
     var flat=p;flat.y=0;
     if(leg<turns.Length&&Vector3.Distance(flat,turns[leg])<4){
      previous=turns[leg++];held=escape=noProgress=0;best=float.PositiveInfinity;anchor=flat;
     }
     direction=Vector3.zero;
     if(leg<turns.Length){
      float left=Vector3.Distance(flat,turns[leg]);
      if(left<best-.5f){noProgress=0;best=left;}else noProgress+=dt;
      var axis=(turns[leg]-previous).normalized;
      float along=Mathf.Max(0,Vector3.Dot(flat-previous,axis));
      var target=Vector3.MoveTowards(previous,turns[leg],along+10);
      direction=(target-flat).normalized;
      if(Vector3.Distance(flat,anchor)>.55f){anchor=flat;held=0;}
      else if(!stop)held+=dt;
      if(held>.75f&&escape<=0){escape=1.65f;side=-side;held=0;}
      if(escape>0){
       direction=Quaternion.AngleAxis(side*70,Vector3.up)*direction;
       escape-=dt;
      }
      // The runner eases off after losing sight of the pursuer.
      if(!squadRun&&gap>24){hurry=false;direction*=.40f;}
      if(!squadRun&&gap>38)direction=Vector3.zero;
     }
    }
    var local=player.transform.InverseTransformDirection(connected?direction:direction.normalized);
    double beforeStep=Time.realtimeSinceStartupAsDouble;
    player.GameplayFrame(dt,new ValleyPlayer.Controls{move=stop?Vector2.zero:new Vector2(local.x,local.z),run=hurry,slot=frames==0?3:0,jump=connected?held>.38f:stuck>.42f});
    var endStep=Time.realtimeSinceStartupAsDouble;
    double stepMs=(endStep-beforeStep)*1000;
    if(stepMs>8&&probe[6]>=probe[0]){
     double Ms(int b,int a)=>(probe[b]-probe[a])*1000;
     spikes.Add(FormattableString.Invariant($"{elapsed:F3},{(probe[0]-beforeStep)*1000:F3},{Ms(1,0):F3},{Ms(2,1):F3},{Ms(8,2):F3},{Ms(9,8):F3},{Ms(10,9):F3},{Ms(7,10):F3},{Ms(3,7):F3},{Ms(4,3):F3},{Ms(5,4):F3},{Ms(6,5):F3},{(endStep-probe[6])*1000:F3}"));
    }
    yield return null;
    if(!actor)break;
    float distance=Vector3.Distance(p,player.transform.position);
    var current=player.transform.position;
    gap=Vector3.Distance(current,actor.Position);
    travel+=distance;elapsed+=dt;frames++;
    stuck=Mathf.Abs(Ahead(p)-Ahead(player.transform.position))<dt*.45f&&!stop?stuck+dt:0;
    if(stuck>.56f){avoid=3.5f;stuck=0;}
    chain=actor.State==ValleyCharacterDemo.MatchState.Search||actor.State==ValleyCharacterDemo.MatchState.Interrupted?0:chain+dt;
    longest=Mathf.Max(chain,longest);
    float ms=Time.unscaledDeltaTime*1000;
    double wallMs=(Time.realtimeSinceStartupAsDouble-beforeStep)*1000;
    if(wallMs>40||ms>40)
     hitches.Add(FormattableString.Invariant($"{elapsed:F3},{leg},{ms:F2},{wallMs:F2},{stepMs:F3},{actor.PatrolMs:F3},{Last(main):F3},{Last(render):F3},{Last(collect):F3},{Last(present):F3},{GC.CollectionCount(0)-collections},{actor.SpawnMs:F3},{actor.Throws},{actor.Plans}"));
    if(ms>50)slow++;
    bool completed=connected?leg==turns.Length&&(squadRun||gap<19):Ahead(player.transform.position)>=finish&&Ahead(actor.Position)>=finish-19;
    if(elapsed>=next||ms>50||completed||player.Health<=0){
     if(elapsed>=next)next+=.25f;
     log.Add(FormattableString.Invariant($"{elapsed:F3},{Time.realtimeSinceStartupAsDouble-start:F3},{current.x:F3},{current.z:F3},{actor.Position.x:F3},{actor.Position.z:F3},{actor.State},{actor.Throws},{player.Health},{gap:F2},{travel:F2},{actor.Plans},{GC.CollectionCount(0)-collections},{ms:F1},{stepMs:F3},{actor.PatrolMs:F3},{actor.Swimming},{current.y:F3},{actor.Position.y:F3},{Cell(current.x,0)},{Cell(-current.z,2)}"));
    }
    if(Vector3.Distance(prevFoot,actor.Position)>.1f){
     prevFoot=actor.Position;idleTime=0;
    }else if(idleTime<1f&&(idleTime+=dt)>=1f){
     var foot=actor.Position;
     for(int angle=0;angle<360;angle+=30){
      var dir=Quaternion.Euler(0,angle,0)*Vector3.right;
      Physics.CapsuleCast(foot+Vector3.up*.58f,foot+Vector3.up*1.74f,.255f,dir,out var hit,1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
      actor.GroundBelow(foot+dir*.12f+Vector3.up*2,8,out var ground);
      var obstruction=hit.collider?hit.collider.name.Replace(',',' '):"clear";
      stalls.Add(FormattableString.Invariant($"{elapsed:F3},{foot.x:F3},{foot.y:F3},{foot.z:F3},{angle},{obstruction},{hit.distance:F3},{ground.point.y:F3},{ground.normal.y:F3}"));
     }
    }
    if(frames%900==0)Debug.Log("TRAVERSE "+log.Last());
    if(completed||connected&&noProgress>35)break;
   }
   File.WriteAllLines(Path.Combine(folder,"hitches.csv"),hitches);
   player.frameProbe=null;
   File.WriteAllLines(Path.Combine(folder,"stalls.csv"),stalls);
   File.WriteAllLines(Path.Combine(folder,"spikes.csv"),spikes);
   File.WriteAllLines(Path.Combine(folder,"traverse.csv"),log);
   bool arrived=actor&&actor==player.rivals[0]&&player.Health>0&&(connected?leg==turns.Length&&Vector3.Distance(player.transform.position,actor.Position)<19:Ahead(player.transform.position)>=finish&&Ahead(actor.Position)>=finish-19)&&actor.Throws>0&&longest>=elapsed-.1f;
   if(squadRun){
    File.WriteAllLines(Path.Combine(folder,"team.csv"),teamLog);
    arrived=leg==turns.Length&&members.Length==6&&members.All(n=>n&&!n.Fallen&&n.Throws>0)&&teamPeak>=3;
   }
   var summary=$"members={members.Length} peak={teamPeak} legs={leg} slices={actor?.PlanSlices} peakSliceMs={actor?.PeakSliceMs:F3} peakRefillMs={actor?.PeakRefillMs:F3} refillCount={actor?.RefillCycles} reusedSteps={FindAnyObjectByType<ValleyAudio>().ReusedSteps} arrived={arrived} elapsed={elapsed} wall={Time.realtimeSinceStartupAsDouble-start} travel={travel} chain={longest} frames={frames} slow={slow} x={player.transform.position.x} z={player.transform.position.z} hp={player.Health}";
   File.WriteAllText(Path.Combine(folder,"result.txt"),summary);
   Debug.Log(summary);
  }
  IEnumerator LiveChase(){
   player.GetComponent<ValleyYunmi>().ThirdPerson=true;
   player.valleyPopulation=2;player.BeginCrowd();
   var log=new List<string>{"tick,hp,x,z,npc,state,shots,swaps,gap"};
   int fired=0,loss=0,active=0,chasing=0,rewinds=0;
   var counts=new Dictionary<ValleyCharacterDemo,int>();
   float travel=0;
   var step=new WaitForFixedUpdate();
   for(int i=0;i<6000;i++){
    var before=player.transform.position;
    int hp=player.Health;
    bool was=player.Rewinding;
    player.Encounters(.02f);
    var move=new Vector2(.14f*Mathf.Sin(i*.035f),i%680<340?1:-1);
    player.Step(.02f,new ValleyPlayer.Controls{move=move,run=i%340<60,slot=i==0?3:0});
    yield return step;
    if(!was&&player.Rewinding)rewinds++;
    if(!was&&!player.Rewinding&&player.BattleLive){
     active++;
     travel+=Mathf.Min(.2f,Vector3.Distance(before,player.transform.position));
    }
    loss+=Mathf.Max(0,hp-player.Health);
    bool pursuing=false;
    foreach(var a in player.rivals){
     if(!a||a.Fallen)continue;
     var id=a.GetEntityId();
     counts.TryGetValue(a,out var previous);
     fired+=Mathf.Max(0,a.Throws-previous);counts[a]=a.Throws;
     if(a.State==ValleyCharacterDemo.MatchState.Chase)pursuing=true;
     if(i%25==0)log.Add(FormattableString.Invariant($"{i},{player.Health},{player.transform.position.x},{player.transform.position.z},{id},{a.State},{a.Throws},{a.Swaps},{Vector3.Distance(a.Position,player.transform.position)}"));
    }
    if(pursuing)chasing++;
    if(i%500==0){
     Debug.Log($"LIVE {i} shots={fired} damage={loss} metres={travel} chase={chasing}");
     File.WriteAllLines(Path.Combine(folder,"live.csv"),log);
    }
    if(i==130||i==300||i==800){
     foreach(var a in player.rivals)if(a&&!a.Fallen){
      var focus=a.Position+Vector3.up;
      CaptureAt($"rival-{i}-{Array.IndexOf(player.rivals,a)}.png",focus+a.Figure.right*3+a.Figure.forward,focus,45);
     }
    }
   }
   File.WriteAllLines(Path.Combine(folder,"live.csv"),log);
   if(!Require(fired>0&&loss>0&&travel>120&&chasing>500,$"Live 6000 steps active={active} chase={chasing} shots={fired} damage={loss} travel={travel:F2} rewinds={rewinds}"))yield break;
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+string.Join("\n",passed));Exit(0);
  }
  IEnumerator CrowdReview(){
   player.GetComponent<ValleyYunmi>().ThirdPerson=true;
   player.opponentTempo=.6f;
   player.valleyPopulation=3;
   player.BeginCrowd();
   float gap=100;
   bool three=false;
   for(int i=0;i<1250;i++){
    player.Encounters(.02f);player.Step(.02f,default);
    yield return new WaitForFixedUpdate();
    var group=player.rivals.Where(a=>a&&!a.Fallen).ToArray();
    if(i%100==0)Debug.Log($"CROWD {i} hp {player.Health} "+string.Join(" ",group.Select(a=>$"{a.State}/{a.Throws}/{a.Position}")));
    foreach(var a in group)foreach(var b in group)
     if(a!=b)gap=Mathf.Min(gap,Vector3.Distance(a.Position,b.Position));
    if(group.Length!=player.valleyPopulation||group.Any(a=>a.Throws<1))continue;
    if(!Require(player.Health>0&&player.Health<100&&gap>=.49f,
      $"Crowd {group.Length} gap {gap:F3} hp {player.Health} actions "+string.Join("/",group.Select(a=>a.Throws))))yield break;
    var centre=player.transform.position;
    CaptureAt($"crowd-{group.Length}.png",centre+new Vector3(1,14,-4),centre,68);
    if(!three){
     three=true;
     player.valleyPopulation=4;
     player.BeginCrowd();
     continue;
    }
    var summary=group[0].Survey(folder);
    Debug.Log(summary);
    if(!Require(summary.Contains("success"),summary))yield break;
    File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+string.Join("\n",passed));Exit(0);yield break;
   }
   Require(false,"Crowd timeout");
  }
  IEnumerator GroupReview(){
   Time.timeScale=1;
   player.valleyPopulation=2;
   player.GetComponent<ValleyYunmi>().ThirdPerson=true;
   bool split=false;
   bool close=Environment.GetCommandLineArgs().Contains("--close-pair");
   if(close)player.StartPairReview();
   bool aligned=false;
   BoxCollider wall=null;
   float gap=100,clearance=100;
   int both=0;
   for(int i=0;i<1700;i++){
    player.Encounters(.02f);player.Step(.02f,default);
    yield return new WaitForFixedUpdate();
    var a=player.rivals[0];var b=player.rivals[1];
    if(!a)continue;
    if(i%100==0)Debug.Log($"GROUP {i} {a.Position} {a.State} plans {a.Plans} passed {a.CornersPassed} throws {a.Throws} b {b?.Position} {b?.State} {b?.Plans}/{b?.CornersPassed} {b?.Throws} hp {player.Health}");
    if(close&&!aligned&&b){
     var beside=a.Position+Vector3.right*.91f;
     if(!Require(Physics.Raycast(beside+Vector3.up,Vector3.down,out var ground,2),"Pair ground"))yield break;
     b.Figure.position=ground.point;
     Physics.SyncTransforms();
     aligned=true;
    }
    if(!wall&&(!close||aligned&&b.Running&&b.State==ValleyCharacterDemo.MatchState.Chase)&&a.State==ValleyCharacterDemo.MatchState.Chase&&a.Running){
     var v=player.transform.position-a.Position;v.y=0;
     wall=new GameObject("Review only - route blocker").AddComponent<BoxCollider>();
     wall.size=new Vector3(4.6f,3,.45f);
     wall.transform.SetPositionAndRotation(a.Position+v.normalized*4+Vector3.up,Quaternion.LookRotation(v));
     Physics.SyncTransforms();
    }
    if(wall){
     var pt=a.Position+Vector3.up;
     clearance=Mathf.Min(clearance,Vector3.Distance(wall.ClosestPoint(pt),pt));
    }
    if(!b)continue;
    gap=Mathf.Min(gap,Vector3.Distance(a.Position,b.Position));
    if(close&&!split&&a.CornersPassed>=5&&b.CornersPassed>=5){
     var mid=(a.Position+b.Position)*.5f+Vector3.up;
     CaptureAt("split.png",mid+Vector3.up*4+Vector3.forward*8,mid,50);
     split=true;
    }
    if(a.Throws>0&&b.Throws>0&&player.Health<100&&player.Health>0){
     if(++both<4)continue;
     var centre=(a.Position+b.Position)*.5f+Vector3.up;
     CaptureAt("team.png",centre+(player.transform.position+Vector3.up-centre).normalized*9+Vector3.up*2,centre,50);
     if(!Require(wall&&a.Plans>0&&a.CornersPassed>0&&clearance>.24f&&gap>.49f&&(!close||gap<1.2f&&b.CornersPassed>0),
       $"Group route {a.Plans} plans, {a.CornersPassed} nodes, second {b.CornersPassed}, wall clearance {clearance:F3}, pair gap {gap:F3}, actions {a.Throws}/{b.Throws}, hp {player.Health}"))yield break;
     Destroy(wall.gameObject);
     File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+string.Join("\n",passed));Exit(0);yield break;
    }
   }
   Require(false,"Group timeout");
  }
  IEnumerator MatchReview(){
   Time.timeScale=2;
   int chaseFrames=0,refillFrames=0;
   player.valleyPopulation=1;player.opponentTempo=1.5f;
   bool hurt=false,reloaded=false,rewind=false,chase=false,down=false,again=false;
   int fallTicks=0;float start=0;ValleyCharacterDemo old=null;
   for(int i=0;i<4600;i++){
    player.Encounters(.02f);player.Step(.02f,default);
    yield return new WaitForFixedUpdate();
    var actor=player.rivals[0];
    if(i%100==0)Debug.Log($"MATCH step {i} hp {player.Health} player {player.transform.position} live {player.BattleLive} npc {actor?.Position} state {actor?.State} throws {actor?.Throws} refill {actor?.Swaps}");
    if(!hurt&&player.Health<100){hurt=true;Capture("hurt.png");}
    if(player.Rewinding)rewind=true;
    if(rewind&&player.Health==100)break;
    if(!actor)continue;
    if(old!=actor){
     if(!old&&!down){
      bool route=actor.ReviewTerrain(out var report);
      Debug.Log(report);
      if(!Require(route,report))yield break;
     }
     old=actor;start=Vector3.Distance(actor.Position,player.transform.position);
     if(down)again=true;
    }
    if(actor.Fallen){
     if(++fallTicks==55)CaptureAt("fallen.png",actor.Pelvis.position+Vector3.up*2.7f+Vector3.right*2,actor.Pelvis.position,55);
     down=true;continue;
    }
    if(!down&&actor.MatchProp){
     bool movement=actor.State==ValleyCharacterDemo.MatchState.Chase&&actor.Running&&chaseFrames<18;
     bool exchange=actor.State==ValleyCharacterDemo.MatchState.Refill&&refillFrames<36;
     if(movement||exchange){
      var pos=actor.Position+Vector3.up*1.07f;
      var eye=pos+actor.Figure.forward*2.8f+actor.Figure.right*2.0f+Vector3.up*.27f;
      CaptureAt(movement?$"track-{chaseFrames++}.png":$"exchange-{refillFrames++}.png",eye,pos,42);
      yield return null;
     }
    }
    if(!chase&&start-Vector3.Distance(actor.Position,player.transform.position)>1&&actor.MatchProp){
     chase=true;
     var focus=actor.Position+Vector3.up*1.1f;
     CaptureAt("chase.png",focus+actor.Figure.forward*3+actor.Figure.right*1.5f,focus,45);
    }
    if(!reloaded&&actor.Swaps>0){
     reloaded=true;
     var focus=actor.Position+Vector3.up*1.1f;
     CaptureAt("swap.png",focus+actor.Figure.forward*3+actor.Figure.right*1.5f,focus,45);
    }
    if(reloaded&&!down&&i%10==0){
     var delta=actor.Position+Vector3.up-player.GameCentre;
     player.Equipment.SpawnProjectile(0,player.GameCentre+delta.normalized*.65f,delta.normalized*36,.004f,1,false);
    }
   }
   if(!Require(chaseFrames>4&&refillFrames>6,$"Patrol poses chase {chaseFrames} refill {refillFrames}"))yield break;
   bool respawned=player.Health==100&&rewind;
   if(respawned){
    var avatar=player.GetComponent<ValleyYunmi>();
    avatar.ThirdPerson=true;
    Time.timeScale=1;
    player.Step(.02f,new ValleyPlayer.Controls{hand=true});
    yield return Frames(35,default);
    int running=0;
    var najin=player.GetComponent<ValleyNajin>();
    if(!najin)najin=FindAnyObjectByType<ValleyNajin>();
    if(!Require(najin!=null,"Najin present"))yield break;
    najin.ReviewStepSeconds=.02f;
    for(int i=0;i<52;i++){
     player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up,run=true});
     yield return null;

     if(najin&&najin.Pose=="run")running++;
     if(i>=18&&i<42){
      var centre=player.transform.position+Vector3.up*.74f;
      CaptureAt($"run-{i}.png",centre+player.transform.right*2.6f+player.transform.forward*.85f,centre,41);
     }
    }
    if(!Require(running>=34,$"Najin running samples {running}"))yield break;
    for(int i=0;i<55;i++){
     player.Step(.02f,new ValleyPlayer.Controls{z=i==0||i==29,move=i<27?Vector2.up:Vector2.zero});
     yield return null;
     if(i%3==0){
      var centre=player.transform.position+Vector3.up*.74f;
      CaptureAt($"low-{i}.png",centre+player.transform.right*2.8f+player.transform.forward*.7f,centre,41);
     }
     if(i==24&&!Require(player.Prone,"Running to prone"))yield break;
    }
    float depth=0,pads=0,weaponPads=0;
    int bent=0;
    for(int i=0;i<144;i++){
     player.Step(.02f,new ValleyPlayer.Controls{crouch=i<120,move=i<46?Vector2.up:i<88?Vector2.left:Vector2.down,
      slot=i==34?3:i==82?2:0});
     yield return null;
     if(najin.Pose=="crouch_walk")bent++;
     var l=player.hands.CurrentLeft;var r=player.hands.CurrentRight;
     if(l.JointOverlap()>.001f||r.JointOverlap()>.001f)
      Debug.Log($"JOINT {i} female {player.hands.FemaleWeaponHands} left {l.JointOverlap()} right {r.JointOverlap()}");
     weaponPads=Mathf.Max(weaponPads,Mathf.Max(player.hands.WeaponLeft.PadOverlap(),player.hands.WeaponRight.PadOverlap()));
     depth=Mathf.Max(depth,Mathf.Max(l.JointOverlap(),r.JointOverlap()));
     pads=Mathf.Max(pads,Mathf.Max(l.PadOverlap(),r.PadOverlap()));
     if(i%6==0){
      var focus=player.transform.position+Vector3.up*.67f;
      CaptureAt($"duck-{i}.png",focus+player.transform.right*2.3f+player.transform.forward*1.35f,focus,42);
     }
    }
    if(!Require(bent>75&&weaponPads<.001f&&pads<.001f&&depth<.001f,$"Bent {bent} of 144, weapon pad {weaponPads*1000:F3} mm, pad {pads*1000:F3} mm, joint {depth*1000:F3} mm"))yield break;
    najin.ReviewStepSeconds=null;
    if(!Require(!player.Prone,"Return to standing"))yield break;
   }
   if(!Require(chase&&hurt&&reloaded&&down&&again&&respawned,
    $"chase {chase} hurt {hurt} swap {reloaded} down {down} new rival {again} rewind {rewind} respawn {respawned}"))yield break;
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+string.Join("\n",passed));Exit(0);
  }
  IEnumerator Check(){
   Directory.CreateDirectory(folder);
#if UNITY_EDITOR
   // Only force shaders to finish synchronously for deterministic still captures.
   if(!Environment.GetCommandLineArgs().Contains("--traverse"))
    UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
   yield return null;yield return null;
   foreach(int hz in new[]{30,60,120}){
    var palm=Quaternion.identity;float peak=0,error=0;
    for(int n=-hz;n<=hz;n++){
     var next=ValleyHands.PalmFrame(palm,Vector3.forward,new Vector3(0,-n/(float)hz,1),1f/hz);
     peak=Mathf.Max(peak,Quaternion.Angle(palm,next));
     error=Mathf.Max(error,Vector3.Angle(next*Vector3.forward,Vector3.forward));
     palm=next;
    }
    if(!Require(peak<=420f/hz+.05f&&error<.05f&&Vector3.Dot(palm*Vector3.up,Vector3.down)>.999f,$"Palm pole crossing at {hz} Hz, max {peak:F2} degrees/frame"))yield break;
   }
   foreach(float ratio in new[]{4f/3,16f/9,16f/10,21f/9,32f/9}){
    var viewport=new Rect(23,47,ratio*720,720);
    var drift=new Vector2(.0035f,-.001f);
    var startMarker=ValleyTape.MarkerBounds(viewport,drift,0,false);
    var midpoint=ValleyTape.MarkerBounds(viewport,drift,.5f,false);
    var focused=ValleyTape.MarkerBounds(viewport,drift,1,false);
    var third=ValleyTape.MarkerBounds(viewport,drift,1,true);
    if(!Require(Vector2.Distance(focused.center,viewport.center)<.01f&&
        Vector2.Distance(third.center,startMarker.center)<.01f&&
        startMarker.width>midpoint.width&&midpoint.width>focused.width&&
        Vector2.Distance(midpoint.center,(startMarker.center+viewport.center)*.5f)<.01f,
        $"HUD focus alignment in offset viewport {ratio:F3}"))yield break;
   }
   var turn=ValleyGait.Carry(0);
   if(!Require(turn.z>.7f&&ValleyGait.Carry(.5f).z<-.7f&&(ValleyGait.Carry(.99999f)-turn).magnitude<.001f,"Blender carry roll reverses and loops continuously"))yield break;
   player=FindAnyObjectByType<ValleyPlayer>();
   if(Environment.GetCommandLineArgs().Contains("--floor-review")){
    player.StartValley(false);
    var view=player.StrategicView;
    view.ManualClock=true;
    if(!Require(view.Select("SW HQ"),"strategic HQ"))yield break;
    view.Advance(6);view.Advance(1);view.Advance(4);
    var flag=view.MarkerFor("C");
    player.Warp(flag,0);
    view.Advance(7.5f);
    var score=view.Score("C");
    if(!Require(Mathf.Abs(score.balance-.5f)<.01f,"capture half in 7.5 seconds"))yield break;
    var guard=player.Facilities.CreateAnimationDemo();
    guard.BeginPatrol(flag,false,player.transform,1);guard.ArmForMatch();guard.enabled=false;
    player.rivals[0]=guard;
    view.Advance(15);
    if(!Require(score.contested&&Mathf.Abs(score.balance-.5f)<.01f,"rival contests"))yield break;
    player.Warp(view.MarkerFor("D"),0);
    view.Advance(22.5f);
    if(!Require(score.owner==-1&&!score.contested,"rival takes C"))yield break;
    player.rivals[0]=null;guard.gameObject.SetActive(false);Destroy(guard.gameObject);
   }else player.PlayTape(false);
   player.enabled=false;
   if(Environment.GetCommandLineArgs().Contains("--patrol-review")){yield return PatrolReview();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--valley-stride-review")){yield return StrideReview();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--valley-course-review")){yield return CourseReview();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--glove-review")){yield return GloveReview();yield break;}
#if UNITY_EDITOR
   if(Environment.GetCommandLineArgs().Contains("--exchange-review")){yield return TransferReview();yield break;}
#endif
   if(Environment.GetCommandLineArgs().Contains("--floor-review")){yield return FloorReview();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--field-review")){yield return FieldReview();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--traverse")){yield return Traverse();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--live-chase")){yield return LiveChase();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--valley-crowd-review")){yield return CrowdReview();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--valley-group-review")){yield return GroupReview();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--valley-match-review")){yield return MatchReview();yield break;}
   var road=ValleyManifest.Point(player.world.Map.spawn);player.Warp(road,180,0);
   player.Step(.02f,new ValleyPlayer.Controls{slot=3});yield return Frames(95,default);
   var gear=player.Equipment;
   if(!Require(gear.Selected==3&&gear.AmmoKind=="marble"&&gear.Ammo==20&&gear.Total==60,"SMG starts with three fully filled twenty-marble magazines"))yield break;
   if(!Require(LoadedShells()==20,"All twenty loaded rounds have separate spherical glass shells"))yield break;
   var shells=gear.Magazine.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Marble glass shell").ToArray();
   if(!Require(shells.All(r=>r.sharedMaterial.GetInt("_Kind")==53&&r.sharedMaterial.renderQueue==2990&&r.sharedMaterial.shader.isSupported),"Imported shells use the supported transparent marble material"))yield break;
   var bounds=shells[0].GetComponent<MeshFilter>().sharedMesh.bounds;
   if(!Require(Mathf.Abs(bounds.size.x-.016f)<.0003f&&Mathf.Abs(bounds.size.y-.016f)<.0001f&&Mathf.Abs(bounds.size.z-.016f)<.0003f,"The loaded shell is spherical rather than a miniature car"))yield break;
   var preview=gear.Assets.NewPart(gear.Assets.Data.carIds[0],null,"Diecast scale review",true);
   var length=preview.GetComponent<MeshFilter>().sharedMesh.bounds.size.z;
   if(!Require(length>.075f&&length<.081f,"World diecast body length "+length))yield break;
   preview.position=player.transform.position+Vector3.up*8;
   CaptureAt("00-wagon.png",preview.position+new Vector3(.087f,.042f,.075f),preview.position,45);
   Destroy(preview.gameObject);
   bool GlassSize(){
    var glass=gear.Magazine.GetComponentsInChildren<Transform>().Where(t=>t.name=="Marble glass shell").ToArray();
    if(glass.Length!=20)return false;
    for(int j=0;j<glass.Length;j++){
     if((glass[j].lossyScale-Vector3.one).sqrMagnitude>.00001f)return false;
     for(int k=0;k<j;k++)if(Vector3.Distance(glass[j].position,glass[k].position)<.01596f)return false;
    }
    return true;
   }
   if(!Require(GlassSize(),"20 display marbles measure 16 mm without mutual overlap"))yield break;
   Capture("01-smg-ready.png");
   var avatar=player.GetComponent<ValleyYunmi>();
   var inspectionBody=player.GetComponent<ValleyNajin>();
   if(!Require(inspectionBody,"Najin body for magazine display"))yield break;
   var viewScale=gear.PresentationRoot.localScale;
   IEnumerator ShowBody(int frames){
    // This suite steps a disabled player. Pair each LateUpdate fit with
    // the restoration normally performed in ValleyPlayer.Update, including
    // rendered frames which contain no physics tick.
    avatar.ThirdPerson=true;
    for(int i=0;i<frames;i++){
     inspectionBody.RestoreDisplay();
     player.Step(.02f,default);
     yield return new WaitForEndOfFrame();
    }
   }
   bool CheckDisplay(string tag,bool third){
    float factor=third?inspectionBody.DisplayFactor:1;
    var scale=gear.PresentationRoot.localScale;
    return Require(gear.Visible&&(!third||inspectionBody.ExternalBodyFrame&&factor<.999f)&&
     (scale-viewScale*factor).sqrMagnitude<1e-8f,
     $"Magazine display {tag} scale={scale.x:F4} base={viewScale.x:F4} factor={factor:F4}");
   }
   yield return ShowBody(4);
   if(!CheckDisplay("full",true))yield break;
   CaptureMagazine("02-full-magazine.png");
   avatar.ThirdPerson=false;inspectionBody.RestoreDisplay();yield return Frames(4,default);
   if(!CheckDisplay("return",false))yield break;
   var before=gear.Shots;
   yield return Frames(35,new ValleyPlayer.Controls{trigger=true,triggerHeld=true});
   yield return Frames(16,default);
   var fired=gear.Shots-before;var rounds=FindObjectsByType<ValleyToyCar>().Where(p=>p.IsMarble).ToArray();
   if(!Require(fired>=3&&gear.Ammo==20-fired&&rounds.Length==fired,"A live SMG burst consumes and launches one marble per shot"))yield break;
   const float expectedRadius=.008f;
   if(!Require(Mathf.Abs(bounds.extents.x-expectedRadius)<.00001f&&
      Mathf.Abs(gear.Assets.Data.marbleRadius-bounds.extents.x)<.00001f,"Physical radius matches the 16 mm glass shell"))yield break;
   Debug.Log("World scale check "+expectedRadius+" observed "+rounds[0].CollisionRadius);
   if(!Require(rounds.All(r=>r.transform.Find("Marble glass shell")&&Mathf.Abs(r.CollisionRadius-expectedRadius)<.00001f&&
         Mathf.Abs(r.transform.Find("Marble glass shell").lossyScale.x*bounds.size.x-.016f)<.0001f),"Every launched round retains its glass shell and spherical collision radius"))yield break;
   if(!Require(LoadedShells()==gear.Ammo,"The visible magazine loses exactly the rounds that were fired"))yield break;
   if(!Require(Vector3.Dot(gear.LastLaunch,gear.LastRailHeading)>.999f&&Vector3.Distance(rounds.Last().transform.position,gear.LastMuzzle)>.01f,"Marbles travel out of the actual orange feed rail"))yield break;
   CaptureMagazine("03-partial-magazine.png");
   player.SetAnimationDemo(false,false);
   var partner30=player.SetAnimationDemo(true,true);
   player.Warp(partner30.Position-Vector3.forward*2.4f,0,0);
   yield return Frames(8,default);
   var total=gear.Total;var untouched=gear.Ammo;
   int visibleFrames=0,least=20,most=0;
   bool refillView=false,exchangeView=false;
   var exchanged=new PatrolAttachment();
   using(var trayProbe=new PatrolTrayProbe()){
   for(int i=0;i<350&&partner30.RefillCycles==0;i++){
    yield return Frames(1,default);
    var refill=partner30.RefillVisual;
    if(!refill||!refill.gameObject.activeInHierarchy)continue;
    if(partner30.DisplayCar&&partner30.DisplayCar.gameObject.activeInHierarchy){
     Require(false,"Patrol presents the car before putting the case away");yield break;
    }
    if(!refill.parent||refill.parent.name!="handL"||Vector3.Distance(refill.localPosition,new Vector3(0,-.051f,.0261f))>.0001f||
       Quaternion.Angle(refill.localRotation,Quaternion.Euler(0,-10,15))>.1f||Vector3.Distance(refill.localScale,Vector3.one)>.0001f){
     Require(false,"Refill socket detached");yield break;
    }
    if(!trayProbe.Sample(refill)){Require(false,"Incomplete refill tray or articulated glove surface");yield break;}
    if(visibleFrames%4==0){
     int seen=refill.GetComponentsInChildren<Transform>().Count(t=>t.name=="Marble glass shell");
     least=Math.Min(least,seen);most=Math.Max(most,seen);
    }
    if(++visibleFrames==32){
     var glass=refill.GetComponentsInChildren<MeshFilter>().Where(p=>p.name=="Marble glass shell"&&p.sharedMesh)
      .Select(p=>p.transform.TransformVector(Vector3.right*p.sharedMesh.bounds.size.x).magnitude*1000).ToArray();
     Debug.Log($"PATROL REFILL scale={refill.lossyScale:F4} shells={glass.Length} diameterMm={glass.DefaultIfEmpty(-1).Min():F3}..{glass.DefaultIfEmpty(-1).Max():F3}");
     refillView=PatrolView("11-refill.png",partner30,refill,
      partner30.Figure.forward*.24f-partner30.Figure.right*.18f+Vector3.up*.39f,46);
    }
   }
   trayProbe.Report();
   }
   if(!Require(visibleFrames>=15&&partner30.RefillVisual&&!partner30.RefillVisual.gameObject.activeSelf,$"NPC glass refill tracked and released over {visibleFrames} samples"))yield break;
   if(!Require(least==12&&most==20,$"NPC cosmetic count {least} to {most}"))yield break;
   int shown=0;
   bool exclusive=true;
   for(int frame=0;frame<220;frame++){
    yield return Frames(1,default);
    var diecast=partner30.DisplayCar;
    if(!diecast||!diecast.gameObject.activeSelf){
     if(shown>0)break;
     continue;
    }
    exchanged.Measure(diecast,partner30.RefillVisual);
    exclusive&=!partner30.RefillVisual.gameObject.activeSelf&&diecast.parent&&diecast.parent.name=="handR";
    if(++shown==22)exchangeView=PatrolView("12-exchange.png",partner30,diecast,
     partner30.Figure.forward*.52f+Vector3.up*.26f+partner30.Figure.right*.25f,50);
   }
   if(!Require(exclusive&&shown>=22&&!partner30.DisplayCar.gameObject.activeSelf,$"Case to diecast exchange on separate hands over {shown} samples"))yield break;
   if(!Require(exchanged.Report("exchange",shown),"Patrol car true to size throughout the refill exchange"))yield break;
   player.SetAnimationDemo(false,false);
   if(!Require(partner30.RefillCycles==1&&gear.Total==total&&gear.Ammo==untouched&&!gear.Busy,"Autonomous case cycle leaves player inventory and action untouched"))yield break;
   player.Warp(road,180,0);
   player.Step(.02f,new ValleyPlayer.Controls{reload=true});
   yield return Frames(170,default);
   if(!Require(gear.Ammo==20&&gear.Total==total&&LoadedShells()==20,"Reload inserts a full glass-marble magazine and saves the partial one"))yield break;
   for(int wait=0;gear.Busy&&wait<120;wait++)yield return Frames(1,default);
   if(!Require(!gear.Busy,"Previous motion completed before inspection"))yield break;
   player.Step(.02f,new ValleyPlayer.Controls{inspect=true});
   for(int wait=0;!gear.InspectionMotor&&wait<240;wait++)yield return Frames(1,default);
   yield return Frames(5,default);
   if(!Require(gear.InspectionMotor&&LoadedShells()==20,"Inspection keeps all marbles visible in the detached magazine"))yield break;
   if(!Require(GlassSize(),"Detached glass display keeps 16 mm diameter and spacing"))yield break;
   var leftGap=Vector3.Distance(player.hands.WeaponLeft.PalmContact,gear.SupportHand.Value.Point);
   var rightGap=Vector3.Distance(player.hands.WeaponRight.PalmContact,gear.MainHand.Point);
   if(!Require(leftGap<.01f&&rightGap<.01f,"Inspection palm offsets (m) "+leftGap+" / "+rightGap))yield break;
   float padDepth=0,glassClearance=float.MaxValue;
   var shellsInView=gear.Magazine.GetComponentsInChildren<Transform>().Where(t=>t.name=="Marble glass shell").ToArray();
   for(int i=0;i<12;i++){
    leftGap=Mathf.Max(leftGap,Vector3.Distance(player.hands.WeaponLeft.PalmContact,gear.SupportHand.Value.Point));
    rightGap=Mathf.Max(rightGap,Vector3.Distance(player.hands.WeaponRight.PalmContact,gear.MainHand.Point));
    foreach(var shell in shellsInView)
     for(int finger=0;finger<5;finger++)
      glassClearance=Mathf.Min(glassClearance,Vector3.Distance(player.hands.WeaponLeft.DigitPad(finger),shell.position)-.008f-.0055f);
    padDepth=Mathf.Max(padDepth,Mathf.Max(player.hands.WeaponLeft.PadOverlap(),player.hands.WeaponRight.PadOverlap()));
    yield return Frames(1,default);
   }
   if(!Require(leftGap<.01f&&rightGap<.01f,$"Peak inspection contact error over 12 frames (mm) {leftGap*1000:F3} / {rightGap*1000:F3}"))yield break;
   if(!Require(padDepth<.001f,$"Finger pad overlap over 12 inspection frames {padDepth*1000:F2} mm"))yield break;
   yield return null;
   var points=gear.Magazine.GetComponentsInChildren<Transform>().Where(t=>t.name=="Marble glass shell")
    .Select(t=>player.view.WorldToViewportPoint(t.position)).ToArray();
   Debug.Log("Glass framing "+points.First()+" through "+points.Last());
   Capture("04-inspection.png");
   if(!CheckArms("inspection"))yield break;
   if(!Require(points.Length==20&&points.All(v=>v.z>0&&v.x>.03f&&v.x<.97f&&v.y>.03f&&v.y<.97f),"20 glass centres framed during first-person inspection"))yield break;
   if(!Require(glassClearance>=0,$"Inspection glass to left pad margin {glassClearance*1000:F2} mm"))yield break;
   yield return ShowBody(2);
   // Retain both views of this exact pose if the geometry check fails.
   var portrait=player.transform.position+Vector3.up*1.08f;
   CaptureAt("17-najin-side.png",portrait+player.transform.right*.91f+player.transform.forward*.56f+Vector3.up*.12f,portrait+player.transform.forward*.18f,54);
   CaptureAt("17-najin-other.png",portrait-player.transform.right*.91f+player.transform.forward*.56f+Vector3.up*.12f,portrait+player.transform.forward*.18f,54);
   if(!CheckDisplay("inspection",true)||!CheckArms("third person"))yield break;
   CaptureMagazine("05-inspected-glass.png");
   avatar.ThirdPerson=false;inspectionBody.RestoreDisplay();yield return Frames(115,default);
   if(!CheckDisplay("reseated",false))yield break;
   if(!Require(!gear.Busy,"Inspection reseats the filled magazine"))yield break;
   // Sphere sweep catches an edge that its centre ray passes outside.
   var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Marble grazing contact test";
   wall.transform.position=road+Vector3.right*5+Vector3.up*4;wall.transform.localScale=new Vector3(.15f,.8f,.05f);
   Physics.SyncTransforms();
   var start=wall.transform.position+Vector3.right*.085f-Vector3.forward*1.5f;
   // Run the previous 10 mm offset as a near miss, then a 4 mm offset
   // as a genuine grazing hit. Neither centre ray touches the wall.
   var nearMiss=gear.SpawnMarble(0,start,Vector3.forward*12,.0056f,1);
   yield return Frames(12,default);
   if(!Require(nearMiss&&nearMiss.Velocity.z>10&&nearMiss.transform.position.z>wall.transform.position.z,
      "The 8 mm sphere clears an edge at 10 mm offset"))yield break;
   var grazing=gear.SpawnMarble(0,start-Vector3.right*.006f,Vector3.forward*12,.0056f,1);
   yield return Frames(12,default);
   if(!Require(grazing&&grazing.Velocity.magnitude<10,"Spherical sweep detects grazing contact beyond the centre ray"))yield break;
   Destroy(wall);
   var platform=GameObject.CreatePrimitive(PrimitiveType.Cube);platform.name="Marble floor clearance test";
   platform.transform.position=road+Vector3.right*5+Vector3.up*2;platform.transform.localScale=new Vector3(2,.1f,2);
   Physics.SyncTransforms();var top=platform.GetComponent<Collider>().bounds.max.y;
   var at=platform.transform.position;at.y=top+.08f;var resting=gear.SpawnMarble(1,at,Vector3.down*.3f,.0056f,1);
   yield return Frames(30,default);
   if(!Require(resting.AtRest&&Mathf.Abs(resting.transform.position.y-top-resting.CollisionRadius-.001f)<.004f,"A stopped marble rests on its radius above the floor"))yield break;
   CaptureProjectile("06-landed-marble.png",resting.transform.position,resting.CollisionRadius);
   if(!ReviewLighting(resting.transform,resting.CollisionRadius))yield break;
   Destroy(platform);
   foreach(var slot in new[]{1,2}){
    player.Step(.02f,new ValleyPlayer.Controls{slot=slot});yield return Frames(100,default);
    before=gear.Shots;yield return Frames(1,new ValleyPlayer.Controls{trigger=true,triggerHeld=true});yield return Frames(35,default);
    if(!Require(gear.AmmoKind=="minicar"&&gear.Shots==before+1&&FindObjectsByType<ValleyToyCar>().Any(p=>!p.IsMarble),"Weapon "+slot+" retains its original miniature-car projectile"))yield break;
   }
   player.Step(.02f,new ValleyPlayer.Controls{aim=true});yield return Frames(30,default);
   Capture("07-view.png");
   if(!Require(gear.Aim>.8f,"View transition completes"))yield break;
   player.Step(.02f,new ValleyPlayer.Controls{aim=true});yield return Frames(30,new ValleyPlayer.Controls{move=Vector2.up});
   Capture("08-walk.png");
   player.Step(.02f,new ValleyPlayer.Controls{slot=5});yield return Frames(110,default);
   if(!Require(gear.FlagSelected&&gear.Visible,"Flag case visible for carry review"))yield break;
   // The breathing phase advances throughout this un-aimed carry test.
   // Measure residual gait at the current phase, not against a frozen breath.
   // Keep lag, recoil and wrist offsets, and separately bound the visible step.
   Quaternion CarryTurn()=>Quaternion.Inverse(Quaternion.Euler(gear.motion.BreathAngles))*gear.WeaponRoot.localRotation;
   var rawRest=gear.WeaponRoot.localRotation;
   var rest=CarryTurn();
   float swing=0,visibleSwing=0;
   for(int tick=0;tick<35;tick++){
    yield return Frames(1,new ValleyPlayer.Controls{move=Vector2.up});
    swing=Mathf.Max(swing,CarryAngle(rest,CarryTurn()));
    visibleSwing=Mathf.Max(visibleSwing,CarryAngle(rawRest,gear.WeaponRoot.localRotation));
   }
   Capture("08-flag-walk.png");
   yield return Frames(40,default);
   float residue=CarryAngle(rest,CarryTurn());
   float driftSwing=CarryAngle(rawRest,gear.WeaponRoot.localRotation);
   if(!Require(gear.motion.slot==5&&swing>.15f&&swing<2&&visibleSwing<2&&residue<.06f,
       $"Flag walk peak {swing:F3} visible={visibleSwing:F3} restResidual={residue:F4} idleDrift={driftSwing:F4} degrees"))yield break;
   // Avoid the near-identity cut-off in Quaternion.Angle on small crawl turns.
   float CarryAngle(Quaternion a,Quaternion b){
    var q=Quaternion.Inverse(a)*b;
    return 2*Mathf.Rad2Deg*Mathf.Atan2(new Vector3(q.x,q.y,q.z).magnitude,Mathf.Abs(q.w));
   }
   player.Warp(road,180,0);
   yield return Frames(10,default);
   float runPeak=0,crawlPeak=0,stepPeak=0,runMetres=0,crawlMetres=0;
   float wristLevel=100,mouthLevel=100,maxTread=0,maxFold=0,handStep=0;
   int treadCount=0,launchCount=0,fastest=-1;
   Vector3 lastWrist=default;
   for(int tick=0;tick<115;tick++){
    var previousPosition=player.transform.position;
    var previousTurn=gear.WeaponRoot.localRotation;
    yield return Frames(1,new ValleyPlayer.Controls{move=tick<88?Vector2.up:Vector2.zero,run=tick<19,z=tick==19||tick==88});
    float angle=CarryAngle(rest,CarryTurn());
    var travel=Vector3.ProjectOnPlane(player.transform.position-previousPosition,Vector3.up).magnitude;
    if(tick<19)runMetres+=travel;
    if(tick>=41&&tick<88)crawlMetres+=travel;
    float change=CarryAngle(previousTurn,gear.WeaponRoot.localRotation);
    if(change>stepPeak){fastest=tick;stepPeak=change;}
    maxTread=Mathf.Max(maxTread,gear.TreadAngle);
    maxFold=Mathf.Max(maxFold,Mathf.Abs(gear.ReviewTuck.x));
    var gripWorld=gear.MainHand.Point;
    var local=player.view.transform.InverseTransformPoint(gripWorld);
    if(tick>0)handStep=Mathf.Max(handStep,Vector3.Distance(local,lastWrist));
    lastWrist=local;
    if(player.Prone&&player.CrawlCamera>.45f){
     if(player.CrawlGround(gripWorld,out var bed,out var up)){
      wristLevel=Mathf.Min(wristLevel,Vector3.Dot(up,gripWorld-bed));
      treadCount++;
     }
     var lip=gear.CarryEnd;
     if(player.CrawlGround(lip,out bed,out up)){
      mouthLevel=Mathf.Min(mouthLevel,Vector3.Dot(up,lip-bed));
      launchCount++;
     }
    }
    if(tick<19)runPeak=Mathf.Max(runPeak,angle);
    if(tick>=41&&tick<88)crawlPeak=Mathf.Max(crawlPeak,angle);
    if(tick==16)Capture("14-flag-run.png");
    if(tick is 46 or 53 or 61 or 83 or 90)Capture($"14-flag-transition-{tick}.png");
    if(tick==70){
     if(!Require(player.Prone,"Flag carry reaches prone state"))yield break;
     Capture("15-flag-crawl.png");
    }
   }
   Debug.Log($"FLAG CARRY samples={treadCount}/{launchCount} wristMm={wristLevel*1000:F2} lipMm={mouthLevel*1000:F2} maxStepMm={handStep*1000:F2} fastest={fastest} slope={maxTread:F3} fold={maxFold:F3}");
   if(!Require(runMetres>1&&crawlMetres>.4f,$"Flag displacement run {runMetres:F3} m, crawl {crawlMetres:F3} m"))yield break;
   if(!Require(!player.Prone&&runPeak>.15f&&crawlPeak>.02f&&crawlPeak<runPeak*.55f&&stepPeak<1.5f&&
      CarryAngle(rest,CarryTurn())<.06f,$"Flag run {runPeak:F3}, crawl {crawlPeak:F3}, peak step {stepPeak:F3} degrees, return error {CarryAngle(rest,CarryTurn()):F4}"))yield break;
   player.Step(.02f,new ValleyPlayer.Controls{slot=1});yield return Frames(120,default);
   player.Warp(road,180,0);
   var samples=new System.Text.StringBuilder();
   using var stream=new BinaryWriter(File.Create(Path.Combine(folder,"surfaces.bin")));
   void Sample(int from,int to,int tick){
    foreach(bool left in new[]{true,false}){
     var chain=left?player.hands.CurrentLeft:player.hands.CurrentRight;
     var arm=chain.najinArm;
     if(!arm||!arm.isActiveAndEnabled){
      samples.AppendLine($"{from},{to},{tick},{(left?0:1)},0");
      continue;
     }
     var elbow=arm.ViewElbow;
     Vector3 Bind(int i)=>ValleyNajinAssets.Point(ValleyNajinAssets.Data.rig[i].at);
     var axis=elbow.rotation*(2*(Bind(left?23:24)-Bind(left?4:6)));
     var wrist=elbow.position+axis;
     stream.Write(from);stream.Write(to);stream.Write(tick);stream.Write(left?0:1);
     string side=left?"left":"right";
     RecordSurface(stream,arm.transform.Find("Najin arm_"+side).GetComponentInChildren<SkinnedMeshRenderer>(),wrist);
     RecordSurface(stream,arm.transform.Find("Najin sleeve_"+side).GetComponentInChildren<SkinnedMeshRenderer>(),wrist);
     RecordSurface(stream,chain.frame.GetComponentInChildren<SkinnedMeshRenderer>(),wrist);
     var error=Vector3.Distance(wrist,chain.frame.position);
     var bend=Vector3.Angle(axis,chain.frame.forward);
     var pos=player.view.transform.InverseTransformPoint(chain.frame.position);
     samples.AppendLine(FormattableString.Invariant($"{from},{to},{tick},{(left?0:1)},1,{error:R},{bend:R},{pos.x:R},{pos.y:R},{pos.z:R}"));
    }
   }
   foreach(int heldSlot in new[]{1,2,3,5}){
    player.Warp(road,180,0);
    player.Step(.02f,new ValleyPlayer.Controls{slot=heldSlot});
    yield return Frames(135,default);
    if(!Require(gear.Selected==heldSlot&&gear.Visible,$"Carry slot {heldSlot} ready"))yield break;
    float rise=0,sideTravel=0;
    var initialPosition=player.transform.position;
    for(int tick=0;tick<120;tick++){
     var offset=tick<18?Vector2.left:tick<36?Vector2.right:Vector2.zero;
     yield return Frames(1,new ValleyPlayer.Controls{move=offset,jump=tick==38,jumpHeld=tick>=38&&tick<44,
      look=tick<18?new Vector2(.25f,0):tick<36?new Vector2(-.25f,0):Vector2.zero,z=tick==77||tick==103});
     Sample(heldSlot,heldSlot,tick);
     if(tick<36)sideTravel=Mathf.Max(sideTravel,Vector3.ProjectOnPlane(player.transform.position-initialPosition,Vector3.up).magnitude);
     if(tick>=38)rise=Mathf.Max(rise,player.transform.position.y-initialPosition.y);
     if(tick==16||tick==53||tick==94){
      if(!CheckArms($"slot {heldSlot} frame {tick}"))yield break;
      if(tick==94&&!Require(player.Prone,$"Slot {heldSlot} lowered"))yield break;
      Capture($"16-slot-{heldSlot}-{tick}.png");
     }
    }
    if(!Require(!player.Prone&&gear.Visible&&sideTravel>.15f&&rise>.08f,$"Slot {heldSlot} sidestep {sideTravel:F2} m jump {rise:F2} m and recover"))yield break;
   }
   int previousSlot=5;
   foreach(int next in new[]{1,2,3,5,2,1,3,2,5,3,1,5}){
    int ready=0,count=0;
    var heading=player.transform.forward;
    float peakTurn=0;
    for(;count<170&&ready<10;count++){
     float look=(count<9?9.25f:count<18?-9.25f:0)*(previousSlot<next?1:-1);
     player.Step(.02f,new ValleyPlayer.Controls{slot=count==0?next:0,look=new Vector2(look,0)});
     peakTurn=Mathf.Max(peakTurn,Vector3.Angle(heading,player.transform.forward));
     yield return new WaitForFixedUpdate();
     Sample(previousSlot,next,count);
     if(count==(next==5?61:previousSlot==5?39:next==2?3:15)){
      if(!CheckArms($"switch {previousSlot} to {next}"))yield break;
      Capture($"19-{previousSlot}-{next}.png");
     }
     ready=gear.Selected==next&&gear.Visible&&gear.Draw>.99f&&!gear.Busy?ready+1:0;
    }
    if(!Require(peakTurn>170&&Vector3.Angle(heading,player.transform.forward)<1,$"Turn {previousSlot} to {next} peak {peakTurn:F1} degrees and return"))yield break;
    if(!Require(ready==10,$"Transition {previousSlot} to {next} settled in {count} steps"))yield break;
    previousSlot=next;
   }
   stream.Close();
   File.WriteAllText(Path.Combine(folder,"motion.csv"),samples.ToString());
   player.Step(.02f,new ValleyPlayer.Controls{slot=1});yield return Frames(130,default);
   player.Warp(road,180,0);
   player.animationTest=true;
   var npc=player.SetAnimationDemo(true,true);
   if(!Require(npc!=null,"Practice partner present"))yield break;
   // Pick an unobstructed, level approach at the current procedural spawn.
   Vector3 approach=Vector3.forward;
   for(int sector=0;sector<8;sector++){
    var heading=Quaternion.Euler(0,45*sector,0);
    approach=heading*Vector3.forward;
    player.Warp(npc.Position-approach*1.35f,45*sector,0);
    Physics.SyncTransforms();
    for(int i=0;i<16&&npc.Response!=ValleyCharacterDemo.Greeting.Talking;i++)
     yield return Frames(1,default);
    if(npc.Response==ValleyCharacterDemo.Greeting.Talking)break;
    Debug.Log($"Review approach {sector}: delta {npc.Position-player.transform.position}, busy {gear.Busy}, grounded {player.GetComponent<CharacterController>().isGrounded}, battle {player.BattleLive}, response {npc.Response}");
   }
   inspectionBody.RestoreDisplay();
   var handL=player.hands.WeaponLeft;var handR=player.hands.WeaponRight;
   float initialLeft=handL.frame.localScale.y,initialRight=handR.frame.localScale.y;
   exchangeBody=inspectionBody;
   avatar.ThirdPerson=true;
   if(!Require(npc.Response==ValleyCharacterDemo.Greeting.Talking,"Proximity greeting before exchange"))yield break;
   player.Step(.02f,new ValleyPlayer.Controls{freeze=true});
   if(!Require(player.FreezePartner==npc,"Dedicated interaction begins"))yield break;
   var pos=player.transform.position;var partner=npc.Position;
   yield return Frames(32,new ValleyPlayer.Controls{move=Vector2.up,jump=true,range=true});
   if(!Require(Vector3.Distance(pos,player.transform.position)<.01f&&Vector3.Distance(partner,npc.Position)<.01f,"Both positions held without teleport"))yield break;
   var focus=(pos+partner)*.5f+Vector3.up*.98f;
   yield return null;
   if(!Require(Vector3.Dot(npc.Figure.forward,(pos-partner).normalized)>.85f,"Partner turns toward player"))yield break;
   if(!Require(npc.Response==ValleyCharacterDemo.Greeting.Yielding&&npc.DigitCount==8&&npc.FingerOpening>20&&!npc.Answering,"Both-palm reaction on articulated patrol hands"))yield break;
   CaptureAt("09-freeze.png",focus+Vector3.right*3,focus,45);
   yield return Frames(40,default);
   player.Step(.02f,new ValleyPlayer.Controls{freeze=true});
   if(!Require(!player.FreezePartner&&!npc.InExchange,"Release and cooldown"))yield break;
   player.Warp(road,180,0);yield return Frames(210,default);
   player.Warp(npc.Position-approach*1.38f,Quaternion.LookRotation(approach).eulerAngles.y,0);
   for(int sample=0;sample<115;sample++){
    yield return Frames(1,default);
    if(!Require(!player.FreezePartner&&!npc.InExchange&&!npc.Answering,"Proximity alone must not initiate a challenge"))yield break;
   }
   player.Warp(road,180,0);
   if(!Require(!npc.InExchange&&!player.FreezePartner&&npc.Response==ValleyCharacterDemo.Greeting.Patrol,"Warp cancels both roles"))yield break;
   player.Warp(npc.Position-Vector3.forward*2.2f,0,0);
   player.Step(.02f,new ValleyPlayer.Controls{slot=1});yield return Frames(90,default);
   player.Step(.02f,new ValleyPlayer.Controls{inspect=true});
   for(int wait=0;wait<85&&(!npc.DisplayCar||!npc.DisplayCar.gameObject.activeSelf);wait++)yield return Frames(1,default);
   if(!Require(npc.DisplayCar&&npc.DisplayCar.gameObject.activeSelf,"NPC displays its diecast during inspection"))yield break;
   var toy=npc.DisplayCar;
   var inspected=new PatrolAttachment();
   inspected.Measure(toy,npc.RefillVisual);
   float inHand=toy.TransformVector(Vector3.forward*toy.GetComponent<MeshFilter>().sharedMesh.bounds.size.z).magnitude;
   if(!Require(Mathf.Abs(inHand-length)<.0001f,"Hand and world diecast length match "+inHand))yield break;
   var hand=toy.parent;
   var socket=toy.localPosition;
   var toyStart=toy.position;
   for(int frame=0;frame<15;frame++){
    yield return Frames(1,default);
    inspected.Measure(toy,npc.RefillVisual);
    if(!Require(toy.parent==hand&&Vector3.Distance(toy.position,hand.TransformPoint(socket))<.0001f&&
     (toy.lossyScale-Vector3.one).sqrMagnitude<.000001f,"Patrol palm attachment and true scale "+frame))yield break;
   }
   if(!Require(Vector3.Distance(toy.position,toyStart)>.04f,"Display hand moves with the car"))yield break;
   if(!Require(inspected.Report("inspection",16),"Patrol inspection hand retains full-size car"))yield break;
   bool handView=PatrolView("10-patrol-car.png",npc,toy,npc.Figure.forward*.23f+npc.Figure.right*.18f+Vector3.up*.13f,40);
   int rangeViews=0;
   var direction33=(npc.Figure.forward+.35f*npc.Figure.right+.15f*Vector3.up).normalized;
   foreach(int range33 in new[]{3,6,9}){
    if(PatrolView($"20-car-{range33}.png",npc,toy,direction33*range33,50,false))++rangeViews;
   }
   yield return Frames(80,default);
   if(!Require(!toy.gameObject.activeSelf,"Patrol prop hidden after gesture"))yield break;
   Debug.Log($"PATROL VIEWS refill={refillView} exchange={exchangeView} inspect={handView} ranges={rangeViews}/3");
   // Verify the actual third-person hands at the end of a rendered
   // frame, never a partially restored fixed-update pose.
   yield return new WaitForEndOfFrame();
   float rendered=exchangeBody.DisplayFactor;
   float leftSize=handL.frame.localScale.y/initialLeft,rightSize=handR.frame.localScale.y/initialRight;
   bool handScale=exchangeBody.ExternalBodyFrame&&gear.Visible&&gear.Selected==1&&rendered>0&&rendered<1&&
     Mathf.Abs(leftSize-rendered)<.0001f&&Mathf.Abs(rightSize-rendered)<.0001f;
   Debug.Log($"ACTING SCALE id={gear.Selected} requested={rendered:F4} left={leftSize:F5} right={rightSize:F5} activeL={handL.frame.gameObject.activeInHierarchy} activeR={handR.frame.gameObject.activeInHierarchy} pass={handScale}");
   var poses=new[]{"wave","think","splayed","cover_mouth","open_palm","finger_gun","fist","clasp","rest"};
   var poseChecks=new List<(bool ok,string text)>();
   foreach(var side in new[]{handL,handR}){
    foreach(string pose in poses){
     float worst=0,nearest=float.PositiveInfinity;
     int atTick=0,first=-1,second=-1;
     for(int f=1;f<=40;f++){
      side.ActingPose(pose,Mathf.Clamp01(f/15f),.02f);
      worst=Mathf.Max(worst,side.PadOverlap());
      for(int i=0;i<4;i++)for(int j=i+1;j<5;j++){
       float gap=Vector3.Distance(side.DigitPad(i),side.DigitPad(j));
       if(gap>=nearest)continue;
       nearest=gap;atTick=f;first=i;second=j;
      }
     }
     Debug.Log($"ACTING PADS left={side==handL} pose={pose} samples=40 closest={first}/{second} tick={atTick} distanceMm={nearest*1000:F3} overlapMm={worst*1000:F3}");
     poseChecks.Add((worst<.001f,$"Acting {side.frame.name} {pose} pad overlap {worst*1000:F2} mm"));
    }
    side.ActingPose("rest",0,.02f);
   }
   exchangeBody.RestoreDisplay();exchangeBody=null;
   if(!Require(handScale,"Acting hands have one application of the third-person presentation scale"))yield break;
   foreach(var check in poseChecks)if(!Require(check.ok,check.text))yield break;
   File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+passed.Count+" live marble assertions\n"+string.Join("\n",passed));Exit(0);
  }
  float centreLight;
  bool ReviewLighting(Transform marble,float radius){
   var sun=FindObjectsByType<Light>().Where(l=>l.isActiveAndEnabled&&l.type==LightType.Directional)
    .OrderByDescending(l=>l.intensity).FirstOrDefault();
   if(!Require(sun!=null,"Directional light available for glass review"))return false;
   float power=sun.intensity;
   var tint=sun.color;
   var rot=sun.transform.rotation;
   var shell=marble.Find("Marble glass shell").GetComponent<MeshRenderer>();
   bool enabledBefore=shell.enabled;
   float min=1,max=0;
   try{
    foreach(var sample in new[]{("warm",1.3f,new Color(1,.73f,.47f),25f),("shade",.12f,new Color(.52f,.72f,1),54f),("noon",1.8f,Color.white,74f)}){
     sun.intensity=sample.Item2;sun.color=sample.Item3;sun.transform.rotation=Quaternion.Euler(sample.Item4,-135,0);
     string id="13-"+sample.Item1;
     shell.enabled=false;
     CaptureProjectile(id+"-core.png",marble.position,radius);
     float bare=centreLight;
     shell.enabled=true;
     CaptureProjectile(id+".png",marble.position,radius);
     min=Mathf.Min(min,centreLight);max=Mathf.Max(max,centreLight);
     if(!Require(centreLight>.01f&&centreLight<.99f&&Mathf.Abs(centreLight-bare)<.36f,
       $"Glass {sample.Item1} centre luma {centreLight:F4}, bare core {bare:F4}"))return false;
    }
    if(!Require(max-min>.002f,"Glass responds to directional lighting"))return false;
    sun.transform.rotation=Quaternion.LookRotation(new Vector3(5,3,5));
    CaptureProjectile("13-back.png",marble.position,radius);
    if(!Require(centreLight>.005f&&centreLight<.98f,$"Backlight centre {centreLight:F4}"))return false;
    sun.transform.rotation=rot;sun.intensity=power;sun.color=tint;
    var bed=player.world.transform.Find("Forest and riverbanks/Submerged granite");
    var map=player.world.Map;
    var patch=bed?bed.Cast<Transform>().Where(t=>map.RiverAbove(t.position)&&map.WaterLevel(t.position)-t.position.y>1.83f)
     .OrderBy(t=>Mathf.Abs(t.position.z)).FirstOrDefault():null;
    if(!Require(patch!=null,"Submerged granite reference found"))return false;
    var saved=Shader.GetGlobalFloat("_ValleyImmersion");
    var probe=player.Equipment.Assets.NewPart(player.Equipment.Assets.Data.marbleIds[1],null,"Underwater review marble",true).gameObject;
    try{
     probe.transform.rotation=marble.rotation;
     var origin=patch.position;
     float surface=map.WaterLevel(origin);
     var waterShell=probe.transform.Find("Marble glass shell").GetComponent<Renderer>();
     if(!Require(waterShell.sharedMaterial.renderQueue==2993,"World glass draws after river"))return false;
     var properties=new MaterialPropertyBlock();
     foreach(float depth in new[]{.3f,1.2f}){
      var point=new Vector3(origin.x,surface-depth,origin.z);
      probe.transform.position=point;
      ValleyToyCar.UpdateGlass(player,waterShell,properties);
      Shader.SetGlobalFloat("_ValleyImmersion",depth-radius*3);
      CaptureProjectile(depth<1?"13-shallow.png":"13-deep.png",point,radius);
      if(!Require(centreLight>.005f&&centreLight<.98f,$"River glass {depth:F1} m centre {centreLight:F4}"))return false;
     }
     foreach(var (id,depth,range) in new[]{("air",-2*radius,.085f),("line",0f,.085f),("below",2*radius,.085f),
        ("near",.65f,.45f),("middle",.65f,1.5f),("far",.65f,3f),
        ("4p5m",.65f,4.5f),("6m",.65f,6f),("9m",.65f,9f)}){
      var point=new Vector3(origin.x,surface-depth,origin.z);
      var eye=point-Vector3.forward*range;
      if(range<.1f)eye.y=surface+.032f;
      probe.transform.position=point;
      ValleyToyCar.UpdateGlass(player,waterShell,properties);
      Shader.SetGlobalFloat("_ValleyImmersion",Mathf.Max(0,surface-eye.y));
      probe.SetActive(false);
      CaptureAt($"18-{id}-empty.png",eye,point,34);
      var background=centrePixels;
      probe.SetActive(true);
      CaptureAt($"18-{id}.png",eye,point,34);
      float contrast=centrePixels.Zip(background,(a,b)=>Mathf.Abs(a.grayscale-b.grayscale)).Average();
      if(!Require(contrast>.002f,$"Water {id} centre difference {contrast:F4}"))return false;
     }
    }finally{probe.SetActive(false);Destroy(probe);Shader.SetGlobalFloat("_ValleyImmersion",saved);}
    return true;
   }finally{sun.color=tint;sun.intensity=power;sun.transform.rotation=rot;shell.enabled=enabledBefore;}
  }
  void CaptureMagazine(string name){
   var gear=player.Equipment;var center=gear.Magazine.TransformPoint(new Vector3(0,-.51f,0));
   var mag=gear.Magazine;
   var offset=gear.Action=="inspect"?-mag.right*.175f-mag.forward*.09f-mag.up*.095f:-mag.right*.62f+mag.forward*.20f+mag.up*.05f;
   CaptureAt(name,center+offset,center,gear.Action=="inspect"?72:46);
  }
  void CaptureProjectile(string name,Vector3 at,float radius)=>CaptureAt(name,at+new Vector3(radius*5,radius*3,-radius*5),at,34);
  // The refill has a rectangular flat underside in Mascots, id 28. Clip the posed
  // glove triangles to its two long edges. A vertex-only sample misses the
  // thumb crossing the front lip. Both transforms share handL, so use the
  // local matrices to avoid subtracting two large map coordinates.
  sealed class PatrolTrayProbe:IDisposable{
   readonly Mesh bake=new Mesh();
   readonly List<Vector3> points=new();
   readonly List<int> indices=new();
   readonly string[] names={"Mascot 8","Mascot 20","Mascot 21","Mascot 22","Mascot 23"};
   Bounds bottom;
   int samples;
   float peakGap,peakOverlap;
   string deepest="none";
   public void Dispose(){UnityEngine.Object.Destroy(bake);}
   static Matrix4x4 Local(Transform t)=>Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale);
   bool ReadBottom(Transform tray){
    if(!tray.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh||!filter.sharedMesh.isReadable)return false;
    filter.sharedMesh.GetVertices(points);
    if(points.Count==0)return false;
    float floor=points.Min(p=>p.z);
    bottom=new Bounds(points.First(p=>p.z==floor),Vector3.zero);
    foreach(var p in points)if(Mathf.Abs(p.z-floor)<.000001f)bottom.Encapsulate(p);
    return bottom.size.x>.17f&&bottom.size.y>.036f;
   }
   internal bool Sample(Transform tray){
    if(samples==0&&!ReadBottom(tray))return false;
    var inverse=Local(tray).inverse;
    float mm=tray.TransformVector(Vector3.forward).magnitude*1000;
    float low=bottom.min.y,high=bottom.max.y,floor=bottom.min.z;
    float palm=float.NegativeInfinity;
    foreach(string name in names){
     var node=tray.parent.Find(name);
     if(!node||!node.TryGetComponent<SkinnedMeshRenderer>(out var glove)||!glove.enabled||glove.forceRenderingOff||
        !glove.sharedMesh||!glove.sharedMesh.isReadable||glove.sharedMesh.subMeshCount!=1)return false;
     glove.BakeMesh(bake,false);
     bake.GetVertices(points);
     glove.sharedMesh.GetTriangles(indices,0);
     if(points.Count!=glove.sharedMesh.vertexCount||indices.Count==0)return false;
     var toTray=inverse*Local(node);
     float top=float.NegativeInfinity;
     float left=bottom.min.x,right=bottom.max.x;
     for(int i=0;i<points.Count;i++){
      var v=points[i];
      var p=toTray.MultiplyPoint3x4(v);
      if(!float.IsFinite(p.sqrMagnitude))return false;
      points[i]=p;
      // Every glove vertex is inside both short ends. Reject an incomplete
      // sample if the model changes instead of extending the support plane.
      if(p.x<left||p.x>right)return false;
      if(p.y<low||p.y>high)continue;
      top=Mathf.Max(top,p.z);
      if(name==names[0]&&Mathf.Abs(v.x)<.031f)palm=Mathf.Max(palm,p.z);
     }
     for(int i=0;i<indices.Count;i+=3){
      var a=points[indices[i]];var b=points[indices[i+1]];var c=points[indices[i+2]];
      Clip(a,b);Clip(b,c);Clip(c,a);
     }
     void Clip(Vector3 a,Vector3 b){
      if((a.y<low)!=(b.y<low))top=Mathf.Max(top,a.z+(b.z-a.z)*((low-a.y)/(b.y-a.y)));
      if((a.y>high)!=(b.y>high))top=Mathf.Max(top,a.z+(b.z-a.z)*((high-a.y)/(b.y-a.y)));
     }
     float overlap=(top-floor)*mm;
     if(overlap>peakOverlap){peakOverlap=overlap;deepest=name;}
    }
    if(float.IsInfinity(palm)||!float.IsFinite(mm)||mm<=0)return false;
    peakGap=Mathf.Max(peakGap,(floor-palm)*mm);
    samples++;
    return true;
   }
   internal void Report(){
    Debug.Log($"PATROL TRAY samples={samples} baseMm={bottom.size*1000:F3} palmGapMm={peakGap:F4} overlapMm={peakOverlap:F4} deepest={deepest}");
   }
  }
  sealed class PatrolAttachment{
   Transform palm;
   float peakSocket,peakScale,peakSize,lastLength;
   int frames;
   bool linked=true;
   internal void Measure(Transform car,Transform other){
    if(!car||!car.parent||!car.gameObject.activeInHierarchy||!car.TryGetComponent<MeshFilter>(out var part)||!part.sharedMesh){
     linked=false;return;
    }
    if(frames++==0)palm=car.parent;
    linked&=palm&&car.parent==palm&&car.parent.name=="handR"&&(!other||!other.gameObject.activeInHierarchy);
    var socket=car.parent.TransformPoint(new Vector3(0,-.064f,.05f));
    peakSocket=Mathf.Max(peakSocket,Vector3.Distance(socket,car.position));
    peakScale=Mathf.Max(peakScale,(car.lossyScale-Vector3.one).magnitude);
    float authored=part.sharedMesh.bounds.size.z;
    lastLength=car.TransformVector(Vector3.forward*authored).magnitude;
    peakSize=Mathf.Max(peakSize,Mathf.Abs(lastLength-authored));
   }
   internal bool Report(string stage,int expected){
    bool ok=linked&&frames==expected&&frames>0&&peakSocket<.0001f&&peakSize<.0001f&&peakScale<.001f;
    Debug.Log($"PATROL HOLD stage={stage} samples={frames}/{expected} handR={linked} lengthMm={lastLength*1000:F3} sizeErrorMm={peakSize*1000:F4} socketMm={peakSocket*1000:F4} scaleError={peakScale:F6} pass={ok}");
    return ok;
   }
  }
  // Scene colliders catch bad camera positions cheaply. A second render with
  // just the prop hidden also catches scenery without collision and the NPC's
  // own glove. Both frames use the same lens, world and animation sample.
  bool PatrolView(string name,ValleyCharacterDemo actor,Transform prop,Vector3 offset,float fov,bool pair=true){
   var parts=prop.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&!r.forceRenderingOff&&
    r.shadowCastingMode!=ShadowCastingMode.ShadowsOnly).ToArray();
   if(parts.Length==0){Debug.LogWarning($"PATROL TOY view={name} no active renderer");return false;}
   var bounds=parts[0].bounds;
   foreach(var part in parts)bounds.Encapsulate(part.bounds);
   var focus=bounds.center;
   var corners=new Vector3[8];
   for(int i=0;i<8;i++)corners[i]=focus+Vector3.Scale(bounds.extents,
    new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
   Physics.SyncTransforms();
   var hits=new RaycastHit[32];
   bool Clear(Vector3 from,Vector3 to){
    var vector=to-from;
    int count=Physics.RaycastNonAlloc(from,vector.normalized,hits,vector.magnitude-.002f,
     Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    for(int k=0;k<count;k++){
     var tr=hits[k].collider.transform;
     if(!tr.IsChildOf(actor.transform)&&!tr.IsChildOf(player.transform))return false;
    }
    return count<hits.Length;
   }
   const int w=1100,h=825;
   var original=player.view;
   var go=new GameObject("Patrol exchange review lens");
   var view=go.AddComponent<Camera>();
   view.CopyFrom(original);view.enabled=false;view.rect=new Rect(0,0,1,1);
   view.nearClipPlane=.003f;view.aspect=(float)w/h;
   var previous=RenderTexture.active;
   var target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var live=new Texture2D(w,h,TextureFormat.RGBA32,false);
   var bare=new Texture2D(w,h,TextureFormat.RGBA32,false);
   void Read(Texture2D frame){
    RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest{destination=target});
    RenderTexture.active=target;
    frame.ReadPixels(new Rect(0,0,w,h),0,0,false);frame.Apply(false,false);
   }
   bool Find(string file,Vector3 preferred,float angle,Vector3 other,out Vector3 selected){
    selected=Vector3.zero;
    view.fieldOfView=angle;view.ResetProjectionMatrix();
    var flat=Vector3.ProjectOnPlane(preferred,Vector3.up).normalized;
    int draws=0,best=-1,area=0,span=0;
    bool broad=false;
    bool opposite=other.sqrMagnitude>.01f;
    int[] turns={0,35,-35,70,-70,105,-105,140,-140,180};
    byte[] image=null;
    for(int pass=0;pass<turns.Length*2&&draws<4;pass++){
     var horizontal=Quaternion.AngleAxis(turns[pass%turns.Length],Vector3.up)*flat;
     if(opposite&&Vector3.Dot(horizontal,other)>.01f)continue;
     var delta=pass<turns.Length?horizontal*Vector3.ProjectOnPlane(preferred,Vector3.up).magnitude
      +Vector3.up*preferred.y:(horizontal+Vector3.up*1.38f).normalized*preferred.magnitude;
     var eye=focus+delta;
     if(!Clear(focus,eye)||!Clear(eye,focus))continue;
     view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(-delta));
     var lo=Vector2.one;var hi=Vector2.zero;
     bool whole=true;
     foreach(var point in corners){
      var q=view.WorldToViewportPoint(point);
      if(q.z<=view.nearClipPlane||q.x<.02f||q.x>.98f||q.y<.02f||q.y>.98f||!Clear(eye,point)){
       whole=false;break;
      }
      lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);
     }
     if(!whole)continue;
     ++draws;
     try{
      foreach(var part in parts)part.forceRenderingOff=true;
      Read(bare);
     }finally{foreach(var part in parts)part.forceRenderingOff=false;}
     Read(live);
     int x0=Mathf.FloorToInt(w*lo.x),x1=Mathf.CeilToInt(w*hi.x);
     int y0=Mathf.FloorToInt(h*lo.y),y1=Mathf.CeilToInt(h*hi.y);
     var a=live.GetRawTextureData<Color32>();var b=bare.GetRawTextureData<Color32>();
     int changed=0,left=x1,right=x0,bottom=y1,top=y0;
     for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
      var p=a[y*w+x];var q=b[y*w+x];
      if(Math.Abs(p.r-q.r)+Math.Abs(p.g-q.g)+Math.Abs(p.b-q.b)<12)continue;
      ++changed;left=Math.Min(left,x);right=Math.Max(right,x);bottom=Math.Min(bottom,y);top=Math.Max(top,y);
     }
     int box=(x1-x0)*(y1-y0);
     int extent=changed==0?0:Math.Max(right-left,top-bottom)+1;
     // Prefer a broad outline to a thin edge glimpsed behind the wrist.
     bool clear=changed*10>=box&&extent*2>=Math.Max(x1-x0,y1-y0);
     if(!clear&&changed<=best)continue;
     best=changed;area=box;selected=delta;span=extent;broad=clear;
     image=live.EncodeToPNG();
     if(broad)break;
    }
    if(image!=null)File.WriteAllBytes(Path.Combine(folder,file),image);
    else{
     selected=preferred;
     view.transform.SetPositionAndRotation(focus+preferred,Quaternion.LookRotation(-preferred));
     Read(live);File.WriteAllBytes(Path.Combine(folder,file),live.EncodeToPNG());
    }
    bool shown=best>=3&&span>=2;
    Debug.Log($"PATROL TOY view={file} target={focus:F3} cam={focus+selected:F3} range={selected.magnitude:F3} checks={draws} framed={image!=null} visiblePx={best} boxPx={area} spanPx={span} broad={broad} visible={shown}");
    return shown;
   }
   try{
    player.view=view;
    bool found=Find(name,offset,fov,Vector3.zero,out var chosen);
    if(pair){
     var forward=Vector3.ProjectOnPlane(found?chosen:offset,Vector3.up).normalized;
     var reverse=Vector3.up*.13f-forward*.255f;
     found&=Find("opposite-"+name,reverse,44,forward,out _);
    }
    return found;
   }finally{
    player.view=original;RenderTexture.active=previous;
    Destroy(live);Destroy(bare);RenderTexture.ReleaseTemporary(target);Destroy(go);
   }
  }
  void CaptureAt(string name,Vector3 at,Vector3 focus,float fov){
   var original=player.view;var go=new GameObject("Independent marble review camera");var view=go.AddComponent<Camera>();view.CopyFrom(original);view.enabled=false;
   view.transform.SetPositionAndRotation(at,Quaternion.LookRotation(focus-at));view.fieldOfView=fov;view.nearClipPlane=.003f;
   player.view=view;try{Capture(name);}finally{player.view=original;Destroy(go);}
  }
  Color[] centrePixels;
  void Capture(string name){
   var view=player.view;var previous=RenderTexture.active;var rect=view.rect;
   var target=RenderTexture.GetTemporary(1100,825,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var pixels=new Texture2D(1100,825,TextureFormat.RGBA32,false);
   try{view.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest{destination=target});
    RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1100,825),0,0);pixels.Apply();
    if(name.StartsWith("18-"))centrePixels=pixels.GetPixels(547,409,6,6);
    if(name.StartsWith("13-")){
     var patch=pixels.GetPixels(522,384,56,56);
     centreLight=patch.Average(c=>c.grayscale);
    }
    File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());}
   finally{view.rect=rect;RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
  }
  static void Exit(int code){
#if UNITY_EDITOR
   UnityEditor.EditorApplication.Exit(code);
#else
   Application.Quit(code);
#endif
  }
 }
}

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        List<ValleyToyCar> reviewShots;
        internal string RunCourses(string folder){
            bool combat=Environment.GetCommandLineArgs().Contains("--combat-courses");
            if(combat)reviewShots=new List<ValleyToyCar>();
            var fights=new List<string>{"i,j,seconds,longest,shots,damage,hp,chase,attack,refill,search,travel,pursuer,gap,complete"};
            var map=guide.world.Map;
            var b=map.fieldBounds;
            bool endurance=combat||Environment.GetCommandLineArgs().Contains("--endurance");
            var coverage=new List<string>{"i,j,ground,pair,dry,visible"};
            var rows=new List<string>{"i,j,x,y,z,heading,travel,progress,npcTravel,range,searchTicks,attackTicks,nodes"};
            var trace=new List<string>{"i,j,tick,px,pz,nx,nz,state"};
            int runs=0,passed=0;
            bool Ground(Vector3 location,out Vector3 floor){
                floor=default;
                if(!Physics.Raycast(location+Vector3.up*400,Vector3.down,out var hit,800,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.81f)return false;
                floor=hit.point;
                return map.Walkable(floor)&&!map.InRange(floor)&&!map.RiverAbove(floor+Vector3.up*.1f)&&
                   !Physics.CheckCapsule(floor+Vector3.up*.53f,floor+Vector3.up*1.73f,.3f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            }
            for(int i=0;i<7;i++)for(int j=0;j<7;j++){
                int ground=0,pair=0,dryPaths=0,visible=0;
                // A compact shuttle starts toward the other actor and doubles back every 6.88 seconds.
                bool shuttle=endurance&&i==0&&j==6;
                var origin=new Vector3(Mathf.Lerp(b[0],b[1],(i+.5f)/7),0,-Mathf.Lerp(b[2],b[3],(j+.5f)/7));
                for(int k=0;k<96+8*121+16*31*31;k++){
                    float heading=((i+j+k)%8)*45;
                    var dir=Quaternion.Euler(0,heading,0)*Vector3.forward;
                    var start=origin+Quaternion.Euler(0,90*(k/8),0)*Vector3.right*(k/8*7);
                    // Cover diagonals in the same cell when the central cross has no dry route.
                    if(k>=96){
                        int sample=(k-96)/8;
                        start=origin+new Vector3((sample%11-5)*(b[1]-b[0])/77f,0,(sample/11-5)*(b[3]-b[2])/77f);
                    }
                    if(k>=1064){
                        int sample=(k-1064)/16;
                        heading=(k%16)*22.5f;
                        dir=Quaternion.Euler(0,heading,0)*Vector3.forward;
                        start=origin+new Vector3((sample%31-15)*(b[1]-b[0])/217f,0,(sample/31-15)*(b[3]-b[2])/217f);
                    }
                    if(!Ground(start,out var a))continue;
                    ground++;
                    if(!Ground(start+dir*15,out var p)||Mathf.Abs(a.y-p.y)>3)continue;
                    if(!ValleyPlayer.StableFooting(a)||!ValleyPlayer.StableFooting(p)){
                        Debug.Log($"Rejected unstable start {i}/{j} at {a} or {p}");continue;
                    }
                    pair++;bool dry=true;
                    if(shuttle&&(!Ground(start+dir*5,out _)||!Ground(start+dir*10,out _)))continue;
                    var last=p;
                    for(int f=1;f<=6;f++){
                        if(!Ground(start+dir*(15+f*9),out var next)||Mathf.Abs(next.y-last.y)>3){dry=false;break;}
                        last=next;
                    }
                    if(!dry&&!shuttle)continue;
                    if(dry)dryPaths++;
                    guide.Warp(p,heading);
                    body.SetPositionAndRotation(a,Quaternion.LookRotation(dir));
                    Physics.SyncTransforms();
                    if(!CanSee(guide.GameCentre))continue;
                    visible++;
                    path.Clear();retry=stationary=memory=stale=lastDistance=0;bypass=blocked=patrolVelocity=Vector3.zero;
                    if(combat){
                        guide.ResetCourseHealth();
                        guide.Equipment.ClearProjectiles();
                        reviewShots.Clear();
                        UnityEngine.Random.InitState(41000+7*i+j);
                        if(item!=(Rabbit?1:2))EquipToy(Rabbit?1:2);
                        Swaps=Throws=0;
                        stridePressure=alert=runBlend=gait=0;
                        refillPhase=refillDelay=recoverProp=flinch=searchClock=0;
                        tagged=false;
                    }
                    cooldown=combat?(Rabbit?1.6f:1.15f):float.PositiveInfinity;tagPhase=0;remaining=4;CornersPassed=0;afloat=false;buoyancy=0;
                    int lost=0,attacks=0,chain=0,longest=0,chasing=0,reloads=0,ticks=0,damage=0,shots=Throws;
                    float travel=0,npc=0;
                    for(int tick=0;tick<(endurance?3000:500);tick++){
                        var before=guide.transform.position;var old=body.position;
                        int hp=guide.Health;
                        if(combat)guide.CourseVitals();
                        if(shuttle)guide.CourseMove(tick%172,(tick/172)%2==0);
                        else guide.CourseMove(tick%500,endurance&&(tick/500)%2==1);
                        Physics.SyncTransforms();
                        lastPlan=-1;
                        AdvancePatrol(.04f);
                        if(combat){
                            for(int n=reviewShots.Count-1;n>=0;n--)
                                if(!reviewShots[n].AdvanceShot(.04f))reviewShots.RemoveAt(n);
                            damage+=Mathf.Max(0,hp-guide.Health);
                            ticks++;
                            if(State==MatchState.Chase)chasing++;
                            if(State==MatchState.Refill)reloads++;
                            chain=State==MatchState.Search||State==MatchState.Interrupted?0:chain+1;
                            longest=Mathf.Max(longest,chain);
                        }
                        if(tick==230&&npc<20){
                            var d=dir;
                            Physics.SphereCast(body.position+Vector3.up*.74f,.26f,d,out var hit,.8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                            Physics.Raycast(body.position+d*.4f+Vector3.up*.55f,Vector3.down,out var foot,2,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                            Debug.Log($"STALL {i} {j} pos {body.position} target {lastSeen} blocker {hit.collider?.name} floor {foot.collider?.name} y {foot.point.y} count {nodes.Count} path {path.Count} heading {previousHeading}");
                        }
                        travel+=DistanceXZ(before,guide.transform.position);
                        npc+=DistanceXZ(old,body.position);
                        if(State==MatchState.Search||State==MatchState.Interrupted)lost++;
                        if(State==MatchState.Attack)attacks++;
                        if(tick%10==0)trace.Add(FormattableString.Invariant($"{i},{j},{tick},{guide.transform.position.x},{guide.transform.position.z},{body.position.x},{body.position.z},{State}"));
                        if(combat&&guide.Health<=0)break;
                    }
                    runs++;
                    var progress=DistanceXZ(p,guide.transform.position);
                    var gap=DistanceXZ(body.position,guide.transform.position);
                    bool complete=(endurance?travel>270&&npc>120:progress>42&&npc>40)&&gap<22&&lost==0;
                    if(combat){
                        complete&=ticks==3000&&guide.Health>0&&Throws>shots;
                        fights.Add(FormattableString.Invariant($"{i},{j},{ticks*.04f},{longest*.04f},{Throws-shots},{damage},{guide.Health},{chasing},{attacks},{reloads},{lost},{travel},{npc},{gap},{complete}"));
                        guide.ResetCourseHealth();
                    }
                    if(complete)passed++;
                    rows.Add(FormattableString.Invariant($"{i},{j},{p.x},{p.y},{p.z},{heading},{travel},{progress},{npc},{gap},{lost},{attacks},{CornersPassed}"));
                    Debug.Log("COURSE "+rows.Last());
                    break;
                }
                coverage.Add($"{i},{j},{ground},{pair},{dryPaths},{visible}");
            }
            if(combat){
                File.WriteAllLines(Path.Combine(folder,"fights.csv"),fights);
                reviewShots=null;
            }
            File.WriteAllLines(Path.Combine(folder,"coverage.csv"),coverage);
            File.WriteAllLines(Path.Combine(folder,"courses.csv"),rows);
            File.WriteAllLines(Path.Combine(folder,"trace.csv"),trace);
            return $"Courses {passed}/{runs} of 49 cells";
        }
        internal string Survey(string folder){
            var map=guide.world.Map;
            var b=map.fieldBounds;
            var rows=new List<string>{"x,y,z,nodes,route,targetX,targetY,targetZ,sourceOverlap,targetOverlap"};
            int valid=0,complete=0,detour=0;
            int trials=0,arrivals=0;
            var traces=new List<string>{"x,y,z,targetX,targetY,targetZ,steps,remaining,attack"};
            string Occupied(Vector3 at){
                var hits=Physics.OverlapCapsule(at+Vector3.up*.46f,at+Vector3.up*1.73f,.26f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                return string.Join("+",hits.Select(h=>h.name.Replace(","," ")));
            }
            bool Floor(Vector3 p,out Vector3 floor){
                floor=default;
                if(!Physics.Raycast(p+Vector3.up*400,Vector3.down,out var h,800,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||h.normal.y<.8f)return false;
                floor=h.point;
                return map.Walkable(floor)&&!map.InRange(floor)&&!map.RiverAbove(floor+Vector3.up*.25f);
            }
            for(int i=0;i<15;i++)for(int j=0;j<15;j++){
                var pos=new Vector3(Mathf.Lerp(b[0],b[1],(i+.5f)/15),0,-Mathf.Lerp(b[2],b[3],(j+.5f)/15));
                var dir=Quaternion.Euler(0,(i*7+j)*45,0)*Vector3.forward;
                if(!Floor(pos,out var a)||!Floor(pos+dir*6.4f,out var end)||Mathf.Abs(end.y-a.y)>2)continue;
                valid++;
                Plan(a,end);
                bool reached=path.Count>0&&DistanceXZ(path[0],end)<.68f;
                if(reached){complete++;if(!Passage(a,dir,6.4f))detour++;}
                rows.Add(FormattableString.Invariant($"{a.x},{a.y},{a.z},{path.Count},{reached},{end.x},{end.y},{end.z},{Occupied(a)},{Occupied(end)}"));
                if(!reached)Debug.Log("GRID missed "+rows.Last());
                if(!Floor(pos+dir*11.2f,out var goal)||Mathf.Abs(goal.y-a.y)>2||
                    Occupied(a)!=""||Occupied(goal)!="")continue;
                trials++;
                guide.Warp(goal,0);
                body.SetPositionAndRotation(a,Quaternion.LookRotation(dir));
                Physics.SyncTransforms();
                path.Clear();lastPlan=-1;retry=stationary=0;bypass=blocked=patrolVelocity=Vector3.zero;
                lastSeen=goal;memory=7;cooldown=30;remaining=4;
                int tick=0;
                for(;tick<175;tick++){
                    // Replay fixed 40 ms simulation ticks without waiting for a render.
                    lastPlan=-1;
                    AdvancePatrol(.04f);
                    if(State==MatchState.Attack){arrivals++;break;}
                }
                traces.Add(FormattableString.Invariant($"{a.x},{a.y},{a.z},{goal.x},{goal.y},{goal.z},{tick},{DistanceXZ(body.position,goal)},{State==MatchState.Attack}"));
            }
            File.WriteAllLines(Path.Combine(folder,"survey.csv"),rows);
            File.WriteAllLines(Path.Combine(folder,"pursuit.csv"),traces);
            return $"Terrain {(complete>=valid*.95f&&trials>50&&arrivals>=trials*.8f?"success":"empty")} bounds {string.Join(",",b)} complete {complete}/{valid} of 225 pairs, blocked direct {detour} chase {arrivals}/{trials}";
        }
        internal bool ReviewTerrain(out string detail)
        {
            detail="No traversable obstacle found";
            int attempts=0;
            for(int i=0;i<72;i++){
                var ray=Quaternion.Euler(0,i*5,0)*Vector3.forward;
                if(!Physics.Raycast(body.position+Vector3.up*1.15f,ray,out var hit,25,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.distance<3||
                    !(hit.collider is MeshCollider)||Mathf.Abs(hit.normal.y)>.5f)continue;
                var start=hit.point-ray*2.4f;
                var end=hit.point+ray*2.4f;
                if(!Physics.Raycast(start+Vector3.up,Vector3.down,out var a,4)||
                   !Physics.Raycast(end+Vector3.up,Vector3.down,out var b,4)||
                   a.normal.y<.8f||b.normal.y<.8f||Mathf.Abs(a.point.y-b.point.y)>.9f||
                   Passage(a.point,ray,4.8f))continue;
                Plan(a.point,b.point);
                bool ok=path.Count>0&&DistanceXZ(path[0],b.point)<.68f;
                detail=$"Map {hit.collider.name} {a.point} -> {b.point}, {path.Count} nodes";
                path.Clear();Plans=0;retry=0;
                if(ok)return true;
                if(++attempts==8)break;
            }
            return false;
        }
    }
}

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        internal void ResetCourseHealth(){Health=100;recoverAt=recoverStart=life;Air=20;}
        internal void CourseVitals(){life+=.04f;UpdateBreath(.04f);RecoverHealth();}
        internal void CourseMove(int tick,bool reverse){
            Move(.04f,new Controls{move=(reverse?-1:1)*new Vector2(.23f*Mathf.Sin(tick*.045f),1),run=tick%210<35});
        }
        internal void ResetTraverse(){
            ClearRivals();Equipment.ClearProjectiles();
            ResetCourseHealth();rewindTime=0;
        }
        internal void EnduranceHealth(){Health=100000;}
        internal void ReviewEndurance()=>Health=100;
        internal void BeginCrowd(){
            for(int i=0;i<valleyPopulation;i++)nextRival[i]=0;
        }
    }
}
