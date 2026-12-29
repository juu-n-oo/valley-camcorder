using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        internal Transform WatchJoint=>joints!=null&&joints.Length>3?joints[3]:null;
        internal Renderer WatchTorso(){
            if(look!=null){
                foreach(var piece in outfit)
                    if(piece&&piece.transform.parent==joints[3])return piece.GetComponent<Renderer>();
                return null;
            }
            if(skin&&skin.enabled)return skin;
            var top=joints[3].Find("Mascot 3");
            return top?top.GetComponent<Renderer>():null;
        }
    }

    public sealed partial class ValleyTape
    {
        internal static void CaptureWatchFrame(string folder,string name,RenderTexture target)
            =>SaveIndexFrame(folder,name,target);
    }

    // Observer only. Do not toggle a renderer or request an extra camera render.
    internal sealed class ValleyBodyWatch : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install(){
            var args=Environment.GetCommandLineArgs();
            int review=Array.IndexOf(args,"--index-review");
            if(review<0||review+1>=args.Length||Array.IndexOf(args,"--body-watch")<0||
                !System.IO.Directory.Exists(args[review+1]))return;
            var watch=new GameObject("Body visibility review").AddComponent<ValleyBodyWatch>();
            DontDestroyOnLoad(watch.gameObject);
            watch.StartCoroutine(watch.RecordEvidence(args[review+1]));
        }

        struct Observed
        {
            internal ValleyCharacterDemo actor;
            internal Renderer torso;
            internal int suspect;
            internal bool lost;
        }

        readonly Observed[] roster=new Observed[ValleyPlayer.PatrolCapacity+1];
        readonly Plane[] planes=new Plane[6];
        readonly RaycastHit[] sights=new RaycastHit[16];
        ValleyPlayer player;
        ValleyNajin avatar;
        Camera view;
        int lastFrame=-1,frames,samples,players,falls,guns,inactive,culled,unseen,occluded,ambiguous,episodes,lostGear,recovered,reports;
        int nextSeek;

        int shotFrame=-1,shotSlot,lossShots,checkShots;
        bool shotLost;
        void RequestShot(bool lost,int slot){
            if(lost?lossShots>=3:checkShots>=1)return;
            if(shotFrame==lastFrame&&(!lost||shotLost))return;
            shotFrame=lastFrame;
            shotSlot=slot;
            shotLost=lost;
        }
        System.Collections.IEnumerator RecordEvidence(string folder){
            var end=new WaitForEndOfFrame();
            while(lossShots<3||checkShots<1){
                yield return end;
                // Skip stale requests. A next-frame capture could obscure
                // the very one-frame disappearance under investigation.
                if(shotFrame!=Time.frameCount||!view)continue;
                if(shotLost)lossShots++;else checkShots++;
                string name=$"Body-{(shotLost?"Lost":"Check")}-{shotFrame:D6}-{shotSlot}";
                try{
                    ValleyTape.CaptureWatchFrame(folder,name,view.targetTexture);
                }catch(Exception error){
                    Debug.LogWarning($"BODY CAPTURE frame={shotFrame} failed={error.Message}");
                }
                shotFrame=-1;
            }
        }

        void OnEnable(){RenderPipelineManager.endCameraRendering+=Observe;}
        void OnDisable(){
            RenderPipelineManager.endCameraRendering-=Observe;
            Summary(true);
        }

        void Summary(bool final){
            Debug.Log($"BODY WATCH final={final} frames={frames} samples={samples} hero={players} falling={falls} armed={guns} hidden={inactive} culled={culled} uncertain={unseen} blocked={occluded} rayLimit={ambiguous} episodes={episodes} gearActiveDuringLoss={lostGear} recovered={recovered} status={(samples==0?"NO_SAMPLES":episodes>0?"FAIL":unseen>0?"REVIEW":"CLEAR")}");
        }

        void Observe(ScriptableRenderContext context,Camera camera){
            int frame=Time.frameCount;
            if(frame==lastFrame)return;
            if(!player){
                if(frame<nextSeek)return;
                nextSeek=frame+15;
                player=FindAnyObjectByType<ValleyPlayer>();
                if(!player)return;
                avatar=player.GetComponent<ValleyNajin>();
            }
            if(!camera||camera!=player.view||!player.PlaybackStarted||player.Rewinding||player.Paused||
                player.StrategicView&&player.StrategicView.Active&&!player.StrategicView.Riding)return;
            lastFrame=frame;
            view=camera;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            for(int i=0;i<player.rivals.Length;i++){
                var actor=player.rivals[i];
                ref var entry=ref roster[i];
                if(!actor||!actor.WatchJoint||actor.Health<=0){entry=default;continue;}
                if(entry.actor!=actor)entry=new Observed{actor=actor};
                var joint=actor.WatchJoint;
                if(!InView(joint.position)){entry.suspect=0;continue;}
                if(!entry.torso||!entry.torso.transform.IsChildOf(actor.transform))entry.torso=actor.WatchTorso();
                if(actor.Fallen)falls++;
                Inspect(ref entry,i,joint.position,actor.transform,actor.FieldGun);
            }
            if(!avatar)avatar=player.GetComponent<ValleyNajin>();
            if(avatar&&(avatar.ThirdPersonView||player.RiseExternal)&&player.Health>0&&!player.BicycleFall&&avatar.FieldBody&&avatar.LabJoints!=null){
                var chest=avatar.LabJoints[1];
                if(chest&&InView(chest.position)){
                    ref var entry=ref roster[ValleyPlayer.PatrolCapacity];
                    var garment=FieldUniform.Role==FieldRole.Najin?avatar.FieldBody.Find("Najin shirt"):chest.Find("Patrol uniform");
                    entry.torso=garment?garment.GetComponentInChildren<Renderer>(true):null;
                    players++;
                    Inspect(ref entry,-1,chest.position,avatar.FieldBody,null);
                }
            }
            if(++frames%240==0)Summary(false);
        }

        bool InView(Vector3 world){
            var p=view.WorldToViewportPoint(world);
            return p.z>Mathf.Max(.35f,view.nearClipPlane)&&p.z<Mathf.Min(48,view.farClipPlane)&&
                p.x>.035f&&p.x<.965f&&p.y>.035f&&p.y<.965f;
        }

        bool Sight(Vector3 target,Transform root){
            Vector3 start=view.transform.position,delta=target-start;
            int n=Physics.RaycastNonAlloc(start,delta.normalized,sights,delta.magnitude,view.cullingMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var t=sights[i].collider.transform;
                if(t.IsChildOf(root)||t.IsChildOf(player.transform)||avatar&&avatar.FieldBody&&t.IsChildOf(avatar.FieldBody))continue;
                occluded++;return false;
            }
            if(n==sights.Length){ambiguous++;return false;}
            return true;
        }

        void Inspect(ref Observed entry,int slot,Vector3 joint,Transform root,Transform gun){
            samples++;
            bool gear=gun&&gun.gameObject.activeInHierarchy;
            if(gear)guns++;
            var r=entry.torso;
            bool hidden=!r||!r.enabled||!r.gameObject.activeInHierarchy||r.forceRenderingOff||
                r.shadowCastingMode==ShadowCastingMode.ShadowsOnly||(view.cullingMask&(1<<r.gameObject.layer))==0;
            bool outside=!hidden&&(!GeometryUtility.TestPlanesAABB(planes,r.bounds)||r.bounds.size.sqrMagnitude<.000001f);
            if(hidden||outside){
                if(hidden)inactive++;else culled++;
                if(!entry.lost){
                    entry.lost=true;episodes++;
                    RequestShot(true,slot);
                    if(gear)lostGear++;
                    if(reports++<24)Debug.LogWarning($"BODY LOST frame={lastFrame} slot={slot} root={root.name} active={root.gameObject.activeInHierarchy} part={(r?r.name:"missing")} forced={r&&r.forceRenderingOff} allowed={r&&r.enabled} outside={outside} gearActive={gear} joint={joint:F3} eye={view.transform.position:F3} clearRay={Sight(joint,root)}");
                }
                return;
            }
            if(entry.lost){entry.lost=false;recovered++;}
            // isVisible also counts reflection and shadow cameras. Use a negative
            // reading as a hint only, never as proof of a correct on-screen image.
            if(r.isVisible){entry.suspect=0;return;}
            entry.suspect++;
            if((entry.suspect-2)%12!=0||!Sight(r.bounds.center,root))return;
            unseen++;
            RequestShot(false,slot);
            if(reports++<24)Debug.LogWarning($"BODY CHECK frame={lastFrame} slot={slot} part={r.name} centre={r.bounds.center:F3} eye={view.transform.position:F3} gearActive={gear}");
        }
    }
}
