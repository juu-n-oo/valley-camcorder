#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed class ValleySchoolReview:MonoBehaviour
    {
        string folder;
        Camera cam;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"--valley-school-review");
            if(i<0)return;
            var run=new GameObject("School kit review").AddComponent<ValleySchoolReview>();
            run.folder=args[i+1];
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
        void Snap(int id,Vector3 center,Vector3 offset,float fov=39){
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
            if(id>=100)File.WriteAllBytes(Path.Combine(folder,"clip",$"{id:D3}.jpg"),tex.EncodeToJPG(92));
            else File.WriteAllBytes(Path.Combine(folder,$"{id:D2}.png"),tex.EncodeToPNG());
            Destroy(tex);RenderTexture.ReleaseTemporary(target);
        }
        static void Test(bool ok,string test){if(!ok)throw new Exception(test);}
        IEnumerator Review(){
            yield return null;yield return null;
            var rules=SchoolRules.Current;
            int[] hatsById=new int[8];int[] count=new int[16];int books=0,hood=0,hats=0;
            for(int i=0;i<10000;i++){
                var a=rules.Draw(unchecked(i*1664525+1013904223));
                Test(!a.hood||a.helmet==0,"hood");
                if(a.hood)hood++;
                if(a.helmet>0){hats++;hatsById[a.helmet-1]++;}
                if(a.torso==2){books++;count[a.front*4+a.back]++;}
                var b=rules.Draw(i,1998);
                Test(b.torso!=2||b.front==2&&b.back==2,"year");
            }
            Test(Array.TrueForAll(hatsById,x=>x>0),"helmets");
            Test(Array.TrueForAll(count,x=>x>0),"covers");
            File.WriteAllText(Path.Combine(folder,"stats.txt"),$"10000 hood {hood} hats {hats} books {books} pairs {string.Join(",",count)}\n");
            var player=FindAnyObjectByType<ValleyPlayer>();
            player.animationTest=true;player.PlayTape(false);player.enabled=false;
            player.Warp(ValleyManifest.Point(player.world.Map.spawn),180,0);
            for(int i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            cam=player.view;
            player.Equipment.PresentationRoot.gameObject.SetActive(false);
            GameObject.Find("Kang Najin - shared first and third person body")?.SetActive(false);
            foreach(var renderer in player.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
            var site=player.transform.position+Vector3.back*3;
            if(Physics.Raycast(site+Vector3.up,Vector3.down,out var floor,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))site=floor.point;
            ValleyCharacterDemo Make(SchoolLook a,Vector3 pos){
                if(Physics.Raycast(pos+Vector3.up*.48f,Vector3.down,out var land,1.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!land.collider.GetComponentInParent<ValleyCharacterDemo>())pos=land.point;
                var n=player.Facilities.CreateAnimationDemo();
                n.BeginPatrol(pos,false,player.transform,1,a);
                n.enabled=false;n.AdvancePatrol(.02f);
                n.Figure.SetPositionAndRotation(pos,Quaternion.identity);
                return n;
            }
            player.schoolRange=true;player.animationTest=false;
            for(int filter=1;filter<=9;filter++){
                player.schoolFilter=filter;
                var test=player.PracticeKit(0);
                Test(filter switch{
                    1=>test==null,2=>test!=null,3=>test==null&&player.PracticeKit(1)!=null,
                    4=>test.rabbit,5=>!test.rabbit,6=>!test.hood,7=>test.hood&&test.helmet==0,8=>test.torso==2,_=>test.pads==3
                },"filter "+filter);
            }
            player.schoolFilter=3;player.practicePopulation=2;
            player.SetAnimationDemo(true,true);
            for(int j=0;j<10;j++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            Test(player.attendants[0]&&player.attendants[0].look==null&&player.attendants[1]&&player.attendants[1].look!=null,$"mixed practice {player.attendants[0]} {player.attendants[1]} {player.practicePopulation} {player.attendants[0]?.look} {player.attendants[1]?.look}");
            player.SetAnimationDemo(false);player.schoolRange=false;player.animationTest=true;
            yield return null;
            var legacy=Make(null,site);
            var mid=site+Vector3.up*1.04f;
            var eye=new Vector3(.85f,.28f,3.22f);
            Snap(1,mid,eye);
            legacy.gameObject.SetActive(false);
            var kit=rules.Draw(127);
            kit.hood=false;kit.rabbit=false;kit.helmet=4;kit.top=2;kit.bottom=1;
            kit.pants=2;kit.pads=3;kit.torso=2;kit.front=0;kit.back=2;
            var npc=Make(kit,site);
            Snap(2,mid,eye);
            npc.gameObject.SetActive(false);
            var hoodie=rules.Draw(764);
            hoodie.rabbit=true;hoodie.hood=true;hoodie.top=6;hoodie.helmet=0;hoodie.torso=1;
            var other=Make(hoodie,site);
            Snap(3,mid,eye);
            other.gameObject.SetActive(false);npc.gameObject.SetActive(true);
            Physics.SyncTransforms();
            Test(npc.HitSlot(site+Vector3.up*.76f,Vector3.back,null)<0,"uncovered");
            Test(npc.plates[1].bounds.center.z>npc.plates[2].bounds.center.z,"front");
            npc.ToyContact(npc.plates[1].bounds.center,Vector3.back,8f/4.5f,npc.plates[1]);
            Test(npc.Health==96&&kit.hp[1]==96&&kit.hp[2]==100,"front only");
            Test(JsonUtility.FromJson<SchoolLook>(JsonUtility.ToJson(kit)).hp[1]==96,"snapshot");
            for(int i=0;i<7;i++){
                var c=npc.plates[i];var b=c.bounds;
                Test(c.Raycast(new Ray(b.center+Vector3.forward,Vector3.back),out var hit,2)&&npc.HitSlot(hit.point,Vector3.back,c)==i,"slot "+i);
                float old=kit.hp[i];
                Test(Mathf.Abs(npc.Protect(i,10,hit.point)-(10-10*rules.armor[i].rate))<.001f,"rate");
                Test(kit.hp[i]<old,"wear");
                kit.hp[i]=1;
                Test(npc.Protect(i,10,hit.point)==9&&npc.Protect(i,10,hit.point)==10&&npc.breaks==i+1,"break");
            }
            for(int j=0;j<=4;j++){
                for(int i=0;i<7;i++){kit.hp[i]=rules.armor[i].capacity*(4-j)/4;npc.Repaint(i);}
                Snap(4+j,mid+Vector3.up*.43f,new Vector3(.26f,.16f,1.89f));
            }
            kit.Reset();npc.Dress(kit);
            Snap(10,mid,new Vector3(-1,.24f,-3.2f));
            other.gameObject.SetActive(true);other.Figure.position=site+Vector3.left*.84f;
            if(Physics.Raycast(other.Position+Vector3.up*.55f,Vector3.down,out var deck,1.4f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))other.Figure.position=deck.point;
            legacy.gameObject.SetActive(true);legacy.Figure.position=site+Vector3.right;
            Snap(9,mid,new Vector3(.25f,.3f,2.88f),48);
            legacy.gameObject.SetActive(false);other.gameObject.SetActive(false);
            player.animationTest=false;
            npc.ArmForMatch();
            for(int i=0;i<24;i++)npc.AdvancePatrol(.02f);
            Snap(11,npc.Position+Vector3.up,new Vector3(2.5f,.22f,2.7f));
            player.animationTest=true;
            npc.gameObject.SetActive(false);
            for(int i=0;i<8;i++){
                var a=rules.Draw(i+1);
                a.hood=false;a.top=i;a.helmet=i+1;a.torso=2;a.pads=3;a.front=i%4;a.back=i/2;
                var n=Make(a,site+Vector3.right*((i%4-1.5f)*.86f));
                if(i%4==3){
                    Snap(13+i/4,mid,new Vector3(0,.08f,2.94f),54);
                    foreach(var obj in FindObjectsByType<ValleyCharacterDemo>())obj.gameObject.SetActive(false);
                }
            }
            var walker=Make(kit,site+Vector3.left*1.2f);
            Directory.CreateDirectory(Path.Combine(folder,"clip"));
            for(int f=0;f<84;f++){
                for(int k=0;k<3;k++)walker.AdvancePatrol(.02f);
                if(f==42){player.animationTest=false;walker.ArmForMatch();}
                var pivot=walker.Position+Vector3.up*1.06f;
                Snap(100+f,pivot,Quaternion.Euler(0,75-f*1.3f,0)*new Vector3(0,.28f,3.35f));
                if(f%6==0)yield return null;
            }
            player.animationTest=true;
            Destroy(walker.gameObject);
            var crowd=new ValleyCharacterDemo[50];
            int total=0;
            foreach(int size in new[]{1,10,30,50}){
                while(total<size){
                    var at=site+new Vector3(total%10-5,0,-2-total/10);
                    crowd[total]=Make(rules.Draw(1234+total),at);
                    total++;
                }
                yield return null;
                double start=Time.realtimeSinceStartupAsDouble;
                for(int f=0;f<12;f++)for(int i=0;i<size;i++)crowd[i].AdvancePatrol(.016f);
                double ms=(Time.realtimeSinceStartupAsDouble-start)*1000/12;
                File.AppendAllText(Path.Combine(folder,"stats.txt"),$"{size} patrol ms {ms:F3} allocated {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()}\n");
            }
            Snap(12,mid+Vector3.back*4,new Vector3(.5f,3,10),48);
        }
    }
}
#endif
