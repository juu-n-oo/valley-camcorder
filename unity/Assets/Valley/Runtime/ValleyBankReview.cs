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
            if(Environment.GetCommandLineArgs().Contains("--teams")){
                void Verify(bool test,string key){
                    Debug.Log($"TEAM {key} {test}");
                    if(!test)throw new Exception(key);
                }
                Verify(!view.Select("A")&&!view.Choose("E",true),"initial lock");
                Verify(view.Choose("SW HQ",false)&&view.Deploy(),"home");
                view.Advance(6);view.Advance(1);view.Advance(4);
                player.enabled=false;
                var own=view.MarkerFor("SW HQ");
                var foe=view.MarkerFor("NE HQ");
                Verify(view.Home=="SW HQ"&&!view.CanSpawn("NE HQ")&&view.CanSpawn("NE HQ",true),"sides");
                Verify(!player.IssueCycle("NE HQ",foe,Vector3.right,false)&&!player.IssueCycle("SW HQ",own,Vector3.right,true),"vehicle lock");
                for(int i=0;i<10;i++){
                    Verify(player.FindRival(i,out var at,out int origin)&&origin==player.bases.Count-1,"enemy HQ origin");
                }
                var enemy=player.Facilities.CreateAnimationDemo();
                enemy.BeginPatrol(own,false,player.transform,1);
                enemy.ArmForMatch();enemy.enabled=false;
                enemy.CheckHQ(view,9.6f);
                Verify(enemy.Health>0&&enemy.HQWarning.Seconds==1,"NPC countdown");
                enemy.CheckHQ(view,.41f);
                Verify(enemy.Health==0&&enemy.Fallen,"NPC timeout");
                Destroy(enemy.gameObject);
                player.Warp(view.MarkerFor("C"),0);view.Advance(16);
                Verify(view.CanSpawn("C")&&!view.CanSpawn("C",true),"player captures C");
                player.Warp(foe,0);player.TickCombatBoundary(.1f);
                Verify(player.CombatBoundary.Seconds==10,"boundary");
                player.Warp(own,0);player.TickCombatBoundary(.1f);
                Verify(!player.CombatBoundary.Active,"return");
                player.Warp(foe,0);player.TickCombatBoundary(9.9f);
                Verify(player.Health>0&&player.CombatBoundary.Seconds==1,"player countdown");
                player.TickCombatBoundary(.11f);
                Verify(player.Health==0,"player timeout");
                view.Score("D").Step(false,true,1);
                view.ReturnAfterDeath();view.Advance(5);
                Verify(!view.Select("D")&&!view.Select("NE HQ")&&!view.Choose("E",false)&&view.Choose("C",false),"respawn lock");
                Verify(view.Deploy(),"C deploy");
                view.Advance(6);view.Advance(1);view.Advance(4);
                Verify(player.Health>0&&!view.Active&&Vector3.Distance(player.transform.position,view.SelectedGround)<.12f,"C landing");
                if(!Environment.GetCommandLineArgs().Contains("--heritage"))yield break;
            }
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
            if(Environment.GetCommandLineArgs().Contains("--heritage")){
                var report=new System.Collections.Generic.List<string>();
                foreach(var f in buildings.GetComponentsInChildren<MeshFilter>()){
                    if(!f.sharedMesh||!f.sharedMesh.isReadable||!f.TryGetComponent<Renderer>(out var r0)||!r0.enabled||
                       !r0.bounds.Intersects(new Bounds(new Vector3(-73,4,-175),new Vector3(85,9,76))))continue;
                    int count=0;float peak=-100;Vector3 worst=default;
                    var verts=f.sharedMesh.vertices;
                    var tri=f.sharedMesh.triangles;
                    for(int j=0;j<tri.Length;j+=3){
                        var x=f.transform.TransformPoint(verts[tri[j]]);
                        var y=f.transform.TransformPoint(verts[tri[j+1]]);
                        var z=f.transform.TransformPoint(verts[tri[j+2]]);
                        var p=(x+y+z)/3;
                        if(p.x< -111||p.x> -39||p.z< -212||p.z> -141||Vector3.Cross(y-x,z-x).y<.06f||
                           !ground.Sample(p,out float floor)||p.y-floor>1.2f)continue;
                        count++;
                        if(p.y-floor>peak){peak=p.y-floor;worst=p;}
                    }
                    if(count>0)report.Add($"{f.name} {f.sharedMesh.name} {count} {peak:F3} {worst:F2}");
                }
                File.WriteAllLines(Path.Combine(folder,"support.txt"),report);
                int number=1;
                foreach(var site in m.landmarks.Where(x=>new[]{"gate","shrine","lecture","annex-west","annex-east","monument","amseojae"}.Contains(x.id))){
                    var pos=ValleyManifest.Point(site.at);
                    var rot=ValleyManifest.Turn(site.yaw);
                    Debug.Log($"HERITAGE {site.id} {pos} {rot.eulerAngles}");
                    var target=pos+Vector3.up*.65f;
                    if(site.id=="amseojae"){
                        var board=buildings.GetComponentsInChildren<MeshFilter>().First(f=>f.sharedMesh&&f.sharedMesh.name=="ValleyMesh-5196-23");
                        target=buildings.Find("Amseojae/Study tablet").position;
                        Debug.Log($"SIGN {study} {target} {rot*Vector3.back}");
                        Snap(number++,target,rot*new Vector3(0,-.55f,-4),44);
                        continue;
                    }
                    Snap(number++,target,rot*new Vector3(4,.55f,-13),66);
                    Snap(number++,target,rot*new Vector3(-12,3,-8),66);
                }
                yield break;
            }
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
