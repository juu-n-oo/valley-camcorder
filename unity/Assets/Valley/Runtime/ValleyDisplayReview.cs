using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // This path renders the actual game camera. It intentionally excludes
        // IMGUI overlays. For UI checks use native end-of-frame capture.
        static Texture2D RenderWorldReview(){
            var owner=FindAnyObjectByType<ValleyPlayer>();
            if(!owner)return null;
            var map=owner.StrategicView;
            var camera=map&&map.Active?map.OverviewCamera:owner.view;
            if(!camera||!camera.enabled)return null;
            var current=RenderTexture.active;
            var rect=camera.rect;
            var aspect=camera.aspect;
            int w=Mathf.Max(64,camera.pixelWidth),h=Mathf.Max(64,camera.pixelHeight);
            var target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            try{
                camera.rect=new Rect(0,0,1,1);
                camera.aspect=aspect;
                var request=new RenderPipeline.StandardRequest{destination=target};
                RenderPipeline.SubmitRenderRequest(camera,request);
                RenderTexture.active=target;
                var result=new Texture2D(w,h,TextureFormat.RGB24,false);
                result.ReadPixels(new Rect(0,0,w,h),0,0,false);
                result.Apply(false,false);
                return result;
            }finally{
                camera.rect=rect;
                camera.aspect=aspect;
                RenderTexture.active=current;
                RenderTexture.ReleaseTemporary(target);
            }
        }
        static bool FrameHasRange(Texture2D image){
            if(!image)return false;
            int lo=765,hi=0;
            for(int i=1;i<24;i++)for(int j=1;j<22;j++){
                Color32 p=image.GetPixel(image.width*i/24,image.height*j/22);
                int light=p.r+p.g+p.b;
                lo=Mathf.Min(light,lo);hi=Mathf.Max(light,hi);
                if(hi-lo>15)return true;
            }
            return false;
        }
        IEnumerator CheckDisplay(string folder){
            var end=new WaitForEndOfFrame();
            bool ok=true;
            Open(Page.Options);
            yield return end;
            SaveIndexFrame(folder,"Options",null);
            Open(Page.Display);
            for(int i=0;i<4;i++){
                SelectGraphicsPreset(i);
                yield return null;
                yield return end;
                bool pass=graphicsPreset==i&&pipeline!=null&&view.allowHDR&&pipeline.supportsHDR&&
                    pipeline.supportsSoftShadows&&Mathf.Abs(pipeline.renderScale-PresetResolution[i]*baseScale)<.005f;
                var screen=ScreenCapture.CaptureScreenshotAsTexture();
                if(screen){
                    pass&=FrameHasRange(screen);
                    File.WriteAllBytes(Path.Combine(folder,"Graphics-"+i+".png"),screen.EncodeToPNG());
                    Destroy(screen);
                }else pass=false;
                Debug.Log($"DISPLAY CHOICE {GraphicsLabels[i]} hdr={view.allowHDR&&pipeline.supportsHDR} soft={pipeline.supportsSoftShadows} mips={QualitySettings.globalTextureMipmapLimit} aa={view.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().antialiasing} pixel={view.pixelWidth}x{view.pixelHeight} scale={pipeline.renderScale:F2} pass={pass}");
                ok&=pass;
            }
            SelectGraphicsPreset(2);
            for(int i=0;i<FieldDisplay.Count;i++){
                ChangeDisplay(i);
                if((i%3)==1)ChangeDisplay(i);
                if((i%3)==2){ChangeDisplay(i);ChangeDisplay(i);}
            }
            string saved=Pack(currentDisplay);
            SelectGraphicsPreset(2);
            ok&=saved!=Pack(currentDisplay)&&Unpack(saved,savedDisplay);
            SelectGraphicsPreset(custom);
            ok&=saved==Pack(currentDisplay)&&!Unpack("bad",savedDisplay);
            yield return null;
            yield return end;
            SaveIndexFrame(folder,"Graphics-Custom",null);
            Back();ok&=page==Page.Options;
            SelectGraphicsPreset(2);
            Debug.Log($"DISPLAY CUSTOM packed={saved} count={FieldDisplay.Count} pass={ok}");
            Application.Quit(ok?0:1);
        }
    }
}
