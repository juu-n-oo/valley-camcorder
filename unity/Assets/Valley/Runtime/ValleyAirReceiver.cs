using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using Ship=ValleyCamcorder.ValleyStrategicView.Airship;

namespace ValleyCamcorder
{
    // Four short exposures, read only by the pilot. No second scene camera.
    // The IMGUI transport, captions and recording date are never copied to tape.
    internal sealed class ValleyAirReceiver : ScriptableRenderPass
    {
        internal const float ExposureSeconds=.6f;
        static readonly int[] previous={
            Shader.PropertyToID("_PortFrame0"),Shader.PropertyToID("_PortFrame1"),
            Shader.PropertyToID("_PortFrame2"),Shader.PropertyToID("_PortFrame3")
        };
        static readonly int feed=Shader.PropertyToID("_PortFeed"), tape=Shader.PropertyToID("_PortTape");
        readonly RTHandle[] clips=new RTHandle[4];
        Ship owner;
        float next,photo=-1;
        int head=-1;
        internal int count;
        internal void Stop(){
            if(owner==null)return;
            for(int i=0;i<clips.Length;i++){
                Shader.SetGlobalTexture(previous[i],Texture2D.blackTexture);
                clips[i]?.Release();clips[i]=null;
            }
            owner=null;head=-1;count=0;next=0;photo=-1;
            Shader.SetGlobalVector(feed,Vector4.zero);
            Shader.SetGlobalVector(tape,Vector4.zero);
        }
        void Record(Ship s){
            owner=s;
            for(int i=0;i<clips.Length;i++)
                clips[i]=RTHandles.Alloc(720,480,colorFormat:UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB,
                    filterMode:FilterMode.Bilinear,wrapMode:TextureWrapMode.Clamp,name:"DV exposure "+i);
        }
        internal bool Tune(ValleyPlayer p,Camera lens){
            var r=p.flight;
            var s=r?.ship;
            bool active=s!=null&&!s.gone&&!p.StrategicView.OutsideReview&&p.FlightView&&p.Health>0&&!p.Rewinding;
            if(!active||owner!=s)Stop();
            if(active&&owner==null)Record(s);
            float cloud=s!=null&&!s.gone?s.Fog(lens.transform.position):0;
            bool live=active&&!p.Paused;
            Shader.SetGlobalVector(feed,new Vector4(live?1:0,live?s.focus:0,cloud,live?s.levelGain:0));
            if(!live){Shader.SetGlobalVector(tape,Vector4.zero);return false;}
            for(int i=0;i<clips.Length;i++){
                int d=Mathf.Min(i,count-1);
                Texture t=d<0?Texture2D.blackTexture:clips[(head+4-d)%4].rt;
                Shader.SetGlobalTexture(previous[i],t);
            }
            bool shutter=s.snapshotLeft>0;
            int state=!s.signal?2:s.tapeTime<0?3:shutter&&photo==s.exposureAt?1:0;
            float clock=state==1?ExposureSeconds-s.snapshotLeft:state==2?s.age-s.exposureAt:state==3?.88f+s.tapeTime:0;
            Shader.SetGlobalVector(tape,new Vector4(state,clock,count,Mathf.Floor(s.age*29.97f)));
            return state==0&&(shutter||s.age>=next);
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData){
            if(owner==null)return;
            var resources=frameData.Get<UniversalResourceData>();
            if(resources.isActiveTargetBackBuffer)return;
            var src=resources.activeColorTexture;
            if(!src.IsValid())return;
            head=(head+1)%clips.Length;
            var target=graph.ImportTexture(clips[head]);
            graph.AddBlitPass(src,target,Vector2.one,Vector2.zero,passName:"Windlass / exposure");
            next=owner.age+.076f;
            if(owner.snapshotLeft>0)photo=owner.exposureAt;
            count=Mathf.Min(4,count+1);
        }
    }

    public sealed partial class ValleyStrategicView
    {
        internal readonly ValleyAirReceiver receiver=new();
        void StopReceiver()=>receiver.Stop();
        internal sealed partial class Airship
        {
            internal float focus,levelGain;
            float lensMotor,iris,lightSample;
            internal float Fog(Vector3 p){
                if(ValleyWeather.ClearSky||ValleyWeather.Today==ValleyWeather.Sky.Honey)return 0;
                float edge=ValleyWeather.Storm?71:89;
                float h=p.y-field.AirCentre.y+5.4f*Mathf.Sin(.017f*p.z+age*.072f)+
                    3.9f*Mathf.Sin(.024f*p.x+age*.1f);
                return Mathf.SmoothStep(0,1,Mathf.InverseLerp(edge-15,edge+4,h))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(edge+67,edge+41,h));
            }
            void Servo(float dt){
                float old=zoom;
                zoom=Mathf.SmoothDamp(zoom,requestedZoom,ref lensMotor,.255f,9.78f,dt);
                float blur=Mathf.Clamp01(Mathf.Abs(old-zoom)/Mathf.Max(dt,.001f)*.213f);
                blur=Mathf.Max(blur,tapeTime<0?Mathf.InverseLerp(0,-.32f,tapeTime):0);
                focus=Mathf.Lerp(focus,blur,1-Mathf.Exp(-dt*(blur>focus?13:5.6f)));
                if(age>=lightSample){
                    float sky=Mathf.SmoothStep(0,1,Mathf.InverseLerp(24,-29,viewPitch));
                    iris=sky*(-.109f)+.036f*(1-sky)-.083f*Fog(Eye);
                    lightSample=age+.09f;
                }
                levelGain=Mathf.Lerp(levelGain,iris,1-Mathf.Exp(-dt*1.78f));
            }
        }
    }
}
