using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ValleyCamcorder
{
    public sealed class ValleyTapeSignal : FullScreenPassRendererFeature
    {
        public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data)
        {
            var camera=data.cameraData.camera;
            // One coherent atmospheric column for the entire overhead image,
            // including distant props that use the standard URP shaders.
            bool overhead=camera==ValleyStrategicView.Overhead&&camera.transform.position.y>164
                &&camera.transform.forward.y<-.68f&&passMaterial;
            // The tactical plate is a short orthographic exposure. Skip both
            // the URP cloud layer and the material fallback, preserving weather
            // on the live perspective flight and end-of-round film.
            if(camera==ValleyStrategicView.Overhead&&camera.orthographic){
                Shader.SetGlobalFloat("_ValleyCloudCompositor",1);
                return;
            }
            Shader.SetGlobalFloat("_ValleyCloudCompositor",overhead?1:0);
            if(overhead){
                requirements|=ScriptableRenderPassInput.Depth;
                base.AddRenderPasses(renderer,ref data);
                return;
            }
            if(camera.cameraType!=CameraType.Game || !camera.TryGetComponent<ValleyTape>(out var tape) || !tape.player)
                return;
            var viewport=camera.rect;
            Shader.SetGlobalVector("_ValleyTapeSignal",new Vector4(tape.player.TapeTime,viewport.width,viewport.height,Time.unscaledTime));
            Shader.SetGlobalFloat("_TapeNoise",tape.player.Paused||tape.player.FlightView?1:0);
            Shader.SetGlobalFloat("_IndexGain",tape.brightness-1);
            Shader.SetGlobalFloat("_ValleyBlastExposure",tape.player.BlastExposure);
            var drift=tape.LensShift;
            Shader.SetGlobalVector("_ValleyGlassDrift",new Vector4(drift.x,drift.y,0,0));
            // Projection aspect can be overridden independently of the camera
            // rectangle. The eyepiece is circular in final display pixels.
            var pixels=camera.pixelRect;
            float height=Mathf.Max(1,pixels.height);
            int lens=tape.LensBlend>0&&tape.player.Equipment!=null?tape.player.Equipment.Selected:0;
            Shader.SetGlobalVector("_ValleyLens",new Vector4(tape.LensBlend,Mathf.Max(1,pixels.width)/height,
                1f/height,lens==ValleyEagle.Model700?2:lens==ValleyEagle.G11?1:0));
            var machine=tape.player.StrategicView;
            bool save=machine&&machine.receiver.Tune(tape.player,camera);
            if(!machine)Shader.SetGlobalVector("_PortFeed",Vector4.zero);
            ValleySunlight.Prepare(camera,tape);
            requirements|=ScriptableRenderPassInput.Depth;
            base.AddRenderPasses(renderer,ref data);
            if(save){
                machine.receiver.renderPassEvent=(RenderPassEvent)injectionPoint;
                renderer.EnqueuePass(machine.receiver);
            }
        }
    }
}
