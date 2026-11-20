using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace ValleyCamcorder
{
    // Opt-in check of the baked door meshes and their actual runtime hierarchy.
    public sealed class ValleyDoorLockReview : MonoBehaviour
    {
        string folder;
        ValleyPlayer player;
        readonly List<string> passed=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args=Environment.GetCommandLineArgs();var index=Array.IndexOf(args,"--valley-door-lock-review");
            if(index<0||index+1>=args.Length)return;
            var run=new GameObject("Sonata handle lock review").AddComponent<ValleyDoorLockReview>();
            run.folder=args[index+1];run.StartCoroutine(run.Check());
        }
        bool Require(bool ok,string message)
        {
            if(ok){passed.Add(message);Debug.Log("DOOR LOCK PASS "+message);return true;}
            File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));
            Debug.LogError("DOOR LOCK FAIL "+message);Exit(1);return false;
        }
        IEnumerator Frames(int count)
        {
            for(int i=0;i<count;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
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
            var tabs=all.Where(p=>p.kind=="carLock"&&p.name.StartsWith("Sonata ")).ToArray();
            if(!Require(tabs.Length==44,"All eleven cars have four handle-mounted tabs"))yield break;
            foreach(var tab in tabs)
            {
                var door=tab.transform.parent.GetComponent<ValleyFixture>();
                var release=door.GetComponentsInChildren<ValleyFixture>().Single(p=>p.kind=="carHandle");
                var delta=door.transform.InverseTransformPoint(tab.Contact)-release.grip;
                if(!Require(delta.y>.01f&&delta.y<.02f&&delta.z>.04f&&delta.z<.052f,
                    "Handle tab sits above and behind release "+tab.Recipe.id))yield break;
                if(!Require(Mathf.Abs(tab.swing)>14&&Mathf.Abs(tab.swing)<16&&tab.grip.x>.019f,
                    "Rounded tab retains local hand contact and mirrored swivel "+tab.Recipe.id))yield break;
                var local=tab.GetComponentsInChildren<MeshFilter>()
                    .SelectMany(m=>m.sharedMesh.vertices.Select(v=>tab.transform.InverseTransformPoint(m.transform.TransformPoint(v)))).ToArray();
                if(!Require(local.Max(v=>v.y)-local.Min(v=>v.y)<.036f&&local.Max(v=>v.z)-local.Min(v=>v.z)<.033f,
                    "Small tab mesh replaces tall sill pin "+tab.Recipe.id))yield break;
            }
            var first=tabs.First(p=>p.vehicleDoors?.Length==4&&p.window);
            var doors=first.vehicleDoors;
            var carTabs=tabs.Where(t=>t.vehicleDoors!=null&&t.vehicleDoors.SequenceEqual(doors)).ToArray();
            if(!Require(carTabs.Length==4&&!first.Use()&&doors.All(d=>d.locked),
                "Intact glass still prevents reaching the interior lock"))yield break;
            player.Warp(first.Contact+Vector3.up*2,0,0);
            Capture("01-locked.png",first,.22f);
            first.window.Break(first.window.transform.position,false,false);
            var rotations=carTabs.Select(t=>t.transform.localRotation).ToArray();
            if(!Require(first.Use()&&doors.All(d=>!d.locked&&!d.opened)&&carTabs.All(t=>t.opened),
                "One tab unlocks four doors without opening them"))yield break;
            yield return Frames(34);
            if(!Require(carTabs.Select((t,i)=>Quaternion.Angle(rotations[i],t.transform.localRotation)).All(a=>a>14&&a<16),
                "All four grey tabs animate after unlocking"))yield break;
            Capture("02-unlocked.png",first,.22f);
            var parent=first.transform.parent.GetComponent<ValleyFixture>();
            var handle=parent.GetComponentsInChildren<ValleyFixture>().Single(p=>p.kind=="carHandle");
            var start=first.Contact;var localAt=first.transform.localPosition;
            if(!Require(handle.Use(),"Interior release opens the unlocked door"))yield break;
            yield return Frames(36);
            if(!Require(Vector3.Distance(start,first.Contact)>.2f&&
                Vector3.Distance(localAt,first.transform.localPosition)<.00001f,
                "Lock mesh, hand contact and interaction move with the door"))yield break;
            Capture("03-open-door.png",first,.25f);
            var trigger=first.transform.Find("Handle interaction");
            if(!Require(trigger&&Vector3.Distance(trigger.position,first.Contact)<.001f,
                "Interaction trigger remains on the tab after swivelling and opening"))yield break;
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS\n"+string.Join("\n",passed));
            Exit(0);
        }
        void Capture(string name,ValleyFixture tab,float scale)
        {
            var node=new GameObject("Independent door lock camera");var camera=node.AddComponent<Camera>();
            camera.CopyFrom(player.view);camera.enabled=false;camera.nearClipPlane=.004f;
            camera.orthographic=true;camera.orthographicSize=scale*.5f;
            var inward=tab.transform.right;
            var at=tab.Contact+inward*.28f+tab.transform.up*.035f;
            var target=tab.Contact+tab.transform.forward*.025f;
            camera.transform.SetPositionAndRotation(at,Quaternion.LookRotation(target-at,tab.transform.up));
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
            finally{RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(texture);Destroy(node);}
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
