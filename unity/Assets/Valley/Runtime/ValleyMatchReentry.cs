using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        // Consumed exactly once by the same V binding as a physical press.
        // The review never changes ThirdPerson or a camera's enabled state.
        internal bool reentryViewPress;
    }

    internal sealed partial class ValleyCharacterDemo
    {
        internal static bool WornMask(Mesh mesh,bool rabbit)=>
            mesh&&(mesh==MaskMesh(rabbit)||mesh==(rabbit?tuckedRabbit:tuckedBear));
    }

    public sealed partial class ValleyTape
    {
        // Only scalars survive the unload. The scene owns every player, body,
        // camera, deployment ticket and review coroutine.
        static int reentryRound,reentryCommand=-1;
        static ValleyBlock.Site reentryMap;
        static BattleKind reentryMode;

        static bool WornSurface(Transform group,Camera lens,int mask=-1){
            if(!group||!group.gameObject.activeInHierarchy)return false;
            foreach(var r in group.GetComponentsInChildren<Renderer>()){
                if(!r.enabled||r.forceRenderingOff||!r.sharedMaterial||
                    r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly||
                    (lens.cullingMask&(1<<r.gameObject.layer))==0)continue;
                Mesh mesh=r is SkinnedMeshRenderer skin?skin.sharedMesh:
                    r.TryGetComponent<MeshFilter>(out var filter)?filter.sharedMesh:null;
                if(!mesh||mesh.vertexCount<3||r.bounds.size.sqrMagnitude<=0)continue;
                if(mask<0||ValleyCharacterDemo.WornMask(mesh,mask==1))return true;
            }
            return false;
        }

        bool ReturnBody(ValleyNajin pose,FieldRole role,bool third){
            var root=pose.FieldBody;
            var joints=pose.LabJoints;
            if(!root||!root.gameObject.activeInHierarchy||joints==null||joints.Length<21||
                !joints[1]||!joints[2]||!Mathf.Approximately(pose.ActorScale,ValleyNajin.ChildScale))return false;
            bool plain=role==FieldRole.Najin;
            var head=plain?root.Find("Najin head"):joints[2].Find("Patrol uniform");
            var shirt=plain?root.Find("Najin shirt"):joints[1].Find("Patrol uniform");
            bool face=WornSurface(head,player.view,plain?-1:role==FieldRole.Rabbit?1:0);
            if(!third)return !face;
            if(!face||!WornSurface(shirt,player.view))return false;
            if(plain)return WornSurface(root.Find("Najin ponytail"),player.view)&&
                WornSurface(root.Find("Najin body"),player.view)&&!root.Find("Patrol arms");
            return WornSurface(root.Find("Patrol arms"),player.view)&&
                WornSurface(joints[7].Find("Patrol uniform"),player.view)&&
                WornSurface(joints[9].Find("Patrol uniform"),player.view)&&
                !WornSurface(root.Find("Najin head"),player.view);
        }

        // --match-review --match-reentry [--match-reentry-all] [--phone-review].
        // Exercise the real board actions, including the mode menu. Never set
        // --mode for this test as it would override that menu at every reload.
        IEnumerator ReviewReentry(string folder){
            int round=reentryRound,command=reentryCommand;
            bool all=BattleRules.Has("--match-reentry-all");
            bool photos=!BattleRules.Has("--match-no-images");
            bool withPhone=BattleRules.Has("--phone-review");
            int total=all?10:4;
            int index=Mathf.Max(0,round-1),column=index%3,row=index/3;
            // The first three returns use three different roles and entries.
            // Over nine returns, every role tries every entry and board action.
            var role=(FieldRole)((column+row+(BattleRules.Has("--bear")?1:BattleRules.Has("--rabbit")?2:0))%3);
            string kit=((column+2*row)%3) switch {
                0=>"foot",1=>BattleRules.Has("--match-reentry-scout")?"scout":"car",_=>"bike"
            };
            if(ValleyBlock.TrackOnly&&kit is "scout" or "bike")kit="car";
            string label=$"Return-{round:00}-{role}-{kit}";
            var endFrame=new WaitForEndOfFrame();
            void Save(string marker){SaveIndexFrame(folder,label+"-"+marker,null,null);}
            void Fail(string reason){
                Debug.LogError($"MATCH REENTRY FAIL round={round} cmd={command} map={MatchMapName} role={role} kit={kit} reason={reason}");
                Application.Quit(1);
            }
            if(BattleRules.Has("--mode")||BattleRules.Has("--match-natural")){
                Fail("omit --mode and --match-natural for menu selection");yield break;
            }
            if(round>0&&ValleyBlock.Selected!=reentryMap){Fail("unexpected map");yield break;}
            var views=player.GetComponents<ValleyYunmi>();
            var rigs=player.GetComponents<ValleyNajin>();
            if(views.Length!=1||rigs.Length!=1||!views[0].isActiveAndEnabled||!rigs[0].isActiveAndEnabled||
                !rigs[0].FieldBody||views[0].DeformationJoints!=rigs[0].LabJoints){
                Fail($"avatar views={views.Length} bodies={rigs.Length}");yield break;
            }
            var view=views[0];var rig=rigs[0];
            if(command<0||command==3){
                if(command==3&&page!=Page.Match){Fail("mode menu "+page);yield break;}
                if(command<0)Open(Page.Match);
                reentryMode=command==3&&reentryMode==BattleKind.Conquest?BattleKind.TotalWar:BattleKind.Conquest;
                SelectMatchMode(reentryMode);
                if(photos&&command==3){yield return endFrame;Save("Menu");}
                Open(Page.Battle);
                player.StartValley(false);
            }
            yield return null;
            var field=player.StrategicView;
            if(!field||!field.Managed||!field.Active||field.Rules.mode!=reentryMode||
                ValleyCitadel.Live!=ValleyBlock.Citadel||ValleyQuarter.Live!=ValleyBlock.Active){Fail("setup or mode");yield break;}
            field.PickRole(role);
            string home=BattleRules.Has("--north-east")?"NE HQ":"SW HQ";
            if(!field.SelectDeployment(home,kit)){Fail("deployment rejected");yield break;}
            float limit=Time.realtimeSinceStartup+85;
            bool chase=false;
            while(field.Active&&Time.realtimeSinceStartup<limit){
                chase|=field.Riding;
                yield return null;
            }
            bool Live()=>field.FreshMatch&&!field.Active&&player.PlaybackStarted&&player.Health>0&&
                !player.Rewinding&&!player.BicycleFall&&field.StartRole==role&&FieldUniform.Role==role&&
                field.StartKit==kit&&field.ReviewIssued(kit)&&(kit!="foot"||!player.Car&&!player.Bicycle);
            if(!Live()||chase!=(kit!="foot")){
                Fail($"handoff active={field.Active} chase={chase} state={field.State} hp={player.Health}");yield break;
            }
            bool phone=player.PhoneActive;
            if(phone!=(withPhone&&kit=="foot")){Fail($"phone opened={phone}");yield break;}
            if(phone&&photos){yield return endFrame;Save("Phone");}
            limit=Time.realtimeSinceStartup+55;
            bool Pending()=>player.PhoneActive||player.Bicycle&&!player.Bicycle.Ready||
                player.Car&&(player.Car.Scout?player.Car.localSeat==null||!player.Car.localSeat.Settled:!player.Car.Ready);
            while(Pending()&&Time.realtimeSinceStartup<limit)yield return null;
            if(!Live()||Pending()){Fail("handoff did not settle");yield break;}
            bool start=view.ThirdPerson;
            Vector3 first=default,third=default;
            for(int step=0;step<3;step++){
                bool outside=step==1?!start:start;
                if(step>0)player.reentryViewPress=true;
                // Sample the solved pose after LateUpdate, never a raw button flag.
                yield return null;
                yield return null;
                // Update restores the local eye before the rig places the
                // external camera in LateUpdate. Also wait when no PNG is saved.
                yield return endFrame;
                var eye=player.transform.InverseTransformPoint(player.view.transform.position);
                if(outside)third=eye;else first=eye;
                bool body=ReturnBody(rig,role,outside);
                bool pass=Live()&&!player.reentryViewPress&&view.ThirdPerson==outside&&
                    rig.ExternalBodyFrame==outside&&body;
                Debug.Log($"MATCH REENTRY VIEW round={round} step={step} cmd={command} map={MatchMapName} mode={reentryMode} role={role} kit={kit} v={view.ThirdPerson} body={body} outside={rig.ExternalBodyFrame} eye={eye:F3} hp={player.Health} pass={pass}");
                if(photos&&(step<2||!pass))Save(step+"-"+(outside?"Third":"First"));
                if(!pass){Fail("camera or appearance");yield break;}
            }
            float move=Vector3.Distance(first,third);
            if(!(move>.1f)){Fail("viewpoint unchanged");yield break;}
            // Keep watching the live game after the controls were handed back.
            float startTime=field.MatchTime;
            limit=Time.realtimeSinceStartup+15;
            while(field.MatchTime<startTime+1.1f&&Time.realtimeSinceStartup<limit){
                if(!Live()||view.ThirdPerson!=start||!view.isActiveAndEnabled||!rig.isActiveAndEnabled){Fail("lost control after return");yield break;}
                yield return null;
            }
            if(!Live()||field.MatchTime<startTime+1.1f){Fail("stopped field clock");yield break;}
            if(!field.CheckChorus(ValleyCitadel.Live,"return-"+round)){Fail("map ambience");yield break;}
            Debug.Log($"MATCH REENTRY HANDOFF round={round} cmd={command} live={field.MatchTime:F1} eyeDelta={move:F2} phone={phone} chase={chase} pass=True");
            // Shorten only the remaining clock. Cinematic, scoreboard and
            // SceneManager reload still run via their normal lifecycle.
            field.ReviewEnd("clock");
            limit=Time.realtimeSinceStartup+60+field.Rules.movieSeconds*5;
            while(field.State!=BattlePhase.Scoreboard&&Time.realtimeSinceStartup<limit)yield return null;
            if(field.State!=BattlePhase.Scoreboard){Fail("missing scoreboard");yield break;}
            if(round+1>=total){
                Debug.Log($"MATCH REENTRY PASS rounds={total} toggles={2*total} reloads={total-1}");
                Application.Quit(0);yield break;
            }
            reentryCommand=(round%3) switch {0=>1,1=>3,_=>2};
            reentryMap=reentryCommand==2?ValleyBlock.Following:ValleyBlock.Selected;
            reentryRound++;
            field.DispatchBoard(reentryCommand);
        }
    }
}
