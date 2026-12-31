using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // --campaign 73 --impact-mix --traffic-review --traffic-trace
        // The strip, collision solids, shell prefabs and standing actor all
        // use the ordinary game. Only deployment and driver inputs are scripted.
        int trafficScore;
        void TrafficPhoto(Camera observer,DriveStrip lane,Vector3 focus,string folder,string name)
        {
            if(!observer)return;
            var side=Vector3.Cross(Vector3.up,lane.heading);
            var eye=focus+side*3.85f+Vector3.up*1.48f-lane.heading*.88f;
            observer.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus+Vector3.up*.61f-eye));
            observer.Render();
            SaveIndexFrame(folder,"Traffic-"+name,observer.targetTexture);
        }
        IEnumerator DriveAtWalker(DriveStrip lane,int vehicle,Camera observer,string folder)
        {
            bool cycle=vehicle==3;
            string id=vehicle==0?"Tyres":vehicle==1?"Tracks":vehicle==2?"Scout":"Bicycle";
            float station=vehicle==0?4.52f:vehicle==1?8.1f:6.9f;
            var mark=lane.start+lane.heading*station;
            if(!Physics.Raycast(mark+Vector3.up*1.8f,Vector3.down,out var hit,2.5f,
                    player.interactionMask,QueryTriggerInteraction.Ignore)||hit.normal.y<.94f){
                Debug.LogError($"TRAFFIC {id} no footing pass=False");yield break;
            }
            mark=hit.point;
            ValleyHouseArmor car=null;
            ValleyBicycle bike=null;
            ValleyCharacterDemo pedestrian=null;
            var end=new WaitForEndOfFrame();
            player.rideControls=default;
            player.Warp(lane.door,Quaternion.LookRotation(lane.heading).eulerAngles.y);
            yield return null;
            try{
                if(cycle){
                    if(ValleyBicycle.Template&&player.RestartRide(lane.start+Vector3.up*.051f,lane.heading))bike=player.Bicycle;
                }else{
                    var kit=new HouseKit();
                    if(vehicle==2)kit.ScoutSet(4);else kit.Preset(3,vehicle==1);
                    car=ValleyHouseArmor.Spawn(player,lane.start,lane.heading,kit);
                }
                bool Mounted()=>cycle?bike&&player.Bicycle==bike:car&&player.Car==car&&car.HumanDriver;
                bool Ready()=>Mounted()&&(cycle?bike.Ready:car.MatchDriverReady);
                for(int t=0;t<190&&!Ready();t++)yield return null;
                if(!Ready()){Debug.LogError($"TRAFFIC {id} boarding pass=False");yield break;}
                pedestrian=player.Facilities.CreateAnimationDemo();
                pedestrian.BeginPatrol(mark,!player.StrategicView.HomeRabbit,player.transform,1);
                pedestrian.enabled=false;
                pedestrian.Figure.rotation=Quaternion.LookRotation(-lane.heading);
                Physics.SyncTransforms();
                int before=pedestrian.Health;
                bool hostile=player.CanHit(null,pedestrian);
                float speed=0,peak=0,distance=0;
                var origin=cycle?bike.transform.position:car.transform.position;
                for(int frame=0;frame<165&&Ready()&&pedestrian.Health==before;frame++){
                    speed=cycle?bike.Speed:car.Speed;
                    peak=Mathf.Max(speed,peak);
                    int key=vehicle==0&&speed>=3.54f?0:1;
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up*key,run=vehicle!=0};
                    yield return null;
                    var p=cycle?bike.transform.position:car.transform.position;
                    distance=Vector3.Dot(p-origin,lane.heading);
                    if(distance>station+1.0f)break;
                }
                player.rideControls=default;
                int after=pedestrian.Health;
                bool fell=pedestrian.Fallen;
                bool expected=vehicle==0?after>0&&after<before:vehicle==3?after<before:after==0;
                bool pass=hostile&&before>0&&expected&&fell&&peak>2.55f&&distance>1;
                Debug.Log($"TRAFFIC CONTACT id={id} hostile={hostile} travelled={distance:F3} station={station:F2} entry={speed:F2} peak={peak:F2} before={before} after={after} fall={fell} pass={pass}");
                if(pass)trafficScore++;
                yield return end;
                TrafficPhoto(observer,lane,mark,folder,id+"-Contact");
                for(int f=0;f<6;f++)yield return null;
                yield return end;
                TrafficPhoto(observer,lane,mark+lane.heading,folder,id+"-Fall");
            }finally{
                player.rideControls=default;
                if(pedestrian){pedestrian.gameObject.SetActive(false);Destroy(pedestrian.gameObject);}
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

        IEnumerator DriverRepairs(DriveStrip lane,bool scout,Camera observer,string folder)
        {
            string label=scout?"Scout":"House";
            var pilot=player.Facilities.CreateAnimationDemo();
            pilot.BeginPatrol(lane.door,player.StrategicView.HomeRabbit,player.transform,1);
            pilot.enabled=false;pilot.ArmForMatch();pilot.Dispatch(lane.door,1);
            var kit=new HouseKit();
            if(scout)kit.ScoutSet(4);else kit.Preset(3);
            var car=ValleyHouseArmor.Spawn(player,lane.start,lane.heading,kit,pilot);
            try{
                for(int t=0;t<180&&car&&pilot.armor==car&&!car.MatchDriverReady;t++){
                    pilot.AdvancePatrol(Time.deltaTime);
                    yield return null;
                }
                if(!car||!car.DrivesMatchVehicle(pilot)){
                    Debug.LogError($"TRAFFIC SERVICE kind={label} no driver pass=False");yield break;
                }
                // Use the common damage/interrupt path. The pilot must choose
                // service, survive the lockout and keep the tool engaged.
                car.Damage(78);
                float initial=car.Hull,start=Time.time,first=-1,changed=-1,previous=initial;
                bool stable=true;
                for(int t=0;t<455&&car&&pilot.armor==car&&pilot.Health>0;t++){
                    pilot.AdvancePatrol(Time.deltaTime);
                    yield return null;
                    if(!car)break;
                    if(car.Repairing&&first<0)first=Time.time-start;
                    if(car.Hull>initial&&changed<0)changed=Time.time-start;
                    stable&=car.Hull+.001f>=previous;
                    previous=car.Hull;
                    if(car.Hull>=100&&!car.Repairing)break;
                }
                bool pass=car&&car.DrivesMatchVehicle(pilot)&&initial<=25&&first>=1.78f&&changed-first>=.53f&&
                          stable&&car.Hull>=100&&!car.Repairing;
                Debug.Log($"TRAFFIC SERVICE kind={label} from={initial:F1} to={previous:F1} activeAfter={first:F2} changeAfter={changed:F2} monotone={stable} pass={pass}");
                if(pass)trafficScore++;
                if(car){
                    yield return new WaitForEndOfFrame();
                    TrafficPhoto(observer,lane,car.transform.position,folder,label+"-Service");
                }
            }finally{
                if(car){
                    if(pilot&&pilot.armor==car)car.RetireCrew(pilot);
                    car.gameObject.SetActive(false);Destroy(car.gameObject);
                }
                if(pilot){pilot.gameObject.SetActive(false);Destroy(pilot.gameObject);}
            }
            yield return null;
        }

        // Test-only, unrendered contact jig. The asphalt, slope, rider,
        // suspension, pedals and damage model are the ordinary game paths.
        IEnumerator RideKerb(DriveStrip lane)
        {
            const float station=4.40f,depth=2.1f,rise=.10f;
            var p=lane.start+lane.heading*station;
            if(!Physics.Raycast(p+Vector3.up*1.2f,Vector3.down,out var floor,2,
                player.interactionMask,QueryTriggerInteraction.Ignore)||floor.normal.y<.94f){
                Debug.LogError("TRAFFIC KERB no footing pass=False");yield break;
            }
            var up=floor.normal;
            var axis=Vector3.ProjectOnPlane(lane.heading,up).normalized;
            var across=Vector3.Cross(up,axis);
            var centre=floor.point;
            // Check both edges and measure the actual step above the bridge.
            float Lip(float offset){
                var foot=centre+axis*offset;
                return Physics.Raycast(foot+up*.55f,-up,out var h,.85f,
                    player.interactionMask,QueryTriggerInteraction.Ignore)?
                    Vector3.Dot(foot-h.point,up)+rise:-1;
            }
            float entry=Lip(-depth*.5f),exit=Lip(depth*.5f);
            if(Mathf.Abs(entry-rise)>.008f||Mathf.Abs(exit-rise)>.008f){
                Debug.LogError($"TRAFFIC KERB nonplanar entry={entry:F3} exit={exit:F3} pass=False");yield break;
            }
            player.rideControls=default;
            player.Warp(lane.door,Quaternion.LookRotation(lane.heading).eulerAngles.y);
            yield return null;
            var lip=new GameObject("Traffic review / 100 mm test contact").AddComponent<BoxCollider>();
            lip.size=new Vector3(1.58f,rise+.04f,depth);
            lip.transform.SetPositionAndRotation(centre+up*((rise-.04f)*.5f),Quaternion.LookRotation(axis,up));
            Physics.SyncTransforms();
            ValleyBicycle bike=null;
            try{
                if(ValleyBicycle.Template&&player.RestartRide(lane.start+Vector3.up*.051f,lane.heading))bike=player.Bicycle;
                for(int t=0;t<190&&bike&&player.Bicycle==bike&&!bike.Ready;t++)yield return null;
                if(!bike||player.Bicycle!=bike||!bike.Ready||!bike.CanRide){
                    Debug.LogError("TRAFFIC KERB boarding pass=False");yield break;
                }
                var parts=new[]{bike.Part("front_rim"),bike.Part("rear_rim"),bike.Part("front_tire"),
                                bike.Part("rear_tire"),bike.Part("frame")};
                var initial=new float[parts.Length];
                for(int k=0;k<parts.Length;k++)initial[k]=parts[k].Health;
                int prior=bike.SmallSteps,contact=0,front=0,rear=0;
                float along=-station,approach=0,departure=0,drift=0,roll=0;
                for(int frame=0;frame<210&&bike&&player.Bicycle==bike&&bike.Ready&&bike.CanRide;frame++){
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up,run=true};
                    yield return null;
                    if(!bike)break;
                    var delta=bike.Body.position-centre;
                    along=Vector3.Dot(delta,axis);
                    if(along<-depth*.5f-.38f)approach=bike.Speed;
                    if(along>depth*.5f+.38f)departure=bike.Speed;
                    drift=Mathf.Max(drift,Mathf.Abs(Vector3.Dot(delta,across)));
                    roll=Mathf.Max(roll,Mathf.Abs(Vector3.Dot(bike.transform.up,across)));
                    for(int k=0;k<2;k++){
                        if(!bike.wheels[k].GetGroundHit(out var wheel)||wheel.collider!=lip)continue;
                        contact|=1<<k;
                        if(k==0)front++;else rear++;
                    }
                    if(along>depth*.5f+1.85f)break;
                }
                player.rideControls=default;
                bool upright=bike&&player.Bicycle==bike&&bike.CanRide&&bike.Ready&&!bike.Dismounting&&
                             !player.BicycleFall&&Vector3.Dot(bike.transform.up,up)>.82f;
                float lost=0;
                for(int k=0;k<parts.Length;k++){
                    float left=parts[k]&&!parts[k].Detached?parts[k].Health:0;
                    lost+=Mathf.Max(0,initial[k]-left);
                    Debug.Log($"TRAFFIC KERB PART index={k} before={initial[k]:F2} after={left:F2}");
                }
                int soft=bike?bike.SmallSteps-prior:0;
                bool pass=contact!=0&&approach>=2.55f&&departure>1&&along>depth*.5f+1.85f&&
                          drift<.5f&&upright&&lost<.001f;
                Debug.Log($"TRAFFIC KERB entry={entry:F3} exit={exit:F3} in={approach:F2} out={departure:F2} beyond={along-depth*.5f:F2} front={front} rear={rear} soft={soft} drift={drift:F3} rollSin={roll:F3} damage={lost:F3} mounted={upright} pass={pass}");
                if(pass)trafficScore++;
            }finally{
                player.rideControls=default;
                lip.enabled=false;Destroy(lip.gameObject);
                if(bike){
                    if(player.Bicycle==bike)player.ReviewTip();
                    player.fleet.Remove(bike);bike.gameObject.SetActive(false);Destroy(bike.gameObject);
                }
            }
            yield return null;
        }

        IEnumerator ReviewTraffic(string folder)
        {
            var lane=new DriveStrip();
            if(player.Car||player.Bicycle||!player.rideTest||!FindDriveStrip(lane)){
                Debug.LogError("TRAFFIC no clear bridge pass=False");Application.Quit(1);yield break;
            }
            if(BattleRules.Has("--traffic-armor")){yield return ReviewArmor(lane,folder);yield break;}
            float old=Time.captureDeltaTime;
            Camera observer=null;
            RenderTexture texture=null;
            bool stepOnly=BattleRules.Has("--traffic-kerb-only");
            bool step=stepOnly||BattleRules.Has("--traffic-kerb");
            int expected=(stepOnly?0:6)+(step?1:0);
            trafficScore=0;
            try{
                Time.captureDeltaTime=1f/30;
                if(!stepOnly&&!BattleRules.Has("--traffic-quiet")){
                    observer=new GameObject("Road contact observer").AddComponent<Camera>();
                    observer.enabled=false;observer.CopyFrom(player.view);observer.enabled=false;
                    observer.rect=new Rect(0,0,1,1);observer.fieldOfView=54;observer.nearClipPlane=.035f;
                    observer.targetTexture=texture=RenderTexture.GetTemporary(1024,768,24);
                    observer.ResetWorldToCameraMatrix();observer.ResetProjectionMatrix();observer.ResetCullingMatrix();
                }
                if(!stepOnly){
                    for(int i=0;i<2;i++)yield return DriverRepairs(lane,i!=0,observer,folder);
                    for(int i=0;i<3;i++)yield return DriveAtWalker(lane,i,observer,folder);
                }
                if(step)yield return RideKerb(lane);
                // A serious bicycle collision can throw the rider. Keep it last.
                if(!stepOnly)yield return DriveAtWalker(lane,3,observer,folder);
            }finally{
                Time.captureDeltaTime=old;player.rideControls=default;
                if(observer){observer.targetTexture=null;Destroy(observer.gameObject);}
                if(texture)RenderTexture.ReleaseTemporary(texture);
            }
            Debug.Log($"TRAFFIC TOTAL {trafficScore}/{expected} pass={trafficScore==expected}");
            Application.Quit(trafficScore==expected?0:1);
        }
    }
}
