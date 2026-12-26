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
            Application.runInBackground=true;review.folder=args[i+1];review.StartCoroutine(review.GuardedCheck());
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
            player.Warp(grey.transform.position+Vector3.up*5,0,0);
            if(!Require(parts.Count(f=>f.name=="Starex tailgate" && f.transform.Find("Starex tailgate trim"))==8 &&
                !all.Any(f=>f.name=="Sonata trunk" && f.transform.Find("Sonata trunk trim")),
                "Eight liftgate visors and original EF trunk appearance"))yield break;
            var sedans=sonatas.GroupBy(f=>f.transform.position).Select(g=>g.First()).OrderBy(f=>f.transform.position.z).ToArray();
            var sedan=sedans.OrderBy(f=>Vector3.Distance(f.transform.position,ValleyManifest.Point(player.world.Map.landmarks.First(l=>l.id=="muljon").at))).First();
            foreach(var car in new[]{grey,sedan})
            {
                var tag=car==grey?"van":"ef";
                Capture(tag+"-face.png",car,new Vector3(1.83f,1.21f,-5.02f),new Vector3(0,.86f,-1.51f),43);
                Capture(tag+"-rear.png",car,new Vector3(-2.5f,1.53f,5.53f),new Vector3(0,.84f,1.15f),41);
                Capture(tag+"-side.png",car,new Vector3(5.7f,1.25f,0),new Vector3(0,.89f,0),39);
            }
            if(!Require(sedans.Length==11,"Eleven distinct EF locations"))yield break;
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
            player.Warp(grey.transform.position+Vector3.up*5,0,0);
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
            var q0=front.transform.rotation;front.Use();yield return Frames(38);
            if(!Require(Quaternion.Angle(q0,front.transform.rotation)>65,"Front door swings around its authored hinge"))yield break;
            var gate=parts.Single(p=>p.name=="Starex tailgate"&&Vector3.Distance(p.transform.position,grey.transform.position)<2.9f);
            var rear=gate.GetComponentsInChildren<ValleyFixture>().First(f=>f.name=="Starex glass tailgate");
            var rearMesh=rear.GetComponentInChildren<MeshFilter>();
            var rearCenter=rearMesh.sharedMesh.bounds.center;
            var rearAt=rearMesh.transform.TransformPoint(rearCenter);
            gate.ToyImpact(2,gate.Contact,Vector3.up);if(!Require(!gate.locked&&gate.Use(),"Impact releases the liftgate latch"))yield break;
            yield return Frames(38);
            if(!Require(rearMesh.transform.TransformPoint(rearCenter).y>rearAt.y+.20f&&gate.GetComponentsInChildren<ValleyFixture>().Length>=6,
                "Liftgate carries its rear window and inner tail lights upward"))yield break;
            Capture("open-tailgate.png",grey,new Vector3(-5.7f,2.9f,7.3f),new Vector3(0,1,0),43);
            var hood=parts.Single(p=>p.name=="Starex hood"&&Vector3.Distance(p.transform.position,grey.transform.position)<2);
            hood.ToyImpact(2,hood.Contact,Vector3.up);hood.Use();yield return Frames(38);
            if(!Require(hood.opened&&Mathf.Abs(hood.pitch)>55,"Bonnet opens separately above the diesel and intercooler"))yield break;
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
            var tire=parts.First(p=>p.kind=="carTire"&&Vector3.Distance(p.transform.position,grey.transform.position)<2);
            tire.ToyImpact(2);yield return Frames(80);
            if(!Require(tire.durability<=0&&parts.Where(p=>p.kind=="carTire"&&p!=tire).All(p=>p.durability>0),
                "A punctured tire deflates without damaging the other thirty-one tires"))yield break;
            var hit=front.GetComponentsInChildren<MeshFilter>().First(m=>m.GetComponent<MeshRenderer>().sharedMaterial.GetInt("_Kind") is 39 or 58 or 59);
            var max=hit.sharedMesh.vertices.OrderByDescending(v=>Mathf.Abs(v.x)).First();
            var contact=hit.transform.TransformPoint(max);var incoming=(front.transform.position-contact).normalized;
            for(int i=0;i<8;i++)front.ToyImpact(1.2f,contact,incoming);
            var damage=front.GetComponent<ValleyVehicleDamage>();
            if(!Require(damage&&damage.Stage>=3&&damage.MaximumDepth>.02f,"Repeated body impacts dent the struck Starex mesh"))yield break;
            if(!Require(!white.GetComponent<ValleyVehicleDamage>(),"Shared paint meshes on another van remain undamaged"))yield break;
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS\n"+string.Join("\n",passed));Exit(0);
        }
        void Capture(string name,ValleyFixture body,Vector3 eye,Vector3 target,float fieldOfView)
        {
            var node=new GameObject("Independent Starex review camera");var camera=node.AddComponent<Camera>();
            camera.CopyFrom(player.view);camera.enabled=false;camera.nearClipPlane=.012f;
            camera.fieldOfView=fieldOfView;camera.orthographic=false;camera.aspect=1100f/800;
            var at=body.transform.TransformPoint(eye);var focus=body.transform.TransformPoint(target);
            camera.transform.SetPositionAndRotation(at,Quaternion.LookRotation(focus-at,Vector3.up));
            var operatorMeshes=player.GetComponentsInChildren<Renderer>(true);
            var visibility=operatorMeshes.Select(r=>r.enabled).ToArray();
            foreach(var renderer in operatorMeshes)renderer.enabled=false;
            var previous=RenderTexture.active;
            var texture=RenderTexture.GetTemporary(1100,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(1100,800,TextureFormat.RGBA32,false);
            try
            {
                camera.rect=new Rect(0,0,1,1);
                RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=texture});
                RenderTexture.active=texture;pixels.ReadPixels(new Rect(0,0,1100,800),0,0);pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());
            }
            finally {for(int i=0;i<operatorMeshes.Length;i++)operatorMeshes[i].enabled=visibility[i];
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
