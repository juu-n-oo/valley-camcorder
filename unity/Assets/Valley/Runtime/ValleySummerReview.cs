using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        internal string SummerPath(ValleyPlayer owner,Vector3 origin,Vector3 forward,Vector3 across){
            guide=owner;
            armed=true;
            arena=false;
            body=transform;
            body.position=origin+across;
            if(!GroundBelow(body.position+Vector3.up*3,6,out var ground))return "missing floor";
            body.position=ground.point;
            var goal=body.position+forward*10;
            bool sight=CanSee(goal+Vector3.up*1.24f);
            bool direct=Passage(body.position,forward,10);
            Plan(body.position,goal);
            AdvancePlanUntil(double.PositiveInfinity);
            return $"route {body.position} sight={sight} clear={direct} path={path.Count} remaining={nearest:F2}";
        }
    }

    [DefaultExecutionOrder(320)]
    public sealed class ValleySummerReview : MonoBehaviour
    {
        string folder;
        ValleyPlayer player;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"--valley-summer-review");
            if(index<0||index+1>=args.Length)return;
            var run=new GameObject("Summer map comparison").AddComponent<ValleySummerReview>();
            Application.runInBackground=true;
            run.folder=args[index+1];run.StartCoroutine(GuardReview(run.Review()));
        }
        // Unity silently leaves a command-line review running if a nested step throws.
        internal static IEnumerator GuardReview(IEnumerator action)
        {
            var stack=new Stack<IEnumerator>();stack.Push(action);
            while(stack.Count>0){
                var next=stack.Peek();
                bool more;
                object now;
                try{more=next.MoveNext();now=more?next.Current:null;}
                catch(Exception ex){
                    Debug.LogException(ex);
                    while(stack.Count>0)(stack.Pop() as IDisposable)?.Dispose();
                    Finish(1);yield break;
                }
                if(!more){(stack.Pop() as IDisposable)?.Dispose();continue;}
                if(now is IEnumerator child && now is not CustomYieldInstruction){stack.Push(child);continue;}
                yield return now;
            }
        }
        IEnumerator Review()
        {

            Directory.CreateDirectory(folder);
            yield return null;yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();
            player.PlayTape(false);player.enabled=false;
            player.Warp(ValleyManifest.Point(player.world.Map.spawn),180,0);
            for(int i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            {
                var cam=player.view;
                var map=player.world.Map;
                var structures=player.world.transform.Find("Roads, buildings and structures");
                var terrain=new ValleyGroundSurface();
                foreach(var filter in player.world.transform.Find("Terrain").GetComponentsInChildren<MeshFilter>())terrain.Add(filter);
                Vector3 Ground(Vector3 v){terrain.Sample(v,out var y);v.y=y+1.6f;return v;}
                var study=structures.Find("Amseojae");
                foreach(var panel in study.GetComponentsInChildren<ValleyFixture>())panel.Use();
                yield return new WaitForSeconds(.7f);
                var views40=new List<(string,Vector3,Vector3,float)>();
                void Shot(string id,Vector3 eye,Vector3 target,float f=60)=>views40.Add((id,eye,target,f));
                Shot("pool",new(-4,1.39f,40),new(23,8,36));
                Shot("swim",new(4,1.07f,31),new(9,.1f,36));
                Shot("water",new(-16,3.1f,44),new(5,.8f,32),51);
                var bank=Array.Find(map.river,row=>row.z>=485);
                var riverEye=new Vector3((bank.left+bank.right)*.5f+7,2.1f,-bank.z+14);
                Shot("river",riverEye,riverEye+new Vector3(-11,-1.2f,-28));
                Shot("bridge2",new(-47,2,186),new(-42,2.6f,165),53);
                Shot("bridge2b",new(-36,5,-24+165),new(-42,2,165),63);
                Shot("bridge3",new(-312,3,-424),new(-332,5,-410),52);
                Shot("bridge3b",new(-350,7,-425),new(-332,4,-411),54);
                Shot("deck",new(-332.9f,5.89f,-431),new(-330.7f,4.7f,-396),53);
                Shot("court",Ground(new(-158,7,-475)),new(-140,9,-477));
                Shot("pagoda",Ground(new(-158,7,-485)),new(-148,9,-479));
                Shot("road",Ground(new(-252,10,-514)),new(-266,15,-490));
                Shot("lodge",new(-364,16,-517),new(-368,6,-538));
                Shot("sanctuary",new(-131.58f,10.26f,-488.1f),new(-128.5f,10.21f,-488.1f),73);
                var hall=structures.Find("Chaeun painted eaves");
                Shot("altar",hall.TransformPoint(0,1.52f,-1.05f),hall.TransformPoint(0,1.32f,1.96f),71);
                Shot("altar2",hall.TransformPoint(-2.5f,1.43f,-1.31f),hall.TransformPoint(.45f,1.49f,1.7f),65);
                Shot("study",study.TransformPoint(-4,3.7f,-16),study.TransformPoint(0,1.63f,0),44);
                Shot("studyroom",study.TransformPoint(0,1.47f,-1.96f),study.TransformPoint(0,1.12f,1.36f),72);
                Shot("studyview",study.TransformPoint(.82f,1.36f,1.08f),study.TransformPoint(-.8f,1.05f,-3.5f),69);
                Shot("track",Ground(study.position+new Vector3(14,0,-15)),Ground(study.position+new Vector3(22,0,-33)));
                for(int j=0;j<4;j++){
                    var eye=Ground(hall.position+new Vector3(-24-j*6,0,23+j*5));
                    Shot("forest"+j,eye,eye+new Vector3(-11,1.5f-j*.4f,8-j*6),63);
                }
                foreach(var id in new[]{"muljon","geumsadam","shrine","gate","lecture"}){
                    var landmark40=Array.Find(map.landmarks,l=>l.id==id);
                    var pos=ValleyManifest.Point(landmark40.at);var rot=ValleyManifest.Turn(landmark40.yaw);
                    Vector3 L(float x,float y,float z)=>pos+rot*new Vector3(x,y,z);
                    Shot(id,L(2,3.6f,-19.5f),L(0,3,-5),50);
                    Shot(id+"near",L(1,1.5f,-11),L(0,1.65f,-4));
                    if(id=="shrine")Shot("shrinein",L(0,1.54f,-5.84f),L(0,1.48f,-3.25f),72);
                    if(id=="muljon"||id=="geumsadam"){
                        Shot(id+"hut",L(-8,1.48f,-13.4f),L(-12,1.2f,-7.5f));
                        Shot(id+"camp",L(-12,1.56f,-12),L(-15.4f,1.15f,-5.4f));
                    }
                }
                foreach(var inn in new[]{"Muljon","Geumseong","Geumsadam"}){
                    var building=structures.Find(inn+" period interior");
                    void Room(string n,Vector3 a,Vector3 b,float f=70)=>Shot(inn+n,building.TransformPoint(a),building.TransformPoint(b),f);
                    Room("hall",new(-.9f,1.52f,-5.85f),new(2.45f,1.32f,5.5f),64);
                    Room("lobby",new(.06f,1.46f,.53f),new(3.5f,1.29f,6.45f),66);
                    Room("desk",new(1.4f,1.43f,3.36f),new(4.4f,1.38f,6.76f));
                    Room("dining",new(-3.97f,1.33f,.58f),new(-2.52f,.68f,2.45f));
                    Room("restaurant",new(-1.32f,1.49f,-.8f),new(-5,1.02f,2.72f),65);
                    Room("kitchen",new(-3.88f,1.51f,3.31f),new(-3.71f,1.44f,6.64f));
                    Room("bed",new(2.39f,4.23f,-3.98f),new(5.8f,3.52f,-5.2f),72);
                    Room("reverse",new(2.55f,4.15f,-6.43f),new(6.15f,3.56f,-2.37f));
                    Room("bath",new(1.31f,4.03f,-6.37f),new(1.2f,3.28f,-4.97f),79);
                    Room("bath2",new(1.831f,4.28f,-5.96f),new(.56f,3.46f,-5.84f),91);
                    float back=inn=="Geumseong"?7.4f:7.1f;
                    Room("mirror",new(.97f,4.21f,1.56f-back),new(.975f,4.12f,-back),78);
                    Room("towel",new(.48f,4.25f,-5.74f),new(1.68f,4.06f,-6.83f),75);
                    Room("rail",new(1.66f,4.14f,-6.08f),new(.55f,3.87f,-4.92f),83);
                    Room("wet",new(1.79f,4.4f,-5.95f),new(.78f,2.93f,-5.97f),91);
                }
                player.Equipment.PresentationRoot.gameObject.SetActive(false);
                player.Equipment.WeaponRoot.gameObject.SetActive(false);
                foreach(var inn in new[]{"Muljon","Geumseong","Geumsadam"}){
                    var b=structures.Find(inn+" period interior");
                    void Interior(string n,Vector3 a,Vector3 t,float f=66)=>Shot(inn+n,b.TransformPoint(a),b.TransformPoint(t),f);
                    Interior("counter",new(3.84f,1.56f,1.72f),new(3.81f,1.37f,5.17f),61);
                    Interior("arrival",new(-.24f,1.52f,-3.82f),new(3.65f,1.14f,3.81f),70);
                    Interior("suite",new(2.5f,4.09f,-5.94f),new(5.9f,3.53f,-4.11f),62);
                    Interior("window",new(6.33f,4.18f,-2.37f),new(4.22f,3.57f,-5.9f));
                    Interior("food",new(-4.72f,1.54f,-.16f),new(-2.89f,1.11f,2.06f),61);
                    Interior("tables",new(-1.77f,1.47f,-1.04f),new(-4.32f,1.08f,3.56f),63);
                }
                Shot("valley",study.position+new Vector3(-72,42,38),study.position+new Vector3(-33,-4,-12),54);
                Shot("maru",study.TransformPoint(-3.71f,1.44f,-2.59f),study.TransformPoint(2.52f,1.12f,-1.24f),64);
                Shot("buddha",hall.TransformPoint(-1.76f,1.37f,-1.61f),hall.TransformPoint(0,1.52f,1.88f),51);
                Shot("bridgewide",new(-319,11,-431),new(-332,4.8f,-410),55);
                Shot("lake",new(-10,1.66f,35),new(10,1,39),55);
                Shot("green",Ground(new(-151,0,-509)),Ground(new(-172,0,-498)),56);
                foreach(var id in new[]{"muljon","geumsadam","shrine","gate"}){
                    var place=Array.Find(map.landmarks,l=>l.id==id);
                    var pos=ValleyManifest.Point(place.at);var rot=ValleyManifest.Turn(place.yaw);
                    Vector3 L(float x,float y,float z)=>pos+rot*new Vector3(x,y,z);
                    Shot(id+"wide",L(-11,2,-23),L(0,3.84f,-4),57);
                    if(id=="shrine"){
                        Shot("heritage",L(2,23,-19),L(0,0,19),61);
                        Shot("heritage2",L(.45f,1.45f,-3.11f),L(.31f,1.21f,.43f),68);
                    }
                    if(id=="muljon"||id=="geumsadam")Shot(id+"shop",L(-12.3f,1.49f,-11.79f),L(-9.8f,1.09f,-9.7f),64);
                }

                var grove=Ground(hall.position+new Vector3(-24,0,23));
                var dir=new Vector3(-11,0,8).normalized;
                Shot("slope",grove,grove+new Vector3(-.93f,.22f,.16f),64);
                Shot("grove",grove,grove+dir+Vector3.down*.035f,64);
                Shot("cover",grove+dir*.4f,grove+dir*6+Vector3.down*.31f,64);
                Shot("bank",new(-13,1.54f,-53),new(-22,1,-73),64);
                Shot("fence",Ground(new(-76,0,126)),new(-45,1,160),62);
                Shot("profile",new(0,4,59),new(21,7,36),56);
                Shot("above",new(3,30,41),new(23,5,38),58);
                for(int k=0;k<4;k++){
                    var road=Ground(new Vector3(-76+k*1.6f,0,126-5*k));
                    Shot("road"+k,road,new(-45,1,160),62);
                }
                Shot("bank2",new(-11,1.4f,-39),new(-17,.2f,-59),62);
                Shot("bank3",new(-12,1.4f,-55),new(-9,.2f,-35),62);
                Shot("channel",new(-49,1.45f,142),new(-45,1,165),64);
                Shot("shore",new(-4,1.39f,40),new(23,8,36),58);
                Physics.SyncTransforms();
                using(var check=new StreamWriter(Path.Combine(folder,"collision.txt"))){
                    foreach(var col in FindObjectsByType<MeshCollider>()){
                        if(!col.name.StartsWith("Chaeun forest cover"))continue;
                        var b=col.bounds;
                        check.WriteLine($"{col.name} {b.center} height={b.size.y}");
                        foreach(var h in new[]{1.34f,1.73f}){
                            var ray=new Ray(col.transform.position+Vector3.up*(h+.14f*col.transform.localScale.y/1.23f)-dir*4,dir);
                            check.WriteLine($"{h} blocked={col.Raycast(ray,out _,8)}");
                        }
                    }
                    for(int z=20;z<=55;z+=5)
                        if(Physics.Raycast(new Vector3(0,2,z),Vector3.right,out var hit,40))
                            check.WriteLine($"{z} {hit.transform.name} {hit.distance}");
                }
                Shot("face",hall.TransformPoint(-.38f,1.6f,.26f),hall.TransformPoint(0,1.62f,1.96f),37);
                Shot("leaves",grove+dir*2,grove+dir*6+Vector3.up*3+Vector3.right*5,54);
                Shot("seated",hall.TransformPoint(.21f,1.34f,-1.62f),hall.TransformPoint(0,1.46f,1.99f),38);
                Shot("scrolls",new(-131.35f,10.33f,-488.1f),new(-128.5f,10.30f,-488.1f),56);
                Shot("groveSide",grove+dir*3.7f,grove+dir*7+new Vector3(1,-.4f,1),67);
                Shot("crown",grove,grove+dir*5+Vector3.up*3,68);
                var names=("slope grove cover bank fence shrine Muljonkitchen Geumseongtables Geumsadamfood Geumseongbath Muljonbath Geumseongbed Geumseongwindow Muljoncounter Muljondesk Geumseongarrival geumsadamcamp muljoncamp geumsadamwide muljonwide bridge3b bridge3 valley forest3 study court buddha sanctuary lake profile above road0 road1 road2 road3 bank2 bank3 channel shore seated scrolls groveSide crown Geumseongbath2 Muljonbath2 Geumseongwet Muljonwet Geumsadamwet Geumsadamcounter Geumseongcounter Muljonrail Geumseongrail Muljontowel Geumseongtowel Geumsadamtowel Muljonmirror Geumseongmirror Geumsadammirror face leaves").Split(' ');
                bool quick=Array.IndexOf(Environment.GetCommandLineArgs(),"--summer-short")>=0;
                if(quick)names="slope grove cover leaves groveSide crown bank channel bridge3b valley above fence road1 study Geumseongbath Muljonmirror".Split(' ');
                File.WriteAllLines(Path.Combine(folder,"views.txt"),names);
                using var log=new StreamWriter(Path.Combine(folder,"samples.csv"));
                log.AutoFlush=true;
                log.WriteLine("id,x,y,z,fov,median_ms,unity_allocated_bytes");
                Debug.Log("GROVE "+grove.ToString("F3"));
                for(int i=0;i<names.Length;i++){
                    var (_,eye,goal,lens)=views40.First(v=>v.Item1==names[i]);
                    int w=i<5?1280:1680,h=i<5?960:1050;
                    cam.fieldOfView=lens;cam.aspect=(float)w/h;
                    var turn=Quaternion.LookRotation(goal-eye);
                    for(int frame=0;frame<6;frame++){
                        cam.transform.SetPositionAndRotation(eye,turn);
                        yield return null;
                    }
                    var ms=new double[3];
                    var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
                    var target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var prev=RenderTexture.active;
                    cam.rect=new Rect(0,0,1,1);
                    for(int pass=-1;pass<3;pass++){
                        var start=Time.realtimeSinceStartupAsDouble;
                        RenderPipeline.SubmitRenderRequest(cam,new RenderPipeline.StandardRequest{destination=target});
                        RenderTexture.active=target;tex.ReadPixels(new Rect(0,0,w,h),0,0,false);
                        RenderTexture.active=prev;
                        if(pass>=0)ms[pass]=(Time.realtimeSinceStartupAsDouble-start)*1000;
                    }
                    Array.Sort(ms);
                    log.WriteLine(FormattableString.Invariant($"{i+1},{eye.x},{eye.y},{eye.z},{lens},{ms[1]:F3},{UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()}"));
                    File.WriteAllBytes(Path.Combine(folder,$"{i+1:D2}.png"),tex.EncodeToPNG());
                    Destroy(tex);RenderTexture.ReleaseTemporary(target);
                }
                log.Close();
                if(quick){Debug.Log("SUMMER samples="+names.Length);Finish(0);yield break;}
                using var pathLog=new StreamWriter(Path.Combine(folder,"motion.csv"));
                pathLog.WriteLine("view,frame,ms,bytes");
                foreach(var key in new[]{"grove","Muljonhall","bridge3b","lake"}){
                    var (_,eye,goal,lens)=views40.First(v=>v.Item1==key);
                    cam.fieldOfView=lens;cam.aspect=4f/3;
                    var rot=Quaternion.LookRotation(goal-eye);
                    var last=Time.realtimeSinceStartupAsDouble;
                    for(int k=-18;k<48;k++){
                        float t=Mathf.Max(0,k)/47f;
                        cam.transform.SetPositionAndRotation(eye+rot*Vector3.forward*t*.85f,rot*Quaternion.Euler(0,21*t-10,0));
                        yield return null;
                        var now=Time.realtimeSinceStartupAsDouble;
                        if(k>=0)pathLog.WriteLine(FormattableString.Invariant($"{key},{k},{(now-last)*1000:F3},{UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()}"));
                        last=now;
                    }
                }
                pathLog.Close();
                yield return CrossBridge();
                Finish(0);
            }
        }
        IEnumerator CrossBridge(){
            using var report=new StreamWriter(Path.Combine(folder,"crossing.txt")){AutoFlush=true};
            var centre=new Vector3(-331.603f,0,-410.818f);
            var axis=new Vector3(-.072f,0,.9974f);
            var start=centre-axis*35;
            for(int i=0;i<=70;i+=2){
                if(!Physics.Raycast(start+axis*i+Vector3.up*12,Vector3.down,out var h,25,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                report.WriteLine($"{i} {h.point} {h.transform.name}");
                if(i==0)start=h.point;
            }
            var tick=new WaitForFixedUpdate();
            Time.timeScale=4;
            player.Warp(start+Vector3.up*.09f,Quaternion.LookRotation(axis).eulerAngles.y);
            for(int i=0;i<1250;i++){
                player.Step(Time.fixedDeltaTime,new ValleyPlayer.Controls{move=Vector2.up,run=true});
                yield return tick;
                if(Vector3.Dot(player.transform.position-start,axis)>69)break;
            }
            report.WriteLine($"walk {player.transform.position} metres={Vector3.Dot(player.transform.position-start,axis)}");
            var bike=FindAnyObjectByType<ValleyBicycle>();
            if(!bike||!bike.CanRide){report.WriteLine("Bike unavailable");yield break;}
            bike.StopControls();
            bike.Body.interpolation=RigidbodyInterpolation.None;
            bike.transform.SetPositionAndRotation(start+Vector3.up*.08f,Quaternion.LookRotation(-axis));
            bike.Body.position=bike.transform.position;
            bike.Body.rotation=bike.transform.rotation;
            bike.Body.linearVelocity=bike.Body.angularVelocity=Vector3.zero;
            Physics.SyncTransforms();
            bike.Body.WakeUp();
            yield return tick;
            player.Warp(bike.transform.position+bike.Right*.78f,Quaternion.LookRotation(axis).eulerAngles.y,0);
            player.Step(.02f,default);
            player.Step(.02f,new ValleyPlayer.Controls{range=true});
            for(int i=0;i<1700&&player.Bicycle;i++){
                yield return tick;
                var delta=bike.Body.position-start;
                var advance=Vector3.Dot(delta,axis);
                if(advance>69)break;
                var goal=axis*(advance+4)-delta;
                goal.y=0;
                float steer=Mathf.Clamp(Vector3.SignedAngle(bike.Forward,goal,Vector3.up)/27,-1,1);
                player.Step(Time.fixedDeltaTime,new ValleyPlayer.Controls{move=new Vector2(steer,bike.Speed<4?1:bike.Speed>5?-1:0)});
            }
            report.WriteLine($"bike {bike.Body.position} mounted={player.Bicycle!=null} metres={Vector3.Dot(bike.Body.position-start,axis)}");
            Time.timeScale=1;
            var probe=new GameObject("Route probe").AddComponent<ValleyCharacterDemo>();
            probe.enabled=false;
            var treeLine=new Vector3(-163.781f,6.057f,-454.257f);
            var forward=new Vector3(-11,0,8).normalized;
            var sideways=Vector3.Cross(Vector3.up,forward);
            foreach(float lane in new[]{0f,-2.85f,3.18f})
                report.WriteLine(probe.SummerPath(player,treeLine,forward,sideways*lane));
            Destroy(probe.gameObject);
        }
        static void Finish(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }
    }
}
