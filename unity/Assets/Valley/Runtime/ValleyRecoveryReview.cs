using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        internal float ReviewImpactStamp=>ramAgain;
        internal bool ReviewDriver(ValleyCharacterDemo actor)=>Scout?places[0]?.actor==actor:npc==actor;
        internal string ReviewMotion(float previousSample){
            if(Scout ? !places[0].Settled : !Ready)return "boarding";
            if(Repairing)return "repair";
            if(!Scout&&order==Order.Hold)return "hold";
            if(!Scout&&order==Order.Withdraw)return "withdraw";
            if(!Scout&&order==Order.Escape)return "escape";
            if(next[0]>previousSample||next[1]>previousSample)return "combat";
            if(reverseUntil>Time.time)return "reverse";
            if(stuck>.1f||failedTurns>0)return "blocked";
            return pedalInput==1?"drive":"idle";
        }
    }
    public sealed partial class ValleyBicycle
    {
        internal string ReviewMotion(){
            if(!Ready||Dismounting)return "boarding";
            if(!CanRide||NeedsService)return "service";
            if(ReverseAge>.1f)return "reverse";
            return inputForward>0?"drive":"idle";
        }
    }

    // Opt-in, observational campaign test. No extra colliders, changes to pilot
    // input, or file writes while the match is running. A warning is a candidate
    // for review, not a claim that an NPC was physically trapped.
    public sealed class ValleyRecoveryReview:MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install(){
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"--index-review");
            if(i<0||i+1>=args.Length||Array.IndexOf(args,"--campaign")<0||
                Array.IndexOf(args,"--recovery-review")<0)return;
            var review=new GameObject("Campaign mobility test").AddComponent<ValleyRecoveryReview>();
            review.file=Path.Combine(args[i+1],"recovery.log");
            DontDestroyOnLoad(review.gameObject);
        }

        sealed class Trip
        {
            internal int pilot,vehicle;
            internal Vector3 anchor,impactAt;
            internal float since,lastImpact,impactStart;
            internal string phase;
            internal bool warned,impact;
        }
        readonly Dictionary<int,Trip> trips=new();
        readonly StringBuilder log=new(16384);
        string file;
        ValleyPlayer player;
        float previous;
        int bikes,hulls,impactChecks,moved,delayed,unresolved,alerts,recovered;
        const float Sample=.5f,Timeout=15f;

        void LateUpdate(){
            float now=Time.time;
            if(now-previous<Sample)return;
            if(!player)player=FindAnyObjectByType<ValleyPlayer>();
            if(!player){previous=now;return;}
            for(int slot=0;slot<player.rivals.Length;slot++){
                var actor=player.rivals[slot];
                var valid=actor&&!actor.Fallen&&actor.Health>0;
                var car=valid?actor.armor:null;
                var bike=valid?actor.patrolBike:null;
                Component mount=car&&car.ReviewDriver(actor)?(Component)car:bike&&bike.Pilot==actor?bike:null;
                trips.TryGetValue(slot,out var trip);
                if(trip!=null&&(!mount||trip.pilot!=actor.GetHashCode()||trip.vehicle!=mount.GetHashCode())){
                    log.AppendLine($"END t={now:F1} id={trip.pilot}/{trip.vehicle} reason={(valid?"leaveOrSwap":"inactive")}");
                    if(trip.impact)unresolved++;
                    trips.Remove(slot);
                    trip=null;
                }
                if(!mount)continue;
                var p=mount.transform.position;
                if(trip==null){
                    trip=new Trip{pilot=actor.GetHashCode(),vehicle=mount.GetHashCode(),anchor=p,since=now};
                    trips.Add(slot,trip);
                    if(car)hulls++;else bikes++;
                    log.AppendLine($"START t={now:F1} id={trip.pilot}/{trip.vehicle} actor={actor.name} type={(car?(car.Tracked?"track":car.Scout?"scout":"wheel"):"bike")} pos={p}");
                }
                string phase=car?car.ReviewMotion(previous):bike.ReviewMotion();
                if(phase!=trip.phase){
                    log.AppendLine($"STATE t={now:F1} id={trip.pilot}/{trip.vehicle} mode={phase} pos={p}");
                    trip.phase=phase;
                }
                if(car&&car.ReviewImpactStamp>trip.lastImpact){
                    trip.lastImpact=car.ReviewImpactStamp;
                    if(!trip.impact&&trip.lastImpact>=previous){
                        trip.impact=true;trip.impactStart=now;trip.impactAt=p;impactChecks++;
                    }
                }
                if(trip.impact){
                    bool clear=FlatSq(p,trip.impactAt)>=9;
                    if(clear||now-trip.impactStart>=8){
                        if(clear)moved++;else delayed++;
                        log.AppendLine($"IMPACT t={now:F1} id={trip.pilot}/{trip.vehicle} moved3m={clear} delay={now-trip.impactStart:F1} mode={phase} pos={p}");
                        trip.impact=false;
                    }
                }
                if(FlatSq(p,trip.anchor)>=1){
                    if(trip.warned){
                        recovered++;
                        log.AppendLine($"RECOVER t={now:F1} id={trip.pilot}/{trip.vehicle} duration={now-trip.since:F1} pos={p}");
                    }
                    trip.since=now;trip.anchor=p;trip.warned=false;
                }else if(phase is "repair" or "combat" or "boarding" or "service"){
                    if(!trip.warned)trip.since=now;
                }else if(!trip.warned&&now-trip.since>=Timeout){
                    alerts++;trip.warned=true;
                    log.AppendLine($"CHECK t={now:F1} id={trip.pilot}/{trip.vehicle} actor={actor.name} mode={phase} pos={p} speed={(car?car.Speed:bike.Speed):F2}");
                }
            }
            previous=now;
        }
        static float FlatSq(Vector3 a,Vector3 b){
            var d=a-b;
            return d.x*d.x+d.z*d.z;
        }
        void OnApplicationQuit(){
            foreach(var trip in trips.Values)if(trip.impact)unresolved++;
            string result=alerts>0||delayed>0?"CHECK":bikes==0||hulls==0||impactChecks==0||unresolved>0?"INCOMPLETE":"CLEAR";
            var summary=$"MOBILITY {result} bikeTrips={bikes} carTrips={hulls} checks={alerts} recovered={recovered} impacts={impactChecks} moved3m={moved} delayed={delayed} incompleteImpacts={unresolved}";
            log.AppendLine(summary);
            File.WriteAllText(file,log.ToString());
            Debug.Log(summary);
        }
    }
}

