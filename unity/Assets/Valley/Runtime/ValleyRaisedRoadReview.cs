using UnityEngine;
using System.Collections;

namespace ValleyCamcorder
{
    // --block-review --road-test tests the actual painted roads and their
    // production vehicles. --road-first limits the drive to one pass per kit.
    public sealed partial class ValleyTape
    {
        static readonly Vector3[] crossings={ // x, local z, travel on Z axis
            new Vector3(108f,122.94f,1),new Vector3(-64f,173.03f,1),new Vector3(108f,196f,1),new Vector3(165f,72f,1),new Vector3(112f,186f,0),new Vector3(66f,212f,1),new Vector3(-64f,136f,1),
            new Vector3(-82f,64f,1),new Vector3(-126f,156f,1),new Vector3(-158f,120f,0),new Vector3(-174f,51f,1),new Vector3(-26f,31f,0)
        };

        static bool AtRoad(ValleyQuarter site,int id,Vector3 offset,out Vector3 at){
            var crossing=crossings[id];
            var origin=site.transform.position+new Vector3(crossing.x,0,crossing.y)+offset;
            var floor=float.NegativeInfinity;
            at=origin;
            foreach(var h in Physics.RaycastAll(origin+Vector3.up*20,Vector3.down,44,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                if(h.normal.y<.8f||h.point.y<=floor||!h.collider.TryGetComponent<ValleySurface>(out var road)||road.bank!="asphalt")continue;
                at=h.point;
                floor=at.y;
            }
            return floor>float.NegativeInfinity;
        }

        bool SurveyRoad(ValleyQuarter site,int id){
            var axis=crossings[id].z==1?Vector3.forward:Vector3.left;
            var across=Vector3.Cross(Vector3.up,axis);
            int samples=0;
            float grade=0,rise=0;
            for(int k=-2;k<=2;k++){
                float last=0,first=0,crown=0;
                for(int i=-24;i<=24;i++){
                    if(!AtRoad(site,id,across*k*1.18f+axis*(i*.085f),out var p))continue;
                    samples++;
                    if(i==-24)first=p.y;
                    else grade=Mathf.Max(grade,Mathf.Abs(p.y-last)/.085f);
                    if(i==0)crown=p.y;
                    if(i==24)rise=Mathf.Max(rise,crown-(first+p.y)*.5f);
                    last=p.y;
                }
            }
            bool pass=samples==245&&grade<.18f&&rise>.076f&&rise<.17f;
            Debug.Log($"TABLE SURVEY id={id} hits={samples} slope={grade:F3} rise={rise:F3} pass={pass}");
            return pass;
        }

        IEnumerator CrossRoad(ValleyQuarter site,int id,int kitId,float angle,float direction,bool fast,string folder,float side=0){
            var axis=crossings[id].z==1?Vector3.forward:Vector3.left;
            var travel=Quaternion.Euler(0,angle,0)*axis*direction;
            var right=Vector3.Cross(Vector3.up,travel);
            bool cycle=kitId==3;
            float approach=fast?8.0f:4.5f;
            var shift=Vector3.Cross(Vector3.up,axis)*side;
            if(!AtRoad(site,id,shift,out var crest)||!AtRoad(site,id,shift-travel*approach,out var start)){
                Debug.LogError($"TABLE missing surface id={id} pass=False");yield break;
            }
            ValleyBicycle bike=null;
            ValleyHouseArmor car=null;
            player.rideControls=default;
            player.Warp(start+right*.55f,Quaternion.LookRotation(travel).eulerAngles.y);
            yield return null;
            try{
                if(cycle){
                    if(ValleyBicycle.Template&&player.RestartRide(start+Vector3.up*.051f,travel))bike=player.Bicycle;
                }else{
                    var kit=new HouseKit();
                    if(kitId==2)kit.ScoutSet(4);else kit.Preset(3,kitId==1);
                    car=ValleyHouseArmor.Spawn(player,start,travel,kit);
                }
                bool Ready()=>cycle?bike&&player.Bicycle==bike&&bike.Ready&&bike.CanRide&&!player.BicycleFall:
                    car&&player.Car==car&&car.HumanDriver&&car.MatchDriverReady;
                for(int t=0;t<190&&!Ready();t++)yield return null;
                if(!Ready()){Debug.LogError($"TABLE boarding kit={kitId} id={id} pass=False");yield break;}
                float Health(){
                    float sum=0;
                    if(!cycle)return car?car.Hull:0;
                    if(bike)foreach(var part in bike.parts)if(part&&!part.Detached)sum+=part.Health;
                    return sum;
                }
                var body=cycle?bike.transform:car.transform;
                float before=Health(),entry=0,slow=99,top=0,exit=0,along=-approach,drift=0,up=1;
                int rider=player.Health;
                bool shot=false;
                for(int frame=0;frame<230&&Ready()&&along<3.9f;frame++){
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up,run=fast};
                    yield return null;
                    if(!body)break;
                    var offset=body.position-crest;
                    along=Vector3.Dot(offset,travel);
                    float speed=cycle?bike.Speed:car.Speed;
                    top=Mathf.Max(top,speed);
                    if(along< -2)entry=speed;
                    else slow=Mathf.Min(slow,speed);
                    if(along>2)exit=speed;
                    drift=Mathf.Max(drift,Mathf.Abs(Vector3.Dot(offset,right)));
                    up=Mathf.Min(up,body.up.y);
                    if(!shot&&along>-.28f&&BattleRules.Has("--road-images")){
                        shot=true;yield return new WaitForEndOfFrame();
                        SaveIndexFrame(folder,$"Table-{id}-{kitId}",null);
                    }
                }
                player.rideControls=default;
                float lost=before-Health();
                bool pass=Ready()&&along>3.8f&&entry>1&&exit>1&&slow>.75f&&up>.75f&&
                    lost<.01f&&rider==player.Health&&drift<1.35f;
                if(pass)trafficScore++;
                Debug.Log($"TABLE DRIVE kit={kitId} id={id} angle={angle} sign={direction} side={side} fast={fast} at={along:F2} in={entry:F2} low={slow:F2} out={exit:F2} top={top:F2} up={up:F3} drift={drift:F2} damage={lost:F2} mounted={Ready()} pass={pass}");
            }finally{
                player.rideControls=default;
                if(car){
                    if(player.Car==car)car.Release();
                    car.gameObject.SetActive(false);Destroy(car.gameObject);
                }
                if(bike){
                    if(player.Bicycle==bike)player.ReviewTip();
                    player.fleet.Remove(bike);bike.gameObject.SetActive(false);Destroy(bike.gameObject);
                }
            }
            yield return null;
        }

        IEnumerator ReviewRoads(ValleyQuarter site,string folder){
            int verified=0;
            for(int i=0;i<crossings.Length;i++)if(SurveyRoad(site,i))verified++;
            float old=Time.captureDeltaTime;
            int tests=0;
            trafficScore=0;
            try{
                Time.captureDeltaTime=1f/30;
                foreach(var vehicle in new[]{3,1,0,2}){
                    tests++;yield return CrossRoad(site,0,vehicle,0,1,true,folder);
                    if(BattleRules.Has("--road-first"))continue;
                    float outer=vehicle==3?2.36f:1.75f;
                    tests++;yield return CrossRoad(site,1,vehicle,0,1,true,folder,outer);
                    tests++;yield return CrossRoad(site,6,vehicle,0,-1,true,folder,outer);
                    tests++;yield return CrossRoad(site,9,vehicle,0,-1,true,folder,-outer);
                    if(BattleRules.Has("--road-outer"))continue;
                    tests++;yield return CrossRoad(site,6,vehicle,-12,-1,false,folder);
                    tests++;yield return CrossRoad(site,4,vehicle,9,1,true,folder);
                }
            }finally{
                Time.captureDeltaTime=old;
                player.rideControls=default;
            }
            bool pass=verified==crossings.Length&&tests==trafficScore;
            Debug.Log($"TABLE TOTAL profiles={verified}/{crossings.Length} mounted={trafficScore}/{tests} pass={pass}");
            Application.Quit(pass?0:1);
        }
    }
}
