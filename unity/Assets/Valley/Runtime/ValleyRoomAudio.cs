using UnityEngine;

namespace ValleyCamcorder
{
 // Distance rolloff still belongs to the 3D mixer. This stage models only
 // transmission through surfaces and the room that surrounds the listener.
 public sealed partial class ValleyAudio
 {
  AudioReverbFilter soleReturn,handlingReturn;
  string enclosure="Street";
  int roomNumber,roomFloor;
  float measureNext;
  internal string Chamber=>enclosure;
  internal int ChamberFloor=>roomFloor;
  internal int ChamberBlock=>roomNumber;
  internal float Decay=>soleReturn&&soleReturn.enabled?soleReturn.decayTime:0;
  internal float InsideMix=>enclosure switch{
   "Deck"=>.112f,"Lift"=>.056f,"Stairs"=>.213f,"Lobby"=>.498f,"Gallery"=>.724f,"Shop"=>.337f,_=>1
  };
  readonly RaycastHit[] partition=new RaycastHit[12];
  int throughFrame=-1;
  Vector3 fromPoint,toPoint;
  float throughGain,throughBand;
  static void Surround(AudioReverbFilter fx,string room,bool step){
   if(!fx)return;
   if(room=="Street"){fx.enabled=false;return;}
   // RT60 and first-reflection delay are scene design values. The small
   // steel car has a bright, short return. The garage has a diffuse tail.
   (float time,float high,float early,float late,float size)=room switch{
    "Deck"=>(1.82f,.67f,.041f,.063f,-712f),
    "Lift"=>(.29f,1.09f,.0031f,.008f,-1213f),
    "Stairs"=>(1.361f,.79f,.019f,.033f,-717f),
    "Lobby"=>(.878f,.71f,.014f,.023f,-1070f),
    "Gallery"=>(.486f,.599f,.024f,.035f,-1514f),
    _=>(.578f,.465f,.013f,.029f,-1263f)
   };
   fx.reverbPreset=AudioReverbPreset.User;
   fx.dryLevel=0;fx.room=size-(step?0:361);
   fx.roomHF=room=="Lift"?-91:-556;
   fx.decayTime=time;fx.decayHFRatio=high;
   fx.reflectionsLevel=-483;fx.reflectionsDelay=early;
   fx.reverbLevel=-281;fx.reverbDelay=late;
   fx.diffusion=room=="Lift"?62:87;fx.density=room=="Gallery"?45:84;
   fx.enabled=true;
  }
  void ListenInside(){
   bool active=ValleyQuarter.Live&&!OnAir&&listener&&depthTarget<.27f;
   if(!active&&enclosure=="Street")return;
   if(active&&Time.unscaledTime<measureNext)return;
   measureNext=active?Time.unscaledTime+.127f:0;
   string zone="Street";roomFloor=roomNumber=0;
   if(active){
    var p=Ear;
    ValleyTower.TryLocate(p-Vector3.up*.52f,out roomNumber,out roomFloor,out zone);
    if(zone=="Lift"){
     var lift=ValleyLift.Find(roomNumber);
     if(lift)roomFloor=lift.Floor;
    }
   }
   if(enclosure==zone)return;
   enclosure=zone;
   if(!soleReturn&&steps)soleReturn=steps.gameObject.AddComponent<AudioReverbFilter>();
   if(!handlingReturn&&cues)handlingReturn=cues.gameObject.AddComponent<AudioReverbFilter>();
   Surround(soleReturn,zone,true);Surround(handlingReturn,zone,false);
  }
  static bool MapRoom(Vector3 p,out int block,out int floor,out string zone)=>
    ValleyTower.TryLocate(p,out block,out floor,out zone);

  internal float Transmission(Vector3 origin,Vector3 at,out float band){
   band=22000;
            if(cabinWeight>.001f&&(at-origin).sqrMagnitude>4){
                band=Mathf.Lerp(15800,948,cabinWeight);
                return Mathf.Lerp(1,.367f,cabinWeight);
            }
            if(!ValleyQuarter.Live)return 1;
   var span=at-origin;
   float sq=span.sqrMagnitude;
   if(sq<.81f)return 1;
   if(throughFrame==Time.frameCount&&(fromPoint-origin).sqrMagnitude<.0025f&&(toPoint-at).sqrMagnitude<.0025f){
    band=throughBand;return throughGain;
   }
   // Read the speaker at its real point, even during an aerial transition.
   // A vertical interval matters only behind a slab: looking out of an open
   // gallery at an outdoor source is not another intervening storey.
   bool receiver=MapRoom(origin-Vector3.up*.48f,out int b,out int f,out string a);
   bool emitter=MapRoom(at,out int b2,out int f2,out string a2);
   float gain=1;
   int slabs=0,walls=0,panes=0;
   float distance=Mathf.Sqrt(sq);
   var dir=span/distance;
   int count=Physics.RaycastNonAlloc(origin+dir*.11f,dir,partition,distance-.19f,
    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   for(int i=0;i<count;i++){
    var hit=partition[i];
    if(!hit.collider||!hit.collider.TryGetComponent<ValleySurface>(out var skin))continue;
    if(!skin.architecture&&!skin.stair)continue;
    if(skin.bank is "glass" or "window")panes++;
    else if(Mathf.Abs(hit.normal.y)>.81f)slabs++;
    else walls++;
   }
   // Overlapping floor laminates count once, never as a row of walls.
   if(slabs>0){
    int levels=receiver&&emitter&&b==b2?Mathf.Clamp(Mathf.Abs(f-f2),1,4):1;
    gain*=levels switch{1=>.354f,2=>.183f,3=>.102f,_=>.063f};
    band=Mathf.Min(band,1920f/(.6f+.4f*levels));
   }
   if(walls>0){gain*=walls>1?.334f:.552f;band=Mathf.Min(band,walls>1?2170:3410);}
   if(panes>0){gain*=.761f;band=Mathf.Min(band,5820);}
   if((a=="Lift"||a2=="Lift")&&!(b==b2&&a==a2)){
    var lift=ValleyLift.Find(a=="Lift"?b:b2);
    float door=lift?lift.Door:0;
    gain*=Mathf.Lerp(.215f,.86f,door);
    band=Mathf.Min(band,Mathf.Lerp(1050,7330,door));
   }
   throughFrame=Time.frameCount;fromPoint=origin;toPoint=at;throughBand=band;
   return throughGain=Mathf.Max(.024f,gain);
  }

  float PortalGain(Vector3 p,out float cutoff){
   if(listener)return Transmission(Ear,p,out cutoff);
   cutoff=22000;return 1;
  }
 }
}
