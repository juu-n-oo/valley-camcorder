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
    }
}
