using System.Collections.Generic;
using UnityEngine;
namespace ValleyCamcorder
{
 internal sealed partial class HouseKit
 {
  internal int hull {get;private set;}=1;
  internal int cabin=>hull;
  internal int wheel=>scout==0?hull:scout==2?1:2;
  internal int horn=>scout==0?hull:Mathf.Clamp(scout-1,1,5);
  internal int main;
  internal bool flameScout;
  internal bool Assault=>scout==4||scout==5;
  internal bool Support=>scout==3||scout==7||scout==0&&hull<=2;
  internal static readonly int[] Scouts={5,4,7,3};
  internal static readonly int[] Houses={3,4,1,2,5};
  internal string Role=>scout!=0?Assault?"ASSAULT":"SUPPORT":Support?"SUPPORT":hull==5?"AMPHIBIOUS":"HIGH SPEED";
  internal bool tracks {get;private set;}
  internal readonly Dictionary<string,Color> paint=new();
  internal static Color Hex(string h){ColorUtility.TryParseHtmlString("#"+h,out var c);return c;}
  internal void Preset(int i,bool tracked=false){
   scout=0;hull=i;tracks=tracked;
   paint["Body"]=Hex(new[]{"","ff7299","ffbb10","174ce3","006474","ff7714"}[i]);
   paint["Wall"]=Hex(new[]{"","ffe093","93daad","ffe6ab","ffe5b7","fff7ec"}[i]);
   paint["Roof"]=Hex(new[]{"","78aac5","ed4536","924ec2","ec2434","c487ea"}[i]);
   paint["Frame"]=Hex(new[]{"","75be74","ffb613","9e66bd","ffb71b","17e8e4"}[i]);
   paint["Door"]=Hex("ff6886");paint["Tire"]=Hex("22212a");paint["Rim"]=Hex("b8bfcc");
  }
  internal static HouseKit Patrol(){
   var k=new HouseKit();
   k.Preset(Random.Range(1,6),ValleyBlock.TrackOnly||Random.value<.48f);
   k.main=Random.Range(0,3);
   return k;
  }
 }
 internal sealed partial class ValleyHouseArmor:MonoBehaviour
 {
  static readonly Dictionary<string,Mesh> meshes=new();
  static readonly Dictionary<string,AudioClip> vehicleSounds=new();
  internal static void PrepareVehicles(){
   if(meshes.Count==0)foreach(var f in Resources.Load<GameObject>("HouseArmor/HouseArmor").GetComponentsInChildren<MeshFilter>())meshes[f.name]=f.sharedMesh;
   if(!meshes.ContainsKey("CabDark"))foreach(var f in Resources.Load<GameObject>("Scout/Scout").GetComponentsInChildren<MeshFilter>())meshes[f.name]=f.sharedMesh;
   CacheRolling();
   CacheMotor();
   PrepareCoats();
   PreparePorts();
   // Decode the finite set of packed cabins and build their fairings during map load.
   // Late reinforcements must never decode a texture on the combat thread.
   foreach(var id in new[]{"H1","H2","H3","H4","H5","H1T","H2T","H3T","H4T","H5T","S3","S4","S5","S7"})LoadShell(id);
   headers=null; // All roof and door pieces now live in the shared skin cache.
   foreach(var clip in Resources.LoadAll<AudioClip>("HouseArmor")){
    vehicleSounds[clip.name]=clip;
    if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
   }
  }
  static AudioClip VehicleSound(string key){
   if(!vehicleSounds.TryGetValue(key,out var clip)||!clip)vehicleSounds[key]=clip=Resources.Load<AudioClip>("HouseArmor/"+key);
   return clip;
  }
  readonly Dictionary<string,Material> paints=new();
  readonly List<Transform> wheels=new(),links=new(),trim=new(),lamps=new(),rounds=new();
  readonly List<Light> beams=new();
  internal Transform helm,door;
  Transform mount,gun,foam,seatBack;
  AudioSource motor,speaker,music;
  ValleyPlayer owner;
  internal ValleyCharacterDemo npc;
  int primary;
  bool tracks,lit,popup;
  internal bool RunsOnTracks=>tracks;
  float lift,spin,leftRun,rightRun;
  internal bool amphibious,fastHull,support,assault;
  internal bool scoutPrimary;
  // These centres come from the visible slot in S4 and the round inset in
  // S5, in the same parent coordinates as the loaded enamel. The spring
  // may recede along the axis but the assembly always turns about this lip.
  Vector3 grillePivot,grilleTip;
  Transform grilleFace;
  void FitGrille(bool spray){
   primary=spray?2:1;slot=spray?0:1;
   grillePivot=design==4?new(.001f,.804f,1.663f):new(0,.603f,1.817f);
   mount=gun=foam=Node(transform,"Grille gun",grillePivot);
   const float size=.42f;
   mount.localScale=Vector3.one*size;
   var effect=Part(spray?"Flame":"Gun",default,mount);
   if(spray)Part("Bell",new(0,0,1.132f),mount).localRotation=Quaternion.Euler(90,0,0);
   // Extend only the buried end of the existing model to meet the back
   // of the recess. Keep the visible length and the original rim intact.
   var tube=effect.Find(spray?"FlameTrim":"GunTrim");
   if(tube&&tube.TryGetComponent<MeshFilter>(out var filter)&&filter.sharedMesh){
    var b=filter.sharedMesh.bounds;
    float travel=(design==4?.161f:.225f)/size;
    float extension=1+travel/Mathf.Max(.001f,b.size.z);
    float neck=design==4&&spray?.58f:1;
    tube.localPosition=Vector3.back*(b.max.z*(extension-1));
    tube.localScale=new(neck,neck,extension);
   }
   // The nozzle and the small painted end have different exposed lengths.
   // Read the leading face from the model used by both cameras.
   grilleFace=effect.Find(spray?"FlameDark":"GunGold");
   if(grilleFace&&grilleFace.TryGetComponent<MeshFilter>(out var lip)&&lip.sharedMesh){
    var b=lip.sharedMesh.bounds;
    grilleTip=new(b.center.x,b.center.y,b.max.z);
   }else{
    grilleFace=null;
    Debug.LogError("Missing grille outlet on S"+design);
   }
  }
  internal void AimScout(Vector3 point,bool click,bool hold){
   if(!assault)return;
   var dir=transform.InverseTransformDirection(point-transform.TransformPoint(grillePivot)).normalized;
   yaw=Mathf.Clamp(Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg,-32,32);
   pitch=Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dir.y,-1,1))*Mathf.Rad2Deg,-19,9);
   Weapons(click,hold);
  }
  internal bool HasHorn=>music&&music.clip;
  internal float Hull=100,Speed,Steer,Board;
  internal bool Leaving;
  internal bool Ready=>Board>=1&&!Leaving;
  internal Vector3 Entry=>transform.TransformPoint(-1.67f,0,-.55f);
  internal Vector3 Seat=>transform.TransformPoint(-.392f,.627f,-.253f);
  static Transform Node(Transform parent,string key,Vector3 at){
   var t=new GameObject(key).transform;t.SetParent(parent,false);t.localPosition=at;return t;
  }
  static Shader enamelShader;
  Material Ink(string key,Color color){
   if(paints.TryGetValue(key,out var m))return m;
   if(!enamelShader)enamelShader=Shader.Find("Universal Render Pipeline/Lit");
   m=new Material(enamelShader){color=color};
   m.SetFloat("_Smoothness",key=="Tire"?.22f:.58f);
   if(key=="Chrome")m.SetFloat("_Metallic",.68f);
   return paints[key]=m;
  }
  static readonly Dictionary<string,List<(string name,string ink,Mesh mesh)>> sections=new();
  Transform Part(string key,Vector3 at=default,Transform parent=null,string color=null){
   var t=Node(parent?parent:transform,key,at);
   if(!sections.TryGetValue(key,out var pieces)){
    sections[key]=pieces=new();
    foreach(var pair in meshes)if(pair.Key.StartsWith(key,System.StringComparison.Ordinal))
     pieces.Add((pair.Key,pair.Key.Substring(key.Length),pair.Value));
   }
   foreach(var piece in pieces){
    string id=color??piece.ink;
    var p=Node(t,piece.name,Vector3.zero);
    p.gameObject.AddComponent<MeshFilter>().sharedMesh=piece.mesh;
    p.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paints[id];
   }
   return t;
  }
  void Block(Vector3 center,Vector3 size,Transform parent=null){
   var b=(parent?parent:transform).gameObject.AddComponent<BoxCollider>();b.center=center;b.size=size;
  }
  internal static ValleyHouseArmor Spawn(ValleyPlayer player,Vector3 at,Vector3 dir,HouseKit kit,ValleyCharacterDemo driver=null,bool display=false,bool parkEmpty=false){
   if(!display&&!ValleyBlock.Allows(kit))return null;
   if(meshes.Count==0)PrepareVehicles();
   var shell=new GameObject("House "+kit.hull+" / "+kit.cabin);
   // Register renderers and shapes only once, after fitting the final exterior.
   shell.SetActive(false);
   var car=shell.AddComponent<ValleyHouseArmor>();
   car.transform.SetPositionAndRotation(at,Quaternion.LookRotation(dir));
   car.owner=player;car.npc=driver;
   car.transform.localScale=Vector3.one*ValleyNajin.ChildScale;
   using(new FieldTrace.Measurement("House.Build"))car.Build(kit);
   if(display){
    car.enabled=false;car.motor.Stop();
    foreach(var c in car.GetComponentsInChildren<Collider>())c.enabled=false;
    return car;
   }
   if(car.Scout&&car.HasSkin&&player.world.TryGetComponent<ValleyGuestMirror>(out var mirrors))
    mirrors.RegisterScout(car);
   using(new FieldTrace.Measurement("House.Exposure"))ValleyExposure.Bind(player,car);
   if(parkEmpty&&!driver&&!car.Scout)return car;
   using(new FieldTrace.Measurement("House.Board")){
    if(car.Scout)car.Embark(car.places[0],driver);else if(driver)driver.BoardHouse(car);else player.BoardHouse(car);
   }
   return car;
  }
  // Shared shell assets cover the paint and chassis. The first cabin also
  // consults Unity's built-in geometry and combines the trim around its own
  // pivots. Instantiate those recipes once while the loading view is up.
  // Keep only the same shared meshes used by the actual vehicles.
  static bool interiorsReady;
  internal static void PrepareInteriors(ValleyPlayer player){
   if(interiorsReady||BattleRules.Has("--cold-cabins"))return;
   var state=Random.state;
   long start=System.Diagnostics.Stopwatch.GetTimestamp();
   double Elapsed()=>(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
   try{
    Shape(PrimitiveType.Cube);Shape(PrimitiveType.Cylinder);
    double basic=Elapsed();
    // Both standard purchase paths, including the front-line depots.
    var kit=new HouseKit();kit.Preset(1);PrimeCoach(kit);
    double support=Elapsed();
    kit=new HouseKit();kit.ScoutSet(3);PrimeCoach(kit);
    double scout=Elapsed();
    // Exercise the independent popup hinge and roof assemblies as well.
    kit=new HouseKit();kit.Preset(3);PrimeCoach(kit);
    kit=new HouseKit();kit.Preset(5,true);PrimeCoach(kit);
    interiorsReady=true;
    Debug.Log($"CABIN PRIME primitive={basic:F2} support={support-basic:F2} scout={scout-support:F2} totalMs={Elapsed():F2}");
   }finally{Random.state=state;}

   void PrimeCoach(HouseKit kit){
    var obj=new GameObject("Cabin mesh preparation");
    obj.SetActive(false);
    var car=obj.AddComponent<ValleyHouseArmor>();
    car.owner=player;
    car.transform.localScale=Vector3.one*ValleyNajin.ChildScale;
    try{car.Build(kit,true);}
    finally{
     // These palette materials are local to the inactive preparation
     // object. Never touch the common exterior paint or shared meshes.
     foreach(var mat in car.paints.Values)if(mat)Destroy(mat);
     car.paints.Clear();
     Destroy(obj);
    }
   }
  }
  void Build(HouseKit k,bool prepareOnly=false){
   tracks=k.tracks;primary=k.main;popup=k.scout==0&&k.hull==3;
   amphibious=k.scout==0&&k.hull==5;
   fastHull=k.scout==0&&(k.hull==3||k.hull==4);
   support=k.Support;assault=k.Assault;
   foreach(var p in k.paint)Ink(p.Key,p.Value);
   Ink("Trim",HouseKit.Hex("343951"));Ink("Dark",HouseKit.Hex("10101a"));Ink("Chrome",HouseKit.Hex("d1d6dc"));
   Ink("Ivory",HouseKit.Hex("fff6d9"));Ink("Gold",HouseKit.Hex("ffac0c"));Ink("Red",Color.red);Ink("Green",HouseKit.Hex("61ae44"));
   // Fitted shells replace the donor geometry, but still animate about its
   // exact pivots. Keep the fallback when no skin exists for this preset.
   var skin=LoadShell(k.scout!=0?"S"+k.scout:"H"+k.hull+(tracks?"T":""));
   bool fitted=skin!=null;
   Transform Pivot(string key,Vector3 at=default,Transform parent=null)=>
    fitted?Node(parent?parent:transform,key,at):Part(key,at,parent);
   if(k.scout>0)BuildScout(k,skin);
   else{
   Pivot("H"+k.hull);Pivot("C"+k.cabin);Pivot("Base");seatBack=Pivot("Seat");
   door=Pivot("Door",new(-.81f,.854f,-1.102f));
   Pivot("D"+k.cabin,default,door);
   helm=Pivot("Helm",new(-.39f,1.353f,.235f));
   Block(new(0,.559f,0),new(1.86f,.57f,3.69f));
   Block(new(0,1.5f,-1.32f),new(1.7f,1.32f,.1f));
   // Transparent driving port is still armoured in the house. It intercepts
   // the round before a driver collider in either camera view.
   Block(new(0,1.576f,.642f),new(1.563f,1.078f,.056f));
   Block(new(0,2.15f,-.33f),new(1.82f,.22f,2.16f));
   Block(new(.8f,1.5f,-.78f),new(.11f,1.35f,1.08f));
   Block(new(0,.63f,.39f),new(.1f,1.26f,.78f),door);
   }
   foreach(int a in new[]{-1,1}){
    if(!Scout){
    Block(new(.8f*a,1.016f,.19f),new(.12f,.375f,.94f));
    foreach(float z in new[]{-.25f,.63f,-1.23f})Block(new(.8f*a,1.5f,z),new(.133f,1.33f,.135f));
    }
    int count=FitRunningGear(k);
    for(int j=0;j<count;j++){
     float z=Mathf.Lerp(-1.2f,1.2f,j/(count-1f));
     Vector3 wheelAt=new(.846f*a,tracks?returnRadius:.367f,z);
     var w=tracks?Part("W"+k.wheel,wheelAt):Pivot("W"+k.wheel,wheelAt);
     if(Scout){
      w.localPosition=new(.849f*a,.367f,Mathf.Sign(z)*1.34f);
      if(!fitted&&design!=2)Part("Badge",default,w);
     }
     if(tracks)w.localScale=new Vector3(.86f,roller,roller);
     wheels.Add(w);
    }
    if(tracks)for(int j=0;j<Pins;j++){
     var link=Part("Track",new(.846f*a,0,0));
     link.localScale=new(1,.79f,(pinPitch-.0035f)/.149f);
     links.Add(link);
    }
    float y=Scout?(design==4?.78f:.695f):new[]{0,.584f,.793f,.668f,.869f,.482f}[k.hull];
    var lamp=popup?Pivot("Popup",new(.638f*a,y,1.555f)):Node(transform,"Headlight",new(.64f*a,y,Scout?1.858f:1.838f));
    lamps.Add(lamp);
    Ink("Beam",Color.white);
    if(!fitted){
     int bulbs=Scout?1:k.hull==1?2:k.hull==5?3:1;
     for(int j=0;j<bulbs;j++){
      var lens=Part(popup||Scout&&design is 2 or 6?"Lens":"Round",new((j-(bulbs-1)*.5f)*.127f,0,popup?.14f:.019f),lamp,"Beam");
      if(bulbs>1)lens.localScale=Vector3.one*.514f;
     }
    }
    var light=Node(lamp,"Projector",new(0,0,popup?.44f:.13f)).gameObject.AddComponent<Light>();
    light.type=LightType.Spot;light.range=32;light.spotAngle=48;light.intensity=18;light.enabled=false;beams.Add(light);
    Ink("Stop",Color.red);Ink("Back",Color.white);Ink("Turn"+a,Color.yellow);
    if(!fitted){
     for(int j=0;j<(popup?2:1);j++)Part(popup||k.hull==4?"Round":"Lens",new(a*(.684f-.235f*j),popup?.685f:.584f,Scout?-1.917f:-1.811f),null,"Stop");
     Part("Marker",new(.49f*a,.494f,Scout?-1.968f:-1.828f),null,"Back");
     foreach(float z in new[]{Scout?-1.958f:-1.836f,Scout?2.002f:1.942f})Part("Marker",new(a*.798f,.491f,z),null,"Turn"+a);
     trim.Add(Part("Lens",new(a*.57f,.369f,1.843f),null,"Chrome"));
     trim.Add(Part("Lens",new(a*.672f,.389f,-1.86f),null,"Trim"));
    }
   }
   if(!Scout){
   mount=Node(transform,"Primary",new(.389f,1.247f,.655f));
   if(primary==1)for(int i=0;i<8;i++)rounds.Add(Node(mount,"Round "+i,default));
   gun=Node(transform,"Secondary",default);
   foam=Node(transform,"Extinguisher nozzle",default);
   }
   if(assault)FitGrille(k.flameScout);
   using(new FieldTrace.Measurement("House.Outfit"))Outfit(k);
   if(prepareOnly)return;
   using(new FieldTrace.Measurement("House.Activate"))gameObject.SetActive(true);
   using var audioStage=new FieldTrace.Measurement("House.Audio");
   MakeMotor(k);
   speaker=gameObject.AddComponent<AudioSource>();ValleyAudio.Space(speaker,88);
   music=gameObject.AddComponent<AudioSource>();ValleyAudio.Space(music,104,true);music.volume=.58f;
   music.clip=VehicleSound("Horn"+(k.horn==1?"":k.horn.ToString()));
   Animate(0,false);
  }
  void Cue(string key,float volume=1)=>speaker.PlayOneShot(VehicleSound(key),volume);
  void Glow(string key,Color c,bool on){
   var m=paints[key];m.color=HasSkin?Color.white:c*(on?1:.23f);m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",on?c*3:Color.black);
  }
  AudioSource idleVoice,roadVoice,engineEvents,cabinEvents;
  internal bool ReviewMotor=>running&&idleVoice&&idleVoice.isPlaying;
  internal bool ReviewCruise=>roadVoice&&roadVoice.isPlaying&&roadVoice.volume>0;
  ValleyYunmi perspective;
  int driveGear,pedalInput,lastPedal;
  bool running,passing,sleepingDrive;
  float nextShift,nextPass,nextPedal,nextSkid,startedAt,lastVelocity;
  AudioSource DriveVoice(string bank,bool exterior,float range=36){
   var voice=gameObject.AddComponent<AudioSource>();
   voice.playOnAwake=false;
   if(exterior)ValleyAudio.Space(voice,range);
   else ValleyAudio.NearMic(voice,11);
   voice.dopplerLevel=0;
   if(bank!=null){
    voice.loop=true;voice.volume=0;voice.clip=owner.sound.ActionClip(bank);
   }
   return voice;
  }
  void LateUpdate(){
    using var frameTimer=new FieldTrace.Measurement("HouseArmor.LateUpdate");
   SubmitDents();
   RestPorts();
   CoolJet();
   if(!owner||!owner.sound||!motor||owner.Paused)return;
   bool drive=!Flooded&&Hull>25&&MatchDriverReady&&!(Speed==0&&owner.StrategicView&&owner.StrategicView.MatchEnded);
   if(!drive){
    sleepingDrive=false;
    if(running){
     running=passing=false;driveGear=lastPedal=0;
     PauseMotor();engineEvents.Stop();cabinEvents.Stop();ParkLoop();
    }
    motor.volume=0;
    return;
   }
   float now=Time.time,v=Mathf.Abs(Speed);
   Vector3 delta=owner.sound.Ear-transform.position;
   bool near=delta.sqrMagnitude<36*36;
   bool airborne=ValleyAudio.OnAir;
   bool onboard=owner.Car==this&&!airborne;
   // Space() already supplies the roll-off curve. Distance here is
   // only a voice budget, never a second attenuation envelope.
   if(airborne||delta.sqrMagnitude>=53*53){
    if(!sleepingDrive&&running){
     PauseMotor();engineEvents.Stop();cabinEvents.Stop();
    }
    sleepingDrive=true;passing=false;lastVelocity=v;lastPedal=pedalInput;
    return;
   }
   if(!running){
    BootMotor(v);
    if(!sleepingDrive&&near&&v<.8f)engineEvents.PlayOneShot(owner.sound.ActionClip("Ignition"),.31f);
    else startedAt-=2;
   }
   sleepingDrive=false;
   bool cabin=onboard&&perspective&&!perspective.ThirdPerson&&(!Scout||localSeat!=null&&localSeat.Settled&&localSeat.Inside);

   // Speed bands with hysteresis follow each chassis without changing the driving model.
   float band=Scout?5:tracks?2.7f:3.8f;
   int gear=driveGear;
   if(v<.7f)gear=0;
   else if(now>=nextShift){
    if(v>(gear+1)*band+.45f&&gear<4)gear++;
    else if(v<gear*band-.65f&&gear>0)gear--;
   }
   if(gear!=driveGear){
    if(cabin&&v>1&&now-startedAt>.5f)cabinEvents.PlayOneShot(owner.sound.ActionClip("Shift"),.41f);
    driveGear=gear;nextShift=now+.46f;
   }
   SpinRotor(v,band,now,delta.sqrMagnitude,cabin);
   if(pedalInput!=lastPedal&&pedalInput!=0){
    if(cabin&&now>=nextPedal){
     cabinEvents.PlayOneShot(owner.sound.ActionClip("Pedal"),.21f);nextPedal=now+.38f;
    }
    if(near&&!tracks&&pedalInput<0&&lastVelocity>5&&v<lastVelocity&&now>=nextSkid){
     engineEvents.PlayOneShot(owner.sound.ActionClip("Skid"),.39f);nextSkid=now+2.2f;
    }
   }
   lastPedal=pedalInput;lastVelocity=v;
   // Only approaching cars on a near pass. Rearm once the car has cleared the listener.
   if(delta.sqrMagnitude>22*22)passing=false;
   if(!onboard&&!passing&&v>5&&now>=nextPass&&delta.sqrMagnitude<16*16){
    float ahead=Vector3.Dot(transform.forward,delta)*Mathf.Sign(Speed);
    if(ahead>0&&ahead<v*1.3f&&delta.sqrMagnitude-ahead*ahead<81){
     engineEvents.PlayOneShot(owner.sound.ActionClip("Pass"),.151f);
     passing=true;nextPass=now+4;
    }
   }
  }
  void Animate(float dt,bool braking){
   signalTimer=Mathf.Abs(Steer)>.12f?signalTimer+dt:0;
   Lighting(dt);
   Glow("Stop",Color.red,braking);Glow("Back",Color.white,Speed<-.15f);
   for(int a=-1;a<=1;a+=2)Glow("Turn"+a,new Color(1,.37f,.01f),Steer*a>.12f&&signalTimer%.66f<.36f);

   // Fold the seat out of the passage until the driver has turned forward.
   if(seatBack)seatBack.localPosition=new(0,0,-.61f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.73f,.93f,Board))));
   helm.localRotation=Quaternion.Euler(14,0,-Steer*62);
   spin+=Speed*dt;
   float turn=tracks&&Hull>25?Steer*68*Mathf.Deg2Rad*(fit?.s[3]??.846f)*SizeFactor:0;
   leftRun+=(Speed+turn)*dt/SizeFactor;
   rightRun+=(Speed-turn)*dt/SizeFactor;
   foreach(var w in wheels){
    var p=w.localPosition;
    w.localRotation=Quaternion.Euler(0,(p.x<0?180:0)+(!tracks&&p.z>1?Steer*26:0),0)*Quaternion.Euler(Mathf.Sign(p.x)*(p.x<0?leftRun:rightRun)*(tracks?Mathf.Rad2Deg/(beltRadius-.0345f):157/w.localScale.x),0,0);
    if(!tracks&&!Afloat(transform.position)&&Floor(transform.TransformPoint(p.x,0,p.z),out var f)){
     p.y=(fit==null?.367f:fit.s[2])+Mathf.Clamp(transform.InverseTransformPoint(f).y,-.165f,.126f);w.localPosition=p;
    }
   }
   LayBelts();
  }
 }
}
