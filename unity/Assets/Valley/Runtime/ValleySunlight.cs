using UnityEngine;

namespace ValleyCamcorder
{
    public static class ValleySunlight
    {
        // Unity's valley mirrors the web world's Z axis.
        public static readonly Vector3 Direction=new Vector3(-.57f,.69f,.43f).normalized;
        public static void Configure()
        {
            var sun=RenderSettings.sun;
            if(!sun)return;
            sun.transform.rotation=Quaternion.LookRotation(-Direction,Vector3.up);
            sun.color=new Color(1,.968f,.897f);
            sun.intensity=1.62f;sun.shadows=LightShadows.Soft;sun.shadowStrength=.89f;
            RenderSettings.ambientEquatorColor=new Color(.34f,.375f,.396f);
            RenderSettings.ambientGroundColor=new Color(.243f,.214f,.18f);
        }
        public static Vector4 Project(Camera camera,Vector3 direction)
        {
            var facing=Vector3.Dot(camera.transform.forward,direction);
            var aspect=camera.pixelWidth/(float)Mathf.Max(1,camera.pixelHeight);
            if(facing<=.05f)return new Vector4(.5f,.5f,0,aspect);
            var p=camera.WorldToViewportPoint(camera.transform.position+direction*1000);
            var edge=Mathf.Max(Mathf.Abs(p.x*2-1),Mathf.Abs(p.y*2-1));
            var fade=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,1.65f,edge)))*
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.30f,facing));
            return new Vector4(p.x,p.y,fade,aspect);
        }
        public static void Prepare(Camera camera,ValleyTape tape)
        {
            var sun=RenderSettings.sun;
            var value=Project(camera,sun?-sun.transform.forward:Direction);
            if(FieldDisplay.Finish<2||!tape.sunlightEnabled||!sun||!sun.enabled||!tape.player.PlaybackStarted||
                tape.player.Underwater||tape.player.Health<=0||tape.player.Rewinding)value.z=0;
            bool legacy=ValleyForest.RenderProbe==ValleyTape.RenderGroup.PerPixelSun;
            if(ValleyForest.RenderProbe==ValleyTape.RenderGroup.DaylightOff)value.z=0;
            Shader.SetGlobalVector("_ValleySunlight",value);
            Shader.SetGlobalVector("_ValleySunStrength",new Vector4((tape.AllowShafts?tape.sunShafts:0)*ValleyWeather.Shafts*(.55f+.225f*FieldDisplay.Sky),
                (tape.AllowFlare?tape.lensFlare:0)*ValleyWeather.Flare,legacy?1:0,ValleyForest.RenderProbe==ValleyTape.RenderGroup.Stabilise?1:0));
        }
    }
}
