using System;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal Vector3 FrontGoal=>RoomAssault?roomMarker:(raidGoal??Position);
        internal Vector3 FrontMemory=>lastSeen;
        internal bool FrontPersonal=>Time.time-personalSightAt<=.25f;
        internal bool FrontSignal=>Time.time-observedAt<=3&&observedAt>personalSightAt;
        internal bool FrontClaim=>intent;
        internal FireStop FrontDenial=>Time.time-deniedAt<=.5f?denied:FireStop.None;
    }

    public sealed partial class ValleyStrategicView {
        // Created only for the opt-in timeline. Nothing feeds back into orders, visibility or scoring.
        sealed class FrontSurvey {
            struct Entry {
                internal int team,tick80,tick25,tickIn,tickBest,nearTicks,inShape;
                internal float best;
                internal Vector3 point;
            }
            struct Row {
                internal int tick,slot,side,order,life,hp,shots,hits,line;
                internal Vector3 point,pin,memory;
                internal float gap,foot,bike,car,up;
                internal string phase,surface;
                internal bool personal,report,cover,claim,accepted,horizontal,inside;
                internal BattleDuty duty;
                internal ValleyCharacterDemo.MatchState state;
                internal ValleyCharacterDemo.FireStop denial;
            }

            readonly ValleyStrategicView game;
            readonly int site,stride;
            // Explicit offline review only. Retain the same bounded sample
            // rate and the nearby post's existing geometry test radius.
            readonly bool allPositions=BattleRules.Has("--match-all-positions");
            readonly Entry[] entries;
            readonly Row[] rows;
            int count,prior=-1;
            internal bool Full {get;private set;}

            internal FrontSurvey(ValleyStrategicView world,int duration){
                game=world;site=world.openingSite;
                int n=world.Rules.Players;
                // Stagger geometry checks across the ten simulation ticks per second.
                // Very long games use a lower sample rate to cap memory.
                int step=Mathf.Max(1,Mathf.CeilToInt(n*(duration+2)/24000f));
                stride=10*step;
                rows=new Row[n*(2+duration/step)];
                entries=new Entry[n+1];
                for(int i=1;i<=n;i++){
                    entries[i].team=world.members[i].team;
                    entries[i].tick80=entries[i].tick25=entries[i].tickIn=entries[i].tickBest=-1;
                    entries[i].best=float.PositiveInfinity;
                }
            }

            internal void Observe(){
                int tick=game.elapsedTicks;
                if(tick<=prior||tick==0)return;
                prior=tick;
                var post=game.objectives[site];
                for(int i=1;i<entries.Length;i++){
                    if(!game.Alive(i))continue;
                    var m=game.members[i];
                    var actor=game.Actor(i);
                    if(!actor)continue;
                    var at=actor.Position;
                    float distanceSq=(post.point-at).sqrMagnitude;
                    bool ordered=m.task==site;
                    bool accepted=game.inPost[i]==site;
                    if(!allPositions&&!ordered&&!accepted&&distanceSq>80*80)continue;
                    bool shape=post.Contains(at);
                    ref var e=ref entries[i];
                    if(accepted&&e.tickIn<0)e.tickIn=tick;
                    if(ordered){
                        if(distanceSq<e.best){
                            e.best=distanceSq;e.point=at;e.tickBest=tick;
                        }
                        if(distanceSq<=80*80&&e.tick80<0)e.tick80=tick;
                        if(distanceSq<=25*25){
                            if(e.tick25<0)e.tick25=tick;
                            e.nearTicks++;
                        }
                        if(shape&&!accepted)e.inShape++;
                    }
                    if(tick%stride!=i%stride)continue;
                    if(count>=rows.Length){Full=true;return;}
                    var flat=at;flat.y=post.point.y;
                    ref var row=ref rows[count++];
                    row=new Row{
                        tick=tick,slot=i,side=m.team,life=m.deployments,order=m.task,duty=m.duty,
                        point=at,pin=actor.FrontGoal,memory=actor.FrontMemory,state=actor.State,
                        gap=Mathf.Sqrt(distanceSq),foot=m.footDistance,bike=m.bikeDistance,car=m.carDistance,
                        hp=actor.Health,shots=m.shots,hits=m.hits,cover=actor.UsingCover,claim=actor.FrontClaim,
                        accepted=accepted,horizontal=post.Contains(flat),inside=shape,denial=actor.FrontDenial,
                        personal=actor.FrontPersonal,report=actor.FrontSignal,
                        phase=actor.armor?(actor.armor.DrivesMatchVehicle(actor)?"driver":"crew"):
                            actor.patrolBike?"cycle":actor.ApproachPhase,
                        line=-1,up=-1,surface="-"
                    };
                    if(distanceSq>80*80)continue;
                    // Geometry to the objective, not a claim that a particular enemy can be seen.
                    row.line=game.ClosedToControl(post.point+Vector3.up*1.04f,at+Vector3.up*.94f)?0:1;
                    if(actor.GroundBelow(at+Vector3.up*.32f,1.6f,out var bed)){
                        row.up=bed.normal.y;
                        row.surface=bed.collider.TryGetComponent<ValleySurface>(out var surface)?
                            surface.bank:bed.collider.GetType().Name;
                    }
                }
            }

            internal void Write(StreamWriter file,int run){
                var post=game.objectives[site];
                void Line(FormattableString message)=>file.WriteLine(FormattableString.Invariant(message));
                string Name(int index)=>(uint)index<(uint)game.objectives.Count?game.objectives[index].id:"-";
                Line($"MATCH TACTIC FRONT round={run} site={post.id} x={post.point.x:F2} y={post.point.y:F2} z={post.point.z:F2} radius={post.radius:F2} height={post.height:F2} stride={stride} rows={count} truncated={Full}{(allPositions?" allPositions=True":"")}");
                for(int i=1;i<entries.Length;i++){
                    ref var e=ref entries[i];
                    if(e.tickBest<0&&e.tickIn<0)continue;
                    Line($"MATCH TACTIC APPROACH round={run} slot={i} side={e.team} at80={e.tick80} at25={e.tick25} enter={e.tickIn} nearTicks={e.nearTicks} deniedTicks={e.inShape} minM={(e.tickBest<0?-1:Mathf.Sqrt(e.best)):F2} tick={e.tickBest} x={e.point.x:F2} y={e.point.y:F2} z={e.point.z:F2}");
                }
                for(int i=0;i<count;i++){
                    ref var r=ref rows[i];
                    string bed=(r.surface??"-").Replace(' ','_');
                    Line($"MATCH TACTIC PATH round={run} tick={r.tick} slot={r.slot} side={r.side} life={r.life} order={Name(r.order)} duty={r.duty} phase={r.phase} state={r.state} gap={r.gap:F2} point={r.point.x:F2},{r.point.y:F2},{r.point.z:F2} goal={r.pin.x:F2},{r.pin.y:F2},{r.pin.z:F2} memory={r.memory.x:F2},{r.memory.y:F2},{r.memory.z:F2} footM={r.foot:F1} bikeM={r.bike:F1} carM={r.car:F1} horizontal={r.horizontal} shape={r.inside} accepted={r.accepted} centreLine={r.line} bed={bed} normalY={r.up:F2} personal={r.personal} report={r.report} cover={r.cover} pickup={r.claim} denial={r.denial} hp={r.hp} shots={r.shots} hits={r.hits}");
                }
            }
        }
    }
}
