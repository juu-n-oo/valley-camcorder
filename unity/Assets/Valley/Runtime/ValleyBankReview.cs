#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
    public sealed class ValleyBankReview:MonoBehaviour
    {
        string folder;
        Camera cam;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"--bank-review");
            if(i<0)return;
            var run=new GameObject("River review").AddComponent<ValleyBankReview>();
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
            var buildings=player.world.transform.Find("Roads, buildings and structures");
            var ground=new ValleyGroundSurface();
            foreach(var tile in player.world.transform.Find("Terrain").GetComponentsInChildren<MeshFilter>())ground.Add(tile);
            var lines=new System.Collections.Generic.List<string>();
            foreach(var f in buildings.GetComponentsInChildren<MeshFilter>()){
                if(!f.sharedMesh||!f.TryGetComponent<MeshRenderer>(out var render)||!render.enabled)continue;
                var b=render.bounds;
                if(b.size.magnitude<1)continue;
                var p=b.center;
                if(ground.Sample(p,out var y))lines.Add($"{f.name} {f.sharedMesh.name} {p:F1} {b.size:F1} {b.min.y-y:F2}");
            }
            File.WriteAllLines(Path.Combine(folder,"sites.txt"),lines);
            var study=buildings.Find("Amseojae").position;
            var bluff=buildings.Find("Unyeongdam buttresses").GetComponent<MeshRenderer>().bounds;
            int id=1;
            foreach(var center in new[]{study,bluff.center}){
              foreach(var offset in new[]{new Vector3(16,2,12),new Vector3(-18,2,-12),new Vector3(0,12,42),new Vector3(0,9,-40),new Vector3(45,18,0),new Vector3(-45,18,0)})
                Snap(id++,center,offset,62);
            }
            yield return null;
        }
    }
}
#endif
