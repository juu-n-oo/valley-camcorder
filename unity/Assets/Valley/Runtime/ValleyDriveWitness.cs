using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    // Runs only for the microphone-distance phase. The regular vehicle
    // controller and listener still own all sound, attenuation and timing.
    [DefaultExecutionOrder(450)]
    internal sealed class ValleyDriveWitness : MonoBehaviour
    {
        internal Transform vehicle;
        internal float range;
        // Set the physical listener both before the engine's LateUpdate
        // distance gate and after the normal chase camera has solved.
        void Update()=>Locate();
        void LateUpdate()=>Locate();
        void Locate(){
            if(!vehicle)return;
            Vector3 direction=new Vector3(-.22f,.12f,.95f).normalized;
            transform.SetPositionAndRotation(vehicle.position-direction*range,Quaternion.LookRotation(direction));
        }
    }
    internal sealed partial class ValleyRiffles
    {
        internal Vector3[] DrivingBar(int index)=>routes[index];
    }
    internal sealed partial class ValleyHouseArmor
    {
        internal readonly struct WheelRead{
            internal readonly AudioSource caseLoop,shaft,mesh,cabin,road,texture,previous,chip;
            internal readonly int patches,lead,checks,mask,hits,stone,sand,variants;
            internal readonly float load,turn;
            internal WheelRead(ValleyHouseArmor car){
                caseLoop=car.idleVoice;shaft=car.motor;mesh=car.gearSound;cabin=car.roadVoice;
                road=car.circulation;texture=car.currentBed;previous=car.oldBed;chip=car.chipVoice;
                patches=car.contactBanks;lead=car.rollingOn;checks=car.roadSamples;mask=car.surveyMask;
                hits=car.grainTotal;stone=car.rockTotal;sand=car.sandTotal;variants=car.grainsSeen;
                load=car.rollInput;turn=car.effort;
            }
            static bool Playing(AudioSource a)=>a&&a.isPlaying;
            internal bool Silent=>!Playing(caseLoop)&&!Playing(shaft)&&!Playing(mesh)&&!Playing(cabin)&&
                  !Playing(road)&&!Playing(texture)&&!Playing(previous)&&!Playing(chip);
            internal bool Active=>Playing(shaft)&&Playing(road)&&Playing(texture)&&
                road.volume>.001f&&texture.volume>.001f&&road.clip&&texture.clip;
            internal bool Zones(float d)=>Playing(shaft)==(d<53)&&Playing(caseLoop)==(d<34)&&
                 Playing(mesh)==(d<31)&&Playing(road)==(d<25)&&Playing(texture)==(d<25)&&
                 !Playing(cabin)&&(d<17||!Playing(chip));
        }
    }
    public sealed partial class ValleyTape
    {
        sealed class DriveStrip {
            internal Vector3 start,heading,door;
            internal bool gravel;
            internal string Road=>gravel?"Bar":"Bridge";
        }

        bool FindDriveStrip(DriveStrip lane){
            var map=player.world.Map;
            bool Try(Vector3 center,Vector3 forward){
                var side=Vector3.Cross(Vector3.up,forward);
                var from=center-forward*4.25f;
                if(!map.Walkable(center)||!map.Walkable(from)||!map.Walkable(from+forward*10.3f))return false;
                bool Survey(Vector3 at,out RaycastHit hit){
                    if(!Physics.Raycast(at+Vector3.up*2.05f,Vector3.down,out hit,3.35f,player.interactionMask,QueryTriggerInteraction.Ignore)
                        ||hit.normal.y<.948f)return false;
                    return ValleyHouseArmor.CheckWheelBank(player,hit)==(lane.gravel?8:3);
                }
                if(!Survey(from,out var home)||!Survey(from-side*1.00f-forward*.33f,out var shoe))return false;
                for(int j=-1;j<=10;j++){
                    var at=from+forward*j;
                    for(int s=-1;s<=1;s+=2){
                        if(!Survey(at+side*(s*.54f),out var g)||Mathf.Abs(g.point.y-home.point.y)>.175f)return false;
                    }
                }
                if(Physics.CheckBox(home.point+forward*4.5f+Vector3.up*1.15f,new(.68f,.9f,5.78f),
                    Quaternion.LookRotation(forward),player.interactionMask,QueryTriggerInteraction.Ignore))return false;
                lane.start=home.point;lane.door=shoe.point;lane.heading=forward;
                return true;
            }
            if(!lane.gravel){
                foreach(var b in map.boxes){
                    if(b.bank!="asphalt"||b.size[0]<20||b.size[2]<2.8f)continue;
                    var axis=ValleyManifest.Turn(b.yaw)*Vector3.right;
                    var at=ValleyManifest.Point(b.at)+Vector3.up*b.size[1]*.5f;
                    for(int i=-1;i<=1;i++)for(int side=-1;side<=1;side+=2)
                        if(Try(at+axis*(i*10),axis*side))return true;
                }
                return false;
            }
            if(map.riffles==null)return false;
            for(int side=1;side>=0;side--){
                var path=map.riffles.DrivingBar(side);
                for(int j=51;j<path.Length-21;j+=11){
                    var p=path[j];var a=path[j+3]-path[j-3];
                    var axis=new Vector3(a.x,0,a.y).normalized;
                    var center=new Vector3(p.x,side==1?0:-1.38f,p.y);
                    var across=Vector3.Cross(Vector3.up,axis)*p.z;
                    for(int k=0;k<6;k++){
                        float offset=(k%2==0?1:-1)*(.68f-.105f*(k/2));
                        if(Try(center+across*offset,axis))return true;
                    }
                }
            }
            return false;
        }

        bool distancePassed;
        IEnumerator ReviewRoadDistance(ValleyHouseArmor car,ValleyMixTap tap,string folder){
            var observer=player.view.gameObject.AddComponent<ValleyDriveWitness>();
            bool ok=true;
            var end=new WaitForEndOfFrame();
            var path=Path.Combine(folder,"Vehicle-Range.wav");
            try{
                // Hold identical rotor current for the range comparison only.
                // No input, sound gain or source position changes between ears.
                car.ReviewDrive=true;
                car.DrumSpeed(5,.93f,0);
                player.GetComponent<ValleyYunmi>().ThirdPerson=true;
                observer.vehicle=car.transform;
                observer.range=4;
                yield return new WaitForSeconds(.95f);
                tap.StartTap(10);
                float first=-1,last=-1;
                var samples=new float[2048];
                float[] ranges={4,19,28,32,37,44,49,55,6};
                var takes=new WandEvent[ranges.Length];
                for(int index=0;index<ranges.Length;index++){
                    float d=ranges[index];
                    var recorded=takes[index]=new WandEvent("shaft");
                    observer.range=d;
                    yield return new WaitForSeconds(.27f);yield return end;
                    var reading=new ValleyHouseArmor.WheelRead(car);
                    float distance=Vector3.Distance(player.sound.Ear,car.transform.position);
                    float gain=reading.shaft.volume;
                    if(first<0)first=gain;
                    var curve=reading.shaft.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
                    float envelope=curve==null?-1:curve.Evaluate(Mathf.Min(1,d/53));
                    bool inOrder=d==6||last<0||last>=envelope;
                    bool steady=d<53?Mathf.Abs(first-gain)<.006f:gain<.0001f;
                    float measured=0;
                    for(int j=0;j<5;j++){
                        yield return null;yield return end;
                        if(!reading.shaft.isPlaying||reading.shaft.isVirtual)continue;
                        recorded.Observe(reading.shaft,tap.Seconds,samples);
                        double energy=0;
                        foreach(float x in samples)energy+=x*x;
                        measured=Mathf.Max(measured,Mathf.Sqrt((float)(energy/samples.Length)));
                    }
                    bool distanceOK=Mathf.Abs(distance-d)<.05f&&reading.Zones(d)&&steady&&inOrder&&envelope>=0&&
                        (d<53||reading.Silent)&&(d>12||measured>.00005f);
                    float priorCurve=envelope*Mathf.InverseLerp(53,41,d);
                    Debug.Log($"ROAD RANGE second={tap.Seconds:F3} distance={distance:F2} shaftGain={gain:F5} curve={envelope:F5} predicted195={priorCurve:F5} sampleRms={measured:F6} live={reading.shaft.isPlaying} zones={reading.Zones(d)} pass={distanceOK}");
                    ok&=distanceOK;last=envelope;
                }
                tap.Flush(path);
                ok&=tap.HasSignal();
                // The emitter is only a reference. Check the final listener
                // mix after spatial attenuation, with ambience still enabled.
                var audio=ReadWandCapture(path,out int rate);
                for(int i=0;i<ranges.Length;i++){
                    float d=ranges[i];
                    var take=takes[i];
                    bool matched=take.Compare(audio,rate);
                    bool required=d<=6;
                    if(required&&!matched||d>=53&&take.reads>0)ok=false;
                    Debug.Log($"ROAD EAR distance={d:F1} samples={take.reads} sourceRms={take.peak:F6} listenerMatch={take.match:F3} componentRms={take.componentRms:F6} detected={matched} near={required}");
                }
            }finally{
                observer.vehicle=null;Destroy(observer);
                car.ReviewDrive=false;
            }
            distancePassed=ok;
        }

        IEnumerator ReviewRoadContact(ValleyHouseArmor entered,string folder){
            var avatar=player.GetComponent<ValleyYunmi>();
            bool chase=avatar.ThirdPerson;
            entered.Release();entered.gameObject.SetActive(false);Destroy(entered.gameObject);
            yield return null;
            var tap=player.view.gameObject.AddComponent<ValleyMixTap>();
            bool extend=BattleRules.Has("--drive-range");
            var end=new WaitForEndOfFrame();
            int passed=0,expected=4;
            distancePassed=!extend;
            try{
                using var sheet=new StreamWriter(Path.Combine(folder,"RoadContact.csv"),false);
                sheet.WriteLine("run,game_s,audio_s,throttle,travel_m,speed_m_s,ground,patches,rpm,effort,torque,roll_pitch,roll_volume,surface_volume,grains,stone,sand");
                for(int laneId=0;laneId<2;laneId++){
                    var lane=new DriveStrip{gravel=laneId==1};
                    if(!FindDriveStrip(lane)){
                        Debug.LogError($"ROAD SITE {lane.Road} no unoccupied measured span pass=False");continue;
                    }
                    Debug.Log($"ROAD SITE {lane.Road} start={lane.start:F3} axis={lane.heading:F4}");
                    for(int t=0;t<2;t++){
                        bool track=t!=0;
                        var label=lane.Road+(track?"-Track":"-Tyre");
                        var kit=new HouseKit();kit.Preset(3,track);
                        player.rideControls=default;
                        player.Warp(lane.door,Quaternion.LookRotation(lane.heading).eulerAngles.y);
                        yield return null;
                        var car=ValleyHouseArmor.Spawn(player,lane.start,lane.heading,kit);
                        try{
                            avatar.ThirdPerson=false;
                            for(int k=0;k<440&&car&&!car.Ready;k++)yield return null;
                            if(!car||!car.Ready||car.ReviewDrive||!car.HumanDriver||player.Car!=car){
                                Debug.LogError($"ROAD {label} driver unavailable pass=False");continue;
                            }
                            yield return end;
                            SaveIndexFrame(folder,label+"-Start",null);
                            string file=Path.Combine(folder,label+".wav");
                            var belt=new WandEvent("rolling");var bed=new WandEvent("texture");var grain=new WandEvent("chip");
                            var scratch=new float[2048];
                            tap.StartTap(8);
                            float start=Time.time,top=0,fast=0,coast=1,slowPitch=9,highPitch=0;
                            float toBrake=0;
                            int stage=0,loaded=0,frames=0,halts=0;
                            bool variants=true;
                            while(car&&player.Car==car&&Time.time-start<6){
                                if(stage==0&&car.Speed>4.42f){stage=1;toBrake=Time.time+.37f;}
                                if(stage==1&&Time.time>=toBrake)stage=2;
                                if(stage==2&&car.Speed>5.08f)stage=3;
                                if(stage==3&&car.Speed<.005f)break;
                                int gas=stage==0||stage==2?1:0;
                                player.rideControls=new ValleyPlayer.Controls{move=new Vector2(0,gas)};
                                yield return null;yield return end;
                                if(!car||player.Car!=car)break;
                                var a=new ValleyHouseArmor.WheelRead(car);
                                float v=car.Speed,travel=Vector3.Dot(car.transform.position-lane.start,lane.heading);
                                top=Mathf.Max(top,v);
                                frames++;
                                if(gas>0&&v<.005f)halts++;
                                if(!a.Active)continue;
                                loaded++;
                                variants&=a.road.clip.name==(track?"Treads":"Rubber")&&
                                        a.texture.clip.name==(lane.gravel?"Drift":"Paving");
                                float sec=tap.Seconds;
                                belt.Observe(a.road,sec,scratch);bed.Observe(a.texture,sec,scratch);grain.Observe(a.chip,sec,scratch);
                                if(v>2.6f&&v<4.31f){
                                    if(gas>0)fast=Mathf.Max(fast,a.turn);
                                    else coast=Mathf.Min(coast,a.turn);
                                }
                                if(v>0&&v<1.88f)slowPitch=Mathf.Min(slowPitch,a.road.pitch);
                                if(v>4.15f)highPitch=Mathf.Max(highPitch,a.road.pitch);
                                sheet.WriteLine(System.FormattableString.Invariant($"{label},{Time.time-start:F4},{sec:F4},{gas},{travel:F4},{v:F4},{a.lead},{a.patches:X4},{a.shaft.pitch:F5},{a.turn:F4},{a.load:F4},{a.road.pitch:F4},{a.road.volume:F4},{a.texture.volume:F4},{a.hits},{a.stone},{a.sand}"));
                            }
                            player.rideControls=default;
                            if(!car||player.Car!=car){Debug.LogError($"ROAD {label} lost wheel control pass=False");continue;}
                            yield return new WaitForSeconds(.36f);yield return end;
                            var after=new ValleyHouseArmor.WheelRead(car);
                            float moved=Vector3.Dot(car.transform.position-lane.start,lane.heading);
                            tap.Flush(file);
                            bool mixed=tap.HasSignal();
                            var pcm=ReadWandCapture(file,out int rate);
                            bool heardRoll=belt.Compare(pcm,rate);
                            bool heardTexture=bed.Compare(pcm,rate);
                            bool heardChip=grain.Compare(pcm,rate);
                            bool loadedOK=loaded>10&&after.checks>5&&variants&&
                                 (after.mask&(1<<(lane.gravel?8:3)))!=0&&
                                 (!lane.gravel||after.stone>0&&after.sand>0&&heardChip);
                            bool rateOK=fast>coast+.12f&&highPitch>slowPitch+.14f;
                            bool ok=stage==3&&Mathf.Abs(car.Speed)<.01f&&top>5&&moved>4&&halts==0&&
                                loadedOK&&rateOK&&mixed&&heardRoll&&heardTexture;
                            Debug.Log($"ROAD {label} frames={frames} moved={moved:F3} peak={top:F2} halts={halts} loaded={loaded} reads={after.checks} mask={after.mask:X} banks={variants} torque={fast:F2}/{coast:F2} pitch={slowPitch:F3}/{highPitch:F3} grains={after.hits} stone={after.stone} sand={after.sand} variants={after.variants:X3} sourceRms={belt.peak:F4}/{bed.peak:F4}/{grain.peak:F4} listenerMatch={belt.match:F3}/{bed.match:F3}/{grain.match:F3} heard={heardRoll}/{heardTexture}/{heardChip} pass={ok}");
                            avatar.ThirdPerson=true;
                            yield return null;yield return end;
                            SaveIndexFrame(folder,label+"-Stop",null);
                            if(!lane.gravel&&track&&extend)yield return ReviewRoadDistance(car,tap,folder);
                            sheet.Flush();
                            car.Release();yield return null;yield return end;
                            bool silent=new ValleyHouseArmor.WheelRead(car).Silent;
                            Debug.Log($"ROAD PARK {label} silent={silent}");
                            if(ok&&silent)passed++;
                        }finally{
                            player.rideControls=default;
                            if(car){
                                if(player.Car==car)car.Release();
                                car.gameObject.SetActive(false);Destroy(car.gameObject);
                            }
                        }
                        yield return null;
                    }
                }
            }finally{
                avatar.ThirdPerson=chase;Destroy(tap);
            }
            bool result=passed==expected&&distancePassed;
            Debug.Log($"ROAD TOTAL {passed}/{expected} distance={distancePassed} pass={result}");
            Application.Quit(result?0:1);
        }
    }
}
