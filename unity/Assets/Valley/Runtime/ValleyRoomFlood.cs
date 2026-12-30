using UnityEngine;
using System.Collections.Generic;
namespace ValleyCamcorder {
 internal sealed partial class ValleyMapInteractions {
  // Each suite is a separate volume, even when the next floor has the same plan.
  sealed class Spill {
   public Transform room,bath,lounge,entry,threshold;
   public ValleySuite layout;
   public float escaped;
   public ValleyFixture door;
   public int feeds;
   public float width,depth,wet,spread;
   public float surge;
   public int headBand=-1,flowBand=-1;
   public MeshRenderer thresholdSurface,roomSurface;
   public readonly MaterialPropertyBlock waterData=new();
   public float PoolArea=>1.95f*2.33f;
   public float DryArea=>(width-2.86f)*(depth-1.41f)-PoolArea;
   public float Head=>wet/PoolArea+.026f;
   public float Hall=>spread/DryArea;
   public float Gap=>!door||door.Broken||!door.gameObject.activeInHierarchy?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.56f,door.GapFraction));
   public bool Open=>Gap>0;
  }
  readonly List<Spill> pools=new();
  bool manualFloodClock;
  Material waterSheet;
  Mesh[] rubble,glaze;
  Mesh sheet;
  void DetailAssets(){
   if(sheet)return;
   if(!waterSheet)waterSheet=new Material(Resources.Load<Shader>("RoomWater"));
   var model=Resources.Load<GameObject>("FloodDetail");
   if(!model)return;
   var fragments=new List<Mesh>();
   var flakes=new List<Mesh>();
   foreach(var part in model.GetComponentsInChildren<MeshFilter>()){
    if(part.name=="Ripples")sheet=part.sharedMesh;
    else if(part.name.StartsWith("Glaze",System.StringComparison.Ordinal))flakes.Add(part.sharedMesh);
    else fragments.Add(part.sharedMesh);
   }
   rubble=fragments.ToArray();
   glaze=flakes.Count>0?flakes.ToArray():rubble;
  }
  sealed class PipeJet {
   internal Vector3 outlet,flow;
   internal ParticleSystem mist;
   internal AudioSource sound;
  }
  readonly List<PipeJet> pipeJets=new();
  void AddJet(Vector3 outlet,Vector3 direction){
   var jet=new PipeJet{outlet=outlet,flow=direction};
   pipeJets.Add(jet);
   UpdateJet(jet);
  }
  // Damage and water volume progress everywhere. Emit particles and mix the
  // loop only where a camera can see the jet or a listener can hear the leak.
  void UpdateJet(PipeJet jet){
   var cam=player.view;
   if(!cam)return;
   float distance=(audio.Ear-jet.outlet).sqrMagnitude;
   float range=cam.fieldOfView<32?155:82;
   if(jet.mist&&jet.mist.gameObject.activeSelf)range+=10;
   bool active=distance<range*range;
   if(active&&!jet.mist){
    jet.mist=AtmosphereParticles(jet.outlet,"Damaged pipe spray",ParticleLook.Drop,true,.36f,.94f,.004f,.023f,
     jet.flow.magnitude*.88f,jet.flow.magnitude*1.15f,1.1f,new Color(.71f,.87f,.94f,.76f),184);
    var source=jet.mist.shape;source.radius=.009f;source.angle=7;
    var jetRender=jet.mist.GetComponent<ParticleSystemRenderer>();
    jetRender.velocityScale=.0165f;
    jetRender.lengthScale=1.02f;
    jet.mist.transform.rotation=Quaternion.LookRotation(jet.flow);
   }
   if(!jet.mist)return;
   if(active!=jet.mist.gameObject.activeSelf){
    jet.mist.gameObject.SetActive(active);
    if(active)jet.mist.Play();
   }
   if(active&&distance<18*18){
    if(!jet.sound)jet.sound=Pipe("pipe-water",jet.outlet,jet.mist.transform,.71f);
    else if(!jet.sound.isPlaying)jet.sound.Play();
   }
   else if(jet.sound&&jet.sound.isPlaying&&distance>22*22)jet.sound.Stop();
  }
  void BrokenPipe(Vector3 at,Vector3 direction){
   var mirrors=player.world.GetComponent<ValleyGuestMirror>();
   if(!mirrors||!mirrors.Locate(at,out var room,out var width,out var depth))return;
   foreach(var pool in pools)if(pool.room==room){
    // A second supply line has its own trajectory. Keep both impacts on
    // the bathroom surface without re-binding or duplicating the hall.
    if(++pool.feeds==2){
     var bath=pool.bath.GetComponent<MeshRenderer>();
     var extra=new MaterialPropertyBlock();
     bath.GetPropertyBlock(extra);
     extra.SetVector("_SecondLeak",new Vector4(at.x,at.y,at.z,1));
     extra.SetVector("_SecondFlow",direction);
     bath.SetPropertyBlock(extra);
    }
    return;
   }
   DetailAssets();
   if(!sheet||!waterSheet)return;
   var spill=new Spill{width=width,depth=depth,room=room,layout=room.GetComponent<ValleySuite>(),feeds=1};
   foreach(var door in floodDoors){
    if(!door||door.kind!="door")continue;
    var hinge=room.InverseTransformPoint(door.transform.position);
    if(Mathf.Abs(hinge.y)<.17f&&Mathf.Abs(hinge.x-1.95f)<.12f&&Mathf.Abs(hinge.z+6.5f)<.35f){
     spill.door=door;break;
    }
   }
   Transform Patch(string label,float x,float z,float w,float d){
    var go=new GameObject(label);
    go.transform.SetParent(room,false);
    go.transform.localPosition=new Vector3(x,0,z);
    go.transform.localScale=new Vector3(w,1,d);
    go.AddComponent<MeshFilter>().sharedMesh=sheet;
    var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=waterSheet;
    var jetData=spill.waterData;
    jetData.SetVector("_LeakPoint",new Vector4(at.x,at.y,at.z,room.position.y));
    jetData.SetVector("_LeakFlow",direction);
    r.SetPropertyBlock(jetData);
    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    go.SetActive(false);return go.transform;
   }
   float inner=width-2.86f;
   spill.bath=Patch("Bathroom water",.975f,-depth+1.165f,1.82f,2.21f);
   // Bathroom ends at x=1.885, hall begins at 2.01. Only overlap
   // each edge by 2 mm to avoid a dark band from alpha blending twice.
   spill.threshold=Patch("Door surge",1.9475f,-depth+1.24f,.129f,.94f);
   spill.lounge=Patch("Lounge water",(inner+1.95f)/2,-(depth+1.41f)/2,inner-2.07f,depth-1.56f);
   spill.entry=Patch("Entry water",.975f,-(depth-.92f)/2,1.95f,depth-3.9f);
   spill.thresholdSurface=spill.threshold.GetComponent<MeshRenderer>();
   spill.roomSurface=spill.lounge.GetComponent<MeshRenderer>();
   var origin=spill.threshold.position;
   var along=room.right;
   spill.waterData.SetVector("_DoorPlane",new Vector4(origin.x,origin.z,along.x,along.z));
   pools.Add(spill);
   FieldTrace.Record($"PIPE {room.name} door={spill.door!=null}");
  }
  void WaterTick(float dt){
   if(dt<=0)return;
   foreach(var p in pools){
    if(!p.room)continue;
    p.wet=Mathf.Min(.66f*p.PoolArea,p.wet+dt*.105f*p.feeds);
    float discharge=0;
    if(p.Open&&p.Head>p.Hall){
     float gap=p.Head-p.Hall;
     float equal=gap/(1/p.PoolArea+1/p.DryArea);
     float amount=Mathf.Min(p.wet*.84f,Mathf.Min(equal,dt*1.45f*p.Gap*Mathf.Sqrt(gap)));
     p.wet-=amount;p.spread+=amount;
     discharge=Mathf.Clamp01(amount/dt);
    }
    PartitionFlow(p,dt);
    DrainHoles(p,dt);
    p.spread=Mathf.Min(p.DryArea*.63f,p.spread);
    void Set(Transform patch,float height,bool visible){
     if(patch.gameObject.activeSelf!=visible)patch.gameObject.SetActive(visible);
     if(visible){
      var pos=patch.localPosition;
      if(Mathf.Abs(pos.y-height)>.0001f){pos.y=height;patch.localPosition=pos;}
     }
    }
    Set(p.bath,p.Head+.006f,p.wet>.0001f);
    Set(p.threshold,(p.Head+p.Hall)*.5f+.009f,p.Open&&p.Hall>.001f);
    // Only update the two connected sheets when visible flow or head changes.
    // Their shared material stays instanced once for the whole building.
    p.surge=p.Open?Mathf.MoveTowards(p.surge,discharge,dt*(p.surge<discharge?6:.45f)):0;
    if(p.threshold.gameObject.activeSelf||p.spread>.004f){
     int pressure=Mathf.RoundToInt(p.surge*32);
     int difference=Mathf.RoundToInt((p.Head-p.Hall-.006f)*500);
     if(p.flowBand!=pressure||p.headBand!=difference){
      p.flowBand=pressure;p.headBand=difference;
      p.waterData.SetVector("_DoorCurrent",new Vector4(pressure/32f,0,0,0));
      p.roomSurface.SetPropertyBlock(p.waterData);
      p.waterData.SetVector("_DoorCurrent",new Vector4(pressure/32f,difference*.002f,0,0));
      p.thresholdSurface.SetPropertyBlock(p.waterData);
     }
    }
    Set(p.lounge,p.Hall+.012f,p.spread>.004f);
    Set(p.entry,p.Hall+.012f,p.spread>.12f);
   }
  }
  internal bool ReviewRoomWater(){
   foreach(var item in all){
    if(!item||item.Broken||item.kind!="ceramic"||item.Recipe==null||!HasPoint(item.Recipe.leakAt))continue;
    var outlet=ValleyManifest.Point(item.Recipe.leakAt);
    var mirrors=player.world.GetComponent<ValleyGuestMirror>();
    if(!mirrors||!mirrors.Locate(outlet,out _,out _,out _))continue;
    item.Break(outlet);
    if(pools.Count==0||!pools[0].door)return false;
    var p=pools[0];bool old=p.door.opened;
    try{
     p.door.opened=false;p.door.AnimateFixture(1);
     for(int i=0;i<320;i++)WaterTick(.05f);
     float closed=p.Head,initial=p.wet;
     if(closed<.25f||p.spread!=0)return false;
     p.door.opened=true;
     for(int i=0;i<80;i++){p.door.AnimateFixture(.05f);WaterTick(.05f);}
     float error=Mathf.Abs(initial+.42f-p.wet-p.spread);
     Debug.Log($"FLOOD closed={closed:F3} open={p.Head:F3} lounge={p.Hall:F3} massError={error:F6}");
     return p.Head<closed&&p.Hall>.02f&&error<.001f&&p.lounge.gameObject.activeSelf;
    }finally{p.door.opened=old;p.door.AnimateFixture(1);}
   }
   Debug.LogError("FLOOD missing test suite");
   return false;
  }
  // Flat wall fragments use the existing Blender pieces with swept floor
  // contact. Keep the broad rock emitter for actual rock and deep supports.
  bool FacingStock(BoxCollider box,out bool wood,out float thin,out Vector3 axis,out float span){
   wood=false;thin=span=0;axis=default;
   if(!box||shards==null||!box.TryGetComponent<ValleySurface>(out var surface))return false;
   var size=Vector3.Scale(box.size,box.transform.lossyScale);
   float x=Mathf.Abs(size.x),z=Mathf.Abs(size.z);
   thin=Mathf.Min(x,z);
   if(thin>.249f||!rubbleParts.ContainsKey("plaster"))return false;
   wood=surface.bank is "indoorWood" or "outdoorWood";
   axis=x>z?box.transform.right:box.transform.forward;
   span=Mathf.Min(Mathf.Max(x,z)*.35f,.365f);
   return true;
  }
  bool FacadeChips(BoxCollider box,Vector3 at,Vector3 push){
   if(!FacingStock(box,out var wood,out var thin,out var axis,out var span))return false;
   float distance=player&&player.view?(player.view.transform.position-at).sqrMagnitude:0;
   if(distance>45*45)return true;
   float scale=Mathf.Clamp(thin/.16f,.35f,1.15f);
   // Wood splinters and plaster flakes follow the actual tangent of the
   // damaged strip. The largest brick core stays below the wall thickness.
   if(wood){
    Eject("splinter",at,push,.55f*scale,span,7,axis,thin*1.12f);
    Eject("bolt",at,push,.23f*scale,span*.64f,2,axis,thin);
   }else{
    Eject("plaster",at,push,.81f*scale,span,8,axis,thin);
    if(thin>.085f)Eject("brick",at,push,.45f*scale,span*.75f,3,axis,thin*.9f);
   }
   return true;
  }
  float lastCrack;
  void ScatterChips(ParticleSystem spray,bool ceramic){
   var render=spray.GetComponent<ParticleSystemRenderer>();
   render.renderMode=ParticleSystemRenderMode.Mesh;
   render.SetMeshes(ceramic?glaze:rubble);
   if(plasterFinish)render.sharedMaterial=plasterFinish;
   var main=spray.main;
   main.startRotation3D=true;
   main.startRotationX=main.startRotationY=main.startRotationZ=new ParticleSystem.MinMaxCurve(-Mathf.PI,Mathf.PI);
   var spin=spray.rotationOverLifetime;
   spin.enabled=true;spin.separateAxes=true;
   spin.x=new ParticleSystem.MinMaxCurve(-8,8);
   spin.y=new ParticleSystem.MinMaxCurve(-6,6);
   spin.z=new ParticleSystem.MinMaxCurve(-11,13);
  }
  internal void Chips(Vector3 at,Vector3 direction,bool ceramic,float damage=0,Transform span=null,bool flake=false){
   if(!player||(player.transform.position-at).sqrMagnitude>45*45)return;
   DetailAssets();
   if(rubble==null||rubble.Length==0)return;
   // Mesh particles use a multiplier, not a diameter. Measure the
   // current bank too, since legacy imports have a different unit scale.
   float grit=1;
   if(!ceramic)foreach(var m in rubble)if(m)grit=Mathf.Max(grit,m.bounds.size.magnitude);
   float limit=(flake?.047f:.154f)/grit;
   var spray=Particles(at,"Fracture chips",painted,false,.22f,ceramic?.84f:1.37f,
      ceramic?.014f:Mathf.Min(limit*.24f,flake?.006f:.024f),ceramic?.046f+.048f*damage:limit,1.2f,flake?2.6f:5.8f,1.3f,ceramic?new Color(.89f,.91f,.86f):
      rubbleParts.ContainsKey("grit")?new Color(.91f,.89f,.85f):new Color(.56f,.49f,.42f));
   ScatterChips(spray,ceramic);
   if(direction.sqrMagnitude>.001f){
    spray.transform.rotation=Quaternion.LookRotation(direction);
    var shape=spray.shape;shape.shapeType=ParticleSystemShapeType.Cone;
    shape.angle=ceramic?61:78;shape.radius=ceramic||flake?.022f:.13f;
   }
   if(span)EjectMasonry(spray,span,direction,at,limit);
   else spray.Emit(ceramic?5+Mathf.RoundToInt(damage*7):flake?9:24);
   if(!flake&&!ceramic&&Time.time>lastCrack){Cue("structure-collapse",at,.83f);lastCrack=Time.time+.23f;}
  }
 }
}