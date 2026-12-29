using System.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 // Opt-in integration review: real controller, scene fixtures, renderer and contact hands.
 public sealed class ValleyNajinReview:MonoBehaviour
 {
  string folder;ValleyPlayer player;ValleyYunmi avatar;ValleyNajin body;
  readonly List<string> checks=new();readonly List<string> samples=new();bool failed,interactive;
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){
   var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"--valley-najin-player-review");
   var output=i>=0&&i+1<args.Length?args[i+1]:null;
   bool interactive=false;
#if UNITY_EDITOR
   if(string.IsNullOrEmpty(output)){
    output=UnityEditor.SessionState.GetString("Valley.NajinReview.Output","");
    UnityEditor.SessionState.EraseString("Valley.NajinReview.Output");
    interactive=!string.IsNullOrEmpty(output);
   }
#endif
   if(string.IsNullOrEmpty(output))return;
   var r=new GameObject("Najin and bicycle playable review").AddComponent<ValleyNajinReview>();
   r.folder=output;r.interactive=interactive;r.StartCoroutine(r.Run());
  }
  void CheckPads(ValleyHands.Chain hand,Vector3[] targets,string label){
   if(targets==null)return;
   float maxError=0;
   for(int digit=0;digit<targets.Length;digit++)
    maxError=Mathf.Max(maxError,Vector3.Distance(hand.DigitPad(digit),targets[digit]));
   Require(maxError<.015f,label+" finger pads follow the molded grip: "+maxError);
  }
  void Require(bool ok,string text){checks.Add((ok?"PASS ":"FAIL ")+text);if(!ok)failed=true;Debug.Log(checks[^1]);}
  IEnumerator Frames(int n,ValleyPlayer.Controls input){
   for(int i=0;i<n;i++){player.Step(.02f,input);yield return null;}
   samples.Add(body.Pose+" error="+body.MaxSegmentError+" feet="+body.LeftFootTravel+","+body.RightFootTravel+" camera="+player.view.transform.localPosition);
   Require(body.MaxSegmentError<.002f,body.Pose+" preserves the source limb lengths");
  }
  void CheckContactArmBounds(){
   var baked=new Mesh();int armCount=0;float farthest=0;
   foreach(var chain in new[]{player.hands.CurrentLeft,player.hands.CurrentRight}){
    var arm=chain?.najinArm;
    if(!arm||!arm.gameObject.activeInHierarchy)continue;
    foreach(var surface in arm.GetComponentsInChildren<SkinnedMeshRenderer>()){
     surface.BakeMesh(baked,true);armCount++;
     foreach(var p in baked.vertices)farthest=Mathf.Max(farthest,Vector3.Distance(surface.transform.TransformPoint(p),player.transform.position));
    }
   }
   Destroy(baked);
   Require(armCount>0 && farthest<3,"Active contact sleeves remain within three metres of the player: "+farthest);
  }
  int VisibleHand(ValleyHands.Chain chain){
   int count=0;var baked=new Mesh();
   foreach(var r in chain.model.GetComponentsInChildren<SkinnedMeshRenderer>()){
    r.BakeMesh(baked,true);foreach(var p in baked.vertices){var v=player.view.WorldToViewportPoint(r.transform.TransformPoint(p));if(v.z>0&&v.x>0&&v.x<1&&v.y>0&&v.y<1)count++;}
   }
   Destroy(baked);return count;
  }
  void Capture(string name){
   var view=player.view;var old=RenderTexture.active;var rect=view.rect;
   var target=RenderTexture.GetTemporary(1100,850,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var pixels=new Texture2D(1100,850,TextureFormat.RGBA32,false);
   try{
    view.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest{destination=target});
    RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1100,850),0,0);pixels.Apply();
    File.WriteAllBytes(Path.Combine(folder,name+".png"),pixels.EncodeToPNG());
   }finally{view.rect=rect;RenderTexture.active=old;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
  }
  void External(string name,float side=0){
   bool before=avatar.ThirdPerson;avatar.ThirdPerson=true;
   // Pose is already solved; enable head only for the next frame, then capture.
   StartCoroutine(ExternalFrame(name,side,before));
  }
  IEnumerator ExternalFrame(string name,float side,bool before){
   yield return null;
   var focus=player.transform.position+Vector3.up*(body.Pose=="prone"||body.Pose=="crawl"?.35f:.90f);
   var view=player.view.transform;var p=player.transform.position+player.transform.forward*2.45f+player.transform.right*side+Vector3.up*.96f;
   view.SetPositionAndRotation(p,Quaternion.LookRotation(focus-p));Capture(name);avatar.ThirdPerson=before;
  }
  void ShoulderView(string label,float yaw,float pitch){
   var neck=body.Joints[16];
   var head=body.Joints[2];
   var rig=ValleyNajinAssets.Data.rig;
   var length=Vector3.Distance(ValleyNajinAssets.Point(rig[16].at),ValleyNajinAssets.Point(rig[2].at));
   Require(Mathf.Abs(Vector3.Distance(neck.localPosition,head.localPosition)-length)<.0002f,"Neck span "+label);
   var focus=Vector3.Lerp(body.Joints[1].position,body.Joints[2].position,.53f);
   var direction=player.transform.rotation*Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
   player.view.transform.SetPositionAndRotation(focus+direction*.61f,Quaternion.LookRotation(-direction));
   Capture(label);
  }
  // Review-only side projection. A ray through both baked surfaces measures
  // actual posed skin versus cloth, independent of camera occlusion by an arm.
  void SeamReview(string label){
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--najin-seams")<0)return;
   var chest=body.Joints[1];
   var root=chest.parent;
   const int count=64,rows=113,plane=count*rows;
   const float pitch=.002f;
   float[] Depth(string part,int id,float[] capDepth=null){
    var group=root.Find("Najin "+part);
    var renderers=group?group.GetComponentsInChildren<SkinnedMeshRenderer>(true):Array.Empty<SkinnedMeshRenderer>();
    var renderer=renderers.FirstOrDefault(r=>r.sharedMesh&&r.sharedMesh.name.StartsWith("ValleyMesh-"+id+"-",StringComparison.Ordinal));
    if(!renderer){
     var family=ValleyNajinAssets.Data.parts.First(p=>p.name==part);
     int slot=Array.IndexOf(family.meshes,id);
     if(slot>=0&&slot<renderers.Length)renderer=renderers[slot];
    }
    var depth=new float[plane*2];
    if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy){
     Require(false,"Unavailable seam surface "+label+" "+part+" mesh "+id);
     return depth;
    }
    // Evaluate in chest space straight from the four skin influences.
    // This also gives an independent cross-check on the world transform
    // used for BakeMesh in the vehicle clearance test.
    var mesh=renderer.sharedMesh;
    var v=mesh.vertices;var triangles=mesh.triangles;
    // Keep the unfiltered silhouette test. Also follow the skin section
    // authored under the sleeve. In the cycle pose the exposed lower arm
    // can project onto the same chest-space samples as the shirt.
    float[] along=null;
    if(capDepth!=null){
     int humerus=id==2?3:5;
     var bind=ValleyNajinAssets.Data.rig;
     var shoulder=ValleyNajinAssets.Point(bind[humerus].at);
     var axis=(ValleyNajinAssets.Point(bind[humerus+1].at)-shoulder).normalized;
     along=new float[v.Length];
     for(int i=0;i<v.Length;i++)along[i]=Vector3.Dot(v[i]-shoulder,axis);
    }
    var weights=mesh.boneWeights;var pose=mesh.bindposes;var joints=renderer.bones;
    for(int i=0;i<pose.Length;i++)pose[i]=chest.worldToLocalMatrix*joints[i].localToWorldMatrix*pose[i];
    var delta=new Vector3[v.Length];
    for(int i=0;i<mesh.blendShapeCount;i++){
     float scale=renderer.GetBlendShapeWeight(i)*.01f;
     if(Mathf.Abs(scale)<.0001f)continue;
     mesh.GetBlendShapeFrameVertices(i,0,delta,null,null);
     for(int j=0;j<v.Length;j++)v[j]+=scale*delta[j];
    }
    // The live renderer inherits .6 from the player. Cross-check a second,
    // unparented renderer at unit scale and at the same scale applied locally,
    // sharing the original bones and poses without touching any live transform.
    if(label=="standing"&&id==1){
     var sample=new GameObject("Bootstrapped skin-space check");
     var test=sample.AddComponent<SkinnedMeshRenderer>();
     var temp=new Mesh();
     try{
      sample.transform.SetPositionAndRotation(renderer.transform.position,renderer.transform.rotation);
      test.sharedMesh=mesh;test.bones=joints;test.rootBone=renderer.rootBone;test.quality=renderer.quality;
      test.updateWhenOffscreen=true;
      for(int i=0;i<mesh.blendShapeCount;i++)test.SetBlendShapeWeight(i,renderer.GetBlendShapeWeight(i));
      foreach(var scale in new[]{Vector3.one,renderer.transform.lossyScale}){
       sample.transform.localScale=scale;
       var toChest=chest.worldToLocalMatrix*sample.transform.localToWorldMatrix;
       foreach(bool compensate in new[]{false,true}){
        test.BakeMesh(temp,compensate);
        var points=temp.vertices;
        float error=0;
        for(int i=0;i<points.Length&&i<v.Length;i++){
         var w=weights[i];
         var expected=pose[w.boneIndex0].MultiplyPoint3x4(v[i])*w.weight0
                     +pose[w.boneIndex1].MultiplyPoint3x4(v[i])*w.weight1
                     +pose[w.boneIndex2].MultiplyPoint3x4(v[i])*w.weight2
                     +pose[w.boneIndex3].MultiplyPoint3x4(v[i])*w.weight3;
         error=Mathf.Max(error,(expected-toChest.MultiplyPoint3x4(points[i])).sqrMagnitude);
        }
        Debug.Log($"SEAMSPACE parent=none local={scale:F3} compensate={compensate} mm={1000*Mathf.Sqrt(error):F4}");
        if(compensate||scale==Vector3.one)
         Require(points.Length==v.Length&&error<1e-6f,"Unparented bake "+scale+" compensate="+compensate);
       }
      }
     }finally{sample.SetActive(false);Destroy(sample);Destroy(temp);}
    }
    var baked=new Mesh();
    renderer.BakeMesh(baked,false);
    var oldProbe=baked.vertices;
    renderer.BakeMesh(baked,true);
    var probe=baked.vertices;
    Destroy(baked);
    var local=chest.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
    var draw=chest.worldToLocalMatrix*renderer.localToWorldMatrix;
    float peak=0,drawPeak=0,oldPeak=0;
    for(int i=0;i<v.Length;i++){
     var w=weights[i];
     var p=pose[w.boneIndex0].MultiplyPoint3x4(v[i])*w.weight0
          +pose[w.boneIndex1].MultiplyPoint3x4(v[i])*w.weight1
          +pose[w.boneIndex2].MultiplyPoint3x4(v[i])*w.weight2
          +pose[w.boneIndex3].MultiplyPoint3x4(v[i])*w.weight3;
     if(i<oldProbe.Length)oldPeak=Mathf.Max(oldPeak,(p-local.MultiplyPoint3x4(oldProbe[i])).sqrMagnitude);
     if(i<probe.Length){
      peak=Mathf.Max(peak,(p-local.MultiplyPoint3x4(probe[i])).sqrMagnitude);
      drawPeak=Mathf.Max(drawPeak,(p-draw.MultiplyPoint3x4(probe[i])).sqrMagnitude);
     }
     v[i]=new Vector3(p.x,p.y/pitch+31.5f,p.z/pitch+31.5f);
    }
    Debug.Log($"SEAMBAKE pose={label} mesh={id} count={v.Length} baked={probe.Length} maxLocalMm={Mathf.Sqrt(peak)*1000:F3} drawMm={Mathf.Sqrt(drawPeak)*1000:F3} legacyMm={Mathf.Sqrt(oldPeak)*1000:F3} local={renderer.transform.localScale:F4} world={renderer.transform.lossyScale:F4}");
    Require(probe.Length==v.Length&&peak<1e-6f,"Baked skin matches four-weight pose within 1 mm "+label+" mesh "+id);
    for(int j=0;j<triangles.Length;j+=3){
     var p=v[triangles[j]];var q=v[triangles[j+1]];var r=v[triangles[j+2]];
     var a=q-p;var b=r-p;
     float det=a.y*b.z-a.z*b.y;
     if(Mathf.Abs(det)<1e-7f)continue;
     int y0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(p.y,Mathf.Min(q.y,r.y))));
     int y1=Mathf.Min(rows-1,Mathf.FloorToInt(Mathf.Max(p.y,Mathf.Max(q.y,r.y))));
     int z0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(p.z,Mathf.Min(q.z,r.z))));
     int z1=Mathf.Min(count-1,Mathf.FloorToInt(Mathf.Max(p.z,Mathf.Max(q.z,r.z))));
     for(int y=y0;y<=y1;y++)for(int z=z0;z<=z1;z++){
      float u=((y-p.y)*b.z-(z-p.z)*b.y)/det;
      float t=((z-p.z)*a.y-(y-p.y)*a.z)/det;
      if(u<0||t<0||u+t>1)continue;
      float x=p.x+a.x*u+b.x*t;
      int index=(x>0?plane:0)+y*count+z;
      depth[index]=Mathf.Max(depth[index],Mathf.Abs(x));
      if(capDepth!=null){
       float distance=along[triangles[j]]*(1-u-t)+along[triangles[j+1]]*u+along[triangles[j+2]]*t;
       if(distance<=.098f)capDepth[index]=Mathf.Max(capDepth[index],Mathf.Abs(x));
      }
     }
    }
    return depth;
   }
   var skin=Depth("body",1);var cloth=Depth("shirt",7);
   for(int side=0;side<2;side++){
    int samples=0,open=0,spill=0;
    float peak=0;
    for(int j=side*plane;j<side*plane+count*count;j++){
     if(skin[j]<.035f)continue;
     if(cloth[j]<=0){open++;continue;}
     samples++;
     float excess=skin[j]-cloth[j];
     if(excess>.001f)spill++;
     peak=Mathf.Max(peak,excess);
    }
    Require(samples>100,$"Paired seam depth samples {label} side={side} n={samples}");
    var line=$"SEAM {label} side={side} tested={samples} unpaired={open} over1mm={spill} peakLocalMm={peak*1000:F2}";
    this.samples.Add(line);Debug.Log(line);
    var capDepth=new float[plane*2];
    var upper=Depth("body",side==0?2:3,capDepth);
    int capSamples=0,capOpen=0,capThrough=0;
    float capWorst=0;
    var sleeve=Depth(side==0?"sleeve_left":"sleeve_right",side==0?8:9);
    int crown=0,protruding=0,uncovered=0;
    float worst=0;
    for(int j=side*plane+count*count;j<(side+1)*plane;j++){
     float under=Mathf.Max(upper[j],skin[j]);
     if(under<.045f)continue;
     float covered=Mathf.Max(cloth[j],sleeve[j]);
     if(capDepth[j]>.045f){
      capSamples++;
      if(covered<=0)capOpen++;
      else{
       float capExcess=capDepth[j]-covered;
       if(capExcess>.001f)capThrough++;
       capWorst=Mathf.Max(capWorst,capExcess);
      }
     }
     if(covered<=0){uncovered++;continue;}
     crown++;
     float excess=under-covered;
     if(excess>.001f)protruding++;
     worst=Mathf.Max(worst,excess);
    }
    string crownLog=$"CROWN {label} side={side} tested={crown} uncovered={uncovered} over1mm={protruding} peakLocalMm={worst*1000:F2}";
    this.samples.Add(crownLog);Debug.Log(crownLog);
    string capLog=$"CROWNCAP {label} side={side} tested={capSamples} uncovered={capOpen} over1mm={capThrough} peakLocalMm={capWorst*1000:F2}";
    this.samples.Add(capLog);Debug.Log(capLog);
    Require(crown>100,"Paired sleeve cap depth samples "+label+" side="+side);
    var direction=chest.right*(side==0?-1:1);
    player.view.transform.SetPositionAndRotation(chest.position+direction*.415f,Quaternion.LookRotation(-direction,chest.up));
    Capture($"Seam-{label}-{side}");
    if(label=="run"){
     var forward=chest.forward;
     var orbit=(direction+forward*.63f).normalized;
     var focus=body.Joints[side==0?3:5].position;
     player.view.transform.SetPositionAndRotation(focus+orbit*.245f,Quaternion.LookRotation(-orbit,chest.up));
     Capture($"Crown-{label}-{side}");
    }
   }
   var knee=(body.Joints[8].position+body.Joints[10].position)*.5f;
   var from=player.transform.rotation*Quaternion.Euler(-8,24,0)*Vector3.forward;
   player.view.transform.SetPositionAndRotation(knee+from*.56f,Quaternion.LookRotation(-from));
   Capture("Knee-"+label);
   if(label=="run"||label=="standing"){
    // Same pose and camera for A/B inspection of the closed inner lining.
    var layers=new List<Renderer>();
    foreach(int j in new[]{7,9}){
     var insert=body.Joints[j].Find("Inner skin");
     if(insert&&insert.TryGetComponent<Renderer>(out var layer)&&layer.enabled)layers.Add(layer);
    }
    try{
     foreach(var layer in layers)layer.enabled=false;
     Capture("Knee-baseline-"+label);
    }finally{foreach(var layer in layers)layer.enabled=true;}
    if(label=="run"){
     var forward=player.transform.forward;
     var right=player.transform.right;
     for(int side=0;side<2;side++){
      var orbit=(forward*.27f+right*(side==0?-1:1)).normalized;
      var focus=body.Joints[side==0?8:10].position;
      player.view.transform.SetPositionAndRotation(focus+orbit*.30f,Quaternion.LookRotation(-orbit));
      Capture($"Knee-profile-{side}");
     }
    }
   }
  }
  void Portrait(string label,float yaw,float pitch=0,bool face=false,bool wide=false){
   var focus=face?body.Joints[2].position+Vector3.up*.09f:body.Joints[1].position;
   if(wide)focus=player.transform.position+Vector3.up*(player.Swimming?.53f:player.Prone?.32f:.86f);
   var offset=Quaternion.Euler(pitch,yaw,0)*Vector3.forward*(wide?2.32f:face?.72f:1.10f);
   player.view.transform.SetPositionAndRotation(focus+player.transform.rotation*offset,Quaternion.LookRotation(-(player.transform.rotation*offset)));
   Capture(label);
  }
  IEnumerator LookReview(Vector3 spawn,ValleyBicycle bike){
   avatar.ThirdPerson=true;body.FaceReviewOverride=true;body.Face.SetExpression("neutral");
   player.Warp(spawn,0,0);yield return Frames(8,default);
   foreach(int a in new[]{0,-45,45,90,180})Portrait("head"+a,a,0,true);
   Portrait("above",10,-26,true);Portrait("below",10,24,true);
   SeamReview("standing");
   if(Environment.GetCommandLineArgs().Contains("--najin-seams")){
    // Let the spawn clear the ground before measuring the relaxed pose.
    yield return Frames(24,default);
    for(int side=0;side<2;side++){
     var hand=side==0?player.hands.CurrentLeft:player.hands.CurrentRight;
     var shoulder=body.Joints[3+2*side];
     var elbow=body.Joints[4+2*side];
     var wrist=2*body.Joints[23+side].position-elbow.position;
     var frame=body.Joints[1];
     var upper=frame.InverseTransformDirection(elbow.position-shoulder.position);
     var lower=frame.InverseTransformDirection(wrist-elbow.position);
     float gap=Vector3.Distance(hand.frame.position,wrist)*1000;
     float bend=Vector3.Angle(upper,lower);
     float flare=Mathf.Atan2(Mathf.Abs(upper.x),-upper.y)*Mathf.Rad2Deg;
     var line=$"RESTARM side={side} pose={body.Pose} contact={hand.ContactActive} flareDeg={flare:F2} flexDeg={bend:F2} wristMm={gap:F2} palmScale={hand.frame.lossyScale.y:F3}";
     samples.Add(line);Debug.Log(line);
     if(!hand.ContactActive&&body.Pose=="standing")
      Require(gap<.5f&&flare<26&&bend>3&&bend<37,"Resting elbow and wrist "+line);
    }
    Portrait("Rest-front",0,0,false,true);Portrait("Rest-side",77,0,false,true);
    // Reproduce the layered cap and band from S5, independent of car,
    // terrain and camera. Do not write the test outfit to preferences.
    int oldCap=IndexFit.Clothes[3],oldBand=IndexFit.Clothes[9];
    try{
     IndexFit.Clothes[3]=6;
     IndexFit.Clothes[9]=4;
     body.Redress();
     yield return Frames(4,default);
     foreach(int azimuth in new[]{148,180,-153}){
      var focus=body.Joints[2].position;
      var direction=body.Joints[2].rotation*Quaternion.Euler(-3,azimuth,0)*Vector3.forward;
      player.view.transform.SetPositionAndRotation(focus+direction*.57f,Quaternion.LookRotation(-direction,body.Joints[2].up));
      Capture("Headwear-"+azimuth);
     }
    }finally{
     IndexFit.Clothes[3]=oldCap;
     IndexFit.Clothes[9]=oldBand;
     body.Redress();
    }
   }
   foreach(string expression in new[]{"happy","panic","blink"}){
    body.Face.SetExpression(expression);Portrait(expression,0,0,true);
   }
   body.Face.SetExpression("neutral");
   if(Environment.GetCommandLineArgs().Contains("--najin-drop")){
    player.Warp(spawn,0,0);yield return Frames(4,default);
    Portrait("Drop-settle",0,0,false,true);
    Require(body.ReviewAirborne<.09f,"Short spawn step retains resting arms blend="+body.ReviewAirborne);
    yield return Frames(24,default);
    float baseline=player.transform.position.y;
    yield return Frames(1,new ValleyPlayer.Controls{jump=true});
    yield return Frames(7,default);
    Portrait("Drop-jump",0,0,false,true);
    Require(body.ReviewAirborne>.7f&&player.transform.position.y>baseline+.2f,
     "Jump takeoff engages the flight pose blend="+body.ReviewAirborne);
    yield return Frames(14,default);
    Portrait("Drop-apex",63,0,false,true);
    Require(body.ReviewAirborne>.8f,"Flight persists through jump apex blend="+body.ReviewAirborne);
    yield return Frames(42,default);
    player.Warp(spawn+Vector3.up*.68f,0,0);
    yield return Frames(14,default);
    Portrait("Drop-fall",0,0,false,true);
    Require(body.ReviewAirborne>.6f,"Unsupported descent engages the flight pose blend="+body.ReviewAirborne);
    yield return Frames(5,default);Portrait("Drop-landing",51,0,false,true);
    yield return Frames(24,default);Portrait("Drop-recover",0,0,false,true);
    Require(body.ReviewAirborne<.01f&&Mathf.Abs(player.transform.position.y-baseline)<.06f,
     "Ground and arm pose recover after landing blend="+body.ReviewAirborne);
   }
   foreach(bool fast in new[]{false,true}){
    player.Warp(spawn,0,0);yield return Frames(24,new ValleyPlayer.Controls{move=Vector2.up,run=fast});
    Portrait(fast?"run-all":"walk-all",20,0,false,true);Portrait(fast?"run":"walk",20);Portrait(fast?"run-back":"walk-back",135);
    SeamReview(fast?"run":"walk");
    Require(body.HairDeflection.x>.08f&&body.HairDeflection.x<=1,"Hair response "+body.HairDeflection);
    Require(body.Pose==(fast?"run":"walk"),"Moving pose "+body.Pose);
   }
   if(Environment.GetCommandLineArgs().Contains("--gait22")){
    foreach(var input in new[]{Vector2.left,Vector2.right,Vector2.down}){
     player.Warp(spawn,0,0);yield return Frames(8,default);
     float gap=10,knees=10;
     for(int i=0;i<48;i++){
      player.Step(.02f,new ValleyPlayer.Controls{move=input});yield return null;
      gap=Mathf.Min(gap,body.Joints[20].localPosition.x-body.Joints[19].localPosition.x);
      knees=Mathf.Min(knees,body.Joints[10].localPosition.x-body.Joints[8].localPosition.x);
      if(i==14||i==34)Portrait((input.x<0?"left":input.x>0?"right":"reverse")+i,0,0,false,true);
     }
     Require(gap>.09f&&knees>.04f,"Foot and knee separation "+input+" "+gap+" "+knees);
    }
    player.Warp(spawn,0,0);yield return Frames(10,default);
    player.Step(.02f,new ValleyPlayer.Controls{z=true});
    yield return Frames(25,default);Portrait("low",60,-22,false,true);
    yield return Frames(30,new ValleyPlayer.Controls{move=Vector2.up});Portrait("crawl",60,-22,false,true);
    Require(body.Pose=="crawl","Low crawl active");
   }
   var map=player.world.Map;
   foreach(var bank in map.river.OrderBy(b=>Mathf.Abs(b.z))){
    var water=new Vector3((bank.left+bank.right)*.5f,0,-bank.z);
    water.y=map.WaterLevel(water);
    if(!map.RiverAbove(water-Vector3.up*.2f)||!Physics.Raycast(water,Vector3.down,out var bottom,12,player.interactionMask,QueryTriggerInteraction.Ignore)||bottom.distance<2.25f)continue;
    player.Warp(water-Vector3.up*.8f,0,0);break;
   }
   yield return Frames(28,new ValleyPlayer.Controls{move=Vector2.up});
   Portrait("swim",30,18);Require(player.Swimming,"River swimming "+body.Pose);
   if(Environment.GetCommandLineArgs().Contains("--water25")){
    Require(player.HandsFreeInWater,"Free hands on entry");
    for(int i=0;i<4;i++){
     yield return Frames(12,new ValleyPlayer.Controls{move=Vector2.up});
     Portrait("surface"+i,85,-14,false,true);ShoulderView("stroke"+i,83,12);
    }
    player.Step(.02f,new ValleyPlayer.Controls{z=true});
    yield return Frames(32,default);
    Require(player.Diving&&player.Underwater&&player.HandsFreeInWater,"Dive transition");
    Require(Shader.GetGlobalFloat("_ValleyImmersion")>.036f,"Active water lighting on dive");
    for(int i=0;i<4;i++){
     yield return Frames(17,default);Portrait("dive"+i,70,5,false,true);ShoulderView("under"+i,82,14);
     var a=body.Joints[4].localPosition;
     var b=body.Joints[6].localPosition;
     Require(Mathf.Abs(a.z-b.z)<.045f,"Paired underwater elbows "+i);
    }
    player.Step(.02f,new ValleyPlayer.Controls{jumpHeld=true});
    yield return Frames(40,default);
    Require(player.Swimming&&!player.Diving&&!player.Underwater,"Resurface");
    var visitor=player.Facilities.CreateAnimationDemo();
    visitor.enabled=false;
    var surface=player.transform.position;
    surface.y=map.WaterLevel(surface);
    visitor.BeginPatrol(surface-Vector3.up*1.1f,false,player.transform,0);
    for(int i=0;i<25;i++)visitor.AdvancePatrol(.02f);
    Require(visitor.Swimming&&visitor.Immersion<.01f,"Attendant crawl");
    visitor.Figure.position=surface-Vector3.up*2.5f;
    for(int i=0;i<32;i++)visitor.AdvancePatrol(.02f);
    Require(visitor.Swimming&&visitor.Immersion>.99f,"Attendant paired stroke");
    visitor.Figure.position=surface-Vector3.up*.81f;
    visitor.AdvancePatrol(.02f);
    Require(visitor.Swimming,"Attendant stays afloat near threshold");
    visitor.Figure.position=surface-Vector3.up*.5f;
    for(int i=0;i<32;i++)visitor.AdvancePatrol(.02f);
    Require(!visitor.Swimming&&visitor.Figure.GetComponent<CapsuleCollider>().direction==1,"Attendant wades out");
    UnityEngine.Object.Destroy(visitor.gameObject);
   }
   player.Warp(bike.transform.position+bike.Right*.78f,0,0);yield return Frames(5,default);
   player.Step(.02f,new ValleyPlayer.Controls{range=true});
   yield return Frames(Mathf.CeilToInt(ValleyCycleReference.MountDuration/.02f)+14,default);
   yield return new WaitForEndOfFrame();
   Require(player.Bicycle==bike&&body.Pose=="cycling","Mounted in courtyard");
   // Compare the actual visible bicycle hand transform to the solved
   // forearm endpoint, independently of the grip template and segment test.
   for(int i=0;i<2;i++){
    var hand=player.hands.transform.Find(i==0?"Najin bicycle left hand":"Najin bicycle right hand");
    var elbow=body.Joints[i==0?4:6];
    var middle=body.Joints[i==0?23:24];
    Vector3 contact=ValleyCycleHand.P(ValleyCycleHand.Data.wrist);
    contact.z=-contact.z;
    float gap=hand&&hand.gameObject.activeInHierarchy?
      Vector3.Distance(hand.TransformPoint(contact),2*middle.position-elbow.position):float.PositiveInfinity;
    Require(gap<.003f,$"Cycle wrist side={i} gapMm={gap*1000:F2}");
    if(body.BicycleAnatomy!=null){
     var shoeBone=body.Joints[i==0?19:20];
     var soleWorld=shoeBone.TransformPoint(Vector3.down*ValleyNajinAssets.Data.skeleton.ankleOffset);
     var poseRef=body.BicycleAnatomy.Pose;
     var pedalWorld=bike.At(i==0?poseRef.Left:poseRef.Right);
     float error=Vector3.Distance(soleWorld,pedalWorld);
     float ground=i==0?poseRef.LeftGround:poseRef.RightGround;
     var platform=bike.Part(i==0?"pedal_left":"pedal_right");
     var ball=shoeBone.TransformPoint(ValleyCycleReference.BallOffset-Vector3.up*ValleyNajinAssets.Data.skeleton.ankleOffset);
     var top=platform.transform.TransformPoint(Vector3.up*ValleyCycleReference.PlatformHeight);
     float surfaceGap=Vector3.Distance(top,ball);
     Debug.Log($"PEDALFIT side={i} scale={bike.transform.lossyScale:F3} soleMm={1000*error:F3} mode={poseRef.Mode} ground={ground:F3} ballToPlatformMm={surfaceGap*1000:F3} sole={soleWorld:F4} target={pedalWorld:F4}");
     if(ValleyBicycle.Fit168){
      Require(error<.003f,"Sole to "+(ground>.999f?"plant":"pedal")+" target "+i);
      if(ground<.001f)Require(!platform.Detached&&surfaceGap<.003f,"Ball of shoe to mounted pedal "+i);
     }
    }
   }
   SeamReview("cycle");
   Portrait("cycle",0);Portrait("cycle-side",65);Portrait("cycle-back",155);ShoulderView("shoulder",88,8);ShoulderView("shoulder-front",32,10);
   player.Step(.02f,new ValleyPlayer.Controls{range=true});
   yield return Frames(Mathf.CeilToInt(ValleyCycleReference.DismountDuration/.02f)+12,default);
   Require(!player.Bicycle,"Returned to walking");
   var bowl=FindObjectsByType<ValleyFixture>().FirstOrDefault(f=>f.CanPickup&&f.kind=="bowl");
   Require(bowl,"Bowl available");
   if(bowl){
    player.Warp(bowl.transform.position-Vector3.forward*.45f,0,35);player.SendMessage("BeginPickup",bowl);
    yield return Frames(14,default);Portrait("reach",25);Require(body.RightContact,"Bowl contact");
    yield return Frames(35,default);Portrait("carry",-30);
   }
   body.FaceReviewOverride=false;Finish();
  }
  IEnumerator Run(){
   Directory.CreateDirectory(folder);
#if UNITY_EDITOR
   UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
   yield return null;yield return null;yield return null;
   player=FindAnyObjectByType<ValleyPlayer>();avatar=player.GetComponent<ValleyYunmi>();body=player.GetComponent<ValleyNajin>();
   if(!body){Require(false,"canonical Najin backend loaded");Finish();yield break;}
   Time.captureDeltaTime=.02f;
   player.PlayTape(false);player.enabled=false;avatar.ThirdPerson=false;body.ReviewStepSeconds=.02f;
   if(Environment.GetCommandLineArgs().Contains("--collar-check")){
    var bikeProbe=FindAnyObjectByType<ValleyBicycle>();
    var origin=player.transform.position;
    player.Warp(origin,0,72);
    yield return Frames(7,new ValleyPlayer.Controls{look=new Vector2(9,0)});
    Capture("turn");
    var river=player.world.Map;
    foreach(var bank in river.river.OrderBy(b=>Mathf.Abs(b.z))){
     var w=new Vector3((bank.left+bank.right)*.5f,0,-bank.z);
     w.y=river.WaterLevel(w);
     if(!river.RiverAbove(w-Vector3.up*.2f)||!Physics.Raycast(w,Vector3.down,out var bed,12,player.interactionMask,QueryTriggerInteraction.Ignore)||bed.distance<2.25f)continue;
     player.Warp(w-Vector3.up*.8f,0,54);break;
    }
    yield return Frames(28,new ValleyPlayer.Controls{move=Vector2.up});
    Require(player.Swimming,"First person swim");
    Capture("river");
    player.Warp(bikeProbe.transform.position+bikeProbe.Right*.78f,0,0);
    yield return Frames(15,default);
    player.Step(.02f,new ValleyPlayer.Controls{range=true});
    yield return Frames(Mathf.CeilToInt(ValleyCycleReference.MountDuration/.04f),default);
    Capture("mount");
    yield return Frames(Mathf.CeilToInt(ValleyCycleReference.MountDuration/.02f)+15,default);
    Require(player.Bicycle==bikeProbe,"Riding after swim");
    player.Step(.02f,new ValleyPlayer.Controls{range=true});
    yield return Frames(Mathf.CeilToInt(ValleyCycleReference.DismountDuration/.04f),default);
    Capture("exit");
    yield return Frames(Mathf.CeilToInt(ValleyCycleReference.DismountDuration/.02f)+15,default);
    Require(!player.Bicycle,"Back on foot");
    player.Warp(origin,0,0);
    yield return Frames(3,default);
    var scout=player.Facilities.CreateAnimationDemo();
    var wing=player.Facilities.CreateAnimationDemo();
    var start=player.transform.position;
    scout.BeginPatrol(start+Vector3.forward*4,false,player.transform,1);
    wing.BeginPatrol(start+Vector3.forward*7,true,player.transform,1);
    scout.enabled=wing.enabled=false;
    scout.ArmForMatch();wing.ArmForMatch();
    scout.Dispatch(scout.Position,0);wing.Dispatch(wing.Position,1);
    scout.originBase=wing.originBase=1;
    player.rivals[0]=scout;player.rivals[1]=wing;
    Physics.SyncTransforms();
    scout.AdvancePatrol(.02f);
    Require(wing.ReviewReport(start),"Squad contact shared");
    player.Warp(start+Vector3.right*140,0);
    Physics.SyncTransforms();
    for(int j=0;j<12;j++)wing.AdvancePatrol(.02f);
    Require(wing.ReviewReport(start)&&wing.State==ValleyCharacterDemo.MatchState.Chase,
        "Search retains sighting after contact lost "+wing.State);
    Finish();yield break;
   }
   Require(avatar.DeformationJoints.Length==32&&player.hands.ArticulatedJoints==16,"32 body joints and both source 16-joint hands imported");
   for(int i=0;i<25;i++)yield return new WaitForFixedUpdate();
   var parked=FindAnyObjectByType<ValleyBicycle>();
   Require(parked&&parked.wheels.Length>=2,"Courtyard bicycle has both main wheel colliders");
   if(parked&&parked.wheels.Length>=2){
    for(int i=0;i<2;i++){
     var collider=parked.wheels[i];var tire=parked.Part(i==0?"front_tire":"rear_tire");
     collider.GetWorldPose(out var hub,out _);
     bool grounded=collider.GetGroundHit(out var hit);
     float radiusWorld=collider.radius*collider.transform.TransformVector(Vector3.up).magnitude;
     float clearance=grounded?Vector3.Dot(hub-hit.point,hit.normal)-radiusWorld:float.NaN;
     float tireGap=Vector3.Distance(tire.transform.position,hub);
     Debug.Log($"WHEELFIT wheel={i} grounded={grounded} localRadius={collider.radius:F4} radiusWorld={radiusWorld:F4} clearanceMm={clearance*1000:F3} hubGapMm={tireGap*1000:F3}");
     Require(grounded&&Mathf.Abs(clearance)<=.04f&&tireGap<.025f,
      "Courtyard wheel "+i+" touches ground without sinking; clearance="+clearance);
    }
   }
   float spawnExtent=body.FarthestVisibleVertex();
   Require(spawnExtent>0 && spawnExtent<3,"Najin body remains inside its local envelope at level spawn: "+spawnExtent);
   var spawn=ValleyManifest.Point(player.world.Map.spawn)+Vector3.up*.05f;
   player.Warp(spawn,0,0);yield return Frames(12,default);
   player.Step(.02f,new ValleyPlayer.Controls{hand=true});yield return Frames(35,default);
   player.Warp(spawn,0,86);yield return Frames(4,default);Capture("01-standing-look-down");
   External("02-canonical-front");yield return Frames(3,default);
   if(body.Face){
    body.FaceReviewOverride=true;
    var ids=Resources.LoadAll<Texture2D>("NazinFace").Where(t=>t.name.EndsWith("__eyes",StringComparison.Ordinal))
     .Select(t=>t.name[..^6]).ToArray();
    Require(ids.Length==18&&ids.All(body.Face.SetExpression),"All 18 expressions load with all three stamp layers");
    foreach(var id in new[]{"neutral","panic","happy","angry","blink","neutral"})
     Require(body.Face.SetExpression(id)&&body.Face.CurrentExpression==id,"Face stamp switches to "+id);
    Require(body.Face.SetBlink(true)&&body.Face.IsBlinking&&body.Face.CurrentExpression=="neutral","Blink keeps the current expression");
    body.Face.SetBlink(false);
    Require(body.Face.SetSpeechMouth("talk")&&body.Face.RestoreExpressionMouth("neutral")
     &&body.Face.CurrentExpression=="neutral","Mouth replacement preserves the expression");
    body.Face.ClearFace();Require(body.Face.CurrentExpression=="clear","Face can clear all stamp layers");
    avatar.ThirdPerson=true;player.Warp(spawn,0,0);yield return Frames(4,default);
    if(Environment.GetCommandLineArgs().Contains("--look21")){yield return LookReview(spawn,parked);yield break;}
    foreach(var id in new[]{"neutral","panic","happy"}){
     body.Face.SetExpression(id);
     foreach(int angle in new[]{0,-30,30,-60,60,-90,90,180}){
      var focus=body.Joints[2].position+Vector3.up*.025f;
      var ray=Quaternion.AngleAxis(angle,Vector3.up)*player.transform.forward;
      var camera=player.view.transform;
      var at=focus+ray*.56f;
      camera.SetPositionAndRotation(at,Quaternion.LookRotation(focus-at));
      Capture("face-"+id+"-"+angle);
     }
    }
    body.Face.SetExpression("neutral");
    body.FaceReviewOverride=false;avatar.ThirdPerson=false;
   }else Require(false,"Face stamp controller bound to Najin");
   player.Warp(spawn,0,74);yield return Frames(22,new ValleyPlayer.Controls{move=Vector2.up});Capture("03-walk-feet");
   Require(body.LeftFootTravel>.02f||body.RightFootTravel>.02f,"walking moves the rendered source feet");
   player.Warp(spawn,0,74);yield return Frames(22,new ValleyPlayer.Controls{move=Vector2.up,run=true});Capture("04-run-feet");
   Require(body.Pose=="run","Shift W drives the running body");
   player.Warp(spawn,0,65);yield return Frames(24,new ValleyPlayer.Controls{crouch=true,move=Vector2.up});Capture("05-crouch-walk");
   Require(body.Pose=="crouch_walk","Ctrl W drives crouched locomotion");
   External("06-crouch-profile",1.8f);yield return Frames(3,new ValleyPlayer.Controls{crouch=true});
   player.Step(.02f,new ValleyPlayer.Controls{z=true});yield return Frames(25,default);Capture("07-prone-view");
   Require(player.Prone&&body.Pose=="prone","Z synchronizes prone body, controller and camera");
   yield return Frames(26,new ValleyPlayer.Controls{move=Vector2.up});Capture("08-crawl-view");
   Require(body.Pose=="crawl","prone movement drives crawl");
   External("09-crawl-profile",1.8f);yield return Frames(3,new ValleyPlayer.Controls{move=Vector2.up});
   player.Step(.02f,new ValleyPlayer.Controls{z=true});player.Warp(spawn,0,0);yield return Frames(25,default);
   if(!player.Equipment.Visible)player.Step(.02f,new ValleyPlayer.Controls{hand=true});
   yield return Frames(35,default);Capture("10-weapon-hands");
   Require(player.hands.CurrentRight.ContactActive&&player.hands.CurrentRight.female,"equipped weapon uses the canonical articulated hand");
   var weaponContact=Vector3.Distance(player.hands.CurrentRight.PalmContact,player.Equipment.MainHand.Point);
   int visible=VisibleHand(player.hands.CurrentRight);samples.Add("weapon palm error="+weaponContact+" visible vertices="+visible);
   Require(visible>30,"actual source hand skin is visible in the first-person weapon view");
   Require(weaponContact<.035f,"weapon rear grip remains on the source palm");
   player.Step(.02f,new ValleyPlayer.Controls{reload=true});yield return Frames(18,new ValleyPlayer.Controls{reloadHeld=true});Capture("11-reload-hands");
   player.Equipment.Cancel();
   foreach(int slot in new[]{1,2,3}){
    player.Step(.02f,new ValleyPlayer.Controls{slot=slot});
    yield return Frames(70,default);
    var hip=player.view.WorldToViewportPoint(player.Equipment.VisibleMuzzle);
    Require(player.Equipment.Selected==slot&&!player.Equipment.Aiming&&hip.z>0&&hip.x>.525f,
     "Slot "+slot+" hip muzzle stays right of screen centre: "+hip);
    if(slot!=2){
     var rear=player.view.WorldToViewportPoint(player.Equipment.MainHand.Point);
     var fore=player.Equipment.SupportHand;
     Require(rear.z>.1f&&rear.x<1&&rear.x>hip.x+.025f&&fore.HasValue&&player.hands.CurrentLeft.ContactActive,
      "Slot "+slot+" diagonal presentation: rear="+rear+" muzzle="+hip.x+" support="+fore.HasValue+" contact="+player.hands.CurrentLeft.ContactActive);
    }
    Capture("12-weapon-slot-"+slot);
    player.Step(.02f,new ValleyPlayer.Controls{aim=true});
    yield return Frames(34,default);
    var aimed=player.view.WorldToViewportPoint(player.Equipment.VisibleMuzzle);
    Require(player.Equipment.Aiming&&Mathf.Abs(aimed.x-.5f)<.075f,
     "Slot "+slot+" presents centred sights only while aiming: "+aimed);
    var rearSight=player.view.WorldToViewportPoint(player.Equipment.RearSight);
    var frontSight=player.view.WorldToViewportPoint(player.Equipment.FrontSight);
    Require(rearSight.z>0&&frontSight.z>rearSight.z&&Vector2.Distance(rearSight,frontSight)<.005f,
     "Slot "+slot+" rear and front sight points align from the camera: "+rearSight+" / "+frontSight);
    var gripError=Vector3.Distance(player.hands.CurrentRight.PalmContact,player.Equipment.MainHand.Point);
    Require(gripError<.035f,"Slot "+slot+" rear grip stays within 35 mm of its palm: "+gripError);
    CheckPads(player.hands.CurrentRight,player.Equipment.FingerTargets(false),"Slot "+slot+" rear");
    CheckPads(player.hands.CurrentLeft,player.Equipment.FingerTargets(true),"Slot "+slot+" front");
    Capture("12-weapon-aim-"+slot);
    player.Step(.02f,new ValleyPlayer.Controls{aim=true});
    yield return Frames(25,default);
    if(slot==2){
     player.Equipment.Reload();
     for(int frame=0;frame<155;frame++){
      player.Step(.02f,default);yield return null;
      if(frame==31 || frame==85 || frame==113){
       var cartridgePads=player.Equipment.FingerTargets(true);
       var hand=player.hands.CurrentLeft;
       float maxError=0;
       if(cartridgePads!=null)for(int digit=0;digit<5;digit++)
        maxError=Mathf.Max(maxError,Vector3.Distance(hand.DigitPad(digit),cartridgePads[digit]));
       Require(player.Equipment.PistolCartridgeGrip>.9f&&cartridgePads!=null&&maxError<.045f,
        "Pistol cartridge stays against the support fingers at frame "+frame+": "+maxError);
       Capture("12-pistol-cartridge-"+frame);
      }
     }
    }
   }
   var equipment=player.Equipment;
   foreach(int slot in new[]{2,1,3}){
    equipment.Select(slot);
    yield return Frames(65,default);
    foreach(bool third in new[]{false,true}){
     avatar.ThirdPerson=third;
     if(slot==1){
      int beforeShot=equipment.Ammo;
      player.Step(.02f,new ValleyPlayer.Controls{trigger=true,triggerHeld=true});
      yield return Frames(60,default);
      Require(equipment.Ammo==beforeShot-1,"Rifle has one open slot before reload");
     }
    equipment.Replenish();
    equipment.ReviewInsertionRetry=true;
    equipment.Reload();
    bool retried=false, openedByRight=false, pinchedByRight=false, closedByRight=false;
    for(int frame=0;frame<195&&equipment.Busy;frame++){
     player.Step(.02f,default);yield return null;
     if(slot==1&&equipment.RifleRearGripWeight>.98f&&equipment.RifleServiceWeight>.98f){
      openedByRight|=equipment.Action=="open"&&equipment.RifleDoorPad.HasValue;
      pinchedByRight|=equipment.LoadingCar&&equipment.LoadingGrip>.9f;
      closedByRight|=equipment.Action=="close"&&equipment.RifleDoorPad.HasValue;
     }
     if(equipment.RetryOffset>.5f&&!retried){
      retried=true;
      Capture("12-slot-"+slot+"-retry-"+(third?"third":"first"));
     }
    }
     if(slot==1) Require(openedByRight&&pinchedByRight&&closedByRight&&equipment.RifleRearGripWeight<.01f,
      "Rifle transfers the rear grip before right-hand door and miniature handling, then returns it in "+(third?"third":"first")+" person");
     Require(retried&&!equipment.Busy&&equipment.Ammo==equipment.Capacity,
      "Slot "+slot+" recovers from an insertion retry in "+(third?"third":"first")+" person");
    }
   }
   equipment.ReviewInsertionRetry=null;
   avatar.ThirdPerson=true;
   yield return Frames(4,default);
   var torsoOnScreen=player.view.WorldToViewportPoint(body.Joints[1].position);
   Require(torsoOnScreen.z>0&&torsoOnScreen.x>.53f&&torsoOnScreen.x<.75f,"Third-person camera frames Najin slightly to the right");
   Require(equipment.Visible&&body.ThirdPersonView&&body.ThirdPersonReticleOffset.magnitude<.45f,
    "Equipped third-person view projects the aim inside the camcorder frame");
   Capture("12-najin-third-person-right");
   avatar.ThirdPerson=false;
   ValleyFixture chair=null,item=null,tumbler=null,plate=null;
   var doors=new List<ValleyFixture>();
   foreach(var f in FindObjectsByType<ValleyFixture>(FindObjectsInactive.Exclude)){
    if(!chair&&f.kind=="chair")chair=f;
    if(f.CanPickup&&f.kind=="bowl")item=f;
    if(!tumbler&&f.CanPickup&&f.kind=="tumbler")tumbler=f;
    if(!plate&&f.CanPickup&&f.kind=="plate")plate=f;
    if(f.kind=="door"&&f.CanUse&&!f.IsLocked)doors.Add(f);
   }
   if(chair){
    player.Warp(chair.transform.position,chair.transform.eulerAngles.y,25);player.SendMessage("Sit",chair);yield return Frames(25,default);Capture("13-seated-feet");
    Require(player.Seated==chair&&body.Pose=="seated","map chair produces a seated body pose");
    External("14-seated-profile",1.7f);yield return Frames(3,default);
    player.Warp(spawn,0,0);yield return Frames(25,default);
   }else Require(false,"map chair available");
   if(item){
    player.Warp(item.transform.position-player.transform.forward*.45f,0,35);player.SendMessage("BeginPickup",item);yield return Frames(14,default);Capture("15-pickup-contact");
    Require(body.RightContact,"map item interaction displays a source hand");
    yield return Frames(35,default);Capture("16-carried-item");
    CheckContactArmBounds();
    int carriedVisible=VisibleHand(player.hands.CurrentRight);samples.Add("carried hand visible vertices="+carriedVisible+" "+item.kind+" pad contacts="+player.hands.CurrentRight.FixtureContactCount);
    if(item.RimGrip){
     Require(player.hands.CurrentRight.FixtureContactCount>=2,"Dish grip contacts multiple points on its rim");
     Require(player.hands.CurrentRight.FixturePenetration<=.003f,"Dish stays outside the finger segments: "+player.hands.CurrentRight.FixturePenetration);
    }
    Require(carriedVisible>30,"source hand skin is visible while carrying a map item");
    player.Step(.02f,new ValleyPlayer.Controls{toss=true});yield return Frames(40,default);
   }else Require(false,"portable map item available");
   foreach(var dish in new[]{tumbler,plate}){
    if(!dish){Require(false,"Portable dish available for grip review");continue;}
    player.Warp(dish.transform.position-player.transform.forward*.45f,0,35);
    player.SendMessage("BeginPickup",dish);
    yield return Frames(48,default);
    var contact=player.hands.CurrentRight;
    Require(player.Held==dish&&contact.FixtureContactCount>=2,
     dish.kind+" has multiple finger pad contacts: "+contact.FixtureContactCount);
    Require(contact.FixturePenetration<=.003f,dish.kind+" stays outside the finger segments: "+contact.FixturePenetration);
    Capture("16-"+dish.kind+"-grip");
    player.Step(.02f,new ValleyPlayer.Controls{toss=true});yield return Frames(40,default);
   }
   bool doorContact=false,retained=false;
   if(player.Held==null){
    player.Step(.02f,new ValleyPlayer.Controls{slot=1});yield return Frames(55,default);
    foreach(var door in doors){
     foreach(var side in new[]{1,-1}){
      var at=door.Contact+door.transform.forward*(side*.65f);
      if(!Physics.Raycast(at+Vector3.up*.4f,Vector3.down,out var floor,2.2f,
       player.interactionMask,QueryTriggerInteraction.Ignore)||floor.normal.y<.55f)continue;
      var foot=floor.point+Vector3.up*.03f;
      var delta=door.Contact-(foot+Vector3.up*1.5f);
      float heading=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
      float pitch=-Mathf.Atan2(delta.y,new Vector2(delta.x,delta.z).magnitude)*Mathf.Rad2Deg;
      player.Warp(foot,heading,pitch);yield return Frames(3,default);
      if(!Physics.Raycast(player.view.transform.position,player.view.transform.forward,out var target,2.26f,
       player.interactionMask,QueryTriggerInteraction.Collide)||target.collider.GetComponentInParent<ValleyFixture>()!=door)continue;
      player.Step(.02f,new ValleyPlayer.Controls{interact=true,interactHeld=true});
      yield return Frames(10,new ValleyPlayer.Controls{interactHeld=true});
      doorContact=player.DoorProgress>.1f&&body.LeftContact;
      retained=player.Equipment.DoorRetention&&player.Equipment.Visible&&body.RightContact;
      if(doorContact){Capture("17-door-contact");break;}
      yield return Frames(48,default);
     }
     if(doorContact)break;
    }
   }
   Require(doorContact,"E on a map door drives the visible contact hand");
   Require(retained,"Right hand retains the long launcher while the left hand opens the door");
   var attendant=player.SetAnimationDemo(true,true);
   Require(attendant&&attendant.BoneCount==18,"Practice attendant has an 18-joint skin");
   if(attendant){
    var before=attendant.Position;
    float travel=0;
    for(int i=0;i<305&&travel<.14f;i++){
     player.Step(.02f,default);yield return null;
     travel=Mathf.Max(travel,Vector3.Distance(before,attendant.Position));
    }
    Require(travel>=.14f,"Practice attendant chooses a destination and walks: "+travel);
    var lane=attendant.Position;
    var block=GameObject.CreatePrimitive(PrimitiveType.Cube);
    block.transform.position=lane+new Vector3(.85f,.6f,0);
    block.transform.localScale=new Vector3(.35f,1.25f,.55f);
    Physics.SyncTransforms();
    float detour=0;
    for(int i=0;i<100;i++){
     yield return null;
     detour=Mathf.Max(detour,Mathf.Abs(attendant.Position.z-lane.z));
    }
    Require(detour>.20f,"Attendant steers around a new obstacle: "+detour);
    Destroy(block);
    var hips=attendant.Pelvis.position;
    attendant.ReactToImpact(hips,Vector3.back,7);
    Require(!attendant.Fallen&&attendant.ImpactBlend>.25f,"Light impact plays a flinch without falling");
    yield return null;
    hips=attendant.Pelvis.position;
    attendant.ReactToImpact(hips,Vector3.back,19);
    Require(attendant.Fallen&&Vector3.Distance(hips,attendant.Pelvis.position)<.025f,
     "Strong impact hands off the same pose to a jointed ragdoll");
    for(int i=0;i<28;i++)yield return new WaitForFixedUpdate();
    Require(attendant.Fallen&&Vector3.Distance(hips,attendant.Pelvis.position)>.20f,"NPC physics moves the skinned pelvis after impact");
    var position=attendant.Pelvis.position;
    player.view.transform.position=position+new Vector3(-2.7f,1.8f,2.2f);
    player.view.transform.LookAt(position);
    Capture("20-npc-ragdoll");
    player.SetAnimationDemo(false);
   }
   for(int i=0;i<55;i++)player.sound.CycleBreath(.07f,1);
   var breath=player.sound.transform.Find("Najin breathing").GetComponent<AudioSource>();
   Require(player.sound.BreathBank=="runBreathHard"&&breath.pitch>1.2f&&breath.GetComponent<AudioHighPassFilter>(),
    "Player exertion uses the Najin breathing channel and tone");
   var bike=FindAnyObjectByType<ValleyBicycle>();
   if(bike){
    player.Warp(bike.transform.position+bike.Right*.78f,0,0);yield return Frames(3,default);
    player.Step(.02f,new ValleyPlayer.Controls{range=true});yield return Frames(35,new ValleyPlayer.Controls{move=Vector2.up});
    Capture("18-existing-bicycle-contact");
    Require(player.Bicycle==bike&&body.Pose=="cycling","existing bicycle mount uses the canonical body");
    if(player.Bicycle==bike){
     Require(body.FallSurfaces().Any(r=>r.sharedMaterial.HasProperty("_DirectionalShade")
      && r.sharedMaterial.GetFloat("_DirectionalShade")>.5f),"Najin uses directional body shading");
     bike.Body.linearVelocity=bike.Forward*5;
     for(int i=0;i<18&&player.Bicycle==bike;i++){
      player.Step(.02f,new ValleyPlayer.Controls{move=new Vector2(.8f,0)});
      yield return new WaitForFixedUpdate();
     }
     Require(player.Bicycle==bike&&Vector3.Dot(bike.transform.up,Vector3.up)>.86f,
      "Rider stays upright through a moving turn");
     var headBefore=body.Joints[2].position;
     bike.Eject(4,"play review");
     var fall=player.BicycleFall;
     Require(fall&&Vector3.Distance(fall.Head.position,headBefore)<.035f,
      "Ejection starts at the current animated head position");
     Require(fall&&fall.GetComponentsInChildren<SkinnedMeshRenderer>().Length>0,
      "Ejected rider keeps the Najin skin on physics joints");
     for(int i=0;i<16;i++){player.Step(.02f,default);yield return null;}
     if(fall){
      var start=fall.Hips.position;
      var limits=fall.GetComponentsInChildren<CharacterJoint>().Where(joint=>
       joint.gameObject==fall.Head.gameObject||joint.name.StartsWith("Boot ")).ToArray();
      Quaternion RelativeTurn(CharacterJoint joint)=>Quaternion.Inverse(joint.connectedBody.rotation)*joint.transform.rotation;
      var initialTurns=limits.Select(RelativeTurn).ToArray();
      float largestTurn=0;
      for(int i=0;i<42;i++){
       player.Step(.02f,default);yield return new WaitForFixedUpdate();
       for(int joint=0;joint<limits.Length;joint++)
        largestTurn=Mathf.Max(largestTurn,Quaternion.Angle(initialTurns[joint],RelativeTurn(limits[joint])));
      }
      Require(limits.Length==3&&largestTurn<85,"Neck and ankles avoid extreme relative rotation during the tumble: "+largestTurn);
      Require(!fall.CanRecover&&fall.LargestImpact>0,"Rider contacts the road while still in ragdoll");
      Require(Vector3.Distance(start,fall.Hips.position)>.55f,"Rider retains momentum after separating from bicycle");
      Capture("19-skinned-ragdoll");
      Require(!fall.CanRecover,"Ragdoll remains physical during its initial tumble");
      for(int i=0;i<620&&player.BicycleFall;i++){
       player.Step(.02f,default);
       yield return new WaitForFixedUpdate();
      }
     }
    }
   }
   if(!player.BicycleFall&&player.Health>25){
    player.Warp(spawn,0,0);yield return Frames(5,default);
    var beforeBlast=body.Joints[0].position;
    var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
    wall.transform.localScale=new Vector3(4,3,.30f);
    wall.transform.position=player.transform.position+Vector3.forward*3.7f+Vector3.up;
    var nearWall=wall.transform.position.z-.15f;
    player.HitByBlast(player.transform.position-player.transform.forward,.30f);
    var blastFall=player.BicycleFall;
    Require(blastFall&&Vector3.Distance(beforeBlast,blastFall.Hips.position)<.04f,
     "On-foot blast starts ragdoll in the current pose");
    if(blastFall){
     for(int i=0;i<36;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
     Require(blastFall&&Vector3.Distance(beforeBlast,blastFall.Hips.position)>1,
      "On-foot blast carries the physical body away");
     float throughWall=0;
     var probe=new Mesh();
     var surfaces=blastFall.GetComponentsInChildren<SkinnedMeshRenderer>();
     for(int i=0;i<40;i++){
      player.Step(.02f,default);yield return new WaitForFixedUpdate();
      if(i%5!=0)continue;
      foreach(var surface in surfaces){
       surface.BakeMesh(probe,true);
       foreach(var vertex in probe.vertices)
        throughWall=Mathf.Max(throughWall,surface.transform.TransformPoint(vertex).z-nearWall);
      }
     }
     Require(throughWall<.07f,"Skinned ragdoll stays on the impact side of the wall: "+throughWall);
     Destroy(probe);
     Capture("21-blast-ragdoll");
    }
    Destroy(wall);
   }else Require(false,"Player recovers from bike fall for on-foot blast review");
   Finish();
  }
  void Finish(){
   File.WriteAllText(Path.Combine(folder,"samples.txt"),string.Join("\n",samples));
   File.WriteAllText(Path.Combine(folder,"result.txt"),(failed?"FAIL\n":"PASS\n")+string.Join("\n",checks));
#if UNITY_EDITOR
   if(interactive){Debug.Log("Najin and bicycle review: "+folder);UnityEditor.EditorApplication.isPlaying=false;}
   else UnityEditor.EditorApplication.Exit(failed?1:0);
#else
   Application.Quit(failed?1:0);
#endif
  }
 }
}

namespace ValleyCamcorder
{
 internal sealed partial class ValleyCharacterDemo
 {
  internal bool ReviewReport(Vector3 point)=>memory>0&&Vector3.Distance(lastSeen,point)<.1f;
 }
}
