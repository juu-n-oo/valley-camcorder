using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
 internal sealed partial class ValleyHouseArmor
 {
  // Each feed owns its progress. Never base a driver's reload on a wall clock:
  // taking the hand off R, changing seat or pausing must stop it immediately.
  readonly float[] feedCredit=new float[4];
  bool loading;
  internal bool HumanDriver=>Scout?places[0]?.human==true:Human;
  int FeedSize(int i)=>i==3?rockets.Length:i==2?1:i==1?108:primary==0?1:primary==1?rounds.Count:60;
  int Spent(int i)=>i==3?launched:used[i];
  float FeedTime(int i)=>i==3?4.8f:i==2?28:i==1?3.1f:primary==0?2.7f:primary==1?6:5;
  bool HasFeed(int i)=>Scout?i==3||assault&&i==slot:i<3;
  internal float FeedProgress(int i)=>feedCredit[i];
  internal void HandFeed(float dt,bool held){
   loading=held&&HumanDriver&&!Flooded&&!Repairing&&(Scout?localSeat!=null&&localSeat.Settled&&localSeat.Inside:Ready);
   if(!HumanDriver)return;
   bool clack=false;
   for(int i=0;i<4;i++){
    if(!HasFeed(i))continue;
    if(i==3)rocketReset=0;else reload[i]=0; // A driver can take over from an NPC.
    int count=Spent(i),size=FeedSize(i);
    if(count==0){feedCredit[i]=0;continue;}
    if(!loading||size<=0)continue;
    float work=feedCredit[i]+dt*size/FeedTime(i);
    int fit=Mathf.Min(count,Mathf.FloorToInt(work+1e-5f));
    feedCredit[i]=fit==count?0:Mathf.Max(0,work-fit);
    if(fit==0)continue;
    if(i==3){
     for(int n=0;n<fit;n++)rockets[--launched].gameObject.SetActive(true);
    }else{
     used[i]-=fit;
     if(i==0&&primary==1)for(int n=used[i];n<count;n++)rounds[n].gameObject.SetActive(true);
    }
    clack|=count==fit||size<=8;
   }
   if(clack)Cue("Slam",.44f);
  }
  bool TriggerLocked=>HumanDriver&&loading;
  string FeedLabel(int i,string label){
   if(loading){
    // All running clocks stay visible, even when the selected port fills first.
    string clocks="";
    for(int j=0;j<4;j++){
     if(!HasFeed(j)||Spent(j)==0)continue;
     var tag=j==3?"RK":j==2?"S":j==1?"MG":primary==0?"C":primary==1?"RK":"F";
     float left=(Spent(j)-feedCredit[j])*FeedTime(j)/FeedSize(j);
     if(clocks.Length>0)clocks+=" ";
     clocks+=tag+left.ToString(left>=10?"0":"0.0");
    }
    if(clocks.Length>0)return clocks+"s";
   }
   var n=FeedSize(i);
   if(Spent(i)>0&&feedCredit[i]>0)return $"{label} {n-Spent(i)}/{n} {Mathf.FloorToInt(feedCredit[i]*100)}%";
   return $"{label}   {n-Spent(i)}/{n}";
  }

  // The range scale and the projectile use the same muzzle velocity in world space.
  const float MGSpeed=89,MGDrag=.0046f,MGRange=106,MGRadius=.029f;
  Vector3 MuzzleVelocity(Vector3 dir)=>dir*MGSpeed+transform.forward*Speed;

  // A live bullet owns its strip until the last chord has faded. With several
  // gunners firing at once, a fixed round-robin pool can join unrelated paths.
  sealed class BurstTrace{
   internal TrailRenderer tail;
   internal float reusable;
  }
  static readonly System.Collections.Generic.List<BurstTrace> trails=new(48);
  static int trailCursor;
  static ParticleSystem burstHeads;
  static Material burstSkin;
  BurstTrace BeginBurst(Vector3 start){
   if(!burstHeads){
    burstHeads=owner.Facilities.AtmosphereParticles(start,"MG • points",ValleyMapInteractions.ParticleLook.Ember,true,
     .045f,.045f,.07f,.07f,0,0,0,Color.white);
    var head=burstHeads.GetComponent<ParticleSystemRenderer>();
    head.renderMode=ParticleSystemRenderMode.Billboard;
    burstSkin=head.sharedMaterial;
    var shape=burstHeads.shape;shape.enabled=false;
    var main=burstHeads.main;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;main.maxParticles=512;
   }
   BurstTrace trace=null;
   for(int i=0;i<trails.Count;i++){
    if(trailCursor>=trails.Count)trailCursor=0;
    var item=trails[trailCursor++];
    if(!item.tail||Time.time>=item.reusable){trace=item;break;}
   }
   if(trace==null){trace=new BurstTrace();trails.Add(trace);}
   trace.reusable=float.PositiveInfinity;
   var t=trace.tail;
   if(!t){
    t=trace.tail=new GameObject("MG • tracer").AddComponent<TrailRenderer>();
    t.emitting=false;t.autodestruct=false;t.shadowCastingMode=ShadowCastingMode.Off;
    t.receiveShadows=false;t.lightProbeUsage=LightProbeUsage.Off;t.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
    t.time=.12f;t.minVertexDistance=.006f;t.startWidth=1;t.endWidth=.52f;t.numCapVertices=3;
    t.alignment=LineAlignment.View;t.textureMode=LineTextureMode.Stretch;
    t.startColor=new Color(1,.96f,.55f,1);t.endColor=new Color(1,.43f,.045f,.28f);
   }
   t.sharedMaterial=burstSkin;t.widthMultiplier=.048f;
   t.transform.position=start;t.Clear();t.AddPosition(start);return trace;
  }
  // Head-on shots collapse a camera-facing strip to a line. Put a small
  // depth-tested light on the exact head position, never on a predicted path.
  void BurstHead(TrailRenderer tail,Vector3 end){
   var cam=owner.view;
   float depth=cam?Vector3.Dot(end-cam.transform.position,cam.transform.forward):0;
   float scale=cam?2*depth*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Max(1,cam.pixelHeight):0;
   float diameter=Mathf.Clamp(5.2f*scale,.06f,.42f);
   tail.widthMultiplier=.74f*diameter;
   burstHeads.Emit(new ParticleSystem.EmitParams{position=end,velocity=Vector3.zero,
    startLifetime=Mathf.Clamp(Time.deltaTime*1.8f,.04f,.11f),startSize=diameter,startColor=new Color(1,.9f,.39f)},1);
   gunneryProbe?.Light(cam,tail,burstHeads,end,diameter,scale);
  }
  // A glass hit removes the very collider it intersected. The remaining
  // projectile path can then reach a passenger or the opposite pane.
  internal bool OpenShot(Collider glass,Vector3 point,Vector3 dir){
   if(!Scout||!glass)return false;
   if(glass.transform==screen){if(BrokenGlass)return false;screen.gameObject.SetActive(false);}
   else{
    Place seat=null;
    foreach(var s in places)if(glass.transform==s.pane){seat=s;break;}
    if(seat==null||seat.shattered)return false;
    seat.shattered=true;
    seat.open=false;
    seat.pane.gameObject.SetActive(false);
    seat.glass=0;seat.crank.localRotation=Quaternion.identity;
   }
   Cue("Slam",.31f);
   owner.Facilities.PaneChips(point);
   return true;
  }
  internal bool MissingGlass{
   get{
    if(!Scout)return false;
    if(BrokenGlass)return true;
    foreach(var s in places)if(s.shattered)return true;
    return false;
   }
  }
  void Glaze(){
   if(!MissingGlass)return;
   screen.gameObject.SetActive(true);
   foreach(var s in places)if(s.shattered){
    s.shattered=false;s.glass=0;s.pane.localPosition=Vector3.zero;
    s.pane.gameObject.SetActive(true);
   }
  }

  internal Vector3 FindSight(Ray ray,Vector3 target,float best){
   int n=Physics.RaycastNonAlloc(ray,samples,best,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   for(int i=0;i<n;i++){
    var h=samples[i];if(h.distance>=best||Self(h.collider))continue;
    target=h.point;best=h.distance;
   }
   return target;
  }
  void Deflect(Vector3 at,Vector3 normal,Vector3 velocity){
   if(Time.time<nextPing)return;
   nextPing=Time.time+.115f;
   owner.sound.WorldCue("ArmorPing",at,.73f);
   owner.Facilities.Contact(at,normal,velocity,"metal",.66f,true);
   if(Human){shockTime=Time.time;shockSide=Mathf.Sign(transform.InverseTransformPoint(at).x);shockForce=.21f;}
  }
  internal Vector3 rangePoint;
  static readonly string[] marks={"10","20","30","40","50","60","70","80"};
  readonly Vector3[] graduations=new Vector3[8];
  Vector3 stop,markOrigin;
  float gateTime,markSpeed;
  int markCount,prevWeapon=-1,metres;
  Quaternion sightAngle;
  GUIStyle numbers;
  string hitLabel;
  internal int RangeMetres=>metres;
  // Sample the same game flight curve as the projectile and sweep short
  // chords. Reticle tick positions stay in world space until projected.
  void RangeFlight(bool rocket,bool flame,bool scoutRocket){
   var origin=scoutRocket?rockets[Mathf.Min(launched,1)].position:Muzzle;
   if(rocket&&!Scout&&used[0]<rounds.Count)origin+=rounds[used[0]].position-Active.position;
   var dir=scoutRocket?(rangePoint-origin).normalized:Active.forward;
   if(dir.sqrMagnitude<.9f)dir=owner.view.transform.forward;
   int kind=scoutRocket?4:slot;
   var rot=Quaternion.LookRotation(dir);
   if(Time.time<gateTime&&Mathf.Abs(markSpeed-Speed)<.08f&&prevWeapon==kind&&(origin-markOrigin).sqrMagnitude<.0025f&&Quaternion.Dot(sightAngle,rot)>.999999f)return;
   prevWeapon=kind;markSpeed=Speed;sightAngle=rot;markOrigin=origin;gateTime=Time.time+.072f;
   bool mg=!rocket&&!flame&&slot==1;
   var velocity=mg?MuzzleVelocity(dir):dir*(rocket?36:110);var wind=ValleyFlight.Wind;
   float k=rocket?.0028f:mg?MGDrag:.0019f,cap=flame?18:mg?MGRange:180;
   float travel=0;markCount=0;bool blocked=false;
   var p=origin;
   for(int i=0;i<128&&travel<cap;i++){
    var end=p;
    if(flame)end+=dir*cap;
    else for(int sub=0;sub<(rocket?8:4);sub++)end+=ValleyFlight.Step(ref velocity,ValleyFlight.MaxStep,k,wind);
    var chord=end-p;
    float length=Mathf.Min(chord.magnitude,cap-travel);
    if(length<.001f)break;
    var axis=chord.normalized;
    int count=Physics.SphereCastNonAlloc(p,flame?.116f:mg?MGRadius:.083f,axis,samples,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    for(int j=0;j<count;j++){
     var h=samples[j];
     if(h.distance<length&&!Self(h.collider)){length=h.distance;blocked=true;}
    }
    if(rocket&&markCount<marks.Length&&(markCount+1)*10<=travel+length)
     {graduations[markCount]=p+axis*(10*(markCount+1)-travel);markCount++;}
    p+=axis*length;travel+=length;
    if(blocked)break;
   }
   stop=p;
   int readout=blocked?Mathf.RoundToInt(travel):-Mathf.RoundToInt(cap);
   if(metres!=readout||hitLabel==null){
    metres=readout;
    hitLabel=metres<0?$"{-metres} M+":" "+metres+" M";
   }
  }
  void Reticle(){
   if(Event.current.type!=EventType.Repaint||!owner.view||owner.Health<=0||!Scout&&slot==2)return;
   bool rocket=Scout?!scoutPrimary:slot==0&&primary==1;
   bool flame=!rocket&&slot==0&&primary==2;
   RangeFlight(rocket,flame,Scout&&rocket);
   var old=GUI.color;
   var ink=flame?new Color(1,.54f,.12f):rocket?new Color(1,.87f,.31f):new Color(.58f,1,.93f);
   float u=Mathf.Clamp(Screen.height/840f,.82f,2.5f);
   var cam=owner.view;
   bool blockedAim=Scout&&(Mathf.Abs(localSeat.pan)>=32||Mathf.Abs(localSeat.tilt)>=24);
   if(blockedAim)ink=new Color(.98f,.36f,.18f);
   if(numbers==null)numbers=new GUIStyle(GUI.skin.label){font=Resources.Load<Font>("ValleyTape/Tape"),alignment=TextAnchor.MiddleCenter,padding=new RectOffset()};
   numbers.fontSize=Mathf.RoundToInt(15*u);
   numbers.normal.textColor=Color.white;
   void Bar(float cx,float cy,float w,float h){
    var rect=new Rect(Mathf.Round(cx-w*u/2),Mathf.Round(cy-h*u/2),Mathf.Max(1,Mathf.Round(w*u)),Mathf.Max(1,Mathf.Round(h*u)));
    GUI.color=new Color(.024f,.032f,.066f,.89f);GUI.DrawTexture(new Rect(rect.x-1,rect.y-1,rect.width+2,rect.height+2),Texture2D.whiteTexture);
    GUI.color=ink;GUI.DrawTexture(rect,Texture2D.whiteTexture);
   }
   void Read(float cx,float cy,string label,float width){
    var rect=new Rect(cx-width*u*.5f,cy-10*u,width*u,20*u);
    GUI.color=new Color(.014f,.018f,.05f,.78f);GUI.DrawTexture(rect,Texture2D.whiteTexture);
    GUI.color=ink;GUI.Label(rect,label,numbers);
   }
   Vector3 Project(Vector3 p){
    var s=cam.WorldToScreenPoint(p);s.y=Screen.height-s.y;return s;
   }
   var target=Project(stop);
   float x=target.x,y=target.y;
   if(target.z<=0||blockedAim||x<0||y<0||x>Screen.width||y>Screen.height){x=Screen.width*.5f;y=Screen.height*.5f;blockedAim=true;}
   if(rocket&&!blockedAim){
    float previous=-100;
    for(int i=0;i<markCount;i++){
     var s=Project(graduations[i]);
     if(s.z<=0||Mathf.Abs(y-s.y)<16*u)continue;
     Bar(s.x,s.y,(i&1)==1?17:7,1);
     if(Mathf.Abs(s.y-previous)>22*u&&(i%2==1||i==0)){Read(s.x-28*u,s.y,marks[i],25);previous=s.y;}
    }
   }
   for(int sign=-1;sign<=1;sign+=2){
    if(flame){
     for(int j=-3;j<=3;j++){
      float a=j*.334f;
      Bar(x+sign*u*22*Mathf.Cos(a),y+u*22*Mathf.Sin(a),4,4);
     }
     Bar(x,y+sign*u*11,2,7);
    }else{
     Bar(x+u*sign*14,y,rocket?16:10,2);
     Bar(x,y+u*sign*14,2,9);
     if(rocket)Bar(x+u*sign*22,y,2,8);
    }
   }
   if(!blockedAim)Bar(x,y,3,3);
   Read(x+u*64,y,blockedAim?"LIMIT":hitLabel,74);
   GUI.color=old;
  }
 }
}
