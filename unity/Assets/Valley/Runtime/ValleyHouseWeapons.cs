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
  internal int Capacity=>slot==2?1:slot==1?36:primary==0?1:primary==1?rounds.Count:60;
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
    if(flame){Puff(origin,dir,new Color(1,.65f,.09f),57,1.53f,40,.5f);if(used[0]%3==0)Cue("Jet");}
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
    Cue(rocket?"Jet":"Boom");
    if(rocket)Puff(origin,dir,Color.white,42,.46f,9,.43f);
    else CannonFlash(origin,dir);
    var shot=Part(rocket?"Rocket":"Ball",default,null);
    shot.SetParent(null);shot.SetPositionAndRotation(origin,Quaternion.LookRotation(dir));
    owner.StartCoroutine(Fly(shot,dir,rocket,npc,owner,rocket));
   }
   FieldTrace.Note(npc,slot==2?"smoke":slot==1?"mg":primary==1?"launch":primary==2?"burn":"ball");
   if(npc&&used[slot]==0)Debug.Log($"FRONT volley {npc.name} main={primary} slot={slot}");
   next[slot]=Time.time+(slot==1?.089f:flame?.078f:.31f);
   if(++used[slot]>=Capacity)reload[slot]=Time.time+(slot==2?28:slot==1?3.1f:flame?5:primary==1?6:2.7f);
  }
  IEnumerator FlyBurst(Vector3 origin,Vector3 dir){
   var v=dir*89;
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
     if(closest.collider){Strike(closest,dir,9);yield break;}
     distance+=length;origin+=dir*length;
    }
    yield return null;
   }
  }
  void Strike(RaycastHit hit,Vector3 dir,int damage){
   if(!npc)owner.ArmorContact(hit.collider.GetComponentInParent<ValleyHouseArmor>(),1);
   var actor=hit.collider.GetComponentInParent<ValleyCharacterDemo>();
   if(owner.CanHit(npc,actor)){int before=actor.Health;actor.ToyContact(hit.point,dir,damage/4f,hit.collider);if(!npc)owner.RecordHit(actor,before);else owner.NpcKill(npc,actor,before);}
   if(npc&&hit.collider.GetComponentInParent<ValleyPlayer>()==owner)owner.TakeToyHit(damage,npc,-dir);
  }
  IEnumerator Fly(Transform shot,Vector3 dir,bool rocket,ValleyCharacterDemo shooter,ValleyPlayer game,bool antiPersonnel=false){
   float distance=0;
   var velocity=dir.normalized*(rocket?36:110);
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
       car.HullHit(PiercingDamage*(plate?.55f:1),!shooter,shooter,true);
       if(plate)car.Puff(hit.point,Vector3.Reflect(dir,hit.normal),Color.yellow,10,.04f,6,.23f);
      }
      else if(target){
       if(game.CanHit(shooter,target)){
        int before=target.Health;
        target.BilliardHit(hit.point,dir);
        if(!shooter)game.RecordHit(target,before);else game.NpcKill(shooter,target,before);
       }
      }else if(shooter&&playerHit)game.TakeToyHit(game.Health,shooter,-dir);
      else game.Facilities.BreachImpact(hit.collider,hit.point,dir,1.7f);
      if(hit.rigidbody&&!hit.rigidbody.isKinematic)hit.rigidbody.AddForceAtPosition(dir*9,hit.point,ForceMode.Impulse);
     }
     break;
    }
    distance+=step;shot.position+=dir*step;
    if(!rocket)shot.Rotate(600*dt,0,0);
    else shot.rotation=Quaternion.FromToRotation(shot.forward,dir)*shot.rotation;
    if(remaining<=0)yield return null;
   }
   if(shot)Destroy(shot.gameObject);
  }
  internal static void Blast(Vector3 at,float radius,float damage,bool playerRound=false,ValleyCharacterDemo shooter=null,bool antiPersonnel=false){
   foreach(var car in FindObjectsByType<ValleyHouseArmor>()){
    float range=radius;
    foreach(var b in car.GetComponentsInChildren<BoxCollider>())range=Mathf.Min(range,Vector3.Distance(at,b.ClosestPoint(at)));
    if(range<radius)car.HullHit((antiPersonnel?SalvoDamage:Mathf.Max(36,damage))*(1-range/radius),playerRound,shooter);
   }
  }
  internal void HullHit(float amount,bool playerRound,ValleyCharacterDemo shooter,bool piercing=false){
   if(!owner||Hull<=0||amount<=0)return;
   var crew=Scout?places[0].actor:npc;
   if(owner.Teams){
    if(shooter&&Human&&owner.Allied(shooter))return;
    if(crew&&crew!=shooter&&(shooter||playerRound)&&!owner.CanHit(shooter,crew))return;
   }
   if(playerRound)owner.ArmorContact(this,amount>=Hull?3:2);
   if(shooter&&shooter.armor&&crew&&crew.Rabbit!=shooter.Rabbit)FieldTrace.Note(shooter,"duel");
   Damage(amount,piercing);
  }
  int lost;
  void RestoreTrim(){
   while(lost>0&&Hull>100-lost*25)trim[--lost].gameObject.SetActive(true);
  }
  void Scatter(Transform part,float force){
   var debris=Instantiate(part,part.position,part.rotation);
   part.gameObject.SetActive(false);
   foreach(var c in debris.GetComponentsInChildren<Collider>())Destroy(c);
   var box=debris.gameObject.AddComponent<BoxCollider>();box.size=Vector3.one*.26f;
   debris.gameObject.layer=2;
   var rb=debris.gameObject.AddComponent<Rigidbody>();rb.linearVelocity=(Random.insideUnitSphere+Vector3.up)*force;rb.angularVelocity=Random.insideUnitSphere*9;
   Destroy(debris.gameObject,6);
  }
  internal void Damage(float amount,bool piercing=false){
   if(Hull<=0||amount<=0)return;
   Interrupt();Hull=Mathf.Max(0,Hull-amount);
   if(Hull>0&&amount<=HeatDamage&&Mathf.FloorToInt((Hull+amount)/10)==Mathf.FloorToInt(Hull/10))return;
   int parts=piercing?3:1;
   while(parts-->0&&lost<trim.Count)Scatter(trim[lost++],piercing?6:3);
   if(lost>=trim.Count&&Hull>0&&!Scout)door.localRotation=Quaternion.Euler(0,-7,0);
   Puff(transform.position+Vector3.up*1.84f,Vector3.up,Color.gray,40,.44f,3,1.35f);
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
   if(Scout||Human||npc)Release();
   if(aboard)owner.FatalWreck();
   foreach(var rider in passengers)if(rider&&rider.Health>0)rider.ReactToImpact(at,Vector3.up,100);
   for(int i=0;i<transform.childCount;i++){
    var part=transform.GetChild(i);if(part.gameObject.activeSelf&&(part.name!="Track"||i%7==0))Scatter(part,6);
   }
   gameObject.SetActive(false);Destroy(gameObject,7);
   owner.Facilities.FlagCaseBlast(at,4,56,10,wreck:true);
  }
  void OnDestroy(){if(poolMesh)Destroy(poolMesh);if(dropMesh)Destroy(dropMesh);foreach(var m in paints.Values)Destroy(m,7.2f);}
 }
}
