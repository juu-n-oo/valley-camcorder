using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal bool OwnsRemote=>squadSlot%6==1&&patrolEagle!=null&&!patrolBike&&!armor&&!Fallen&&Health>0;
        internal ValleyThrown ReviewRemoteLaunch(){
            if(!OwnsRemote)return null;
            var chest=(joints[6].position+joints[12].position)*.5f;
            var origin=chest;
            var d=Vector3.ProjectOnPlane(body.forward,Vector3.up).normalized;
            for(int k=0;k<12;k++){
                var candidate=Quaternion.Euler(0,30*k,0)*d;
                if(Physics.SphereCast(chest,.1f,candidate,out _,12,guide.interactionMask,QueryTriggerInteraction.Ignore))continue;
                d=candidate;break;
            }
            body.rotation=Quaternion.LookRotation(d,Vector3.up);
            nextThrow=0;
            for(int i=0;i<42;i++)ThrowPose(1f/60,origin,body.rotation,origin+d*14,true);
            return explosives!=null&&explosives.Active>0?explosives.Charge(0):null;
        }
    }
    public sealed partial class ValleyStrategicView {
        internal bool ReviewRemotePass{get;private set;}
        internal IEnumerator ReviewRemote(){
            ReviewRemotePass=false;
            int slot=-1;
            for(int k=1;k<=Rules.Players;k++)if(Actor(k)&&Actor(k).OwnsRemote){slot=k;break;}
            if(slot<0){Debug.LogError("MATCH REMOTE no deployed bread operator");yield break;}
            var actor=Actor(slot);
            var charge=actor.ReviewRemoteLaunch();
            if(!charge||!charge.OwnedCharge(player,actor)||charge.OwnedCharge(player,null)){
                Debug.LogError("MATCH REMOTE launch not released to roster");yield break;
            }
            int life=members[slot].deployments;
            actor.BilliardHit(actor.Position,Vector3.zero);
            yield return null;
            if(!charge||!charge.Waiting||actor.Health>0){Debug.LogError("MATCH REMOTE lost on death");yield break;}
            float until=Time.realtimeSinceStartup+38;
            while(members[slot].deployments<=life&&Time.realtimeSinceStartup<until)yield return null;
            var next=Actor(slot);
            bool rebound=next&&next!=actor&&members[slot].deployments==life+1&&charge&&charge.Waiting&&charge.OwnedCharge(player,next);
            if(!rebound){Debug.LogError($"MATCH REMOTE no handover slot={slot} life={members[slot].deployments}");yield break;}
            Debug.Log($"MATCH REMOTE after death slot={slot} at={charge.transform.position} fresh={next.Position}");
            until=Time.realtimeSinceStartup+13;
            bool observed=false;
            while(charge&&Time.realtimeSinceStartup<until){
                if(!charge.Waiting&&!charge.ShotFuse)observed=true;
                yield return null;
            }
            ReviewRemotePass=!charge&&next&&next.RemoteSignals>0&&rebound;
            Debug.Log($"MATCH REMOTE result={ReviewRemotePass} delayed={observed} released={!charge} signals={(next?next.RemoteSignals:0)}");
        }
    }

    public sealed partial class ValleyTape {
        static int auditRound;
        static bool auditPassed;
        static int boardCommand=-1;
        static ValleyBlock.Site nextTheatre;
        static string expectedBase,expectedKit;
        static HouseKit expectedVehicle;
        static bool SameVehicle(HouseKit a,HouseKit b){
            if(a==null||b==null)return a==b;
            if(a.hull!=b.hull||a.scout!=b.scout||a.tracks!=b.tracks||a.main!=b.main||
                a.flameScout!=b.flameScout||a.paint.Count!=b.paint.Count)return false;
            foreach(var p in a.paint)if(!b.paint.TryGetValue(p.Key,out var tint)||tint!=p.Value)return false;
            return true;
        }
        static FieldRole expectedRole;
        internal void ContinueReview(bool ok){
            bool boardFlow=BattleRules.Has("--match-board-flow");
            if(!int.TryParse(BattleRules.Param("--match-replay"),out int repeats))repeats=boardFlow?3:0;
            auditPassed=auditRound==0?ok:auditPassed&&ok;
            Debug.Log($"MATCH REPLAY round={auditRound} ok={auditPassed}");
            if(!ok||auditRound>=Mathf.Clamp(repeats,0,8)){
                Application.Quit(auditPassed?0:1);return;
            }
            boardCommand=boardFlow?auditRound%6:-1;
            auditRound++;
            if(boardFlow){
                var field=player.StrategicView;
                expectedBase=field.StartHome??field.Home;expectedKit=field.StartKit;expectedRole=field.StartRole;
                expectedVehicle=field.StartVehicle;
                nextTheatre=boardCommand==2?ValleyBlock.Following:ValleyBlock.Selected;
                Debug.Log($"MATCH COMMAND index={boardCommand} from={MatchMapName} role={expectedRole} kit={expectedKit} base={expectedBase}");
                field.DispatchBoard(boardCommand);
                return;
            }
            Time.timeScale=1;AudioListener.pause=false;
            var scene=SceneManager.GetActiveScene();
            SceneManager.LoadSceneAsync(scene.buildIndex,LoadSceneMode.Single);
        }
    }
}
