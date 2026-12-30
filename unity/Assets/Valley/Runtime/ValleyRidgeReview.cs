using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        bool ridgeImagesOK;
        IEnumerator ReviewRidges(string folder)
        {
            ridgeImagesOK=false;
            var mask=player.world.GetComponent<ValleyRidgePass>();
            if(!mask||mask.CellCount<8||ValleyBlock.Active){Debug.LogError("RIDGE missing terrain sections");yield break;}
            var eyes=new (string label,Vector3 at,Vector3 target,float fov)[]{
                ("PostD",new(-88.09f,7.73f,-466.67f),new(-88,8,-90),69),
                ("PostWest",new(-88.09f,7.73f,-466.67f),new(-356,8,-420),69),
                ("PostSight",new(-88.09f,7.73f,-466.67f),new(-96,6,-157),15),
                ("Bank",new(-141.5f,13.9f,-462.5f),new(-44,6,-45),60),
                ("High",new(-356.7f,17.4f,161.3f),new(-76,7,-58),60),
                ("West",new(-336.3f,16.5f,134.8f),new(-110,6,-185),68),
                ("Ridge",new(-320.3f,16.8f,115.7f),new(-61,7,-96),71),
                ("RidgeSight",new(-320.3f,16.8f,115.7f),new(-51,13,-112),12),
                ("Bridge",new(-232.1f,7.6f,-400),new(-108,6,-121),68),
                ("Crest",new(-220.7f,23.7f,49.4f),new(-97,5,-123),67),
                ("Shoulder",new(-115,9.9f,-456.4f),new(-57,4,-141),64),
                ("Upper",new(-154,9,-441.1f),new(-78,6,-98),69),
                ("Hilltop",new(-186,39,200),new(-76,7,-116),56),
                ("Town",new(-53,6,-118),new(-123,7,-240),65),
                ("Air",new(-148,362,-99),new(-113,0,-117),63)
            };
            var node=new GameObject("Terrain visibility validation");
            var cam=node.AddComponent<Camera>();
            cam.CopyFrom(player.view);
            cam.enabled=false;
            cam.rect=new Rect(0,0,1,1);
            cam.cullingMask=player.view.cullingMask;
            cam.nearClipPlane=.16f;
            cam.allowDynamicResolution=false;
            var settings=cam.GetUniversalAdditionalCameraData();
            settings.antialiasing=AntialiasingMode.None;
            settings.renderPostProcessing=false;
            var original=RenderTexture.active;
            var target=RenderTexture.GetTemporary(1120,840,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            cam.aspect=4f/3;
            var request=new RenderPipeline.StandardRequest{destination=target};
            var frame=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            Color32[] Snap(string label,bool raw,bool save){
                ValleyRidgePass.Reference=raw;
                RenderPipeline.SubmitRenderRequest(cam,request);
                RenderTexture.active=target;
                frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                RenderTexture.active=original;
                if(save)File.WriteAllBytes(Path.Combine(folder,"Hill-"+label+".png"),frame.EncodeToPNG());
                return frame.GetPixels32();
            }
            static int ColourGap(Color32 x,Color32 y)
                =>Math.Max(Math.Abs(x.r-y.r),Math.Max(Math.Abs(x.g-y.g),Math.Abs(x.b-y.b)));
            bool witness=BattleRules.Has("--terrain-witness");
            string focus=witness?BattleRules.Param("--terrain-focus"):null;
            int visible=0,rejected=0,total=0,compared=0,empty=0;
            try{
                foreach(var point in eyes){
                    yield return null;
                    cam.transform.SetPositionAndRotation(point.at,Quaternion.LookRotation(point.target-point.at));
                    cam.fieldOfView=point.fov;
                    cam.ResetProjectionMatrix();
                    var settle=Snap(point.label,true,false);
                    var before=Snap(point.label+"-Full",true,true);
                    var after=Snap(point.label+"-Test",false,true);
                    int ahead=mask.HiddenCount;
                    var control=Snap(point.label,true,false);
                    ValleyRidgePass.Reference=false;
                    int changed=0,different=0,lit=0,peak=0;
                    for(int i=0;i<before.Length;i++){
                        if(before[i].r>12||before[i].g>12||before[i].b>12)lit++;
                        int delta=ColourGap(before[i],after[i]);
                        peak=Math.Max(peak,delta);
                        if(delta>2){
                            different++;
                            if(ColourGap(after[i],control[i])>2&&ColourGap(before[i],control[i])<=2&&
                               ColourGap(settle[i],before[i])<=2)changed++;
                        }
                    }
                    if(lit<before.Length/15)empty++;
                    if(ahead>0)visible++;
                    rejected+=ahead;
                    total+=changed;
                    compared+=before.Length;
                    Debug.Log($"RIDGE CAMERA {point.label} hidden={ahead} delta={different} disputed={changed} peak={peak} lit={lit}");
                    // Keep all four scored exposures and the decision above intact.
                    if(witness&&(peak>0||string.Equals(focus,point.label,StringComparison.OrdinalIgnoreCase))){
                        try{
                            var full=before;var test=after;
                            if(peak==0){
                                mask.WitnessSelection=part=>true;
                                full=Snap(point.label,true,false);
                                test=Snap(point.label,false,false);
                            }
                            int pick=-1,worst=0,raw=0;
                            for(int i=0;i<full.Length;i++){
                                int gap=ColourGap(full[i],test[i]);
                                if(gap==0)continue;
                                raw++;
                                // Prefer the disputed set if an unrelated unstable
                                // pixel has a larger raw swing. Scores are final.
                                if(changed>0&&(gap<=2||ColourGap(test[i],control[i])<=2||
                                    ColourGap(full[i],control[i])>2||ColourGap(settle[i],full[i])>2))continue;
                                if(gap>worst){worst=gap;pick=i;}
                            }
                            // Optional location from an earlier capture, used only if identical.
                            bool watched=false;
                            if(pick<0){
                                var coords=BattleRules.Param("--terrain-watch")?.Split(',');
                                if(coords!=null&&coords.Length==2&&int.TryParse(coords[0],out int x)&&int.TryParse(coords[1],out int y)&&
                                    (uint)x<(uint)target.width&&(uint)y<(uint)target.height){
                                    pick=(target.height-1-y)*target.width+x;
                                    watched=true;
                                }
                            }
                            Debug.Log($"RIDGE WITNESS {point.label} source={(peak==0?"repeat":"scored")} raw={raw} peak={worst} watched={watched}");
                            if(pick>=0)WitnessRidge(point.label,mask,cam,target,request,pick,
                                settle[pick],before[pick],after[pick],control[pick]);
                        }finally{
                            mask.EndWitness();
                            ValleyRidgePass.Reference=false;
                        }
                    }
                }
                ridgeImagesOK=visible>=3&&rejected>=1000&&total==0&&empty==0;
                Debug.Log($"RIDGE COMPARE views={eyes.Length} affected={visible} tested={compared} rejected={rejected} changed={total} empty={empty} pass={ridgeImagesOK}");
            }finally{
                ValleyRidgePass.Reference=false;
                RenderTexture.active=original;
                RenderTexture.ReleaseTemporary(target);
                Destroy(frame);Destroy(node);
            }
        }

        // No yields, camera motion, clock updates or material overrides between
        // variants. Read only the selected pixel in the full-size RT so texture
        // derivatives, foliage edges and level of detail keep the same footprint.
        static void WitnessRidge(string label,ValleyRidgePass mask,Camera cam,RenderTexture target,
            RenderPipeline.StandardRequest request,int index,Color32 settle,Color32 full,Color32 test,Color32 control)
        {
            int x=index%target.width,y=index/target.width;
            var settings=cam.GetUniversalAdditionalCameraData();
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float scale=pipeline?pipeline.renderScale:1;
            float pitch=2*Mathf.Tan(.5f*cam.fieldOfView*Mathf.Deg2Rad)/(target.height*Mathf.Clamp(scale,.1f,1));
            var direction=cam.ViewportPointToRay(new Vector3((x+.5f)/target.width,(y+.5f)/target.height,0)).direction;
            var ray=new Ray(cam.transform.position,direction);
            var beam=new System.Collections.Generic.HashSet<MeshRenderer>();
            int eligible=0,active=0,cast=0;
            float nearest=float.PositiveInfinity;
            MeshRenderer nearestPart=null;
            bool Classify(MeshRenderer view)
            {
                eligible++;
                if(!view.gameObject.activeInHierarchy||(cam.cullingMask&(1<<view.gameObject.layer))==0)return true;
                active++;
                if(view.shadowCastingMode!=ShadowCastingMode.Off)cast++;
                // Work in world units. Include a neighbouring derivative quad,
                // the render-scale footprint and the existing half-padding for wind.
                var b=view.bounds;
                float far=Vector3.Distance(b.center,ray.origin)+b.extents.magnitude;
                b.Expand(2*(.25f+3*pitch*far));
                if(b.IntersectRay(ray,out float depth)){
                    beam.Add(view);
                    if(depth<nearest){nearest=depth;nearestPart=view;}
                }
                return true;
            }
            static string RGB(Color32 c)=>$"{c.r}/{c.g}/{c.b}";
            static bool All(MeshRenderer view)=>true;
            var previous=RenderTexture.active;
            bool shadows=settings.renderShadows;
            var sort=cam.opaqueSortMode;
            int frame=Time.frameCount;
            float time=Time.time,sky=Shader.GetGlobalFloat("_SkyClock");
            var wind=Shader.GetGlobalVector("_HwayangWeather");
            var sun=Shader.GetGlobalVector("_ValleySunDirection");
            var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
            Color32 Sample(bool reference,Predicate<MeshRenderer> include)
            {
                ValleyRidgePass.Reference=reference;
                mask.WitnessSelection=include;
                RenderPipeline.SubmitRenderRequest(cam,request);
                RenderTexture.active=target;
                pixel.ReadPixels(new Rect(x,y,1,1),0,0,false);
                RenderTexture.active=previous;
                return pixel.GetPixels32()[0];
            }
            string Triplet(){
                var a=Sample(true,All);var b=Sample(false,All);var c=Sample(true,All);
                return $"{RGB(a)}>{RGB(b)}>{RGB(c)}";
            }
            try{
                var a=Sample(true,All);
                var b=Sample(false,Classify);
                var c=Sample(false,All);
                var d=Sample(true,All);
                var inside=Sample(false,beam.Contains);
                var outside=Sample(false,view=>!beam.Contains(view));
                var end=Sample(true,All);
                string noShadow="alreadyOff";
                if(shadows){
                    settings.renderShadows=false;
                    noShadow=Triplet();
                    settings.renderShadows=true;
                }
                // Match the URP default HSR choice, then test the other ordering.
                bool unsorted=sort==OpaqueSortMode.NoDistanceSort||
                    (sort==OpaqueSortMode.Default&&SystemInfo.hasHiddenSurfaceRemovalOnGPU);
                var alternate=unsorted?OpaqueSortMode.FrontToBack:OpaqueSortMode.NoDistanceSort;
                cam.opaqueSortMode=alternate;
                string otherSort=Triplet();
                cam.opaqueSortMode=sort;
                var owner=mask.WitnessSurface(cam,ray,target.width,target.height,out var surface);
                string omit="none";
                if(owner&&!owner.forceRenderingOff){
                    // One camera, one triplet. Restore even if readback fails.
                    owner.forceRenderingOff=true;
                    try{omit=Triplet();}
                    finally{if(owner)owner.forceRenderingOff=false;}
                }
                Debug.Log($"RIDGE SURFACE {label} cpu={surface} beamCandidate={owner&&beam.Contains(owner)} omitFTF={omit}");
                Debug.Log($"RIDGE PIXEL {label} png={x},{target.height-1-y} rt={x},{y} dir={direction:F6} "+
                    $"settle/full/test/check={RGB(settle)}>{RGB(full)}>{RGB(test)}>{RGB(control)} "+
                    $"repeatFTTF={RGB(a)}>{RGB(b)}>{RGB(c)}>{RGB(d)} beamOnly={RGB(inside)} outsideOnly={RGB(outside)} end={RGB(end)}");
                Debug.Log($"RIDGE LIGHT {label} noShadowFTF={noShadow} order={sort}->{alternate} orderFTF={otherSort} "+
                    $"size={target.width}x{target.height} hdr={cam.allowHDR} scale={scale:F3} maxShadow={(pipeline?pipeline.shadowDistance:0):F2} frame={frame}/{Time.frameCount} "+
                    $"time={time:F5}/{Time.time:F5} sky={sky:F5}/{Shader.GetGlobalFloat("_SkyClock"):F5} "+
                    $"wind={wind.x:F4} sun={sun:F4} weatherStable={wind.Equals(Shader.GetGlobalVector("_HwayangWeather"))} "+
                    $"sunStable={sun.Equals(Shader.GetGlobalVector("_ValleySunDirection"))}");
                string candidate="none",physics="none";
                if(nearestPart){
                    var f=nearestPart.GetComponent<MeshFilter>();
                    candidate=$"{nearestPart.name}/{(f&&f.sharedMesh?f.sharedMesh.name:"-")}/{nearestPart.shadowCastingMode} "+
                        $"paddedEntry={nearest:F3}m grid={mask.WitnessProfile(ray,nearest)}";
                }
                // Colliders are only a depth reference, never proof of visible geometry.
                if(Physics.Raycast(ray,out var hit,cam.farClipPlane,cam.cullingMask,QueryTriggerInteraction.Ignore))
                    physics=$"{hit.collider.name}@{hit.distance:F3}m grid={mask.WitnessProfile(ray,hit.distance)}";
                Debug.Log($"RIDGE BEAM {label} rejected={eligible} active={active} casters={cast} nearRay={beam.Count} "+
                    $"closest={candidate} physics={physics}");
            }finally{
                cam.opaqueSortMode=sort;
                settings.renderShadows=shadows;
                RenderTexture.active=previous;
                Destroy(pixel);
            }
        }
    }
}
