using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ValleyCamcorder
{
    public sealed class ValleyTapeSignal : FullScreenPassRendererFeature
    {
        public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data)
        {
            var camera=data.cameraData.camera;
            if(camera.cameraType!=CameraType.Game || !camera.TryGetComponent<ValleyTape>(out var tape) || !tape.player)
                return;
            var viewport=camera.rect;
            Shader.SetGlobalVector("_ValleyTapeSignal",new Vector4(tape.player.TapeTime,viewport.width,viewport.height,Time.unscaledTime));
            Shader.SetGlobalFloat("_TapeNoise",tape.player.Paused?1:0);
            Shader.SetGlobalFloat("_IndexGain",tape.brightness-1);
            Shader.SetGlobalFloat("_ValleyBlastExposure",tape.player.BlastExposure);
            ValleySunlight.Prepare(camera,tape);
            requirements|=ScriptableRenderPassInput.Depth;
            base.AddRenderPasses(renderer,ref data);
        }
    }
}
