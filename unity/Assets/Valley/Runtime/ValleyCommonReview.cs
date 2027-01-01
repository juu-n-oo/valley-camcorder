using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
 public sealed partial class ValleyTape
 {
  bool micChecks;
  IEnumerator ReviewBlockConditions(ValleyQuarter estate,string folder){
   micChecks=false;
   var snap=new WaitForEndOfFrame();
   var sky=player.GetComponent<ValleyWeather>();
   var beds=estate.GetComponent<ValleyCourtSound>();
   var recording=player.view.gameObject.AddComponent<ValleyMixTap>();
   var original=ValleyWeather.Today;
   bool ok=beds&&sky;
   if(!ok){Debug.LogError("CHAMBER missing atmosphere");yield break;}
   var sound=player.sound;
   var hall=ValleyTower.Find(317);
   var center=hall.Node(hall.hall,3)+Vector3.up*1.27f;
   float lateral=sound.Transmission(center,center+hall.turn*Vector3.left*hall.rise,out float nearHz);
   float upper=sound.Transmission(center,center+Vector3.up*hall.rise,out float highHz);
   float lower=sound.Transmission(center,center-Vector3.up*hall.rise,out float lowHz);
   float far=sound.Transmission(center,center+Vector3.up*(hall.rise*4),out float remote);
   Debug.Log($"CHAMBER ISO equal={hall.rise:F2} same={lateral:F3} cut={nearHz:F0} above={upper:F3} high={highHz:F0} below={lower:F3} low={lowHz:F0} four={far:F3} remote={remote:F0}");
   ok&=lateral>.65f&&upper<lateral*.68f&&lower<lateral*.68f&&far<upper;
   float previous=0;
   int wet=0,leaks=0,heard=0,checks=0;
   recording.StartTap(41);
   foreach(var key in new[]{"Gallery","Lobby","Stairs","Deck","Shop","Street"}){
    int id=key switch{"Deck"=>900,"Shop"=>801,"Gallery"=>317,_=>301};
    var a=ValleyTower.Find(id);
    float yaw=a.yaw;
    var p=key switch{
     "Street"=>a.Node(a.gate,1)+a.turn*Vector3.forward*1.72f,
     "Deck"=>a.Node(a.hall,-1),
     "Shop"=>a.Node(a.hall,1),
     "Stairs"=>a.legs[2][4],
     "Gallery"=>a.Node(a.post,8),
     _=>a.Node(a.hall,3)
    };
    if(key=="Deck")yaw=180;
    if(key=="Lobby")yaw+=149;
    if(key=="Stairs")yaw+=24;
    if(key=="Shop")yaw+=118;
    if(key=="Gallery")yaw+=82;
    if(key=="Street")yaw+=180;
    if(!GroundStop(p,out var step,out float off)||off>.34f){
     Debug.LogWarning($"CHAMBER {key} blocked offset={off:F3} desired={p:F2}");ok=false;continue;
    }
    player.rideControls=default;
    player.Warp(step,yaw,key=="Gallery"?2:key=="Stairs"?-5:6);
    if(key=="Gallery")sky.SetSky(ValleyWeather.Sky.Fair);
    if(key=="Lobby")sky.SetSky(ValleyWeather.Sky.Monsoon);
    yield return new WaitForSeconds(1.24f);
    sound.DemoFoot("rock",false,step+Vector3.up*.12f);
    yield return new WaitForSeconds(.3f);
    yield return snap;
    SaveIndexFrame(folder,"Room-"+key,null);
    float ev=Shader.GetGlobalVector("_ValleyFinish").y;
    int count=0,hidden=0;
    if(ValleyWeather.Storm)hidden=sky.CheckRain(out count);
    wet+=count;leaks+=hidden;
    if(beds.ActiveBeds>0)heard++;
    bool identified=sound.Chamber==key;
    ok&=identified&&hidden==0&&(key=="Street"?sound.Decay==0:sound.Decay>.1f)&&float.IsFinite(ev);
    Debug.Log($"CHAMBER {key} actual={sound.Chamber} number={sound.ChamberBlock} floor={sound.ChamberFloor} t={sound.Decay:F2} listeners={beds.ActiveBeds} exposure={ev:F3} change={ev-previous:F3} rain={count} leak={hidden} reject={sky.RejectedRain} clip={sky.ClippedRain} status={identified}");
    previous=ev;checks++;
    yield return new WaitForSeconds(.6f);
   }
   int metal=0,openings=0,rails=0;
   foreach(var a in ValleyTower.All){
    if(a.layout!="gallery")continue;
    var front=a.turn*Vector3.forward;
    for(int f=2;f<=a.top;f++)foreach(int sign in new[]{-1,1}){
     var q=a.World(new Vector3(sign*6.88f,.67f,a.depth*.5f-.494f),f);
     if(!Physics.Raycast(q,front,.8f,player.interactionMask,QueryTriggerInteraction.Ignore))openings++;
     if(Physics.Raycast(q+a.turn*Vector3.right*.0645f,front,out var hit,.8f,player.interactionMask,QueryTriggerInteraction.Ignore)&&
        hit.collider is MeshCollider&&hit.collider.name.StartsWith("Balustrade "))metal++;
     rails++;
    }
   }
   ok&=rails>0&&openings==rails&&metal==rails;
   Debug.Log($"CHAMBER BARS total={rails} metal={metal} clear={openings}");
   var skyPose=hall.Node(hall.post,hall.top);
   if(GroundStop(skyPose,out var top,out float drift)&&drift<.38f){
    player.Warp(top,hall.yaw-21,25);
    yield return new WaitForSeconds(.62f);
    yield return snap;
    SaveIndexFrame(folder,"Room-Sky-Setback",null);
    yield return null;
    var heading=hall.turn*Vector3.forward;
    player.Warp(top,hall.yaw,22);
    float seconds=0;
    while(seconds<1.7f&&Vector3.Dot(player.transform.position-top,heading)<1.21f){
     player.rideControls=new ValleyPlayer.Controls{move=Vector2.up*.64f};
     yield return null;
     seconds+=Time.deltaTime;
    }
    player.rideControls=default;
    foreach(var day in new[]{ValleyWeather.Sky.Honey,ValleyWeather.Sky.Whiteout,ValleyWeather.Sky.Monsoon,ValleyWeather.Sky.Fair}){
     sky.SetSky(day);
     yield return new WaitForSeconds(1.52f);
     yield return snap;
     SaveIndexFrame(folder,"Room-Sky-"+day,null);
     Debug.Log($"CHAMBER SKY {day} floor={sound.ChamberFloor} indoor={sound.Chamber} sun={RenderSettings.sun.intensity:F3} fog={RenderSettings.fogDensity:F5} bed={beds.ActiveBeds}");
    }
    // Walk directly into the handrail after checking the view from a step back.
    for(float t=0;t<1.22f;t+=Time.deltaTime){
     player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
     yield return null;
    }
    player.rideControls=default;
    var d=player.transform.position-top;
    float travel=Vector3.Dot(d,heading);
    bool stopped=travel>1.26f&&travel<1.60f&&Mathf.Abs(d.y-ValleyGallery.Height)<.05f;
    ok&=stopped;
    yield return snap;
    SaveIndexFrame(folder,"Room-Sky-Railing",null);
    Debug.Log($"CHAMBER RAIL stop={stopped} distance={travel:F3} dy={d.y:F3} eye={player.view.transform.position.y-top.y:F3}");
    // Look down with normal input, without repositioning the player or hiding the guard.
    for(int turn=0;turn<36;turn++){
     float yawError=Mathf.DeltaAngle(player.transform.eulerAngles.y,hall.yaw+14);
     float pitchError=62-player.LookElevation;
     if(Mathf.Abs(yawError)<.35f&&Mathf.Abs(pitchError)<.35f)break;
     player.rideControls=new ValleyPlayer.Controls{look=new Vector2(Mathf.Clamp(yawError,-6,6)/2.14f,-Mathf.Clamp(pitchError,-6,6)/2.07f)};
     yield return null;
    }
    player.rideControls=default;
    yield return new WaitForSeconds(.5f);
    yield return snap;
    SaveIndexFrame(folder,"Room-Sky-Court",null);
    int past=0;float below=0;
    for(int y=1;y<10;y++)for(int x=1;x<14;x++){
     var ray=player.view.ViewportPointToRay(new Vector3(x/14f,y/10f,0));
     if(!Physics.Raycast(ray,out var contact,120,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
     float drop=top.y-contact.point.y;
     if(drop>5)past++;
     below=Mathf.Max(below,drop);
    }
    bool outside=past>=6&&below>10&&Mathf.Abs(player.LookElevation-62)<2&&Mathf.Abs(player.transform.position.y-top.y-ValleyGallery.Height)<.05f;
    Debug.Log($"CHAMBER COURT pitch={player.LookElevation:F2} beyond={past}/117 drop={below:F2} pass={outside}");
    ok&=outside;
   }else ok=false;
   recording.Flush(System.IO.Path.Combine(folder,"CommonAreas.wav"));
   Destroy(recording);
   if(original!=ValleyWeather.Today)sky.SetSky(original);
   micChecks=ok&&wet>0&&heard>=4&&checks==6;
   Debug.Log($"COMMON AREAS {checks} beds={heard} wet={wet} leak={leaks} pass={micChecks}");
  }
 }
}
