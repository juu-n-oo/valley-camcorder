using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed class ValleyLandscapeSmoke:MonoBehaviour
    {
        string folder;
        ValleyPlayer player;
        ValleyBicycle bike;
        readonly List<string> passed=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args=Environment.GetCommandLineArgs();var i=Array.IndexOf(args,"--valley-landscape-smoke");
            if(i<0||i+1>=args.Length)return;
            var run=new GameObject("Reference landscape and combat boundary verification").AddComponent<ValleyLandscapeSmoke>();
            run.folder=args[i+1];run.StartCoroutine(run.Check());
        }
        bool Assert(bool condition,string message)
        {
            if(condition){passed.Add(message);Debug.Log("LANDSCAPE PASS "+message);return true;}
            File.WriteAllText(Path.Combine(folder,"result.txt"),"FAIL "+message+"\n"+string.Join("\n",passed));
            Debug.LogError("LANDSCAPE FAIL "+message);Exit(1);return false;
        }
        bool Ground(Vector3 at,out RaycastHit hit)=>Physics.Raycast(new Vector3(at.x,300,at.z),Vector3.down,out hit,600,
            Physics.DefaultRaycastLayers&~(1<<27),QueryTriggerInteraction.Ignore);
        Vector3 GroundPoint(Vector3 at)
        {
            return Ground(at,out var hit)?hit.point:at;
        }
        bool BoundaryPair(out Vector3 inside,out Vector3 outside,out Vector3 direction)
        {
            var map=player.world.Map;var candidates=new List<(Vector3 at,Vector3 direction)>();
            foreach(var cut in map.limits)
            {
                var normal=new Vector3(-cut.side*cut.nz,0,-cut.side*cut.nx).normalized;
                var tangent=new Vector3(normal.z,0,-normal.x);
                foreach(var offset in new[]{12,-12,20,-20,32,-32,50,-50,75,-75})
                    candidates.Add((new Vector3(cut.x,0,-cut.z)+tangent*offset,normal));
            }
            foreach(var t in new[]{.2f,.35f,.5f,.65f,.8f})
            {
                var z=-Mathf.Lerp(map.fieldBounds[2],map.fieldBounds[3],t);
                candidates.Add((new Vector3(map.fieldBounds[1],0,z),Vector3.right));
                candidates.Add((new Vector3(map.fieldBounds[0],0,z),Vector3.left));
            }
            foreach(var pair in candidates)
            {
                var a=pair.at-pair.direction*.9f;var b=pair.at+pair.direction*.9f;
                if(!map.Walkable(a)||map.Walkable(b)||!map.Explorable(b))continue;
                if(!Ground(a,out var ga)||!Ground(b,out var gb)||ga.normal.y<.94f||gb.normal.y<.94f||Mathf.Abs(ga.point.y-gb.point.y)>.23f)continue;
                var mask=Physics.DefaultRaycastLayers&~(1<<27);
                if(Physics.CapsuleCast(ga.point+Vector3.up*.35f,ga.point+Vector3.up*1.5f,.245f,pair.direction,2.1f,mask,QueryTriggerInteraction.Ignore))continue;
                inside=ga.point+Vector3.up*.025f;outside=gb.point+Vector3.up*.025f;direction=pair.direction;return true;
            }
            inside=outside=direction=default;return false;
        }
        IEnumerator Check()
        {
            Directory.CreateDirectory(folder);
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation=false;
#endif
            yield return null;yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();bike=FindAnyObjectByType<ValleyBicycle>();
            if(!Assert(player&&bike,"Current scene contains player and articulated bicycle"))yield break;
            player.PlayTape(false);player.enabled=false;
            var paving=player.world.GetComponent<ValleyPavingEdges>();
            if(!Assert(paving&&paving.RebuiltTiles>0,$"Paving soil junctions rebuilt for {paving?.RebuiltTiles} real scene tiles"))yield break;
            if(!Assert(paving.RebuiltEntrances>0 && paving.SeatedBenches==7,
                $"Paved {paving.RebuiltEntrances} entry ramps and seated {paving.SeatedBenches} benches clear of the fence"))yield break;
            if(!Assert(RenderSettings.skybox && RenderSettings.skybox.shader.name=="Valley/Hwayang Summer Sky" &&
                RenderSettings.sun && Shader.GetGlobalVector("_ValleySunDirection").y>0,
                "Summer clouds use the scene sun direction"))yield break;
            var ambience=player.world.GetComponent<ValleySummerAmbience>();
            if(!Assert(ambience&&ambience.RecordedCicadaCount==3&&ambience.HasCall("HeronCicadasA")&&
                ambience.HasCall("HeronCicadasB")&&ambience.HasCall("JulyChorus"),
                "Both Heron recordings and the July chorus load as canopy ambience"))yield break;
            var map=player.world.Map;
            if(!Assert(map.landscape!=null&&map.landscape.trees>10000,"Continuous mountain forest is imported from the current source"))yield break;
            if(!Assert(map.landscape.verges>500&&map.landscape.brokenPavers>50,"Buried soil verges and discontinuous Blender pavers are present"))yield break;
            var renderers=FindObjectsByType<MeshRenderer>();
            var leaves=renderers.Where(r=>r.sharedMaterial&&r.sharedMaterial.HasProperty("_Kind")&&r.sharedMaterial.GetFloat("_Kind")==4).ToArray();
            var ground=renderers.FirstOrDefault(r=>r.sharedMaterial&&r.sharedMaterial.HasProperty("_Kind")&&r.sharedMaterial.GetFloat("_Kind")==1);
            if(!Assert(leaves.Length>100&&leaves[0].sharedMaterial.GetTexture("_BaseMap").width==1024,
                "Photographed cutout leaves are bound to the real forest materials"))yield break;
            if(!Assert(ground&&ground.sharedMaterial.GetTexture("_GroundCover").wrapMode==TextureWrapMode.Repeat&&ground.sharedMaterial.GetTexture("_BaseMap").wrapMode==TextureWrapMode.Repeat,"Terrain soils use seamless repeat without mirrored corners"))yield break;
            var temple=map.landmarks.First(l=>l.id=="chaeun-hall");var templeAt=ValleyManifest.Point(temple.at);
            var nearby=leaves.Count(r=>Vector3.Distance(r.bounds.ClosestPoint(templeAt),templeAt)<85);
            if(!Assert(nearby>8,"Temple slopes have overlapping forest cells instead of a bare mound"))yield break;
            var forestEye=GroundPoint(templeAt+new Vector3(-24,0,23))+Vector3.up*1.7f;
            Capture("01-temple-forest.png",forestEye,GroundPoint(templeAt+new Vector3(-65,0,52))+Vector3.up*8);
            var roadEye=GroundPoint(bike.transform.position+bike.Right*2.1f-bike.Forward*1.8f)+Vector3.up*1.6f;
            Capture("02-path-verge.png",roadEye,GroundPoint(bike.transform.position+bike.Forward*7)+Vector3.up*.1f);
            var track=map.landmarks.First(l=>l.id=="amseojae");var trackAt=ValleyManifest.Point(track.at);
            Capture("03-woodland-track.png",GroundPoint(trackAt+new Vector3(14,0,-15))+Vector3.up*1.65f,
                GroundPoint(trackAt+new Vector3(22,0,-33))+Vector3.up*2);
            Capture("01-temple-forest.png",forestEye,GroundPoint(templeAt+new Vector3(-65,0,52))+Vector3.up*8);
            if(!Assert(BoundaryPair(out var inside,out var outside,out var direction),"A walkable terrain crossing exists beyond the combat boundary"))yield break;
            File.WriteAllText(Path.Combine(folder,"boundary-points.txt"),"inside "+inside+" outside "+outside+" direction "+direction);
            player.Warp(inside,Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,0);
            for(var frame=0;frame<100&&map.Walkable(player.transform.position);frame++)
            {
                player.Step(.02f,new ValleyPlayer.Controls{move=Vector2.up});
                player.TickCombatBoundary(.02f);yield return new WaitForFixedUpdate();
            }
            if(!Assert(!map.Walkable(player.transform.position)&&map.Explorable(player.transform.position),
                "Real character movement crosses the old invisible map limit onto physical terrain"))yield break;
            outside=player.transform.position;
            player.CombatBoundary.Reset();player.TickCombatBoundary(0);
            if(!Assert(player.CombatBoundary.Active&&player.CombatBoundary.Seconds==10&&player.Health>0,
                "Leaving the combat area starts a ten-second warning without early damage"))yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"04-return-warning-10.png"));yield return null;yield return null;
            player.TickCombatBoundary(4.4f);player.Warp(inside,0,0);player.TickCombatBoundary(.01f);
            if(!Assert(!player.CombatBoundary.Active&&player.CombatBoundary.Remaining==10&&player.Health>0,
                "Returning to the combat area cancels and resets the warning"))yield break;
            player.Warp(outside,0,0);player.TickCombatBoundary(0);player.TickCombatBoundary(2);
            var remaining=player.CombatBoundary.Remaining;player.Pause(true);player.TickCombatBoundary(20);player.Pause(false);
            if(!Assert(Mathf.Abs(player.CombatBoundary.Remaining-remaining)<.0001f,"Pause does not consume countdown time"))yield break;
            player.CombatBoundary.Reset();player.TickCombatBoundary(9.99f);
            if(!Assert(player.Health>0&&player.CombatBoundary.Seconds==1,"Player remains alive immediately before the ten-second deadline"))yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"05-return-warning-01.png"));yield return null;yield return null;
            player.TickCombatBoundary(.01f);
            if(!Assert(player.Health==0&&player.CombatBoundary.Expired,"Ten seconds outside the combat area is fatal"))yield break;
            player.Step(.02f,default);yield return null;
            if(!Assert(player.Rewinding&&player.sound.RewindPlaying,"Boundary death uses the original camcorder rewind flow"))yield break;
            var end=Time.realtimeSinceStartup+player.sound.RewindDuration+1;
            while(player.Rewinding&&Time.realtimeSinceStartup<end){player.Step(Time.unscaledDeltaTime,default);yield return null;}
            player.TickCombatBoundary(.02f);
            if(!Assert(player.Health==100&&!player.Rewinding&&map.Walkable(player.transform.position)&&!player.CombatBoundary.Active,
                "Recorded rewind completes and respawns safely inside the combat area"))yield break;
            player.Warp(bike.transform.position+bike.Right*.78f,0,0);player.Step(.02f,new ValleyPlayer.Controls{range=true});
            // The rider is still blending from the mount origin until this duration expires.
            for(int i=0;i<Mathf.CeilToInt(ValleyCycleReference.MountDuration/.02f)+4;i++)
            {
                player.Step(.02f,new ValleyPlayer.Controls{jumpHeld=true});
                yield return new WaitForFixedUpdate();
            }
            if(!Assert(player.Bicycle==bike,"Bicycle remains usable after the landscape rebuild"))yield break;
            var bicycleOutside=GroundPoint(outside+direction*.8f)+Vector3.up*.04f;
            bike.transform.position=bicycleOutside;bike.Body.position=bicycleOutside;
            bike.Body.linearVelocity=Vector3.zero;bike.Body.angularVelocity=Vector3.zero;Physics.SyncTransforms();
            for(var i=0;i<3;i++){yield return new WaitForFixedUpdate();player.Step(.02f,new ValleyPlayer.Controls{jumpHeld=true});}
            Debug.Log($"LANDSCAPE mounted setup player={player.transform.position} body={bike.Body.position} bike={bike.transform.position} mounted={player.Bicycle==bike} fall={player.BicycleFall} age={bike.MountAge} inside={map.Walkable(player.transform.position)} health={player.Health}");
            if(!Assert(player.Bicycle==bike&&!map.Walkable(player.transform.position),"Mounted rider actually crosses the combat boundary after physics interpolation"))yield break;
            player.CombatBoundary.Reset();player.TickCombatBoundary(9.99f);
            if(!Assert(player.Health>0&&player.CombatBoundary.Seconds==1,"Mounted rider remains alive before the same ten-second deadline"))yield break;
            player.TickCombatBoundary(.01f);
            Debug.Log($"LANDSCAPE riding expiry health={player.Health} at={player.transform.position} remaining={player.CombatBoundary.Remaining} rider={bike.Rider}");
            if(!Assert(player.Health==0&&player.Bicycle==null&&bike.Rider==null,"The same boundary deadline applies while riding and ejects the dead rider"))yield break;
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+passed.Count+" live landscape and boundary assertions\n"+string.Join("\n",passed));Exit(0);
        }
        void Capture(string name,Vector3 eye,Vector3 look)
        {
            var camera=player.view;camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
            var previous=RenderTexture.active;var rect=camera.rect;
            var target=RenderTexture.GetTemporary(1200,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(1200,900,TextureFormat.RGBA32,false);
            try
            {
                camera.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});
                RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1200,900),0,0);pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());
            }
            finally{camera.rect=rect;RenderTexture.active=previous;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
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
