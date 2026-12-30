using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // Compare a general floor ray to a tyre at the very same position.
        // No changes to the chassis, scenery or collision masks.
        internal bool PlateSample(Vector3 at,Collider deck,out float oldStroke,out bool valid){
            oldStroke=0;valid=false;
            if(!Floor(at,out var top,out var a)||a.collider!=deck)return false;
            oldStroke=top.y-at.y-.235f;
            if(oldStroke<=0)return false;
            valid=DriveSurface(at,out var load,out var b)&&b.collider&&b.collider!=deck&&
                  load.y-at.y<=.235f&&at.y-load.y<=.645f;
            return true;
        }
    }
    public sealed partial class ValleyTape
    {
        bool platePassed;
        IEnumerator PassBelowDeck(Camera observer,string folder){
            platePassed=false;
            var sample=new LookoutLane{deck=1314,hull=1,tyres=true};
            if(!LocateLookout(sample)){
                Debug.LogError("UNDERPASS Missing original deck 1314");yield break;
            }
            var slab=sample.supports[0];
            var root=slab.transform;
            var original=root.position;
            var rotation=root.rotation;
            // Revisit both logged wheel footprints. The 194 trace contains
            // heading and height, but no roll. Sweep the entire bank angle
            // instead of guessing one favourable attitude.
            var centres=new[]{new Vector3(-144.71f,1.57f,-320.69f),new Vector3(-144.37f,1.58f,-320.44f)};
            // Stage in the same side slope before the live tree, facing
            // downhill-door side out. Use ordinary forward and reverse inputs.
            var start=root.TransformPoint(1.627f,-1.378f,-.43f);
            var yaw=rotation*Quaternion.Euler(0,3,0);
            var pose=yaw*Quaternion.AngleAxis(-24,Vector3.forward)*Quaternion.AngleAxis(180,Vector3.up);
            var direction=pose*Vector3.forward;
            var door=start+pose*new Vector3(-1.67f,0,-.55f)*ValleyNajin.ChildScale;
            if(!Physics.Raycast(door+Vector3.up*.38f,Vector3.down,out var at,2.2f,player.interactionMask,
                QueryTriggerInteraction.Ignore)||at.collider==slab){
                Debug.LogError("UNDERPASS No downhill entry");yield break;
            }
            player.rideControls=default;
            player.Warp(at.point,pose.eulerAngles.y);
            yield return null;
            var kit=new HouseKit();kit.Preset(1,false);
            var car=ValleyHouseArmor.Spawn(player,start,direction,kit);
            car.transform.rotation=pose; // one initial pose before the first player update
            Physics.SyncTransforms();
            var parts=car.GetComponentsInChildren<Collider>();
            float Penetration(){
                float worst=0;
                foreach(var c in parts){
                    if(!c||!c.enabled||c.isTrigger||!c.gameObject.activeInHierarchy)continue;
                    if(Physics.ComputePenetration(c,c.transform.position,c.transform.rotation,slab,
                        root.position,root.rotation,out _,out float depth))worst=Mathf.Max(worst,depth);
                }
                return worst;
            }
            void Photo(string label){
                if(!observer)return;
                var focus=root.TransformPoint(1.65f,-.91f,-1.62f);
                var eye=root.TransformPoint(5.44f,-1.10f,-1.91f);
                observer.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                observer.Render();SaveIndexFrame(folder,"Underside-"+label,observer.targetTexture);
            }
            bool Driving()=>car&&player.Car==car&&car.Ready&&car.Human&&!car.Tracked&&!car.Flooded&&!car.ReviewDrive;
            try{
                int blocked=0,clear=0,sites=0;
                float worst=0;
                foreach(var origin in centres){
                    int atSite=0;
                    for(int angle=0;angle<=35;angle++)
                    for(int sign=-1;sign<=1;sign+=2){
                        var wheel=origin+Quaternion.Euler(0,56,-angle)*new Vector3(-.806f,0,1.38f*sign)*car.SizeFactor;
                        if(!car.PlateSample(wheel,slab,out float excess,out bool valid))continue;
                        atSite++;blocked++;if(valid)clear++;
                        worst=Mathf.Max(worst,excess);
                    }
                    if(atSite>0)sites++;
                }
                int ticks=0;
                while(!Driving()&&ticks++<280)yield return null;
                if(!Driving()){Debug.LogError("UNDERPASS no driver");yield break;}
                var end=new WaitForEndOfFrame();
                var probe=car.driveScan=new ValleyHouseArmor.TreadScan();
                float peak=0,station=0,atRest=0,leak=Penetration(),speed=0;
                bool reverse=false,returned=false;
                int stops=0;
                using var csv=new StreamWriter(Path.Combine(folder,"UnderDeck.csv"),false);
                csv.WriteLine("tick,key,station,speed,x,y,z,overhead,slabOverlap");
                yield return end;
                Photo("1-Entry");
                ticks=0;
                while(Driving()&&ticks++<450){
                    float before=car.Speed;
                    int key=reverse?station<.21f?0:before> -1.34f?-1:0:before<1.34f?1:0;
                    player.rideControls=new ValleyPlayer.Controls{move=new Vector2(0,key)};
                    yield return null;
                    if(!Driving())break;
                    var p=car.transform.position;
                    station=Vector3.Dot(p-start,direction);
                    speed=Mathf.Max(speed,Mathf.Abs(car.Speed));peak=Mathf.Max(peak,station);
                    float overlap=Penetration();leak=Mathf.Max(leak,overlap);
                    if(key!=0&&key*before>=0&&Mathf.Abs(car.Speed)<.001f)stops++;
                    csv.WriteLine(System.FormattableString.Invariant($"{ticks},{key},{station:F4},{car.Speed:F4},{p.x:F4},{p.y:F4},{p.z:F4},{probe.above},{overlap:F5}"));
                    if(!reverse&&station>2.12f){
                        reverse=true;yield return end;Photo("2-Turnaround");
                    }
                    if(reverse&&station<.21f&&Mathf.Abs(car.Speed)<.001f){
                        atRest=Vector3.Distance(p,start);returned=true;break;
                    }
                    if(stops>8)break;
                }
                player.rideControls=default;
                yield return end;
                Photo("3-Return");
                bool intact=slab&&slab.enabled&&root.position==original&&root.rotation==rotation&&
                    LookoutSupports(sample,false)==sample.marks.Length;
                platePassed=Driving()&&intact&&sites==2&&blocked>0&&blocked==clear&&worst>1&&
                    probe.above>0&&stops==0&&leak<.004f&&returned&&atRest<.48f&&speed>1.1f;
                Debug.Log($"UNDERPASS deck=1314 sites={sites} overhead={blocked} selectedGround={clear} oldExcessMm={1000*worst:F2} activeRays={probe.above} falseRise={probe.falseRise:F3} top={speed:F2} peak={peak:F3} reverse={peak-station:F3} rest={atRest:F3} penetrationMm={1000*leak:F2} stops={stops} intact={intact} pass={platePassed}");
            }finally{
                player.rideControls=default;
                if(car){
                    if(player.Car==car)car.Release();
                    car.gameObject.SetActive(false);Destroy(car.gameObject);
                }
            }
            yield return null;
        }

        // Search the live riffle meshes for a low boulder on firm ground.
        // The fixture is a real piece of the map. No trigger, replacement
        // rock or collision waiver is installed for this test.
        sealed class TreadLane {
            internal Vector3 stone,origin,axis,door;
            internal MeshCollider cover;
            internal float height;
            internal int examined;
        }

        bool LocateTreadStone(TreadLane result){
            var map=player.world.Map;
            var zone=map.riffles;
            if(zone==null)return false;
            var hits=new RaycastHit[24];
            bool Measure(Vector3 at,out RaycastHit floor,out RaycastHit crest){
                int n=Physics.RaycastNonAlloc(at+Vector3.up*3,Vector3.down,hits,4.8f,player.interactionMask,QueryTriggerInteraction.Ignore);
                floor=crest=default;
                if(n==hits.Length)return false;
                float bed=5,rock=5;
                for(int i=0;i<n;i++){
                    var h=hits[i];
                    if(h.collider is not MeshCollider||!h.collider.TryGetComponent<ValleySurface>(out var surface))continue;
                    if(surface.bank=="outdoorGravel"&&h.distance<bed){bed=h.distance;floor=h;}
                    if(surface.bank=="outdoorStone"&&h.distance<rock&&h.collider.name=="Granite cover"){
                        rock=h.distance;crest=h;
                    }
                }
                return floor.collider&&floor.normal.y>.90f&&floor.point.y>map.WaterLevel(floor.point)+.046f;
            }
            bool Clear(Vector3 stone,Vector3 axis,MeshCollider rock,float baseY){
                var side=Vector3.Cross(Vector3.up,axis);
                // Place the centre of one belt over the measured crown.
                var centre=stone+side*.48f;
                var from=centre-axis*3.14f;
                var to=centre+axis*3.14f;
                if(!map.Walkable(from)||!map.Walkable(to))return false;
                if(!Measure(from,out var home,out var start)||start.collider||
                    !Measure(from-side*1.01f-axis*.33f,out var shoe,out var obstacle)||obstacle.collider)return false;
                var level=centre;level.y=baseY;
                if(Physics.CheckBox(level+Vector3.up*1.24f,new(.68f,.64f,4.25f),Quaternion.LookRotation(axis),
                    player.interactionMask,QueryTriggerInteraction.Ignore))return false;
                int connected=0;
                for(int j=-10;j<=10;j++){
                    var at=centre+axis*(j*.4f);
                    for(int edge=-1;edge<=1;edge+=2){
                        if(!Measure(at+side*(.48f*edge),out var g,out var o)||Mathf.Abs(g.point.y-baseY)>.19f)return false;
                        if(!o.collider)continue;
                        float rise=o.point.y-g.point.y;
                        if(o.collider!=rock||Mathf.Abs(j)>3||rise>.53f)return false;
                        if(rise>.125f&&o.normal.y>.57f)connected++;
                    }
                }
                if(connected<2)return false;
                result.stone=stone;result.origin=home.point;result.axis=axis;
                result.door=shoe.point;result.cover=rock;result.height=stone.y-baseY;
                return true;
            }
            for(int side=1;side>=0;side--){
                var path=zone.DrivingBar(side);
                for(int j=49;j<path.Length-22;j+=4){
                    var p=path[j];var along=path[j+2]-path[j-2];
                    var axis=new Vector3(along.x,0,along.y).normalized;
                    var across=Vector3.Cross(Vector3.up,axis);
                    var center=new Vector3(p.x,side==1?0:-1.38f,p.y);
                    for(int k=0;k<10;k++){
                        var point=center+across*((k%2==0?.95f:-.95f)*(.39f+.107f*(k/2))*p.z);
                        if(!map.Walkable(point)||!Measure(point,out var bed,out var hit)||!hit.collider||hit.normal.y<.79f)continue;
                        float h=hit.point.y-bed.point.y;
                        if(h<.244f||h>.459f)continue;
                        result.examined++;
                        for(int a=0;a<6;a++){
                            var heading=Quaternion.AngleAxis((a%2)*180+(a/2==1?32:a/2==2?-32:0),Vector3.up)*axis;
                            if(Clear(hit.point,heading,(MeshCollider)hit.collider,bed.point.y))return true;
                        }
                    }
                }
            }
            return false;
        }

        bool stoneRidden;
        IEnumerator CrossTreadStone(Camera observer,string folder){
            stoneRidden=false;
            var lane=new TreadLane();
            if(!LocateTreadStone(lane)){
                Debug.LogError($"TREAD no low dry crossing candidates={lane.examined} pass=False");yield break;
            }
            var source=lane.cover.sharedMesh;
            Vector3 across=Vector3.Cross(Vector3.up,lane.axis);
            player.rideControls=default;
            player.Warp(lane.door,Quaternion.LookRotation(lane.axis).eulerAngles.y);
            yield return null;
            var kit=new HouseKit();kit.Preset(1,true);
            var car=ValleyHouseArmor.Spawn(player,lane.origin,lane.axis,kit);
            var report=car.driveScan=new ValleyHouseArmor.TreadScan();
            var wait=new WaitForEndOfFrame();
            void Photo(string label){
                if(!observer)return;
                var focus=lane.stone+across*.42f+Vector3.up*.17f;
                var eye=focus-across*3.39f-lane.axis*.44f+Vector3.up*1.14f;
                observer.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                observer.Render();SaveIndexFrame(folder,"Tread-"+label,observer.targetTexture);
            }
            try{
                int ticks=0,stops=0;
                bool DirectionReady()=>car&&player.Car==car&&car.Ready&&car.Tracked&&car.Human&&!car.Flooded&&!car.ReviewDrive;
                while(!DirectionReady()&&ticks++<280)yield return null;
                if(!DirectionReady()){Debug.LogError("TREAD no seated driver pass=False");yield break;}
                yield return wait;
                Photo("0-Approach");
                ticks=0;
                float peak=0,rise=0,bump=0,station=0,retreat=0;
                int open=0;
                bool reverse=false,returned=false;
                using var csv=new StreamWriter(Path.Combine(folder,"Tread.csv"),false);
                csv.WriteLine("tick,gas,metres,speed,height,pitch,roll,crest,loads,ram");
                while(DirectionReady()&&ticks++<800){
                    float before=car.Speed;
                    float y=car.transform.position.y;
                    int key=reverse?station<.90f?0:-1:before<1.62f?1:0;
                    player.rideControls=new ValleyPlayer.Controls{move=new Vector2(0,key)};
                    yield return null;
                    if(!DirectionReady())break;
                    var p=car.transform.position;
                    station=Vector3.Dot(p-lane.origin,lane.axis);
                    peak=Mathf.Max(peak,station);rise=Mathf.Max(rise,p.y-lane.origin.y);
                    bump=Mathf.Max(bump,Mathf.Abs(p.y-y));
                    if(key!=0&&Mathf.Abs(car.Speed)<.002f&&key*before>=0)stops++;
                    csv.WriteLine(System.FormattableString.Invariant($"{ticks},{key},{station:F3},{car.Speed:F3},{p.y:F3},{car.transform.eulerAngles.x:F3},{car.transform.eulerAngles.z:F3},{report.raised:F3},{report.seated},{report.hits}"));
                    if(open<3&&station>=2.39f+open*.74f){
                        open++;yield return wait;Photo(open+"-OnStone");
                    }
                    if(!reverse&&(station>5.42f||stops>=6))reverse=true;
                    if(reverse){
                        retreat=peak-station;
                        if(station<.38f&&Mathf.Abs(car.Speed)<.005f){returned=true;break;}
                    }
                    if(stops>=10)break;
                }
                player.rideControls=default;
                yield return wait;
                Photo("4-Return");
                bool intact=lane.cover&&lane.cover.enabled&&lane.cover.sharedMesh==source&&
                   lane.cover.Raycast(new Ray(lane.stone+Vector3.up*.2f,Vector3.down),out var hit,.42f)&&
                   (hit.point-lane.stone).sqrMagnitude<.000025f;
                stoneRidden=DirectionReady()&&returned&&intact&&peak>=5.4f&&retreat>4.7f&&stops==0&&
                       rise>.055f&&bump<.30f&&report.seated>2&&report.hits==0;
                Debug.Log($"TREAD dry={lane.origin:F3} stone={lane.stone:F3} height={lane.height:F3} travelled={peak:F3} reverse={retreat:F3} rise={rise:F3} peakDy={bump:F3} support={report.seated} noses={report.rollOns} raised={report.raised:F3} impacts={report.hits} intact={intact} stops={stops} pass={stoneRidden}");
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
}
