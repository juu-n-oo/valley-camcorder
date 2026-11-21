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
  [Serializable] sealed class Recipe {public int revision;public Part[] parts;public Joint[] rig;public SkinData[] skins;public string[] expressions;public BlinkSettings blink;public VoiceRecipe voice;}
  ValleyPlayer player;CharacterController controller;Transform model;Recipe recipe;Transform[] bones;
  readonly Dictionary<string,Transform> parts=new();readonly Dictionary<int,Mesh> meshes=new();
  readonly Dictionary<int,SkinData> skins=new();readonly List<Mesh> ownedMeshes=new();
  readonly Dictionary<string,AudioClip[]> clips=new();readonly Dictionary<string,VoiceBank> voiceBanks=new();
  readonly Dictionary<string,float> voiceAt=new();readonly Dictionary<string,int> voiceIndex=new();
  float blinkAt=3.1f,blinkStart=float.NegativeInfinity,blink;uint blinkSeed=731;int voicePriority;
  public float BlinkAmount=>ReviewBlink??blink;public float? ReviewBlink {get;set;}
  public string LastVoiceTake {get;private set;}
  Transform[] presentation;Vector3[] presentationAt;Quaternion[] presentationTurn;ValleyBicycle previousBike;AudioSource voice;Vector3 last;
  float age,phase,fatigue,hair,hairSpeed,hurt,relief,annoyed,cooldown;int health=100;
  bool wasGround=true,wasFall;
  public bool ThirdPerson {get;set;}
  public string Expression {get;private set;}="neutral";
  public string ReviewExpression {get;set;}
  public float PonytailAngle=>hair;
  public Transform[] DeformationJoints=>bones;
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
   player=GetComponent<ValleyPlayer>();controller=GetComponent<CharacterController>();last=transform.position;
   var source=Resources.Load<TextAsset>("ValleyYunmi/Character");if(!source){enabled=false;return;}
   recipe=JsonUtility.FromJson<Recipe>(source.text);
   foreach(var mesh in Resources.LoadAll<Mesh>("ValleyYunmi/Meshes"))meshes[int.Parse(mesh.name.Split('-')[1])]=mesh;
   foreach(var data in recipe.skins)skins[data.mesh]=data;
   model=new GameObject("Seo Yunmi - continuous summer body").transform;bones=new Transform[recipe.rig.Length];
   for(int i=0;i<bones.Length;i++){var t=new GameObject(recipe.rig[i].name).transform;t.SetParent(model,false);t.localPosition=Native(recipe.rig[i].at);bones[i]=t;}
   foreach(var p in recipe.parts){
    if(p.name.StartsWith("sleeve",StringComparison.Ordinal))continue;
    var node=new GameObject(p.name).transform;node.SetParent(model,false);parts[p.name]=node;
    foreach(var id in p.meshes){
     var surface=new GameObject("Drawing surface");surface.transform.SetParent(node,false);Renderer renderer;
     if(skins.TryGetValue(id,out var data)&&data.count==bones.Length){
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
   foreach(var side in new[]{-1,1}){Clone(side<0?"left_shoe":"right_shoe","shoe");Clone(side<0?"left_hand":"right_hand","hand_relaxed");}
   parts["shoe"].gameObject.SetActive(false);parts["hand"].gameObject.SetActive(false);parts["hand_relaxed"].gameObject.SetActive(false);
   voice=gameObject.AddComponent<AudioSource>();voice.playOnAwake=false;voice.spatialBlend=0;voice.volume=.62f;
   foreach(var bank in recipe.voice.banks){
    voiceBanks[bank.key]=bank;voiceAt[bank.key]=float.NegativeInfinity;voiceIndex[bank.key]=0;
    clips[bank.key]=Array.ConvertAll(bank.clips,n=>Resources.Load<AudioClip>("YunmiVoice/"+n));
   }
   presentation=new[]{player.Equipment.PresentationRoot,player.hands.left.frame,player.hands.right.frame};presentationAt=new Vector3[presentation.Length];presentationTurn=new Quaternion[presentation.Length];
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
  void Limb(int i,Vector3 a,Vector3 b,float length){Bone(i,a,Quaternion.FromToRotation(Vector3.down,b-a),new Vector3(1,(b-a).magnitude/length,1));}
  void Set(string key,Vector3 at,Quaternion rotation){var t=parts[key];t.SetLocalPositionAndRotation(at,rotation);t.localScale=Vector3.one;}
  void Hand(int side,Vector3 wrist,Quaternion turn){
   var t=parts[side<0?"left_hand":"right_hand"];t.localRotation=turn*Quaternion.Euler(0,0,-90);t.localScale=new Vector3(1,side<0?-1:1,1);
   t.localPosition=wrist-t.localRotation*Vector3.Scale(new Vector3(-.122f,-.011f,-.032f),t.localScale);
  }
  void Tail(Vector3 head,Quaternion rotation,float speed){
   var tail=Matrix4x4.TRS(head,rotation,Vector3.one)*Matrix4x4.TRS(new Vector3(0,-.105f,-.163f),Quaternion.Euler(-hair*Mathf.Rad2Deg,-Mathf.Sin(phase*.53f)*Mathf.Min(.15f,speed*.025f)*Mathf.Rad2Deg,Mathf.Sin(age*2.1f)*1.4f),Vector3.one);
   for(int i=0;i<4;i++){Bone(11+i,tail.GetColumn(3),tail.rotation);if(i<3)tail*=Matrix4x4.TRS(Vector3.down*(i==2?.11f:.14f),Quaternion.Euler(-hair*.20f*Mathf.Rad2Deg,0,0),Vector3.one);}
  }
  void Faces(Vector3 head,Quaternion turn,bool full){
   Set("head",head,turn);Set("hair",head,turn);
   foreach(var key in parts.Keys)if(key.StartsWith("face_",StringComparison.Ordinal))parts[key].gameObject.SetActive(false);
   var face=ReviewExpression??Expression;int frame=Mathf.Min(3,Mathf.FloorToInt(Mathf.Clamp01(BlinkAmount)*3+.5f));
   var keyFace="face_"+face+(frame>0?"_blink"+frame:"");Set(keyFace,head,turn);parts[keyFace].gameObject.SetActive(full);
   Set("body",Vector3.zero,Quaternion.identity);
   foreach(var key in new[]{"body","hair","ponytail"})parts[key].gameObject.SetActive(full);
   foreach(var key in new[]{"head","neck","arms"})parts[key].gameObject.SetActive(false);
   parts["legs"].gameObject.SetActive(!full);
  }
  void LateUpdate(){
   if(!model||!player)return;
   if(player.PlaybackStarted&&!player.Paused&&Input.GetKeyDown(KeyCode.V))ThirdPerson=!ThirdPerson;
   var dt=Mathf.Min(.1f,Time.deltaTime);age+=dt;cooldown=Mathf.Max(0,cooldown-dt);hurt=Mathf.Max(0,hurt-dt);relief=Mathf.Max(0,relief-dt);annoyed=Mathf.Max(0,annoyed-dt);
   var velocity=dt>.00001f?(player.transform.position-last)/dt:Vector3.zero;last=player.transform.position;
   var bike=player.Bicycle;bool riding=bike!=null,falling=player.Incapacitated||player.BicycleFall;
   var speed=riding?Mathf.Abs(bike.Speed):new Vector2(velocity.x,velocity.z).magnitude;var effort=riding?bike.Motion.Effort:Mathf.InverseLerp(2.8f,5.1f,speed);
   fatigue=Mathf.Lerp(fatigue,effort,1-Mathf.Exp(-dt*(effort>fatigue?.45f:.20f)));phase+=speed*dt*3.7f;
   var target=Mathf.Clamp(-velocity.y*.055f+Mathf.Sin(phase)*Mathf.Min(.20f,speed*.038f),-.45f,.5f);
   hairSpeed+=(target-hair)*34*dt;hairSpeed*=Mathf.Exp(-dt*5.7f);hair+=hairSpeed*dt;
   if(player.Health<health){hurt=1.2f;annoyed=2.5f;Say("hurt");}
   if(falling&&!wasFall)Say("fall");if(!falling&&wasFall){relief=2;Say("recover");}
   bool grounded=controller&&controller.isGrounded;if(wasGround&&!grounded&&!riding&&!player.Swimming&&velocity.y>1.2f)Say("jump");if(fatigue>.75f)Say("exert");
   Expression=hurt>0?"hurt":falling?"surprised":relief>0?"smile":annoyed>0?"angry":player.Underwater?"focused":fatigue>.62f?"tired":effort>.35f?"focused":"neutral";
   BlinkStep();health=player.Health;wasGround=grounded;wasFall=falling;
   model.SetPositionAndRotation(riding?bike.transform.position:player.transform.position-(ThirdPerson?Vector3.zero:player.transform.forward*.14f),riding?Quaternion.LookRotation(bike.Forward,bike.transform.up):player.transform.rotation);
   var run=Mathf.InverseLerp(2.8f,5,speed);var stride=riding?0:Mathf.Min(.58f,speed*.12f);var wave=Mathf.Sin(phase);
   var duck=player.Prone?.47f:controller&&controller.height<1.2f?.24f:0;
   var idle=!riding&&!falling?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,1.1f,speed)):0;
   var hip=new Vector3(-.014f*idle,.84f-.012f*idle-duck+Mathf.Abs(wave)*stride*.028f+Mathf.Sin(age*1.9f)*.0015f,-.006f*idle);
   if(riding)hip=model.InverseTransformPoint(bike.visualRider.HipCenter);
   var upperTurn=riding?Quaternion.Euler(bike.visualRider.PoseData.Lean*Mathf.Rad2Deg,0,0):Quaternion.Euler(-4*run,0,falling?17:wave*stride*1.4f-.69f*idle);
   Bone(0,hip,Quaternion.identity);Bone(1,hip,upperTurn);
   var head=hip+upperTurn*new Vector3(0,.58f,.008f);var headTurn=upperTurn*Quaternion.Euler(-2*run,0,hurt>.2f?-2.3f:Mathf.Sin(age*.73f)*.46f);Bone(2,head,headTurn);
   for(int side=-1;side<=1;side+=2){
    int u=side<0?3:5,l=u+1,t=side<0?7:9,s=t+1;var prefix=side<0?"left":"right";var a=phase+(side>0?Mathf.PI:0);var step=Mathf.Sin(a);
    var foot=riding?model.InverseTransformPoint(side<0?bike.visualRider.LeftFoot:bike.visualRider.RightFoot):new Vector3(side*(.09f+.008f*idle),.003f+(grounded?Mathf.Max(0,step)*stride*.24f:.09f),Mathf.Cos(a)*stride*.5f+.035f-side*.016f*idle);
    var h=hip+Vector3.right*(side*.09f);var ankle=foot+Vector3.up*.104f;var knee=ValleyBicycleRider.Knee(h,ankle,new Vector3(side*.12f,0,1),.39f,.34f);
    Limb(t,h,knee,.39f);Limb(s,knee,ankle,.34f);Set(prefix+"_shoe",foot,Quaternion.Euler(riding?0:-Mathf.Max(0,-step)*stride*7,side*3.72f*idle,0));
    var shoulder=hip+upperTurn*new Vector3(side*.16f,.325f,0);
    var wrist=hip+new Vector3(side*(.188f+Mathf.Sin(age*.9f)*.0015f),-.207f+side*.006f*idle,.006f-Mathf.Sin(a)*stride*.53f-side*.012f*idle);
    var liveHand=side<0?player.hands.left:player.hands.right;
    if(ThirdPerson&&(player.Equipment.Visible||riding)&&!falling&&liveHand.model.gameObject.activeInHierarchy)wrist=model.InverseTransformPoint(liveHand.frame.position);
    else if(riding)wrist=model.InverseTransformPoint(bike.Steered(new Vector3(-side*.239f,1.015f,.278f)));
    var elbow=ValleyBicycleRider.Knee(shoulder,wrist,new Vector3(side*.10f,-.08f,-.90f),.285f,.27f);Limb(u,shoulder,elbow,.285f);Limb(l,elbow,wrist,.27f);
    Hand(side,wrist,Quaternion.FromToRotation(Vector3.down,(wrist-elbow).normalized)*Quaternion.Euler(0,side*18,-side*2));parts[prefix+"_hand"].gameObject.SetActive(ThirdPerson);
   }
   Tail(head,headTurn,speed);Faces(head,headTurn,ThirdPerson);
   if(riding&&previousBike!=bike){previousBike=bike;bike.visualRider.UseYunmiBody();}
   if(player.BicycleFall)PoseFall(player.BicycleFall);
   if(ThirdPerson){
    bool stale=presentation==null;if(!stale)foreach(var t in presentation)if(!t){stale=true;break;}
    if(stale)presentation=new[]{player.Equipment.PresentationRoot,player.hands.left.frame,player.hands.right.frame};
    bool externalHands=(player.Equipment.Visible||riding)&&!falling;
    if(externalHands){for(var i=0;i<presentation.Length;i++){presentationAt[i]=presentation[i].position;presentationTurn[i]=presentation[i].rotation;}parts["left_hand"].gameObject.SetActive(!player.hands.left.model.gameObject.activeInHierarchy);parts["right_hand"].gameObject.SetActive(!player.hands.right.model.gameObject.activeInHierarchy);}
    else player.hands.HideForThirdPerson();
    if(externalHands)player.hands.HideViewArms();
    var view=player.view.transform;var focus=player.BicycleFall?player.BicycleFall.Hips.position+Vector3.up*.2f:riding?bike.visualRider.HipCenter+model.up*.20f:model.TransformPoint(new Vector3(0,1.02f,0));
    var desired=focus-view.forward*2.75f+Vector3.up*.28f;
    if(Physics.SphereCast(focus,.12f,(desired-focus).normalized,out var hit,2.8f,Physics.DefaultRaycastLayers&~(1<<27),QueryTriggerInteraction.Ignore))desired=Vector3.Lerp(focus,desired,Mathf.Max(.12f,(hit.distance-.1f)/2.8f));
    view.SetPositionAndRotation(desired,Quaternion.LookRotation(focus-desired));
    if(externalHands)for(var i=0;i<presentation.Length;i++)presentation[i].SetPositionAndRotation(presentationAt[i],presentationTurn[i]);
   }
  }
  ValleyRiderRagdoll posedFall;Dictionary<string,Transform> fallBones;
  void PoseFall(ValleyRiderRagdoll fall){
   if(posedFall!=fall){posedFall=fall;fallBones=new();foreach(var body in fall.GetComponentsInChildren<Rigidbody>())fallBones[body.name]=body.transform;foreach(var r in fall.GetComponentsInChildren<Renderer>(true))r.enabled=false;}
   Vector3 Local(Vector3 p)=>model.InverseTransformPoint(p);
   Quaternion Turn(Quaternion q)=>Quaternion.Inverse(model.rotation)*q;
   var hips=fall.Hips.transform;var torso=fallBones["Torso"];Bone(0,Local(hips.position),Turn(hips.rotation));Bone(1,Local(torso.position-torso.up*.20f),Turn(torso.rotation));
   foreach(var side in new[]{-1,1}){
    var prefix=side>0?"left":"right";int u=side>0?3:5,t=side>0?7:9;
    var upper=fallBones["Upper arm "+side];var fore=fallBones["Forearm "+side];var thigh=fallBones["Thigh "+side];var shin=fallBones["Shin "+side];
    void Span(int i,Transform body,float length,float span){var a=body.position-body.up*(span*.5f);var b=body.position+body.up*(span*.5f);Limb(i,Local(a),Local(b),length);}
    Span(u,upper,.285f,.325f*upper.localScale.y);Span(u+1,fore,.27f,.296f*fore.localScale.y);Span(t,thigh,.39f,.42f*thigh.localScale.y);Span(t+1,shin,.34f,.43f*shin.localScale.y);
    var boot=fallBones["Boot "+side];var shoe=parts[prefix+"_shoe"];shoe.SetPositionAndRotation(boot.position-boot.up*.104f,boot.rotation);
    var wrist=fore.position+fore.up*(.148f*fore.localScale.y);Hand(side>0?-1:1,Local(wrist),Turn(fore.rotation)*Quaternion.Euler(0,0,180));parts[prefix+"_hand"].gameObject.SetActive(ThirdPerson);
   }
   var h=Local(fall.Head.transform.position);var q=Turn(fall.Head.transform.rotation);Bone(2,h,q);Tail(h,q,0);Faces(h,q,ThirdPerson);
  }
  void OnDestroy(){if(model)Destroy(model.gameObject);foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);}
 }
}
