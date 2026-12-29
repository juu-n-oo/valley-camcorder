using UnityEngine;
namespace ValleyCamcorder
{
    public sealed partial class ValleyAudio
    {
        internal System.Collections.IEnumerator StressRun(ValleyPlayer p,ValleyMixTap tap,string path){
            // Live, through MapInteractions and the normal player Alert tick.
            p.rideTest=true;
            var stage=p.StrategicView;
            bool legal=stage&&stage.Solo&&p.world.Map.Walkable(p.transform.position)&&
                !stage.Restricted(p.transform.position,true)&&!stage.Restricted(p.transform.position,false);
            Debug.Log($"STRESS start={p.transform.position} permitted={legal}");
            if(!legal){Debug.LogError("STRESS neutral drop in protected area");Application.Quit(1);yield break;}
            var rig=p.GetComponent<ValleyNajin>();
            for(int i=0;i<180&&!ReadyForVoice(p);i++)yield return null;
            yield return new WaitForSecondsRealtime(.47f);
            ClearCloseCalls();
            int count=playedGesture;
            bool live=ReadyForVoice(p)&&FieldUniform.Role==FieldRole.Najin;
            tap.StartTap(35);
            Debug.Log($"STRESS active={live} gameplay={p.BattleLive} stage={p.Staging} ear={Ear} body={p.GameCentre}");
            yield return new WaitForSecondsRealtime(.5f);
            var forward=p.view.transform.forward;
            var side=p.view.transform.right;
            bool Fly(bool rocket){
                var eye=rig.Joints[2].position;
                return p.NearPass(eye+side*.52f-forward*3,forward*6,1,rocket);
            }
            // A blast beyond the perimeter cannot start a cue.
            Escaped(p,p.GameCentre+side*34,5);
            live&=intensity==0;
            for(int i=0;i<4;i++){
                double deadline=AudioSettings.dspTime+6;
                while(AudioSettings.dspTime<mine[0].gestureAfter+.03&&AudioSettings.dspTime<deadline)yield return null;
                int prior=playedGesture;
                if(i==0){
                    live&=Fly(false);
                    for(int j=0;j<5;j++)Fly(false);
                }else if(i==1||i==3){
                    var burst=p.GameCentre+forward*5.18f+Vector3.up*.74f+side*(i==1?1:-1);
                    p.Facilities.FlagCaseBlast(burst,5,15,6);
                }else live&=Fly(true);
                var wish=i==0?Occasion.Flinch:i==3?Occasion.Spent:Occasion.CloseBlast;
                var cueTime=tap.Seconds;
                deadline=AudioSettings.dspTime+2.65;
                while(playedGesture==prior&&AudioSettings.dspTime<deadline)yield return null;
                // The recorded cue is the one actually selected by Act.
                bool matched=playedGesture==prior+1&&lastSelfOccasion==wish&&lastSelfRole==0;
                live&=matched;
                Debug.Log($"STRESS event={i} start={cueTime:F3} spoke={tap.Seconds:F3} hp={p.Health} strain={strain:F2} cue={lastSelfOccasion} expected={wish} matched={matched} played={playedGesture-prior}");
                yield return new WaitForSecondsRealtime(.77f);
            }
            yield return new WaitForSecondsRealtime(1.43f);
            live&=playedGesture-count==4&&tap.HasSignal()&&p.Health>0&&!p.CombatBoundary.Active;
            tap.Flush(System.IO.Path.Combine(path,"NajinEscape.wav"));
            Debug.Log($"STRESS played={playedGesture-count} alive={p.Health} pass={live}");
            Debug.Log($"STRESS end={p.transform.position} boundary={p.CombatBoundary.Elapsed}");
            Destroy(tap);Application.Quit(live?0:1);
        }
        internal System.Collections.IEnumerator ListenRoles(ValleyMixTap probe,string path){
            bool pass=true;
            for(int role=0;role<3;role++){
                var here=Ear;
                var bank=takes[role];
                float tempo=Time.timeScale;
                int mask=0;
                bool valid=tempo>.1f;
                probe.StartTap(17);
                yield return new WaitForSecondsRealtime(.37f);
                for(int k=0;k<8;k++){
                    bool hot=k>=6;
                    int before=words;
                    int line=k<4?17:31;
                    ReadCue(here,null,line,hot,role);
                    intensity=0; // audition isolated takes independently of the incident run
                    var n=mostRecent[role]-1;
                    if(n<0||n>7||!bank[n]){
                        Debug.LogError($"READING missing {role} note {k}");valid=false;break;
                    }
                    valid&=words==before+1&&(mask&(1<<n))==0&&bank[n].loadState==AudioDataLoadState.Loaded;
                    mask|=1<<n;
                    if(k is 1 or 6){
                        ReadCue(here,null,line,hot,role);
                        valid&=before+1==words;
                    }
                    Debug.Log($"READING role={role} take={n} clip={bank[n].name} at={probe.Seconds:F2} len={bank[n].length:F3} ok={valid}");
                    double next=k==6?mine[role].nextCry:mine[role].until;
                    while(AudioSettings.dspTime<next+.118)yield return null;
                }
                int prior=words;
                ReadCue(Ear+30*Vector3.right,null,32,true,role);
                valid&=words==prior&&mask==255&&probe.HasSignal();
                probe.Flush(System.IO.Path.Combine(path,((FieldRole)role)+"Cast.wav"));
                Debug.Log($"CAST role={role} mask={mask:X2} seconds={probe.Seconds:F2} pass={valid}");
                pass&=valid;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--acting")>=0){
                for(int role=0;role<3;role++){
                    int mask=0,prior=playedGesture;
                    probe.StartTap(32);
                    yield return new WaitForSecondsRealtime(.275f);
                    for(int n=0;n<8;n++){
                        var type=(Occasion)(n%4);
                        // Only advance the repeat guard between isolated takes.
                        // Keep the actual voice and mixer clocks running.
                        mine[role].gestureAfter=0;
                        var at=Ear;
                        bool culled=!Say(at+Vector3.right*29,null,type,role,1);
                        bool began=Say(at,null,type,role,n<4?1:.84f);
                        bool noDouble=!Say(at,null,type,role,1);
                        int id=(int)type*2+((mine[role].even&(1<<(int)type))==0?0:1);
                        bool valid=began&&culled&&noDouble&&acting[role][id]&&(mask&(1<<id))==0;
                        pass&=valid;if(began)mask|=1<<id;
                        Debug.Log($"ACT sample={(FieldRole)role} cue={type} at={probe.Seconds:F2} index={id} pass={valid}");
                        while(AudioSettings.dspTime<mine[role].until+.128)yield return null;
                    }
                    bool level=probe.HasSignal()&&mask==255&&playedGesture-prior==8;
                    probe.Flush(System.IO.Path.Combine(path,((FieldRole)role)+"Act.wav"));
                    Debug.Log($"ACT RESULT role={role} mask={mask:X2} pass={level}");pass&=level;
                }
            }
            Destroy(probe);Application.Quit(pass?0:1);
        }
    }
}
