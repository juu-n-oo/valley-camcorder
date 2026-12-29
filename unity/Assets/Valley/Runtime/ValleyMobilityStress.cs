using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // A driver's shoulder or forearm can reach beyond their own vehicle.
        // Test the moving skeleton against the other cabin, not its own seat.
        internal int CourseRiderHit(Transform other,Transform barrier){
            for(int i=0;i<joints.Length;i++){
                var p=joints[i].position;
                var b=i>0&&joints[i].parent?joints[i].parent.position:p;
                for(int j=0;j<3;j++){
                    var at=Vector3.Lerp(p,b,j/3f);
                    var local=other.InverseTransformPoint(at);
                    if(Mathf.Abs(local.x)<.936f&&Mathf.Abs(local.z)<1.83f&&local.y>.11f&&local.y<2.35f)return i;
                    local=barrier.InverseTransformPoint(at);
                    if(Mathf.Abs(local.x)<.5f&&Mathf.Abs(local.y)<.5f&&Mathf.Abs(local.z)<.5f)return i;
                }
            }
            return -1;
        }
        // The stand-alone course supplies the objective only. Use the same
        // lane probes, steering, reverse, abandon and dismount logic as a match.
        internal void TraceCourse(string trial,int tick){
            var b=patrolBike;
            if(!b)return;
            var p=b.transform.position;
            bool floor=CycleGround(p,out var hit);
            bool blocked=guide.StrategicView&&guide.StrategicView.Restricted(p,Opposition);
            Debug.Log($"COURSE-PROBE {trial} tick={tick} restricted={blocked} ground={floor}/{hit.normal.y:F2} scans={LaneScans} clear={laneClear:F2} angle={laneAngle:F1} limit={laneLimit:F2} brake={b.Brake:F2} torque={b.DriveTorque:F2} reverse={b.ReverseAge:F2} up={b.transform.up.y:F2} speed={b.Speed:F2}");
        }
        internal CapsuleCollider CourseCapsule=>patrolCollider;
        int rideSample;
        float spinePeak,gripPeak,pedalPeak;
        internal void CourseRide(Vector3 target,float dt){
            if(!patrolBike)return;
            var at=patrolBike.transform.position;
            CycleMove(dt,at,target-at,false,out _);
            if(!patrolBike)return;
            for(int j=0;j<joints.Length;j++){
                int index=(j+2)*PoseWidth;
                var spacing=j==6?Vector3.left*.059f:j==12?Vector3.right*.059f:Vector3.zero;
                joints[j].SetLocalPositionAndRotation(Point(poses,index)+spacing,Turn(poses,index));
            }
            var spine=joints[2].localPosition;
            RidePose();
            var bike=patrolBike;
            if(!bike||!bike.Ready||bike.Dismounting)return;
            float shift=joints[1].TransformVector(joints[2].localPosition-spine).magnitude*1000;
            float Grip(int idx,float x)=>Vector3.Distance(joints[idx].TransformPoint(palmOffset),ValleyBicycle.Fit168?bike.RiderGrip(x>0?1:-1):bike.Steered(new Vector3(x,.97f,.304f)))*1000;
            float grip=Mathf.Max(Grip(8,.245f),Grip(14,-.245f));
            var pose=ValleyCycleReference.Evaluate(bike);
            float Pedal(int idx,Vector3 at){
                float radians=idx==11?pose.LeftPitch:pose.RightPitch;
                var normal=ValleyBicycle.Fit168?body.up*Mathf.Cos(radians)-body.forward*Mathf.Sin(radians):body.up;
                return Vector3.Distance(joints[idx].position-normal*(.086f*ActorScale),bike.At(at))*1000;
            }
            var l=Pedal(11,pose.Left);var r=Pedal(17,pose.Right);
            spinePeak=Mathf.Max(spinePeak,shift);
            gripPeak=Mathf.Max(gripPeak,grip);
            // A ground plant at very low speed is not a miss on a moving crank.
            bool cycling=pose.Mode=="pedal"||pose.Mode=="coast"||
                (ValleyBicycle.Fit168&&(pose.Mode=="climb"||pose.Mode=="downhill"));
            if(cycling&&(!ValleyBicycle.Fit168||pose.LeftGround+pose.RightGround<.001f))
                pedalPeak=Mathf.Max(pedalPeak,Mathf.Max(l,r));
            if(++rideSample%30==1)
                Debug.Log($"RIDEFIT n={rideSample} fit168={ValleyBicycle.Fit168} turn={bike.Steer:F2} phase={bike.CrankAngle:F1} ground={pose.LeftGround:F2}/{pose.RightGround:F2} mode={pose.Mode} scale={bike.transform.lossyScale.y:F3}/{ActorScale:F3} spineMm={shift:F2} gripMm={grip:F2} ankleMm={l:F2}/{r:F2} maxMm={spinePeak:F2}/{gripPeak:F2}/{pedalPeak:F2} joined={spinePeak<.5f} bar={gripPeak<1} pedals={pedalPeak<5}");
        }
    }

    public sealed partial class ValleyPlayer {
        // Play the ordinary interact key path, including reachability, door
        // travel, controller restoration and collision checks on re-entry.
        internal void CourseDrive(float gas,bool interact){
            StepHouse(.02f,new Controls{move=new Vector2(0,gas),interact=interact});
        }
    }

    public sealed partial class ValleyTape {
        IEnumerator MobilityStress(string folder){
            yield return new WaitForSeconds(2);
            var old=player.Car;
            if(!old||!ValleyBicycle.Template){Debug.LogError("COURSE missing vehicle or bicycle");Application.Quit(1);yield break;}
            UnityEngine.Random.InitState(16254);
            var seed=old.transform.position;
            old.Release();old.gameObject.SetActive(false);
            player.enabled=false;
            player.Warp(seed-Vector3.forward*145,0);
            Physics.SyncTransforms();
            var cam=player.view;
            player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            var map=player.world.Map;
            var trace=new StringBuilder("trial,frame,seconds,x,y,z,progress,lateral,speed,reverse,owned,impact\n");
            var wait=new WaitForEndOfFrame();
            var woods=FindAnyObjectByType<ValleyForest>();
            // Retain the live HUD camera and capture the same instant from
            // a second angle. A wide chase shot often looks through the canopy
            // after a long reverse, and the rider camera can turn on dismount.
            void Evidence(string name,Vector3 center,Vector3 direction,Vector3 up,float range,float depth){
                var oldLens=cam.fieldOfView;
                var oldNear=cam.nearClipPlane;
                var oldTarget=cam.targetTexture;
                var pos=cam.transform.position;
                var rot=cam.transform.rotation;
                var buffer=RenderTexture.GetTemporary(Screen.width,Screen.height,24);
                try{
                    cam.targetTexture=buffer;
                    cam.fieldOfView=57;
                    cam.nearClipPlane=Mathf.Max(.05f,range-depth);
                    cam.transform.SetPositionAndRotation(center+direction.normalized*range,Quaternion.LookRotation(-direction,up));
                    cam.Render();
                    SaveIndexFrame(folder,name,buffer);
                }finally{
                    cam.targetTexture=oldTarget;
                    cam.fieldOfView=oldLens;
                    cam.nearClipPlane=oldNear;
                    cam.transform.SetPositionAndRotation(pos,rot);
                    RenderTexture.ReleaseTemporary(buffer);
                }
            }
            int passed=0;
            float clock=Time.captureDeltaTime;
            Time.captureDeltaTime=.02f;
            // Fit to the real surface piece by piece. The first review looked
            // for an entire 27x9.2 m perfectly horizontal slab beside one HQ.
            // That rejected ordinary driveable slopes before the first trial.
            bool Strip(Vector3 origin,Vector3 axis,float length,float halfWidth){
                var right=Vector3.Cross(Vector3.up,axis);
                var q=Quaternion.LookRotation(axis);
                var at=origin;
                for(float i=0;i<length;){
                    float stride=Mathf.Min(2,length-i);
                    var point=at+axis*(stride*.5f);
                    if(!old.Floor(point,out var centre)||Mathf.Abs(centre.y-point.y)>.28f)return false;
                    var extent=new Vector3(halfWidth,.94f,stride*.5f);
                    if(Physics.CheckBox(centre+Vector3.up*1.31f,extent,q,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
                    for(int j=-1;j<=1;j++){
                        var edge=centre+right*(j*halfWidth);
                        if(!old.Floor(edge,out var ground)||Mathf.Abs(ground.y-edge.y)>.25f||
                           !map.Walkable(ground)||map.RiverAbove(ground))return false;
                    }
                    at=centre+axis*(stride*.5f);i+=stride;
                }
                return true;
            }
            bool Lane(bool bicycle,bool gates,out Vector3 origin,out Vector3 axis){
                origin=axis=default;
                float before=gates?2:bicycle?4.5f:7;
                float width=bicycle?3.15f:3.55f;
                float reach=gates?17:10;
                // Try both HQs and ground patrol posts, then a spiral around
                // the HQ. Do not grant a pass on a missing or obstructed track.
                int posts=player.stations.Count;
                var sw=player.StrategicView.MarkerFor("SW HQ");
                var ne=player.StrategicView.MarkerFor("NE HQ");
                for(int i=0;i<posts+354;i++){
                    var test=i==0?seed:i<=posts?player.stations[i-1]:
                        i<=posts+2?player.StrategicView.MarkerFor(i==posts+1?"NE HQ":"SW HQ"):
                        (i%3==0?seed:i%3==1?sw:ne)+Quaternion.Euler(0,i*137.51f,0)*Vector3.right*(5+(i-posts)*.39f);
                    if(!Physics.Raycast(test+Vector3.up*12,Vector3.down,out var hit,30,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.992f||
                        !map.Walkable(hit.point)||map.RiverAbove(hit.point))continue;
                    var uphill=Vector3.ProjectOnPlane(hit.normal,Vector3.up);
                    var dir=uphill.sqrMagnitude>.00001f?uphill.normalized:Vector3.forward;
                    for(int k=0;k<16;k++){
                        var f=Quaternion.AngleAxis(k*22.5f,Vector3.up)*dir;
                        if(!Strip(hit.point,-f,before,width)||!Strip(hit.point,f,reach,width))continue;
                        origin=hit.point;axis=f;return true;
                    }
                }
                return false;
            }
            bool trafficPassed=false,arrivalPassed=false,arrivalTried=false;
            var courses=new[]{"slalom","bike-box","wheel-box","track-box","traffic","timber","s-bike","s-wheel","s-track"};
            foreach(string trial in courses){
                bool chicane=trial.StartsWith("s-");
                bool traffic=trial=="traffic";
                bool timber=trial=="timber",box=trial.EndsWith("-box");
                bool cycle=trial=="slalom"||trial=="bike-box"||trial=="s-bike";
                Vector3 start=default,f=default;
                System.Func<bool> felled=null;
                if(!timber&&!Lane(cycle,trial=="slalom"||chicane,out start,out f)){
                    Debug.LogError($"COURSE {trial} no safe strip in field");continue;
                }
                if(timber){
                    if(!woods){Debug.LogError("COURSE no timber registry");continue;}
                    foreach(var tile in player.world.timberTiles){
                        if(!tile.Key.enabled)continue;
                        foreach(var tree in tile.Value){
                            if(tree==null||woods.Down(tree)||tree.height*.024f*tree.width>.16f)continue;
                            var root=new Vector3(tree.x,tree.y,-tree.z);
                            for(int a=0;a<8;a++){
                                f=Quaternion.Euler(0,a*45,0)*Vector3.forward;
                                if(!Strip(root-f*7,f,6.5f,1.18f)||!Strip(root+f*.5f,f,6,1.18f))continue;
                                if(!old.Floor(root-f*5,out start))continue;
                                felled=()=>woods.Down(tree);
                                break;
                            }
                            if(felled!=null)break;
                        }
                        if(felled!=null)break;
                    }
                    if(felled==null){Debug.LogError("COURSE no suitable standing tree");continue;}
                }
                Debug.Log($"COURSE {trial} start={start} bearing={f}");
                var right=Vector3.Cross(Vector3.up,f);
                player.Warp(start-f*145,0);
                var target=start+f*(timber?12:23);
                // The review can start as Najin. Do not spawn a hostile rider
                // inside a protected HQ, which rejects forward AND rear lanes.
                var field=player.StrategicView;
                bool away=field.Restricted(start,false)||field.Restricted(target,false);
                bool rabbit=field.HomeRabbit!=away;
                var actor=player.Facilities.CreateAnimationDemo();
                actor.BeginPatrol(start-right*.38f,rabbit,player.transform,1);
                actor.enabled=false;actor.ArmForMatch();actor.Dispatch(start,1);
                actor.raidGoal=target;
                Debug.Log($"COURSE-SITE home={field.Home} start={start} hostile={actor.Opposition} restricted={field.Restricted(start,actor.Opposition)} targetRestricted={field.Restricted(target,actor.Opposition)}");
                ValleyBicycle bike=null;
                ValleyHouseArmor car=null;
                if(cycle){
                    bike=Instantiate(ValleyBicycle.Template,start+Vector3.up*.025f,Quaternion.LookRotation(-f));
                    bike.gameObject.SetActive(true);bike.KeepFinish();
                    actor.StartCycling(bike,start-right*.38f);
                }else{
                    bool tracked=trial=="track-box"||trial=="s-track";
                    var kit=new HouseKit();kit.Preset(tracked?5:3,tracked);
                    car=ValleyHouseArmor.Spawn(player,start,f,kit,actor);
                }
                ValleyCharacterDemo follower=null;
                ValleyHouseArmor rear=null;
                if(traffic){
                    // Same queue, distinct objectives beyond the obstruction. Trigger a real
                    // nose-to-tail standstill at the same time as the front driver's detour.
                    var startRear=start-f*(4.65f*car.SizeFactor);
                    follower=player.Facilities.CreateAnimationDemo();
                    follower.BeginPatrol(startRear-right*.38f,rabbit,player.transform,1);
                    follower.enabled=false;follower.ArmForMatch();follower.Dispatch(startRear,3);
                    follower.raidGoal=target-right*1.6f;
                    var kit=new HouseKit();kit.Preset(5,true);
                    rear=ValleyHouseArmor.Spawn(player,startRear,f,kit,follower);
                }
                var vehicle=cycle?bike.transform:car.transform;
                var walls=new GameObject("Mobility blockers");
                void Block(float x,float z,float w,float d){
                    var barrier=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    barrier.transform.SetParent(walls.transform,false);
                    var finish=old.GetComponentInChildren<MeshRenderer>(true);
                    if(finish&&finish.sharedMaterial)barrier.GetComponent<MeshRenderer>().sharedMaterial=finish.sharedMaterial;
                    barrier.transform.SetPositionAndRotation(start+right*x+f*z+Vector3.up*.94f,Quaternion.LookRotation(f));
                    barrier.transform.localScale=new Vector3(w,2.24f,d);
                }
                if(traffic){
                    Block(0,2.1f*car.SizeFactor+.15f,1.6f,.3f);
                }else if(box){
                    float width=cycle?1.02f:1.16f*car.SizeFactor;
                    float nose=cycle?1.02f:2*car.SizeFactor;
                    Block(0,nose+.15f,2*width+.42f,.3f);
                    Block(width+.12f,0,.24f,2*nose);
                    Block(-width-.12f,0,.24f,2*nose);
                }else if(chicane){
                    // Both obstacles overhang the centre line by 12 cm. Use
                    // only the final destination, no steering waypoints.
                    Block(-1.88f,5.6f,4,.65f);
                    Block(1.88f,12.2f,4,.65f);
                }else if(!timber){
                    Block(-.6f,5.6f,1.8f,.65f);
                    Block(.62f,12.2f,1.8f,.65f);
                }
                Physics.SyncTransforms();
                bool gateA=false,gateB=false,penetration=false;
                float min=0,max=0,side=0,startStamp=car?car.ReviewImpactStamp:0;
                bool retained=true,reversed=false,impact=false,stable=true,reverseShot=false,ready=false,cleared=false;
                var prev=vehicle.position;
                float queued=0,rearProgress=0;
                Vector3 rearPrevious=traffic?rear.transform.position:default;
                int frames=0,hitFrame=-100;
                int trafficSamples=0,riderSamples=0;
                float wallMargin=float.PositiveInfinity,vehicleMargin=float.PositiveInfinity;
                Transform barrierFace=traffic?walls.transform.GetChild(0):null;
                var oldHeading=vehicle.rotation;
                var rearHeading=traffic?rear.transform.rotation:Quaternion.identity;
                float Gap(Vector3 delta,Vector3 a,float width,float depth,Vector3 b,float bw,float bd){
                    var ar=Vector3.Cross(Vector3.up,a);
                    var br=Vector3.Cross(Vector3.up,b);
                    float c=Mathf.Abs(Vector3.Dot(a,b)),s=Mathf.Abs(Vector3.Dot(a,br));
                    return Mathf.Max(
                        Mathf.Max(Mathf.Abs(Vector3.Dot(delta,a))-depth-c*bd-s*bw,
                                  Mathf.Abs(Vector3.Dot(delta,ar))-width-c*bw-s*bd),
                        Mathf.Max(Mathf.Abs(Vector3.Dot(delta,b))-bd-c*depth-s*width,
                                  Mathf.Abs(Vector3.Dot(delta,br))-bw-c*width-s*depth));
                }
                float firstX=float.NaN,secondX=float.NaN;
                bool GateContact(Vector3 centre){
                    var separation=vehicle.position-centre;
                    var front=Vector3.ProjectOnPlane(vehicle.forward,Vector3.up).normalized;
                    var flank=Vector3.Cross(Vector3.up,front);
                    float w=cycle?.2f:.89f*car.SizeFactor,h=cycle?.58f:1.76f*car.SizeFactor;
                    bool Touch(Vector3 n)=>Mathf.Abs(Vector3.Dot(n,separation))<
                        w*Mathf.Abs(Vector3.Dot(n,flank))+h*Mathf.Abs(Vector3.Dot(n,front))+
                        2*Mathf.Abs(Vector3.Dot(n,right))+.325f*Mathf.Abs(Vector3.Dot(n,f));
                    return Touch(f)&&Touch(right)&&Touch(front)&&Touch(flank);
                }
                for(int frame=0;frame<900;frame++){
                    if(cycle){
                        actor.CourseRide(target,.02f);
                        if(frame%50==0)actor.TraceCourse(trial,frame);
                    }else actor.AdvancePatrol(.02f);
                    if(!vehicle||!actor||actor.Health<=0||actor.Fallen){retained=false;break;}
                    if(traffic){
                        if(!rear||!follower||follower.armor!=rear){retained=false;break;}
                        Physics.SyncTransforms();
                        follower.AdvancePatrol(.02f);
                        Physics.SyncTransforms();
                        retained&=rear.ReviewDriver(follower)&&follower.armor==rear&&!rear.Escaping&&!rear.Flooded&&follower.Health>0&&!follower.Fallen;
                        var rp=rear.transform.position;
                        stable&=(rp-rearPrevious).sqrMagnitude<.75f*.75f&&rear.transform.up.y>.55f;
                        // Sample a simultaneous move and the actual leader-first integration
                        // order, including halfway poses. A final gap can hide an earlier overlap.
                        for(int sub=0;sub<=4;sub++){
                            float u=sub*.25f;
                            var a=Vector3.Lerp(prev,vehicle.position,u);
                            var b=Vector3.Lerp(rearPrevious,rp,u);
                            var af=Vector3.ProjectOnPlane(Quaternion.Slerp(oldHeading,vehicle.rotation,u)*Vector3.forward,Vector3.up).normalized;
                            var bf=Vector3.ProjectOnPlane(Quaternion.Slerp(rearHeading,rear.transform.rotation,u)*Vector3.forward,Vector3.up).normalized;
                            float w=.936f*car.SizeFactor,d=1.83f*car.SizeFactor,rw=.936f*rear.SizeFactor,rd=1.83f*rear.SizeFactor;
                            wallMargin=Mathf.Min(wallMargin,Mathf.Min(
                                Gap(a-barrierFace.position,af,w,d,f,.8f,.15f),
                                Gap(b-barrierFace.position,bf,rw,rd,f,.8f,.15f)));
                            vehicleMargin=Mathf.Min(vehicleMargin,Gap(a-b,af,w,d,bf,rw,rd));
                            vehicleMargin=Mathf.Min(vehicleMargin,Gap(a-rearPrevious,af,w,d,
                                Vector3.ProjectOnPlane(rearHeading*Vector3.forward,Vector3.up).normalized,rw,rd));
                            vehicleMargin=Mathf.Min(vehicleMargin,Gap(vehicle.position-b,
                                Vector3.ProjectOnPlane(vehicle.forward,Vector3.up).normalized,w,d,bf,rw,rd));
                            trafficSamples++;
                        }
                        int occupantA=actor.CourseRiderHit(rear.transform,barrierFace);
                        int occupantB=follower.CourseRiderHit(vehicle,barrierFace);
                        if(car.Ready&&rear.Ready)riderSamples++;
                        if(wallMargin<-.003f||vehicleMargin<-.003f||occupantA>=0||occupantB>=0){
                            Debug.LogError($"TRAFFIC-CUT frame={frame} wallMm={wallMargin*1000:F1} gapMm={vehicleMargin*1000:F1} joint={occupantA}/{occupantB}");
                            penetration=true;
                        }
                        oldHeading=vehicle.rotation;
                        rearHeading=rear.transform.rotation;
                        rearPrevious=rp;
                        rearProgress=Vector3.Dot(rp-start,f);
                        if(rear.Ready&&car.Ready&&Mathf.Abs(rear.Speed)<1&&Mathf.Abs(car.Speed)<1&&
                            (rp-vehicle.position).sqrMagnitude<3.8f*3.8f&&Mathf.Abs(Vector3.Dot(vehicle.position-start,f))<1)queued+=.02f;
                        float Radius(Transform t,Vector3 n)=>t.localScale.x*(.89f*Mathf.Abs(Vector3.Dot(t.right,n))+1.76f*Mathf.Abs(Vector3.Dot(t.forward,n)));
                        bool Overlap(Vector3 n)=>Mathf.Abs(Vector3.Dot(rp-vehicle.position,n))<Radius(vehicle,n)+Radius(rear.transform,n);
                        penetration|=Overlap(vehicle.right)&&Overlap(vehicle.forward)&&Overlap(rear.transform.right)&&Overlap(rear.transform.forward);
                        trace.AppendLine(System.FormattableString.Invariant($"trafficRear,{frame},{frame*.02f:F2},{rp.x:F3},{rp.y:F3},{rp.z:F3},{rearProgress:F3},{Vector3.Dot(rp-start,right):F3},{rear.Speed:F3},{rear.ReviewMotion(Time.time)=="reverse"},{retained},False"));
                    }
                    var point=vehicle.position;
                    var delta=point-start;
                    float forward=Vector3.Dot(delta,f),offset=Vector3.Dot(delta,right);
                    float speed=cycle?bike.Speed:car.Speed;
                    bool backing=cycle?bike.ReviewMotion()=="reverse":car.ReviewMotion(Time.time)=="reverse";
                    reversed|=backing&&Vector3.Dot(point-prev,f)<-.001f;
                    retained&=cycle?actor.patrolBike==bike&&bike.Pilot==actor&&!bike.Dismounting&&bike.CanRide:
                        actor.armor==car&&car.ReviewDriver(actor)&&!car.Escaping&&!car.Flooded;
                    ready|=cycle?bike.Ready:car.Ready;
                    impact|=car&&car.ReviewImpactStamp>startStamp;
                    if(timber&&impact&&hitFrame<0)hitFrame=frame;
                    bool gateShot=false;
                    if(chicane){
                        penetration|=GateContact(start+f*5.6f-right*1.88f)||GateContact(start+f*12.2f+right*1.88f);
                        if(!gateA&&forward>=5.6f){
                            firstX=offset;gateShot=gateA=true;
                        }
                        if(!gateB&&forward>=12.2f){
                            secondX=offset;gateShot=gateB=true;
                        }
                    }else if(!box&&!timber&&!traffic){
                        gateShot=!gateA&&Mathf.Abs(forward-5.6f)<.4f||!gateB&&Mathf.Abs(forward-12.2f)<.4f;
                        if(Mathf.Abs(forward-5.6f)<.4f){
                            gateA=true;
                            penetration|=Mathf.Abs(offset+.6f)<.9f;
                        }
                        if(Mathf.Abs(forward-12.2f)<.4f){
                            gateB=true;
                            penetration|=Mathf.Abs(offset-.62f)<.9f;
                        }
                    }
                    if(box&&forward>0&&forward<(cycle?1.02f:2*car.SizeFactor)&&Mathf.Abs(offset)>(cycle?1.02f:1.16f*car.SizeFactor)&&min>-.4f)penetration=true;
                    stable&=!penetration&&!float.IsNaN(forward)&&!float.IsInfinity(forward)&&(point-prev).sqrMagnitude<.75f*.75f&&vehicle.up.y>.55f;
                    prev=point;frames++;
                    max=Mathf.Max(max,forward);min=Mathf.Min(min,forward);side=Mathf.Max(side,Mathf.Abs(offset));
                    trace.AppendLine(System.FormattableString.Invariant($"{trial},{frame},{frame*.02f:F2},{point.x:F3},{point.y:F3},{point.z:F3},{forward:F3},{offset:F3},{speed:F3},{backing},{retained},{impact}"));
                    bool done=(!traffic||rearProgress>7&&rear.Ready)&&forward>=(timber?8:(box||traffic)?7:15)&&Mathf.Abs(offset)<4.5f;
                    bool firstReverse=(box||traffic)&&reversed&&!reverseShot&&min<-.4f;
                    if(firstReverse)reverseShot=true;
                    if(frame==92||gateShot||frame==hitFrame||frame==hitFrame+12||firstReverse||done||frame==899||!retained||!stable){
                        var centre=(traffic?(point+rearPrevious)*.5f:point)+Vector3.up*.6f;
                        // Keep both vehicles in shot even after they separate.
                        // Film the S-turn from the side not occluded by its gate.
                        float lateral=traffic?3.8f:gateShot&&chicane&&gateB?-2.35f:2.35f;
                        var offsetCam=right*lateral-f*1.85f+Vector3.up*(traffic?4.4f:2.9f);
                        if(traffic){
                            float radius=(point-rearPrevious).magnitude*.5f+1.86f;
                            float range=radius/Mathf.Sin(Mathf.Clamp(cam.fieldOfView*.5f,10,75)*Mathf.Deg2Rad);
                            offsetCam=offsetCam.normalized*Mathf.Max(offsetCam.magnitude,range);
                        }
                        var eye=centre+offsetCam;
                        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(centre-eye));
                        yield return wait;
                        SaveIndexFrame(folder,$"Course-{trial}-{frame:D3}",null);
                        if(box||traffic){
                            float range=traffic?(point-rearPrevious).magnitude*.95f+3.3f:4.9f;
                            Evidence($"Plan-{trial}-{frame:D3}",centre,Vector3.up,f,range,1.54f);
                        }
                    }
                    if(!retained||!stable)break;
                    if(done){cleared=true;break;}
                    yield return null;
                }
                bool down=timber&&felled();
                bool ok=stable&&retained&&ready&&cleared&&(traffic?queued>=.1f&&side>.85f:timber?impact&&down:box?reversed&&min<-.4f&&side>.85f:gateA&&gateB&&side>.4f);
                if(chicane){
                    ok&=firstX>.12f&&secondX<-.12f&&side<(cycle?3.15f:3.55f);
                    Debug.Log($"COURSE {trial} first={firstX:F2} second={secondX:F2} side={side:F2} pass={ok}");
                }
                if(traffic){
                    ok&=trafficSamples==frames*5&&riderSamples>0;
                    Debug.Log($"TRAFFIC-CLEAR samples={trafficSamples} seatedFrames={riderSamples} wallMm={wallMargin*1000:F1} gapMm={vehicleMargin*1000:F1} pass={ok}");
                }
                if(ok)passed++;
                if(traffic){
                    trafficPassed=ok;
                    Debug.Log($"COURSE queue={queued:F2} rear={rearProgress:F2} pass={ok}");
                    if(rear){rear.gameObject.SetActive(false);Destroy(rear.gameObject);}
                    if(follower){follower.gameObject.SetActive(false);Destroy(follower.gameObject);}
                }
                Debug.Log($"COURSE {trial} frames={frames} owned={retained} ready={ready} gates={gateA}/{gateB} penetration={penetration} stable={stable} reversed={reversed} min={min:F2} max={max:F2} side={side:F2} impact={impact} felled={down} pass={ok}");
                if(trial=="slalom"&&ok){
                    // The same moving rider gets a nearby objective, as when
                    // the squad switches to a contested point. Do not alter
                    // its velocity, pose, physics step or the obstacles.
                    arrivalTried=true;
                    var from=bike.transform.position;
                    var nearby=from+(target-from).normalized*5.75f;
                    float entrySpeed=Vector3.ProjectOnPlane(bike.Body.linearVelocity,Vector3.up).magnitude;
                    float dismountSpeed=float.PositiveInfinity;
                    bool landed=false,shown=false,safe=true;
                    int arrivalFrame=0;
                    for(;arrivalFrame<240;arrivalFrame++){
                        yield return null;
                        if(!actor||!bike||!actor.patrolBike||actor.Fallen){safe=false;break;}
                        actor.CourseRide(nearby,.02f);
                        safe&=!actor.Fallen&&actor.Health>0&&bike.CanRide&&bike.transform.up.y>.55f;
                        if(!safe)break;
                        if(bike.Dismounting&&float.IsInfinity(dismountSpeed))
                            dismountSpeed=Vector3.ProjectOnPlane(bike.Body.linearVelocity,Vector3.up).magnitude;
                        bool stepOff=!shown&&bike.Dismounting&&bike.DismountAge>=ValleyCycleReference.DismountDuration*.78f;
                        if(arrivalFrame==3||stepOff){
                            var lookAt=bike.transform.position+Vector3.up*.65f;
                            var eye=lookAt+right*2.7f-f*1.25f+Vector3.up*.88f;
                            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(lookAt-eye));
                            yield return wait;
                            SaveIndexFrame(folder,stepOff?"Arrival-step":"Arrival-brake",null);
                            shown|=stepOff;
                        }
                        if(!actor.patrolBike){
                            landed=!bike.Pilot&&Vector3.Distance(actor.Position,bike.transform.position)<1.6f&&
                                Physics.Raycast(actor.Position+Vector3.up*.12f,Vector3.down,.34f,
                                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                            break;
                        }
                    }
                    float gap=actor?Vector3.Distance(nearby,actor.Position):float.PositiveInfinity;
                    arrivalPassed=entrySpeed>2&&dismountSpeed<=.71f&&safe&&landed&&shown&&gap<6.45f;
                    Debug.Log($"ARRIVAL frame={arrivalFrame} entry={entrySpeed:F2} exit={dismountSpeed:F2} safe={safe} landed={landed} shown={shown} gap={gap:F2} at={(actor?actor.Position:from)} pass={arrivalPassed}");
                    if(!arrivalPassed)Debug.LogError("ARRIVAL rider failed controlled stop or dismount");
                }
                walls.SetActive(false);Destroy(walls);
                if(vehicle){vehicle.gameObject.SetActive(false);Destroy(vehicle.gameObject);}
                if(actor){actor.gameObject.SetActive(false);Destroy(actor.gameObject);}
                yield return null;
            }
            bool seatChecks=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--reboard-stress")>=0;
            int returned=0;
            if(seatChecks){
                player.GetComponent<ValleyYunmi>().ThirdPerson=true;
                foreach(bool tracks in new[]{false,true}){
                    string id=tracks?"track":"wheel";
                    if(!Lane(true,false,out var start,out var f)){
                        Debug.LogError($"REBOARD {id} no safe strip");continue;
                    }
                    var right=Vector3.Cross(Vector3.up,f);
                    var kit=new HouseKit();kit.Preset(tracks?5:3,tracks);
                    float scale=ValleyNajin.ChildScale;
                    var door=start-right*(1.67f*scale)-f*(.55f*scale);
                    player.Warp(door,Quaternion.LookRotation(f).eulerAngles.y);
                    var car=ValleyHouseArmor.Spawn(player,start,f,kit);
                    var obstacle=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    obstacle.transform.SetPositionAndRotation(start+f*(2.12f*scale+.25f)+Vector3.up*.88f,Quaternion.LookRotation(f));
                    obstacle.transform.localScale=new Vector3(2,2,.5f);
                    var finish=old.GetComponentInChildren<MeshRenderer>(true);
                    if(finish&&finish.sharedMaterial)obstacle.GetComponent<MeshRenderer>().sharedMaterial=finish.sharedMaterial;
                    Physics.SyncTransforms();
                    int phase=0,age=0,frames=0;
                    bool contact=false,backed=false,landed=false,boarded=false,stable=true;
                    float furthest=0;
                    for(int frame=0;frame<560;frame++){
                        var before=car.transform.position;
                        player.CourseDrive(phase==1?1:phase==2?-1:0,phase==4&&age==0||phase==5&&age==8);
                        Physics.SyncTransforms();
                        float movement=Vector3.Dot(car.transform.position-start,f);
                        stable&=(before-car.transform.position).sqrMagnitude<.36f*.36f&&movement<.72f;
                        furthest=Mathf.Max(furthest,movement);
                        int prior=phase;
                        if(phase==0&&car.Ready)phase=1;
                        else if(phase==1&&age>=43){
                            contact=furthest>.02f&&Mathf.Abs(car.Speed)<.2f;
                            phase=2;
                        }else if(phase==2&&movement<-.6f){backed=true;phase=3;}
                        else if(phase==3&&Mathf.Abs(car.Speed)<.05f)phase=4;
                        else if(phase==4&&!player.Car){
                            landed=!car.Human&&!car.Occupied&&car.CanReachDoor(player);
                            phase=5;
                        }else if(phase==5&&player.Car==car&&car.Ready){boarded=true;phase=6;}
                        frames=frame+1;
                        if(phase!=prior&&phase!=5||phase==5&&age==2||age==45&&phase>=4||frame==559){
                            var centre=car.transform.position+Vector3.up*.72f;
                            var eye=centre-right*4.8f-f*2.8f+Vector3.up*2.4f;
                            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(centre-eye));
                            yield return wait;
                            SaveIndexFrame(folder,$"Reboard-{id}-{phase}-{frame:D3}",null);
                            if(phase>=4)
                                Evidence($"Entry-{id}-{phase}-{frame:D3}",centre-right*.48f,-right+Vector3.up*.39f+f*.21f,Vector3.up,3.3f,1.83f);
                        }
                        if(boarded||!stable)break;
                        age=phase==prior?age+1:0;
                        yield return null;
                    }
                    bool pass=contact&&backed&&landed&&boarded&&stable;
                    Debug.Log($"REBOARD {id} frames={frames} contact={contact} reverse={backed} reachable={landed} seated={boarded} stable={stable} pass={pass}");
                    if(pass)returned++;
                    if(player.Car==car)car.Release();
                    car.gameObject.SetActive(false);Destroy(car.gameObject);
                    obstacle.SetActive(false);Destroy(obstacle);
                    yield return null;
                }
            }
            bool pedestrianChecks=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--pedestrian-stress")>=0;
            int separated=0;
            if(pedestrianChecks){
                foreach(bool tracks in new[]{false,true}){
                    string id=tracks?"track":"wheel";
                    if(!Lane(false,false,out var start,out var f)){
                        Debug.LogError($"PEDESTRIAN {id} no safe strip");continue;
                    }
                    var right=Vector3.Cross(Vector3.up,f);
                    player.Warp(start-f*145,0);
                    bool rabbit=player.StrategicView.HomeRabbit!=player.StrategicView.Restricted(start,false);
                    var driver=player.Facilities.CreateAnimationDemo();
                    driver.BeginPatrol(start-right*.38f,rabbit,player.transform,1);
                    driver.enabled=false;driver.ArmForMatch();driver.Dispatch(start,1);
                    driver.raidGoal=start+f*22;
                    var kit=new HouseKit();kit.Preset(tracks?5:3,tracks);
                    var car=ValleyHouseArmor.Spawn(player,start,f,kit,driver);
                    for(int tick=0;tick<150&&!car.Ready;tick++){driver.AdvancePatrol(.02f);yield return null;}
                    var origin=car.transform.position;
                    f=car.transform.forward;
                    float scale=car.SizeFactor,step=tracks?.69f:.235f;
                    var witness=player.Facilities.CreateAnimationDemo();
                    witness.BeginPatrol(origin,rabbit,player.transform,1);
                    witness.enabled=false;
                    var cap=witness.CourseCapsule;
                    var radius=cap.radius*cap.transform.lossyScale.x;
                    cap.transform.SetPositionAndRotation(origin+f*(1.83f*scale+radius-.025f),car.transform.rotation);
                    // Independent narrow-phase check. This disabled box does not
                    // join the driving world or provide an obstacle of its own.
                    var probe=new GameObject("Chassis witness").AddComponent<BoxCollider>();
                    probe.enabled=false;
                    probe.size=new Vector3(1.872f*scale,2.40f*scale-step,3.66f*scale);
                    float Depth(){
                        var centre=car.transform.position+car.transform.up*(1.33f*scale+step*.5f);
                        return Physics.ComputePenetration(probe,centre,car.transform.rotation,cap,
                            cap.transform.position,cap.transform.rotation,out _,out float depth)?depth:0;
                    }
                    Physics.SyncTransforms();
                    float initial=Depth(),last=initial,worst=0,retreat=0,approach=0;
                    bool held=car.Ready&&initial>.020f&&initial<.030f;
                    void CapturePair(string stage)=>Evidence($"Pedestrian-{id}-{stage}",origin+Vector3.up*.68f+f*.45f,
                        right+Vector3.up*.42f,Vector3.up,3.6f,4);
                    CapturePair("start");
                    int attempts=0;
                    for(;attempts<320&&held&&retreat<.42f;attempts++){
                        driver.AdvancePatrol(.02f);
                        float now=Depth();
                        worst=Mathf.Max(worst,now-last);
                        held&=car.ReviewDriver(driver)&&car.Ready&&now<=last+.0001f;
                        retreat=Vector3.Dot(origin-car.transform.position,f);
                        last=now;
                        yield return null;
                    }
                    CapturePair("escape");
                    // Drive at the same actor again. A fresh collision must
                    // still stop the bumper, with no new overlap or crossing.
                    if(held&&retreat>=.42f&&last==0){
                        for(int tick=0;tick<140;tick++){
                            car.Drive(.02f,.18f,0,false,false,false,false,false);
                            driver.CourseCapsule.transform.SetPositionAndRotation(car.Rider,car.Facing);
                            float along=Vector3.Dot(car.transform.position-origin,f);
                            approach=Mathf.Max(approach,along+retreat);
                            held&=car.ReviewDriver(driver)&&Depth()==0&&along<0;
                            yield return null;
                        }
                    }
                    CapturePair("stop");
                    bool pass=held&&retreat>=.42f&&last==0&&approach>.22f&&Mathf.Abs(car.Speed)<.1f;
                    Debug.Log($"PEDESTRIAN {id} initialMm={initial*1000:F2} riseMm={worst*1000:F3} ticks={attempts} retreat={retreat:F2} approach={approach:F2} held={held} pass={pass}");
                    if(pass)separated++;else Debug.LogError($"PEDESTRIAN {id} recovery failed");
                    Destroy(probe.gameObject);
                    foreach(var go in new[]{car.gameObject,witness.gameObject,driver.gameObject}){
                        go.SetActive(false);Destroy(go);
                    }
                    yield return null;
                }
            }
            Time.captureDeltaTime=clock;
            File.WriteAllText(Path.Combine(folder,"mobility.csv"),trace.ToString());
            Debug.Log($"COURSE passed={passed}/{courses.Length} traffic={trafficPassed}");
            if(!arrivalTried)Debug.LogError("ARRIVAL missing slalom finish, pass=False");
            Application.Quit(passed==courses.Length&&arrivalPassed&&(!seatChecks||returned==2)&&(!pedestrianChecks||separated==2)?0:1);
        }
    }
}
