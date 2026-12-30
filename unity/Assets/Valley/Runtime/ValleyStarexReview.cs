using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
    // Opt-in integration check against the meshes and hierarchy in the baked scene.
    internal sealed partial class ValleyGuestMirror
    {
        // Offline review only. Never call readback in live play.
        static bool Still(RenderTexture source,string folder,string key){
            var old=RenderTexture.active;
            var pix=new Texture2D(source.width,source.height,TextureFormat.RGB24,false);
            try{
                RenderTexture.active=source;
                pix.ReadPixels(new Rect(0,0,source.width,source.height),0,0,false);
                pix.Apply(false);
                File.WriteAllBytes(Path.Combine(folder,key+".png"),pix.EncodeToPNG());
                int lo=765,hi=0;
                for(int y=3;y<source.height;y+=9)for(int x=3;x<source.width;x+=9){
                    Color32 c=pix.GetPixel(x,y);
                    int v=c.r+c.g+c.b;
                    lo=Math.Min(lo,v);hi=Math.Max(hi,v);
                }
                if(hi-lo<15)Debug.LogWarning("GLASS low contrast "+key);
                return hi>0;
            }finally{RenderTexture.active=old;Destroy(pix);}
        }

        static Color32[] ReadSilver(RenderTexture source,Texture2D tex){
            var old=RenderTexture.active;
            try{
                RenderTexture.active=source;
                tex.ReadPixels(new Rect(0,0,source.width,source.height),0,0,false);
                tex.Apply(false);
                return tex.GetPixels32();
            }finally{RenderTexture.active=old;}
        }
        static int SilverDifference(Color32[] a,Color32[] b){
            int n=0;
            for(int i=0;i<a.Length;i++)
                if(Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b)>36)n++;
            return n;
        }

        // --mirror-life only. Read the installed silver at the unmodified first-person
        // eye, then measure each contribution by subtraction within the very same frame.
        bool LifePixels(ValleyPlayer local,Transform other,MeshRenderer expected,string folder,string key,int extra=0)
        {
            var view=local.view;
            var bodyRoot=local.GetComponent<ValleyNajin>().FieldBody;
            var before=new Dictionary<Renderer,(bool enabled,bool off,bool shown)>();
            void Record(Transform group){
                if(!group)return;
                foreach(var r in group.GetComponentsInChildren<Renderer>(true))
                    before[r]=(r.enabled,r.forceRenderingOff,r.gameObject.activeInHierarchy);
            }
            var gearRoot=extra is 33 or 34?local.melee?.root:local.Equipment.WeaponRoot;
            Record(local.transform);Record(bodyRoot);Record(gearRoot);Record(other);
            if(!Refresh(view,true)||active!=expected||!image){
                Debug.LogError("GLASS LIFE wrong mirror "+key+" eye="+view.transform.position);return false;
            }
            var tex=new Texture2D(image.width,image.height,TextureFormat.RGB24,false);
            Color32[] Copy()=>ReadSilver(image,tex);
            try{
                var normal=Copy();
                File.WriteAllBytes(Path.Combine(folder,key+"-Silver.png"),tex.EncodeToPNG());
                int Delta(Transform group){
                    var hidden=new List<Renderer>();
                    try{
                        if(group)foreach(var item in group.GetComponentsInChildren<Renderer>(true)){
                            if(item.forceRenderingOff)continue;
                            hidden.Add(item);item.forceRenderingOff=true;
                        }
                        if(!Refresh(view,true)||active!=expected)return -1;
                        return SilverDifference(normal,Copy());
                    }finally{foreach(var item in hidden)if(item)item.forceRenderingOff=false;}
                }
                int noise=Delta(null);
                int body=Delta(local.GetComponent<ValleyNajin>().FieldBody);
                int gear=Delta(gearRoot);
                bool exposed=true;
                if(extra!=0){
                    // Capture the actual first-person projection after restoring the direct
                    // prop. Only the silver texture differs between the paired renders.
                    var probe=Inspection(local);
                    var viewTex=RenderTexture.GetTemporary(768,576,24);
                    var rgb=new Texture2D(768,576,TextureFormat.RGB24,false);
                    try{
                        probe.CopyFrom(view);probe.enabled=false;
                        probe.transform.SetPositionAndRotation(view.transform.position,view.transform.rotation);
                        probe.targetTexture=viewTex;probe.projectionMatrix=view.projectionMatrix;
                        Color32[] Frame(string suffix){
                            probe.Render();
                            var pixels=ReadSilver(viewTex,rgb);
                            if(suffix!=null)File.WriteAllBytes(Path.Combine(folder,key+suffix+".png"),rgb.EncodeToPNG());
                            return pixels;
                        }
                        var masked=Frame("-NoGearReflection");
                        int jitter=SilverDifference(masked,Frame(null));
                        bool rebound=Refresh(view,true)&&active==expected;
                        int visible=SilverDifference(masked,Frame("-Composited"));
                        exposed=rebound&&visible>jitter+8;
                        Debug.Log($"GLASS GEAR {key} repeat={jitter} exposed={visible} pass={exposed}");
                    }finally{
                        probe.targetTexture=null;RenderTexture.ReleaseTemporary(viewTex);
                        Destroy(rgb);Destroy(probe.gameObject);
                    }
                }
                int npc=Delta(other);
                int limit=noise+8;
                int leaks=0;
                foreach(var entry in before){
                    var r=entry.Key;
                    if(r&&r.enabled==entry.Value.enabled&&r.forceRenderingOff==entry.Value.off&&
                        r.gameObject.activeInHierarchy==entry.Value.shown)continue;
                    if(++leaks<=3)Debug.LogWarning("GLASS LIFE state changed "+(r?r.name:"destroyed"));
                }
                bool ok=exposed&&noise>=0&&body>limit&&gear>limit&&npc>limit&&leaks==0;
                Debug.Log($"GLASS LIFE {key} eye={view.transform.position} slot={(extra!=0?extra:local.Equipment.Selected)} repeat={noise} self={body} gear={gear} other={npc} unrestored={leaks} pass={ok}");
                return ok;
            }finally{Destroy(tex);Refresh(view,true);}
        }

        // Deliberately destructive. Runs at the very end of the opt-in review only.
        bool CheckBrokenSilver(ValleyPlayer local,string folder){
            var probe=Inspection(local);
            var rt=RenderTexture.GetTemporary(640,480,24);
            int passed=0;
            var pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try{
                probe.targetTexture=rt;
                foreach(bool sedan in new[]{true,false}){
                    var pane=panes.Find(p=>!p.mobile&&p.owner&&!p.owner.Broken&&
                        (sedan?p.owner.name=="Sonata glass":p.owner.name.StartsWith("Starex mirror glass")));
                    if(pane==null)continue;
                    var frame=pane.renderer.transform;
                    var centre=frame.TransformPoint(pane.center);
                    var front=frame.TransformDirection(pane.normal);
                    probe.transform.SetPositionAndRotation(centre+front*.65f,Quaternion.LookRotation(-front,frame.up));
                    Clear();ReleaseRoad();RefreshVehicles(probe,true);
                    string key=sedan?"EF":"Starex";
                    bool bound=Array.Exists(road,s=>s.pane==pane&&s.target);
                    probe.Render();Still(rt,folder,key+"-Intact");
                    var baseline=ReadSilver(rt,pixels);
                    probe.Render();
                    int repeat=SilverDifference(baseline,ReadSilver(rt,pixels));
                    pane.renderer.GetPropertyBlock(block);
                    var prior=block.GetTexture("_SuiteReflection");
                    int exposed=0;
                    try{
                        block.SetTexture("_SuiteReflection",Texture2D.blackTexture);
                        pane.renderer.SetPropertyBlock(block);
                        probe.Render();
                        exposed=SilverDifference(baseline,ReadSilver(rt,pixels));
                    }finally{
                        if(prior)block.SetTexture("_SuiteReflection",prior);
                        pane.renderer.SetPropertyBlock(block);
                    }
                    pane.owner.ToyImpact(Mathf.Max(2,pane.owner.durability+1),centre,-front);
                    RefreshVehicles(probe);
                    bool released=!Array.Exists(road,s=>s.pane==pane);
                    bool gone=pane.owner.Broken&&(!pane.renderer||!pane.renderer.enabled||!pane.renderer.gameObject.activeInHierarchy);
                    probe.Render();Still(rt,folder,key+"-Broken");
                    int changed=SilverDifference(baseline,ReadSilver(rt,pixels));
                    bool ok=bound&&prior&&released&&gone&&exposed>repeat+8&&changed>repeat+8;
                    if(ok)passed++;
                    Debug.Log($"GLASS BREAK {key} bound={bound} exposed={exposed} change={changed} repeat={repeat} released={released} gone={gone} pass={ok}");
                }
            }finally{
                ReleaseRoad();probe.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Destroy(pixels);Destroy(probe.gameObject);
            }
            return passed==2;
        }

        internal IEnumerator ReviewLife(ValleyPlayer local,string folder){
            player=local;
            var orbit=local.GetComponent<ValleyYunmi>();
            bool third=orbit.ThirdPerson;
            float step=Time.captureDeltaTime;
            int passed=0;
            bool extended=Array.IndexOf(Environment.GetCommandLineArgs(),"--mirror-gear")>=0;
            int expected=extended?12:6,updates=0;
            bool shattered=false;
            var original=(int[])local.gadgets.Clone();
            var controls=local.rideControls;
            try{
                orbit.ThirdPerson=false;
                Time.captureDeltaTime=.04f;
                for(int i=0;i<expected&&rooms.Count>0&&basins.Count>0;i++){
                    int extra=i<6?0:i<8?30:i<10?33:34;
                    bool bath=(i&1)!=0;
                    var surface=bath?basins[0]:rooms[0].surface;
                    if(!surface)continue;
                    var frame=surface.transform;
                    var floor=bath?basinCenters[0]:vanityCenters[0];
                    floor.y=rooms[0].surface.transform.position.y+.04f;
                    var heading=Vector3.ProjectOnPlane(frame.forward,Vector3.up).normalized;
                    var at=floor-heading*1.04f+frame.right*.13f;
                    var mark=floor-heading*1.52f-frame.right*.30f;
                    FieldUniform.ReviewDress((i%6)/2*3,local);
                    local.Warp(at,frame.eulerAngles.y,bath?-26:-16);
                    if(extra==0)local.Equipment.Select(20);
                    else{
                        local.gadgets[0]=extra;
                        if(extra is 33 or 34){
                            double start=Time.realtimeSinceStartupAsDouble;
                            while(!ValleyMelee.ReviewClose(extra)&&Time.realtimeSinceStartupAsDouble-start<30)yield return null;
                            if(!ValleyMelee.ReviewClose(extra)){Debug.LogError("GLASS GEAR load "+extra);continue;}
                        }
                    }
                    var dummy=local.Facilities.CreateAnimationDemo();
                    try{
                        dummy.BeginPatrol(mark,true,local.transform,1);
                        dummy.enabled=false;
                        dummy.Figure.SetPositionAndRotation(mark,Quaternion.LookRotation(heading));
                        for(int n=0;n<30;n++){
                            if(extra!=0)local.rideControls=new ValleyPlayer.Controls{slot=n==1?extra:0};
                            local.CombatBoundary.Reset();local.ReviewEndurance();
                            yield return null;
                        }
                        yield return new WaitForEndOfFrame();
                        string key="Life-"+(bath?"Basin-":"Vanity-")+(i%6)/2+(extra==0?"":"-Gear"+extra);
                        var screen=ScreenCapture.CaptureScreenshotAsTexture();
                        try{File.WriteAllBytes(Path.Combine(folder,key+".png"),screen.EncodeToPNG());}
                        finally{Destroy(screen);}
                        bool ready=extra==0||(extra==30?!local.CloseWeapon&&local.Equipment.Selected==30:
                            local.CloseWeapon&&local.melee.id==extra);
                        if(!ready)Debug.LogError("GLASS GEAR not drawn "+key);
                        if(ready&&LifePixels(local,dummy.transform,surface,folder,key,extra)&&(!bath||basinFrame))passed++;
                        if(extra!=0&&active==surface){
                            // No forced rendering between target movement and the sample.
                            // The production LateUpdate must invalidate the silver itself.
                            var old=dummy.Figure.position;
                            dummy.Figure.position+=frame.right*.12f;
                            float scheduled=nextFrame;
                            int startFrame=Time.frameCount;
                            do{yield return new WaitForEndOfFrame();}
                            while(nextFrame==scheduled&&Time.frameCount-startFrame<4);
                            int frames=Time.frameCount-startFrame;
                            bool advanced=active==surface&&nextFrame!=scheduled&&frames<=3;
                            var rgb=new Texture2D(image.width,image.height,TextureFormat.RGB24,false);
                            try{
                                var moved=ReadSilver(image,rgb);
                                if(!Refresh(local.view,true))continue;
                                int repeat=SilverDifference(moved,ReadSilver(image,rgb));
                                dummy.Figure.position=old;
                                if(!Refresh(local.view,true))continue;
                                int shift=SilverDifference(moved,ReadSilver(image,rgb));
                                bool fresh=advanced&&shift>repeat+8;
                                if(fresh)updates++;
                                Debug.Log($"GLASS UPDATE {key} frames={frames} repeat={repeat} shift={shift} pass={fresh}");
                            }finally{Destroy(rgb);}
                        }
                        if(extra==0&&bath&&basinFrame){
                            // Same player, camera and frame. Restore the old pane
                            // just for one control capture, never in live play.
                            var casing=frame.parent.Find("Washstand surround");
                            var position=frame.localPosition;
                            var angle=frame.localRotation;
                            try{
                                if(casing)casing.gameObject.SetActive(false);
                                var wall=position;
                                wall.z-=.019f+.309f*Mathf.Sin(BasinTilt*Mathf.Deg2Rad);
                                frame.SetLocalPositionAndRotation(wall,Quaternion.Euler(0,180,0));
                                basinCenters[0]=frame.position;
                                bool valid=Refresh(local.view,true)&&active==surface&&Still(image,folder,key+"-Flat");
                                Debug.Log($"GLASS LIFE {key} flatControl={valid} tilt={BasinTilt} frame={casing!=null}");
                            }finally{
                                frame.SetLocalPositionAndRotation(position,angle);
                                basinCenters[0]=frame.position;
                                if(casing)casing.gameObject.SetActive(true);
                                Refresh(local.view,true);
                            }
                        }
                    }finally{if(dummy)Destroy(dummy.gameObject);}
                }
                if(extended)shattered=CheckBrokenSilver(local,folder);
            }finally{
                orbit.ThirdPerson=third;Time.captureDeltaTime=step;
                if(extended){original.CopyTo(local.gadgets,0);local.rideControls=controls;}
            }
            bool ok=passed==expected&&(!extended||updates==6&&shattered);
            Debug.Log($"GLASS LIFE passed={passed}/{expected} updates={updates} shattered={shattered} pass={ok}");
            Application.Quit(ok?0:1);
        }

        Camera Inspection(ValleyPlayer local){
            player=local;
            var probe=new GameObject("Reflection audit").AddComponent<Camera>();
            probe.CopyFrom(local.view);
            probe.enabled=false;
            probe.targetTexture=null;
            probe.rect=new Rect(0,0,1,1);
            probe.nearClipPlane=.015f;
            probe.fieldOfView=48;
            probe.ResetProjectionMatrix();
            return probe;
        }

        internal IEnumerator ReviewGallery(ValleyPlayer local,string folder,Action<bool> completed){
            var probe=Inspection(local);
            bool was=enabled;
            enabled=false;
            int passed=0;
            double peak=0,sum=0;
            try{
                int roomsEnd=rooms.Count,basinsEnd=roomsEnd+basins.Count;
                int total=basinsEnd+panes.Count;
                for(int i=0;i<total;i++){
                    var pane=i<basinsEnd?null:panes[i-basinsEnd];
                    if(pane!=null&&pane.mobile)continue;
                    var renderer=i<roomsEnd?rooms[i].surface:i<basinsEnd?basins[i-roomsEnd]:pane.renderer;
                    string id=$"Gallery-{i:D3}";
                    if(!renderer){Debug.LogError("GLASS missing "+id);continue;}
                    var frame=renderer.transform;
                    var centre=frame.TransformPoint(i<roomsEnd?rooms[i].center:pane!=null?pane.center:Vector3.zero);
                    var front=pane==null?-frame.forward:frame.TransformDirection(pane.normal);
                    probe.transform.SetPositionAndRotation(centre+front*(pane==null?1.05f:.65f),Quaternion.LookRotation(-front,frame.up));
                    Clear();ReleaseRoad();
                    RenderTexture target=null;
                    double start=Time.realtimeSinceStartupAsDouble;
                    if(pane==null){
                        if(Refresh(probe,true)&&active==renderer)target=image;
                    }else{
                        RefreshVehicles(probe,true);
                        foreach(var slot in road)if(slot.pane==pane)target=slot.target;
                    }
                    double elapsed=(Time.realtimeSinceStartupAsDouble-start)*1000;
                    peak=Math.Max(peak,elapsed);sum+=elapsed;
                    bool ok=target&&Still(target,folder,id);
                    if(ok)passed++;
                    Debug.Log($"GLASS {id} {renderer.name} at {centre} submitted={ok} batchCPUms={elapsed:F2}");
                    yield return null;
                }
                Debug.Log($"GLASS gallery suites={roomsEnd} basins={basins.Count} parked={RoadPaneCount} passed={passed} sumMs={sum:F2} peakMs={peak:F2}");
                completed(roomsEnd==24&&basins.Count==24&&RoadPaneCount==57&&passed==105);
            }finally{Clear();ReleaseRoad();Destroy(probe.gameObject);enabled=was;}
        }

        internal bool CrewGlass(ValleyPlayer local,ValleyHouseArmor car,string folder,string id){
            var pane=panes.Find(p=>p.mobile&&p.vehicle==car);
            if(pane==null||!pane.renderer)return false;
            var eye=car.PositionInCar(car.places[0])+(car.transform.up*Mathf.Min(1.134f,car.Headroom-.525f)+car.transform.forward*.025f)*car.SizeFactor;
            var line=pane.renderer.transform.position-eye;
            var probe=Inspection(local);
            var shot=RenderTexture.GetTemporary(960,720,24);
            try{
                probe.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(line,car.transform.up));
                Clear();ReleaseRoad();
                RefreshVehicles(probe,true);
                var found=Array.Find(road,s=>s.pane==pane);
                if(found==null||!found.target||!Still(found.target,folder,"CrewRT-"+id))return false;
                probe.targetTexture=shot;
                probe.Render();
                var ok=Still(shot,folder,"CrewGlass-"+id);
                Debug.Log($"GLASS crew {id} occupants={car.Occupants} angle={Vector3.Angle(line,car.transform.forward):F1} projected={ok}");
                if(!ok||car.Occupants!=4)return false;
                var rt=found.target;
                var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                var masked=new List<Renderer>();
                try{
                    var normal=ReadSilver(rt,tex);
                    if(!CaptureRoad(probe,found,pane))return false;
                    int repeat=SilverDifference(normal,ReadSilver(rt,tex));
                    foreach(var place in car.places){
                        if(place==null||!place.actor||!place.actor.Figure)continue;
                        foreach(var part in place.actor.Figure.GetComponentsInChildren<Renderer>(true)){
                            if(part.forceRenderingOff)continue;
                            masked.Add(part);part.forceRenderingOff=true;
                        }
                    }
                    if(!CaptureRoad(probe,found,pane))return false;
                    int changed=SilverDifference(normal,ReadSilver(rt,tex));
                    File.WriteAllBytes(Path.Combine(folder,"CrewMasked-"+id+".png"),tex.EncodeToPNG());
                    bool reflected=changed>repeat+8;
                    Debug.Log($"GLASS crewPixels {id} repeat={repeat} passenger={changed} masked={masked.Count} passed={reflected}");
                    return reflected;
                }finally{
                    foreach(var part in masked)if(part)part.forceRenderingOff=false;
                    Destroy(tex);
                }
            }finally{
                probe.targetTexture=null;
                RenderTexture.ReleaseTemporary(shot);
                Destroy(probe.gameObject);
                ReleaseRoad();
            }
        }
    }

    public sealed class ValleyStarexReview : MonoBehaviour
    {
        string folder;
        ValleyPlayer player;
        readonly List<string> passed=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args=Environment.GetCommandLineArgs();var i=Array.IndexOf(args,"--valley-starex-review");
            if(i<0||i+1>=args.Length)return;
            var review=new GameObject("Starex integration review").AddComponent<ValleyStarexReview>();
            Application.runInBackground=true;review.folder=args[i+1];review.StartCoroutine(ValleySummerReview.GuardReview(review.GuardedCheck()));
        }
        IEnumerator GuardedCheck()
        {
            var check=Check();
            while(true)
            {
                bool pending=false;object current=null;Exception error=null;
                try { pending=check.MoveNext();if(pending)current=check.Current; }
                catch(Exception caught) { error=caught; }
                if(error!=null){Require(false,"Review exception: "+error);yield break;}
                if(!pending)yield break;
                yield return current;
            }
        }
        bool Require(bool value,string message)
        {
            if(value){passed.Add(message);Debug.Log("STAREX PASS "+message);return true;}
            File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));
            Debug.LogError("STAREX FAIL "+message);Exit(1);return false;
        }
        IEnumerator Frames(int count)
        {
            for(int i=0;i<count;i++){
                Time.timeScale=1;
                player.Step(.02f,default);
                yield return new WaitForFixedUpdate();
            }
        }
        static byte Paint(ValleyFixture body)
        {
            var face=body.GetComponentsInChildren<MeshRenderer>().First(r=>r.sharedMaterial.GetInt("_Kind") is 39 or 58 or 59);
            var style=face.sharedMaterial.GetInt("_Kind");
            return style is 58 or 59 ? (byte)style : face.GetComponent<MeshFilter>().sharedMesh.colors32[0].r;
        }
        IEnumerator Check()
        {
            Directory.CreateDirectory(folder);
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
            yield return null;yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();player.PlayTape(false);player.enabled=false;
            yield return Frames(3);
            var all=FindObjectsByType<ValleyFixture>();
            var vans=all.Where(f=>f.name=="Starex body").ToArray();
            var sonatas=all.Where(f=>f.kind=="carBody"&&f.name.StartsWith("Sonata ")).ToArray();
            var parts=all.Where(f=>f.name.StartsWith("Starex ")).ToArray();
            if(!Require(vans.Length==8&&sonatas.Length==22,"Eight Starex vans retain all eleven Sonatas"))yield break;
            bool Aligned(ValleyFixture fixture){
                string panel=fixture.name switch{
                    "Starex tailgate"=>"Tail_Ruby",
                    "Starex door front left"=>"Left_Paint",
                    "Starex door front right"=>"Right_Paint",
                    _=>null};
                if(panel==null)return true;
                var node=fixture.transform.Find(panel);
                if(!node)return false;
                var centre=node.localPosition+Vector3.Scale(node.localScale,node.GetComponent<MeshFilter>().sharedMesh.bounds.center);
                return panel=="Tail_Ruby"?centre.z>0&&centre.z<.3f:Mathf.Abs(centre.x)<.1f&&centre.z>.2f&&centre.z<1;
            }
            if(!Require(parts.All(Aligned),"Rear lamp and front door skins match their hinge frames"))yield break;
            if(!Require(vans.Select(Paint).Distinct().Count()==2,"Separate grey and white baked paint variants"))yield break;
            if(!Require(parts.Count(p=>p.kind=="carDoor")==24&&parts.Count(p=>p.kind=="carLock")==24,
                "Two front doors and one right sliding door per van"))yield break;
            if(!Require(parts.Count(p=>p.kind=="carLid")==16&&parts.Count(p=>p.kind=="carTire")==32,
                "Bonnet, liftgate and four independent tires per van"))yield break;
            if(!Require(parts.Where(p=>p.kind=="carLock").All(p=>p.vehicleDoors?.Length==3&&p.window),
                "Every Starex sill tab links only its own three doors and pane"))yield break;
            var sourceMap=JsonUtility.FromJson<ValleyManifest>(player.world.manifest.text);
            var roadside=sourceMap.objects.Where(o=>o.label=="Starex body").Take(2).ToArray();
            Vector3 At(int i)=>ValleyManifest.Point(new[]{roadside[i].matrix[12],roadside[i].matrix[13],roadside[i].matrix[14]});
            var grey=vans.OrderBy(v=>Vector3.Distance(v.transform.position,At(0))).First();
            var white=vans.OrderBy(v=>Vector3.Distance(v.transform.position,At(1))).First();
            var facilities=FindAnyObjectByType<ValleyMapInteractions>();
            if(!Require(facilities.UnderCarRoof(grey.transform.TransformPoint(new Vector3(0,.36f,1.7f))),
                "Rear cabin aisle lowers the operator beneath the extended van roof"))yield break;
            player.GetComponent<ValleyYunmi>().ThirdPerson=true;
            player.Warp(grey.transform.TransformPoint(5,1,7),0);
            if(!Require(parts.Count(f=>f.name=="Starex hood"&&f.transform.Find("Hood_Paint")&&
                    !f.transform.Find("Starex hood trim"))==vans.Length,"One formed intake per moving hood"))yield break;
            if(!Require(parts.Count(f=>f.name=="Starex tailgate" && f.transform.Find("Starex tailgate trim"))==8 &&
                !all.Any(f=>f.name=="Sonata trunk" && f.transform.Find("Sonata trunk trim")),
                "Eight liftgate visors and original EF trunk appearance"))yield break;
            var sedans=sonatas.GroupBy(f=>f.transform.position).Select(g=>g.First()).OrderBy(f=>f.transform.position.z).ToArray();
            var sedan=sedans.OrderBy(f=>Vector3.Distance(f.transform.position,ValleyManifest.Point(player.world.Map.landmarks.First(l=>l.id=="muljon").at))).First();
            bool bundle=BattleRules.Has("--park-shell-review");
            if(bundle){
                var intacts=all.Select(x=>x.distantShell).Where(s=>s!=null).Distinct().ToArray();
                int near=0,far=0;
                long detailed=0,merged=0;
                foreach(var s in intacts){
                    var levels=s.Controller.GetLODs();
                    if(!Require(s.Intact&&levels.Length==2&&levels[1].screenRelativeTransitionHeight==0&&
                        levels[0].renderers.All(r=>r&&r.enabled&&r.GetComponentInParent<ValleyFixture>())&&
                        levels[1].renderers.All(r=>r&&r.enabled&&!r.GetComponent<Collider>()&&!r.GetComponentInParent<ValleyFixture>()),
                        "Coatings have no second hitbox or fixture"))yield break;
                    foreach(var r in levels[0].renderers){near++;detailed+=r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3;}
                    foreach(var r in levels[1].renderers){far++;merged+=r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3;}
                }
                Debug.Log($"PARK BUNDLE count={intacts.Length} before={near} after={far} high={detailed} low={merged}");
                if(!Require(intacts.Length==19&&near-far>=1200&&merged<detailed*.45,
                    "Nineteen cars with independent wheels, glazing and lamp sets"))yield break;
                var independent=FindObjectsByType<LODGroup>().Where(g=>g.GetComponent<ValleyFixture>()).ToArray();
                foreach(int level in new[]{0,1}){
                    foreach(var s in intacts)s.Controller.ForceLOD(level);
                    foreach(var g in independent)g.ForceLOD(level);
                    int shootingSlot=0;
                    foreach(var car in new[]{grey,white,sedan}){
                        Capture($"park-{shootingSlot}-{level}-front.png",car,new Vector3(5.4f,2.14f,-6.1f),new Vector3(0,car==sedan?.76f:.98f,0),42);
                        var aftLens=car==sedan?new Vector3(-2.5f,1.53f,5.53f):
                            car==white?new Vector3(2.81f,1.55f,3.49f):new Vector3(-4.6f,1.43f,6.3f);
                        Capture($"park-{shootingSlot}-{level}-rear.png",car,aftLens,new Vector3(0,.86f,car==white?1.54f:1.15f),car==white?55:42);
                        shootingSlot++;
                    }
                }
                foreach(var s in intacts)s.Controller.ForceLOD(-1);
                foreach(var g in independent)g.ForceLOD(-1);
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--parking-profile")>=0){
                var groups=FindObjectsByType<LODGroup>().Where(g=>g.GetComponent<ValleyFixture>()).ToArray();
                int applied=0;
                long sourceTriangles=0,reducedTriangles=0;
                foreach(var group in groups){
                    var levels=group.GetLODs();
                    if(levels.Length!=2||levels[0].renderers.Length!=levels[1].renderers.Length||
                      levels[1].screenRelativeTransitionHeight!=0){
                        Require(false,$"Parked detail mismatch on {group.name}");yield break;
                    }
                    for(int q=0;q<levels[0].renderers.Length;q++){
                        var a=levels[0].renderers[q];var b=levels[1].renderers[q];
                        if(!a||!b||b.transform.parent!=a.transform||a.sharedMaterial!=b.sharedMaterial||
                          b.GetComponent<Collider>()||b.name!=ValleyParkedDetail.Child){
                            Require(false,"Independent pivot, finish or collider mismatch");yield break;
                        }
                        sourceTriangles+=a.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3;
                        reducedTriangles+=b.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3;
                        applied++;
                    }
                }
                // Intact shells replace part of the old per-hinge distance
                // pass. Count each original surface exactly once across both.
                var shared=all.Select(f=>f.distantShell).Where(f=>f!=null&&f.Intact).Distinct().ToArray();
                var members=new HashSet<Renderer>(groups.SelectMany(g=>g.GetLODs()[0].renderers));
                if(!Require(members.Count==applied,"Independent coatings are disjoint"))yield break;
                int independentCount=applied;
                foreach(var shell in shared){
                    var tier=shell.Controller.GetLODs();
                    if(!Require(tier.Length==2&&tier[1].screenRelativeTransitionHeight==0&&
                       tier[0].renderers.All(r=>r&&r.enabled&&members.Add(r))&&
                       tier[1].renderers.All(r=>r&&r.enabled&&!r.GetComponent<Collider>()),
                       "No duplicate or missing renderer across shell and independent levels"))yield break;
                    foreach(var r in tier[0].renderers){
                        sourceTriangles+=r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3;
                        applied++;
                    }
                    foreach(var r in tier[1].renderers)
                        reducedTriangles+=r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3;
                }
                Debug.Log($"PARK COVERAGE standalone={independentCount} shell={applied-independentCount} total={applied} detailed={sourceTriangles} distant={reducedTriangles}");
                if(!Require(applied>350&&reducedTriangles<sourceTriangles*.5,"Distance variants cover the original fleet"))yield break;
                // The combined review already photographed both levels together.
                if(!bundle)foreach(var level in new[]{0,1}){
                    foreach(var shell in shared)shell.Controller.ForceLOD(level);
                    foreach(var group in groups)group.ForceLOD(level);
                    int vehicle=0;
                    foreach(var car in new[]{grey,white,sedan}){
                        var focus=new Vector3(0,car==sedan?.76f:.98f,0);
                        Capture($"park-{vehicle}-{level}-front.png",car,new Vector3(5.4f,2.14f,-6.1f),focus,42);
                        // Reuse the street-side reference position for the EF.
                        // The van framing can put the rear lens in a neighbouring cabin.
                        var rearLens=car==sedan?new Vector3(-2.5f,1.53f,5.53f):
                            car==white?new Vector3(2.81f,1.55f,3.49f):new Vector3(-4.6f,1.43f,6.3f);
                        Capture($"park-{vehicle}-{level}-rear.png",car,rearLens,new Vector3(0,.86f,car==white?1.54f:1.15f),car==white?55:42);
                        vehicle++;
                    }
                }
                foreach(var shell in shared)shell.Controller.ForceLOD(-1);
                foreach(var group in groups)group.ForceLOD(-1);
                Debug.Log($"PARK REVIEW groups={groups.Length} surfaces={applied} high={sourceTriangles} distant={reducedTriangles} restored=True");
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--parked-feet")>=0){
                var fleet=vans.Concat(sedans).ToArray();
                foreach(int id in new[]{3,4,11,15}){
                    var origin=ValleyManifest.Point(sourceMap.objects.First(x=>x.car==id&&x.kind=="carBody").matrix.Skip(12).Take(3).ToArray());
                    var selected=fleet.OrderBy(v=>(v.transform.position-origin).sqrMagnitude).First();
                    Capture("foot-"+id+"-l.png",selected,new Vector3(4.75f,.42f,-2.7f),new Vector3(0,.43f,0),44);
                    Capture("foot-"+id+"-r.png",selected,new Vector3(-4.75f,.42f,2.7f),new Vector3(0,.43f,0),44);
                    Capture("foot-"+id+"-axle.png",selected,new Vector3(2.47f,.21f,-1.96f),new Vector3(.78f,.231f,-1.36f),45);
                }
            }
            foreach(var car in new[]{grey,sedan})
            {
                var tag=car==grey?"van":"ef";
                Capture(tag+"-face.png",car,new Vector3(1.83f,1.21f,-5.02f),new Vector3(0,.86f,-1.51f),43);
                Capture(tag+"-rear.png",car,new Vector3(-2.5f,1.53f,5.53f),new Vector3(0,.84f,1.15f),41);
                Capture(tag+"-side.png",car,new Vector3(5.7f,1.25f,0),new Vector3(0,.89f,0),39);
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"--road-glass")>=0){
                    var mirrors=FindAnyObjectByType<ValleyGuestMirror>();
                    if(!Require(mirrors&&mirrors.RoadPaneCount==57,"All 57 exterior and interior glass faces registered, got "+(mirrors?mirrors.RoadPaneCount:0)))yield break;
                    for(int i=-1;i<=1;i++){
                        var mirrorEye=i==0?new Vector3(.07f,car==grey?1.49f:1.13f,.08f):new Vector3(i*1.135f,car==grey?1.39f:1.04f,.044f);
                        var aim=i==0?(car==grey?new Vector3(0,1.638f,-.673f):new Vector3(0,1.243f,-.335f)):
                            (car==grey?new Vector3(i*.976f,1.352f,-.909f):new Vector3(i*1.024f,.989f,-.690f));
                        Capture(tag+"-glass-"+(i+1)+".png",car,mirrorEye,aim,i==0?24:23);
                    }
                }
            }
            if(!Require(sedans.Length==11,"Eleven distinct EF locations"))yield break;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--mirror-matrix")>=0){
                var gallery=FindAnyObjectByType<ValleyGuestMirror>();
                if(!Require(gallery!=null,"Mirror manager"))yield break;
                bool allPanes=false;
                var samples=gallery.ReviewGallery(player,folder,value=>allPanes=value);
                try{while(samples.MoveNext())yield return samples.Current;}
                finally{(samples as IDisposable)?.Dispose();}
                if(!Require(allPanes,"24 vanities + 24 basins + 57 parked mirrors"))yield break;
            }
            var controller=player.GetComponent<CharacterController>();
            int landings=0,panels=0;
            foreach(var car in vans.Concat(sedans))
            {
                bool van=car.name=="Starex body";
                var frame=car.transform;
                player.Warp(frame.position+Vector3.up*5+Vector3.right*3,0);
                Physics.SyncTransforms();
                foreach(var z in van?new[]{-1.8f}:new[]{-1.6f,2f})
                {
                    float expected=van?1.183f:z<0?.848f:.923f;
                    var start=frame.TransformPoint(0,2.6f,z);
                    if(!Physics.Raycast(start,Vector3.down,out var panelHit,2.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                       || Mathf.Abs(frame.InverseTransformPoint(panelHit.point).y-expected)>.115f)
                    {
                        Require(false,$"{car.name} at {frame.position} panel {z} hit {panelHit.collider} at {frame.InverseTransformPoint(panelHit.point)}");
                        yield break;
                    }
                    panels++;
                }
                foreach(float z in van?new[]{-.36f,.68f,1.8f}:new[]{-.08f,.36f,.78f})
                foreach(float x in new[]{-.36f,0,.36f})
                {
                    var target=new Vector3(x,van?1.95f:1.4f,z);
                    player.Warp(frame.TransformPoint(target+Vector3.up*1.1f),0);
                    for(int tick=0;tick<52;tick++)player.Step(.02f,default);
                    var foot=frame.InverseTransformPoint(player.transform.position);
                    if(!controller.isGrounded || Mathf.Abs(foot.y-target.y)>.13f || Vector3.Distance(foot,target)>.32f)
                    {
                        Require(false,$"{car.name} at {frame.position} expected {target}, landed {foot}, grounded {controller.isGrounded}");
                        yield break;
                    }
                    landings++;
                }
            }
            if(!Require(landings==171&&panels==30,"171 grounded roof landings and 30 hood/trunk contacts"))yield break;
            // Retire the roof drop setup before the interaction frames. The review
            // camera must see a full bystander rather than the first-person rig.
            var ground=default(RaycastHit);
            bool clear=false;
            foreach(var spot in new[]{new Vector3(-2.15f,1.7f,1.12f),new Vector3(-2.61f,1.7f,1.48f),
                new Vector3(2.3f,1.7f,1.16f),new Vector3(2.12f,1.7f,2.39f)}){
                if(!Physics.Raycast(grey.transform.TransformPoint(spot),Vector3.down,out ground,3,player.interactionMask,QueryTriggerInteraction.Ignore)||
                    Mathf.Abs(grey.transform.InverseTransformPoint(ground.point).y)>.62f||ground.normal.y<.91f)continue;
                var observerTop=ground.point+Vector3.up*(controller.height-controller.radius);
                var bottom=ground.point+Vector3.up*(controller.radius+.06f);
                if(Physics.CheckCapsule(bottom,observerTop,controller.radius,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                clear=true;break;
            }
            if(!Require(clear,"Exterior observer has ground clear of the van"))yield break;
            player.Warp(ground.point,Quaternion.LookRotation(grey.transform.position-ground.point).eulerAngles.y);
            yield return Frames(14);
            if(!Require(controller.isGrounded&&Mathf.Abs(player.transform.position.y-ground.point.y)<.14f,
                "Third-person operator grounded away from the roof"))yield break;
            Capture("grey-front.png",grey,new Vector3(5.9f,2.10f,-7.8f),new Vector3(0,.96f,0),41);
            Capture("white-front.png",white,new Vector3(5.7f,3.0f,-7.2f),new Vector3(0,.96f,0),41);
            Physics.SyncTransforms();
            var bumperStart=grey.transform.TransformPoint(new Vector3(0,.45f,-3));
            if(!Require(Physics.Raycast(bumperStart,grey.transform.forward,out var bumperHit,1.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                bumperHit.collider.GetComponentInParent<ValleyFixture>()==grey,"Charcoal front bumper has a real collision surface"))yield break;
            var tab=parts.First(p=>p.kind=="carLock"&&p.window&&p.window.name=="Starex glass front left"&&Vector3.Distance(p.transform.position,grey.transform.position)<2);
            var doors=tab.vehicleDoors;
            if(!Require(!tab.Use()&&doors.All(d=>d.locked),"Intact front glass prevents reaching the black sill lock"))yield break;
            tab.window.Break(tab.window.Contact,false,false);
            var before=tab.Contact;
            if(!Require(tab.Use()&&doors.All(d=>!d.locked&&!d.opened),"Broken pane exposes one tab that unlocks this van without opening it"))yield break;
            yield return Frames(35);
            if(!Require(Mathf.Abs(tab.Contact.y-before.y-.027f)<.002f,"Black lock tabs lift 27 mm after unlocking"))yield break;
            if(!Require(parts.Where(p=>p.kind=="carDoor"&&!doors.Contains(p)).All(d=>d.locked),"Other vans remain locked"))yield break;
            var slide=doors.Single(d=>d.travel.sqrMagnitude>.5f);
            var pane=slide.GetComponentsInChildren<ValleyFixture>().First(f=>f.kind=="glass"&&f.window==null);
            var p0=pane.transform.position;var d0=slide.transform.position;var r0=slide.transform.rotation;
            if(!Require(slide.Use(),"Unlocked sliding door accepts the normal use action"))yield break;
            yield return Frames(38);
            if(!Require(Vector3.Distance(slide.transform.position,d0)>.94f&&Quaternion.Angle(r0,slide.transform.rotation)<.1f,
                "Right sliding door translates rearward without swinging"))yield break;
            if(!Require(Vector3.Distance(pane.transform.position-p0,slide.transform.position-d0)<.001f,
                "Sliding glass and interaction target follow the door"))yield break;
            slide.Use();yield return Frames(38);
            if(!Require(Vector3.Distance(d0,slide.transform.position)<.001f,"Sliding door closes to the exact original pose"))yield break;
            var front=doors.First(d=>d!=slide);
            Capture("bonnet-lip.png",grey,new Vector3(.54f,1.69f,-3.18f),new Vector3(.15f,1.10f,-1.92f),34);
            Capture("bumper-front.png",grey,new Vector3(.1f,.85f,-4.07f),new Vector3(0,.705f,-2.11f),34);
            Capture("cabin-closed.png",grey,new Vector3(-.09f,1.42f,-.313f),new Vector3(.05f,.98f,-1.21f),76);
            Capture("door-vinyl.png",grey,new Vector3(-2.34f,1.14f,-1.08f),new Vector3(-.91f,1.06f,-.86f),36);
            Capture("rear-wiper.png",grey,new Vector3(-1.22f,1.26f,4.28f),new Vector3(0,1.15f,2.21f),40);
            if(BattleRules.Has("--svx-lens-test")){
                // Back-projected from 13 shared landmarks per supplied photo.
                // These are comparison lenses, not in-game chase camera poses.
                Capture("svx-ref02.png",grey,new Vector3(8.6935f,1.6118f,6.0541f),new Vector3(.1858f,1.0961f,0),23.9667f);
                Capture("svx-ref04.png",grey,new Vector3(4.7623f,1.6083f,9.3655f),new Vector3(-.1031f,.8419f,0),19.4529f);
                Capture("svx-wing.png",grey,new Vector3(2.021f,1.205f,1.631f),new Vector3(.909f,.958f,1.181f),37);
                Capture("svx-return.png",grey,new Vector3(1.82f,1.299f,3.352f),new Vector3(.546f,1.02f,2.12f),39);
                Capture("rear-press.png",grey,new Vector3(.54f,.82f,3.073f),new Vector3(0,.737f,2.27f),41);
                Capture("rear-roof.png",grey,new Vector3(-2.02f,2.23f,3.425f),new Vector3(-.45f,1.675f,1.765f),32);
                Capture("wheel-rear.png",grey,new Vector3(-2.65f,.294f,1.74f),new Vector3(-.771f,.347f,1.315f),35);
                foreach(var lid in parts.Where(p=>p.name=="Starex tailgate")){
                    // Both donor colours must reuse the original atlas and sit
                    // below the handle. Test the pressed depth in the hinge frame.
                    var decal=lid.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f=>
                       f.sharedMesh&&f.sharedMesh.vertexCount==4&&f.sharedMesh.name.EndsWith("-23",StringComparison.Ordinal));
                    if(!Require(decal,"Retained registration on "+lid.name))yield break;
                    var center=lid.transform.InverseTransformPoint(decal.transform.TransformPoint(decal.sharedMesh.bounds.center));
                    float y=center.y+1.894077f,depth=center.z+2.142590f;
                    Debug.Log($"SVX PRESS x={center.x:F4} y={y:F4} z={depth:F4}");
                    if(!Require(Mathf.Abs(center.x)<.001f&&Mathf.Abs(y-.711f)<.001f&&Mathf.Abs(depth-2.293f)<.001f,
                       "Recessed plate clears the turn of the lower lip"))yield break;
                }
            }
            var q0=front.transform.rotation;front.Use();yield return Frames(38);
            if(!Require(Quaternion.Angle(q0,front.transform.rotation)>65,"Front door swings around its authored hinge"))yield break;
            var gate=parts.Single(p=>p.name=="Starex tailgate"&&Vector3.Distance(p.transform.position,grey.transform.position)<2.9f);
            var rear=gate.GetComponentsInChildren<ValleyFixture>().First(f=>f.name=="Starex glass tailgate");
            bool lensTest=Array.IndexOf(Environment.GetCommandLineArgs(),"--svx-lens-test")>=0;
            ValleyTailLens[] lamps=null,allLenses=null;
            if(lensTest){
                allLenses=FindObjectsByType<ValleyTailLens>();
                lamps=allLenses.Where(l=>l.mount==grey||l.mount==gate).ToArray();
                if(!Require(allLenses.Length==32&&lamps.Length==4&&ReviewTailLenses(grey,gate,lamps,false)&&
                    ReviewLampFleet(allLenses,false),
                           "Each rear lamp half owns matching optical and hit surfaces"))yield break;
                Capture("lenses-closed.png",grey,new Vector3(-1.45f,1.23f,3.39f),new Vector3(-.69f,1.04f,2.22f),24);
            }
            var rearMesh=rear.GetComponentInChildren<MeshFilter>();
            var rearCenter=rearMesh.sharedMesh.bounds.center;
            var rearAt=rearMesh.transform.TransformPoint(rearCenter);
            gate.ToyImpact(2,gate.Contact,Vector3.up);if(!Require(!gate.locked&&gate.Use(),"Impact releases the liftgate latch"))yield break;
            yield return Frames(38);
            if(!Require(rearMesh.transform.TransformPoint(rearCenter).y>rearAt.y+.20f&&gate.GetComponentsInChildren<ValleyFixture>().Length>=6,
                "Liftgate carries its rear window and inner tail lights upward"))yield break;
            Capture("open-tailgate.png",grey,new Vector3(-5.7f,2.9f,7.3f),new Vector3(0,1,0),43);
            Capture("tailgate-sill.png",grey,new Vector3(0,1.25f,4.06f),new Vector3(0,1,1.76f),58);
            if(lensTest){
                if(!Require(ReviewTailLenses(grey,gate,lamps,true)&&ReviewLampFleet(allLenses,true),
                    "Moving tail lights keep their glass collision with gate raised"))yield break;
                Capture("sill-detail.png",grey,new Vector3(-.18f,.92f,3.03f),new Vector3(.12f,.48f,1.69f),65);
            }
            var hood=parts.Single(p=>p.name=="Starex hood"&&Vector3.Distance(p.transform.position,grey.transform.position)<2);
            hood.ToyImpact(2,hood.Contact,Vector3.up);hood.Use();yield return Frames(38);
            if(!Require(hood.opened&&Mathf.Abs(hood.pitch)>55,"Bonnet opens separately above the diesel and intercooler"))yield break;
            Capture("open-clip.png",grey,new Vector3(.39f,1.63f,-3.95f),new Vector3(0,1.02f,-1.95f),36);
            Capture("open-doors.png",grey,new Vector3(5.8f,2.9f,-6.7f),new Vector3(0,1,0),43);
            var folding=parts.Where(p=>p.kind=="carStorage" && p.motionRange?.Length==2).ToArray();
            if(!Require(folding.Length==16 && parts.Count(p=>p.motionDriver)==32,"Two aisle chairs per van retain separate backrest and retracting support hinges"))yield break;
            var aisle=folding.OrderBy(p=>Vector3.Distance(p.transform.position,grey.transform.position)).First();
            var chairAt=aisle.transform.localPosition;var chairRotation=aisle.transform.localRotation;
            slide.Use();yield return Frames(38);
            Capture("aisle-deployed.png",grey,new Vector3(-.78f,1.62f,.04f),new Vector3(.10f,.80f,1.30f),65);
            if(!Require(aisle.Use(),"Aisle seat accepts the normal use action"))yield break;
            yield return Frames(40);
            float minX=float.PositiveInfinity,top=float.NegativeInfinity;
            foreach(var mesh in aisle.GetComponentsInChildren<MeshFilter>())
                foreach(var vertex in mesh.sharedMesh.vertices)
                {var p=grey.transform.InverseTransformPoint(mesh.transform.TransformPoint(vertex));minX=Mathf.Min(minX,p.x);top=Mathf.Max(top,p.y);}
            if(!Require(Quaternion.Angle(chairRotation,aisle.transform.localRotation)>89 && minX>-.42f && top<1.5f,
                "Folded backrest cushion and support clear the actual aisle below the windows"))yield break;
            Capture("aisle-folded.png",grey,new Vector3(-.78f,1.62f,.04f),new Vector3(.10f,.80f,1.30f),65);
            aisle.Use();yield return Frames(40);
            if(!Require(Vector3.Distance(chairAt,aisle.transform.localPosition)<.001f && Quaternion.Angle(chairRotation,aisle.transform.localRotation)<.1f,
                "Aisle chair unfolds to its original mounting without moving the van"))yield break;
            Capture("cabin-dashboard.png",grey,new Vector3(0,1.43f,-.35f),new Vector3(0,.99f,-1.18f),74);
            Capture("pedals.png",grey,new Vector3(.31f,.745f,-.89f),new Vector3(.47f,.488f,-1.26f),76);
            Capture("passenger-footwell.png",grey,new Vector3(-.31f,.745f,-.89f),new Vector3(-.47f,.488f,-1.26f),76);
            var tire=parts.First(p=>p.kind=="carTire"&&Vector3.Distance(p.transform.position,grey.transform.position)<2);
            tire.ToyImpact(2);yield return Frames(80);
            if(!Require(tire.durability<=0&&parts.Where(p=>p.kind=="carTire"&&p!=tire).All(p=>p.durability>0),
                "A punctured tire deflates without damaging the other thirty-one tires"))yield break;
            var hit=front.GetComponentsInChildren<MeshFilter>().First(m=>m.name is "Left_Paint" or "Right_Paint");
            var skin=hit.sharedMesh;
            var twin=parts.Where(p=>p.name==front.name&&p!=front)
                .OrderBy(p=>(p.transform.position-white.transform.position).sqrMagnitude)
                .SelectMany(p=>p.GetComponentsInChildren<MeshFilter>()).First(m=>m.name==hit.name);
            if(!Require(twin.sharedMesh==skin,"Paired door shares the same unmodified Blender source before impact"))yield break;
            var vertices=skin.vertices;
            int index=Enumerable.Range(0,skin.vertexCount).OrderBy(i=>(vertices[i]-skin.bounds.center).sqrMagnitude).First();
            var rest=vertices[index];
            var contact=hit.transform.TransformPoint(rest);
            var incoming=front.transform.right*(hit.name=="Left_Paint"?-1:1);
            var eye=contact-incoming*1.53f+Vector3.up*.21f;
            var localEye=grey.transform.InverseTransformPoint(eye);
            var localTarget=grey.transform.InverseTransformPoint(contact);
            Capture("door-before-impact.png",grey,localEye,localTarget,46);
            for(int i=0;i<8;i++){
                front.ToyImpact(1.2f,contact,incoming);
                if(i==1)Capture("door-mid-impact.png",grey,localEye,localTarget,46);
            }
            Capture("door-after-impact.png",grey,localEye,localTarget,46);
            float visibleDent=Vector3.Dot(hit.transform.TransformVector(hit.sharedMesh.vertices[index]-rest),incoming);
            if(!Require(visibleDent>.02f&&skin!=hit.sharedMesh,"Visible Blender door skin indents independently of the shared rest mesh"))yield break;
            var impacted=hit.sharedMesh;
            var moved=impacted.vertices;
            var authored=skin.normals;
            var normals=impacted.normals;
            int untouched=0,changed=0,invalid=0;
            if(!Require(authored.Length==vertices.Length&&normals.Length==vertices.Length,
                "Door keeps the imported normal stream"))yield break;
            for(int i=0;i<vertices.Length;i++){
                float travel=(moved[i]-vertices[i]).sqrMagnitude;
                if(!(travel<=.2401f*.2401f&&impacted.bounds.Contains(moved[i])&&normals[i].sqrMagnitude>.95f&&normals[i].sqrMagnitude<1.05f))invalid++;
                if(travel==0){
                    untouched++;
                    if((authored[i]-normals[i]).sqrMagnitude>.00001f)invalid++;
                }else if((authored[i]-normals[i]).sqrMagnitude>.0001f)changed++;
            }
            Debug.Log($"DOOR DAMAGE stable={untouched} bent={changed} invalid={invalid} depth={visibleDent:F4}");
            Capture("door-side-impact.png",grey,grey.transform.InverseTransformPoint(contact-incoming*.52f+front.transform.forward*.77f+Vector3.up*.23f),localTarget,56);
            if(front.TryGetComponent<LODGroup>(out var impactedGroup)){
                var tiers=impactedGroup.GetLODs();
                if(!Require(tiers.Length==2&&tiers[1].renderers.Length>0&&
                    tiers[1].renderers.All(r=>r&&!r.gameObject.activeInHierarchy)&&
                    hit.gameObject.activeInHierarchy&&hit.GetComponent<Renderer>().enabled,
                    "Only the struck door permanently retires its intact distance surfaces"))yield break;
                var match=twin.GetComponentInParent<ValleyFixture>();
                if(!Require(match&&match.TryGetComponent<LODGroup>(out var otherGroup)&&
                    otherGroup.GetLODs()[1].renderers.All(r=>r&&r.gameObject.activeInHierarchy),
                    "An unstruck door still changes visible detail with distance"))yield break;
            }
            if(!Require(SheetClearance(front,hit,contact,incoming),"No interior liner breaks through the struck exterior"))yield break;
            if(!Require(untouched>0&&changed>0&&invalid==0,"Door normals follow the local bend and preserve distant highlights"))yield break;
            var damage=front.GetComponent<ValleyVehicleDamage>();
            if(!Require(damage&&damage.Stage>=3&&damage.MaximumDepth>.02f,"Repeated body impacts dent the struck Starex mesh"))yield break;
            if(!Require(twin.sharedMesh==skin&&twin.sharedMesh.vertices[index]==rest&&!white.GetComponent<ValleyVehicleDamage>(),"Shared paint meshes on another van remain undamaged"))yield break;
            if(lensTest){
                var hitLens=lamps.Single(l=>l.mount==grey&&l.red.name=="Body_Ruby_R");
                var hitPane=hitLens.GetComponent<ValleyFixture>();
                hitPane.ToyImpact(2, hitLens.red.bounds.center,-grey.transform.forward);
                yield return Frames(2);
                if(!Require(hitPane.Broken&&!hitLens.red.enabled&&!hitLens.clear.enabled&&
                    !hitLens.rubyHit.gameObject.activeInHierarchy&&!hitLens.clearHit.gameObject.activeInHierarchy&&
                    lamps.Count(l=>l.red.enabled&&l.clear.enabled)==3,
                    "Rear impact shatters only the struck half and leaves three lenses intact"))yield break;
                Capture("lenses-damage.png",grey,new Vector3(-1.45f,1.23f,3.39f),new Vector3(-.69f,1.04f,2.22f),24);
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--svx-tail-dent")>=0&&
               !Require(ReviewTailDent(white,parts),"Registration follows the bent liftgate without burying its fasteners"))yield break;
            if(bundle){
                var doorsEF=all.Where(f=>f.name.StartsWith("Sonata ")&&f.kind=="carDoor"&&f.distantShell!=null)
                    .GroupBy(f=>f.distantShell).Select(g=>g.First()).Where(f=>f.distantShell.Intact).ToArray();
                if(!Require(doorsEF.Length==11,"The eight vans cannot change the other eleven cars"))yield break;
                var touched=doorsEF[0];
                touched.locked=false;
                touched.opened=true;
                touched.AnimateFixture(.13f);
                var other=doorsEF[1];
                other.ToyImpact(1.5f,other.Contact,-other.transform.forward);
                yield return Frames(3);
                if(!Require(!touched.distantShell.Intact&&!other.distantShell.Intact&&
                    new[]{touched,other}.All(f=>f.distantShell.Controller.GetLODs()[1].renderers.All(r=>!r.enabled))&&
                    doorsEF.Skip(2).All(f=>f.distantShell.Intact),"First door motion and independent dents retire only affected coatings"))yield break;
            }
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS\n"+string.Join("\n",passed));Exit(0);
        }
        // A plate shared by all parked vans used to bridge a dent on its
        // four corners while the pressed pocket and tiny caps travelled on.
        // Compare the *visible triangles* in a common liftgate frame.
        bool ReviewTailDent(ValleyFixture body,ValleyFixture[] parts)
        {
            var lids=parts.Where(f=>f.name=="Starex tailgate").ToArray();
            var lid=lids.OrderBy(f=>(f.transform.position-body.transform.position).sqrMagnitude).First();
            MeshFilter Trim(ValleyFixture part,string suffix)=>part.GetComponentsInChildren<MeshFilter>()
                .FirstOrDefault(m=>m.name!=ValleyParkedDetail.Child&&m.sharedMesh&&m.sharedMesh.name.EndsWith(suffix,StringComparison.Ordinal));
            var plate=Trim(lid,"-23");
            var surround=Trim(lid,"-0 / sealed");
            var studs=Trim(lid,"-40");
            var paint=lid.transform.Find("Tail_Paint")?.GetComponent<MeshFilter>();
            var liner=lid.transform.Find("Tail_Liner")?.GetComponent<MeshFilter>();
            if(!plate||!surround||!studs||!paint||!liner||lid.GetComponent<ValleyVehicleDamage>()){
                Debug.LogError($"SVX TAIL bindings plate={plate} frame={surround} bolts={studs} paint={paint} liner={liner}");
                return false;
            }
            var source=plate.sharedMesh;
            var sibling=lids.Where(f=>f!=lid).Select(f=>Trim(f,"-23")).FirstOrDefault(m=>m&&m.sharedMesh==source);
            if(!sibling||source.vertexCount!=4||!source.isReadable)return false;
            var center=source.bounds.center;
            var cap0=source.vertices[0];
            var at=plate.transform.TransformPoint(center);
            Vector3[] Positions(MeshFilter part){
                var toLocal=plate.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;
                var p=part.sharedMesh.vertices;
                for(int i=0;i<p.Length;i++)p[i]=toLocal.MultiplyPoint3x4(p[i])-center;
                return p;
            }
            // The same stations are used on both frames, without consulting
            // the damage solver's pressure curve or the unchanged hit proxy.
            var sites=new List<Vector3>();
            for(int j=-3;j<=3;j++)for(int i=-6;i<=6;i++)sites.Add(new Vector3(i*.027f,j*.027f,0));
            int n=sites.Count;
            var originalCaps=Positions(studs);
            var bolts=Enumerable.Range(0,originalCaps.Length).Where(i=>{
                var p=originalCaps[i];return Mathf.Abs(p.x)<.17f&&Mathf.Abs(p.y)<.083f&&Mathf.Abs(p.z)<.005f;
            }).ToArray();
            foreach(int i in bolts)sites.Add(originalCaps[i]);
            float[] Sections(MeshFilter m){
                var p=Positions(m);var f=m.sharedMesh.triangles;
                var depth=Enumerable.Repeat(float.NegativeInfinity,sites.Count).ToArray();
                for(int k=0;k<f.Length;k+=3){
                    var a=p[f[k]];var b=p[f[k+1]]-a;var c=p[f[k+2]]-a;
                    float det=b.x*c.y-b.y*c.x;
                    if(Mathf.Abs(det)<1e-10f)continue;
                    for(int j=0;j<sites.Count;j++){
                        float x=sites[j].x-a.x,y=sites[j].y-a.y;
                        float u=(x*c.y-y*c.x)/det,v=(b.x*y-b.y*x)/det;
                        if(u>=-.0001f&&v>=-.0001f&&u+v<=1.0001f)
                            depth[j]=Mathf.Max(depth[j],a.z+b.z*u+c.z*v);
                    }
                }
                return depth;
            }
            var plain=Sections(plate);var before=Sections(paint);
            var localAt=body.transform.InverseTransformPoint(at);
            var eye=localAt+new Vector3(.28f,.105f,.81f);
            Capture("tail-plate-before.png",body,eye,localAt,38);
            for(int i=0;i<4;i++)lid.ToyImpact(1.2f,at,-lid.transform.forward);
            Capture("tail-plate-after.png",body,eye,localAt,38);
            Capture("tail-plate-profile.png",body,localAt+new Vector3(.54f,.065f,.38f),localAt,49);
            var face=Sections(plate);var after=Sections(paint);var inside=Sections(liner);
            float err=0,minLayer=1,minSeat=1,minStud=1,maxStud=0;
            var caps=Positions(studs);
            int coverage=0;
            for(int i=0;i<sites.Count;i++){
                if(!float.IsFinite(plain[i]+face[i]+before[i]+after[i]+inside[i]))continue;
                coverage++;
                err=Mathf.Max(err,Mathf.Abs((plain[i]-face[i])-(before[i]-after[i])));
                minSeat=Mathf.Min(minSeat,face[i]-after[i]);
                minLayer=Mathf.Min(minLayer,after[i]-inside[i]);
                if(i<n)continue;
                float gap=caps[bolts[i-n]].z-face[i];
                minStud=Mathf.Min(minStud,gap);
                maxStud=Mathf.Max(maxStud,Mathf.Abs(gap-(sites[i].z-plain[i])));
            }
            float travel=plain[n/2]-face[n/2];
            bool privateCopy=plate.sharedMesh!=source&&sibling.sharedMesh==source&&source.vertices[0]==cap0;
            bool surfaces=plate.sharedMesh.vertexCount>4&&surround.sharedMesh.vertexCount>918&&
                plate.sharedMesh.normals.All(v=>v.sqrMagnitude>.95f&&v.sqrMagnitude<1.05f);
            var lamps=FindObjectsByType<ValleyTailLens>().Where(l=>l.mount==lid||l.mount==body).ToArray();
            bool aligned=ReviewTailLenses(body,lid,lamps,false);
            Debug.Log($"SVX TAIL samples={coverage}/{sites.Count} bolts={bolts.Length} plate={plate.sharedMesh.vertexCount} frame={surround.sharedMesh.vertexCount} depthMm={travel*1000:F2} motionErrMm={err*1000:F2} seatMm={minSeat*1000:F2} linerMm={minLayer*1000:F2} capMm={minStud*1000:F3} capErrMm={maxStud*1000:F3} private={privateCopy} normals={surfaces} lenses={aligned}");
            return privateCopy&&surfaces&&aligned&&coverage==sites.Count&&bolts.Length==48&&
                travel>.02f&&err<.003f&&minSeat>.002f&&minLayer>.002f&&minStud>0&&maxStud<.001f;
        }

        // A centre sample alone cannot detect a rotated glass proxy. Both
        // transforms act on the same mesh, so checking its bounds corners
        // also bounds the error everywhere inside it, including every vertex.
        static bool ReviewLampFleet(ValleyTailLens[] fleet,bool raised)
        {
            float worst=0;
            int faces=0;
            foreach(var lamp in fleet){
                if(!lamp||!lamp.mount||!lamp.mount.TryGetComponent<ValleyLampMount>(out var housing))return false;
                var owner=lamp.GetComponent<ValleyFixture>();
                for(int i=0;i<2;i++){
                    var face=i==0?lamp.red:lamp.clear;
                    var col=i==0?lamp.rubyHit:lamp.clearHit;
                    if(!face||!face.enabled||face.forceRenderingOff||!face.gameObject.activeInHierarchy||
                       !col||!col.enabled||!col.gameObject.activeInHierarchy||!owner||
                       col.GetComponentInParent<ValleyFixture>()!=owner||
                       !face.TryGetComponent<MeshFilter>(out var view)||!view.sharedMesh||
                       !housing.optics.Contains(view)||col.sharedMesh!=view.sharedMesh){
                        Debug.LogError($"SVX LENS binding raised={raised} pane={lamp.name} mask={i}");
                        return false;
                    }
                    var box=view.sharedMesh.bounds;
                    for(int corner=0;corner<8;corner++){
                        var p=new Vector3((corner&1)==0?box.min.x:box.max.x,
                            (corner&2)==0?box.min.y:box.max.y,(corner&4)==0?box.min.z:box.max.z);
                        var delta=face.transform.TransformPoint(p)-col.transform.TransformPoint(p);
                        worst=Mathf.Max(worst,delta.magnitude);
                        if(!(delta.sqrMagnitude<=.0005f*.0005f)){
                            Debug.LogError($"SVX LENS corner raised={raised} face={face.name} car={lamp.mount.transform.position:F2} deltaMm={delta*1000:F3}");
                            return false;
                        }
                    }
                    ++faces;
                }
            }
            Debug.Log($"SVX LENS-FLEET raised={raised} faces={faces} maxCornerMm={1000*worst:F3}");
            return faces==64;
        }
        bool ReviewTailLenses(ValleyFixture grey,ValleyFixture gate,ValleyTailLens[] lamps,bool open)
        {
            Physics.SyncTransforms();
            int hits=0;
            foreach(var lens in lamps)
            {
                if(!lens||!lens.mount||!lens.red||!lens.clear||!lens.red.enabled||!lens.clear.enabled)
                    return false;
                for(int i=0;i<2;i++)
                {
                    var face=i==0?lens.red:lens.clear;
                    var col=i==0?lens.rubyHit:lens.clearHit;
                    var shape=face.GetComponent<MeshFilter>().sharedMesh;
                    var centre=shape.bounds.center;
                    var surface=face.transform.TransformPoint(centre);
                    float drift=Vector3.Distance(surface,col.transform.TransformPoint(centre));
                    var forward=lens.mount.transform.forward;
                    var ray=new Ray(surface+.095f*forward,-forward);
                    bool direct=col.Raycast(ray,out var hit,.195f);
                    bool closest=Physics.Raycast(ray,out var first,.195f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                        first.collider.GetComponentInParent<ValleyFixture>()==lens.GetComponent<ValleyFixture>();
                    Debug.Log($"SVX LENS {face.name} raised={open} offsetMm={drift*1000:F3} hit={direct} nearest={closest} owner={first.collider?.name}");
                    if(!direct||!closest||drift>.0005f||col.sharedMesh!=shape||hit.collider!=col)return false;
                    hits++;
                }
            }
            return hits==8&&lamps.Count(l=>l.mount==grey)==2&&lamps.Count(l=>l.mount==gate)==2;
        }
        // Read the triangles seen by the camera, not the unchanged collision
        // hull. Check both the original inner card and the fitted inner skin.
        static bool SheetClearance(ValleyFixture door,MeshFilter paint,Vector3 at,Vector3 inward)
        {
            const int row=11;
            float[,] depth=new float[3,row*row];
            for(int q=0;q<3;q++)for(int i=0;i<row*row;i++)depth[q,i]=float.PositiveInfinity;
            var tangent=Vector3.Cross(inward,Vector3.up).normalized;
            var vertical=Vector3.Cross(tangent,inward).normalized;
            int meshes=0;
            foreach(var filter in door.GetComponentsInChildren<MeshFilter>()){
                var render=filter.GetComponent<MeshRenderer>();
                var mesh=filter.sharedMesh;
                if(!mesh||!mesh.isReadable||!render||render.forceRenderingOff||!render.enabled)continue;
                int type=filter==paint?0:filter.name.EndsWith("_Liner",StringComparison.Ordinal)?1:
                    mesh.name.Contains("-43")?2:-1;
                if(type<0)continue;
                var p=mesh.vertices;
                var f=mesh.triangles;
                for(int k=0;k<p.Length;k++){
                    var delta=filter.transform.TransformPoint(p[k])-at;
                    p[k]=new Vector3(Vector3.Dot(delta,tangent),Vector3.Dot(delta,vertical),Vector3.Dot(delta,inward));
                }
                meshes++;
                for(int t=0;t<f.Length;t+=3){
                    var a=p[f[t]];var b=p[f[t+1]]-a;var c=p[f[t+2]]-a;
                    float det=b.x*c.y-c.x*b.y;
                    if(Mathf.Abs(det)<1e-9f)continue;
                    for(int i=0;i<row*row;i++){
                        float x=(i%row-row/2)*.025f-a.x,y=(i/row-row/2)*.025f-a.y;
                        float u=(x*c.y-y*c.x)/det,v=(b.x*y-b.y*x)/det;
                        if(u>=-.0001f&&v>=-.0001f&&u+v<=1.0001f)
                            depth[type,i]=Mathf.Min(depth[type,i],a.z+u*b.z+v*c.z);
                    }
                }
            }
            int count=0,exposed=0,inner=0;
            float gap=1;
            for(int i=0;i<row*row;i++){
                if(!float.IsFinite(depth[0,i])||!float.IsFinite(depth[1,i]))continue;
                if(float.IsFinite(depth[2,i]))inner++;
                float clearance=Mathf.Min(depth[1,i],depth[2,i])-depth[0,i];
                gap=Mathf.Min(gap,clearance);
                count++;if(clearance<.002f)exposed++;
            }
            Debug.Log($"DOOR LAYERS skins={meshes} tested={count} original={inner} exposed={exposed} minMm={1000*gap:F1}");
            return count==row*row&&inner>0&&exposed==0;
        }

        void Capture(string name,ValleyFixture body,Vector3 eye,Vector3 target,float fieldOfView)
        {
            var node=new GameObject("Independent Starex review camera");var camera=node.AddComponent<Camera>();
            camera.CopyFrom(player.view);camera.enabled=false;camera.nearClipPlane=.012f;
            int width=name.StartsWith("svx-ref",StringComparison.Ordinal)?1200:1100;
            camera.fieldOfView=fieldOfView;camera.orthographic=false;camera.aspect=width/800f;
            var at=body.transform.TransformPoint(eye);var focus=body.transform.TransformPoint(target);
            camera.transform.SetPositionAndRotation(at,Quaternion.LookRotation(focus-at,Vector3.up));
            var previous=RenderTexture.active;
            var texture=RenderTexture.GetTemporary(width,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(width,800,TextureFormat.RGBA32,false);
            try
            {
                camera.rect=new Rect(0,0,1,1);
                if(name.Contains("-glass-")){
                    int visible=FindAnyObjectByType<ValleyGuestMirror>().RefreshVehicles(camera,true);
                    if(visible<1)throw new InvalidOperationException(name+" no reflection in view");
                    Debug.Log($"ROAD GLASS {name} projected={visible}");
                }
                RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=texture});
                RenderTexture.active=texture;pixels.ReadPixels(new Rect(0,0,width,800),0,0);pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());
            }
            finally {
                RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(texture);Destroy(node);}
        }
        static void Exit(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }
    }
}
