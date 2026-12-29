using UnityEngine;

namespace ValleyCamcorder
{
 // Emit at the nearest facade, road, light, or living crown. Reposition
 // inaudible voices only. Never drag a loud motor across the stereo image.
 internal sealed class ValleyCourtSound : MonoBehaviour
 {
  enum Bed { Street, Motor, Tube, Kitchen, Leaves, Chorus }
  sealed class Source
  {
   internal Bed kind;
   internal AudioSource speaker;
   internal AudioLowPassFilter air;
   internal Vector3 anchor,pending;
   internal float radius,target,cutoff,offset;
   internal bool changing;
   internal void Set(Vector3 position,float level,float upper){
    if(level<=0){target=0;cutoff=upper;return;}
    if((anchor-position).sqrMagnitude>.49f){
     pending=position;
     changing=true;
    }else changing=false;
    target=level;cutoff=upper;
   }
   internal void Tick(float dt){
    if(changing&&speaker.volume<.0009f){
     speaker.transform.position=anchor=pending;
     changing=false;
    }
    if(!speaker.isPlaying&&target<=0)return;
    if(!speaker.isPlaying){
     speaker.time=offset*speaker.clip.length;
     speaker.Play();
    }
    speaker.volume=Mathf.MoveTowards(speaker.volume,changing?0:target,dt*(changing?1.91f:.478f));
    if(speaker.volume<=0&&target<=0)speaker.Stop();
    if(speaker.isPlaying)air.cutoffFrequency=Mathf.Lerp(air.cutoffFrequency,cutoff,1-Mathf.Exp(-13*dt));
   }
  }
  Source[] voices;
  ValleyPlayer owner;
  ValleyQuarter estate;
  float testAt;
  int started;
  static readonly string[] recordings={"ServiceRoad","Condenser","Strip","Kitchen","Zelkova"};
  internal int ActiveBeds=>started;
  internal void Bind(ValleyPlayer player,ValleyQuarter site){
   owner=player;estate=site;
   var natural=Resources.LoadAll<AudioClip>("HwayangCicadas");
   voices=new Source[natural.Length>0?6:5];
   for(int i=0;i<voices.Length;i++){
    var kind=(Bed)i;
    var sound=kind==Bed.Chorus?natural[0]:Resources.Load<AudioClip>("Block/Sound/"+recordings[i]);
    if(!sound){Debug.LogError("MISSING quarter near field "+kind);continue;}
    float range=kind switch{
     Bed.Street=>189,Bed.Motor=>22,Bed.Tube=>10,Bed.Kitchen=>14,Bed.Leaves=>39,_=>49
    };
    var node=new GameObject("Near field "+kind);
    node.transform.SetParent(transform,false);
    var speaker=node.AddComponent<AudioSource>();
    speaker.playOnAwake=false;
    speaker.clip=sound;speaker.loop=true;speaker.priority=191+i;
    speaker.dopplerLevel=0;speaker.volume=0;
    speaker.spread=kind==Bed.Street?136:kind==Bed.Leaves?78:31;
    ValleyAudio.Space(speaker,range,kind==Bed.Street);
    var air=node.AddComponent<AudioLowPassFilter>();
    air.lowpassResonanceQ=.62f;
    voices[i]=new Source{kind=kind,speaker=speaker,air=air,radius=range,cutoff=12500,
                         offset=.04f+i*.123f};
   }
   Debug.Log($"COURT SOURCES {voices.Length} road, condenser, neon, kitchen, crown");
  }
  void OnDisable(){
   if(voices==null)return;
   foreach(var v in voices)if(v!=null&&v.speaker){v.speaker.Stop();v.speaker.volume=0;v.target=0;}
   testAt=0;
  }
  static float Nearest(float s,float step)=>Mathf.Round(s/step)*step;
  void Select(Vector3 ear){
   Vector3 p=ear-estate.transform.position;
   float outside=owner.sound.InsideMix;
   bool basement=owner.sound.Chamber=="Deck";
   // Road shoulders are outside the play boundary. Quantized source sites
   // keep the urban background steady during a climb or at low frame rates.
   var lane=new Vector3(135,10.5f,Nearest(p.z,63));
   if(Mathf.Abs(303-p.z)<Mathf.Abs(135-p.x))lane=new Vector3(Nearest(p.x,63),12.6f,303);
   if(Mathf.Abs(-37-p.z)<Mathf.Abs(lane.z-p.z)+Mathf.Abs(lane.x-p.x))lane=new Vector3(Nearest(p.x,63),9.3f,-37);
   Vector3 street=estate.transform.position+lane;
   var motor=Vector3.positiveInfinity;
   var room=motor;
   var lighting=motor;
   float best=39*39;
   foreach(var a in ValleyTower.All){
    var pos=a.inv*(ear-a.zero);
    if(Mathf.Abs(pos.x)>a.width*.5f+29||Mathf.Abs(pos.z)>a.depth*.5f+29)continue;
    if(a.first<0){
     if(basement)lighting=a.zero+new Vector3(Nearest(pos.x,8),3.17f,Nearest(pos.z,8));
     continue;
    }
    int level=Mathf.Clamp(Mathf.RoundToInt((pos.y-1.4f)/a.rise)+1,1,a.top);
    if(owner.sound.ChamberBlock==a.number){
     float x=a.layout=="gallery"?Mathf.Clamp(Nearest(pos.x,5.2f),-a.width*.46f,a.width*.46f):0;
     float z=a.layout=="shop"?Nearest(pos.z,3.6f):a.hall[2];
     if(owner.sound.Chamber!="Lift")lighting=a.World(new Vector3(x,a.rise-.273f,z),level);
    }
    // A row of split units on the enclosed elevation. Keep the entrance and
    // public stairs free and locate the domestic bed behind a different bay.
    float side=pos.x<0?-1:1;
    float u=side*Mathf.Clamp(Nearest(Mathf.Abs(pos.x),6.36f),5.16f,a.width*.5f-1.1f);
    var candidate=a.World(new Vector3(u,.89f,-a.depth*.5f-.17f),level);
    float d=(candidate-ear).sqrMagnitude;
    if(d<best){best=d;motor=candidate;}
    if(a.layout=="shop")continue;
    var back=a.World(new Vector3(u,1.61f,(pos.z>0?1:-1)*(a.depth*.5f-.23f)),level);
    if((back-ear).sqrMagnitude<(room-ear).sqrMagnitude)room=back;
   }
   var leaf=estate.garden.SoundingCrown(ear);
   foreach(var voice in voices)if(voice!=null){
    (Vector3 point,float level,float band)=voice.kind switch{
     Bed.Street=>(street,.41f*Mathf.Sqrt(outside),3940),
     Bed.Motor=>(motor,.362f,4300),
     Bed.Tube=>(lighting,.112f,5720),
     Bed.Kitchen=>(room,.289f,3620),
     Bed.Leaves=>(leaf,.24f*outside*(ValleyWeather.Storm?.47f:1),6940),
     _=>(leaf+Vector3.up*.64f,ValleyWeather.ClearSky?outside*(voice.speaker.clip.name=="JulyChorus"?.055f:.164f):0,7930)
    };
    if(level<.0001f||(point-ear).sqrMagnitude>voice.radius*voice.radius){
     voice.Set(default,0,band);continue;
    }
    float through=owner.sound.Transmission(ear,point,out float cutoff);
    voice.Set(point,level*through,Mathf.Min(band,cutoff));
   }
  }
  void Update(){
   if(voices==null||!owner||!owner.sound||AudioListener.pause)return;
   if(Time.unscaledTime>=testAt){
    testAt=Time.unscaledTime+.219f;
    if(!ValleyAudio.OnAir)Select(owner.sound.Ear);
    else foreach(var v in voices)if(v!=null)v.Set(default,0,1800);
   }
   started=0;
   foreach(var v in voices)if(v!=null){
    v.Tick(Mathf.Min(.08f,Time.unscaledDeltaTime));
    if(v.speaker.isPlaying)started++;
   }
  }
 }
}
