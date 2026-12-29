using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        internal bool OccupancyPass{get;private set;}
        BattlePost cadenceSite;
        int cadenceFrame,cadenceTick,cadenceCount;
        double cadenceTime,cadenceWall;
        bool cadenceValid;
        void MarkCadence(){
            cadenceFrame=Time.frameCount;cadenceTick=elapsedTicks;
            cadenceTime=Time.timeAsDouble;cadenceWall=Time.realtimeSinceStartupAsDouble;
        }
        void RecordCadence(int evt){
            double wall=Time.realtimeSinceStartupAsDouble-cadenceWall;
            int ticks=elapsedTicks-cadenceTick;
            bool pass=ticks==10&&evt==(cadenceCount==0?0:cadenceCount==1?4:3);
            cadenceValid&=pass;
            int frames=Time.frameCount-cadenceFrame;
            int target=Application.targetFrameRate;
            Debug.Log(System.FormattableString.Invariant($"MATCH RATE target={target} observed={frames/System.Math.Max(.0001,wall):F2} site={cadenceSite.id} event={evt} ticks={ticks} frames={frames} simulated={ticks*BattleInterval:F3} game={Time.timeAsDouble-cadenceTime:F3} wall={wall:F3} pass={pass}"));
            cadenceCount++;MarkCadence();
        }
        // Synthetic frame intervals exercise the same debt/step arithmetic
        // independently of the actual live NPC and collider test below.
        static bool CadenceAudit(){
            var rules=new BattleRules{capture=1.5f,neutral=1.1f};
            bool valid=true;
            foreach(int hz in new[]{25,30,60,144}){
                var probe=new BattlePost("CHECK",Vector3.zero,5,3);
                double carry=0;
                int events=0,steps=0;
                bool first=true;
                for(int frame=0;frame<hz*5;frame++){
                    carry+=1d/hz;
                    while(carry+1e-8>=BattleInterval){
                        carry-=BattleInterval;
                        probe.present[0]=steps<15?1:0;
                        probe.present[2]=steps>=15?1:0;
                        int result=probe.Step(BattleStep,rules);
                        if(result>=0){
                            first&=events==0?result==0&&steps==14:events==1?result==7&&steps==25:result==6&&steps==40;
                            events++;
                        }
                        steps++;
                    }
                }
                bool ok=events==3&&first&&steps==50&&probe.owner==2;
                Debug.Log($"MATCH CADENCE simulated={hz} ticks={steps} changes={events} owner={probe.owner} pass={ok}");
                valid&=ok;
            }
            return valid;
        }

        // Check both soldiers separately. A clear midpoint alone can still put
        // a tree trunk directly between one of the two actors and the lens.
        bool ShowContest(Vector3 a,Vector3 b){
            var centre=(a+b)*.5f+Vector3.up*.7f;
            var line=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
            if(line.sqrMagnitude<.5f)return false;
            var perpendicular=Vector3.Cross(line,Vector3.up);
            for(int i=0;i<24;i++){
                float yaw=(i%2)*180+((i/2)%3-1)*24;
                var step=Quaternion.Euler(0,yaw,0)*perpendicular;
                var from=centre+step*(i>=12?4.1f:5.7f)+Vector3.up*(i/6%2==0?1.5f:3.7f);
                if(LensInside(from)||BlockedLens(from,a+Vector3.up*.85f)||BlockedLens(from,b+Vector3.up*.85f)||
                    BlockedLens(from,a+Vector3.up*.35f)||BlockedLens(from,b+Vector3.up*.35f))continue;
                var look=Quaternion.LookRotation(centre-from);
                deskPitch=look.eulerAngles.x;deskYaw=look.eulerAngles.y;
                strategic.transform.SetPositionAndRotation(from,look);
                return true;
            }
            return false;
        }
        internal IEnumerator ReviewOccupancy(System.Action<string> save){
            OccupancyPass=false;
            if(!CadenceAudit()||Rules.mode!=BattleKind.Conquest||!MatchLive)yield break;
            int a=-1,b=-1;
            for(int i=1;i<=Rules.Players;i++){
                if(!Alive(i)||!Actor(i).ReviewObserver)continue;
                if(members[i].team==0)a=i;
                if(members[i].team==1)b=i;
            }
            if(a<1||b<1){Debug.LogError("MATCH OCCUPY requires two infantry squads");yield break;}
            BattlePost site=null;
            Vector3 locA=default,locB=default;
            foreach(var p in objectives){
                if(p.owner>=0||p.progress>0||p.disabled||p.locked||!EligiblePost(p,p.point))continue;
                for(int k=0;k<8;k++){
                    var d=Quaternion.Euler(0,k*22.5f,0)*layout.North*1.18f;
                    if(!Survey(p.point-d,out locA)||!Survey(p.point+d,out locB)||
                        !EligiblePost(p,locA)||!EligiblePost(p,locB)||
                        !SafePad(locA,0,true,out _)||!SafePad(locB,1,true,out _))continue;
                    site=p;break;
                }
                if(site!=null)break;
            }
            if(site==null){Debug.LogError("MATCH OCCUPY no dual open pad");yield break;}
            var first=Actor(a).Figure;var second=Actor(b).Figure;
            using var heldA=new FrozenLoadout(Actor(a));
            using var heldB=new FrozenLoadout(Actor(b));
            var p1=first.position;var p2=second.position;
            var stopped=aiStopped;
            var cap=Rules.capture;var neut=Rules.neutral;
            int firstAward=members[a].points;
            int secondAward=members[b].points;
            bool rates=BattleRules.Has("--match-rate");
            int target=Application.targetFrameRate,sync=QualitySettings.vSyncCount;
            float fov=strategic.fieldOfView;
            try{
                aiStopped=true;Rules.capture=Rules.neutral=1;
                DeskCamera(2);
                strategic.fieldOfView=50;
                if(!ShowContest(locA,locB)){Debug.LogError("MATCH OCCUPY both actors not visible");yield break;}
                if(rates){
                    QualitySettings.vSyncCount=0;Application.targetFrameRate=24;
                    yield return new WaitForSecondsRealtime(.55f);
                    cadenceCount=0;cadenceValid=true;cadenceSite=site;
                    MarkCadence();
                }
                first.position=locA;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(1.36f);
                bool claim=site.owner==0&&site.present[0]==1&&site.present[1]==0&&
                    members[a].points-firstAward==Rules.capturePoints;
                second.position=locB;
                Physics.SyncTransforms();
                float level=site.progress;
                yield return new WaitForSeconds(.54f);
                bool tie=site.contested&&site.present[0]==1&&site.present[1]==1&&Mathf.Approximately(site.progress,level);
                yield return new WaitForEndOfFrame();save("03-Contested");
                if(rates){
                    Application.targetFrameRate=72;
                    yield return new WaitForSecondsRealtime(.55f);MarkCadence();
                }
                first.position=p1;
                Physics.SyncTransforms();
                float until=roundTime+1.45f;
                while(roundTime<until&&site.owner==0&&MatchLive)yield return null;
                bool neutral=site.owner<0&&members[b].neutralized==1;
                yield return new WaitForSeconds(1.84f);
                bool retake=site.owner==1&&members[b].captures==1&&members[a].captures==1&&
                    members[b].points-secondAward==Rules.neutralPoints+Rules.capturePoints&&
                    members[a].points-firstAward==Rules.capturePoints;
                OccupancyPass=claim&&tie&&neutral&&retake&&(!rates||cadenceValid&&cadenceCount==3);
                Debug.Log($"MATCH OCCUPY site={site.id} claim={claim} tie={tie} neutral={neutral} retake={retake} awards={members[a].points-firstAward}/{members[b].points-secondAward} pass={OccupancyPass}");
                yield return new WaitForEndOfFrame();save("03-Retaken");
            }finally{
                cadenceSite=null;
                if(rates){
                    Application.targetFrameRate=target;QualitySettings.vSyncCount=sync;
                }
                first.position=p1;second.position=p2;
                Physics.SyncTransforms();
                Rules.capture=cap;Rules.neutral=neut;
                aiStopped=stopped;
                strategic.fieldOfView=fov;
                DeskCamera(0);
            }
        }
    }
}
