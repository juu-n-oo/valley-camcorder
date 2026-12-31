using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        bool lobbyWalked;

        // Test both approaches with player movement. Spawn on the shared
        // pavement once, then stay in the level through both round trips.
        IEnumerator ReviewAccess(ValleyQuarter estate,string folder)
        {
            lobbyWalked=false;
            var snap=new WaitForEndOfFrame();
            var site=ValleyTower.Find(317);
            if(site==null){Debug.LogError("LOBBY missing slab");yield break;}
            Vector3 At(float u,float v)=>site.zero+new Vector3(u,0,v);
            var entry=At(14.05f,0);
            entry.y=estate.transform.position.y+ValleyTower.StreetHeight(-142.95f,89)+.061f;
            if(!GroundStop(entry,out var foot,out float offset)||offset>.25f){
                Debug.LogError($"LOBBY sidewalk not clear offset={offset:F3}");yield break;
            }
            var path=new List<Vector3>{
                entry,At(14.05f,2),At(10.6f,2),At(10.6f,5.674f)
            };
            for(int k=1;k<=7;k++){
                float a=k*Mathf.PI/7;
                path.Add(At(9.5625f+1.033f*Mathf.Cos(a),5.674f+1.033f*Mathf.Sin(a)));
            }
            path.Add(At(8.53f,.037f));
            path.Add(At(5.41f,.012f));
            var slope=path.ToArray();
            var steps=new[]{entry,At(11.96f,0),At(9.14f,0),slope[^1]};
            player.rideControls=default;
            player.Warp(foot,0,4);
            yield return null;yield return null;
            int done=0;
            foreach(var nodes in new[]{slope,steps}){
                bool outside=nodes==slope;
                string label=outside?"Return":"Steps";
                for(int pass=0;pass<2;pass++){
                    int sign=pass==0?1:-1;
                    int next=pass==0?1:nodes.Length-2;
                    int target=pass==0?nodes.Length-1:0;
                    float began=Time.time,last=began,maxStep=0,walked=0,maxDelta=0;
                    Vector3 previous=player.transform.position;
                    bool arrived=false;
                    int guard=0;
                    while(Time.time-began<43&&Time.time-last<6&&player.Health>0&&
                        !player.StrategicView.Active&&++guard<20000){
                        var at=player.transform.position;
                        var d=nodes[next]-at;
                        var move=at-previous;
                        previous=at;
                        maxStep=Mathf.Max(maxStep,Mathf.Abs(move.y));
                        maxDelta=Mathf.Max(maxDelta,move.magnitude);
                        walked+=move.magnitude;
                        d.y=0;
                        if(d.sqrMagnitude<.15f*.15f){
                            player.rideControls=default;
                            if(!outside||next<=3||next==6||next>=10){
                                yield return snap;
                                var eye=player.view.transform;
                                string shot=$"Lobby-{label}-{pass}-{next:00}";
                                SaveIndexFrame(folder,shot,null);
                                Debug.Log($"LOBBY PHOTO {shot} eye={eye.position-estate.transform.position:F3} yaw={eye.eulerAngles.y:F2} pitch={Mathf.DeltaAngle(0,eye.eulerAngles.x):F2}");
                                yield return null;
                            }
                            if(next==target){arrived=true;break;}
                            last=Time.time;
                            next+=sign;continue;
                        }
                        float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
                        float err=Mathf.DeltaAngle(player.transform.eulerAngles.y,yaw);
                        float limit=205*Mathf.Min(.035f,Time.deltaTime);
                        float pitch=pass==0?4:13;
                        float speed=Mathf.Clamp(2*d.magnitude,.18f,.88f)*Mathf.Clamp01(1-Mathf.Abs(err)/56);
                        player.rideControls=new ValleyPlayer.Controls{
                            move=Vector2.up*speed,
                            look=new Vector2(Mathf.Clamp(err,-limit,limit)/2.14f,
                                Mathf.Clamp(player.LookElevation-pitch,-limit,limit)/2.07f)};
                        yield return null;
                    }
                    player.rideControls=default;
                    yield return null;
                    var end=player.transform.position;
                    float gap=end.y-(pass==0?site.zero.y:foot.y);
                    bool complete=arrived&&maxStep<.29f&&maxDelta<.58f&&Mathf.Abs(gap)<.24f&&walked>(outside?15:7.7f);
                    Debug.Log($"LOBBY WALK {label} direction={sign} next={next} target={target} at={end-estate.transform.position:F3} floorError={gap:F3} dist={walked:F2} step={maxStep:F3} max={maxDelta:F3} pass={complete}");
                    if(!complete)break;
                    done++;
                }
            }
            lobbyWalked=done==4;
            Debug.Log($"LOBBY ROUNDTRIPS completed={done}/4 pass={lobbyWalked}");
        }
    }
}
