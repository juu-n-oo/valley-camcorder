using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
 [DefaultExecutionOrder(200)]
 public sealed class ValleyYunmi:MonoBehaviour
 {
  [Serializable] sealed class Part {public string name;public int[] meshes;}
  [Serializable] sealed class Joint {public string name;public float[] at;}
  [Serializable] sealed class SkinData {public int mesh,count;public string joints,weights;}
  [Serializable] sealed class VoiceBank {public string key;public string[] clips;public float cooldown,volume;public int priority;}
  [Serializable] sealed class VoiceRecipe {public VoiceBank[] banks;}
  [Serializable] sealed class BlinkSettings {public float close,hold,open;public float[] interval;}
  [Serializable] sealed class Skeleton {public float upperArm,forearm,thigh,shin,wristHeight,hipHeight,headHeight,ankleOffset;}
  [Serializable] sealed class FacePose {public string name,open,closed;}
  [Serializable] sealed class FaceLandmarks {public float gazeMaxX,gazeMaxY;}
  [Serializable] sealed class FacialData {public int vertices;public FacePose[] poses;public FeatureRanges ranges;public FaceLandmarks landmarks;}
  [Serializable] sealed class FeatureRanges {public int[] pupil_left,pupil_right,eye_left_upper,eye_left_lower,eye_right_upper,eye_right_lower;}
   [Serializable] sealed class ActingArm {public float[] wrist,pole,forward,up;public float curl,extension;public string hand;}
   [Serializable] sealed class ActingPose {public string name,expression;public float[] hip,torso,head;public ActingArm left,right;public float stance;}
   [Serializable] sealed class ActingTransition {public float frequency,wristFollow;}
   [Serializable] sealed class ActingCatalog {public float referenceHipHeight;public ActingTransition transition;public ActingPose[] poses;}
   [Serializable] sealed class Recipe {public ActingCatalog acting;public int revision;public Part[] parts;public Joint[] rig;public SkinData[] skins;public string[] expressions;public BlinkSettings blink;public VoiceRecipe voice;public Skeleton skeleton;public FacialData facial;}
  ValleyNajin canonical;
  ValleyPlayer player;CharacterController controller;Transform model;Recipe recipe;Transform[] bones;
  readonly Dictionary<string,Transform> parts=new();readonly Dictionary<int,Mesh> meshes=new();
  readonly Dictionary<int,SkinData> skins=new();readonly List<Mesh> ownedMeshes=new();
  readonly Dictionary<string,AudioClip[]> clips=new();readonly Dictionary<string,VoiceBank> voiceBanks=new();
  readonly Dictionary<string,float> voiceAt=new();readonly Dictionary<string,int> voiceIndex=new();
  SkinnedMeshRenderer facialRenderer;float[] facialWeights;int gazeX,gazeY;
  Vector3[] neutralFace,facialVertices;Vector3[][] facialOpened,facialClosed;
  readonly Vector2[] upperLid=new Vector2[33],lowerLid=new Vector2[33];
  readonly Dictionary<int,Vector3> footLocks=new();readonly Dictionary<int,bool> footStance=new();
  readonly Dictionary<int,Vector3> actingWrists=new();
  float blinkAt=3.1f,blinkStart=float.NegativeInfinity,blink;uint blinkSeed=731;int voicePriority;
  public float BlinkAmount=>ReviewBlink??blink;public float? ReviewBlink {get;set;}
  public string LastVoiceTake {get;private set;}
  Transform[] presentation;Vector3[] presentationAt;Quaternion[] presentationTurn;ValleyBicycle previousBike;AudioSource voice;Vector3 last;
   ActingPose activeActing;Vector3 motionHip,motionTorso,motionHead;float gestureSpeed,actingWeight;
   float age,phase,fatigue,hair,hairSpeed,hurt,relief,annoyed,cooldown,gestureAmount,actionUntil,previousYaw;
  int health=100;bool wasGround=true,wasFall;
  string actionGesture="idle",gesture="idle";
  public bool ThirdPerson {get;set;}
  public string Expression {get;private set;}="neutral";
  public string ReviewExpression {get;set;}
  public string ReviewGesture {get;set;}
  public float PonytailAngle=>hair;
  public Transform[] DeformationJoints=>canonical?canonical.Joints:bones;
  public SkinnedMeshRenderer FacialRenderer=>facialRenderer;
  public void Perform(string name,float duration=1.8f){actionGesture=name;actionUntil=age+duration;}
  static Material colour,skin,drawing;
  public static Material Colour=>colour?colour:colour=Resources.Load<Material>("ValleyYunmi/Ink");
  public static Material Drawing {get{if(!drawing){drawing=new Material(Colour){name="Yunmi fine drawing"};drawing.SetFloat("_Contour",0);}return drawing;}}
  public static Material Skin{
   get{if(!skin){skin=new Material(Colour){name="Yunmi warm hand colour"};skin.SetVector("_SolidTint",new Vector4(244/255f,204/255f,159/255f,1));}return skin;}
  }
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){var p=FindAnyObjectByType<ValleyPlayer>();if(p&&!p.GetComponent<ValleyYunmi>())p.gameObject.AddComponent<ValleyYunmi>();}
  static Vector3 Native(float[] p)=>new(p[0],p[1],-p[2]);
  static Mesh viewArmMesh;
  public static Mesh ViewArmMesh {get{if(!viewArmMesh){var data=JsonUtility.FromJson<Recipe>(Resources.Load<TextAsset>("ValleyYunmi/Character").text);int id=-1;foreach(var p in data.parts)if(p.name=="sleeve")id=p.meshes[0];foreach(var m in Resources.LoadAll<Mesh>("ValleyYunmi/Meshes"))if(m.name.StartsWith("ValleyMesh-"+id+"-",StringComparison.Ordinal))viewArmMesh=m;}return viewArmMesh;}}
  void Start(){
   player=GetComponent<ValleyPlayer>();controller=GetComponent<CharacterController>();last=transform.position;previousYaw=transform.eulerAngles.y;
   if(ValleyNajinAssets.Available){
    canonical=gameObject.AddComponent<ValleyNajin>();canonical.owner=this;
    var voiceSource=Resources.Load<TextAsset>("ValleyYunmi/Character");
    var voiceRecipe=JsonUtility.FromJson<Recipe>(voiceSource.text);
    voice=gameObject.AddComponent<AudioSource>();voice.playOnAwake=false;ValleyAudio.NearMic(voice,17);
    foreach(var bank in voiceRecipe.voice.banks){
     voiceBanks[bank.key]=bank;voiceAt[bank.key]=float.NegativeInfinity;voiceIndex[bank.key]=0;
     clips[bank.key]=Array.ConvertAll(bank.clips,n=>Resources.Load<AudioClip>("YunmiVoice/"+n));
    }
    return;
   }
   var source=Resources.Load<TextAsset>("ValleyYunmi/Character");if(!source){enabled=false;return;}
   recipe=JsonUtility.FromJson<Recipe>(source.text);
   foreach(var mesh in Resources.LoadAll<Mesh>("ValleyYunmi/Meshes"))meshes[int.Parse(mesh.name.Split('-')[1])]=mesh;
   foreach(var data in recipe.skins)skins[data.mesh]=data;
   model=new GameObject("Seo Yunmi - FBX fitted animation body").transform;bones=new Transform[recipe.rig.Length];
   for(int i=0;i<bones.Length;i++){var t=new GameObject(recipe.rig[i].name).transform;t.SetParent(model,false);t.localPosition=Native(recipe.rig[i].at);bones[i]=t;}
   foreach(var p in recipe.parts){
    if(p.name.StartsWith("sleeve",StringComparison.Ordinal)||p.name.StartsWith("face_",StringComparison.Ordinal)&&p.name!="face_neutral")continue;
    var node=new GameObject(p.name).transform;node.SetParent(model,false);parts[p.name]=node;
    foreach(var id in p.meshes){
     var surface=new GameObject("Drawing surface");surface.transform.SetParent(node,false);Renderer renderer;
     if(p.name=="face_neutral")renderer=BuildFacialRig(surface,node,meshes[id]);
     else if(skins.TryGetValue(id,out var data)&&data.count==bones.Length){
      var mesh=Instantiate(meshes[id]);ownedMeshes.Add(mesh);
      var jb=Convert.FromBase64String(data.joints);var wb=Convert.FromBase64String(data.weights);
      var joints=new ushort[jb.Length/2];var weights=new float[wb.Length/4];Buffer.BlockCopy(jb,0,joints,0,jb.Length);Buffer.BlockCopy(wb,0,weights,0,wb.Length);
      var bw=new BoneWeight[mesh.vertexCount];
      for(int v=0;v<bw.Length;v++){int a=v*4;bw[v]=new BoneWeight{boneIndex0=joints[a],boneIndex1=joints[a+1],boneIndex2=joints[a+2],boneIndex3=joints[a+3],weight0=weights[a],weight1=weights[a+1],weight2=weights[a+2],weight3=weights[a+3]};}
      mesh.boneWeights=bw;var bind=new Matrix4x4[bones.Length];for(int i=0;i<bind.Length;i++)bind[i]=Matrix4x4.Translate(-Native(recipe.rig[i].at));mesh.bindposes=bind;
      var skinned=surface.AddComponent<SkinnedMeshRenderer>();skinned.sharedMesh=mesh;skinned.bones=bones;skinned.rootBone=model;skinned.quality=SkinQuality.Bone4;
      skinned.localBounds=new Bounds(new Vector3(0,.85f,0),new Vector3(2.8f,3,2.8f));skinned.updateWhenOffscreen=true;renderer=skinned;
     }else {surface.AddComponent<MeshFilter>().sharedMesh=meshes[id];renderer=surface.AddComponent<MeshRenderer>();}
     renderer.sharedMaterial=meshes[id].name.EndsWith("-54",StringComparison.Ordinal)?Drawing:Colour;renderer.shadowCastingMode=ShadowCastingMode.Off;
    }
   }
   foreach(var side in new[]{-1,1})Clone(side<0?"left_shoe":"right_shoe","shoe");
   ClipCyclePart("cycle_body","body",1.29f);ClipCyclePart("cycle_shirt","shirt",1.30f);
   parts["shoe"].gameObject.SetActive(false);parts["hand"].gameObject.SetActive(false);parts["hand_relaxed"].gameObject.SetActive(false);
   voice=gameObject.AddComponent<AudioSource>();voice.playOnAwake=false;ValleyAudio.NearMic(voice,17);voice.volume=.62f;
   foreach(var bank in recipe.voice.banks){
    voiceBanks[bank.key]=bank;voiceAt[bank.key]=float.NegativeInfinity;voiceIndex[bank.key]=0;
    clips[bank.key]=Array.ConvertAll(bank.clips,n=>Resources.Load<AudioClip>("YunmiVoice/"+n));
   }
   presentation=new[]{player.Equipment.PresentationRoot,player.hands.left.frame,player.hands.right.frame};presentationAt=new Vector3[presentation.Length];presentationTurn=new Quaternion[presentation.Length];
  }
  SkinnedMeshRenderer BuildFacialRig(GameObject surface,Transform node,Mesh source){
   var mesh=Instantiate(source);ownedMeshes.Add(mesh);mesh.MarkDynamic();neutralFace=mesh.vertices;
   facialVertices=(Vector3[])neutralFace.Clone();facialOpened=new Vector3[recipe.facial.poses.Length][];facialClosed=new Vector3[recipe.facial.poses.Length][];
   if(neutralFace.Length!=recipe.facial.vertices)throw new InvalidOperationException("Yunmi facial target topology differs from the drawing surface");
   var bw=new BoneWeight[mesh.vertexCount];for(int i=0;i<bw.Length;i++)bw[i]=new BoneWeight{weight0=1};
   mesh.boneWeights=bw;mesh.bindposes=new[]{Matrix4x4.identity};
   for(int poseIndex=0;poseIndex<recipe.facial.poses.Length;poseIndex++)foreach(var closed in new[]{false,true}){
    var pose=recipe.facial.poses[poseIndex];
    var bytes=Convert.FromBase64String(closed?pose.closed:pose.open);var xyz=new float[bytes.Length/4];Buffer.BlockCopy(bytes,0,xyz,0,bytes.Length);
    var points=new Vector3[mesh.vertexCount];var delta=new Vector3[mesh.vertexCount];
    for(int i=0;i<delta.Length;i++){points[i]=new Vector3(xyz[i*3],xyz[i*3+1],-xyz[i*3+2]);delta[i]=points[i]-neutralFace[i];}
    if(closed)facialClosed[poseIndex]=points;else facialOpened[poseIndex]=points;
    mesh.AddBlendShapeFrame(pose.name+(closed?"_Blink":"_Open"),100,delta,null,null);
   }
   var dx=new Vector3[mesh.vertexCount];var dy=new Vector3[mesh.vertexCount];
   foreach(var range in new[]{recipe.facial.ranges.pupil_left,recipe.facial.ranges.pupil_right})
    for(int i=range[0];i<range[1];i++){dx[i]=Vector3.right*recipe.facial.landmarks.gazeMaxX;dy[i]=Vector3.up*recipe.facial.landmarks.gazeMaxY;}
   gazeX=mesh.blendShapeCount;mesh.AddBlendShapeFrame("Gaze_X",100,dx,null,null);
   gazeY=mesh.blendShapeCount;mesh.AddBlendShapeFrame("Gaze_Y",100,dy,null,null);
   facialWeights=new float[recipe.expressions.Length];facialWeights[0]=1;
   facialRenderer=surface.AddComponent<SkinnedMeshRenderer>();facialRenderer.sharedMesh=mesh;facialRenderer.bones=new[]{node};facialRenderer.rootBone=node;
   facialRenderer.localBounds=new Bounds(Vector3.zero,new Vector3(.4f,.4f,.4f));facialRenderer.updateWhenOffscreen=true;return facialRenderer;
  }
  Vector3 FacialPosition(int index,float amount){
   var point=neutralFace[index];
   for(int e=0;e<facialWeights.Length;e++)if(facialWeights[e]>.00001f)
    point+=(Vector3.LerpUnclamped(facialOpened[e][index],facialClosed[e][index],amount)-neutralFace[index])*facialWeights[e];
   return point;
  }
  static float LidHeight(Vector2[] line,int count,float x){
   if(x<=line[0].x)return line[0].y;
   for(int i=1;i<count;i++)if(x<=line[i].x){
    var a=line[i-1];var b=line[i];return Mathf.Lerp(a.y,b.y,Mathf.Clamp01((x-a.x)/Mathf.Max(1e-9f,b.x-a.x)));
   }return line[count-1].y;
  }
  void ClipIris(int[] pupil,int[] upper,int[] lower,float amount,Vector3 gaze){
   // A fully closed blink retains the authored collapsed iris exactly.
   if(amount>=.99999f){for(int i=pupil[0];i<pupil[1];i++)facialVertices[i]=neutralFace[i];return;}
   int count=(upper[1]-upper[0])/2;
   for(int j=0;j<count;j++){
    int u=upper[0]+j*2,l=lower[0]+j*2;
    upperLid[j]=(Vector2)((FacialPosition(u,amount)+FacialPosition(u+1,amount))*.5f);
    lowerLid[j]=(Vector2)((FacialPosition(l,amount)+FacialPosition(l+1,amount))*.5f);
   }
   const float margin=.0007f;
   for(int i=pupil[0];i<pupil[1];i++){
    var point=FacialPosition(i,amount)+gaze;
    float x=Mathf.Clamp(point.x,upperLid[0].x+margin,upperLid[count-1].x-margin);
    float bottom=LidHeight(lowerLid,count,x),top=LidHeight(upperLid,count,x);
    float inset=Mathf.Min(margin,Mathf.Max(0,(top-bottom)*.25f));
    float y=Mathf.Clamp(point.y,bottom+inset,Mathf.Max(bottom+inset,top-inset));
    // Keep GPU expression weights; correct only pupil base positions by the
    // difference between the blended/gazing iris and the expressive lid boundary.
    facialVertices[i]=neutralFace[i]+new Vector3(x-point.x,y-point.y,0);
   }
  }
  void ClipFacialGaze(float amount,float x,float y){
   var ranges=recipe.facial.ranges;
   var offset=new Vector3(x*recipe.facial.landmarks.gazeMaxX,y*recipe.facial.landmarks.gazeMaxY,0);
   ClipIris(ranges.pupil_left,ranges.eye_left_upper,ranges.eye_left_lower,amount,offset);
   ClipIris(ranges.pupil_right,ranges.eye_right_upper,ranges.eye_right_lower,amount,offset);
   facialRenderer.sharedMesh.vertices=facialVertices;
  }
  Transform Clone(string key,string source){var t=Instantiate(parts[source],model);t.name=key;parts[key]=t;return t;}
  public bool Say(string key){
   if(!voiceBanks.TryGetValue(key,out var bank)||age-voiceAt[key]<bank.cooldown)return false;
   if(cooldown>0&&bank.priority<3)return false;
   if(voice.isPlaying&&bank.priority<=voicePriority)return false;
   int index=voiceIndex[key]%bank.clips.Length;var clip=clips[key][index];if(!clip)return false;
   voiceAt[key]=age;voiceIndex[key]++;LastVoiceTake=bank.clips[index];cooldown=.20f;voicePriority=bank.priority;
   voice.Stop();voice.clip=clip;voice.volume=bank.volume;voice.Play();return true;
  }
  void BlinkStep(){
   if(age>=blinkAt){
    blinkStart=age;blinkSeed=unchecked(blinkSeed*1664525u+1013904223u);
    var range=recipe.blink.interval;blinkAt=age+(range[0]+(range[1]-range[0])*(blinkSeed/4294967296f))*(fatigue>.65f?.85f:1);
   }
   var t=age-blinkStart;var b=recipe.blink;
   blink=t<b.close?Mathf.SmoothStep(0,1,t/b.close):t<b.close+b.hold?1:t<b.close+b.hold+b.open?1-Mathf.SmoothStep(0,1,(t-b.close-b.hold)/b.open):0;
  }
  void Bone(int i,Vector3 at,Quaternion rotation,Vector3? scale=null){bones[i].SetLocalPositionAndRotation(at,rotation);bones[i].localScale=scale??Vector3.one;}
  void Limb(int i,Vector3 a,Vector3 b,float length,Vector3? sharedX=null){
   var rotation=Quaternion.FromToRotation(Vector3.down,b-a);
   if(sharedX.HasValue){
    var up=(a-b).normalized;var x=Vector3.ProjectOnPlane(sharedX.Value,up);
    if(x.sqrMagnitude<1e-12f)x=Vector3.Cross(up,Vector3.right);
    rotation=Quaternion.LookRotation(Vector3.Cross(x.normalized,up),up);
   }
   Bone(i,a,rotation,new Vector3(1,(b-a).magnitude/length,1));
  }
  static Vector3 BendAxis(Vector3 a,Vector3 b,Vector3 c){
   var up=(a-b).normalized;var fallback=Vector3.Cross(up,Vector3.forward);
   if(fallback.sqrMagnitude<1e-12f)fallback=Vector3.Cross(up,Vector3.right);
   var axis=Vector3.Cross(b-a,c-b);if(axis.sqrMagnitude<1e-12f)axis=fallback;
   return (Vector3.Dot(axis,fallback)<0?-axis:axis).normalized;
  }
  void Set(string key,Vector3 at,Quaternion rotation){var t=parts[key];t.SetLocalPositionAndRotation(at,rotation);t.localScale=Vector3.one;}
   ActingArm ArmPose(int side)=>activeActing==null?null:side<0?activeActing.left:activeActing.right;
   static Vector3 Triplet(float[] p)=>p?.Length==3?new Vector3(p[0],p[1],p[2]):Vector3.zero;
   void Hand(int side,Vector3 wrist,Vector3 forward,float openness,float dt){
    var hand=side<0?player.hands.left:player.hands.right;var arm=ArmPose(side);
    var up=new Vector3(-side,.08f,.18f);float grasp=(.27f+.017f*Mathf.Sin(age*1.7f+side))*(1-openness);
    if(arm!=null&&actingWeight>0){
     if(arm.forward?.Length==3)forward=Vector3.Slerp(forward,Native(arm.forward).normalized,actingWeight);
     if(arm.up?.Length==3)up=Vector3.Slerp(up,Native(arm.up).normalized,actingWeight);
     grasp=Mathf.Lerp(grasp,arm.curl,actingWeight);
    }
    hand.FullBodyPose(model.TransformPoint(wrist),model.TransformDirection(forward),model.TransformDirection(up),grasp,dt);
    if(arm!=null&&actingWeight>0)hand.ActingPose(arm.hand,actingWeight,dt);
    else if(arm==null&&gesture=="think"&&side<0)hand.PointIndex(model.TransformPoint(wrist+forward*.125f));
   }
  void Extras(Vector3 hip,Quaternion rotation){
   foreach(var i in new[]{15,16,17,18})Bone(i,hip+rotation*(Native(recipe.rig[i].at)-Native(recipe.rig[0].at)),rotation);
   foreach(var pair in new[]{new[]{4,23},new[]{6,24},new[]{8,25},new[]{10,26}}){var b=bones[pair[0]];float length=pair[0]<7?recipe.skeleton.forearm:recipe.skeleton.shin;Bone(pair[1],b.localPosition+b.localRotation*(Vector3.down*length*.5f),b.localRotation);}
  }
  void Tail(Vector3 head,Quaternion rotation,float speed){
   var tail=Matrix4x4.TRS(head,rotation,Vector3.one);
   for(int i=0;i<4;i++){
    var delta=Native(recipe.rig[11+i].at)-Native(recipe.rig[i==0?2:10+i].at);
    tail*=Matrix4x4.TRS(delta,Quaternion.Euler(-hair*(i==0?1:.22f)*Mathf.Rad2Deg,i==0?-Mathf.Sin(phase*.43f)*Mathf.Min(.1f,speed*.02f)*Mathf.Rad2Deg:0,Mathf.Sin(age*1.5f-i*.3f)*.69f),Vector3.one);
    Bone(11+i,tail.GetColumn(3),tail.rotation);
   }
  }
  void Faces(Vector3 head,Quaternion turn,bool full,float dt){
   parts["shirt"].gameObject.SetActive(true);parts["cycle_body"].gameObject.SetActive(false);parts["cycle_shirt"].gameObject.SetActive(false);
   Set("head",head,turn);Set("hair",head,turn);Set("face_neutral",head,turn);parts["face_neutral"].gameObject.SetActive(full);
   var face=ReviewExpression??Expression;int target=Array.IndexOf(recipe.expressions,face);if(target<0)target=0;
   float alpha=ReviewExpression!=null?1:1-Mathf.Exp(-dt*16);float amount=Mathf.Clamp01(BlinkAmount);
   for(int i=0;i<facialWeights.Length;i++){
    facialWeights[i]=Mathf.Lerp(facialWeights[i],i==target?1:0,alpha);
    facialRenderer.SetBlendShapeWeight(i*2,facialWeights[i]*(1-amount)*100);
    facialRenderer.SetBlendShapeWeight(i*2+1,facialWeights[i]*amount*100);
   }
   float yaw=player.transform.eulerAngles.y;float gaze=Mathf.Clamp(-Mathf.DeltaAngle(previousYaw,yaw)*Mathf.Deg2Rad/Mathf.Max(.001f,dt)*.055f,-.7f,.7f);previousYaw=yaw;
   facialRenderer.SetBlendShapeWeight(gazeX,gaze*(1-amount)*100);facialRenderer.SetBlendShapeWeight(gazeY,0);
   ClipFacialGaze(amount,gaze*(1-amount),0);
   Set("body",Vector3.zero,Quaternion.identity);
   foreach(var key in new[]{"body","hair","ponytail"})parts[key].gameObject.SetActive(full);
   foreach(var key in new[]{"head","neck","arms"})parts[key].gameObject.SetActive(false);parts["legs"].gameObject.SetActive(!full);
  }
  Vector3 ContactFoot(int side,Vector3 foot,bool stance,bool enabled){
   if(!enabled){footLocks.Remove(side);footStance.Remove(side);return foot;}
   var world=model.TransformPoint(foot);
   if(stance){
    if(!footStance.TryGetValue(side,out var wasStance)||!wasStance||Vector3.Distance(world,footLocks[side])>.68f)footLocks[side]=world;
    footStance[side]=true;var held=model.InverseTransformPoint(footLocks[side]);held.y=foot.y;return held;
   }
   footStance[side]=false;footLocks[side]=world;return foot;
  }
  internal string CanonicalGesture=>ReviewGesture??(age<actionUntil?actionGesture:"idle");
  internal void CanonicalStep(float dt){age+=dt;cooldown=Mathf.Max(0,cooldown-dt);Expression="neutral";}
  void LateUpdate(){
    using var frameTimer=new FieldTrace.Measurement("Yunmi.LateUpdate");
   if(canonical)return;
   if(!model||!player)return;
   if(player.PlaybackStarted&&!player.PhoneActive&&!player.Paused&&Input.GetKeyDown(KeyCode.V))ThirdPerson=!ThirdPerson;
   if(player.PlaybackStarted&&!player.PhoneActive&&!player.Paused&&Input.GetKeyDown(KeyCode.G))Perform("wave");
   var dt=Mathf.Min(.1f,Time.deltaTime);age+=dt;cooldown=Mathf.Max(0,cooldown-dt);hurt=Mathf.Max(0,hurt-dt);relief=Mathf.Max(0,relief-dt);annoyed=Mathf.Max(0,annoyed-dt);
   var velocity=dt>.00001f?(player.transform.position-last)/dt:Vector3.zero;last=player.transform.position;
   var bike=player.Bicycle;bool riding=bike!=null,falling=player.Incapacitated||player.BicycleFall;
   var speed=riding?Mathf.Abs(bike.Speed):new Vector2(velocity.x,velocity.z).magnitude;var effort=riding?bike.Motion.Effort:Mathf.InverseLerp(2.8f,5.1f,speed);
   fatigue=Mathf.Lerp(fatigue,effort,1-Mathf.Exp(-dt*(effort>fatigue?.45f:.20f)));phase+=speed*dt*3.7f;
   var target=Mathf.Clamp(-velocity.y*.055f+Mathf.Sin(phase)*Mathf.Min(.18f,speed*.032f),-.4f,.45f);
   hairSpeed+=(target-hair)*29*dt;hairSpeed*=Mathf.Exp(-dt*5.8f);hair+=hairSpeed*dt;
   if(player.Health<health){hurt=1.2f;annoyed=2.5f;Say("hurt");}
   if(falling&&!wasFall)Say("fall");if(!falling&&wasFall){relief=2;Say("recover");}
   bool grounded=controller&&controller.isGrounded;if(wasGround&&!grounded&&!riding&&!player.Swimming&&velocity.y>1.2f)Say("jump");if(fatigue>.75f)Say("exert");
   bool idleActing=!riding&&!falling&&speed<.18f;
   var wanted=ReviewGesture??(actionUntil>age?actionGesture:idleActing&&age%19>11&&age%19<13?"think":"idle");
   if(wanted!="idle"||gestureAmount<.001f)gesture=wanted;
   var frequency=recipe.acting?.transition?.frequency??12f;var targetBlend=wanted=="idle"?0f:1f;
   var change=gestureAmount-targetBlend;var decay=Mathf.Exp(-frequency*dt);var blendStep=(gestureSpeed+frequency*change)*dt;
   gestureAmount=Mathf.Clamp01(targetBlend+(change+blendStep)*decay);gestureSpeed=(gestureSpeed-frequency*blendStep)*decay;
   activeActing=null;if(recipe.acting?.poses!=null)foreach(var pose in recipe.acting.poses)if(pose.name==gesture){activeActing=pose;break;}
   var actingAmount=ReviewGesture!=null?1:gestureAmount;var motionAlpha=ReviewGesture!=null?1:1-Mathf.Exp(-dt*11);
   ActingPose baseActing=null;if(recipe.acting?.poses!=null)foreach(var pose in recipe.acting.poses)if(pose.name=="idle"){baseActing=pose;break;}
   motionHip=Vector3.Lerp(motionHip,Vector3.Lerp(Triplet(baseActing?.hip),Triplet(activeActing?.hip),actingAmount),motionAlpha);
   motionTorso=Vector3.Lerp(motionTorso,Vector3.Lerp(Triplet(baseActing?.torso),Triplet(activeActing?.torso),actingAmount),motionAlpha);
   motionHead=Vector3.Lerp(motionHead,Vector3.Lerp(Triplet(baseActing?.head),Triplet(activeActing?.head),actingAmount),motionAlpha);
   Expression=hurt>0?"hurt":falling?"surprised":relief>0?"smile":annoyed>0?"angry":player.Underwater?"focused":fatigue>.62f?"tired":effort>.35f?"focused":"neutral";
   if(idleActing&&gestureAmount>.35f&&hurt<=0&&annoyed<=0)Expression=activeActing?.expression??(gesture=="wave"?"smile":gesture=="think"?"side_eye":gesture=="surprise"?"surprised":gesture=="laugh"?"laugh":Expression);
   BlinkStep();health=player.Health;wasGround=grounded;wasFall=falling;
   model.SetPositionAndRotation(riding?bike.transform.position:player.transform.position-(ThirdPerson?Vector3.zero:player.transform.forward*.14f),riding?Quaternion.LookRotation(bike.Forward,bike.transform.up):player.transform.rotation);
   if(riding){PoseCycle(bike,dt,speed);}else{
   var lengths=recipe.skeleton;var run=Mathf.InverseLerp(2.8f,5,speed);var stride=riding?0:Mathf.Min(.58f,speed*.12f);var wave=Mathf.Sin(phase);
   var duck=player.Prone?0:ValleyNajin.Crouched(controller)?.36f:0;
   var idle=!riding&&!falling?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,1.1f,speed)):0;
   var hip=new Vector3((-.008f+Mathf.Sin(age*.43f)*.004f)*idle,(player.Prone?.27f:lengths.hipHeight-.005f*idle-duck)+Mathf.Abs(wave)*stride*.020f+Mathf.Sin(age*1.9f)*.0024f,-.004f*idle);
   actingWeight=!riding&&!falling&&!player.Prone?idle*(gesture=="idle"||ReviewGesture!=null?1:gestureAmount):0;
   if(actingWeight>0)hip+=new Vector3(motionHip.x,motionHip.y,-motionHip.z)*idle;
   if(riding)hip=model.InverseTransformPoint(bike.visualRider.HipCenter);
   var upperTurn=riding?Quaternion.Euler(bike.visualRider.PoseData.Lean*Mathf.Rad2Deg,0,0):Quaternion.Euler(player.Prone?83:(3.72f+3.15f*run)*run-motionTorso.x*idle,
    -wave*stride*4.58f-motionTorso.y*idle,falling?14.3f:wave*stride*2.0f+Mathf.Sin(age*.57f)*.573f*idle+motionTorso.z*idle);
   Bone(0,hip,Quaternion.Euler(0,wave*stride*2.29f,0));Bone(1,hip+upperTurn*(Native(recipe.rig[1].at)-Native(recipe.rig[0].at)),upperTurn);
   var head=hip+upperTurn*(Native(recipe.rig[2].at)-Native(recipe.rig[0].at));var headTurn=upperTurn*Quaternion.Euler(-motionHead.x*idle-run*2.0f,
    -Mathf.Sin(age*.37f)*1.03f*idle+wave*stride*2.52f-motionHead.y*idle,
    hurt>.2f?-3.15f:Mathf.Sin(age*.73f)*.69f+motionHead.z*idle);Bone(2,head,headTurn);
   bool externalHands=ThirdPerson&&(player.Equipment.Visible||riding)&&!falling;
   for(int side=-1;side<=1;side+=2){
    int u=side<0?3:5,l=u+1,t=side<0?7:9,s=t+1,footidx=side<0?19:20;var prefix=side<0?"left":"right";var a=phase+(side>0?Mathf.PI:0);var step=Mathf.Sin(a);
    var foot=riding?model.InverseTransformPoint(side<0?bike.visualRider.LeftFoot:bike.visualRider.RightFoot):new Vector3(side*.077f,.003f+(grounded?Mathf.Max(0,step)*stride*.27f:.08f),player.Prone?-.68f:Mathf.Cos(a)*stride*.52f+.026f-side*.009f*idle);
    if(activeActing!=null&&actingWeight>0)foot.z-=side*activeActing.stance*actingWeight;
    foot=ContactFoot(side,foot,step<=0,!riding&&!falling&&!player.Prone&&grounded&&speed>.25f);
    var h=hip+Vector3.right*(side*.07f);var ankle=foot+Vector3.up*lengths.ankleOffset;var knee=ValleyBicycleRider.Knee(h,ankle,new Vector3(side*.12f,0,1),lengths.thigh,lengths.shin);
    Limb(t,h,knee,lengths.thigh);Limb(s,knee,ankle,lengths.shin);Bone(footidx,ankle,Quaternion.identity);Bone(footidx+2,foot+new Vector3(0,.04f,.12f),Quaternion.identity);
    Set(prefix+"_shoe",foot,Quaternion.Euler(-Mathf.Max(0,-step)*stride*5.73f,side*2.58f*idle,0));
    var shoulder=hip+upperTurn*(Native(recipe.rig[u].at)-Native(recipe.rig[0].at));
    var wrist=hip+new Vector3(side*(.163f+Mathf.Sin(age*.9f)*.0012f),lengths.wristHeight-lengths.hipHeight+(.018f+side*.008f)*idle,.008f-Mathf.Sin(a)*stride*.40f);
    var amount=gesture=="idle"||ReviewGesture!=null?1:gestureAmount;
     var arm=ArmPose(side);
    if(arm!=null&&actingWeight>0){
     var goal=Native(arm.wrist)+hip-Vector3.up*recipe.acting.referenceHipHeight;
     if(gesture=="wave"&&side>0)goal.x+=.012f*Mathf.Sin(age*5.2f);
     wrist=Vector3.Lerp(wrist,goal,amount*idle);
    }else if(arm==null){
     if(gesture=="wave"&&side>0)wrist=Vector3.Lerp(wrist,new Vector3(.32f+.025f*Mathf.Sin(age*7),1.48f-duck,.15f),amount);
     if(gesture=="think"&&side<0)wrist=Vector3.Lerp(wrist,new Vector3(-.035f,1.305f-duck,.130f),amount);
     if(gesture=="surprise")wrist=Vector3.Lerp(wrist,new Vector3(side*.21f,1.35f-duck,.20f),amount);
    }
   if(player.Prone)wrist=new Vector3(side*.21f,.13f,.63f);
    var liveHand=side<0?player.hands.left:player.hands.right;bool live=externalHands&&liveHand.model.gameObject.activeInHierarchy;
    if(!live&&!riding&&ReviewGesture==null){
     var previous=actingWrists.TryGetValue(side,out var old)?old:wrist;
     wrist=Vector3.Lerp(previous,wrist,1-Mathf.Exp(-dt*14));actingWrists[side]=wrist;
    }
    if(live)wrist=model.InverseTransformPoint(liveHand.frame.position);
    else if(riding)wrist=model.InverseTransformPoint(bike.Steered(new Vector3(-side*.239f,1.015f,.278f)));
    var reach=wrist-shoulder;var extra=Mathf.Clamp(reach.magnitude-(lengths.upperArm+lengths.forearm-.008f),0,.17f);
    if(live||riding)shoulder+=reach.normalized*extra;
    else if(extra>0)wrist=shoulder+reach.normalized*(lengths.upperArm+lengths.forearm-.006f);
    var acting=arm==null&&!live&&!riding&&(gesture=="wave"&&side>0||gesture=="think"&&side<0||gesture=="surprise")?amount:0;
    var pole=arm!=null&&actingWeight>0?Native(arm.pole):new Vector3(side*(.20f+.15f*acting),-.08f-.92f*acting,-.90f+1.20f*acting);
    var elbow=ValleyBicycleRider.Knee(shoulder,wrist,pole,lengths.upperArm,lengths.forearm);
    var sharedX=BendAxis(shoulder,elbow,wrist);Limb(u,shoulder,elbow,lengths.upperArm,sharedX);Limb(l,elbow,wrist,lengths.forearm,sharedX);
    if(ThirdPerson&&!live)Hand(side,wrist,(wrist-elbow).normalized,(gesture=="wave"&&side>0||gesture=="surprise")?amount:0,dt);
   }
   Extras(hip,upperTurn);Tail(head,headTurn,speed);Faces(head,headTurn,ThirdPerson,dt);
   }
   if(riding&&previousBike!=bike){previousBike=bike;bike.visualRider.UseYunmiBody();}
   if(player.BicycleFall)PoseFall(player.BicycleFall,dt);
   if(ThirdPerson){
    bool stale=presentation==null;if(!stale)foreach(var t in presentation)if(!t){stale=true;break;}
    if(stale)presentation=new[]{player.Equipment.PresentationRoot,player.hands.left.frame,player.hands.right.frame};
    for(var i=0;i<presentation.Length;i++){presentationAt[i]=presentation[i].position;presentationTurn[i]=presentation[i].rotation;}
    player.hands.HideViewArms();
    var view=player.view.transform;var focus=player.BicycleFall?player.BicycleFall.Hips.position+Vector3.up*.2f:riding?bike.visualRider.HipCenter+model.up*.20f:model.TransformPoint(new Vector3(0,1.06f,0));
    if(riding)player.BicycleOrbit(view,focus);
    else{
     var desired=focus-view.forward*2.75f+Vector3.up*.28f;
     if(Physics.SphereCast(focus,.12f,(desired-focus).normalized,out var hit,2.8f,Physics.DefaultRaycastLayers&~(1<<27),QueryTriggerInteraction.Ignore))desired=Vector3.Lerp(focus,desired,Mathf.Max(.12f,(hit.distance-.1f)/2.8f));
     view.SetPositionAndRotation(desired,Quaternion.LookRotation(focus-desired));
    }
    for(var i=0;i<presentation.Length;i++)presentation[i].SetPositionAndRotation(presentationAt[i],presentationTurn[i]);
   }
  }
  ValleyCycleAnatomy.Frame legacyBicycleAnatomy;
  public ValleyCycleAnatomy.Frame BicycleAnatomy {get=>canonical?canonical.BicycleAnatomy:legacyBicycleAnatomy;private set=>legacyBicycleAnatomy=value;}
  void ClipCyclePart(string key,string source,float cutoff){
   var node=Clone(key,source);
   foreach(var renderer in node.GetComponentsInChildren<SkinnedMeshRenderer>()){
    var mesh=Instantiate(renderer.sharedMesh);ownedMeshes.Add(mesh);var vv=mesh.vertices;
    for(int sub=0;sub<mesh.subMeshCount;sub++){
     var old=mesh.GetTriangles(sub);var triangles=new List<int>();
     for(int i=0;i<old.Length;i+=3)if(vv[old[i]].y<cutoff&&vv[old[i+1]].y<cutoff&&vv[old[i+2]].y<cutoff){triangles.Add(old[i]);triangles.Add(old[i+1]);triangles.Add(old[i+2]);}
     mesh.SetTriangles(triangles,sub,false);
    }
    renderer.sharedMesh=mesh;
   }
   node.gameObject.SetActive(false);
  }
  void PoseCycle(ValleyBicycle bike,float dt,float speed){
   actingWeight=0;var frame=BicycleAnatomy=ValleyCycleAnatomy.FromBike(bike);var lengths=recipe.skeleton;
   Vector3 Local(Vector3 p)=>model.InverseTransformPoint(ValleyCycleAnatomy.WorldPoint(bike,p));
   Quaternion Turn(Matrix4x4 m){
    var forward=model.InverseTransformDirection(ValleyCycleAnatomy.WorldDirection(bike,m.MultiplyVector(Vector3.forward)));
    var up=model.InverseTransformDirection(ValleyCycleAnatomy.WorldDirection(bike,m.MultiplyVector(Vector3.up)));
    return Quaternion.LookRotation(forward,up);
   }
   Vector3 Offset(int i)=>ValleyCycleAnatomy.Flip(new Vector3(recipe.rig[i].at[0]-recipe.rig[0].at[0],recipe.rig[i].at[1]-recipe.rig[0].at[1],recipe.rig[i].at[2]-recipe.rig[0].at[2]));
   void Upper(int i,Matrix4x4 matrix)=>Bone(i,Local(matrix.MultiplyPoint3x4(Offset(i))),Turn(matrix));
   Bone(0,Local(frame.Hip),Quaternion.identity);
   var p=frame.Pose;
   var spine=ValleyCycleAnatomy.Transform(frame.Hip+p.Chest*.45f,p.Lean*.55f,p.Turn*.45f,p.Roll*.45f);
   Upper(15,spine);Upper(1,frame.TorsoMatrix);Upper(16,frame.TorsoMatrix);Upper(17,frame.TorsoMatrix);Upper(18,frame.TorsoMatrix);
   Bone(2,Local(frame.Head),Turn(frame.HeadMatrix));
   foreach(var arm in new[]{frame.Left,frame.Right}){
    bool left=arm.Side>0;int u=left?3:5,l=u+1,t=left?7:9,s=t+1,foot=left?19:20;
    var h=Local(arm.Hip);var knee=Local(arm.Knee);var ankle=Local(arm.Ankle);
    var shoulder=Local(arm.Shoulder);var elbow=Local(arm.Elbow);var wrist=Local(arm.Wrist);
    var axis=BendAxis(shoulder,elbow,wrist);Limb(u,shoulder,elbow,lengths.upperArm,axis);Limb(l,elbow,wrist,lengths.forearm,axis);
    var legAxis=BendAxis(h,knee,ankle);Limb(t,h,knee,lengths.thigh,legAxis);Limb(s,knee,ankle,lengths.shin,legAxis);
    var shoeTurn=Turn(arm.ShoeMatrix);Bone(foot,ankle,shoeTurn);
    Bone(foot+2,Local(arm.ShoeMatrix.MultiplyPoint3x4(new Vector3(0,.040f,.12f))),shoeTurn);
    Set(left?"left_shoe":"right_shoe",Local(arm.Shoe),shoeTurn);
    foreach(var pair in new[]{new[]{l,left?23:24},new[]{s,left?25:26}}){
     var b=bones[pair[0]];var length=pair[0]==l?lengths.forearm:lengths.shin;
     Bone(pair[1],b.localPosition+b.localRotation*(Vector3.down*length*.5f),b.localRotation);
    }
   }
   var head=Local(frame.Head);var headTurn=Turn(frame.HeadMatrix);Tail(head,headTurn,speed);Faces(head,headTurn,ThirdPerson,dt);
   parts["legs"].gameObject.SetActive(false);parts["shirt"].gameObject.SetActive(ThirdPerson);
   parts["cycle_body"].gameObject.SetActive(!ThirdPerson);parts["cycle_shirt"].gameObject.SetActive(!ThirdPerson);
  }


  ValleyRiderRagdoll posedFall;Dictionary<string,Transform> fallBones;
  void PoseFall(ValleyRiderRagdoll fall,float dt){
   if(posedFall!=fall){posedFall=fall;fallBones=new();foreach(var body in fall.GetComponentsInChildren<Rigidbody>())fallBones[body.name]=body.transform;foreach(var r in fall.GetComponentsInChildren<Renderer>(true))r.enabled=false;}
   Vector3 Local(Vector3 p)=>model.InverseTransformPoint(p);
   Quaternion Turn(Quaternion q)=>Quaternion.Inverse(model.rotation)*q;
   var hips=fall.Hips.transform;var torso=fallBones["Torso"];var hp=Local(hips.position);var tq=Turn(torso.rotation);
   Bone(0,hp,Turn(hips.rotation));Bone(1,Local(torso.position),tq);
   foreach(var side in new[]{-1,1}){
    var prefix=side>0?"left":"right";int u=side>0?3:5,t=side>0?7:9,footidx=side>0?19:20;
    var upper=fallBones["Upper arm "+side];var fore=fallBones["Forearm "+side];var thigh=fallBones["Thigh "+side];var shin=fallBones["Shin "+side];
    void Span(int i,Transform body,float length,float span){var a=body.position-body.up*(span*.5f);var b=body.position+body.up*(span*.5f);Limb(i,Local(a),Local(b),length);}
    var lengths=recipe.skeleton;Span(u,upper,lengths.upperArm,.325f*upper.localScale.y);Span(u+1,fore,lengths.forearm,.296f*fore.localScale.y);Span(t,thigh,lengths.thigh,.42f*thigh.localScale.y);Span(t+1,shin,lengths.shin,.43f*shin.localScale.y);
    var boot=fallBones["Boot "+side];var shoe=parts[prefix+"_shoe"];shoe.SetPositionAndRotation(boot.position-boot.up*lengths.ankleOffset,boot.rotation);
    Bone(footidx,Local(boot.position),Turn(boot.rotation));Bone(footidx+2,bones[footidx].localPosition+new Vector3(0,-.074f,.12f),Turn(boot.rotation));
    var wrist=fore.position+fore.up*(.148f*fore.localScale.y);if(ThirdPerson)Hand(side>0?-1:1,Local(wrist),model.InverseTransformDirection(fore.up),0,dt);
   }
   var h=Local(fall.Head.transform.position);var q=Turn(fall.Head.transform.rotation);Bone(2,h,q);Extras(hp,tq);Tail(h,q,0);Faces(h,q,ThirdPerson,dt);
  }
  void OnDestroy(){if(model)Destroy(model.gameObject);foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);}
 }
}
