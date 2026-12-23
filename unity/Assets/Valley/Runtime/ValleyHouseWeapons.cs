using UnityEngine;
using System.Collections;
using System.Collections.Generic;
namespace ValleyCamcorder
{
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
  internal Transform Active=>slot==0?mount:slot==1?gun:foam;
  internal int Capacity=>slot==2?1:slot==1?36:primary==0?1:primary==1?4:60;
  internal Vector3 Muzzle=>Active.position+Active.forward*SizeFactor*(slot==1?1.14f:slot==2?.62f:primary==1?1.06f:1.42f);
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
   mount.localRotation=slot==0?aim:Quaternion.identity;gun.localRotation=slot==1?aim:Quaternion.identity;foam.localRotation=slot==2?aim:Quaternion.identity;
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
    if(Physics.SphereCast(origin,flame?.46f:.029f,dir,out var hit,flame?19:106,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))Strike(hit,dir,flame?5:9);
   }else{
    bool rocket=primary==1;
    if(rocket){origin+=Active.right*((used[0]-1.5f)*.156f);rounds[used[0]].gameObject.SetActive(false);}
    Cue(rocket?"Jet":"Boom");Puff(origin,dir,Color.white,42,.46f,9,.43f);
    var shot=Part(rocket?"Rocket":"Ball",default,null);
    shot.SetParent(null);shot.SetPositionAndRotation(origin,Quaternion.LookRotation(dir));
    owner.StartCoroutine(Fly(shot,dir,rocket,npc,owner));
   }
   FieldTrace.Note(npc,slot==2?"smoke":slot==1?"mg":primary==1?"launch":primary==2?"burn":"ball");
   if(npc&&used[slot]==0)Debug.Log($"FRONT volley {npc.name} main={primary} slot={slot}");
   next[slot]=Time.time+(slot==1?.089f:flame?.078f:.31f);
   if(++used[slot]>=Capacity)reload[slot]=Time.time+(slot==2?28:slot==1?3.1f:flame?5:primary==1?6:2.7f);
  }
  void Strike(RaycastHit hit,Vector3 dir,int damage){
   if(!npc)owner.ArmorContact(hit.collider.GetComponentInParent<ValleyHouseArmor>(),1);
   var actor=hit.collider.GetComponentInParent<ValleyCharacterDemo>();
   if(owner.CanHit(npc,actor)){int before=actor.Health;actor.ToyContact(hit.point,dir,damage/4f,hit.collider);if(!npc)owner.RecordHit(actor,before);}
   if(npc&&hit.collider.GetComponentInParent<ValleyPlayer>()==owner)owner.TakeToyHit(damage,npc,-dir);
  }
  IEnumerator Fly(Transform shot,Vector3 dir,bool rocket,ValleyCharacterDemo shooter,ValleyPlayer game){
   float distance=0;
   while(shot&&distance<180){
    float step=Time.deltaTime*(rocket?36:83);
    RaycastHit hit=default;
    if(this&&distance<4){
     foreach(var h in Physics.SphereCastAll(shot.position,.083f,dir,step,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
      if(!Self(h.collider)&&(!hit.collider||h.distance<hit.distance))hit=h;
    }else Physics.SphereCast(shot.position,.083f,dir,out hit,step,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    if(hit.collider){
     if(!shooter)game.ArmorContact(hit.collider.GetComponentInParent<ValleyHouseArmor>(),1);
     if(rocket)game.Facilities.FlagCaseBlast(hit.point,5.6f,55,9,!shooter,shooter);
     else{
      game.Facilities.BreachImpact(hit.collider,hit.point,dir,1.7f);
      var target=hit.collider.GetComponentInParent<ValleyCharacterDemo>();
      if(game.CanHit(shooter,target)){int before=target.Health;target.BlastHit(hit.point,3,95,12);if(!shooter)game.RecordHit(target,before);}
      if(shooter&&hit.collider.GetComponentInParent<ValleyPlayer>()==game)game.TakeToyHit(68,shooter,-dir);
      if(hit.rigidbody&&!hit.rigidbody.isKinematic)hit.rigidbody.AddForceAtPosition(dir*9,hit.point,ForceMode.Impulse);
     }
     break;
    }
    distance+=step;shot.position+=dir*step;
    if(!rocket)shot.Rotate(600*Time.deltaTime,0,0);
    yield return null;
   }
   if(shot)Destroy(shot.gameObject);
  }
  internal static void Blast(Vector3 at,float radius,float damage,bool playerRound=false,ValleyCharacterDemo shooter=null){
   foreach(var car in FindObjectsByType<ValleyHouseArmor>()){
    if(car.owner&&car.owner.Teams){
     if(shooter&&car.Human&&car.owner.Allied(shooter))continue;
     if(car.npc&&car.npc!=shooter&&(shooter||playerRound)&&!car.owner.CanHit(shooter,car.npc))continue;
    }
    float range=radius;
    foreach(var b in car.GetComponentsInChildren<BoxCollider>())range=Mathf.Min(range,Vector3.Distance(at,b.ClosestPoint(at)));
    if(range<radius){
     float amount=Mathf.Max(36,damage)*(1-range/radius);
     if(playerRound&&car.owner)car.owner.ArmorContact(car,amount>=car.Hull?3:2);
     var crew=car.Scout?car.places[0].actor:car.npc;
     if(shooter&&shooter.armor&&crew&&crew.Rabbit!=shooter.Rabbit)FieldTrace.Note(shooter,"duel");
     if(shooter&&shooter.armor&&car!=shooter.armor)Debug.Log($"FRONT armour duel {shooter.name} damage={amount:F1}");
     car.Damage(amount);
    }
   }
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
  internal void Damage(float amount){
   if(Hull<=0||amount<=0)return;
   Interrupt();Hull=Mathf.Max(0,Hull-amount);
   if(lost<trim.Count)Scatter(trim[lost++],3);
   else if(Hull>0&&!Scout)door.localRotation*=Quaternion.Euler(0,-7,0);
   Puff(transform.position+Vector3.up*1.84f,Vector3.up,Color.gray,40,.44f,3,1.35f);
   if(Hull>0)return;
   var at=transform.position+Vector3.up;
   FieldTrace.Note(Scout?places[0].actor:npc,"wreck");
   if(Scout||Human||npc)Release();
   for(int i=0;i<transform.childCount;i++){
    var part=transform.GetChild(i);if(part.gameObject.activeSelf&&(part.name!="Track"||i%7==0))Scatter(part,6);
   }
   gameObject.SetActive(false);Destroy(gameObject,7);
   owner.Facilities.FlagCaseBlast(at,4,56,10);
  }
  void OnDestroy(){foreach(var m in paints.Values)Destroy(m);}
 }
}
