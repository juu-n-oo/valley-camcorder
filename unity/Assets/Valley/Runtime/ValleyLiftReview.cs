using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyLift
    {
        internal Vector3 Forward=>front;
        internal bool Reversed=>run.Reopens>0;
        internal bool Closing=>run.State==LiftDispatch.Phase.Closing;
        internal bool Reflecting(ValleyGuestMirror glass)=>glass&&glass.Reflecting(silver.transform);
        internal bool Pending(int floor)=>run.Lit(floor);
        // Use the same ray and hit mask as E. No requests or focus
        // changes: these probes cover every physical plate, not a count
        // derived from the number of floors.
        int VerifyKeys(ref int missed)
        {
            int checkedKeys=0;
            int errors=0;
            float eyes=1.51f*ValleyNajin.ChildScale+.015f;
            void TestKey(int landing,int code)
            {
                Vector3 origin=(landing==0?sill+Vector3.up*Height-front*1.32f:Lobby(landing))+Vector3.up*eyes;
                Vector3 direction=(KeyCentre(landing,code)-origin).normalized;
                if(AimAt(origin,direction,out var hit,false)&&hit.car==this&&hit.landing==landing&&hit.key==code){
                    checkedKeys++;
                    return;
                }
                errors++;
                if(errors<=2)Debug.LogError($"LIFT {Number} wrong switch {landing}/{code} got {hit.landing}/{hit.key}");
            }
            for(int floor=1;floor<=Floors;floor++){
                TestKey(0,floor);
                if(floor<Floors)TestKey(floor,18);
                if(floor>1)TestKey(floor,19);
            }
            TestKey(0,16);
            TestKey(0,17);
            missed+=errors;
            return checkedKeys;
        }

        internal bool FaceInPane(Camera camera)
        {
            var p=Relative(camera.transform.position);
            float y=p.y-Height;
            // A plane mirror reflects the eye to itself at the same height.
            // Check a band extending down to the cheeks and up over the mask.
            float left=MirrorHalfWidth-Mathf.Abs(p.x);
            float under=y-(MirrorY-MirrorHalfHeight);
            float above=MirrorY+MirrorHalfHeight-y;
            Vector3 centre=silver.transform.position;
            var screen=camera.WorldToViewportPoint(centre+Vector3.up*(y-MirrorY)+across*p.x);
            bool seen=left>.12f&&under>.10f&&above>.10f&&screen.z>0&&
                screen.x>.12f&&screen.x<.88f&&screen.y>.12f&&screen.y<.88f;
            Debug.Log($"LIFT MIRROR eye={y:F3} overSill={under:F3} belowTop={above:F3} side={left:F3} screen={screen:F3} pass={seen}");
            return seen;
        }

        internal bool LevelTest(int floor,bool open)
        {
            // Verify the finished lobby floor, the threshold, and a ray
            // through the actual leaves. It must stop on this landing's
            // steel when the car is not behind the door.
            var start=Landing(floor)+across*.138f;
            var ray=start+front*.54f+Vector3.up*1.052f;
            bool hit=Physics.Raycast(ray,-front,out var panel,1.18f,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            bool own=hit&&(panel.transform==gates[floor].left||panel.transform==gates[floor].right);
            if(open?hit:!own){
                Debug.LogError($"LIFT {Number} portal {floor} open={open} hit={(hit?panel.collider.name:"none")} at={ray:F3}");
                return false;
            }
            bool Foot(float z,Collider expected)
            {
                var origin=start+front*z+Vector3.up*.63f;
                if(Physics.Raycast(origin,Vector3.down,out var slab,.81f,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)&&Mathf.Abs(slab.point.y-start.y)<.042f&&slab.normal.y>.97f&&
                    (!expected||expected==slab.collider))return true;
                Debug.LogError($"LIFT {Number} floor {floor} probe={z:F2} found={slab.collider?.name} y={slab.point.y:F3} expected={start.y:F3}");
                return false;
            }
            return Foot(.82f,null)&&Foot(-.065f,gates[floor].floor)&&(!open||Foot(-1.05f,gates[0].floor));
        }

        // Developer-only empty-car sweep. The same controller, transforms,
        // gates and collision shapes as gameplay are sampled at every level
        // in both directions. No avatar is warped between landings.
        internal static bool Sweep(ValleyPlayer player)
        {
            if(!CheckAll())return false;
            foreach(var n in player.rivals)if(n){
                Debug.LogError("LIFT sweep needs --match-npcs 0");return false;
            }
            int tested=0,visits=0,phases=0,keys=0,missed=0,steps=0;
            bool valid=true;
            ResetAll();
            Physics.SyncTransforms();
            for(int i=0;i<bank.Count;i++){
                var car=bank[i];
                if(car.Contains(player.transform.position))return false;
                keys+=car.VerifyKeys(ref missed);
                for(int f=1;f<=car.Floors;f++){
                    valid&=car.LevelTest(f,false);
                    valid&=!car.SillSupport(car.Landing(f)-car.front*.1425f,out _);
                    tested++;
                }
                var top=car.Landing(car.Floors)-car.front*1.16f+Vector3.up*1.31f;
                if(!Physics.Raycast(top,Vector3.down,out var hit,car.Floors*LiftDispatch.Pitch,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.transform!=car.cabin){
                    Debug.LogError($"LIFT {car.Number} obstructed shaft at {hit.point:F2} by {hit.collider?.name}");
                    valid=false;
                }
            }
            try{
                for(int direction=1;direction>=-1;direction-=2){
                    for(int k=direction>0?0:1;k<15;k++){
                        for(int i=0;i<bank.Count;i++){
                            var car=bank[i];
                            if(k>=car.Floors)continue;
                            int goal=direction>0?k+1:car.Floors-k;
                            int call=goal==car.Floors?-1:goal==1?1:direction;
                            valid&=car.run.Ask(goal,call);
                            for(int step=0;!car.IsOpen(goal)&&step<520;step++){
                                car.StepCar(.043f,0);
                                phases++;
                                valid&=!car.Moving||car.Door==0;
                            }
                            valid&=car.IsOpen(goal)&&car.Ready();
                        }
                        Physics.SyncTransforms();
                        for(int i=0;i<bank.Count;i++){
                            var car=bank[i];
                            if(k>=car.Floors)continue;
                            int goal=direction>0?k+1:car.Floors-k;
                            valid&=car.LevelTest(goal,true);
                            var seam=car.Landing(goal)-car.front*.1425f;
                            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){
                                var foot=seam+car.across*(x*.21f)+car.front*(z*.00245f);
                                if(car.SillSupport(foot,out var support)&&Mathf.Abs(foot.y-support.point.y)<.003f)steps++;
                                else valid=false;
                            }
                            valid&=!car.SillSupport(seam+car.across*.61f,out _);
                            valid&=!car.SillSupport(seam+Vector3.up*LiftDispatch.Pitch,out _);
                            if(k!=0)valid&=car.LevelTest(goal-direction,false);
                            visits++;
                        }
                    }
                }
            }finally{ResetAll();Physics.SyncTransforms();}
            int lit=0;bool restored=true;
            foreach(var car in bank){
                restored&=car.Ready()&&car.Queue==0&&car.Door==0&&car.Floor==1;
                lit+=car.Floors+(car.Floors-1)*2+2;
            }
            valid&=restored&&keys==lit&&missed==0;
            Debug.Log($"LIFT SWEEP cars={bank.Count} landings={tested} controls={keys} expected={lit} missed={missed} visits={visits} sillSteps={steps} ticks={phases} restored={restored} pass={valid&&visits==2*tested-bank.Count}");
            return valid&&visits==2*tested-bank.Count;
        }
    }
    public sealed partial class ValleyTape
    {
        bool liftChecks;
        IEnumerator ReviewLifts(ValleyQuarter estate,string folder)
        {
            liftChecks=false;
            bool ok=estate&&ValleyLift.CheckAll();
            void Check(bool test,string label)
            {
                if(test)return;
                Debug.LogError("LIFT REVIEW "+label);
                ok=false;
            }
            var frame=new WaitForEndOfFrame();
            void Save(string label)=>SaveIndexFrame(folder,"Lift-"+label,null);
            if(!ok){Check(false,"missing car or stop");yield break;}
            ok&=ValleyLift.Sweep(player);
            int.TryParse(BattleRules.Param("--lift-number"),out int number);
            var car=ValleyLift.Find(number==0?301:number);
            if(!car){Check(false,"unknown building");yield break;}
            if(!car.Usable){Check(false,"inactive");yield break;}
            var axis=car.Forward;
            Transform eye=player.view.transform;
            float Sill()=>car.Landing(1).y+car.Height;
            float Progress()=>Vector3.Dot(player.transform.position-car.Landing(1),axis);
            IEnumerator Face(Vector3 target)
            {
                for(int i=0;i<16;i++){
                    var q=Quaternion.LookRotation(target-eye.position).eulerAngles;
                    float yaw=Mathf.DeltaAngle(eye.eulerAngles.y,q.y);
                    float pitch=Mathf.DeltaAngle(eye.eulerAngles.x,q.x);
                    if(Mathf.Abs(yaw)<.12f&&Mathf.Abs(pitch)<.12f)break;
                    var gain=Mathf.Max(.12f,player.mouseGain);
                    player.rideControls=new ValleyPlayer.Controls{look=new(yaw/(gain*2.14f),-pitch/(gain*2.07f))};
                    yield return null;
                }
                player.rideControls=default;
                yield return null;
            }
            IEnumerator Walk(Vector3 goal)
            {
                float deadline=Time.realtimeSinceStartup+6;
                while(Time.realtimeSinceStartup<deadline){
                    var v=goal-player.transform.position;v.y=0;
                    if(v.sqrMagnitude<.042f*.042f)break;
                    v=Vector3.ClampMagnitude(v*1.69f,.785f);
                    player.rideControls=new ValleyPlayer.Controls{move=new(Vector3.Dot(v,player.transform.right),
                        Vector3.Dot(v,player.transform.forward))};
                    yield return null;
                }
                player.rideControls=default;
                for(int i=0;i<6;i++)yield return null;
                Check(Vector3.ProjectOnPlane(player.transform.position-goal,Vector3.up).sqrMagnitude<.13f*.13f,
                    $"walking target {goal:F3} actual {player.transform.position:F3}");
            }
            IEnumerator Press(int level,int code,string label=null)
            {
                yield return Face(car.KeyCentre(level,code));
                bool pointed=ValleyLift.Aim(player.view,out var key)&&key.car==car&&key.key==code&&key.landing==level;
                Check(pointed,$"missed {level}/{code} selected={key.landing}/{key.key} eye={eye.position:F3} goal={car.KeyCentre(level,code):F3}");
                if(!pointed)yield break;
                player.rideControls=new ValleyPlayer.Controls{interact=true,interactHeld=true};
                yield return null;
                player.rideControls=default;
                yield return null;
                if(label!=null){yield return frame;Save(label);}
            }

            // One developer spawn outside the first floor door. All subsequent
            // travel is driven by ordinary look, movement and interaction input.
            player.rideControls=default;
            player.Warp(car.Lobby(1)+axis*.68f,Quaternion.LookRotation(-axis).eulerAngles.y,5);
            for(int i=0;i<9;i++)yield return null;
            yield return frame;Save("00-Hall");
            yield return Walk(car.Lobby(1));
            yield return Press(1,18,"01-Call");
            float timeout=Time.realtimeSinceStartup+6;
            while(!car.IsOpen(1)&&Time.realtimeSinceStartup<timeout)yield return null;
            Check(car.IsOpen(1),"failed hall call");
            if(!car.IsOpen(1))yield break;
            yield return Face(car.Landing(1)-axis*.9f+Vector3.up*1.376f);
            yield return frame;Save("02-Car");
            yield return Walk(car.Landing(1)+axis*.391f);
            timeout=Time.realtimeSinceStartup+7;
            while(!car.Closing&&Time.realtimeSinceStartup<timeout)yield return null;
            yield return Walk(car.Landing(1)-axis*.105f);
            timeout=Time.realtimeSinceStartup+4;
            while(!car.IsOpen(1)&&Time.realtimeSinceStartup<timeout)yield return null;
            Check(car.Reversed&&car.IsOpen(1),"door obstruction");
            yield return Walk(car.Landing(1)-axis*1.32f);
            Check(car.Contains(player.transform.position),"boarding");
            if(!car.Contains(player.transform.position)){yield return frame;Save("03-Failed");yield break;}
            yield return Face(car.Landing(1)+axis*ValleyLift.MirrorZ+Vector3.up*1.101f);
            yield return null;
            yield return frame;Save("03-Mirror");
            var glass=player.world.GetComponent<ValleyGuestMirror>();
            bool reflection=car.Reflecting(glass);
            Check(reflection,"inactive mirror");
            Check(car.FaceInPane(player.view),"eye outside reflected pane");
            yield return Press(0,16);
            yield return Face(car.Landing(1)+Vector3.up*1.31f);
            yield return frame;Save("04-Fascia");
            yield return Press(0,3);
            yield return Press(0,2,"05-Queue");
            Check(car.Queue==2&&car.Pending(2)&&car.Pending(3),"two-floor selection");
            yield return Press(0,17);
            yield return Face(car.Landing(1)+Vector3.up*1.59f);
            var log=new StringBuilder("frame,time,floor,door,z,motor,base,foot,eye,relativeMm,queue\n");
            float feet=player.transform.position.y-Sill(),baseline=eye.position.y-Sill();
            int up=0,down=0,stops=0;
            float error=0,top=0,headroom=99;
            bool drift=false;
            IEnumerator Leg(int destination,string shot)
            {
                bool shotTaken=false,walked=false;
                float deadline=Time.realtimeSinceStartup+17;
                int dir=destination>car.Floor?1:-1;
                while(!car.IsOpen(destination)&&Time.realtimeSinceStartup<deadline){
                    float y=Sill(),foot=player.transform.position.y-y,look=eye.position.y-y;
                    float dy=Mathf.Abs(foot-feet);
                    if(car.Moving){
                        if(dir>0)up++;else down++;
                        error=Mathf.Max(error,dy);
                        top=Mathf.Max(top,Mathf.Abs(look-baseline));
                        headroom=Mathf.Min(headroom,2.15f-look);
                        drift|=!car.Contains(player.transform.position);
                        float left=Mathf.Abs(car.Landing(destination).y-y);
                        if(!shotTaken&&left<1.52f){
                            shotTaken=true;
                            yield return frame;Save(shot+"-Run");
                        }
                        // Rotate and take short lateral steps on the way down.
                        // This must not cancel the carrier or the head controls.
                        if(dir<0){
                            float bend=Mathf.Sin(Mathf.PI*Mathf.Clamp01(left/(2*LiftDispatch.Pitch)));
                            Vector3 side=Vector3.Cross(Vector3.up,axis);
                            Vector3 goal=car.Landing(1)-axis*1.32f+side*(bend*.23f);
                            Vector3 steer=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(goal-player.transform.position,Vector3.up)*2,.42f);
                            float desired=Quaternion.LookRotation(axis).eulerAngles.y+39*bend;
                            float scan=Mathf.DeltaAngle(eye.eulerAngles.y,desired)/(Mathf.Max(.12f,player.mouseGain)*2.14f);
                            player.rideControls=new ValleyPlayer.Controls{
                                move=new(Vector3.Dot(steer,player.transform.right),Vector3.Dot(steer,player.transform.forward)),
                                look=new(scan,0)};
                            walked|=Mathf.Abs(Vector3.Dot(player.transform.position-car.Landing(1),side))>.08f;
                        }
                    }else player.rideControls=default;
                    log.AppendLine(System.FormattableString.Invariant($"{Time.frameCount},{Time.time:F3},{car.Floor},{car.Door:F4},{Progress():F4},{(car.Moving?1:0)},{y:F5},{foot:F5},{look:F5},{dy*1000:F3},{car.Queue}"));
                    yield return null;
                }
                player.rideControls=default;
                Check(car.IsOpen(destination)&&car.Contains(player.transform.position)&&shotTaken,$"ride {destination} {car.Status}");
                if(dir<0)Check(walked,"lateral control during descent");
                if(car.IsOpen(destination))stops++;
                yield return frame;Save(shot+"-Open");
                Debug.Log($"LIFT LEG destination={destination} control={walked} pos={player.transform.position:F3} status={car.Status}");
            }
            yield return Leg(2,"06-Second");
            Check(!car.Pending(2)&&car.Pending(3),"intermediate stop");
            yield return Leg(3,"07-Third");
            if(car.IsOpen(3)){
                yield return Walk(car.Lobby(3));
                Check(!car.Contains(player.transform.position)&&Mathf.Abs(player.transform.position.y-car.Landing(3).y)<.10f,"third-floor exit");
                yield return frame;Save("08-ThirdLobby");
                yield return Press(3,19);
                timeout=Time.realtimeSinceStartup+6;
                while(!car.IsOpen(3)&&Time.realtimeSinceStartup<timeout)yield return null;
                yield return Walk(car.Landing(3)-axis*1.32f);
                Check(car.Contains(player.transform.position),"return boarding");
                yield return Press(0,1);
                yield return Press(0,17);
                yield return Face(car.Landing(3)+Vector3.up*1.405f);
                yield return Leg(1,"09-Return");
                if(car.IsOpen(1)){
                    yield return Walk(car.Lobby(1));
                    yield return frame;Save("10-Exit");
                }
            }
            File.WriteAllText(Path.Combine(folder,"LiftRide.csv"),log.ToString());
            Check(stops==3&&up>0&&down>0&&error<.055f&&!drift&&headroom>.025f,"rider stability");
            Check(car.IsOpen(1)&&!car.Contains(player.transform.position)&&
                Mathf.Abs(player.transform.position.y-car.Landing(1).y)<.10f,"return exit");
            liftChecks=ok;
            Debug.Log($"LIFT REVIEW building={car.Number} stops={stops} up={up} down={down} obstruct={car.Reversed} reflection={reflection} maxFootMM={error*1000:F4} maxEyeMM={top*1000:F2} headroom={headroom:F3} pass={ok}");
        }
    }
}
