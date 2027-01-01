using UnityEngine;
using System.Collections;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        IEnumerator WatchFleet(string kind){
            // Use a passive spectator. Only the explicit crew relief test causes a casualty.
            var audit=new NaturalAudit(this,0,true);
            float next=0;
            bool both=false,pier=false,crossing=false,busy=false,full=false;
            int peak=0,flown=0,relieved=-1,landings=0,shots=0,launched=0;
            float minSpace=1000;
            Airship first=null;
            float limit=kind=="ten"?28:kind=="relief"?45:ValleyBlock.Active?170:94;
            while(!MatchEnded&&roundTime<limit){
                audit.Frame();
                bool trace=roundTime>=next;
                if(trace)next=roundTime+8;
                if(Flying(0)!=null&&Flying(1)!=null)both=true;
                int total=0,salvo=0,sent=0;
                Airship image=null;
                string label=null;
                foreach(var s in ships){
                    if(s.gone)continue;
                    int n=s.Occupants;
                    peak=Mathf.Max(peak,n);
                    if(s.Manned&&s.pilot>0&&s.age>9&&Mathf.Abs(s.speed)>2)flown|=1<<s.team;
                    if(trace)Debug.Log($"AIR TRACK {s.Code} team={s.team} t={roundTime:F1} seats={n} helm={s.pilot} goal={s.address}/{s.floor} at={s.At:F1} delta={s.berth-s.At:F2} v={s.velocity:F1} q={s.Yaw:F1} phase={s.mission} waiting={s.admit} ashore={s.arrivals} shots={s.teamShots}");
                    if(first==null&&s.pilot>0&&s.Manned&&n>1&&s.age>4)first=s;
                    if(n==Airship.Capacity&&!full){
                        full=true;
                        VerifyAir(!s.DeckSpace(-2)&&!s.Reserve(0,out _),"capacity",$"n={n}");
                        image=s;label="Ten";
                    }
                    if(s.approachReady&&!pier){
                        pier=true;image=s;label="Moor";
                    }
                    foreach(var r in crew){
                        if(r==null||r.ship!=s)continue;
                        if(r.mode==AirRider.Move.Vault&&!crossing){
                            crossing=true;image=s;label="Exit";
                        }
                        if(trace&&(s.approachReady||r.relieving||s.pilot==r.index&&!s.Manned))
                            Debug.Log($"AIR ONBOARD k={r.index} at={r.local:F2} state={r.mode} wait={r.since:F2} obstacle={r.blocked:F2} status={r.crossing}");
                        if(!r.Free)continue;
                        foreach(var other in crew)if(other!=null&&other.index<r.index&&other.ship==s&&other.Free)
                            minSpace=Mathf.Min(minSpace,(other.local-r.local).magnitude);
                    }
                    total+=s.arrivals;
                    salvo+=s.teamShots;
                    sent+=s.launches;
                    if(n>Airship.Capacity){VerifyAir(false,"excess");yield break;}
                }
                landings=Mathf.Max(landings,total);shots=Mathf.Max(shots,salvo);launched=Mathf.Max(launched,sent);
                if(image!=null&&airDetailed){
                    if(label=="Ten")yield return See(image,label,new Vector3(1,4.6f,-10),new Vector3(0,.36f,.7f),53);
                    else yield return See(image,label,new Vector3(-image.pierSide*7.1f,5,-9.8f),new Vector3(image.pierSide*3,.4f,1.6f),48);
                }
                if(kind=="relief"&&first!=null&&!first.gone){
                    if(relieved<0&&first.Manned&&first.pilot>0){
                        relieved=first.pilot;
                        var victim=Actor(relieved);
                        victim.BilliardHit(victim.Position,Vector3.forward);
                        VerifyAir(!Alive(relieved)||victim.Health<=0,"loss",$"index={relieved}");
                    }
                    if(first.pilot>0&&first.pilot!=relieved){
                        var relief=Rider(first.pilot);
                        if(relief!=null&&(relief.InPassage||relief.Stairs))busy=true;
                        if(first.Manned&&first.reliefs>0&&busy)break;
                    }
                }
                if(kind=="ten"&&full&&roundTime>10)break;
                if(kind=="fleet"&&both&&flown==3&&landings>=2&&shots>0&&roundTime>83)break;
                yield return null;
            }
            audit.Frame(true);
            VerifyAir(both,"both",$"count={ships.Count} peak={peak} spacing={minSpace:F3}");
            if(kind=="relief")VerifyAir(relieved>0&&first!=null&&first.Manned&&first.pilot!=relieved&&busy&&first.reliefs>0,
                "succession",$"from={relieved} to={first?.pilot} stairs={busy} transferred={first?.reliefs}");
            if(kind=="ten")VerifyAir(full&&peak==10,"full",$"max={peak}");
            if(kind=="fleet"){
                VerifyAir(flown==3,"crewed",$"flying={flown} attacks={shots} sent={launched}");
                if(ValleyBlock.Active)VerifyAir(pier&&landings>0,"sortie",$"pier={pier} vault={crossing} arrivals={landings}");
            }
        }
    }
}
