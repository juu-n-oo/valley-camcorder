using System;
using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        bool wellPass;
        IEnumerator ReviewWell(ValleyQuarter map,string folder)
        {
            var address=ValleyTower.Find(900);
            wellPass=false;
            if(address==null||address.other==null){Debug.LogError("DECK WALK missing route");yield break;}
            var sky=player.GetComponent<ValleyWeather>();
            if(sky)sky.SetSky(ValleyWeather.Sky.Fair);
            yield return new WaitForSeconds(1.33f);
            var snap=new WaitForEndOfFrame();
            int count=0,walks=0,clear=0;
            void Photograph(string name){
                SaveIndexFrame(folder,name,null);
                var eye=player.view.transform;
                var axis=eye.eulerAngles;
                Debug.Log($"DECK PHOTO {name} eye={eye.position-map.transform.position:F3} yaw={axis.y:F2} pitch={Mathf.DeltaAngle(0,axis.x):F2}");
            }
            foreach(var path in new[]{address.legs[0],address.other}){
                int index=++count;
                if(address.DeckRoute(path[^1],path[0])!=path)continue;
                // Check the view of the panel instead of the direction the
                // previous tour happened to face. Stand on the top landing.
                int windows=0,found=0,solid=0;
                var landing=path[^2];
                landing.x=(path[^2].x+path[7].x)*.5f;
                if(!GroundStop(landing,out var point,out var deltaPose)||deltaPose>.23f){
                    Debug.LogError($"DECK WALK landing blocked portal={index} correction={deltaPose}");continue;
                }
                player.rideControls=default;
                foreach(var f in map.fittings){
                    if(f.kind!="Pane")continue;
                    var pos=f.transform.position;
                    if(Math.Abs(pos.x-landing.x)>2.25f||Math.Abs(pos.z-landing.z)>9.21f)continue;
                    found++;
                    var normal=f.transform.forward;
                    var cut=new Ray(pos-normal*.28f,normal);
                    bool touched=f.solids.Count==1&&f.solids[0]&&f.solids[0].enabled&&
                        Physics.Raycast(cut,out var contact,.56f,player.interactionMask,QueryTriggerInteraction.Ignore)&&contact.collider==f.solids[0];
                    if(touched)solid++;
                    var axis=Quaternion.LookRotation(pos+Vector3.up*.156f-(point+Vector3.up*.91f)).eulerAngles;
                    player.Warp(point,axis.y,Mathf.DeltaAngle(0,axis.x));
                    yield return null;yield return null;yield return snap;
                    bool seen=ReviewDrawn(f.GetComponent<MeshRenderer>());
                    if(seen)windows++;
                    if(!seen||!touched||found==1||found==10||found==14){
                        Photograph($"Well-{index}-Pane-{found:00}");
                        Debug.Log($"DECK GLASS index={index} no={found} window={f.name} solid={touched} seen={seen} at={pos-map.transform.position:F2}");
                    }
                    yield return null;
                }
                Debug.Log($"DECK WALK portal={index} panes={windows}/{found} solid={solid} points={path.Length}");
                if(windows==15&&found==15&&solid==15)clear++;
                // Warp only once to reach the outside. All later motion,
                // including the return through the lower portal, uses input.
                if(!GroundStop(path[^1],out var foot,out float adjustment)||adjustment>.28f){
                    Debug.LogError($"DECK WALK gate blocked portal={index} error={adjustment:F3}");continue;
                }
                Vector3 aim=path[^3]-foot;
                player.rideControls=default;
                player.Warp(foot,Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg,3);
                yield return null;yield return null;
                yield return snap;
                Photograph($"Well-{index}-Gate");
                foreach(int sign in new[]{-1,1}){
                    int pin=sign<0?path.Length-2:1;
                    int target=sign<0?0:path.Length-1;
                    float began=Time.time,last=Time.time,maxRise=0,peak=0,startY=player.transform.position.y,walk=0;
                    var previous=player.transform.position;
                    bool arrived=false;
                    while(player.Health>0&&!player.StrategicView.Active&&Time.time-began<42&&Time.time-last<5.8f){
                        var at=player.transform.position;
                        var d=path[pin]-at;
                        var travelled=at-previous;
                        walk+=travelled.magnitude;
                        maxRise=Mathf.Max(maxRise,Mathf.Abs(travelled.y));
                        peak=Mathf.Max(peak,travelled.magnitude);
                        previous=at;
                        float gap=Mathf.Abs(d.y);
                        d.y=0;
                        if(d.sqrMagnitude<.16f*.16f&&gap<.24f){
                            if(pin==1||pin==6||pin==10||pin==14||pin==16||pin==20||pin==23){
                                player.rideControls=default;
                                yield return snap;
                                Photograph($"Well-{index}-{(sign<0?"Down":"Up")}-{pin:00}");
                                yield return null;
                            }
                            if(pin==target){arrived=true;break;}
                            last=Time.time;pin+=sign;continue;
                        }
                        float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
                        float delta=Mathf.DeltaAngle(player.transform.eulerAngles.y,yaw);
                        float lookLimit=202*Mathf.Min(.034f,Time.deltaTime);
                        float pitch=pin>=9&&pin<=21?(sign<0?24:-4):3;
                        float pace=Mathf.Clamp(d.magnitude*2.01f,.205f,.922f)*Mathf.Clamp01(1-Mathf.Abs(delta)/62f);
                        player.rideControls=new ValleyPlayer.Controls{
                            look=new Vector2(Mathf.Clamp(delta,-lookLimit,lookLimit)/2.14f,
                                Mathf.Clamp(player.LookElevation-pitch,-lookLimit,lookLimit)/2.07f),
                            move=Vector2.up*pace};
                        yield return null;
                    }
                    player.rideControls=default;
                    yield return null;
                    var end=player.transform.position;
                    float drop=end.y-startY;
                    bool ok=arrived&&Mathf.Abs(drop*sign-address.rise)<.281f&&
                        maxRise<.29f&&peak<.56f&&walk>29&&walk<43&&player.Health>0;
                    Debug.Log($"DECK WALK portal={index} sign={sign} pass={ok} pin={pin} at={end-map.transform.position:F3} target={path[pin]-map.transform.position:F3} lift={drop:F3} distance={walk:F2} maxStep={maxRise:F3} shift={peak:F3} elapsed={Time.time-began:F2}");
                    yield return snap;
                    Photograph($"Well-{index}-{sign}-End");
                    if(!ok)break;
                    walks++;
                }
            }
            wellPass=walks==4&&clear==2;
            Debug.Log($"DECK WALK completed={walks}/4 glazing={clear}/2 pass={wellPass}");
        }
    }
}
