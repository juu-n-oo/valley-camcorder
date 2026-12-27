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
   k.Preset(Random.Range(1,6),Random.value<.48f);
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
   PrepareCoats();
   // Decode the finite set of packed cabins and build their fairings during map load.
   // Late reinforcements must never decode a texture on the combat thread.
   foreach(var id in new[]{"H1","H2","H3","H4","H5","H1T","H2T","H3T","H4T","H5T","S3","S4","S5","S7"})LoadShell(id);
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
  float lift,spin,leftRun,rightRun;
  internal bool amphibious,fastHull,support,assault;
  internal bool scoutPrimary;
  internal void AimScout(Vector3 point,bool click,bool hold){
   if(!assault)return;
   var dir=transform.InverseTransformDirection(point-mount.position).normalized;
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
  Material Ink(string key,Color color){
   if(paints.TryGetValue(key,out var m))return m;
   m=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=color};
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
  internal static ValleyHouseArmor Spawn(ValleyPlayer player,Vector3 at,Vector3 dir,HouseKit kit,ValleyCharacterDemo driver=null,bool display=false){
   if(meshes.Count==0)PrepareVehicles();
   var car=new GameObject("House "+kit.hull+" / "+kit.cabin).AddComponent<ValleyHouseArmor>();
   car.transform.SetPositionAndRotation(at,Quaternion.LookRotation(dir));
   car.owner=player;car.npc=driver;
   car.transform.localScale=Vector3.one*ValleyNajin.ChildScale;
   car.Build(kit);
   if(display){
    car.enabled=false;car.motor.Stop();
    foreach(var c in car.GetComponentsInChildren<Collider>())c.enabled=false;
    return car;
   }
   ValleyExposure.Bind(player,car);
   if(car.Scout)car.Embark(car.places[0],driver);else if(driver)driver.BoardHouse(car);else player.BoardHouse(car);
   return car;
  }
  void Build(HouseKit k){
   tracks=k.tracks;primary=k.main;popup=k.scout==0&&k.hull==3;
   amphibious=k.scout==0&&k.hull==5;
   fastHull=k.scout==0&&(k.hull==3||k.hull==4);
   support=k.Support;assault=k.Assault;
   foreach(var p in k.paint)Ink(p.Key,p.Value);
   Ink("Trim",HouseKit.Hex("343951"));Ink("Dark",HouseKit.Hex("10101a"));Ink("Chrome",HouseKit.Hex("d1d6dc"));
   Ink("Ivory",HouseKit.Hex("fff6d9"));Ink("Gold",HouseKit.Hex("ffac0c"));Ink("Red",Color.red);Ink("Green",HouseKit.Hex("61ae44"));
   if(k.scout>0)BuildScout(k);
   else{
   Part("H"+k.hull);Part("C"+k.cabin);Part("Base");seatBack=Part("Seat");
   door=Part("Door",new(-.81f,.854f,-1.102f));
   Part("D"+k.cabin,default,door);
   helm=Part("Helm",new(-.39f,1.353f,.235f));
   Block(new(0,.559f,0),new(1.86f,.57f,3.69f));
   Block(new(0,1.5f,-1.32f),new(1.7f,1.32f,.1f));
   Block(new(0,2.15f,-.33f),new(1.82f,.22f,2.16f));
   Block(new(.8f,1.5f,-.78f),new(.11f,1.35f,1.08f));
   Block(new(0,.63f,.39f),new(.1f,1.26f,.78f),door);
   }
   foreach(int a in new[]{-1,1}){
    if(!Scout){
    Block(new(.8f*a,1.016f,.19f),new(.12f,.375f,.94f));
    foreach(float z in new[]{-.25f,.63f,-1.23f})Block(new(.8f*a,1.5f,z),new(.133f,1.33f,.135f));
    }
    int count=tracks?6:k.hull==5?3:2;
    for(int j=0;j<count;j++){
     float z=Mathf.Lerp(-1.2f,1.2f,j/(count-1f));
     bool small=tracks&&j>0&&j<count-1;
     var w=Part("W"+k.wheel,new(.846f*a,small?.234f:.367f,z));
     if(Scout){
      w.localPosition=new(.849f*a,.367f,Mathf.Sign(z)*1.34f);
      if(design!=2)Part("Badge",default,w);
     }
     if(tracks)w.localScale=Vector3.one*(small?.49f:.875f);
     wheels.Add(w);
    }
    if(tracks)for(int j=0;j<44;j++)links.Add(Part("Track",new(.846f*a,0,0)));
    float y=Scout?(design==4?.78f:.695f):new[]{0,.584f,.793f,.668f,.869f,.482f}[k.hull];
    var lamp=popup?Part("Popup",new(.638f*a,y,1.555f)):Node(transform,"Headlight",new(.64f*a,y,Scout?1.858f:1.838f));
    lamps.Add(lamp);
    Ink("Beam",Color.white);
    int bulbs=Scout?1:k.hull==1?2:k.hull==5?3:1;
    for(int j=0;j<bulbs;j++){
     var lens=Part(popup||Scout&&design is 2 or 6?"Lens":"Round",new((j-(bulbs-1)*.5f)*.127f,0,popup?.14f:.019f),lamp,"Beam");
     if(bulbs>1)lens.localScale=Vector3.one*.514f;
    }
    var light=Node(lamp,"Projector",new(0,0,popup?.44f:.13f)).gameObject.AddComponent<Light>();
    light.type=LightType.Spot;light.range=32;light.spotAngle=48;light.intensity=18;light.enabled=false;beams.Add(light);
    Ink("Stop",Color.red);Ink("Back",Color.white);Ink("Turn"+a,Color.yellow);
    for(int j=0;j<(popup?2:1);j++)Part(popup||k.hull==4?"Round":"Lens",new(a*(.684f-.235f*j),popup?.685f:.584f,Scout?-1.917f:-1.811f),null,"Stop");
    Part("Marker",new(.49f*a,.494f,Scout?-1.968f:-1.828f),null,"Back");
    foreach(float z in new[]{Scout?-1.958f:-1.836f,Scout?2.002f:1.942f})Part("Marker",new(a*.798f,.491f,z),null,"Turn"+a);
    trim.Add(Part("Lens",new(a*.57f,.369f,1.843f),null,"Chrome"));
    trim.Add(Part("Lens",new(a*.672f,.389f,-1.86f),null,"Trim"));
   }
   if(!Scout){
   mount=Node(transform,"Primary",new(.389f,1.247f,.655f));
   if(primary==1)for(int i=0;i<8;i++)rounds.Add(Node(mount,"Round "+i,default));
   gun=Node(transform,"Secondary",default);
   foam=Node(transform,"Extinguisher nozzle",default);
   }
   if(assault){
    primary=k.flameScout?2:1;slot=k.flameScout?0:1;
    mount=gun=foam=Node(transform,"Grille gun",new(0,.724f,1.863f));
    if(k.flameScout){
     Part("Flame",default,mount);Part("Bell",new(0,0,1.132f),mount).localRotation=Quaternion.Euler(90,0,0);
    }else Part("Gun",default,mount);
    mount.localScale=Vector3.one*.42f;
   }
   Outfit(k);
   motor=gameObject.AddComponent<AudioSource>();motor.loop=true;motor.spatialBlend=.85f;motor.volume=0;
   motor.clip=VehicleSound("Motor");motor.Play();
   speaker=gameObject.AddComponent<AudioSource>();speaker.spatialBlend=.87f;speaker.minDistance=5;
   music=gameObject.AddComponent<AudioSource>();music.spatialBlend=.92f;music.minDistance=4;music.volume=.58f;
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
  bool running,passing;
  float nextShift,nextPass,nextPedal,nextSkid,startedAt,lastVelocity;
  AudioSource DriveVoice(string bank,bool exterior){
   var voice=gameObject.AddComponent<AudioSource>();
   voice.playOnAwake=false;voice.spatialBlend=exterior?1:0;
   voice.rolloffMode=AudioRolloffMode.Linear;voice.minDistance=3;voice.maxDistance=36;
   voice.dopplerLevel=0;
   if(bank!=null){
    voice.loop=true;voice.volume=0;voice.clip=owner.sound.ActionClip(bank);
   }
   return voice;
  }
  void LateUpdate(){
   CoolJet();
   if(!owner||!owner.sound||!motor||owner.Paused)return;
   bool drive=!Flooded&&Hull>25&&(Scout?places[0]!=null&&places[0].Settled:Ready&&(Human||npc));
   if(!drive){
    if(running){
     running=passing=false;driveGear=lastPedal=0;
     idleVoice.Stop();roadVoice.Stop();engineEvents.Stop();cabinEvents.Stop();
    }
    motor.volume=0;
    return;
   }
   float now=Time.time,v=Mathf.Abs(Speed);
   Vector3 delta=owner.sound.listener.position-transform.position;
   bool near=delta.sqrMagnitude<36*36;
   bool onboard=owner.Car==this;
   if(!running){
    if(!idleVoice){
     idleVoice=DriveVoice("Idle",true);roadVoice=DriveVoice("Cruise",false);
     engineEvents=DriveVoice(null,true);cabinEvents=DriveVoice(null,false);
     perspective=owner.GetComponent<ValleyYunmi>();
    }
    running=true;lastVelocity=v;startedAt=now;
    if(near&&v<.8f)engineEvents.PlayOneShot(owner.sound.ActionClip("Ignition"),.43f);
    else startedAt-=2;
    idleVoice.Play();
   }
   bool cabin=onboard&&perspective&&!perspective.ThirdPerson&&(!Scout||localSeat!=null&&localSeat.Settled&&localSeat.Inside);
   float step=Time.deltaTime*2.4f;
   float travel=Mathf.InverseLerp(.2f,4,v);
   float mix=Mathf.MoveTowards(1-idleVoice.spatialBlend,cabin?1:0,step*3);
   idleVoice.spatialBlend=1-mix;
   idleVoice.volume=.24f*(1-travel)*Mathf.InverseLerp(.4f,1.35f,now-startedAt);
   idleVoice.pitch=.94f+travel*.24f;
   if(cabin&&!roadVoice.isPlaying)roadVoice.Play();
   roadVoice.volume=mix*travel*.28f;
   cabinEvents.volume=mix;
   if(!cabin&&mix==0){if(roadVoice.isPlaying)roadVoice.Stop();if(cabinEvents.isPlaying)cabinEvents.Stop();}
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
   float rpm=Mathf.Clamp01(v/band-driveGear);
   roadVoice.pitch=.83f+.36f*rpm;
   motor.pitch=.68f+.48f*rpm+.028f*v;
   motor.volume=travel*Mathf.Lerp(.32f,.046f,mix);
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
     engineEvents.PlayOneShot(owner.sound.ActionClip("Pass"),.33f);
     passing=true;nextPass=now+4;
    }
   }
  }
  void Animate(float dt,bool braking){
   signalTimer=Mathf.Abs(Steer)>.12f?signalTimer+dt:0;
   lift=Mathf.MoveTowards(lift,lit?1:0,dt*4);
   foreach(var b in beams)b.enabled=lit&&(!popup||lift>.7f);
   if(popup)foreach(var t in lamps)t.localPosition=new(t.localPosition.x,.43f+.238f*lift,1.555f);
   Glow("Beam",Color.white,lit);Glow("Stop",Color.red,braking);Glow("Back",Color.white,Speed<-.15f);
   for(int a=-1;a<=1;a+=2)Glow("Turn"+a,new Color(1,.37f,.01f),Steer*a>.12f&&signalTimer%.66f<.36f);

   // Fold the seat out of the passage until the driver has turned forward.
   if(seatBack)seatBack.localPosition=new(0,0,-.61f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.73f,.93f,Board))));
   helm.localRotation=Quaternion.Euler(14,0,-Steer*62);
   spin+=Speed*dt;
   float turn=tracks&&Hull>25?Steer*68*Mathf.Deg2Rad*.846f*SizeFactor:0;
   leftRun+=(Speed+turn)*dt/SizeFactor;
   rightRun+=(Speed-turn)*dt/SizeFactor;
   foreach(var w in wheels){
    var p=w.localPosition;
    w.localRotation=Quaternion.Euler(0,(p.x<0?180:0)+(!tracks&&p.z>1?Steer*26:0),0)*Quaternion.Euler(Mathf.Sign(p.x)*(p.x<0?leftRun:rightRun)*157/w.localScale.x,0,0);
    if(!tracks&&!Afloat(transform.position)&&Floor(transform.TransformPoint(p.x,0,p.z),out var f)){
     p.y=(fit==null?.367f:fit.s[2])+Mathf.Clamp(transform.InverseTransformPoint(f).y,-.165f,.126f);w.localPosition=p;
    }
   }
   const float arc=.325f*Mathf.PI,len=4.8f+2*arc;
   for(int i=0;i<links.Count;i++){
    var t=links[i];float u=Mathf.Repeat((i%44)*len/44+(t.localPosition.x<0?leftRun:rightRun),len),z=-1.2f+u,y=.325f,a=0;
    if(u>4.8f+arc){a=(u-4.8f-arc)/.325f+Mathf.PI;z=-1.2f+.325f*Mathf.Sin(a);y=.325f*Mathf.Cos(a);}
    else if(u>2.4f+arc){a=Mathf.PI;z=3.6f+arc-u;y=-.325f;}
    else if(u>2.4f){a=(u-2.4f)/.325f;z=1.2f+.325f*Mathf.Sin(a);y=.325f*Mathf.Cos(a);}
    t.localPosition=new(t.localPosition.x,.37f+y,Rail(z));t.localRotation=Quaternion.Euler(a*Mathf.Rad2Deg,0,0);
   }
  }
 }
}
