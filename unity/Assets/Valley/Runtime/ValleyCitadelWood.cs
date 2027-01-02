using UnityEngine;

namespace ValleyCamcorder
{
    // The intact Blender part rotates from its foot on impact. Remove its
    // precise collision at the break so a continuous track can push through.
    internal sealed class ValleyCitadelWood : MonoBehaviour
    {
        Vector3 foot,axis;
        float progress;
        MeshCollider solid;
        MeshRenderer skin;
        internal void Bind(MeshCollider body,MeshRenderer draw,Bounds bounds){
            solid=body;skin=draw;
            foot=bounds.center;foot.y=bounds.min.y+.035f;
            enabled=false;
        }
        internal void Tip(Vector3 dir){
            if(!solid.enabled)return;
            solid.enabled=false;
            axis=Vector3.Cross(Vector3.up,dir);
            if(axis.sqrMagnitude<.001f)axis=Vector3.right;
            else axis.Normalize();
            progress=0;
            enabled=true;
        }
        void Update(){
            progress+=Time.deltaTime*1.62f;
            float x=Mathf.Clamp01(progress);
            var rotation=Quaternion.AngleAxis(85*x*(.38f+.62f*x),axis);
            transform.SetLocalPositionAndRotation(foot-rotation*foot-Vector3.up*(x*x*.16f),rotation);
            if(progress>1.23f){skin.enabled=false;enabled=false;}
        }
        internal void Restore(){
            transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            enabled=false;
            skin.enabled=solid.enabled=true;
        }
    }
}
