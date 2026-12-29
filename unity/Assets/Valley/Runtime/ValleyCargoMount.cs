using UnityEngine;

namespace ValleyCamcorder {
    // Resolve AFTER the final player/AI armature pose. Keep the prop outside
    // the scaled rig so a costume change never scales the flag or treasure.
    [DefaultExecutionOrder(570)]
    internal sealed class ValleyCargoMount : MonoBehaviour {
        Transform plate,owner;
        ValleyNajin hero;
        ValleyCharacterDemo actor;
        bool flag;
        internal bool Tracking {get;private set;}
        internal float Width {get;private set;}
        internal float ContactError {get;private set;}
        internal bool Attached=>enabled&&plate&&plate.gameObject.activeSelf;
        internal void Prepare(Transform sling,bool pole){
            plate=sling;flag=pole;Release();
        }
        internal void Release(){
            enabled=Tracking=false;
            owner=null;actor=null;hero=null;plate.gameObject.SetActive(false);
        }
        internal void Bind(ValleyPlayer local,ValleyCharacterDemo bot){
            actor=bot;
            owner=bot?bot.Figure:local.transform;
            hero=bot?null:local.GetComponent<ValleyNajin>();
            enabled=true;plate.gameObject.SetActive(true);
            LateUpdate();
        }
        void LateUpdate(){
            if(!owner)return;
            bool npc=actor;
            var rig=npc?actor.LabJoints:hero?hero.LabJoints:null;
            int pelvis=npc?1:0,left=npc?6:3,right=npc?12:5;
            Tracking=rig!=null&&rig.Length>right&&rig[pelvis]&&rig[left]&&rig[right];
            Vector3 hip=Tracking?rig[pelvis].position:owner.position+owner.up*.48f;
            Vector3 shoulders=Tracking?(rig[left].position+rig[right].position)*.5f:hip+owner.up*.27f;
            Vector3 cross=Tracking?rig[right].position-rig[left].position:owner.right*.21f;
            Vector3 up=(shoulders-hip).normalized;
            Vector3 front=Vector3.Cross(cross,up).normalized;
            if(front.sqrMagnitude<.9f){Tracking=false;front=owner.forward;up=owner.up;}
            Width=cross.magnitude;
            Vector3 side=Vector3.Cross(up,front);
            float depth=Mathf.Clamp(Width*.44f,.063f,.11f);
            Vector3 socket=Vector3.Lerp(hip,shoulders,flag?.5f:.46f)-front*depth;
            if(flag)socket+=side*Mathf.Clamp(Width*.29f,.046f,.087f);
            // Contact surface and centre line in the source mesh (metres).
            Vector3 local=flag?new Vector3(0,.142f,.073f):new Vector3(0,.148f,.2205f);
            var rot=Quaternion.LookRotation(front,up);
            if(flag)rot*=Quaternion.Euler(-6,0,-9);
            transform.SetPositionAndRotation(socket-rot*(local*transform.localScale.x),rot);
            ContactError=Vector3.Distance(transform.TransformPoint(local),socket);
        }
    }
}
