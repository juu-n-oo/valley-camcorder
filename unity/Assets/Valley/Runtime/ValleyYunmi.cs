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
  [Serializable] sealed class Recipe {public Part[] parts;}
  ValleyPlayer player;CharacterController controller;Transform model;
  readonly Dictionary<string,Transform> parts=new();readonly Dictionary<int,Mesh> meshes=new();
  readonly Dictionary<string,AudioClip> clips=new();
  Transform[] presentation;Vector3[] presentationAt;Quaternion[] presentationTurn;ValleyBicycle previousBike;AudioSource voice;Vector3 last;
  float age,phase,fatigue,hair,hairSpeed,hurt,relief,annoyed,cooldown;int health=100;
  bool wasGround=true,wasFall;
  public bool ThirdPerson {get;set;}
  public string Expression {get;private set;}="neutral";
  public float PonytailAngle=>hair;
  static Material colour,skin;
  public static Material Colour=>colour?colour:colour=Resources.Load<Material>("ValleyYunmi/Ink");
  public static Material Skin{
   get{if(!skin){skin=new Material(Colour){name="Yunmi warm hand colour"};skin.SetColor("_BaseColor",new Color(.922f,.741f,.565f));}return skin;}
  }
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Attach(){var p=FindAnyObjectByType<ValleyPlayer>();if(p&&!p.GetComponent<ValleyYunmi>())p.gameObject.AddComponent<ValleyYunmi>();}
  void Start(){
   player=GetComponent<ValleyPlayer>();controller=GetComponent<CharacterController>();last=transform.position;
   var source=Resources.Load<TextAsset>("ValleyYunmi/Character");if(!source){enabled=false;return;}
   foreach(var mesh in Resources.LoadAll<Mesh>("ValleyYunmi/Meshes"))meshes[int.Parse(mesh.name.Split('-')[1])]=mesh;
   model=new GameObject("Seo Yunmi - animated full body").transform;
   foreach(var p in JsonUtility.FromJson<Recipe>(source.text).parts){
    if(p.name.StartsWith("sleeve",StringComparison.Ordinal))continue;
    var node=new GameObject(p.name).transform;node.SetParent(model,false);parts[p.name]=node;
    foreach(var id in p.meshes){var part=new GameObject("Drawing surface");part.transform.SetParent(node,false);
     part.AddComponent<MeshFilter>().sharedMesh=meshes[id];var renderer=part.AddComponent<MeshRenderer>();renderer.sharedMaterial=Colour;
     renderer.shadowCastingMode=ShadowCastingMode.Off;}
   }
   voice=gameObject.AddComponent<AudioSource>();voice.playOnAwake=false;voice.spatialBlend=0;voice.volume=.62f;
   foreach(var n in new[]{"exert","jump","hurt","fall","recover"})clips[n]=Resources.Load<AudioClip>("YunmiVoice/"+n);
   presentation=new[]{player.Equipment.PresentationRoot,player.hands.left.frame,player.hands.right.frame};presentationAt=new Vector3[presentation.Length];presentationTurn=new Quaternion[presentation.Length];
  }
  void Say(string key){
   if(cooldown>0||!clips.TryGetValue(key,out var clip)||!clip)return;
   voice.PlayOneShot(clip);cooldown=key=="exert"?8:1.15f;
  }
  void LateUpdate(){
   if(!model||!player)return;
   if(player.PlaybackStarted&&!player.Paused&&Input.GetKeyDown(KeyCode.V))ThirdPerson=!ThirdPerson;
   var dt=Mathf.Min(.1f,Time.deltaTime);age+=dt;cooldown=Mathf.Max(0,cooldown-dt);hurt=Mathf.Max(0,hurt-dt);relief=Mathf.Max(0,relief-dt);annoyed=Mathf.Max(0,annoyed-dt);
   var velocity=dt>.00001f?(player.transform.position-last)/dt:Vector3.zero;last=player.transform.position;
   var bike=player.Bicycle;var riding=bike!=null;var speed=riding?Mathf.Abs(bike.Speed):new Vector2(velocity.x,velocity.z).magnitude;
   var falling=player.Incapacitated||player.BicycleFall;var effort=riding?bike.Motion.Effort:Mathf.InverseLerp(2.8f,5.1f,speed);
   fatigue=Mathf.Lerp(fatigue,effort,1-Mathf.Exp(-dt*(effort>fatigue?.45f:.20f)));phase+=speed*dt*3.7f;
   var target=Mathf.Clamp(-velocity.y*.055f+Mathf.Sin(phase)*Mathf.Min(.20f,speed*.038f),-.45f,.5f);
   hairSpeed+=(target-hair)*34*dt;hairSpeed*=Mathf.Exp(-dt*5.7f);hair+=hairSpeed*dt;
   if(player.Health<health){hurt=1.2f;annoyed=2.5f;Say("hurt");}
   if(falling&&!wasFall)Say("fall");
   if(!falling&&wasFall){relief=2;Say("recover");}
   bool grounded=controller&&controller.isGrounded;
   if(wasGround&&!grounded&&!riding&&!player.Swimming&&velocity.y>1.2f)Say("jump");
   if(fatigue>.75f)Say("exert");
   Expression=hurt>0?"hurt":falling?"surprised":relief>0?"smile":annoyed>0?"angry":player.Underwater?"focused":fatigue>.62f?"tired":effort>.35f?"focused":"neutral";
   health=player.Health;wasGround=grounded;wasFall=falling;
   model.SetPositionAndRotation(riding?bike.transform.position:player.transform.position-(ThirdPerson?Vector3.zero:player.transform.forward*.14f),riding?Quaternion.LookRotation(bike.Forward,bike.transform.up):player.transform.rotation);
   var run=Mathf.InverseLerp(2.8f,5,speed);var stride=riding?0:Mathf.Min(.58f,speed*.12f);var wave=Mathf.Sin(phase);
   var duck=player.Prone?.47f:controller&&controller.height<1.2f?.24f:0;
   var hip=new Vector3(0,.84f-duck+Mathf.Abs(wave)*stride*.028f,0);
   if(riding)hip=model.InverseTransformPoint(bike.visualRider.HipCenter);
   var upperTurn=riding?Quaternion.Euler(bike.visualRider.PoseData.Lean*Mathf.Rad2Deg,0,0):Quaternion.identity;
   Set("pelvis",hip,Quaternion.identity);Set("torso",hip+Vector3.up*.018f,riding?upperTurn:Quaternion.Euler(-4*run,0,falling?17:wave*stride*1.4f));
   for(int side=-1;side<=1;side+=2){
    var prefix=side<0?"left":"right";var a=phase+(side>0?Mathf.PI:0);var s=Mathf.Sin(a);
    var foot=riding?model.InverseTransformPoint(side<0?bike.visualRider.LeftFoot:bike.visualRider.RightFoot):
     new Vector3(side*.09f,.012f+(grounded?Mathf.Max(0,s)*stride*.24f:.09f),Mathf.Cos(a)*stride*.5f+.035f);
    var h=hip+Vector3.right*(side*.09f);var ankle=foot+Vector3.up*.104f;
    var knee=ValleyBicycleRider.Knee(h,ankle,new Vector3(side*.12f,0,1),.39f,.38f);
    Segment(prefix+"_thigh","thigh",h,knee,.39f);Segment(prefix+"_shin","shin",knee,ankle,.38f);
    Copy(prefix+"_shoe","shoe",foot,Quaternion.Euler(riding?0:-Mathf.Max(0,-s)*stride*7,0,0));
    var shoulder=hip+upperTurn*new Vector3(side*.16f,.368f,0);
    var wrist=riding?model.InverseTransformPoint(bike.Steered(new Vector3(-side*.239f,1.015f,.278f))):hip+new Vector3(side*.205f,0,.05f-Mathf.Sin(a)*stride*.63f);
    var liveHand=side<0?player.hands.left:player.hands.right;
    if(ThirdPerson&&(player.Equipment.Visible||riding)&&!falling&&liveHand.model.gameObject.activeInHierarchy)wrist=model.InverseTransformPoint(liveHand.frame.position);
    var elbow=ValleyBicycleRider.Knee(shoulder,wrist,new Vector3(side*.4f,-.4f,-.2f),.285f,.27f);
    Segment(prefix+"_upper","upper_arm",shoulder,elbow,.285f);Segment(prefix+"_forearm","forearm",elbow,wrist,.27f);
    var hand=Copy(prefix+"_hand","hand",wrist,Quaternion.Euler(0,0,-90));
    hand.localScale=new Vector3(1,side<0?-1:1,1);
    hand.localPosition-=hand.localRotation*Vector3.Scale(new Vector3(-.122f,-.011f,-.032f),hand.localScale);
    foreach(var key in new[]{prefix+"_upper",prefix+"_forearm",prefix+"_hand"})parts[key].gameObject.SetActive(ThirdPerson);
   }
   foreach(var key in new[]{"thigh","shin","shoe","upper_arm","forearm","hand"})parts[key].gameObject.SetActive(false);
   bool full=ThirdPerson;Set("neck",hip+upperTurn*(Vector3.up*.42f),upperTurn);
   var head=hip+upperTurn*new Vector3(0,.58f,.008f);
   foreach(var key in new[]{"head","hair"})Set(key,head,Quaternion.Euler(-3*run,0,hurt>.2f?-3:0));
   foreach(var key in parts.Keys)if(key.StartsWith("face_",StringComparison.Ordinal))parts[key].gameObject.SetActive(false);
   var face=age%4.9f>4.76f?"blink":Expression;Set("face_"+face,head,Quaternion.Euler(-3*run,0,hurt>.2f?-3:0));
   var tail=Matrix4x4.TRS(hip+upperTurn*new Vector3(0,.48f,-.145f),upperTurn*Quaternion.Euler(hair*Mathf.Rad2Deg,Mathf.Sin(phase*.53f)*Mathf.Min(.15f,speed*.025f)*Mathf.Rad2Deg,Mathf.Sin(age*2.1f)*1.4f),Vector3.one);
   for(int i=0;i<3;i++){Set("ponytail_"+i,tail.GetColumn(3),tail.rotation);tail*=Matrix4x4.TRS(new Vector3(.043f,-.14f,-.007f),Quaternion.Euler(hair*.20f*Mathf.Rad2Deg,0,0),Vector3.one);}
   Set("bag",new Vector3(-.17f,.78f,-.13f),Quaternion.Euler(2,6,2));
   foreach(var key in new[]{"neck","head","hair","ponytail_0","ponytail_1","ponytail_2","bag","face_"+face})parts[key].gameObject.SetActive(full);
   parts["bag"].gameObject.SetActive(false);
   if(riding&&previousBike!=bike){previousBike=bike;bike.visualRider.UseYunmiBody();}
   if(player.BicycleFall)PoseFall(player.BicycleFall);
   if(ThirdPerson){
    bool stale=presentation==null;
    if(!stale)foreach(var t in presentation)if(!t){stale=true;break;}
    if(stale){presentation=new[]{player.Equipment.PresentationRoot,player.hands.left.frame,player.hands.right.frame};}
    bool externalHands=(player.Equipment.Visible||riding)&&!falling;
    if(externalHands){for(var i=0;i<presentation.Length;i++){presentationAt[i]=presentation[i].position;presentationTurn[i]=presentation[i].rotation;}parts["left_hand"].gameObject.SetActive(!player.hands.left.model.gameObject.activeInHierarchy);parts["right_hand"].gameObject.SetActive(!player.hands.right.model.gameObject.activeInHierarchy);}
    else player.hands.HideForThirdPerson();
    if(externalHands){player.hands.left.upper.gameObject.SetActive(false);player.hands.left.forearm.gameObject.SetActive(false);player.hands.right.upper.gameObject.SetActive(false);player.hands.right.forearm.gameObject.SetActive(false);}
    var view=player.view.transform;var targetPoint=player.BicycleFall?player.BicycleFall.Hips.position+Vector3.up*.2f:riding?bike.visualRider.HipCenter+model.up*.20f:model.TransformPoint(new Vector3(0,1.02f,0));var aim=view.forward;
    var desired=targetPoint-aim*2.75f+Vector3.up*.28f;
    if(Physics.SphereCast(targetPoint,.12f,(desired-targetPoint).normalized,out var hit,2.8f,Physics.DefaultRaycastLayers&~(1<<27),QueryTriggerInteraction.Ignore))desired=Vector3.Lerp(targetPoint,desired,Mathf.Max(.12f,(hit.distance-.1f)/2.8f));
    view.SetPositionAndRotation(desired,Quaternion.LookRotation(targetPoint-desired));
    if(externalHands)for(var i=0;i<presentation.Length;i++)presentation[i].SetPositionAndRotation(presentationAt[i],presentationTurn[i]);
   }

  }
  ValleyRiderRagdoll posedFall;Dictionary<string,Transform> fallBones;
  void PoseFall(ValleyRiderRagdoll fall){
   if(posedFall!=fall){
    posedFall=fall;fallBones=new Dictionary<string,Transform>();
    foreach(var body in fall.GetComponentsInChildren<Rigidbody>())fallBones[body.name]=body.transform;
    foreach(var renderer in fall.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
   }
   var torso=fallBones["Torso"];var hips=fall.Hips.transform;
   World("pelvis",hips.position,hips.rotation);
   World("torso",torso.position-torso.up*.20f,torso.rotation);
   foreach(var side in new[]{-1,1}){
    var prefix=side>0?"left":"right";
    FallLimb(prefix+"_thigh",fallBones["Thigh "+side],.39f);
    FallLimb(prefix+"_shin",fallBones["Shin "+side],.38f);
    FallLimb(prefix+"_upper",fallBones["Upper arm "+side],.285f);
    FallLimb(prefix+"_forearm",fallBones["Forearm "+side],.27f);
    var boot=fallBones["Boot "+side];World(prefix+"_shoe",boot.position-boot.up*.10f,boot.rotation);
    var arm=fallBones["Forearm "+side];var hand=parts[prefix+"_hand"];
    hand.gameObject.SetActive(true);
    hand.SetPositionAndRotation(arm.position+arm.up*.145f,arm.rotation*Quaternion.Euler(0,0,90));
    hand.position-=hand.rotation*new Vector3(-.122f,-.011f,-.032f);
   }
   var head=fall.Head.transform;
   foreach(var key in new[]{"head","hair","face_"+Expression})World(key,head.position,head.rotation);
   for(var i=0;i<3;i++)World("ponytail_"+i,head.TransformPoint(new Vector3(.014f*i,-.10f-i*.128f,-.145f-i*.020f)),head.rotation*Quaternion.Euler(hair*70,0,0));
   parts["neck"].gameObject.SetActive(false);parts["bag"].gameObject.SetActive(false);
  }
  void World(string key,Vector3 at,Quaternion rotation){var t=parts[key];t.SetPositionAndRotation(at,rotation);t.localScale=Vector3.one;}
  void FallLimb(string key,Transform body,float length){
   var span=key.EndsWith("thigh",StringComparison.Ordinal)?.42f:key.EndsWith("shin",StringComparison.Ordinal)?.43f:key.EndsWith("upper",StringComparison.Ordinal)?.325f:.296f;
   span*=body.localScale.y;
   World(key,body.position-body.up*(span*.5f),body.rotation*Quaternion.Euler(180,0,0));
   parts[key].localScale=new Vector3(1,span/length,1);
  }


  void Set(string key,Vector3 at,Quaternion rotation){var t=parts[key];t.SetLocalPositionAndRotation(at,rotation);t.localScale=Vector3.one;}
  Transform Copy(string key,string source,Vector3 at,Quaternion rotation){
   if(!parts.TryGetValue(key,out var t)){t=Instantiate(parts[source],model);t.name=key;parts[key]=t;}
   t.gameObject.SetActive(true);t.SetLocalPositionAndRotation(at,rotation);t.localScale=Vector3.one;return t;
  }
  void Segment(string key,string source,Vector3 a,Vector3 b,float length){var t=Copy(key,source,a,Quaternion.FromToRotation(Vector3.down,b-a));t.localScale=new Vector3(1,(b-a).magnitude/length,1);}
  void OnDestroy(){if(model)Destroy(model.gameObject);}
 }
}
