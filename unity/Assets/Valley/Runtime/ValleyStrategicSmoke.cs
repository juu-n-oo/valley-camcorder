using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed class ValleyStrategicSmoke : MonoBehaviour
    {
        string folder;
        readonly List<string> checks=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"--valley-strategic-smoke");
            if(i<0||i+1>=args.Length)return;
            var smoke=new GameObject("Strategic camera smoke").AddComponent<ValleyStrategicSmoke>();
            smoke.folder=args[i+1];smoke.StartCoroutine(smoke.Run());
        }

        bool Assert(bool pass,string message)
        {
            checks.Add((pass?"PASS ":"FAIL ")+message);
            File.WriteAllLines(Path.Combine(folder,"result.txt"),checks);
            if(!pass)Exit(1);
            return pass;
        }

        IEnumerator Run()
        {
            Directory.CreateDirectory(folder);
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
            yield return null;yield return null;
            var player=FindAnyObjectByType<ValleyPlayer>();
            var relief=player.world.transform.Find("Scenery beyond the walkable boundary/Interlocking ridges");
            if(!Assert(relief&&relief.GetComponent<MeshFilter>().sharedMesh.name=="Hwayang surrounding ridges from SRTM",
                "Measured regional relief replaces the distant ridge profile"))yield break;
            var tail=relief.parent.GetChild(2).GetComponent<MeshFilter>();
            if(!Assert(tail&&tail.sharedMesh.name=="Downstream channel traced from the extended reference"&&
                       tail.sharedMesh.bounds.size.magnitude>1500,"Traced downstream mesh extends into the regional terrain"))yield break;
            if(!Assert(player.world.OuterTrees.Length>1000,"External terrain has a populated canopy"))yield break;
            var forest=FindAnyObjectByType<ValleyForest>();
            if(!Assert(forest&&forest.NewCanopy,"Three Blender canopy variants load with near leaves, twigs and mid-distance leaves"))yield break;
            var stations=player.world.ExtendedChannel;
            if(!Assert(stations.Length>200&&Mathf.Abs(stations[0].w-stations[1].w)<.15f,
                "The join samples the original channel width before tapering downstream"))yield break;
            player.StartValley(false);
            var view=player.StrategicView;
            if(!Assert(view&&view.Active&&player.Paused&&view.Phase=="Selecting",
                "Normal start enters the real-world overhead view and locks controls"))yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"00-selection-ui.png"));
            yield return null;
            view.enabled=false;
            var map=player.world.Map;
            var bounds=map.StrategicBounds;
            var probe=bounds.World((bounds.northWest+bounds.southEast)*.5f);
            var outside=bounds.World(bounds.northWest-new Vector2(2,2));
            if(!Assert(map.Walkable(probe)&&!map.Walkable(outside),"Combat bounds use the registered reference rectangle"))yield break;
            if(!Assert(view.AvailableSites==7,"Seven points have dry, collision-checked spawn surfaces (found "+view.AvailableSites+")"))yield break;
            Capture(view.OverviewCamera,"01-overhead.png");
            if(!Assert(view.Select("C"),"Point C can be selected"))yield break;
            view.Advance(4.98f);
            if(!Assert(view.Phase=="Countdown"&&player.Paused,"Five-second deployment countdown holds gameplay"))yield break;
            view.Advance(.04f);
            view.Advance(.80f);
            var initial=view.OverviewCamera.transform.position;
            view.Advance(2.1f);
            if(!Assert(view.Phase=="Descending"&&view.OverviewCamera.transform.position.y<initial.y,
                "Camera descends through the real scene"))yield break;
            Capture(view.OverviewCamera,"02-descent.png");
            view.Advance(1.5f);
            if(!Assert(player.view.enabled&&player.PlaybackStarted&&!player.Paused&&
                Vector3.Distance(player.transform.position,view.SelectedGround)<.10f,
                "Descent ends at the chosen ground position and restores first-person controls"))yield break;
            Capture(player.view,"03-arrival.png");
            if(!Assert(CaptureEnvironment(player,forest),"The ground camera renders the replacement canopy LOD"))yield break;
            player.Warp(outside,0,0);
            player.TickCombatBoundary(0);
            if(!Assert(player.CombatBoundary.Active&&player.CombatBoundary.Seconds==10,"Leaving the new rectangle starts the ten-second warning"))yield break;
            player.Warp(view.SelectedGround,0,0);
            player.TickCombatBoundary(.01f);
            if(!Assert(!player.CombatBoundary.Active,"Re-entering cancels the warning"))yield break;
            player.Warp(outside,0,0);
            player.TickCombatBoundary(9.99f);
            if(!Assert(player.Health>0&&player.CombatBoundary.Seconds==1,"Player survives until the new rectangle's deadline"))yield break;
            player.TickCombatBoundary(.02f);
            if(!Assert(player.Health==0&&player.CombatBoundary.Expired,"New rectangle kills the player after ten seconds"))yield break;
            player.Step(.02f,default);
            var deadline=Time.realtimeSinceStartup+player.sound.RewindDuration+1;
            while(!view.Active&&Time.realtimeSinceStartup<deadline)
            {
                player.Step(.03f,default);
                yield return null;
            }
            if(!Assert(view.Phase=="Ascending"&&player.Paused,"Original death flow hands off to continuous ascent"))yield break;
            view.Advance(4);
            if(!Assert(view.Phase=="Selecting"&&view.Select("SW HQ"),"Ascent returns to a fresh HQ choice"))yield break;
            view.Advance(6);view.Advance(1);view.Advance(4);
            if(!Assert(player.Health==100&&!player.Rewinding&&!player.Paused&&map.Walkable(player.transform.position),
                "Second deployment restores the player at HQ"))yield break;
            Exit(0);
        }

        bool CaptureEnvironment(ValleyPlayer player,ValleyForest forest)
        {
            var camera=player.view;
            var eye=camera.transform.position;
            var facing=camera.transform.rotation;
            var fov=camera.fieldOfView;
            bool nearCanopy=false;
            try
            {
                var map=player.world.Map;
                var shrine=Array.Find(map.landmarks,landmark=>landmark.id=="shrine");
                var reference=ValleyManifest.Point(shrine.at);
                ValleyManifest.Tree subject=null;
                float closest=float.PositiveInfinity;
                foreach(var candidate in map.forestTrees)
                {
                    if(candidate.height<4||candidate.height>7)continue;
                    float distance=(new Vector2(candidate.x,-candidate.z)-new Vector2(reference.x-24,reference.z+23)).sqrMagnitude;
                    if(distance>=closest)continue;
                    closest=distance;
                    subject=candidate;
                }
                if(subject!=null)
                {
                    var trunk=new Vector3(subject.x,subject.y,-subject.z);
                    camera.fieldOfView=54;
                    var forestEye=trunk+new Vector3(1.8f,1.62f,-2.5f);
                    camera.transform.SetPositionAndRotation(forestEye,
                        Quaternion.LookRotation(trunk+Vector3.up*(subject.height*.62f)-forestEye));
                    Capture(camera,"04-ground-canopy.png");
                    nearCanopy=forest.VisibleNear>0;
                }
                camera.fieldOfView=62;
                var bank=Array.Find(map.river,row=>row.z>=485);
                var riverEye=new Vector3((bank.left+bank.right)*.5f+7,2.1f,-bank.z+14);
                camera.transform.SetPositionAndRotation(riverEye,
                    Quaternion.LookRotation(new Vector3(-11,-1.2f,-28)));
                Capture(camera,"05-ground-river.png");
                return nearCanopy;
            }
            finally
            {
                camera.transform.SetPositionAndRotation(eye,facing);
                camera.fieldOfView=fov;
            }
        }

        void Capture(Camera source,string file)
        {
            var target=RenderTexture.GetTemporary(1100,760,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(1100,760,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            var rect=source.rect;
            try
            {
                source.rect=new Rect(0,0,1,1);
                RenderPipeline.SubmitRenderRequest(source,new RenderPipeline.StandardRequest{destination=target});
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,1100,760),0,0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder,file),pixels.EncodeToPNG());
            }
            finally
            {
                source.rect=rect;RenderTexture.active=previous;
                Destroy(pixels);RenderTexture.ReleaseTemporary(target);
            }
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
