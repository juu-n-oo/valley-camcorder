using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        internal Transform WatchJoint=>joints!=null&&joints.Length>3?joints[3]:null;
        internal Renderer WatchTorso()=>skin&&skin.enabled?skin:patrolChest;
        internal Renderer WatchMask=>patrolMask;
        internal Transform WatchHead=>skin&&skin.enabled||joints==null||joints.Length<=5?null:joints[5];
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
            if(Array.IndexOf(args,"--body-watch")<0)return;
            int review=Array.IndexOf(args,"--index-review");
            var watch=new GameObject("Body visibility review").AddComponent<ValleyBodyWatch>();
            watch.spectating=Array.IndexOf(args,"--match-watch")>=0&&Array.IndexOf(args,"--match-natural")>=0;
            DontDestroyOnLoad(watch.gameObject);
            if(review>=0&&review+1<args.Length&&System.IO.Directory.Exists(args[review+1]))
                watch.StartCoroutine(watch.RecordEvidence(args[review+1]));
        }

        // A separate history for each slot prevents the next life from
        // "recovering" the previous body's last missing frame.
        struct Observed
        {
            internal ValleyCharacterDemo actor;
            internal Renderer torso,mask;
            internal Vector3 previous;
            internal int suspect,prior,repairs;
            internal bool lost,seen,dead,falling;
        }

        readonly Observed[] roster=new Observed[ValleyPlayer.PatrolCapacity];
        Observed[] attendants;
        Observed hero;
        readonly Plane[] planes=new Plane[6];
        readonly RaycastHit[] sights=new RaycastHit[16];
        ValleyPlayer player;
        ValleyNajin avatar;
        Camera view;
        int lastFrame=-1,frames,samples,players,falls,guns,inactive,culled,unseen,occluded,ambiguous,episodes,lostGear,recovered,reports;
        int outOfFrame,distant,close,middle,far,clear,repairs,oneFrame,corpses,respawns,returned,viewChanges,launchFrames,headLosses;
        int nextSeek,liveDrops,jumps;
        float jumpDistance2;
        bool sampledRay,external,spectating;
        Transform heroRoot;
        FieldRole heroRole;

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
            string status=samples==0?"NO_SAMPLES":episodes>0?"FAIL":unseen>0||repairs>0||liveDrops>0||jumps>0?"REVIEW":clear==0?"NO_CLEAR_RAY":"CLEAR";
            Debug.Log($"BODY WATCH final={final} frames={frames} samples={samples} hero={players} falling={falls} armed={guns} hidden={inactive} culled={culled} uncertain={unseen} blocked={occluded} rayLimit={ambiguous} episodes={episodes} gearActiveDuringLoss={lostGear} recovered={recovered} status={status} outOfFrame={outOfFrame} distant={distant} near={close} mid={middle} far={far} clearRays={clear} oneFrame={oneFrame} restoredParts={repairs} dead={corpses} respawns={respawns} stoodUp={returned} viewChanges={viewChanges} launch={launchFrames} headLosses={headLosses} liveDrops={liveDrops} jumps={jumps}");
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
                attendants=new Observed[player.attendants.Length];
                Array.Clear(roster,0,roster.Length);
                hero=default;heroRoot=null;
            }
            if(!camera||player.Rewinding)return;
            var field=player.StrategicView;
            // The match-follow camera runs without a local player seat.
            // Inspect the image actually rendered, never a dormant player camera.
            bool spectator=spectating&&field&&field.RunningSession&&!field.MapPaused;
            // EnableCamera pauses the local controller even though the match
            // continues. The match pause, not the seat, stops this camera.
            if(!spectator&&player.Paused)return;
            bool launch=!spectator&&field&&field.Riding;
            if(spectator){
                var active=field.OverviewCamera&&field.OverviewCamera.isActiveAndEnabled?field.OverviewCamera:player.view;
                if(camera!=active)return;
            }else if(!player.PlaybackStarted||field&&field.Active&&!launch||camera!=(launch?field.OverviewCamera:player.view))return;
            lastFrame=frame;view=camera;sampledRay=false;
            if(launch)launchFrames++;
            float allowed=Mathf.Max(3f,60f*Time.deltaTime);
            jumpDistance2=allowed*allowed;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            for(int k=0;k<player.rivals.Length;k++){
                int i=(frame+k)%player.rivals.Length;
                Patrol(ref roster[i],i,player.rivals[i]);
            }
            for(int i=0;i<player.attendants.Length;i++)
                Patrol(ref attendants[i],roster.Length+i,player.attendants[i]);
            if(!avatar)avatar=player.GetComponent<ValleyNajin>();
            bool outside=!spectator&&avatar&&(avatar.ExternalBodyFrame||avatar.ThirdPersonView||player.BicycleFall);
            if(frames>0&&external!=outside)viewChanges++;
            external=outside;
            if(outside)InspectPlayer();
            else ResetSight(ref hero);
            if(++frames%240==0)Summary(false);
        }

        // A roster removal bypasses renderer checks entirely. A new life,
        // a fall and an ordinary camera pan are separate events. Treat an
        // abrupt departure as a review hint, never as proof of a failed draw.
        void Departure(ref Observed entry,int slot,bool moved,Vector3 next){
            if(slot>=roster.Length||!player.BattleLive||player.InRange||!InView(entry.previous,false))return;
            var oldRoot=entry.actor?entry.actor.transform:null;
            if(!Sight(entry.previous,oldRoot))return;
            if(moved)jumps++;else liveDrops++;
            RequestShot(false,slot);
            if(reports++<24)Debug.LogWarning($"BODY DEPART frame={lastFrame} slot={slot} moved={moved} from={entry.previous:F3} to={next:F3} eye={view.transform.position:F3}");
        }

        void Patrol(ref Observed entry,int slot,ValleyCharacterDemo actor){
            bool prior=entry.seen&&entry.prior>0&&entry.prior==lastFrame-1&&!entry.dead&&!entry.falling&&!entry.lost;
            if(!actor||!actor.WatchJoint){
                if(prior)Departure(ref entry,slot,false,Vector3.zero);
                if(entry.seen){entry.actor=null;ResetSight(ref entry);}
                return;
            }
            if(entry.actor!=actor){
                if(prior)Departure(ref entry,slot,false,actor.WatchJoint.position);
                prior=false;
                if(entry.seen)respawns++;
                entry=new Observed{actor=actor,seen=true};
            }
            bool fallen=actor.Fallen,dead=actor.Health<=0;
            if(entry.dead&&!dead)respawns++;
            else if(entry.falling&&!fallen&&!dead)returned++;
            entry.dead=dead;entry.falling=fallen;
            if(actor.RestoredBodyParts!=entry.repairs){
                repairs+=actor.RestoredBodyParts-entry.repairs;
                entry.repairs=actor.RestoredBodyParts;
                if(reports++<24)Debug.LogWarning($"BODY RESTORED frame={lastFrame} slot={slot} parts={entry.repairs}");
            }
            var joint=actor.WatchJoint.position;
            if(prior&&!dead&&!fallen&&(joint-entry.previous).sqrMagnitude>jumpDistance2)
                Departure(ref entry,slot,true,joint);
            entry.previous=joint;
            if(!InView(joint)||dead&&!fallen){ResetSight(ref entry);return;}
            if(dead)corpses++;
            if(fallen)falls++;
            entry.torso=actor.WatchTorso();
            entry.mask=actor.WatchMask;
            Inspect(ref entry,slot,joint,actor.transform,actor.FieldGun,actor.WatchHead);
        }

        void InspectPlayer(){
            var rag=player.BicycleFall;
            Transform root=rag?rag.transform:avatar.FieldBody;
            if(!root)return;
            if(heroRoot!=root||heroRole!=FieldUniform.Role){
                if(heroRoot&&heroRoot!=root&&!rag)returned++;
                heroRoot=root;heroRole=FieldUniform.Role;hero=default;
            }
            Vector3 joint;
            if(rag){
                if(!rag.Hips||!rag.Head)return;
                joint=Vector3.Lerp(rag.Hips.position,rag.Head.position,.55f);
                // The physical copy is separate from the deliberately hidden
                // walking rig. Resolve the worn tunic once when it takes over.
                if(!hero.torso){
                    foreach(var part in root.GetComponentsInChildren<Renderer>(true)){
                        if(heroRole==FieldRole.Najin?part.name=="Najin shirt":
                            part.transform.parent&&part.transform.parent.name=="Patrol uniform"&&
                            (part.name.StartsWith("ValleyMesh-0-",StringComparison.Ordinal)||
                             part.name.StartsWith("ValleyMesh-1-",StringComparison.Ordinal))){
                            hero.torso=part;break;
                        }
                    }
                }
            }else{
                var bones=avatar.LabJoints;
                if(bones==null||bones.Length<3||!bones[1]||!bones[2])return;
                joint=bones[1].position;
                if(!hero.torso||!hero.torso.transform.IsChildOf(root)){
                    var garment=heroRole==FieldRole.Najin?root.Find("Najin shirt"):bones[1].Find("Patrol uniform");
                    hero.torso=garment?garment.GetComponentInChildren<Renderer>(true):null;
                    var head=heroRole==FieldRole.Najin?root.Find("Najin head"):bones[2].Find("Patrol uniform");
                    hero.mask=head?head.GetComponentInChildren<Renderer>(true):null;
                }
            }
            if(!InView(joint)){ResetSight(ref hero);return;}
            if(rag)falls++;
            if(player.Health<=0)corpses++;
            players++;
            Inspect(ref hero,-1,joint,root,null,rag?null:avatar.LabJoints[2]);
        }

        static void ResetSight(ref Observed entry){
            entry.suspect=entry.prior=0;
            entry.lost=false;
        }
        bool InView(Vector3 world,bool count=true){
            var p=view.WorldToViewportPoint(world);
            if(p.z<=Mathf.Max(.35f,view.nearClipPlane)||p.x<=.035f||p.x>=.965f||p.y<=.035f||p.y>=.965f){
                if(count)outOfFrame++;
                return false;
            }
            float range=(world-view.transform.position).sqrMagnitude;
            if(p.z>=view.farClipPlane||range>=48*48){if(count)distant++;return false;}
            if(!count)return true;
            if(range<100)close++;else if(range<225)middle++;else far++;
            return true;
        }

        bool Sight(Vector3 target,Transform root){
            Vector3 start=view.transform.position,delta=target-start;
            int n=Physics.RaycastNonAlloc(start,delta.normalized,sights,delta.magnitude,view.cullingMask,QueryTriggerInteraction.Ignore);
            if(n==sights.Length){ambiguous++;return false;}
            for(int i=0;i<n;i++){
                var t=sights[i].collider.transform;
                if(root&&t.IsChildOf(root)||t.IsChildOf(player.transform)||avatar&&avatar.FieldBody&&t.IsChildOf(avatar.FieldBody))continue;
                occluded++;return false;
            }
            clear++;return true;
        }

        bool Hidden(Renderer r)=>!r||!r.enabled||!r.gameObject.activeInHierarchy||r.forceRenderingOff||
            r.shadowCastingMode==ShadowCastingMode.ShadowsOnly||(view.cullingMask&(1<<r.gameObject.layer))==0;

        void Inspect(ref Observed entry,int slot,Vector3 joint,Transform root,Transform gun,Transform head){
            samples++;
            bool gear=gun&&gun.gameObject.activeInHierarchy;
            if(gear)guns++;
            var r=entry.torso;
            bool hidden=Hidden(r);
            bool outside=!hidden&&(!GeometryUtility.TestPlanesAABB(planes,r.bounds)||r.bounds.size.sqrMagnitude<.000001f);
            // Check a missing head separately. A seated passenger can have
            // a clear view to the body and an obstructed view to the mask.
            bool missingHead=!hidden&&!outside&&head&&Hidden(entry.mask)&&InView(head.position,false);
            if(missingHead){r=entry.mask;hidden=true;joint=head.position;}
            if(entry.prior!=lastFrame-1)ResetSight(ref entry);
            entry.prior=lastFrame;
            if(hidden||outside){
                // Cover, other bodies and ambiguous casts are not evidence
                // of a missing draw. Take a ray before counting the episode.
                if(!Sight(joint,root)){ResetSight(ref entry);return;}
                if(hidden)inactive++;else culled++;
                if(missingHead)headLosses++;
                if(!entry.lost)entry.suspect=0;
                entry.suspect++;
                if(!entry.lost){
                    entry.lost=true;episodes++;
                    RequestShot(true,slot);
                    if(gear)lostGear++;
                    if(reports++<24)Debug.LogWarning($"BODY LOST frame={lastFrame} slot={slot} root={root.name} active={root.gameObject.activeInHierarchy} part={(r?r.name:"missing")} forced={r&&r.forceRenderingOff} allowed={r&&r.enabled} outside={outside} head={missingHead} gearActive={gear} joint={joint:F3} eye={view.transform.position:F3} clearRay=True");
                }
                return;
            }
            if(entry.lost){
                entry.lost=false;recovered++;
                if(entry.suspect==1)oneFrame++;
                entry.suspect=0;
            }
            // A positive isVisible can come from another camera or a shadow.
            // Sample one ordinary line of sight per frame. Additional casts
            // are reserved for suspects, starting on the very first frame.
            if(r.isVisible){
                entry.suspect=0;
                if(!sampledRay){sampledRay=true;Sight(joint,root);}
                return;
            }
            if(entry.suspect++%12!=0||!Sight(joint,root))return;
            unseen++;
            RequestShot(false,slot);
            if(reports++<24)Debug.LogWarning($"BODY CHECK frame={lastFrame} slot={slot} part={r.name} centre={r.bounds.center:F3} eye={view.transform.position:F3} gearActive={gear}");
        }
    }
}
