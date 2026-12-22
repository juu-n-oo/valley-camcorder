#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        internal void ResetImpactReview(Vector3 spot){
            if(BicycleFall){BicycleFall.gameObject.SetActive(false);Destroy(BicycleFall.gameObject);}
            BicycleFall=null;body.enabled=true;stumbleTime=drowningTime=rewindTime=0;Health=100;killer=null;Warp(spot,0);
        }
    }
    internal sealed partial class ValleyCharacterDemo
    {
        internal float HelmetTop(Transform frame){
            float max=0;
            foreach(var v in plates[0].GetComponent<MeshFilter>().sharedMesh.vertices)
                max=Mathf.Max(max,frame.InverseTransformPoint(plates[0].transform.TransformPoint(v)).y);
            return max;
        }
        internal void ReviewPost(Vector3 point){overwatch=true;perch=point;postUntil=Time.time+10;memory=5;lastSeen=visitor.position;}
        internal bool HasPost=>overwatch;
        internal void SetTrialGun(int id){EquipToy(id);remaining=1;cooldown=patrolBike.Ready?.85f:3.4f;memory=6;squadSlot=0;}
        internal string TrialStatus=>$"{State} {Throws} {Rounds} {RefillCycles} aim{mountedAim} cover{UsingCover} high{overwatch} {Position}";
        internal void ReviewLoad(int id){
            if(id==3){
                patrolCase=ValleyFlagCase.Issue(guide,this);
                for(int k=0;k<110;k++)patrolCase.PatrolStep(.02f,joints[12].position,body.rotation,visitor.position,false);
                patrolCase.ReviewEmpty();squadSlot=2;
            }else{EquipToy(id);remaining=0;memory=4;}
        }
        static readonly System.Collections.Generic.Dictionary<Mesh,Vector3[]> points=new();
        static Vector3[] Points(Mesh mesh){
            if(points.TryGetValue(mesh,out var v))return v;
            using var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var buffer=new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount,Unity.Collections.Allocator.Temp);
            data[0].GetVertices(buffer);
            return points[mesh]=buffer.ToArray();
        }
        internal float[] SampleKit(int id){
            Vector3 l,r;
            Transform gun;
            float le,re;
            if(id==3){
                gun=patrolCase.Root;
                l=patrolCase.Left.Point;r=patrolCase.Right.Point;
                le=Vector3.Distance(l,joints[8].TransformPoint(0,-.063f,.018f));
                re=Vector3.Distance(r,joints[14].TransformPoint(0,-.063f,.018f));
            }else{
                gun=matchProp;
                l=magazines[id].TransformPoint(holds[id])-body.right*.026f;
                r=gun.TransformPoint(ValleyGearAssets.Point(guide.Equipment.Assets.Data.gears[id].grip));
                le=Vector3.Distance(l,joints[8].TransformPoint(palmOffset));
                re=Vector3.Distance(r,joints[14].TransformPoint(palmOffset));
            }
            int chest=0,book=0,verts=0;float nearest=1;
            foreach(var m in gun.GetComponentsInChildren<MeshFilter>()){
                var mesh=m.sharedMesh;
                if(!mesh)continue;
                var toChest=joints[3].worldToLocalMatrix*m.transform.localToWorldMatrix;
                foreach(var v in Points(mesh)){
                    verts++;var p=toChest.MultiplyPoint3x4(v);
                    if(p.y>-.46f&&p.y<.07f&&p.x*p.x/.04f+p.z*p.z/.0196f<1)chest++;
                    if(look.torso==2&&Mathf.Abs(p.x)<.21f&&Mathf.Abs(p.y+.159f)<.245f){nearest=Mathf.Min(nearest,p.z);if(Mathf.Abs(p.z-.195f)<.0475f)book++;}
                }
            }
            return new float[]{le,re,chest,book,verts,refillPhase,item,nearest,patrolCase?patrolCase.Reserve:-1};
        }
        internal bool OnBike(ValleyBicycle bike){
            intent=bike;bike.Claim=this;rideDelay=3;
            CycleMove(.02f,Position,bike.Forward*30,false,out _);
            return patrolBike;
        }
        internal bool PickingUp=>disarmed>0;
        internal void ReviewTrauma()=>Wound(joints[7].position,Vector3.right,32,false,true);
        internal void HitReview(Vector3 axis,bool leg=false){
            var point=body.position+Vector3.up*(leg?.54f:1.47f);
            if(leg){ToyContact(point,axis,3,patrolCollider);ToyContact(point,axis,3,patrolCollider);}
            else ReactToImpact(point,axis,19);
        }
        internal Vector3 HipVelocity=>physicalBones[1].linearVelocity;
        internal void MobilePose(float dt,bool refill){
            mountedAim=true;cooldown=0;
            State=refill?MatchState.Refill:MatchState.Chase;
            if(refill){remaining=0;AnimateRefill(true,dt);}
            ReviewRide();RideCombat(dt);
        }
        internal void ReturnBike()=>ReleaseBike();
        internal int Rounds=>remaining;
        internal void ReviewRide(){
            for(int j=0;j<joints.Length;j++){
                int address=(j+2)*PoseWidth;
                joints[j].SetLocalPositionAndRotation(Point(poses,address),Turn(poses,address));
            }
            RidePose();
        }
        internal float GripGap(){
            if(!patrolBike||!patrolBike.Ready||patrolBike.Dismounting)return 0;
            return Mathf.Max(Vector3.Distance(joints[8].TransformPoint(palmOffset),patrolBike.Steered(new Vector3(.245f,.97f,.304f))),
                Vector3.Distance(joints[14].TransformPoint(palmOffset),patrolBike.Steered(new Vector3(-.245f,.97f,.304f))));
        }
    }
    public sealed class ValleyPatrolReview:MonoBehaviour
    {
        string folder;
        Camera cam;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"--valley-patrol-review");
            if(i<0)return;
            var run=new GameObject("School kit review").AddComponent<ValleyPatrolReview>();
            run.folder=args[i+1];Directory.CreateDirectory(Path.Combine(run.folder,"clip"));
            run.StartCoroutine(run.Check());
        }
        IEnumerator Check(){
            var run=Environment.GetCommandLineArgs().Contains("--field-check")?FieldCheck():Environment.GetCommandLineArgs().Contains("--patrol-hour")?Battle():Review();
            while(true){
                try{if(!run.MoveNext())break;}
                catch(Exception e){Debug.LogException(e);UnityEditor.EditorApplication.Exit(1);yield break;}
                yield return run.Current;
            }
            UnityEditor.EditorApplication.Exit(0);
        }
        Color32[] Snap(int id,Vector3 center,Vector3 offset,float fov=39){
            int w=id>=100?800:1280,h=w*3/4;
            cam.transform.SetPositionAndRotation(center+offset,Quaternion.LookRotation(-offset));
            cam.fieldOfView=fov;cam.aspect=(float)w/h;
            cam.rect=new Rect(0,0,1,1);
            var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
            var target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var prev=RenderTexture.active;
            RenderPipeline.SubmitRenderRequest(cam,new RenderPipeline.StandardRequest{destination=target});
            RenderTexture.active=target;tex.ReadPixels(new Rect(0,0,w,h),0,0,false);
            RenderTexture.active=prev;
            var pixels=id<0?tex.GetPixels32():null;
            if(id>=100)File.WriteAllBytes(Path.Combine(folder,"clip",$"{id:D3}.jpg"),tex.EncodeToJPG(92));
            else if(id>=0)File.WriteAllBytes(Path.Combine(folder,$"{id:D2}.png"),tex.EncodeToPNG());
            Destroy(tex);RenderTexture.ReleaseTemporary(target);
            return pixels;
        }
        void CheckPrint(LODGroup group){
            var obj=group.gameObject;
            var render=group.GetLODs()[0].renderers[0];
            int mask=cam.cullingMask,layer=obj.layer;
            float far=cam.farClipPlane;
            bool occlusion=cam.useOcclusionCulling;
            int Compare(float distance){
                var focus=render.bounds.center;
                var eye=obj.transform.forward*distance;
                render.enabled=true;
                var on=Snap(-1,focus,eye);
                render.enabled=false;
                var off=Snap(-1,focus,eye);
                render.enabled=true;
                int changed=0;
                for(int i=0;i<on.Length;i++)
                    if(Mathf.Abs(on[i].r-off[i].r)+Mathf.Abs(on[i].g-off[i].g)+Mathf.Abs(on[i].b-off[i].b)>30)changed++;
                return changed;
            }
            try{
                obj.layer=30;cam.cullingMask=1<<30;cam.useOcclusionCulling=false;cam.farClipPlane=1800;
                int first=Compare(1.2f),distant=Compare(1200),again=Compare(1.2f);
                File.WriteAllText(Path.Combine(folder,"print.txt"),$"print pixels near {first} far {distant} return {again}");
            }finally{
                render.enabled=true;obj.layer=layer;cam.cullingMask=mask;
                cam.useOcclusionCulling=occlusion;cam.farClipPlane=far;
            }
        }

        IEnumerator CheckRespawn(ValleyPlayer player){
            var rules=SchoolRules.Current;
            float oldShare=rules.newShare;
            int oldPopulation=player.valleyPopulation;
            try{
                player.schoolRange=false;player.valleyPopulation=1;rules.newShare=1;
                player.Warp(ValleyManifest.Point(player.world.Map.spawn),0);
                player.BeginCrowd();
                player.Encounters(.05f);
                for(int i=0;i<10;i++){
                    var actor=player.rivals[0];
                    Test(actor&&actor.look!=null&&!actor.Fallen,"rival spawn");
                    int seed=actor.look.seed;
                    actor.ReactToImpact(actor.Position+Vector3.up,Vector3.forward,250);
                    Test(actor.Fallen,"fall");
                    int ticks=0;
                    for(;ticks<400;ticks++){
                        player.Encounters(.05f);
                        if(player.rivals[0]&&player.rivals[0]!=actor)break;
                    }
                    yield return null;
                    var next=player.rivals[0];
                    Test(!actor&&next&&next.look!=null&&next.look.seed!=seed&&next.Health>0&&!next.Fallen,"auto respawn");
                    File.AppendAllText(Path.Combine(folder,"respawns.csv"),$"{i+1},{seed},{next.look.seed},{(ticks+1)*.05f:F2},{next.Health}\n");
                }
            }finally{rules.newShare=oldShare;player.valleyPopulation=oldPopulation;}
        }

        static void Test(bool ok,string test){if(!ok)throw new Exception(test);}
        IEnumerator LiveMap(ValleyPlayer user,ValleyBicycle cycle){
            cam=user.view;
            Time.captureDeltaTime=Time.fixedDeltaTime=.02f;
            void Log(string line)=>File.AppendAllText(Path.Combine(folder,"live.txt"),line+"\n");
            bool Floor(Vector3 p,out Vector3 q){
                q=p;
                if(!Physics.Raycast(p+Vector3.up*1.9f,Vector3.down,out var h,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||h.normal.y<.94f)return false;
                q=h.point;return !user.world.Map.RiverAbove(q)&&!Physics.CheckCapsule(q+Vector3.up*.42f,q+Vector3.up*1.6f,.38f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            }
            ValleyCharacterDemo Actor(Vector3 p,int role){
                var n=user.Facilities.CreateAnimationDemo();
                n.BeginPatrol(p,false,user.transform,1);n.enabled=false;n.ArmForMatch();n.Dispatch(p,role);
                n.Figure.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(user.transform.position-p,Vector3.up));
                return n;
            }
            var spot=Vector3.zero;var dir=Vector3.forward;int length=0;
            foreach(var station in user.stations){
                if(!Floor(station,out var start))continue;
                for(int k=0;k<36;k++){
                    var v=Quaternion.Euler(0,10*k,0)*Vector3.forward;
                    var last=start;
                    for(int j=1;j<=75;j++){
                        var next=last+v;
                        if(!Floor(next,out var w)||Mathf.Abs(w.y-last.y)>.095f||Physics.SphereCast(last+Vector3.up*.58f,.38f,v,out _,1,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))break;
                        last=w;if(j>length){length=j;spot=start;dir=v;}
                    }
                }
                if(length==75)break;
            }
            Log($"track {spot} {dir} {length}");
            var turn=Quaternion.LookRotation(dir);
            var wait=new WaitForFixedUpdate();
            void Place(ValleyBicycle b){
                b.Body.interpolation=RigidbodyInterpolation.None;
                b.transform.SetPositionAndRotation(spot+Vector3.up*.055f,Quaternion.LookRotation(-dir));
                b.Body.position=b.transform.position;b.Body.rotation=b.transform.rotation;
                b.Body.linearVelocity=b.Body.angularVelocity=Vector3.zero;Physics.SyncTransforms();
            }
            bool positions=Environment.GetCommandLineArgs().Contains("--positions-only");
            user.Equipment.StowImmediately();
            if(!positions)for(int id=0;id<3;id++){
                Floor(spot+dir*Mathf.Min(23,length-1),out var goal);
                user.Warp(goal,turn.eulerAngles.y+180);
                Place(cycle);
                var n=cycle.Pilot;
                n.Figure.SetPositionAndRotation(spot,turn);
                user.Equipment.StowImmediately();
                n.SetTrialGun(id);
                for(int j=0;j<270;j++){
                    n.AdvancePatrol(.02f);
                    if(j%20==0)Log($"npc {id} {j} {n.TrialStatus} {cycle.Body.linearVelocity.magnitude:F2} {cycle.Ready}");
                    if(j%4==0)Snap(100+id*100+j/4,cycle.Body.position+Vector3.up*1.1f,turn*new Vector3(-1.87f,.52f,1.72f),48);
                    yield return wait;
                    if(!cycle.Pilot||n.RefillCycles>id&&j>128)break;
                }
                if(!cycle.Pilot)break;
            }
            if(cycle.Pilot)cycle.Pilot.ReturnBike();
            var cars=FindObjectsByType<ValleyFixture>();
            foreach(bool van in new[]{false,true}){
                bool success=false;int attempts=0;
                foreach(var c in cars.Where(c=>van?c.name=="Starex body":c.kind=="carBody"&&c.name.StartsWith("Sonata ")).OrderBy(c=>c.transform.position.x)){
                    var t=c.transform;
                    foreach(int side in new[]{1,-1}){
                        if(!Floor(t.TransformPoint(side*1.48f,0,.19f),out var pos)||!Floor(pos-t.forward*10,out var target))continue;
                        user.ResetImpactReview(target);user.Warp(target,t.eulerAngles.y);Physics.SyncTransforms();
                        var group=new[]{Actor(pos,3),Actor(pos+t.right*side*2.4f,2),Actor(pos+t.right*side*3.8f,0)};
                        int frames=0,blocked=0;
                        for(int j=0;j<185;j++){
                            foreach(var member in group)member.AdvancePatrol(.02f);
                            var n=group[0];
                            if(n.ActiveCover&&n.ActiveCover.EntryClear){
                                frames++;
                                if(n.UsingCover)blocked++;
                            }
                            if(j%35==0)Log($"{c.name} {pos} {side} {j} "+string.Join(" / ",group.Select(m=>m.TrialStatus)));
                            if(j%5==0)Snap((van?500:400)+j/5,t.TransformPoint(side*1.45f,.95f,0),t.TransformDirection(side*2.9f,1.25f,2.2f),48);
                            yield return wait;
                        }
                        foreach(var member in group){member.gameObject.SetActive(false);Destroy(member.gameObject);}
                        Log($"cover {van} {frames} blocked {blocked}");
                        success=frames>50&&blocked>15;if(success||++attempts>=3)break;
                    }
                    if(success||attempts>=3)break;
                }
            }
                        if(positions){
                var props=new MaterialPropertyBlock();
                int windows=0;
                foreach(var pane in cars.Where(f=>f.kind=="glass"&&!f.Broken)){
                    var mesh=pane.GetComponentInChildren<MeshRenderer>();
                    if(!mesh)continue;
                    mesh.GetPropertyBlock(props);if(props.GetFloat("_Kind")!=84)continue;
                    var bounds=mesh.bounds;
                    var normal=bounds.size.x<bounds.size.z?Vector3.right:Vector3.forward;
                    foreach(int sign in new[]{1,-1}){
                        var v=normal*sign;
                        var eye=bounds.center;
                        if(!Floor(eye-v*.76f-Vector3.up*1.2f,out var inside))continue;
                        if(!Physics.Raycast(eye+v*15,Vector3.down,out var ground,13)||!Floor(ground.point,out var dest)||inside.y-dest.y<2)continue;
                        if(!Physics.Linecast(inside+Vector3.up*1.25f,dest+Vector3.up*.9f,out var hit)||hit.collider.GetComponentInParent<ValleyFixture>()!=pane)continue;
                        user.ResetImpactReview(dest);
                        var member=Actor(inside,2);member.ReviewPost(inside);
                        for(int j=0;j<140;j++){
                            if(j%5==0)Snap(1300+windows*40+j/5,inside+Vector3.up*1.2f,-v*.82f+Vector3.Cross(v,Vector3.up)*.62f+Vector3.up*.36f,78);
                            member.AdvancePatrol(.02f);yield return wait;
                        }
                        Log($"window {inside} target {dest} broken {pane.Broken} {member.TrialStatus}");
                        member.gameObject.SetActive(false);Destroy(member.gameObject);
                        windows++;break;
                    }
                    if(windows>=6)break;
                }
                Log($"windows {windows}");yield break;
            }
            // Look for a real raised station and a reachable lower sight line.
            bool found=false;
            foreach(var top in user.stations.OrderByDescending(p=>p.y)){
                if(!Floor(top,out var ledge))continue;
                for(int angle=0;angle<360;angle+=20){
                    var v=Quaternion.Euler(0,angle,0)*Vector3.forward;
                    var low=ledge+v*18;
                    if(!Physics.Raycast(low+Vector3.up,Vector3.down,out var floor,10)||floor.point.y>ledge.y-2||!Floor(floor.point,out var dest))continue;
                    if(Physics.Linecast(ledge+Vector3.up*1.28f,dest+Vector3.up*.9f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    if(!Floor(dest-v*13,out var trail)||!Floor(trail+Vector3.Cross(v,Vector3.up)*3,out var wing))continue;
                    user.ResetImpactReview(dest);Physics.SyncTransforms();
                    var team=new[]{Actor(ledge,2),Actor(trail,0),Actor(wing,1)};
                    for(int j=0;j<335;j++){
                        foreach(var m in team)m.AdvancePatrol(.02f);
                        if(j%50==0)Log($"hill {j} {dest} "+string.Join(" / ",team.Select(m=>m.TrialStatus)));
                        if(j%5==0)Snap(1200+j/5,team[0].Position+Vector3.up,v*2.45f+Vector3.Cross(v,Vector3.up)*1.35f+Vector3.up*.66f,58);
                        yield return wait;
                    }
                    found=team[0].HasPost;
                    foreach(var m in team){m.gameObject.SetActive(false);Destroy(m.gameObject);}
                    break;
                }
                if(found)break;
            }
            Log($"overwatch {found}");
            spot+=dir*11;Floor(spot,out spot);var b=cycle;user.ResetImpactReview(spot+Vector3.right*2);
            Place(b);yield return wait;user.Warp(spot+turn*Vector3.right*.82f,turn.eulerAngles.y,5);
            Physics.SyncTransforms();
            Log($"health {user.Health} ride {b.CanRide} claim {b.Claim} occupied {b.Occupied} {user.transform.position} {b.transform.position}");user.Step(.02f,new ValleyPlayer.Controls{range=true});Log($"start {user.Bicycle==b} {user.Prompt} {user.Incapacitated} {user.Swimming}");
            for(int j=0;j<95;j++){user.Step(.02f,default);yield return wait;}
            Log($"mounted {user.Bicycle==b}");
            foreach(int slot in new[]{1,2,3,5}){
                Place(b);
                var eq=user.Equipment;
                int before=eq.Shots;
                for(int j=0;j<480&&user.Bicycle;j++){
                    user.Step(.02f,new ValleyPlayer.Controls{slot=j==1?slot:0,trigger=j==112,triggerHeld=j>=112&&j<117,reload=j==136,move=Vector2.up});
                    if(j%30==0)Log($"player {slot} {j} {eq.Selected} {eq.Action} {eq.Ammo} {eq.Shots-before} {b.Body.linearVelocity.magnitude:F2} {user.CycleService}");
                    if(j>=100&&j%5==0)Snap(600+slot*100+(j-100)/5,cam.transform.position+cam.transform.forward,-cam.transform.forward,86);
                    yield return wait;
                    if(j>215&&!eq.Busy)break;
                }
                Log($"done {slot} shots {eq.Shots-before} ammo {eq.Ammo} cycle {user.Bicycle==b} action {eq.Action}");
            }
            Log("END");
        }
        IEnumerator FieldCheck(){
            yield return null;yield return null;
            var player=FindAnyObjectByType<ValleyPlayer>();
            var tape=FindAnyObjectByType<ValleyTape>();
            void Note(string value)=>File.AppendAllText(Path.Combine(folder,"field.txt"),value+"\n");
            void Shot(string name)=>ScreenCapture.CaptureScreenshot(Path.Combine(folder,name+".png"));
            for(int k=0;k<8;k++)yield return null;
            if(!Application.isBatchMode){
                // Exercise a full signal interruption without waiting for a random event.
                Time.captureDeltaTime=1f/15;
                for(int frame=0;frame<45;frame++){
                    if(frame==12||frame==19)tape.TapeFault();
                    Shot("clip/title"+frame.ToString("D3"));yield return null;
                }
                Time.captureDeltaTime=0;
            }
            tape.TapeFault();Shot("menu");yield return null;yield return null;
            player.animationTest=true;player.PlayTape(false);player.enabled=false;
            for(int i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            player.animationTest=false;
            if(Environment.GetCommandLineArgs().Contains("--impact-check")){
                Time.captureDeltaTime=Time.fixedDeltaTime;
                var platform=GameObject.CreatePrimitive(PrimitiveType.Cube);
                var site=new Vector3(1350,40,1350);
                platform.transform.position=site-Vector3.up*.1f;
                platform.transform.localScale=new Vector3(42,.2f,42);
                cam=player.view;
                Physics.SyncTransforms();
                ValleyCharacterDemo MakeActor(Vector3 at){
                    var demoActor=player.Facilities.CreateAnimationDemo();
                    demoActor.BeginPatrol(at,false,player.transform,1,SchoolRules.Current.Draw(342));
                    demoActor.enabled=false;demoActor.ArmForMatch();
                    demoActor.Figure.rotation=Quaternion.identity;
                    return demoActor;
                }
                for(int k=0;k<2;k++){
                    var axis=k==0?Vector3.back:Vector3.right;
                    var point=site+Vector3.left*1.15f;
                    var other=site+Vector3.right*1.15f;
                    if(k==1){point=site+Vector3.back*1.25f;other=site+Vector3.forward*1.25f;}
                    player.ResetImpactReview(other);
                    var victim=MakeActor(point);
                    for(int f=0;f<8;f++){player.Step(.02f,default);yield return null;}
                    for(int frame=0;frame<6;frame++){
                        var focus=site+axis*.87f+Vector3.up*.65f;
                        var impactEye=-axis*4.6f+Vector3.up*2.25f+Vector3.Cross(Vector3.up,axis)*1.35f;
                        Snap(100+k*51+frame,focus,impactEye,52);
                        yield return null;
                    }
                    victim.HitReview(axis);
                    player.ProjectileWound(125,victim,other+Vector3.up*1.42f,axis);
                    Test(victim.Fallen&&player.BicycleFall,"fatal fall");
                    yield return null;
                    float npcV=Vector3.Dot(victim.HipVelocity,axis),playerV=Vector3.Dot(player.BicycleFall.Hips.linearVelocity,axis);
                    Note($"impact {axis} start NPC {npcV} player {playerV}");
                    Test(npcV>1&&playerV>1,"directional inertia");
                    for(int f=0;f<90;f++){
                        yield return new WaitForFixedUpdate();
                        if(f%2==0){
                            var focus=site+axis*.87f+Vector3.up*.65f;
                            var impactEye=-axis*4.6f+Vector3.up*2.25f+Vector3.Cross(Vector3.up,axis)*1.35f;
                            Snap(106+k*51+f/2,focus,impactEye,52);
                            if(f==12||f==68)Snap(31+2*k+(f==12?0:1),focus,impactEye,52);
                        }
                    }
                    float nTravel=Vector3.Dot(victim.Position-point,axis),pTravel=Vector3.Dot(player.BicycleFall.Hips.position-other,axis);
                    Note($"travel NPC {nTravel} player {pTravel}");
                    Test(nTravel>.25f&&pTravel>.25f,"forward displacement");
                    victim.gameObject.SetActive(false);Destroy(victim.gameObject);
                }
                player.ResetImpactReview(site);
                var low=MakeActor(site+Vector3.forward*4);
                low.HitReview(Vector3.back,true);
                int hp=low.Health;
                Test(low.Fallen&&hp>0,"leg knockdown");
                low.ToyContact(low.Position,Vector3.back,1);
                Note($"downed {hp} to {low.Health}");
                Test(low.Health<hp,"downed damage");
                low.enabled=true;
                for(int j=0;j<175;j++)yield return new WaitForFixedUpdate();
                Note($"recovered {!low.Fallen} shots {low.Throws}");
                Test(!low.Fallen,"recover");
                var near=MakeActor(site+Vector3.right*4);
                var far=MakeActor(site+Vector3.right*10);
                var epicentre=site+Vector3.right*3+Vector3.up*.85f;
                near.BlastHit(epicentre,10,110,11);far.BlastHit(epicentre,10,110,11);
                Note($"blast near {near.Health} far {far.Health}");
                Test(near.Fallen&&near.Health<far.Health,"blast falloff");
                var crash=MakeActor(site+Vector3.left*4);
                crash.BikeCrash(Vector3.left*10,10);
                Test(crash.Fallen&&crash.Health==0,"high speed collision");
                var arms=MakeActor(site+Vector3.forward*6);
                arms.ReviewTrauma();
                Test(arms.PickingUp,"dropped item");
                for(int i=0;i<85;i++)arms.AdvancePatrol(.02f);
                Test(!arms.PickingUp,"recovered item");
                Note("arm and crash checks passed");
                Note("PASS");yield break;
            }
            var center=player.transform.position;
            for(int k=0;k<22;k++){player.FleetTick(.51f);yield return null;}
            Note($"bases {player.bases.Count} posts {player.stations.Count} bikes {player.fleet.Count}");
            int failures=0;
            foreach(var label in new[]{"A","B","C","D","E","SW HQ","NE HQ"}){
                player.SelectPatrolBase(label);
                player.Warp(player.bases[player.excluded],0);
                Physics.SyncTransforms();
                var count=new int[7];
                for(int i=0;i<10;i++){
                    if(!player.FindRival(i,out var at,out int id)){failures++;break;}
                    count[id]++;
                    var actor=player.Facilities.CreateAnimationDemo();
                    actor.BeginPatrol(at,false,player.transform,1);
                    actor.enabled=false;actor.originBase=id;player.rivals[i]=actor;
                }
                Note(label+" "+string.Join(",",count));
                if(count[player.excluded]!=0||count.Max()>2||count.Count(x=>x>0)!=6)failures++;
                player.ResetTraverse();yield return null;
            }
            player.Warp(player.bases[0],0);player.SelectPatrolBase("A");player.cycleShare=1;
            player.valleyPopulation=10;player.BeginCrowd();player.Encounters(.02f);
            var squad=player.rivals.Where(n=>n).ToArray();
            foreach(var n in squad)n.enabled=false;
            int riders=player.fleet.Count(b=>b&&b.Pilot);
            Note($"squad {squad.Length} riders {riders}");
            Test(riders>0,"rider");
            if(Environment.GetCommandLineArgs().Contains("--hq-check")){
                Test(failures==0,"distribution "+failures);
                var bikes=player.fleet.Where(b=>b&&b.Pilot).ToArray();
                var starts=bikes.Select(b=>b.transform.position).ToArray();
                Test(bikes.All(b=>b.name.StartsWith("SW HQ")||b.name.StartsWith("NE HQ")),"HQ only");
                Test(!player.IssueCycle("A",center,Vector3.forward,false),"infantry only");
                Time.captureDeltaTime=Time.fixedDeltaTime=.02f;
                float travel=0;
                for(int i=0;i<260;i++){
                    foreach(var n in squad)if(n)n.AdvancePatrol(.02f);
                    yield return new WaitForFixedUpdate();
                    for(int j=0;j<bikes.Length;j++)
                        if(bikes[j].Pilot)travel=Mathf.Max(travel,Vector3.Distance(bikes[j].transform.position,starts[j]));
                }
                Note($"Mounted travel {travel:F2} m");
                Test(travel>1,"riding");
                foreach(var label in new[]{"NE HQ","SW HQ"}){
                    int available=player.AvailableCycles(label);
                    Test(available==5-bikes.Count(b=>b.name.StartsWith(label)),"HQ stock");
                    var spot=player.ReservePoint(label);
                    ValleyBicycle last=null;
                    for(int i=0;i<available;i++){
                        last=player.IssueCycle(label,spot+Vector3.up*(5+i*3),Vector3.forward,false);
                        Test(last,"issue");
                    }
                    Test(!player.IssueCycle(label,spot,Vector3.left,false),"no sixth");
                    player.FleetTick(61);
                    Test(player.AvailableCycles(label)==0,"intact");
                    last.Part("frame").Hit(9999,last.transform.position,Vector3.right);
                    player.FleetTick(0);player.FleetTick(59);
                    Test(player.AvailableCycles(label)==0,"early");
                    player.FleetTick(1);
                    Test(player.AvailableCycles(label)==1,"replacement");
                    Note(label+" capacity, destruction and replenishment passed");
                }
                Note("PASS");yield break;
            }
            if(Environment.GetCommandLineArgs().Contains("--live-map")){
                var chosen=player.fleet.First(x=>x&&x.Pilot);
                var live=LiveMap(player,chosen);
                while(live.MoveNext())yield return live.Current;
                yield break;
            }
            player.Warp(center,180);
            var subject=center+Vector3.back*4;
            if(Physics.Raycast(subject+Vector3.up*2,Vector3.down,out var ground,5,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                subject=ground.point;
            var npc=player.Facilities.CreateAnimationDemo();
            var style=SchoolRules.Current.Draw(8917);
            style.torso=0;style.pads=0;style.helmet=0;
            npc.BeginPatrol(subject,false,player.transform,1,style);
            npc.enabled=false;npc.ArmForMatch();
            npc.Figure.rotation=Quaternion.identity;
            npc.Dispatch(subject,0);
            npc.originBase=1;
            for(int k=0;k<8;k++)npc.AdvancePatrol(.02f);
            player.view.transform.LookAt(npc.Position+Vector3.up*1.25f);
            Note($"target state {npc.State}");
            int step=0;
            foreach(int power in new[]{1,4,4,4,4}){
                step++;
                int before=npc.Health;
                player.ProjectileContact(npc,npc.Position+Vector3.up*1.65f,Vector3.back,power,null,true);
                Test(player.ImpactLevel==(step==1?1:step<4?2:3),"marker strength");
                Note($"hp {npc.Health} level {player.ImpactLevel} score {player.CombatScore}");
                if(before>0)Shot("hit"+step);
                yield return null;yield return null;
            }
            Test(player.CombatScore==player.pointsPerKill,"score");
            npc.gameObject.SetActive(false);Destroy(npc.gameObject);
            var bike=player.fleet.First(b=>b&&b.Pilot);
            var rider=bike.Pilot;
            if(Environment.GetCommandLineArgs().Contains("--mobile-check")){
                cam=player.view;
                var pad=GameObject.CreatePrimitive(PrimitiveType.Cube);
                var spot=new Vector3(1350,40,1350);
                pad.transform.localScale=new Vector3(24,.2f,40);
                pad.transform.position=spot-Vector3.up*.1f;
                bike.Body.position=spot+Vector3.up*.06f;
                bike.Body.rotation=Quaternion.Euler(0,180,0);
                player.Warp(spot+Vector3.forward*12,180);
                for(int j=0;j<130;j++)yield return new WaitForFixedUpdate();
                bike.Body.constraints=RigidbodyConstraints.FreezeAll;
                Note($"pilot {bike.Pilot==rider} ready {bike.Ready} live {player.BattleLive} start {bike.Body.position}");
                int priorShots=rider.Throws;
                for(int j=0;j<30;j++){
                    rider.MobilePose(.02f,false);
                    if(j%5==0)yield return null;
                }
                Note($"mounted shots {rider.Throws-priorShots} rounds {rider.Rounds}");
                Snap(21,rider.Position+Vector3.up,new Vector3(-2.7f,.5f,1.7f),45);
                for(int j=0;j<77;j++){
                    rider.MobilePose(.02f,true);
                    if(j==36)Snap(22,rider.Position+Vector3.up,new Vector3(-2.7f,.5f,1.7f),45);
                }
                Note($"refill {rider.Rounds}");
                rider.ReturnBike();
                rider.Figure.position=spot+Vector3.right*6;
                player.Warp(bike.Body.position+bike.Right*.82f,0,15);
                Physics.SyncTransforms();
                player.Step(.02f,new ValleyPlayer.Controls{range=true});
                Test(player.Bicycle==bike,"player mount");
                bike.Body.constraints=RigidbodyConstraints.FreezeAll;
                for(int j=0;j<110;j++){
                    player.Step(.02f,default);
                    yield return new WaitForFixedUpdate();
                }
                player.Step(.02f,new ValleyPlayer.Controls{hand=true});
                for(int j=0;j<45;j++)player.Step(.02f,default);
                yield return null;
                Note($"H {player.CycleWeapon} {player.Equipment.Selected} ammo {player.Equipment.Ammo}");
                int shots=player.Equipment.Shots;
                int slot=player.Equipment.Selected==2?1:2;
                player.Step(.02f,new ValleyPlayer.Controls{slot=slot});
                for(int j=0;j<70;j++)player.Step(.02f,default);
                yield return null;
                for(int j=0;j<15;j++)player.Step(.02f,new ValleyPlayer.Controls{trigger=j==0,triggerHeld=true});
                yield return null;
                Note($"slot {slot} actual {player.Equipment.Selected} shots {player.Equipment.Shots-shots}");
                Note($"grip {cam.transform.InverseTransformPoint(player.Equipment.MainHand.Point)} wrist {cam.transform.InverseTransformPoint(player.hands.CurrentLeft.frame.position)}");
                Snap(23,cam.transform.position+cam.transform.forward,-cam.transform.forward,86);
                for(int j=0;j<40;j++)player.Step(.02f,default);
                bool loaded=false;
                for(int j=0;j<1300;j++){
                    player.Step(.02f,new ValleyPlayer.Controls{reload=j==0});
                    if(loaded&&!player.CycleService)break;
                    loaded|=player.CycleService;
                    if(j==37||j==85||j==130){
                        yield return null;
                        Note($"service {j} {player.Equipment.Action} left {cam.transform.InverseTransformPoint(player.hands.CurrentLeft.frame.position)} right {cam.transform.InverseTransformPoint(player.hands.CurrentRight.frame.position)}");
                        Snap(j==37?24:j==85?25:26,cam.transform.position+cam.transform.forward,-cam.transform.forward,86);}
                }
                Note($"reload {loaded} {player.Equipment.Action} service {player.CycleService} grip {player.hands.BicycleRightGripError}");
                Test(loaded&&!player.CycleService&&player.Equipment.Shots>shots&&player.Equipment.Selected==slot,"player cycle fire");
                Test(rider.Throws>priorShots&&rider.Rounds>0,"npc cycle fire");
                var crate=UnityEngine.Object.FindObjectsByType<ValleyFixture>().First(o=>o.CanShield&&o.GetComponentInChildren<Collider>());
                crate.Pickup();crate.transform.position=spot+Vector3.up*2;
                var guard=crate.GetComponentsInChildren<Collider>().FirstOrDefault(c=>crate.GuardHit(c));
                Test(guard&&guard.isTrigger&&guard.enabled,"shield");
                for(int i=0;i<10&&!crate.Broken;i++)crate.BlockShot(crate.transform.position);
                Test(crate.Broken,"shield durability");Note("shield broke");
                var frame=bike.Part("frame");
                bike.PartHit(frame,frame.maximum,bike.Body.position,Vector3.back*4);
                Note($"destruction {frame.Broken} fall {player.BicycleFall!=null}");
                Test(frame.Broken&&!bike.CanRide&&player.BicycleFall,"critical hit");
                int prev=player.Health;
                player.ProjectileWound(6,rider,player.BicycleFall.Hips.position,Vector3.right);
                Test(player.Health==prev-6,"player airborne damage");
                player.ResetImpactReview(spot+Vector3.right*5);
                var close=player.Facilities.CreateAnimationDemo();
                close.BeginPatrol(player.transform.position+Vector3.forward,false,player.transform,1);
                close.ArmForMatch();close.enabled=false;Physics.SyncTransforms();
                int initial=close.Health;
                for(int i=0;i<22;i++)player.Step(.02f,new ValleyPlayer.Controls{melee=i==0});
                Note($"B {initial} to {close.Health}");
                Test(close.Health<initial,"B contact");
                Note("PASS");yield break;
            }
            var map=player.world.Map;
            bool water=false;
            for(int i=2;i<64&&!water;i++)for(int k=0;k<24;k++){
                var p=center+Quaternion.Euler(0,k*15,0)*Vector3.forward*i;
                p.y=map.WaterLevel(p)-1.1f;
                if(!map.RiverAbove(p+Vector3.up*.7f)||!rider.FindBank(p,out var bank))continue;
                bike.Body.rotation=Quaternion.Euler(0,45,85);
                bike.transform.position=p;bike.Body.position=p;rider.Figure.position=p;Physics.SyncTransforms();
                Note($"bank {p} {bank}");
                player.Warp(center+Vector3.forward*50,0);
                water=rider.RecoverCycle(.02f,p);
                float clearance=10;
                for(int j=0;j<2400&&rider.tow;j++){
                    if(j==40){
                        cam=player.view;
                        Snap(11,rider.Position+Vector3.up,new Vector3(3,1,3),54);
                    }
                    rider.AdvancePatrol(.02f);
                    yield return new WaitForFixedUpdate();
                    if(rider.tow)clearance=Mathf.Min(clearance,bike.Body.position.y-
                        ValleyCharacterDemo.TowFloor(bike,bike.Body.position,bike.Body.rotation));
                }
                Note($"tow support minimum {clearance}");
                Test(clearance>=-.012f&&clearance<1,"tow contact clearance");
                if(water)Snap(12,rider.Position+Vector3.up,new Vector3(3,1,3),54);
                Note($"recovery {water} tow {rider.tow!=null} remount {bike.Pilot!=null} final {rider.Position} bike {bike.Body.position}");
                break;
            }
            Test(water&&!rider.tow&&!bike.Body.isKinematic,"bank recovery");
            if(bike.Pilot){
                int limit=Mathf.CeilToInt((ValleyCycleReference.MountDuration+.55f)/Time.fixedDeltaTime);
                for(int i=0;i<limit;i++){
                    yield return new WaitForFixedUpdate();
                    rider.AdvancePatrol(.02f);
                    if(bike.Ready)break;
                }
                Note($"mounted {bike.Ready} rideable {bike.CanRide} rider {bike.Pilot!=null} age {bike.MountAge}");
                Test(bike.Ready&&bike.Pilot==rider,"remount completion");
                for(int i=0;i<35;i++){
                    yield return new WaitForFixedUpdate();
                    rider.AdvancePatrol(Time.fixedDeltaTime);
                }
                Note($"after mount {bike.Body.position} wet {map.RiverAbove(bike.Body.position+Vector3.up*.14f)}");
                Test(!map.RiverAbove(bike.Body.position+Vector3.up*.14f),"rollback into water");
                Snap(13,rider.Position+Vector3.up,new Vector3(3,1,3),54);
            }
            player.Warp(rider.Position+Vector3.forward*5,0);
            Test(!rider.ChooseRide(bike,rider.Position),"near threat");
            Note("near threat skip");
            float SimulateRamp(float accel,float slope){
                var drive=new ValleyBicycleMotion();
                float speed=5;
                for(int j=0;j<70;j++){
                    drive.Sample(.02f,slope);
                    drive.Step(.02f,true,false,false,speed);
                }
                for(int j=0;j<50;j++){
                    speed+=.02f*accel;
                    Test(drive.Crest(.02f,true,speed,slope,true,true)==0,"no early jump");
                    drive.Step(.02f,true,true,false,speed);
                }
                Note($"slope {slope} accel {accel} standing {drive.Standing}");
                return drive.Crest(.02f,true,speed,0,false,true);
            }
            float slow=SimulateRamp(1,.2f),fast=SimulateRamp(3,.2f);
            Note($"launch {slow} {fast}");
            Test(slow>0&&fast>slow&&SimulateRamp(3,0)==0&&SimulateRamp(0,.2f)==0,"ramp gating");
            if(Environment.GetCommandLineArgs().Contains("--cycle-check")){
                Test(bike.Pilot==rider,"ready for land recovery");
                player.Warp(center+Vector3.forward*50,0);
                bike.Body.rotation=Quaternion.Euler(0,45,82);
                Note($"dry before {bike.Body.rotation*Vector3.up} pilot {bike.Pilot==rider}");
                Physics.SyncTransforms();
                Test(rider.RecoverCycle(.02f,rider.Position),"dry lift start");
                for(int j=0;j<240&&rider.tow;j++){
                    yield return new WaitForFixedUpdate();
                    Test(bike.Body.position.y+.012f>=ValleyCharacterDemo.TowFloor(bike,bike.Body.position,bike.Body.rotation),"dry clearance");
                    rider.AdvancePatrol(.02f);
                }
                Note($"dry lift {bike.transform.up.y} pilot {bike.Pilot==rider}");
                Test(!rider.tow&&bike.Pilot==rider&&bike.transform.up.y>.96f,"dry lift end");
                for(int k=0;k<160&&!bike.Ready;k++)yield return new WaitForFixedUpdate();
                Test(bike.Ready,"dry mount");
                bike.Body.constraints=RigidbodyConstraints.FreezeAll;
                bike.StopControls();bike.StopSiren();
                int taps=0,holds=0,on=0;
                for(int j=0;j<6000;j++){
                    if(rider.PatrolSiren(.02f,bike))on++;
                    else if(on>0){if(on<30)taps++;if(on>90)holds++;on=0;}
                }
                Note($"npc taps {taps} holds {holds}");
                Test(taps>0&&holds>0,"npc timing");
                var ramp=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                var crest=new Vector3(1400,35,1400);
                ramp.localScale=new Vector3(8,.3f,40);
                ramp.rotation=Quaternion.Euler(-10,0,0);
                ramp.position=crest-ramp.forward*20-ramp.up*.15f;
                var landing=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                landing.position=crest+Vector3.forward*40-Vector3.up*.15f;
                landing.localScale=new Vector3(120,.3f,80);
                bike.Body.constraints=RigidbodyConstraints.None;
                bike.Body.position=crest-ramp.forward*17+ramp.up*.06f;
                bike.Body.rotation=Quaternion.LookRotation(-ramp.forward,ramp.up);
                bike.Body.angularVelocity=Vector3.zero;bike.Body.linearVelocity=ramp.forward*3;
                Physics.SyncTransforms();
                float peak=0,stand=0,takeoff=0,landed=0,level=0;bool flying=false;
                for(int j=0;j<350;j++){
                    bike.Input(1,0,false,false,false,false,true);
                    yield return new WaitForFixedUpdate();
                    var pos=bike.Body.position-crest;
                    if(pos.z<0){stand=Mathf.Max(stand,bike.Motion.Standing);takeoff=bike.Speed;}
                    else{
                        peak=Mathf.Max(peak,pos.y);
                        if(peak>.16f&&landed==0&&bike.wheels[0].isGrounded&&bike.wheels[1].isGrounded)landed=pos.z;
                        if(bike.wheels[0].isGrounded&&bike.wheels[1].isGrounded)level=Mathf.Max(level,bike.Speed);
                        Test(pos.y>-.1f,"landing road departure");
                    }
                    bool jump=!flying&&pos.y>.25f&&!bike.wheels[0].isGrounded&&!bike.wheels[1].isGrounded;
                    if(j==10||j==130||jump||j==280){
                        flying|=jump;
                        rider.ReviewRide();
                        Note($"pose {j} hands {rider.GripGap()} lift {bike.Motion.Standing} lean {ValleyCycleReference.Evaluate(bike).Lean}");
                        Snap(jump?16:j==10?14:j==130?15:17,bike.Body.position+Vector3.up*.85f,bike.Right*3.4f+Vector3.up*.3f,49);
                    }
                    if(j%50==0)Note($"drive {j} {pos} {bike.Speed} grade {bike.Motion.Grade}");
                    if(pos.z>60)break;
                }
                Note($"crest speed {takeoff} rise {stand} peak {peak} landing {landed} flat {level}");
                bike.Body.constraints=RigidbodyConstraints.FreezeAll;
                bike.StopControls();
                if(Environment.GetCommandLineArgs().Contains("--tone-check")){
                    int first=bike.SirenNext;
                    for(int j=0;j<9;j++){
                        bike.Input(0,0,false,false,true,false);
                        int index=(first+j)%9;
                        float length=bike.sirens[index].length;
                        float end=Time.realtimeSinceStartup+length+.12f;
                        while(Time.realtimeSinceStartup<end){
                            yield return null;
                            Test(bike.SirenPlaying,"held interruption "+index);
                        }
                        Note($"tone {index} held {bike.SirenPlaying} loop {bike.LoopingTone}");
                        Test(bike.SirenIndex==index&&bike.SirenPlaying&&bike.LoopingTone,"held loop");
                        bike.Input(0,0,false,false,false,false);
                        Test(!bike.LoopingTone&&bike.SirenPlaying&&!bike.SirenHeld,"tail");
                        yield return new WaitForSecondsRealtime(length+.18f);
                        Test(!bike.SirenPlaying,"tail ended");
                    }
                }
                Test(flying&&stand>.84f&&takeoff>5.5f&&peak>.16f&&landed>0&&level>takeoff,"road physics");
            }
            Test(failures==0,"distribution "+failures);
            Note("PASS");
        }

        IEnumerator Battle(){
            yield return null;yield return null;
            var player=FindAnyObjectByType<ValleyPlayer>();
            player.animationTest=true;player.PlayTape(false);player.enabled=false;
            player.Warp(ValleyManifest.Point(player.world.Map.spawn),180,0);
            for(int i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            player.animationTest=false;player.EnduranceHealth();
            cam=player.view;
            player.Equipment.PresentationRoot.gameObject.SetActive(false);
            player.schoolRange=true;
            var center=player.transform.position;
            var rules=SchoolRules.Current;
            ValleyCharacterDemo Make(int id,Vector3 pos){
                var a=rules.Draw(8917+id*1747);
                if(id==0){a.torso=2;a.pads=3;a.helmet=4;a.hood=false;a.top=2;}
                var n=player.Facilities.CreateAnimationDemo();
                n.BeginPatrol(pos,a.rabbit,player.transform,1,a);
                n.enabled=false;n.ArmForMatch();n.Dispatch(pos,id);
                n.Figure.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(center-pos,Vector3.up));
                return n;
            }
            var group=new ValleyCharacterDemo[50];
            int count=0;
            // Optional dry clearing with a clear initial sightline for every actor.
            if(Environment.GetCommandLineArgs().Contains("--patrol-ring")){
                var sites=new Vector3[50];
                bool Ground(Vector3 p,out Vector3 foot){
                    foot=default;
                    if(!Physics.Raycast(p+Vector3.up*10,Vector3.down,out var hit,22,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                        ||hit.normal.y<.9f||player.world.Map.RiverAbove(hit.point+Vector3.up*.15f)
                        ||!ValleyPlayer.StableFooting(hit.point)||Physics.CheckCapsule(hit.point+Vector3.up*.43f,
                            hit.point+Vector3.up*1.78f,.31f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
                    foot=hit.point;return true;
                }
                for(int j=1;j<=4000&&count==0;j++){
                    var origin=center+Quaternion.Euler(0,137.508f*j,0)*Vector3.forward*(Mathf.Sqrt(j)*1.45f);
                    if(!Ground(origin,out var mid))continue;
                    int i=0;
                    for(;i<50;i++){
                        var ray=Quaternion.Euler(0,i*7.2f,0)*Vector3.forward;
                        if(!Ground(mid+ray*5.27f,out sites[i])||Mathf.Abs(sites[i].y-mid.y)>.7f||
                            Physics.SphereCast(sites[i]+Vector3.up*1.24f,.23f,(mid-sites[i]).normalized,out _,5.23f,
                                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))break;
                    }
                    if(i!=50)continue;
                    center=mid;
                    player.Warp(center,0);
                    Physics.SyncTransforms();
                    for(i=0;i<50;i++){group[i]=Make(i,sites[i]);count++;}
                    File.WriteAllText(Path.Combine(folder,"ring.txt"),mid.ToString("F3"));
                }
                Test(count==50,"no dry ring");
            }
            for(int ring=0;ring<6&&count<50;ring++){
                float radius=3.35f+ring*1.04f;
                int cells=(int)(radius*5.4f);
                for(int i=0;i<cells&&count<50;i++){
                    var at=center+Quaternion.Euler(0,(i+.5f*ring)*360/cells,0)*Vector3.forward*radius;
                    if(!Physics.Raycast(at+Vector3.up*2,Vector3.down,out var h,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                        h.normal.y<.82f||Mathf.Abs(h.point.y-center.y)>.87f||!ValleyPlayer.StableFooting(h.point)||
                        Physics.CheckCapsule(h.point+Vector3.up*.43f,h.point+Vector3.up*1.7f,.32f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    group[count]=Make(count,h.point);count++;
                }
            }
            Test(count==50,"only "+count);
            Physics.SyncTransforms();
            double start=Time.realtimeSinceStartupAsDouble;
            const int frames=18000;
            var times=new double[frames];
            var stops=new System.Collections.Generic.List<Vector3>();
            stops.Add(center);
            for(int i=0;i<24;i++){
                var p=center+Quaternion.Euler(0,i*137.5f,0)*Vector3.forward*(7+i%5);
                if(Physics.Raycast(p+Vector3.up*3,Vector3.down,out var floor,6,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                    ValleyPlayer.StableFooting(floor.point)&&floor.normal.y>.85f&&!player.world.Map.RiverAbove(floor.point+Vector3.up*.1f)&&
                    !Physics.CheckCapsule(floor.point+Vector3.up*.43f,floor.point+Vector3.up*1.7f,.32f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    stops.Add(floor.point);
            }
            int lastShots=0,lastCycles=0,stalled=0;
            var shotLog=new int[50];
            var spans=new int[50];
            int hitPoints=0;
            Test(stops.Count>=3,"targets");
            var initial=group.Select(n=>n.look.seed).ToArray();
            Time.captureDeltaTime=.2f;
            for(int f=0;f<frames;f++){
                if(f%75==0){
                    hitPoints+=100000-player.Health;
                    player.EnduranceHealth();
                    player.Warp(stops[(f/75)%stops.Count],0);
                    Physics.SyncTransforms();
                }
                double then=Time.realtimeSinceStartupAsDouble;
                for(int s=0;s<4;s++){
                    foreach(var n in group)n.AdvancePatrol(.05f);
                    Physics.SyncTransforms();
                }
                times[f]=1000*(Time.realtimeSinceStartupAsDouble-then);
                if(f==150&&Environment.GetCommandLineArgs().Contains("--patrol-ring")){
                    File.WriteAllLines(Path.Combine(folder,"opening.csv"),group.Select((n,i)=>$"{i},{n.State},{n.Throws},{n.RefillCycles},{n.Position}"));
                }
                if(f==0||f==100||f==frames-1)Snap(f==0?1:f==100?2:3,player.transform.position+Vector3.up,new Vector3(.2f,8.7f,6),57);
                if(f>=8955&&f<9045)Snap(100+f,player.transform.position+Vector3.up,new Vector3(.2f,8,5),65);
                if(f<90||f>=frames-90)Snap(100+f,player.transform.position+Vector3.up,Quaternion.Euler(0,f*.5f,0)*new Vector3(.2f,6,6),63);
                if(f%150==149||f==0){
                    int shots=group.Sum(n=>n.Throws),cycles=group.Sum(n=>n.RefillCycles);
                    int firing=group.Count(n=>n.Throws>0);
                    int alive=group.Count(n=>!n.Fallen&&n.Health>0&&float.IsFinite(n.Position.x));
                    if(f>0)for(int k=0;k<50;k++){
                        if(group[k].Throws>shotLog[k])spans[k]++;
                        shotLog[k]=group[k].Throws;
                    }
                    File.AppendAllText(Path.Combine(folder,"combat.csv"),$"{(f+1)*.2:F1},{Time.realtimeSinceStartupAsDouble-start:F1},{alive},{firing},{shots},{cycles},{player.Health},{UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()},{hitPoints+100000-player.Health}\n");
                    if(f>0&&(shots<=lastShots||cycles<=lastCycles))stalled++;
                    lastShots=shots;lastCycles=cycles;
                    Test(alive==50&&player.Health>0,"lost actor");
                    Test(group.Select(n=>n.look.seed).SequenceEqual(initial),"changed appearance");
                }
                yield return null;
            }
            Array.Sort(times);
            File.WriteAllText(Path.Combine(folder,"timing.txt"),$"20Hz patrol CPU ms per step median {times[frames/2]/4:F3} p95 {times[frames*95/100]/4:F3}");
            File.WriteAllLines(Path.Combine(folder,"actors.csv"),group.Select((n,i)=>$"{i},{n.look.seed},{n.Throws},{n.RefillCycles},{spans[i]}"));
            Test(group.All(n=>n.Throws>0&&n.RefillCycles>0)&&stalled==0,"inactive combatants or stalled intervals "+stalled);
        }
        IEnumerator Review(){
            yield return null;yield return null;
            var player=FindAnyObjectByType<ValleyPlayer>();
            player.animationTest=true;player.PlayTape(false);player.enabled=false;
            player.Warp(ValleyManifest.Point(player.world.Map.spawn),180,0);
            for(int i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            player.animationTest=false;player.EnduranceHealth();
            cam=player.view;
            player.Equipment.PresentationRoot.gameObject.SetActive(false);
            var center=player.transform.position;
            var rules=SchoolRules.Current;
            ValleyCharacterDemo Make(int id,Vector3 pos){
                var a=rules.Draw(8917+id*1747);
                if(id==0){a.torso=2;a.pads=3;a.helmet=4;a.hood=false;a.top=2;}
                var n=player.Facilities.CreateAnimationDemo();
                n.BeginPatrol(pos,a.rabbit,player.transform,1,a);
                n.enabled=false;n.ArmForMatch();n.Dispatch(pos,id);
                n.Figure.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(center-pos,Vector3.up));
                return n;
            }
            void Log(string s){File.AppendAllText(Path.Combine(folder,"motion.txt"),s+"\n");}
            var site=center+Vector3.back*3;
            if(Physics.Raycast(site+Vector3.up,Vector3.down,out var floor,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))site=floor.point;
            player.Warp(site+Vector3.forward*10,180);
            int faults=0;
            int recreated=0;
            for(int pass=0;pass<3;pass++)
            for(int id=0;id<4;id++){
                var n=Make(pass==0?0:pass==1?1:3,site);
                var kit=n.look;
                if(pass!=0){
                    kit.hood=pass==1;kit.helmet=pass==1?0:3;kit.rabbit=pass==1;
                    kit.top=0;kit.torso=pass==1?1:2;kit.pads=3;
                    n.Dress(kit);
                }
                Log($"look {pass} {kit.seed} hood {kit.hood} torso {kit.torso} rabbit {kit.rabbit}");
                if(kit.torso==2){
                    var groups=n.Figure.GetComponentsInChildren<LODGroup>();
                    Test(groups.Length==2&&groups.All(g=>g.size>0&&g.GetLODs().Length==1&&
                        g.GetLODs()[0].renderers.Length==1&&g.GetLODs()[0].screenRelativeTransitionHeight>0),"print LOD");
                    foreach(var g in groups)g.ForceLOD(0);
                    foreach(var g in groups)g.ForceLOD(-1);
                    if(pass==0&&id==0)CheckPrint(groups[0]);
                }
                n.Figure.rotation=Quaternion.identity;
                n.AdvancePatrol(.02f);
                n.ReviewLoad(id);
                int length=id==3?192:78;
                int peakC=0,peakB=0;
                float left=0,right=0;
                int reserve=0;
                for(int f=0;f<length;f++){
                    n.AdvancePatrol(.02f);
                    var sample=n.SampleKit(id);reserve=(int)sample[8];
                    if(id==3||f>=16&&f<=59){
                        left=Mathf.Max(left,sample[0]);right=Mathf.Max(right,sample[1]);
                    }
                    if(f<77||id==3){
                        peakC=Mathf.Max(peakC,(int)sample[2]);
                        peakB=Mathf.Max(peakB,(int)sample[3]);
                    }
                    if(f%10==0||sample[2]+sample[3]>0)Log($"gear {id} {f} {n.State} {string.Join(",",sample)}");
                    var pivot=n.Position+Vector3.up*1.39f+n.Figure.forward*.17f;
                    var eye=n.Figure.TransformDirection(-1.5f,.48f,1.55f);
                    if(f==length/2)Snap(1+id+pass*20,pivot,eye);
                    if(pass==0&&f%3==0)Snap(100+id*100+f/3,pivot,eye);
                    if(f%12==0)yield return null;
                }
                Log($"RESULT {id} gaps {left:F4} {right:F4} chest {peakC} book {peakB} reloads {(id==3?4-reserve:n.RefillCycles)}");
                if(left>.001f||right>.001f||peakC+peakB!=0||(id==3?4-reserve:n.RefillCycles)!=1)faults++;
                n.gameObject.SetActive(false);Destroy(n.gameObject);
                yield return null;
                Test(!n,"stale actor");
                recreated++;
            }
            player.Warp(center,0);
            var cars=FindObjectsByType<ValleyFixture>();
            foreach(bool van in new[]{false,true}){
                // Exclude cameras behind buildings, not the door or car from the shot.
                float Clearance(ValleyFixture c){
                    var t=c.transform;
                    var door=cars.Where(d=>d.kind=="carDoor"&&Vector3.Distance(d.transform.position,t.position)<2.2f)
                        .OrderBy(d=>t.InverseTransformPoint(d.transform.position).z).FirstOrDefault();
                    if(!door)return -1;
                    float side=Mathf.Sign(t.InverseTransformPoint(door.transform.position).x);
                    var eye=t.TransformPoint(side*4.64f,1.51f,.79f);
                    var point=t.TransformPoint(side*1.36f,.95f,-.38f);
                    return Physics.Linecast(eye,point,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                        ?hit.distance:5;
                }
                var car=cars.Where(c=>van?c.name=="Starex body":c.kind=="carBody"&&c.name.StartsWith("Sonata "))
                    .OrderByDescending(Clearance).ThenBy(c=>c.transform.position.x).First();
                var frame=car.transform;
                var doors=cars.Where(c=>c.kind=="carDoor"&&Vector3.Distance(c.transform.position,frame.position)<2.2f).ToArray();
                foreach(var d in doors)Log($"door {d.name} {frame.InverseTransformPoint(d.transform.position):F3}");
                var door=doors.OrderBy(d=>frame.InverseTransformPoint(d.transform.position).z).First();
                float side=Mathf.Sign(frame.InverseTransformPoint(door.transform.position).x);
                var pos=frame.TransformPoint(side*1.66f,0,-.12f);
                player.Warp(pos+frame.right*side*4,0);
                door.locked=false;door.opened=true;
                for(int k=0;k<35;k++)yield return new WaitForFixedUpdate();
                var n=Make(0,pos);n.Figure.rotation=Quaternion.LookRotation(-frame.right*side);
                Log($"entry {car.name} ready {door.EntryClear} board {n.BoardPassenger(car,door)}");
                Test(n.InTransit,"boarding");
                for(int f=0;f<111;f++){
                    n.AdvancePatrol(.05f);
                    var pivot=frame.TransformPoint(side*.89f,.95f,-.38f);
                    var eye=frame.TransformDirection(side*3.75f,.56f,1.17f);
                    if(f==100)Test(!n.InTransit&&Vector3.Distance(n.Position,pos)<.05f,"exit");
                    if(f%5==0)Log($"roof {van} {f} {n.HelmetTop(frame)}");
                    if(f==24||f==50||f==97)Snap((van?8:5)+(f==24?0:f==50?1:2),pivot,eye,45);
                    Snap((van?700:500)+f,pivot,eye,45);
                    if(f%10==0)yield return null;
                }
                Log($"exit {n.InTransit} {Vector3.Distance(n.Position,pos)}");
                n.gameObject.SetActive(false);Destroy(n.gameObject);
            }
            for(int k=0;k<24;k++){player.FleetTick(.51f);yield return null;}
            bool ridden=false;
            foreach(var bike in player.fleet.ToArray()){
                if(!bike||!bike.CanRide||bike.Occupied)continue;
                var pos=bike.transform.position+bike.Right*.82f;
                if(!Physics.Raycast(pos+Vector3.up,Vector3.down,out var h,2.4f)||h.normal.y<.8f||
                    Physics.CheckCapsule(h.point+Vector3.up*.35f,h.point+Vector3.up*1.7f,.27f))continue;
                player.Warp(pos+bike.Forward*30,0);
                var n=Make(0,h.point);n.Figure.rotation=Quaternion.LookRotation(bike.Forward);
                if(!n.OnBike(bike)){Destroy(n.gameObject);continue;}
                float gap=0,jump=0;
                Vector3 prior=n.Position;
                int grounded=0;
                for(int f=0;f<350;f++){
                    if(f==170)player.Warp(bike.transform.position+bike.Forward*4,0);
                    n.AdvancePatrol(.02f);
                    if(n.GripGap()>.001f&&n.GripGap()>gap)Log($"reach {f} {n.GripGap()} speed {bike.Speed} age {bike.MountAge} pressure {bike.SirenPressure}");
                    gap=Mathf.Max(gap,n.GripGap());
                    jump=Mathf.Max(jump,Vector3.Distance(prior,n.Position));prior=n.Position;
                    var eye=-bike.Right*2.9f+Vector3.up*.65f+bike.Forward*1.65f;
                    var pivot=bike.transform.position+Vector3.up;
                    if(f==32||f==146||f==212)Snap(f==32?11:f==146?12:13,pivot,eye,48);
                    if(f%3==0)Snap(900+f/3,pivot,eye,52);
                    yield return new WaitForFixedUpdate();
                    if(n.Fallen||n.dismounts>0&&++grounded>=24)break;
                }
                ridden=n.mounts==1&&n.dismounts==1&&!n.Fallen&&gap<.001f&&jump<.1f;
                Snap(14,bike.transform.position+Vector3.up,bike.Right*3.4f+Vector3.up*.42f+bike.Forward*1.65f,48);
                Log($"bike {n.mounts} {n.dismounts} fall {n.Fallen} gap {gap} jump {jump}");break;
            }
            Log($"recreated {recreated} faults {faults} ridden {ridden}");
            Test(faults==0&&ridden,"motion review");
            var cycle=CheckRespawn(player);
            while(cycle.MoveNext())yield return cycle.Current;
        }
    }
}
#endif
