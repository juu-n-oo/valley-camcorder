#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
    public sealed class ValleyRiverReview:MonoBehaviour
    {
        string folder;
        Camera cam;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"--valley-river-review");
            if(i<0)return;
            var run=new GameObject("River review").AddComponent<ValleyRiverReview>();
            run.folder=args[i+1];Directory.CreateDirectory(Path.Combine(run.folder,"clip"));
            run.StartCoroutine(run.Check());
        }
        IEnumerator Check(){
            var run=Review();
            while(true){
                try{if(!run.MoveNext())break;}
                catch(Exception e){Debug.LogException(e);UnityEditor.EditorApplication.Exit(1);yield break;}
                yield return run.Current;
            }
            UnityEditor.EditorApplication.Exit(0);
        }
        Color32[] Snap(int id,Vector3 center,Vector3 offset,float fov=39){
            int w=id==0?1920:1280,h=id==0?1080:w*3/4;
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

        IEnumerator Review(){
            yield return null;yield return null;
            var player=FindAnyObjectByType<ValleyPlayer>();
            if(Application.productName!="ZULY 00")throw new Exception("Incorrect build title");
            player.StartValley(false);
            var view=player.StrategicView;
            view.ManualClock=true;
            yield return null;
            cam=view.OverviewCamera;
            Debug.Log("Available sites "+view.AvailableSites);
            if(view.AvailableSites!=7)throw new Exception("Missing spawn site");
            var north=cam.transform.up;
            Snap(0,cam.transform.position+cam.transform.forward*500,-cam.transform.forward*500-north*.02f,cam.fieldOfView);
            view.enabled=false;
            player.animationTest=true;player.PlayTape(false);player.enabled=false;
            player.Warp(ValleyManifest.Point(player.world.Map.spawn),180,0);
            for(int i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            player.Equipment.PresentationRoot.gameObject.SetActive(false);
            cam=player.view;cam.farClipPlane=2500;
            var r=player.world.Map.riffles;
            var m=player.world.Map;
            Physics.SyncTransforms();
            for(int i=0;i<2;i++){
                var text=Resources.Load<TextAsset>("ValleyMap/Reach"+i);
                var rows=JsonUtility.FromJson<Rows>(text.text).points;
                int hits=0,wet=0;
                for(int j=22;j<rows.Length-17;j+=3){
                    var p=new Vector3(rows[j].x,0,rows[j].y);
                    if(!r.Level(p,out var level))throw new Exception("Water break "+p);
                    if(Physics.Raycast(p+Vector3.up*35,Vector3.down,out var hit,60)&&hit.point.y>level+.75f)hits++;
                    var span=rows[j+1]-rows[j-1];
                    var across=new Vector3(-span.y,0,span.x).normalized;
                    for(int k=-12;k<=12;k++){
                        var v=p+Vector3.up*(level-.05f)+across*k;
                        if(m.RiverAbove(v)){wet++;break;}
                    }
                }
                if(wet<(rows.Length-39)*.30f)throw new Exception("Dry corridor "+wet);
                Debug.Log($"Reach {i} high={hits} wet={wet} rows={rows.Length}");
            }
            Snap(1,new Vector3(150,0,480),new Vector3(-1,520,0),63);
            Snap(2,new Vector3(-313,0,-421),new Vector3(1,540,0),63);
            Snap(3,new Vector3(-396,0,-473),new Vector3(19,9,27),62);
            Snap(4,r.PoolSample,new Vector3(.36f,.41f,.39f),52);
            Snap(5,r.RoadSample,new Vector3(.13f,.23f,.18f),53);
            Snap(6,new Vector3(-240,0,-380),new Vector3(13,2.1f,5),66);
            Snap(7,new Vector3(252,0,531),new Vector3(-40,37,8),64);
            Snap(8,r.GumSample,new Vector3(.07f,.23f,.08f),55);
            Snap(9,r.SpentSample,new Vector3(.081f,.12f,.06f),58);
            Snap(10,r.PetSample,new Vector3(.22f,.45f,.41f),56);
            Snap(11,new Vector3(-414,0,-554),new Vector3(6,13,35),59);
            Snap(12,new Vector3(332,0,550),new Vector3(-77,36,-8),54);
            Snap(13,new Vector3(-412,0,-616),new Vector3(-5,149,4),64);
            int trees=0;
            foreach(var t in m.forestTrees)if(r.Clear(new Vector3(t.x,0,-t.z)))trees++;
            foreach(var t in player.world.OuterTrees)if(r.Clear(new Vector3(t.x,0,-t.z)))trees++;
            int contacts=0;
            foreach(var collider in player.world.GetComponentsInChildren<MeshCollider>()){
                if(collider.name!="Granite cover")continue;
                var v=collider.sharedMesh.vertices;
                for(int j=0;j<v.Length;j+=120){
                    var ray=new Ray(v[j]+Vector3.up*5,Vector3.down);
                    if(collider.Raycast(ray,out var hit,10)&&hit.point.y>.8f){contacts++;break;}
                }
            }
            Debug.Log($"Intruding trees={trees} upper granite contacts={contacts}");
            if(trees!=0||contacts<5)throw new Exception("River obstruction or missing cover");
            var lodge=ValleyManifest.Point(m.landmarks.First(x=>x.id=="muljon").at);
            var tank=FindObjectsByType<ValleyFixture>().Where(x=>x.kind=="tank")
                .OrderBy(x=>(x.transform.position-lodge).sqrMagnitude).First();
            var origin=tank.transform.position;
            for(int j=0;j<3;j++)tank.ToyImpact(1.1f);
            tank.ToyImpact(4.5f);
            yield return new WaitForSeconds(2.2f);
            var breached=GameObject.Find("Breached wall");
            if(!tank.Broken||!breached||player.Facilities.ScorchCount==0)throw new Exception("No blast damage");
            var block=new MaterialPropertyBlock();
            int walls=0;
            foreach(var panel in breached.GetComponentsInChildren<MeshRenderer>()){
                panel.GetPropertyBlock(block);
                if(!panel.sharedMaterial.HasProperty("_SootOrigin")||block.GetVector("_SootOrigin").w<=0)continue;
                walls++;
                if(walls>2)continue;
                var box=panel.bounds;
                var normal=box.size.x<box.size.z?Vector3.right:Vector3.forward;
                var aim=box.ClosestPoint(origin+Vector3.up*.8f);
                Snap(12+2*walls,aim,normal*3.6f,64);
                Snap(13+2*walls,aim,-normal*3.6f,64);
            }
            if(walls==0)throw new Exception("Missing soot falloff material");
            Debug.Log("Localized blast panels "+walls);
            Debug.Log("RIVER REVIEW DONE");
        }
        [Serializable] class Rows {public Vector3[] points;}
    }
}
#endif
