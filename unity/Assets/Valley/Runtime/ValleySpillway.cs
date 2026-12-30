using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
 // The holes are structural. Their lifetime is independent of a broken
 // supply line and they can be created before the first drop of water.
 internal sealed class ValleySuite : MonoBehaviour
 {
  internal float width,depth;
  internal MeshFilter shell,sashes,linen;
  internal readonly List<Outlet> breaches=new(3);
  internal sealed class Outlet {
   internal float x,z,sill,span,rate;
   internal bool bathroom,partition;
   internal Transform stream,bridge;
   internal MeshRenderer surface;
   internal ParticleSystem mist,spray;
   internal AudioSource sound;
   internal Vector3 land;
   internal float drop,nextSupport;
   internal int band=-1;
   internal bool active;
  }
  internal void Bind(float w){
   shell=GetComponent<MeshFilter>();width=w;depth=name.StartsWith("geumseong")?7.4f:7.1f;
  }
 }

 internal sealed partial class ValleyMapInteractions
 {
  ValleySuite[] suites=Array.Empty<ValleySuite>();
  Material flowMaterial,pipeMaterial;
  Mesh streamCurtain,tornPipe;
  void BindSpills(){
   foreach(var mesh in Resources.LoadAll<Mesh>("FieldCourse/Flow")){
    if(mesh.name=="ValleyMesh-0-0")tornPipe=mesh;
    if(mesh.name=="ValleyMesh-1-0")streamCurtain=mesh;
   }
   if(streamCurtain)flowMaterial=new Material(Resources.Load<Shader>("SpillCurtain"));
   if(tornPipe){
    pipeMaterial=new Material(Shader.Find("Valley/Weathered Surface")){enableInstancing=true};
    pipeMaterial.SetFloat("_Kind",96);
    pipeMaterial.SetFloat("_Smoothness",.58f);pipeMaterial.SetFloat("_Metallic",.61f);
   }
  }

  // The shipped scene has the two glass owners and their proxies centred
  // on the old washstand. The new export moved only the glass itself.
  // Repair either assembly before matching fixture IDs by world position.
  void FitBathWindows(){
   suites=player.world.GetComponentsInChildren<ValleySuite>(true);
   if(suites.Length==0)return;

   var plan=new (float x,float y,float w,float h,float z,float centre,float width)[]{
    (.4725f,1.345f,.945f,2.69f,.168f,.0975f,.195f),
    (1.34f,2.416f,.79f,.548f,.168f,.535f,.68f),
    (1.34f,.741f,.79f,1.482f,.168f,.535f,.68f),
    (.945f,1.812f,.052f,.66f,.22f,.195f,.052f),
    (1.34f,1.812f,.052f,.66f,.22f,.535f,.052f),
    (1.735f,1.812f,.052f,.66f,.22f,.875f,.052f),
    (1.1425f,1.812f,.345f,.609f,.016f,.365f,.29f),
    (1.5375f,1.812f,.345f,.609f,.016f,.705f,.29f),
    (1.8425f,1.345f,.215f,2.69f,.168f,1.4125f,1.075f)
   };
   var boxes=new BoxCollider[plan.Length];
   var hits=new Collider[64];
   int rooms=0,rebased=0,resized=0;
   // A recently regenerated landscape can still have transforms pending
   // when the room search runs. Sync once per map, never per contact.
   Physics.SyncTransforms();
   foreach(var suite in suites){
    var room=suite.transform;
    System.Array.Clear(boxes,0,boxes.Length);
    int count=Physics.OverlapBoxNonAlloc(room.TransformPoint(.975f,1.35f,-suite.depth),
        new Vector3(.968f,1.33f,.119f),hits,room.rotation,Physics.AllLayers,QueryTriggerInteraction.Ignore);
    if(count==hits.Length)continue;
    int matched=0;
    for(int i=0;i<count;i++){
     if(hits[i] is not BoxCollider box||!box.enabled||box.attachedRigidbody)continue;
     var point=room.InverseTransformPoint(box.transform.TransformPoint(box.center));
     if(Mathf.Abs(point.z+suite.depth)>.003f)continue;
     for(int j=0;j<plan.Length;j++){
      var spec=plan[j];
      if(Mathf.Abs(point.x-spec.x)>.003f||Mathf.Abs(point.y-spec.y)>.003f||
         (box.size-new Vector3(spec.w,spec.h,spec.z)).sqrMagnitude>.000004f)continue;
      if(boxes[j]){matched=-100;break;}
      if(spec.z<.02f){
       var pane=box.GetComponentInParent<ValleyFixture>();
       if(!pane||pane.kind!="glass"||pane.portable||pane.Broken)continue;
       var pivot=room.InverseTransformPoint(pane.transform.position);
       if(Mathf.Abs(pivot.z+suite.depth)>.003f||Mathf.Abs(pivot.y-spec.y)>.003f||
          Mathf.Min(Mathf.Abs(pivot.x-spec.centre),Mathf.Abs(pivot.x-spec.x))>.003f)continue;
       var glass=pane.GetComponentInChildren<MeshFilter>();
       if(!glass||!glass.sharedMesh||glass.transform==pane.transform||glass.transform==box.transform)continue;
       var size=glass.sharedMesh.bounds.size;
       if(Mathf.Abs(glass.transform.lossyScale.x)<.9f||Mathf.Abs(size.y-spec.h)>.003f||Mathf.Abs(size.z-spec.z)>.003f||
          Mathf.Min(Mathf.Abs(size.x-spec.width),Mathf.Abs(size.x-spec.w))>.003f)continue;
      }
      boxes[j]=box;matched++;break;
     }
    }
    if(matched!=plan.Length){
     if(BattleRules.Has("--spill-rim"))Debug.LogWarning($"DRAIN-BIND {suite.name} matched={matched}/{plan.Length} hits={count}");
     continue;
    }
    rooms++;
    for(int j=0;j<plan.Length;j++){
     var box=boxes[j];var spec=plan[j];
     var centre=room.TransformPoint(spec.centre,spec.y,-suite.depth);
     if(spec.z<.02f){
      var pane=box.GetComponentInParent<ValleyFixture>();
      if((pane.transform.position-centre).sqrMagnitude>.000009f){
       pane.transform.position=centre;
       pane.closedAt=pane.transform.localPosition;
       rebased++;
      }
      // Never modify a shared pane mesh or scale the physics parent.
      var glass=pane.GetComponentInChildren<MeshFilter>();
      float span=glass.sharedMesh.bounds.size.x*Mathf.Abs(glass.transform.lossyScale.x);
      if(Mathf.Abs(span-spec.width)>.001f){
       var scale=glass.transform.localScale;
       scale.x*=spec.width/span;
       glass.transform.localScale=scale;
       resized++;
      }
     }
     box.center=box.transform.InverseTransformPoint(centre);
     box.size=new Vector3(spec.width,spec.h,spec.z);
    }
   }
   if(rooms>0)Physics.SyncTransforms();
   if(BattleRules.Has("--spill-rim"))Debug.Log($"DRAIN-BIND groups={rooms}/{suites.Length} oldOwners={rebased} scaled={resized}");
  }

  // A non-load-bearing sash has a specific footprint and height. A post
  // somewhere else with a similar thickness is still a structural hit.
  bool SuiteWindowPost(BoxCollider box){
   var size=box.size;
   if((size-new Vector3(.062f,2.194f,.081f)).sqrMagnitude<.000004f){
    // Fixed veranda channel. The sliding leaf is recessed and owns its
    // own colliders. Retain the fluorescent fitting and both runners.
    if(!player.world.TryGetComponent<ValleyGuestFronts>(out var sites))return false;
    var origin=box.transform.TransformPoint(box.center);
    foreach(var site in sites.sites){
     var p=site.frame.InverseTransformPoint(origin);
     if(Mathf.Abs(p.y-1.147f)>.004f||Mathf.Abs(p.z+site.depth+1.985f)>.004f)continue;
     float extent=site.halfWidth+.07f-1.116f;
     int n=Mathf.CeilToInt(extent/1.52f);
     float entry=Mathf.Abs(p.x)-1.116f;
     int bay=Mathf.RoundToInt(entry*n/extent);
     if(bay>=0&&bay<=n&&Mathf.Abs(entry-extent*bay/n)<.004f)return true;
    }
    return false;
   }
   if(Mathf.Abs(size.x-.052f)>.002f||Mathf.Abs(size.z-.22f)>.002f)return false;
   bool bath=Mathf.Abs(size.y-.66f)<.002f;
   if(!bath&&Mathf.Abs(size.y-1.114f)>.002f)return false;
   var centre=box.transform.TransformPoint(box.center);
   foreach(var room in suites){
    if(!room)continue;
    var p=room.transform.InverseTransformPoint(centre);
    if(Mathf.Abs(p.z+room.depth)>.004f||Mathf.Abs(p.y-(bath?1.812f:1.503f))>.004f)continue;
    bool At(float x,float span){
     float d=Mathf.Abs(p.x-x);
     return d<.004f||Mathf.Abs(d-span)<.004f;
    }
    if(bath?At(.535f,.34f):At(room.width*.5f-.455f,.725f)||At(room.width-1.43f,.775f))return true;
   }
   return false;
  }

  // Project the cut into the suite's own horizontal axes. In particular,
  // a 52 mm mullion is deeper than it is wide, unlike a wall panel.
  static Vector3 RoomHalf(Quaternion basis,Vector3 half){
   var r=basis*Vector3.right*half.x;
   var u=basis*Vector3.up*half.y;
   var f=basis*Vector3.forward*half.z;
   return new Vector3(Mathf.Abs(r.x)+Mathf.Abs(u.x)+Mathf.Abs(f.x),
                      Mathf.Abs(r.y)+Mathf.Abs(u.y)+Mathf.Abs(f.y),
                      Mathf.Abs(r.z)+Mathf.Abs(u.z)+Mathf.Abs(f.z));
  }
  void OpenRoom(Collider source,MeshFilter direct,Bounds hole,Vector3 contact,Quaternion? turn,bool post){
   // Only a wall, not a nearby table or the back of a cupboard, can cut
   // a hydraulic link. Keep the sill of a high hit above the water line.
   bool panel=source is BoxCollider box&&Mathf.Min(box.size.x,box.size.z)<.26f||
              direct&&direct.TryGetComponent<ValleySuite>(out _);
   if(!panel)return;
   foreach(var a in suites){
    if(!a)continue;
    var room=a.transform;
    var q=room.InverseTransformPoint(contact);
    var h=hole.extents;
    if(q.y<-.02f||q.y>2.71f||q.z>-.94f||q.z< -a.depth-.36f||q.x<-.3f||q.x>a.width+.3f)continue;
    float sill=Mathf.Max(0,hole.min.y-room.position.y);
    bool front=Mathf.Abs(q.z+a.depth)<.21f;
    bool partition=!front&&((Mathf.Abs(q.x-1.95f)<.15f&&q.z< -a.depth+2.36f)||
                           (Mathf.Abs(q.z+a.depth-2.33f)<.15f&&q.x<1.99f));
    bool side=partition&&Mathf.Abs(q.x-1.95f)<.15f;
    var region=hole;
    var orientation=turn;
    if(turn.HasValue&&(front||partition)&&source is BoxCollider face){
     var relative=Quaternion.Inverse(room.rotation)*turn.Value;
     h=RoomHalf(relative,h);
     var scale=face.transform.lossyScale;
     var physical=RoomHalf(relative,Vector3.Scale(face.size*.5f,scale));
     int axis=side?2:0;
     // OpenScenery pads behind a cladding panel. Do not extend this
     // extra depth along the window when the panel is a narrow jamb.
     h[axis]=Mathf.Min(h[axis],physical[axis]+.027f);
     // The inner latch projects 213 mm from the reference facade.
     // Clear that return, but never the curtains in the next bay.
     h[2-axis]=Mathf.Max(h[2-axis],front?.238f:.178f);
     orientation=room.rotation;
     region=new Bounds(hole.center,h*2);
    }
    var broad=orientation.HasValue?new Bounds(region.center,RoomHalf(orientation.Value,region.extents)*2):region;
    void Cut(MeshFilter filter){
     if(filter&&filter!=direct&&filter.TryGetComponent<Renderer>(out var r)&&r.bounds.Intersects(broad))
      pendingFinishes.Enqueue(new FinishCut(filter,region,orientation,post));
    }
    Cut(a.shell);Cut(a.sashes);Cut(a.linen);
    if(!front&&!partition||sill>.7f)continue;
    bool bath=front&&q.x<1.95f;
    float span=side?Mathf.Min(.87f,h.z*1.75f):Mathf.Min(1.26f,h.x*1.61f);
    float x=side?1.95f:Mathf.Clamp(q.x,span*.5f+.04f,a.width-.08f-span*.5f);
    if(!partition&&!bath)x=Mathf.Clamp(x,1.98f+span*.5f,a.width-2.89f-span*.5f);
    if(!partition&&q.x>a.width-2.86f)continue;
    float z=front?-a.depth:side?Mathf.Clamp(q.z,-a.depth+.48f,-a.depth+1.88f):2.33f-a.depth;
    var old=a.breaches.Find(b=>b.partition==partition&&b.bathroom==bath&&Mathf.Abs(b.x-x)<.7f&&Mathf.Abs(b.z-z)<.6f);
    if(old!=null){old.sill=Mathf.Min(old.sill,sill);continue;}
    a.breaches.Add(new ValleySuite.Outlet{x=x,z=z,sill=sill,bathroom=bath,partition=partition,span=span});
    if(FieldTrace.Timing)FieldTrace.Record($"DRAIN {a.name} front={front} bath={bath} inner={partition} sill={sill:F2}");
   }
  }

  Transform AddWaterBody(string title,Transform root,Mesh mesh,Material mat){
   var node=new GameObject(title);
   node.transform.SetParent(root,false);
   node.AddComponent<MeshFilter>().sharedMesh=mesh;
   var render=node.AddComponent<MeshRenderer>();
   render.sharedMaterial=mat;
   render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   render.receiveShadows=false;
   return node.transform;
  }
  readonly MaterialPropertyBlock outletData=new();
  // A lower sill or an awning can catch the fall. Probe again when
  // destruction might have removed that support. Don't test every frame.
  void DropHeight(Spill p,ValleySuite.Outlet b,Vector3 at){
   if(b.drop>0&&Time.time<b.nextSupport)return;
   b.nextSupport=Time.time+.69f;
   var top=at-p.room.forward*.55f;
   var foot=Physics.Raycast(top,Vector3.down,out var hit,12,player.interactionMask,QueryTriggerInteraction.Ignore)
     ?hit.point:top-Vector3.up*6.15f;
   b.drop=Mathf.Max(.06f,top.y-foot.y);
   b.land=foot+Vector3.up*.03f;
   b.band=-1;
   if(b.spray)b.spray.transform.position=b.land;
   if(b.mist)b.mist.transform.position=b.land;
   if(b.sound)b.sound.transform.position=b.land;
  }
  void Spillway(Spill p,ValleySuite.Outlet b,float start,float rate,float dt){
   b.rate=Mathf.MoveTowards(b.rate,rate,dt*(rate>b.rate?1.4f:.87f));
   if(b.rate<.0008f&&b.active){
    b.active=false;
    if(b.stream)b.stream.gameObject.SetActive(false);
    if(b.mist)b.mist.Stop();
    if(b.spray)b.spray.Stop();
    if(b.sound)b.sound.Stop();
   }
   if(b.rate<.0008f||!flowMaterial)return;
   var room=p.room;
   var at=room.TransformPoint(b.x,Mathf.Max(b.sill+.002f,start+.012f),b.z);
   DropHeight(p,b,at);
   if(!b.stream){
    b.stream=AddWaterBody("Water over a broken sill",room,streamCurtain,flowMaterial);
    b.surface=b.stream.GetComponent<MeshRenderer>();
    b.mist=AtmosphereParticles(b.land,"Spindrift",ParticleLook.Mist,true,.15f,.63f,
      .07f,.29f,.15f,.57f,-.04f,new Color(.75f,.9f,.97f,.34f),24);
    b.spray=AtmosphereParticles(b.land,"Rebound",ParticleLook.Drop,true,.1f,.5f,
      .008f,.048f,.58f,2.26f,.98f,new Color(.83f,.94f,.96f,.8f),142);
    foreach(var ps in new[]{b.mist,b.spray}){
     var shape=ps.shape;shape.radius=.26f;shape.angle=64;
     ps.transform.rotation=Quaternion.LookRotation(Vector3.up);
    }
    b.sound=Pipe("pipe-water",b.land,b.spray.transform,.32f);
    if(b.sound){b.sound.pitch=.81f;ValleyAudio.Space(b.sound,26);}
   }
   if(!b.active){
    b.stream.gameObject.SetActive(true);b.mist.Play();b.spray.Play();
    if(b.sound&&!b.sound.isPlaying)b.sound.Play();
    b.active=true;
   }
   float swell=Mathf.Sqrt(Mathf.Clamp01(b.rate/.31f));
   int band=Mathf.RoundToInt(swell*64);
   b.stream.position=at;
   if(b.band==band)return;
   b.band=band;
   float flight=Mathf.Sqrt(.2039f*b.drop);
   b.stream.localScale=new Vector3(b.span*(.26f+.75f*swell),b.drop,.64f+.39f*flight);
   outletData.SetVector("_Surge",new Vector4(Mathf.Min(.96f,swell*1.27f),flight,b.x*17+b.z,0));
   b.surface.SetPropertyBlock(outletData);
   var spray=b.spray.emission;spray.rateOverTime=155*swell;
   var mist=b.mist.emission;mist.rateOverTime=29*swell;
   if(b.sound)b.sound.volume=.59f*swell;
  }
  float PartitionFlow(Spill p,float dt){
   if(!p.layout||p.wet<.0001f)return 0;
   float total=0;
   foreach(var b in p.layout.breaches){
    if(!b.partition)continue;
    float rise=p.Head-Mathf.Max(p.Hall,b.sill);
    if(rise<.0007f)continue;
    float equilibrium=rise/(1/p.PoolArea+1/p.DryArea);
    float amount=Mathf.Min(p.wet,Mathf.Min(equilibrium,dt*1.75f*b.span*Mathf.Sqrt(rise)));
    p.wet-=amount;p.spread+=amount;total+=amount;
    if(!b.bridge){
     b.bridge=AddWaterBody("Partition surge",p.room,sheet,waterSheet);
     bool side=Mathf.Abs(b.x-1.95f)<.045f;
     b.bridge.localScale=side?new Vector3(.135f,1,b.span):new Vector3(b.span,1,.188f);
     b.surface=b.bridge.GetComponent<MeshRenderer>();
     Vector3 pos=p.room.TransformPoint(b.x,0,b.z);
     Vector3 along=side?p.room.right:p.room.forward;
     outletData.Clear();
     outletData.SetVector("_LeakPoint",new Vector4(pos.x,pos.y,pos.z,pos.y));
     outletData.SetVector("_DoorPlane",new Vector4(pos.x,pos.z,along.x,along.z));
     b.surface.SetPropertyBlock(outletData);
    }
    b.bridge.localPosition=new Vector3(b.x,(p.Head+p.Hall)*.5f+.009f,b.z);
    b.surface.GetPropertyBlock(outletData);
    outletData.SetVector("_DoorCurrent",new Vector4(Mathf.Clamp01(amount/dt),rise,0,0));
    b.surface.SetPropertyBlock(outletData);
   }
   return total;
  }

  void DrainHoles(Spill p,float dt){
   if(!p.layout)return;
   foreach(var b in p.layout.breaches){
    if(b.partition){
     if(b.bridge){
      bool exposed=Mathf.Max(p.Head,p.Hall)>=b.sill&&p.Hall>.0008f;
      if(exposed!=b.bridge.gameObject.activeSelf)b.bridge.gameObject.SetActive(exposed);
      b.bridge.localPosition=new Vector3(b.x,(p.Head+p.Hall)*.5f+.009f,b.z);
     }
     continue;
    }
    float start=b.bathroom?p.Head:p.Hall;
    float difference=Mathf.Max(0,start-b.sill);
    float rate=1.74f*b.span*difference*Mathf.Sqrt(difference);
    float amount=Mathf.Min(rate*dt,b.bathroom?p.wet:p.spread);
    if(b.bathroom)p.wet-=amount;else p.spread-=amount;
    p.escaped+=amount;
    Spillway(p,b,start,amount/dt,dt);
   }
  }

  // The old meter and run are on the falling piece. Keep the torn
  // ferrule attached to the tank, never to the vanishing wall.
  sealed class Vent {
   public ValleyFixture tank;
   public Transform joint;
   public float start;
   public Quaternion baseTurn;
   public ParticleSystem vapour;
   public AudioSource voice;
  }
  readonly List<Vent> vents=new();
  // Last two bends and the 56 mm serrated lip of FieldCourse/Flow.
  // Start the mist 3 mm past the torn edge, along the open bore.
  static readonly Vector3 VentAxis=new Vector3(.016f,-.021f,-.030f).normalized;
  static readonly Vector3 VentMouth=new Vector3(.355f,-.038f,-.175f)+VentAxis*.059f;
  static Quaternion VentTurn(Vent vent,float age){
   // The short rigid end pivots over the shoulder. A large downward roll
   // would put both the bend and the gas outlet inside the tank.
   float settle=1-Mathf.Exp(-age*4.6f)*Mathf.Cos(10*age);
   return vent.baseTurn*Quaternion.Euler(1.5f*settle,-20*settle,-3*settle);
  }
  void StartVent(WallService link){
   if(!pipeMaterial||!tornPipe)return;
   foreach(var pair in tanks){
    var tank=pair.Key;
    var site=pair.Value;
    if(!tank||tank.Broken||!tank.gameObject.activeInHierarchy||
       !Array.Exists(site.collapse,id=>id>=0&&id<indexed.Length&&indexed[id]==link.unit))continue;
    var unit=link.unit.transform;
    var joint=AddWaterBody("Sheared supply",tank.transform,tornPipe,pipeMaterial);
    var at=unit.TransformPoint(-.752f,0,0);
    at.y=tank.transform.position.y+1.239f;
    joint.SetPositionAndRotation(at,unit.rotation);
    var vent=new Vent{joint=joint,tank=tank,start=Time.time,baseTurn=joint.localRotation};
    var nozzle=joint.TransformPoint(VentMouth);
    vent.vapour=AtmosphereParticles(nozzle,"Vapour at coupling",ParticleLook.Mist,true,
     .12f,.59f,.023f,.15f,.83f,2.62f,.041f,new Color(.77f,.82f,.83f,.25f),47);
    vent.vapour.transform.SetParent(joint,true);
    vent.vapour.transform.localPosition=VentMouth;
    vent.vapour.transform.localRotation=Quaternion.LookRotation(VentAxis);
    var nozzleShape=vent.vapour.shape;nozzleShape.angle=11;nozzleShape.radius=.008f;
    vent.voice=Pipe("coupling",nozzle,vent.vapour.transform,.25f);
    if(vent.voice){vent.voice.pitch=UnityEngine.Random.Range(.96f,1.078f);ValleyAudio.Space(vent.voice,13);}
    vents.Add(vent);
    return;
   }
  }

  void StopVent(ValleyFixture tank){
   for(int i=vents.Count-1;i>=0;i--)if(vents[i].tank==tank)EndVent(i);
  }
  void EndVent(int i){
   var v=vents[i];
   if(v.voice)v.voice.Stop();
   if(v.joint){v.joint.gameObject.SetActive(false);Destroy(v.joint.gameObject);}
   vents.RemoveAt(i);
  }
  void VentTick(){
   for(int i=vents.Count-1;i>=0;i--){
    var v=vents[i];
    if(!v.joint||!v.tank||v.tank.Broken||!v.tank.gameObject.activeInHierarchy||!tanks.ContainsKey(v.tank)){
     EndVent(i);continue;
    }
    float age=Time.time-v.start;
    if(age<1.65f)v.joint.localRotation=VentTurn(v,age);
    if(v.voice)v.voice.volume=.24f+.027f*Mathf.Sin(9*age)+.13f*Mathf.Exp(-age*.69f);
   }
  }
 }
}
