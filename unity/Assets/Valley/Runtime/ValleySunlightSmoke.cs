using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed class ValleySunlightSmoke:MonoBehaviour
    {
        string folder;
        ValleyPlayer player;
        ValleyTape tape;
        Camera view;
        Vector2 hotSun;
        readonly List<string> passed=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args=Environment.GetCommandLineArgs();var i=Array.IndexOf(args,"--valley-sunlight-smoke");
            if(i<0||i+1>=args.Length)return;
            var run=new GameObject("Sunlight optical and depth verification").AddComponent<ValleySunlightSmoke>();
            run.folder=args[i+1];run.StartCoroutine(run.Check());
        }
        bool Assert(bool state,string message)
        {
            if(state){passed.Add(message);Debug.Log("SUNLIGHT PASS "+message);return true;}
            File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));Exit(1);return false;
        }
        IEnumerator Check()
        {
            Directory.CreateDirectory(folder);
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
            yield return null;yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();view=player.view;tape=view.GetComponent<ValleyTape>();
            player.PlayTape(false);player.enabled=false;
            if(!Assert(tape&&RenderSettings.sun,"Current camera and directional sunlight are present"))yield break;
            if(!Assert(RenderSettings.sun.intensity>1.5f&&RenderSettings.sun.shadowStrength>.85f,"Warm directional sunlight keeps leaf shadows"))yield break;
            var shader=Shader.Find("Valley/Weathered Surface");
            var roofMaterial=new Material(shader);roofMaterial.SetColor("_BaseColor",new Color(.24f,.27f,.23f));
            if(!Assert(roofMaterial.FindPass("DepthOnly")>=0,"Forest surfaces participate in the camera depth texture"))yield break;
            var eye=new Vector3(0,210,0);var sun=ValleySunlight.Direction;var right=Vector3.Cross(Vector3.up,sun).normalized;
            var look=Quaternion.AngleAxis(-8,right)*(Quaternion.AngleAxis(9,Vector3.up)*sun);
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));
            var projected=ValleySunlight.Project(view,sun);
            if(!Assert(projected.z>.9f&&projected.y<.47f,"Sun source projects from the actual camera orientation"))yield break;
            var open=Pair("01-open");
            if(!Assert(open>.12f,"Looking into open sunlight produces warm rays and lens ghosts"))yield break;
            if(!Assert(Vector2.Distance(hotSun,new Vector2(projected.x,projected.y))<.065f,"Optical glare stays aligned with the visible sky sun"))yield break;
            var roof=GameObject.CreatePrimitive(PrimitiveType.Cube);roof.name="Optical verification solid roof";
            roof.transform.SetPositionAndRotation(eye+sun*4,Quaternion.LookRotation(sun));
            roof.transform.localScale=new Vector3(14,14,.45f);roof.GetComponent<Renderer>().sharedMaterial=roofMaterial;
            roof.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
            Physics.SyncTransforms();
            var blocked=Pair("02-covered");
            if(!Assert(blocked<.035f,"An opaque surface completely occludes the optical sunlight"))yield break;
            roof.SetActive(false);
            Material leaves=null;
            foreach(var mesh in FindObjectsByType<MeshRenderer>())
                if(mesh.sharedMaterial&&mesh.sharedMaterial.HasProperty("_Kind")&&mesh.sharedMaterial.GetFloat("_Kind")==4){leaves=mesh.sharedMaterial;break;}
            if(!Assert(leaves,"The original photographed cutout canopy is present"))yield break;
            var canopy=GameObject.CreatePrimitive(PrimitiveType.Quad);canopy.name="Optical verification photographed canopy";
            canopy.transform.SetPositionAndRotation(eye+sun*4,Quaternion.LookRotation(-sun));
            canopy.transform.localScale=new Vector3(9,7,1);canopy.GetComponent<Renderer>().sharedMaterial=leaves;
            var filtered=Pair("03-leaf-gaps");
            if(!Assert(filtered>.025f,"Photographed leaf gaps admit shafts and optical sunlight"))yield break;
            var solidLeaves=new Material(leaves);solidLeaves.SetFloat("_Cutoff",0);canopy.GetComponent<Renderer>().sharedMaterial=solidLeaves;
            if(!Assert(Pair("04-opaque-leaves")<.035f,"Closing the same leaf gaps removes the optical sunlight"))yield break;
            canopy.SetActive(false);
            view.transform.rotation=Quaternion.LookRotation(-sun);
            if(!Assert(Pair("05-away")<.02f,"Turning the camera away removes lens flare and rays"))yield break;
            var forest = new List<Vector3>();
            foreach(var landmark in player.world.Map.landmarks)
                if(landmark.id=="chaeun-hall")
                {
                    var at=ValleyManifest.Point(landmark.at);
                    forest.Add(at+new Vector3(-24,0,23));
                    forest.Add(at+new Vector3(-42,0,36));
                }
            forest.Add(ValleyManifest.Point(player.world.Map.spawn)+new Vector3(4,0,8));
            for(var i=0;i<forest.Count;i++)
            {
                var at=forest[i];
                if(Physics.Raycast(new Vector3(at.x,300,at.z),Vector3.down,out var hit,600,
                    Physics.DefaultRaycastLayers&~(1<<27),QueryTriggerInteraction.Ignore))at=hit.point;
                view.transform.SetPositionAndRotation(at+Vector3.up*1.7f,Quaternion.LookRotation(look));
                Pair("06-forest-"+i);
            }
            File.WriteAllText(Path.Combine(folder,"measurements.txt"),$"open={open:F5}\ncovered={blocked:F5}\nleaves={filtered:F5}");
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+passed.Count+" sunlight assertions\n"+string.Join("\n",passed));
            Exit(0);
        }
        float Pair(string name)
        {
            tape.sunlightEnabled=false;var a=Capture(name+"-off.png");
            tape.sunlightEnabled=true;var b=Capture(name+"-on.png");
            double sum=0;float hx=0,hy=0,count=0;
            for(var i=0;i<a.Length;i++){sum+=Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b);
                if(b[i].r>245&&b[i].g>245&&b[i].b>220){hx+=i%800;hy+=i/800;count++;}}
            hotSun=count>0?new Vector2(hx/count/800,hy/count/600):new Vector2(-1,-1);
            var difference=(float)(sum/(a.Length*3));Debug.Log("SUNLIGHT DIFFERENCE "+name+" "+difference);return difference;
        }
        Color32[] Capture(string name)
        {
            var previous=RenderTexture.active;var rect=view.rect;
            var target=RenderTexture.GetTemporary(800,600,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(800,600,TextureFormat.RGBA32,false);
            try
            {
                view.rect=new Rect(0,0,1,1);
                RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest{destination=target});
                RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,800,600),0,0);pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());return pixels.GetPixels32();
            }
            finally{view.rect=rect;RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
        }
        static void Exit(int status)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(status);
#else
            Application.Quit(status);
#endif
        }
    }
}
