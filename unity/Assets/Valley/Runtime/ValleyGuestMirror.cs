using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // One off-axis camera shared by all rooms. Only the nearest visible glass
    // receives the texture, so adjacent rooms cannot display another suite.
    [DefaultExecutionOrder(900)]
    internal sealed class ValleyGuestMirror : MonoBehaviour
    {
        readonly List<(MeshRenderer surface, Vector3 center)> rooms = new();
        readonly Plane[] planes = new Plane[6];
        readonly List<Renderer> viewOnly = new();
        Camera reflection;
        ValleyPlayer player;
        MeshRenderer active;
        RenderTexture image;
        MaterialPropertyBlock block;
        float nextFrame;
        Vector3 previousEye;
        internal void Register(GameObject unit, float width)
        {
            rooms.Add((unit.GetComponent<MeshRenderer>(),new Vector3(width-2.18f,1.24f,-1.639f)));
        }

        internal bool Locate(Vector3 point,out Transform suite,out float width,out float depth){
            foreach(var entry in rooms){
                if(!entry.surface)continue;
                var room=entry.surface.transform;
                var p=room.InverseTransformPoint(point);
                depth=room.name.StartsWith("geumseong")?7.4f:7.1f;
                if(p.x<0||p.x>1.95f||p.z< -depth||p.z> -depth+2.33f||p.y<-.05f||p.y>1.25f)continue;
                suite=room;width=entry.center.x+2.18f;return true;
            }
            suite=null;width=depth=0;return false;
        }

        internal bool Reflecting(Transform room)=>active&&active.transform==room;

        void LateUpdate()
        {
            if(!player)player=FindAnyObjectByType<ValleyPlayer>();
            if(player && player.view && !player.Paused)Refresh(player.view);
        }

        void Clear()
        {
            if(!active)return;
            block.Clear();
            block.SetFloat("_Kind",81);
            active.SetPropertyBlock(block);
            active=null;
        }

        internal bool Refresh(Camera view,bool force=false)
        {
            var eye=view.transform.position;
            MeshRenderer choice=null;
            Vector3 center=default;
            float nearest=3.8f*3.8f;
            GeometryUtility.CalculateFrustumPlanes(view,planes);
            foreach(var room in rooms)
            {
                if(!room.surface)continue;
                var t=room.surface.transform;
                var delta=eye-t.TransformPoint(room.center);
                if(delta.sqrMagnitude>=nearest||Vector3.Dot(delta,t.forward)>-.18f)continue;
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(eye-delta,Vector3.one*.92f)))continue;
                choice=room.surface;
                center=room.center;
                nearest=delta.sqrMagnitude;
            }
            if(choice!=active)Clear();
            if(!choice)return false;
            if(!force && active && (Time.unscaledTime<nextFrame))return true;
            if(!reflection)
            {
                reflection=new GameObject("Guest mirror camera").AddComponent<Camera>();
                reflection.transform.SetParent(transform,false);
                reflection.enabled=false;
                block=new MaterialPropertyBlock();
                image=new RenderTexture(432,528,24,RenderTextureFormat.ARGB32);
                image.Create();
            }
            var frame=choice.transform;
            var local=frame.InverseTransformPoint(eye)-center;
            float distance=-local.z;
            local.z=distance;
            reflection.CopyFrom(view);
            reflection.enabled=false;
            reflection.targetTexture=null;
            reflection.rect=new Rect(0,0,1,1);
            reflection.useOcclusionCulling=false;
            reflection.transform.SetPositionAndRotation(frame.TransformPoint(center+local),
                Quaternion.LookRotation(-frame.forward,frame.up));
            float near=distance+.018f;
            float k=near/distance;
            reflection.nearClipPlane=near;
            reflection.farClipPlane=26;
            reflection.projectionMatrix=Matrix4x4.Frustum((local.x-.367f)*k,(local.x+.367f)*k,
                (-local.y-.452f)*k,(-local.y+.452f)*k,near,26);
            // Disable sampling during the pass, including the previous frame.
            Clear();
            var request=new RenderPipeline.StandardRequest{destination=image};
            if(!RenderPipeline.SupportsRenderRequest(reflection,request))return false;
            // Camera-local models have no world-space counterpart in the glass.
            view.GetComponentsInChildren<Renderer>(false,viewOnly);
            var avatar=player?player.GetComponent<ValleyNajin>():null;
            // The free hand can live under the camera even in the shared body pose.
            var hands=avatar?player.hands:null;
            bool SharedHand(Transform t,ValleyHands.Chain hand)=>
                hand!=null && !hand.ContactActive && hand.frame && t.IsChildOf(hand.frame);
            int changed=avatar?avatar.ShowMirrorParts():0;
            try
            {
                for(int i=0;i<viewOnly.Count;i++)
                {
                    var t=viewOnly[i].transform;
                    if(viewOnly[i].forceRenderingOff || hands &&
                        (SharedHand(t,hands.CurrentLeft)||SharedHand(t,hands.CurrentRight)))viewOnly[i]=null;
                    else viewOnly[i].forceRenderingOff=true;
                }
                RenderPipeline.SubmitRenderRequest(reflection,request);
            }
            finally
            {
                foreach(var item in viewOnly)if(item)item.forceRenderingOff=false;
                if(avatar)avatar.RestoreMirrorParts(changed);
            }
            active=choice;
            active.GetPropertyBlock(block);
            block.SetFloat("_Kind",83);
            block.SetVector("_MirrorCenter",center);
            block.SetTexture("_SuiteReflection",image);
            active.SetPropertyBlock(block);
            nextFrame=Time.unscaledTime+((previousEye-eye).sqrMagnitude<.00001f?.067f:.042f);
            previousEye=eye;
            return true;
        }

        void OnDisable()=>Clear();
        void OnDestroy()
        {
            if(image){image.Release();Destroy(image);}
            if(reflection)Destroy(reflection.gameObject);
        }
    }
}
