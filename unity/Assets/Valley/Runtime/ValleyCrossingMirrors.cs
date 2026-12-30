using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyQuarter
    {
        internal readonly List<ValleyYardItem> roadSigns=new(10);
    }

    internal sealed partial class ValleyGuestMirror
    {
        // The yard model uses a shallow paraboloid z=.32-.829*(x*x+y*y).
        // Use its paraxial virtual focus for a single wide-angle capture,
        // then ray-map the curved surface in Veranda. A planar duplicate
        // of the main screen cannot show the player or an approaching car.
        const float Focus=.25f/.829f;
        const float Spread=3.44f;
        internal static readonly Vector3 SignTop=new(0,2.386f,.32f);
        static readonly int imageId=Shader.PropertyToID("_RoadImage");
        static readonly int xId=Shader.PropertyToID("_RoadX");
        static readonly int yId=Shader.PropertyToID("_RoadY");
        static readonly int axisId=Shader.PropertyToID("_RoadAxis");
        readonly MaterialPropertyBlock traffic=new();
        ValleyYardItem corner;
        RenderTexture rear;
        double nextSign;
        Vector3 signEye;
        internal RenderTexture CrossingImage(ValleyYardItem sign)=>sign&&corner==sign?rear:null;

        void ReleaseSign()
        {
            if(corner&&corner.Shell){
                var glass=corner.Shell;
                if(corner.Load>0){
                    glass.GetPropertyBlock(traffic);
                    traffic.SetVector(axisId,Vector4.zero);
                    traffic.SetTexture(imageId,Texture2D.blackTexture);
                    glass.SetPropertyBlock(traffic);
                }else glass.SetPropertyBlock(null);
            }
            corner=null;
            nextSign=0;
        }

        void RemoveSign()
        {
            ReleaseSign();
            if(rear){rear.Release();Destroy(rear);rear=null;}
        }

        // One texture for the closest visible corner. Refresh only when
        // viewed from its bright side. Leave road/rear-view passes their
        // normal budget on all intervening frames.
        internal bool RefreshSign(Camera view,ValleyYardItem check=null)
        {
            if(!ValleyQuarter.Live||!view||!view.isActiveAndEnabled){
                if(corner)ReleaseSign();
                return false;
            }
            var eye=view.transform.position;
            float radius=Mathf.Clamp(16*60/Mathf.Max(15,view.fieldOfView),16,34);
            float best=radius*radius;
            bool frustum=false;
            ValleyYardItem near=null;
            Vector3 centre=default;
            foreach(var sign in ValleyQuarter.Site.roadSigns){
                if((check&&check!=sign)||!sign||!sign.Shell||!sign.Shell.enabled||
                   sign.Shell.forceRenderingOff||!sign.gameObject.activeInHierarchy)continue;
                var t=sign.transform;
                var cap=t.TransformPoint(SignTop);
                var delta=eye-cap;
                float length=delta.sqrMagnitude;
                if(length>=best||length<.04f)continue;
                float front=Vector3.Dot(delta,t.forward);
                if(front<=0||front*front<length*.0529f)continue;
                if(!frustum){GeometryUtility.CalculateFrustumPlanes(view,planes);frustum=true;}
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(cap,Vector3.one*.81f)))continue;
                if(Physics.Linecast(eye,cap,out var cover,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                   (!cover.collider.TryGetComponent<ValleyYardContact>(out var link)||link.item!=sign)&&
                   !cover.transform.IsChildOf(t)&&(!player||!cover.transform.IsChildOf(player.transform)))continue;
                near=sign;centre=cap;best=length;
            }
            if(corner!=near)ReleaseSign();
            if(!near)return false;
            if(corner&&!near.Shell.HasPropertyBlock())ReleaseSign();
            double now=Time.unscaledTimeAsDouble;
            bool update=check||!corner||now>=nextSign;
            if(!update&&((eye-signEye).sqrMagnitude<.095f||now<nextSign-.097))return false;

            PrepareLens();
            int px=FieldDisplay.PaneSize*8;
            if(rear&&rear.width!=px)RemoveSign();
            if(!rear){
                rear=new RenderTexture(px,px,16,RenderTextureFormat.ARGB32){
                    wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,
                    name="Junction convex reflection"
                };
                rear.Create();
            }
            float d=Mathf.Sqrt(best);
            var axis=Vector3.Reflect((centre-eye)/d,near.transform.forward);
            var rot=Quaternion.LookRotation(axis,near.transform.up);
            reflection.CopyFrom(view);
            reflection.enabled=false;
            reflection.rect=new Rect(0,0,1,1);
            reflection.targetTexture=null;
            reflection.useOcclusionCulling=false;
            reflection.transform.SetPositionAndRotation(centre-axis*(Focus*d/(Focus+d)),rot);
            reflection.nearClipPlane=.083f;
            reflection.farClipPlane=68;
            reflection.orthographic=false;
            reflection.aspect=1;
            reflection.fieldOfView=2*Mathf.Atan(Spread)*Mathf.Rad2Deg;
            reflection.ResetProjectionMatrix();
            var shell=near.Shell;
            bool drawn=false;
            shell.forceRenderingOff=true;
            try{drawn=DrawLens(view,rear);}
            finally{if(shell)shell.forceRenderingOff=false;}
            if(!drawn){ReleaseSign();return false;}

            corner=near;
            signEye=eye;
            nextSign=now+(d<4.5f?.062:d<9?.108:.18)*FieldDisplay.GlassDelay;
            shell.GetPropertyBlock(traffic);
            traffic.SetTexture(imageId,rear);
            traffic.SetVector(xId,rot*Vector3.right);
            traffic.SetVector(yId,rot*Vector3.up);
            traffic.SetVector(axisId,new Vector4(axis.x,axis.y,axis.z,1/Spread));
            shell.SetPropertyBlock(traffic);
            return true;
        }
    }
}
