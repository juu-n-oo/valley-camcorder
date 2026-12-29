using System.Collections;
using UnityEngine;
namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // Only the two participants are posed by the QA harness. Cart transforms,
        // pathfinding, timer, score, and rollback all remain game-owned.
        bool PlaceEscortProbe(Transform actor,Vector3 centre,Vector3 bearing,bool defender){
            var flank=Vector3.Cross(Vector3.up,bearing);
            if(defender)flank=-flank;
            for(int i=0;i<7;i++){
                var wish=centre+Quaternion.Euler(0,((i+1)/2)*(i%2==0?1:-1)*21,0)*flank*1.95f;
                if(!Survey(wish,out var ground)||Mathf.Abs(ground.y-centre.y)>1.2f||
                   player.world.Map.RiverAbove(ground+Vector3.up*.12f)||
                   ClosedToControl(centre+Vector3.up*.72f,ground+Vector3.up*.8f))continue;
                actor.position=ground;return true;
            }
            return false;
        }
        IEnumerator CheckConvoy(BattleObject token,int slot,bool valid,System.Action<string> save){
            int rival=-1;
            for(int i=1;i<=Rules.Players;i++)
                if(Alive(i)&&members[i].team==1&&Actor(i).ReviewObserver){rival=i;break;}
            if(rival<1){Debug.LogError("MATCH CART no defender");yield break;}
            var ally=Actor(slot).Figure;var enemy=Actor(rival).Figure;
            using var rivalHeld=new FrozenLoadout(Actor(rival));
            var enemyStart=enemy.position;
            float backoff=Rules.sectorBackoff;
            var absent=new bool[members.Length];
            int.TryParse(BattleRules.Param("--match-corner"),out int requested);
            if(requested<0||requested>=escortRoute.Length-1){Debug.LogError("MATCH CART invalid corner "+requested);yield break;}
            float timeout=Time.realtimeSinceStartup+Mathf.Max(55,requested*55);
            bool run=false,stop=false,withdraw=false,clamped=false,clear=false;
            var origin=token.position;
            try{
                // Isolate these two participants in the controlled fixture, or
                // soldiers still at HQ would push the returning cart forward.
                for(int i=0;i<members.Length;i++){
                    absent[i]=members[i].removed;
                    if(i!=slot&&i!=rival)members[i].removed=true;
                }
                Debug.Log($"MATCH CART fixture escort={slot} defender={rival} others=off requested={requested}");
                int last=checkpoint;
                float nextPose=0;
                while(MatchLive&&!escortComplete&&Time.realtimeSinceStartup<timeout){
                    var segment=escortRoute[escortGoal]-lane.start;segment.y=0;
                    var current=token.position;
                    if(roundTime>=nextPose){
                        nextPose=roundTime+.21f;
                        if(!PlaceEscortProbe(ally,current,segment.normalized,false))break;
                        Physics.SyncTransforms();
                        LookAtObjective(current+Vector3.up*.72f,6);
                    }
                    if(checkpoint!=last){
                        last=checkpoint;
                        yield return new WaitForEndOfFrame();save("03-Turn-"+last);
                    }
                    if(checkpoint>=requested&&(current-lane.start).sqrMagnitude>=16&&
                        (current-origin).sqrMagnitude>=100){
                        clear=true;
                        for(int i=0;i<=Rules.Players;i++)if(i!=slot&&Alive(i)&&
                            (Where(i)-current).sqrMagnitude<121){clear=false;break;}
                        if(clear){run=escortDistance>lane.secured&&escortActive;break;}
                    }
                    yield return null;
                }
                if(!run||!clear){Debug.LogError($"MATCH CART travel failed requested={requested} checkpoint={checkpoint} reached={token.position} trial={lane.attempts} clear={clear}");yield break;}
                var then=token.position;
                var forward=(escortRoute[escortGoal]-then).normalized;
                if(!PlaceEscortProbe(enemy,then,forward,true))yield break;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.62f);
                stop=cartContested&&(token.position-then).sqrMagnitude<.0001f;
                yield return new WaitForEndOfFrame();save("03-CartHeld");
                enemy.position=enemyStart;
                // Withdraw across a flank, away from both the return path and the defender.
                bool parked=false;
                var lateral=Vector3.Cross(Vector3.up,forward).normalized;
                for(int n=0;n<16;n++){
                    Vector3 p=then+lateral*(n%2==0?1:-1)*(13+n/2);
                    if(!Survey(p,out var pad)||GroundGap(pad,enemyStart)<2||
                        GroundGap(pad,lane.start)<11||GroundGap(pad,then)<11||
                        player.world.Map.RiverAbove(pad+Vector3.up*.12f))continue;
                    ally.position=pad;parked=true;break;
                }
                if(!parked){Debug.LogError("MATCH CART no withdrawal pad");yield break;}
                Physics.SyncTransforms();
                Rules.sectorBackoff=.5f;
                int secured=checkpoint;
                float debtBefore=escortDistance;
                float until=roundTime+Mathf.Min(32,GroundGap(token.position,lane.start)*2+5);
                clamped=true;
                while(MatchLive&&roundTime<until){
                    if(checkpoint!=secured||escortDistance<lane.secured-.01f){clamped=false;break;}
                    if(GroundGap(token.position,lane.start)<.15f)break;
                    yield return null;
                }
                withdraw=escortDistance<debtBefore-.15f&&!escortActive;
                clamped&=GroundGap(token.position,lane.start)<.15f;
                LookAtObjective(token.position+Vector3.up*.55f,4.3f);
                yield return new WaitForEndOfFrame();save("03-CartReturn");
                int rolling=0;
                foreach(var wheel in wheels)if(wheel!=null&&wheel.hub&&wheel.hub.childCount==3&&
                    float.IsFinite(wheel.spin)&&Mathf.Abs(wheel.y)<=.0461f)rolling++;
                Debug.Log($"MATCH WHEELS rolling={rolling} travel={lane.rotationDistance:F2} maxDeflection={lane.maxSpring:F3} residual={lane.residual:F3}");
                TokenPass=valid&&run&&stop&&withdraw&&clamped&&lane.peak<=.401f&&rolling==4&&lane.rotationDistance>10;
            }finally{
                for(int i=0;i<members.Length;i++)members[i].removed=absent[i];
                enemy.position=enemyStart;Rules.sectorBackoff=backoff;
                Debug.Log($"MATCH TOKEN cart={TokenPass} run={run} contested={stop} withdraw={withdraw} secured={clamped} checkpoint={checkpoint} active={escortActive} progress={escortDistance:F2} peak={lane.peak:F3} paths={lane.attempts} detours={lane.turns} retraced={lane.backSteps} reroutes={lane.reroutes} blockedEdges={lane.blockedEdges}");
            }
        }
    }
}
