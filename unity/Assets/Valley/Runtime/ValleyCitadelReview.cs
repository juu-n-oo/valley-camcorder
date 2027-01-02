using System;
using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        // Record the dispatch itself, including a wreck replaced between
        // frames. The live pool check below also covers abandoned vehicles.
        int summitMotors,summitBikes,summitScouts,summitWheels,summitPeak;
        bool summitReview;
        int[] summitByTeam;
        void SummitMotor(ValleyHouseArmor vehicle,int team){
            if(!summitReview)return;
            summitMotors++;
            if(team>=0&&team<summitByTeam.Length)summitByTeam[team]++;
            if(vehicle.Scout)summitScouts++;
            else if(!vehicle.RunsOnTracks)summitWheels++;
        }
        internal bool SummitFleetResult(){
            if(!summitReview)return false;
            bool legal=ValleyBlock.TrackOnly&&ValleyCitadel.Live&&
                summitBikes+summitWheels+summitScouts==0&&wheelPool.Count==0&&!player.Bicycle;
            foreach(var h in motorPool.Keys)
                if(h&&(h.Scout||!h.RunsOnTracks))legal=false;
            Debug.Log($"SUMMIT FLEET orders={summitMotors} byTeam={string.Join(",",summitByTeam)} peak={summitPeak} bikes={summitBikes} scouts={summitScouts} wheels={summitWheels} pass={legal}");
            return legal;
        }

        static readonly (string name,float x,float z,float dx,float dz)[] SummitDoors={
            ("South",19,-157,-.196f,-.981f),
            ("West",-47,15,-.646f,-.763f),
            ("East",94,55,.921f,.392f)
        };

        // Compare the generated survey against the imported colliders on
        // three strips through each opening, not just the approach nodes.
        static bool SummitPassages(){
            Physics.SyncTransforms();
            var site=ValleyCitadel.Site.transform;
            int clear=0,count=0;
            float worst=0;
            void Gate(float x,float z,float dx,float dz){
                for(int lane=-1;lane<=1;lane++)
                    for(int j=-8;j<=32;j++){
                        float t=j*.5f;
                        Vector3 p=site.position+new Vector3(x+dx*t+dz*lane,0,z+dz*t-dx*lane);
                        p.y=ValleyCitadel.HeightAt(p.x,p.z);
                        count++;
                        if(!Physics.Raycast(p+Vector3.up*4,Vector3.down,out var hit,8,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                        float gap=Mathf.Abs(hit.point.y-p.y);
                        worst=Mathf.Max(worst,gap);
                        if(gap<=.03f&&hit.normal.y>.88f&&hit.transform.IsChildOf(site))clear++;
                        else if(count-clear<=3)Debug.LogWarning($"SUMMIT GATE at={p:F2} object={hit.transform.name} y={hit.point.y:F2} up={hit.normal.y:F2}");
                    }
            }
            foreach(var gate in SummitDoors)Gate(gate.x,gate.z,gate.dx,gate.dz);
            Debug.Log($"SUMMIT GATES clear={clear}/{count} maxDifference={worst:F4} pass={clear==count}");
            return count==369&&clear==count;
        }

        // Development-only assertions in the normal match selection flow.
        // Do not mock the layout, equipment quotes or the transition to play.
        internal bool CheckSummit(string home)
        {
            if(!ValleyCitadel.Live||!ValleyBlock.TrackOnly||ValleyQuarter.Live||sites==null)return false;
            summitReview=true;
            summitMotors=summitBikes=summitScouts=summitWheels=summitPeak=0;
            summitByTeam=new int[sides.Length];
            int before=player.CombatScore;
            var standby=selected;
            var wheeled=new HouseKit();
            wheeled.Preset(2,false);
            var scout=new HouseKit();
            scout.ScoutSet(3);
            bool rule=!Rules.HasBikes&&!Rules.PreferScout(0,0)&&Rules.PreferTracks(0,0)&&
                !ValleyBlock.Allows(wheeled)&&!ValleyBlock.Allows(scout)&&ValleyBlock.Allows(ArmorProfile);
            bool denied=!SelectDeployment(home,"bike")&&!SelectDeployment(home,"scout")&&
                !SelectDeployment(home,"car",wheeled)&&!SelectDeployment(home,"car",scout)&&
                player.CombatScore==before&&selected==standby&&stage==Stage.Selecting;
            bool result=rule&&denied;
            int places=0;
            float maxError=0;
            foreach(var pin in layout.points){
                var at=layout.World(pin.pixel);
                var site=Array.Find(sites,s=>s.label==pin.id);
                bool fit=site!=null&&site.available&&ValleyCitadel.Spawnable(at)&&ValleyCitadel.Spawnable(at,true);
                bool pad=FindGround(at,true,out var physical);
                float error=pad?Mathf.Abs(physical.y-at.y):float.PositiveInfinity;
                maxError=Mathf.Max(error,maxError);
                bool noWheel=!EquipmentAllowed(pin.id,1)&&!EquipmentAllowed(pin.id,3)&&DepotLimit(pin.id,false)==0;
                if(!fit||!pad||!noWheel||error>.028f)Debug.LogWarning($"SUMMIT issue={pin.id} at={at:F2} routes={fit} surface={pad} offset={error:F3} block={noWheel}");
                result&=fit&&pad&&noWheel&&error<=.028f;
                places++;
            }
            result&=places==9;
            if(BattleRules.Has("--summit-gates"))result&=SummitPassages();
            Debug.Log($"SUMMIT RULES hq={home} sites={places} trackOnly={rule} badOrdersDenied={denied} maxGradeError={maxError:F4} pass={result}");
            return result;
        }

        // Opt-in checks use the actual listener and the source imported into
        // the Windows player. In particular, an active view isn't proof of
        // being on the ground (the same view is used at the helm).
        AudioSource Meadow=>player.world.GetComponent<ValleySummerAmbience>()?.RidgeChorus;
        internal bool CheckChorus(bool audible,string stage){
            if(!BattleRules.Has("--ridge-review")&&!BattleRules.Has("--ridge-take"))return true;
            var s=Meadow;
            bool valid=s&&s.clip&&s.clip.channels==2&&s.clip.samples==21*s.clip.frequency&&s.loop;
            bool present=s&&s.isActiveAndEnabled&&s.isPlaying&&s.volume>0;
            bool pass=(!ValleyCitadel.Live||valid)&&(audible?present&&!s.isVirtual:!present);
            Debug.Log($"RIDGE AUDIO stage={stage} pass={pass} summit={ValleyCitadel.Live} expected={audible} playing={present} volume={(s?s.volume:0):F4} cabin={(player.Car?player.Car.ClosedCabinMix:player.sound.cabinWeight):F2} virtual={(s&&s.isVirtual)}");
            return pass;
        }

        internal bool ChorusPassed{get;private set;}
        internal IEnumerator HearRidge(string folder){
            ChorusPassed=false;
            yield return new WaitForSecondsRealtime(1.5f);
            var ear=player.view.GetComponent<AudioListener>();
            if(!CheckChorus(true,"foot")||!ear||!ear.isActiveAndEnabled)yield break;
            var s=Meadow;
            var tap=player.view.gameObject.AddComponent<ValleyMixTap>();
            try{
                tap.StartTap(24);
                int wraps=0,interruptions=0,prior=s.timeSamples;
                float until=Time.realtimeSinceStartup+28;
                while(tap.Seconds<23&&Time.realtimeSinceStartup<until){
                    yield return null;
                    int at=s.timeSamples;
                    if(prior-at>s.clip.samples/2)wraps++;
                    if(!s.isPlaying||s.isVirtual||s.volume<=0)interruptions++;
                    prior=at;
                }
                tap.Flush(System.IO.Path.Combine(folder,"MeadowMix.wav"));
                ChorusPassed=tap.HasSignal()&&tap.Seconds>=23&&wraps>=1&&interruptions==0;
                Debug.Log($"RIDGE MIX pass={ChorusPassed} wraps={wraps} gaps={interruptions} seconds={tap.Seconds:F3} source={s.clip.frequency} channels={s.clip.channels} end={s.timeSamples} gain={s.volume:F4}");
            }finally{Destroy(tap);}
        }

        internal bool CheckSummitLive(string initial)
        {
            bool requested=initial=="car";
            bool valid=ValleyCitadel.Live&&MatchLive&&!Active&&!player.Bicycle&&
                (requested?player.Car&&player.Car.RunsOnTracks&&!player.Car.Scout:!player.Car);
            int tanks=0;
            foreach(var item in FindObjectsByType<ValleyHouseArmor>()){
                if(!item.gameObject.activeInHierarchy)continue;
                if(item.Scout||!item.RunsOnTracks)valid=false;
                tanks++;
            }
            Debug.Log($"SUMMIT FIELD role={FieldUniform.Role} entry={initial} at={player.transform.position:F2} activeArmor={tanks} expectedTracks={requested} live={MatchLive} pass={valid}");
            return valid;
        }

        // Only used by --match-review --summit-crossings in an empty sandbox.
        // Place the deployed tank at the start of each approach. All movement
        // through the gate is normal player input, including suspension, hull
        // clearance, impacts and position updates at the live frame rate.
        internal bool SummitDriveOK{get;private set;}
        internal IEnumerator CheckSummitDrive(Action<string> save)
        {
            SummitDriveOK=false;
            var car=player.Car;
            if(!ValleyCitadel.Live||!summitReview||Rules.mode!=BattleKind.Sandbox||Rules.npcs!=0||
               !car||!car.RunsOnTracks||car.Scout||!player.rideTest){
                Debug.LogError("SUMMIT CROSS needs --summit-review --mode Sandbox --match-npcs 0 --match-start car");
                yield break;
            }
            var old=player.rideControls;
            var endFrame=new WaitForEndOfFrame();
            float until=Time.realtimeSinceStartup+18;
            while(MatchLive&&car&&!car.Ready&&Time.realtimeSinceStartup<until)yield return null;
            bool Mounted()=>MatchLive&&!Active&&car&&player.Car==car&&car.Ready&&car.Human&&
                !car.Flooded&&player.Health>0&&!player.Rewinding;
            int passed=0;
            try{
                foreach(var gate in SummitDoors)for(int dir=-1;dir<=1;dir+=2){
                    if(!Mounted()){Debug.LogError("SUMMIT CROSS lost the driver");yield break;}
                    Vector3 centre=ValleyCitadel.Site.transform.position+new Vector3(gate.x,0,gate.z);
                    Vector3 outwards=new Vector3(gate.dx,0,gate.dz).normalized;
                    Vector3 fwd=outwards*dir,side=Vector3.Cross(Vector3.up,fwd);
                    Vector3 start=centre+outwards*(dir>0?-3.5f:9.5f);
                    start.y=ValleyCitadel.HeightAt(start.x,start.z);
                    string name=gate.name+(dir>0?"-Out":"-In");
                    player.rideControls=default;
                    car.Steer=car.Speed=0;
                    car.transform.SetPositionAndRotation(start,Quaternion.LookRotation(fwd));
                    Physics.SyncTransforms();
                    float hp=car.Hull;
                    yield return new WaitForSeconds(.45f);
                    float distance=0,drift=0,tilt=0,stalled=0,slow=0;
                    bool seen=false;
                    until=Time.realtimeSinceStartup+12;
                    while(Mounted()&&Time.realtimeSinceStartup<until&&distance<13){
                        var pose=car.transform;
                        var delta=pose.position-start;
                        float offset=Vector3.Dot(delta,side);
                        var heading=Vector3.ProjectOnPlane(pose.forward,Vector3.up);
                        var angle=Vector3.SignedAngle(heading,fwd-side*offset*.58f,Vector3.up);
                        player.rideControls=new ValleyPlayer.Controls{move=new Vector2(Mathf.Clamp(angle*.063f,-1,1),1)};
                        yield return endFrame;
                        if(!Mounted())break;
                        distance=Vector3.Dot(pose.position-start,fwd);
                        drift=Mathf.Max(drift,Mathf.Abs(Vector3.Dot(pose.position-start,side)));
                        tilt=Mathf.Max(tilt,Vector3.Angle(Vector3.up,pose.up));
                        slow=distance>.5f&&car.Speed<.25f?slow+Time.deltaTime:0;
                        stalled=Mathf.Max(stalled,slow);
                        if(!seen&&Vector3.Dot(pose.position-centre,fwd)>-.8f){
                            seen=true;
                            save?.Invoke("Cross-"+name);
                        }
                        if(stalled>1.25f||drift>1.5f)break;
                    }
                    player.rideControls=default;
                    bool passedGate=Mounted()&&seen&&distance>=13&&drift<.85f&&tilt<28&&
                        car.Hull>=hp-.001f&&stalled<.45f;
                    if(passedGate)passed++;
                    Debug.Log($"SUMMIT CROSS test={name} travel={distance:F2} drift={drift:F3} angle={tilt:F1} stopped={stalled:F2} hull={(car?car.Hull:0):F1}/{hp:F1} seated={Mounted()} pass={passedGate}");
                    yield return null;
                }
            }finally{player.rideControls=old;}
            SummitDriveOK=passed==SummitDoors.Length*2;
            Debug.Log($"SUMMIT DRIVE passed={passed}/{SummitDoors.Length*2} pass={SummitDriveOK}");
        }

        bool summitCamera;
        internal IEnumerator SummitPictures(Action<string> save)
        {
            if(save==null||!ValleyCitadel.Live)yield break;
            var cam=strategic;
            var start=cam.transform.localPosition;
            var rotation=cam.transform.localRotation;
            float fov=cam.fieldOfView,near=cam.nearClipPlane;
            bool ortho=cam.orthographic;
            var origin=ValleyCitadel.Site.transform.position;
            Vector3 Place(float x,float z,float rise){
                var p=origin+new Vector3(x,0,z);
                p.y=ValleyCitadel.HeightAt(p.x,p.z)+rise;
                return p;
            }
            var eof=new WaitForEndOfFrame();
            IEnumerator Frame(string label,Vector3 at,Vector3 aim,float degrees){
                // Move the actual camera before the vegetation system
                // selects its level of detail and submits draw calls.
                cam.orthographic=false;cam.nearClipPlane=.047f;cam.fieldOfView=degrees;
                cam.transform.SetPositionAndRotation(at,Quaternion.LookRotation(aim-at));
                for(int i=0;i<4;i++)yield return eof;
                save("Citadel-"+label);
            }
            OutsideReview=true;
            summitCamera=true;
            try{
                if(BattleRules.Has("--front-review")){
                    var range=ValleyCitadel.Site.Horizon;
                    if(!range||!range.Preview(0))throw new InvalidOperationException("Horizon unavailable");
                    var deck=origin+new Vector3(78,146,47);
                    var east=Place(84,91,1.58f);
                    var village=origin+new Vector3(-3869,-58,1037);
                    var crown=origin+new Vector3(-713,28,-1234);
                    var fireline=origin+new Vector3(1811,18,-485);
                    var trail=origin+new Vector3(2080,242,551);
                    yield return Frame("31-District",origin+new Vector3(-76,123,-6),village,24);
                    yield return Frame("32-Summit",Place(-17,-59,41),origin+new Vector3(-2050,-163,-3120),34);
                    yield return Frame("33-Wildfire",Place(23,-134,1.58f),crown,37);
                    yield return Frame("34-East",east,fireline,38);
                    yield return Frame("35-Fireline",deck,fireline,19);
                    range.Preview(3.2f);
                    yield return Frame("36-Lift",deck,trail,35);
                    range.Preview(4.14f);
                    yield return Frame("37-Flash",deck,fireline,19);
                    range.Preview(5.95f);
                    yield return Frame("38-Flight",deck,trail,35);
                    range.Preview(6.68f);
                    yield return Frame("39-Burst",deck,trail,35);
                    range.Preview(7.58f);
                    yield return Frame("40-Salvo",deck,trail,35);
                    range.Preview(9.48f);
                    yield return Frame("41-Embers",deck,trail,35);
                    range.Preview(14.5f);
                    yield return Frame("42-Drift",deck,fireline,19);
                    yield return Frame("43-Smoke",origin+new Vector3(-76,123,-6),village,24);
                    yield return Frame("44-WestWalk",Place(-55,40,1.58f),village,34);
                    yield return Frame("45-NorthWalk",Place(-21,219,1.58f),origin+new Vector3(-470,16,1753),37);
                    range.Preview(0);range.Preview(5.7f);
                    yield return Frame("46-EastWalk",Place(84,89,1.58f),trail,35);
                    range.Stop();
                    if(BattleRules.Has("--front-reel"))yield return ValleyTape.HorizonReel(cam,range,player.sound);
                    if(BattleRules.Has("--front-only"))yield break;
                }
                yield return Frame("01-South",origin+new Vector3(27,188,-270),Place(19,7,0),54);
                yield return Frame("02-Circuit",origin+new Vector3(-94,309,-202),Place(9,24,0),54);
                yield return Frame("03-North",origin+new Vector3(31,235,396),Place(-14,81,0),53);
                yield return Frame("04-East",origin+new Vector3(213,97,59),Place(59,75,0),56);
                // Overlooks use the azimuths of visible city and water samples
                // in the elevation and land-cover grids. Keep a ground-level view too.
                yield return Frame("05-Daejeon",Place(-17,-59,41),origin+new Vector3(-2050,-530,-2800),38);
                yield return Frame("06-Daecheong",origin+new Vector3(84,188,95),origin+new Vector3(3582,-397,-2370),21);
                yield return Frame("07-Gate",Place(17.45f,-165,1.58f),Place(19,-157,1.2f),65);
                yield return Frame("08-Rampart",Place(50,-163,1.45f),Place(31,-158,1.4f),60);
                yield return Frame("09-Tower",Place(31,-106,1.55f),Place(41,-101,1),65);
                yield return Frame("10-West",Place(-36,11,1.32f),Place(-47,15,1.35f),69);
                yield return Frame("11-Trail",Place(19,-75,1.45f),Place(12,45,1.45f),64);
                yield return Frame("12-Pool",Place(67,90,1.45f),Place(75,100,-.94f),60);
                yield return Frame("13-Walk",Place(44,110,1.45f),Place(75,57,1.45f),68);
                yield return Frame("14-Crest",Place(-35,112,1.47f),Place(-20,181,1.4f),66);
                yield return Frame("15-Plan",origin+new Vector3(11,494,45),origin+new Vector3(11,0,45.035f),62);
                yield return Frame("16-City",origin+new Vector3(-17,188,-59),origin+new Vector3(-1473,-390,-4070),21);
                yield return Frame("17-Entrance",origin+new Vector3(-17,92,-215),Place(18,-143,6),53);
                yield return Frame("18-Cistern",Place(67,89,6),Place(76,99,1),58);
                yield return Frame("19-Overlook",Place(80,-120,1.53f),origin+new Vector3(2740,-368,-2720),50);
                yield return Frame("20-Shoulder",Place(-34,114,1.41f),Place(-65,142,2),64);
                yield return Frame("21-Orchard",Place(68,-45,1.43f),Place(46,-58,1.38f),67);
                yield return Frame("22-Crossroads",Place(11,42,1.42f),Place(12,66,1.32f),68);
                yield return Frame("23-EastGate",Place(104,60,1.41f),Place(90,55,1.55f),68);
                yield return Frame("24-WestPass",Place(-56,5,1.44f),Place(-43,17,1.85f),63);
                yield return Frame("25-Shelf",Place(43,115,1.4f),Place(70,106,.85f),64);
                yield return Frame("26-NorthCrown",Place(-35,182,1.67f),Place(-21,175,1.1f),59);
                yield return Frame("27-Terrace",Place(55,-143,1.62f),Place(48,-146,.61f),62);
                yield return Frame("28-Lake",origin+new Vector3(89,182,66),origin+new Vector3(3390,-296,-2120),11);
                yield return Frame("29-NorthWall",Place(14,267,7.15f),Place(21,250,1.2f),67);
                yield return Frame("30-Waterline",Place(70,92,1.65f),Place(78,100,-.25f),61);
            }finally{
                summitCamera=false;
                cam.transform.SetLocalPositionAndRotation(start,rotation);
                cam.orthographic=ortho;cam.fieldOfView=fov;cam.nearClipPlane=near;
                OutsideReview=false;
            }
            yield return null;
        }
    }
}
