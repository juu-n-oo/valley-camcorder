using UnityEngine;
using System.Collections;
using System.Collections.Generic;
namespace ValleyCamcorder
{
 public sealed partial class ValleyPlayer
 {
  internal void FatalWreck(){if(Health>0)Damage(Health);}
 }

 internal sealed partial class ValleyHouseArmor
 {
  internal float yaw,pitch;
  internal int slot;
  internal readonly int[] used=new int[3];
  internal readonly float[] reload=new float[3],next=new float[3];
  static readonly List<(Vector3 at,float until)> clouds=new();
  internal static bool Obscured(Vector3 eye,Vector3 target){
   var d=target-eye;
   for(int i=clouds.Count-1;i>=0;i--){
    var c=clouds[i];if(c.until<Time.time){clouds.RemoveAt(i);continue;}
    var point=eye+d*Mathf.Clamp01(Vector3.Dot(c.at-eye,d)/Mathf.Max(.01f,d.sqrMagnitude));
    if((point-c.at).sqrMagnitude<27)return true;
   }
   return false;
  }
  internal const float PiercingDamage=60,SalvoDamage=12,HeatDamage=.18f;
  float kickTime;
  readonly System.Collections.Generic.HashSet<Transform> heated=new();
  ParticleSystem coreFire,outerFire,soot;
  Light fireGlow;
  Transform streamBody;float jetStart,jetLength;
  AudioSource roar;
  float lastSpray;
  void Spray(Vector3 origin,Vector3 dir){
   if(!coreFire){
    var fx=owner.Facilities;
    streamBody=fx.StreamBody(false);
    coreFire=fx.JetLayer(origin,ValleyMapInteractions.ParticleLook.Fireball,155,.23f,.32f,4,1.38f);
    outerFire=fx.JetLayer(origin,ValleyMapInteractions.ParticleLook.Flame,195,.32f,.4f,7,2.24f);
    soot=fx.JetLayer(origin,ValleyMapInteractions.ParticleLook.Smoke,43,.52f,.86f,8,1.8f);
    fireGlow=coreFire.gameObject.AddComponent<Light>();fireGlow.color=new(1,.36f,.08f);fireGlow.range=5;
   }
   if(!streamBody.gameObject.activeSelf||Time.time-lastSpray>.19f)jetStart=Time.time;
   lastSpray=Time.time;
   if(!roar){
    roar=Node(transform,"Flame jet roar",Vector3.zero).gameObject.AddComponent<AudioSource>();
    roar.clip=Resources.Load<AudioClip>("ValleyEffects/JetRoar");roar.loop=true;
    roar.spatialBlend=.92f;roar.minDistance=4;roar.maxDistance=55;roar.dopplerLevel=.28f;
    roar.volume=0;
   }
   roar.transform.position=origin;
   if(!roar.isPlaying)roar.Play();
   float reach=18;
   if(Physics.Raycast(origin,dir,out var hit,18,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!Self(hit.collider))
    reach=hit.distance;
   jetLength=reach;streamBody.gameObject.SetActive(true);
   streamBody.SetPositionAndRotation(origin,Quaternion.LookRotation(dir));
   void Stream(ParticleSystem ps,float speed){
    ps.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(dir));
    var main=ps.main;main.startSpeed=new ParticleSystem.MinMaxCurve(speed*.82f,speed);
    var emission=ps.emission;emission.enabled=true;
   }
   Stream(coreFire,reach*2.96f);Stream(outerFire,reach*2.37f);Stream(soot,reach*1.03f);
  }
  void CoolJet(){
   if(!coreFire)return;
   float age=Time.time-lastSpray;
   if(roar&&roar.isPlaying){
    roar.volume=Mathf.MoveTowards(roar.volume,age<.14f?.81f:0,Time.deltaTime*(age<.14f?14:4));
    if(roar.volume==0&&age>=.14f)roar.Stop();
   }
   if(age>.19f){streamBody.gameObject.SetActive(false);}
   else if(slot==0){
    float len=Mathf.Min(jetLength,.31f+58*(Time.time-jetStart))*(1-Mathf.SmoothStep(0,.99f,Mathf.InverseLerp(.09f,.19f,age)));
    float radius=.024f+len*.097f;
    streamBody.localScale=new(radius,radius,len);
    streamBody.SetPositionAndRotation(Muzzle,Active.rotation);
   }else streamBody.gameObject.SetActive(false);
   fireGlow.intensity=(1-Mathf.InverseLerp(.1f,.23f,age))*(3.7f+Mathf.Sin(Time.time*54)*1.4f);
   if(age<.115f)return;
   void Quiet(ParticleSystem ps){var e=ps.emission;e.enabled=false;}
   Quiet(coreFire);Quiet(outerFire);Quiet(soot);
  }
  void SweepFlame(Vector3 origin,Vector3 dir){
   // One heat tick per target even if several rays hit its colliders.
   heated.Clear();
   for(int i=-6;i<=6;i++){
    var ray=Quaternion.AngleAxis(i*1.35f,Active.up)*dir;
    if(!Physics.SphereCast(origin,.22f,ray,out var hit,18,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||Self(hit.collider))continue;
    var actor=hit.collider.GetComponentInParent<ValleyCharacterDemo>();
    var car=hit.collider.GetComponentInParent<ValleyHouseArmor>();
    bool playerHit=hit.collider.GetComponentInParent<ValleyPlayer>()==owner;
    if(!car)car=actor?actor.armor:playerHit?owner.Car:null;
    if(car){
     if(car!=this&&heated.Add(car.transform))car.HullHit(HeatDamage,!npc,npc);
    }else if(actor&&heated.Add(actor.transform)||playerHit&&heated.Add(owner.transform)){
     Strike(hit,ray,7);
     if(actor&&owner.CanHit(npc,actor)&&actor.exposure)actor.exposure.Ignite();
     if(playerHit&&npc&&!owner.Allied(npc)&&owner.exposure)owner.exposure.Ignite();
    }
   }
  }
  void CannonFlash(Vector3 at,Vector3 dir){
   // Keep the expanding core at the bore while the faster flame jet travels out.
   var core=owner.Facilities.AtmosphereParticles(at+dir*.24f,"Billiard muzzle burst",
    ValleyMapInteractions.ParticleLook.Fireball,false,.23f,.32f,.88f,1.36f,0,0,0,Color.white);
   var shape=core.shape;shape.enabled=false;
   var emission=core.emission;emission.enabled=false;
   core.Play();core.Emit(5);
   Puff(at,dir,new Color(1,.32f,.04f),58,.94f,10,.22f);
   Puff(at,dir,new Color(1,.68f,.18f),32,.62f,21,.105f);
   Puff(at,dir,new Color(.81f,.79f,.72f),30,.8f,4,.52f);
   var light=new GameObject("Muzzle flash").AddComponent<Light>();
   light.transform.position=at+dir*.25f;light.color=new Color(1,.54f,.15f);
   light.range=5;light.intensity=8;Destroy(light.gameObject,.085f);
   Speed=Mathf.Max(-6,Speed-2.6f);
   kickTime=.32f;
  }
  internal Transform Active=>slot==0?mount:slot==1?gun:foam;
  internal int Capacity=>slot==2?1:slot==1?108:primary==0?1:primary==1?rounds.Count:60;
  internal Vector3 Muzzle=>Active.position+Active.forward*SizeFactor*(assault?.45f:slot==1?.247f:slot==2?.162f:primary==1?.243f:primary==2?.347f:.368f);
  void Puff(Vector3 at,Vector3 forward,Color tint,int count,float width,float velocity,float seconds){
   var look=seconds>2?ValleyMapInteractions.ParticleLook.Mist:tint.g<.7f?ValleyMapInteractions.ParticleLook.Flame:ValleyMapInteractions.ParticleLook.Smoke;
   var ps=owner.Facilities.AtmosphereParticles(at,"Discharge",look,false,seconds*.75f,seconds,width*.55f,width,.42f*velocity,velocity,0,tint);
   var t=ps.transform;t.rotation=Quaternion.LookRotation(forward);ps.Stop();
   var m=ps.main;m.maxParticles=Mathf.Max(125,count);m.loop=false;m.startLifetime=new ParticleSystem.MinMaxCurve(seconds*.75f,seconds);m.startSpeed=new ParticleSystem.MinMaxCurve(.42f*velocity,velocity);
   m.startSize=new ParticleSystem.MinMaxCurve(width*.55f,width);m.startColor=tint;m.simulationSpace=ParticleSystemSimulationSpace.World;
   var e=ps.emission;e.enabled=false;
   var sh=ps.shape;sh.shapeType=seconds>2?ParticleSystemShapeType.Sphere:ParticleSystemShapeType.Cone;sh.radius=seconds>2?1.75f:.08f;sh.angle=7;
   var fade=ps.colorOverLifetime;fade.enabled=true;var g=new Gradient();
   g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(tint.g<.7f?new Color(1,.15f,.01f):Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.77f,.64f),new GradientAlphaKey(0,1)});
   fade.color=g;
   ps.Play();ps.Emit(count);
  }
  internal void Weapons(bool click,bool held){
   var aim=Quaternion.Euler(pitch,yaw,0);
   if(assault)mount.localRotation=aim;
   else{
   mount.localRotation=slot==0?aim:Quaternion.identity;gun.localRotation=slot==1?aim:Quaternion.identity;foam.localRotation=slot==2?aim:Quaternion.identity;
   }
   for(int i=0;i<3;i++)if(reload[i]>0&&Time.time>=reload[i]){
    used[i]=0;reload[i]=0;if(i==0)foreach(var r in rounds)r.gameObject.SetActive(true);
    Cue("Slam",.48f);
   }
   bool flame=slot==0&&primary==2;
   if(Time.time<next[slot]||reload[slot]>0||!(slot==1||flame?held||click:click))return;
   var origin=Muzzle;var dir=Active.forward;
   if(slot==2){
    var at=transform.position+Vector3.up*1.36f;clouds.Add((at,Time.time+6.5f));
    Puff(at,dir,Color.white,380,3.3f,1.12f,8);Cue("Jet");
   }else if(flame||slot==1){
    if(flame){Spray(origin,dir);if(used[0]%5==0)Cue("Jet",.22f);}
    else {Cue("Pop",.53f);Puff(origin,dir,Color.yellow,6,.083f,29,.09f);}
    if(flame)SweepFlame(origin,dir);
    else{
     owner.StartCoroutine(FlyBurst(origin,dir));
    }
   }else{
    bool rocket=primary==1;
    if(rocket){
     var loaded=rounds[used[0]];
     origin+=loaded.position-Active.position;
     loaded.gameObject.SetActive(false);
    }
    if(!rocket)Cue("Boom");
    if(rocket)Puff(origin,dir,Color.white,42,.46f,9,.43f);
    else CannonFlash(origin,dir);
    var shot=Part(rocket?"Rocket":"Ball",default,null);
    shot.SetParent(null);shot.SetPositionAndRotation(origin,Quaternion.LookRotation(dir));
    owner.StartCoroutine(Fly(shot,dir,rocket,npc,owner,rocket));
   }
   FieldTrace.Note(npc,slot==2?"smoke":slot==1?"mg":primary==1?"launch":primary==2?"burn":"ball");
   if(npc&&used[slot]==0)FieldTrace.Record($"FRONT volley {npc.name} main={primary} slot={slot}");
   next[slot]=Time.time+(slot==1?.089f:flame?.078f:.31f);
   if(++used[slot]>=Capacity)reload[slot]=Time.time+(slot==2?28:slot==1?3.1f:flame?5:primary==1?6:2.7f);
  }
  IEnumerator FlyBurst(Vector3 origin,Vector3 dir){
   bool passed=false;var v=dir*89;
   float distance=0;
   while(this&&distance<106){
    float frame=Time.deltaTime;
    while(frame>0){
     float dt=Mathf.Min(frame,ValleyFlight.MaxStep);
     frame-=dt;
     var delta=ValleyFlight.Step(ref v,dt,.0046f,ValleyFlight.Wind);
     float length=Mathf.Min(delta.magnitude,106-distance);
     if(length<1e-7f)yield break;
     dir=delta.normalized;
     int hits=Physics.SphereCastNonAlloc(origin,.029f,dir,samples,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
     RaycastHit closest=default;
     for(int i=0;i<hits;i++)if(!Self(samples[i].collider)&&(!closest.collider||samples[i].distance<closest.distance))closest=samples[i];
     var end=origin+dir*(closest.collider?closest.distance:length);
     owner.Water.Wake(origin,end,false);
     if(owner.Water.Crossing(origin,end,out var waterAt,out _))
      owner.Water.Splash(waterAt,dir,.72f,"impact");
     if(npc&&!passed)passed=owner.NearPass(origin,dir*length,closest.collider?closest.distance/length:1,false);
     if(closest.collider){Strike(closest,dir,9);yield break;}
     distance+=length;origin+=dir*length;
    }
    yield return null;
   }
  }
  void Strike(RaycastHit hit,Vector3 dir,int damage){
   var armor=hit.collider.GetComponentInParent<ValleyHouseArmor>();
   if(armor){
    bool plate=hit.transform.name is "Bonnet" or "Vent" or "Shield";
    if(armor!=this)armor.HullHit(damage*(plate?.11f:.25f),!npc,npc,false,hit.point,hit.normal,dir,plate);
    return;
   }
   var actor=hit.collider.GetComponentInParent<ValleyCharacterDemo>();
   if(owner.CanHit(npc,actor)){int before=actor.Health;actor.ToyContact(hit.point,dir,damage/4f,hit.collider);if(!npc)owner.RecordHit(actor,before);else owner.NpcKill(npc,actor,before);}
   if(!actor&&!hit.collider.GetComponentInParent<ValleyPlayer>())
    owner.Facilities.Contact(hit.point,hit.normal,dir,owner.Facilities.ShotSurface(hit,hit.collider.GetComponentInParent<ValleyFixture>()),.94f);
   if(npc&&hit.collider.GetComponentInParent<ValleyPlayer>()==owner)owner.TakeToyHit(damage,npc,-dir);
  }
  internal static readonly Dictionary<Transform,bool> airRockets=new();
  IEnumerator Fly(Transform shot,Vector3 dir,bool rocket,ValleyCharacterDemo shooter,ValleyPlayer game,bool antiPersonnel=false){
   if(rocket){
    airRockets[shot]=shooter&&!game.Allied(shooter);
    Projectile_RocketFlagCase.Trail(shot.gameObject,game);
    float back=float.MaxValue;
    foreach(var mesh in shot.GetComponentsInChildren<MeshFilter>()){
     var b=mesh.sharedMesh.bounds;
     back=Mathf.Min(back,Vector3.Dot(mesh.transform.TransformPoint(b.center.x,b.center.y,b.min.z)-shot.position,shot.forward));
    }
    game.Facilities.Exhaust(shot,back==float.MaxValue?.28f:-back,4.9f);
   }
   float distance=0;
   bool passed=false;var velocity=dir.normalized*(rocket?36:110);
   float age=0,remaining=0;
   while(shot&&distance<180&&age<8){
    if(remaining<=0)remaining=Time.deltaTime;
    if(remaining<=0){yield return null;continue;}
    float dt=Mathf.Min(remaining,ValleyFlight.MaxStep);
    remaining-=dt;age+=dt;
    var travel=ValleyFlight.Step(ref velocity,dt,rocket?.0028f:.0019f,ValleyFlight.Wind);
    float step=travel.magnitude;
    if(step<1e-7f)continue;
    dir=travel/step;
    RaycastHit hit=default;
    if(this&&distance<4){
     foreach(var h in Physics.SphereCastAll(shot.position,.083f,dir,step,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
      if(!Self(h.collider)&&(!hit.collider||h.distance<hit.distance))hit=h;
    }else Physics.SphereCast(shot.position,.083f,dir,out hit,step,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    var stop=shot.position+dir*(hit.collider?hit.distance:step);
    game.Water.Wake(shot.position,stop,rocket);
    if(game.Water.Crossing(shot.position,stop,out var splash,out _))game.Water.Splash(splash,dir,rocket?1.5f:.86f,"impact");
    if(shooter&&!passed)passed=game.NearPass(shot.position,travel,hit.collider?hit.distance/step:1,rocket);
    if(hit.collider){
     if(!shooter)game.ArmorContact(hit.collider.GetComponentInParent<ValleyHouseArmor>(),1);
     if(rocket)game.Facilities.FlagCaseBlast(hit.point,5.6f,55,9,!shooter,shooter,antiPersonnel);
     else{
      var car=hit.collider.GetComponentInParent<ValleyHouseArmor>();
      var target=hit.collider.GetComponentInParent<ValleyCharacterDemo>();
      bool playerHit=hit.collider.GetComponentInParent<ValleyPlayer>()==game;
      if(!car)car=target?target.armor:playerHit?game.Car:null;
      if(car){
       bool plate=hit.transform.name is "Bonnet" or "Vent" or "Shield";
       car.HullHit(PiercingDamage*(plate?.55f:1),!shooter,shooter,true,hit.point,hit.normal,dir,plate);
      }
      else if(target){
       if(game.CanHit(shooter,target)){
        int before=target.Health;
        target.BilliardHit(hit.point,dir);
        if(!shooter)game.RecordHit(target,before);else game.NpcKill(shooter,target,before);
       }
      }else if(shooter&&playerHit)game.TakeToyHit(game.Health,shooter,-dir);
      else {
       game.Facilities.Contact(hit.point,hit.normal,dir,game.Facilities.ShotSurface(hit,hit.collider.GetComponentInParent<ValleyFixture>()),1.5f);
       game.Facilities.BreachImpact(hit.collider,hit.point,dir,1.7f);
      }
      if(hit.rigidbody&&!hit.rigidbody.isKinematic)hit.rigidbody.AddForceAtPosition(dir*9,hit.point,ForceMode.Impulse);
     }
     break;
    }
    distance+=step;shot.position+=dir*step;
    if(!rocket)shot.Rotate(600*dt,0,0);
    else shot.rotation=Quaternion.FromToRotation(shot.forward,dir)*shot.rotation;
    if(remaining<=0)yield return null;
   }
   if(rocket)airRockets.Remove(shot);
   if(shot)Destroy(shot.gameObject);
  }
  internal static void Blast(Vector3 at,float radius,float damage,bool playerRound=false,ValleyCharacterDemo shooter=null,bool antiPersonnel=false){
   foreach(var car in blastVehicles.ToArray()){
    if(!car||!car.gameObject.activeInHierarchy||car.Hull<=0)continue;
    float range=radius;var nearest=at;
    foreach(var b in car.GetComponentsInChildren<BoxCollider>())if(b.enabled&&!b.isTrigger){
     var p=b.ClosestPoint(at);float d=Vector3.Distance(at,p);
     if(d<range){nearest=p;range=d;}
    }
    if(range<radius)car.HullHit((antiPersonnel?SalvoDamage:Mathf.Clamp(damage,36,64))*(1-range/radius),playerRound,shooter,false,nearest);
   }
  }
  internal void HullHit(float amount,bool playerRound,ValleyCharacterDemo shooter,bool piercing=false,Vector3? contact=null,Vector3 normal=default,Vector3 incoming=default,bool plate=false){
   if(!owner||Hull<=0||amount<=0)return;
   var crew=Scout?places[0].actor:npc;
   if(owner.Teams){
    if(shooter&&Human&&owner.Allied(shooter))return;
    if(crew&&crew!=shooter&&(shooter||playerRound)&&!owner.CanHit(shooter,crew))return;
   }
   // Hull remains a percentage for repair, AI and HUD. Raw scripted
   // damage (wreck tests, terrain hazards) bypasses the combat armour.
   amount*=.42f;
   bool metal=plate||contact.HasValue&&transform.InverseTransformPoint(contact.Value).y>=.59f;
   float incidence=-Vector3.Dot(incoming.normalized,normal.normalized);
   if(metal&&contact.HasValue&&incidence>0&&incidence<.39f){
    amount*=.24f;
    if(Time.time>=nextPing){
     nextPing=Time.time+.13f;
     owner.sound.WorldCue("ArmorPing",contact.Value,.84f);
    }
   }
   if(playerRound)owner.ArmorContact(this,amount>=Hull?3:2);
   if(shooter&&shooter.armor&&crew&&crew.Rabbit!=shooter.Rabbit)FieldTrace.Note(shooter,"duel");
   Damage(amount,piercing,contact,normal,incoming,plate);
  }
  int lost;
  internal int ShedCount=>lost;
  internal float DentDepth{get;private set;}
  readonly List<MeshFilter> panels=new();
  readonly Dictionary<MeshFilter,(Mesh original,Mesh bent,Vector3[] rest,Vector3[] shape)> damageMeshes=new();
  float shockTime=-1,shockForce,shockSide,nextClang,nextPing;
  void ApplyShock(Transform eye){
   float t=Time.time-shockTime;
   if(t<0||t>.23f)return;
   float gain=shockForce*Mathf.Exp(-17*t);
   eye.localRotation*=Quaternion.Euler(gain*Mathf.Cos(96*t),0,shockSide*gain*Mathf.Sin(81*t));
  }
  void ResetPanels(){
   foreach(var pair in damageMeshes){
    if(pair.Key)pair.Key.sharedMesh=pair.Value.original;
    Destroy(pair.Value.bent);
   }
   damageMeshes.Clear();DentDepth=0;
  }
  // Reuse a world-space emitter. The surface normal determines the outgoing half-space.
  ParticleSystem filings;
  float nextChips;
  internal int FrictionCount{get;private set;}
  void Friction(Vector3 point,Vector3 normal,Vector3 incoming,float strength,bool plastic){
   if((owner.view.transform.position-point).sqrMagnitude>55*55)return;
   if(normal.sqrMagnitude<.001f){
    var q=transform.InverseTransformPoint(point);
    normal=transform.TransformDirection(new Vector3(q.x,q.y-.72f,q.z*.52f)).normalized;
    if(normal.sqrMagnitude<.001f)normal=transform.forward;
   }
   var tangent=Vector3.ProjectOnPlane(incoming,normal);
   float glance=Mathf.Clamp01(tangent.magnitude);
   if(glance<.05f)tangent=Vector3.Cross(normal,Mathf.Abs(normal.y)>.9f?Vector3.forward:Vector3.up);
   tangent.Normalize();
   var across=Vector3.Cross(normal,tangent).normalized;
   point+=normal*.012f;
   if(plastic){
    if(Time.time<nextChips)return;
    nextChips=Time.time+.13f;
    for(int i=0;i<2+Mathf.FloorToInt(3*strength);i++){
     var chip=new GameObject("Broken fascia").transform;
     chip.SetPositionAndRotation(point,Random.rotation);
     chip.localScale=new(Random.Range(.012f,.036f),.004f,Random.Range(.009f,.025f));
     chip.gameObject.AddComponent<MeshFilter>().sharedMesh=Shape(PrimitiveType.Cube);
     chip.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paints["Rubber"];
     var rb=chip.gameObject.AddComponent<Rigidbody>();rb.mass=.003f;
     rb.linearVelocity=normal*Random.Range(.74f,2.6f)+tangent*glance*2+across*Random.Range(-1.6f,1.6f);
     rb.angularVelocity=Random.insideUnitSphere*18;Destroy(chip.gameObject,.58f);
    }
    return;
   }
   if(!filings){
    filings=owner.Facilities.AtmosphereParticles(point,"Scraped metal",ValleyMapInteractions.ParticleLook.Ember,
     true,.045f,.17f,.004f,.011f,0,0,1.28f,Color.white,0);
    var emission=filings.emission;emission.enabled=false;
    var shape=filings.shape;shape.enabled=false;
    var main=filings.main;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
    var r=filings.GetComponent<ParticleSystemRenderer>();r.velocityScale=.014f;r.lengthScale=1.18f;
    var age=filings.colorOverLifetime;var heat=new Gradient();
    heat.SetKeys(new[]{new GradientColorKey(new Color(1,.96f,.77f),0),new GradientColorKey(new Color(1,.53f,.13f),.32f),new GradientColorKey(new Color(.61f,.14f,.03f),1)},
     new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.8f,.43f),new GradientAlphaKey(0,1)});
    age.color=heat;
   }
   filings.transform.position=point;
   int count=3+Mathf.RoundToInt(strength*11+glance*4);
   for(int i=0;i<count;i++){
    var fan=tangent*Mathf.Lerp(Random.Range(-1f,1f),1f,glance)+across*Random.Range(-.68f,.68f)+normal*Random.Range(.12f,.61f);
    filings.Emit(new ParticleSystem.EmitParams{position=point,velocity=fan.normalized*Random.Range(1.9f,5.4f)*(1+.6f*strength)},1);
   }
   FrictionCount+=count;
  }
  void Impact(Vector3 world,float amount,bool piercing,Vector3 normal,Vector3 incoming,bool plate){
   var p=transform.InverseTransformPoint(world);
   float strength=Mathf.Clamp01(amount/38f);
   shockTime=Time.time;shockSide=Mathf.Sign(p.x);shockForce=.33f+1.05f*strength;
   MeshFilter panel=null;float best=float.MaxValue;Vector3 center=default;
   foreach(var f in panels){
    if(!f||!f.gameObject.activeInHierarchy||!f.sharedMesh)continue;
    var q=f.transform.InverseTransformPoint(world);
    if(f.sharedMesh.bounds.SqrDistance(q)>best)continue;
    var verts=damageMeshes.TryGetValue(f,out var state)?state.shape:
     fit.restPanels.TryGetValue(f.sharedMesh,out var rest)?rest:f.sharedMesh.vertices;
    foreach(var v in verts){
     float d=(v-q).sqrMagnitude;
     if(d<best){best=d;panel=f;center=v;}
    }
   }
   if(panel&&Hull>0){
    if(!damageMeshes.TryGetValue(panel,out var m)){
     var mesh=panel.sharedMesh;
     var source=fit.restPanels.TryGetValue(mesh,out var rest)?rest:mesh.vertices;
     m=(mesh,Instantiate(mesh),source,(Vector3[])source.Clone());
     panel.sharedMesh=m.bent;damageMeshes.Add(panel,m);
    }
    var anchor=transform.InverseTransformPoint(panel.transform.TransformPoint(center));
    if(normal.sqrMagnitude>.1f)world+=normal*Mathf.Clamp(Vector3.Dot(panel.transform.TransformPoint(center)-world,normal),0,.27f);
    var inward=new Vector3(-anchor.x,.64f-anchor.y,-anchor.z*.46f).normalized;
    var push=panel.transform.InverseTransformDirection(transform.TransformDirection(inward))*(.017f+.062f*strength);
    float radius=.26f+.24f*strength;
    for(int i=0;i<m.shape.Length;i++){
     float weight=1-(m.shape[i]-center).sqrMagnitude/(radius*radius);
     if(weight<=0)continue;
     var delta=Vector3.ClampMagnitude(m.shape[i]-m.rest[i]+push*(weight*weight),.135f);
     m.shape[i]=m.rest[i]+delta;DentDepth=Mathf.Max(DentDepth,delta.magnitude);
    }
    m.bent.vertices=m.shape;m.bent.RecalculateNormals();m.bent.RecalculateBounds();
   }
   int target=Mathf.FloorToInt((100-Hull)/18f);
   bool plastic=p.y<.59f;
   while(lost<trim.Count&&lost<target&&Hull>0){
    int choice=-1;float closest=float.MaxValue;
    for(int i=lost;i<trim.Count;i++){
     if(!trim[i]||!trim[i].gameObject.activeInHierarchy)continue;
     foreach(var r in trim[i].GetComponentsInChildren<MeshRenderer>()){
      if(!r.enabled)continue;
      float d=r.bounds.SqrDistance(world);
      if(d<closest){closest=d;choice=i;}
     }
    }
    if(choice<0)break;
    if(closest<.12f&&trim[choice].name.Contains("enamel"))plastic=true;
    (trim[lost],trim[choice])=(trim[choice],trim[lost]);Scatter(trim[lost++],piercing?6:3);
   }
   if(plate)plastic=false;
   Friction(world,normal,incoming,strength,plastic);
   if(Time.time>=nextClang&&Time.time>=nextPing-.07f){
    nextClang=Time.time+.085f;
    Cue("Slam",.46f+.27f*strength);
    var clip=owner.sound.ActionClip(plastic?"Close":"Ring");
    if(clip)speaker.PlayOneShot(clip,.31f+.21f*strength);
   }
  }
  void RestoreTrim(){
   if(Hull>=100)ResetPanels();
   while(lost>0&&Hull>100-lost*18)trim[--lost].gameObject.SetActive(true);
  }
  void Scatter(Transform part,float force){
   var debris=Instantiate(part,part.position,part.rotation);
   debris.localScale=part.lossyScale;
   part.gameObject.SetActive(false);
   foreach(var c in debris.GetComponentsInChildren<Collider>()){c.enabled=false;Destroy(c);}
   bool found=false;Bounds bounds=default;
   foreach(var r in debris.GetComponentsInChildren<MeshRenderer>())if(r.enabled){
    if(found)bounds.Encapsulate(r.bounds);else{bounds=r.bounds;found=true;}
   }
   if(!found){Destroy(debris.gameObject);return;}
   var box=debris.gameObject.AddComponent<BoxCollider>();
   box.center=debris.InverseTransformPoint(bounds.center);
   box.size=Vector3.one*Mathf.Clamp(bounds.size.magnitude*.42f,.08f,.42f);
   debris.gameObject.layer=2;
   var rb=debris.gameObject.AddComponent<Rigidbody>();rb.linearVelocity=(Random.insideUnitSphere+Vector3.up)*force;rb.angularVelocity=Random.insideUnitSphere*9;
   Destroy(debris.gameObject,6);
  }
  internal void Damage(float amount,bool piercing=false,Vector3? contact=null,Vector3 normal=default,Vector3 incoming=default,bool plate=false){
   if(Hull<=0||amount<=0)return;
   Interrupt();Hull=Mathf.Max(0,Hull-amount);
   if(!contact.HasValue&&Hull>0&&amount<=HeatDamage)return;
   var point=contact??transform.TransformPoint(0,.9f,1.72f);
   Impact(point,amount,piercing,normal,incoming,plate);
   if(lost>=trim.Count&&Hull>0&&!Scout)door.localRotation=Quaternion.Euler(0,-7,0);

   if(Hull>0)return;
   var at=transform.position+Vector3.up;
   FieldTrace.Note(Scout?places[0].actor:npc,"wreck");
   // Snapshot the occupied seats before Release clears all four references.
   bool aboard=Human&&owner.Car==this;
   var passengers=new ValleyCharacterDemo[4];
   if(Scout){
    foreach(var seat in places)if(seat.Taken){
     passengers[seat.index]=seat.actor;
     seat.outside=PositionInCar(seat);
    }
   }else passengers[0]=npc;
   if(coreFire){
    Destroy(streamBody.gameObject);Destroy(coreFire.gameObject);Destroy(outerFire.gameObject);Destroy(soot.gameObject);
   }
   if(roar){roar.Stop();roar.gameObject.SetActive(false);}
   HideCuffs();
   if(Scout||Human||npc)Release();
   if(aboard)owner.FatalWreck();
   foreach(var rider in passengers)if(rider&&rider.Health>0)rider.ReactToImpact(at,Vector3.up,100);
   for(int i=0;i<transform.childCount;i++){
    var part=transform.GetChild(i);if(part.gameObject.activeSelf&&(part.name!="Track"||i%7==0))Scatter(part,6);
   }
   gameObject.SetActive(false);Destroy(gameObject,7);
   owner.Facilities.FlagCaseBlast(at,4,56,10,wreck:true);
  }
  static readonly System.Collections.Generic.List<ValleyHouseArmor> blastVehicles=new();
  void Awake()=>blastVehicles.Add(this);
  void OnDestroy(){blastVehicles.Remove(this);if(filings)Destroy(filings.gameObject);if(coreFire){Destroy(streamBody.gameObject);Destroy(coreFire.gameObject);Destroy(outerFire.gameObject);Destroy(soot.gameObject);}ResetPanels();if(poolMesh)Destroy(poolMesh);if(dropMesh)Destroy(dropMesh);foreach(var m in paints.Values)Destroy(m,7.2f);}
 }
}
